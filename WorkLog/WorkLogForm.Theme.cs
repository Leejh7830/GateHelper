using System;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper
{
    public partial class WorkLogForm
    {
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

            private Pen _penStatusOpen;
            private Pen _penStatusIng;
            private Pen _penStatusDone;
            private Pen _penStatusFixed;
            private SolidBrush _brushAccent;
            private SolidBrush _brushHighText;
            private SolidBrush _brushTextPrimary;
            private SolidBrush _brushTextSecondary;
            private SolidBrush _brushTextMuted;
            private SolidBrush _brushOverdueText;
            private SolidBrush _brushDoneText;
            private SolidBrush _brushDateOverdueText;
            private SolidBrush _brushImageCountText;
            private SolidBrush _brushStatusOpenText;
            private SolidBrush _brushStatusIngText;
            private SolidBrush _brushStatusDoneText;
            private SolidBrush _brushStatusFixedText;

            public Pen PenStatusOpen => _penStatusOpen ?? (_penStatusOpen = new Pen(StatusOpenText, 1f));
            public Pen PenStatusIng => _penStatusIng ?? (_penStatusIng = new Pen(StatusIngText, 1f));
            public Pen PenStatusDone => _penStatusDone ?? (_penStatusDone = new Pen(StatusDoneText, 1f));
            public Pen PenStatusFixed => _penStatusFixed ?? (_penStatusFixed = new Pen(StatusFixedText, 1f));
            public SolidBrush BrushAccent => _brushAccent ?? (_brushAccent = new SolidBrush(Accent));
            public SolidBrush BrushHighText => _brushHighText ?? (_brushHighText = new SolidBrush(HighText));
            public SolidBrush BrushTextPrimary => _brushTextPrimary ?? (_brushTextPrimary = new SolidBrush(TextPrimary));
            public SolidBrush BrushTextSecondary => _brushTextSecondary ?? (_brushTextSecondary = new SolidBrush(TextSecondary));
            public SolidBrush BrushTextMuted => _brushTextMuted ?? (_brushTextMuted = new SolidBrush(TextMuted));
            public SolidBrush BrushOverdueText => _brushOverdueText ?? (_brushOverdueText = new SolidBrush(OverdueText));
            public SolidBrush BrushDoneText => _brushDoneText ?? (_brushDoneText = new SolidBrush(DoneText));
            public SolidBrush BrushDateOverdueText => _brushDateOverdueText ?? (_brushDateOverdueText = new SolidBrush(DateOverdueText));
            public SolidBrush BrushImageCountText => _brushImageCountText ?? (_brushImageCountText = new SolidBrush(ImageCountText));
            public SolidBrush BrushStatusOpenText => _brushStatusOpenText ?? (_brushStatusOpenText = new SolidBrush(StatusOpenText));
            public SolidBrush BrushStatusIngText => _brushStatusIngText ?? (_brushStatusIngText = new SolidBrush(StatusIngText));
            public SolidBrush BrushStatusDoneText => _brushStatusDoneText ?? (_brushStatusDoneText = new SolidBrush(StatusDoneText));
            public SolidBrush BrushStatusFixedText => _brushStatusFixedText ?? (_brushStatusFixedText = new SolidBrush(StatusFixedText));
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

        private static readonly WorkLogPalette PaletteCyan = CreateDarkWorkLogPalette(
            Color.FromArgb(14, 22, 36), Color.FromArgb(18, 36, 56), Color.FromArgb(16, 28, 46),
            Color.FromArgb(24, 46, 70), Color.FromArgb(38, 72, 104), Color.FromArgb(56, 189, 248),
            Color.FromArgb(24, 52, 78), Color.FromArgb(18, 30, 46), Color.FromArgb(28, 48, 72));

        private static readonly WorkLogPalette PaletteViolet = CreateDarkWorkLogPalette(
            Color.FromArgb(20, 17, 38), Color.FromArgb(30, 24, 56), Color.FromArgb(25, 21, 46),
            Color.FromArgb(38, 30, 70), Color.FromArgb(62, 50, 108), Color.FromArgb(167, 139, 250),
            Color.FromArgb(44, 34, 82), Color.FromArgb(28, 24, 48), Color.FromArgb(42, 36, 72));

        private static readonly WorkLogPalette PaletteEmerald = CreateDarkWorkLogPalette(
            Color.FromArgb(12, 28, 25), Color.FromArgb(14, 42, 38), Color.FromArgb(13, 34, 30),
            Color.FromArgb(20, 54, 48), Color.FromArgb(34, 82, 72), Color.FromArgb(52, 211, 153),
            Color.FromArgb(20, 62, 54), Color.FromArgb(18, 36, 32), Color.FromArgb(28, 56, 50));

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
                    case AppThemeMode.Cyan: return PaletteCyan;
                    case AppThemeMode.Violet: return PaletteViolet;
                    case AppThemeMode.Emerald: return PaletteEmerald;
                    default: return PaletteDark;
                }
            }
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

            pnlDetailHeader.BackColor = p.CanvasBg;
            pnlDetailActions.BackColor = p.CanvasBg;
            pnlTitleTag.BackColor = p.CanvasBg;
            pnlTitleWrapper.BackColor = p.CanvasBg;
            lblDetailNo.BackColor = p.CanvasBg;
            lblTitleBadge.BackColor = p.CanvasBg;
            lblLastUpdated.ForeColor = p.TextMuted;

            if (_pnlPropertyBar != null) _pnlPropertyBar.BackColor = p.CanvasBg;
            if (_pnlModernTabs != null)
            {
                _pnlModernTabs.BackColor = p.CanvasBg;
                _pnlModernTabs.Invalidate();
            }
            if (_pnlEditorHost != null) _pnlEditorHost.BackColor = p.CanvasBg;
            if (_txtEditNo != null)
            {
                _txtEditNo.BackColor = p.InputBg;
                _txtEditNo.ForeColor = p.Accent;
            }
            UpdateModernTabStyles();

            txtTitle.BackColor = p.CanvasBg;
            txtTitle.ForeColor = p.TextPrimary;
            txtTags.BackColor = p.InputBg;
            txtTags.ForeColor = p.TextSecondary;

            tabContent.BackColor = p.CanvasBg;
            tabMemo.BackColor = p.CanvasBg;
            txtContent.BackColor = p.CanvasBg;
            txtContent.ForeColor = p.TextPrimary;
            txtMemo.BackColor = p.CanvasBg;
            txtMemo.ForeColor = p.TextPrimary;

            pnlImageBar.BackColor = p.CanvasBg;
            if (_flowImageActions != null) _flowImageActions.BackColor = p.CanvasBg;
            lblImageTitle.ForeColor = p.TextSecondary;
            flowThumbnails.BackColor = p.ToolbarBg;

            Button[] subtleBtns = { btnZoomIn, btnZoomOut, btnDetailZoomIn, btnDetailZoomOut };
            foreach (var b in subtleBtns)
            {
                b.BackColor = p.ButtonBg;
                b.ForeColor = p.TextPrimary;
                b.FlatAppearance.BorderColor = p.ButtonBorder;
            }

            // 시안 A 고스트 이미지 툴바 버튼 (배경 투명/캔버스 일체화 + 호버 시 은은한 하이라이트)
            Button[] ghostImgBtns = { btnToggleText, btnActualSize, btnFitScreen, btnPopout, btnCopyImage, btnOpenExternal };
            foreach (var b in ghostImgBtns)
            {
                b.BackColor = p.CanvasBg;
                b.ForeColor = p.TextSecondary;
                b.FlatAppearance.MouseOverBackColor = p.ToolbarBg;
            }
            btnToggleText.ForeColor = splitDetail.Panel1Collapsed ? p.StatusIngText : p.Accent;

            btnPasteImage.BackColor = p.ButtonBg;
            btnPasteImage.ForeColor = p.Accent;
            btnPasteImage.FlatAppearance.BorderColor = p.Accent;

            btnSaveEntry.BackColor = isDark ? Color.FromArgb(24, 118, 72) : Color.FromArgb(26, 148, 78);
            btnSaveEntry.ForeColor = Color.White;
            btnSaveEntry.FlatAppearance.BorderSize = 0;

            // 시안 A 고스트 아웃라인 삭제 버튼 (시각적 피로도 최소화)
            btnDeleteEntry.BackColor = p.CanvasBg;
            btnDeleteEntry.ForeColor = isDark ? Color.FromArgb(255, 118, 118) : p.HighText;
            btnDeleteEntry.FlatAppearance.BorderColor = isDark ? Color.FromArgb(255, 118, 118) : p.HighText;
            btnDeleteEntry.FlatAppearance.BorderSize = 1;

            btnDeleteImage.BackColor = p.CanvasBg;
            btnDeleteImage.ForeColor = isDark ? Color.FromArgb(255, 118, 118) : p.HighText;
            btnDeleteImage.FlatAppearance.MouseOverBackColor = isDark ? Color.FromArgb(65, 25, 30) : Color.FromArgb(248, 226, 228);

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
    }
}
