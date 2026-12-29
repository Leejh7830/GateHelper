using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public partial class WorkLogForm
    {
        // --- 마스터-디테일 바인딩 ---

        private void OlvWorkLog_SelectionChanged(object sender, EventArgs e)
        {
            if (OlvWorkLog.SelectedObject is WorkLogEntry entry)
            {
                BindDetailView(entry);
            }
            else
            {
                ClearDetailView();
            }
        }

        private void BindDetailView(WorkLogEntry entry)
        {
            _isBinding = true;
            _selectedEntry = entry;

            SetDetailControlsEnabled(true);

            lblDetailNo.Text = $"#{entry.No}";
            txtTitle.Text = entry.Title;
            txtTags.Text = entry.Tags;
            txtContent.Text = entry.Content;
            txtMemo.Text = entry.Memo;
            dtpDate.Value = entry.Date;
            UpdateLastUpdatedText(entry.LastUpdated);

            UpdateStatusButtonUI(entry.Status);
            UpdatePriorityButtonUI(entry.Priority);

            // 항목별 Undo/Redo 베이스라인 최초 1회 초기화 (타 항목 이동 후 복귀 시 기존 스택 유지)
            _undoManager.InitializeEntryIfNeeded(entry);

            // 이미지 썸네일 스트립 및 뷰어 갱신
            BuildThumbnailStrip();

            _isBinding = false;
        }

        private void ClearDetailView()
        {
            _isBinding = true;
            _selectedEntry = null;

            lblDetailNo.Text = "#--";
            lblLastUpdated.Text = "";
            _toolTip.SetToolTip(lblLastUpdated, "마지막 자동 저장 일시: 없음");
            txtTitle.Text = "";
            txtTags.Text = "";
            txtContent.Text = "";
            txtMemo.Text = "";
            var p = CurrentPalette;
            btnStatusToggle.Text = "[ - ▼ ]";
            btnStatusToggle.ForeColor = p.TextMuted;
            btnStatusToggle.FlatAppearance.BorderColor = p.ButtonBorder;
            btnStatusToggle.BackColor = p.HeaderBg;

            btnPriorityToggle.Text = "- ▼";
            btnPriorityToggle.ForeColor = p.TextMuted;
            btnPriorityToggle.FlatAppearance.BorderColor = p.ButtonBorder;
            btnPriorityToggle.BackColor = p.HeaderBg;

            _currentViewerImage?.Dispose();
            _currentViewerImage = null;
            zoomViewer.ClearImage();
            flowThumbnails.Controls.Clear();
            flowThumbnails.Visible = false;
            lblImageTitle.Text = "📸 캡처 (0장)";

            SetDetailControlsEnabled(false);
            _isBinding = false;
        }

        private void SetDetailControlsEnabled(bool enabled)
        {
            txtTitle.Enabled = enabled;
            txtContent.Enabled = enabled;
            txtMemo.Enabled = enabled;
            dtpDate.Enabled = enabled;
            btnStatusToggle.Enabled = enabled;
            btnPriorityToggle.Enabled = enabled;
            btnSaveEntry.Enabled = enabled;
            btnDeleteEntry.Enabled = enabled;
            btnPasteImage.Enabled = enabled;
        }

        private void UpdateStatusButtonUI(string status)
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            btnStatusToggle.Text = $"● {status} ▼";
            btnStatusToggle.FlatStyle = FlatStyle.Flat;
            btnStatusToggle.FlatAppearance.BorderSize = 1;

            switch (status)
            {
                case "ING..":
                    btnStatusToggle.ForeColor = p.StatusIngText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusIngText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(46, 40, 24) : p.BrushBadgeIng.Color;
                    break;
                case "DONE":
                    btnStatusToggle.ForeColor = p.StatusDoneText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusDoneText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(18, 42, 32) : p.BrushBadgeDone.Color;
                    break;
                case "FIXED":
                    btnStatusToggle.ForeColor = p.StatusFixedText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusFixedText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(38, 24, 52) : p.BrushBadgeFixed.Color;
                    break;
                case "OPEN":
                default:
                    btnStatusToggle.ForeColor = p.StatusOpenText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusOpenText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(18, 40, 48) : p.BrushBadgeOpen.Color;
                    break;
            }
        }

        private void UpdatePriorityButtonUI(string priority)
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            btnPriorityToggle.FlatStyle = FlatStyle.Flat;
            btnPriorityToggle.FlatAppearance.BorderSize = 1;

            switch (priority)
            {
                case "HIGH":
                    btnPriorityToggle.Text = "🔥 긴급 ▼";
                    btnPriorityToggle.ForeColor = p.HighText;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.HighText;
                    btnPriorityToggle.BackColor = isDark ? Color.FromArgb(51, 24, 28) : p.BrushRowHigh.Color;
                    break;
                case "LOW":
                    btnPriorityToggle.Text = "낮음 ▼";
                    btnPriorityToggle.ForeColor = p.TextMuted;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.ButtonBorder;
                    btnPriorityToggle.BackColor = p.ButtonBg;
                    break;
                case "NORMAL":
                default:
                    btnPriorityToggle.Text = "보통 ▼";
                    btnPriorityToggle.ForeColor = p.Accent;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.Accent;
                    btnPriorityToggle.BackColor = isDark ? Color.FromArgb(24, 40, 56) : p.BrushBadgeOpen.Color;
                    break;
            }
        }

        // --- Win32 IME 조합 감시 및 깜빡임 없는 텍스트/스크롤 복원 ---

        private const int WM_SETREDRAW = 0x000B;
        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;
        private const int EM_LINESCROLL = 0x00B6;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private sealed class ImeCompositionWatcher : NativeWindow
        {
            private const int WM_IME_STARTCOMPOSITION = 0x010D;
            private const int WM_IME_ENDCOMPOSITION = 0x010E;
            private const int NI_COMPOSITIONSTR = 0x0015;
            private const int CPS_CANCEL = 0x0004;

            [DllImport("imm32.dll")]
            private static extern IntPtr ImmGetContext(IntPtr hWnd);

            [DllImport("imm32.dll")]
            private static extern bool ImmNotifyIME(IntPtr hImc, int dwAction, int dwIndex, int dwValue);

            [DllImport("imm32.dll")]
            private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hImc);

            private readonly TextBox _textBox;
            private readonly Action<TextBox> _onCompositionEnded;
            public bool IsComposing { get; private set; }

            public ImeCompositionWatcher(TextBox textBox, Action<TextBox> onCompositionEnded)
            {
                _textBox = textBox;
                _onCompositionEnded = onCompositionEnded;
                _textBox.HandleCreated += OnHandleCreated;
                _textBox.HandleDestroyed += OnHandleDestroyed;
                if (_textBox.IsHandleCreated)
                    AssignHandle(_textBox.Handle);
            }

            private void OnHandleCreated(object sender, EventArgs e)
            {
                if (Handle == IntPtr.Zero && _textBox.IsHandleCreated)
                    AssignHandle(_textBox.Handle);
            }

            private void OnHandleDestroyed(object sender, EventArgs e)
            {
                IsComposing = false;
                if (Handle != IntPtr.Zero)
                    ReleaseHandle();
            }

            public void CancelComposition()
            {
                IsComposing = false;
                if (!_textBox.IsHandleCreated) return;
                IntPtr hImc = ImmGetContext(_textBox.Handle);
                if (hImc != IntPtr.Zero)
                {
                    try { ImmNotifyIME(hImc, NI_COMPOSITIONSTR, CPS_CANCEL, 0); }
                    finally { ImmReleaseContext(_textBox.Handle, hImc); }
                }
            }

            public void Detach()
            {
                _textBox.HandleCreated -= OnHandleCreated;
                _textBox.HandleDestroyed -= OnHandleDestroyed;
                IsComposing = false;
                if (Handle != IntPtr.Zero)
                    ReleaseHandle();
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_IME_STARTCOMPOSITION)
                {
                    IsComposing = true;
                }
                else if (m.Msg == WM_IME_ENDCOMPOSITION)
                {
                    base.WndProc(ref m);
                    IsComposing = false;
                    _onCompositionEnded?.Invoke(_textBox);
                    return;
                }
                base.WndProc(ref m);
            }
        }

        private void InitImeCompositionWatchers()
        {
            DisposeImeCompositionWatchers();
            AttachImeWatcher(txtTitle);
            AttachImeWatcher(txtContent);
            AttachImeWatcher(txtMemo);
        }

        private void AttachImeWatcher(TextBox tb)
        {
            if (tb == null || _imeWatchers.ContainsKey(tb)) return;
            _imeWatchers[tb] = new ImeCompositionWatcher(tb, OnImeCompositionEnded);
        }

        private void DisposeImeCompositionWatchers()
        {
            foreach (var watcher in _imeWatchers.Values)
                watcher.Detach();
            _imeWatchers.Clear();
        }

        private bool IsTextBoxComposing(TextBox tb)
        {
            return tb != null && _imeWatchers.TryGetValue(tb, out var w) && w.IsComposing;
        }

        private int GetFirstVisibleLine(TextBox tb)
        {
            if (tb == null || !tb.Multiline || !tb.IsHandleCreated) return 0;
            return (int)SendMessage(tb.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
        }

        private WorkLogTextField? ResolveFieldForTextBox(TextBox tb)
        {
            if (ReferenceEquals(tb, txtTitle)) return WorkLogTextField.Title;
            if (ReferenceEquals(tb, txtContent)) return WorkLogTextField.Content;
            if (ReferenceEquals(tb, txtMemo)) return WorkLogTextField.Memo;
            return null;
        }

        private void OnImeCompositionEnded(TextBox tb)
        {
            if (_isBinding || _isApplyingUndoRedo || _selectedEntry == null || tb == null || tb.IsDisposed) return;
            var field = ResolveFieldForTextBox(tb);
            if (!field.HasValue) return;

            _undoManager.RecordEdit(_selectedEntry, field.Value, tb.Text, tb.SelectionStart, _pendingEditAction, null, GetFirstVisibleLine(tb));
            _pendingEditAction = TextEditAction.Auto;
        }

        // --- 인라인 텍스트 및 속성 편집 동기화 ---

        private void txtDetail_TextChanged(object sender, EventArgs e)
        {
            if (_isBinding || _isApplyingUndoRedo || _selectedEntry == null) return;

            // IME 조합 중에는 중간 자모/임시 삭제 프레임이 Undo 스택을 오염시키지 않도록 기록 보류
            if (sender is TextBox tb)
            {
                var field = ResolveFieldForTextBox(tb);
                if (field.HasValue && !IsTextBoxComposing(tb))
                {
                    _undoManager.RecordEdit(_selectedEntry, field.Value, tb.Text, tb.SelectionStart, _pendingEditAction, null, GetFirstVisibleLine(tb));
                    _pendingEditAction = TextEditAction.Auto;
                }
            }

            _selectedEntry.Title = txtTitle.Text;
            _selectedEntry.Tags = txtTags.Text;
            _selectedEntry.Content = txtContent.Text;
            _selectedEntry.Memo = txtMemo.Text;
            _selectedEntry.Touch();
            _isDirty = true;
            ShowAutoSavingStatus();

            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private WorkLogTextField ResolveActiveUndoField()
        {
            if (txtTitle.Focused) return WorkLogTextField.Title;
            if (txtContent.Focused) return WorkLogTextField.Content;
            if (txtMemo.Focused) return WorkLogTextField.Memo;
            return _undoManager.GetLastEditedField(_selectedEntry);
        }

        private TextBox GetTextBoxForField(WorkLogTextField field)
        {
            switch (field)
            {
                case WorkLogTextField.Title: return txtTitle;
                case WorkLogTextField.Memo: return txtMemo;
                case WorkLogTextField.Content:
                default: return txtContent;
            }
        }

        private void ApplySnapshotToEditor(WorkLogTextField field, TextSnapshot snapshot)
        {
            _isApplyingUndoRedo = true;
            try
            {
                if (field == WorkLogTextField.Memo && !_isMemoTabActive)
                    SwitchDetailTab(true);
                else if (field == WorkLogTextField.Content && _isMemoTabActive)
                    SwitchDetailTab(false);

                TextBox tb = GetTextBoxForField(field);
                bool suppressRedraw = tb.IsHandleCreated;
                if (suppressRedraw)
                    SendMessage(tb.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

                try
                {
                    tb.Text = snapshot.Text;
                    int caret = Math.Max(0, Math.Min(snapshot.CaretIndex, tb.Text.Length));
                    tb.SelectionStart = caret;
                    tb.SelectionLength = 0;

                    if (tb.Multiline && tb.IsHandleCreated)
                    {
                        int curFirst = GetFirstVisibleLine(tb);
                        int targetFirst = Math.Max(0, snapshot.FirstVisibleLine);
                        if (targetFirst != curFirst)
                            SendMessage(tb.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)(targetFirst - curFirst));
                    }
                    tb.ScrollToCaret();
                }
                finally
                {
                    if (suppressRedraw)
                    {
                        SendMessage(tb.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        tb.Invalidate();
                    }
                }

                if (!tb.Focused) tb.Focus();

                _selectedEntry.Title = txtTitle.Text;
                _selectedEntry.Content = txtContent.Text;
                _selectedEntry.Memo = txtMemo.Text;
                _selectedEntry.Touch();
                _isDirty = true;

                ShowAutoSavingStatus();
                OlvWorkLog.RefreshObject(_selectedEntry);
                _saveDebounceTimer.Stop();
                _saveDebounceTimer.Start();
            }
            finally
            {
                _isApplyingUndoRedo = false;
            }
        }

        private void PerformUndo()
        {
            if (_selectedEntry == null) return;
            WorkLogTextField field = ResolveActiveUndoField();
            TextBox tb = GetTextBoxForField(field);

            // IME 조합 중 Ctrl+Z 시 조합을 먼저 깔끔히 취소하고 이전 단계로 복원
            bool wasComposing = false;
            if (tb != null && _imeWatchers.TryGetValue(tb, out var watcher) && watcher.IsComposing)
            {
                wasComposing = true;
                watcher.CancelComposition();
            }

            if (_undoManager.TryUndo(_selectedEntry, field, out TextSnapshot restored))
            {
                ApplySnapshotToEditor(field, restored);
            }
            else if (wasComposing && _undoManager.TryGetCurrentSnapshot(_selectedEntry, field, out TextSnapshot baseline))
            {
                ApplySnapshotToEditor(field, baseline);
            }
        }

        private void PerformRedo()
        {
            if (_selectedEntry == null) return;
            WorkLogTextField field = ResolveActiveUndoField();
            if (_undoManager.TryRedo(_selectedEntry, field, out TextSnapshot restored))
            {
                ApplySnapshotToEditor(field, restored);
            }
        }

        private void lblLastUpdated_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null || _menuBackup == null) return;

            _menuBackup.Items.Clear();
            DateTime? bakTime = _repo.GetBackupLastWriteTime();
            if (bakTime.HasValue)
            {
                var itemRestore = new ToolStripMenuItem($"↩ 현재 항목 직전 백업에서 복원 ({bakTime.Value:MM-dd HH:mm:ss})")
                {
                    BackColor = Color.FromArgb(22, 27, 34),
                    ForeColor = Color.FromArgb(230, 237, 243),
                    Padding = new Padding(8, 5, 8, 5)
                };
                itemRestore.Click += (s, ev) => RestoreSelectedEntryFromBackup();
                _menuBackup.Items.Add(itemRestore);
            }
            else
            {
                var itemNone = new ToolStripMenuItem("복원 가능한 직전 백업(.bak)이 없습니다")
                {
                    Enabled = false,
                    BackColor = Color.FromArgb(22, 27, 34),
                    ForeColor = Color.FromArgb(140, 150, 165),
                    Padding = new Padding(8, 5, 8, 5)
                };
                _menuBackup.Items.Add(itemNone);
            }

            _menuBackup.Show(lblLastUpdated, 0, lblLastUpdated.Height);
        }

        private void RestoreSelectedEntryFromBackup()
        {
            if (_selectedEntry == null) return;

            var backupData = _repo.LoadBackup();
            if (backupData == null || backupData.Items == null)
            {
                MessageBox.Show("직전 백업 파일(.bak)을 읽을 수 없습니다.", "복원 불가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var backupEntry = backupData.Items.FirstOrDefault(x => x != null && x.No == _selectedEntry.No);
            if (backupEntry == null)
            {
                MessageBox.Show($"직전 백업 파일에 #{_selectedEntry.No} 항목이 존재하지 않습니다.", "복원 불가", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DateTime? bakTime = _repo.GetBackupLastWriteTime();
            string bakTimeText = bakTime.HasValue ? bakTime.Value.ToString("yyyy-MM-dd HH:mm:ss") : "알 수 없음";
            string msg =
                $"#{_selectedEntry.No} 항목을 직전 백업(.bak) 상태로 복원하시겠습니까?\r\n\r\n" +
                $"• 백업 시각: {bakTimeText}\r\n" +
                $"• 현재 제목: {_selectedEntry.Title}\r\n" +
                $"• 백업 제목: {backupEntry.Title}\r\n\r\n" +
                $"(다른 항목에는 영향이 없으며, 복원 직후 Ctrl+Z로 되돌릴 수 있습니다.)";

            var res = MessageBox.Show(msg, "직전 백업 복원 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (res != DialogResult.Yes) return;

            // 복원 직전 상태를 Undo 스택에 명시적으로 남겨 복원 자체도 Ctrl+Z로 되돌릴 수 있도록 보장
            _undoManager.RecordEdit(_selectedEntry, WorkLogTextField.Title, backupEntry.Title, backupEntry.Title.Length, TextEditAction.ExplicitBoundary);
            _undoManager.RecordEdit(_selectedEntry, WorkLogTextField.Content, backupEntry.Content, backupEntry.Content.Length, TextEditAction.ExplicitBoundary);
            _undoManager.RecordEdit(_selectedEntry, WorkLogTextField.Memo, backupEntry.Memo, backupEntry.Memo.Length, TextEditAction.ExplicitBoundary);

            _isApplyingUndoRedo = true;
            try
            {
                _selectedEntry.Title = backupEntry.Title ?? "";
                _selectedEntry.Content = backupEntry.Content ?? "";
                _selectedEntry.Memo = backupEntry.Memo ?? "";
                _selectedEntry.Status = backupEntry.Status ?? _selectedEntry.Status;
                _selectedEntry.Priority = backupEntry.Priority ?? _selectedEntry.Priority;
                _selectedEntry.Touch();
                _isDirty = true;

                txtTitle.Text = _selectedEntry.Title;
                txtContent.Text = _selectedEntry.Content;
                txtMemo.Text = _selectedEntry.Memo;
                UpdateStatusButtonUI(_selectedEntry.Status);
                UpdatePriorityButtonUI(_selectedEntry.Priority);
                OlvWorkLog.RefreshObject(_selectedEntry);
                UpdateStatsHud();
            }
            finally
            {
                _isApplyingUndoRedo = false;
            }

            SaveData();
            ToastNotification.Show($"#{_selectedEntry.No} 항목을 직전 백업으로 복원했습니다.", "백업 복원 완료", ToastIcon.Success, 2500);
        }

        private void dtpDate_ValueChanged(object sender, EventArgs e)
        {
            if (_isBinding || _selectedEntry == null) return;
            _selectedEntry.Date = dtpDate.Value;
            _selectedEntry.Touch();
            _isDirty = true;
            ShowAutoSavingStatus();
            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void btnStatusToggle_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;
            _menuStatus.Show(btnStatusToggle, 0, btnStatusToggle.Height);
        }

        private void SetEntryStatus(string newStatus)
        {
            if (_selectedEntry == null) return;

            _selectedEntry.Status = newStatus;
            _selectedEntry.Touch();
            _isDirty = true;
            ShowAutoSavingStatus();
            UpdateStatusButtonUI(newStatus);

            OlvWorkLog.RefreshObject(_selectedEntry);
            UpdateStatsHud();
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void btnPriorityToggle_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;
            _menuPriority.Show(btnPriorityToggle, 0, btnPriorityToggle.Height);
        }

        private void SetEntryPriority(string newPriority)
        {
            if (_selectedEntry == null) return;

            _selectedEntry.Priority = newPriority;
            _selectedEntry.Touch();
            _isDirty = true;
            ShowAutoSavingStatus();
            UpdatePriorityButtonUI(newPriority);

            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void lblDetailNo_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null || _txtEditNo == null) return;
            _txtEditNo.Text = _selectedEntry.No.ToString();
            _txtEditNo.Visible = true;
            _txtEditNo.BringToFront();
            _txtEditNo.Focus();
            _txtEditNo.SelectAll();
        }

        private void CancelEditEntryNo()
        {
            if (_txtEditNo == null || !_txtEditNo.Visible) return;
            _cancelingEditNo = true;
            try
            {
                _txtEditNo.Visible = false;
                lblDetailNo.Invalidate();
            }
            finally
            {
                _cancelingEditNo = false;
            }
        }

        private void CommitEditEntryNo()
        {
            if (_cancelingEditNo || _txtEditNo == null || !_txtEditNo.Visible) return;
            string raw = _txtEditNo.Text.Trim();
            _txtEditNo.Visible = false;

            if (_selectedEntry == null) return;
            if (!int.TryParse(raw, out int newNo) || newNo <= 0)
            {
                lblDetailNo.Invalidate();
                return;
            }
            if (newNo == _selectedEntry.No)
            {
                lblDetailNo.Invalidate();
                return;
            }

            // 중복 번호 방지 (선택 유지 및 검색 정합성 보호)
            if (_items.Any(x => x != _selectedEntry && x.No == newNo))
            {
                MessageBox.Show($"이미 #{newNo} 번호를 사용 중인 업무가 있습니다.\r\n다른 번호를 입력해주세요.",
                    "번호 중복", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                lblDetailNo.Invalidate();
                return;
            }

            _selectedEntry.No = newNo;
            _selectedEntry.Touch();
            lblDetailNo.Text = $"#{newNo}";
            lblDetailNo.Invalidate();
            OlvWorkLog.RefreshObject(_selectedEntry);
            SaveData();
        }

        private void ShowAutoSavingStatus()
        {
            lblLastUpdated.Text = "● 저장 중...";
            lblLastUpdated.ForeColor = CurrentPalette.StatusIngText;
        }

        private void ShowAutoSaveFailedStatus()
        {
            lblLastUpdated.Text = "⚠ 저장 실패";
            lblLastUpdated.ForeColor = CurrentPalette.HighText;
            _toolTip.SetToolTip(lblLastUpdated, "파일 잠금 또는 디스크 오류로 저장에 실패했습니다. (Ctrl+S로 재시도)");
        }

        private void UpdateLastUpdatedText(DateTime dt)
        {
            lblLastUpdated.Text = $"✓ 자동 저장됨 ({dt:MM-dd HH:mm})";
            lblLastUpdated.ForeColor = CurrentPalette.TextMuted;
            _toolTip.SetToolTip(lblLastUpdated, $"마지막 자동 저장: {dt:yyyy-MM-dd HH:mm:ss} (Ctrl+S 즉시 저장 · 클릭: 직전 백업 복원)");
        }

        private void btnSaveEntry_Click(object sender, EventArgs e)
        {
            if (SaveData())
            {
                MessageBox.Show("업무 로그가 안전하게 저장되었습니다.", "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show("업무 로그 저장에 실패했습니다.\r\n파일이 다른 프로그램에서 열려 있거나 디스크 쓰기 권한이 부족할 수 있습니다.",
                    "저장 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDeleteEntry_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;

            var res = MessageBox.Show($"정말 [#{_selectedEntry.No} - {_selectedEntry.Title}] 항목을 삭제하시겠습니까?\n첨부된 스크린샷 이미지도 함께 정리됩니다.",
                "업무 삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            // 연결된 이미지 삭제
            if (_selectedEntry.ImagePaths != null && _selectedEntry.ImagePaths.Count > 0)
            {
                _repo.DeleteImages(_selectedEntry.ImagePaths);
            }

            _undoManager.RemoveEntry(_selectedEntry);
            _items.Remove(_selectedEntry);
            OlvWorkLog.RemoveObject(_selectedEntry);
            SaveData();
            UpdateStatsHud();

            if (OlvWorkLog.GetItemCount() > 0)
            {
                var next = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                OlvWorkLog.SelectObject(next);
                if (next != null) BindDetailView(next);
                else ClearDetailView();
            }
            else
            {
                ClearDetailView();
            }
        }

        private void btnAddNew_Click(object sender, EventArgs e)
        {
            // 새 업무 등록 시 현재 필터로 인해 새로 생성된 항목이 목록에서 가려지는 현상 원천 방지
            if (_quickFilter != "ALL")
            {
                _quickFilter = "ALL";
                UpdateQuickFilterButtonsUI();
            }
            if (!string.IsNullOrEmpty(txtSearch.Text))
            {
                txtSearch.Text = "";
            }

            var newEntry = _service.CreateNewEntry(_items);
            _items.Add(newEntry);
            SaveData();
            UpdateStatsHud();
            ApplyFilter();

            int newIdx = OlvWorkLog.IndexOf(newEntry);
            if (newIdx >= 0)
            {
                OlvWorkLog.SelectedIndex = newIdx;
            }
            else
            {
                OlvWorkLog.SelectObject(newEntry);
            }
            OlvWorkLog.EnsureModelVisible(newEntry);
            BindDetailView(newEntry);
            txtTitle.Focus();
            txtTitle.SelectAll();
        }

        // --- 스크린샷 & 고화질 딥 줌 뷰어 시스템 ---

        private void BuildThumbnailStrip()
        {
            // 기존 썸네일 컨트롤 안전 정리
            foreach (Control c in flowThumbnails.Controls)
            {
                if (c is Button btn && btn.Image != null)
                {
                    btn.Image.Dispose();
                }
                c.Dispose();
            }
            flowThumbnails.Controls.Clear();

            if (_selectedEntry == null || _selectedEntry.ImagePaths == null || _selectedEntry.ImagePaths.Count == 0)
            {
                lblImageTitle.Text = "📸 캡처 (0장)";
                _currentViewerImage?.Dispose();
                _currentViewerImage = null;
                zoomViewer.ClearImage();
                _currentImageIndex = -1;
                flowThumbnails.Visible = false;
                return;
            }

            int count = _selectedEntry.ImagePaths.Count;
            lblImageTitle.Text = $"📸 캡처 ({count}장)";
            flowThumbnails.Visible = (count > 1); // 1장 이하일 때는 하단 바 숨겨서 세로 높이 극대화


            for (int i = 0; i < count; i++)
            {
                int idx = i;
                string fileName = _selectedEntry.ImagePaths[i];
                string fullPath = _repo.GetFullImagePath(fileName);

                var p = CurrentPalette;
                var btnThumb = new Button
                {
                    Size = new Size(56, 40),
                    Margin = new Padding(2, 3, 5, 3),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = p.ButtonBg,
                    Cursor = Cursors.Hand,
                    Text = "",
                    ImageAlign = ContentAlignment.MiddleCenter
                };
                btnThumb.FlatAppearance.BorderSize = (i == 0) ? 2 : 1;
                btnThumb.FlatAppearance.BorderColor = (i == 0) ? p.Accent : p.ButtonBorder;

                if (File.Exists(fullPath))
                {
                    try
                    {
                        btnThumb.Image = WorkLogRepository.LoadValidatedThumbnail(fullPath, 52, 36);
                    }
                    catch (InvalidOperationException ex)
                    {
                        LogMessage($"[WorkLog] 썸네일 상한 초과 차단 '{fullPath}': {ex.Message}", Level.Warning);
                        btnThumb.Text = $"#{i + 1}";
                        btnThumb.ForeColor = p.HighText;
                        _toolTip.SetToolTip(btnThumb, ex.Message);
                    }
                    catch
                    {
                        btnThumb.Text = $"#{i + 1}";
                        btnThumb.ForeColor = p.TextSecondary;
                    }
                }
                else
                {
                    btnThumb.Text = $"#{i + 1}";
                    btnThumb.ForeColor = p.TextMuted;
                }

                btnThumb.Click += (s, e) => LoadImageToViewer(idx);
                flowThumbnails.Controls.Add(btnThumb);
            }

            // 기본으로 첫 번째 이미지 로드
            LoadImageToViewer(0);
        }

        private void LoadImageToViewer(int index)
        {
            if (_selectedEntry == null || _selectedEntry.ImagePaths == null || index < 0 || index >= _selectedEntry.ImagePaths.Count)
            {
                _currentViewerImage?.Dispose();
                _currentViewerImage = null;
                zoomViewer.ClearImage();
                _currentImageIndex = -1;
                return;
            }

            _currentImageIndex = index;
            string fileName = _selectedEntry.ImagePaths[index];
            string fullPath = _repo.GetFullImagePath(fileName);

            if (File.Exists(fullPath))
            {
                try
                {
                    _currentViewerImage?.Dispose();
                    _currentViewerImage = null;
                    // 파일 크기·픽셀 상한 검증 후 독립 Bitmap 생성 (파일 락 및 GDI 누수 방지)
                    _currentViewerImage = WorkLogRepository.LoadValidatedBitmap(fullPath);
                    zoomViewer.SetImage(_currentViewerImage, fullPath, autoFit: true);
                }
                catch (InvalidOperationException ex)
                {
                    _currentViewerImage = null;
                    zoomViewer.ClearImage();
                    LogMessage($"[WorkLog] 뷰어 이미지 상한 초과 차단 '{fullPath}': {ex.Message}", Level.Warning);
                    ToastNotification.Show($"{Path.GetFileName(fullPath)}: {ex.Message}", "이미지 크기 제한", ToastIcon.Warning);
                }
                catch (Exception ex)
                {
                    _currentViewerImage = null;
                    zoomViewer.ClearImage();
                    LogException(ex, Level.Error);
                }
            }
            else
            {
                zoomViewer.ClearImage();
            }

            // 썸네일 버튼 하이라이트 갱신 (테마 연동 2px Accent 테두리)
            var p = CurrentPalette;
            for (int i = 0; i < flowThumbnails.Controls.Count; i++)
            {
                if (flowThumbnails.Controls[i] is Button btn)
                {
                    btn.BackColor = p.ButtonBg;
                    btn.FlatAppearance.BorderSize = (i == index) ? 2 : 1;
                    btn.FlatAppearance.BorderColor = (i == index) ? p.Accent : p.ButtonBorder;
                }
            }
        }

        private async void PasteClipboardImage()
        {
            if (_selectedEntry == null)
            {
                MessageBox.Show("스크린샷을 첨부할 업무 항목을 먼저 선택해주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if ((DateTime.Now - _lastPasteTime).TotalMilliseconds < 800) return;
            _lastPasteTime = DateTime.Now;

            if (!Clipboard.ContainsImage() && !Clipboard.ContainsFileDropList())
            {
                MessageBox.Show("클립보드에 이미지가 없습니다.\r\n화면 캡처(Win+Shift+S 등) 또는 이미지 파일 복사(Ctrl+C) 후 다시 붙여넣어 주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Image clipImg = null;
                string blockedMessage = null;

                if (Clipboard.ContainsImage())
                {
                    clipImg = Clipboard.GetImage();
                    if (clipImg != null)
                    {
                        try
                        {
                            WorkLogRepository.ValidateImageDimensions(clipImg);
                        }
                        catch
                        {
                            clipImg.Dispose();
                            throw;
                        }
                    }
                }
                else if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList();
                    foreach (string f in files)
                    {
                        string ext = Path.GetExtension(f)?.ToLower();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                        {
                            try
                            {
                                clipImg = WorkLogRepository.LoadValidatedBitmap(f);
                                break;
                            }
                            catch (InvalidOperationException ex)
                            {
                                LogMessage($"[WorkLog] 클립보드 파일 상한 초과 차단 '{f}': {ex.Message}", Level.Warning);
                                if (blockedMessage == null)
                                    blockedMessage = $"{Path.GetFileName(f)}: {ex.Message}";
                            }
                            catch (Exception ex)
                            {
                                LogException(ex, Level.Error);
                            }
                        }
                    }
                }

                if (clipImg == null)
                {
                    if (blockedMessage != null)
                        MessageBox.Show(blockedMessage, "이미지 크기 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Bitmap safeBmp = new Bitmap(clipImg);
                clipImg.Dispose();

                int nextIndex = _selectedEntry.ImagePaths.Count + 1;
                string fileName = await _repo.SaveImageAsync(safeBmp, _selectedEntry.No, nextIndex);
                safeBmp.Dispose();

                if (fileName != null)
                {
                    _selectedEntry.ImagePaths.Add(fileName);
                    _selectedEntry.Touch();

                    OlvWorkLog.RefreshObject(_selectedEntry);
                    BuildThumbnailStrip();
                    // 방금 추가된 마지막 이미지로 전환
                    LoadImageToViewer(_selectedEntry.ImagePaths.Count - 1);
                    SaveData();
                }
            }
            catch (InvalidOperationException ex)
            {
                LogMessage($"[WorkLog] 클립보드 이미지 상한 초과 차단: {ex.Message}", Level.Warning);
                MessageBox.Show(ex.Message, "이미지 크기 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show("이미지 저장 중 오류가 발생했습니다: " + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnToggleText_Click(object sender, EventArgs e)
        {
            var p = CurrentPalette;
            splitDetail.Panel1Collapsed = !splitDetail.Panel1Collapsed;
            btnToggleText.Text = splitDetail.Panel1Collapsed ? "▼ 본문 펼치기" : "▲ 본문 접기";
            btnToggleText.ForeColor = splitDetail.Panel1Collapsed ? p.StatusIngText : p.Accent;
        }

        private void btnPasteImage_Click(object sender, EventArgs e) => PasteClipboardImage();

        private void btnActualSize_Click(object sender, EventArgs e) => zoomViewer.ZoomToActualSize();

        private void btnFitScreen_Click(object sender, EventArgs e) => zoomViewer.FitToScreen();

        private void btnPopout_Click(object sender, EventArgs e)
        {
            if (_currentViewerImage == null || zoomViewer.CurrentImage == null)
            {
                MessageBox.Show("팝아웃할 스크린샷이 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string title = _selectedEntry != null ? $"[#{_selectedEntry.No}] {_selectedEntry.Title}" : "";
            var popup = new WorkLogImagePopupForm(_currentViewerImage, zoomViewer.CurrentFilePath, title);
            popup.Show(this);
        }

        private void btnCopyImage_Click(object sender, EventArgs e) => zoomViewer.CopyToClipboard();

        private void btnOpenExternal_Click(object sender, EventArgs e) => zoomViewer.OpenInExternalViewer();

        private void btnDeleteImage_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null || _currentImageIndex < 0 || _currentImageIndex >= _selectedEntry.ImagePaths.Count)
                return;

            string fileName = _selectedEntry.ImagePaths[_currentImageIndex];
            var res = MessageBox.Show($"현재 스크린샷 ({fileName})을 삭제하시겠습니까?", "스크린샷 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            _repo.DeleteImages(new List<string> { fileName });
            _selectedEntry.ImagePaths.RemoveAt(_currentImageIndex);
            _selectedEntry.Touch();

            OlvWorkLog.RefreshObject(_selectedEntry);
            BuildThumbnailStrip();
            SaveData();
        }

        // --- 1-Click 일일 업무 보고서 생성기 ---

        private void btnDailyReport_Click(object sender, EventArgs e)
        {
            string report = _service.GenerateDailyReport(_items);
            Clipboard.SetText(report);
            MessageBox.Show("오늘의 일일 업무 보고서가 클립보드에 복사되었습니다!\r\n\r\n메신저(Slack, Teams, 잔디)나 메일에 바로 [Ctrl+V] 하세요.",
                "보고서 복사 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
