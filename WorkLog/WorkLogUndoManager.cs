using System;
using System.Collections.Generic;

namespace GateHelper
{
    public enum WorkLogTextField
    {
        Title,
        Content,
        Memo
    }

    public enum TextEditAction
    {
        Auto,
        Paste,
        Cut,
        BulkDelete,
        ExplicitBoundary
    }

    public struct TextSnapshot
    {
        public string Text;
        public int CaretIndex;
        public int FirstVisibleLine;

        public TextSnapshot(string text, int caretIndex, int firstVisibleLine = 0)
        {
            Text = text ?? string.Empty;
            CaretIndex = caretIndex < 0 ? 0 : caretIndex;
            FirstVisibleLine = firstVisibleLine < 0 ? 0 : firstVisibleLine;
        }
    }

    /// <summary>
    /// WorkLog 전용 다단계 Undo/Redo 메모리 스택 매니저.
    /// - 항목(WorkLogEntry) × 필드(Title/Content/Memo)별 독립 스택 유지
    /// - 단어 단위(공백·문장부호 경계) 연속 타이핑/연속 삭제 묶음 + 2.5초 유휴(최소 2자 이상) 경계
    /// - 붙여넣기·일괄 삭제는 즉시 별도 단계 분리
    /// - 필드당 최대 50단계, 전체 총 문자량 2,000,000자(~4MB) 상한으로 Zero-Resource 메모리 통제
    /// </summary>
    public class WorkLogUndoManager
    {
        public const int MaxStepsPerField = 50;
        public const int MaxTotalChars = 2_000_000;
        public const int CoalesceWindowMs = 2500;
        public const int MinCharsBeforeIdleBreak = 2;
        public const int MaxBurstChars = 40;

        private enum EditBurstKind
        {
            None,
            Insert,
            Delete,
            Paste,
            BulkDelete
        }

        private sealed class FieldUndoState
        {
            public readonly LinkedList<TextSnapshot> UndoList = new LinkedList<TextSnapshot>();
            public readonly LinkedList<TextSnapshot> RedoList = new LinkedList<TextSnapshot>();
            public TextSnapshot Current;
            public EditBurstKind LastBurst = EditBurstKind.None;
            public DateTime LastEditUtc = DateTime.MinValue;
            public int BurstCharCount;
            public int LastCaretIndex;
            public bool SawDelimiterInBurst;

            public FieldUndoState(string initialText)
            {
                string safe = initialText ?? string.Empty;
                Current = new TextSnapshot(safe, safe.Length, 0);
                LastCaretIndex = safe.Length;
            }
        }

        private sealed class EntryUndoBundle
        {
            public readonly Dictionary<WorkLogTextField, FieldUndoState> Fields = new Dictionary<WorkLogTextField, FieldUndoState>();
            public WorkLogTextField LastEditedField = WorkLogTextField.Content;
            public DateTime LastTouchedUtc = DateTime.UtcNow;
        }

        private readonly Dictionary<WorkLogEntry, EntryUndoBundle> _entries = new Dictionary<WorkLogEntry, EntryUndoBundle>();
        private long _totalChars;

        public long TotalTrackedChars => _totalChars;

        /// <summary>
        /// 항목 선택 시 최초 1회만 베이스라인을 초기화합니다. 이미 기록이 있는 항목은 스택을 유지합니다.
        /// </summary>
        public void InitializeEntryIfNeeded(WorkLogEntry entry)
        {
            if (entry == null) return;
            if (_entries.TryGetValue(entry, out var existing))
            {
                existing.LastTouchedUtc = DateTime.UtcNow;
                return;
            }

            var bundle = new EntryUndoBundle();
            bundle.Fields[WorkLogTextField.Title] = new FieldUndoState(entry.Title);
            bundle.Fields[WorkLogTextField.Content] = new FieldUndoState(entry.Content);
            bundle.Fields[WorkLogTextField.Memo] = new FieldUndoState(entry.Memo);
            _entries[entry] = bundle;
        }

        /// <summary>
        /// 항목 삭제 시 연결된 Undo/Redo 스택을 즉시 해제합니다.
        /// </summary>
        public void RemoveEntry(WorkLogEntry entry)
        {
            if (entry == null) return;
            if (!_entries.TryGetValue(entry, out var bundle)) return;

            foreach (var state in bundle.Fields.Values)
            {
                ClearList(state.UndoList);
                ClearList(state.RedoList);
            }
            _entries.Remove(entry);
        }

        public void RecordEdit(
            WorkLogEntry entry,
            WorkLogTextField field,
            string newText,
            int newCaretIndex,
            TextEditAction hint = TextEditAction.Auto,
            DateTime? nowUtc = null,
            int firstVisibleLine = 0)
        {
            if (entry == null) return;
            InitializeEntryIfNeeded(entry);

            var bundle = _entries[entry];
            var state = bundle.Fields[field];
            string prevText = state.Current.Text;
            string safeNew = newText ?? string.Empty;
            int safeCaret = ClampCaret(newCaretIndex, safeNew.Length);
            DateTime now = nowUtc ?? DateTime.UtcNow;

            if (string.Equals(prevText, safeNew, StringComparison.Ordinal))
            {
                state.Current.CaretIndex = safeCaret;
                state.Current.FirstVisibleLine = firstVisibleLine < 0 ? 0 : firstVisibleLine;
                state.LastCaretIndex = safeCaret;
                return;
            }

            int delta = safeNew.Length - prevText.Length;
            EditBurstKind kind = ClassifyEdit(delta, hint);

            bool isNewlineInsert = kind == EditBurstKind.Insert
                && delta > 0
                && safeCaret > 0
                && safeCaret <= safeNew.Length
                && (safeNew[safeCaret - 1] == '\n' || safeNew[safeCaret - 1] == '\r');

            // 단어 경계 판별: 공백·문장부호 이후 새 단어 문자 입력/삭제가 시작되면 새 단계 분리
            char changedChar = ExtractChangedChar(prevText, safeNew, safeCaret, kind);
            bool isDelimiter = IsWordDelimiter(changedChar);
            bool wordBoundaryCrossed = (kind == EditBurstKind.Insert || kind == EditBurstKind.Delete)
                && state.LastBurst == kind
                && state.SawDelimiterInBurst
                && !isDelimiter;

            bool idlePauseExceeded = state.BurstCharCount >= MinCharsBeforeIdleBreak
                && (now - state.LastEditUtc).TotalMilliseconds > CoalesceWindowMs;

            bool startNewStep =
                state.UndoList.Count == 0
                || hint == TextEditAction.ExplicitBoundary
                || kind == EditBurstKind.Paste
                || kind == EditBurstKind.BulkDelete
                || state.LastBurst != kind
                || wordBoundaryCrossed
                || idlePauseExceeded
                || state.BurstCharCount >= MaxBurstChars
                || isNewlineInsert
                || Math.Abs(safeCaret - state.LastCaretIndex) > 2;

            if (startNewStep)
            {
                state.UndoList.AddLast(state.Current);
                _totalChars += state.Current.Text.Length;
                state.BurstCharCount = 1;
                state.SawDelimiterInBurst = isDelimiter;
            }
            else
            {
                state.BurstCharCount++;
                if (isDelimiter)
                    state.SawDelimiterInBurst = true;
            }

            // 새 편집이 발생하면 기존 Redo 스택은 비움
            ClearList(state.RedoList);

            state.Current = new TextSnapshot(safeNew, safeCaret, firstVisibleLine);
            state.LastBurst = kind;
            state.LastEditUtc = now;
            state.LastCaretIndex = safeCaret;

            bundle.LastEditedField = field;
            bundle.LastTouchedUtc = now;

            EnforceLimits(state);
        }

        public bool CanUndo(WorkLogEntry entry, WorkLogTextField field)
        {
            return entry != null
                && _entries.TryGetValue(entry, out var bundle)
                && bundle.Fields.TryGetValue(field, out var state)
                && state.UndoList.Count > 0;
        }

        public bool CanRedo(WorkLogEntry entry, WorkLogTextField field)
        {
            return entry != null
                && _entries.TryGetValue(entry, out var bundle)
                && bundle.Fields.TryGetValue(field, out var state)
                && state.RedoList.Count > 0;
        }

        public int GetUndoCount(WorkLogEntry entry, WorkLogTextField field)
        {
            if (entry == null || !_entries.TryGetValue(entry, out var bundle) || !bundle.Fields.TryGetValue(field, out var state))
                return 0;
            return state.UndoList.Count;
        }

        public int GetRedoCount(WorkLogEntry entry, WorkLogTextField field)
        {
            if (entry == null || !_entries.TryGetValue(entry, out var bundle) || !bundle.Fields.TryGetValue(field, out var state))
                return 0;
            return state.RedoList.Count;
        }

        public WorkLogTextField GetLastEditedField(WorkLogEntry entry)
        {
            if (entry != null && _entries.TryGetValue(entry, out var bundle))
                return bundle.LastEditedField;
            return WorkLogTextField.Content;
        }

        public bool TryGetCurrentSnapshot(WorkLogEntry entry, WorkLogTextField field, out TextSnapshot current)
        {
            current = default(TextSnapshot);
            if (entry == null || !_entries.TryGetValue(entry, out var bundle) || !bundle.Fields.TryGetValue(field, out var state))
                return false;
            current = state.Current;
            return true;
        }

        public bool TryUndo(WorkLogEntry entry, WorkLogTextField field, out TextSnapshot restored)
        {
            restored = default(TextSnapshot);
            if (entry == null || !_entries.TryGetValue(entry, out var bundle) || !bundle.Fields.TryGetValue(field, out var state))
                return false;
            if (state.UndoList.Count == 0)
                return false;

            state.RedoList.AddLast(state.Current);
            _totalChars += state.Current.Text.Length;

            var lastNode = state.UndoList.Last;
            restored = lastNode.Value;
            state.UndoList.RemoveLast();
            _totalChars = Math.Max(0, _totalChars - restored.Text.Length);

            state.Current = restored;
            state.LastBurst = EditBurstKind.None;
            state.BurstCharCount = 0;
            state.SawDelimiterInBurst = false;
            state.LastCaretIndex = restored.CaretIndex;
            bundle.LastEditedField = field;
            bundle.LastTouchedUtc = DateTime.UtcNow;

            EnforceLimits(state);
            return true;
        }

        public bool TryRedo(WorkLogEntry entry, WorkLogTextField field, out TextSnapshot restored)
        {
            restored = default(TextSnapshot);
            if (entry == null || !_entries.TryGetValue(entry, out var bundle) || !bundle.Fields.TryGetValue(field, out var state))
                return false;
            if (state.RedoList.Count == 0)
                return false;

            state.UndoList.AddLast(state.Current);
            _totalChars += state.Current.Text.Length;

            var lastNode = state.RedoList.Last;
            restored = lastNode.Value;
            state.RedoList.RemoveLast();
            _totalChars = Math.Max(0, _totalChars - restored.Text.Length);

            state.Current = restored;
            state.LastBurst = EditBurstKind.None;
            state.BurstCharCount = 0;
            state.SawDelimiterInBurst = false;
            state.LastCaretIndex = restored.CaretIndex;
            bundle.LastEditedField = field;
            bundle.LastTouchedUtc = DateTime.UtcNow;

            EnforceLimits(state);
            return true;
        }

        private static EditBurstKind ClassifyEdit(int delta, TextEditAction hint)
        {
            if (hint == TextEditAction.Paste || delta >= 2)
                return EditBurstKind.Paste;
            if (hint == TextEditAction.Cut || hint == TextEditAction.BulkDelete || delta <= -2)
                return EditBurstKind.BulkDelete;
            if (delta == -1)
                return EditBurstKind.Delete;
            return EditBurstKind.Insert;
        }

        private static char ExtractChangedChar(string prevText, string newText, int newCaret, EditBurstKind kind)
        {
            // 커서 위치 지연(IME 등)에 영향받지 않도록 공통 접두사 비교로 실제 삽입/삭제된 문자를 정확히 추출
            int minLen = Math.Min(prevText.Length, newText.Length);
            int diffIdx = 0;
            while (diffIdx < minLen && prevText[diffIdx] == newText[diffIdx])
                diffIdx++;

            if (kind == EditBurstKind.Insert)
            {
                if (diffIdx < newText.Length)
                    return newText[diffIdx];
                int idx = newCaret - 1;
                if (idx >= 0 && idx < newText.Length)
                    return newText[idx];
                return newText.Length > 0 ? newText[newText.Length - 1] : '\0';
            }

            if (kind == EditBurstKind.Delete)
            {
                if (diffIdx < prevText.Length)
                    return prevText[diffIdx];
                if (newCaret >= 0 && newCaret < prevText.Length)
                    return prevText[newCaret];
                return prevText.Length > 0 ? prevText[prevText.Length - 1] : '\0';
            }

            return '\0';
        }

        private static bool IsWordDelimiter(char ch)
        {
            if (ch == '\0') return false;
            return char.IsWhiteSpace(ch) || char.IsPunctuation(ch);
        }

        private static int ClampCaret(int caret, int length)
        {
            if (caret < 0) return 0;
            if (caret > length) return length;
            return caret;
        }

        private void ClearList(LinkedList<TextSnapshot> list)
        {
            while (list.Count > 0)
            {
                _totalChars = Math.Max(0, _totalChars - list.First.Value.Text.Length);
                list.RemoveFirst();
            }
        }

        private void EnforceLimits(FieldUndoState activeState)
        {
            while (activeState.UndoList.Count > MaxStepsPerField)
            {
                _totalChars = Math.Max(0, _totalChars - activeState.UndoList.First.Value.Text.Length);
                activeState.UndoList.RemoveFirst();
            }
            while (activeState.RedoList.Count > MaxStepsPerField)
            {
                _totalChars = Math.Max(0, _totalChars - activeState.RedoList.First.Value.Text.Length);
                activeState.RedoList.RemoveFirst();
            }

            // 전체 총량 상한 초과 시 가장 오래 손대지 않은 항목의 오래된 스냅샷부터 제거
            while (_totalChars > MaxTotalChars)
            {
                FieldUndoState victim = FindOldestEvictableState(activeState);
                if (victim == null) break;

                if (victim.RedoList.Count > 0)
                {
                    _totalChars = Math.Max(0, _totalChars - victim.RedoList.First.Value.Text.Length);
                    victim.RedoList.RemoveFirst();
                }
                else if (victim.UndoList.Count > 0)
                {
                    _totalChars = Math.Max(0, _totalChars - victim.UndoList.First.Value.Text.Length);
                    victim.UndoList.RemoveFirst();
                }
                else
                {
                    break;
                }
            }
        }

        private FieldUndoState FindOldestEvictableState(FieldUndoState activeState)
        {
            FieldUndoState oldestOther = null;
            DateTime oldestOtherTime = DateTime.MaxValue;

            foreach (var bundle in _entries.Values)
            {
                foreach (var state in bundle.Fields.Values)
                {
                    if (ReferenceEquals(state, activeState)) continue;
                    if (state.UndoList.Count == 0 && state.RedoList.Count == 0) continue;

                    if (bundle.LastTouchedUtc < oldestOtherTime)
                    {
                        oldestOtherTime = bundle.LastTouchedUtc;
                        oldestOther = state;
                    }
                }
            }

            if (oldestOther != null) return oldestOther;

            // 다른 항목에 비울 기록이 없으면 현재 활성 필드의 가장 오래된 기록을 비움 (최소 1단계는 가능하면 유지)
            if (activeState.RedoList.Count > 0 || activeState.UndoList.Count > 1)
                return activeState;

            return null;
        }
    }
}
