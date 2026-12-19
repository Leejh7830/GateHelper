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
}
