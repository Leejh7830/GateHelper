using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GateHelper.LogValidator.Models;
using Newtonsoft.Json;

namespace GateHelper.LogValidator.Services
{
    public sealed class PresetManifest
    {
        public string Id { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public LogValidatorRuleConfig Rules { get; set; } = new LogValidatorRuleConfig();
    }

    public sealed class PresetApplyResult
    {
        public string PresetId { get; set; } = string.Empty;
        public List<string> AddedFiles { get; } = new List<string>();
        public List<string> OverwrittenFiles { get; } = new List<string>();
        public List<string> SkippedFiles { get; } = new List<string>();
        public bool RulesApplied { get; set; }
        public bool RulesSkipped { get; set; }

        public string FormatSummary()
        {
            string ruleState = RulesApplied ? "규칙 적용됨" : (RulesSkipped ? "기존 규칙 유지(건너뜀)" : "규칙 없음");
            string portHint = RulesApplied
                ? "\n\n※ 포트 번호 대역은 설비마다 다를 수 있으므로, 설정 창에서 포트 역할을 한 번 확인해 주세요."
                : string.Empty;
            return $"[{PresetId} 프리셋 적용 결과]\n" +
                   $"• 시나리오 추가: {AddedFiles.Count}개\n" +
                   $"• 시나리오 덮어씀: {OverwrittenFiles.Count}개\n" +
                   $"• 기존 파일 유지(건너뜀): {SkippedFiles.Count}개\n" +
                   $"• 포트/재고 규칙: {ruleState}{portHint}";
        }
    }

    /// <summary>
    /// [이상 탐지 2차 / 프리셋 팩] 내장된 JSON 데이터 리소스(LogValidator/Presets/<PresetId>/)에서
    /// 시나리오와 규칙을 동적으로 발견·적용하는 설비 독립적 범용 서비스.
    /// C# 코드에는 특정 설비 신호명이나 포트 번호를 일절 하드코딩하지 않습니다.
    /// </summary>
    public sealed class PresetPackService
    {
        private const string ResourcePrefix = "GateHelper.LogValidator.Presets.";
        private readonly Assembly _assembly;

        public PresetPackService(Assembly assembly = null)
        {
            _assembly = assembly ?? typeof(PresetPackService).Assembly;
        }

        public List<PresetManifest> ListAvailablePresets()
        {
            var manifests = new List<PresetManifest>();
            foreach (string resName in _assembly.GetManifestResourceNames())
            {
                if (!resName.StartsWith(ResourcePrefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (!resName.EndsWith(".preset.json", StringComparison.OrdinalIgnoreCase)) continue;

                string json = ReadResourceText(resName);
                if (string.IsNullOrWhiteSpace(json)) continue;

                try
                {
                    var m = JsonConvert.DeserializeObject<PresetManifest>(json);
                    if (m != null && !string.IsNullOrWhiteSpace(m.Id))
                        manifests.Add(m);
                }
                catch
                {
                    // 손상된 리소스는 건너뜀
                }
            }
            return manifests.OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public PresetManifest LoadManifest(string presetId)
        {
            if (string.IsNullOrWhiteSpace(presetId)) return null;
            string targetRes = $"{ResourcePrefix}{presetId}.preset.json";
            string matched = _assembly.GetManifestResourceNames()
                .FirstOrDefault(r => string.Equals(r, targetRes, StringComparison.OrdinalIgnoreCase));
            if (matched == null) return null;

            string json = ReadResourceText(matched);
            return string.IsNullOrWhiteSpace(json) ? null : JsonConvert.DeserializeObject<PresetManifest>(json);
        }

        public List<string> GetScenarioFileNames(string presetId)
        {
            if (string.IsNullOrWhiteSpace(presetId)) return new List<string>();
            string folderPrefix = $"{ResourcePrefix}{presetId}.";
            var files = new List<string>();

            foreach (string resName in _assembly.GetManifestResourceNames())
            {
                if (!resName.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (!resName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;

                string fileName = resName.Substring(folderPrefix.Length);
                if (string.Equals(fileName, "preset.json", StringComparison.OrdinalIgnoreCase)) continue;
                files.Add(fileName);
            }

            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        public bool HasExistingDataConflict(string presetId, string scenarioDirectory, LogValidatorRuleConfig currentRules)
        {
            if (!string.IsNullOrWhiteSpace(scenarioDirectory) && Directory.Exists(scenarioDirectory))
            {
                foreach (string fileName in GetScenarioFileNames(presetId))
                {
                    if (File.Exists(Path.Combine(scenarioDirectory, fileName)))
                        return true;
                }
            }

            if (HasCustomRules(currentRules))
                return true;

            return false;
        }

        /// <summary>
        /// [AA3] 포트 역할/IN·OUT 패턴뿐 아니라 사용자가 유휴 리셋 패턴만 수정한 경우도 사용자 설정으로 보호합니다.
        /// </summary>
        public static bool HasCustomRules(LogValidatorRuleConfig rules)
        {
            if (rules == null) return false;
            if (rules.HasPortLifecycleRules) return true;
            if (rules.InEventPatterns != null && rules.InEventPatterns.Count > 0) return true;
            if (rules.OutEventPatterns != null && rules.OutEventPatterns.Count > 0) return true;
            if (rules.PortRoles != null && rules.PortRoles.Count > 0) return true;

            var defaultIdle = LogValidatorRuleConfig.CreateDefault().IdleResetPatterns;
            var curIdle = rules.IdleResetPatterns ?? new List<string>();
            if (curIdle.Count != defaultIdle.Count) return true;
            for (int i = 0; i < curIdle.Count; i++)
            {
                if (!string.Equals(curIdle[i], defaultIdle[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public PresetApplyResult ApplyPreset(
            string presetId,
            string scenarioDirectory,
            LogValidatorRuleConfig targetRules,
            bool overwriteExistingFiles,
            bool overwriteExistingRules)
        {
            var result = new PresetApplyResult { PresetId = presetId ?? string.Empty };
            var manifest = LoadManifest(presetId);
            if (manifest == null) return result;

            // 1. 시나리오 JSON 파일 전개 (사용자 수정 파일은 overwriteExistingFiles=false일 때 절대 덮어쓰지 않음)
            if (!string.IsNullOrWhiteSpace(scenarioDirectory))
            {
                Directory.CreateDirectory(scenarioDirectory);
                string folderPrefix = $"{ResourcePrefix}{presetId}.";

                foreach (string fileName in GetScenarioFileNames(presetId))
                {
                    string resName = _assembly.GetManifestResourceNames()
                        .FirstOrDefault(r => string.Equals(r, folderPrefix + fileName, StringComparison.OrdinalIgnoreCase));
                    if (resName == null) continue;

                    string destPath = Path.Combine(scenarioDirectory, fileName);
                    bool exists = File.Exists(destPath);
                    if (exists && !overwriteExistingFiles)
                    {
                        result.SkippedFiles.Add(fileName);
                        continue;
                    }

                    string content = ReadResourceText(resName);
                    File.WriteAllText(destPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                    if (exists) result.OverwrittenFiles.Add(fileName);
                    else result.AddedFiles.Add(fileName);
                }
            }

            // 2. 선언 규칙 적용 (기존 사용자 규칙이 있을 때 overwriteExistingRules=false면 유지)
            if (targetRules != null && manifest.Rules != null)
            {
                bool hasCustomRules = HasCustomRules(targetRules);
                if (hasCustomRules && !overwriteExistingRules)
                {
                    result.RulesSkipped = true;
                }
                else
                {
                    targetRules.IdleResetPatterns = new List<string>(manifest.Rules.IdleResetPatterns ?? new List<string>());
                    targetRules.InEventPatterns = new List<string>(manifest.Rules.InEventPatterns ?? new List<string>());
                    targetRules.OutEventPatterns = new List<string>(manifest.Rules.OutEventPatterns ?? new List<string>());
                    targetRules.PortRoles = (manifest.Rules.PortRoles ?? new List<PortRoleRule>())
                        .Select(r => new PortRoleRule
                        {
                            UnitIdPattern = r.UnitIdPattern,
                            Role = r.Role,
                            SlotCapacity = r.SlotCapacity
                        })
                        .ToList();
                    result.RulesApplied = true;
                }
            }

            return result;
        }

        private string ReadResourceText(string resourceName)
        {
            using (var stream = _assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null) return string.Empty;
                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
                {
                    return reader.ReadToEnd();
                }
            }
        }
    }
}
