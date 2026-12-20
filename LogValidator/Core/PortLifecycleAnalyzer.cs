using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.Core
{
    /// <summary>
    /// [이상 탐지 2차 / Y2] 설비 독립적 선언 기반 포트 방향 위반 탐지 및 분리 재고 집계기.
    /// 특정 설비 신호명이나 포트 번호를 일절 알지 못하며, 오직 LogValidatorRuleConfig의 선언 패턴과 역할만으로 동작합니다.
    /// </summary>
    public sealed class PortLifecycleAnalyzer
    {
        private sealed class CompiledRoleRule
        {
            public Regex UnitRegex { get; set; }
            public PortRole Role { get; set; }
            public int SlotCapacity { get; set; }
        }

        public (InventorySummary Summary, List<AnomalyReportItem> Violations) Analyze(
            List<RawLogModel> rawLogs,
            LogValidatorRuleConfig ruleConfig,
            CancellationToken cancellationToken = default)
        {
            var summary = new InventorySummary();
            var violations = new List<AnomalyReportItem>();

            if (rawLogs == null || rawLogs.Count == 0 || ruleConfig == null || !ruleConfig.HasPortLifecycleRules)
                return (summary, violations);

            var inRegexes = CompilePatterns(ruleConfig.InEventPatterns);
            var outRegexes = CompilePatterns(ruleConfig.OutEventPatterns);
            var roleRules = CompileRoleRules(ruleConfig.PortRoles);

            if (roleRules.Count == 0 || (inRegexes.Count == 0 && outRegexes.Count == 0))
                return (summary, violations);

            summary.IsConfigured = true;

            // 명시적으로 SlotCapacity > 0이 선언된 Bidirectional 포트만 점유 추적 (기본 0 = 미가정)
            var portOccupancy = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // [Z4] 실행 중 최저 누적 순재고(minRunningFixedNet)를 추적해 선행 반출 경계 건수를 정확히 산출
            int runningFixedNet = 0;
            int minRunningFixedNet = 0;

            int processed = 0;
            foreach (var log in rawLogs)
            {
                if ((++processed & 0xFF) == 0)
                    cancellationToken.ThrowIfCancellationRequested();

                if (log == null || string.IsNullOrEmpty(log.LogMessage)) continue;

                string unitKey = string.IsNullOrWhiteSpace(log.UnitID)
                    ? ValidatorConstants.UNIT_SYSTEM
                    : log.UnitID.Trim().ToUpperInvariant();

                if (string.Equals(unitKey, ValidatorConstants.UNIT_SYSTEM, StringComparison.OrdinalIgnoreCase))
                    continue;

                var matchedRule = MatchRole(roleRules, unitKey);
                if (matchedRule == null || matchedRule.Role == PortRole.Unassigned)
                    continue;

                bool isIn = MatchesAny(inRegexes, log.LogMessage);
                bool isOut = MatchesAny(outRegexes, log.LogMessage);
                if (!isIn && !isOut) continue;

                switch (matchedRule.Role)
                {
                    case PortRole.InOnly:
                        // [Z1] InOnly 포트는 OUT이 방향 위반이라 점유 해제가 없으므로 슬롯 용량 검사를 적용하지 않음
                        if (isIn)
                        {
                            summary.FixedInCount++;
                            runningFixedNet++;
                        }
                        if (isOut)
                        {
                            summary.DirectionViolationCount++;
                            violations.Add(CreateViolation(
                                unitKey,
                                log,
                                "InOnly",
                                "IN Event",
                                "OUT Event",
                                "[DIRECTION] InOnly 포트에서 반출(OUT) 이벤트 수신"));
                        }
                        break;

                    case PortRole.OutOnly:
                        if (isOut)
                        {
                            summary.FixedOutCount++;
                            runningFixedNet--;
                            if (runningFixedNet < minRunningFixedNet)
                                minRunningFixedNet = runningFixedNet;
                            DecrementOccupancy(unitKey, portOccupancy);
                        }
                        if (isIn)
                        {
                            summary.DirectionViolationCount++;
                            violations.Add(CreateViolation(
                                unitKey,
                                log,
                                "OutOnly",
                                "OUT Event",
                                "IN Event",
                                "[DIRECTION] OutOnly 포트에서 반입(IN) 이벤트 수신"));
                        }
                        break;

                    case PortRole.Bidirectional:
                        // 양방향 포트는 호기 고정 재고(FixedIn/FixedOut)에 섞지 않고 별도 분리 집계
                        if (isIn)
                        {
                            summary.BidirectionalInCount++;
                            CheckSlotCapacityOnIn(matchedRule, unitKey, log, portOccupancy, violations, summary);
                        }
                        if (isOut)
                        {
                            summary.BidirectionalOutCount++;
                            DecrementOccupancy(unitKey, portOccupancy);
                        }
                        break;
                }
            }

            // [Z4] 경계 상태 보정: 실행 중 누적 순재고 최저점 기준으로 로그 시작 전 재실 물량의 선행 반출 건수 산출(실패 아님)
            if (minRunningFixedNet < 0)
            {
                summary.BoundaryPreExistingOutCount = -minRunningFixedNet;
            }

            return (summary, violations);
        }

        private static void CheckSlotCapacityOnIn(
            CompiledRoleRule rule,
            string unitKey,
            RawLogModel log,
            Dictionary<string, int> occupancy,
            List<AnomalyReportItem> violations,
            InventorySummary summary)
        {
            if (rule.SlotCapacity <= 0) return;

            occupancy.TryGetValue(unitKey, out int current);
            if (current >= rule.SlotCapacity)
            {
                summary.DirectionViolationCount++;
                violations.Add(CreateViolation(
                    unitKey,
                    log,
                    $"{rule.Role}(Cap={rule.SlotCapacity})",
                    "OUT / Free Slot",
                    "Duplicate IN",
                    $"[CAPACITY] 슬롯 용량({rule.SlotCapacity}) 초과 중복 반입(IN) 감지"));
            }
            occupancy[unitKey] = current + 1;
        }

        private static void DecrementOccupancy(string unitKey, Dictionary<string, int> occupancy)
        {
            if (occupancy.TryGetValue(unitKey, out int current) && current > 0)
            {
                occupancy[unitKey] = current - 1;
            }
        }

        private static AnomalyReportItem CreateViolation(
            string unitKey,
            RawLogModel log,
            string roleLabel,
            string expected,
            string actualStepName,
            string summaryMessage)
        {
            return new AnomalyReportItem
            {
                Category = AnomalyCategory.DirectionViolation,
                ScenarioName = $"PortRule:{roleLabel}",
                UnitId = unitKey,
                LogTime = log.LogTime,
                StepInfo = roleLabel,
                ExpectedSignals = expected,
                ActualStepName = actualStepName,
                ActualMessage = log.LogMessage,
                SummaryMessage = summaryMessage,
                LineNo = log.LineNo,
                SourceFileName = log.SourceFileName,
                MatchedLineNumbers = new List<(int, string)> { (log.LineNo, log.SourceFileName) }
            };
        }

        private static List<Regex> CompilePatterns(List<string> patterns)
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

        private static List<CompiledRoleRule> CompileRoleRules(List<PortRoleRule> rules)
        {
            var list = new List<CompiledRoleRule>();
            if (rules == null) return list;
            foreach (var r in rules)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.UnitIdPattern) || r.Role == PortRole.Unassigned) continue;
                var rx = LogPatternMatcher.BuildRegex(r.UnitIdPattern.Trim());
                if (rx != null)
                {
                    list.Add(new CompiledRoleRule
                    {
                        UnitRegex = rx,
                        Role = r.Role,
                        SlotCapacity = r.SlotCapacity
                    });
                }
            }
            return list;
        }

        private static CompiledRoleRule MatchRole(List<CompiledRoleRule> rules, string unitKey)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                if (LogPatternMatcher.IsMatch(rules[i].UnitRegex, unitKey))
                    return rules[i];
            }
            return null;
        }

        private static bool MatchesAny(List<Regex> regexes, string text)
        {
            for (int i = 0; i < regexes.Count; i++)
            {
                if (LogPatternMatcher.IsMatch(regexes[i], text))
                    return true;
            }
            return false;
        }
    }
}
