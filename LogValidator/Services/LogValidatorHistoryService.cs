using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace GateHelper.LogValidator.Services
{
    public sealed class HistoryFileRef
    {
        public string FilePath { get; set; } = string.Empty;
        public DateTime LastWriteTimeUtc { get; set; } = DateTime.MinValue;
    }

    public sealed class ValidationHistoryEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public DateTime SavedAt { get; set; } = DateTime.Now;
        public List<HistoryFileRef> Files { get; set; } = new List<HistoryFileRef>();
        public string ScenarioDirectory { get; set; } = string.Empty;
        public List<string> CheckedScenarioNames { get; set; } = new List<string>();

        public string BuildDisplayTitle()
        {
            if (Files == null || Files.Count == 0) return "(파일 없음)";
            string firstName = Path.GetFileName(Files[0].FilePath);
            if (string.IsNullOrEmpty(firstName)) firstName = Files[0].FilePath;
            return Files.Count == 1 ? firstName : $"{firstName} 외 {Files.Count - 1}개";
        }
    }

    public enum HistoryAvailabilityStatus
    {
        AllAvailable = 0,
        AllAvailableModified = 1,
        PartialMissing = 2,
        AllMissing = 3
    }

    public sealed class HistoryProbeResult
    {
        public ValidationHistoryEntry Entry { get; set; }
        public HistoryAvailabilityStatus Status { get; set; }
        public List<string> ExistingPaths { get; } = new List<string>();
        public List<string> MissingPaths { get; } = new List<string>();
        public List<string> ModifiedPaths { get; } = new List<string>();

        public string BuildDisplayLine()
        {
            string title = Entry?.BuildDisplayTitle() ?? "(알 수 없음)";
            string timeTag = Entry != null ? Entry.SavedAt.ToString("MM-dd HH:mm") : string.Empty;
            int total = Entry?.Files?.Count ?? 0;

            switch (Status)
            {
                case HistoryAvailabilityStatus.AllMissing:
                    return $"[파일 없음] {title}  ·  {timeTag}";
                case HistoryAvailabilityStatus.PartialMissing:
                    string modTag = ModifiedPaths.Count > 0 ? " · 변경됨" : string.Empty;
                    return $"[일부 누락 {MissingPaths.Count}/{total}{modTag}] {title}  ·  {timeTag}";
                case HistoryAvailabilityStatus.AllAvailableModified:
                    return $"[파일 변경됨] {title}  ·  {timeTag}";
                default:
                    return $"{title}  ·  {timeTag}";
            }
        }
    }

    /// <summary>
    /// [최근 기록 서비스] 검증폼의 최근 분석 세션(파일 묶음 + 수정 시각 + 체크 시나리오)을
    /// 로컬 _meta/log_validator_history.json에 최대 10건(MRU) 저장하고,
    /// 비동기 사전 존재/변경 검사를 제공합니다.
    /// </summary>
    public sealed class LogValidatorHistoryService
    {
        public const int MaxEntries = 10;
        private readonly string _historyPath;

        public LogValidatorHistoryService(string customHistoryPath = null)
        {
            _historyPath = string.IsNullOrWhiteSpace(customHistoryPath)
                ? Util.GetMetaPath("log_validator_history.json")
                : customHistoryPath;
        }

        public List<ValidationHistoryEntry> LoadEntries()
        {
            try
            {
                if (!File.Exists(_historyPath)) return new List<ValidationHistoryEntry>();
                string json = File.ReadAllText(_historyPath);
                var list = JsonConvert.DeserializeObject<List<ValidationHistoryEntry>>(json);
                if (list == null) return new List<ValidationHistoryEntry>();
                return list.Where(e => e != null && e.Files != null && e.Files.Count > 0)
                           .Take(MaxEntries)
                           .ToList();
            }
            catch
            {
                return new List<ValidationHistoryEntry>();
            }
        }

        public void RecordSession(
            IEnumerable<string> filePaths,
            string scenarioDirectory,
            IEnumerable<string> checkedScenarioNames)
        {
            if (filePaths == null) return;
            var cleanPaths = filePaths
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (cleanPaths.Count == 0) return;

            var fileRefs = new List<HistoryFileRef>();
            foreach (string path in cleanPaths)
            {
                DateTime writeUtc = DateTime.MinValue;
                try
                {
                    if (File.Exists(path)) writeUtc = File.GetLastWriteTimeUtc(path);
                    else if (Directory.Exists(path)) writeUtc = Directory.GetLastWriteTimeUtc(path);
                }
                catch { }
                fileRefs.Add(new HistoryFileRef { FilePath = path, LastWriteTimeUtc = writeUtc });
            }

            string keySignature = BuildPathSignature(cleanPaths);
            var entries = LoadEntries();
            entries.RemoveAll(e => string.Equals(
                BuildPathSignature(e.Files.Select(f => f.FilePath)),
                keySignature,
                StringComparison.OrdinalIgnoreCase));

            var newEntry = new ValidationHistoryEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                SavedAt = DateTime.Now,
                Files = fileRefs,
                ScenarioDirectory = scenarioDirectory ?? string.Empty,
                CheckedScenarioNames = (checkedScenarioNames ?? Enumerable.Empty<string>())
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
            };

            entries.Insert(0, newEntry);
            if (entries.Count > MaxEntries)
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);

            SaveEntries(entries);
        }

        public void RemoveEntry(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId)) return;
            var entries = LoadEntries();
            int removed = entries.RemoveAll(e => string.Equals(e.Id, entryId, StringComparison.OrdinalIgnoreCase));
            if (removed > 0) SaveEntries(entries);
        }

        public void ClearAll()
        {
            SaveEntries(new List<ValidationHistoryEntry>());
        }

        public static HistoryProbeResult ProbeEntry(ValidationHistoryEntry entry)
        {
            var probe = new HistoryProbeResult { Entry = entry };
            if (entry == null || entry.Files == null || entry.Files.Count == 0)
            {
                probe.Status = HistoryAvailabilityStatus.AllMissing;
                return probe;
            }

            foreach (var f in entry.Files)
            {
                if (f == null || string.IsNullOrWhiteSpace(f.FilePath)) continue;
                bool exists = false;
                DateTime currentWriteUtc = DateTime.MinValue;
                try
                {
                    if (File.Exists(f.FilePath))
                    {
                        exists = true;
                        currentWriteUtc = File.GetLastWriteTimeUtc(f.FilePath);
                    }
                    else if (Directory.Exists(f.FilePath))
                    {
                        exists = true;
                        currentWriteUtc = Directory.GetLastWriteTimeUtc(f.FilePath);
                    }
                }
                catch
                {
                    exists = false;
                }

                if (!exists)
                {
                    probe.MissingPaths.Add(f.FilePath);
                }
                else
                {
                    probe.ExistingPaths.Add(f.FilePath);
                    if (f.LastWriteTimeUtc != DateTime.MinValue &&
                        currentWriteUtc != DateTime.MinValue &&
                        Math.Abs((currentWriteUtc - f.LastWriteTimeUtc).TotalSeconds) > 2.0)
                    {
                        probe.ModifiedPaths.Add(f.FilePath);
                    }
                }
            }

            if (probe.ExistingPaths.Count == 0)
                probe.Status = HistoryAvailabilityStatus.AllMissing;
            else if (probe.MissingPaths.Count > 0)
                probe.Status = HistoryAvailabilityStatus.PartialMissing;
            else if (probe.ModifiedPaths.Count > 0)
                probe.Status = HistoryAvailabilityStatus.AllAvailableModified;
            else
                probe.Status = HistoryAvailabilityStatus.AllAvailable;

            return probe;
        }

        public Task<List<HistoryProbeResult>> ProbeAllAsync(CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                var entries = LoadEntries();
                var results = new List<HistoryProbeResult>(entries.Count);
                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    results.Add(ProbeEntry(entry));
                }
                return results;
            }, cancellationToken);
        }

        private void SaveEntries(List<ValidationHistoryEntry> entries)
        {
            try
            {
                string dir = Path.GetDirectoryName(_historyPath);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string json = JsonConvert.SerializeObject(entries ?? new List<ValidationHistoryEntry>(), Formatting.Indented);
                File.WriteAllText(_historyPath, json);
            }
            catch
            {
                // 로컬 기록 저장 실패는 주 기능을 방해하지 않음
            }
        }

        private static string BuildPathSignature(IEnumerable<string> paths)
        {
            return string.Join("|", paths
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim().ToUpperInvariant())
                .OrderBy(p => p, StringComparer.Ordinal));
        }
    }
}
