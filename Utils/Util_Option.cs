using OpenQA.Selenium;
using System;
using System.Collections.Generic;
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

        // [Circuit Breaker] 연속 실패 / 단시간 반복 감지 시 5분 쿨다운 제어
        private const int MaxUnlockAttemptsBeforePause = 3;
        private static readonly TimeSpan RapidRetryWindow = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan PauseDuration = TimeSpan.FromMinutes(5);
        private static int _consecutiveFailures = 0;
        private static readonly Queue<DateTime> _recentUnlockAttemptsUtc = new Queue<DateTime>();
        private static DateTime? _pausedUntilUtc = null;

        private static readonly Color PopupOnColor = ColorTranslator.FromHtml("#4CAF50");
        private static readonly Color PopupOffColor = ColorTranslator.FromHtml("#F44336");
        private static readonly Color PopupPauseColor = ColorTranslator.FromHtml("#F59E0B");

        // 이전 상태 저장
        private static bool? _lastLoggedEnabled = null;

        // 현재 카운트 및 마지막 해제 시각을 외부(MainUI)에서 가져갈 수 있게 Getter 추가
        public static int GetLockHandledCount() => _lockHandledCount;
        public static DateTime? GetLastLockHandledUtc() => _lastLockHandledUtc;

        /// <summary>
        /// 사용자가 설정을 재로드하거나 옵션을 다시 켤 때 5분 쿨다운을 즉시 해제합니다.
        /// </summary>
        public static void ResetUnlockCooldown()
        {
            _consecutiveFailures = 0;
            _recentUnlockAttemptsUtc.Clear();
            _pausedUntilUtc = null;
        }

        public static bool IsUnlockPaused(DateTime nowUtc, out TimeSpan remaining)
        {
            if (_pausedUntilUtc.HasValue)
            {
                remaining = _pausedUntilUtc.Value - nowUtc;
                if (remaining > TimeSpan.Zero)
                {
                    return true;
                }
                // 5분 쿨다운 만료 → 자동 재가동
                _pausedUntilUtc = null;
                _consecutiveFailures = 0;
                _recentUnlockAttemptsUtc.Clear();
                LogMessage("[AutoUnlock] 5분 일시 중지 해제 — 스크린락 자동 감지를 재가동합니다.", Level.Info);
            }
            remaining = TimeSpan.Zero;
            return false;
        }

        /// <summary>
        /// 해제 시도 결과를 기록하고, 3회 연속 실패 또는 2분 내 3회 반복 감지 시 5분 쿨다운을 발동합니다.
        /// </summary>
        public static bool RecordUnlockAttempt(bool succeeded, DateTime nowUtc)
        {
            // 2분 윈도우 밖의 오래된 시도 기록 정리
            while (_recentUnlockAttemptsUtc.Count > 0 && (nowUtc - _recentUnlockAttemptsUtc.Peek()) > RapidRetryWindow)
            {
                _recentUnlockAttemptsUtc.Dequeue();
            }
            _recentUnlockAttemptsUtc.Enqueue(nowUtc);

            if (succeeded)
            {
                _consecutiveFailures = 0;
            }
            else
            {
                _consecutiveFailures++;
            }

            // 3회 연속 실패 OR 짧은 시간(2분) 내 3회 이상 반복 감지(=실제 해제 안 됨)
            if (_consecutiveFailures >= MaxUnlockAttemptsBeforePause || _recentUnlockAttemptsUtc.Count >= MaxUnlockAttemptsBeforePause)
            {
                _pausedUntilUtc = nowUtc.Add(PauseDuration);
                _consecutiveFailures = 0;
                _recentUnlockAttemptsUtc.Clear();
                return true; // 5분 쿨다운 진입
            }

            return false;
        }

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
                
                // [SEC1] Gemini API Key는 user_options.json 저장 시 DPAPI(CurrentUser)로 암호화 보호 (메모리 객체는 평문 유지)
                string plainKey = settings.GeminiApiKey;
                string storedKey = (!string.IsNullOrWhiteSpace(plainKey) && !plainKey.StartsWith("DPAPI:"))
                    ? CredentialHelper.Protect(plainKey)
                    : plainKey;

                string json;
                try
                {
                    settings.GeminiApiKey = storedKey;
                    json = Newtonsoft.Json.JsonConvert.SerializeObject(settings, Newtonsoft.Json.Formatting.Indented);
                }
                finally
                {
                    settings.GeminiApiKey = plainKey;
                }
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
                        bool migrated = false;

                        // [SEC1] DPAPI 복호화 및 구버전 평문 API Key 자동 마이그레이션
                        if (!string.IsNullOrWhiteSpace(settings.GeminiApiKey))
                        {
                            if (settings.GeminiApiKey.StartsWith("DPAPI:"))
                            {
                                settings.GeminiApiKey = CredentialHelper.Unprotect(settings.GeminiApiKey);
                            }
                            else
                            {
                                // 구버전 평문 키 감지 → DPAPI로 자동 재저장
                                migrated = true;
                            }
                        }

                        // [R2 마이그레이션] 구버전 2종 단축키(RdpSwitcher / BringMain) → 단일 통합 단축키로 승계
                        if (settings.EnableBringMainHotkey || !string.IsNullOrWhiteSpace(settings.BringMainHotkey))
                        {
                            if (settings.EnableBringMainHotkey && !settings.EnableRdpSwitcherHotkey)
                            {
                                settings.EnableRdpSwitcherHotkey = true;
                                settings.RdpSwitcherHotkey = GlobalHotkeyManager.NormalizeHotkeyText(settings.BringMainHotkey, "ScrollLock");
                            }
                            settings.EnableBringMainHotkey = false;
                            settings.BringMainHotkey = "";
                            migrated = true;
                        }

                        if (migrated)
                        {
                            SaveUserOptions(settings);
                        }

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
        private static string MaskAlertText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "(empty)";
            string singleLine = raw.Replace("\r", " ").Replace("\n", " ").Trim();
            if (singleLine.Length == 0) return "(empty)";
            int previewLen = Math.Min(8, singleLine.Length);
            return singleLine.Length <= previewLen
                ? $"len={singleLine.Length}"
                : $"\"{singleLine.Substring(0, previewLen)}...\" (len={singleLine.Length})";
        }

        public static async Task<bool> HandleWindows(IWebDriver driver, string mainHandle, Config config, Label popupStatusLabel, bool isFeatureEnabled)
        {
            bool wasHandled = false;

            // 1. UI 상태 업데이트 (진입 시점에 현재 상태 표시)
            // 숫자는 내부 변수인 _lockHandledCount를 사용합니다.
            UpdatePopupStatus(popupStatusLabel, isFeatureEnabled, _lockHandledCount);

            // 옵션이 꺼져 있으면 로직을 타지 않고 바로 리턴
            if (!isFeatureEnabled) return false;

            // [Circuit Breaker] 5분 일시 중지(쿨다운) 중이면 락 감지/입력 시도 스킵
            if (IsUnlockPaused(DateTime.UtcNow, out _))
            {
                UpdatePopupStatus(popupStatusLabel, isFeatureEnabled, _lockHandledCount);
                return false;
            }

            try
            {
                // 2. 잠금 화면(비밀번호) 모달 처리
                if (IsLockModalPresent(driver))
                {
                    LogMessage("Detected a Lock screen Modal. Processing...", Level.Info);
                    bool attemptSucceeded = false;

                    try
                    {
                        attemptSucceeded = await EnterModalPassword(driver, config);
                    }
                    catch (UnhandledAlertException ex)
                    {
                        // [복구 가능 실패] 1회성 알럿은 닫고 회차 종료로 복구. 반복 발생 시 비밀번호 설정이 옛 값인지 확인 필요(3회 누적 시 5분 쿨다운+토스트 발동).
                        LogMessage(
                            $"[AutoUnlock] 스크린락 해제 중 브라우저 알럿 감지 — 알럿을 닫고 회차를 종료합니다 (1회성 복구 가능, 반복 시 비밀번호 설정 확인 필요 | alert={MaskAlertText(ex.AlertText)}).",
                            Level.Warning);
                        await HandleUnexpectedAlert(driver);
                        attemptSucceeded = false;
                    }

                    DateTime nowUtc = DateTime.UtcNow;
                    if (attemptSucceeded)
                    {
                        _lockHandledCount++;
                        _lastLockHandledUtc = nowUtc;
                        wasHandled = true;
                    }

                    // 3회 연속 실패 또는 2분 내 3회 반복 감지 시 5분 일시 중지 + 토스트 경고
                    if (RecordUnlockAttempt(attemptSucceeded, nowUtc))
                    {
                        LogMessage("[AutoUnlock] 스크린락 해제 3회 반복 실패/감지로 5분간 자동 해제를 일시 중지합니다.", Level.Warning);
                        ToastNotification.Show(
                            "스크린락 해제가 3회 연속 정상 처리되지 않아\n5분간 자동 해제를 일시 중지합니다. (비밀번호 설정 확인)",
                            "자동 잠금 해제 일시 중지",
                            ToastIcon.Warning,
                            5000);
                    }

                    UpdatePopupStatus(popupStatusLabel, isFeatureEnabled, _lockHandledCount);
                }
                // 3. 비밀번호 모달은 없지만, 다른 '알 수 없는 모달'이 떠 있는 경우
                else if (IsUnknownModalPresent(driver))
                {
                    // 다른 작업 없이 로그로만 기록 (사용자 확인용)
                    LogMessage("[Detect] Unknown modal or dialog is currently displayed.", Level.Info);
                }
                else
                {
                    // 정상 화면(모달 없음)이면 연속 실패 카운터 초기화
                    _consecutiveFailures = 0;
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
        public static void UpdatePopupStatus(Label popupStatusLabel, bool isPopupEnabled, int successCount, bool isDriverReady = true)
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
                popupStatusLabel.Invoke(new Action(() => UpdatePopupStatus(popupStatusLabel, isPopupEnabled, successCount, isDriverReady)));
                return;
            }

            DateTime nowUtc = DateTime.UtcNow;
            TimeSpan pauseRemaining = TimeSpan.Zero;
            bool isWaitingDriver = isPopupEnabled && !isDriverReady;
            bool isPaused = isPopupEnabled && isDriverReady && IsUnlockPaused(nowUtc, out pauseRemaining);

            string nextText = isWaitingDriver
                ? $"Detect WAIT ({successCount})"
                : (isPaused
                    ? FormatPausedStatusText(successCount, pauseRemaining)
                    : FormatPopupStatusText(isPopupEnabled, successCount, _lastLockHandledUtc, nowUtc));

            if (!string.Equals(popupStatusLabel.Text, nextText, StringComparison.Ordinal))
            {
                popupStatusLabel.Text = nextText;
            }
            popupStatusLabel.BackColor = (isWaitingDriver || isPaused)
                ? PopupPauseColor
                : (isPopupEnabled ? PopupOnColor : PopupOffColor);
            popupStatusLabel.ForeColor = Color.White;
        }

        public static string FormatPausedStatusText(int successCount, TimeSpan remaining)
        {
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
            return $"Detect PAUSE ({successCount}, {remaining.Minutes:D2}:{remaining.Seconds:D2})";
        }

        public static string FormatPopupStatusText(bool isPopupEnabled, int successCount, DateTime? lastUnlockUtc, DateTime nowUtc)
        {
            string state = isPopupEnabled ? "ON" : "OFF";
            return $"Detect {state} ({successCount})";
        }
    }
}

