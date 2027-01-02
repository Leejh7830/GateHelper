using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GateHelper
{
    /// <summary>
    /// 하단 '?' 버튼 클릭 시 표시되는 도움말 선택 팝업 (릴리즈 노트 열기 / 최초 사용자 가이드).
    /// 커스텀 카드 렌더링(정적 폰트·브러시 캐시, 유휴 CPU 0%)과 바깥 클릭 닫기를 지원합니다.
    /// </summary>
    public sealed class HelpMenuPopupForm : Form
    {
        private static HelpMenuPopupForm _activeInstance;

        private readonly bool _isDark;
        private readonly Color _accent;
        private readonly Action _onOpenReleaseNotes;
        private readonly Action _onOpenGuide;

        private static readonly Font HeaderTitleFont = new Font("맑은 고딕", 10.5f, FontStyle.Bold);
        private static readonly Font HeaderSubFont = new Font("맑은 고딕", 8.25f, FontStyle.Regular);
        private static readonly Font CardTitleFont = new Font("맑은 고딕", 9.5f, FontStyle.Bold);
        private static readonly Font CardSubFont = new Font("맑은 고딕", 8.25f, FontStyle.Regular);
        private static readonly Font CloseBtnFont = new Font("맑은 고딕", 9.5f, FontStyle.Bold);

        private readonly Pen _outerBorderPen;
        private readonly Pen _innerBorderPen;
        private readonly Pen _headerDividerPen;

        public static void ShowPopup(Form owner, bool isDark, Color accent, Action onOpenReleaseNotes, Action onOpenGuide)
        {
            if (_activeInstance != null && !_activeInstance.IsDisposed && _activeInstance.Visible)
            {
                _activeInstance.Close();
                _activeInstance = null;
                return;
            }

            _activeInstance = new HelpMenuPopupForm(owner, isDark, accent, onOpenReleaseNotes, onOpenGuide);
            _activeInstance.FormClosed += (s, e) => { _activeInstance = null; };
            _activeInstance.Show(owner);
            _activeInstance.Activate();
        }

        private HelpMenuPopupForm(Form owner, bool isDark, Color accent, Action onOpenReleaseNotes, Action onOpenGuide)
        {
            _isDark = isDark;
            _accent = accent;
            _onOpenReleaseNotes = onOpenReleaseNotes;
            _onOpenGuide = onOpenGuide;

            _outerBorderPen = new Pen(Color.FromArgb(isDark ? 95 : 120, accent.R, accent.G, accent.B), 2.5f);
            _innerBorderPen = new Pen(accent, 1.2f);
            _headerDividerPen = new Pen(isDark ? Color.FromArgb(46, 58, 76) : Color.FromArgb(215, 224, 236), 1f);

            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.DoubleBuffered = true;
            this.ClientSize = new Size(368, 220);
            this.BackColor = isDark ? Color.FromArgb(16, 21, 31) : Color.FromArgb(248, 250, 253);

            PositionNearOwner(owner);
            BuildLayout();

            this.Shown += (s, e) => { this.ActiveControl = null; };

            this.Deactivate += (s, e) =>
            {
                if (!this.IsDisposed) this.Close();
            };
        }

        private void PositionNearOwner(Form owner)
        {
            Rectangle area = owner != null && !owner.IsDisposed
                ? Screen.FromControl(owner).WorkingArea
                : Screen.FromPoint(Cursor.Position).WorkingArea;

            int x, y;
            if (owner != null && !owner.IsDisposed)
            {
                x = owner.Left + (owner.Width - this.Width) / 2;
                y = owner.Top + (owner.Height - this.Height) / 2;
            }
            else
            {
                x = area.Left + (area.Width - this.Width) / 2;
                y = area.Top + (area.Height - this.Height) / 2;
            }

            x = Math.Max(area.Left + 8, Math.Min(area.Right - this.Width - 8, x));
            y = Math.Max(area.Top + 8, Math.Min(area.Bottom - this.Height - 8, y));
            this.Location = new Point(x, y);
        }

        private void BuildLayout()
        {
            Color titleColor = _isDark ? Color.FromArgb(240, 246, 252) : Color.FromArgb(20, 30, 48);
            Color subColor = _isDark ? Color.FromArgb(148, 163, 184) : Color.FromArgb(100, 116, 139);

            var lblTitle = new Label
            {
                Text = "도움말 & 가이드",
                UseMnemonic = false,
                Font = HeaderTitleFont,
                ForeColor = _accent,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(16, 12, 280, 22),
                TextAlign = ContentAlignment.MiddleLeft
            };
            this.Controls.Add(lblTitle);

            var lblSub = new Label
            {
                Text = "원하시는 항목을 선택하세요",
                Font = HeaderSubFont,
                ForeColor = subColor,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(16, 34, 310, 18),
                TextAlign = ContentAlignment.MiddleLeft
            };
            this.Controls.Add(lblSub);

            var btnClose = new Label
            {
                Text = "✕",
                Font = CloseBtnFont,
                ForeColor = subColor,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(this.ClientSize.Width - 36, 10, 26, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            btnClose.MouseEnter += (s, e) => btnClose.ForeColor = titleColor;
            btnClose.MouseLeave += (s, e) => btnClose.ForeColor = subColor;
            btnClose.Click += (s, e) => this.Close();
            this.Controls.Add(btnClose);

            var cardRelease = new HelpOptionCard(
                badgeSymbol: "≡",
                title: "릴리즈 노트 열기",
                subtitle: "버전별 업데이트 변경 이력을 확인합니다.",
                isDark: _isDark,
                accent: _isDark ? Color.FromArgb(148, 163, 184) : Color.FromArgb(71, 85, 105),
                highlighted: false)
            {
                Bounds = new Rectangle(14, 68, this.ClientSize.Width - 28, 64)
            };
            cardRelease.Click += (s, e) => SelectReleaseNotes();
            this.Controls.Add(cardRelease);

            var cardGuide = new HelpOptionCard(
                badgeSymbol: "▶",
                title: "최초 사용자 가이드 (초기 설정)",
                subtitle: "Driver 설치 · Config 작성 · 서버 접속 안내",
                isDark: _isDark,
                accent: _accent,
                highlighted: false)
            {
                Bounds = new Rectangle(14, 142, this.ClientSize.Width - 28, 64)
            };
            cardGuide.Click += (s, e) => SelectFirstUserGuide();
            this.Controls.Add(cardGuide);
        }

        private void SelectReleaseNotes()
        {
            this.Close();
            _onOpenReleaseNotes?.Invoke();
        }

        private void SelectFirstUserGuide()
        {
            this.Close();
            _onOpenGuide?.Invoke();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.DrawLine(_headerDividerPen, 14, 57, this.ClientSize.Width - 14, 57);
            e.Graphics.DrawRectangle(_outerBorderPen, 1, 1, this.ClientSize.Width - 3, this.ClientSize.Height - 3);
            e.Graphics.DrawRectangle(_innerBorderPen, 0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _outerBorderPen?.Dispose();
                _innerBorderPen?.Dispose();
                _headerDividerPen?.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class HelpOptionCard : Control
        {
            private readonly string _badgeSymbol;
            private readonly string _title;
            private readonly string _subtitle;
            private readonly Color _accent;
            private readonly bool _highlighted;
            private bool _hovered;

            private static readonly Font BadgeFont = new Font("맑은 고딕", 12f, FontStyle.Bold);
            private static readonly Font ChevronFont = new Font("맑은 고딕", 13f, FontStyle.Bold);

            private readonly SolidBrush _idleBgBrush;
            private readonly SolidBrush _hoverBgBrush;
            private readonly Pen _idleBorderPen;
            private readonly Pen _hoverBorderPen;
            private readonly SolidBrush _badgeBgBrush;
            private readonly SolidBrush _accentBarBrush;
            private readonly Color _titleColor;
            private readonly Color _subColor;

            public HelpOptionCard(string badgeSymbol, string title, string subtitle, bool isDark, Color accent, bool highlighted)
            {
                _badgeSymbol = badgeSymbol;
                _title = title;
                _subtitle = subtitle;
                _accent = accent;
                _highlighted = highlighted;

                Color idleBg = isDark
                    ? (highlighted ? Color.FromArgb(18, 38, 52) : Color.FromArgb(24, 31, 44))
                    : (highlighted ? Color.FromArgb(238, 248, 255) : Color.FromArgb(241, 245, 249));
                Color hoverBg = isDark
                    ? (highlighted ? Color.FromArgb(24, 52, 68) : Color.FromArgb(34, 44, 62))
                    : (highlighted ? Color.FromArgb(224, 242, 254) : Color.FromArgb(232, 238, 246));
                Color idleBorder = highlighted
                    ? Color.FromArgb(isDark ? 160 : 190, accent.R, accent.G, accent.B)
                    : (isDark ? Color.FromArgb(52, 66, 86) : Color.FromArgb(203, 213, 225));

                _idleBgBrush = new SolidBrush(idleBg);
                _hoverBgBrush = new SolidBrush(hoverBg);
                _idleBorderPen = new Pen(idleBorder, 1.1f);
                _hoverBorderPen = new Pen(accent, 1.6f);
                _badgeBgBrush = new SolidBrush(Color.FromArgb(isDark ? 36 : 28, accent.R, accent.G, accent.B));
                _accentBarBrush = new SolidBrush(accent);
                _titleColor = highlighted
                    ? (isDark ? accent : Color.FromArgb(14, 116, 144))
                    : (isDark ? Color.FromArgb(240, 246, 252) : Color.FromArgb(15, 23, 42));
                _subColor = isDark ? Color.FromArgb(165, 180, 200) : Color.FromArgb(71, 85, 105);

                this.DoubleBuffered = true;
                this.Cursor = Cursors.Hand;
                this.TabStop = false;
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _hovered = true;
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _hovered = false;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                g.FillRectangle(_hovered ? _hoverBgBrush : _idleBgBrush, rect);
                g.DrawRectangle(_hovered ? _hoverBorderPen : _idleBorderPen, rect);

                // 좌측 포인트 바
                if (_highlighted || _hovered)
                {
                    g.FillRectangle(_accentBarBrush, 0, 0, 3, this.Height);
                }

                // 좌측 아이콘 원형 배지
                Rectangle badgeRect = new Rectangle(12, (this.Height - 36) / 2, 36, 36);
                g.FillEllipse(_badgeBgBrush, badgeRect);
                TextRenderer.DrawText(g, _badgeSymbol, BadgeFont, badgeRect, _accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                Rectangle titleRect = new Rectangle(58, 12, this.Width - 84, 20);
                Rectangle subRect = new Rectangle(58, 34, this.Width - 84, 18);
                Rectangle chevRect = new Rectangle(this.Width - 26, 0, 20, this.Height);

                TextRenderer.DrawText(g, _title, CardTitleFont, titleRect, _titleColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, _subtitle, CardSubFont, subRect, _subColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, "›", ChevronFont, chevRect, _hovered ? _accent : _subColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _idleBgBrush?.Dispose();
                    _hoverBgBrush?.Dispose();
                    _idleBorderPen?.Dispose();
                    _hoverBorderPen?.Dispose();
                    _badgeBgBrush?.Dispose();
                    _accentBarBrush?.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }

    /// <summary>
    /// 프로그램 내 슬라이드형 최초 사용자 가이드 (ChromeDriver 수동 설치 3단계 한정).
    /// - 네트워크 조회·자동 다운로드 0 (로컬 Chrome/Driver 버전 자동 비교 + 드라이버 폴더 열기 보조)
    /// - 내장 리소스(PNG 3장, 약 152KB) 사용, 사진 로드 실패 시에도 텍스트 설명만으로 정상 동작
    /// </summary>
    public sealed class FirstUserGuideForm : Form
    {
        private const string OfficialDriverDownloadUrl = "https://googlechromelabs.github.io/chrome-for-testing/";
        private const string LegacyDriverArchiveUrl = "https://chromedriver.storage.googleapis.com/index.html";
        private static FirstUserGuideForm _activeInstance;

        private sealed class GuideSlide
        {
            public string StepBadge;
            public string Title;
            public string Description;
            public string ResourceName;
            public string SecondaryResourceName;
            public string FallbackText;
        }

        private const int DriverSlideCount = 3;
        private const int ConfigSlideCount = 2;
        private const int ConnectSlideStart = DriverSlideCount + ConfigSlideCount;

        private static readonly GuideSlide[] Slides =
        {
            new GuideSlide
            {
                StepBadge = "STEP 1 / 3",
                Title = "설치된 Chrome 버전 확인 및 드라이버 다운로드",
                Description = "상단의 [내 버전 바로 받기] 버튼으로 내 Chrome 버전에 맞는 chromedriver(.zip)를 바로 받을 수 있습니다.\n오류 화면이 뜨면 Chrome을 최신 업데이트하거나 상단 공식 주소를 클릭해 앞자리 버전과 같은 드라이버를 받아 주세요.",
                ResourceName = "GateHelper.Resources.Guide.guide_step_1.png",
                FallbackText = "[안내 이미지 없음]\n상단 [내 버전 바로 받기]로 내 Chrome 버전 chromedriver(.zip) 다운로드 (오류 시 공식 주소 이용)"
            },
            new GuideSlide
            {
                StepBadge = "STEP 2 / 3",
                Title = "압축 해제 후 ChromeDriver 실행 및 버전 확인 (cmd 창)",
                Description = "받은 .zip 압축을 풀어 안의 chromedriver.exe를 실행하고, 콘솔 창의 버전이 Chrome 앞자리와 같은지 확인하세요.\n버전을 확인한 뒤에는 cmd 창을 닫아 주세요.",
                ResourceName = "GateHelper.Resources.Guide.guide_step_2.png",
                FallbackText = "[안내 이미지 없음]\n.zip 압축 해제 → chromedriver.exe 실행 → 'Starting ChromeDriver 1xx.0.xxxx.xx' 버전이 Chrome과 일치하는지 확인"
            },
            new GuideSlide
            {
                StepBadge = "STEP 3 / 3",
                Title = "GateHelper.exe와 같은 폴더에 배치",
                Description = "상단의 [드라이버 폴더 열기]를 눌러 GateHelper.exe 옆에 압축 푼 chromedriver.exe 파일만 붙여넣으세요.\n붙여넣은 뒤 [새로고침]을 누르면 버전 일치 여부를 바로 확인할 수 있습니다.",
                ResourceName = "GateHelper.Resources.Guide.guide_step_3.png",
                FallbackText = "[안내 이미지 없음]\nGateHelper.exe가 있는 폴더에 압축 푼 chromedriver.exe 파일만 나란히 붙여넣으면 즉시 인식됩니다."
            },
            new GuideSlide
            {
                StepBadge = "STEP 1 / 2",
                Title = "메인 화면에서 Config 열기 (OPEN CONFIG / RE CONFIG)",
                Description = "메인 화면 상단의 [OPEN CONFIG] 버튼 또는 가이드 상단의 [Config 열기]로 settings.config를 열 수 있습니다.\n항목을 입력·저장한 뒤에는 메인 화면의 [RE CONFIG] 버튼을 눌러 변경 사항을 반영해 주세요.",
                ResourceName = "GateHelper.Resources.Guide.guide_step_4.png",
                FallbackText = "[안내 이미지 없음]\n메인 화면 상단 [OPEN CONFIG] 또는 가이드 상단 [Config 열기]로 settings.config 열기 → 저장 후 [RE CONFIG] 클릭"
            },
            new GuideSlide
            {
                StepBadge = "STEP 2 / 2",
                Title = "settings.config 필수·선택 항목 작성 (예시 기준)",
                Description = "필수: GateOneURL(접속 주소), GateUserID, GateUserPW, ChromePath(기본값 유지 가능)를 예시처럼 입력·저장하세요.\n선택: EnportalURL(필수 아님), Favorite1~3, Management 항목은 필요할 때만 입력하면 됩니다.",
                ResourceName = "GateHelper.Resources.Guide.guide_step_5.png",
                FallbackText = "[안내 이미지 없음]\n필수 항목: GateOneURL, GateUserID, GateUserPW, ChromePath\n선택 항목: EnportalURL(필수 아님), Favorite1~3, ManagementUrl/ID/PW"
            },
            new GuideSlide
            {
                StepBadge = "STEP 1 / 2",
                Title = "메인 화면 서버 검색 · 선택 접속 & 즐겨찾기(FAV)",
                Description = "1. 검색 : 서버명·IP를 입력하고 [SEARCH]를 눌러 웹에서 검색합니다.\n2. 서버 선택 및 접속 : [SERVER LIST]로 현재 화면의 서버 목록을 가져와 선택 후 [CONNECT]로 접속합니다.\n3. 즐겨찾기(FAV) : settings.config에 Favorite1~3 값을 입력해 두면 [FAV1~3] 버튼으로 바로 접속합니다.",
                ResourceName = "GateHelper.Resources.Guide.guide_step_6.png",
                FallbackText = "[안내 이미지 없음]\n1. 검색 : 서버명·IP 입력 후 [SEARCH]로 검색\n2. 서버 선택 및 접속 : [SERVER LIST]로 현재 화면의 서버 목록을 가져와 선택 후 [CONNECT]로 접속\n3. 즐겨찾기(FAV) : settings.config에 Favorite1~3 입력 후 [FAV1~3] 버튼으로 바로 접속"
            },
            new GuideSlide
            {
                StepBadge = "STEP 2 / 2",
                Title = "HISTORY(접속 이력) 더블클릭 바로 접속 & 옵션 설정",
                Description = "1. HISTORY 접속 : [HISTORY] 탭의 서버를 더블클릭하면 바로 접속됩니다. (우클릭: 즐겨찾기·전용 계정·삭제)\n2. 옵션 확인 : [Option] 창의 [Server List Click Connect]가 체크되어 있어야 더블클릭 바로 접속이 동작합니다.",
                ResourceName = "GateHelper.Resources.Guide.guide_step_7.png",
                SecondaryResourceName = "GateHelper.Resources.Guide.guide_step_8.png",
                FallbackText = "[안내 이미지 없음]\n1. [HISTORY] 탭의 접속 이력 목록에서 원하는 서버를 더블클릭하면 바로 접속됩니다. (우클릭: 즐겨찾기·전용 계정·삭제)\n2. [Option] → [Server List Click Connect] 체크 시 더블클릭 즉시 접속 동작 (해제 시 선택만 수행)"
            }
        };

        private static readonly Font HeaderFont = new Font("맑은 고딕", 11f, FontStyle.Bold);
        private static readonly Font CounterFont = new Font("맑은 고딕", 9f, FontStyle.Bold);
        private static readonly Font StatusFont = new Font("맑은 고딕", 8.75f, FontStyle.Regular);
        private static readonly Font StatusBoldFont = new Font("맑은 고딕", 8.75f, FontStyle.Bold);
        private static readonly Font StepBadgeFont = new Font("맑은 고딕", 8.5f, FontStyle.Bold);
        private static readonly Font SlideTitleFont = new Font("맑은 고딕", 11.5f, FontStyle.Bold);
        private static readonly Font SlideDescFont = new Font("맑은 고딕", 9.5f, FontStyle.Regular);
        private static readonly Font FallbackFont = new Font("맑은 고딕", 9.5f, FontStyle.Regular);
        private static readonly Font NavBtnFont = new Font("맑은 고딕", 9.25f, FontStyle.Bold);

        private readonly bool _isDark;
        private readonly Color _accent;
        private readonly Func<bool> _onOpenConfig;
        private readonly Pen _borderPen;
        private readonly Pen _cardBorderPen;
        private readonly Bitmap[] _loadedBitmaps = new Bitmap[Slides.Length];
        private readonly Bitmap[] _loadedSecondBitmaps = new Bitmap[Slides.Length];

        private int _currentIndex;
        private int _diagGeneration;
        private bool _driverReady;
        private bool _configReady;
        private bool _dragging;
        private Point _dragStart;

        private Label _lblCounter;
        private Label _lblProgressSummary;
        private Label _lblProgDriverBadge;
        private Label _lblProgConfigBadge;
        private Button _btnTabDriver;
        private Button _btnTabConfig;
        private Button _btnTabConnect;
        private Label _lblStatusText;
        private Panel _driverStatusPanel;
        private Panel _downloadPanel;
        private Panel _configPanel;
        private Panel _slideCard;
        private Label _lblConfigStatusText;
        private Label _lblStepBadge;
        private Label _lblSlideTitle;
        private Label _lblSlideDesc;
        private Panel _imgFrame;
        private PictureBox _picSlide;
        private PictureBox _picSlideSecond;
        private Label _lblImageFallback;
        private Button _btnPrev;
        private Button _btnNext;
        private Button _btnCopyUrl;
        private Button _btnDirectDownload;
        private ToolTip _toolTip;
        private string _directDownloadUrl;
        private Button[] _stepButtons;

        public static void ShowOrActivate(Form owner, bool isDark, Color accent, Func<bool> onOpenConfig = null)
        {
            if (_activeInstance != null && !_activeInstance.IsDisposed)
            {
                if (_activeInstance.WindowState == FormWindowState.Minimized)
                    _activeInstance.WindowState = FormWindowState.Normal;
                _activeInstance.Activate();
                return;
            }

            _activeInstance = new FirstUserGuideForm(isDark, accent, onOpenConfig);
            _activeInstance.FormClosed += (s, e) => { _activeInstance = null; };
            _activeInstance.Show(owner);
            _activeInstance.Activate();
        }

        private FirstUserGuideForm(bool isDark, Color accent, Func<bool> onOpenConfig)
        {
            _isDark = isDark;
            _accent = accent;
            _onOpenConfig = onOpenConfig;
            _borderPen = new Pen(accent, 1.5f);
            _cardBorderPen = new Pen(isDark ? Color.FromArgb(46, 58, 76) : Color.FromArgb(203, 213, 225), 1f);
            _toolTip = new ToolTip { InitialDelay = 250, AutoPopDelay = 8000, ShowAlways = true };

            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ShowInTaskbar = false;
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.ClientSize = new Size(760, 708);
            this.BackColor = isDark ? Color.FromArgb(15, 20, 30) : Color.FromArgb(248, 250, 253);

            BuildUi();
            RenderSlide(0);
            RefreshDiagnosticsAsync();

            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) this.Close();
                else if (e.KeyCode == Keys.Left && _currentIndex > 0) RenderSlide(_currentIndex - 1);
                else if (e.KeyCode == Keys.Right && _currentIndex < Slides.Length - 1) RenderSlide(_currentIndex + 1);
            };
        }

        private void BuildUi()
        {
            Color surfaceBg = _isDark ? Color.FromArgb(21, 28, 41) : Color.White;
            Color imageBg = _isDark ? Color.FromArgb(11, 15, 23) : Color.FromArgb(241, 245, 249);
            Color fgMain = _isDark ? Color.FromArgb(238, 244, 252) : Color.FromArgb(15, 23, 42);
            Color fgMuted = _isDark ? Color.FromArgb(156, 172, 194) : Color.FromArgb(71, 85, 105);
            Color borderSub = _isDark ? Color.FromArgb(52, 66, 86) : Color.FromArgb(203, 213, 225);

            // 1. 상단 드래그 헤더
            var headerPanel = new Panel
            {
                Bounds = new Rectangle(1, 1, this.ClientSize.Width - 2, 44),
                BackColor = _isDark ? Color.FromArgb(20, 27, 40) : Color.FromArgb(238, 244, 250)
            };
            AttachDragHandlers(headerPanel);
            this.Controls.Add(headerPanel);

            var lblHeader = new Label
            {
                Text = "최초 사용자 가이드 — Driver · Config · 서버 접속",
                Font = HeaderFont,
                ForeColor = _accent,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(16, 8, 520, 28),
                TextAlign = ContentAlignment.MiddleLeft
            };
            AttachDragHandlers(lblHeader);
            headerPanel.Controls.Add(lblHeader);

            _lblCounter = new Label
            {
                Text = "1 / 3",
                Font = CounterFont,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(this.ClientSize.Width - 110, 10, 62, 24),
                TextAlign = ContentAlignment.MiddleRight
            };
            headerPanel.Controls.Add(_lblCounter);

            var btnClose = new Label
            {
                Text = "✕",
                Font = HeaderFont,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(this.ClientSize.Width - 40, 8, 28, 28),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            btnClose.MouseEnter += (s, e) => btnClose.ForeColor = fgMain;
            btnClose.MouseLeave += (s, e) => btnClose.ForeColor = fgMuted;
            btnClose.Click += (s, e) => this.Close();
            headerPanel.Controls.Add(btnClose);

            // 1-1. 최상단 상시 진척도 배너 (Driver · Config 현재 상태 한눈에 표시, 클릭 시 해당 챕터 이동)
            var progressPanel = new Panel
            {
                Bounds = new Rectangle(16, 52, this.ClientSize.Width - 32, 36),
                BackColor = _isDark ? Color.FromArgb(18, 25, 38) : Color.FromArgb(241, 245, 249)
            };
            progressPanel.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(_cardBorderPen, 0, 0, progressPanel.Width - 1, progressPanel.Height - 1);
            };
            this.Controls.Add(progressPanel);

            _lblProgressSummary = new Label
            {
                Text = "진행 현황  확인 중...",
                Font = StatusBoldFont,
                ForeColor = fgMain,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(12, 6, 142, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            progressPanel.Controls.Add(_lblProgressSummary);

            var lblProgDriverCaption = new Label
            {
                Text = "1. Driver:",
                Font = StatusBoldFont,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(160, 6, 62, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            progressPanel.Controls.Add(lblProgDriverCaption);

            _lblProgDriverBadge = new Label
            {
                Text = "확인 중",
                Font = StatusBoldFont,
                ForeColor = fgMuted,
                BackColor = _isDark ? Color.FromArgb(36, 45, 62) : Color.FromArgb(226, 232, 240),
                AutoSize = false,
                Bounds = new Rectangle(224, 6, 108, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            _lblProgDriverBadge.Click += (s, e) => RenderSlide(0);
            _toolTip.SetToolTip(_lblProgDriverBadge, "클릭하면 1. ChromeDriver 설치 안내로 이동합니다.");
            progressPanel.Controls.Add(_lblProgDriverBadge);

            var lblProgConfigCaption = new Label
            {
                Text = "2. Config:",
                Font = StatusBoldFont,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(346, 6, 66, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            progressPanel.Controls.Add(lblProgConfigCaption);

            _lblProgConfigBadge = new Label
            {
                Text = "확인 중",
                Font = StatusBoldFont,
                ForeColor = fgMuted,
                BackColor = _isDark ? Color.FromArgb(36, 45, 62) : Color.FromArgb(226, 232, 240),
                AutoSize = false,
                Bounds = new Rectangle(414, 6, 108, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            _lblProgConfigBadge.Click += (s, e) => RenderSlide(DriverSlideCount);
            _toolTip.SetToolTip(_lblProgConfigBadge, "클릭하면 2. Config 설정 안내로 이동합니다.");
            progressPanel.Controls.Add(_lblProgConfigBadge);

            var btnRefresh = CreateFlatButton("새로고침", new Rectangle(progressPanel.Width - 84, 5, 74, 26),
                _isDark ? Color.FromArgb(30, 39, 54) : Color.White, fgMain, borderSub);
            btnRefresh.Click += (s, e) => RefreshDiagnosticsAsync();
            _toolTip.SetToolTip(btnRefresh, "로컬 ChromeDriver 및 settings.config 상태를 다시 확인합니다.");
            progressPanel.Controls.Add(btnRefresh);

            // 1-2. 상단 PPT 목차 탭 (1. ChromeDriver 설치 / 2. Config 설정 / 3. 서버 접속)
            int usableTabW = this.ClientSize.Width - 32;
            int tabW = (usableTabW - 16) / 3;
            int lastTabW = usableTabW - (tabW * 2) - 16;

            _btnTabDriver = CreateFlatButton("1. ChromeDriver 설치 (3단계)", new Rectangle(16, 96, tabW, 32),
                surfaceBg, fgMuted, borderSub);
            _btnTabDriver.Click += (s, e) => RenderSlide(0);
            this.Controls.Add(_btnTabDriver);

            _btnTabConfig = CreateFlatButton("2. Config 설정 (2단계)", new Rectangle(16 + tabW + 8, 96, tabW, 32),
                surfaceBg, fgMuted, borderSub);
            _btnTabConfig.Click += (s, e) => RenderSlide(DriverSlideCount);
            this.Controls.Add(_btnTabConfig);

            _btnTabConnect = CreateFlatButton("3. 서버 접속 (2단계)", new Rectangle(16 + (tabW + 8) * 2, 96, lastTabW, 32),
                surfaceBg, fgMuted, borderSub);
            _btnTabConnect.Click += (s, e) => RenderSlide(ConnectSlideStart);
            this.Controls.Add(_btnTabConnect);

            // 2. 자동 진단 상세 바 (Driver 챕터 전용, 네트워크 호출 0, 실패 시 조용히 텍스트 폴백)
            _driverStatusPanel = new Panel
            {
                Bounds = new Rectangle(16, 136, this.ClientSize.Width - 32, 36),
                BackColor = surfaceBg
            };
            _driverStatusPanel.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(_cardBorderPen, 0, 0, _driverStatusPanel.Width - 1, _driverStatusPanel.Height - 1);
            };
            this.Controls.Add(_driverStatusPanel);

            _lblStatusText = new Label
            {
                Text = "로컬 Chrome · ChromeDriver 버전 확인 중...",
                Font = StatusFont,
                ForeColor = fgMain,
                BackColor = Color.Transparent,
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(12, 6, 560, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _driverStatusPanel.Controls.Add(_lblStatusText);

            var btnOpenFolder = CreateFlatButton("드라이버 폴더 열기", new Rectangle(_driverStatusPanel.Width - 142, 5, 132, 26),
                Color.FromArgb(_isDark ? 36 : 24, _accent.R, _accent.G, _accent.B),
                _isDark ? _accent : Color.FromArgb(14, 116, 144), _accent);
            btnOpenFolder.Click += (s, e) => OpenDriverFolder();
            _driverStatusPanel.Controls.Add(btnOpenFolder);

            // 2-2. 공식 버전별 ChromeDriver 다운로드 주소 바 (STEP 1~3 표시, 클릭 시에만 브라우저 열기/복사, 자동 조회 0)
            _downloadPanel = new Panel
            {
                Bounds = new Rectangle(16, 178, this.ClientSize.Width - 32, 36),
                BackColor = surfaceBg
            };
            _downloadPanel.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(_cardBorderPen, 0, 0, _downloadPanel.Width - 1, _downloadPanel.Height - 1);
            };
            this.Controls.Add(_downloadPanel);

            var lblDownloadCaption = new Label
            {
                Text = "공식 주소:",
                Font = StatusBoldFont,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(12, 6, 68, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _downloadPanel.Controls.Add(lblDownloadCaption);

            Color linkColor = _isDark ? _accent : Color.FromArgb(14, 116, 144);
            var lnkDownloadUrl = new LinkLabel
            {
                Text = OfficialDriverDownloadUrl,
                Font = StatusFont,
                LinkColor = linkColor,
                ActiveLinkColor = fgMain,
                VisitedLinkColor = linkColor,
                BackColor = Color.Transparent,
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(82, 6, 396, 24),
                TextAlign = ContentAlignment.MiddleLeft,
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            lnkDownloadUrl.LinkClicked += (s, e) => OpenDownloadPage();
            _toolTip.SetToolTip(lnkDownloadUrl, "공식 ChromeDriver 다운로드 페이지 열기 (바로 받기 오류 또는 Chrome 미감지 시 이용)");
            _downloadPanel.Controls.Add(lnkDownloadUrl);

            _btnCopyUrl = CreateFlatButton("주소 복사", new Rectangle(_downloadPanel.Width - 234, 5, 86, 26),
                _isDark ? Color.FromArgb(30, 39, 54) : Color.FromArgb(241, 245, 249), fgMain, borderSub);
            _btnCopyUrl.Click += (s, e) => CopyDownloadUrl();
            _toolTip.SetToolTip(_btnCopyUrl, "공식 사이트 주소를 클립보드에 복사합니다.");
            _downloadPanel.Controls.Add(_btnCopyUrl);

            _btnDirectDownload = CreateFlatButton("내 버전 바로 받기", new Rectangle(_downloadPanel.Width - 142, 5, 132, 26),
                _isDark ? Color.FromArgb(30, 39, 54) : Color.FromArgb(241, 245, 249), fgMuted, borderSub);
            _btnDirectDownload.Enabled = false;
            _btnDirectDownload.Click += (s, e) => OpenDirectDownloadUrl();
            _toolTip.SetToolTip(_btnDirectDownload, "설치된 Chrome 버전을 확인하는 중입니다...");
            _downloadPanel.Controls.Add(_btnDirectDownload);

            // 2-3. settings.config 상태 & 바로열기 바 (Config 챕터 전용, 로컬 전용·값 비노출)
            _configPanel = new Panel
            {
                Bounds = new Rectangle(16, 136, this.ClientSize.Width - 32, 36),
                BackColor = surfaceBg,
                Visible = false
            };
            _configPanel.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(_cardBorderPen, 0, 0, _configPanel.Width - 1, _configPanel.Height - 1);
            };
            this.Controls.Add(_configPanel);

            _lblConfigStatusText = new Label
            {
                Text = "settings.config 상태 확인 중...",
                Font = StatusFont,
                ForeColor = fgMain,
                BackColor = Color.Transparent,
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(12, 6, 560, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _configPanel.Controls.Add(_lblConfigStatusText);

            var btnOpenConfig = CreateFlatButton("Config 열기", new Rectangle(_configPanel.Width - 142, 5, 132, 26),
                Color.FromArgb(_isDark ? 36 : 24, _accent.R, _accent.G, _accent.B),
                linkColor, _accent);
            btnOpenConfig.Click += (s, e) => OpenConfigFileQuietly();
            _toolTip.SetToolTip(btnOpenConfig, "메인 화면의 [OPEN CONFIG]와 동일하게 settings.config를 바로 엽니다.");
            _configPanel.Controls.Add(btnOpenConfig);

            // 3. 슬라이드 본문 카드
            _slideCard = new Panel
            {
                Bounds = new Rectangle(16, 222, this.ClientSize.Width - 32, 432),
                BackColor = surfaceBg
            };
            _slideCard.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(_cardBorderPen, 0, 0, _slideCard.Width - 1, _slideCard.Height - 1);
            };
            this.Controls.Add(_slideCard);

            _lblStepBadge = new Label
            {
                Font = StepBadgeFont,
                ForeColor = _isDark ? _accent : Color.FromArgb(14, 116, 144),
                BackColor = Color.FromArgb(_isDark ? 34 : 26, _accent.R, _accent.G, _accent.B),
                AutoSize = false,
                Bounds = new Rectangle(16, 14, 86, 22),
                TextAlign = ContentAlignment.MiddleCenter
            };
            _slideCard.Controls.Add(_lblStepBadge);

            _lblSlideTitle = new Label
            {
                Font = SlideTitleFont,
                ForeColor = fgMain,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(112, 12, _slideCard.Width - 128, 26),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _slideCard.Controls.Add(_lblSlideTitle);

            _lblSlideDesc = new Label
            {
                Font = SlideDescFont,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(16, 44, _slideCard.Width - 32, 42),
                TextAlign = ContentAlignment.TopLeft
            };
            _slideCard.Controls.Add(_lblSlideDesc);

            _imgFrame = new Panel
            {
                Bounds = new Rectangle(16, 92, _slideCard.Width - 32, 324),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = imageBg,
                Padding = new Padding(6)
            };
            _imgFrame.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(_cardBorderPen, 0, 0, _imgFrame.Width - 1, _imgFrame.Height - 1);
            };
            _slideCard.Controls.Add(_imgFrame);

            _picSlide = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };
            _imgFrame.Controls.Add(_picSlide);

            _picSlideSecond = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Visible = false
            };
            _imgFrame.Controls.Add(_picSlideSecond);

            _lblImageFallback = new Label
            {
                Dock = DockStyle.Fill,
                Font = FallbackFont,
                ForeColor = fgMuted,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };
            _imgFrame.Controls.Add(_lblImageFallback);

            // 4. 하단 내비게이션 바 (현재 목차의 스텝 버튼만 표시)
            _stepButtons = new Button[Slides.Length];
            for (int i = 0; i < Slides.Length; i++)
            {
                int stepIdx = i;
                int localStep = GetLocalStepNumber(i);
                var stepBtn = CreateFlatButton($"STEP {localStep}", new Rectangle(16 + (localStep - 1) * 74, 664, 66, 32),
                    surfaceBg, fgMuted, borderSub);
                stepBtn.Click += (s, e) => RenderSlide(stepIdx);
                _stepButtons[i] = stepBtn;
                this.Controls.Add(stepBtn);
            }

            _btnPrev = CreateFlatButton("◀ 이전", new Rectangle(this.ClientSize.Width - 230, 664, 104, 32),
                surfaceBg, fgMain, borderSub);
            _btnPrev.Click += (s, e) =>
            {
                if (_currentIndex > 0) RenderSlide(_currentIndex - 1);
            };
            this.Controls.Add(_btnPrev);

            _btnNext = CreateFlatButton("다음 ▶", new Rectangle(this.ClientSize.Width - 120, 664, 104, 32),
                Color.FromArgb(_isDark ? 42 : 30, _accent.R, _accent.G, _accent.B),
                _isDark ? _accent : Color.FromArgb(14, 116, 144), _accent);
            _btnNext.Click += (s, e) =>
            {
                if (_currentIndex < Slides.Length - 1) RenderSlide(_currentIndex + 1);
                else this.Close();
            };
            this.Controls.Add(_btnNext);
        }

        private Button CreateFlatButton(string text, Rectangle bounds, Color backColor, Color foreColor, Color borderColor)
        {
            var btn = new Button
            {
                Text = text,
                Bounds = bounds,
                FlatStyle = FlatStyle.Flat,
                Font = NavBtnFont,
                BackColor = backColor,
                ForeColor = foreColor,
                Cursor = Cursors.Hand,
                Padding = Padding.Empty,
                TextAlign = ContentAlignment.MiddleCenter
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = borderColor;
            return btn;
        }

        private void AttachDragHandlers(Control ctrl)
        {
            ctrl.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    _dragging = true;
                    _dragStart = Cursor.Position;
                }
            };
            ctrl.MouseMove += (s, e) =>
            {
                if (_dragging)
                {
                    Point cur = Cursor.Position;
                    this.Location = new Point(this.Left + (cur.X - _dragStart.X), this.Top + (cur.Y - _dragStart.Y));
                    _dragStart = cur;
                }
            };
            ctrl.MouseUp += (s, e) => { _dragging = false; };
        }

        private static int GetSectionIndex(int slideIndex)
        {
            if (slideIndex < DriverSlideCount) return 0;
            if (slideIndex < ConnectSlideStart) return 1;
            return 2;
        }

        private static int GetLocalStepNumber(int slideIndex)
        {
            if (slideIndex < DriverSlideCount) return slideIndex + 1;
            if (slideIndex < ConnectSlideStart) return slideIndex - DriverSlideCount + 1;
            return slideIndex - ConnectSlideStart + 1;
        }

        private static int GetSectionSlideCount(int sectionIndex)
        {
            if (sectionIndex == 0) return DriverSlideCount;
            if (sectionIndex == 1) return ConfigSlideCount;
            return Slides.Length - ConnectSlideStart;
        }

        private void RenderSlide(int index)
        {
            _currentIndex = Math.Max(0, Math.Min(Slides.Length - 1, index));
            var slide = Slides[_currentIndex];

            int sectionIdx = GetSectionIndex(_currentIndex);
            bool isDriverSlide = sectionIdx == 0;
            bool isConfigSlide = sectionIdx == 1;
            bool isConnectSlide = sectionIdx == 2;
            int sectionLocalIdx = GetLocalStepNumber(_currentIndex);
            int sectionTotal = GetSectionSlideCount(sectionIdx);

            _lblCounter.Text = $"{sectionLocalIdx} / {sectionTotal}";
            _lblStepBadge.Text = slide.StepBadge;
            _lblSlideTitle.Text = slide.Title;
            _lblSlideDesc.Text = slide.Description;

            if (_driverStatusPanel != null) _driverStatusPanel.Visible = isDriverSlide;
            if (_downloadPanel != null) _downloadPanel.Visible = isDriverSlide;
            if (_configPanel != null) _configPanel.Visible = isConfigSlide;
            if (_slideCard != null)
            {
                if (isDriverSlide)
                    _slideCard.Bounds = new Rectangle(16, 222, this.ClientSize.Width - 32, 432);
                else if (isConfigSlide)
                    _slideCard.Bounds = new Rectangle(16, 180, this.ClientSize.Width - 32, 474);
                else
                    _slideCard.Bounds = new Rectangle(16, 136, this.ClientSize.Width - 32, 518);

                bool isThreeLineDesc = !string.IsNullOrEmpty(slide.Description) && slide.Description.Split('\n').Length >= 3;
                int descH = isThreeLineDesc ? 62 : 42;
                int imgTop = 44 + descH + 6;
                _lblSlideDesc.Bounds = new Rectangle(16, 44, _slideCard.Width - 32, descH);
                if (_imgFrame != null)
                    _imgFrame.Bounds = new Rectangle(16, imgTop, _slideCard.Width - 32, Math.Max(120, _slideCard.Height - imgTop - 16));

                _slideCard.Invalidate();
            }

            Bitmap bmp = GetOrLoadSlideBitmap(_currentIndex);
            bool hasSecond = !string.IsNullOrEmpty(slide.SecondaryResourceName);
            Bitmap bmpSecond = hasSecond ? GetOrLoadSecondaryBitmap(_currentIndex) : null;

            if (hasSecond && bmp != null && bmpSecond != null)
            {
                const int pad = 6;
                const int gap = 10;
                int innerW = Math.Max(40, _imgFrame.Width - pad * 2);
                int innerH = Math.Max(40, _imgFrame.Height - pad * 2);
                int halfW = (innerW - gap) / 2;

                _picSlide.Dock = DockStyle.None;
                _picSlide.Bounds = new Rectangle(pad, pad, halfW, innerH);
                _picSlide.Image = bmp;
                _picSlide.Visible = true;

                _picSlideSecond.Dock = DockStyle.None;
                _picSlideSecond.Bounds = new Rectangle(pad + halfW + gap, pad, innerW - halfW - gap, innerH);
                _picSlideSecond.Image = bmpSecond;
                _picSlideSecond.Visible = true;

                _lblImageFallback.Visible = false;
            }
            else if (bmp != null)
            {
                _picSlideSecond.Image = null;
                _picSlideSecond.Visible = false;

                _picSlide.Dock = DockStyle.Fill;
                _picSlide.Image = bmp;
                _picSlide.Visible = true;
                _lblImageFallback.Visible = false;
            }
            else
            {
                _picSlide.Image = null;
                _picSlide.Visible = false;
                _picSlideSecond.Image = null;
                _picSlideSecond.Visible = false;
                _lblImageFallback.Text = slide.FallbackText;
                _lblImageFallback.Visible = true;
            }

            _btnPrev.Enabled = _currentIndex > 0;
            if (_currentIndex == DriverSlideCount)
                _btnPrev.Text = "◀ Driver";
            else if (_currentIndex == ConnectSlideStart)
                _btnPrev.Text = "◀ Config";
            else
                _btnPrev.Text = "◀ 이전";

            if (_currentIndex == Slides.Length - 1)
                _btnNext.Text = "완료 (닫기)";
            else if (_currentIndex == DriverSlideCount - 1)
                _btnNext.Text = "Config ▶";
            else if (_currentIndex == ConnectSlideStart - 1)
                _btnNext.Text = "서버 접속 ▶";
            else
                _btnNext.Text = "다음 ▶";

            Color activeBg = Color.FromArgb(_isDark ? 42 : 28, _accent.R, _accent.G, _accent.B);
            Color idleBg = _isDark ? Color.FromArgb(21, 28, 41) : Color.White;
            Color activeFg = _isDark ? _accent : Color.FromArgb(14, 116, 144);
            Color idleFg = _isDark ? Color.FromArgb(156, 172, 194) : Color.FromArgb(100, 116, 139);
            Color idleBorder = _isDark ? Color.FromArgb(52, 66, 86) : Color.FromArgb(203, 213, 225);

            ApplyTabStyle(_btnTabDriver, isDriverSlide, activeBg, idleBg, activeFg, idleFg, idleBorder);
            ApplyTabStyle(_btnTabConfig, isConfigSlide, activeBg, idleBg, activeFg, idleFg, idleBorder);
            ApplyTabStyle(_btnTabConnect, isConnectSlide, activeBg, idleBg, activeFg, idleFg, idleBorder);

            for (int i = 0; i < _stepButtons.Length; i++)
            {
                bool inCurrentSection = GetSectionIndex(i) == sectionIdx;
                _stepButtons[i].Visible = inCurrentSection;
                if (!inCurrentSection) continue;

                bool active = (i == _currentIndex);
                _stepButtons[i].BackColor = active ? activeBg : idleBg;
                _stepButtons[i].ForeColor = active ? activeFg : idleFg;
                _stepButtons[i].FlatAppearance.BorderColor = active ? _accent : idleBorder;
            }
        }

        private void ApplyTabStyle(Button tabBtn, bool isActive, Color activeBg, Color idleBg, Color activeFg, Color idleFg, Color idleBorder)
        {
            if (tabBtn == null) return;
            tabBtn.BackColor = isActive ? activeBg : idleBg;
            tabBtn.ForeColor = isActive ? activeFg : idleFg;
            tabBtn.FlatAppearance.BorderColor = isActive ? _accent : idleBorder;
            tabBtn.FlatAppearance.BorderSize = isActive ? 2 : 1;
        }

        private Bitmap GetOrLoadSlideBitmap(int index)
        {
            if (_loadedBitmaps[index] != null) return _loadedBitmaps[index];
            _loadedBitmaps[index] = LoadResourceBitmap(Slides[index].ResourceName);
            return _loadedBitmaps[index];
        }

        private Bitmap GetOrLoadSecondaryBitmap(int index)
        {
            if (_loadedSecondBitmaps[index] != null) return _loadedSecondBitmaps[index];
            _loadedSecondBitmaps[index] = LoadResourceBitmap(Slides[index].SecondaryResourceName);
            return _loadedSecondBitmaps[index];
        }

        private static Bitmap LoadResourceBitmap(string resName)
        {
            if (string.IsNullOrEmpty(resName)) return null;
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName))
                {
                    if (stream == null) return null;
                    using (Image raw = Image.FromStream(stream))
                    {
                        return new Bitmap(raw);
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private async void RefreshDiagnosticsAsync()
        {
            int gen = ++_diagGeneration;
            try
            {
                var result = await Task.Run(() => Tuple.Create(
                    ChromeDriverManager.GetLocalDriverGuideStatus(),
                    ConfigManager.GetLocalConfigGuideStatus()));
                if (this.IsDisposed || !this.IsHandleCreated || gen != _diagGeneration) return;
                ApplyDiagnosticsUi(result.Item1);
                ApplyConfigDiagnosticsUi(result.Item2);
            }
            catch
            {
                if (!this.IsDisposed && this.IsHandleCreated && gen == _diagGeneration)
                {
                    ApplyDiagnosticsUi(null);
                    ApplyConfigDiagnosticsUi(null);
                }
            }
        }

        private void ApplyConfigDiagnosticsUi(ConfigManager.ConfigGuideStatus status)
        {
            if (_lblConfigStatusText == null || _lblConfigStatusText.IsDisposed) return;

            _configReady = false;
            if (status == null || status.State == ConfigManager.ConfigGuideState.Unknown)
            {
                _lblConfigStatusText.Text = "settings.config 자동 확인 불가 — 직접 열어 필수 항목을 확인해 주세요.";
                ApplyBadgeStyle(_lblProgConfigBadge, "수동 확인",
                    _isDark ? Color.FromArgb(44, 52, 66) : Color.FromArgb(226, 232, 240),
                    _isDark ? Color.FromArgb(165, 180, 200) : Color.FromArgb(71, 85, 105));
                UpdateProgressSummaryUi();
                return;
            }

            switch (status.State)
            {
                case ConfigManager.ConfigGuideState.Ready:
                    _configReady = true;
                    _lblConfigStatusText.Text = "settings.config 확인됨 — 필수 4개 항목 입력 완료";
                    ApplyBadgeStyle(_lblProgConfigBadge, "설정 완료",
                        _isDark ? Color.FromArgb(20, 62, 48) : Color.FromArgb(209, 250, 229),
                        _isDark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(4, 120, 87));
                    break;
                case ConfigManager.ConfigGuideState.MissingRequired:
                    string missing = (status.MissingRequiredKeys != null && status.MissingRequiredKeys.Length > 0)
                        ? string.Join(", ", status.MissingRequiredKeys)
                        : "필수 항목";
                    _lblConfigStatusText.Text = $"settings.config 필수 항목 비어 있음: {missing}";
                    ApplyBadgeStyle(_lblProgConfigBadge, "필수 미입력",
                        _isDark ? Color.FromArgb(68, 48, 18) : Color.FromArgb(254, 243, 199),
                        _isDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(180, 83, 9));
                    break;
                case ConfigManager.ConfigGuideState.MissingFile:
                    _lblConfigStatusText.Text = "settings.config 파일 없음 — [Config 열기]를 누르면 자동 생성됩니다.";
                    ApplyBadgeStyle(_lblProgConfigBadge, "파일 없음",
                        _isDark ? Color.FromArgb(72, 26, 36) : Color.FromArgb(254, 226, 226),
                        _isDark ? Color.FromArgb(251, 113, 133) : Color.FromArgb(185, 28, 28));
                    break;
            }

            UpdateProgressSummaryUi();
        }

        private void ApplyBadgeStyle(Label badge, string text, Color backColor, Color foreColor)
        {
            if (badge == null || badge.IsDisposed) return;
            badge.Text = text;
            badge.BackColor = backColor;
            badge.ForeColor = foreColor;
        }

        private void UpdateProgressSummaryUi()
        {
            if (_lblProgressSummary == null || _lblProgressSummary.IsDisposed) return;
            int done = (_driverReady ? 1 : 0) + (_configReady ? 1 : 0);
            if (done == 2)
            {
                _lblProgressSummary.Text = "✓ 초기 설정 완료 (2/2)";
                _lblProgressSummary.ForeColor = _isDark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(4, 120, 87);
            }
            else if (done == 1)
            {
                _lblProgressSummary.Text = "진행 현황  1 / 2 완료";
                _lblProgressSummary.ForeColor = _isDark ? _accent : Color.FromArgb(14, 116, 144);
            }
            else
            {
                _lblProgressSummary.Text = "진행 현황  0 / 2 완료";
                _lblProgressSummary.ForeColor = _isDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(180, 83, 9);
            }
        }

        private void OpenConfigFileQuietly()
        {
            bool opened = false;
            try
            {
                if (_onOpenConfig != null)
                {
                    opened = _onOpenConfig();
                }
                else
                {
                    string path = Util.GetMetaPath("settings.config");
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    {
                        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                        opened = true;
                    }
                }
            }
            catch
            {
                opened = false;
            }

            if (!opened && _lblConfigStatusText != null && !_lblConfigStatusText.IsDisposed)
            {
                _lblConfigStatusText.Text = "자동 열기 실패 — 메인 화면의 [OPEN CONFIG] 버튼으로 직접 열어 주세요.";
            }
        }

        private void ApplyDiagnosticsUi(ChromeDriverManager.DriverGuideStatus status)
        {
            _driverReady = false;
            if (status == null)
            {
                _lblStatusText.Text = "자동 버전 확인 불가 — 아래 단계에 따라 직접 확인해 주세요.";
                ApplyBadgeStyle(_lblProgDriverBadge, "수동 확인",
                    _isDark ? Color.FromArgb(44, 52, 66) : Color.FromArgb(226, 232, 240),
                    _isDark ? Color.FromArgb(165, 180, 200) : Color.FromArgb(71, 85, 105));
                UpdateDirectDownloadButton(null);
                UpdateProgressSummaryUi();
                return;
            }

            UpdateDirectDownloadButton(status.ChromeVersion);

            bool chromeUnknown = string.IsNullOrWhiteSpace(status.ChromeVersion)
                || string.Equals(status.ChromeVersion.Trim(), "unknown", StringComparison.OrdinalIgnoreCase);
            bool driverUnknown = string.IsNullOrWhiteSpace(status.DriverVersion)
                || string.Equals(status.DriverVersion.Trim(), "unknown", StringComparison.OrdinalIgnoreCase);

            string chromeText = chromeUnknown ? "확인 불가" : status.ChromeVersion.Trim();
            string driverText = !status.DriverExists
                ? "미배치"
                : (driverUnknown ? "버전 확인 불가" : status.DriverVersion.Trim());
            _lblStatusText.Text = $"Chrome: {chromeText}   |   Driver: {driverText}";

            switch (status.MatchState)
            {
                case ChromeDriverManager.DriverGuideMatchState.Matched:
                    _driverReady = true;
                    ApplyBadgeStyle(_lblProgDriverBadge, "버전 일치",
                        _isDark ? Color.FromArgb(20, 62, 48) : Color.FromArgb(209, 250, 229),
                        _isDark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(4, 120, 87));
                    break;
                case ChromeDriverManager.DriverGuideMatchState.Mismatch:
                    ApplyBadgeStyle(_lblProgDriverBadge, "버전 불일치",
                        _isDark ? Color.FromArgb(68, 48, 18) : Color.FromArgb(254, 243, 199),
                        _isDark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(180, 83, 9));
                    break;
                case ChromeDriverManager.DriverGuideMatchState.DriverMissing:
                    ApplyBadgeStyle(_lblProgDriverBadge, "드라이버 미배치",
                        _isDark ? Color.FromArgb(72, 26, 36) : Color.FromArgb(254, 226, 226),
                        _isDark ? Color.FromArgb(251, 113, 133) : Color.FromArgb(185, 28, 28));
                    break;
                default:
                    ApplyBadgeStyle(_lblProgDriverBadge, "수동 확인",
                        _isDark ? Color.FromArgb(44, 52, 66) : Color.FromArgb(226, 232, 240),
                        _isDark ? Color.FromArgb(165, 180, 200) : Color.FromArgb(71, 85, 105));
                    break;
            }

            UpdateProgressSummaryUi();
        }

        private void OpenDriverFolder()
        {
            try
            {
                string folder = AppDomain.CurrentDomain.BaseDirectory;
                if (Directory.Exists(folder))
                {
                    string normalized = folder.TrimEnd('\\');
                    if (normalized.EndsWith(":")) normalized += "\\";
                    Process.Start("explorer.exe", $"\"{normalized}\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"폴더를 열지 못했습니다: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopyDownloadUrl()
        {
            try
            {
                Clipboard.SetText(OfficialDriverDownloadUrl);
                if (_btnCopyUrl != null && !_btnCopyUrl.IsDisposed)
                {
                    _btnCopyUrl.Text = "복사 완료";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"클립보드 복사에 실패했습니다: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenDownloadPage()
        {
            OpenHttpsUrl(OfficialDriverDownloadUrl);
        }

        private void OpenDirectDownloadUrl()
        {
            if (string.IsNullOrWhiteSpace(_directDownloadUrl))
            {
                OpenDownloadPage();
                return;
            }

            OpenHttpsUrl(_directDownloadUrl);
        }

        private void OpenHttpsUrl(string targetUrl)
        {
            try
            {
                if (Uri.TryCreate(targetUrl, UriKind.Absolute, out Uri uri) &&
                    uri.Scheme == Uri.UriSchemeHttps)
                {
                    Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"브라우저를 열지 못했습니다: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateDirectDownloadButton(string chromeVersion)
        {
            if (_btnDirectDownload == null || _btnDirectDownload.IsDisposed) return;

            if (TryBuildDirectDownloadUrl(chromeVersion, out string url, out string cleanVersion, out bool isLegacyArchive))
            {
                _directDownloadUrl = url;
                _btnDirectDownload.Enabled = true;
                _btnDirectDownload.BackColor = Color.FromArgb(_isDark ? 36 : 24, _accent.R, _accent.G, _accent.B);
                _btnDirectDownload.ForeColor = _isDark ? _accent : Color.FromArgb(14, 116, 144);
                _btnDirectDownload.FlatAppearance.BorderColor = _accent;

                string tip = isLegacyArchive
                    ? $"Chrome {cleanVersion} (114 이하 구버전 아카이브 열기)\n{url}"
                    : $"Chrome {cleanVersion}용 ChromeDriver 바로 받기\n{url}";
                _toolTip?.SetToolTip(_btnDirectDownload, tip);
            }
            else
            {
                _directDownloadUrl = null;
                _btnDirectDownload.Enabled = false;
                _btnDirectDownload.BackColor = _isDark ? Color.FromArgb(30, 39, 54) : Color.FromArgb(241, 245, 249);
                _btnDirectDownload.ForeColor = _isDark ? Color.FromArgb(156, 172, 194) : Color.FromArgb(71, 85, 105);
                _btnDirectDownload.FlatAppearance.BorderColor = _isDark ? Color.FromArgb(52, 66, 86) : Color.FromArgb(203, 213, 225);
                _toolTip?.SetToolTip(_btnDirectDownload, "설치된 Chrome 버전을 감지하지 못했습니다. 상단 공식 주소를 클릭해 직접 받아 주세요.");
            }
        }

        private static bool TryBuildDirectDownloadUrl(string chromeVersion, out string url, out string cleanVersion, out bool isLegacyArchive)
        {
            url = null;
            cleanVersion = null;
            isLegacyArchive = false;

            if (string.IsNullOrWhiteSpace(chromeVersion))
                return false;

            var match = Regex.Match(chromeVersion.Trim(), @"\b(\d+)\.(\d+)\.(\d+)\.(\d+)\b");
            if (!match.Success)
                return false;

            cleanVersion = match.Value;
            if (!int.TryParse(match.Groups[1].Value, out int major))
                return false;

            if (major >= 115)
            {
                string arch = Environment.Is64BitOperatingSystem ? "win64" : "win32";
                url = $"https://storage.googleapis.com/chrome-for-testing-public/{cleanVersion}/{arch}/chromedriver-{arch}.zip";
                return true;
            }

            isLegacyArchive = true;
            url = LegacyDriverArchiveUrl;
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.DrawRectangle(_borderPen, 0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _picSlide.Image = null;
                if (_picSlideSecond != null) _picSlideSecond.Image = null;
                for (int i = 0; i < _loadedBitmaps.Length; i++)
                {
                    _loadedBitmaps[i]?.Dispose();
                    _loadedBitmaps[i] = null;
                }
                for (int i = 0; i < _loadedSecondBitmaps.Length; i++)
                {
                    _loadedSecondBitmaps[i]?.Dispose();
                    _loadedSecondBitmaps[i] = null;
                }
                _borderPen?.Dispose();
                _cardBorderPen?.Dispose();
                _toolTip?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
