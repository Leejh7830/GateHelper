using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.Core
{
    public class LogValidatorEngine
    {
        public List<ScenarioEvaluator> Validate(
            List<RawLogModel> rawLogs,
            List<ScenarioEvaluator> evaluators,
            System.Threading.CancellationToken cancellationToken = default)
        {
            if (evaluators == null || evaluators.Count == 0)
                return evaluators;

            var runStates = new List<EvaluatorRunState>(evaluators.Count);
            foreach (var eval in evaluators)
            {
                eval.CurrentStepIndex = 0;
                eval.StepReports.Clear();
                runStates.Add(new EvaluatorRunState(eval));
            }

            if (rawLogs != null && rawLogs.Count > 0)
            {
                int processed = 0;
                DateTime lastValidLogTime = DateTime.MinValue;
                RawLogModel lastLog = null;

                foreach (var log in rawLogs)
                {
                    if ((++processed & 0xFF) == 0)
                        cancellationToken.ThrowIfCancellationRequested();

                    if (log == null) continue;
                    lastLog = log;
                    if (log.LogTime != DateTime.MinValue && log.LogTime > lastValidLogTime)
                        lastValidLogTime = log.LogTime;

                    string unitKey = NormalizeUnitKey(log.UnitID);

                    foreach (var state in runStates)
                    {
                        if (state.StepCount == 0) continue;
                        DispatchLog(state, log, unitKey);
                    }
                }

                // EOF 시점에 진행 중인 모든 유닛 컨텍스트 정리
                // [U1] 파일 끝 시각 기준으로 이미 타임아웃을 초과한 사이클은 실제 실패(TIMEOUT)로,
                //      타임아웃 이내(또는 타임아웃 미설정)로 잘린 경우만 경계 INCOMPLETE로 구분
                foreach (var state in runStates)
                {
                    foreach (var ctx in state.UnitContexts.Values)
                    {
                        if (!ctx.InCycle) continue;

                        if (ctx.ActiveGroupId == 0 && AreAllRemainingStepsOptional(state, ctx.CurrentStepIndex))
                        {
                            DumpSuccessCycle(state, ctx, ctx.LastMatchedLineNo, ctx.LastMatchedSourceFileName);
                        }
                        else if (TryGetEofTimeout(state, ctx, lastValidLogTime, out var timeoutRef, out double elapsed))
                        {
                            int endLine = lastLog != null ? lastLog.LineNo : ctx.LastMatchedLineNo;
                            string endSrc = lastLog != null ? lastLog.SourceFileName : ctx.LastMatchedSourceFileName;
                            DumpTimeoutCycle(state, ctx, endLine, endSrc, timeoutRef, elapsed);
                        }
                        else
                        {
                            DumpIncompleteCycle(state, ctx, ctx.LastMatchedLineNo, ctx.LastMatchedSourceFileName);
                        }
                    }
                }
            }

            foreach (var state in runStates)
            {
                if (state.TotalCount == 0 && state.IncompleteCount == 0)
                {
                    state.Master.Status = EvaluationResultStatus.Ready;
                    state.Master.Progress = "0 / 0";
                    state.Master.Message = state.StepCount == 0
                        ? "Scenario has no steps."
                        : "No matching cycle found in log.";
                }
                else if (state.TotalCount == 0 && state.IncompleteCount > 0)
                {
                    state.Master.Status = EvaluationResultStatus.Ready;
                    state.Master.Progress = $"0 / 0 ({state.IncompleteCount} INCOMPLETE)";
                    state.Master.Message = $"0 completed cycle(s), {state.IncompleteCount} cut off at EOF.";
                }
                else
                {
                    state.Master.Status = (state.SuccessCount == state.TotalCount)
                        ? EvaluationResultStatus.SUCCESS
                        : EvaluationResultStatus.FAILED;
                    state.Master.Progress = state.IncompleteCount > 0
                        ? $"{state.SuccessCount} / {state.TotalCount} PASSED (+{state.IncompleteCount} INCOMPLETE)"
                        : $"{state.SuccessCount} / {state.TotalCount} PASSED";
                    state.Master.Message = state.IncompleteCount > 0
                        ? $"Total {state.TotalCount} cycle(s) completed, {state.IncompleteCount} cut off at EOF."
                        : $"Total {state.TotalCount} cycle(s) detected in log.";
                }

                state.Master.CurrentStepIndex = 0;
            }

            return evaluators;
        }

        private static string NormalizeUnitKey(string unitId)
        {
            return string.IsNullOrWhiteSpace(unitId)
                ? ValidatorConstants.UNIT_SYSTEM
                : unitId.Trim().ToUpperInvariant();
        }

        private static void DispatchLog(EvaluatorRunState state, RawLogModel log, string unitKey)
        {
            // 특정 설비 UnitID 로그는 오직 해당 UnitID 전용 컨텍스트에만 전달 (타 설비 간 교차 매칭 원천 차단)
            if (!string.Equals(unitKey, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase))
            {
                var ctx = state.GetOrCreateContext(unitKey);

                // [P2 / Q2] SYSTEM 로그로 사이클이 먼저 시작된 뒤 첫 설비 로그가 도착한 경우,
                // 아직 사이클 미시작인 해당 설비 컨텍스트로 진행 상태를 이관(Adopt)하고
                // SYSTEM 컨텍스트를 딕셔너리에서 제거해 이후 SYSTEM 로그 이중 전달/거짓 FAILED 방지
                if (!ctx.InCycle &&
                    state.UnitContexts.TryGetValue(ValidatorConstants.UNIT_SYSTEM, out var sysCtx) &&
                    sysCtx.InCycle &&
                    WouldAdvanceContext(state, sysCtx, log))
                {
                    ctx.AdoptFrom(sysCtx);
                    state.UnitContexts.Remove(ValidatorConstants.UNIT_SYSTEM);
                }

                ProcessLog(state, ctx, log);
                return;
            }

            // SYSTEM(공용/비식별) 로그:
            // 1) 진행 중인 비-SYSTEM 설비 컨텍스트가 있으면 해당 컨텍스트들에도 전달해 공용 스텝 진행 지원
            bool anyActiveNonSystem = false;
            foreach (var kv in state.UnitContexts)
            {
                if (!string.Equals(kv.Key, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase) && kv.Value.InCycle)
                {
                    anyActiveNonSystem = true;
                    ProcessLog(state, kv.Value, log);
                }
            }

            // 2) SYSTEM 컨텍스트 자체도 처리 (단일 공용 로그 파일 또는 SYSTEM 시작 시나리오 지원)
            if (!anyActiveNonSystem || state.UnitContexts.ContainsKey(ValidatorConstants.UNIT_SYSTEM))
            {
                var sysCtx = state.GetOrCreateContext(ValidatorConstants.UNIT_SYSTEM);
                ProcessLog(state, sysCtx, log);
            }
        }

        private static bool WouldAdvanceContext(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            if (!ctx.InCycle || state.StepCount == 0) return false;

            if (ctx.ActiveGroupId > 0)
            {
                for (int i = 0; i < ctx.PendingGroupStepIndices.Count; i++)
                {
                    if (state.IsStepMatch(ctx.PendingGroupStepIndices[i], log.LogMessage))
                        return true;
                }
                return false;
            }

            int scanIdx = ctx.CurrentStepIndex;
            while (scanIdx < state.StepCount && state.Steps[scanIdx].IsOptional && state.Steps[scanIdx].GroupId <= 0)
            {
                if (state.IsStepMatch(scanIdx, log.LogMessage))
                    return true;
                scanIdx++;
            }

            if (scanIdx < state.StepCount)
            {
                var req = state.Steps[scanIdx];
                if (req.GroupId > 0)
                {
                    int groupEndIdx = GetContiguousGroupEndIndex(state.Steps, scanIdx);
                    for (int i = scanIdx; i <= groupEndIdx; i++)
                    {
                        if (state.IsStepMatch(i, log.LogMessage))
                            return true;
                    }
                    return false;
                }
                return state.IsStepMatch(scanIdx, log.LogMessage);
            }

            return false;
        }

        private static void ProcessLog(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            if (state.StepCount == 0) return;

            // ── 1. 사이클 미시작 상태: 첫 스텝(또는 첫 그룹)으로 사이클 시작 검사 ──
            if (!ctx.InCycle)
            {
                TryStartCycle(state, ctx, log);
                return;
            }

            // ── 2. 타임아웃 체크 ──
            if (CheckAndHandleTimeout(state, ctx, log))
                return;

            // ── 3. AND/OR 그룹 진행 중 (CurrentStepIndex == Steps.Count 여도 반드시 진입) ──
            if (ctx.ActiveGroupId > 0)
            {
                ProcessActiveGroup(state, ctx, log);
                return;
            }

            // ── 4. 일반 스텝 및 Optional 스텝 Lookahead 처리 ──
            ProcessNormalOrOptionalStep(state, ctx, log);
        }

        private static bool TryStartCycle(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            var firstStep = state.Steps[0];

            // 첫 스텝이 AND/OR 그룹인 경우: 연속된 첫 그룹 멤버 중 하나라도 매칭되면 사이클 시작
            if (firstStep.GroupId > 0)
            {
                int groupEndIdx = GetContiguousGroupEndIndex(state.Steps, 0);
                int matchedIdx = -1;
                for (int i = 0; i <= groupEndIdx; i++)
                {
                    if (state.IsStepMatch(i, log.LogMessage))
                    {
                        matchedIdx = i;
                        break;
                    }
                }

                if (matchedIdx < 0) return false;

                BeginCycleContext(ctx, log);
                string groupType = NormalizeGroupType(firstStep.GroupType);

                if (groupType == ValidatorConstants.GROUP_OR || groupEndIdx == 0)
                {
                    ctx.CurrentStepIndex = groupEndIdx + 1;
                    AdvanceAfterStepMatch(state, ctx, log);
                }
                else
                {
                    // AND 그룹: 방금 매칭된 멤버를 제외한 나머지를 Pending으로 등록
                    ctx.ActiveGroupId = firstStep.GroupId;
                    ctx.ActiveGroupType = ValidatorConstants.GROUP_AND;
                    ctx.ActiveGroupStartIndex = 0;
                    ctx.ActiveGroupLastIndex = groupEndIdx;
                    ctx.GroupEnteredTime = log.LogTime;
                    ctx.CurrentStepIndex = 0;
                    ctx.PendingGroupStepIndices.Clear();
                    for (int i = 0; i <= groupEndIdx; i++)
                    {
                        if (i != matchedIdx)
                            ctx.PendingGroupStepIndices.Add(i);
                    }

                    if (ctx.PendingGroupStepIndices.Count == 0)
                    {
                        CompleteActiveGroup(state, ctx, log);
                    }
                }
                return true;
            }

            // 일반 첫 스텝
            if (!state.IsStepMatch(0, log.LogMessage))
                return false;

            BeginCycleContext(ctx, log);
            ctx.CurrentStepIndex = 1;
            AdvanceAfterStepMatch(state, ctx, log);
            return true;
        }

        private static void BeginCycleContext(ScenarioBuildContext ctx, RawLogModel log)
        {
            ctx.InCycle = true;
            ctx.CurrentCycleStartLine = log.LineNo;
            ctx.CurrentCycleStartSource = log.SourceFileName;
            ctx.LastMatchedLineNo = log.LineNo;
            ctx.LastMatchedSourceFileName = log.SourceFileName;
            ctx.LastMatchedTime = log.LogTime;
            ctx.ActiveMatchedLines.Clear();
            ctx.ActiveMatchedLines.Add((log.LineNo, log.SourceFileName));
            ctx.ActiveGroupId = 0;
            ctx.ActiveGroupType = ValidatorConstants.GROUP_AND;
            ctx.ActiveGroupStartIndex = -1;
            ctx.ActiveGroupLastIndex = -1;
            ctx.GroupEnteredTime = DateTime.MinValue;
            ctx.PendingGroupStepIndices.Clear();
        }

        private static bool TryGetEofTimeout(
            EvaluatorRunState state,
            ScenarioBuildContext ctx,
            DateTime eofTime,
            out ScenarioStepModel timeoutRef,
            out double elapsedSeconds)
        {
            timeoutRef = null;
            elapsedSeconds = 0;
            if (eofTime == DateTime.MinValue) return false;

            DateTime baseTime;
            if (ctx.ActiveGroupId > 0)
            {
                timeoutRef = ctx.ActiveGroupStartIndex > 0
                    ? state.Steps[ctx.ActiveGroupStartIndex - 1]
                    : null;
                baseTime = ctx.GroupEnteredTime != DateTime.MinValue ? ctx.GroupEnteredTime : ctx.LastMatchedTime;
            }
            else
            {
                int prevIdx = ctx.CurrentStepIndex - 1;
                timeoutRef = (prevIdx >= 0 && prevIdx < state.StepCount) ? state.Steps[prevIdx] : null;
                baseTime = ctx.LastMatchedTime;
            }

            if (timeoutRef == null || timeoutRef.TimeoutSeconds <= 0 || baseTime == DateTime.MinValue)
                return false;

            elapsedSeconds = (eofTime - baseTime).TotalSeconds;
            return elapsedSeconds > timeoutRef.TimeoutSeconds;
        }

        private static bool CheckAndHandleTimeout(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            if (log.LogTime == DateTime.MinValue) return false;

            ScenarioStepModel timeoutRef;
            DateTime baseTime;

            if (ctx.ActiveGroupId > 0)
            {
                timeoutRef = ctx.ActiveGroupStartIndex > 0
                    ? state.Steps[ctx.ActiveGroupStartIndex - 1]
                    : null;
                baseTime = ctx.GroupEnteredTime != DateTime.MinValue ? ctx.GroupEnteredTime : ctx.LastMatchedTime;
            }
            else
            {
                int prevIdx = ctx.CurrentStepIndex - 1;
                timeoutRef = (prevIdx >= 0 && prevIdx < state.StepCount) ? state.Steps[prevIdx] : null;
                baseTime = ctx.LastMatchedTime;
            }

            if (timeoutRef == null || timeoutRef.TimeoutSeconds <= 0 || baseTime == DateTime.MinValue)
                return false;

            double elapsed = (log.LogTime - baseTime).TotalSeconds;
            if (elapsed > timeoutRef.TimeoutSeconds)
            {
                DumpTimeoutCycle(state, ctx, log.LineNo, log.SourceFileName, timeoutRef, elapsed);
                // 타임아웃 직후 현재 로그 자체가 새 사이클 시작점이면 즉시 새 사이클 진입
                TryStartCycle(state, ctx, log);
                return true;
            }

            return false;
        }

        private static void ProcessActiveGroup(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            int matchedPendingPos = -1;
            for (int i = 0; i < ctx.PendingGroupStepIndices.Count; i++)
            {
                int stepIdx = ctx.PendingGroupStepIndices[i];
                if (state.IsStepMatch(stepIdx, log.LogMessage))
                {
                    matchedPendingPos = i;
                    break;
                }
            }

            if (matchedPendingPos >= 0)
            {
                ctx.PendingGroupStepIndices.RemoveAt(matchedPendingPos);
                RecordStepMatch(ctx, log);

                bool groupDone = (ctx.ActiveGroupType == ValidatorConstants.GROUP_OR)
                    || (ctx.PendingGroupStepIndices.Count == 0);

                if (groupDone)
                {
                    CompleteActiveGroup(state, ctx, log);
                }
                return;
            }

            // 그룹 진행 중 첫 스텝 재등장 → 기존 사이클 실패 후 새 사이클 시작
            if (MatchesCycleStart(state, log))
            {
                DumpFailedCycle(state, ctx, ctx.LastMatchedLineNo, ctx.LastMatchedSourceFileName);
                TryStartCycle(state, ctx, log);
            }
        }

        private static void CompleteActiveGroup(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            int nextIndex = ctx.ActiveGroupLastIndex + 1;
            ctx.ActiveGroupId = 0;
            ctx.ActiveGroupType = ValidatorConstants.GROUP_AND;
            ctx.ActiveGroupStartIndex = -1;
            ctx.ActiveGroupLastIndex = -1;
            ctx.GroupEnteredTime = DateTime.MinValue;
            ctx.PendingGroupStepIndices.Clear();
            ctx.CurrentStepIndex = nextIndex;

            AdvanceAfterStepMatch(state, ctx, log);
        }

        private static void ProcessNormalOrOptionalStep(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            int curIdx = ctx.CurrentStepIndex;
            if (curIdx >= state.StepCount)
            {
                DumpSuccessCycle(state, ctx, ctx.LastMatchedLineNo, ctx.LastMatchedSourceFileName);
                return;
            }

            // 1) 현재 위치부터 연속된 Optional 스텝 구간 탐색 (Lookahead: 무관한 로그 1줄에 스킵하지 않음)
            int scanIdx = curIdx;
            while (scanIdx < state.StepCount && state.Steps[scanIdx].IsOptional && state.Steps[scanIdx].GroupId <= 0)
            {
                if (state.IsStepMatch(scanIdx, log.LogMessage))
                {
                    RecordStepMatch(ctx, log);
                    ctx.CurrentStepIndex = scanIdx + 1;
                    AdvanceAfterStepMatch(state, ctx, log);
                    return;
                }
                scanIdx++;
            }

            // 2) Optional 구간 다음의 첫 필수 스텝(또는 그룹)이 매칭되면 Optional 스텝들을 스킵 확정
            if (scanIdx < state.StepCount)
            {
                var requiredStep = state.Steps[scanIdx];
                if (requiredStep.GroupId > 0)
                {
                    int groupEndIdx = GetContiguousGroupEndIndex(state.Steps, scanIdx);
                    int matchedMemberIdx = -1;
                    for (int i = scanIdx; i <= groupEndIdx; i++)
                    {
                        if (state.IsStepMatch(i, log.LogMessage))
                        {
                            matchedMemberIdx = i;
                            break;
                        }
                    }

                    if (matchedMemberIdx >= 0)
                    {
                        RecordStepMatch(ctx, log);
                        string groupType = NormalizeGroupType(requiredStep.GroupType);
                        if (groupType == ValidatorConstants.GROUP_OR || scanIdx == groupEndIdx)
                        {
                            ctx.CurrentStepIndex = groupEndIdx + 1;
                            AdvanceAfterStepMatch(state, ctx, log);
                        }
                        else
                        {
                            ctx.ActiveGroupId = requiredStep.GroupId;
                            ctx.ActiveGroupType = ValidatorConstants.GROUP_AND;
                            ctx.ActiveGroupStartIndex = scanIdx;
                            ctx.ActiveGroupLastIndex = groupEndIdx;
                            ctx.GroupEnteredTime = log.LogTime;
                            ctx.CurrentStepIndex = scanIdx;
                            ctx.PendingGroupStepIndices.Clear();
                            for (int i = scanIdx; i <= groupEndIdx; i++)
                            {
                                if (i != matchedMemberIdx)
                                    ctx.PendingGroupStepIndices.Add(i);
                            }

                            if (ctx.PendingGroupStepIndices.Count == 0)
                                CompleteActiveGroup(state, ctx, log);
                        }
                        return;
                    }
                }
                else if (state.IsStepMatch(scanIdx, log.LogMessage))
                {
                    RecordStepMatch(ctx, log);
                    ctx.CurrentStepIndex = scanIdx + 1;
                    AdvanceAfterStepMatch(state, ctx, log);
                    return;
                }
            }

            // 3) 매칭되지 않았을 때 첫 스텝 재등장 검사
            if (MatchesCycleStart(state, log))
            {
                // 남은 스텝이 모두 Optional이면 직전 사이클은 성공 마감 후 새 사이클 시작
                if (AreAllRemainingStepsOptional(state, ctx.CurrentStepIndex))
                {
                    DumpSuccessCycle(state, ctx, ctx.LastMatchedLineNo, ctx.LastMatchedSourceFileName);
                }
                else
                {
                    DumpFailedCycle(state, ctx, ctx.LastMatchedLineNo, ctx.LastMatchedSourceFileName);
                }
                TryStartCycle(state, ctx, log);
            }
        }

        private static void AdvanceAfterStepMatch(EvaluatorRunState state, ScenarioBuildContext ctx, RawLogModel log)
        {
            if (ctx.CurrentStepIndex >= state.StepCount)
            {
                DumpSuccessCycle(state, ctx, log.LineNo, log.SourceFileName);
                return;
            }

            var nextStep = state.Steps[ctx.CurrentStepIndex];
            if (nextStep.GroupId > 0)
            {
                EnterGroup(state, ctx, ctx.CurrentStepIndex, log.LogTime);
            }
        }

        private static void EnterGroup(EvaluatorRunState state, ScenarioBuildContext ctx, int groupStartIdx, DateTime enteredTime)
        {
            var groupFirst = state.Steps[groupStartIdx];
            int groupEndIdx = GetContiguousGroupEndIndex(state.Steps, groupStartIdx);

            ctx.ActiveGroupId = groupFirst.GroupId;
            ctx.ActiveGroupType = NormalizeGroupType(groupFirst.GroupType);
            ctx.ActiveGroupStartIndex = groupStartIdx;
            ctx.ActiveGroupLastIndex = groupEndIdx;
            ctx.GroupEnteredTime = enteredTime;
            ctx.PendingGroupStepIndices.Clear();
            for (int i = groupStartIdx; i <= groupEndIdx; i++)
            {
                ctx.PendingGroupStepIndices.Add(i);
            }
        }

        private static void RecordStepMatch(ScenarioBuildContext ctx, RawLogModel log)
        {
            ctx.ActiveMatchedLines.Add((log.LineNo, log.SourceFileName));
            ctx.LastMatchedLineNo = log.LineNo;
            ctx.LastMatchedSourceFileName = log.SourceFileName;
            if (log.LogTime != DateTime.MinValue)
                ctx.LastMatchedTime = log.LogTime;
        }

        private static bool MatchesCycleStart(EvaluatorRunState state, RawLogModel log)
        {
            if (state.StepCount == 0) return false;
            var first = state.Steps[0];
            if (first.GroupId > 0)
            {
                int groupEndIdx = GetContiguousGroupEndIndex(state.Steps, 0);
                for (int i = 0; i <= groupEndIdx; i++)
                {
                    if (state.IsStepMatch(i, log.LogMessage))
                        return true;
                }
                return false;
            }

            return state.IsStepMatch(0, log.LogMessage);
        }

        private static bool AreAllRemainingStepsOptional(EvaluatorRunState state, int fromIndex)
        {
            if (fromIndex >= state.StepCount) return true;
            for (int i = fromIndex; i < state.StepCount; i++)
            {
                if (!state.Steps[i].IsOptional || state.Steps[i].GroupId > 0)
                    return false;
            }
            return true;
        }

        private static int GetContiguousGroupEndIndex(List<ScenarioStepModel> steps, int startIdx)
        {
            int groupId = steps[startIdx].GroupId;
            int endIdx = startIdx;
            while (endIdx + 1 < steps.Count && steps[endIdx + 1].GroupId == groupId)
            {
                endIdx++;
            }
            return endIdx;
        }

        private static string NormalizeGroupType(string groupType)
        {
            return string.Equals(groupType, ValidatorConstants.GROUP_OR, StringComparison.OrdinalIgnoreCase)
                ? ValidatorConstants.GROUP_OR
                : ValidatorConstants.GROUP_AND;
        }

        private static string FormatUnitTag(string unitKey)
        {
            return string.Equals(unitKey, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : $" [{unitKey}]";
        }

        private static void DumpSuccessCycle(EvaluatorRunState state, ScenarioBuildContext ctx, int endLineNo, string endSource)
        {
            state.TotalCount++;
            state.SuccessCount++;

            state.Master.StepReports.Add(new StepValidationReport
            {
                StepDisplayHeader = $"🔄 Cycle {state.TotalCount}{FormatUnitTag(ctx.UnitKey)} (Line {ctx.CurrentCycleStartLine} ~ {endLineNo})",
                StepStatus = ValidatorConstants.STATUS_SUCCESS,
                StepProgress = $"{state.StepCount} / {state.StepCount}",
                StepMessage = "All steps completed successfully.",
                StartLineNo = ctx.CurrentCycleStartLine,
                StartSourceFileName = ctx.CurrentCycleStartSource,
                MatchedLineNumbers = new List<(int, string)>(ctx.ActiveMatchedLines)
            });

            ctx.Reset();
        }

        private static void DumpIncompleteCycle(EvaluatorRunState state, ScenarioBuildContext ctx, int endLineNo, string endSource)
        {
            state.IncompleteCount++;

            string waitingTarget;
            int completedSteps;
            if (ctx.ActiveGroupId > 0 && ctx.PendingGroupStepIndices.Count > 0)
            {
                waitingTarget = string.Join(", ", ctx.PendingGroupStepIndices.Select(idx => state.Steps[idx].EventName));
                int groupSize = ctx.ActiveGroupLastIndex - ctx.ActiveGroupStartIndex + 1;
                completedSteps = Math.Max(0, ctx.ActiveGroupStartIndex + (groupSize - ctx.PendingGroupStepIndices.Count));
            }
            else
            {
                int safeIdx = Math.Min(ctx.CurrentStepIndex, state.StepCount - 1);
                waitingTarget = $"Step {safeIdx + 1} ({state.Steps[safeIdx].EventName})";
                completedSteps = ctx.CurrentStepIndex;
            }

            state.Master.StepReports.Add(new StepValidationReport
            {
                StepDisplayHeader = $"[EOF] Incomplete{FormatUnitTag(ctx.UnitKey)} (Line {ctx.CurrentCycleStartLine} ~ {endLineNo})",
                StepStatus = ValidatorConstants.STATUS_INCOMPLETE,
                StepProgress = $"{completedSteps} / {state.StepCount}",
                StepMessage = $"[EOF BOUNDARY] Log ended while waiting for {waitingTarget}.",
                StartLineNo = ctx.CurrentCycleStartLine,
                StartSourceFileName = ctx.CurrentCycleStartSource,
                MatchedLineNumbers = new List<(int, string)>(ctx.ActiveMatchedLines)
            });

            ctx.Reset();
        }

        private static void DumpFailedCycle(EvaluatorRunState state, ScenarioBuildContext ctx, int endLineNo, string endSource)
        {
            state.TotalCount++;

            string failMsg;
            int completedSteps;
            if (ctx.ActiveGroupId > 0 && ctx.PendingGroupStepIndices.Count > 0)
            {
                var pendingNames = ctx.PendingGroupStepIndices.Select(idx => state.Steps[idx].EventName);
                if (ctx.ActiveGroupType == ValidatorConstants.GROUP_OR)
                {
                    failMsg = $"[OR GROUP] None of the signals received in group {ctx.ActiveGroupId}: {string.Join(", ", pendingNames)}";
                }
                else
                {
                    failMsg = $"[AND GROUP] Missing signal(s) in group {ctx.ActiveGroupId}: {string.Join(", ", pendingNames)}";
                }
                int groupSize = ctx.ActiveGroupLastIndex - ctx.ActiveGroupStartIndex + 1;
                completedSteps = Math.Max(0, ctx.ActiveGroupStartIndex + (groupSize - ctx.PendingGroupStepIndices.Count));
            }
            else
            {
                int safeIdx = Math.Min(ctx.CurrentStepIndex, state.StepCount - 1);
                var missingStep = state.Steps[safeIdx];
                failMsg = $"Step {safeIdx + 1} ({missingStep.EventName}) missing or out of order.";
                completedSteps = ctx.CurrentStepIndex;
            }

            state.Master.StepReports.Add(new StepValidationReport
            {
                StepDisplayHeader = $"❌ Cycle {state.TotalCount}{FormatUnitTag(ctx.UnitKey)} (Line {ctx.CurrentCycleStartLine} ~ {endLineNo})",
                StepStatus = ValidatorConstants.STATUS_FAILED,
                StepProgress = $"{completedSteps} / {state.StepCount}",
                StepMessage = failMsg,
                StartLineNo = ctx.CurrentCycleStartLine,
                StartSourceFileName = ctx.CurrentCycleStartSource,
                MatchedLineNumbers = new List<(int, string)>(ctx.ActiveMatchedLines)
            });

            ctx.Reset();
        }

        private static void DumpTimeoutCycle(EvaluatorRunState state, ScenarioBuildContext ctx, int endLineNo, string endSource,
            ScenarioStepModel timedOutStep, double elapsedSeconds)
        {
            state.TotalCount++;

            string waitingTarget;
            int completedSteps;
            if (ctx.ActiveGroupId > 0 && ctx.PendingGroupStepIndices.Count > 0)
            {
                waitingTarget = string.Join(", ", ctx.PendingGroupStepIndices.Select(idx => state.Steps[idx].EventName));
                int groupSize = ctx.ActiveGroupLastIndex - ctx.ActiveGroupStartIndex + 1;
                completedSteps = Math.Max(0, ctx.ActiveGroupStartIndex + (groupSize - ctx.PendingGroupStepIndices.Count));
            }
            else
            {
                int safeIdx = Math.Min(ctx.CurrentStepIndex, state.StepCount - 1);
                waitingTarget = state.Steps[safeIdx].EventName;
                completedSteps = ctx.CurrentStepIndex;
            }

            state.Master.StepReports.Add(new StepValidationReport
            {
                StepDisplayHeader = $"⏱ Cycle {state.TotalCount}{FormatUnitTag(ctx.UnitKey)} (Line {ctx.CurrentCycleStartLine} ~ {endLineNo})",
                StepStatus = ValidatorConstants.STATUS_FAILED,
                StepProgress = $"{completedSteps} / {state.StepCount}",
                StepMessage = $"[TIMEOUT] {timedOutStep.EventName}: {elapsedSeconds:F1}s exceeded " +
                               $"(allowed: {timedOutStep.TimeoutSeconds}s) — {waitingTarget} not received.",
                StartLineNo = ctx.CurrentCycleStartLine,
                StartSourceFileName = ctx.CurrentCycleStartSource,
                MatchedLineNumbers = new List<(int, string)>(ctx.ActiveMatchedLines)
            });

            ctx.Reset();
        }

        private sealed class EvaluatorRunState
        {
            public ScenarioEvaluator Master { get; }
            public List<ScenarioStepModel> Steps { get; }
            public int StepCount => Steps.Count;
            public Regex[] CompiledRegexes { get; }
            public int TotalCount { get; set; }
            public int SuccessCount { get; set; }
            public int IncompleteCount { get; set; }
            public Dictionary<string, ScenarioBuildContext> UnitContexts { get; }
                = new Dictionary<string, ScenarioBuildContext>(StringComparer.OrdinalIgnoreCase);

            public EvaluatorRunState(ScenarioEvaluator master)
            {
                Master = master;
                Steps = master.Steps ?? new List<ScenarioStepModel>();
                CompiledRegexes = new Regex[Steps.Count];
                for (int i = 0; i < Steps.Count; i++)
                {
                    CompiledRegexes[i] = LogPatternMatcher.BuildRegex(Steps[i]?.MaskingPattern);
                }
            }

            public bool IsStepMatch(int stepIndex, string logMessage)
            {
                if (stepIndex < 0 || stepIndex >= CompiledRegexes.Length) return false;
                return LogPatternMatcher.IsMatch(CompiledRegexes[stepIndex], logMessage);
            }

            public ScenarioBuildContext GetOrCreateContext(string unitKey)
            {
                if (!UnitContexts.TryGetValue(unitKey, out var ctx))
                {
                    ctx = new ScenarioBuildContext(unitKey);
                    UnitContexts[unitKey] = ctx;
                }
                return ctx;
            }
        }

        private sealed class ScenarioBuildContext
        {
            public string UnitKey { get; }
            public bool InCycle { get; set; }
            public int CurrentStepIndex { get; set; }
            public int CurrentCycleStartLine { get; set; }
            public string CurrentCycleStartSource { get; set; }
            public int LastMatchedLineNo { get; set; }
            public string LastMatchedSourceFileName { get; set; }
            public DateTime LastMatchedTime { get; set; } = DateTime.MinValue;

            // AND/OR 그룹 진행 상태
            public int ActiveGroupId { get; set; }
            public string ActiveGroupType { get; set; } = ValidatorConstants.GROUP_AND;
            public int ActiveGroupStartIndex { get; set; } = -1;
            public int ActiveGroupLastIndex { get; set; } = -1;
            public DateTime GroupEnteredTime { get; set; } = DateTime.MinValue;
            public List<int> PendingGroupStepIndices { get; } = new List<int>();

            public List<(int LineNo, string SourceFileName)> ActiveMatchedLines { get; }
                = new List<(int, string)>();

            public ScenarioBuildContext(string unitKey)
            {
                UnitKey = unitKey;
            }

            public void AdoptFrom(ScenarioBuildContext source)
            {
                InCycle = source.InCycle;
                CurrentStepIndex = source.CurrentStepIndex;
                CurrentCycleStartLine = source.CurrentCycleStartLine;
                CurrentCycleStartSource = source.CurrentCycleStartSource;
                LastMatchedLineNo = source.LastMatchedLineNo;
                LastMatchedSourceFileName = source.LastMatchedSourceFileName;
                LastMatchedTime = source.LastMatchedTime;
                ActiveGroupId = source.ActiveGroupId;
                ActiveGroupType = source.ActiveGroupType;
                ActiveGroupStartIndex = source.ActiveGroupStartIndex;
                ActiveGroupLastIndex = source.ActiveGroupLastIndex;
                GroupEnteredTime = source.GroupEnteredTime;
                PendingGroupStepIndices.Clear();
                PendingGroupStepIndices.AddRange(source.PendingGroupStepIndices);
                ActiveMatchedLines.Clear();
                ActiveMatchedLines.AddRange(source.ActiveMatchedLines);
            }

            public void Reset()
            {
                InCycle = false;
                CurrentStepIndex = 0;
                CurrentCycleStartLine = 0;
                CurrentCycleStartSource = null;
                LastMatchedLineNo = 0;
                LastMatchedSourceFileName = null;
                LastMatchedTime = DateTime.MinValue;
                ActiveGroupId = 0;
                ActiveGroupType = ValidatorConstants.GROUP_AND;
                ActiveGroupStartIndex = -1;
                ActiveGroupLastIndex = -1;
                GroupEnteredTime = DateTime.MinValue;
                PendingGroupStepIndices.Clear();
                ActiveMatchedLines.Clear();
            }
        }
    }
}
