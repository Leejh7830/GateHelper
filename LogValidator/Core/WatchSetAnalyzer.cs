using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.Core
{
    /// <summary>
    /// [이상 탐지 1차] 체크된 시나리오 스텝 패턴에서 Watch-Set을 자동 수집하고,
    /// 감시 집합 내 비기대 신호(순서 역전/스텝 점프) + 기존 엔진의 FAILED/TIMEOUT/INCOMPLETE를
    /// 통합 산출하는 순수 비-UI 분석기.
    /// </summary>
    public sealed class WatchSetAnalyzer
    {
        private readonly LogValidatorEngine _engine = new LogValidatorEngine();

        public ValidationRunResult Analyze(
            List<RawLogModel> rawLogs,
            List<ScenarioEvaluator> evaluators,
            CancellationToken cancellationToken = default)
        {
            var result = new ValidationRunResult
            {
                Evaluators = evaluators ?? new List<ScenarioEvaluator>()
            };

            if (result.Evaluators.Count == 0)
                return result;

            // 1. 기존 검증 엔진 실행 (기존 32개 케이스와 100% 동일 판정 보장)
            _engine.Validate(rawLogs, result.Evaluators, cancellationToken);

            // 2. 기존 엔진 결과에서 KPI 집계 및 FAILED / TIMEOUT / INCOMPLETE 항목 수집
            var lineTimeLookup = BuildLineLookup(rawLogs);
            var anomalies = new List<AnomalyReportItem>();

            foreach (var eval in result.Evaluators)
            {
                foreach (var rep in eval.StepReports)
                {
                    if (rep.StepStatus == ValidatorConstants.STATUS_SUCCESS)
                    {
                        result.TotalPassedCycles++;
                    }
                    else if (rep.StepStatus == ValidatorConstants.STATUS_INCOMPLETE)
                    {
                        result.TotalIncompleteCycles++;
                        anomalies.Add(CreateFromStepReport(eval.ScenarioName, rep, AnomalyCategory.Incomplete, lineTimeLookup));
                    }
                    else
                    {
                        result.TotalFailedCycles++;
                        bool isTimeout = rep.StepMessage != null && rep.StepMessage.StartsWith("[TIMEOUT]", StringComparison.OrdinalIgnoreCase);
                        anomalies.Add(CreateFromStepReport(
                            eval.ScenarioName,
                            rep,
                            isTimeout ? AnomalyCategory.Timeout : AnomalyCategory.AckMissing,
                            lineTimeLookup));
                    }
                }
            }

            // 3. Watch-Set 비기대 신호 스캔 (로그 1줄당 1회 판정 -> SYSTEM 중복 보고 원천 차단)
            if (rawLogs != null && rawLogs.Count > 0)
            {
                var unexpected = ScanWatchSetUnexpectedSignals(rawLogs, result.Evaluators, cancellationToken);
                result.UnexpectedSignalCount = unexpected.Count;
                anomalies.AddRange(unexpected);
            }

            // 4. 정렬: 실제 이상(UNEXPECTED/TIMEOUT/FAILED) 최상단 -> 시간·줄번호순, 경계(INCOMPLETE)는 하단
            result.Anomalies = anomalies
                .OrderBy(a => a.IsBoundary ? 1 : 0)
                .ThenBy(a => a.LogTime)
                .ThenBy(a => a.LineNo)
                .ToList();

            return result;
        }

        private static List<AnomalyReportItem> ScanWatchSetUnexpectedSignals(
            List<RawLogModel> rawLogs,
            List<ScenarioEvaluator> evaluators,
            CancellationToken cancellationToken)
        {
            var findings = new List<AnomalyReportItem>();
            var trackers = new List<ScenarioShadowTracker>();

            foreach (var eval in evaluators)
            {
                if (eval.Steps == null || eval.Steps.Count == 0) continue;
                trackers.Add(new ScenarioShadowTracker(eval));
            }

            if (trackers.Count == 0) return findings;

            int processed = 0;
            foreach (var log in rawLogs)
            {
                if ((++processed & 0xFF) == 0)
                    cancellationToken.ThrowIfCancellationRequested();

                if (log == null || string.IsNullOrEmpty(log.LogMessage)) continue;

                string unitKey = string.IsNullOrWhiteSpace(log.UnitID)
                    ? ValidatorConstants.UNIT_SYSTEM
                    : log.UnitID.Trim().ToUpperInvariant();

                // Pass A: 모든 시나리오에 대해 정상 기대 스텝(또는 신규 사이클 시작)으로 소비되는지 검사·전진
                bool consumedByAnyScenario = false;
                var watchMatchedTrackers = new List<(ScenarioShadowTracker Tracker, int MatchedStepIdx)>();

                foreach (var tracker in trackers)
                {
                    int matchedWatchIdx = tracker.FindWatchSetMatchIndex(log.LogMessage);
                    if (matchedWatchIdx < 0) continue;

                    watchMatchedTrackers.Add((tracker, matchedWatchIdx));
                    if (tracker.TryConsume(unitKey, log.LogMessage, matchedWatchIdx))
                    {
                        consumedByAnyScenario = true;
                    }
                }

                // Pass B: 어느 시나리오도 정상적으로 소비하지 못했는데, 감시 집합(Watch-Set)에 속한 신호라면 비기대 신호!
                // 로그 1줄당 1회만 판정하므로 SYSTEM 로그가 N개 컨텍스트에 N번 중복 보고되지 않음
                if (!consumedByAnyScenario && watchMatchedTrackers.Count > 0)
                {
                    // 우선순위 1: 현재 진행 중(InCycle)인 시나리오의 Watch-Set에 속한 비기대 신호
                    bool reportedForThisLine = false;
                    foreach (var pair in watchMatchedTrackers)
                    {
                        var tracker = pair.Tracker;
                        var unitState = tracker.GetExistingState(unitKey);
                        if (unitState != null && unitState.InCycle)
                        {
                            if (!unitState.SuppressedForCurrentCycle)
                            {
                                string expected = tracker.FormatExpectedSignals(unitState);
                                string actualStepName = tracker.Steps[pair.MatchedStepIdx].EventName;
                                findings.Add(new AnomalyReportItem
                                {
                                    Category = AnomalyCategory.UnexpectedSignal,
                                    ScenarioName = tracker.ScenarioName,
                                    UnitId = unitKey,
                                    LogTime = log.LogTime,
                                    StepInfo = $"Expected: {expected}",
                                    ExpectedSignals = expected,
                                    ActualMessage = log.LogMessage,
                                    SummaryMessage = $"[UNEXPECTED] 기대: [{expected}] / 실제: {actualStepName} ({log.LogMessage})",
                                    LineNo = log.LineNo,
                                    SourceFileName = log.SourceFileName,
                                    MatchedLineNumbers = new List<(int, string)> { (log.LineNo, log.SourceFileName) }
                                });
                                // 연쇄 중복 억제: 같은 사이클이 재시작/완료될 때까지 후속 비기대 경고 억제
                                unitState.SuppressedForCurrentCycle = true;
                            }
                            reportedForThisLine = true;
                            break;
                        }
                    }

                    // 우선순위 2: 사이클 미시작 상태에서 내부 스텝(Step > 0)이 단독 등장한 경우
                    // 단, 시작 경계 오탐을 막기 위해 해당 유닛에서 이미 사이클을 1회 이상 본 뒤거나,
                    // 종료/리셋 성격(: OFF, : 0)이 아닌 활성 신호일 때만 보고
                    if (!reportedForThisLine)
                    {
                        var firstHit = watchMatchedTrackers[0];
                        var tracker = firstHit.Tracker;
                        var unitState = tracker.GetOrCreateState(unitKey);
                        bool isBoundaryResetSignal = IsLikelyResetOrOffSignal(log.LogMessage);

                        if ((unitState.HasSeenCycle || !isBoundaryResetSignal) && !unitState.SuppressedWhileIdle)
                        {
                            string expectedStart = tracker.FormatStartSignals();
                            string actualStepName = tracker.Steps[firstHit.MatchedStepIdx].EventName;
                            findings.Add(new AnomalyReportItem
                            {
                                Category = AnomalyCategory.UnexpectedSignal,
                                ScenarioName = tracker.ScenarioName,
                                UnitId = unitKey,
                                LogTime = log.LogTime,
                                StepInfo = $"Expected: {expectedStart}",
                                ExpectedSignals = expectedStart,
                                ActualMessage = log.LogMessage,
                                SummaryMessage = $"[UNEXPECTED] 사이클 시작 없이 수신 — 기대: [{expectedStart}] / 실제: {actualStepName}",
                                LineNo = log.LineNo,
                                SourceFileName = log.SourceFileName,
                                MatchedLineNumbers = new List<(int, string)> { (log.LineNo, log.SourceFileName) }
                            });
                            unitState.SuppressedWhileIdle = true;
                        }
                    }
                }
            }

            return findings;
        }

        private static bool IsLikelyResetOrOffSignal(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return false;
            string trimmed = msg.TrimEnd();
            return trimmed.EndsWith(": OFF", StringComparison.OrdinalIgnoreCase)
                || trimmed.EndsWith(": 0", StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<(int, string), RawLogModel> BuildLineLookup(List<RawLogModel> rawLogs)
        {
            var dict = new Dictionary<(int, string), RawLogModel>();
            if (rawLogs == null) return dict;
            foreach (var log in rawLogs)
            {
                if (log == null) continue;
                var key = (log.LineNo, log.SourceFileName);
                if (!dict.ContainsKey(key))
                    dict[key] = log;
            }
            return dict;
        }

        private static AnomalyReportItem CreateFromStepReport(
            string scenarioName,
            StepValidationReport rep,
            AnomalyCategory category,
            Dictionary<(int, string), RawLogModel> lineLookup)
        {
            DateTime logTime = DateTime.MinValue;
            string unitId = ValidatorConstants.UNIT_SYSTEM;
            string actualMsg = string.Empty;

            if (lineLookup.TryGetValue((rep.StartLineNo, rep.StartSourceFileName), out var startLog))
            {
                logTime = startLog.LogTime;
                unitId = startLog.UnitID;
                actualMsg = startLog.LogMessage;
            }

            return new AnomalyReportItem
            {
                Category = category,
                ScenarioName = scenarioName,
                UnitId = unitId,
                LogTime = logTime,
                StepInfo = rep.StepProgress,
                ExpectedSignals = string.Empty,
                ActualMessage = actualMsg,
                SummaryMessage = rep.StepMessage,
                LineNo = rep.StartLineNo,
                SourceFileName = rep.StartSourceFileName,
                MatchedLineNumbers = new List<(int, string)>(rep.MatchedLineNumbers ?? new List<(int, string)>())
            };
        }

        private sealed class ScenarioShadowTracker
        {
            public string ScenarioName { get; }
            public List<ScenarioStepModel> Steps { get; }
            private readonly Regex[] _regexes;
            private readonly Dictionary<string, ShadowUnitState> _states = new Dictionary<string, ShadowUnitState>(StringComparer.OrdinalIgnoreCase);

            public ScenarioShadowTracker(ScenarioEvaluator eval)
            {
                ScenarioName = eval.ScenarioName;
                Steps = eval.Steps;
                _regexes = new Regex[Steps.Count];
                for (int i = 0; i < Steps.Count; i++)
                {
                    _regexes[i] = LogPatternMatcher.BuildRegex(Steps[i]?.MaskingPattern);
                }
            }

            public int FindWatchSetMatchIndex(string logMessage)
            {
                for (int i = 0; i < _regexes.Length; i++)
                {
                    if (LogPatternMatcher.IsMatch(_regexes[i], logMessage))
                        return i;
                }
                return -1;
            }

            public ShadowUnitState GetExistingState(string unitKey)
            {
                if (_states.TryGetValue(unitKey, out var st)) return st;
                // SYSTEM 로그인 경우 진행 중인 설비 상태 중 하나를 대표로 참조
                if (string.Equals(unitKey, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase))
                {
                    return _states.Values.FirstOrDefault(v => v.InCycle);
                }
                return null;
            }

            public ShadowUnitState GetOrCreateState(string unitKey)
            {
                if (!_states.TryGetValue(unitKey, out var st))
                {
                    st = new ShadowUnitState();
                    _states[unitKey] = st;
                }
                return st;
            }

            public bool TryConsume(string unitKey, string logMessage, int anyMatchedIdx)
            {
                // SYSTEM 로그가 진행 중인 비-SYSTEM 컨텍스트들을 전진시킬 수 있음
                if (string.Equals(unitKey, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase))
                {
                    bool consumed = false;
                    foreach (var kv in _states)
                    {
                        if (!string.Equals(kv.Key, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase) && kv.Value.InCycle)
                        {
                            if (TryAdvanceState(kv.Value, logMessage))
                                consumed = true;
                        }
                    }
                    if (consumed) return true;
                }

                var state = GetOrCreateState(unitKey);
                if (state.InCycle)
                {
                    if (TryAdvanceState(state, logMessage))
                        return true;

                    // 재시작(첫 스텝 재등장)이면 새 사이클로 리셋 소비
                    if (MatchesStartStep(logMessage))
                    {
                        ResetToCycleStart(state, logMessage);
                        return true;
                    }
                    return false;
                }

                // 미시작 상태: 첫 스텝(또는 첫 그룹) 매칭 시 시작
                if (MatchesStartStep(logMessage))
                {
                    ResetToCycleStart(state, logMessage);
                    return true;
                }

                return false;
            }

            private bool TryAdvanceState(ShadowUnitState state, string logMessage)
            {
                if (state.ActiveGroupId > 0)
                {
                    for (int i = 0; i < state.PendingGroupIndices.Count; i++)
                    {
                        int idx = state.PendingGroupIndices[i];
                        if (LogPatternMatcher.IsMatch(_regexes[idx], logMessage))
                        {
                            state.PendingGroupIndices.RemoveAt(i);
                            bool done = state.ActiveGroupType == ValidatorConstants.GROUP_OR || state.PendingGroupIndices.Count == 0;
                            if (done)
                            {
                                int nextIdx = state.ActiveGroupLastIndex + 1;
                                state.ClearGroup();
                                state.CurrentStepIndex = nextIdx;
                                EnterNextOrComplete(state);
                            }
                            return true;
                        }
                    }
                    return false;
                }

                int scan = state.CurrentStepIndex;
                while (scan < Steps.Count && Steps[scan].IsOptional && Steps[scan].GroupId <= 0)
                {
                    if (LogPatternMatcher.IsMatch(_regexes[scan], logMessage))
                    {
                        state.CurrentStepIndex = scan + 1;
                        EnterNextOrComplete(state);
                        return true;
                    }
                    scan++;
                }

                if (scan < Steps.Count)
                {
                    if (Steps[scan].GroupId > 0)
                    {
                        int endIdx = GetContiguousGroupEnd(scan);
                        for (int i = scan; i <= endIdx; i++)
                        {
                            if (LogPatternMatcher.IsMatch(_regexes[i], logMessage))
                            {
                                EnterGroupWithFirstMatch(state, scan, endIdx, i);
                                return true;
                            }
                        }
                    }
                    else if (LogPatternMatcher.IsMatch(_regexes[scan], logMessage))
                    {
                        state.CurrentStepIndex = scan + 1;
                        EnterNextOrComplete(state);
                        return true;
                    }
                }

                return false;
            }

            private bool MatchesStartStep(string logMessage)
            {
                if (Steps.Count == 0) return false;
                if (Steps[0].GroupId > 0)
                {
                    int endIdx = GetContiguousGroupEnd(0);
                    for (int i = 0; i <= endIdx; i++)
                    {
                        if (LogPatternMatcher.IsMatch(_regexes[i], logMessage))
                            return true;
                    }
                    return false;
                }
                return LogPatternMatcher.IsMatch(_regexes[0], logMessage);
            }

            private void ResetToCycleStart(ShadowUnitState state, string logMessage)
            {
                state.InCycle = true;
                state.HasSeenCycle = true;
                state.SuppressedForCurrentCycle = false;
                state.SuppressedWhileIdle = false;
                state.ClearGroup();

                if (Steps[0].GroupId > 0)
                {
                    int endIdx = GetContiguousGroupEnd(0);
                    int matchedIdx = 0;
                    for (int i = 0; i <= endIdx; i++)
                    {
                        if (LogPatternMatcher.IsMatch(_regexes[i], logMessage)) { matchedIdx = i; break; }
                    }
                    EnterGroupWithFirstMatch(state, 0, endIdx, matchedIdx);
                }
                else
                {
                    state.CurrentStepIndex = 1;
                    EnterNextOrComplete(state);
                }
            }

            private void EnterGroupWithFirstMatch(ShadowUnitState state, int startIdx, int endIdx, int matchedIdx)
            {
                string gType = string.Equals(Steps[startIdx].GroupType, ValidatorConstants.GROUP_OR, StringComparison.OrdinalIgnoreCase)
                    ? ValidatorConstants.GROUP_OR
                    : ValidatorConstants.GROUP_AND;

                if (gType == ValidatorConstants.GROUP_OR || startIdx == endIdx)
                {
                    state.ClearGroup();
                    state.CurrentStepIndex = endIdx + 1;
                    EnterNextOrComplete(state);
                    return;
                }

                state.ActiveGroupId = Steps[startIdx].GroupId;
                state.ActiveGroupType = gType;
                state.ActiveGroupLastIndex = endIdx;
                state.CurrentStepIndex = startIdx;
                state.PendingGroupIndices.Clear();
                for (int i = startIdx; i <= endIdx; i++)
                {
                    if (i != matchedIdx) state.PendingGroupIndices.Add(i);
                }
                if (state.PendingGroupIndices.Count == 0)
                {
                    state.ClearGroup();
                    state.CurrentStepIndex = endIdx + 1;
                    EnterNextOrComplete(state);
                }
            }

            private void EnterNextOrComplete(ShadowUnitState state)
            {
                if (state.CurrentStepIndex >= Steps.Count)
                {
                    state.InCycle = false;
                    state.CurrentStepIndex = 0;
                    state.SuppressedForCurrentCycle = false;
                    state.ClearGroup();
                    return;
                }

                if (Steps[state.CurrentStepIndex].GroupId > 0)
                {
                    int startIdx = state.CurrentStepIndex;
                    int endIdx = GetContiguousGroupEnd(startIdx);
                    state.ActiveGroupId = Steps[startIdx].GroupId;
                    state.ActiveGroupType = string.Equals(Steps[startIdx].GroupType, ValidatorConstants.GROUP_OR, StringComparison.OrdinalIgnoreCase)
                        ? ValidatorConstants.GROUP_OR
                        : ValidatorConstants.GROUP_AND;
                    state.ActiveGroupLastIndex = endIdx;
                    state.PendingGroupIndices.Clear();
                    for (int i = startIdx; i <= endIdx; i++)
                        state.PendingGroupIndices.Add(i);
                }
            }

            public string FormatExpectedSignals(ShadowUnitState state)
            {
                var names = new List<string>();
                if (state.ActiveGroupId > 0)
                {
                    foreach (int idx in state.PendingGroupIndices)
                        names.Add(Steps[idx].EventName);
                }
                else
                {
                    int scan = state.CurrentStepIndex;
                    while (scan < Steps.Count && Steps[scan].IsOptional && Steps[scan].GroupId <= 0)
                    {
                        names.Add(Steps[scan].EventName + "(Opt)");
                        scan++;
                    }
                    if (scan < Steps.Count)
                    {
                        if (Steps[scan].GroupId > 0)
                        {
                            int endIdx = GetContiguousGroupEnd(scan);
                            for (int i = scan; i <= endIdx; i++)
                                names.Add(Steps[i].EventName);
                        }
                        else
                        {
                            names.Add(Steps[scan].EventName);
                        }
                    }
                }
                return string.Join(" | ", names.Distinct());
            }

            public string FormatStartSignals()
            {
                if (Steps.Count == 0) return string.Empty;
                if (Steps[0].GroupId > 0)
                {
                    int endIdx = GetContiguousGroupEnd(0);
                    return string.Join(" | ", Enumerable.Range(0, endIdx + 1).Select(i => Steps[i].EventName));
                }
                return Steps[0].EventName;
            }

            private int GetContiguousGroupEnd(int startIdx)
            {
                int gid = Steps[startIdx].GroupId;
                int end = startIdx;
                while (end + 1 < Steps.Count && Steps[end + 1].GroupId == gid) end++;
                return end;
            }
        }

        private sealed class ShadowUnitState
        {
            public bool InCycle { get; set; }
            public bool HasSeenCycle { get; set; }
            public int CurrentStepIndex { get; set; }
            public int ActiveGroupId { get; set; }
            public string ActiveGroupType { get; set; } = ValidatorConstants.GROUP_AND;
            public int ActiveGroupLastIndex { get; set; } = -1;
            public List<int> PendingGroupIndices { get; } = new List<int>();
            public bool SuppressedForCurrentCycle { get; set; }
            public bool SuppressedWhileIdle { get; set; }

            public void ClearGroup()
            {
                ActiveGroupId = 0;
                ActiveGroupType = ValidatorConstants.GROUP_AND;
                ActiveGroupLastIndex = -1;
                PendingGroupIndices.Clear();
            }
        }
    }
}
