using System;
using System.Collections.Generic;

namespace GateHelper.LogValidator.Models
{
    public enum AnomalyCategory
    {
        UnexpectedSignal,
        Timeout,
        AckMissing,
        Incomplete
    }

    /// <summary>
    /// [이상 탐지 1차] 이상 우선 화면에 표시되는 개별 이상/경계 리포트 항목.
    /// </summary>
    public sealed class AnomalyReportItem
    {
        public AnomalyCategory Category { get; set; }
        public string ScenarioName { get; set; }
        public string UnitId { get; set; }
        public DateTime LogTime { get; set; } = DateTime.MinValue;
        public string StepInfo { get; set; }
        public string ExpectedSignals { get; set; }
        public string ActualStepName { get; set; }
        public string ActualMessage { get; set; }
        public string SummaryMessage { get; set; }
        public int LineNo { get; set; }
        public string SourceFileName { get; set; }
        public List<(int LineNo, string SourceFileName)> MatchedLineNumbers { get; set; } = new List<(int, string)>();

        public bool IsBoundary => Category == AnomalyCategory.Incomplete;

        public string CategoryLabel
        {
            get
            {
                switch (Category)
                {
                    case AnomalyCategory.UnexpectedSignal: return "UNEXPECTED";
                    case AnomalyCategory.Timeout: return "TIMEOUT";
                    case AnomalyCategory.AckMissing: return "FAILED";
                    case AnomalyCategory.Incomplete: return "INCOMPLETE";
                    default: return "ANOMALY";
                }
            }
        }

        public string DisplayHeader
        {
            get
            {
                string unitTag = string.IsNullOrWhiteSpace(UnitId) || UnitId == "SYSTEM" ? "" : $" [{UnitId}]";
                string timeTag = LogTime == DateTime.MinValue ? "" : $" {LogTime:HH:mm:ss.fff}";
                return $"{ScenarioName}{unitTag} (Line {LineNo}{timeTag})";
            }
        }
    }

    /// <summary>
    /// [이상 탐지 1차] 기존 시나리오별 평가 결과와 이상 우선 통합 결과를 함께 담는 실행 결과 모델.
    /// </summary>
    public sealed class ValidationRunResult
    {
        public List<ScenarioEvaluator> Evaluators { get; set; } = new List<ScenarioEvaluator>();
        public List<AnomalyReportItem> Anomalies { get; set; } = new List<AnomalyReportItem>();
        public int TotalPassedCycles { get; set; }
        public int TotalFailedCycles { get; set; }
        public int TotalIncompleteCycles { get; set; }
        public int UnexpectedSignalCount { get; set; }
        public int TotalAnomalyCount => TotalFailedCycles + UnexpectedSignalCount;
    }
}
