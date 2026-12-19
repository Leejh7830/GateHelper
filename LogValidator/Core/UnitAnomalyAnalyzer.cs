using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.Core
{
    /// <summary>
    /// [4차 구조 분리] 설비 UnitID 정규식 추출, 유닛별 그룹핑, 부모 호기 기준 변칙 로그 탐지를 담당하는 비-UI 분석기.
    /// </summary>
    public static class UnitAnomalyAnalyzer
    {
        public static Regex BuildDynamicUnitRegex(LogValidatorConfig config)
        {
            var combinedList = config?.CombinedEquipmentList;
            if (combinedList == null || combinedList.Count == 0)
            {
                return new Regex(@"J1[EAFP](?:STO|OHS|CNV)\d+(?:\-\d+)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
            }

            string escapedTypes = string.Join("|", combinedList.Select(Regex.Escape));
            string finalPattern = $@"\b({escapedTypes})\d+(?:\-\d+)?\b";
            return new Regex(finalPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
        }

        public static Dictionary<string, List<RawLogModel>> AssignAndGroupUnits(
            List<RawLogModel> totalLogs,
            LogValidatorConfig config)
        {
            if (totalLogs == null || totalLogs.Count == 0)
                return new Dictionary<string, List<RawLogModel>>();

            Regex unitRegex = BuildDynamicUnitRegex(config);

            foreach (var log in totalLogs)
            {
                if (string.IsNullOrEmpty(log.LogMessage))
                {
                    log.UnitID = ValidatorConstants.UNIT_SYSTEM;
                    continue;
                }

                Match match = unitRegex.Match(log.LogMessage);
                log.UnitID = match.Success ? match.Value.ToUpperInvariant() : ValidatorConstants.UNIT_SYSTEM;
            }

            return totalLogs
                .GroupBy(l => l.UnitID)
                .OrderBy(g => g.Key)
                .ToDictionary(g => g.Key, g => g.ToList());
        }

        public static string GetParentUnit(string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || unitId == ValidatorConstants.UNIT_SYSTEM)
                return ValidatorConstants.UNIT_SYSTEM;

            int hyphenIdx = unitId.IndexOf('-');
            return hyphenIdx > 0 ? unitId.Substring(0, hyphenIdx) : unitId;
        }

        public static AnomalyAnalysisResult DetectAnomalies(List<RawLogModel> totalLogs)
        {
            if (totalLogs == null || totalLogs.Count == 0)
                return new AnomalyAnalysisResult { IsEmpty = true };

            var validParents = totalLogs
                .Where(l => !string.IsNullOrEmpty(l.UnitID) && l.UnitID != ValidatorConstants.UNIT_SYSTEM)
                .GroupBy(l => GetParentUnit(l.UnitID))
                .Select(g => new { ParentID = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToList();

            if (validParents.Count == 0)
                return new AnomalyAnalysisResult { IsSystemOnly = true };

            string masterParentId = validParents[0].ParentID;
            var abnormalLogs = totalLogs
                .Where(l => l.UnitID != ValidatorConstants.UNIT_SYSTEM && GetParentUnit(l.UnitID) != masterParentId)
                .OrderBy(l => l.LineNo)
                .ToList();

            var result = new AnomalyAnalysisResult
            {
                MasterParentId = masterParentId,
                AbnormalLogs = abnormalLogs
            };

            if (abnormalLogs.Count == 0)
            {
                result.TooltipText = $"[Master Parent Unit: {masterParentId}]\n백엔드 무결성 스캔 완료: 이질적인 타 호기 데이터가 발견되지 않았습니다.";
            }
            else
            {
                var sb = new StringBuilder();
                sb.AppendLine($"[Master Parent Unit: {masterParentId}]");
                sb.AppendLine("Detected foreign unit logs in this file:");
                sb.AppendLine("-----------------------------------------");
                foreach (var ab in abnormalLogs.Take(15))
                {
                    sb.AppendLine($"Line {ab.LineNo,-5} : ({ab.UnitID})");
                }
                if (abnormalLogs.Count > 15)
                {
                    sb.AppendLine($"... and {abnormalLogs.Count - 15} more lines.");
                }
                result.TooltipText = sb.ToString();
            }

            return result;
        }
    }

    public sealed class AnomalyAnalysisResult
    {
        public bool IsEmpty { get; set; }
        public bool IsSystemOnly { get; set; }
        public string MasterParentId { get; set; }
        public List<RawLogModel> AbnormalLogs { get; set; } = new List<RawLogModel>();
        public string TooltipText { get; set; }
        public int AnomalyCount => AbnormalLogs?.Count ?? 0;
    }
}
