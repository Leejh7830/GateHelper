using Newtonsoft.Json;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace GateHelper.Dashboard
{
    public static class DashboardManager
    {
        private static readonly object _syncLock = new object();
        public static string DashboardDirectory => Path.Combine(Util.MetaFolder, "dashboard");

        // 암호화된 통계 파일 (.dat) 및 기존 평문 마이그레이션용 (.json)
        public static string StatsFilePath => Path.Combine(DashboardDirectory, "dashboard_stats.dat");
        private static string LegacyStatsFilePath => Path.Combine(DashboardDirectory, "dashboard_stats.json");

        // AES-256 대칭키 (32 bytes) & IV (16 bytes)
        private static readonly byte[] CryptoKey = Encoding.UTF8.GetBytes("GateHelper_DashStats_SecKey_2026");
        private static readonly byte[] CryptoIV = Encoding.UTF8.GetBytes("GH_Dash_IV_2026!");

        public static DashboardStats Stats { get; private set; } = new DashboardStats();

        // 실시간 대시보드 뷰 갱신 이벤트
        public static event Action StatsUpdated;

        private static readonly Stopwatch _sessionStopwatch = new Stopwatch();
        public static DateTime SessionStartTime { get; private set; } = DateTime.Now;

        // 5분 주기 자동 플러시(Flush) 타이머 및 마지막 플러시 시점 세션 분
        private static Timer _flushTimer;
        private static double _lastFlushedMinutes = 0.0;

        // 최근 중요 로그 링 버퍼 (최대 100개)
        private static readonly ConcurrentQueue<DashboardLogItem> _recentLogs = new ConcurrentQueue<DashboardLogItem>();
        private const int MaxRecentLogCount = 100;

        // CPU 사용량 측정용 이전 상태
        private static DateTime _lastCpuSampleTime = DateTime.MinValue;
        private static TimeSpan _lastTotalProcessorTime = TimeSpan.Zero;
        private static double _cachedCpuPercent = 0.0;

        private static bool _isInitialized = false;

        /// <summary>
        /// 프로그램 시작 시 1회 호출하여 통계를 로드하고 세션을 시작합니다.
        /// </summary>
        public static void Initialize()
        {
            lock (_syncLock)
            {
                if (_isInitialized) return;
                _isInitialized = true;

                SessionStartTime = DateTime.Now;
                _sessionStopwatch.Restart();
                _lastFlushedMinutes = 0.0;

                EnsureDashboardDirectory();
                LoadStats();

                Stats.TotalLaunchCount++;
                Stats.LastLaunchDate = DateTime.Now;
                SaveStats();

                // 5분 주기(300초) 가동시간 자동 정산 및 디스크 플러시 타이머 가동
                _flushTimer = new Timer(OnPeriodicFlush, null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));

                // CPU 샘플러 초기화
                try
                {
                    var curProc = Process.GetCurrentProcess();
                    _lastCpuSampleTime = DateTime.UtcNow;
                    _lastTotalProcessorTime = curProc.TotalProcessorTime;
                }
                catch { }
            }
        }

        /// <summary>
        /// 5분마다 백그라운드에서 호출되어 경과된 세션 시간을 정산하고 파일에 안전하게 기록합니다.
        /// </summary>
        private static void OnPeriodicFlush(object state)
        {
            lock (_syncLock)
            {
                if (!_isInitialized) return;

                double currentSessionMins = _sessionStopwatch.Elapsed.TotalMinutes;
                double delta = currentSessionMins - _lastFlushedMinutes;
                if (delta > 0)
                {
                    Stats.TotalUptimeMinutes += delta;
                    _lastFlushedMinutes = currentSessionMins;
                    Stats.LastLaunchDate = DateTime.Now;
                    SaveStats();
                    StatsUpdated?.Invoke();
                }
            }
        }

        /// <summary>
        /// 프로그램 종료 시 호출하여 누적 가동 시간을 최종 정산하고 저장합니다.
        /// </summary>
        public static void OnAppClosing()
        {
            lock (_syncLock)
            {
                if (!_isInitialized) return;

                try { _flushTimer?.Dispose(); } catch { }

                _sessionStopwatch.Stop();
                double currentSessionMins = _sessionStopwatch.Elapsed.TotalMinutes;
                double delta = currentSessionMins - _lastFlushedMinutes;
                if (delta > 0)
                {
                    Stats.TotalUptimeMinutes += delta;
                    _lastFlushedMinutes = currentSessionMins;
                }
                Stats.LastLaunchDate = DateTime.Now;

                SaveStats();
            }
        }

        public static TimeSpan GetSessionUptime()
        {
            return _sessionStopwatch.Elapsed;
        }

        /// <summary>
        /// 누적 정산된 시간 + 마지막 5분 플러시 이후 현재까지 흐른 실시간 분(Minutes)을 합산 반환합니다.
        /// </summary>
        public static double GetEffectiveTotalUptimeMinutes()
        {
            lock (_syncLock)
            {
                double unFlushedSessionMins = Math.Max(0.0, _sessionStopwatch.Elapsed.TotalMinutes - _lastFlushedMinutes);
                return Stats.TotalUptimeMinutes + unFlushedSessionMins;
            }
        }

        #region [ File Load & Save (AES-256 Encrypted) ]

        private static void EnsureDashboardDirectory()
        {
            try
            {
                if (!Directory.Exists(DashboardDirectory))
                {
                    Directory.CreateDirectory(DashboardDirectory);
                }
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, LogManager.Level.Warning, "EnsureDashboardDirectory");
            }
        }

        private static bool TryLoadStatsFromFile(string path, out DashboardStats loaded)
        {
            loaded = null;
            if (!File.Exists(path)) return false;
            try
            {
                byte[] cipherBytes = File.ReadAllBytes(path);
                string json = DecryptString(cipherBytes);
                if (!string.IsNullOrEmpty(json))
                {
                    var parsed = JsonConvert.DeserializeObject<DashboardStats>(json);
                    if (parsed != null)
                    {
                        loaded = parsed;
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, LogManager.Level.Warning, $"Dashboard TryLoadStatsFromFile({Path.GetFileName(path)})");
            }
            return false;
        }

        private static void LoadStats()
        {
            try
            {
                string backupPath = StatsFilePath + ".bak";

                // 1. 암호화된 .dat 파일 정상 로드
                if (TryLoadStatsFromFile(StatsFilePath, out var primaryStats))
                {
                    Stats = primaryStats;
                    EnsureStatsIntegrity();
                    return;
                }

                // 2. 주 파일 손상 시 직전 정상 백업본(.bak)에서 자동 복구 (손상 주 파일을 먼저 제거해 .bak 보존)
                if (TryLoadStatsFromFile(backupPath, out var backupStats))
                {
                    Stats = backupStats;
                    EnsureStatsIntegrity();
                    LogManager.LogMessage("[Dashboard] 주 통계 파일 손상이 감지되어 백업본(.bak)에서 자동 복구했습니다.", LogManager.Level.Warning);
                    try { if (File.Exists(StatsFilePath)) File.Delete(StatsFilePath); } catch { }
                    SaveStats();
                    return;
                }

                // 3. 기존 평문 .json 파일이 존재하는 경우 (마이그레이션)
                if (File.Exists(LegacyStatsFilePath))
                {
                    string json = File.ReadAllText(LegacyStatsFilePath, Encoding.UTF8);
                    Stats = JsonConvert.DeserializeObject<DashboardStats>(json) ?? new DashboardStats();
                    EnsureStatsIntegrity();

                    SaveStats();
                    try { File.Delete(LegacyStatsFilePath); } catch { }
                    return;
                }
            }
            catch (Exception ex)
            {
                LogManager.LogException(ex, LogManager.Level.Warning, "Dashboard LoadStats");
            }

            Stats = new DashboardStats();
            EnsureStatsIntegrity();
        }

        private static void EnsureStatsIntegrity()
        {
            if (Stats.ServerAccessCounts == null)
            {
                Stats.ServerAccessCounts = new Dictionary<string, int>();
            }
            if (Stats.HourlyAccessCounts == null || Stats.HourlyAccessCounts.Length != 24)
            {
                Stats.HourlyAccessCounts = new int[24];
            }
            if (Stats.DailyHourlyAccessCounts == null)
            {
                Stats.DailyHourlyAccessCounts = new Dictionary<string, int[]>();
            }
            string todayStr = DateTime.Today.ToString("yyyy-MM-dd");
            if (Stats.DailyHourlyAccessCounts.Count == 0 && Stats.HourlyAccessCounts != null)
            {
                Stats.DailyHourlyAccessCounts[todayStr] = (int[])Stats.HourlyAccessCounts.Clone();
            }
            if (Stats.CoreFrontUnlockedAchievements == null)
            {
                Stats.CoreFrontUnlockedAchievements = new List<string>();
            }
        }

        public static void SaveStats()
        {
            lock (_syncLock)
            {
                try
                {
                    EnsureDashboardDirectory();
                    string json = JsonConvert.SerializeObject(Stats, Formatting.Indented);
                    byte[] cipherBytes = EncryptString(json);

                    // 원자적 저장 + 직전 정상본 .bak 백업 유지 (쓰기 도중 종료로 인한 전체 초기화 방지)
                    string tempPath = StatsFilePath + ".tmp";
                    string backupPath = StatsFilePath + ".bak";
                    File.WriteAllBytes(tempPath, cipherBytes);

                    if (File.Exists(StatsFilePath))
                    {
                        File.Replace(tempPath, StatsFilePath, backupPath, ignoreMetadataErrors: true);
                    }
                    else
                    {
                        File.Move(tempPath, StatsFilePath);
                    }
                }
                catch (Exception ex)
                {
                    LogManager.LogException(ex, LogManager.Level.Warning, "Dashboard SaveStats");
                }
            }
        }

        public static void ResetStats()
        {
            lock (_syncLock)
            {
                _lastFlushedMinutes = _sessionStopwatch.Elapsed.TotalMinutes;
                Stats = new DashboardStats
                {
                    TotalLaunchCount = 1,
                    TotalUptimeMinutes = 0,
                    FirstLaunchDate = DateTime.Now,
                    LastLaunchDate = DateTime.Now
                };
                SaveStats();
                StatsUpdated?.Invoke();
            }
        }

        private static byte[] EncryptString(string plainText)
        {
            byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
            using (var aes = Aes.Create())
            {
                aes.Key = CryptoKey;
                aes.IV = CryptoIV;
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(plainBytes, 0, plainBytes.Length);
                        cs.FlushFinalBlock();
                    }
                    return ms.ToArray();
                }
            }
        }

        private static string DecryptString(byte[] cipherBytes)
        {
            try
            {
                using (var aes = Aes.Create())
                {
                    aes.Key = CryptoKey;
                    aes.IV = CryptoIV;
                    using (var ms = new MemoryStream())
                    {
                        using (var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Write))
                        {
                            cs.Write(cipherBytes, 0, cipherBytes.Length);
                            cs.FlushFinalBlock();
                        }
                        return Encoding.UTF8.GetString(ms.ToArray());
                    }
                }
            }
            catch (Exception ex)
            {
                LogManager.LogMessage($"대시보드 통계 복호화 실패: {ex.Message}", LogManager.Level.Warning);
                return null;
            }
        }

        #endregion

        #region [ Event Recording Hooks ]

        public static void RecordServerConnect(string serverName)
        {
            if (string.IsNullOrWhiteSpace(serverName)) return;

            lock (_syncLock)
            {
                Stats.TotalConnectAttempts++;
                string key = serverName.Trim();
                if (Stats.ServerAccessCounts.ContainsKey(key))
                {
                    Stats.ServerAccessCounts[key]++;
                }
                else
                {
                    Stats.ServerAccessCounts[key] = 1;
                }

                if (Stats.HourlyAccessCounts == null || Stats.HourlyAccessCounts.Length != 24)
                {
                    Stats.HourlyAccessCounts = new int[24];
                }

                if (Stats.DailyHourlyAccessCounts == null)
                {
                    Stats.DailyHourlyAccessCounts = new Dictionary<string, int[]>();
                }

                string todayKey = DateTime.Today.ToString("yyyy-MM-dd");
                if (!Stats.DailyHourlyAccessCounts.TryGetValue(todayKey, out var todayCounts) || todayCounts == null || todayCounts.Length != 24)
                {
                    todayCounts = new int[24];
                    Stats.DailyHourlyAccessCounts[todayKey] = todayCounts;
                }

                int hour = DateTime.Now.Hour;
                if (hour >= 0 && hour < 24)
                {
                    Stats.HourlyAccessCounts[hour]++;
                    todayCounts[hour]++;
                }

                // 60일 이상 지난 과거 날짜 자동 정리 (초경량 유지)
                if (Stats.DailyHourlyAccessCounts.Count > 60)
                {
                    var cutoff = DateTime.Today.AddDays(-60).ToString("yyyy-MM-dd");
                    var expiredKeys = Stats.DailyHourlyAccessCounts.Keys
                        .Where(k => string.Compare(k, cutoff, StringComparison.Ordinal) < 0)
                        .ToList();
                    foreach (var exp in expiredKeys)
                    {
                        Stats.DailyHourlyAccessCounts.Remove(exp);
                    }
                }

                SaveStats();
                StatsUpdated?.Invoke();
            }
        }

        public static int[] GetHourlyAccessCounts()
        {
            lock (_syncLock)
            {
                if (Stats.HourlyAccessCounts == null || Stats.HourlyAccessCounts.Length != 24)
                {
                    Stats.HourlyAccessCounts = new int[24];
                }
                return (int[])Stats.HourlyAccessCounts.Clone();
            }
        }

        public static int[] GetTodayHourlyCounts()
        {
            lock (_syncLock)
            {
                string todayKey = DateTime.Today.ToString("yyyy-MM-dd");
                if (Stats.DailyHourlyAccessCounts != null &&
                    Stats.DailyHourlyAccessCounts.TryGetValue(todayKey, out var arr) &&
                    arr != null && arr.Length == 24)
                {
                    return (int[])arr.Clone();
                }

                return new int[24];
            }
        }

        public static List<DailyActivityItem> GetWeeklyActivity()
        {
            lock (_syncLock)
            {
                var result = new List<DailyActivityItem>();
                DateTime today = DateTime.Today;

                if (Stats.DailyHourlyAccessCounts == null)
                {
                    Stats.DailyHourlyAccessCounts = new Dictionary<string, int[]>();
                }

                for (int i = 6; i >= 0; i--)
                {
                    DateTime targetDate = today.AddDays(-i);
                    string key = targetDate.ToString("yyyy-MM-dd");
                    bool isToday = (i == 0);

                    int[] hourly = null;
                    if (Stats.DailyHourlyAccessCounts.TryGetValue(key, out var arr) && arr != null && arr.Length == 24)
                    {
                        hourly = (int[])arr.Clone();
                    }
                    else
                    {
                        hourly = new int[24];
                    }

                    int sum = hourly.Sum();
                    string label = isToday ? $"오늘 ({targetDate:ddd})" : $"{targetDate:MM/dd} ({targetDate:ddd})";

                    result.Add(new DailyActivityItem
                    {
                        Date = targetDate,
                        DateLabel = label,
                        HourlyCounts = hourly,
                        TotalCount = sum,
                        IsToday = isToday
                    });
                }

                return result;
            }
        }

        [DllImport("kernel32.dll", EntryPoint = "SetProcessWorkingSetSize", ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern int SetProcessWorkingSetSize(IntPtr process, int minimumWorkingSetSize, int maximumWorkingSetSize);

        /// <summary>
        /// 원클릭 시스템 최적화: 가비지 컬렉션 및 OS 미사용 작업셋(WorkingSet) 즉시 반환
        /// </summary>
        /// <returns>확보된 RAM 용량 (MB)</returns>
        public static double OptimizeSystem()
        {
            lock (_syncLock)
            {
                double beforeMb = 0.0;
                try
                {
                    using (var cur = Process.GetCurrentProcess())
                    {
                        beforeMb = cur.WorkingSet64 / (1024.0 * 1024.0);
                    }
                }
                catch { }

                try
                {
                    GC.Collect(2, GCCollectionMode.Forced);
                    GC.WaitForPendingFinalizers();
                    GC.Collect(2, GCCollectionMode.Forced);

                    using (var cur = Process.GetCurrentProcess())
                    {
                        SetProcessWorkingSetSize(cur.Handle, -1, -1);
                    }
                }
                catch { }

                double afterMb = 0.0;
                try
                {
                    using (var cur = Process.GetCurrentProcess())
                    {
                        afterMb = cur.WorkingSet64 / (1024.0 * 1024.0);
                    }
                }
                catch { }

                return Math.Max(0.0, beforeMb - afterMb);
            }
        }

        public static void RecordAutoLogin(bool isSuccess)
        {
            lock (_syncLock)
            {
                if (isSuccess) Stats.AutoLoginSuccessCount++;
                else Stats.AutoLoginFailureCount++;
                SaveStats();
                StatsUpdated?.Invoke();
            }
        }

        public static void RecordScreenUnlock()
        {
            lock (_syncLock)
            {
                Stats.ScreenUnlockCount++;
                SaveStats();
                StatsUpdated?.Invoke();
            }
        }

        internal static void RecordLogEntry(LogManager.Level level, string caller, string message)
        {
            if (level == LogManager.Level.Error)
            {
                lock (_syncLock) Stats.TotalErrorCount++;
            }
            else if (level == LogManager.Level.Critical)
            {
                lock (_syncLock) Stats.TotalCriticalCount++;
            }

            var item = new DashboardLogItem
            {
                Timestamp = DateTime.Now,
                Level = level.ToString(),
                Caller = caller ?? "",
                Message = message ?? ""
            };

            _recentLogs.Enqueue(item);
            while (_recentLogs.Count > MaxRecentLogCount)
            {
                _recentLogs.TryDequeue(out _);
            }

            if (level == LogManager.Level.Error || level == LogManager.Level.Critical)
            {
                StatsUpdated?.Invoke();
            }
        }

        /// <summary>
        /// 현재까지의 모든 에러/경고 로그를 확인 완료(클리어) 처리하여 시스템 헬스를 정상(Clean)으로 복귀
        /// </summary>
        public static void AcknowledgeErrors()
        {
            lock (_syncLock)
            {
                Stats.LastErrorAcknowledgedTime = DateTime.Now;
                Stats.AcknowledgedErrorCount = Stats.TotalErrorCount;
                Stats.AcknowledgedCriticalCount = Stats.TotalCriticalCount;
                SaveStats();
                StatsUpdated?.Invoke();
            }
        }

        #endregion

        #region [ Data Fetchers & Helpers ]

        public static List<DashboardLogItem> GetRecentLogs(int limit = 50, bool onlyAlerts = false)
        {
            var list = _recentLogs.ToList();

            if (onlyAlerts)
            {
                list = list.Where(x => x.Level == "Warning" || x.Level == "Error" || x.Level == "Critical").ToList();
            }

            // 파일에서도 최근 에러/경고/크리티컬 항목을 보완하여 결합
            var fileLogs = ReadRecentErrorsFromFile(limit);
            foreach (var fl in fileLogs)
            {
                if (!list.Any(x => Math.Abs((x.Timestamp - fl.Timestamp).TotalSeconds) < 2 && x.Message == fl.Message))
                {
                    list.Add(fl);
                }
            }

            if (onlyAlerts)
            {
                list = list.Where(x => x.Level == "Warning" || x.Level == "Error" || x.Level == "Critical").ToList();
            }

            var ackTime = Stats.LastErrorAcknowledgedTime;
            var ordered = list.OrderByDescending(x => x.Timestamp).Take(limit).ToList();
            foreach (var item in ordered)
            {
                item.IsAcknowledged = ackTime.HasValue && item.Timestamp <= ackTime.Value;
            }

            return ordered;
        }

        private static List<DashboardLogItem> ReadRecentErrorsFromFile(int count)
        {
            var result = new List<DashboardLogItem>();
            try
            {
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Log");
                if (!Directory.Exists(logDir)) return result;

                // 최근 3일간의 로그 파일 역순 순회 (가장 최신 파일부터)
                var files = Directory.GetFiles(logDir, "Trace_*.log")
                    .OrderByDescending(f => f)
                    .Take(3)
                    .ToList();

                var koCulture = System.Globalization.CultureInfo.GetCultureInfo("ko-KR");

                foreach (var logFile in files)
                {
                    var fileItems = new List<DashboardLogItem>();
                    using (var fs = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            string upper = line.ToUpperInvariant();
                            if (upper.Contains("[ERROR]") || upper.Contains("[CRITICAL]") || upper.Contains("[WARNING]"))
                            {
                                string level = upper.Contains("[CRITICAL]") ? "Critical" : (upper.Contains("[ERROR]") ? "Error" : "Warning");
                                DateTime dt = DateTime.MinValue;

                                int closeBracket = line.IndexOf(']');
                                if (line.StartsWith("[") && closeBracket > 1)
                                {
                                    string dtStr = line.Substring(1, closeBracket - 1).Trim();
                                    if (!DateTime.TryParse(dtStr, koCulture, System.Globalization.DateTimeStyles.None, out dt))
                                    {
                                        if (!DateTime.TryParse(dtStr, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dt))
                                        {
                                            // 수동 파싱 (예: "2026-10-19 오후 1:32:22")
                                            try
                                            {
                                                string[] parts = dtStr.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                                                if (parts.Length >= 3)
                                                {
                                                    string datePart = parts[0];
                                                    bool isPm = parts[1].Contains("오후") || parts[1].Equals("PM", StringComparison.OrdinalIgnoreCase);
                                                    string timePart = parts[2];
                                                    string[] t = timePart.Split(':');
                                                    if (t.Length >= 3)
                                                    {
                                                        int h = int.Parse(t[0]);
                                                        if (isPm && h < 12) h += 12;
                                                        else if (!isPm && h == 12) h = 0;
                                                        int m = int.Parse(t[1]);
                                                        int s = int.Parse(t[2]);
                                                        string[] d = datePart.Split('-');
                                                        dt = new DateTime(int.Parse(d[0]), int.Parse(d[1]), int.Parse(d[2]), h, m, s);
                                                    }
                                                }
                                            }
                                            catch { }
                                        }
                                    }
                                }

                                if (dt == DateTime.MinValue)
                                {
                                    dt = File.GetLastWriteTime(logFile);
                                }

                                string msg = line;
                                int sepIndex = line.IndexOf("::");
                                string caller = "";
                                if (sepIndex > 0)
                                {
                                    msg = line.Substring(sepIndex + 2).Trim();
                                    int callerStart = line.LastIndexOf(']', sepIndex);
                                    if (callerStart > 0)
                                    {
                                        caller = line.Substring(callerStart + 1, sepIndex - callerStart - 1).Trim();
                                    }
                                }

                                fileItems.Add(new DashboardLogItem
                                {
                                    Timestamp = dt,
                                    Level = level,
                                    Caller = caller,
                                    Message = msg
                                });
                            }
                        }
                    }

                    // 해당 파일의 가장 최근(파일 끝부분) 에러들을 역순으로 수집
                    int needed = count - result.Count;
                    if (needed > 0 && fileItems.Count > 0)
                    {
                        result.AddRange(fileItems.AsEnumerable().Reverse().Take(needed));
                    }

                    if (result.Count >= count) break;
                }
            }
            catch { }

            return result.OrderByDescending(x => x.Timestamp).Take(count).ToList();
        }

        public static List<KeyValuePair<string, int>> GetTopServers(int limit = 5)
        {
            lock (_syncLock)
            {
                if (Stats.ServerAccessCounts == null) return new List<KeyValuePair<string, int>>();
                return Stats.ServerAccessCounts
                    .OrderByDescending(kv => kv.Value)
                    .Take(limit)
                    .ToList();
            }
        }

        public static int GetAiTrendScrapCount()
        {
            try
            {
                string favPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "_meta", "favorite_repos.json");
                if (File.Exists(favPath))
                {
                    string json = File.ReadAllText(favPath, Encoding.UTF8);
                    var items = JsonConvert.DeserializeObject<List<object>>(json);
                    return items?.Count ?? 0;
                }
            }
            catch { }
            return Stats.AiTrendScraps;
        }

        public static int GetCustomKeywordCount()
        {
            try
            {
                string kwPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "_meta", "custom_keywords.json");
                if (File.Exists(kwPath))
                {
                    string json = File.ReadAllText(kwPath, Encoding.UTF8);
                    var items = JsonConvert.DeserializeObject<List<object>>(json);
                    return items?.Count ?? 0;
                }
            }
            catch { }
            return 0;
        }

        public static SystemResourceSnapshot GetResourceSnapshot()
        {
            var snap = new SystemResourceSnapshot();
            snap.SessionUptime = _sessionStopwatch.Elapsed;

            // 1. GateHelper Process (using으로 Process 핸들 즉시 해제)
            try
            {
                using (var curProc = Process.GetCurrentProcess())
                {
                    curProc.Refresh();
                    snap.ProcessRamMb = Math.Round((double)curProc.WorkingSet64 / (1024 * 1024), 1);
                    snap.ProcessPrivateRamMb = Math.Round((double)curProc.PrivateMemorySize64 / (1024 * 1024), 1);
                    snap.ThreadCount = curProc.Threads.Count;
                    snap.HandleCount = curProc.HandleCount;

                    // CPU % 계산
                    DateTime now = DateTime.UtcNow;
                    TimeSpan curTotal = curProc.TotalProcessorTime;
                    if (_lastCpuSampleTime != DateTime.MinValue)
                    {
                        double timeWindowMs = (now - _lastCpuSampleTime).TotalMilliseconds;
                        if (timeWindowMs > 300)
                        {
                            double cpuUsedMs = (curTotal - _lastTotalProcessorTime).TotalMilliseconds;
                            double rawCpu = (cpuUsedMs / (timeWindowMs * Environment.ProcessorCount)) * 100.0;
                            _cachedCpuPercent = Math.Round(Math.Max(0.0, Math.Min(100.0, rawCpu)), 1);

                            _lastCpuSampleTime = now;
                            _lastTotalProcessorTime = curTotal;
                        }
                    }
                    else
                    {
                        _lastCpuSampleTime = now;
                        _lastTotalProcessorTime = curTotal;
                    }
                    snap.ProcessCpuPercent = _cachedCpuPercent;
                }
            }
            catch
            {
                snap.ProcessCpuPercent = 0.0;
            }

            // 2. 네트워크 Ping 측정 (비동기 캐싱)
            TriggerBackgroundPingCheck();
            snap.NetworkPingMs = System.Threading.Interlocked.Read(ref _cachedPingMs);
            snap.NetworkStatusText = _cachedPingStatus;

            // 3. ChromeDriver Status (반환 Process 배열 즉시 Dispose)
            try
            {
                var chromeDrivers = Process.GetProcessesByName("chromedriver");
                try
                {
                    snap.ChromeDriverRunning = chromeDrivers.Length > 0;
                }
                finally
                {
                    foreach (var p in chromeDrivers)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
                snap.IsSeleniumDriverAlive = (MainUI._driver != null);
            }
            catch
            {
                snap.ChromeDriverRunning = false;
                snap.IsSeleniumDriverAlive = false;
            }

            return snap;
        }

        // 네트워크 핑 캐시 (스레드 안전)
        private static long _cachedPingMs = -1;
        private static volatile string _cachedPingStatus = "측정 중";
        private static DateTime _lastPingCheckTime = DateTime.MinValue;
        private static int _isPingChecking = 0;

        public static string FormatPingStatus(long pingMs)
        {
            if (pingMs < 0) return _cachedPingStatus;
            if (pingMs <= 80) return "정상";
            if (pingMs <= 150) return "주의 (지연)";
            return "느림 (지연)";
        }

        private static void TriggerBackgroundPingCheck()
        {
            if ((DateTime.UtcNow - _lastPingCheckTime).TotalSeconds < 3.0) return;
            if (System.Threading.Interlocked.CompareExchange(ref _isPingChecking, 1, 0) != 0) return;

            _lastPingCheckTime = DateTime.UtcNow;

            System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    using (var ping = new System.Net.NetworkInformation.Ping())
                    {
                        var reply = await ping.SendPingAsync("8.8.8.8", 1200);
                        if (reply.Status == System.Net.NetworkInformation.IPStatus.Success)
                        {
                            long ms = reply.RoundtripTime;
                            System.Threading.Interlocked.Exchange(ref _cachedPingMs, ms);
                            _cachedPingStatus = FormatPingStatus(ms);
                        }
                        else
                        {
                            System.Threading.Interlocked.Exchange(ref _cachedPingMs, -1);
                            _cachedPingStatus = "응답 없음";
                        }
                    }
                }
                catch
                {
                    System.Threading.Interlocked.Exchange(ref _cachedPingMs, -1);
                    _cachedPingStatus = "외부 응답 없음 (사내망/오프라인)";
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref _isPingChecking, 0);
                }
            });
        }

        #endregion
    }
}
