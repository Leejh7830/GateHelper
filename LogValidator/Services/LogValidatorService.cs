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
        private readonly WatchSetAnalyzer _watchSetAnalyzer = new WatchSetAnalyzer();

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

            // [Q5] 서로 다른 폴더의 동명 파일은 최소 고유 상위 경로 접미사로 충돌 없이 구분
            var disambiguatedMap = BuildDisambiguatedNameMap(filePaths);

            foreach (string filePath in filePaths)
            {
                if (!File.Exists(filePath)) continue;

                try
                {
                    string fileName = Path.GetFileName(filePath);
                    string logType = ResolveLogType(fileName);
                    string sourceFileName = disambiguatedMap.TryGetValue(filePath, out string mapped)
                        ? mapped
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

        private static Dictionary<string, string> BuildDisambiguatedNameMap(List<string> filePaths)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var groups = filePaths.GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);

            foreach (var grp in groups)
            {
                var items = grp.ToList();
                if (items.Count == 1)
                {
                    map[items[0]] = grp.Key;
                    continue;
                }

                // 충돌하는 파일들끼리 고유해질 때까지 상위 폴더 세그먼트를 1단계씩 확장
                var splitParts = items.ToDictionary(
                    f => f,
                    f => f.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries),
                    StringComparer.OrdinalIgnoreCase);

                int depth = 2;
                int maxDepth = splitParts.Values.Max(p => p.Length);
                while (depth < maxDepth)
                {
                    var candidates = items.Select(f => TakeLastSegments(splitParts[f], depth)).ToList();
                    if (candidates.Distinct(StringComparer.OrdinalIgnoreCase).Count() == items.Count)
                        break;
                    depth++;
                }

                foreach (var f in items)
                {
                    map[f] = TakeLastSegments(splitParts[f], depth);
                }
            }

            return map;
        }

        private static string TakeLastSegments(string[] parts, int count)
        {
            int take = Math.Min(count, parts.Length);
            return string.Join("/", parts.Skip(parts.Length - take));
        }

        private static List<string> ResolveFilePaths(IEnumerable<string> droppedPaths, List<string> warnings)
        {
            var result = new List<string>();
            if (droppedPaths == null) return result;

            var seenFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var visitedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var supportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".log", ".txt" };

            foreach (string path in droppedPaths)
            {
                if (string.IsNullOrWhiteSpace(path)) continue;

                if (Directory.Exists(path))
                {
                    CollectFilesRecursive(path, supportedExtensions, seenFullPaths, visitedDirs, result, warnings, isRoot: true);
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
            HashSet<string> visitedDirs,
            List<string> result,
            List<string> warnings,
            bool isRoot = false)
        {
            try
            {
                string fullDir = Path.GetFullPath(directory);
                if (!visitedDirs.Add(fullDir)) return;

                // [Q5 / R1] 사용자가 직접 드롭한 루트 정션/심볼릭 링크는 허용하고, 하위 폴더부터만 ReparsePoint 순환 차단
                if (!isRoot)
                {
                    var attr = File.GetAttributes(fullDir);
                    if ((attr & FileAttributes.ReparsePoint) != 0)
                    {
                        warnings.Add($"{directory}: 심볼릭 링크/정션 폴더는 순환 방지를 위해 건너뜁니다.");
                        return;
                    }
                }

                foreach (string file in Directory.GetFiles(fullDir))
                {
                    if (!supportedExtensions.Contains(Path.GetExtension(file))) continue;
                    string full = Path.GetFullPath(file);
                    if (seenFullPaths.Add(full))
                        result.Add(full);
                }

                foreach (string subDir in Directory.GetDirectories(fullDir))
                {
                    CollectFilesRecursive(subDir, supportedExtensions, seenFullPaths, visitedDirs, result, warnings, isRoot: false);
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
            string scenarioDirectory,
            System.Threading.CancellationToken cancellationToken = default)
        {
            var targetEvaluators = new List<ScenarioEvaluator>();
            var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            foreach (var eval in checkedEvaluators)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string fullPath = Path.Combine(scenarioDirectory, $"{eval.ScenarioName}.json");
                if (!File.Exists(fullPath)) continue;

                string json = File.ReadAllText(fullPath);
                var steps = JsonSerializer.Deserialize<List<ScenarioStepModel>>(json, jsonOptions);
                if (steps == null) continue;

                // [Q4] 구버전/수동 편집 JSON에 Optional 그룹이 들어 있으면 정책에 맞게 정규화
                foreach (var st in steps)
                {
                    if (st.GroupId > 0 && st.IsOptional)
                        st.IsOptional = false;
                }

                eval.Steps = steps;
                eval.CurrentStepIndex = 0;
                eval.Status = EvaluationResultStatus.Ready;
                targetEvaluators.Add(eval);
            }

            return _engine.Validate(rawLogs, targetEvaluators, cancellationToken);
        }

        /// <summary>
        /// [LV-8 / Q1] UI 스레드 프리징 및 컬렉션/객체 경합 방지를 위해
        /// 로그 리스트 스냅샷 + 평가 객체 복제본으로 격리 실행하는 비동기 검증 메서드.
        /// </summary>
        public Task<List<ScenarioEvaluator>> RunValidationAsync(
            List<RawLogModel> rawLogs,
            IEnumerable<ScenarioEvaluator> checkedEvaluators,
            string scenarioDirectory,
            System.Threading.CancellationToken cancellationToken = default)
        {
            var logSnapshot = rawLogs != null ? new List<RawLogModel>(rawLogs) : new List<RawLogModel>();
            var clonedEvaluators = (checkedEvaluators ?? Enumerable.Empty<ScenarioEvaluator>())
                .Select(e => new ScenarioEvaluator
                {
                    ScenarioName = e.ScenarioName,
                    Status = EvaluationResultStatus.Ready
                })
                .ToList();

            return Task.Run(() => RunValidation(logSnapshot, clonedEvaluators, scenarioDirectory, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// [이상 탐지 1·2차] 기존 시나리오 검증 + Watch-Set 비기대 신호 + 선언 기반 포트 방향/재고 + 파싱 진단을 비동기 산출합니다.
        /// </summary>
        public Task<ValidationRunResult> RunValidationWithAnomaliesAsync(
            List<RawLogModel> rawLogs,
            IEnumerable<ScenarioEvaluator> checkedEvaluators,
            string scenarioDirectory,
            System.Threading.CancellationToken cancellationToken = default,
            LogValidatorRuleConfig ruleConfig = null)
        {
            var logSnapshot = rawLogs != null ? new List<RawLogModel>(rawLogs) : new List<RawLogModel>();
            var clonedEvaluators = (checkedEvaluators ?? Enumerable.Empty<ScenarioEvaluator>())
                .Select(e => new ScenarioEvaluator
                {
                    ScenarioName = e.ScenarioName,
                    Status = EvaluationResultStatus.Ready
                })
                .ToList();

            var effectiveRules = ruleConfig;
            if (effectiveRules == null)
            {
                LogValidatorRuleConfigManager.Load();
                effectiveRules = LogValidatorRuleConfigManager.Current;
            }

            return Task.Run(() =>
            {
                var loadedEvaluators = new List<ScenarioEvaluator>();
                foreach (var eval in clonedEvaluators)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string fullPath = Path.Combine(scenarioDirectory, $"{eval.ScenarioName}.json");
                    var steps = ScenarioRepository.LoadSteps(fullPath);
                    if (steps == null) continue;

                    eval.Steps = steps;
                    eval.CurrentStepIndex = 0;
                    eval.Status = EvaluationResultStatus.Ready;
                    loadedEvaluators.Add(eval);
                }

                return _watchSetAnalyzer.Analyze(logSnapshot, loadedEvaluators, cancellationToken, effectiveRules);
            }, cancellationToken);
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
