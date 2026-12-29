using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions; // 상단 using 추가
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public class ChromeDriverManager
    {
        private int _aliveConsecutiveFails = 0;          // 연속 실패 횟수
        private const int AliveFailThreshold = 2;        // 이 횟수 이상 연속 실패해야 OFF로 간주
        private DateTime _lastAliveSuccessUtc = DateTime.MinValue;

        #region [Ver3. Using Selenium Manager]
        public static IWebDriver InitializeDriverWithSeleniumManager(Config config)
        {
            try
            {
                // 1) Chrome 실행 경로 확인
                string chromePath = config.ChromePath;
                if (string.IsNullOrEmpty(chromePath) || !File.Exists(chromePath))
                {
                    chromePath = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
                    if (!File.Exists(chromePath))
                        chromePath = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
                    if (!File.Exists(chromePath))
                        chromePath = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            @"Google\Chrome\Application\chrome.exe");
                }
                if (!File.Exists(chromePath))
                    throw new Exception($"Chrome 실행 파일을 찾을 수 없습니다.\n경로: {chromePath}");

                // 2) (선택) 진단 로그
                // Environment.SetEnvironmentVariable("SE_MANAGER_DIAGNOSTICS", "1");
                // Environment.SetEnvironmentVariable("SE_DOWNLOAD_PATH", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "selenium"));

                // 2.1) Chrome 버전 로깅
                var chromeFvi = FileVersionInfo.GetVersionInfo(chromePath);
                var chromeVersion = chromeFvi?.FileVersion ?? "unknown";
                LogMessage($"Chrome detected. Path={chromePath}, Version={chromeVersion}", Level.Info);

                // 3) 옵션 생성
                ChromeOptions options = ChromeDriverOptionSet(chromePath);

                // 4) 실행 폴더에 로컬 chromedriver.exe가 있으면 Selenium Manager(외부 다운로드)를 우회해 최우선 실행
                string localDriverDir = AppDomain.CurrentDomain.BaseDirectory;
                string localDriverPath = Path.Combine(localDriverDir, "chromedriver.exe");
                ChromeDriverService service;
                if (File.Exists(localDriverPath))
                {
                    LogLocalDriverIntegrity(localDriverPath);
                    LogMessage($"[로컬 드라이버 우선] 실행 폴더의 chromedriver.exe를 직접 사용합니다: {localDriverPath}", Level.Info);
                    service = ChromeDriverService.CreateDefaultService(localDriverDir);
                }
                else
                {
                    service = ChromeDriverService.CreateDefaultService();
                }
                service.HideCommandPromptWindow = true;
                service.SuppressInitialDiagnosticInformation = true;

                // 5) 드라이버 생성 -> Selenium Manager가 자동 해석/다운로드/캐시 사용
                var driver = new ChromeDriver(service, options, TimeSpan.FromSeconds(120));

                // 6) 드라이버 실제 경로 탐색(재시도 + WMI 폴백)
                string resolvedPath = null;
                for (int i = 0; i < 3 && string.IsNullOrEmpty(resolvedPath); i++)
                {
                    resolvedPath = TryGetRunningChromeDriverPath()
                                   ?? TryGetRunningChromeDriverPathViaWmi()
                                   ?? TryLocateChromeDriver();
                    if (string.IsNullOrEmpty(resolvedPath))
                        Thread.Sleep(300);
                }

                if (!string.IsNullOrEmpty(resolvedPath) && File.Exists(resolvedPath))
                {
                    // (로그 부분) FileVersionInfo 대신 보강된 버전 추출 사용
                    var driverVersion = TryGetDriverVersion(resolvedPath);
                    var source = DescribeDriverSource(resolvedPath);
                    var lastWriteUtc = File.GetLastWriteTimeUtc(resolvedPath);
                    var isFresh = (DateTime.UtcNow - lastWriteUtc) <= TimeSpan.FromMinutes(5);

                    LogMessage($"Driver resolved. DriverVersion={driverVersion}, Path={resolvedPath}, Source={source}", Level.Info);
                    LogMessage(isFresh ? "NEW Driver downloaded." : "Driver reused from cache.", Level.Info);
                }
                else
                {
                    LogMessage("Driver path not resolved by probes. Selenium Manager may still be managing it internally.", Level.Info);
                }

                return driver;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                throw;
            }
        }

        // 드라이버 파일 경로로 캐시 출처 설명
        private static string DescribeDriverSource(string path)
        {
            try
            {
                string p = path.Replace('/', '\\').ToLowerInvariant();
                string baseDir = AppDomain.CurrentDomain.BaseDirectory.Replace('/', '\\').ToLowerInvariant();
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                                   .Replace('/', '\\').ToLowerInvariant();
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                                     .Replace('/', '\\').ToLowerInvariant();

                if (p.Contains("\\.wdm\\")) return "WebDriverManager cache";
                if (p.StartsWith(Path.Combine(localApp, "selenium").ToLowerInvariant())) return "Selenium Manager cache";
                if (p.StartsWith(Path.Combine(userProfile, ".cache", "selenium").ToLowerInvariant())) return "Selenium Manager cache (.cache)";
                if (p.StartsWith(baseDir)) return "App base directory";

                var pathEnv = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                              .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                              .Select(d => d.Trim().Replace('/', '\\').ToLowerInvariant());
                if (pathEnv.Any(d => p.StartsWith(d))) return "PATH folder";

                return "Unknown";
            }
            catch
            {
                return "Unknown";
            }
        }

        // 드라이버 파일에서 버전을 최대한 정확히 추출
        private static string TryGetDriverVersion(string driverPath)
        {
            try
            {
                // 1) 파일 메타데이터 시도
                var fvi = FileVersionInfo.GetVersionInfo(driverPath);
                var v = !string.IsNullOrWhiteSpace(fvi?.FileVersion) ? fvi.FileVersion : fvi?.ProductVersion;
                if (!string.IsNullOrWhiteSpace(v)) return v;

                // 2) 경로(폴더명)에서 추출: ...\123.0.6312.122\chromedriver.exe
                var dir = Path.GetDirectoryName(driverPath);
                var m = Regex.Match(dir ?? "", @"\d+\.\d+\.\d+\.\d+");
                if (m.Success) return m.Value;

                // 3) 실행 결과에서 추출: "ChromeDriver 123.0.6312.122 (..)"
                var psi = new ProcessStartInfo
                {
                    FileName = driverPath,
                    Arguments = "--version",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var proc = Process.Start(psi))
                {
                    var output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(3000);
                    var m2 = Regex.Match(output ?? "", @"\d+\.\d+\.\d+\.\d+");
                    if (m2.Success) return m2.Value;
                }
            }
            catch { /* 무시하고 아래로 */ }
            return "unknown";
        }

        #endregion Ver3. Selenium Manager 사용










        private static string TryGetRunningChromeDriverPath()
        {
            try
            {
                var procs = Process.GetProcessesByName("chromedriver");
                Process latest = null;
                foreach (var p in procs)
                {
                    try
                    {
                        if (latest == null || p.StartTime > latest.StartTime)
                            latest = p;
                    }
                    catch { }
                }
                if (latest != null)
                {
                    try
                    {
                        return latest.MainModule != null ? latest.MainModule.FileName : null;
                    }
                    catch { } // MainModule 권한 문제시 null
                }
            }
            catch { }
            return null;
        }

        private static string TryLocateChromeDriver()
        {
            // 1) 실행 폴더
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidate = Path.Combine(baseDir, "chromedriver.exe");
            if (File.Exists(candidate)) return candidate;

            // 2) WebDriverManager 캐시: %USERPROFILE%\.wdm\...
            try
            {
                var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var wdmRoot = Path.Combine(userProfile, ".wdm");
                if (Directory.Exists(wdmRoot))
                {
                    var files = Directory.GetFiles(wdmRoot, "chromedriver.exe", SearchOption.AllDirectories);
                    var latest = files
                        .Select(f => new FileInfo(f))
                        .OrderByDescending(fi => fi.LastWriteTimeUtc)
                        .FirstOrDefault();
                    if (latest != null) return latest.FullName;
                }
            }
            catch { }

            // 3) Selenium Manager 캐시: %LOCALAPPDATA%\selenium\...
            try
            {
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var seRoot = Path.Combine(localAppData, "selenium");
                if (Directory.Exists(seRoot))
                {
                    var files = Directory.GetFiles(seRoot, "chromedriver.exe", SearchOption.AllDirectories);
                    var latest = files
                        .Select(f => new FileInfo(f))
                        .OrderByDescending(fi => fi.LastWriteTimeUtc)
                        .FirstOrDefault();
                    if (latest != null) return latest.FullName;
                }
            }
            catch { }

            // 4) PATH 내 디렉터리 스캔
            try
            {
                var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                foreach (var dir in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = dir.Trim();
                    if (!Directory.Exists(trimmed)) continue;
                    var path = Path.Combine(trimmed, "chromedriver.exe");
                    if (File.Exists(path)) return path;
                }
            }
            catch { }

            return null;
        }

        private static string TryGetRunningChromeDriverPathViaWmi()
        {
            try
            {
                // System.Management 네임스페이스 필요
                using (var searcher = new System.Management.ManagementObjectSearcher(
                    "SELECT ExecutablePath FROM Win32_Process WHERE Name = 'chromedriver.exe'"))
                {
                    foreach (var obj in searcher.Get())
                    {
                        var path = obj["ExecutablePath"] as string;
                        if (!string.IsNullOrEmpty(path))
                            return path;
                    }
                }
            }
            catch { }
            return null;
        }



        public static ChromeOptions ChromeDriverOptionSet(string chromePath)
        {
            var options = new ChromeOptions();
            options.BinaryLocation = chromePath;
            options.AddArgument("--start-maximized");
            options.AddArgument("--disable-notifications");
            options.AddArgument("--remote-debugging-port=9222");
            options.AddArgument("--no-sandbox");
            options.AddArgument("--disable-dev-shm-usage");
            options.AddArgument("--ignore-certificate-errors"); // SSL 인증서 오류 무시

            // MDOHelper 등 외부 프로토콜 팝업 허용 처리 (Dictionary 형태로 전달해야 정상 적용됨)
            var excludedSchemes = new System.Collections.Generic.Dictionary<string, object>
            {
                { "mdohelper", false },
                { "MDOhelper", false },
                { "MDOHelper", false }
            };
            options.AddUserProfilePreference("protocol_handler.excluded_schemes", excludedSchemes);

            options.UnhandledPromptBehavior = UnhandledPromptBehavior.Ignore;
            return options;
        }

        // Driver 체크용
        public bool IsDriverAlive(IWebDriver _driver)
        {
            if (_driver == null) return false;

            // // 1) 알림(Alert) 존재 시 '살아있음'으로 간주 (확인/닫기 누르지 않음)
            try
            {
                var _ = _driver.SwitchTo().Alert();
                ResetAliveFails();
                return true;
            }
            catch (NoAlertPresentException)
            {
                // 알림 없음 → 다음 체크 진행
            }
            catch (WebDriverException)
            {
                // 드문 환경에서 Alert 조회가 WebDriverException을 던질 수 있음 → 다음 체크 진행
            }

            // // 2) 윈도우 핸들 조회로 세션 생존 확인
            try
            {
                var handles = _driver.WindowHandles;
                if (handles != null && handles.Count > 0)
                {
                    ResetAliveFails();
                    return true;
                }
            }
            catch (WebDriverException)
            {
                // 일시 예외 가능 → 연속 실패 카운트로 완화 처리
            }

            // // 3) 여기까지 왔으면 이번 회차는 '실패 1회'로 카운트
            _aliveConsecutiveFails++;

            // // 연속 실패가 임계치 미만이면 '일시 오류'로 보고 여전히 Alive 취급
            if (_aliveConsecutiveFails < AliveFailThreshold)
            {
                return true;
            }

            // // 연속으로 충분히 실패했을 때만 OFF 판정
            return false;
        }

        // // Alive 성공 시 카운터 리셋
        private void ResetAliveFails()
        {
            _aliveConsecutiveFails = 0;
            _lastAliveSuccessUtc = DateTime.UtcNow;
        }

        // Network 체크용
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };

        public async Task<bool> IsInternetAvailableAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("http://clients3.google.com/generate_204");
                return response.IsSuccessStatusCode || (int)response.StatusCode == 204;
            }
            catch { return false; }
        }

        // 25.08.14 Added - Driver Check
        public bool IsDriverReady(IWebDriver _driver)
        {
            // _driver 객체가 있고, 드라이버가 활성화된 상태인지 확인합니다.
            if (_driver != null && IsDriverAlive(_driver))
            {
                return true;
            }

            // 드라이버가 준비되지 않았을 경우, 메시지 박스를 띄웁니다.
            MessageBox.Show("ChromeDriver가 OFF 상태입니다. [Start]버튼을 눌러 드라이버를 실행해주세요.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        // ChromeDriver 종료
        public static void CloseDriver(IWebDriver driver)
        {
            // 드라이버 종료 시도
            if (driver != null)
            {
                try
                {
                    driver.Quit();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"드라이버 종료 오류: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    LogException(ex, Level.Error);
                }
                finally
                {
                    LogMessage("ChromeDriver 종료", Level.Info);
                }
            }

            try // 25.03.27 Added - 백그라운드 chromedriver 프로세스 강제 종료
            {
                foreach (var process in Process.GetProcessesByName("chromedriver"))
                {
                    process.Kill();
                }
                // LogMessage("남아있는 ChromeDriver 프로세스 강제 종료", Level.Info);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
            }
        }

        // [SEC5] 로컬 chromedriver.exe 실행 전 SHA-256 해시 및 코드 서명 여부 기준선 비교 로깅 (차단 없이 변경 감지)
        private static void LogLocalDriverIntegrity(string driverPath)
        {
            try
            {
                string fullSha256;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var fs = new FileStream(driverPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] hash = sha.ComputeHash(fs);
                    fullSha256 = BitConverter.ToString(hash).Replace("-", "");
                }
                string shortSha = fullSha256.Length >= 16 ? fullSha256.Substring(0, 16) : fullSha256;

                string signer = string.Empty;
                try
                {
                    using (var cert = System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(driverPath))
                    {
                        signer = cert?.Subject ?? string.Empty;
                    }
                }
                catch { }

                string signLabel = string.IsNullOrEmpty(signer) ? "미서명 바이너리" : $"서명={signer}";
                string baselinePath = Util.GetMetaPath("driver_integrity.dat");

                if (!TryReadDriverBaseline(baselinePath, out string prevSha256, out string prevSigner))
                {
                    // 최초 실행·배포본·초기화 등 이전 기준선이 없으면 현재 상태를 기준선으로 저장하고 Info로 기록 (오탐 Warning 방지)
                    TrySaveDriverBaseline(baselinePath, fullSha256, signer);
                    LogMessage($"[SEC5 로컬 드라이버 검증] 기준선 등록 | SHA256={shortSha}... | {signLabel}", Level.Info);
                    return;
                }

                bool hashChanged = !string.Equals(prevSha256, fullSha256, StringComparison.OrdinalIgnoreCase);
                bool signerChanged = !string.Equals(prevSigner ?? string.Empty, signer, StringComparison.Ordinal);

                if (!hashChanged && !signerChanged)
                {
                    LogMessage($"[SEC5 로컬 드라이버 검증] 기준선 일치 | SHA256={shortSha}... | {signLabel}", Level.Info);
                    return;
                }

                string prevShort = !string.IsNullOrEmpty(prevSha256) && prevSha256.Length >= 16
                    ? prevSha256.Substring(0, 16)
                    : (prevSha256 ?? "unknown");
                string reason = hashChanged && signerChanged
                    ? "해시·서명 상태 변경"
                    : (hashChanged ? "해시 변경" : "서명 상태 변경");

                TrySaveDriverBaseline(baselinePath, fullSha256, signer);
                LogMessage($"[SEC5 로컬 드라이버 검증] 변경 감지({reason}) | SHA256={prevShort}... → {shortSha}... | {signLabel}", Level.Warning);
            }
            catch (Exception ex)
            {
                LogMessage($"[SEC5 로컬 드라이버 검증] 확인 중 예외: {ex.Message}", Level.Warning);
            }
        }

        private static bool TryReadDriverBaseline(string path, out string sha256, out string signer)
        {
            sha256 = null;
            signer = string.Empty;
            try
            {
                if (!File.Exists(path)) return false;
                foreach (string line in File.ReadAllLines(path))
                {
                    if (line.StartsWith("SHA256=", StringComparison.OrdinalIgnoreCase))
                        sha256 = line.Substring(7).Trim();
                    else if (line.StartsWith("SIGNER=", StringComparison.OrdinalIgnoreCase))
                        signer = line.Substring(7).Trim();
                }
                return !string.IsNullOrEmpty(sha256);
            }
            catch
            {
                return false;
            }
        }

        private static void TrySaveDriverBaseline(string path, string sha256, string signer)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllLines(path, new[]
                {
                    $"SHA256={sha256}",
                    $"SIGNER={signer ?? string.Empty}"
                });
            }
            catch (Exception ex)
            {
                LogMessage($"[SEC5 로컬 드라이버 기준선] 저장 실패 (다음 실행 시 변경 감지가 초기화될 수 있음): {ex.Message}", Level.Warning);
            }
        }

        public enum DriverGuideMatchState
        {
            Unknown,
            DriverMissing,
            Matched,
            Mismatch
        }

        public sealed class DriverGuideStatus
        {
            public string ChromeVersion { get; set; }
            public string DriverVersion { get; set; }
            public bool DriverExists { get; set; }
            public string DriverDirectory { get; set; }
            public DriverGuideMatchState MatchState { get; set; }
        }

        /// <summary>
        /// 최초 사용자 가이드용 로컬 Chrome / ChromeDriver 상태 진단 (네트워크 조회·다운로드 0).
        /// 레지스트리·로컬 실행 파일 정보만 안전하게 읽어 반환하며, 어떤 단계에서 실패해도 예외 없이 폴백합니다.
        /// </summary>
        public static DriverGuideStatus GetLocalDriverGuideStatus()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string localDriverPath = Path.Combine(baseDir, "chromedriver.exe");
            bool driverExists = File.Exists(localDriverPath);

            string chromeVersion = TryGetInstalledChromeVersion();
            string driverVersion = driverExists ? TryGetDriverVersion(localDriverPath) : null;

            DriverGuideMatchState state;
            if (!driverExists)
            {
                state = DriverGuideMatchState.DriverMissing;
            }
            else if (TryExtractMajorVersion(chromeVersion, out int chromeMajor) &&
                     TryExtractMajorVersion(driverVersion, out int driverMajor))
            {
                state = (chromeMajor == driverMajor)
                    ? DriverGuideMatchState.Matched
                    : DriverGuideMatchState.Mismatch;
            }
            else
            {
                state = DriverGuideMatchState.Unknown;
            }

            return new DriverGuideStatus
            {
                ChromeVersion = chromeVersion,
                DriverVersion = driverVersion,
                DriverExists = driverExists,
                DriverDirectory = baseDir,
                MatchState = state
            };
        }

        private static string TryGetInstalledChromeVersion()
        {
            // 1) Windows 레지스트리 (HKCU / HKLM Chrome BLBeacon)
            string[] regPaths =
            {
                @"Software\Google\Chrome\BLBeacon",
                @"SOFTWARE\WOW6432Node\Google\Update\Clients\{8A69D345-D564-463c-AFF1-A69D9E530F96}"
            };

            Microsoft.Win32.RegistryKey[] roots =
            {
                Microsoft.Win32.Registry.CurrentUser,
                Microsoft.Win32.Registry.LocalMachine
            };

            foreach (var root in roots)
            {
                foreach (var subPath in regPaths)
                {
                    try
                    {
                        using (var key = root.OpenSubKey(subPath))
                        {
                            if (key == null) continue;
                            object val = key.GetValue("version") ?? key.GetValue("pv");
                            string ver = val as string;
                            if (!string.IsNullOrWhiteSpace(ver))
                                return ver.Trim();
                        }
                    }
                    catch { }
                }
            }

            // 2) 표준 설치 경로 chrome.exe 파일 버전 폴백
            string[] candidatePaths =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe")
            };

            foreach (var path in candidatePaths)
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    {
                        var fvi = FileVersionInfo.GetVersionInfo(path);
                        if (!string.IsNullOrWhiteSpace(fvi.ProductVersion))
                            return fvi.ProductVersion.Trim();
                        if (!string.IsNullOrWhiteSpace(fvi.FileVersion))
                            return fvi.FileVersion.Trim();
                    }
                }
                catch { }
            }

            return null;
        }

        private static bool TryExtractMajorVersion(string versionText, out int major)
        {
            major = 0;
            if (string.IsNullOrWhiteSpace(versionText)) return false;
            var match = Regex.Match(versionText, @"\b(\d{2,3})\.");
            return match.Success && int.TryParse(match.Groups[1].Value, out major);
        }
    }
}

