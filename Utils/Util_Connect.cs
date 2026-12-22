using BrightIdeasSoftware;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using SeleniumExtras.WaitHelpers;
using System;
using System.Threading;
using System.Windows.Forms;
using static GateHelper.LogManager;
using static GateHelper.Util_Element;

namespace GateHelper
{
    public static class Util_Connect
    {
        // ★ 접속 진행 중 플래그 (타이머 인터락용)
        public static volatile bool IsConnecting = false;

        public static bool ConnectToServer(
            IWebDriver driver,
            string mainHandle,
            string managementHandle,
            string GateID,
            string GatePW,
            string serverName,
            ObjectListView listView,
            bool isDuplicateCheck)
        {

            if (string.IsNullOrEmpty(GateID) || string.IsNullOrEmpty(GatePW))
            {
                MessageBox.Show("GateID/PW NOT Selected.", "경고", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LogMessage("GateID/PW NOT Selected.", Level.Critical);
                return false;
            }

            IsConnecting = true; // 진입 시 접속진행중 플래그 ON
            try
            {
                try
                {
                    driver.SwitchTo().Window(mainHandle);
                }
                catch
                {
                    LogMessage("Critical: 메인 핸들 복구 실패.", Level.Critical);
                    return false;
                }

                // [중요] 보조 사이트가 수동으로 닫혔을 경우를 대비해 managementHandle 상태 확인
                // 현재 열린 창 목록에 없다면 변수를 비워버려야 팝업 찾기 로직에서 꼬이지 않음
                string actualManagementHandle = managementHandle;
                if (!string.IsNullOrEmpty(managementHandle) && !driver.WindowHandles.Contains(managementHandle)) // > Handle값은 있지만 WindowTab에 없을 때 = 닫혔다고 판단
                {
                    actualManagementHandle = ""; // 닫혔으므로 값 초기화
                    LogMessage("보조 사이트가 수동으로 닫힌 것을 감지했습니다.", Level.Info);
                }

                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));
                wait.Until(ExpectedConditions.ElementExists(By.Id("seltable")));

                // 페이지 최상단으로 이동
                try { ((IJavaScriptExecutor)driver).ExecuteScript("window.scrollTo(0, 0);"); } catch { }

                bool foundAndConnected = false;
                bool scrollActivatedLogged = false; // 스크롤 로직 최초 발동 로깅 플래그
                var perf = ConnectionProfiler.ActiveConnectSession;
                long tRowFind = perf?.MarkStart() ?? 0;

                // 스크롤하며 모든 표시 영역 탐색 (가상화/지연 로드 대응)
                // PERF 옵션 ON일 때만 개선된 접속 로직(JS 1회 탐색·동적 Alert 대기·100ms 폴링)을 시험 적용하고,
                // PERF 옵션 OFF일 때는 기존 안정화 로직을 100% 그대로 실행합니다.
                bool useFastPath = ConnectionProfiler.Enabled;
                long lastHeight = -1;
                for (int attempt = 0; attempt < 20; attempt++) // 최대 시도 제한
                {
                    // 1) [PERF ON 전용] JS 1회 호출로 현재 DOM에서 대상 행의 RDP <a> 요소 즉시 탐색
                    if (useFastPath)
                    {
                        IWebElement fastLink = TryFindRdpLinkFast(driver, serverName, out int fastTbodyIndex);
                        if (fastLink != null)
                        {
                            perf?.RecordStep("RowFind", tRowFind, $"scroll={attempt},tbody={fastTbodyIndex},fast=Y");
                            if (ClickRdpAndFinishConnect(driver, fastLink, wait, mainHandle, serverName, GateID, GatePW, listView, isDuplicateCheck, perf, useFastPath: true, out bool abortSearch))
                            {
                                return true;
                            }
                            if (abortSearch) return false;
                        }
                    }

                    // 2) 기존 안정화 Selenium XPath 순회 (PERF OFF 기본 경로 / PERF ON 미탐지 시 폴백)
                    int tbodyIndex = 1;
                    while (true)
                    {
                        string rowXpath = $"//*[@id='seltable']/tbody[{tbodyIndex}]/tr";
                        var rows = driver.FindElements(By.XPath(rowXpath));
                        if (rows == null || rows.Count == 0) break;

                        foreach (var row in rows)
                        {
                            var tds = row.FindElements(By.TagName("td"));
                            bool match = false;
                            foreach (var td in tds)
                            {
                                if (string.Equals(td.Text?.Trim(), serverName, StringComparison.Ordinal))
                                {
                                    match = true;
                                    break;
                                }
                            }
                            if (!match) continue;

                            // 같은 행의 rdp 버튼 찾기
                            IWebElement aElement = null;
                            try
                            {
                                var spanElement = row.FindElement(By.XPath(".//td/span[contains(@id, 'rdp')]"));
                                aElement = spanElement.FindElement(By.TagName("a"));
                            }
                            catch (NoSuchElementException)
                            {
                                continue;
                            }

                            perf?.RecordStep("RowFind", tRowFind, $"scroll={attempt},tbody={tbodyIndex},fast=N");
                            if (ClickRdpAndFinishConnect(driver, aElement, wait, mainHandle, serverName, GateID, GatePW, listView, isDuplicateCheck, perf, useFastPath, out bool abortSearch))
                            {
                                foundAndConnected = true;
                                break;
                            }
                            if (abortSearch) return false;
                        }

                        if (foundAndConnected) break;
                        tbodyIndex++;
                    }

                    if (foundAndConnected) return true;

                    // 더 스크롤할 수 있으면 아래로 계속 스크롤
                    try
                    {
                        // 스크롤 블록 진입 로깅 (최초 1회)
                        if (!scrollActivatedLogged)
                        {
                            LogMessage($"서버 '{serverName}' 화면에 없음. 스크롤 탐색 루프 진입.", Level.Info);
                            scrollActivatedLogged = true;
                        }

                        var heightObj = ((IJavaScriptExecutor)driver).ExecuteScript("return document.body.scrollHeight");
                        long newHeight = Convert.ToInt64(heightObj);

                        if (newHeight == lastHeight)
                            break;

                        LogMessage($"스크롤 수행 (attempt={attempt}, scrollHeight={newHeight}).", Level.Info);

                        ((IJavaScriptExecutor)driver).ExecuteScript("window.scrollTo(0, arguments[0]);", newHeight);
                        lastHeight = newHeight;
                        Thread.Sleep(500);
                    }
                    catch (Exception ex)
                    {
                        LogException(ex, Level.Error);
                        break;
                    }
                }

                MessageBox.Show($"서버 '{serverName}'를 찾을 수 없습니다.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"오류 발생: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            } finally
            {
                IsConnecting = false; // 접속 종료 시 플래그 OFF
            }
        }

        private static IWebElement TryFindRdpLinkFast(IWebDriver driver, string serverName, out int tbodyIndex)
        {
            tbodyIndex = 0;
            if (!(driver is IJavaScriptExecutor js) || string.IsNullOrEmpty(serverName)) return null;

            try
            {
                const string script = @"
var tbl = document.getElementById('seltable');
if (!tbl) return null;
var target = (arguments[0] || '').trim();
var tbodies = tbl.querySelectorAll('tbody');
for (var b = 0; b < tbodies.length; b++) {
    var rows = tbodies[b].querySelectorAll('tr');
    for (var r = 0; r < rows.length; r++) {
        var tds = rows[r].querySelectorAll('td');
        var matched = false;
        for (var c = 0; c < tds.length; c++) {
            var txt = (tds[c].innerText || tds[c].textContent || '').trim();
            if (txt === target) { matched = true; break; }
        }
        if (!matched) continue;
        var link = rows[r].querySelector(""td span[id*='rdp'] a"");
        if (link) return [link, b + 1];
    }
}
return null;";

                var res = js.ExecuteScript(script, serverName) as System.Collections.ObjectModel.ReadOnlyCollection<object>;
                if (res != null && res.Count >= 2 && res[0] is IWebElement el)
                {
                    tbodyIndex = Convert.ToInt32(res[1]);
                    return el;
                }
            }
            catch
            {
                // JS 탐색 실패 시 호출부에서 기존 Selenium XPath 순회로 자동 폴백
            }

            return null;
        }

        private static bool ClickRdpAndFinishConnect(
            IWebDriver driver,
            IWebElement aElement,
            WebDriverWait defaultWait,
            string mainHandle,
            string serverName,
            string GateID,
            string GatePW,
            ObjectListView listView,
            bool isDuplicateCheck,
            ConnectionProfiler.PerfSession perf,
            bool useFastPath,
            out bool abortSearch)
        {
            abortSearch = false;

            // --- 클릭 전 현재 열려있는 모든 탭/창 목록 캡처 ---
            var oldHandles = driver.WindowHandles;
            long tClick = perf?.MarkStart() ?? 0;

            // 버튼을 뷰포트로 스크롤 (PERF ON 시에만 중앙 정렬 적용, OFF 시 기존 scrollIntoView(true) 유지)
            string scrollScript = useFastPath
                ? "arguments[0].scrollIntoView({block: 'center', inline: 'nearest'});"
                : "arguments[0].scrollIntoView(true);";
            try { ((IJavaScriptExecutor)driver).ExecuteScript(scrollScript, aElement); } catch { }

            bool usedJsClick = false;
            try
            {
                if (useFastPath)
                {
                    var clickWait = new WebDriverWait(driver, TimeSpan.FromMilliseconds(2500))
                    {
                        PollingInterval = TimeSpan.FromMilliseconds(100)
                    };
                    clickWait.Until(ExpectedConditions.ElementToBeClickable(aElement));
                }
                else
                {
                    defaultWait.Until(ExpectedConditions.ElementToBeClickable(aElement));
                }
                aElement.Click();
            }
            catch (WebDriverException)
            {
                try
                {
                    usedJsClick = true;
                    ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", aElement);
                }
                catch (Exception ex)
                {
                    LogException(ex, Level.Error);
                    return false;
                }
            }

            bool alertSeen = false;
            if (useFastPath)
            {
                // [PERF ON 전용: 동적 Alert/팝업 인터락] 최대 2초까지 50ms 간격 감시
                bool popupAlreadyOpened = false;
                IAlert foundAlert = null;
                try
                {
                    var alertWait = new WebDriverWait(driver, TimeSpan.FromSeconds(2))
                    {
                        PollingInterval = TimeSpan.FromMilliseconds(50)
                    };
                    alertWait.Until(d =>
                    {
                        try
                        {
                            foundAlert = d.SwitchTo().Alert();
                            return foundAlert != null;
                        }
                        catch (NoAlertPresentException)
                        {
                            try
                            {
                                if (d.WindowHandles.Count > oldHandles.Count)
                                {
                                    popupAlreadyOpened = true;
                                    return true;
                                }
                            }
                            catch { }
                            return false;
                        }
                    });

                    if (foundAlert != null)
                    {
                        foundAlert.Accept();
                        alertSeen = true;
                    }
                }
                catch (WebDriverTimeoutException)
                {
                    if (!popupAlreadyOpened)
                    {
                        SafeSendKeys(driver, mainHandle, "{TAB}");
                        SafeSendKeys(driver, mainHandle, " ");
                    }
                }
                perf?.RecordStep("RdpClick", tClick, $"alert={(alertSeen ? "Y" : "N")},js={(usedJsClick ? "Y" : "N")},fast=Y");
            }
            else
            {
                // [기본 안정화 경로] 기존 Thread.Sleep(1000) + Alert/SendKeys 그대로 유지
                Thread.Sleep(1000);
                try
                {
                    var alert = driver.SwitchTo().Alert();
                    alert.Accept();
                    alertSeen = true;
                }
                catch (NoAlertPresentException)
                {
                    SafeSendKeys(driver, mainHandle, "{TAB}");
                    SafeSendKeys(driver, mainHandle, " ");
                }
                perf?.RecordStep("RdpClick", tClick, $"sleep=1000,alert={(alertSeen ? "Y" : "N")},js={(usedJsClick ? "Y" : "N")}");
            }

            // 새 팝업 핸들 대기 (최대 10초 유지, PERF ON 시에만 폴링 100ms 적용)
            string popupHandle = "";
            long tPopup = perf?.MarkStart() ?? 0;
            int popupPolls = 0;
            try
            {
                var handleWait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));
                if (useFastPath)
                {
                    handleWait.PollingInterval = TimeSpan.FromMilliseconds(100);
                }
                handleWait.Until(d =>
                {
                    popupPolls++;
                    var newHandles = d.WindowHandles;
                    foreach (var h in newHandles)
                    {
                        if (!oldHandles.Contains(h))
                        {
                            popupHandle = h;
                            return true;
                        }
                    }
                    return false;
                });
                perf?.RecordStep("PopupWait", tPopup, $"polls={popupPolls}");
                LogMessage($"새로운 팝업 감지 완료 (popupHandle: {popupHandle})", Level.Info);
            }
            catch (WebDriverTimeoutException)
            {
                perf?.RecordStep("PopupWait", tPopup, $"timeout,polls={popupPolls}");
                LogMessage("10초 동안 대기했으나 새 팝업창이 생성되지 않았습니다.", Level.Error);
                abortSearch = true;
                return false;
            }

            if (!string.IsNullOrEmpty(popupHandle))
            {
                driver.SwitchTo().Window(popupHandle);
                LogMessage("서버 접속 팝업으로 포커스 이동 완료", Level.Info);

                // 포커스 이동 성공 시에만 로그인 정보 입력 시도
                long tCred = perf?.MarkStart() ?? 0;
                EnterCredentials(driver, popupHandle, GateID, GatePW, useFastPath);
                perf?.RecordStep("CredInput", tCred);
            }
            else
            {
                LogMessage("서버 접속 팝업을 찾을 수 없습니다.", Level.Error);
                abortSearch = true;
                return false;
            }

            if (!Util.SwitchToMainHandle(driver, mainHandle))
            {
                abortSearch = true;
                return false; // MainHandle 없음
            }

            LogMessage("접속 완료, 접속 후 MainHandle: " + mainHandle, Level.Info);

            // [RDP 배너 오버레이] 직후 열리는 mstsc.exe 창에 정확한 서버명을 매핑할 수 있도록 통지
            RdpBannerOverlayManager.NotifyServerConnected(serverName);

            // 접속 이력 추가
            Util_ServerList.AddServerToListView(listView, serverName, DateTime.Now, isDuplicateCheck);
            Util_ServerList.SaveServerDataToFile(listView);

            return true;
        }

        private static void SafeSendKeys(IWebDriver driver, string handle, string keys)
        {
            Util.SwitchToMainHandle(driver, handle);
            Thread.Sleep(200); // 포커스 획득 후 잠시 대기하여 안전하게 키가 먹히도록 함
            SendKeys.SendWait(keys);
        }

        private static void EnterCredentials(IWebDriver driver, string popupHandle, string id, string pw, bool useFastPath = false)
        {
            try
            {
                driver.SwitchTo().Window(popupHandle);

                // [SEC4] 자격증명 입력 전 안전 스킴(http/https) 검증 (file:/javascript:/data: 등 비정상 페이지 차단)
                string currentUrl = driver.Url ?? string.Empty;
                if (!Uri.TryCreate(currentUrl, UriKind.Absolute, out Uri popupUri) ||
                    (popupUri.Scheme != Uri.UriSchemeHttp && popupUri.Scheme != Uri.UriSchemeHttps))
                {
                    LogMessage($"[SEC4] 비정상 URL 스킴 감지 — 자격증명 입력을 중단합니다. (Scheme={popupUri?.Scheme ?? "invalid"})", Level.Warning);
                    MessageBox.Show("허용되지 않는 페이지 주소에서는 자동 계정 입력을 수행하지 않습니다.", "보안 차단", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                WebDriverWait wait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));
                if (useFastPath)
                {
                    wait.PollingInterval = TimeSpan.FromMilliseconds(100);
                }
                var idInput = wait.Until(ExpectedConditions.ElementIsVisible(By.XPath("//*[@id='userid']")));
                idInput.SendKeys(id);

                var pwInput = wait.Until(ExpectedConditions.ElementIsVisible(By.XPath("//*[@id='passwd']")));
                pwInput.SendKeys(pw);

                var loginBtn = wait.Until(ExpectedConditions.ElementIsVisible(By.XPath("//*[@id='pop_container']/div[2]/a")));
                loginBtn.Click();
                LogMessage("서버 접속 정보 입력 완료", Level.Info);
            }
            catch (WebDriverTimeoutException)
            {
                MessageBox.Show("ID/PW 입력 필드 또는 접속 버튼을 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"ID/PW 입력 오류: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        /// <summary>
        /// 현재 프레임과 모든 중첩 iframe/frame을 재귀 탐색하며 조건에 맞는 요소를 찾습니다. (성공 시 해당 프레임에 머무름)
        /// </summary>
        private static bool SearchFramesRecursively(IWebDriver driver, Func<IWebDriver, bool> matchInCurrentFrame)
        {
            try
            {
                if (matchInCurrentFrame(driver)) return true;
            }
            catch { }

            var iframes = driver.FindElements(By.TagName("iframe"));
            var frames = driver.FindElements(By.TagName("frame"));
            int totalFrames = iframes.Count + frames.Count;

            for (int i = 0; i < totalFrames; i++)
            {
                try
                {
                    driver.SwitchTo().Frame(i);
                    if (SearchFramesRecursively(driver, matchInCurrentFrame)) return true;
                    driver.SwitchTo().ParentFrame();
                }
                catch { }
            }
            return false;
        }

        private static IWebElement FindVisibleElementByIdInFrames(IWebDriver driver, string elementId)
        {
            IWebElement found = null;
            driver.SwitchTo().DefaultContent();
            SearchFramesRecursively(driver, d =>
            {
                foreach (var el in d.FindElements(By.Id(elementId)))
                {
                    if (el.Displayed)
                    {
                        found = el;
                        return true;
                    }
                }
                return false;
            });
            return found;
        }

        public static bool AutoConnect_1_Step_IDPWInput(IWebDriver driver, Config _config, string mainHandle, out string errorMessage)
        {
            errorMessage = "";
            try
            {
                if (!Util.SwitchToMainHandle(driver, mainHandle))
                {
                    errorMessage = "1. GateOne 로그인 창에 ID/PW를 입력하는 데 실패했습니다.";
                    return false; 
                }

                LogMessage("ID/PW 입력(백그라운드 제어)을 시작합니다...", Level.Info);

                IWebElement idInput = null;
                IWebElement pwInput = null;

                for (int i = 0; i < 15; i++)
                {
                    idInput = FindVisibleElementByIdInFrames(driver, "USERID");
                    if (idInput != null) break;
                    Thread.Sleep(500);
                }

                if (idInput == null)
                {
                    LogMessage("10초 대기 후에도 USERID 입력칸을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "1. GateOne 로그인 창에 ID/PW를 입력하는 데 실패했습니다.";
                    return false;
                }

                pwInput = FindVisibleElementByIdInFrames(driver, "PASSWD");
                if (pwInput == null)
                {
                    LogMessage("PASSWD 입력칸을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "1. GateOne 로그인 창에 ID/PW를 입력하는 데 실패했습니다.";
                    return false;
                }

                idInput.Clear();
                idInput.SendKeys(_config.GateUserID);
                
                pwInput.Clear();
                pwInput.SendKeys(_config.GateUserPW);
                pwInput.SendKeys(OpenQA.Selenium.Keys.Enter);
                
                LogMessage("ID/PW 백그라운드 입력 및 엔터 전송 완료", Level.Info);
                return true;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "1단계 ID/PW 입력 중 오류");
                errorMessage = "1. GateOne 로그인 창에 ID/PW를 입력하는 데 실패했습니다.";
                return false;
            }
        }

        public static bool AutoConnect_2_Step_RequestOTPClick(IWebDriver driver, out string errorMessage)
        {
            errorMessage = "";
            try
            {
                LogMessage("인증 팝업 대기 중...", Level.Info);

                LogMessage("인증 팝업 및 버튼 로딩 대기 중...", Level.Info);

                IWebElement btn = null;

                for (int attempt = 0; attempt < 50; attempt++)
                {
                    btn = FindVisibleElementByIdInFrames(driver, "login_return");
                    if (btn != null) break;
                    Thread.Sleep(200);
                }

                if (btn == null)
                {
                    LogMessage("10초가 지나도 '인증번호 받기' 팝업 버튼을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "2. '인증번호 받기' 버튼을 클릭하는 데 실패했습니다.";
                    return false;
                }

                var js = (OpenQA.Selenium.IJavaScriptExecutor)driver;
                try 
                {
                    js.ExecuteScript("arguments[0].click();", btn);
                    LogMessage("'인증번호 받기' JS 클릭 성공", Level.Info);
                } 
                catch 
                {
                    js.ExecuteScript("otp_login();");
                    LogMessage("'인증번호 받기' 함수 직접 호출(otp_login) 성공", Level.Info);
                }

                LogMessage("인증번호 요청 Alert 창 대기 중...", Level.Info);
                bool alertAccepted = false;
                for (int i = 0; i < 50; i++) 
                {
                    try
                    {
                        var alert = driver.SwitchTo().Alert();
                        alert.Accept();
                        alertAccepted = true;
                        LogMessage("Alert 창 '확인' 클릭 완료", Level.Info);
                        break;
                    }
                    catch (OpenQA.Selenium.NoAlertPresentException)
                    {
                        Thread.Sleep(200);
                    }
                }

                if (!alertAccepted)
                {
                    LogMessage("10초 동안 Alert 창이 뜨지 않았습니다.", Level.Warning);
                    errorMessage = "2. '인증번호 받기' 버튼을 클릭하는 데 실패했습니다.";
                    return false;
                }
                
                return true;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "인증번호 받기 버튼 클릭 실패");
                errorMessage = "2. '인증번호 받기' 버튼을 클릭하는 데 실패했습니다.";
                return false;
            }
        }

        public static bool IsAuthInProgress = false;

        public static bool AutoConnect_3_Step_FetchOTP(OpenQA.Selenium.IWebDriver driver, Config config, out string errorMessage)
        {
            errorMessage = "";
            try
            {
                if (string.IsNullOrEmpty(config.EnportalURL))
                {
                    LogMessage("config.txt에 EnportalURL이 설정되어 있지 않습니다.", Level.Warning);
                    errorMessage = "3. 메일 탭이 열리지 않았습니다. 설정된 주소(URL)를 확인해주세요.";
                    return false;
                }

                LogMessage("메일 사이트(Enportal)로 이동 준비 중...", Level.Info);

                var js = (OpenQA.Selenium.IJavaScriptExecutor)driver;
                js.ExecuteScript($"window.open('{config.EnportalURL}', '_blank');");
                Thread.Sleep(500);

                var handles = driver.WindowHandles;
                string newTabHandle = handles[handles.Count - 1];
                driver.SwitchTo().Window(newTabHandle);
                
                LogMessage("메일 탭 열기 성공. 웹페이지 로딩 대기 중...", Level.Info);

                OpenQA.Selenium.Support.UI.WebDriverWait wait = new OpenQA.Selenium.Support.UI.WebDriverWait(driver, TimeSpan.FromSeconds(15));
                try
                {
                    wait.Until(d => ((OpenQA.Selenium.IJavaScriptExecutor)d).ExecuteScript("return document.readyState").Equals("complete"));
                    LogMessage("메일 탭 로딩 완료. 로그인 폼 탐색 중...", Level.Info);
                }
                catch (OpenQA.Selenium.WebDriverTimeoutException)
                {
                    LogMessage("페이지 로딩 타임아웃 (15초). 그래도 탐색을 시도합니다.", Level.Warning);
                }

                OpenQA.Selenium.IWebElement idInput = null;
                OpenQA.Selenium.IWebElement mailBoxBtn = null;
                bool isAutoLoggedIn = false;

                for (int attempt = 0; attempt < 50; attempt++)
                {
                    driver.SwitchTo().DefaultContent();
                    try
                    {
                        var mailElements = driver.FindElements(OpenQA.Selenium.By.CssSelector("#headerCountWrap a.mail-cnt"));
                        if (mailElements.Count > 0)
                        {
                            mailBoxBtn = mailElements[0];
                            isAutoLoggedIn = true;
                            break;
                        }

                        var idElements = driver.FindElements(OpenQA.Selenium.By.Name("userid"));
                        if (idElements.Count > 0)
                        {
                            idInput = idElements[0];
                            break;
                        }
                    }
                    catch { }

                    bool foundInFrame = false;
                    foreach (var frameTag in new[] { "iframe", "frame" })
                    {
                        var frames = driver.FindElements(OpenQA.Selenium.By.TagName(frameTag));
                        for (int i = 0; i < frames.Count; i++)
                        {
                            driver.SwitchTo().DefaultContent();
                            driver.SwitchTo().Frame(i);
                            try
                            {
                                var mailElements = driver.FindElements(OpenQA.Selenium.By.CssSelector("#headerCountWrap a.mail-cnt"));
                                if (mailElements.Count > 0)
                                {
                                    mailBoxBtn = mailElements[0];
                                    isAutoLoggedIn = true;
                                    foundInFrame = true;
                                    if (attempt == 0) LogMessage($"{frameTag} index {i} 에서 메일함(자동로그인) 버튼 발견!", Level.Info);
                                    break;
                                }

                                var idElements = driver.FindElements(OpenQA.Selenium.By.Name("userid"));
                                if (idElements.Count > 0)
                                {
                                    idInput = idElements[0];
                                    foundInFrame = true;
                                    if (attempt == 0) LogMessage($"{frameTag} index {i} 에서 로그인 폼 발견!", Level.Info);
                                    break;
                                }
                            }
                            catch { }
                        }
                        if (foundInFrame) break;
                    }

                    if (idInput != null || isAutoLoggedIn) break;
                    Thread.Sleep(200);
                }

                if (isAutoLoggedIn && mailBoxBtn != null)
                {
                    LogMessage("자동 로그인이 감지되었습니다. 로그인 과정을 스킵하고 메일함으로 이동합니다.", Level.Info);
                    mailBoxBtn.Click();
                    LogMessage("메일함 이동 버튼 클릭 완료.", Level.Info);
                    return true;
                }
                else if (idInput != null)
                {
                    var pwInput = driver.FindElement(OpenQA.Selenium.By.Name("password"));

                    idInput.SendKeys(config.GateUserID);
                    pwInput.SendKeys(config.GateUserPW);
                    pwInput.SendKeys(OpenQA.Selenium.Keys.Enter);
                    
                    LogMessage("Enportal 메일 로그인 요청 완료. 메일함 버튼 대기 중...", Level.Info);

                    mailBoxBtn = null;
                    for (int attempt = 0; attempt < 50; attempt++)
                    {
                        driver.SwitchTo().DefaultContent();
                        try
                        {
                            var mailElements = driver.FindElements(OpenQA.Selenium.By.CssSelector("#headerCountWrap a.mail-cnt"));
                            if (mailElements.Count > 0)
                            {
                                mailBoxBtn = mailElements[0];
                                break;
                            }
                        }
                        catch { }

                        bool foundInFrame = false;
                        foreach (var frameTag in new[] { "iframe", "frame" })
                        {
                            var frames = driver.FindElements(OpenQA.Selenium.By.TagName(frameTag));
                            for (int i = 0; i < frames.Count; i++)
                            {
                                driver.SwitchTo().DefaultContent();
                                driver.SwitchTo().Frame(i);
                                try
                                {
                                    var mailElements = driver.FindElements(OpenQA.Selenium.By.CssSelector("#headerCountWrap a.mail-cnt"));
                                    if (mailElements.Count > 0)
                                    {
                                        mailBoxBtn = mailElements[0];
                                        foundInFrame = true;
                                        break;
                                    }
                                }
                                catch { }
                            }
                            if (foundInFrame) break;
                        }

                        if (mailBoxBtn != null) break;
                        Thread.Sleep(200);
                    }

                    if (mailBoxBtn != null)
                    {
                        mailBoxBtn.Click();
                        LogMessage("로그인 성공 및 메일함 이동 버튼 클릭 완료.", Level.Info);
                        return true;
                    }
                    else
                    {
                        LogMessage("로그인 후 메일함 버튼을 찾을 수 없습니다.", Level.Error);
                        errorMessage = "4. 사내 메일함으로 이동 및 로그인하는 데 실패했습니다.";
                        return false;
                    }
                }
                else
                {
                    LogMessage("10초 대기 후에도 모든 프레임에서 userid 입력창이나 메일함 버튼을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "4. 사내 메일함으로 이동 및 로그인하는 데 실패했습니다.";
                    return false;
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "메일 사이트 로그인 처리 중 오류 발생");
                errorMessage = "4. 사내 메일함으로 이동 및 로그인하는 데 실패했습니다.";
                return false;
            }
        }

        public static bool AutoConnect_4_Step_FindAndClickMail(OpenQA.Selenium.IWebDriver driver, out string errorMessage)
        {
            errorMessage = "";
            try
            {
                LogMessage("인증번호 메일 탐색을 시작합니다...", Level.Info);

                OpenQA.Selenium.IWebElement targetMail = null;

                IWebElement SearchForMail(int waitSeconds)
                {
                    IWebElement foundMail = null;
                    int maxAttempts = waitSeconds * 1000 / 300;

                    for (int attempt = 0; attempt < maxAttempts; attempt++)
                    {
                        driver.SwitchTo().DefaultContent();
                        bool matched = SearchFramesRecursively(driver, d =>
                        {
                            var mailItems = d.FindElements(By.CssSelector("li p[title*='GATEONE']"));
                            if (mailItems.Count > 0)
                            {
                                var liElement = mailItems[0].FindElement(By.XPath(".."));
                                var clickableAreas = liElement.FindElements(By.CssSelector("a.title-block"));
                                foundMail = clickableAreas.Count > 0 ? clickableAreas[0] : mailItems[0];
                                return true;
                            }
                            return false;
                        });
                        if (matched) break;
                        Thread.Sleep(300);
                    }
                    return foundMail;
                }

                targetMail = SearchForMail(5);

                if (targetMail == null)
                {
                    LogMessage("5초 대기 후 메일이 없어 새로고침(메일함 버튼 클릭)을 시도합니다.", Level.Warning);
                    bool refreshClicked = false;
                    
                    driver.SwitchTo().DefaultContent();
                    try
                    {
                        var refreshBtns = driver.FindElements(OpenQA.Selenium.By.CssSelector("#headerCountWrap a.mail-cnt"));
                        if (refreshBtns.Count > 0) { refreshBtns[0].Click(); refreshClicked = true; }
                    }
                    catch { }

                    if (!refreshClicked)
                    {
                        foreach (var frameTag in new[] { "iframe", "frame" })
                        {
                            var frames = driver.FindElements(OpenQA.Selenium.By.TagName(frameTag));
                            for (int i = 0; i < frames.Count; i++)
                            {
                                driver.SwitchTo().DefaultContent();
                                driver.SwitchTo().Frame(i);
                                try
                                {
                                    var refreshBtns = driver.FindElements(OpenQA.Selenium.By.CssSelector("#headerCountWrap a.mail-cnt"));
                                    if (refreshBtns.Count > 0)
                                    {
                                        refreshBtns[0].Click();
                                        refreshClicked = true;
                                        break;
                                    }
                                }
                                catch { }
                            }
                            if (refreshClicked) break;
                        }
                    }

                    if (refreshClicked)
                    {
                        LogMessage("새로고침 클릭 성공. 다시 5초간 탐색합니다.", Level.Info);
                        Thread.Sleep(1000); 
                        targetMail = SearchForMail(5);
                    }
                }

                if (targetMail != null)
                {
                    try
                    {
                        ((OpenQA.Selenium.IJavaScriptExecutor)driver).ExecuteScript("arguments[0].scrollIntoView({block: 'center'});", targetMail);
                        Thread.Sleep(200);
                        targetMail.Click();
                    }
                    catch (OpenQA.Selenium.ElementNotInteractableException)
                    {
                        LogMessage("일반 클릭 실패. JS Click으로 재시도합니다.", Level.Warning);
                        ((OpenQA.Selenium.IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", targetMail);
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"클릭 중 예외 발생, JS Click 시도: {ex.Message}", Level.Warning);
                        ((OpenQA.Selenium.IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", targetMail);
                    }
                    
                    LogMessage("최신 인증번호 메일을 성공적으로 찾아 클릭했습니다.", Level.Info);
                    return true;
                }
                else
                {
                    LogMessage("새로고침 후에도 'GATEONE' 키워드가 포함된 메일을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "5. 메일 수신함에서 인증 메일을 찾아 클릭하는 데 실패했습니다.";
                    return false;
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "메일 탐색 중 오류 발생");
                errorMessage = "5. 메일 수신함에서 인증 메일을 찾아 클릭하는 데 실패했습니다.";
                return false;
            }
        }

        public static string AutoConnect_5_Step_ExtractOTP(OpenQA.Selenium.IWebDriver driver, out string errorMessage)
        {
            errorMessage = "";
            try
            {
                LogMessage("메일 본문에서 인증번호 추출을 시도합니다...", Level.Info);

                OpenQA.Selenium.IWebElement SearchForIframe(int waitSeconds)
                {
                    IWebElement foundIframe = null;
                    int maxAttempts = waitSeconds * 1000 / 300;

                    for (int attempt = 0; attempt < maxAttempts; attempt++)
                    {
                        driver.SwitchTo().DefaultContent();
                        bool matched = SearchFramesRecursively(driver, d =>
                        {
                            var iframes = d.FindElements(By.Id("ctl00_CotPlaceContent_hifrMailContent"));
                            if (iframes.Count > 0)
                            {
                                foundIframe = iframes[0];
                                return true;
                            }
                            return false;
                        });
                        if (matched) break;
                        Thread.Sleep(300);
                    }
                    return foundIframe;
                }

                OpenQA.Selenium.IWebElement iframe = SearchForIframe(15);

                if (iframe == null)
                {
                    LogMessage("메일 본문을 담고 있는 iframe을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "6. 메일 본문에서 인증번호(OTP)를 추출하는 데 실패했습니다.";
                    return null;
                }

                driver.SwitchTo().Frame(iframe);
                LogMessage("메일 본문 iframe 전환 성공.", Level.Info);

                OpenQA.Selenium.IWebElement divBody = null;
                for (int i = 0; i < 50; i++)
                {
                    try
                    {
                        var bodies = driver.FindElements(OpenQA.Selenium.By.Id("divBody"));
                        if (bodies.Count > 0)
                        {
                            divBody = bodies[0];
                            break;
                        }
                    }
                    catch { }
                    Thread.Sleep(200);
                }

                if (divBody == null)
                {
                    LogMessage("인증번호 텍스트가 있는 divBody 영역을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "6. 메일 본문에서 인증번호(OTP)를 추출하는 데 실패했습니다.";
                    return null;
                }

                string mailText = divBody.Text;
                LogMessage($"추출된 메일 텍스트: {mailText}", Level.Info);

                System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(mailText, @"\d{6}");
                if (match.Success)
                {
                    string otpCode = match.Value;
                    LogMessage($"인증번호 추출 완료: [{otpCode}]", Level.Info);

                    try
                    {
                        LogMessage("추출 완료된 인증번호 메일의 완전삭제를 시도합니다...", Level.Info);
                        
                        var deleteBtn = FindVisibleElementByIdInFrames(driver, "ctl00_CotPlaceButton_hbtnHardDelete")
                                     ?? FindVisibleElementByIdInFrames(driver, "ctl00_CotPlaceButton_hspanHardDelete");
                        if (deleteBtn != null)
                        {
                            deleteBtn.Click();
                            LogMessage("완전삭제 버튼 클릭 완료. 알럿(Alert) 발생 대기 중...", Level.Info);
                            Thread.Sleep(500); // 자바스크립트 알럿(확인 창) 대기

                            try
                            {
                                var alert = driver.SwitchTo().Alert();
                                alert.Accept();
                                LogMessage("메일 완전삭제 알림창(Alert) 자동 승인 완료.", Level.Info);
                                Thread.Sleep(500); // 삭제 완료까지 잠시 대기
                            }
                            catch
                            {
                                LogMessage("알림창(Alert)이 발생하지 않았거나 자동으로 처리되었습니다.", Level.Info);
                            }
                            LogMessage("사용된 메일 완전삭제 처리가 완료되었습니다.", Level.Info);
                        }
                        else
                        {
                            LogMessage("완전삭제 버튼을 찾지 못해 삭제 과정을 건너뜁니다.", Level.Warning);
                        }
                    }
                    catch (Exception exDel)
                    {
                        LogMessage($"메일 완전삭제 중 오류 발생(무시됨): {exDel.Message}", Level.Warning);
                    }

                    return otpCode;
                }
                else
                {
                    LogMessage("메일 본문에서 6자리 연속된 숫자를 찾을 수 없습니다.", Level.Error);
                    errorMessage = "6. 메일 본문에서 인증번호(OTP)를 추출하는 데 실패했습니다.";
                    return null;
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "인증번호 추출 중 오류 발생");
                errorMessage = "6. 메일 본문에서 인증번호(OTP)를 추출하는 데 실패했습니다.";
                return null;
            }
        }

        public static bool AutoConnect_6_Step_EnterOTP(OpenQA.Selenium.IWebDriver driver, string otpCode, string originalHandle, out string errorMessage)
        {
            errorMessage = "";
            try
            {
                LogMessage("메일 탭을 닫고 원래 탭(인증번호 입력창)으로 복귀합니다...", Level.Info);
                driver.Close();

                driver.SwitchTo().Window(originalHandle);
                LogMessage("원래 탭으로 복귀 완료. 인증번호 입력을 시작합니다.", Level.Info);
                
                IWebElement SearchForOtpInput(int waitSeconds)
                {
                    IWebElement foundInput = null;
                    int maxAttempts = waitSeconds * 1000 / 300;

                    for (int attempt = 0; attempt < maxAttempts; attempt++)
                    {
                        driver.SwitchTo().DefaultContent();
                        bool matched = SearchFramesRecursively(driver, d =>
                        {
                            var inputs = d.FindElements(By.Id("vali_num"));
                            foreach (var input in inputs)
                            {
                                if (input.Displayed)
                                {
                                    foundInput = input;
                                    return true;
                                }
                            }
                            if (inputs.Count > 0 && foundInput == null)
                            {
                                foundInput = inputs[inputs.Count - 1];
                            }
                            return false;
                        });
                        if (matched) break;
                        Thread.Sleep(300);
                    }
                    return foundInput;
                }

                OpenQA.Selenium.IWebElement otpInput = SearchForOtpInput(15);

                if (otpInput == null)
                {
                    LogMessage("15초 대기 후에도 인증번호 입력창(vali_num)을 찾을 수 없습니다.", Level.Error);
                    errorMessage = "8. 추출된 인증번호를 GateOne 화면에 입력하고 확인하는 데 실패했습니다.";
                    return false;
                }

                try
                {
                    LogMessage("[입력 1단계] 일반 SendKeys 시도...", Level.Info);
                    otpInput.Clear();
                    otpInput.SendKeys(otpCode);
                    otpInput.SendKeys(OpenQA.Selenium.Keys.Enter);
                    LogMessage("[입력 1단계] 일반 SendKeys 성공!", Level.Info);
                }
                catch (Exception ex1)
                {
                    LogMessage($"[입력 1단계] 일반 SendKeys 실패: {ex1.Message}", Level.Warning);
                    
                    var js = (OpenQA.Selenium.IJavaScriptExecutor)driver;
                    try
                    {
                        LogMessage("[입력 2단계] 스크롤 이동 후 일반 SendKeys 시도...", Level.Info);
                        js.ExecuteScript("arguments[0].scrollIntoView({block: 'center'});", otpInput);
                        Thread.Sleep(200);
                        otpInput.SendKeys(otpCode);
                        otpInput.SendKeys(OpenQA.Selenium.Keys.Enter);
                        LogMessage("[입력 2단계] 스크롤 후 일반 SendKeys 성공!", Level.Info);
                    }
                    catch (Exception ex2)
                    {
                        LogMessage($"[입력 2단계] 스크롤 후 일반 SendKeys 실패: {ex2.Message}", Level.Warning);
                        try
                        {
                            LogMessage("[입력 3단계] JS 값 강제 주입 및 엔터키 전송 시도...", Level.Info);
                            // form.submit()은 페이지 전체 새로고침을 유발할 수 있으므로 제거!
                            // 1. 값 강제 주입
                            js.ExecuteScript("arguments[0].value = arguments[1];", otpInput, otpCode);
                            // 2. React/Vue 등 프론트엔드 프레임워크가 값을 인식하도록 이벤트 발생
                            js.ExecuteScript("arguments[0].dispatchEvent(new Event('input', { bubbles: true })); arguments[0].dispatchEvent(new Event('change', { bubbles: true }));", otpInput);
                            
                            // 3. 해당 엘리먼트에 강제로 포커스를 맞춤
                            js.ExecuteScript("arguments[0].focus();", otpInput);
                            Thread.Sleep(200);
                            
                            // 4. 포커스된 엘리먼트(ActiveElement)에 엔터키만 전송하여 정상적인 자체 JS 검증을 타도록 유도
                            driver.SwitchTo().ActiveElement().SendKeys(OpenQA.Selenium.Keys.Enter);
                            
                            LogMessage("[입력 3단계] JS 강제 주입 및 포커스 엔터 전송 성공!", Level.Info);
                        }
                        catch (Exception ex3)
                        {
                            LogMessage($"[입력 3단계] JS 주입/엔터 전송 실패: {ex3.Message}", Level.Warning);
                            try
                            {
                                LogMessage("[입력 4단계] 화면 전체를 덮는 강제 Action 키보드 타이핑 시도...", Level.Info);
                                // 포커스마저 안 먹힐 경우 최후의 수단으로 화면 자체에 키보드를 쏴버림
                                new OpenQA.Selenium.Interactions.Actions(driver)
                                    .SendKeys(otpCode)
                                    .SendKeys(OpenQA.Selenium.Keys.Enter)
                                    .Perform();
                                LogMessage("[입력 4단계] Action 강제 키보드 타이핑 성공!", Level.Info);
                            }
                            catch (Exception ex4)
                            {
                                LogMessage($"[입력 4단계] Action 키보드 타이핑마저 실패: {ex4.Message}", Level.Error);
                                errorMessage = "8. 추출된 인증번호를 GateOne 화면에 입력하고 확인하는 데 실패했습니다.";
                                return false;
                            }
                        }
                    }
                }

                LogMessage("인증번호 입력 및 엔터 절차 완료.", Level.Info);
                return true;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "인증번호 입력 중 오류 발생");
                errorMessage = "8. 추출된 인증번호를 GateOne 화면에 입력하고 확인하는 데 실패했습니다.";
                return false;
            }
        }
    }
}
