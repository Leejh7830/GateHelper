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
        private readonly PortLifecycleAnalyzer _portLifecycleAnalyzer = new PortLifecycleAnalyzer();

        public ValidationRunResult Analyze(
            List<RawLogModel> rawLogs,
            List<ScenarioEvaluator> evaluators,
            CancellationToken cancellationToken = default,
            LogValidatorRuleConfig ruleConfig = null)
        {
            var result = new ValidationRunResult
            {
                Evaluators = evaluators ?? new List<ScenarioEvaluator>()
            };

            // [Y3] 파싱/식별 침묵 실패 진단 카운터 집계
            if (rawLogs != null)
            {
                result.TotalLogCount = rawLogs.Count;
                for (int i = 0; i < rawLogs.Count; i++)
                {
                    var log = rawLogs[i];
                    if (log == null) continue;
                    if (!log.HasValidTimestamp) result.TimestampFallbackCount++;
                    if (string.IsNullOrWhiteSpace(log.UnitID) ||
                        string.Equals(log.UnitID, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase))
                    {
                        result.UnidentifiedUnitCount++;
                    }
                }
            }

            var effectiveRules = ruleConfig ?? LogValidatorRuleConfig.CreateDefault();
            var anomalies = new List<AnomalyReportItem>();

            if (result.Evaluators.Count > 0)
            {
                // 1. 기존 검증 엔진 실행 (기존 32개 케이스와 100% 동일 판정 보장)
                _engine.Validate(rawLogs, result.Evaluators, cancellationToken);

                // 2. 기존 엔진 결과에서 KPI 집계 및 FAILED / TIMEOUT / INCOMPLETE 항목 수집
                var lineTimeLookup = BuildLineLookup(rawLogs);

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
                    var idleResetRegexes = CompileIdleResetPatterns(effectiveRules.IdleResetPatterns);
                    var watchFindings = ScanWatchSetUnexpectedSignals(rawLogs, result.Evaluators, idleResetRegexes, cancellationToken);
                    result.UnexpectedSignalCount = watchFindings.Count(a => a.Category == AnomalyCategory.UnexpectedSignal);
                    result.TotalIncompleteCycles += watchFindings.Count(a => a.Category == AnomalyCategory.Incomplete);
                    anomalies.AddRange(watchFindings);
                }
            }

            // 4. [이상 탐지 2차 / Y2] 선언 기반 포트 방향 위반 탐지 및 분리 재고 집계 (규칙 미선언 시 무부하 패스)
            if (rawLogs != null && rawLogs.Count > 0 && effectiveRules.HasPortLifecycleRules)
            {
                var (invSummary, dirViolations) = _portLifecycleAnalyzer.Analyze(rawLogs, effectiveRules, cancellationToken);
                result.Inventory = invSummary;
                result.DirectionViolationCount = dirViolations.Count;
                anomalies.AddRange(dirViolations);
            }

            // 5. 정렬: 실제 이상(UNEXPECTED/DIRECTION/TIMEOUT/FAILED) 최상단 -> 시간·줄번호순, 경계(INCOMPLETE)는 하단
            result.Anomalies = anomalies
                .OrderBy(a => a.IsBoundary ? 1 : 0)
                .ThenBy(a => a.LogTime)
                .ThenBy(a => a.LineNo)
                .ToList();

            return result;
        }

        private static List<Regex> CompileIdleResetPatterns(List<string> patterns)
        {
            var list = new List<Regex>();
            if (patterns == null) return list;
            foreach (var p in patterns)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                var rx = LogPatternMatcher.BuildRegex(p.Trim());
                if (rx != null) list.Add(rx);
            }
            return list;
        }

        private static List<AnomalyReportItem> ScanWatchSetUnexpectedSignals(
            List<RawLogModel> rawLogs,
            List<ScenarioEvaluator> evaluators,
            List<Regex> idleResetRegexes,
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
                    if (tracker.TryConsume(unitKey, log.LogMessage, log.LogTime, matchedWatchIdx))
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
                                    ActualStepName = actualStepName,
                                    ActualMessage = log.LogMessage,
                                    SummaryMessage = $"[UNEXPECTED] 기대: [{expected}] / 실제: {actualStepName}",
                                    LineNo = log.LineNo,
                                    SourceFileName = log.SourceFileName,
                                    MatchedLineNumbers = new List<(int, string)> { (log.LineNo, log.SourceFileName) }
                                });
                                // 연쇄 중복 억제: 같은 사이클이 재시작/완료/타임아웃될 때까지 후속 비기대 경고 억제
                                unitState.SuppressedForCurrentCycle = true;
                            }
                            reportedForThisLine = true;
                            break;
                        }
                    }

                    // 우선순위 2: 사이클 미시작(유휴) 상태에서 내부 스텝(Step > 0)이 단독 등장한 경우
                    // [Y1] 스텝 선언(IsIdleReset=true) 또는 선언된 IdleResetPatterns에 매칭되는 유휴 리셋 신호는 상시 무시
                    // [X3] 첫 사이클 전 활성 내부 스텝은 시작 경계 조각(Incomplete)으로 분리, 사이클 이후에는 UNEXPECTED
                    // [X8] 첫 매칭 시나리오만 보지 않고 전체 후보를 순회 (실제 이상 우선, 경계 조각 차선)
                    if (!reportedForThisLine && !IsDeclaredIdleReset(watchMatchedTrackers, log.LogMessage, idleResetRegexes))
                    {
                        (ScenarioShadowTracker Tracker, ShadowUnitState State, int MatchedStepIdx)? realAnomalyCandidate = null;
                        (ScenarioShadowTracker Tracker, ShadowUnitState State, int MatchedStepIdx)? boundaryCandidate = null;

                        foreach (var pair in watchMatchedTrackers)
                        {
                            var tracker = pair.Tracker;
                            var unitState = tracker.GetOrCreateState(unitKey);
                            if (unitState.SuppressedWhileIdle) continue;

                            if (unitState.HasSeenCycle)
                            {
                                realAnomalyCandidate = (tracker, unitState, pair.MatchedStepIdx);
                                break;
                            }
                            if (!boundaryCandidate.HasValue)
                            {
                                boundaryCandidate = (tracker, unitState, pair.MatchedStepIdx);
                            }
                        }

                        if (realAnomalyCandidate.HasValue)
                        {
                            var hit = realAnomalyCandidate.Value;
                            string expectedStart = hit.Tracker.FormatStartSignals();
                            string actualStepName = hit.Tracker.Steps[hit.MatchedStepIdx].EventName;
                            findings.Add(new AnomalyReportItem
                            {
                                Category = AnomalyCategory.UnexpectedSignal,
                                ScenarioName = hit.Tracker.ScenarioName,
                                UnitId = unitKey,
                                LogTime = log.LogTime,
                                StepInfo = $"Expected: {expectedStart}",
                                ExpectedSignals = expectedStart,
                                ActualStepName = actualStepName,
                                ActualMessage = log.LogMessage,
                                SummaryMessage = $"[UNEXPECTED] 사이클 시작 없이 수신 — 기대: [{expectedStart}] / 실제: {actualStepName}",
                                LineNo = log.LineNo,
                                SourceFileName = log.SourceFileName,
                                MatchedLineNumbers = new List<(int, string)> { (log.LineNo, log.SourceFileName) }
                            });
                            hit.State.SuppressedWhileIdle = true;
                        }
                        else if (boundaryCandidate.HasValue)
                        {
                            var hit = boundaryCandidate.Value;
                            string expectedStart = hit.Tracker.FormatStartSignals();
                            string actualStepName = hit.Tracker.Steps[hit.MatchedStepIdx].EventName;
                            findings.Add(new AnomalyReportItem
                            {
                                Category = AnomalyCategory.Incomplete,
                                ScenarioName = hit.Tracker.ScenarioName,
                                UnitId = unitKey,
                                LogTime = log.LogTime,
                                StepInfo = "Start Boundary",
                                ExpectedSignals = expectedStart,
                                ActualStepName = actualStepName,
                                ActualMessage = log.LogMessage,
                                SummaryMessage = $"[BOUNDARY] 로그 시작 경계 조각 — 선행 시작 없이 수신: {actualStepName}",
                                LineNo = log.LineNo,
                                SourceFileName = log.SourceFileName,
                                MatchedLineNumbers = new List<(int, string)> { (log.LineNo, log.SourceFileName) }
                            });
                            hit.State.SuppressedWhileIdle = true;
                        }
                    }
                }
            }

            return findings;
        }

        /// <summary>
        /// [Y1] 하드코딩된 접미사 대신 스텝의 IsIdleReset 선언 또는 LogValidatorRuleConfig.IdleResetPatterns 선언으로
        /// 유휴 리셋 신호 여부를 판정합니다.
        /// </summary>
        private static bool IsDeclaredIdleReset(
            List<(ScenarioShadowTracker Tracker, int MatchedStepIdx)> matchedTrackers,
            string logMessage,
            List<Regex> idleResetRegexes)
        {
            for (int i = 0; i < matchedTrackers.Count; i++)
            {
                var pair = matchedTrackers[i];
                if (pair.MatchedStepIdx >= 0 &&
                    pair.MatchedStepIdx < pair.Tracker.Steps.Count &&
                    pair.Tracker.Steps[pair.MatchedStepIdx].IsIdleReset)
                {
                    return true;
                }
            }

            if (idleResetRegexes != null)
            {
                for (int i = 0; i < idleResetRegexes.Count; i++)
                {
                    if (LogPatternMatcher.IsMatch(idleResetRegexes[i], logMessage))
                        return true;
                }
            }

            return false;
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

            // [X4] FAILED/TIMEOUT/INCOMPLETE는 사이클 시작점이 아닌 마지막 도달 지점(실패 직전 스텝)을 기준 줄·시각으로 사용
            int focusLineNo = rep.StartLineNo;
            string focusSourceFile = rep.StartSourceFileName;
            if (rep.MatchedLineNumbers != null && rep.MatchedLineNumbers.Count > 0)
            {
                var last = rep.MatchedLineNumbers[rep.MatchedLineNumbers.Count - 1];
                if (last.LineNo > 0)
                {
                    focusLineNo = last.LineNo;
                    focusSourceFile = last.SourceFileName;
                }
            }

            if (lineLookup.TryGetValue((focusLineNo, focusSourceFile), out var focusLog))
            {
                logTime = focusLog.LogTime;
                unitId = focusLog.UnitID;
                actualMsg = focusLog.LogMessage;
            }
            if ((string.IsNullOrWhiteSpace(unitId) || unitId == ValidatorConstants.UNIT_SYSTEM) &&
                lineLookup.TryGetValue((rep.StartLineNo, rep.StartSourceFileName), out var startLog))
            {
                if (!string.IsNullOrWhiteSpace(startLog.UnitID) && startLog.UnitID != ValidatorConstants.UNIT_SYSTEM)
                    unitId = startLog.UnitID;
                if (logTime == DateTime.MinValue)
                    logTime = startLog.LogTime;
                if (string.IsNullOrEmpty(actualMsg))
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
                LineNo = focusLineNo,
                SourceFileName = focusSourceFile,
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
                if (_states.TryGetValue(unitKey, out var st) && st.InCycle) return st;
                // SYSTEM 로그인 경우 진행 중인 설비 상태 중 하나를 대표로 참조
                if (string.Equals(unitKey, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase))
                {
                    return _states.Values.FirstOrDefault(v => v.InCycle);
                }
                return st;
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

            public bool TryConsume(string unitKey, string logMessage, DateTime logTime, int anyMatchedIdx)
            {
                bool isSystem = string.Equals(unitKey, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase);

                // SYSTEM 로그가 진행 중인 비-SYSTEM 컨텍스트들을 전진시킬 수 있음
                if (isSystem)
                {
                    bool consumed = false;
                    foreach (var kv in _states)
                    {
                        if (!string.Equals(kv.Key, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase) && kv.Value.InCycle)
                        {
                            // [X6] 타임아웃 초과 시 그림자 사이클 종료 + 연쇄 억제 해제
                            CheckAndExpireTimeout(kv.Value, logTime);
                            if (kv.Value.InCycle && TryAdvanceState(kv.Value, logMessage, logTime))
                                consumed = true;
                        }
                    }
                    if (consumed) return true;
                }

                var state = GetOrCreateState(unitKey);

                // [X7] SYSTEM 로그로 시작된 사이클이 있을 때 첫 설비 로그가 다음 스텝을 전진시키면 해당 유닛으로 이관(Adopt)
                if (!isSystem && !state.InCycle &&
                    _states.TryGetValue(ValidatorConstants.UNIT_SYSTEM, out var sysState) &&
                    sysState.InCycle)
                {
                    CheckAndExpireTimeout(sysState, logTime);
                    if (sysState.InCycle && WouldAdvanceState(sysState, logMessage))
                    {
                        state.AdoptFrom(sysState);
                        _states.Remove(ValidatorConstants.UNIT_SYSTEM);
                    }
                }

                if (state.InCycle)
                {
                    // [X6] 엔진(CheckAndHandleTimeout)과 동일하게 타임아웃 검사 후 만료 시 사이클·억제 리셋
                    CheckAndExpireTimeout(state, logTime);
                }

                if (state.InCycle)
                {
                    if (TryAdvanceState(state, logMessage, logTime))
                        return true;

                    // 재시작(첫 스텝 재등장)이면 새 사이클로 리셋 소비
                    if (MatchesStartStep(logMessage))
                    {
                        ResetToCycleStart(state, logMessage, logTime);
                        return true;
                    }
                    return false;
                }

                // 미시작 상태: 첫 스텝(또는 첫 그룹) 매칭 시 시작
                if (MatchesStartStep(logMessage))
                {
                    ResetToCycleStart(state, logMessage, logTime);
                    return true;
                }

                return false;
            }

            /// <summary>
            /// [X6] LogValidatorEngine.CheckAndHandleTimeout과 동일한 기준으로 그림자 사이클 타임아웃을 판정합니다.
            /// 타임아웃 초과 시 사이클을 종료하고 연쇄 억제를 해제합니다.
            /// </summary>
            private void CheckAndExpireTimeout(ShadowUnitState state, DateTime logTime)
            {
                if (!state.InCycle || logTime == DateTime.MinValue) return;

                ScenarioStepModel timeoutRef;
                DateTime baseTime;

                if (state.ActiveGroupId > 0)
                {
                    timeoutRef = state.ActiveGroupStartIndex > 0 && state.ActiveGroupStartIndex - 1 < Steps.Count
                        ? Steps[state.ActiveGroupStartIndex - 1]
                        : null;
                    baseTime = state.GroupEnteredTime != DateTime.MinValue ? state.GroupEnteredTime : state.LastMatchedTime;
                }
                else
                {
                    int prevIdx = state.CurrentStepIndex - 1;
                    timeoutRef = (prevIdx >= 0 && prevIdx < Steps.Count) ? Steps[prevIdx] : null;
                    baseTime = state.LastMatchedTime;
                }

                if (timeoutRef == null || timeoutRef.TimeoutSeconds <= 0 || baseTime == DateTime.MinValue)
                    return;

                if ((logTime - baseTime).TotalSeconds > timeoutRef.TimeoutSeconds)
                {
                    state.InCycle = false;
                    state.CurrentStepIndex = 0;
                    state.SuppressedForCurrentCycle = false;
                    state.LastMatchedTime = DateTime.MinValue;
                    state.GroupEnteredTime = DateTime.MinValue;
                    state.ClearGroup();
                }
            }

            /// <summary>
            /// [X7] 상태를 변경하지 않고 해당 로그가 현재 진행 중 상태(state)를 전진시킬 수 있는지 검사합니다.
            /// </summary>
            private bool WouldAdvanceState(ShadowUnitState state, string logMessage)
            {
                if (state.ActiveGroupId > 0)
                {
                    for (int i = 0; i < state.PendingGroupIndices.Count; i++)
                    {
                        if (LogPatternMatcher.IsMatch(_regexes[state.PendingGroupIndices[i]], logMessage))
                            return true;
                    }
                    return false;
                }

                int scan = state.CurrentStepIndex;
                while (scan < Steps.Count && Steps[scan].IsOptional && Steps[scan].GroupId <= 0)
                {
                    if (LogPatternMatcher.IsMatch(_regexes[scan], logMessage))
                        return true;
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
                                return true;
                        }
                    }
                    else if (LogPatternMatcher.IsMatch(_regexes[scan], logMessage))
                    {
                        return true;
                    }
                }

                return false;
            }

            private bool TryAdvanceState(ShadowUnitState state, string logMessage, DateTime logTime)
            {
                if (state.ActiveGroupId > 0)
                {
                    for (int i = 0; i < state.PendingGroupIndices.Count; i++)
                    {
                        int idx = state.PendingGroupIndices[i];
                        if (LogPatternMatcher.IsMatch(_regexes[idx], logMessage))
                        {
                            state.PendingGroupIndices.RemoveAt(i);
                            if (logTime != DateTime.MinValue) state.LastMatchedTime = logTime;
                            bool done = state.ActiveGroupType == ValidatorConstants.GROUP_OR || state.PendingGroupIndices.Count == 0;
                            if (done)
                            {
                                int nextIdx = state.ActiveGroupLastIndex + 1;
                                state.ClearGroup();
                                state.CurrentStepIndex = nextIdx;
                                EnterNextOrComplete(state, logTime);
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
                        if (logTime != DateTime.MinValue) state.LastMatchedTime = logTime;
                        state.CurrentStepIndex = scan + 1;
                        EnterNextOrComplete(state, logTime);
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
                                if (logTime != DateTime.MinValue) state.LastMatchedTime = logTime;
                                EnterGroupWithFirstMatch(state, scan, endIdx, i, logTime);
                                return true;
                            }
                        }
                    }
                    else if (LogPatternMatcher.IsMatch(_regexes[scan], logMessage))
                    {
                        if (logTime != DateTime.MinValue) state.LastMatchedTime = logTime;
                        state.CurrentStepIndex = scan + 1;
                        EnterNextOrComplete(state, logTime);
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

            private void ResetToCycleStart(ShadowUnitState state, string logMessage, DateTime logTime)
            {
                state.InCycle = true;
                state.HasSeenCycle = true;
                state.SuppressedForCurrentCycle = false;
                state.SuppressedWhileIdle = false;
                state.LastMatchedTime = logTime;
                state.GroupEnteredTime = DateTime.MinValue;
                state.ClearGroup();

                if (Steps[0].GroupId > 0)
                {
                    int endIdx = GetContiguousGroupEnd(0);
                    int matchedIdx = 0;
                    for (int i = 0; i <= endIdx; i++)
                    {
                        if (LogPatternMatcher.IsMatch(_regexes[i], logMessage)) { matchedIdx = i; break; }
                    }
                    EnterGroupWithFirstMatch(state, 0, endIdx, matchedIdx, logTime);
                }
                else
                {
                    state.CurrentStepIndex = 1;
                    EnterNextOrComplete(state, logTime);
                }
            }

            private void EnterGroupWithFirstMatch(ShadowUnitState state, int startIdx, int endIdx, int matchedIdx, DateTime logTime)
            {
                string gType = string.Equals(Steps[startIdx].GroupType, ValidatorConstants.GROUP_OR, StringComparison.OrdinalIgnoreCase)
                    ? ValidatorConstants.GROUP_OR
                    : ValidatorConstants.GROUP_AND;

                if (gType == ValidatorConstants.GROUP_OR || startIdx == endIdx)
                {
                    state.ClearGroup();
                    state.CurrentStepIndex = endIdx + 1;
                    EnterNextOrComplete(state, logTime);
                    return;
                }

                state.ActiveGroupId = Steps[startIdx].GroupId;
                state.ActiveGroupType = gType;
                state.ActiveGroupStartIndex = startIdx;
                state.ActiveGroupLastIndex = endIdx;
                state.GroupEnteredTime = logTime;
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
                    EnterNextOrComplete(state, logTime);
                }
            }

            private void EnterNextOrComplete(ShadowUnitState state, DateTime logTime)
            {
                if (state.CurrentStepIndex >= Steps.Count)
                {
                    state.InCycle = false;
                    state.CurrentStepIndex = 0;
                    state.SuppressedForCurrentCycle = false;
                    state.LastMatchedTime = DateTime.MinValue;
                    state.GroupEnteredTime = DateTime.MinValue;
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
                    state.ActiveGroupStartIndex = startIdx;
                    state.ActiveGroupLastIndex = endIdx;
                    state.GroupEnteredTime = logTime;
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
            public int ActiveGroupStartIndex { get; set; } = -1;
            public int ActiveGroupLastIndex { get; set; } = -1;
            public DateTime LastMatchedTime { get; set; } = DateTime.MinValue;
            public DateTime GroupEnteredTime { get; set; } = DateTime.MinValue;
            public List<int> PendingGroupIndices { get; } = new List<int>();
            public bool SuppressedForCurrentCycle { get; set; }
            public bool SuppressedWhileIdle { get; set; }

            public void ClearGroup()
            {
                ActiveGroupId = 0;
                ActiveGroupType = ValidatorConstants.GROUP_AND;
                ActiveGroupStartIndex = -1;
                ActiveGroupLastIndex = -1;
                GroupEnteredTime = DateTime.MinValue;
                PendingGroupIndices.Clear();
            }

            public void AdoptFrom(ShadowUnitState other)
            {
                InCycle = other.InCycle;
                HasSeenCycle = HasSeenCycle || other.HasSeenCycle;
                CurrentStepIndex = other.CurrentStepIndex;
                ActiveGroupId = other.ActiveGroupId;
                ActiveGroupType = other.ActiveGroupType;
                ActiveGroupStartIndex = other.ActiveGroupStartIndex;
                ActiveGroupLastIndex = other.ActiveGroupLastIndex;
                LastMatchedTime = other.LastMatchedTime;
                GroupEnteredTime = other.GroupEnteredTime;
                SuppressedForCurrentCycle = other.SuppressedForCurrentCycle;
                SuppressedWhileIdle = false;
                PendingGroupIndices.Clear();
                PendingGroupIndices.AddRange(other.PendingGroupIndices);
            }
        }
    }
}
