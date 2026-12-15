using OpenQA.Selenium;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;


namespace GateHelper
{
    class Util_Option
    {
        #region [Fields & Properties]

        // 비밀번호 모달을 성공적으로 처리한 누적 횟수 및 마지막 해제 시각(UTC)
        private static int _lockHandledCount = 0;
        private static DateTime? _lastLockHandledUtc = null;

        private static readonly Color PopupOnColor = ColorTranslator.FromHtml("#4CAF50");
        private static readonly Color PopupOffColor = ColorTranslator.FromHtml("#F44336");

        // 이전 상태 저장
        private static bool? _lastLoggedEnabled = null;

        // 현재 카운트 및 마지막 해제 시각을 외부(MainUI)에서 가져갈 수 있게 Getter 추가
        public static int GetLockHandledCount() => _lockHandledCount;
        public static DateTime? GetLastLockHandledUtc() => _lastLockHandledUtc;

        #endregion

        #region [Settings Save & Load]
        
        public static void SaveUserOptions(AppSettings settings)
        {
            if (settings == null) return;
            
            try
            {
                string folder = Path.Combine(Application.StartupPath, "_meta");
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                
                string file = Path.Combine(folder, "user_options.json");
                
                // 만약 저장옵션이 꺼져있다면 파일을 지워서 다음 실행 때 무시되게 함
                if (!settings.SaveOption)
                {
                    if (File.Exists(file)) File.Delete(file);
                    return;
                }
                
                string json = Newtonsoft.Json.JsonConvert.SerializeObject(settings, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(file, json);
                LogMessage("사용자 옵션을 파일에 저장했습니다.", Level.Info);
            }
            catch (Exception ex)
            {
                LogMessage($"옵션 저장 실패: {ex.Message}", Level.Error);
            }
        }

        public static AppSettings LoadUserOptions()
        {
            try
            {
                string file = Path.Combine(Application.StartupPath, "_meta", "user_options.json");
                if (File.Exists(file))
                {
                    string json = File.ReadAllText(file);
                    var settings = Newtonsoft.Json.JsonConvert.DeserializeObject<AppSettings>(json);
                    
                    if (settings != null && settings.SaveOption)
                    {
                        LogMessage("사용자 옵션을 파일에서 불러왔습니다.", Level.Info);
                        return settings;
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"옵션 불러오기 실패: {ex.Message}", Level.Error);
            }
            return new AppSettings(); // 실패하거나 파일이 없으면(또는 SaveOption=false면) 기본값
        }
        
        #endregion

        #region [Public Methods (HandleWindows)]
        public static async Task<bool> HandleWindows(IWebDriver driver, string mainHandle, Config config, Label popupStatusLabel, bool isFeatureEnabled)
        {
            bool wasHandled = false;

            // 1. UI 상태 업데이트 (진입 시점에 현재 상태 표시)
            // 숫자는 내부 변수인 _lockHandledCount를 사용합니다.
            UpdatePopupStatus(popupStatusLabel, isFeatureEnabled, _lockHandledCount);

            // 옵션이 꺼져 있으면 로직을 타지 않고 바로 리턴
            if (!isFeatureEnabled) return false;

            try
            {
                // 2. 잠금 화면(비밀번호) 모달 처리
                if (IsLockModalPresent(driver))
                {
                    LogMessage("Detected a Lock screen Modal. Processing...", Level.Info);
                    try
                    {
                        // 비밀번호 입력 시도
                        if (await EnterModalPassword(driver, config))
                        {
                            _lockHandledCount++;
                            _lastLockHandledUtc = DateTime.UtcNow;
                            wasHandled = true;

                            // 성공 시 카운트와 경과 시간이 갱신되었으므로 UI 즉시 업데이트
                            UpdatePopupStatus(popupStatusLabel, isFeatureEnabled, _lockHandledCount);
                        }
                    }
                    catch (UnhandledAlertException ex)
                    {
                        // [보안 복구] 입력 중 브라우저 보안 알럿(alert) 발생 시
                        LogMessage($"[Action] Security alert detected: {ex.AlertText}", Level.Error);

                        // 알럿을 닫고 다시 시도
                        await HandleUnexpectedAlert(driver);

                        if (await EnterModalPassword(driver, config))
                        {
                            _lockHandledCount++;
                            _lastLockHandledUtc = DateTime.UtcNow;
                            wasHandled = true;
                            UpdatePopupStatus(popupStatusLabel, isFeatureEnabled, _lockHandledCount);
                        }
                    }
                }
                // 3. 비밀번호 모달은 없지만, 다른 '알 수 없는 모달'이 떠 있는 경우
                else if (IsUnknownModalPresent(driver))
                {
                    // 다른 작업 없이 로그로만 기록 (사용자 확인용)
                    LogMessage("[Detect] Unknown modal or dialog is currently displayed.", Level.Info);
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "Modal handling error in HandleWindows");
            }

            // 4. 복귀 정책 (작업이 수행되었거나 창 전환이 일어났을 경우 안전하게 메인으로 복귀)
            if (wasHandled)
            {
                try
                {
                    // 현재 열려있는 핸들 목록에 메인 핸들이 있는지 확인 후 전환
                    if (driver.WindowHandles.Contains(mainHandle))
                    {
                        driver.SwitchTo().Window(mainHandle);
                    }
                }
                catch (Exception ex)
                {
                    LogMessage($"Failed to switch back to main handle: {ex.Message}", Level.Info);
                }
            }

            return wasHandled;
        }
        #endregion


        #region [Element Checkers]

        // lock_passwd 모달만 판별(알림이 있으면 DOM 접근 스킵)
        private static bool IsLockModalPresent(IWebDriver driver)
        {
            try
            {
                // 알림이 있으면 DOM 접근 시 Unhandled Prompt 문제가 생김 → 스킵
                if (IsAlertPresent(driver, out _))
                    return false;

                // 이전 작업에서 iframe 내부에 머물러 있었을 수 있으므로 최상위 문서로 초기화
                try { driver.SwitchTo().DefaultContent(); } catch { }

                var elems = driver.FindElements(By.XPath("//*[@id='lock_passwd']"));
                if (elems == null || elems.Count == 0)
                    return false;

                try
                {
                    if (elems.Any(e => { try { return e.Displayed; } catch { return true; } }))
                        return true;

                    // 애니메이션/렌더링 지연으로 순간 Displayed가 false일 수 있으므로 300ms 후 재확인
                    System.Threading.Thread.Sleep(300);
                    var retryElems = driver.FindElements(By.XPath("//*[@id='lock_passwd']"));
                    if (retryElems != null && retryElems.Any(e => { try { return e.Displayed; } catch { return true; } }))
                        return true;

                    return false;
                }
                catch { return true; } // 표시 여부 접근 실패시 존재만 true
            }
            catch (WebDriverException ex)
            {
                LogMessage($"IsLockModalPresent skipped: {ex.Message}", Level.Info);
                return false;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                return false;
            }
        }

        private static bool IsUnknownModalPresent(IWebDriver driver)
        {
            try
            {
                // 브라우저 알럿이 떠 있으면 DOM 조회가 불가능하므로 스킵
                if (IsAlertPresent(driver, out _)) return false;

                // 비밀번호 모달이 아닐 때만 체크
                // (IsLockModalPresent에서 이미 체크하므로 HandleWindows 흐름상 안전하지만 중복 방어)

                // 범용적인 모달/다이얼로그 패턴 (role, aria, common classes)
                var any = driver.FindElements(By.CssSelector("[role='dialog'], [aria-modal='true'], .modal, .dialog, .MuiDialog-root"));

                // 요소가 존재하고 화면에 보이는 상태인지 확인
                return any != null && any.Count > 0 && any[0].Displayed;
            }
            catch
            {
                return false;
            }
        }

        #endregion


        #region [Private Logic]

        private static async Task<bool> EnterModalPassword(IWebDriver driver, Config config)
        {
            if (config == null || string.IsNullOrEmpty(config.GateUserPW))
            {
                LogMessage("Config Value is Null", Level.Error);
                return false;
            }

            var byPwd = By.XPath("//*[@id='lock_passwd']");
            var wait = new OpenQA.Selenium.Support.UI.WebDriverWait(driver, TimeSpan.FromSeconds(20));

            // 페이지 안정화
            try
            {
                var js = driver as IJavaScriptExecutor;
                wait.Until(d => (js?.ExecuteScript("return document.readyState") as string) == "complete");
            }
            catch { }

            try
            {
                // 입력 박스 대기
                var input = wait.Until(SeleniumExtras.WaitHelpers.ExpectedConditions.ElementToBeClickable(byPwd));

                input.Click();
                await Task.Delay(200);
                input.Clear();
                await Task.Delay(200);

                // 비밀번호 입력 (최대 3회 검증 로직 유지)
                const int maxAttempts = 3;
                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    input.SendKeys(config.GateUserPW);
                    await Task.Delay(300);

                    try
                    {
                        var val = input.GetAttribute("value") ?? string.Empty;
                        if (val.Length >= Math.Min(1, config.GateUserPW.Length)) break;
                    }
                    catch { }

                    if (attempt < maxAttempts)
                    {
                        input.Clear();
                        await Task.Delay(250);
                    }
                }

                await Task.Delay(300);
                input.SendKeys(OpenQA.Selenium.Keys.Enter); // 엔터 전송

                // 모달이 사라질 때까지 대기
                // ※ 이 과정에서 브라우저 알럿이 뜨면 UnhandledAlertException이 발생하여 catch 블록으로 이동합니다.
                bool closed = wait.Until(d =>
                {
                    var els = d.FindElements(byPwd);
                    if (els.Count == 0) return true;
                    try { return !els[0].Displayed; } catch { return true; }
                });

                return closed;
            }
            catch (UnhandledAlertException)
            {
                // 알럿 발생 시 상위 HandleWindows에서 처리하도록 예외를 던짐
                throw;
            }
            catch (WebDriverTimeoutException ex)
            {
                LogException(ex, Level.Error, "잠금 모달 처리 타임아웃");
                return false;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "잠금 모달 처리 오류");
                return false;
            }
        }

        // 알럿 처리 전용 보조 메서드
        private static async Task HandleUnexpectedAlert(IWebDriver driver)
        {
            try
            {
                await Task.Delay(500); // 확인 전 대기
                IAlert alert = driver.SwitchTo().Alert();
                alert.Accept();
                LogMessage("보안 알럿을 확인하고 닫았습니다.", Level.Info);

                /*
                if (Application.OpenForms["MainUI"] is MainUI mainUI)
                    mainUI.Invoke(new Action(() => mainUI.ShowTrayNotification("자동 복구", "보안 알럿을 해제했습니다.", ToolTipIcon.Info)));
                */
                await Task.Delay(500); // 확인 후 안정화 대기
            }
            catch (NoAlertPresentException) { }
        }

        private static bool IsAlertPresent(IWebDriver driver, out string alertText)
        {
            alertText = string.Empty;
            try
            {
                var alert = driver.SwitchTo().Alert();
                try { alertText = alert.Text; } catch { /* 무시 */ }
                return true;
            }
            catch (NoAlertPresentException)
            {
                return false;
            }
            catch (WebDriverException)
            {
                // 드문 환경에서 Alert 조회 자체가 예외일 수 있음 → 알림 있다고 단정하지 않음
                return false;
            }
        }

        #endregion

        // 팝업 감지 상태 라벨 업데이트
        public static void UpdatePopupStatus(Label popupStatusLabel, bool isPopupEnabled, int successCount)
        {
            if (popupStatusLabel == null) return;

            // 1. 상태가 변했을 때만 로그 출력 (중앙 관리)
            if (_lastLoggedEnabled != isPopupEnabled)
            {
                string statusText = isPopupEnabled ? "ON" : "OFF";
                LogMessage($"[Status Change] Popup Detect {statusText}", Level.Info);

                // 현재 상태 저장
                _lastLoggedEnabled = isPopupEnabled;
            }

            // 2. UI 업데이트 (기존 로직)
            if (popupStatusLabel.InvokeRequired)
            {
                popupStatusLabel.Invoke(new Action(() => UpdatePopupStatus(popupStatusLabel, isPopupEnabled, successCount)));
                return;
            }

            string nextText = FormatPopupStatusText(isPopupEnabled, successCount, _lastLockHandledUtc, DateTime.UtcNow);
            if (!string.Equals(popupStatusLabel.Text, nextText, StringComparison.Ordinal))
            {
                popupStatusLabel.Text = nextText;
            }
            popupStatusLabel.BackColor = isPopupEnabled ? PopupOnColor : PopupOffColor;
            popupStatusLabel.ForeColor = Color.White;
        }

        public static string FormatPopupStatusText(bool isPopupEnabled, int successCount, DateTime? lastUnlockUtc, DateTime nowUtc)
        {
            string state = isPopupEnabled ? "ON" : "OFF";
            if (successCount > 0 && lastUnlockUtc.HasValue)
            {
                TimeSpan elapsed = nowUtc - lastUnlockUtc.Value;
                if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;

                string elapsedStr = elapsed.TotalHours >= 1.0
                    ? $"{(int)elapsed.TotalHours}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}"
                    : $"{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";

                return $"Detect {state} ({successCount}, {elapsedStr})";
            }

            return $"Detect {state} ({successCount})";
        }

        /////////////////////////////////////////////////////////////////////////////////////////
        ///

        /* 안쓰는 기능 
        public static void SaveFullDesktopScreenshot(string reason)
        {
            try
            {
                string folderPath = Path.Combine(Application.StartupPath, "FullScreenshots");
                if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

                // 주 모니터의 해상도 가져오기
                Rectangle bounds = Screen.PrimaryScreen.Bounds;

                using (Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height))
                {
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        // 화면 전체 복사
                        g.CopyFromScreen(Point.Empty, Point.Empty, bounds.Size);
                    }

                    string fileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_Full_{reason}.png";
                    bitmap.Save(Path.Combine(folderPath, fileName), ImageFormat.Png);
                    LogMessage($"[Full Screenshot] Saved: {fileName}", Level.Info);
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Desktop Screenshot Failed: {ex.Message}", Level.Error);
            }
        }

        private static void SaveScreenshot(IWebDriver driver, string reason)
        {
            try
            {
                string folderPath = Path.Combine(Application.StartupPath, "ErrorScreenshots");
                if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

                string fileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{reason}.png";
                string filePath = Path.Combine(folderPath, fileName);

                ITakesScreenshot screenshotDriver = driver as ITakesScreenshot;
                Screenshot screenshot = screenshotDriver.GetScreenshot();
                screenshot.SaveAsFile(filePath);

                LogMessage($"[Screenshot] Saved due to: {reason} -> {fileName}", Level.Info);
            }
            catch (Exception ex)
            {
                LogMessage($"Failed to save screenshot: {ex.Message}", Level.Error);
            }
        }
        */


    }
}

