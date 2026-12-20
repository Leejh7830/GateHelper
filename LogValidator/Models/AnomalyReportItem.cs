using System;
using System.Collections.Generic;

namespace GateHelper.LogValidator.Models
{
    public enum AnomalyCategory
    {
        UnexpectedSignal,
        Timeout,
        AckMissing,
        DirectionViolation,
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
                    case AnomalyCategory.DirectionViolation: return "DIRECTION";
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
        public int DirectionViolationCount { get; set; }
        public int TotalAnomalyCount => TotalFailedCycles + UnexpectedSignalCount + DirectionViolationCount;

        /// <summary>
        /// [이상 탐지 2차 / Y2] 선언 기반 포트 방향 위반 및 분리 재고 집계 요약.
        /// </summary>
        public InventorySummary Inventory { get; set; } = new InventorySummary();

        /// <summary>
        /// [Y3 / Z3] 파싱/식별 침묵 실패 방지 진단 카운터.
        /// 정상 멀티라인 상세 줄(30~50%)에서의 상시 경고 오탐을 막기 위해
        /// 유효 타임스탬프 비율이 20% 미만인 실제 포맷 불일치 시에만 UI 경고를 점등합니다.
        /// </summary>
        public int TotalLogCount { get; set; }
        public int TimestampFallbackCount { get; set; }
        public int UnidentifiedUnitCount { get; set; }
        public bool AllUnitsUnidentified => TotalLogCount > 0 && UnidentifiedUnitCount == TotalLogCount;
        public bool HasTimestampFormatWarning =>
            TotalLogCount > 0 &&
            TimestampFallbackCount > 0 &&
            ((double)(TotalLogCount - TimestampFallbackCount) / TotalLogCount) < 0.20;
    }
}
