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
v2.6.10 / 26.12.21 / Test Version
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
v2.6.10 / 26.12.21 개선 - UDP 기능 완전 제거(기존 수동 허용한 UDP 방화벽 규칙 삭제 가능) / 서버매핑 공정명 검색·2줄 드롭다운(4건) / 대시보드 자동 동기화·백업 복구·문구 정정 / 메인폼 테마 테두리·빈 리스트 라벨 통일·EnportalURL 선택 항목화
        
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

        public sealed class ServerMappingCandidate
        {
            public string TargetServer { get; set; }
            public string ProcessName { get; set; }
            public string PrimaryKeyword { get; set; }
            public string DisplayKeyword { get; set; }
            public string SelectedText { get; set; }
        }

        private sealed class ServerMappingRow
        {
            public string TargetServer { get; set; }
            public string ProcessName { get; set; }
            public List<string> Keywords { get; set; } = new List<string>();
        }

        private static readonly object _mappingCacheLock = new object();
        private static Dictionary<string, string> _serverMappingCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ServerMappingRow> _serverMappingRows =
            new List<ServerMappingRow>();
        private static DateTime _lastMappingWriteUtc = DateTime.MinValue;
        private static long _lastMappingFileLength = -1;

        public static int ServerMappingCount
        {
            get
            {
                lock (_mappingCacheLock)
                {
                    return _serverMappingCache.Count;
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
        /// 매핑 엑셀 파일의 수정 시각/크기 변경을 감지하여, 변경된 경우에만 행 단위(TargetServer/Keywords/Process)로 메모리에 재적재합니다.
        /// 파일이 엑셀에 의해 열려 있어도 FileShare.ReadWrite 권한으로 안전하게 읽어옵니다.
        /// </summary>
        /// <returns>실제로 엑셀을 다시 읽었으면 true, 변경 없음으로 캐시를 재사용했으면 false</returns>
        public static bool LoadServerMappingCache(bool forceReload = false)
        {
            string filePath = EnsureMappingFileExists();

            if (!File.Exists(filePath))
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

            lock (_mappingCacheLock)
            {
                if (!forceReload &&
                    _serverMappingCache.Count > 0 &&
                    writeUtc == _lastMappingWriteUtc &&
                    fileLen == _lastMappingFileLength)
                {
                    return false; // 변경 없음 → 0ms 메모리 캐시 즉시 재사용
                }
            }

            // 중복 발생 내역을 메모리에 임시 수집할 리스트 생성
            List<string> conflictLogs = new List<string>();
            var newCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var newRows = new List<ServerMappingRow>();

            try
            {
                // 💡 [핵심 방어] 사용자가 엑셀을 열어두었어도 ReadWrite 공유 모드로 스트림을 열어 락 붕괴 방지
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    using (var workbook = new XLWorkbook(stream))
                    {
                        var worksheet = workbook.Worksheet(1); // 첫 번째 시트 접근
                        var usedRange = worksheet.RangeUsed();
                        if (usedRange != null)
                        {
                            // 헤더 이름으로 Keywords/Process 열 위치 자동 판별 (기본: 2열 Keywords, 3열 Process)
                            var headerRow = usedRange.FirstRowUsed();
                            int kwCol = 2;
                            int procCol = 3;
                            if (headerRow != null)
                            {
                                string h2 = headerRow.Cell(2).GetValue<string>().Trim();
                                string h3 = headerRow.Cell(3).GetValue<string>().Trim();
                                if (h2.Equals("Process", StringComparison.OrdinalIgnoreCase) ||
                                    h2.Equals("공정", StringComparison.OrdinalIgnoreCase) ||
                                    h2.Equals("공정명", StringComparison.OrdinalIgnoreCase))
                                {
                                    procCol = 2;
                                    kwCol = 3;
                                }
                                else if (h3.Equals("Keywords", StringComparison.OrdinalIgnoreCase))
                                {
                                    procCol = 2;
                                    kwCol = 3;
                                }
                            }

                            var rows = usedRange.RowsUsed().Skip(1); // 헤더행(1행) 제외

                            foreach (var row in rows)
                            {
                                string targetServer = row.Cell(1).GetValue<string>().Trim();
                                string keywordsToken = row.Cell(kwCol).GetValue<string>().Trim();
                                string processName = row.Cell(procCol).GetValue<string>().Trim();

                                if (string.IsNullOrEmpty(targetServer) ||
                                    (string.IsNullOrEmpty(keywordsToken) && string.IsNullOrEmpty(processName)))
                                    continue;

                                var rowEntry = new ServerMappingRow
                                {
                                    TargetServer = targetServer,
                                    ProcessName = processName
                                };

                                // 1) 공정명 등록 (정확 일치 캐시 + 중복 경고)
                                if (!string.IsNullOrEmpty(processName))
                                {
                                    if (!newCache.ContainsKey(processName))
                                    {
                                        newCache.Add(processName, targetServer);
                                    }
                                    else
                                    {
                                        string existingServer = newCache[processName];
                                        if (!string.Equals(existingServer, targetServer, StringComparison.OrdinalIgnoreCase))
                                        {
                                            string conflictInfo = $"[공정명] '{processName}' ➔ [{existingServer}] vs [{targetServer}]";
                                            LogMessage($"[캐시 경고] 중복 공정명 충돌: {conflictInfo} (우선 적용: {existingServer})", Level.Warning);
                                            conflictLogs.Add(conflictInfo);
                                            rowEntry.ProcessName = string.Empty; // 먼저 적힌 행 우선
                                        }
                                    }
                                }

                                // 2) 콤마(,)를 기준으로 키워드 분리 및 공백 정제
                                if (!string.IsNullOrEmpty(keywordsToken))
                                {
                                    string[] keywords = keywordsToken.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                                    foreach (string kw in keywords)
                                    {
                                        string displayKeyword = kw.Trim();
                                        if (string.IsNullOrEmpty(displayKeyword)) continue;

                                        if (!newCache.ContainsKey(displayKeyword))
                                        {
                                            newCache.Add(displayKeyword, targetServer);
                                            rowEntry.Keywords.Add(displayKeyword);
                                        }
                                        else
                                        {
                                            string existingServer = newCache[displayKeyword];
                                            if (!string.Equals(existingServer, targetServer, StringComparison.OrdinalIgnoreCase))
                                            {
                                                string conflictInfo = $"'{displayKeyword}' ➔ [{existingServer}] vs [{targetServer}]";
                                                LogMessage($"[캐시 경고] 중복 키워드 충돌: {conflictInfo} (우선 적용: {existingServer})", Level.Warning);
                                                conflictLogs.Add(conflictInfo);
                                            }
                                            else if (!rowEntry.Keywords.Contains(displayKeyword, StringComparer.OrdinalIgnoreCase))
                                            {
                                                rowEntry.Keywords.Add(displayKeyword);
                                            }
                                        }
                                    }
                                }

                                if (!string.IsNullOrEmpty(rowEntry.ProcessName) || rowEntry.Keywords.Count > 0)
                                {
                                    newRows.Add(rowEntry);
                                }
                            }
                        }
                    }
                }

                lock (_mappingCacheLock)
                {
                    _serverMappingCache = newCache;
                    _serverMappingRows.Clear();
                    _serverMappingRows.AddRange(newRows);
                    _lastMappingWriteUtc = writeUtc;
                    _lastMappingFileLength = fileLen;
                }

                // 루프가 종료된 후, 수집된 충돌 내역이 있다면 사용자에게 1회 경고 팝업
                if (conflictLogs.Count > 0)
                {
                    var displayConflicts = conflictLogs.Take(10).ToList();
                    string alertMessage = $"엑셀 매핑 데이터에서 {conflictLogs.Count}건의 중복 서버가 발견되었습니다.\n" +
                                          "시스템 보호를 위해 상단에 먼저 기록된 서버가 유지됩니다.\n\n" +
                                          "[중복 충돌 상세 내역]\n" +
                                          string.Join("\n", displayConflicts);

                    if (conflictLogs.Count > 10)
                    {
                        alertMessage += $"\n...외 {conflictLogs.Count - 10}건 (상세 내역은 로그 참조)";
                    }

                    alertMessage += "\n\n사용자가 직접 엑셀 파일을 열어 중복을 정리해 주십시오.";

                    MessageBox.Show(alertMessage, "매핑 캐시 중복 경고", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    LogMessage($"[캐시 로드 완료] 매핑 파일 변경 감지 및 적재 완료 ({newCache.Count}건, {newRows.Count}행).", Level.Info);
                }

                return true;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "서버 매핑 엑셀 파일 캐싱 중 치명적 오류 발생");
                return false;
            }
        }

        /// <summary>
        /// 입력된 호기명·키워드 또는 공정명을 기반으로 메모리에서 타겟 서버명을 찾아 반환합니다.
        /// </summary>
        public static string SearchServerByKeyword(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword)) return string.Empty;

            string cleanKeyword = keyword.Trim();
            lock (_mappingCacheLock)
            {
                if (_serverMappingCache.TryGetValue(cleanKeyword, out string targetServer))
                {
                    return targetServer;
                }
            }

            return string.Empty; // 검색 결과 없음
        }

        private static int GetMatchRank(string text, string query)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            if (string.Equals(text, query, StringComparison.OrdinalIgnoreCase)) return 0;
            if (text.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 1;
            if (text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            return -1;
        }

        /// <summary>
        /// 실시간 드롭다운 필터링: 입력 문자열이 공정명(Process) 또는 키워드(Keywords)에 포함된 매핑 후보를
        /// 행 단위로 중복 제거하여 우선순위 순으로 반환합니다.
        /// </summary>
        public static List<ServerMappingCandidate> FilterServerMappings(string query, int maxResults = 8)
        {
            var result = new List<ServerMappingCandidate>();
            if (string.IsNullOrWhiteSpace(query)) return result;

            string q = query.Trim();
            List<ServerMappingRow> snapshot;
            lock (_mappingCacheLock)
            {
                snapshot = new List<ServerMappingRow>(_serverMappingRows);
            }

            var scored = new List<Tuple<int, ServerMappingCandidate>>();
            for (int i = 0; i < snapshot.Count; i++)
            {
                var row = snapshot[i];
                int procRank = GetMatchRank(row.ProcessName, q);

                int bestKwRank = int.MaxValue;
                string bestKw = null;
                for (int k = 0; k < row.Keywords.Count; k++)
                {
                    int r = GetMatchRank(row.Keywords[k], q);
                    if (r >= 0 && r < bestKwRank)
                    {
                        bestKwRank = r;
                        bestKw = row.Keywords[k];
                    }
                }

                bool procMatched = procRank >= 0;
                bool kwMatched = bestKw != null;
                if (!procMatched && !kwMatched) continue;

                string primaryKw = row.Keywords.Count > 0 ? row.Keywords[0] : string.Empty;
                int finalRank;
                string selectedText;
                string displayKw;

                if (procMatched && (!kwMatched || procRank <= bestKwRank))
                {
                    finalRank = procRank;
                    selectedText = row.ProcessName;
                    displayKw = primaryKw;
                }
                else
                {
                    finalRank = bestKwRank;
                    selectedText = bestKw;
                    displayKw = bestKw;
                }

                scored.Add(Tuple.Create(finalRank, new ServerMappingCandidate
                {
                    TargetServer = row.TargetServer,
                    ProcessName = row.ProcessName ?? string.Empty,
                    PrimaryKeyword = primaryKw,
                    DisplayKeyword = displayKw ?? string.Empty,
                    SelectedText = selectedText
                }));
            }

            scored.Sort((a, b) =>
            {
                int cmp = a.Item1.CompareTo(b.Item1);
                if (cmp != 0) return cmp;
                string aSort = !string.IsNullOrEmpty(a.Item2.ProcessName) ? a.Item2.ProcessName : a.Item2.DisplayKeyword;
                string bSort = !string.IsNullOrEmpty(b.Item2.ProcessName) ? b.Item2.ProcessName : b.Item2.DisplayKeyword;
                return string.Compare(aSort, bSort, StringComparison.OrdinalIgnoreCase);
            });

            int take = Math.Min(maxResults, scored.Count);
            for (int i = 0; i < take; i++)
            {
                result.Add(scored[i].Item2);
            }
            return result;
        }

        ////////////////////////////////////////////////////////// Server Keyword Mapping END /////////////////////////////////////////////////////////////////////////////


    } // Util.cs END
}