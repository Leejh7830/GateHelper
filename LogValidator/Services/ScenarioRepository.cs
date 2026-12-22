using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.Services
{
    /// <summary>
    /// [4차 구조 분리] 시나리오 JSON 파일의 로드/저장 및 디렉터리 목록 조회를 담당하는 I/O 서비스.
    /// </summary>
    public static class ScenarioRepository
    {
        private static readonly JsonSerializerOptions _readOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly JsonSerializerOptions _writeOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
        };

        public static List<ScenarioStepModel> LoadSteps(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            string json = File.ReadAllText(filePath);
            var steps = JsonSerializer.Deserialize<List<ScenarioStepModel>>(json, _readOptions);
            if (steps != null)
            {
                ScenarioLadderOps.NormalizeSteps(steps);
            }
            return steps;
        }

        public static void SaveSteps(string filePath, List<ScenarioStepModel> steps)
        {
            string json = JsonSerializer.Serialize(steps, _writeOptions);
            File.WriteAllText(filePath, json);
        }

        public static List<ScenarioEvaluator> LoadEvaluatorsFromDirectory(string directoryPath)
        {
            var list = new List<ScenarioEvaluator>();
            if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath))
                return list;

            foreach (var file in Directory.GetFiles(directoryPath, "*.json"))
            {
                list.Add(new ScenarioEvaluator
                {
                    ScenarioName = Path.GetFileNameWithoutExtension(file),
                    Status = EvaluationResultStatus.Ready,
                    Steps = new List<ScenarioStepModel>()
                });
            }
            return list;
        }
    }

    /// <summary>
    /// [사용자 결정: 유닛 템플릿 카드 영속화]
    /// _meta/log_validator_unit_templates.json에 유닛 템플릿 카드(이벤트명 + 마스킹 패턴)를 저장/로드합니다.
    /// 기존 시나리오 파일 형식 및 스텝 복사본 동작과 완전히 독립되어 있습니다.
    /// </summary>
    public static class UnitTemplateRepository
    {
        private static readonly JsonSerializerOptions _readOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly JsonSerializerOptions _writeOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        public static string DefaultFilePath => Util.GetMetaPath("log_validator_unit_templates.json");

        public static List<UnitTemplateModel> LoadTemplates(string customPath = null)
        {
            string path = string.IsNullOrWhiteSpace(customPath) ? DefaultFilePath : customPath;
            var result = new List<UnitTemplateModel>();
            if (!File.Exists(path)) return result;

            try
            {
                string json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<List<UnitTemplateModel>>(json, _readOptions);
                if (loaded == null) return result;

                var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                foreach (var item in loaded)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.EventName) || string.IsNullOrWhiteSpace(item.MaskingPattern))
                        continue;
                    string key = item.EventName.Trim().ToUpperInvariant();
                    if (seen.Add(key))
                    {
                        result.Add(new UnitTemplateModel
                        {
                            EventName = key,
                            MaskingPattern = item.MaskingPattern.Trim()
                        });
                    }
                }
            }
            catch
            {
                // 손상된 카드 파일은 빈 목록으로 안전 복구
            }

            return result;
        }

        public static bool SaveTemplates(List<UnitTemplateModel> templates, string customPath = null)
        {
            return SaveTemplates(templates, out _, customPath);
        }

        public static bool SaveTemplates(List<UnitTemplateModel> templates, out string errorMessage, string customPath = null)
        {
            errorMessage = null;
            string path = string.IsNullOrWhiteSpace(customPath) ? DefaultFilePath : customPath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(templates ?? new List<UnitTemplateModel>(), _writeOptions);
                File.WriteAllText(path, json);
                return true;
            }
            catch (System.Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}
