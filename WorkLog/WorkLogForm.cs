using BrightIdeasSoftware;
using MaterialSkin;
using MaterialSkin.Controls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public partial class WorkLogForm : MaterialForm
    {
        private readonly WorkLogRepository _repo = new WorkLogRepository();
        private readonly WorkLogService _service = new WorkLogService();
        private readonly MaterialSkinManager _materialSkinManager;

        private List<WorkLogEntry> _items = new List<WorkLogEntry>();
        private WorkLogData _data;

        private WorkLogEntry _selectedEntry = null;
        private int _currentImageIndex = -1;
        private Image _currentViewerImage = null;

        private string _currentSearchQuery = string.Empty;
        private string _quickFilter = "ALL"; // ALL, ING, OPEN, TODAY, HIGH
        private bool _isBinding = false;

        private Timer _searchDebounceTimer;
        private Timer _saveDebounceTimer;
        private DateTime _lastPasteTime = DateTime.MinValue;

        private ContextMenuStrip _menuStatus;
        private ContextMenuStrip _menuPriority;
        private ToolTip _toolTip;

        // GDI+ 캐시 브러시 & 폰트 (제로 리소스 준수)
        private Font _regularFont;
        private Font _boldFont;
        private float _detailFontSize = 14f;
        private Font _detailFont;
        // 3-테마 정적 팔레트 캐시 (Dark / Light / RetroPaper · 프레임당 GC 할당 0)
        private sealed class WorkLogPalette
        {
            public Color CanvasBg;
            public Color HeaderBg;
            public Color ToolbarBg;
            public Color InputBg;
            public Color ButtonBg;
            public Color ButtonBorder;
            public Color TextPrimary;
            public Color TextSecondary;
            public Color TextMuted;
            public Color Accent;
            public Color HeaderText;
            public Color StatusOpenText;
            public Color StatusIngText;
            public Color StatusDoneText;
            public Color StatusFixedText;
            public Color HighText;
            public Color OverdueText;
            public Color DoneText;
            public Color DateOverdueText;
            public Color ImageCountText;

            public SolidBrush BrushHeaderBg;
            public SolidBrush BrushBadgeOpen;
            public SolidBrush BrushBadgeIng;
            public SolidBrush BrushBadgeDone;
            public SolidBrush BrushBadgeFixed;
            public SolidBrush BrushRowDefault;
            public SolidBrush BrushSelectedDefault;
            public SolidBrush BrushRowHigh;
            public SolidBrush BrushSelectedHigh;
            public SolidBrush BrushRowOverdue;
            public SolidBrush BrushSelectedOverdue;
            public SolidBrush BrushRowDone;
            public SolidBrush BrushSelectedDone;
            public SolidBrush BrushBadgePastelBg;
            public Pen PenBadgeBorder;
            public SolidBrush BrushTitleBoxBg;
            public Pen PenTitleBoxNormal;
            public Pen PenTitleBoxFocus;
            public Pen PenTitleBoxHover;
        }

        private static readonly WorkLogPalette PaletteDark = new WorkLogPalette
        {
            CanvasBg = Color.FromArgb(13, 17, 23),
            HeaderBg = Color.FromArgb(22, 27, 34),
            ToolbarBg = Color.FromArgb(18, 22, 28),
            InputBg = Color.FromArgb(13, 17, 23),
            ButtonBg = Color.FromArgb(30, 36, 44),
            ButtonBorder = Color.FromArgb(56, 68, 85),
            TextPrimary = Color.FromArgb(240, 246, 252),
            TextSecondary = Color.FromArgb(180, 195, 210),
            TextMuted = Color.FromArgb(135, 145, 155),
            Accent = Color.FromArgb(0, 229, 255),
            HeaderText = Color.FromArgb(200, 210, 225),
            StatusOpenText = Color.FromArgb(0, 229, 255),
            StatusIngText = Color.FromArgb(255, 193, 7),
            StatusDoneText = Color.FromArgb(0, 230, 118),
            StatusFixedText = Color.FromArgb(187, 134, 252),
            HighText = Color.FromArgb(255, 120, 120),
            OverdueText = Color.FromArgb(255, 235, 160),
            DoneText = Color.FromArgb(135, 145, 155),
            DateOverdueText = Color.FromArgb(255, 220, 130),
            ImageCountText = Color.FromArgb(255, 215, 0),
            BrushHeaderBg = new SolidBrush(Color.FromArgb(22, 27, 34)),
            BrushBadgeOpen = new SolidBrush(Color.FromArgb(10, 80, 110)),
            BrushBadgeIng = new SolidBrush(Color.FromArgb(120, 85, 10)),
            BrushBadgeDone = new SolidBrush(Color.FromArgb(15, 80, 45)),
            BrushBadgeFixed = new SolidBrush(Color.FromArgb(70, 35, 110)),
            BrushRowDefault = new SolidBrush(Color.FromArgb(13, 17, 23)),
            BrushSelectedDefault = new SolidBrush(Color.FromArgb(38, 48, 64)),
            BrushRowHigh = new SolidBrush(Color.FromArgb(64, 26, 32)),
            BrushSelectedHigh = new SolidBrush(Color.FromArgb(88, 36, 44)),
            BrushRowOverdue = new SolidBrush(Color.FromArgb(70, 58, 22)),
            BrushSelectedOverdue = new SolidBrush(Color.FromArgb(90, 75, 30)),
            BrushRowDone = new SolidBrush(Color.FromArgb(28, 34, 42)),
            BrushSelectedDone = new SolidBrush(Color.FromArgb(46, 54, 66)),
            BrushBadgePastelBg = new SolidBrush(Color.FromArgb(20, 28, 40)),
            PenBadgeBorder = new Pen(Color.FromArgb(0, 180, 216), 1.2f),
            BrushTitleBoxBg = new SolidBrush(Color.FromArgb(13, 17, 23)),
            PenTitleBoxNormal = new Pen(Color.FromArgb(56, 68, 85), 1.2f),
            PenTitleBoxFocus = new Pen(Color.FromArgb(0, 229, 255), 1.5f),
            PenTitleBoxHover = new Pen(Color.FromArgb(88, 166, 255), 1.2f)
        };

        private static readonly WorkLogPalette PaletteLight = new WorkLogPalette
        {
            CanvasBg = Color.White,
            HeaderBg = Color.FromArgb(241, 245, 249),
            ToolbarBg = Color.FromArgb(248, 250, 252),
            InputBg = Color.White,
            ButtonBg = Color.FromArgb(241, 245, 249),
            ButtonBorder = Color.FromArgb(203, 213, 225),
            TextPrimary = Color.FromArgb(15, 23, 42),
            TextSecondary = Color.FromArgb(71, 85, 105),
            TextMuted = Color.FromArgb(148, 163, 184),
            Accent = Color.FromArgb(2, 132, 199),
            HeaderText = Color.FromArgb(51, 65, 85),
            StatusOpenText = Color.FromArgb(2, 132, 199),
            StatusIngText = Color.FromArgb(180, 83, 9),
            StatusDoneText = Color.FromArgb(4, 120, 87),
            StatusFixedText = Color.FromArgb(124, 58, 237),
            HighText = Color.FromArgb(185, 28, 28),
            OverdueText = Color.FromArgb(146, 64, 14),
            DoneText = Color.FromArgb(148, 163, 184),
            DateOverdueText = Color.FromArgb(161, 98, 7),
            ImageCountText = Color.FromArgb(180, 83, 9),
            BrushHeaderBg = new SolidBrush(Color.FromArgb(241, 245, 249)),
            BrushBadgeOpen = new SolidBrush(Color.FromArgb(224, 242, 254)),
            BrushBadgeIng = new SolidBrush(Color.FromArgb(254, 243, 199)),
            BrushBadgeDone = new SolidBrush(Color.FromArgb(209, 250, 229)),
            BrushBadgeFixed = new SolidBrush(Color.FromArgb(237, 233, 254)),
            BrushRowDefault = new SolidBrush(Color.White),
            BrushSelectedDefault = new SolidBrush(Color.FromArgb(219, 234, 254)),
            BrushRowHigh = new SolidBrush(Color.FromArgb(254, 226, 226)),
            BrushSelectedHigh = new SolidBrush(Color.FromArgb(254, 202, 202)),
            BrushRowOverdue = new SolidBrush(Color.FromArgb(254, 249, 195)),
            BrushSelectedOverdue = new SolidBrush(Color.FromArgb(253, 230, 138)),
            BrushRowDone = new SolidBrush(Color.FromArgb(241, 245, 249)),
            BrushSelectedDone = new SolidBrush(Color.FromArgb(226, 232, 240)),
            BrushBadgePastelBg = new SolidBrush(Color.FromArgb(224, 242, 254)),
            PenBadgeBorder = new Pen(Color.FromArgb(2, 132, 199), 1.2f),
            BrushTitleBoxBg = new SolidBrush(Color.White),
            PenTitleBoxNormal = new Pen(Color.FromArgb(203, 213, 225), 1.2f),
            PenTitleBoxFocus = new Pen(Color.FromArgb(2, 132, 199), 1.5f),
            PenTitleBoxHover = new Pen(Color.FromArgb(56, 189, 248), 1.2f)
        };

        private static readonly WorkLogPalette PaletteRetro = new WorkLogPalette
        {
            CanvasBg = Color.FromArgb(247, 246, 241),
            HeaderBg = Color.FromArgb(236, 234, 226),
            ToolbarBg = Color.FromArgb(242, 240, 232),
            InputBg = Color.FromArgb(252, 251, 247),
            ButtonBg = Color.FromArgb(236, 234, 226),
            ButtonBorder = Color.FromArgb(196, 190, 174),
            TextPrimary = Color.FromArgb(31, 36, 48),
            TextSecondary = Color.FromArgb(88, 84, 74),
            TextMuted = Color.FromArgb(136, 131, 118),
            Accent = Color.FromArgb(43, 51, 72),
            HeaderText = Color.FromArgb(43, 51, 72),
            StatusOpenText = Color.FromArgb(36, 98, 145),
            StatusIngText = Color.FromArgb(166, 94, 0),
            StatusDoneText = Color.FromArgb(31, 122, 76),
            StatusFixedText = Color.FromArgb(109, 64, 158),
            HighText = Color.FromArgb(180, 35, 60),
            OverdueText = Color.FromArgb(138, 90, 0),
            DoneText = Color.FromArgb(138, 133, 120),
            DateOverdueText = Color.FromArgb(150, 96, 0),
            ImageCountText = Color.FromArgb(166, 94, 0),
            BrushHeaderBg = new SolidBrush(Color.FromArgb(236, 234, 226)),
            BrushBadgeOpen = new SolidBrush(Color.FromArgb(218, 232, 244)),
            BrushBadgeIng = new SolidBrush(Color.FromArgb(247, 234, 196)),
            BrushBadgeDone = new SolidBrush(Color.FromArgb(214, 236, 222)),
            BrushBadgeFixed = new SolidBrush(Color.FromArgb(232, 222, 244)),
            BrushRowDefault = new SolidBrush(Color.FromArgb(247, 246, 241)),
            BrushSelectedDefault = new SolidBrush(Color.FromArgb(220, 225, 236)),
            BrushRowHigh = new SolidBrush(Color.FromArgb(249, 224, 227)),
            BrushSelectedHigh = new SolidBrush(Color.FromArgb(242, 202, 208)),
            BrushRowOverdue = new SolidBrush(Color.FromArgb(246, 236, 203)),
            BrushSelectedOverdue = new SolidBrush(Color.FromArgb(238, 222, 174)),
            BrushRowDone = new SolidBrush(Color.FromArgb(232, 229, 220)),
            BrushSelectedDone = new SolidBrush(Color.FromArgb(218, 214, 203)),
            BrushBadgePastelBg = new SolidBrush(Color.FromArgb(230, 233, 242)),
            PenBadgeBorder = new Pen(Color.FromArgb(43, 51, 72), 1.2f),
            BrushTitleBoxBg = new SolidBrush(Color.FromArgb(252, 251, 247)),
            PenTitleBoxNormal = new Pen(Color.FromArgb(196, 190, 174), 1.2f),
            PenTitleBoxFocus = new Pen(Color.FromArgb(43, 51, 72), 1.5f),
            PenTitleBoxHover = new Pen(Color.FromArgb(92, 106, 140), 1.2f)
        };

        private static WorkLogPalette CreateDarkWorkLogPalette(Color canvasBg, Color headerBg, Color toolbarBg, Color buttonBg, Color border, Color accent, Color selectedRow, Color doneRow, Color doneSel)
        {
            return new WorkLogPalette
            {
                CanvasBg = canvasBg,
                HeaderBg = headerBg,
                ToolbarBg = toolbarBg,
                InputBg = canvasBg,
                ButtonBg = buttonBg,
                ButtonBorder = border,
                TextPrimary = Color.FromArgb(240, 246, 252),
                TextSecondary = Color.FromArgb(188, 200, 214),
                TextMuted = Color.FromArgb(140, 152, 164),
                Accent = accent,
                HeaderText = Color.FromArgb(215, 224, 236),
                StatusOpenText = accent,
                StatusIngText = Color.FromArgb(255, 193, 7),
                StatusDoneText = Color.FromArgb(82, 220, 140),
                StatusFixedText = Color.FromArgb(187, 134, 252),
                HighText = Color.FromArgb(255, 128, 128),
                OverdueText = Color.FromArgb(255, 232, 158),
                DoneText = Color.FromArgb(145, 156, 168),
                DateOverdueText = Color.FromArgb(255, 218, 128),
                ImageCountText = Color.FromArgb(255, 215, 0),
                BrushHeaderBg = new SolidBrush(headerBg),
                BrushBadgeOpen = new SolidBrush(buttonBg),
                BrushBadgeIng = new SolidBrush(Color.FromArgb(100, 72, 14)),
                BrushBadgeDone = new SolidBrush(Color.FromArgb(20, 74, 44)),
                BrushBadgeFixed = new SolidBrush(Color.FromArgb(66, 36, 102)),
                BrushRowDefault = new SolidBrush(canvasBg),
                BrushSelectedDefault = new SolidBrush(selectedRow),
                BrushRowHigh = new SolidBrush(Color.FromArgb(72, 30, 36)),
                BrushSelectedHigh = new SolidBrush(Color.FromArgb(96, 40, 48)),
                BrushRowOverdue = new SolidBrush(Color.FromArgb(74, 60, 24)),
                BrushSelectedOverdue = new SolidBrush(Color.FromArgb(96, 78, 32)),
                BrushRowDone = new SolidBrush(doneRow),
                BrushSelectedDone = new SolidBrush(doneSel),
                BrushBadgePastelBg = new SolidBrush(buttonBg),
                PenBadgeBorder = new Pen(accent, 1.2f),
                BrushTitleBoxBg = new SolidBrush(canvasBg),
                PenTitleBoxNormal = new Pen(border, 1.2f),
                PenTitleBoxFocus = new Pen(accent, 1.5f),
                PenTitleBoxHover = new Pen(accent, 1.2f)
            };
        }

        private static readonly WorkLogPalette PaletteNord = CreateDarkWorkLogPalette(
            Color.FromArgb(46, 52, 64), Color.FromArgb(59, 66, 82), Color.FromArgb(52, 59, 74),
            Color.FromArgb(67, 76, 94), Color.FromArgb(76, 86, 106), Color.FromArgb(136, 192, 208),
            Color.FromArgb(76, 86, 106), Color.FromArgb(54, 61, 75), Color.FromArgb(70, 79, 96));

        private static readonly WorkLogPalette PaletteForest = CreateDarkWorkLogPalette(
            Color.FromArgb(19, 40, 31), Color.FromArgb(27, 54, 42), Color.FromArgb(23, 47, 36),
            Color.FromArgb(32, 66, 51), Color.FromArgb(45, 92, 70), Color.FromArgb(116, 198, 157),
            Color.FromArgb(42, 82, 63), Color.FromArgb(25, 48, 37), Color.FromArgb(38, 70, 54));

        private static readonly WorkLogPalette PaletteAmber = CreateDarkWorkLogPalette(
            Color.FromArgb(36, 29, 24), Color.FromArgb(52, 42, 35), Color.FromArgb(44, 35, 29),
            Color.FromArgb(62, 50, 41), Color.FromArgb(87, 69, 55), Color.FromArgb(251, 191, 36),
            Color.FromArgb(78, 62, 48), Color.FromArgb(46, 37, 31), Color.FromArgb(66, 53, 43));

        private static readonly WorkLogPalette PaletteSage = new WorkLogPalette
        {
            CanvasBg = Color.FromArgb(248, 252, 250),
            HeaderBg = Color.FromArgb(234, 242, 238),
            ToolbarBg = Color.FromArgb(241, 247, 244),
            InputBg = Color.White,
            ButtonBg = Color.FromArgb(234, 242, 238),
            ButtonBorder = Color.FromArgb(186, 208, 198),
            TextPrimary = Color.FromArgb(26, 40, 35),
            TextSecondary = Color.FromArgb(76, 98, 90),
            TextMuted = Color.FromArgb(124, 144, 136),
            Accent = Color.FromArgb(58, 90, 80),
            HeaderText = Color.FromArgb(42, 72, 62),
            StatusOpenText = Color.FromArgb(38, 102, 132),
            StatusIngText = Color.FromArgb(176, 98, 22),
            StatusDoneText = Color.FromArgb(32, 118, 76),
            StatusFixedText = Color.FromArgb(110, 68, 162),
            HighText = Color.FromArgb(185, 36, 52),
            OverdueText = Color.FromArgb(146, 86, 12),
            DoneText = Color.FromArgb(128, 146, 138),
            DateOverdueText = Color.FromArgb(156, 94, 16),
            ImageCountText = Color.FromArgb(176, 98, 22),
            BrushHeaderBg = new SolidBrush(Color.FromArgb(234, 242, 238)),
            BrushBadgeOpen = new SolidBrush(Color.FromArgb(218, 236, 244)),
            BrushBadgeIng = new SolidBrush(Color.FromArgb(250, 236, 202)),
            BrushBadgeDone = new SolidBrush(Color.FromArgb(212, 238, 224)),
            BrushBadgeFixed = new SolidBrush(Color.FromArgb(234, 226, 246)),
            BrushRowDefault = new SolidBrush(Color.FromArgb(248, 252, 250)),
            BrushSelectedDefault = new SolidBrush(Color.FromArgb(214, 234, 224)),
            BrushRowHigh = new SolidBrush(Color.FromArgb(252, 226, 229)),
            BrushSelectedHigh = new SolidBrush(Color.FromArgb(246, 204, 210)),
            BrushRowOverdue = new SolidBrush(Color.FromArgb(250, 242, 206)),
            BrushSelectedOverdue = new SolidBrush(Color.FromArgb(244, 228, 178)),
            BrushRowDone = new SolidBrush(Color.FromArgb(232, 240, 236)),
            BrushSelectedDone = new SolidBrush(Color.FromArgb(216, 228, 222)),
            BrushBadgePastelBg = new SolidBrush(Color.FromArgb(224, 238, 231)),
            PenBadgeBorder = new Pen(Color.FromArgb(58, 90, 80), 1.2f),
            BrushTitleBoxBg = new SolidBrush(Color.White),
            PenTitleBoxNormal = new Pen(Color.FromArgb(186, 208, 198), 1.2f),
            PenTitleBoxFocus = new Pen(Color.FromArgb(58, 90, 80), 1.5f),
            PenTitleBoxHover = new Pen(Color.FromArgb(92, 138, 122), 1.2f)
        };

        private static WorkLogPalette CurrentPalette
        {
            get
            {
                switch (ThemeManager.ActiveMode)
                {
                    case AppThemeMode.Light: return PaletteLight;
                    case AppThemeMode.RetroPaper: return PaletteRetro;
                    case AppThemeMode.Nord: return PaletteNord;
                    case AppThemeMode.Forest: return PaletteForest;
                    case AppThemeMode.Amber: return PaletteAmber;
                    case AppThemeMode.Sage: return PaletteSage;
                    default: return PaletteDark;
                }
            }
        }

        private bool _titleBoxHovered = false;

        // 재사용 GraphicsPath 캐시 (제로 GC 할당 · 인스턴스 생명주기 일치)
        private GraphicsPath _badgePath;
        private GraphicsPath _titleWrapperPath;

        public WorkLogForm()
        {
            InitializeComponent();
            _materialSkinManager = MaterialSkinManager.Instance;
            _materialSkinManager.AddFormToManage(this);

            this.Load += WorkLogForm_Load;
            this.FormClosing += WorkLogForm_FormClosing;
        }

        private void WorkLogForm_Load(object sender, EventArgs e)
        {
            InitializeLogFile();
            InitListView();
            InitTimers();
            InitDropdownMenus();
            InitToolTips();
            WireEvents();
            LoadData();

            lblTitleBadge.SendToBack();
            txtTitle.BringToFront();

            lblDetailNo.Paint += BadgeLabel_Paint;
            lblTitleBadge.Paint += BadgeLabel_Paint;

            pnlTitleWrapper.Paint += pnlTitleWrapper_Paint;
            pnlTitleWrapper.SizeChanged += pnlTitleWrapper_SizeChanged;
            pnlTitleWrapper.Click += (s, ev) => txtTitle.Focus();
            pnlTitleWrapper.MouseEnter += (s, ev) => { _titleBoxHovered = true; pnlTitleWrapper.Invalidate(); };
            pnlTitleWrapper.MouseLeave += (s, ev) => { _titleBoxHovered = false; pnlTitleWrapper.Invalidate(); };
            txtTitle.Enter += (s, ev) => pnlTitleWrapper.Invalidate();
            txtTitle.Leave += (s, ev) => pnlTitleWrapper.Invalidate();

            // 초기 wrapper path 생성
            pnlTitleWrapper_SizeChanged(this, EventArgs.Empty);

            // MaterialSkin 매니저의 폰트 덮어쓰기 방지: 본문 및 제목 폰트 적용 (기본 14pt 가독성 강화)
            float initialDetailSize = (_data != null && _data.DetailFontSize >= 14F) ? _data.DetailFontSize : 14F;
            UpdateDetailFontSize(initialDetailSize);
            txtTitle.Font = new Font("맑은 고딕", 12F, FontStyle.Bold);

            ApplyWorkLogTheme();
            ThemeManager.ActiveModeChanged += OnWorkLogThemeChanged;
        }

        private void OnWorkLogThemeChanged(AppThemeMode mode)
        {
            if (this.IsDisposed) return;
            if (this.InvokeRequired)
            {
                try { this.BeginInvoke(new Action<AppThemeMode>(OnWorkLogThemeChanged), mode); } catch { }
                return;
            }
            ApplyWorkLogTheme();
        }

        private void ApplyWorkLogTheme()
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);

            pnlTopHud.BackColor = p.HeaderBg;
            lblStatsTotal.ForeColor = p.TextPrimary;
            lblStatsIng.ForeColor = p.StatusIngText;
            lblStatsOpen.ForeColor = p.StatusOpenText;
            lblStatsDone.ForeColor = p.StatusDoneText;
            pnlStatsSep.BackColor = p.ButtonBorder;

            btnAddNew.BackColor = isDark ? Color.FromArgb(0, 120, 215) : p.Accent;
            btnAddNew.ForeColor = Color.White;
            btnDailyReport.BackColor = p.ButtonBg;
            btnDailyReport.ForeColor = p.TextPrimary;
            btnDailyReport.FlatAppearance.BorderColor = p.ButtonBorder;

            splitMain.BackColor = p.ButtonBorder;
            splitMain.Panel1.BackColor = p.CanvasBg;
            splitMain.Panel2.BackColor = p.CanvasBg;
            splitDetail.BackColor = p.ButtonBorder;
            splitDetail.Panel1.BackColor = p.CanvasBg;
            splitDetail.Panel2.BackColor = p.CanvasBg;

            pnlLeftTop.BackColor = p.ToolbarBg;
            pnlListZoom.BackColor = p.ToolbarBg;
            flowQuickFilter.BackColor = p.ToolbarBg;
            txtSearch.BackColor = p.InputBg;
            txtSearch.ForeColor = p.TextPrimary;
            chkHideDone.ForeColor = p.TextSecondary;

            OlvWorkLog.BackColor = p.CanvasBg;
            OlvWorkLog.ForeColor = p.TextPrimary;

            pnlDetailHeader.BackColor = p.HeaderBg;
            pnlDetailActions.BackColor = p.HeaderBg;
            pnlTitleTag.BackColor = p.HeaderBg;
            pnlTitleWrapper.BackColor = p.HeaderBg;
            lblDetailNo.BackColor = p.HeaderBg;
            lblTitleBadge.BackColor = p.HeaderBg;
            lblLastUpdated.ForeColor = p.TextSecondary;

            txtTitle.BackColor = p.InputBg;
            txtTitle.ForeColor = p.TextPrimary;
            txtTags.BackColor = p.InputBg;
            txtTags.ForeColor = p.TextSecondary;

            tabContent.BackColor = p.CanvasBg;
            tabMemo.BackColor = p.CanvasBg;
            txtContent.BackColor = p.InputBg;
            txtContent.ForeColor = p.TextPrimary;
            txtMemo.BackColor = p.InputBg;
            txtMemo.ForeColor = p.TextPrimary;

            pnlImageBar.BackColor = p.ToolbarBg;
            lblImageTitle.ForeColor = p.TextPrimary;
            flowThumbnails.BackColor = p.ToolbarBg;

            Button[] subtleBtns = { btnZoomIn, btnZoomOut, btnDetailZoomIn, btnDetailZoomOut, btnPasteImage, btnCopyImage, btnActualSize, btnFitScreen, btnPopout, btnOpenExternal, btnToggleText };
            foreach (var b in subtleBtns)
            {
                b.BackColor = p.ButtonBg;
                b.ForeColor = p.TextPrimary;
                b.FlatAppearance.BorderColor = p.ButtonBorder;
            }
            btnToggleText.ForeColor = splitDetail.Panel1Collapsed ? p.StatusIngText : p.Accent;

            btnSaveEntry.BackColor = isDark ? Color.FromArgb(20, 95, 60) : Color.FromArgb(22, 145, 72);
            btnSaveEntry.ForeColor = Color.White;
            btnDeleteEntry.BackColor = isDark ? Color.FromArgb(95, 28, 36) : Color.FromArgb(215, 50, 65);
            btnDeleteEntry.ForeColor = Color.White;
            btnDeleteImage.BackColor = isDark ? Color.FromArgb(75, 26, 32) : Color.FromArgb(245, 224, 226);
            btnDeleteImage.ForeColor = isDark ? Color.FromArgb(255, 130, 130) : p.HighText;
            btnDeleteImage.FlatAppearance.BorderColor = p.HighText;

            if (_menuStatus != null)
            {
                _menuStatus.BackColor = p.HeaderBg;
                _menuStatus.ForeColor = p.TextPrimary;
                foreach (ToolStripItem item in _menuStatus.Items) item.BackColor = p.HeaderBg;
            }
            if (_menuPriority != null)
            {
                _menuPriority.BackColor = p.HeaderBg;
                _menuPriority.ForeColor = p.TextPrimary;
                foreach (ToolStripItem item in _menuPriority.Items) item.BackColor = p.HeaderBg;
            }
            if (_toolTip != null)
            {
                _toolTip.BackColor = p.HeaderBg;
                _toolTip.ForeColor = p.TextPrimary;
            }

            UpdateQuickFilterButtonsUI();
            if (_selectedEntry != null)
            {
                UpdateStatusButtonUI(_selectedEntry.Status);
                UpdatePriorityButtonUI(_selectedEntry.Priority);
            }

            OlvWorkLog.BuildList(true);
            OlvWorkLog.Refresh();
            zoomViewer.Invalidate();
            lblDetailNo.Invalidate();
            lblTitleBadge.Invalidate();
            pnlTitleWrapper.Invalidate();
        }

        private void InitTimers()
        {
            _searchDebounceTimer = new Timer { Interval = 250 };
            _searchDebounceTimer.Tick += (s, e) =>
            {
                _searchDebounceTimer.Stop();
                ApplyFilter();
            };

            _saveDebounceTimer = new Timer { Interval = 600 };
            _saveDebounceTimer.Tick += (s, e) =>
            {
                _saveDebounceTimer.Stop();
                SaveData();
            };
        }

        private void InitDropdownMenus()
        {
            // 1. 상태(Status) 드롭다운 메뉴
            _menuStatus = new ContextMenuStrip();
            _menuStatus.BackColor = Color.FromArgb(22, 27, 34);
            _menuStatus.ForeColor = Color.FromArgb(230, 237, 243);
            _menuStatus.ShowImageMargin = false;
            _menuStatus.Font = new Font("맑은 고딕", 9F, FontStyle.Bold);

            var statuses = new[]
            {
                new { Key = "OPEN", Text = "⏳  OPEN  (대기)", Color = Color.FromArgb(0, 229, 255) },
                new { Key = "ING..", Text = "🔥  ING..  (진행 중)", Color = Color.FromArgb(255, 193, 7) },
                new { Key = "DONE", Text = "✅  DONE  (완료)", Color = Color.FromArgb(0, 230, 118) },
                new { Key = "FIXED", Text = "🟣  FIXED (수정/검증)", Color = Color.FromArgb(187, 134, 252) }
            };

            foreach (var st in statuses)
            {
                var item = new ToolStripMenuItem(st.Text)
                {
                    ForeColor = st.Color,
                    BackColor = Color.FromArgb(22, 27, 34),
                    Padding = new Padding(10, 6, 10, 6)
                };
                string key = st.Key;
                item.Click += (s, e) => SetEntryStatus(key);
                _menuStatus.Items.Add(item);
            }

            // 2. 중요도(Priority) 드롭다운 메뉴
            _menuPriority = new ContextMenuStrip();
            _menuPriority.BackColor = Color.FromArgb(22, 27, 34);
            _menuPriority.ForeColor = Color.FromArgb(230, 237, 243);
            _menuPriority.ShowImageMargin = false;
            _menuPriority.Font = new Font("맑은 고딕", 9F, FontStyle.Bold);

            var priorities = new[]
            {
                new { Key = "HIGH", Text = "🔥  긴급 (HIGH)", Color = Color.FromArgb(255, 82, 82) },
                new { Key = "NORMAL", Text = "보통 (NORMAL)", Color = Color.FromArgb(88, 166, 255) },
                new { Key = "LOW", Text = "낮음 (LOW)", Color = Color.FromArgb(140, 160, 180) }
            };

            foreach (var pr in priorities)
            {
                var item = new ToolStripMenuItem(pr.Text)
                {
                    ForeColor = pr.Color,
                    BackColor = Color.FromArgb(22, 27, 34),
                    Padding = new Padding(10, 6, 10, 6)
                };
                string key = pr.Key;
                item.Click += (s, e) => SetEntryPriority(key);
                _menuPriority.Items.Add(item);
            }
        }

        private void InitToolTips()
        {
            _toolTip = new ToolTip
            {
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.FromArgb(230, 237, 243),
                AutoPopDelay = 5000,
                InitialDelay = 300,
                ReshowDelay = 150
            };

            _toolTip.SetToolTip(btnFilterAll, "전체 업무 로그를 표시합니다.");
            _toolTip.SetToolTip(btnFilterIng, "현재 진행 중(ING..)인 업무만 필터링합니다.");
            _toolTip.SetToolTip(btnFilterOpen, "아직 착수하지 않은 대기(OPEN) 업무만 필터링합니다.");
            _toolTip.SetToolTip(btnFilterToday, "오늘 등록되었거나 오늘 작업/수정된 업무만 필터링합니다.");
            _toolTip.SetToolTip(btnFilterHigh, "중요도가 '🔥 긴급(HIGH)'인 업무만 필터링합니다.");
            _toolTip.SetToolTip(chkHideDone, "완료(DONE/FIXED)된 업무를 목록에서 숨깁니다.");
            _toolTip.SetToolTip(btnZoomIn, "목록 글자 크기 확대 (Ctrl + 휠 위)");
            _toolTip.SetToolTip(btnZoomOut, "목록 글자 크기 축소 (Ctrl + 휠 아래)");
            _toolTip.SetToolTip(btnStatusToggle, "클릭하여 업무 상태(대기/진행/완료/수정)를 드롭다운에서 선택합니다.");
            _toolTip.SetToolTip(btnPriorityToggle, "클릭하여 업무 중요도(긴급/보통/낮음)를 드롭다운에서 선택합니다.");
            _toolTip.SetToolTip(dtpDate, "업무 기준 일시 (사용자가 직접 클릭하여 변경 가능)");
            _toolTip.SetToolTip(lblLastUpdated, "업무가 마지막으로 수정/저장된 시스템 일시");
            _toolTip.SetToolTip(lblDetailNo, "업무 고유 번호 (#No)");
            _toolTip.SetToolTip(lblTitleBadge, "업무 제목");
            _toolTip.SetToolTip(btnSaveEntry, "현재 업무 로그를 즉시 저장합니다. (평상시에는 자동 저장됩니다)");
            _toolTip.SetToolTip(btnDeleteEntry, "현재 선택된 업무 항목과 첨부된 이미지를 삭제합니다.");
            _toolTip.SetToolTip(btnDetailZoomIn, "상세 본문/메모 글자 크기 확대 (Ctrl + 휠 위)");
            _toolTip.SetToolTip(btnDetailZoomOut, "상세 본문/메모 글자 크기 축소 (Ctrl + 휠 아래)");
        }

        private void InitListView()
        {
            OlvWorkLog.FullRowSelect = true;
            OlvWorkLog.ShowGroups = false;
            OlvWorkLog.UseFiltering = true;
            OlvWorkLog.OwnerDraw = true;
            OlvWorkLog.HeaderUsesThemes = false;
            OlvWorkLog.ShowItemToolTips = false;
            OlvWorkLog.RowHeight = 32;

            colNo.AspectGetter = row => $"#{((WorkLogEntry)row).No}";
            colNo.Width = 48;
            colStatus.Width = 70;

            colPriority.AspectGetter = row =>
            {
                var entry = (WorkLogEntry)row;
                switch (entry.Priority)
                {
                    case "HIGH": return "🔥긴급";
                    case "LOW": return "낮음";
                    default: return "보통";
                }
            };
            colPriority.Width = 70;

            colTitle.FillsFreeSpace = true;
            colTitle.MinimumWidth = 200;
            colTitle.Width = 240;

            colImages.AspectGetter = row =>
            {
                var entry = (WorkLogEntry)row;
                return entry.HasImage ? $"📸 {entry.ImagePaths.Count}" : "";
            };
            colImages.Width = 40;

            colDate.AspectToStringFormat = "{0:yyyy-MM-dd}";
            colDate.Width = 95;
            colDate.TextAlign = HorizontalAlignment.Center;

            // 행 포맷터 (3대 핵심 룰: 1. 긴급(빨강), 2. 7일 경과(노랑), 3. DONE(음영), fixed=색상조건 없음 · 3-테마 연동)
            OlvWorkLog.FormatRow += (s, e) =>
            {
                if (!(e.Model is WorkLogEntry entry)) return;

                var p = CurrentPalette;
                bool isDone = entry.Status == "DONE";
                bool isHigh = !isDone && entry.Priority == "HIGH";
                bool isOverdue = !isDone && !isHigh && (DateTime.Now.Date - entry.Date.Date).TotalDays >= 7;

                if (isDone)
                {
                    // 1. DONE(Close): 차분하게 가라앉은 음영 (우선순위 최상위)
                    e.Item.BackColor = p.BrushRowDone.Color;
                    e.Item.ForeColor = p.DoneText;
                    e.Item.Font = _regularFont;
                }
                else if (isHigh)
                {
                    // 2. 긴급(HIGH): 레드 음영 + 볼드
                    e.Item.BackColor = p.BrushRowHigh.Color;
                    e.Item.ForeColor = p.HighText;
                    e.Item.Font = _boldFont;
                }
                else if (isOverdue)
                {
                    // 3. 7일 이상 경과: 웜 옐로우 음영
                    e.Item.BackColor = p.BrushRowOverdue.Color;
                    e.Item.ForeColor = p.OverdueText;
                    e.Item.Font = _regularFont;
                }
                else
                {
                    // 4. 그 외 기본 행
                    e.Item.BackColor = p.BrushRowDefault.Color;
                    e.Item.ForeColor = p.TextPrimary;
                    e.Item.Font = _regularFont;
                }
            };

            // 커스텀 렌더링
            OlvWorkLog.DrawColumnHeader += (s, e) =>
            {
                var p = CurrentPalette;
                e.Graphics.FillRectangle(p.BrushHeaderBg, e.Bounds);
                var align = (e.ColumnIndex == 0 || e.ColumnIndex == 1 || e.ColumnIndex == 2 || e.ColumnIndex == 4 || e.ColumnIndex == 5)
                    ? (TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter)
                    : (TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, e.Bounds, p.HeaderText, align);
            };

            OlvWorkLog.DrawItem += (s, e) => e.DrawBackground();

            OlvWorkLog.DrawSubItem += (s, e) =>
            {
                if (!(e.Item is OLVListItem olvItem) || !(olvItem.RowObject is WorkLogEntry entry))
                {
                    e.DrawDefault = true;
                    return;
                }

                var p = CurrentPalette;
                bool isSelected = e.Item.Selected;
                var g = e.Graphics;

                bool isDone = entry.Status == "DONE";
                bool isHigh = !isDone && entry.Priority == "HIGH";
                bool isOverdue = !isDone && !isHigh && (DateTime.Now.Date - entry.Date.Date).TotalDays >= 7;

                // 배경 칠하기 (3대 핵심 룰: DONE > 긴급 > 7일 경과 > 기본)
                Brush bgBrush;
                if (isSelected)
                {
                    if (isDone)
                        bgBrush = p.BrushSelectedDone;
                    else if (isHigh)
                        bgBrush = p.BrushSelectedHigh;
                    else if (isOverdue)
                        bgBrush = p.BrushSelectedOverdue;
                    else
                        bgBrush = p.BrushSelectedDefault;
                }
                else
                {
                    if (isDone)
                        bgBrush = p.BrushRowDone;
                    else if (isHigh)
                        bgBrush = p.BrushRowHigh;
                    else if (isOverdue)
                        bgBrush = p.BrushRowOverdue;
                    else
                        bgBrush = p.BrushRowDefault;
                }
                g.FillRectangle(bgBrush, e.Bounds);

                var col = OlvWorkLog.GetColumn(e.ColumnIndex);
                if (col == colStatus)
                {
                    // 상태 뱃지 렌더링
                    DrawStatusBadge(g, entry.Status, e.Bounds);
                }
                else if (col == colPriority)
                {
                    Color pColor = isDone ? p.DoneText :
                                   isHigh ? p.HighText :
                                   (entry.Priority == "LOW" ? p.TextMuted : p.TextSecondary);
                    TextRenderer.DrawText(g, colPriority.GetStringValue(entry), isHigh ? _boldFont : _regularFont, e.Bounds,
                        pColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
                else if (col == colNo)
                {
                    Color noColor = isDone ? p.DoneText :
                                    isHigh ? p.HighText :
                                    p.Accent;
                    TextRenderer.DrawText(g, $"#{entry.No}", isHigh ? _boldFont : _regularFont, e.Bounds,
                        noColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
                else if (col == colTitle)
                {
                    Color titleColor;
                    Font titleFont = (isSelected || isHigh) ? _boldFont : _regularFont;

                    if (isDone) titleColor = p.DoneText;
                    else if (isHigh) titleColor = p.HighText;
                    else if (isOverdue) titleColor = p.OverdueText;
                    else titleColor = p.TextPrimary;

                    TextRenderer.DrawText(g, entry.Title, titleFont, e.Bounds,
                        titleColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
                else if (col == colImages)
                {
                    if (entry.HasImage)
                    {
                        Color imgCol = isDone ? p.DoneText : p.ImageCountText;
                        TextRenderer.DrawText(g, $"📸{entry.ImagePaths.Count}", _regularFont, e.Bounds,
                            imgCol, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                    }
                }
                else if (col == colDate)
                {
                    Color dateColor;
                    Font dateFont = (isHigh || isOverdue) ? _boldFont : _regularFont;

                    if (isDone) dateColor = p.DoneText;
                    else if (isHigh) dateColor = p.HighText;
                    else if (isOverdue) dateColor = p.DateOverdueText;
                    else dateColor = p.TextSecondary;

                    string dtText = entry.Date.ToString("yyyy-MM-dd");
                    TextRenderer.DrawText(g, dtText, dateFont, e.Bounds,
                        dateColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
                else
                {
                    Color foreColor = isDone ? p.DoneText :
                                      isHigh ? p.HighText :
                                      isOverdue ? p.OverdueText : p.TextSecondary;
                    TextRenderer.DrawText(g, e.SubItem.Text, isHigh ? _boldFont : _regularFont, e.Bounds,
                        foreColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
            };
        }

        private void DrawStatusBadge(Graphics g, string status, Rectangle bounds)
        {
            var p = CurrentPalette;
            var badgeRect = new Rectangle(bounds.X + 4, bounds.Y + 5, bounds.Width - 8, bounds.Height - 10);
            Brush bg;
            Color textCol;

            switch (status)
            {
                case "ING..":
                    bg = p.BrushBadgeIng;
                    textCol = p.StatusIngText;
                    break;
                case "DONE":
                    bg = p.BrushBadgeDone;
                    textCol = p.StatusDoneText;
                    break;
                case "FIXED":
                    bg = p.BrushBadgeFixed;
                    textCol = p.StatusFixedText;
                    break;
                case "OPEN":
                default:
                    bg = p.BrushBadgeOpen;
                    textCol = p.StatusOpenText;
                    break;
            }

            g.FillRectangle(bg, badgeRect);
            using (var borderPen = new Pen(textCol, 1f))
            {
                g.DrawRectangle(borderPen, badgeRect);
            }
            TextRenderer.DrawText(g, status, _boldFont, badgeRect, textCol,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }

        private static GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void BadgeLabel_Paint(object sender, PaintEventArgs e)
        {
            if (!(sender is Label lbl)) return;

            var p = CurrentPalette;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_badgePath == null)
            {
                _badgePath = CreateRoundedRectPath(new Rectangle(0, 0, lbl.Width - 1, lbl.Height - 1), 4);
            }

            // 1. 테마 카드 배경
            g.FillPath(p.BrushBadgePastelBg, _badgePath);

            // 2. 부드러운 안티에일리어싱 테두리 (1.2px)
            g.DrawPath(p.PenBadgeBorder, _badgePath);

            // 3. 텍스트 중앙 렌더링
            TextRenderer.DrawText(g, lbl.Text, lbl.Font, new Rectangle(0, 0, lbl.Width, lbl.Height), p.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void pnlTitleWrapper_Paint(object sender, PaintEventArgs e)
        {
            if (_titleWrapperPath == null) return;
            var p = CurrentPalette;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 1. 입력창 배경
            g.FillPath(p.BrushTitleBoxBg, _titleWrapperPath);

            // 2. 포커스 / 호버 시 강조 테두리 전환
            var pen = txtTitle.Focused ? p.PenTitleBoxFocus : (_titleBoxHovered ? p.PenTitleBoxHover : p.PenTitleBoxNormal);
            g.DrawPath(pen, _titleWrapperPath);
        }

        private void pnlTitleWrapper_SizeChanged(object sender, EventArgs e)
        {
            _titleWrapperPath?.Dispose();
            if (pnlTitleWrapper.Width > 8 && pnlTitleWrapper.Height > 8)
            {
                _titleWrapperPath = CreateRoundedRectPath(new Rectangle(0, 0, pnlTitleWrapper.Width - 1, pnlTitleWrapper.Height - 1), 4);
            }
            else
            {
                _titleWrapperPath = null;
            }
            pnlTitleWrapper.Invalidate();
        }

        private void WireEvents()
        {
            OlvWorkLog.SelectionChanged += OlvWorkLog_SelectionChanged;
            txtSearch.TextChanged += (s, e) =>
            {
                _searchDebounceTimer.Stop();
                _searchDebounceTimer.Start();
            };

            // 편의 단축키: 검색창에서 ESC 입력 시 검색어 즉시 초기화
            txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && !string.IsNullOrEmpty(txtSearch.Text))
                {
                    txtSearch.Text = "";
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };

            // 편의 단축키: 제목 입력 후 Enter 입력 시 맑은 고딕 본문(상세 내용)으로 자동 포커스 이동
            txtTitle.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    txtContent.Focus();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };

            // 마우스 휠 본문 글자 크기 줌 (Ctrl + 마우스 휠)
            txtContent.MouseWheel += (s, e) =>
            {
                if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
                {
                    if (e.Delta > 0) UpdateDetailFontSize(_detailFontSize + 1f);
                    else if (e.Delta < 0) UpdateDetailFontSize(_detailFontSize - 1f);
                    SaveData();
                    if (e is HandledMouseEventArgs hme) hme.Handled = true;
                }
            };

            txtMemo.MouseWheel += (s, e) =>
            {
                if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
                {
                    if (e.Delta > 0) UpdateDetailFontSize(_detailFontSize + 1f);
                    else if (e.Delta < 0) UpdateDetailFontSize(_detailFontSize - 1f);
                    SaveData();
                    if (e is HandledMouseEventArgs hme) hme.Handled = true;
                }
            };

            // 스크린샷 드래그 앤 드롭 지원
            zoomViewer.AllowDrop = true;
            zoomViewer.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files != null && files.Length > 0)
                    {
                        string ext = Path.GetExtension(files[0])?.ToLower();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                        {
                            e.Effect = DragDropEffects.Copy;
                            return;
                        }
                    }
                }
                e.Effect = DragDropEffects.None;
            };

            zoomViewer.DragDrop += async (s, e) =>
            {
                if (_selectedEntry == null)
                {
                    MessageBox.Show("스크린샷을 첨부할 업무 항목을 먼저 선택해주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files != null && files.Length > 0)
                    {
                        foreach (string file in files)
                        {
                            string ext = Path.GetExtension(file)?.ToLower();
                            if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                            {
                                try
                                {
                                    using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read))
                                    using (var orig = Image.FromStream(fs))
                                    using (var safeBmp = new Bitmap(orig))
                                    {
                                        int nextIdx = _selectedEntry.ImagePaths.Count + 1;
                                        string savedName = await _repo.SaveImageAsync(safeBmp, _selectedEntry.No, nextIdx);
                                        if (savedName != null)
                                        {
                                            _selectedEntry.ImagePaths.Add(savedName);
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    LogException(ex, Level.Error);
                                }
                            }
                        }
                        _selectedEntry.Touch();
                        OlvWorkLog.RefreshObject(_selectedEntry);
                        BuildThumbnailStrip();
                        LoadImageToViewer(_selectedEntry.ImagePaths.Count - 1);
                        SaveData();
                    }
                }
            };

            // 폼 전역 키다운 (Ctrl+V 이미지 붙여넣기, Ctrl+S 즉시 저장)
            this.KeyPreview = true;
            this.KeyDown += WorkLogForm_KeyDown;
            zoomViewer.KeyDown += WorkLogForm_KeyDown;
            OlvWorkLog.KeyDown += WorkLogForm_KeyDown;
        }

        private void WorkLogForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.V)
            {
                PasteClipboardImage();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.S)
            {
                SaveData();
                e.Handled = true;
            }
        }

        // --- 데이터 로드 & 저장 ---

        private void LoadData()
        {
            try
            {
                _data = _repo.Load();
                _items = _data.Items ?? new List<WorkLogEntry>();

                // 최초 실행 또는 데이터가 비어있을 때 이해하기 쉬운 고품질 가이드/샘플 데이터 생성
                if (_items.Count == 0)
                {
                    _items = _service.CreateSampleEntries();
                }
                _data.Items = _items;

                // 스플리터 위치 복원 (최소 560px 확보하여 좌측 그리드의 연-월-일/제목/중요도가 시원하게 표시되도록 보정)
                if (_data.SplitterDistance < 560) _data.SplitterDistance = 580;
                if (_data.SplitterDistance > splitMain.Width - 560)
                    _data.SplitterDistance = Math.Max(480, splitMain.Width - 560);
                if (_data.SplitterDistance >= 480 && _data.SplitterDistance < splitMain.Width - 200)
                    splitMain.SplitterDistance = _data.SplitterDistance;

                // 상하 스플리터 위치 복원 (본문 높이 140px로 최적화)
                if (_data.DetailSplitterDistance > 200 || _data.DetailSplitterDistance < 90)
                    _data.DetailSplitterDistance = 140;
                splitDetail.SplitterDistance = _data.DetailSplitterDistance;

                _quickFilter = string.IsNullOrEmpty(_data.QuickFilter) ? "ALL" : _data.QuickFilter;
                chkHideDone.Checked = _data.HideDone;

                UpdateFontSize(_data.FontSize);
                UpdateDetailFontSize((_data != null && _data.DetailFontSize >= 14f) ? _data.DetailFontSize : 14f);
                UpdateQuickFilterButtonsUI();
                UpdateStatsHud();
                ApplyFilter();

                // 첫 항목 선택 및 상세 바인딩
                if (OlvWorkLog.GetItemCount() > 0)
                {
                    var first = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                    OlvWorkLog.SelectObject(first);
                    if (first != null) BindDetailView(first);
                    else ClearDetailView();
                }
                else
                {
                    ClearDetailView();
                }

                LogMessage($"WorkLog Studio Loaded. Items: {_items.Count}", Level.Info);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
            }
        }

        private void SaveData()
        {
            if (_data == null) _data = new WorkLogData();
            _data.Items = _items;
            _data.HideDone = chkHideDone.Checked;
            _data.QuickFilter = _quickFilter;
            _data.SplitterDistance = splitMain.SplitterDistance;
            _data.DetailSplitterDistance = splitDetail.SplitterDistance;
            _data.DetailFontSize = _detailFontSize;

            _repo.Save(_data);
        }

        private void UpdateStatsHud()
        {
            var stats = _service.GetStats(_items);
            lblStatsTotal.Text = $"전체: {stats.Total}건";
            lblStatsIng.Text = $"🔥 진행: {stats.Ing}건";
            lblStatsOpen.Text = $"⏳ 대기: {stats.Open}건";
            lblStatsDone.Text = $"✅ 완료: {stats.Done + stats.Fixed}건 ({stats.DonePercent}%)";

            // 동적 체이닝: 건수 증가 시 텍스트 겹침/잘림 원천 방지
            lblStatsIng.Left = lblStatsTotal.Right + 12;
            lblStatsOpen.Left = lblStatsIng.Right + 12;
            lblStatsDone.Left = lblStatsOpen.Right + 12;
            pnlStatsSep.Left = lblStatsDone.Right + 14;
            btnAddNew.Left = pnlStatsSep.Right + 12;
        }

        // --- 필터링 & 검색 ---

        private void ApplyFilter()
        {
            _currentSearchQuery = txtSearch.Text?.Trim() ?? "";
            OlvWorkLog.BeginUpdate();
            try
            {
                var filtered = _service.FilterItems(_items, _currentSearchQuery, chkHideDone.Checked, _quickFilter);
                OlvWorkLog.SetObjects(filtered);
            }
            finally
            {
                OlvWorkLog.EndUpdate();
            }

            // 필터링 후 선택 유지
            if (_selectedEntry != null && OlvWorkLog.Objects != null)
            {
                var cur = OlvWorkLog.Objects.Cast<WorkLogEntry>().FirstOrDefault(x => x.No == _selectedEntry.No);
                if (cur != null)
                {
                    OlvWorkLog.SelectObject(cur);
                    OlvWorkLog.EnsureModelVisible(cur);
                    BindDetailView(cur);
                }
                else if (OlvWorkLog.GetItemCount() > 0)
                {
                    var first = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                    OlvWorkLog.SelectObject(first);
                    if (first != null) BindDetailView(first);
                    else ClearDetailView();
                }
                else
                {
                    ClearDetailView();
                }
            }
            else if (OlvWorkLog.GetItemCount() > 0)
            {
                var first = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                OlvWorkLog.SelectObject(first);
                if (first != null) BindDetailView(first);
                else ClearDetailView();
            }
            else
            {
                ClearDetailView();
            }
        }

        private void btnFilter_Click(object sender, EventArgs e)
        {
            if (sender == btnFilterAll) _quickFilter = "ALL";
            else if (sender == btnFilterIng) _quickFilter = "ING";
            else if (sender == btnFilterOpen) _quickFilter = "OPEN";
            else if (sender == btnFilterToday) _quickFilter = "TODAY";
            else if (sender == btnFilterHigh) _quickFilter = "HIGH";

            UpdateQuickFilterButtonsUI();
            ApplyFilter();
        }

        private void UpdateQuickFilterButtonsUI()
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            bool isRetro = ThemeManager.ActiveMode == AppThemeMode.RetroPaper;
            bool isSage = ThemeManager.ActiveMode == AppThemeMode.Sage;

            Button[] btns = { btnFilterAll, btnFilterIng, btnFilterOpen, btnFilterToday, btnFilterHigh };
            string[] tags = { "ALL", "ING", "OPEN", "TODAY", "HIGH" };
            Color[] colors = {
                p.TextPrimary,
                p.StatusIngText,
                p.StatusOpenText,
                p.StatusDoneText,
                p.HighText
            };

            Color[] activeBgs = isDark
                ? new[] { Color.FromArgb(50, 70, 95), Color.FromArgb(55, 42, 18), Color.FromArgb(20, 50, 65), Color.FromArgb(20, 55, 35), Color.FromArgb(65, 25, 30) }
                : (isRetro
                    ? new[] { Color.FromArgb(43, 51, 72), Color.FromArgb(245, 224, 178), Color.FromArgb(205, 224, 240), Color.FromArgb(202, 230, 212), Color.FromArgb(246, 210, 216) }
                    : (isSage
                        ? new[] { Color.FromArgb(58, 90, 80), Color.FromArgb(250, 236, 202), Color.FromArgb(218, 236, 244), Color.FromArgb(212, 238, 224), Color.FromArgb(252, 226, 229) }
                        : new[] { Color.FromArgb(219, 234, 254), Color.FromArgb(254, 243, 199), Color.FromArgb(224, 242, 254), Color.FromArgb(209, 250, 229), Color.FromArgb(254, 226, 226) }));

            Color[] normalBgs = isDark
                ? new[] { p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg }
                : new[] { p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg };

            for (int i = 0; i < btns.Length; i++)
            {
                bool active = (_quickFilter == tags[i]);
                btns[i].BackColor = active ? activeBgs[i] : normalBgs[i];
                btns[i].ForeColor = (active && (isDark || ((isRetro || isSage) && i == 0))) ? Color.White : colors[i];
                btns[i].FlatAppearance.BorderColor = active ? colors[i] : p.ButtonBorder;
                btns[i].FlatAppearance.BorderSize = 1;
                btns[i].Font = new Font("맑은 고딕", 8.25F, active ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        private void chkHideDone_CheckedChanged(object sender, EventArgs e)
        {
            ApplyFilter();
            SaveData();
        }

        // --- 마스터-디테일 바인딩 ---

        private void OlvWorkLog_SelectionChanged(object sender, EventArgs e)
        {
            if (OlvWorkLog.SelectedObject is WorkLogEntry entry)
            {
                BindDetailView(entry);
            }
            else
            {
                ClearDetailView();
            }
        }

        private void BindDetailView(WorkLogEntry entry)
        {
            _isBinding = true;
            _selectedEntry = entry;

            SetDetailControlsEnabled(true);

            lblDetailNo.Text = $"#{entry.No}";
            txtTitle.Text = entry.Title;
            txtTags.Text = entry.Tags;
            txtContent.Text = entry.Content;
            txtMemo.Text = entry.Memo;
            dtpDate.Value = entry.Date;
            UpdateLastUpdatedText(entry.LastUpdated);

            UpdateStatusButtonUI(entry.Status);
            UpdatePriorityButtonUI(entry.Priority);

            // 이미지 썸네일 스트립 및 뷰어 갱신
            BuildThumbnailStrip();

            _isBinding = false;
        }

        private void ClearDetailView()
        {
            _isBinding = true;
            _selectedEntry = null;

            lblDetailNo.Text = "#--";
            lblLastUpdated.Text = "수정: -";
            _toolTip.SetToolTip(lblLastUpdated, "마지막 수정 일시: 없음");
            txtTitle.Text = "";
            txtTags.Text = "";
            txtContent.Text = "";
            txtMemo.Text = "";
            var p = CurrentPalette;
            btnStatusToggle.Text = "[ - ▼ ]";
            btnStatusToggle.ForeColor = p.TextMuted;
            btnStatusToggle.FlatAppearance.BorderColor = p.ButtonBorder;
            btnStatusToggle.BackColor = p.HeaderBg;

            btnPriorityToggle.Text = "- ▼";
            btnPriorityToggle.ForeColor = p.TextMuted;
            btnPriorityToggle.FlatAppearance.BorderColor = p.ButtonBorder;
            btnPriorityToggle.BackColor = p.HeaderBg;

            _currentViewerImage?.Dispose();
            _currentViewerImage = null;
            zoomViewer.ClearImage();
            flowThumbnails.Controls.Clear();
            flowThumbnails.Visible = false;
            lblImageTitle.Text = "📸 캡처 (0장)";

            SetDetailControlsEnabled(false);
            _isBinding = false;
        }

        private void SetDetailControlsEnabled(bool enabled)
        {
            txtTitle.Enabled = enabled;
            txtContent.Enabled = enabled;
            txtMemo.Enabled = enabled;
            dtpDate.Enabled = enabled;
            btnStatusToggle.Enabled = enabled;
            btnPriorityToggle.Enabled = enabled;
            btnSaveEntry.Enabled = enabled;
            btnDeleteEntry.Enabled = enabled;
            btnPasteImage.Enabled = enabled;
        }

        private void UpdateStatusButtonUI(string status)
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            btnStatusToggle.Text = $"[ {status} ▼ ]";
            btnStatusToggle.FlatStyle = FlatStyle.Flat;
            btnStatusToggle.FlatAppearance.BorderSize = 1;

            switch (status)
            {
                case "ING..":
                    btnStatusToggle.ForeColor = p.StatusIngText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusIngText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(46, 40, 24) : p.BrushBadgeIng.Color;
                    break;
                case "DONE":
                    btnStatusToggle.ForeColor = p.StatusDoneText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusDoneText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(18, 42, 32) : p.BrushBadgeDone.Color;
                    break;
                case "FIXED":
                    btnStatusToggle.ForeColor = p.StatusFixedText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusFixedText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(38, 24, 52) : p.BrushBadgeFixed.Color;
                    break;
                case "OPEN":
                default:
                    btnStatusToggle.ForeColor = p.StatusOpenText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusOpenText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(18, 40, 48) : p.BrushBadgeOpen.Color;
                    break;
            }
        }

        private void UpdatePriorityButtonUI(string priority)
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            btnPriorityToggle.FlatStyle = FlatStyle.Flat;
            btnPriorityToggle.FlatAppearance.BorderSize = 1;

            switch (priority)
            {
                case "HIGH":
                    btnPriorityToggle.Text = "🔥 긴급 ▼";
                    btnPriorityToggle.ForeColor = p.HighText;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.HighText;
                    btnPriorityToggle.BackColor = isDark ? Color.FromArgb(51, 24, 28) : p.BrushRowHigh.Color;
                    break;
                case "LOW":
                    btnPriorityToggle.Text = "낮음 ▼";
                    btnPriorityToggle.ForeColor = p.TextMuted;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.ButtonBorder;
                    btnPriorityToggle.BackColor = p.ButtonBg;
                    break;
                case "NORMAL":
                default:
                    btnPriorityToggle.Text = "보통 ▼";
                    btnPriorityToggle.ForeColor = p.Accent;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.Accent;
                    btnPriorityToggle.BackColor = isDark ? Color.FromArgb(24, 40, 56) : p.BrushBadgeOpen.Color;
                    break;
            }
        }

        // --- 인라인 텍스트 및 속성 편집 동기화 ---

        private void txtDetail_TextChanged(object sender, EventArgs e)
        {
            if (_isBinding || _selectedEntry == null) return;

            _selectedEntry.Title = txtTitle.Text;
            _selectedEntry.Tags = txtTags.Text;
            _selectedEntry.Content = txtContent.Text;
            _selectedEntry.Memo = txtMemo.Text;
            _selectedEntry.Touch();
            UpdateLastUpdatedText(_selectedEntry.LastUpdated);

            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void dtpDate_ValueChanged(object sender, EventArgs e)
        {
            if (_isBinding || _selectedEntry == null) return;
            _selectedEntry.Date = dtpDate.Value;
            _selectedEntry.Touch();
            UpdateLastUpdatedText(_selectedEntry.LastUpdated);
            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void btnStatusToggle_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;
            _menuStatus.Show(btnStatusToggle, 0, btnStatusToggle.Height);
        }

        private void SetEntryStatus(string newStatus)
        {
            if (_selectedEntry == null) return;

            _selectedEntry.Status = newStatus;
            _selectedEntry.Touch();
            UpdateLastUpdatedText(_selectedEntry.LastUpdated);
            UpdateStatusButtonUI(newStatus);

            OlvWorkLog.RefreshObject(_selectedEntry);
            UpdateStatsHud();
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void btnPriorityToggle_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;
            _menuPriority.Show(btnPriorityToggle, 0, btnPriorityToggle.Height);
        }

        private void SetEntryPriority(string newPriority)
        {
            if (_selectedEntry == null) return;

            _selectedEntry.Priority = newPriority;
            _selectedEntry.Touch();
            UpdateLastUpdatedText(_selectedEntry.LastUpdated);
            UpdatePriorityButtonUI(newPriority);

            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void UpdateLastUpdatedText(DateTime dt)
        {
            lblLastUpdated.Text = $"수정: {dt:MM-dd HH:mm}";
            _toolTip.SetToolTip(lblLastUpdated, $"업무 마지막 수정 일시: {dt:yyyy-MM-dd HH:mm:ss}");
        }

        private void btnSaveEntry_Click(object sender, EventArgs e)
        {
            SaveData();
            MessageBox.Show("업무 로그가 안전하게 저장되었습니다.", "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnDeleteEntry_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;

            var res = MessageBox.Show($"정말 [#{_selectedEntry.No} - {_selectedEntry.Title}] 항목을 삭제하시겠습니까?\n첨부된 스크린샷 이미지도 함께 정리됩니다.",
                "업무 삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            // 연결된 이미지 삭제
            if (_selectedEntry.ImagePaths != null && _selectedEntry.ImagePaths.Count > 0)
            {
                _repo.DeleteImages(_selectedEntry.ImagePaths);
            }

            _items.Remove(_selectedEntry);
            OlvWorkLog.RemoveObject(_selectedEntry);
            SaveData();
            UpdateStatsHud();

            if (OlvWorkLog.GetItemCount() > 0)
            {
                var next = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                OlvWorkLog.SelectObject(next);
                if (next != null) BindDetailView(next);
                else ClearDetailView();
            }
            else
            {
                ClearDetailView();
            }
        }

        private void btnAddNew_Click(object sender, EventArgs e)
        {
            // 새 업무 등록 시 현재 필터로 인해 새로 생성된 항목이 목록에서 가려지는 현상 원천 방지
            if (_quickFilter != "ALL")
            {
                _quickFilter = "ALL";
                UpdateQuickFilterButtonsUI();
            }
            if (!string.IsNullOrEmpty(txtSearch.Text))
            {
                txtSearch.Text = "";
            }

            var newEntry = _service.CreateNewEntry(_items);
            _items.Add(newEntry);
            SaveData();
            UpdateStatsHud();
            ApplyFilter();

            int newIdx = OlvWorkLog.IndexOf(newEntry);
            if (newIdx >= 0)
            {
                OlvWorkLog.SelectedIndex = newIdx;
            }
            else
            {
                OlvWorkLog.SelectObject(newEntry);
            }
            OlvWorkLog.EnsureModelVisible(newEntry);
            BindDetailView(newEntry);
            txtTitle.Focus();
            txtTitle.SelectAll();
        }

        // --- 스크린샷 & 고화질 딥 줌 뷰어 시스템 ---

        private void BuildThumbnailStrip()
        {
            // 기존 썸네일 컨트롤 안전 정리
            foreach (Control c in flowThumbnails.Controls)
            {
                if (c is Button btn && btn.Image != null)
                {
                    btn.Image.Dispose();
                }
                c.Dispose();
            }
            flowThumbnails.Controls.Clear();

            if (_selectedEntry == null || _selectedEntry.ImagePaths == null || _selectedEntry.ImagePaths.Count == 0)
            {
                lblImageTitle.Text = "📸 캡처 (0장)";
                _currentViewerImage?.Dispose();
                _currentViewerImage = null;
                zoomViewer.ClearImage();
                _currentImageIndex = -1;
                flowThumbnails.Visible = false;
                return;
            }

            int count = _selectedEntry.ImagePaths.Count;
            lblImageTitle.Text = $"📸 캡처 ({count}장)";
            flowThumbnails.Visible = (count > 1); // 1장 이하일 때는 하단 바 숨겨서 세로 높이 극대화


            for (int i = 0; i < count; i++)
            {
                int idx = i;
                string fileName = _selectedEntry.ImagePaths[i];
                string fullPath = _repo.GetFullImagePath(fileName);

                var btnThumb = new Button
                {
                    Size = new Size(54, 42),
                    Margin = new Padding(2, 2, 4, 2),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = (i == 0) ? Color.FromArgb(0, 120, 215) : Color.FromArgb(30, 36, 44),
                    Cursor = Cursors.Hand,
                    Text = $"#{i + 1}",
                    ForeColor = Color.White,
                    Font = new Font("맑은 고딕", 7.5F, FontStyle.Bold),
                    ImageAlign = ContentAlignment.MiddleCenter,
                    TextImageRelation = TextImageRelation.Overlay
                };
                btnThumb.FlatAppearance.BorderSize = 1;
                btnThumb.FlatAppearance.BorderColor = Color.FromArgb(50, 60, 75);

                if (File.Exists(fullPath))
                {
                    try
                    {
                        using (var stream = new MemoryStream(File.ReadAllBytes(fullPath)))
                        using (var orig = Image.FromStream(stream))
                        {
                            btnThumb.Image = orig.GetThumbnailImage(50, 38, null, IntPtr.Zero);
                        }
                    }
                    catch { }
                }

                btnThumb.Click += (s, e) => LoadImageToViewer(idx);
                flowThumbnails.Controls.Add(btnThumb);
            }

            // 기본으로 첫 번째 이미지 로드
            LoadImageToViewer(0);
        }

        private void LoadImageToViewer(int index)
        {
            if (_selectedEntry == null || _selectedEntry.ImagePaths == null || index < 0 || index >= _selectedEntry.ImagePaths.Count)
            {
                _currentViewerImage?.Dispose();
                _currentViewerImage = null;
                zoomViewer.ClearImage();
                _currentImageIndex = -1;
                return;
            }

            _currentImageIndex = index;
            string fileName = _selectedEntry.ImagePaths[index];
            string fullPath = _repo.GetFullImagePath(fileName);

            if (File.Exists(fullPath))
            {
                try
                {
                    _currentViewerImage?.Dispose();
                    // 원본 바이트 배열을 메모리로 읽어 독립적인 Bitmap 생성 (파일 락 방지)
                    using (var ms = new MemoryStream(File.ReadAllBytes(fullPath)))
                    {
                        _currentViewerImage = new Bitmap(Image.FromStream(ms));
                    }
                    zoomViewer.SetImage(_currentViewerImage, fullPath, autoFit: true);
                }
                catch (Exception ex)
                {
                    LogException(ex, Level.Error);
                }
            }
            else
            {
                zoomViewer.ClearImage();
            }

            // 썸네일 버튼 하이라이트 갱신
            for (int i = 0; i < flowThumbnails.Controls.Count; i++)
            {
                if (flowThumbnails.Controls[i] is Button btn)
                {
                    btn.BackColor = (i == index) ? Color.FromArgb(0, 150, 255) : Color.FromArgb(30, 36, 44);
                }
            }
        }

        private async void PasteClipboardImage()
        {
            if (_selectedEntry == null)
            {
                MessageBox.Show("스크린샷을 첨부할 업무 항목을 먼저 선택해주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if ((DateTime.Now - _lastPasteTime).TotalMilliseconds < 800) return;
            _lastPasteTime = DateTime.Now;

            if (!Clipboard.ContainsImage() && !Clipboard.ContainsFileDropList())
            {
                MessageBox.Show("클립보드에 이미지가 없습니다.\r\n화면 캡처(Win+Shift+S 등) 또는 이미지 파일 복사(Ctrl+C) 후 다시 붙여넣어 주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Image clipImg = null;
                if (Clipboard.ContainsImage())
                {
                    clipImg = Clipboard.GetImage();
                }
                else if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList();
                    foreach (string f in files)
                    {
                        string ext = Path.GetExtension(f)?.ToLower();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                        {
                            try
                            {
                                using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read))
                                using (var orig = Image.FromStream(fs))
                                {
                                    clipImg = new Bitmap(orig);
                                }
                                break;
                            }
                            catch { }
                        }
                    }
                }

                if (clipImg == null) return;
                Bitmap safeBmp = new Bitmap(clipImg);
                clipImg.Dispose();

                int nextIndex = _selectedEntry.ImagePaths.Count + 1;
                string fileName = await _repo.SaveImageAsync(safeBmp, _selectedEntry.No, nextIndex);
                safeBmp.Dispose();

                if (fileName != null)
                {
                    _selectedEntry.ImagePaths.Add(fileName);
                    _selectedEntry.Touch();

                    OlvWorkLog.RefreshObject(_selectedEntry);
                    BuildThumbnailStrip();
                    // 방금 추가된 마지막 이미지로 전환
                    LoadImageToViewer(_selectedEntry.ImagePaths.Count - 1);
                    SaveData();
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show("이미지 저장 중 오류가 발생했습니다: " + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnToggleText_Click(object sender, EventArgs e)
        {
            var p = CurrentPalette;
            splitDetail.Panel1Collapsed = !splitDetail.Panel1Collapsed;
            btnToggleText.Text = splitDetail.Panel1Collapsed ? "▼ 본문 펼치기" : "▲ 본문 접기";
            btnToggleText.ForeColor = splitDetail.Panel1Collapsed ? p.StatusIngText : p.Accent;
        }

        private void btnPasteImage_Click(object sender, EventArgs e) => PasteClipboardImage();

        private void btnActualSize_Click(object sender, EventArgs e) => zoomViewer.ZoomToActualSize();

        private void btnFitScreen_Click(object sender, EventArgs e) => zoomViewer.FitToScreen();

        private void btnPopout_Click(object sender, EventArgs e)
        {
            if (_currentViewerImage == null || zoomViewer.CurrentImage == null)
            {
                MessageBox.Show("팝아웃할 스크린샷이 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string title = _selectedEntry != null ? $"[#{_selectedEntry.No}] {_selectedEntry.Title}" : "";
            var popup = new WorkLogImagePopupForm(_currentViewerImage, zoomViewer.CurrentFilePath, title);
            popup.Show(this);
        }

        private void btnCopyImage_Click(object sender, EventArgs e) => zoomViewer.CopyToClipboard();

        private void btnOpenExternal_Click(object sender, EventArgs e) => zoomViewer.OpenInExternalViewer();

        private void btnDeleteImage_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null || _currentImageIndex < 0 || _currentImageIndex >= _selectedEntry.ImagePaths.Count)
                return;

            string fileName = _selectedEntry.ImagePaths[_currentImageIndex];
            var res = MessageBox.Show($"현재 스크린샷 ({fileName})을 삭제하시겠습니까?", "스크린샷 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            _repo.DeleteImages(new List<string> { fileName });
            _selectedEntry.ImagePaths.RemoveAt(_currentImageIndex);
            _selectedEntry.Touch();

            OlvWorkLog.RefreshObject(_selectedEntry);
            BuildThumbnailStrip();
            SaveData();
        }

        // --- 1-Click 일일 업무 보고서 생성기 ---

        private void btnDailyReport_Click(object sender, EventArgs e)
        {
            string report = _service.GenerateDailyReport(_items);
            Clipboard.SetText(report);
            MessageBox.Show("오늘의 일일 업무 보고서가 클립보드에 복사되었습니다!\r\n\r\n메신저(Slack, Teams, 잔디)나 메일에 바로 [Ctrl+V] 하세요.",
                "보고서 복사 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // --- 폰트 크기 조절 ---

        private void UpdateFontSize(float size)
        {
            if (_data == null) return;
            _data.FontSize = size;

            _regularFont?.Dispose();
            _boldFont?.Dispose();

            _regularFont = new Font("맑은 고딕", _data.FontSize, FontStyle.Regular);
            _boldFont = new Font("맑은 고딕", _data.FontSize, FontStyle.Bold);

            OlvWorkLog.Font = _regularFont;
            OlvWorkLog.RowHeight = (int)(_data.FontSize * 3.0);
            OlvWorkLog.BuildList(true);
            OlvWorkLog.Refresh();
        }

        private void btnZoomIn_Click(object sender, EventArgs e)
        {
            if (_data == null) return;
            UpdateFontSize(_service.ClampFontSize(_data.FontSize, 1f));
            SaveData();
        }

        private void btnZoomOut_Click(object sender, EventArgs e)
        {
            if (_data == null) return;
            UpdateFontSize(_service.ClampFontSize(_data.FontSize, -1f));
            SaveData();
        }

        // --- 상세 본문/메모 폰트 크기 조절 ---

        private void UpdateDetailFontSize(float size)
        {
            if (_data == null) return;
            _detailFontSize = _service.ClampFontSize(size, 0);
            _data.DetailFontSize = _detailFontSize;

            _detailFont?.Dispose();
            _detailFont = new Font("맑은 고딕", _detailFontSize, FontStyle.Regular);

            txtContent.Font = _detailFont;
            txtMemo.Font = _detailFont;
        }

        private void btnDetailZoomIn_Click(object sender, EventArgs e)
        {
            UpdateDetailFontSize(_detailFontSize + 1f);
            SaveData();
        }

        private void btnDetailZoomOut_Click(object sender, EventArgs e)
        {
            UpdateDetailFontSize(_detailFontSize - 1f);
            SaveData();
        }

        // --- 폼 종료 자원 정리 ---

        private void WorkLogForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            ThemeManager.ActiveModeChanged -= OnWorkLogThemeChanged;
            SaveData();

            _searchDebounceTimer?.Dispose();
            _saveDebounceTimer?.Dispose();
            _regularFont?.Dispose();
            _boldFont?.Dispose();
            _detailFont?.Dispose();
            _currentViewerImage?.Dispose();
            _toolTip?.Dispose();
            _menuStatus?.Dispose();
            _menuPriority?.Dispose();
            _titleWrapperPath?.Dispose();
            _titleWrapperPath = null;
            _badgePath?.Dispose();
            _badgePath = null;

            // 썸네일 해제
            foreach (Control c in flowThumbnails.Controls)
            {
                if (c is Button btn && btn.Image != null)
                {
                    btn.Image.Dispose();
                }
            }
        }
    }
}