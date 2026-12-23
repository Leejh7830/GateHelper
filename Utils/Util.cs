using ClosedXML.Excel;
using OpenQA.Selenium;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using static GateHelper.LogManager;
using static GateHelper.Util_Element;

namespace GateHelper
{
    public static class Util // 공통 유틸리티
    {
        #region [Chrome Protocol Popup Control (Keyboard Injection)]

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        private static class NativeMethods
        {
            public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

            [DllImport("user32.dll")]
            public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        }

        /// <summary>
        /// 실행 중인 Chrome 창 중 첫 번째 창을 찾아 포그라운드로 활성화합니다.
        /// </summary>
        /// <returns>Chrome 창을 찾아 활성화했으면 true, 아니면 false</returns>
        public static bool SetChromeForeground(out IntPtr chromeHwnd)
        {
            IntPtr found = IntPtr.Zero;
            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                var sb = new StringBuilder(512);
                GetWindowText(hWnd, sb, 512);
                string title = sb.ToString();
                if (title.IndexOf("Chrome", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            chromeHwnd = found;
            if (found != IntPtr.Zero)
            {
                SetForegroundWindow(found);
                return true;
            }
            return false;
        }

        public static bool SetChromeForeground()
        {
            return SetChromeForeground(out _);
        }

        /// <summary>
        /// Chrome 브라우저 창에 포커스를 맞추고 키보드 입력을 주입하여
        /// "MDOHelper을(를) 여시겠습니까?" 다이얼로그를 자동 처리합니다.
        /// 페이지 로드 완료를 감지한 뒤 bufferMs 만큼만 기다리고 즉시 처리합니다.
        /// </summary>
        /// <param name="driver">Selenium IWebDriver (페이지 로드 감지용)</param>
        /// <param name="bufferMs">페이지 로드 완료 후 팝업 뜰 때까지 추가 대기 (기본 800ms)</param>
        /// <param name="pageLoadTimeoutMs">페이지 로드 최대 대기시간 (기본 15초)</param>
        public static bool HandleMDOHelperDialog(IWebDriver driver, int bufferMs = 800, int pageLoadTimeoutMs = 15000)
        {
            try
            {
                // 1. 페이지 로드 완료까지 대기 (document.readyState == 'complete')
                LogMessage("[MDOHelper] 페이지 로드 완료 감지 대기 중...", Level.Info);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool loaded = false;
                while (sw.ElapsedMilliseconds < pageLoadTimeoutMs)
                {
                    try
                    {
                        var js = driver as OpenQA.Selenium.IJavaScriptExecutor;
                        string state = js?.ExecuteScript("return document.readyState")?.ToString();
                        if (state == "complete")
                        {
                            loaded = true;
                            break;
                        }
                    }
                    catch { /* 드라이버 전환 중 예외 무시 */ }
                    Thread.Sleep(200);
                }

                if (!loaded)
                    LogMessage($"[MDOHelper] 페이지 로드 타임아웃 ({pageLoadTimeoutMs}ms), 그래도 진행합니다.", Level.Warning);
                else
                    LogMessage($"[MDOHelper] 페이지 로드 완료 감지 ({sw.ElapsedMilliseconds}ms 소요)", Level.Info);

                // 2. 팝업이 뜰 여유 시간
                Thread.Sleep(bufferMs);

                // 3. Chrome 창 활성화 및 실제 포그라운드 진입 여부 검증 (안전 가드)
                if (!SetChromeForeground(out IntPtr chromeHwnd))
                {
                    LogMessage("[MDOHelper] Chrome 창을 찾지 못했습니다.", Level.Warning);
                    return false;
                }

                Thread.Sleep(400);

                // 실제 현재 활성(포그라운드) 창이 Chrome이 아니면 키보드 주입을 중단하여 GateHelper 버튼 오동작 원천 차단
                IntPtr activeHwnd = GetForegroundWindow();
                var activeSb = new StringBuilder(256);
                GetWindowText(activeHwnd, activeSb, 256);
                string activeTitle = activeSb.ToString();
                bool isChromeActive = (activeHwnd == chromeHwnd)
                    || (activeTitle.IndexOf("Chrome", StringComparison.OrdinalIgnoreCase) >= 0);

                if (!isChromeActive)
                {
                    LogMessage($"[MDOHelper] Chrome이 포그라운드가 아니므로 키보드 주입을 건너뜁니다. (현재 활성 창: '{activeTitle}')", Level.Warning);
                    return false;
                }

                LogMessage($"[MDOHelper] Chrome 포그라운드 확인 완료, 키보드 주입 시작", Level.Info);

                SendKeys.SendWait("{TAB}");  // 체크박스 포커스
                Thread.Sleep(300);
                SendKeys.SendWait(" ");      // 체크박스 체크
                Thread.Sleep(300);
                SendKeys.SendWait("{TAB}");  // 열기 버튼 포커스
                Thread.Sleep(300);
                SendKeys.SendWait(" ");      // 열기 버튼 클릭

                LogMessage("[MDOHelper] 키보드 처리 완료", Level.Info);
                return true;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "[MDOHelper] 팝업 처리 중 오류 발생");
                return false;
            }
        }

        #endregion Chrome 프로토콜 팝업 제어 (키보드 주입 방식)


        public static string CreateMetaFolderAndGetPath()
        {
            string metaPath = Path.Combine(Application.StartupPath, "_meta");

            if (!Directory.Exists(metaPath))
            {
                Directory.CreateDirectory(metaPath);
                LogMessage("Create Meta Folder", Level.Info);
            }

            return metaPath;
        }

        // 중앙화된 _meta 경로 접근
        public static string MetaFolder => CreateMetaFolderAndGetPath();

        /// <summary>
        /// 서버 접속(Connecting), 자동 로그인 및 OTP 인증(AuthInProgress) 등 프로그램의 핵심 메인 작업이 진행 중인지 확인합니다.
        /// </summary>
        public static bool IsAnyMainOperationBusy()
        {
            try
            {
                if (Util_Connect.IsConnecting || Util_Connect.IsAuthInProgress) return true;
                return false;
            }
            catch
            {
                return false;
            }
        }

        public static string GetMetaPath(params string[] parts)
        {
            string basePath = MetaFolder;
            if (parts == null || parts.Length == 0) return basePath;
            return Path.Combine(new[] { basePath }.Concat(parts).ToArray());
        }

        public static string EnsureReleaseNotesInMeta()
        {
            string metaNotesPath = GetMetaPath("ReleaseNotes.txt");
            string content =
@"
v2.7.0 / 26.12.22 / Stable Version
- leejh7830@lgespartner.com
- 비영리 목적으로 제작한 유틸리티입니다.


[ 신규 사항 ] 진행중 : 
6. 신규 / 전체 서버를 리스트에 저장하는 기능
7. 신규 / 마우스 감지 및 일정 시간(사용자 비활성) 후 자동 마우스 움직임 기능 추가
8. 신규 / 레이아웃 폼 생성, 설비 레이아웃 클릭 시 바로 해당 AP로 이동


[ 개선 사항 ] 진행중 : 
1. 개선 / FAV One Click Connect 오류 (검색은 되지만 접속 시 찾을 수 없음)
2. 개선 / 드라이버종료되면 팝업옵션 끄기
3. 개선 / 날짜별로그확인 기능
4. 개선 / 접속할때 웹페이지가 접속목록이 아닌 다른 페이지에 있으면 접속목록 페이지로 이동
10. 개선 / ExcelAnalysis 기능 개선 (대표기준이 되는 호기를 사용자가 선정)
11. 개선 / ExcelAnalysis 기능 개선 (Dgv 가로스크롤 추가, HeaderColumn 길이 조정)
14. 개선 / MDOHelper Handle이 Auto Login Off 일때도 동작함


[완료]

v1.0.0
25.03.04 서버자동접속(ID/PW 입력) 기능
25.03.06 즐겨찾기 버튼 및 클릭 기능
25.03.09 서버리스트 기능
25.03.14 DriverManager.cs 추가
25.03.17 Log(읽기/쓰기) 기능
25.03.20 ListView(서버목록) 기능
25.03.24 FlowLayoutList(이미지 보기/저장) 기능
25.03.27 Driver/Network 상태 표시, Search Server 기능
25.03.28 ListView 클릭 접속 기능(Option)

v2.0.0
25.08.18 OP) Popup/Modal 해제 기능 (30분마다 Gateone 비밀번호 알림창 해제)
25.08.19 OP) ListView 중복 제거 기능
25.08.20 OP) 옵션전용폼 추가 및 옵션변수 이동
25.09.04 ListView 메모 기능
25.09.25 OP) GraceTime 기능 (해당시간마다 팝업창 체크, 기본 5초 인터넷환경 고려)
25.10.20 OP) 옵션설명 라벨 추가 / _meta 폴더 이동 기능 강화 / OP) FAV OneClick 접속 기능 추가
25.10.21 Preset 기능 추가

v2.1.0 / 25.10.29 DriverManager 개선 및 ChromeDriver 자동업데이트 기능 추가 (ChromeDriverManager.cs)
v2.1.1 / 25.11.05 GetServerListFromWebPage 추가 (웹페이지에 접속서버가 있으면 재검색 안하고 바로 접속)
v2.1.2 / 25.11.10 [UDP] BroadCast 수신 기능 추가 (Util_RDP.cs) - 접속서버 공유 시스템
v2.1.3 / 25.11.15 [UDP] 접속/종료 시 송신
v2.1.4 / 25.12.16 개선 - 현재 화면의 서버목록에 접속하려는 서버가 없으면 스크롤하여 검색
v2.1.5 / 25.12.17 개선 - Listview 컨텍스트 메뉴 색상 반전 (현재 색상모드와 불일치)

v2.2.0 / 25.12.22 신규 - WorkLog 추가 (작업 메모용, Reference 탭)
v2.2.1 / 26.01.07 개선 - WorkLog 기능추가 (이미지붙여넣기)
v2.2.2 / 26.01.13 신규 - SandBox 추가
v2.2.3 / 26.01.17 개선 - SandBox - BitFlip
v2.2.4 / 26.01.29 개선 - SandBox - SignalLink
v2.2.5 / 26.03.30 개선 - 프로그램 종료(X) 클릭 시 확인 창 띄우기 / 리스트뷰에서 바로 접속 시 검색 텍스트 박스 비우기
v2.2.6 / 26.04.08 개선 - Disable Pop up -> Auto Screen Unlock 으로 변경, 통합관리시스템(Manufacturing Management) 연결

v2.3.0 / 26.05.12 신규 - MGMT 사이트 오픈 및 이동
v2.3.1 / 26.05.14 개선 - MGMT 자동로그인 기능 구현 / Main과 Management Handle 관리 구분 및 인터락 구현
v2.3.2 / 26.06.10 신규 - (안정화버전) 통합모니터링(MGMT) STO 데이터 수집 / 신규 - ServerMapping 기능 추가 (호기명 입력 시 서버 매핑)
v2.3.3 / 26.06.19 신규 - Drag & Drop 기능 추가 (파일 즐겨찾기 등록)

v2.4.0 / 26.06.24 신규 - LogValidator 기능 추가 (로그 분석 및 통계, 필터링)
v2.4.1 / 26.07.05 개선 - LogValidator 기능 개선 (UI/UX 배치, 스텝 하이라이팅, 스텝 OR/AND/TimeOut 추가)
v2.4.2 / 26.07.20 개선 - DisplayChange Detect 시, 가장자리 잘림 현상 수정
v2.4.3 / 26.07.23 개선 - Auto Login 기능 추가 / BackgroundMonitoring 추가 / toast 알림 추가
v2.4.4 / 26.07.27 신규 - Variable Excel 분석 탭 추가
v2.4.5 / 26.07.29 개선 - UI 화면크기 윈도우 배율에 따라 화면 밖으로 밀려나가는 현상 수정 (화면 원복) / Region 포맷 통일
v2.4.6 / 26.08.13 개선 - Excel Analyzer 고유/공통 변수 상호 배타 로직 및 우클릭 메뉴, 예외 처리 시각화(X 마크) 적용
v2.4.7 / 26.09.10 신규 - EncryptCredentialsOnStart 기능 추가 (ID/PW 암호화 안전 저장)
v2.4.8 / 26.10.07 신규 - SandBox - MysteryTime (추리 게임) 추가
v2.5.0 / 26.10.15 신규 - SandBox - AI TREND (GitHub 실시간 급상승 및 Gemini 한국어 심층 요약 분석기) 추가 및 안정화
v2.5.1 / 26.10.18 개선 - AI TREND 5대 핵심 뉴스(IT/세계경제/국내경제/스포츠/E스포츠) 확장 및 사용자 관심 키워드 추가/관리 기능 구축, 2단계 점진적 초고속 렌더링
v2.5.3 / 26.10.19 신규 - GateHelper Analytics & System Dashboard (_meta/dashboard 별도 관리, 실시간 리소스 모니터링, 총 가동시간/접속통계, 샌드박스 업적 전당, 최근 에러 로그 타임라인)
v2.5.5 / 26.10.25 밸런스&안정화 - Core Front 전술 스킬 5종 재편

v2.6.0 / 26.12.07 개선 - SandBox 분리
v2.6.1 / 26.12.08 신규 - 통합계정관리 기능 추가 (기본 프리셋 A/B 및 서버별 전용 ID/PW 암호화 통합 관리, ListView Key 열·우클릭 설정 및 자동 우선 접속)
v2.6.2 / 26.12.12 신규 - 7종 테마 팔레트 추가 (Dark/Nord/Forest/Amber · Light/Retro/Sage), 테마 자동 저장 및 대시보드·워크로그·하단 아이콘 실시간 색상 연동
v2.6.3 / 26.12.13 개선 - 도트 UI 확장 / 서버 매핑 UI/UX / 탭 셀렉터 UI 개선
v2.6.4 / 26.12.14 개선 - Detect 경과 시간·3회 실패 5분 쿨다운 / 드롭다운 자동 확장 / 긴 서버명 버튼 2줄 표시 / 테마 가독성 보완
v2.6.5 / 26.12.15 개선 - 종료 시 ListView 예외 수정 / 서브폼 메모리 정리 / FAV 기본 텍스트 보완
v2.6.6 / 26.12.16 개선 - 처음 사용자용 툴팁 추가 / 파일버전 및 관리자앱명 수정
v2.6.7 / 26.12.17 신규 - RDP 상단 서버명 배너 옵션 추가 / FAV 스마트 접속·2줄 표시 / Detect 대기 상태 표시
v2.6.8 / 26.12.19 개선 - Cyan·Violet·Emerald 테마 추가 / RDP 배너 반응속도·호버 숨김 개선 / 접속 토스트·전역 단축키(RDP 목록·Main 소환) 추가
v2.6.9 / 26.12.20 개선 - RDP 목록 메인(전체 최소화) 추가 / 대시보드 배경·테두리·크기 고정 / 옵션 버튼 가독성·툴팁·로그 레벨 정비
v2.7.0 / 26.12.22 안정화 - UDP 기능 제거 / 서버매핑 공정 검색·병합·4줄 표시 / 대시보드 자동 동기화 및 보안 강화
        
";
            try
            {
                // 항상 덮어쓰기
                File.WriteAllText(metaNotesPath, content, System.Text.Encoding.UTF8);
                LogMessage("Updated _meta/ReleaseNotes.txt content", Level.Info);
                return metaNotesPath;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                return metaNotesPath;
            }
        }

        public static void OpenReleaseNotes()
        {
            // 먼저 _meta내 파일을 보장하도록 처리
            string metaNotesPath = EnsureReleaseNotesInMeta();

            try
            {
                Process.Start(new ProcessStartInfo(metaNotesPath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"An error occurred while opening the release notes: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        public static void InputKeys(string keys, int intervalMilliseconds = 1000)
        {
            try
            {
                Thread.Sleep(1000);
                string[] keyArray = keys.Split(',');

                foreach (string key in keyArray)
                {
                    string trimmedKey = key.Trim();

                    if (trimmedKey.StartsWith("{") && trimmedKey.EndsWith("}"))
                    {
                        SendKeys.SendWait(trimmedKey);
                    }
                    else if (trimmedKey.ToUpper() == "SPACE")
                    {
                        SendKeys.SendWait(" ");
                    }
                    else
                    {
                        SendKeys.SendWait(trimmedKey);
                    }

                    Thread.Sleep(intervalMilliseconds);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"키 입력 오류: {ex.Message}");
                LogException(ex, Level.Error);
            }
        }


        public static bool SwitchToMainHandle(IWebDriver driver, string mainHandle)
        {
            try
            {
                // 1. 핸들 정보 자체가 없거나 드라이버가 닫힌 경우
                if (string.IsNullOrEmpty(mainHandle) || driver == null)
                {
                    throw new Exception("메인 창 핸들 정보가 존재하지 않습니다.");
                }

                // 2. 현재 포커스된 창이 닫혔을 때 WindowHandles 자체가 예외를 던지는 경우 방어
                System.Collections.ObjectModel.ReadOnlyCollection<string> handles;
                try
                {
                    handles = driver.WindowHandles;
                }
                catch (OpenQA.Selenium.NoSuchWindowException)
                {
                    // 닫힌 팝업에 포커스가 남아있는 상태 → mainHandle로 직접 전환
                    LogManager.LogMessage("현재 창이 닫혀있어 mainHandle로 직접 전환 시도", LogManager.Level.Warning);
                    driver.SwitchTo().Window(mainHandle);
                    return true;
                }

                // 3. 현재 열린 창 목록에 메인 핸들이 있는지 확인
                if (!handles.Contains(mainHandle))
                {
                    throw new OpenQA.Selenium.NoSuchWindowException("사용자가 메인 페이지 창을 닫았거나 유실되었습니다.");
                }

                // 4. 정상적으로 탭 전환
                driver.SwitchTo().Window(mainHandle);
                return true;
            }
            catch (Exception ex)
            {
                // [크리티컬 로그 기록]
                LogManager.LogException(ex, LogManager.Level.Critical, "Main Handle 유실 감지");

                // [사용자에게 명확한 가이드 제공]
                MessageBox.Show(
                    "메인 제어 창을 찾을 수 없는 크리티컬한 문제가 발생했습니다.\n\n" +
                    "1. 사용자가 메인 브라우저 탭을 직접 닫았을 수 있습니다.\n" +
                    "2. 브라우저 연결이 예기치 않게 끊어졌을 수 있습니다.\n\n" +
                    "[Start Operation] 버튼을 눌러 처음부터 다시 시작해주세요.",
                    "시스템 중단",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Stop
                );

                return false; // 실패 반환
            }
        }



        public static void ValidateServerInfo(string inputText, out string serverName, out string serverIP)
        {
            serverName = null;
            serverIP = null;

            if (string.IsNullOrEmpty(inputText))
            {
                throw new ArgumentException("검색어 입력 값 없음.");
            }

            // IP 주소 형식 검사 (정규식 사용, 부분 입력 허용)
            string ipPattern = @"^([0-9]{1,3}\.){0,3}[0-9]{1,3}$";
            if (Regex.IsMatch(inputText, ipPattern))
            {
                // IP 주소 형식인 경우 (부분 입력 허용)
                serverIP = inputText;
            }
            else
            {
                // IP 주소 형식이 아닌 경우 (서버 이름으로 간주)
                serverName = inputText;
            }
        }


        // 새로운 FAV : 검색 동작 수행하고 서버 이름(또는 빈 문자열)을 반환
        public static string ClickFavBtnAndGetServerName(IWebDriver _driver, Config config, int favIndex, ChromeDriverManager chromeDriverManager)
        {
            if (!chromeDriverManager.IsDriverReady(_driver))
                return string.Empty;

            try
            {
                string favKey = $"Fav{favIndex}";
                LogMessage($"BtnFav{favIndex} Click (search-only)", Level.Info);

                string favValue = config.GetType().GetProperty(favKey).GetValue(config)?.ToString() ?? string.Empty;
                string serverName, serverIP;
                ValidateServerInfo(favValue, out serverName, out serverIP);

                if (!string.IsNullOrEmpty(serverIP))
                {
                    // IP 주소인 경우
                    SendKeysToElement(_driver, "//*[@id='id_IPADDR']", serverIP);
                    SendKeysToElement(_driver, "//*[@id='id_DEVNAME']", "");
                }
                else if (!string.IsNullOrEmpty(serverName))
                {
                    // 서버 이름인 경우
                    SendKeysToElement(_driver, "//*[@id='id_DEVNAME']", serverName);
                    SendKeysToElement(_driver, "//*[@id='id_IPADDR']", "");
                }

                ClickElementByXPath(_driver, "//*[@id='access_control']/table/tbody/tr[2]/td/a");

                // 페이지상에 결과가 로드될 때까지 대기
                WaitForElementLoadByXPath(_driver, "//*[@id='seltable']/tbody[1]/tr/td[4]", 10);

                // 반환: 서버 이름(연결 시 사용)
                return serverName;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                return string.Empty;
            }
        }

        // 릴리즈노트 버전 당겨오기
        public static string GetCurrentVersionFromReleaseNotes()
        {
            string metaNotesPath = Util.GetMetaPath("ReleaseNotes.txt");
            if (!System.IO.File.Exists(metaNotesPath))
                return "Unknown";

            try
            {
                using (var reader = new System.IO.StreamReader(metaNotesPath))
                {
                    while (!reader.EndOfStream)
                    {
                        string line = reader.ReadLine();
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            // 첫 번째 비어있지 않은 줄을 버전으로 간주
                            return line.Trim();
                        }
                    }
                }
            }
            catch
            {
                // 예외 발생 시 Unknown 반환
            }
            return "Unknown";
        }




        ////////////////////////////////////////////////////////// Server Keyword Mapping START /////////////////////////////////////////////////////////////////////////////

        public enum ServerMappingMatchField
        {
            None = 0,
            Process = 1,
            Keyword = 2,
            Server = 3
        }

        public sealed class ServerMappingCandidate
        {
            public string TargetServer { get; set; }
            public string ProcessName { get; set; }
            public string PrimaryKeyword { get; set; }
            public string DisplayKeyword { get; set; }
            public string SelectedText { get; set; }
            public ServerMappingMatchField MatchedField { get; set; }
            public bool IsEmptyNotice { get; set; }
        }

        private sealed class ServerMappingRow
        {
            public int RowNumber { get; set; }
            public string TargetServer { get; set; }
            public string NormalizedTargetServer { get; set; }
            public string ProcessName { get; set; }
            public string SearchableProcessName { get; set; }
            public string NormalizedSearchableProcessName { get; set; }
            public List<string> Keywords { get; set; } = new List<string>();
            public List<string> NormalizedKeywords { get; set; } = new List<string>();
            public List<string> DisplayKeywords { get; set; } = new List<string>();
        }

        public sealed class ServerMappingValidationReport
        {
            public List<string> Errors { get; } = new List<string>();
            public List<string> Warnings { get; } = new List<string>();
            public int LoadedRowCount { get; set; }
            public int DeduplicatedExactRowCount { get; set; }
            public bool HasErrors => Errors.Count > 0;
            public bool HasWarnings => Warnings.Count > 0;
        }

        // #21 + G2: 수천·수만 행 더미 파일 사전 차단 상한 (실제 규모 수십~수백 행 대비 여유 확보)
        public const long MaxServerMappingFileBytes = 5L * 1024 * 1024;
        public const int MaxServerMappingRows = 2000;
        public const int MaxKeywordsPerRow = 30;
        public const int MaxCellTextLength = 200;

        private static readonly object _mappingCacheLock = new object();
        private static Dictionary<string, string> _serverMappingCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _serverMappingNormalizedCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _serverMappingServerCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ServerMappingRow> _serverMappingRows =
            new List<ServerMappingRow>();
        private static bool _hasLoadedMappingOnce = false;
        private static string _lastMappingFilePath = string.Empty;
        private static DateTime _lastMappingWriteUtc = DateTime.MinValue;
        private static long _lastMappingFileLength = -1;
        private static ServerMappingValidationReport _pendingValidationReport = null;
        private static string _pendingValidationFileVersion = string.Empty;
        private static string _lastShownValidationFileVersion = string.Empty;
        public static ServerMappingValidationReport LastMappingValidationReport { get; private set; } = new ServerMappingValidationReport();

        /// <summary>
        /// #19: 호기(키워드) 또는 공정명 중 하나라도 있는 유효 행 수 반환 (둘 다 있는 행도 1건)
        /// </summary>
        public static int ServerMappingCount
        {
            get
            {
                lock (_mappingCacheLock)
                {
                    return _serverMappingRows.Count;
                }
            }
        }

        /// <summary>
        /// 매핑 마스터 엑셀 파일의 존재 여부를 확인하고 없으면 자동 생성합니다.
        /// (3열 표준: TargetServer | Keywords | Process — 기존 2열 파일과 100% 하위 호환)
        /// </summary>
        public static string EnsureMappingFileExists()
        {
            // 이미 존재하는 Util의 폴더 생성/경로 반환 메서드 재사용
            string metaPath = CreateMetaFolderAndGetPath();
            string filePath = Path.Combine(metaPath, "ServerMappingMaster.xlsx");

            try
            {
                // 엑셀 파일이 없으면 새 템플릿 생성
                if (!File.Exists(filePath))
                {
                    using (var workbook = new XLWorkbook())
                    {
                        var worksheet = workbook.Worksheets.Add("MappingMaster");

                        // 표준 가이드 컬럼 작성 (기존 2열 습관 보존을 위해 Process를 3열에 배치)
                        worksheet.Cell(1, 1).Value = "TargetServer";
                        worksheet.Cell(1, 2).Value = "Keywords";
                        worksheet.Cell(1, 3).Value = "Process";

                        // 샘플 데이터 주입
                        worksheet.Cell(2, 1).Value = "Server_C";
                        worksheet.Cell(2, 2).Value = "FSTO_01, 사과, apple";
                        worksheet.Cell(2, 3).Value = "assembly lens #1";

                        worksheet.Columns().AdjustToContents();
                        workbook.SaveAs(filePath);
                    }
                    LogMessage("[생성] 매핑 마스터 기본 템플릿 파일이 _meta에 생성되었습니다.", Level.Info);
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "매핑 마스터 파일 무결성 체크 중 예외 발생");
            }

            return filePath;
        }

        /// <summary>
        /// #4: 일반 공백·탭·전각 공백(U+3000) 등 모든 유니코드 공백을 단일 공백으로 축약하고 소문자화합니다.
        /// </summary>
        internal static string NormalizeSpacing(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var sb = new System.Text.StringBuilder(text.Length);
            bool inSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (char.IsWhiteSpace(ch))
                {
                    if (sb.Length > 0) inSpace = true;
                }
                else
                {
                    if (inSpace)
                    {
                        sb.Append(' ');
                        inSpace = false;
                    }
                    sb.Append(char.ToLowerInvariant(ch));
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// F3 추가 요구 2: 숫자 구간을 수치로 비교하는 자연 정렬 비교자 (#4 < #5 < #12 < #13, 04/4 안정 타이브레이크)
        /// </summary>
        internal static int NaturalCompare(string a, string b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (string.IsNullOrEmpty(a)) return string.IsNullOrEmpty(b) ? 0 : -1;
            if (string.IsNullOrEmpty(b)) return 1;

            int ia = 0, ib = 0;
            int lenA = a.Length, lenB = b.Length;

            while (ia < lenA && ib < lenB)
            {
                bool digA = char.IsDigit(a[ia]);
                bool digB = char.IsDigit(b[ib]);

                if (digA && digB)
                {
                    int startA = ia;
                    while (ia < lenA && char.IsDigit(a[ia])) ia++;
                    int startB = ib;
                    while (ib < lenB && char.IsDigit(b[ib])) ib++;

                    int nzA = startA;
                    while (nzA < ia - 1 && a[nzA] == '0') nzA++;
                    int nzB = startB;
                    while (nzB < ib - 1 && b[nzB] == '0') nzB++;

                    int sigLenA = ia - nzA;
                    int sigLenB = ib - nzB;
                    if (sigLenA != sigLenB)
                        return sigLenA.CompareTo(sigLenB);

                    for (int k = 0; k < sigLenA; k++)
                    {
                        int dCmp = a[nzA + k].CompareTo(b[nzB + k]);
                        if (dCmp != 0) return dCmp;
                    }

                    // 수치가 같으면 원래 자릿수(앞자리 0 개수)로 안정 비교
                    int rawLenA = ia - startA;
                    int rawLenB = ib - startB;
                    if (rawLenA != rawLenB)
                        return rawLenA.CompareTo(rawLenB);
                }
                else
                {
                    char ca = char.ToUpperInvariant(a[ia]);
                    char cb = char.ToUpperInvariant(b[ib]);
                    if (ca != cb) return ca.CompareTo(cb);
                    ia++;
                    ib++;
                }
            }

            if (ia < lenA) return 1;
            if (ib < lenB) return -1;
            return string.Compare(a, b, StringComparison.Ordinal);
        }

        private static void ShowMappingValidationUi(ServerMappingValidationReport report)
        {
            if (report == null) return;

            if (report.HasErrors)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"서버 매핑 엑셀 검증 결과: 오류 {report.Errors.Count}건, 경고 {report.Warnings.Count}건");
                sb.AppendLine();
                sb.AppendLine("[오류 - 수정 필요]");
                foreach (var err in report.Errors.Take(10))
                    sb.AppendLine($"• {err}");
                if (report.Errors.Count > 10)
                    sb.AppendLine($"...외 오류 {report.Errors.Count - 10}건 (상세 내역은 로그 참조)");

                if (report.HasWarnings)
                {
                    sb.AppendLine();
                    sb.AppendLine("[경고 - 확인 권장]");
                    foreach (var warn in report.Warnings.Take(5))
                        sb.AppendLine($"• {warn}");
                    if (report.Warnings.Count > 5)
                        sb.AppendLine($"...외 경고 {report.Warnings.Count - 5}건 (상세 내역은 로그 참조)");
                }

                MessageBox.Show(sb.ToString().Trim(), "서버 매핑 검증 리포트", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (report.HasWarnings)
            {
                string preview = string.Join("\n", report.Warnings.Take(2));
                if (report.Warnings.Count > 2) preview += $"\n...외 {report.Warnings.Count - 2}건 (로그 참조)";
                ToastNotification.Show(preview, $"매핑 확인 ({report.Warnings.Count}건)", ToastIcon.Info, 4200);
            }
        }

        /// <summary>
        /// #7: 검색 입력 중에 미뤄둔 매핑 검증 리포트(모달/토스트)를 입력 종료 시점에 1회만 표시합니다.
        /// </summary>
        public static void FlushPendingMappingValidationReport()
        {
            ServerMappingValidationReport toShow = null;
            lock (_mappingCacheLock)
            {
                if (_pendingValidationReport != null &&
                    !string.Equals(_pendingValidationFileVersion, _lastShownValidationFileVersion, StringComparison.OrdinalIgnoreCase))
                {
                    toShow = _pendingValidationReport;
                    _lastShownValidationFileVersion = _pendingValidationFileVersion;
                }
                _pendingValidationReport = null;
                _pendingValidationFileVersion = string.Empty;
            }

            if (toShow != null)
            {
                ShowMappingValidationUi(toShow);
            }
        }

        /// <summary>
        /// 매핑 엑셀 파일의 수정 시각/크기 변경을 감지하여, 변경된 경우에만 행 단위(TargetServer/Keywords/Process)로 메모리에 재적재합니다.
        /// 1열 세로 병합을 지원하며, 행 번호 기반 검증 리포트(오류/경고 분리)를 1회 표시(또는 입력 중 미루기)합니다.
        /// </summary>
        public static bool LoadServerMappingCache(bool forceReload = false, bool showUiPopup = true, bool deferUiPopup = false)
        {
            return LoadServerMappingCacheFromFile(EnsureMappingFileExists(), forceReload, showUiPopup, deferUiPopup);
        }

        internal static bool LoadServerMappingCacheFromFile(string filePath, bool forceReload = false, bool showUiPopup = true, bool deferUiPopup = false)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                LogMessage("[캐시 로드 실패] 매핑 파일이 존재하지 않습니다.", Level.Error);
                return false;
            }

            DateTime writeUtc;
            long fileLen;
            try
            {
                var fi = new FileInfo(filePath);
                writeUtc = fi.LastWriteTimeUtc;
                fileLen = fi.Length;
            }
            catch
            {
                writeUtc = DateTime.MinValue;
                fileLen = -1;
            }

            string fileVersion = $"{filePath}|{writeUtc.Ticks}|{fileLen}";

            lock (_mappingCacheLock)
            {
                // 유효 행 0건이어도 같은 파일 버전이면 재로드/반복 팝업 원천 차단
                if (!forceReload &&
                    _hasLoadedMappingOnce &&
                    string.Equals(_lastMappingFilePath, filePath, StringComparison.OrdinalIgnoreCase) &&
                    writeUtc == _lastMappingWriteUtc &&
                    fileLen == _lastMappingFileLength)
                {
                    return false;
                }
            }

            var report = new ServerMappingValidationReport();

            // G2: XLWorkbook 파싱 전에 파일 크기 상한을 먼저 검사해 초대형 더미 파일의 메모리·파싱 부하를 원천 차단
            if (fileLen > MaxServerMappingFileBytes)
            {
                double sizeMb = fileLen / (1024.0 * 1024.0);
                double limitMb = MaxServerMappingFileBytes / (1024.0 * 1024.0);
                string capMsg = $"매핑 엑셀 파일 크기({sizeMb:F1}MB)가 허용 상한({limitMb:F0}MB)을 초과하여 열기 전에 차단했습니다. 기존 정상 캐시를 유지합니다.";
                report.Errors.Add(capMsg);
                LogMessage($"[매핑 상한 차단] {capMsg}", Level.Warning);

                lock (_mappingCacheLock)
                {
                    _hasLoadedMappingOnce = true;
                    _lastMappingFilePath = filePath;
                    _lastMappingWriteUtc = writeUtc;
                    _lastMappingFileLength = fileLen;
                    LastMappingValidationReport = report;
                    if (showUiPopup && deferUiPopup)
                    {
                        _pendingValidationReport = report;
                        _pendingValidationFileVersion = fileVersion;
                    }
                    else if (showUiPopup)
                    {
                        _lastShownValidationFileVersion = fileVersion;
                        _pendingValidationReport = null;
                        _pendingValidationFileVersion = string.Empty;
                    }
                }

                if (showUiPopup && !deferUiPopup)
                {
                    ShowMappingValidationUi(report);
                }
                return false;
            }

            var newCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var newNormCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var newServerCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var newRows = new List<ServerMappingRow>();

            // 중복/검증 추적용 인덱스
            var termFirstRow = new Dictionary<string, Tuple<string, int>>(StringComparer.OrdinalIgnoreCase);
            var exactRowSignatureFirstRow = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var normalizedTermToRaw = new Dictionary<string, Tuple<string, int>>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    using (var workbook = new XLWorkbook(stream))
                    {
                        var worksheet = workbook.Worksheet(1);
                        var usedRange = worksheet.RangeUsed();
                        if (usedRange != null)
                        {
                            // #21 + G2: 4열 이후 메모 열을 제외한 1~3열(매핑 열) 사용 범위만으로 행 수 상한 판정
                            int headerRowNum = usedRange.FirstRowUsed().WorksheetRow().RowNumber();
                            int mappingLastRowNum = headerRowNum;
                            for (int col = 1; col <= 3; col++)
                            {
                                var lastColCell = worksheet.Column(col).LastCellUsed();
                                if (lastColCell != null && lastColCell.Address.RowNumber > mappingLastRowNum)
                                {
                                    mappingLastRowNum = lastColCell.Address.RowNumber;
                                }
                            }
                            int estimatedDataRows = Math.Max(0, mappingLastRowNum - headerRowNum);
                            if (estimatedDataRows > MaxServerMappingRows)
                            {
                                string capMsg = $"매핑 엑셀 1~3열 행 수({estimatedDataRows:N0}행)가 허용 상한({MaxServerMappingRows:N0}행)을 초과하여 로드를 차단했습니다. 기존 정상 캐시를 유지합니다.";
                                report.Errors.Add(capMsg);
                                LogMessage($"[매핑 상한 차단] {capMsg}", Level.Warning);

                                lock (_mappingCacheLock)
                                {
                                    // 기존 정상 캐시가 있으면 유지하고, 같은 파일 버전으로 반복 차단 팝업만 방지
                                    _hasLoadedMappingOnce = true;
                                    _lastMappingFilePath = filePath;
                                    _lastMappingWriteUtc = writeUtc;
                                    _lastMappingFileLength = fileLen;
                                    LastMappingValidationReport = report;
                                    if (showUiPopup && deferUiPopup)
                                    {
                                        _pendingValidationReport = report;
                                        _pendingValidationFileVersion = fileVersion;
                                    }
                                    else if (showUiPopup)
                                    {
                                        _lastShownValidationFileVersion = fileVersion;
                                        _pendingValidationReport = null;
                                        _pendingValidationFileVersion = string.Empty;
                                    }
                                }

                                if (showUiPopup && !deferUiPopup)
                                {
                                    ShowMappingValidationUi(report);
                                }
                                return false;
                            }

                            // 1) 명시적 1열 세로 병합만 수집 (다중 열/2~3열/헤더 포함 병합은 지원 안 함 오류 보고)
                            var mergedServerByRow = new Dictionary<int, string>();
                            int maxMergedRow = 1;
                            foreach (var merged in worksheet.MergedRanges)
                            {
                                int c1 = merged.RangeAddress.FirstAddress.ColumnNumber;
                                int c2 = merged.RangeAddress.LastAddress.ColumnNumber;
                                int r1 = merged.RangeAddress.FirstAddress.RowNumber;
                                int r2 = merged.RangeAddress.LastAddress.RowNumber;

                                // 매핑에 관여하지 않는 4열 이후(메모/비고 열 등) 병합은 검사 제외
                                if (c1 > 3) continue;

                                if (c1 == 1 && c2 == 1 && r1 >= 2 && r2 >= r1)
                                {
                                    // 병합 범위 자체도 상한 초과 방어
                                    if (r2 - headerRowNum > MaxServerMappingRows)
                                    {
                                        string capMsg = $"1열 병합 범위({r1}~{r2}행)가 허용 상한({MaxServerMappingRows:N0}행)을 초과합니다.";
                                        report.Errors.Add(capMsg);
                                        LogMessage($"[매핑 상한 차단] {capMsg}", Level.Warning);
                                        continue;
                                    }

                                    string serverVal = worksheet.Cell(r1, 1).GetValue<string>().Trim();
                                    for (int r = r1; r <= r2; r++)
                                    {
                                        mergedServerByRow[r] = serverVal;
                                    }
                                    if (r2 > maxMergedRow) maxMergedRow = r2;
                                }
                                else
                                {
                                    string addr = merged.RangeAddress.ToStringRelative();
                                    string msg = $"[{r1}~{r2}행] 지원하지 않는 병합({addr}): 1열(TargetServer) 세로 병합만 지원합니다.";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                }
                            }

                            // 2) 헤더 판별 (기본 2열 Keywords, 3열 Process — 2열이 Process여도 자동 인식)
                            int lastRowNum = Math.Max(mappingLastRowNum, maxMergedRow);
                            int kwCol = 2;
                            int procCol = 3;
                            string h2 = worksheet.Cell(headerRowNum, 2).GetValue<string>().Trim();
                            string h3 = worksheet.Cell(headerRowNum, 3).GetValue<string>().Trim();
                            bool hasProcessHeader =
                                h2.Equals("Process", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정명", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("Process", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("공정", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("공정명", StringComparison.OrdinalIgnoreCase);

                            if (h2.Equals("Process", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정명", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("Keywords", StringComparison.OrdinalIgnoreCase))
                            {
                                procCol = 2;
                                kwCol = 3;
                            }

                            var pendingEmptyProcessRows = new List<int>();
                            bool anyRowHasProcess = false;

                            // 3) 행 단위 순회 (실제 엑셀 행 번호 기준)
                            for (int rowNum = headerRowNum + 1; rowNum <= lastRowNum; rowNum++)
                            {
                                bool isMergedServerRow = mergedServerByRow.TryGetValue(rowNum, out string mergedSrv);
                                string rawServer = isMergedServerRow
                                    ? mergedSrv
                                    : worksheet.Cell(rowNum, 1).GetValue<string>().Trim();
                                string keywordsToken = worksheet.Cell(rowNum, kwCol).GetValue<string>().Trim();
                                string processName = worksheet.Cell(rowNum, procCol).GetValue<string>().Trim();

                                bool hasServer = !string.IsNullOrEmpty(rawServer);
                                bool hasKw = !string.IsNullOrEmpty(keywordsToken);
                                bool hasProc = !string.IsNullOrEmpty(processName);

                                // 완전히 빈 구분 행(병합 아님)은 무시
                                if (!hasServer && !hasKw && !hasProc && !isMergedServerRow)
                                    continue;

                                // 오류: 병합 아닌데 서버명(1열)이 비어 있음 (위 행 자동 이어받기 금지)
                                if (!hasServer)
                                {
                                    string msg = isMergedServerRow
                                        ? $"[{rowNum}행] 병합된 1열의 서버명이 비어 있습니다."
                                        : $"[{rowNum}행] 서버명(1열)이 비어 있습니다 (병합되지 않은 빈 칸은 자동 이어받지 않습니다).";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }

                                // #21: 극단적 셀 길이 방어
                                if (rawServer.Length > MaxCellTextLength || processName.Length > MaxCellTextLength)
                                {
                                    string msg = $"[{rowNum}행] 서버명 또는 공정명이 허용 길이({MaxCellTextLength}자)를 초과하여 건너뛰었습니다.";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }

                                // 오류: 서버만 있고 호기·공정 둘 다 비어 있음
                                if (!hasKw && !hasProc)
                                {
                                    string msg = $"[{rowNum}행] '{rawServer}' 행의 호기/키워드와 공정명이 모두 비어 있습니다.";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }

                                if (hasProc) anyRowHasProcess = true;

                                // 경고: 호기·공정 한쪽만 비어 있음
                                if (!hasKw && hasProc)
                                {
                                    report.Warnings.Add($"[{rowNum}행] 호기/키워드가 비어 있습니다 (공정명만 입력됨).");
                                }
                                else if (hasKw && !hasProc)
                                {
                                    pendingEmptyProcessRows.Add(rowNum);
                                }

                                // 키워드 파싱 (#21: 행당 키워드 수/길이 상한 적용)
                                var parsedKeywords = new List<string>();
                                if (hasKw)
                                {
                                    bool kwCapWarned = false;
                                    foreach (string kw in keywordsToken.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                                    {
                                        string trimmed = kw.Trim();
                                        if (string.IsNullOrEmpty(trimmed)) continue;
                                        if (trimmed.Length > MaxCellTextLength)
                                        {
                                            report.Errors.Add($"[{rowNum}행] 키워드가 허용 길이({MaxCellTextLength}자)를 초과하여 제외되었습니다.");
                                            continue;
                                        }
                                        if (parsedKeywords.Count >= MaxKeywordsPerRow)
                                        {
                                            if (!kwCapWarned)
                                            {
                                                report.Errors.Add($"[{rowNum}행] 키워드 수가 행당 상한({MaxKeywordsPerRow}개)을 초과하여 초과분은 제외되었습니다.");
                                                kwCapWarned = true;
                                            }
                                            break;
                                        }
                                        parsedKeywords.Add(trimmed);
                                    }
                                }

                                // 완전 동일 행 중복 감지 (자동 정리: 첫 행만 유지)
                                string exactSig = $"{rawServer.ToLowerInvariant()}|{processName.ToLowerInvariant()}|{string.Join(",", parsedKeywords.Select(k => k.ToLowerInvariant()))}";
                                if (exactRowSignatureFirstRow.TryGetValue(exactSig, out int firstExactRow))
                                {
                                    report.DeduplicatedExactRowCount++;
                                    string msg = $"[{rowNum}행] {firstExactRow}행과 완전히 동일한 중복 행입니다 (자동으로 1건만 반영).";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }
                                exactRowSignatureFirstRow[exactSig] = rowNum;

                                string normServer = NormalizeSpacing(rawServer);
                                var rowEntry = new ServerMappingRow
                                {
                                    RowNumber = rowNum,
                                    TargetServer = rawServer,
                                    NormalizedTargetServer = normServer,
                                    ProcessName = processName,
                                    SearchableProcessName = processName,
                                    NormalizedSearchableProcessName = hasProc ? NormalizeSpacing(processName) : string.Empty
                                };

                                if (!string.IsNullOrEmpty(normServer) && !newServerCache.ContainsKey(normServer))
                                {
                                    newServerCache[normServer] = rawServer;
                                }

                                // 1) 공정명 등록 및 중복/표기 검사
                                if (hasProc)
                                {
                                    string normProc = rowEntry.NormalizedSearchableProcessName;
                                    if (!termFirstRow.TryGetValue(processName, out var existing))
                                    {
                                        termFirstRow[processName] = Tuple.Create(rawServer, rowNum);
                                        newCache[processName] = rawServer;
                                        if (!string.IsNullOrEmpty(normProc) && !newNormCache.ContainsKey(normProc))
                                        {
                                            newNormCache[normProc] = rawServer;
                                        }
                                    }
                                    else if (!string.Equals(existing.Item1, rawServer, StringComparison.OrdinalIgnoreCase))
                                    {
                                        string msg = $"[{rowNum}행] 공정명 '{processName}'이(가) {existing.Item2}행 [{existing.Item1}]과(와) 다른 서버 [{rawServer}]에 중복 등록됨 (먼저 적힌 행 우선).";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                        // #20: 검색 우선순위(먼저 적힌 행 우선)는 유지하되, 표시용 ProcessName은 비우지 않음
                                        rowEntry.SearchableProcessName = string.Empty;
                                        rowEntry.NormalizedSearchableProcessName = string.Empty;
                                    }
                                    else
                                    {
                                        string msg = $"[{rowNum}행] 같은 서버 [{rawServer}] 내 공정명 '{processName}'이(가) {existing.Item2}행과 중복됩니다.";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    }

                                    CheckNormalizedSpacing(processName, rowNum, normalizedTermToRaw, report);
                                }

                                // 2) 키워드 등록 및 중복/표기 검사
                                var seenInRow = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                foreach (string displayKeyword in parsedKeywords)
                                {
                                    if (!seenInRow.Add(displayKeyword))
                                    {
                                        report.Errors.Add($"[{rowNum}행] 같은 행 내 키워드 '{displayKeyword}'이(가) 중복되었습니다.");
                                        continue;
                                    }

                                    // G1: 다른 서버 중복으로 검색에서 제외되더라도 표시·서버명 검색용 원본 키워드는 보존
                                    rowEntry.DisplayKeywords.Add(displayKeyword);

                                    string normKw = NormalizeSpacing(displayKeyword);
                                    if (!termFirstRow.TryGetValue(displayKeyword, out var existing))
                                    {
                                        termFirstRow[displayKeyword] = Tuple.Create(rawServer, rowNum);
                                        newCache[displayKeyword] = rawServer;
                                        if (!string.IsNullOrEmpty(normKw) && !newNormCache.ContainsKey(normKw))
                                        {
                                            newNormCache[normKw] = rawServer;
                                        }
                                        rowEntry.Keywords.Add(displayKeyword);
                                        rowEntry.NormalizedKeywords.Add(normKw);
                                    }
                                    else if (!string.Equals(existing.Item1, rawServer, StringComparison.OrdinalIgnoreCase))
                                    {
                                        string msg = $"[{rowNum}행] 키워드 '{displayKeyword}'이(가) {existing.Item2}행 [{existing.Item1}]과(와) 다른 서버 [{rawServer}]에 중복 등록됨 (먼저 적힌 행 우선).";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    }
                                    else
                                    {
                                        string msg = $"[{rowNum}행] 같은 서버 [{rawServer}] 내 키워드 '{displayKeyword}'이(가) {existing.Item2}행과 중복됩니다.";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                        rowEntry.Keywords.Add(displayKeyword);
                                        rowEntry.NormalizedKeywords.Add(normKw);
                                    }

                                    CheckNormalizedSpacing(displayKeyword, rowNum, normalizedTermToRaw, report);
                                }

                                // G1: 공정명·키워드가 모두 다른 서버와 중복이어도 표시·서버명 검색(#5)·행 수(#19)에서 누락되지 않도록 행 유지
                                if (!string.IsNullOrEmpty(rowEntry.ProcessName) || rowEntry.DisplayKeywords.Count > 0)
                                {
                                    newRows.Add(rowEntry);
                                }
                            }

                            // 구버전 2열 파일(Process 헤더도 없고 공정명도 전 행 비어있음)에서는 공정명 빈칸 경고를 남발하지 않음
                            if ((hasProcessHeader || anyRowHasProcess) && pendingEmptyProcessRows.Count > 0)
                            {
                                foreach (int r in pendingEmptyProcessRows)
                                {
                                    report.Warnings.Add($"[{r}행] 공정명이 비어 있습니다 (호기/키워드만 입력됨).");
                                }
                            }
                        }
                    }
                }

                report.LoadedRowCount = newRows.Count;

                lock (_mappingCacheLock)
                {
                    _serverMappingCache = newCache;
                    _serverMappingNormalizedCache = newNormCache;
                    _serverMappingServerCache = newServerCache;
                    _serverMappingRows.Clear();
                    _serverMappingRows.AddRange(newRows);
                    _hasLoadedMappingOnce = true;
                    _lastMappingFilePath = filePath;
                    _lastMappingWriteUtc = writeUtc;
                    _lastMappingFileLength = fileLen;
                    LastMappingValidationReport = report;

                    if (showUiPopup && (report.HasErrors || report.HasWarnings))
                    {
                        if (deferUiPopup)
                        {
                            if (!string.Equals(_lastShownValidationFileVersion, fileVersion, StringComparison.OrdinalIgnoreCase))
                            {
                                _pendingValidationReport = report;
                                _pendingValidationFileVersion = fileVersion;
                            }
                        }
                        else
                        {
                            _lastShownValidationFileVersion = fileVersion;
                            _pendingValidationReport = null;
                            _pendingValidationFileVersion = string.Empty;
                        }
                    }
                    else if (!report.HasErrors && !report.HasWarnings)
                    {
                        _pendingValidationReport = null;
                        _pendingValidationFileVersion = string.Empty;
                    }
                }

                LogMessage($"[캐시 로드 완료] 매핑 파일 적재 완료 ({newRows.Count}행, 용어 {newCache.Count}건, 오류 {report.Errors.Count}건, 경고 {report.Warnings.Count}건).", Level.Info);
                foreach (var w in report.Warnings)
                {
                    LogMessage($"[매핑 검증 경고] {w}", Level.Info);
                }

                // 파일 변경 시 1회만 검증 리포트 표시 (입력 중이면 deferUiPopup=true로 미뤘다가 입력 종료 시 표시)
                if (showUiPopup && !deferUiPopup)
                {
                    ShowMappingValidationUi(report);
                }

                return true;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "서버 매핑 엑셀 파일 캐싱 중 치명적 오류 발생");
                return false;
            }
        }

        private static void CheckNormalizedSpacing(
            string rawTerm,
            int rowNum,
            Dictionary<string, Tuple<string, int>> normalizedTermToRaw,
            ServerMappingValidationReport report)
        {
            string norm = NormalizeSpacing(rawTerm);
            if (string.IsNullOrEmpty(norm)) return;

            if (normalizedTermToRaw.TryGetValue(norm, out var prev))
            {
                if (!string.Equals(prev.Item1, rawTerm, StringComparison.OrdinalIgnoreCase))
                {
                    report.Warnings.Add($"[{rowNum}행] {prev.Item2}행과 공백/표기 차이 확인 필요: '{prev.Item1}' ↔ '{rawTerm}'");
                }
            }
            else
            {
                normalizedTermToRaw[norm] = Tuple.Create(rawTerm, rowNum);
            }
        }

        /// <summary>
        /// 입력된 호기명·키워드·공정명 또는 서버명(#5)을 기반으로 메모리에서 타겟 서버명을 찾아 반환합니다.
        /// #4: 연속 공백·탭·전각 공백 정규화 비교를 지원합니다.
        /// </summary>
        public static string SearchServerByKeyword(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword)) return string.Empty;

            string cleanKeyword = keyword.Trim();
            string normKeyword = NormalizeSpacing(cleanKeyword);
            lock (_mappingCacheLock)
            {
                if (_serverMappingCache.TryGetValue(cleanKeyword, out string targetServer))
                {
                    return targetServer;
                }
                if (!string.IsNullOrEmpty(normKeyword) &&
                    _serverMappingNormalizedCache.TryGetValue(normKeyword, out string normTargetServer))
                {
                    return normTargetServer;
                }
                if (!string.IsNullOrEmpty(normKeyword) &&
                    _serverMappingServerCache.TryGetValue(normKeyword, out string directServer))
                {
                    return directServer;
                }
            }

            return string.Empty; // 검색 결과 없음
        }

        private static int GetNormalizedMatchRank(string normalizedText, string normalizedQuery)
        {
            if (string.IsNullOrEmpty(normalizedText) || string.IsNullOrEmpty(normalizedQuery)) return -1;
            if (string.Equals(normalizedText, normalizedQuery, StringComparison.Ordinal)) return 0;
            if (normalizedText.StartsWith(normalizedQuery, StringComparison.Ordinal)) return 1;
            if (normalizedText.IndexOf(normalizedQuery, StringComparison.Ordinal) >= 0) return 2;
            return -1;
        }

        private static string GetMatchedFieldSortKey(ServerMappingCandidate c)
        {
            switch (c.MatchedField)
            {
                case ServerMappingMatchField.Process:
                    return !string.IsNullOrEmpty(c.ProcessName) ? c.ProcessName : c.DisplayKeyword;
                case ServerMappingMatchField.Keyword:
                    return !string.IsNullOrEmpty(c.DisplayKeyword) ? c.DisplayKeyword : c.ProcessName;
                case ServerMappingMatchField.Server:
                    return c.TargetServer ?? string.Empty;
                default:
                    return !string.IsNullOrEmpty(c.ProcessName) ? c.ProcessName : c.DisplayKeyword;
            }
        }

        /// <summary>
        /// 실시간 드롭다운 필터링: 입력 문자열(공백 정규화)이 공정명·키워드·서버명(#5)에 포함된 매핑 후보를
        /// 매칭 등급 → 결정 필드 자연 정렬 → 나머지 필드 자연 정렬 → 서버명 → 원본 행 번호 순으로 반환합니다.
        /// maxResults &lt;= 0이면 상한 없이 매칭 후보 전체를 반환합니다(F3 추가 요구 3).
        /// </summary>
        public static List<ServerMappingCandidate> FilterServerMappings(string query, int maxResults = 0)
        {
            var result = new List<ServerMappingCandidate>();
            string nq = NormalizeSpacing(query);
            if (string.IsNullOrEmpty(nq)) return result;

            List<ServerMappingRow> snapshot;
            lock (_mappingCacheLock)
            {
                snapshot = new List<ServerMappingRow>(_serverMappingRows);
            }

            var scored = new List<Tuple<int, int, ServerMappingCandidate>>();
            for (int i = 0; i < snapshot.Count; i++)
            {
                var row = snapshot[i];
                int procRank = GetNormalizedMatchRank(row.NormalizedSearchableProcessName, nq);

                int bestKwRank = int.MaxValue;
                string bestKw = null;
                for (int k = 0; k < row.Keywords.Count; k++)
                {
                    int r = GetNormalizedMatchRank(row.NormalizedKeywords[k], nq);
                    if (r >= 0 && r < bestKwRank)
                    {
                        bestKwRank = r;
                        bestKw = row.Keywords[k];
                    }
                }

                int srvRank = GetNormalizedMatchRank(row.NormalizedTargetServer, nq);

                bool procMatched = procRank >= 0;
                bool kwMatched = bestKw != null;
                bool srvMatched = srvRank >= 0;
                if (!procMatched && !kwMatched && !srvMatched) continue;

                string primaryKw = row.Keywords.Count > 0
                    ? row.Keywords[0]
                    : (row.DisplayKeywords.Count > 0 ? row.DisplayKeywords[0] : string.Empty);
                int finalRank;
                string selectedText;
                string displayKw;
                ServerMappingMatchField matchedField;

                int effProcRank = procMatched ? procRank : int.MaxValue;
                int effKwRank = kwMatched ? bestKwRank : int.MaxValue;
                int effSrvRank = srvMatched ? srvRank : int.MaxValue;

                if (effProcRank <= effKwRank && effProcRank <= effSrvRank)
                {
                    finalRank = effProcRank;
                    selectedText = row.SearchableProcessName;
                    displayKw = primaryKw;
                    matchedField = ServerMappingMatchField.Process;
                }
                else if (effKwRank <= effSrvRank)
                {
                    finalRank = effKwRank;
                    selectedText = bestKw;
                    displayKw = bestKw;
                    matchedField = ServerMappingMatchField.Keyword;
                }
                else
                {
                    finalRank = effSrvRank;
                    selectedText = !string.IsNullOrEmpty(row.ProcessName)
                        ? row.ProcessName
                        : (!string.IsNullOrEmpty(primaryKw) ? primaryKw : row.TargetServer);
                    displayKw = primaryKw;
                    matchedField = ServerMappingMatchField.Server;
                }

                scored.Add(Tuple.Create(finalRank, row.RowNumber, new ServerMappingCandidate
                {
                    TargetServer = row.TargetServer,
                    ProcessName = row.ProcessName ?? string.Empty,
                    PrimaryKeyword = primaryKw,
                    DisplayKeyword = displayKw ?? string.Empty,
                    SelectedText = selectedText,
                    MatchedField = matchedField
                }));
            }

            scored.Sort((a, b) =>
            {
                int cmp = a.Item1.CompareTo(b.Item1);
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(GetMatchedFieldSortKey(a.Item3), GetMatchedFieldSortKey(b.Item3));
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(a.Item3.ProcessName, b.Item3.ProcessName);
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(a.Item3.DisplayKeyword, b.Item3.DisplayKeyword);
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(a.Item3.TargetServer, b.Item3.TargetServer);
                if (cmp != 0) return cmp;

                return a.Item2.CompareTo(b.Item2);
            });

            int take = (maxResults > 0) ? Math.Min(maxResults, scored.Count) : scored.Count;
            for (int i = 0; i < take; i++)
            {
                result.Add(scored[i].Item3);
            }
            return result;
        }

        ////////////////////////////////////////////////////////// Server Keyword Mapping END /////////////////////////////////////////////////////////////////////////////


    } // Util.cs END
}