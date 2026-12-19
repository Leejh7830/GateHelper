using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.Services
{
    /// <summary>
    /// LogValidatorForm에서 비즈니스 로직을 분리한 서비스 클래스.
    /// 파일 로딩/분류/정렬 및 시나리오 검증 실행을 담당합니다.
    /// </summary>
    public class LogValidatorService
    {
        private readonly LogParser _logParser = new LogParser();
        private readonly LogValidatorEngine _engine = new LogValidatorEngine();

        private static readonly Dictionary<string, string> _logTypeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "VARIABLE_TRACE", "PLC" },
            { "ERROR",          "ALARM" },
            { "ALARM",          "ALARM" },
            { "TRANSFER",       "TRANSFER" },
        };

        /// <summary>
        /// 직전 LoadLogFilesAsync 호출 중 읽기 실패·권한 오류로 건너뛴 파일/폴더 경고 목록.
        /// </summary>
        public List<string> LastLoadWarnings { get; private set; } = new List<string>();

        /// <summary>
        /// 드롭된 경로들(파일 or 폴더 혼합 가능)을 파싱하고 시간순 정렬된 통합 로그 리스트를 반환합니다.
        /// 중복 경로 제거, 동명 파일 구분, 개별 파일 오류 격리를 보장합니다.
        /// </summary>
        public async Task<List<RawLogModel>> LoadLogFilesAsync(IEnumerable<string> droppedPaths)
        {
            var allLogs = new List<RawLogModel>();
            var warnings = new List<string>();
            var filePaths = ResolveFilePaths(droppedPaths, warnings);

            // 동명 파일이 서로 다른 폴더에서 들어온 경우 상위 폴더명을 붙여 구분
            var nameCounts = filePaths
                .GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

            foreach (string filePath in filePaths)
            {
                if (!File.Exists(filePath)) continue;

                try
                {
                    string fileName = Path.GetFileName(filePath);
                    string logType = ResolveLogType(fileName);
                    string sourceFileName = (nameCounts.TryGetValue(fileName, out int count) && count > 1)
                        ? BuildDisambiguatedName(filePath)
                        : fileName;

                    var parsed = await _logParser.ParseLogFileAsync(filePath, logType, sourceFileName);
                    allLogs.AddRange(parsed);
                }
                catch (Exception ex)
                {
                    warnings.Add($"{Path.GetFileName(filePath)}: {ex.Message}");
                }
            }

            LastLoadWarnings = warnings;

            return allLogs
                .OrderBy(l => l.LogTime)
                .ThenBy(l => l.SourceFileName)
                .ThenBy(l => l.LineNo)
                .ToList();
        }

        private static string BuildDisambiguatedName(string filePath)
        {
            string fileName = Path.GetFileName(filePath);
            string dir = Path.GetDirectoryName(filePath);
            string parentName = string.IsNullOrEmpty(dir) ? string.Empty : Path.GetFileName(dir);
            return string.IsNullOrEmpty(parentName) ? fileName : $"{parentName}/{fileName}";
        }

        private static List<string> ResolveFilePaths(IEnumerable<string> droppedPaths, List<string> warnings)
        {
            var result = new List<string>();
            if (droppedPaths == null) return result;

            var seenFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var supportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".log", ".txt" };

            foreach (string path in droppedPaths)
            {
                if (string.IsNullOrWhiteSpace(path)) continue;

                if (Directory.Exists(path))
                {
                    CollectFilesRecursive(path, supportedExtensions, seenFullPaths, result, warnings);
                }
                else if (File.Exists(path) && supportedExtensions.Contains(Path.GetExtension(path)))
                {
                    string full = Path.GetFullPath(path);
                    if (seenFullPaths.Add(full))
                        result.Add(full);
                }
            }

            return result;
        }

        private static void CollectFilesRecursive(
            string directory,
            HashSet<string> supportedExtensions,
            HashSet<string> seenFullPaths,
            List<string> result,
            List<string> warnings)
        {
            try
            {
                foreach (string file in Directory.GetFiles(directory))
                {
                    if (!supportedExtensions.Contains(Path.GetExtension(file))) continue;
                    string full = Path.GetFullPath(file);
                    if (seenFullPaths.Add(full))
                        result.Add(full);
                }

                foreach (string subDir in Directory.GetDirectories(directory))
                {
                    CollectFilesRecursive(subDir, supportedExtensions, seenFullPaths, result, warnings);
                }
            }
            catch (Exception ex)
            {
                warnings.Add($"{directory}: {ex.Message}");
            }
        }

        /// <summary>
        /// 체크된 시나리오들을 JSON에서 로드하고 검증을 동기 실행합니다.
        /// </summary>
        public List<ScenarioEvaluator> RunValidation(
            List<RawLogModel> rawLogs,
            IEnumerable<ScenarioEvaluator> checkedEvaluators,
            string scenarioDirectory)
        {
            var targetEvaluators = new List<ScenarioEvaluator>();
            var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            foreach (var eval in checkedEvaluators)
            {
                string fullPath = Path.Combine(scenarioDirectory, $"{eval.ScenarioName}.json");
                if (!File.Exists(fullPath)) continue;

                string json = File.ReadAllText(fullPath);
                var steps = JsonSerializer.Deserialize<List<ScenarioStepModel>>(json, jsonOptions);
                if (steps == null) continue;

                eval.Steps = steps;
                eval.CurrentStepIndex = 0;
                eval.Status = EvaluationResultStatus.Ready;
                targetEvaluators.Add(eval);
            }

            return _engine.Validate(rawLogs, targetEvaluators);
        }

        /// <summary>
        /// [LV-8] UI 스레드 프리징 방지를 위한 비동기 검증 실행 메서드.
        /// </summary>
        public Task<List<ScenarioEvaluator>> RunValidationAsync(
            List<RawLogModel> rawLogs,
            IEnumerable<ScenarioEvaluator> checkedEvaluators,
            string scenarioDirectory)
        {
            var evaluatorSnapshot = checkedEvaluators?.ToList() ?? new List<ScenarioEvaluator>();
            return Task.Run(() => RunValidation(rawLogs, evaluatorSnapshot, scenarioDirectory));
        }

        private static string ResolveLogType(string fileName)
        {
            string upper = fileName.ToUpperInvariant();
            foreach (var entry in _logTypeMap)
            {
                if (upper.Contains(entry.Key))
                    return entry.Value;
            }
            return "UNKNOWN";
        }
    }
}
