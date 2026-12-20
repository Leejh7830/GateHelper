using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace GateHelper.LogValidator.Models
{
    /// <summary>
    /// [이상 탐지 2차 / Y2] 설비 독립적 범용 포트 역할 분류.
    /// 특정 설비 용어(STK 등)를 코드에 고정하지 않고 방향성 개념으로 정의합니다.
    /// </summary>
    public enum PortRole
    {
        Unassigned = 0,
        InOnly = 1,
        OutOnly = 2,
        Bidirectional = 3
    }

    /// <summary>
    /// [이상 탐지 2차 / Y2] 포트(UnitID) 패턴과 역할 선언 매핑.
    /// 포트 번호를 하드코딩하지 않고 와일드카드 패턴으로 선언합니다.
    /// </summary>
    public sealed class PortRoleRule
    {
        public string UnitIdPattern { get; set; } = string.Empty;
        public PortRole Role { get; set; } = PortRole.Unassigned;

        /// <summary>
        /// 기본 0(미가정). 명시적으로 1 이상을 선언한 포트에만 슬롯 용량 초과 검사를 적용합니다.
        /// </summary>
        public int SlotCapacity { get; set; } = 0;
    }

    /// <summary>
    /// [이상 탐지 2차 / Y1 & Y2] 설비 독립적 선언 기반 분석 규칙 설정.
    /// _meta/log_validator_rules.json에 저장되며 코드에 신호명/포트 번호를 하드코딩하지 않습니다.
    /// </summary>
    public sealed class LogValidatorRuleConfig
    {
        /// <summary>
        /// [Y1] 유휴 상태(InCycle == false)에서 무시할 리셋/종료 신호 와일드카드 패턴 목록.
        /// 스텝별 IsIdleReset=true 선언과 함께 동작합니다.
        /// </summary>
        public List<string> IdleResetPatterns { get; set; } = new List<string>();

        /// <summary>
        /// [Y2] 반입(IN) 이벤트로 집계할 와일드카드 패턴 목록 (미선언 시 2차 재고/방향 검사 비활성).
        /// </summary>
        public List<string> InEventPatterns { get; set; } = new List<string>();

        /// <summary>
        /// [Y2] 반출(OUT/제거 보고 등 단일 기준) 이벤트로 집계할 와일드카드 패턴 목록.
        /// 이중 차감을 막기 위해 설비당 1개 시점(예: 제거 보고 또는 반출 완료 중 택1)만 선언합니다.
        /// </summary>
        public List<string> OutEventPatterns { get; set; } = new List<string>();

        /// <summary>
        /// [Y2] 포트(UnitID) 역할 선언 목록. 미지정 포트는 Unassigned로 처리되어 오탐 0%를 보장합니다.
        /// </summary>
        public List<PortRoleRule> PortRoles { get; set; } = new List<PortRoleRule>();

        public static LogValidatorRuleConfig CreateDefault()
        {
            return new LogValidatorRuleConfig
            {
                // 기본 프리셋: 일반적인 Boolean/정수 리셋 표기 (설정 화면에서 자유롭게 수정/삭제 가능)
                IdleResetPatterns = new List<string> { "*: OFF", "*: 0" },
                InEventPatterns = new List<string>(),
                OutEventPatterns = new List<string>(),
                PortRoles = new List<PortRoleRule>()
            };
        }

        public bool HasPortLifecycleRules =>
            (PortRoles != null && PortRoles.Count > 0) &&
            ((InEventPatterns != null && InEventPatterns.Count > 0) ||
             (OutEventPatterns != null && OutEventPatterns.Count > 0));
    }

    /// <summary>
    /// [이상 탐지 2차 / Y2] 고정 방향 포트(InOnly/OutOnly) 재고와 양방향(Bidirectional) 포트 이동을 분리 집계한 결과.
    /// </summary>
    public sealed class InventorySummary
    {
        public bool IsConfigured { get; set; }
        public int FixedInCount { get; set; }
        public int FixedOutCount { get; set; }
        public int NetFixedInventory => FixedInCount - FixedOutCount;

        /// <summary>
        /// 로그 시작 전부터 이미 재실 중이던 물량이 반출되어 FixedOutCount > FixedInCount인 경계 건수(실패 아님).
        /// </summary>
        public int BoundaryPreExistingOutCount { get; set; }

        /// <summary>
        /// 양방향(Bidirectional) 포트의 반입/반출 건수 (호기 순재고에 합산하지 않고 별도 분리).
        /// </summary>
        public int BidirectionalInCount { get; set; }
        public int BidirectionalOutCount { get; set; }

        public int DirectionViolationCount { get; set; }
    }
}

namespace GateHelper.LogValidator.Core
{
    using GateHelper.LogValidator.Models;

    /// <summary>
    /// [이상 탐지 2차 / Y1 & Y2] _meta/log_validator_rules.json 로드/저장 매니저.
    /// 기존 3줄 형식 log_validator_config.dat와 완전히 독립되어 하위 호환성을 100% 보존합니다.
    /// </summary>
    public static class LogValidatorRuleConfigManager
    {
        private static readonly string RulesPath = Util.GetMetaPath("log_validator_rules.json");

        public static LogValidatorRuleConfig Current { get; private set; } = LogValidatorRuleConfig.CreateDefault();

        public static void Load()
        {
            try
            {
                string _ = Util.MetaFolder;
                if (!File.Exists(RulesPath))
                {
                    Current = LogValidatorRuleConfig.CreateDefault();
                    return;
                }

                string json = File.ReadAllText(RulesPath);
                var loaded = JsonConvert.DeserializeObject<LogValidatorRuleConfig>(json);
                if (loaded != null)
                {
                    if (loaded.IdleResetPatterns == null) loaded.IdleResetPatterns = new List<string>();
                    if (loaded.InEventPatterns == null) loaded.InEventPatterns = new List<string>();
                    if (loaded.OutEventPatterns == null) loaded.OutEventPatterns = new List<string>();
                    if (loaded.PortRoles == null) loaded.PortRoles = new List<PortRoleRule>();
                    Current = loaded;
                }
                else
                {
                    Current = LogValidatorRuleConfig.CreateDefault();
                }
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, LogManager.Level.Error, "LogValidatorRuleConfig 로드 실패");
                Current = LogValidatorRuleConfig.CreateDefault();
            }
        }

        public static void Save()
        {
            try
            {
                string _ = Util.MetaFolder;
                string json = JsonConvert.SerializeObject(Current ?? LogValidatorRuleConfig.CreateDefault(), Formatting.Indented);
                File.WriteAllText(RulesPath, json);
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, LogManager.Level.Error, "LogValidatorRuleConfig 저장 실패");
            }
        }
    }
}
