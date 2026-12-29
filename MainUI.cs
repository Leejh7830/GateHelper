using ClosedXML.Excel;
using GateHelper.Dashboard;
using GateHelper.LogValidator;
using GateHelper.Mgmt;
using GateHelper.Mgmt.ExcelAnalyzer;
using MaterialSkin;
using MaterialSkin.Controls;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;


namespace GateHelper
{
    public partial class MainUI : MaterialForm
    {
        private readonly MaterialSkinManager materialSkinManager;
        public static IWebDriver _driver = null;

        // Instance 등록
        private Config _config;
        private ConfigManager configManager = new ConfigManager();
        private ChromeDriverManager chromeDriverManager = new ChromeDriverManager();

        private string serverName;
        private string serverIP;

        private string GateID;
        private string GatePW;

        private string mainHandle; // GateOne Main
        private Util_BackgroundMonitor _bgMonitor;
        private string managementHandle => _bgMonitor?.ManagementHandle;  // Manufacturing Management 핸들
        private ThemeManager _themeManager;
        private bool changeArrow = true;

        /// Option 전용
        private int _popupCount = 0; // 팝업 처리 횟수 카운터
        private readonly System.Windows.Forms.Timer timer1;

        private AppSettings _appSettings;

        // 연결상태 감지용
        private string _lastDriverStatus = "";
        private string _lastInternetStatus = "";
        private bool _isStatusTickRunning = false; // 타이머 겹침 방지, 진행중인지
        private DateTime _lastTickAtUtc = DateTime.MinValue; // 타이머 겹침 방지, 시간체크용

        // Control 관리용
        public static readonly Size FormOriginalSize = new Size(405, 700);
        public static readonly Size FormExtendedSize = new Size(590, 700);
        public static readonly Size TestFormExtendedSize = new Size(1100, 700);
        private Size groupConnect1OriginalSize;
        private Size tabSelector1OriginalSize;
        private Size tabControl1OriginalSize;

        // 컨텍스트메뉴 (우클릭) 및 테마 선택 팝업, ListView 행 폰트 캐시 (GC/GDI 누수 방지)
        private ContextMenuStrip contextMenuStrip;
        private ContextMenuStrip _themeMenu;
        private DotMorphIconAnimator _arrowIconAnimator;
        private DotMorphIconAnimator _lockIconAnimator;
        private DotMorphIconAnimator _themeIconAnimator;
        private DotMorphIconAnimator _questionIconAnimator;
        private ButtonDotSpinner _buttonDotSpinner;
        private StatusBadgePulser _statusBadgePulser;
        private DotKeyRenderer _dotKeyRenderer;
        private ProportionalTabSelector _proportionalTabSelector;
        private Font _olvBoldFont;
        private Font _olvRegularFont;
        private static readonly Font _olvEmptyHintFont = new Font("맑은 고딕", 10f, FontStyle.Regular);
        private Panel[] _mainBorderStrips;
        private string _lastHotkeyFailureSignature = string.Empty;

        // [WorkLog] 관리용
        private WorkLogForm _workLogForm;

        // [AI Trend] 관리용
        private GateHelper.AiTrend.AiTrendForm _aiTrendForm = null;

        // [Dashboard] 관리용
        private DashboardForm _dashboardForm = null;

        // [ServerMapping] 엔터연타방지 및 도트 게이지/드롭다운
        private bool _isQuickSearching = false;
        private QuickConnectDotGauge _quickConnectGauge;
        private QuickConnectTwoLineOverlay _quickConnectTwoLineOverlay;
        private QuickConnectTwoLineOverlay[] _favTwoLineOverlays;
        private QuickConnectTwoLineOverlay[] _presetTwoLineOverlays;
        private QuickSearchDropdown _quickSearchDropdown;
        private bool _suppressQuickSearchTextChanged = false;
        private string _lastMatchedQuickKeyword = string.Empty;

        // [서버 접속 중복 방지 인터락]
        private bool _isServerConnecting = false;
        private string _connectingServerName = string.Empty;

        // [MGMT] 수집 루프 긴급 정지를 위한 전역 취소 토큰
        private System.Threading.CancellationTokenSource _cancelTokenSource;

        // [MGMT] 수집 일시 정지를 위한 전역 신호등 (초기값 true: 통과)
        private System.Threading.ManualResetEventSlim _pauseEvent = new System.Threading.ManualResetEventSlim(true);

        // [Drag & Drop]
        private ShortcutManager _shortcutManager = new ShortcutManager();




        private PresetManager.Preset _currentPreset = PresetManager.Preset.None;
        private Button _btnManageAccounts;

        public MainUI()
        {
            // 릴리즈노트 파일만 생성(열지 않음)
            Util.EnsureReleaseNotesInMeta();

            // 이하 기존 코드
            InitializeLogFile();
            LogMessage("========== Initialize ==========", Level.Info);
            DashboardManager.Initialize();
            InitializeComponent();
            btnAiTrend.Visible = false;
            btnAiTrend.Enabled = false; // [숨김] AI Trend 버튼 숨김 (해당 자리에 LogValidator 배치)
            BtnLogValidator.Visible = true;
            BtnLogValidator.Enabled = true;

            // [통합 계정 관리] 프리셋 A/B(X=14, 122)와 세로 구분선(X=234)을 두고 우측(X=246)에 독립 스타일로 배치
            BtnPreset1.Location = new Point(14, 23);
            BtnPreset2.Location = new Point(122, 23);

            _btnManageAccounts = new Button
            {
                Name = "BtnManageAccounts",
                Text = "⚙ 계정 관리",
                Location = new Point(246, 23),
                Size = new Size(97, 40),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("맑은 고딕", 8.8F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabIndex = 16
            };
            _btnManageAccounts.FlatAppearance.BorderSize = 1;
            _btnManageAccounts.Click += BtnManageAccounts_Click;
            GroupPreset1.Controls.Add(_btnManageAccounts);
            Util_Control.ConfigurePresetGroupDivider(GroupPreset1, 234);
            ApplyManageAccountsButtonTheme(true);

            _config = configManager.LoadedConfig;
            ApplyFavoriteButtonTexts();

            this.FormClosing += MainUI_FormClosing; // 폼 닫기 이벤트 연결

            // Material Skin 적용
            materialSkinManager = MaterialSkinManager.Instance;
            materialSkinManager.AddFormToManage(this);
            materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;

            // ContextMenuStrip 초기화 및 테마 동기화
            contextMenuStrip = OlvServerList.ContextMenuStrip ?? new ContextMenuStrip();
            OlvServerList.ContextMenuStrip = contextMenuStrip;

            // 필요 시 항목이 없을 때만 추가(디자이너에서 이미 있으면 추가하지 않음)
            if (contextMenuStrip.Items.Count == 0)
            {
                contextMenuStrip.Items.Add(new ToolStripMenuItem("Delete", null, MenuItem1_Delete_Click));
                contextMenuStrip.Items.Add(new ToolStripMenuItem("Favorite", null, MenuItem2_Favorite_Click));
            }

            // 서버별 전용 ID/PW 설정 우클릭 메뉴 추가
            if (!contextMenuStrip.Items.ContainsKey("MenuItem3_Credential"))
            {
                contextMenuStrip.Items.Add(new ToolStripSeparator());
                var credMenuItem = new ToolStripMenuItem("전용 ID/PW 설정", null, MenuItem3_Credential_Click)
                {
                    Name = "MenuItem3_Credential"
                };
                contextMenuStrip.Items.Add(credMenuItem);
            }

            // 실제 표시되는 메뉴 인스턴스에 테마 적용
            _themeManager = new ThemeManager(materialSkinManager, OlvServerList.ContextMenuStrip);
            _themeManager.ApplyContextMenuStripTheme(OlvServerList.ContextMenuStrip);
            materialSkinManager.ThemeChanged += (sender) => 
            {
                _themeManager.ApplyContextMenuStripTheme(OlvServerList.ContextMenuStrip);
                ApplyManageAccountsButtonTheme(_themeManager.IsDarkMode);
                ApplyBottomIconsTheme(updateThemeIcon: false);
                // MaterialSkin이 테마 변경 시 모든 컨트롤의 색상을 덮어씌우므로, 타이틀 바용 라벨들은 원상복구합니다.
                lblVersion.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
                lblVersion.ForeColor = Color.White;
                LblResetUI.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
                LblResetUI.ForeColor = Color.White;
            };
            materialSkinManager.ColorSchemeChanged += (sender) =>
            {
                ApplyBottomIconsTheme(updateThemeIcon: false);
                lblVersion.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
                lblVersion.ForeColor = Color.White;
                LblResetUI.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
                LblResetUI.ForeColor = Color.White;
            };

            InitializeThemeSelectorMenu();
            _arrowIconAnimator = new DotMorphIconAnimator(PicBox_Arrow, 240f);
            _lockIconAnimator = new DotMorphIconAnimator(PicBox_Lock, 340f);
            _themeIconAnimator = new DotMorphIconAnimator(PicBox_Setting, 340f);
            _questionIconAnimator = new DotMorphIconAnimator(PicBox_Question, 240f);
            _buttonDotSpinner = new ButtonDotSpinner();
            _statusBadgePulser = new StatusBadgePulser();

            // 💡 앱 세팅 초기화 시, 옵션 저장 파일이 있다면 불러옵니다. (자물쇠 버튼 초기 상태·타이머 기동 여부 결정)
            _appSettings = Util_Option.LoadUserOptions();
            ConnectionProfiler.Enabled = _appSettings.EnablePerfProfiling;
            RdpBannerOverlayManager.ApplyStyle(_appSettings.RdpBannerColor, _appSettings.RdpBannerSize, _appSettings.RdpBannerOpacity);
            RdpBannerOverlayManager.SetEnabled(_appSettings.ShowRdpServerBanner);

            // 저장된 사용자 테마 복원 (프로그램 재시작 시 유지)
            AppThemeMode savedTheme = ThemeManager.LoadThemePreference();
            _themeManager.SetThemeMode(savedTheme, this, PicBox_Setting, OlvServerList, persist: false);
            ApplyManageAccountsButtonTheme(_themeManager.IsDarkMode);
            ApplyBottomIconsTheme(animateThemeIcon: false);
            lblVersion.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
            lblVersion.ForeColor = Color.White;
            LblResetUI.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
            LblResetUI.ForeColor = Color.White;

            this.MaximizeBox = false;
            this.Size = FormOriginalSize;

            timer1 = new System.Windows.Forms.Timer();
            timer1.Interval = 5000; // 5초마다 상태 확인

            _bgMonitor = new Util_BackgroundMonitor(
                _config?.ManagementUrl ?? "",
                () => _driver,
                () => mainHandle,
                (msg, lvl) => LogMessage(msg, lvl)
            );

            timer1.Tick += TimerStatusChecker_Tick;
            ApplyLockMonitorState(animateIcon: false, saveOption: false);
            timer1.Start();

            LogMessage("프로그램 초기화 완료", Level.Info);
        }

        // ✦ TimerTick : Driver/Network/Popup Status Check
        private async void TimerStatusChecker_Tick(object sender, EventArgs e)
        {
            timer1.Stop();

            // 서버 접속 중이거나, 자동 로그인 인증(OTP 등) 진행 중이면 이번 틱은 완전 스킵
            if (Util_Connect.IsConnecting || Util_Connect.IsAuthInProgress)
            {
                timer1.Start();
                return;
            }

            if (_isStatusTickRunning)
            {
                if ((DateTime.UtcNow - _lastTickAtUtc).TotalSeconds > 15)
                {
                    LogMessage("TimerStatusChecker_Tick safety timeout triggered. Resetting flag.", Level.Warning);
                    _isStatusTickRunning = false;
                }
                else
                {
                    timer1.Start();
                    return;
                }
            }

            _isStatusTickRunning = true;
            _lastTickAtUtc = DateTime.UtcNow;

            try
            {
                // UI Health Check (포커스·창 핸들 전환 없음 — 자물쇠 OFF 중에도 Driver/Network 배지는 계속 갱신)
                bool driverOn = await UpdateConnectionStatusAsync();
                bool popupFeatureOn = _appSettings != null && _appSettings.AutoScreenUnlock;
                Util_Option.UpdatePopupStatus(lblPopupStatus, popupFeatureOn, Util_Option.GetLockHandledCount(), driverOn);

                // B 절충안: 자물쇠 ON일 때만 핸들 전환이 발생할 수 있는 탭 감지 및 락스크린 자동 해제 실행
                if (driverOn && popupFeatureOn)
                {
                    // Util_BackgroundMonitor를 통해 탭 상태 동기화 및 화면 잠금 감지 수행
                    await _bgMonitor.ExecuteTickAsync(async () =>
                    {
                        if (_appSettings != null && _appSettings.AutoScreenUnlock)
                        {
                            await HandleScreenLockAutomation(true);
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                // ExecuteTickAsync에서 세션 종료 익셉션이 올라온 경우 드라이버 초기화
                if (ex is InvalidOperationException && ex.Message == "SessionDisconnected")
                {
                    try { _driver?.Quit(); } catch { }
                    _driver = null;
                    _bgMonitor?.Reset();
                }
                else
                {
                    LogException(ex, Level.Error, "TimerStatusChecker_Tick 메인 로직 오류");
                }
            }
            finally
            {
                _isStatusTickRunning = false;
                if (!this.IsDisposed)
                {
                    timer1.Start();
                }
            }
        }

        private async Task<bool> UpdateConnectionStatusAsync()
        {
            // 공통 색상 설정
            Color onColor = ColorTranslator.FromHtml("#4CAF50"); // Green 500
            Color offColor = ColorTranslator.FromHtml("#F44336"); // Red 500

            // 🔍 1. Driver 상태 체크
            bool driverOn = (_driver != null && chromeDriverManager.IsDriverAlive(_driver));
            string newDriverStatus = driverOn ? "ON" : "OFF";

            lblDriverStatus.Text = $"Driver {newDriverStatus}";
            lblDriverStatus.BackColor = driverOn ? onColor : offColor;
            lblDriverStatus.ForeColor = Color.White;

            if (_lastDriverStatus != newDriverStatus)
            {
                if (driverOn && _lastDriverStatus == "OFF") _statusBadgePulser?.Trigger(lblDriverStatus);
                LogMessage($"[Status Change] Driver {newDriverStatus}", Level.Info);
                _lastDriverStatus = newDriverStatus;
            }

            // 🔍 2. Network 상태 체크
            bool netOn = await chromeDriverManager.IsInternetAvailableAsync();
            string newNetStatus = netOn ? "ON" : "OFF";

            lblInternetStatus.Text = $"Network {newNetStatus}";
            lblInternetStatus.BackColor = netOn ? onColor : offColor;
            lblInternetStatus.ForeColor = Color.White;

            if (_lastInternetStatus != newNetStatus)
            {
                if (netOn && _lastInternetStatus == "OFF") _statusBadgePulser?.Trigger(lblInternetStatus);
                LogMessage($"[Status Change] Network {newNetStatus}", Level.Info);
                _lastInternetStatus = newNetStatus;
            }

            return driverOn;
        }

        private async Task HandleScreenLockAutomation(bool popupFeatureOn)
        {
            string currentHandle = "";
            try
            {
                // 1. 현재 핸들 저장 시도 (실패 시 복구 불가하므로 무시)
                try { currentHandle = _driver.CurrentWindowHandle; } catch { }

                // 2. 메인 핸들로 전환 (이게 실패하면 검사 자체가 불가능)
                if (currentHandle != mainHandle)
                {
                    _driver.SwitchTo().Window(mainHandle);
                }

                bool popupHandled = await Util_Option.HandleWindows(
                    _driver,
                    mainHandle,
                    _config,
                    lblPopupStatus,
                    popupFeatureOn
                );

                if (popupHandled)
                {
                    _popupCount = Util_Option.GetLockHandledCount();
                    LogMessage($"[자동화] 잠금 화면 해제 완료 (누적: {_popupCount})", Level.Info);
                    DashboardManager.RecordScreenUnlock();
                }

                // [핵심 수정] 성공/실패 여부와 상관없이, 원래 메인이 아닌 다른 탭을 보고 있었다면 복구
                if (!string.IsNullOrEmpty(currentHandle) && currentHandle != mainHandle)
                {
                    if (_driver.WindowHandles.Contains(currentHandle))
                    {
                        _driver.SwitchTo().Window(currentHandle);
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"HandleWindows 실행 중 예외: {ex.Message}", Level.Error);

                // 예외 발생 시에도 시선이 꼬였다면 메인으로라도 돌려놓는 보험
                try { _driver.SwitchTo().Window(mainHandle); } catch { }
            }
        }


        protected async void BtnStart1_Click(object sender, EventArgs e)
        {
            LogMessage("BtnStart1 Click", Level.Info);

            // 1. 진입 시 버튼 비활성화 + 중앙 도트 웨이브 스피너 시작 (중복 클릭 원천 차단)
            _buttonDotSpinner?.Start(BtnStart1);

            try
            {
                // 2. 이미 브라우저가 실행 중인지 체크
                if (_driver != null)
                {
                    try
                    {
                        var title = _driver.Title; // 생존 확인
                        ToastNotification.Show("이미 브라우저가 실행 중입니다.", "알림", ToastIcon.Info);
                        Util_Control.MoveFormToTop(this);
                        return;
                    }
                    catch
                    {
                        // 드라이버가 죽었다면 새로 시작
                        _driver = null;
                    }
                }

                // 3. 기존 실행 로직 진행
                BtnReConfig1_Click(sender, e);

                if (PresetManager.TryApplyPreset(PresetManager.Preset.A, BtnPreset1, BtnPreset2, out var id, out var pw, silent: true))
                {
                    GateID = id;
                    GatePW = pw;
                    _currentPreset = PresetManager.Preset.A;
                }

                // --- 새 로직: Start 클릭 시 (옵션에 따라) 평문 비밀번호 자동 암호화 시도 ---
                try
                {
                    LogManager.LogMessage($"Start clicked - attempting credential migration (EncryptCredentialsOnStart={_appSettings.EncryptCredentialsOnStart})", Level.Info);
                    configManager.MigratePlainPasswords(_appSettings.EncryptCredentialsOnStart);
                    LogManager.LogMessage("Credential migration attempt completed.", Level.Info);
                }
                catch (Exception ex)
                {
                    LogMessage("Credential migration error: " + ex.Message, Level.Warning);
                }
                // --------------------------------------------------------------

                // 드라이버 비동기 초기화
                _driver = await Task.Run(() => ChromeDriverManager.InitializeDriverWithSeleniumManager(_config));

                _driver.Navigate().GoToUrl(_config.GateOneURL);
                mainHandle = _driver.CurrentWindowHandle;
                LogMessage("Start MainHandle: " + mainHandle, Level.Info);

                if (_appSettings.AutoLogin)
                {
                    // MDOHelper 프로토콜 팝업 자동 처리는 AutoLogin 활성 시에만 수행
                    await Task.Run(() => Util.HandleMDOHelperDialog(_driver));
                    BtnStart2_Click(sender, e);
                    await PerformGateOneAutoLoginAsync();
                }
            }
            catch (Exception ex)
            {
                bool isWindowClosed = ex is NoSuchWindowException
                    || (ex.Message != null && (ex.Message.IndexOf("target window already closed", StringComparison.OrdinalIgnoreCase) >= 0
                                            || ex.Message.IndexOf("web view not found", StringComparison.OrdinalIgnoreCase) >= 0));

                if (isWindowClosed)
                {
                    LogMessage("브라우저 창이 닫혀 시작 작업이 중단되었습니다.", Level.Warning);
                    ToastNotification.Show("브라우저 창이 닫혀 시작 작업이 중단되었습니다.", "알림", ToastIcon.Warning);
                }
                else
                {
                    LogException(ex, Level.Error);
                    string guideMessage = BuildBrowserStartErrorGuide(ex);
                    MessageBox.Show(this, guideMessage, "브라우저 시작 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                // 4. 어떤 이유로든 메서드가 끝날 때 스피너 중지 및 버튼 원복
                // 조기 리턴(return)이나 에러(catch) 상황 모두 여기서 처리
                if (_buttonDotSpinner != null) _buttonDotSpinner.Stop(BtnStart1);
                else BtnStart1.Enabled = true;
            }
        }

        /// <summary>
        /// 브라우저 시작 실패 시 파일 존재 여부 및 예외 원인을 팩트 기반으로 판별해 사용자용 조치 안내 문구를 생성합니다.
        /// </summary>
        private static string BuildBrowserStartErrorGuide(Exception ex)
        {
            string raw = ex?.Message ?? string.Empty;
            string detail = raw.Length > 260 ? raw.Substring(0, 260) + "..." : raw;

            // 1. selenium-manager 실행 실패 (실제 파일 누락 여부 직접 검사)
            if (raw.IndexOf("selenium-manager", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("Error starting process", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string smPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selenium-manager", "windows", "selenium-manager.exe");
                if (!File.Exists(smPath))
                {
                    return "필수 파일(selenium-manager\\windows\\selenium-manager.exe)이 설치 폴더에 없습니다.\n\n"
                         + "[해결 방법]\n"
                         + "1. 배포 파일을 폴더 구조 그대로 다시 압축 해제해 주세요.\n"
                         + "2. 또는 Chrome 버전에 맞는 chromedriver.exe를 GateHelper.exe와 같은 폴더에 넣어 주세요.\n\n"
                         + $"[상세 오류]\n{detail}";
                }

                return "드라이버 자동 실행 도구(selenium-manager.exe) 실행에 실패했습니다.\n\n"
                     + "[해결 방법]\n"
                     + "1. 배포 파일 손상 또는 파일 속성(차단 해제)을 확인해 주세요.\n"
                     + "2. 또는 Chrome 버전에 맞는 chromedriver.exe를 GateHelper.exe와 같은 폴더에 직접 넣고 다시 실행해 주세요.\n\n"
                     + $"[상세 오류]\n{detail}";
            }

            // 2. Chrome ↔ ChromeDriver 버전 불일치
            if (raw.IndexOf("only supports Chrome version", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("session not created", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "설치된 Chrome 버전과 chromedriver.exe 버전이 일치하지 않습니다.\n\n"
                     + "[해결 방법]\n"
                     + "1. Chrome 주소창에 chrome://version 을 입력해 앞자리 버전을 확인해 주세요.\n"
                     + "2. 해당 버전의 chromedriver.exe로 교체하거나, 실행 폴더의 구버전 chromedriver.exe를 삭제 후 다시 시도해 주세요.\n\n"
                     + $"[상세 오류]\n{detail}";
            }

            // 3. 연결 시간 초과 / 기존 크롬 포트(9222) 충돌
            if (raw.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("DevToolsActivePort", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("cannot connect to chrome", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "크롬 브라우저 연결 시간이 초과되었습니다.\n\n"
                     + "[해결 방법]\n"
                     + "1. 작업 관리자에서 기존 chromedriver.exe를 종료한 뒤 다시 시도해 주세요.\n"
                     + "2. 자동 다운로드가 계속 지연된다면, Chrome 버전에 맞는 chromedriver.exe를 GateHelper.exe 폴더에 직접 넣어 실행해 주세요.\n\n"
                     + $"[상세 오류]\n{detail}";
            }

            // 4. Chrome 미설치 또는 경로 오류
            if (raw.IndexOf("Chrome 실행 파일을 찾을 수 없습니다", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Chrome 실행 파일을 찾을 수 없습니다.\n\n"
                     + "[해결 방법]\n"
                     + "1. PC에 Google Chrome이 설치되어 있는지 확인해 주세요.\n"
                     + "2. 설치 경로가 기본값과 다르다면 OPEN CONFIG에서 ChromePath 경로를 수정해 주세요.\n\n"
                     + $"[상세 오류]\n{detail}";
            }

            return $"브라우저 시작 중 오류가 발생했습니다.\n\n[상세 오류]\n{detail}";
        }

        private void BtnStart2_Click(object sender, EventArgs e)
        {
            LogMessage("BtnStart2 Click", Level.Info);
            // Util_Connect.AutoConnect_1_Step(_driver, this); // 고급 - MPOHelper 클릭 (Deprecated)
        }

        private async Task PerformGateOneAutoLoginAsync()
        {
            LogMessage("PerformGateOneAutoLoginAsync (Background Task)", Level.Info);

            if (!chromeDriverManager.IsDriverReady(_driver))
                return;

            string originalHandle = null;
            string err = "";
            var perf = ConnectionProfiler.BeginAuth();
            string perfResult = "OK";

            Util_Connect.IsAuthInProgress = true;
            try
            {
                await Task.Run(() =>
                {
                    string localErr = "";

                    long t1 = perf?.MarkStart() ?? 0;
                    bool ok1 = Util_Connect.AutoConnect_1_Step_IDPWInput(_driver, _config, mainHandle, out localErr);
                    perf?.RecordStep("Step1_IDPW", t1, ok1 ? "OK" : "FAIL");
                    if (!ok1)
                    {
                        perfResult = "FAIL:Step1_IDPW";
                    }
                    else
                    {
                        long t2 = perf?.MarkStart() ?? 0;
                        bool ok2 = Util_Connect.AutoConnect_2_Step_RequestOTPClick(_driver, out localErr);
                        perf?.RecordStep("Step2_OTPReq", t2, ok2 ? "OK" : "FAIL");
                        if (!ok2)
                        {
                            perfResult = "FAIL:Step2_OTPReq";
                        }
                        else
                        {
                            originalHandle = _driver.CurrentWindowHandle;

                            long t3 = perf?.MarkStart() ?? 0;
                            bool ok3 = Util_Connect.AutoConnect_3_Step_FetchOTP(_driver, _config, out localErr);
                            perf?.RecordStep("Step3_MailOpen", t3, ok3 ? "OK" : "FAIL");
                            if (!ok3)
                            {
                                perfResult = "FAIL:Step3_MailOpen";
                            }
                            else
                            {
                                long t4 = perf?.MarkStart() ?? 0;
                                bool ok4 = Util_Connect.AutoConnect_4_Step_FindAndClickMail(_driver, out localErr);
                                perf?.RecordStep("Step4_MailFind", t4, ok4 ? "OK" : "FAIL");
                                if (!ok4)
                                {
                                    perfResult = "FAIL:Step4_MailFind";
                                }
                                else
                                {
                                    long t5 = perf?.MarkStart() ?? 0;
                                    string otpCode = Util_Connect.AutoConnect_5_Step_ExtractOTP(_driver, out localErr);
                                    perf?.RecordStep("Step5_OTPExtract", t5, string.IsNullOrEmpty(otpCode) ? "FAIL" : "OK");
                                    if (string.IsNullOrEmpty(otpCode))
                                    {
                                        perfResult = "FAIL:Step5_OTPExtract";
                                    }
                                    else
                                    {
                                        LogMessage($"[결과] 인증번호 추출 성공: {otpCode}", Level.Info);
                                        long t6 = perf?.MarkStart() ?? 0;
                                        bool ok6 = Util_Connect.AutoConnect_6_Step_EnterOTP(_driver, otpCode, originalHandle, out localErr);
                                        perf?.RecordStep("Step6_OTPEnter", t6, ok6 ? "OK" : "FAIL");
                                        if (!ok6)
                                        {
                                            perfResult = "FAIL:Step6_OTPEnter";
                                        }
                                        else
                                        {
                                            DashboardManager.RecordAutoLogin(true);
                                            LogMessage("자동 로그인 전 과정이 성공적으로 완료되었습니다!", Level.Info);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    err = localErr;
                });

                if (!string.IsNullOrEmpty(err))
                {
                    DashboardManager.RecordAutoLogin(false);
                    ToastNotification.Show(err, "자동 로그인 오류", ToastIcon.Warning);
                }
            }
            finally
            {
                perf?.Complete(perfResult);
                Util_Connect.IsAuthInProgress = false;
                try
                {
                    // 자동화 중단 또는 실패 시, 잔여 탭(메일 탭)이 남아있으면 닫고 원래 탭으로 복귀
                    if (!string.IsNullOrEmpty(originalHandle) && _driver.WindowHandles.Contains(originalHandle) && _driver.CurrentWindowHandle != originalHandle)
                    {
                        LogMessage("실패로 인해 중단된 메일 탭을 닫고 원래 화면으로 복귀합니다.", Level.Warning);
                        _driver.Close();
                        _driver.SwitchTo().Window(originalHandle);
                    }
                }
                catch 
                {
                    try { _driver.SwitchTo().Window(originalHandle); } catch { }
                }
            }
        }

        private async void BtnSearch1_Click(object sender, EventArgs e)
        {
            LogMessage("BtnSearch1 Click", Level.Info);

            if (!TriggerWebSearchOnly())
                return;

            await LoadServersIntoComboBoxAsync(); // 서버목록 갱신
        }

        private bool TriggerWebSearchOnly()
        {
            if (!chromeDriverManager.IsDriverReady(_driver))
                return false; // ChromeDriver 없음

            if (!Util.SwitchToMainHandle(_driver, mainHandle))
            {
                return false; // MainHandle 없음
            }

            try
            {
                // 입력된 형식 검사
                Util.ValidateServerInfo(TxtSearch1.Text, out serverName, out serverIP);

                // 필드 채우기
                Util_Control.FillSearchFields(_driver, serverName, serverIP);

                // 검색 버튼 클릭 (상단 top_menu 가림 방어: 중앙 스크롤 → 일반 클릭 → intercepted 시 JS 클릭)
                bool clicked = Util_Element.ClickElementWithJsFallback(_driver, "//*[@id='access_control']/table/tbody/tr[2]/td/a");
                if (!clicked)
                {
                    LogMessage("[웹 검색] 검색 버튼 클릭 실패 — 검색 결과 대기를 중단합니다.", Level.Error);
                    MessageBox.Show("웹 검색 버튼 클릭에 실패했습니다. 웹 화면 상태를 확인해 주세요.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                return true;
            }
            catch (ArgumentException ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show(ex.Message, "알림");
            }
            catch (NoSuchElementException ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show("요소를 찾을 수 없습니다.", "오류");
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Critical);
                MessageBox.Show("예상치 못한 오류가 발생했습니다.", "오류");
            }
            return false;
        }

        // 서버 목록을 로드하여 콤보박스에 채우기
        private async void BtnLoadServers1_Click(object sender, EventArgs e)
        {
            LogMessage("BtnLoadServers1 Click", Level.Info);

            if (!chromeDriverManager.IsDriverReady(_driver))
                return; // ChromeDriver 없음

            if (!Util.SwitchToMainHandle(_driver, mainHandle))
            {
                return; // MainHandle 없음
            }

            await LoadServersIntoComboBoxAsync();
        }

        private async Task LoadServersIntoComboBoxAsync()
        {
            try
            {
                // 서버 추출은 별도 유틸에서 수행 (UI 스레드 차단 방지)
                var serverList = await Task.Run(() => ServerLoader.GetServers(_driver));

                // UI 업데이트는 메인 스레드에서
                Invoke(new Action(() =>
                {
                    ComboBoxServerList1.Items.Clear();
                    foreach (string serverName in serverList)
                        ComboBoxServerList1.Items.Add(serverName);
                }));

                this.Activate();

                if (serverList.Count == 0)
                {
                    ToastNotification.Show("검색 결과가 없습니다.\n입력하신 내용을 다시 확인해 주세요.", "알림", ToastIcon.Info);
                    LogMessage("검색 결과 없음.", Level.Info);
                }
                else
                {
                    LogMessage("서버 목록 로딩 완료.", Level.Info);
                }
            }
            catch (WebDriverTimeoutException)
            {
                this.Activate();
                MessageBox.Show(this, "서버 목록을 불러오는 데 실패했습니다.\n(Timeout Exception)", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                LogMessage("WebDriverTimeoutException: ", Level.Error);
            }
            catch (Exception ex)
            {
                this.Activate();
                MessageBox.Show($"서버 목록 로딩 중 오류 발생: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                LogException(ex, Level.Error);
            }
        }

        private async void BtnConnect1_Click(object sender, EventArgs e)
        {
            // ✅ 테스트 모드일 때는 드라이버 체크 건너뜀
            if (_appSettings.TestMode)
            {
                Util_Test.SimulateServerConnect(this, OlvServerList, ComboBoxServerList1, _appSettings.TestMode, _appSettings.RemoveDuplicates);
                Util_ServerList.SaveServerDataToFile(OlvServerList);
                return;
            }

            LogMessage("BtnConnect1 Click", Level.Info);
            LogMessage("Connect MainHandle : " + mainHandle, Level.Info);

            if (!chromeDriverManager.IsDriverReady(_driver))
                return; // ChromeDriver 없음

            if (!Util.SwitchToMainHandle(_driver, mainHandle))
            {
                return; // MainHandle 없음
            }

            if (ComboBoxServerList1.SelectedItem == null)
            {
                ToastNotification.Show("접속할 서버를 먼저 선택해 주세요.", "알림", ToastIcon.Warning);
                return;
            }

            string selectedServer = ComboBoxServerList1.SelectedItem.ToString();
            LogMessage("접속 서버 명: " + selectedServer, Level.Info);

            _buttonDotSpinner?.Start(BtnConnect1);
            try
            {
                await ExecuteConnectionAsync(selectedServer);
            }
            finally
            {
                _buttonDotSpinner?.Stop(BtnConnect1);
            }
        }


        private async void BtnFav1_Click(object sender, EventArgs e)
        {
            LogMessage("BtnFav1 Click", Level.Info);
            await HandleFavoriteConnectAsync(1);
        }

        private async void BtnFav2_Click(object sender, EventArgs e)
        {
            LogMessage("BtnFav2 Click", Level.Info);
            await HandleFavoriteConnectAsync(2);
        }

        private async void BtnTFav3_Click(object sender, EventArgs e)
        {
            LogMessage("BtnFav3 Click", Level.Info);
            await HandleFavoriteConnectAsync(3);
        }

        private async Task HandleFavoriteConnectAsync(int favIndex)
        {
            if (!TryGetRegisteredFavorite(favIndex, out string favValue))
                return;

            if (!chromeDriverManager.IsDriverReady(_driver))
                return; // ChromeDriver 없음

            if (!Util.SwitchToMainHandle(_driver, mainHandle))
                return; // MainHandle 없음

            try
            {
                Util.ValidateServerInfo(favValue, out string favServerName, out string favServerIP);

                // 서버명으로 등록된 FAV는 현재 페이지 존재 시 바로 접속(없으면 자동 검색 후 접속)하는 스마트 접속 수행
                if (!string.IsNullOrWhiteSpace(favServerName))
                {
                    await ExecuteSmartConnection(favServerName);
                    return;
                }

                // IP 주소로 등록된 FAV는 기존 검색 경로 유지
                if (!string.IsNullOrWhiteSpace(favServerIP))
                {
                    string resolvedName = Util.ClickFavBtnAndGetServerName(_driver, _config, favIndex, chromeDriverManager);
                    await LoadServersIntoComboBoxAsync();
                    if (!string.IsNullOrEmpty(resolvedName))
                    {
                        await ExecuteConnectionAsync(resolvedName);
                    }
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"즐겨찾기 접속 중 오류가 발생했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool TryGetRegisteredFavorite(int favIndex, out string favValue)
        {
            string configured = favIndex == 1 ? _config?.Fav1
                              : favIndex == 2 ? _config?.Fav2
                              : favIndex == 3 ? _config?.Fav3
                              : null;

            string trimmed = configured?.Trim();
            bool isUnregistered = string.IsNullOrEmpty(trimmed)
                || string.Equals(trimmed, $"FAV{favIndex}", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, $"FAVORITE{favIndex}", StringComparison.OrdinalIgnoreCase);

            if (isUnregistered)
            {
                favValue = string.Empty;
                ToastNotification.Show(
                    $"FAV{favIndex}에 등록된 서버가 없습니다.\nOPEN CONFIG에서 즐겨찾기를 설정해 주세요.",
                    "알림",
                    ToastIcon.Warning,
                    2500);
                return false;
            }

            favValue = trimmed;
            return true;
        }

        private void ApplyFavoriteButtonTexts()
        {
            ApplySingleFavoriteButton(BtnFav1, 1, _config?.Fav1, _favTwoLineOverlays != null ? _favTwoLineOverlays[0] : null);
            ApplySingleFavoriteButton(BtnFav2, 2, _config?.Fav2, _favTwoLineOverlays != null ? _favTwoLineOverlays[1] : null);
            ApplySingleFavoriteButton(BtnFav3, 3, _config?.Fav3, _favTwoLineOverlays != null ? _favTwoLineOverlays[2] : null);
        }

        private void ApplySingleFavoriteButton(MaterialButton button, int favIndex, string configuredValue, QuickConnectTwoLineOverlay overlay)
        {
            if (button == null || button.IsDisposed) return;

            string trimmed = configuredValue?.Trim();
            bool isUnregistered = string.IsNullOrEmpty(trimmed)
                || string.Equals(trimmed, $"FAV{favIndex}", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, $"FAVORITE{favIndex}", StringComparison.OrdinalIgnoreCase);

            string displayText = isUnregistered ? $"FAV{favIndex}" : trimmed;
            button.Text = displayText;
            overlay?.SetServerText(displayText);

            if (toolTip_Question1 != null)
            {
                string tip;
                if (isUnregistered)
                {
                    tip = $"FAV{favIndex} 미등록 (OPEN CONFIG에서 설정)";
                }
                else
                {
                    bool hasDedicated = ServerCredentialManager.HasCredential(displayText);
                    tip = hasDedicated ? $"{displayText}\n(전용 ID/PW 적용됨)" : displayText;
                }
                toolTip_Question1.SetToolTip(button, tip);
            }
        }

        private void BtnReConfig1_Click(object sender, EventArgs e)
        {
            LogMessage("BtnConfig1 Click", Level.Info);
            try
            {
                configManager.ReloadConfig();
                _config = configManager.LoadedConfig;
                Util_Option.ResetUnlockCooldown(); // 설정 재로드 시 5분 쿨다운 즉시 해제

                if (_config != null)
                {
                    // 즐겨찾기 버튼 텍스트 설정 (공백/미설정 시 기본값 FAV1~3)
                    ApplyFavoriteButtonTexts();

                    // 기존 settings.config 프리셋이 있으면 통합 저장소로 1회 자동 이관
                    ServerCredentialManager.MigrateFromLegacyConfigIfNeeded(_config);

                    // 프리셋 버튼 텍스트 설정 (통합 계정 저장소 기준)
                    RefreshPresetButtonTexts();
                    
                    // 백그라운드 모니터에 MGMT URL 동적 업데이트
                    _bgMonitor?.UpdateManagementUrl(_config.ManagementUrl);

                    ToastNotification.Show("설정을 다시 불러왔습니다.", "알림", ToastIcon.Success, 2000);
                }
                else
                {
                    ApplyFavoriteButtonTexts();
                    LogMessage("Fail Config Re-Load", Level.Info);
                    ToastNotification.Show("설정 파일을 불러오지 못했습니다.", "알림", ToastIcon.Warning, 2500);
                }
            }
            catch (ConfigurationErrorsException ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"설정 파일 오류: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (FileNotFoundException ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"설정 파일을 찾을 수 없습니다: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"설정 로드 오류: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnOpenConfig1_Click(object sender, EventArgs e)
        {
            LogMessage("BtnOpenConfig1 Click", Level.Info);
            configManager.OpenConfigFile();
        }

        private void BtnOpenLog1_Click(object sender, EventArgs e)
        {
            LogMessage("BtnOpenLog1 Click", Level.Info);
            OpenLogFile();
        }

        private bool CheckServerExistsOnWebSafe(IWebDriver driver, string targetServer, out int rowCount)
        {
            rowCount = 0;
            if (driver == null || string.IsNullOrWhiteSpace(targetServer)) return false;

            try
            {
                if (driver is IJavaScriptExecutor js)
                {
                    const string script = @"
var tbl = document.getElementById('seltable');
if (!tbl) return [-1, 0];
var cells = tbl.querySelectorAll('tbody td:nth-child(4)');
var target = (arguments[0] || '').trim().toLowerCase();
for (var i = 0; i < cells.length; i++) {
    var txt = (cells[i].innerText || cells[i].textContent || '').trim().toLowerCase();
    if (txt === target) return [1, cells.length];
}
return [0, cells.length];";

                    var raw = js.ExecuteScript(script, targetServer) as System.Collections.ObjectModel.ReadOnlyCollection<object>;
                    if (raw != null && raw.Count >= 2)
                    {
                        int status = Convert.ToInt32(raw[0]);
                        rowCount = Convert.ToInt32(raw[1]);
                        if (status >= 0) return status == 1;
                    }
                }
            }
            catch
            {
                // JS 실행 실패 시 기존 Selenium 탐색으로 안전 폴백
            }

            var fallbackList = Util_ServerList.GetServerListFromWebPage(driver);
            rowCount = fallbackList.Count;
            return fallbackList.Any(s => string.Equals(s.ServerName, targetServer, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 현재 웹 화면에 서버가 존재하는지 스캔하고, 없으면 검색 후 접속하는 통합 스마트 연결 모듈입니다.
        /// </summary>
        private async Task ExecuteSmartConnection(string targetServer)
        {
            if (string.IsNullOrWhiteSpace(targetServer)) return;

            if (_isServerConnecting)
            {
                ToastNotification.Show($"이미 '{_connectingServerName}' 서버에 접속 중입니다. 잠시만 기다려 주세요.", "접속 진행 중", ToastIcon.Warning, 2200);
                return;
            }

            _isServerConnecting = true;
            _connectingServerName = targetServer;
            var perf = ConnectionProfiler.BeginConnect("Smart");
            string perfResult = "OK";

            try
            {
                OlvServerList.Cursor = Cursors.WaitCursor;
                if (HasEffectiveCredential(targetServer))
                {
                    ToastNotification.Show($"'{targetServer}' 서버로 접속을 시작합니다.", "접속 중", ToastIcon.Info, 2000);
                }
                LogMessage($"[스마트 접속] '{targetServer}' 접속 시퀀스 시작", Level.Info);
                // 1. 현재 켜진 웹 화면(DOM)에 타겟 서버가 렌더링되어 있는지 비동기 팩트 체크 (UI 렉 방지)
                // PERF 옵션 ON일 때만 개선된 JS 1회 탐색 적용, OFF일 때는 기존 안정화 로직 그대로 수행
                long tScan = perf?.MarkStart() ?? 0;
                int scannedRows = 0;
                bool existsOnWeb;
                if (ConnectionProfiler.Enabled)
                {
                    existsOnWeb = await Task.Run(() => CheckServerExistsOnWebSafe(_driver, targetServer, out scannedRows));
                }
                else
                {
                    var serverList = await Task.Run(() => Util_ServerList.GetServerListFromWebPage(_driver));
                    scannedRows = serverList.Count;
                    existsOnWeb = serverList.Any(s => string.Equals(s.ServerName, targetServer, StringComparison.OrdinalIgnoreCase));
                }
                perf?.RecordStep("DomScan", tScan, $"rows={scannedRows},hit={(existsOnWeb ? "Y" : "N")}");

                if (existsOnWeb)
                {
                    LogMessage($"현재 웹 화면에 [{targetServer}] 존재 - 바로 접속 시도", Level.Info);
                }
                else
                {
                    LogMessage($"현재 웹 화면에 [{targetServer}] 없음 - 웹 검색 후 접속 시도 (Fallback)", Level.Info);

                    // 기존 UI 검색 기능 강제 트리거 (PERF ON/OFF 모두 클릭 실패 시 20초 대기 없이 즉시 중단)
                    // [PERF ON 경합 방지] PERF ON에서는 RDP 클릭 Alert 시점과 동시 충돌(UnhandledAlertException)을 막기 위해
                    // LoadServersIntoComboBoxAsync()를 생략하고 검색만 동기 트리거
                    long tSearch = perf?.MarkStart() ?? 0;
                    int searchPolls = 0;
                    TxtSearch1.Text = targetServer;
                    if (!TriggerWebSearchOnly())
                    {
                        perf?.RecordStep("WebSearch", tSearch, "click_failed");
                        perfResult = "FAIL:SearchTrigger";
                        return;
                    }
                    if (!ConnectionProfiler.Enabled)
                    {
                        _ = LoadServersIntoComboBoxAsync();
                    }

                    try
                    {
                        // 검색 결과가 렌더링될 때까지 최대 20초 비동기 대기 (PERF 옵션 ON 시에만 폴링 150ms 적용)
                        // 정상 로딩 시 1~2초 내 즉시 통과하며, DOM 재렌더링 중 발생하는 StaleElementReferenceException만 무시(Alert 등 타 예외는 그대로 노출)
                        string normalizedTarget = targetServer.Trim();
                        await Task.Run(() =>
                        {
                            WebDriverWait wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(20));
                            wait.IgnoreExceptionTypes(typeof(StaleElementReferenceException));
                            if (ConnectionProfiler.Enabled)
                            {
                                wait.PollingInterval = TimeSpan.FromMilliseconds(150);
                            }
                            wait.Until(driver =>
                            {
                                searchPolls++;
                                var elements = driver.FindElements(By.XPath("//*[@id='seltable']//td[4]"));
                                return elements.Any(el => string.Equals(el.Text?.Trim(), normalizedTarget, StringComparison.OrdinalIgnoreCase));
                            });
                        });
                        perf?.RecordStep("WebSearch", tSearch, $"polls={searchPolls}");
                    }
                    catch (WebDriverTimeoutException)
                    {
                        perf?.RecordStep("WebSearch", tSearch, $"timeout,polls={searchPolls}");
                        perfResult = "FAIL:WebSearchTimeout";
                        MessageBox.Show($"웹 검색 결과가 로딩되지 않았거나 '{targetServer}' 서버를 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return; // 접속 중단
                    }
                }

                // 2. 최종 접속 시도 (이미 _isServerConnecting 인터락 보유 상태)
                bool connected = await ExecuteConnectionCoreAsync(targetServer);
                if (!connected) perfResult = "FAIL:ConnectCore";
            }
            catch
            {
                perfResult = "FAIL:Exception";
                throw;
            }
            finally
            {
                perf?.Complete(perfResult);
                _isServerConnecting = false;
                _connectingServerName = string.Empty;
                if (!OlvServerList.IsDisposed) OlvServerList.Cursor = Cursors.Default;
            }
        }




        //////////////////////////////////////////////////////////////////////////////// 옵션 전용 시작

        private void BtnOption1_Click(object sender, EventArgs e)
        {
            bool oldTestMode = _appSettings.TestMode; // 기존 값 저장
            bool oldAutoScreenUnlock = _appSettings.AutoScreenUnlock;

            GlobalHotkeyManager.UnregisterAll(this.Handle);
            DialogResult result = DialogResult.Cancel;
            OptionForm optionForm = new OptionForm(_appSettings, _themeManager.IsDarkMode);
            try
            {
                result = optionForm.ShowDialog();
            }
            finally
            {
                // OptionForm 닫힌 뒤(저장/취소 모두) 최신 설정 기준으로 전역 단축키 재등록
                if (result != DialogResult.OK)
                {
                    ApplyHotkeysAndNotify();
                }
            }

            if (result == DialogResult.OK)
            {
                _appSettings = optionForm.AppSettings; // 새로운 값 업데이트
                bool newIsDarkMode = optionForm.IsDarkModeEnabled;

                // 💡 UI 옵션 파일로 자동 저장 (내부에서 SaveOption 플래그 확인)
                Util_Option.SaveUserOptions(_appSettings);
                if (newIsDarkMode != _themeManager.IsDarkMode)
                {
                    _themeManager.SetTheme(newIsDarkMode, PicBox_Setting, OlvServerList, this);
                    ApplyBottomIconsTheme(animateThemeIcon: true);
                }

                // 💡 [AI 데일리 브리핑] 임시 비활성화 상태 (재활성화 시 아래 조건 복원)
                // if (_appSettings.AutoPreloadAiTrend && !string.IsNullOrWhiteSpace(_appSettings.GeminiApiKey))
                // {
                //     Task.Run(async () =>
                //     {
                //         try
                //         {
                //             var svc = new AiTrend.AiTrendService();
                //             await svc.PreloadAllCategoriesAsync(
                //                 System.Threading.CancellationToken.None,
                //                 canProceed: () => !AiTrend.AiTrendControl.IsUiActive && !Util.IsAnyMainOperationBusy()
                //             );
                //         }
                //         catch { }
                //     });
                // }

                if (oldTestMode != _appSettings.TestMode)
                {
                    ApplyTestMode(_appSettings.TestMode);
                }

                ConnectionProfiler.Enabled = _appSettings.EnablePerfProfiling;
                RdpBannerOverlayManager.ApplyStyle(_appSettings.RdpBannerColor, _appSettings.RdpBannerSize, _appSettings.RdpBannerOpacity);
                RdpBannerOverlayManager.SetEnabled(_appSettings.ShowRdpServerBanner);
                _lastHotkeyFailureSignature = string.Empty; // 사용자가 명시 저장했으므로 충돌 시 다시 안내
                ApplyHotkeysAndNotify();

                if (oldAutoScreenUnlock != _appSettings.AutoScreenUnlock)
                {
                    Util_Option.ResetUnlockCooldown();
                    bool driverReady = _driver != null && string.Equals(_lastDriverStatus, "ON", StringComparison.OrdinalIgnoreCase);
                    Util_Option.UpdatePopupStatus(lblPopupStatus, _appSettings.AutoScreenUnlock, Util_Option.GetLockHandledCount(), driverReady);
                    if (_appSettings.AutoScreenUnlock) _statusBadgePulser?.Trigger(lblPopupStatus);
                }

                LogMessage("Options Save Click", Level.Info);
            }
            else
            {
                LogMessage("Options Cancel Click", Level.Info);
            }
        }

        private void ApplyTestMode(bool isEnabled)
        {
            if (isEnabled)
            {
                _appSettings.TestMode = Util_Test.EnterTestMode(this, TabSelector1);

                if (_appSettings.TestMode)
                {
                    LogMessage("Test Mode 진입", Level.Info);
                    Util_Test.LoadTestServers(ComboBoxServerList1);
                }
                else
                {
                    LogMessage("Test Mode 진입 실패", Level.Critical);
                }
            }
            else // isEnabled가 false일 때
            {
                LogMessage("Test Mode 종료", Level.Info);
                ComboBoxServerList1.Items.Clear();
                _appSettings.TestMode = false;
            }
        }


        // ✦ ListView 더블클릭 접속
        private void ObjectListView1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            var hit = OlvServerList.OlvHitTest(e.X, e.Y);
            if (hit.Item == null) return; // 빈 공간 빗겨 클릭 무시

            if (hit.Column == Memo)  // 더블클릭이 메모열이면 편집모드
            {
                OlvServerList.StartCellEdit(hit.Item, hit.ColumnIndex);
                return;
            }

            if (_isServerConnecting)
            {
                ToastNotification.Show($"이미 '{_connectingServerName}' 서버에 접속 중입니다. 잠시만 기다려 주세요.", "접속 진행 중", ToastIcon.Warning, 2200);
                return;
            }

            if (!chromeDriverManager.IsDriverReady(_driver))
                return;

            if (!Util.SwitchToMainHandle(_driver, mainHandle)) return;

            if (!_appSettings.ServerClickConnect)
                return;

            var selectedServerInfo = hit.RowObject as Util_ServerList.ServerInfo
                ?? OlvServerList.SelectedObject as Util_ServerList.ServerInfo;
            string serverName = selectedServerInfo?.ServerName;
            if (string.IsNullOrEmpty(serverName))
                return;

            LogMessage($"ListView 더블클릭 접속 시도: {serverName}", Level.Info);

            // 💡 통합된 스마트 접속 엔진 호출 (중복 접속 인터락 + 즉시 토스트 + WaitCursor)
            _ = ExecuteSmartConnection(serverName);
        }

        //////////////////////////////////////////////////////////////////////////////// 옵션 전용 끝 //////////////////////////////////////////////////////////



        private static string GetThemeLabel(AppThemeMode mode)
        {
            switch (mode)
            {
                case AppThemeMode.Dark: return "Dark";
                case AppThemeMode.Nord: return "Nord";
                case AppThemeMode.Forest: return "Forest";
                case AppThemeMode.Amber: return "Amber";
                case AppThemeMode.Light: return "Light";
                case AppThemeMode.RetroPaper: return "Retro";
                case AppThemeMode.Sage: return "Sage";
                case AppThemeMode.Cyan: return "Cyan";
                case AppThemeMode.Violet: return "Violet";
                case AppThemeMode.Emerald: return "Emerald";
                default: return "Dark";
            }
        }

        private void InitializeThemeSelectorMenu()
        {
            _themeMenu = new ContextMenuStrip
            {
                ShowImageMargin = false
            };

            AppThemeMode[] darkModes = { AppThemeMode.Dark, AppThemeMode.Nord, AppThemeMode.Forest, AppThemeMode.Amber, AppThemeMode.Cyan, AppThemeMode.Violet, AppThemeMode.Emerald };
            AppThemeMode[] lightModes = { AppThemeMode.Light, AppThemeMode.RetroPaper, AppThemeMode.Sage };

            foreach (var m in darkModes)
            {
                var modeCopy = m;
                var mi = new ToolStripMenuItem(GetThemeLabel(modeCopy)) { Tag = modeCopy };
                mi.Click += (s, e) => ApplySelectedTheme(modeCopy);
                _themeMenu.Items.Add(mi);
            }

            _themeMenu.Items.Add(new ToolStripSeparator());

            foreach (var m in lightModes)
            {
                var modeCopy = m;
                var mi = new ToolStripMenuItem(GetThemeLabel(modeCopy)) { Tag = modeCopy };
                mi.Click += (s, e) => ApplySelectedTheme(modeCopy);
                _themeMenu.Items.Add(mi);
            }
        }

        private void ApplyBottomIconsTheme(bool animateThemeIcon = false, bool updateThemeIcon = true, bool animateArrowIcon = false, bool animateLockIcon = false)
        {
            AppThemeMode mode = _themeManager?.CurrentMode ?? ThemeManager.ActiveMode;
            Color accent = ThemeManager.GetIconAccentColor(mode);

            if (_arrowIconAnimator != null)
            {
                DotIconShape arrowShape = changeArrow ? DotIconShapes.ArrowRight : DotIconShapes.ArrowLeft;
                if (animateArrowIcon) _arrowIconAnimator.AnimateTo(arrowShape, accent);
                else _arrowIconAnimator.SetImmediate(arrowShape, accent);
            }
            if (_lockIconAnimator != null)
            {
                bool isMonitorOn = _appSettings != null && _appSettings.AutoScreenUnlock;
                DotIconShape lockShape = isMonitorOn ? DotIconShapes.EyeOpen : DotIconShapes.EyeClosed;
                Color lockColor = isMonitorOn
                    ? accent
                    : (ThemeManager.IsDarkBased(mode) ? Color.FromArgb(120, 130, 145) : Color.FromArgb(148, 163, 184));
                if (animateLockIcon) _lockIconAnimator.AnimateTo(lockShape, lockColor, sparkBurst: isMonitorOn);
                else _lockIconAnimator.SetImmediate(lockShape, lockColor);
            }
            if (updateThemeIcon && _themeIconAnimator != null)
            {
                DotIconShape themeShape = ThemeManager.IsDarkBased(mode) ? DotIconShapes.Moon : DotIconShapes.Sun;
                if (animateThemeIcon) _themeIconAnimator.AnimateTo(themeShape, accent);
                else _themeIconAnimator.SetImmediate(themeShape, accent);
            }
            if (_questionIconAnimator != null)
            {
                _questionIconAnimator.SetImmediate(DotIconShapes.Question, accent);
            }
        }

        private void ApplyLockMonitorState(bool animateIcon, bool saveOption)
        {
            if (_appSettings == null) return;
            bool isOn = _appSettings.AutoScreenUnlock;

            if (saveOption)
            {
                Util_Option.SaveUserOptions(_appSettings);
            }

            bool driverReady = _driver != null && string.Equals(_lastDriverStatus, "ON", StringComparison.OrdinalIgnoreCase);

            if (isOn)
            {
                Util_Option.ResetUnlockCooldown();
                _bgMonitor?.Reset();
                Util_Option.UpdatePopupStatus(lblPopupStatus, true, Util_Option.GetLockHandledCount(), driverReady);
                if (animateIcon) _statusBadgePulser?.Trigger(lblPopupStatus);
            }
            else
            {
                // B 절충안: timer1(Driver/Network 배지 갱신)은 유지하고, 핸들 전환이 필요한 탭 감지·락스크린 자동 해제만 중지
                Util_Option.UpdatePopupStatus(lblPopupStatus, false, Util_Option.GetLockHandledCount(), driverReady);
            }

            ApplyBottomIconsTheme(animateThemeIcon: false, updateThemeIcon: false, animateArrowIcon: false, animateLockIcon: animateIcon);
            UpdateLockButtonTooltip();
        }

        private void UpdateLockButtonTooltip()
        {
            if (toolTip_Question1 == null || PicBox_Lock == null) return;
            bool isOn = _appSettings != null && _appSettings.AutoScreenUnlock;
            string tip = isOn
                ? "Screen Unlock [ON]"
                : "Screen Unlock [OFF]";
            toolTip_Question1.SetToolTip(PicBox_Lock, tip);
        }

        private void PicBox_Lock_Click(object sender, EventArgs e)
        {
            if (_appSettings == null) return;
            _appSettings.AutoScreenUnlock = !_appSettings.AutoScreenUnlock;
            ApplyLockMonitorState(animateIcon: true, saveOption: true);
            LogMessage(_appSettings.AutoScreenUnlock
                ? "[감시 재개] 자물쇠 토글 ON — 락스크린 자동 해제 및 탭 감시를 재개합니다."
                : "[감시 일시정지] 자물쇠 토글 OFF — 락스크린·탭 감시를 정지합니다 (Driver/Network 배지는 유지).", Level.Info);
        }

        private void ApplySelectedTheme(AppThemeMode mode)
        {
            _themeManager.SetThemeMode(mode, this, PicBox_Setting, OlvServerList);
            ApplyManageAccountsButtonTheme(_themeManager.IsDarkMode);
            ApplyBottomIconsTheme(animateThemeIcon: true);
            lblVersion.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
            lblVersion.ForeColor = Color.White;
            LblResetUI.BackColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
            LblResetUI.ForeColor = Color.White;
        }

        private void PicBox_Setting_Click(object sender, EventArgs e)
        {
            if (_themeMenu == null) InitializeThemeSelectorMenu();

            foreach (ToolStripItem item in _themeMenu.Items)
            {
                if (item is ToolStripMenuItem mi && mi.Tag is AppThemeMode mode)
                {
                    mi.Text = (mode == _themeManager.CurrentMode ? "✔ " : "   ") + GetThemeLabel(mode);
                }
            }

            _themeManager.ApplyContextMenuStripTheme(_themeMenu);

            var menuSize = _themeMenu.GetPreferredSize(Size.Empty);
            int offsetX = Math.Min(0, PicBox_Setting.Width - menuSize.Width);
            int offsetY = -menuSize.Height - 4;
            _themeMenu.Show(PicBox_Setting, new Point(offsetX, offsetY));
        }

        private void PicBox_Arrow_Click(object sender, EventArgs e)
        {
            Util_Control.ToggleFormLayout(
                this, PicBox_Arrow, PicBox_Setting, PicBox_Question, BtnOption1, BtnLogValidator, TxtQuickSearch, BtnQuickConnect,
                FormOriginalSize, FormExtendedSize, TabSelector1,
                tabSelector1OriginalSize, GroupConnect1, groupConnect1OriginalSize, TabControl1.Size, ref changeArrow, BtnDashboard, PicBox_Lock);
            ApplyBottomIconsTheme(animateThemeIcon: false, updateThemeIcon: false, animateArrowIcon: true);
        }

        private void BtnDashboard_Click(object sender, EventArgs e)
        {
            if (_dashboardForm == null || _dashboardForm.IsDisposed)
            {
                _dashboardForm = new DashboardForm();
                _dashboardForm.Show(this);
            }
            else
            {
                if (_dashboardForm.WindowState == FormWindowState.Minimized)
                {
                    _dashboardForm.WindowState = FormWindowState.Normal;
                }
                _dashboardForm.BringToFront();
                _dashboardForm.Activate();
            }
        }

        private void PicBox_Question_Click(object sender, EventArgs e)
        {
            AppThemeMode mode = _themeManager?.CurrentMode ?? ThemeManager.ActiveMode;
            bool isDark = ThemeManager.IsDarkBased(mode);
            Color accent = ThemeManager.GetIconAccentColor(mode);

            HelpMenuPopupForm.ShowPopup(
                owner: this,
                isDark: isDark,
                accent: accent,
                onOpenReleaseNotes: () => Util.OpenReleaseNotes(),
                onOpenGuide: () => FirstUserGuideForm.ShowOrActivate(
                    this,
                    isDark,
                    accent,
                    onOpenConfig: () => configManager != null && configManager.TryOpenConfigFileSilent()));
        }


        private void MainUI_Load(object sender, EventArgs e)
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;

            groupConnect1OriginalSize = GroupConnect1.Size;
            tabSelector1OriginalSize = TabSelector1.Size;
            tabControl1OriginalSize = TabControl1.Size;

            // [균등 비율 탭] 기본 폼 너비(365px)에서도 SERVER / HISTORY / REFERENCE 3개 탭이 모두 보이도록 1/N 균등 배치
            _proportionalTabSelector = new ProportionalTabSelector(TabControl1, TabSelector1);

            Util_ImageLoader.EnsureReferenceImagesFolderExists(); // ReferenceImages Folder Check
            Util_ImageLoader.LoadReferenceImages(flowLayoutPanel1); // Images Load

            // [도트 UI] Key(전용 계정 9x5 도트 열쇠) 열 설정 (Fav 열은 볼드/색상으로 표현하므로 숨김 유지)
            OlvServerList.OwnerDraw = true;
            _dotKeyRenderer = new DotKeyRenderer();

            // [종료 크래시 방지] ObjectListView 내부 ToolTipControl이 종료 시 비-트루타입 시스템 폰트를 읽어
            // Font.FromHfont(ArgumentException) → ListView.Clear(NullReferenceException)로 연쇄 크래시되는 현상 차단
            if (_olvRegularFont == null) _olvRegularFont = new Font("맑은 고딕", 9.0f, FontStyle.Regular);
            if (_olvBoldFont == null) _olvBoldFont = new Font("맑은 고딕", 9.0f, FontStyle.Bold);
            try
            {
                OlvServerList.CellToolTip.Font = _olvRegularFont;
                OlvServerList.HeaderToolTip.Font = _olvRegularFont;
            }
            catch { }

            this.IsFavorite.IsVisible = false;

            // [전용 계정] 열쇠(Key) 열 표시
            this.IsInUse.Text = "Key";
            this.IsInUse.Width = 48;
            this.IsInUse.MinimumWidth = 44;
            this.IsInUse.TextAlign = HorizontalAlignment.Center;
            this.IsInUse.Name = "IsInUse";
            this.IsInUse.LastDisplayIndex = 0;
            IsInUse.AspectGetter = rowObj =>
            {
                if (rowObj is Util_ServerList.ServerInfo si && ServerCredentialManager.HasCredential(si.ServerName))
                {
                    return "Key";
                }
                return string.Empty;
            };
            this.IsInUse.AspectToStringConverter = _ => string.Empty;
            this.IsInUse.Renderer = _dotKeyRenderer;

            this.ServerName.LastDisplayIndex = 1;
            this.LastConnected.LastDisplayIndex = 2;
            this.Memo.LastDisplayIndex = 3;

            OlvServerList.RebuildColumns();
            OlvServerList.EmptyListMsg = "접속한 서버 이력이\r\n여기에 표시됩니다.\r\n\r\n(우클릭: 즐겨찾기 · 전용 ID·PW 설정 · 삭제)";
            OlvServerList.EmptyListMsgFont = _olvEmptyHintFont;
            SyncOlvEmptyListStyle();
            InitializeMainFormBorder();

            // [통합 계정 관리] 기존 settings.config 프리셋 1회 자동 이관 및 버튼 텍스트 초기 반영
            ServerCredentialManager.MigrateFromLegacyConfigIfNeeded(_config);
            RefreshPresetButtonTexts();

            Util_ServerList.LoadServerDataFromFile(OlvServerList); // ServerData Load

            // 버전 텍스트 길이에 맞춰 원복 아이콘(LblResetUI)의 위치를 동적으로 자동 정렬합니다.
            lblVersion.SizeChanged += (s, ev) => 
            {
                LblResetUI.Left = lblVersion.Right + 5;
            };
            
            string version = Util.GetCurrentVersionFromReleaseNotes();
            lblVersion.Text = $"{version}";
            
            // 초기 로딩 시 이벤트가 이미 지나갔을 수 있으므로 강제 수동 정렬
            LblResetUI.Left = lblVersion.Right + 5;
            
            // LblResetUI / lblVersion의 배경색을 MaterialSkin 타이틀 바(DarkPrimaryColor)와 항상 일치시키고
            // 서브 MaterialForm 오픈/테마 전환 시 MaterialSkinManager.UpdateBackgrounds()의 덮어쓰기를 자동 방어합니다.
            SyncTopBarVersionLabels();
            lblVersion.MouseDown += (s, ev) =>
            {
                if (ev.Button == MouseButtons.Left) BeginWindowDrag();
            };
            lblVersion.BackColorChanged += TopBarLabel_ColorGuard;
            lblVersion.ForeColorChanged += TopBarLabel_ColorGuard;
            LblResetUI.BackColorChanged += TopBarLabel_ColorGuard;
            LblResetUI.ForeColorChanged += TopBarLabel_ColorGuard;
            ThemeManager.ActiveModeChanged += OnMainThemeChanged_SyncTopBar;

            // [Server Mapping] 시작 시에는 조용히 로드(검증 알림은 SERVER MAPPING 열기/파일 수정 시 표시)
            Util.LoadServerMappingCache(forceReload: false, showUiPopup: false);
            InitializeQuickSearchUI();

            // [FAV 2줄 표시 + 툴팁] 긴 서버명 2줄 중앙 정렬 및 호버 툴팁 초기화
            _favTwoLineOverlays = new[]
            {
                new QuickConnectTwoLineOverlay(BtnFav1, bottomReservedPx: 3),
                new QuickConnectTwoLineOverlay(BtnFav2, bottomReservedPx: 3),
                new QuickConnectTwoLineOverlay(BtnFav3, bottomReservedPx: 3)
            };
            _presetTwoLineOverlays = new[]
            {
                new QuickConnectTwoLineOverlay(BtnPreset1, bottomReservedPx: 3),
                new QuickConnectTwoLineOverlay(BtnPreset2, bottomReservedPx: 3)
            };
            ApplyFavoriteButtonTexts();
            RefreshPresetButtonTexts();

            // [Drag & Drop]
            _shortcutManager.BindPanel(flowLayoutPanel_DropZone);

            // [처음 사용자 UX] 주요 버튼/아이콘 및 매핑 기능 툴팁 일괄 등록
            InitializeMainTooltips();

            // [전역 단축키] 저장된 옵션 기준 단축키 등록 (기본 OFF, 충돌 시 1회 토스트 안내)
            ApplyHotkeysAndNotify();
        }

        private void InitializeMainTooltips()
        {
            if (toolTip_Question1 == null) return;

            toolTip_Question1.SetToolTip(BtnStart1, "GateOne 브라우저 실행 및 자동 로그인");
            toolTip_Question1.SetToolTip(BtnReConfig1, "수정된 설정 파일(settings.config) 다시 불러오기");
            toolTip_Question1.SetToolTip(BtnOpenConfig1, "설정 파일(settings.config) 열기");
            toolTip_Question1.SetToolTip(LblResetUI, "창 위치 및 레이아웃 기본값으로 원복");
            toolTip_Question1.SetToolTip(PicBox_Arrow, "창 크기 확장 / 축소");
            UpdateLockButtonTooltip();
            toolTip_Question1.SetToolTip(PicBox_Setting, "테마 변경");
            toolTip_Question1.SetToolTip(PicBox_Question, "도움말 / 릴리즈 노트");
            toolTip_Question1.SetToolTip(BtnDashboard, "대시보드 열기");
            toolTip_Question1.SetToolTip(BtnOption1, "환경 설정 및 매핑 파일(MAPPING) 관리");

            if (_btnManageAccounts != null)
            {
                toolTip_Question1.SetToolTip(_btnManageAccounts, "프리셋 및 서버별 전용 ID/PW 관리");
            }

            const string mappingTip = "OPTION → MAPPING 엑셀에 등록된 키워드로 빠른 서버 접속";
            toolTip_Question1.SetToolTip(TxtQuickSearch, mappingTip);
            var innerQuickSearch = TxtQuickSearch.Controls.OfType<TextBox>().FirstOrDefault();
            if (innerQuickSearch != null)
            {
                toolTip_Question1.SetToolTip(innerQuickSearch, mappingTip);
            }
            toolTip_Question1.SetToolTip(BtnQuickConnect, mappingTip);

            // [처음 사용자 UX] REFERENCE / FAVORITE 영역 및 상단 탭 툴팁
            const string refAreaTip = "참고 이미지 보관함 (OPEN IMAGES 폴더에 이미지를 넣으면 바로 확인)";
            toolTip_Question1.SetToolTip(GroupRef2, refAreaTip);
            toolTip_Question1.SetToolTip(flowLayoutPanel1, refAreaTip);

            const string favFileTip = "자주 쓰는 파일·폴더를 드래그 앤 드롭해 원클릭 바로가기로 등록";
            toolTip_Question1.SetToolTip(groupBox1, favFileTip);
            toolTip_Question1.SetToolTip(flowLayoutPanel_DropZone, favFileTip);

            toolTip_Question1.SetToolTip(GroupFav1, "자주 접속하는 서버 즐겨찾기 버튼 (OPEN CONFIG에서 설정)");
        }

        private void SystemEvents_DisplaySettingsChanged(object sender, EventArgs e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(() => SystemEvents_DisplaySettingsChanged(sender, e)));
                return;
            }

            // 디스플레이 변경 시 폼이 비정상적인 크기로 축소되는 것을 방지합니다.
            // 폼 크기가 기본 크기보다 작아지면 기본 크기(FormOriginalSize)로 강제 복원합니다.
            if (this.Width < FormOriginalSize.Width || this.Height < FormOriginalSize.Height)
            {
                this.Size = FormOriginalSize;
                // 폼 크기가 기본 상태로 돌아갔으므로 확장 토글 상태를 초기화합니다.
                changeArrow = true;
            }
            else
            {
                // 크기가 정상이면 모니터 연결/해제 시 MaterialSkin의 가장자리가 잘리는 현상을 
                // 복구하기 위해 강제로 폼 크기를 살짝 변경 후 복원합니다.
                var currentSize = this.Size;
                this.Size = new Size(currentSize.Width + 1, currentSize.Height);
                this.Size = currentSize;
            }
            this.Refresh();
        }

        private void MainUI_FormClosing(object sender, FormClosingEventArgs e)
        {
            // 1. 사용자에게 종료 여부 확인
            DialogResult result = MessageBox.Show(this,
                "Are you sure you want to exit?",
                "Confirm Exit",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            // 2. '아니요'를 선택하면 종료 이벤트 취소
            if (result == DialogResult.No)
            {
                e.Cancel = true; // 이 줄이 실행되면 폼이 닫히지 않습니다.
                return;
            }

            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
            ThemeManager.ActiveModeChanged -= OnMainThemeChanged_SyncTopBar;

            DashboardManager.OnAppClosing();
            _themeMenu?.Dispose();
            _arrowIconAnimator?.Dispose();
            _lockIconAnimator?.Dispose();
            _themeIconAnimator?.Dispose();
            _questionIconAnimator?.Dispose();
            _buttonDotSpinner?.Dispose();
            _statusBadgePulser?.Dispose();
            _dotKeyRenderer?.Dispose();
            _proportionalTabSelector?.Dispose();
            _quickConnectGauge?.Dispose();
            _quickConnectTwoLineOverlay?.Dispose();
            if (_favTwoLineOverlays != null)
            {
                foreach (var ov in _favTwoLineOverlays) ov?.Dispose();
                _favTwoLineOverlays = null;
            }
            if (_presetTwoLineOverlays != null)
            {
                foreach (var ov in _presetTwoLineOverlays) ov?.Dispose();
                _presetTwoLineOverlays = null;
            }
            _quickSearchDropdown?.Dispose();
            _shortcutManager?.Dispose();
            GlobalHotkeyManager.UnregisterAll(this.Handle);
            RdpBannerOverlayManager.Shutdown();
            // _olvBoldFont / _olvRegularFont는 OlvServerList가 완전히 Dispose된 뒤 DisposeDeferredFonts()에서 해제
            AiTrend.AiTrendService.CancelAllPreloads(); // AI 트렌드 백그라운드 프리로딩 즉시 취소 및 정리

            if (_driver != null)
            {
                ChromeDriverManager.CloseDriver(_driver);
                _driver = null;  // 드라이버 객체 해제
            }
            // 프로그램 완전 종료'
            LogMessage("프로그램 종료", Level.Info);

            // Environment.Exit(0);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private static readonly IntPtr HT_CAPTION = new IntPtr(0x0002);

        private void BeginWindowDrag()
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            ReleaseCapture();
            SendMessage(this.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, IntPtr.Zero);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            // F2: 상단 헤더(0~64px) 드래그 지원 — 고배율 DPI(125%/150%)에서도 우측 최소화/닫기 버튼 가장자리를 침범하지 않도록 우측 보호 폭을 DPI 스케일 보정
            float dpiScale = Math.Max(1f, this.DeviceDpi / 96f);
            int rightButtonGuard = (int)Math.Ceiling(78f * dpiScale);
            if (e.Button == MouseButtons.Left && e.Y <= 64 && e.X < this.ClientSize.Width - rightButtonGuard)
            {
                BeginWindowDrag();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_appSettings != null)
            {
                ApplyHotkeysAndNotify();
            }
        }

        private void ApplyHotkeysAndNotify()
        {
            if (this.IsDisposed || !this.IsHandleCreated || _appSettings == null) return;
            var failedHotkeys = GlobalHotkeyManager.ApplyHotkeys(this.Handle, _appSettings);
            if (failedHotkeys.Count > 0)
            {
                string signature = string.Join("|", failedHotkeys);
                if (!string.Equals(_lastHotkeyFailureSignature, signature, StringComparison.Ordinal))
                {
                    _lastHotkeyFailureSignature = signature;
                    ToastNotification.Show(
                        $"일부 단축키가 다른 프로그램과 충돌해 등록되지 않았습니다:\n{string.Join(", ", failedHotkeys)}",
                        "단축키 충돌",
                        ToastIcon.Warning,
                        3200);
                }
            }
            else
            {
                _lastHotkeyFailureSignature = string.Empty;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == GlobalHotkeyManager.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == GlobalHotkeyManager.HOTKEY_ID_RDP_SWITCHER)
                {
                    RdpSwitcherPopupForm.ToggleOrShow(this);
                    return;
                }
            }
            base.WndProc(ref m);
        }

        private void TopBarLabel_ColorGuard(object sender, EventArgs e)
        {
            SyncTopBarVersionLabels();
        }

        private void OnMainThemeChanged_SyncTopBar(AppThemeMode mode)
        {
            SyncTopBarVersionLabels();
            SyncOlvEmptyListStyle();
            SyncMainFormBorderColor();
            if (_favTwoLineOverlays != null)
            {
                foreach (var ov in _favTwoLineOverlays) ov?.Invalidate();
            }
            if (_presetTwoLineOverlays != null)
            {
                foreach (var ov in _presetTwoLineOverlays) ov?.Invalidate();
            }
        }

        private void SyncOlvEmptyListStyle()
        {
            if (OlvServerList == null || OlvServerList.IsDisposed) return;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            Color hintColor = isDark ? Color.FromArgb(148, 156, 168) : Color.FromArgb(120, 128, 140);

            if (OlvServerList.EmptyListMsgOverlay is BrightIdeasSoftware.TextOverlay overlay)
            {
                overlay.Font = _olvEmptyHintFont;
                overlay.TextColor = hintColor;
                overlay.BackColor = Color.Empty;
                overlay.BorderColor = Color.Empty;
                overlay.BorderWidth = 0f;
                overlay.Transparency = 255;
                overlay.InsetX = 12;
                overlay.InsetY = 12;
                overlay.Alignment = ContentAlignment.MiddleCenter;
            }
            OlvServerList.Invalidate();
        }

        private sealed class ClickThroughBorderStrip : Panel
        {
            private const int WM_NCHITTEST = 0x0084;
            private static readonly IntPtr HTTRANSPARENT = new IntPtr(-1);

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_NCHITTEST)
                {
                    m.Result = HTTRANSPARENT;
                    return;
                }
                base.WndProc(ref m);
            }
        }

        private void InitializeMainFormBorder()
        {
            if (_mainBorderStrips != null) return;
            _mainBorderStrips = new Panel[4];
            for (int i = 0; i < 4; i++)
            {
                var p = new ClickThroughBorderStrip
                {
                    TabStop = false,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                _mainBorderStrips[i] = p;
                this.Controls.Add(p);
                p.BringToFront();
            }
            this.SizeChanged += (s, e) => SyncMainFormBorderLayout();
            SyncMainFormBorderLayout();
            SyncMainFormBorderColor();
        }

        private void SyncMainFormBorderLayout()
        {
            if (_mainBorderStrips == null || this.IsDisposed) return;
            const int t = 2;
            int w = this.ClientSize.Width;
            int h = this.ClientSize.Height;
            if (w <= t * 2 || h <= t * 2) return;

            _mainBorderStrips[0].SetBounds(0, 0, w, t);         // Top
            _mainBorderStrips[1].SetBounds(0, h - t, w, t);     // Bottom
            _mainBorderStrips[2].SetBounds(0, t, t, h - t * 2); // Left
            _mainBorderStrips[3].SetBounds(w - t, t, t, h - t * 2); // Right

            for (int i = 0; i < 4; i++)
            {
                _mainBorderStrips[i].BringToFront();
            }
        }

        private static Color GetMutedMainBorderColor(AppThemeMode mode)
        {
            switch (mode)
            {
                case AppThemeMode.Nord:       return Color.FromArgb(94, 129, 172);  // Muted Frost Blue
                case AppThemeMode.Forest:     return Color.FromArgb(62, 122, 92);   // Muted Emerald Pine
                case AppThemeMode.Amber:      return Color.FromArgb(148, 110, 68);  // Muted Warm Amber
                case AppThemeMode.Cyan:       return Color.FromArgb(46, 134, 178);  // Muted Cyan
                case AppThemeMode.Violet:     return Color.FromArgb(116, 94, 182);  // Muted Violet
                case AppThemeMode.Emerald:    return Color.FromArgb(44, 146, 114);  // Muted Emerald
                case AppThemeMode.RetroPaper: return Color.FromArgb(156, 148, 130); // Muted Paper Border
                case AppThemeMode.Sage:       return Color.FromArgb(110, 148, 132); // Muted Sage
                case AppThemeMode.Light:      return Color.FromArgb(128, 146, 170); // Muted Slate Blue
                case AppThemeMode.Dark:
                default:                      return Color.FromArgb(88, 114, 142);  // Muted Steel Blue
            }
        }

        private void SyncMainFormBorderColor()
        {
            if (_mainBorderStrips == null || this.IsDisposed) return;
            Color c = GetMutedMainBorderColor(ThemeManager.ActiveMode);
            for (int i = 0; i < 4; i++)
            {
                if (_mainBorderStrips[i] != null && !_mainBorderStrips[i].IsDisposed)
                {
                    _mainBorderStrips[i].BackColor = c;
                    _mainBorderStrips[i].BringToFront();
                }
            }
        }

        private void SyncTopBarVersionLabels()
        {
            if (materialSkinManager == null || this.IsDisposed) return;

            Color barColor = materialSkinManager.ColorScheme.DarkPrimaryColor;
            Color textColor = materialSkinManager.ColorScheme.TextColor;

            if (lblVersion != null && !lblVersion.IsDisposed)
            {
                if (lblVersion.BackColor != barColor) lblVersion.BackColor = barColor;
                if (lblVersion.ForeColor != textColor) lblVersion.ForeColor = textColor;
            }
            if (LblResetUI != null && !LblResetUI.IsDisposed)
            {
                if (LblResetUI.BackColor != barColor) LblResetUI.BackColor = barColor;
                if (LblResetUI.ForeColor != textColor) LblResetUI.ForeColor = textColor;
            }
        }

        private void DisposeDeferredFonts()
        {
            _olvBoldFont?.Dispose();
            _olvBoldFont = null;
            _olvRegularFont?.Dispose();
            _olvRegularFont = null;
        }


        private void SearchTxt1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Enter)
            {
                BtnSearch1.PerformClick();
            }
        }

        private void BtnOpenImages1_Click(object sender, EventArgs e)
        {
            Util_ImageLoader.OpenReferenceImagesFolder();
        }

        private void BtnReloadImages1_Click(object sender, EventArgs e)
        {
            Util_ImageLoader.LoadReferenceImages(flowLayoutPanel1);
        }



        private async Task ExecuteConnectionAsync(string targetServer)
        {
            if (_isServerConnecting)
            {
                ToastNotification.Show($"이미 '{_connectingServerName}' 서버에 접속 중입니다. 잠시만 기다려 주세요.", "접속 진행 중", ToastIcon.Warning, 2200);
                return;
            }

            _isServerConnecting = true;
            _connectingServerName = targetServer;
            var perf = ConnectionProfiler.BeginConnect("Direct");
            string perfResult = "OK";
            try
            {
                if (HasEffectiveCredential(targetServer))
                {
                    ToastNotification.Show($"'{targetServer}' 서버로 접속을 시작합니다.", "접속 중", ToastIcon.Info, 2000);
                }
                bool ok = await ExecuteConnectionCoreAsync(targetServer);
                if (!ok) perfResult = "FAIL:ConnectCore";
            }
            catch
            {
                perfResult = "FAIL:Exception";
                throw;
            }
            finally
            {
                perf?.Complete(perfResult);
                _isServerConnecting = false;
                _connectingServerName = string.Empty;
            }
        }

        private bool HasEffectiveCredential(string targetServer)
        {
            if (ServerCredentialManager.TryGetCredential(targetServer, out string customId, out string customPw))
            {
                return !string.IsNullOrWhiteSpace(customId) && !string.IsNullOrEmpty(customPw);
            }
            return !string.IsNullOrWhiteSpace(GateID) && !string.IsNullOrEmpty(GatePW);
        }

        private async Task<bool> ExecuteConnectionCoreAsync(string targetServer)
        {
            try
            {
                var perf = ConnectionProfiler.ActiveConnectSession;
                string connectId = GateID;
                string connectPw = GatePW;
                bool isDedicated = false;
                if (ServerCredentialManager.TryGetCredential(targetServer, out string customId, out string customPw))
                {
                    connectId = customId;
                    connectPw = customPw;
                    isDedicated = true;
                    LogMessage($"[전용 계정] '{targetServer}' 서버에 등록된 전용 ID({connectId})로 접속을 시도합니다.", Level.Info);
                }
                perf?.SetTag("Cred", isDedicated ? "Dedicated" : "Preset");

                if (string.IsNullOrWhiteSpace(connectId) || string.IsNullOrEmpty(connectPw))
                {
                    MessageBox.Show(
                        this,
                        $"'{targetServer}' 서버에 접속할 ID/PW가 설정되어 있지 않습니다.\n[계정 관리]에서 기본 프리셋(A/B)을 설정하거나, 서버 우클릭 → '전용 ID/PW 설정'을 등록해 주세요.",
                        "계정 미설정",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return false;
                }

                bool success = await Task.Run(() => Util_Connect.ConnectToServer(_driver, mainHandle, managementHandle, connectId, connectPw, targetServer, OlvServerList, _appSettings.RemoveDuplicates));
                if (success)
                {
                    DashboardManager.RecordServerConnect(targetServer);
                }
                else
                {
                    ToastNotification.Show("자동 로그인 진행 중 시간 초과 또는 오류가 발생했습니다.\n로그 창을 확인해 주세요.", "로그인 실패", ToastIcon.Warning, 4000);
                }
                return success;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show($"접속 중 오류가 발생했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void TestBtn1_Click(object sender, EventArgs e)
        {

        }

        // Open Work Log
        private void BtnWorkLog1_Click(object sender, EventArgs e)
        {
            try
            {
                if (_workLogForm == null || _workLogForm.IsDisposed)
                {
                    _workLogForm = new WorkLogForm();
                    _workLogForm.StartPosition = FormStartPosition.CenterParent;
                    _workLogForm.FormClosed += (s, args) =>
                    {
                        try { _workLogForm.Dispose(); } catch { }
                        _workLogForm = null;
                    };
                    _workLogForm.Show(this); // Non-modal
                }
                else
                {
                    if (_workLogForm.WindowState == FormWindowState.Minimized)
                        _workLogForm.WindowState = FormWindowState.Normal;

                    _workLogForm.BringToFront();
                    _workLogForm.Activate();
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show(this, "업무 로그 창을 여는 중 오류가 발생했습니다.", "오류",
                  MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnAiTrend_Click(object sender, EventArgs e)
        {
            // 창이 없거나 닫혀서 메모리에서 해제된 경우 새로 생성
            if (_aiTrendForm == null || _aiTrendForm.IsDisposed)
            {
                _aiTrendForm = new GateHelper.AiTrend.AiTrendForm();
                _aiTrendForm.Show();
            }
            else
            {
                // 이미 떠 있다면 앞으로 가져오기
                _aiTrendForm.BringToFront();
            }
        }

    } // MainUI.cs END
}
