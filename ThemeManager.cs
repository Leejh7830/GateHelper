using BrightIdeasSoftware;
using MaterialSkin;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

public enum AppThemeMode
{
    Dark,
    Light,
    RetroPaper,
    Nord,
    Forest,
    Amber,
    Sage,
    Cyan,
    Violet,
    Emerald
}

public class ThemeManager
{
    private readonly MaterialSkinManager _materialSkinManager;
    private readonly ContextMenuStrip _contextMenuStrip;
    private readonly ColorScheme _defaultColorScheme;
    private readonly ColorScheme _retroColorScheme;
    private readonly ColorScheme _nordColorScheme;
    private readonly ColorScheme _forestColorScheme;
    private readonly ColorScheme _amberColorScheme;
    private readonly ColorScheme _sageColorScheme;
    private readonly ColorScheme _cyanColorScheme;
    private readonly ColorScheme _violetColorScheme;
    private readonly ColorScheme _emeraldColorScheme;

    private AppThemeMode _currentMode;

    // 전역 현재 테마 상태 및 실시간 변경 알림 (DashboardForm, WorkLogForm 등 서브 폼 동기화용)
    public static AppThemeMode ActiveMode { get; private set; } = AppThemeMode.Dark;
    public static event Action<AppThemeMode> ActiveModeChanged;

    public static Color GetIconAccentColor(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.RetroPaper: return RetroNavy;
            case AppThemeMode.Nord: return Color.FromArgb(136, 192, 208);
            case AppThemeMode.Forest: return Color.FromArgb(82, 183, 136);
            case AppThemeMode.Amber: return Color.FromArgb(245, 158, 11);
            case AppThemeMode.Sage: return Color.FromArgb(75, 115, 102);
            case AppThemeMode.Cyan: return Color.FromArgb(56, 189, 248);
            case AppThemeMode.Violet: return Color.FromArgb(167, 139, 250);
            case AppThemeMode.Emerald: return Color.FromArgb(52, 211, 153);
            case AppThemeMode.Light: return Color.FromArgb(63, 81, 181);
            case AppThemeMode.Dark:
            default: return Color.FromArgb(92, 107, 192);
        }
    }

    /// <summary>
    /// 7종 테마별 서버 목록 즐겨찾기 강조 텍스트 색상 (배경 대비 최적화)
    /// </summary>
    public static Color GetFavoriteHighlightColor(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.Nord: return Color.FromArgb(136, 192, 208);       // 프로스트 시안
            case AppThemeMode.Forest: return Color.FromArgb(116, 198, 157);     // 브라이트 민트
            case AppThemeMode.Amber: return Color.FromArgb(251, 191, 36);       // 허니 앰버
            case AppThemeMode.RetroPaper: return Color.FromArgb(201, 42, 71);   // 레트로 크림슨
            case AppThemeMode.Sage: return Color.FromArgb(194, 89, 56);         // 딥 테라코타
            case AppThemeMode.Cyan: return Color.FromArgb(56, 189, 248);         // 네온 시안
            case AppThemeMode.Violet: return Color.FromArgb(196, 181, 253);      // 네온 바이올렛
            case AppThemeMode.Emerald: return Color.FromArgb(52, 211, 153);      // 네온 에메랄드
            case AppThemeMode.Light: return Color.FromArgb(40, 53, 147);        // 딥 인디고
            case AppThemeMode.Dark:
            default: return Color.FromArgb(255, 209, 102);                      // 웜 골드
        }
    }

    private sealed class ThemePreferenceModel
    {
        public string ThemeMode { get; set; }
    }

    private static string GetThemeFilePath()
    {
        return Path.Combine(Application.StartupPath, "_meta", "theme.json");
    }

    public static AppThemeMode LoadThemePreference()
    {
        try
        {
            string path = GetThemeFilePath();
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var model = JsonConvert.DeserializeObject<ThemePreferenceModel>(json);
                if (model != null && Enum.TryParse(model.ThemeMode, true, out AppThemeMode parsed))
                {
                    return parsed;
                }
            }
        }
        catch { }
        return AppThemeMode.Dark;
    }

    public static void SaveThemePreference(AppThemeMode mode)
    {
        try
        {
            string folder = Path.Combine(Application.StartupPath, "_meta");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            string json = JsonConvert.SerializeObject(new ThemePreferenceModel { ThemeMode = mode.ToString() }, Formatting.Indented);
            File.WriteAllText(GetThemeFilePath(), json);
        }
        catch { }
    }

    // 레트로 페이퍼 팔레트 (크림 페이퍼 + 딥 네이비)
    public static readonly Color RetroBg = Color.FromArgb(236, 234, 226);       // #ECEAE2
    public static readonly Color RetroSurface = Color.FromArgb(247, 246, 241);  // #F7F6F1
    public static readonly Color RetroNavy = Color.FromArgb(43, 51, 72);        // #2B3348
    public static readonly Color RetroText = Color.FromArgb(31, 36, 48);        // #1F2430

    public ThemeManager(MaterialSkinManager materialSkinManager, ContextMenuStrip contextMenuStrip)
    {
        _materialSkinManager = materialSkinManager;
        _contextMenuStrip = contextMenuStrip;
        _defaultColorScheme = materialSkinManager.ColorScheme;
        _retroColorScheme = new ColorScheme(
            RetroNavy,
            Color.FromArgb(30, 36, 52),
            Color.FromArgb(72, 84, 114),
            Color.FromArgb(230, 57, 86),
            TextShade.WHITE);

        _nordColorScheme = new ColorScheme(
            Color.FromArgb(59, 66, 82),    // #3B4252
            Color.FromArgb(46, 52, 64),    // #2E3440
            Color.FromArgb(76, 86, 106),   // #4C566A
            Color.FromArgb(136, 192, 208), // #88C0D0
            TextShade.WHITE);

        _forestColorScheme = new ColorScheme(
            Color.FromArgb(27, 67, 50),    // #1B4332
            Color.FromArgb(19, 46, 35),    // #132E23
            Color.FromArgb(45, 106, 79),   // #2D6A4F
            Color.FromArgb(82, 183, 136),  // #52B788
            TextShade.WHITE);

        _amberColorScheme = new ColorScheme(
            Color.FromArgb(58, 47, 40),    // #3A2F28
            Color.FromArgb(38, 31, 26),    // #261F1A
            Color.FromArgb(87, 69, 55),    // #574537
            Color.FromArgb(245, 158, 11),  // #F59E0B
            TextShade.WHITE);

        _sageColorScheme = new ColorScheme(
            Color.FromArgb(75, 115, 102),  // #4B7366
            Color.FromArgb(58, 90, 80),    // #3A5A50
            Color.FromArgb(107, 148, 134), // #6B9486
            Color.FromArgb(217, 119, 87),  // #D97757
            TextShade.WHITE);

        _cyanColorScheme = new ColorScheme(
            Color.FromArgb(18, 36, 56),    // #122438 딥 네이비
            Color.FromArgb(11, 22, 36),    // #0B1624 타이틀바
            Color.FromArgb(28, 62, 92),    // #1C3E5C 라이트 프라이머리
            Color.FromArgb(56, 189, 248),  // #38BDF8 시안
            TextShade.WHITE);

        _violetColorScheme = new ColorScheme(
            Color.FromArgb(30, 24, 56),    // #1E1838 딥 인디고
            Color.FromArgb(18, 14, 36),    // #120E24 타이틀바
            Color.FromArgb(52, 40, 94),    // #34285E 라이트 프라이머리
            Color.FromArgb(167, 139, 250), // #A78BFA 바이올렛
            TextShade.WHITE);

        _emeraldColorScheme = new ColorScheme(
            Color.FromArgb(14, 42, 38),    // #0E2A26 딥 슬레이트
            Color.FromArgb(9, 27, 24),     // #091B18 타이틀바
            Color.FromArgb(24, 68, 60),    // #18443C 라이트 프라이머리
            Color.FromArgb(52, 211, 153),  // #34D399 에메랄드
            TextShade.WHITE);

        _currentMode = materialSkinManager.Theme == MaterialSkinManager.Themes.DARK
            ? AppThemeMode.Dark
            : AppThemeMode.Light;

        if (_contextMenuStrip != null)
        {
            _contextMenuStrip.Opening -= ContextMenuStrip_Opening;
            _contextMenuStrip.Opening += ContextMenuStrip_Opening;
            _contextMenuStrip.RenderMode = ToolStripRenderMode.Professional;
        }
    }

    public static bool IsDarkBased(AppThemeMode mode)
    {
        return mode == AppThemeMode.Dark
            || mode == AppThemeMode.Nord
            || mode == AppThemeMode.Forest
            || mode == AppThemeMode.Amber
            || mode == AppThemeMode.Cyan
            || mode == AppThemeMode.Violet
            || mode == AppThemeMode.Emerald;
    }

    public AppThemeMode CurrentMode => _currentMode;
    public bool IsDarkMode => IsDarkBased(_currentMode);
    public bool IsRetroPaper => _currentMode == AppThemeMode.RetroPaper;

    public void SetTheme(bool newIsDarkMode, PictureBox settingPictureBox, ObjectListView OLV, Form hostForm = null, bool persist = true)
    {
        SetThemeMode(newIsDarkMode ? AppThemeMode.Dark : AppThemeMode.Light, hostForm, settingPictureBox, OLV, persist);
    }

    public void SetThemeMode(AppThemeMode mode, Form hostForm, PictureBox settingPictureBox, ObjectListView OLV, bool persist = true)
    {
        _currentMode = mode;
        ActiveMode = mode;

        if (persist)
        {
            SaveThemePreference(mode);
        }

        switch (mode)
        {
            case AppThemeMode.RetroPaper:
                _materialSkinManager.ColorScheme = _retroColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.LIGHT;
                break;
            case AppThemeMode.Nord:
                _materialSkinManager.ColorScheme = _nordColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;
                break;
            case AppThemeMode.Forest:
                _materialSkinManager.ColorScheme = _forestColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;
                break;
            case AppThemeMode.Amber:
                _materialSkinManager.ColorScheme = _amberColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;
                break;
            case AppThemeMode.Sage:
                _materialSkinManager.ColorScheme = _sageColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.LIGHT;
                break;
            case AppThemeMode.Cyan:
                _materialSkinManager.ColorScheme = _cyanColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;
                break;
            case AppThemeMode.Violet:
                _materialSkinManager.ColorScheme = _violetColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;
                break;
            case AppThemeMode.Emerald:
                _materialSkinManager.ColorScheme = _emeraldColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;
                break;
            case AppThemeMode.Light:
                _materialSkinManager.ColorScheme = _defaultColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.LIGHT;
                break;
            case AppThemeMode.Dark:
            default:
                _materialSkinManager.ColorScheme = _defaultColorScheme;
                _materialSkinManager.Theme = MaterialSkinManager.Themes.DARK;
                break;
        }

        if (hostForm != null)
        {
            ApplyHostSurfacePalette(hostForm, mode, OLV);
        }

        ApplyContextMenuStripTheme(_contextMenuStrip);
        ForceRedrawObjectListView(OLV);

        if (settingPictureBox != null)
            settingPictureBox.Invalidate();

        ActiveModeChanged?.Invoke(mode);
    }

    private void ApplyHostSurfacePalette(Form hostForm, AppThemeMode mode, ObjectListView olv)
    {
        // MaterialSkin 컨트롤(MaterialTextBox2, MaterialComboBox 등)의 내부 Win32 배경색 충돌을 막기 위해
        // Form/TabPage/GroupBox의 BackColor는 MaterialSkinManager 네이티브 엔진에 맡기고 강제 덮어쓰기를 하지 않습니다.
        if (olv != null)
        {
            switch (mode)
            {
                case AppThemeMode.RetroPaper:
                    olv.BackColor = RetroSurface;
                    olv.ForeColor = RetroText;
                    olv.AlternateRowBackColor = RetroBg;
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Sage:
                    olv.BackColor = Color.FromArgb(247, 251, 249);
                    olv.ForeColor = Color.FromArgb(31, 45, 40);
                    olv.AlternateRowBackColor = Color.FromArgb(236, 244, 240);
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Nord:
                    olv.BackColor = Color.FromArgb(46, 52, 64);
                    olv.ForeColor = Color.FromArgb(236, 239, 244);
                    olv.AlternateRowBackColor = Color.FromArgb(54, 61, 75);
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Forest:
                    olv.BackColor = Color.FromArgb(20, 40, 31);
                    olv.ForeColor = Color.FromArgb(232, 245, 238);
                    olv.AlternateRowBackColor = Color.FromArgb(26, 50, 39);
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Amber:
                    olv.BackColor = Color.FromArgb(36, 29, 24);
                    olv.ForeColor = Color.FromArgb(245, 239, 230);
                    olv.AlternateRowBackColor = Color.FromArgb(46, 37, 31);
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Cyan:
                    olv.BackColor = Color.FromArgb(14, 22, 36);
                    olv.ForeColor = Color.FromArgb(224, 242, 254);
                    olv.AlternateRowBackColor = Color.FromArgb(20, 32, 50);
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Violet:
                    olv.BackColor = Color.FromArgb(20, 17, 38);
                    olv.ForeColor = Color.FromArgb(237, 233, 254);
                    olv.AlternateRowBackColor = Color.FromArgb(29, 24, 54);
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Emerald:
                    olv.BackColor = Color.FromArgb(12, 28, 25);
                    olv.ForeColor = Color.FromArgb(209, 250, 229);
                    olv.AlternateRowBackColor = Color.FromArgb(18, 40, 36);
                    olv.UseAlternatingBackColors = true;
                    break;
                case AppThemeMode.Light:
                    olv.UseAlternatingBackColors = false;
                    olv.BackColor = Color.White;
                    olv.ForeColor = Color.Black;
                    break;
                case AppThemeMode.Dark:
                default:
                    olv.UseAlternatingBackColors = false;
                    olv.BackColor = Color.FromArgb(38, 38, 38);
                    olv.ForeColor = Color.White;
                    break;
            }
        }

        // MaterialSkin 내부 컨트롤 포함 전체 깔끔한 재그리기 유도
        hostForm.Invalidate(true);
        hostForm.Update();
    }

    private void ContextMenuStrip_Opening(object sender, System.ComponentModel.CancelEventArgs e)
    {
        var cms = sender as ContextMenuStrip;
        if (cms == null) return;
        ApplyContextMenuStripTheme(cms);
    }

    private void ForceRedrawObjectListView(ObjectListView ovl)
    {
        if (ovl == null) return;
        ovl.BeginUpdate();
        ovl.HeaderControl?.Invalidate();
        ovl.Invalidate(true);
        if (ovl.Items.Count > 0)
            ovl.RedrawItems(0, ovl.Items.Count - 1, true);
        ovl.BuildList(true);
        ovl.EndUpdate();
        ovl.Refresh();
    }

    public void ApplyContextMenuStripTheme(ContextMenuStrip contextMenuStrip)
    {
        if (contextMenuStrip == null) return;

        contextMenuStrip.RenderMode = ToolStripRenderMode.Professional;
        contextMenuStrip.Renderer = new ThemeAwareToolStripRenderer(_currentMode);

        var bgColor = GetMenuBgColor(_currentMode);
        var textColor = GetMenuTextColor(_currentMode);

        contextMenuStrip.BackColor = bgColor;
        contextMenuStrip.ForeColor = textColor;

        ApplyColorsToItems(contextMenuStrip.Items, _currentMode, bgColor, textColor);
    }

    private static Color GetMenuBgColor(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.Dark: return Color.FromArgb(32, 32, 32);
            case AppThemeMode.Nord: return Color.FromArgb(46, 52, 64);
            case AppThemeMode.Forest: return Color.FromArgb(19, 46, 35);
            case AppThemeMode.Amber: return Color.FromArgb(38, 31, 26);
            case AppThemeMode.Cyan: return Color.FromArgb(14, 24, 38);
            case AppThemeMode.Violet: return Color.FromArgb(22, 18, 42);
            case AppThemeMode.Emerald: return Color.FromArgb(12, 30, 27);
            case AppThemeMode.RetroPaper: return RetroSurface;
            case AppThemeMode.Sage: return Color.FromArgb(245, 250, 247);
            default: return Color.White;
        }
    }

    private static Color GetMenuTextColor(AppThemeMode mode)
    {
        if (IsDarkBased(mode)) return Color.White;
        if (mode == AppThemeMode.RetroPaper) return RetroText;
        if (mode == AppThemeMode.Sage) return Color.FromArgb(31, 45, 40);
        return Color.Black;
    }

    private static Color GetMenuSelectedColor(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.Dark: return Color.FromArgb(60, 60, 60);
            case AppThemeMode.Nord: return Color.FromArgb(67, 76, 94);
            case AppThemeMode.Forest: return Color.FromArgb(35, 76, 58);
            case AppThemeMode.Amber: return Color.FromArgb(68, 54, 44);
            case AppThemeMode.Cyan: return Color.FromArgb(24, 52, 78);
            case AppThemeMode.Violet: return Color.FromArgb(44, 34, 82);
            case AppThemeMode.Emerald: return Color.FromArgb(20, 62, 54);
            case AppThemeMode.RetroPaper: return Color.FromArgb(224, 220, 208);
            case AppThemeMode.Sage: return Color.FromArgb(218, 234, 226);
            default: return Color.FromArgb(240, 240, 240);
        }
    }

    private static Color GetMenuBorderColor(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.Dark: return Color.FromArgb(80, 80, 80);
            case AppThemeMode.Nord: return Color.FromArgb(136, 192, 208);
            case AppThemeMode.Forest: return Color.FromArgb(82, 183, 136);
            case AppThemeMode.Amber: return Color.FromArgb(245, 158, 11);
            case AppThemeMode.Cyan: return Color.FromArgb(56, 189, 248);
            case AppThemeMode.Violet: return Color.FromArgb(167, 139, 250);
            case AppThemeMode.Emerald: return Color.FromArgb(52, 211, 153);
            case AppThemeMode.RetroPaper: return RetroNavy;
            case AppThemeMode.Sage: return Color.FromArgb(75, 115, 102);
            default: return Color.LightGray;
        }
    }

    private static void ApplyColorsToItems(ToolStripItemCollection items, AppThemeMode mode, Color bgColor, Color textColor)
    {
        foreach (ToolStripItem item in items)
        {
            item.ForeColor = textColor;
            item.BackColor = bgColor;

            var menuItem = item as ToolStripMenuItem;
            if (menuItem?.DropDownItems != null && menuItem.DropDownItems.Count > 0)
            {
                if (menuItem.DropDown is ToolStripDropDown dd)
                {
                    dd.RenderMode = ToolStripRenderMode.Professional;
                    dd.Renderer = new ThemeAwareToolStripRenderer(mode);
                    dd.BackColor = bgColor;
                    dd.ForeColor = textColor;
                }
                ApplyColorsToItems(menuItem.DropDownItems, mode, bgColor, textColor);
            }
        }
    }

    private sealed class ThemeAwareToolStripRenderer : ToolStripProfessionalRenderer
    {
        private readonly AppThemeMode _mode;

        public ThemeAwareToolStripRenderer(AppThemeMode mode)
            : base(new MaterialToolStripColorTable(mode))
        {
            _mode = mode;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = GetMenuTextColor(_mode);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(Point.Empty, e.Item.Bounds.Size);
            bool selected = e.Item.Selected && e.Item.Enabled;

            Color back = selected ? GetMenuSelectedColor(_mode) : GetMenuBgColor(_mode);

            using (var b = new SolidBrush(back))
                e.Graphics.FillRectangle(b, rect);

            if (selected)
            {
                using (var p = new Pen(GetMenuBorderColor(_mode)))
                    e.Graphics.DrawRectangle(p, new Rectangle(0, 0, rect.Width - 1, rect.Height - 1));
            }
        }
    }

    public class MaterialToolStripColorTable : ProfessionalColorTable
    {
        private readonly AppThemeMode _mode;

        public MaterialToolStripColorTable(AppThemeMode mode)
        {
            _mode = mode;
            UseSystemColors = false;
        }

        public override Color MenuItemSelected => GetMenuSelectedColor(_mode);

        public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
        public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
        public override Color MenuItemPressedGradientBegin => MenuItemSelected;
        public override Color MenuItemPressedGradientEnd => MenuItemSelected;

        public override Color ToolStripDropDownBackground => GetMenuBgColor(_mode);
        public override Color ImageMarginGradientBegin => GetMenuBgColor(_mode);
        public override Color ImageMarginGradientMiddle => GetMenuBgColor(_mode);
        public override Color ImageMarginGradientEnd => GetMenuBgColor(_mode);

        public override Color MenuBorder => GetMenuBorderColor(_mode);
    }
}

/// <summary>
/// 하단 아이콘 3종(확장/축소, 테마 달↔태양, 도움말) 전용 13x13 도트 세트 및 모핑 애니메이터
/// 전환 순간에만 타이머가 동작하고 즉시 정지하며, 단일 Bitmap/Brush/Pen 재사용으로 유휴 CPU 0% · GC 0을 보장합니다.
/// </summary>
public readonly struct DotIconShape
{
    public readonly PointF[] Points;
    public readonly int GridSize;

    public DotIconShape(PointF[] points, int gridSize)
    {
        Points = points;
        GridSize = gridSize;
    }
}

public static class DotIconShapes
{
    public static readonly DotIconShape Sun = ParseGrid(new[]
    {
        "......#......",
        "..#...#...#..",
        "...#.....#...",
        ".....###.....",
        "....#####....",
        "...#######...",
        "##.#######.##",
        "...#######...",
        "....#####....",
        ".....###.....",
        "...#.....#...",
        "..#...#...#..",
        "......#......"
    });

    // 사용자 지정 초승달 원본 실루엣 19x19 고정밀 샘플링
    public static readonly DotIconShape Moon = ParseGrid(new[]
    {
        "...................",
        "...................",
        ".......#######.....",
        "......######.......",
        ".....#####.........",
        "....#####..........",
        "...######..........",
        "...#####...........",
        "...#####...........",
        "..######...........",
        "...#####...........",
        "...#####...........",
        "...######..........",
        "...#######.........",
        "....#######........",
        ".....############..",
        "......#########....",
        "........######.....",
        "..................."
    });

    public static readonly DotIconShape ArrowRight = ParseGrid(new[]
    {
        ".............",
        "....##.......",
        ".....##......",
        "......##.....",
        ".......##....",
        "........##...",
        ".........##..",
        "........##...",
        ".......##....",
        "......##.....",
        ".....##......",
        "....##.......",
        "............."
    });

    public static readonly DotIconShape ArrowLeft = ParseGrid(new[]
    {
        ".............",
        ".......##....",
        "......##.....",
        ".....##......",
        "....##.......",
        "...##........",
        "..##.........",
        "...##........",
        "....##.......",
        ".....##......",
        "......##.....",
        ".......##....",
        "............."
    });

    public static readonly DotIconShape Question = ParseGrid(new[]
    {
        ".............",
        "....#####....",
        "...#######...",
        "...##...##...",
        "........##...",
        ".......##....",
        "......##.....",
        "......##.....",
        "......##.....",
        ".............",
        "......##.....",
        "......##.....",
        "............."
    });

    private static DotIconShape ParseGrid(string[] grid)
    {
        int n = grid.Length;
        float denom = Math.Max(1, n - 1);
        var list = new List<PointF>();
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < grid[y].Length; x++)
            {
                if (grid[y][x] == '#') list.Add(new PointF(x / denom, y / denom));
            }
        }
        return new DotIconShape(list.ToArray(), n);
    }
}

public sealed class DotMorphIconAnimator : IDisposable
{
    private struct MorphParticle
    {
        public float Fx, Fy, Tx, Ty, Mx, My;
    }

    private readonly PictureBox _target;
    private readonly Timer _timer;
    private readonly Stopwatch _sw = new Stopwatch();
    private readonly Bitmap _frameBmp;
    private readonly SolidBrush _dotBrush = new SolidBrush(Color.White);
    private readonly Pen _borderPen = new Pen(Color.White, 1.4f);
    private readonly float _durationMs;

    private MorphParticle[] _particles;
    private DotIconShape _currentShape;
    private Color _startColor;
    private Color _endColor;
    private bool _initialized = false;

    public DotMorphIconAnimator(PictureBox target, float durationMs = 300f)
    {
        _target = target;
        _durationMs = durationMs;
        int w = Math.Max(16, target?.Width ?? 35);
        int h = Math.Max(16, target?.Height ?? 33);
        _frameBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        _timer = new Timer { Interval = 16 };
        _timer.Tick += Timer_Tick;
    }

    public void SetImmediate(DotIconShape shape, Color color)
    {
        _timer.Stop();
        _currentShape = shape;
        _endColor = color;
        _startColor = color;
        _initialized = true;
        RenderStatic(shape, color);
    }

    public void AnimateTo(DotIconShape targetShape, Color targetColor)
    {
        if (_target == null || _target.IsDisposed || targetShape.Points == null) return;

        if (!_initialized || _currentShape.Points == null)
        {
            SetImmediate(targetShape, targetColor);
            return;
        }

        PointF[] fromPts = _currentShape.Points;
        PointF[] toPts = targetShape.Points;
        int maxLen = Math.Max(fromPts.Length, toPts.Length);

        if (_particles == null || _particles.Length != maxLen)
            _particles = new MorphParticle[maxLen];

        for (int i = 0; i < maxLen; i++)
        {
            var f = fromPts[i % fromPts.Length];
            var t = toPts[i % toPts.Length];
            double angle = (i * 2.39996) % (Math.PI * 2.0);
            float rad = 0.20f + (i % 3) * 0.08f;
            _particles[i] = new MorphParticle
            {
                Fx = f.X,
                Fy = f.Y,
                Tx = t.X,
                Ty = t.Y,
                Mx = 0.5f + (float)Math.Cos(angle) * rad,
                My = 0.5f + (float)Math.Sin(angle) * rad
            };
        }

        _startColor = _endColor;
        _endColor = targetColor;
        _currentShape = targetShape;

        _sw.Restart();
        _timer.Start();
    }

    private void Timer_Tick(object sender, EventArgs e)
    {
        if (_target == null || _target.IsDisposed)
        {
            _timer.Stop();
            return;
        }

        float rawT = (float)_sw.ElapsedMilliseconds / _durationMs;
        if (rawT >= 1f)
        {
            _timer.Stop();
            RenderStatic(_currentShape, _endColor);
            return;
        }

        float et = rawT < 0.5f
            ? 4f * rawT * rawT * rawT
            : 1f - (float)Math.Pow(-2f * rawT + 2f, 3) / 2f;
        float arc = (float)Math.Sin(rawT * Math.PI);
        Color col = LerpColor(_startColor, _endColor, et);

        RenderMorphFrame(et, arc, col);
    }

    private static Color LerpColor(Color a, Color b, float t)
    {
        int r = (int)Math.Round(a.R + (b.R - a.R) * t);
        int g = (int)Math.Round(a.G + (b.G - a.G) * t);
        int bl = (int)Math.Round(a.B + (b.B - a.B) * t);
        return Color.FromArgb(255, Math.Max(0, Math.Min(255, r)), Math.Max(0, Math.Min(255, g)), Math.Max(0, Math.Min(255, bl)));
    }

    private void RenderStatic(DotIconShape shape, Color color)
    {
        if (_target == null || _target.IsDisposed || shape.Points == null) return;

        using (var g = Graphics.FromImage(_frameBmp))
        {
            g.Clear(Color.Transparent);
            DrawRoundedBorder(g, _frameBmp.Width, _frameBmp.Height, color);

            _dotBrush.Color = color;
            float area = 22.5f;
            float px = area / Math.Max(1, shape.GridSize);
            int sz = Math.Max(1, (int)Math.Ceiling(px));
            float ox = (_frameBmp.Width - area) / 2f;
            float oy = (_frameBmp.Height - area) / 2f;

            var pts = shape.Points;
            for (int i = 0; i < pts.Length; i++)
            {
                int x = (int)Math.Round(ox + pts[i].X * (area - px));
                int y = (int)Math.Round(oy + pts[i].Y * (area - px));
                g.FillRectangle(_dotBrush, x, y, sz, sz);
            }
        }

        _target.Image = _frameBmp;
        _target.Invalidate();
    }

    private void RenderMorphFrame(float et, float arc, Color color)
    {
        using (var g = Graphics.FromImage(_frameBmp))
        {
            g.Clear(Color.Transparent);
            DrawRoundedBorder(g, _frameBmp.Width, _frameBmp.Height, color);

            _dotBrush.Color = color;
            float area = 22.5f;
            float px = area / Math.Max(1, _currentShape.GridSize);
            int sz = Math.Max(1, (int)Math.Round(px * (1f - arc * 0.2f)));
            float ox = (_frameBmp.Width - area) / 2f;
            float oy = (_frameBmp.Height - area) / 2f;

            for (int i = 0; i < _particles.Length; i++)
            {
                var p = _particles[i];
                float nx = p.Fx + (p.Tx - p.Fx) * et + (p.Mx - 0.5f) * arc * 0.42f;
                float ny = p.Fy + (p.Ty - p.Fy) * et + (p.My - 0.5f) * arc * 0.42f;
                int x = (int)Math.Round(ox + nx * (area - px));
                int y = (int)Math.Round(oy + ny * (area - px));
                g.FillRectangle(_dotBrush, x, y, sz, sz);
            }
        }

        _target.Image = _frameBmp;
        _target.Invalidate();
    }

    private void DrawRoundedBorder(Graphics g, int w, int h, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _borderPen.Color = color;
        float pad = 1.2f;
        float r = 4f;
        float d = r * 2f;
        using (var path = new GraphicsPath())
        {
            path.AddArc(pad, pad, d, d, 180, 90);
            path.AddArc(w - pad - d - 1f, pad, d, d, 270, 90);
            path.AddArc(w - pad - d - 1f, h - pad - d - 1f, d, d, 0, 90);
            path.AddArc(pad, h - pad - d - 1f, d, d, 90, 90);
            path.CloseFigure();
            g.DrawPath(_borderPen, path);
        }
        g.SmoothingMode = SmoothingMode.None;
    }

    public void Dispose()
    {
        _timer?.Stop();
        _timer?.Dispose();
        _dotBrush?.Dispose();
        _borderPen?.Dispose();
        _frameBmp?.Dispose();
    }
}

/// <summary>
/// 작업 실행 중(START OPERATION / CONNECT 등) MaterialButton 중앙에 5-도트 웨이브 스피너를 표시하고
/// 중복 클릭을 차단하는 초경량 헬퍼 (MaterialButton이 base.OnPaint를 호출하지 않는 특성을 우회해 전용 경량 오버레이 컨트롤 사용 · 유휴 CPU 0% · GC 0)
/// </summary>
public sealed class ButtonDotSpinner : IDisposable
{
    private sealed class DotWaveOverlayControl : Control
    {
        private readonly Stopwatch _sw;
        private readonly SolidBrush _brush;

        public DotWaveOverlayControl(Stopwatch sw, SolidBrush brush)
        {
            _sw = sw;
            _brush = brush;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = false;
            Enabled = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            double phase = _sw.ElapsedMilliseconds * 0.0085;
            int dotCount = 5;
            int dotSize = 4;
            int gap = 5;
            int totalW = dotCount * dotSize + (dotCount - 1) * gap;
            int startX = (Width - totalW) / 2;
            int baseY = (Height - dotSize) / 2;

            Color baseCol = ThemeManager.IsDarkBased(ThemeManager.ActiveMode)
                ? Color.White
                : ThemeManager.GetIconAccentColor(ThemeManager.ActiveMode);

            for (int i = 0; i < dotCount; i++)
            {
                double wave = Math.Sin(phase - i * 0.72);
                int yOff = (int)Math.Round(-wave * 3.0);
                int alpha = (int)Math.Round(140 + (wave + 1.0) * 57.0);
                _brush.Color = Color.FromArgb(Math.Max(90, Math.Min(255, alpha)), baseCol);
                g.FillRectangle(_brush, startX + i * (dotSize + gap), baseY + yOff, dotSize, dotSize);
            }
        }
    }

    private sealed class SpinState
    {
        public string OriginalText;
        public bool RestoreEnabled;
        public DotWaveOverlayControl Overlay;
    }

    private readonly Dictionary<Control, SpinState> _active = new Dictionary<Control, SpinState>();
    private readonly Timer _timer;
    private readonly Stopwatch _sw = new Stopwatch();
    private readonly SolidBrush _dotBrush = new SolidBrush(Color.White);

    public ButtonDotSpinner()
    {
        _timer = new Timer { Interval = 40 }; // 25fps 초경량 웨이브
        _timer.Tick += Timer_Tick;
    }

    public void Start(Control button, bool restoreEnabled = true)
    {
        if (button == null || button.IsDisposed) return;
        if (_active.ContainsKey(button)) return;

        int ovW = Math.Min(56, Math.Max(44, button.Width - 8));
        int ovH = Math.Min(18, Math.Max(14, button.Height - 6));
        var overlay = new DotWaveOverlayControl(_sw, _dotBrush)
        {
            Size = new Size(ovW, ovH),
            Location = new Point((button.Width - ovW) / 2, (button.Height - ovH) / 2)
        };

        _active[button] = new SpinState
        {
            OriginalText = button.Text,
            RestoreEnabled = restoreEnabled,
            Overlay = overlay
        };

        button.Text = "";
        button.Enabled = false;
        button.Controls.Add(overlay);
        overlay.BringToFront();
        overlay.Invalidate();

        if (!_timer.Enabled)
        {
            _sw.Restart();
            _timer.Start();
        }
    }

    public void Stop(Control button, string overrideText = null, bool? overrideEnabled = null)
    {
        if (button == null || button.IsDisposed) return;
        if (!_active.TryGetValue(button, out var state)) return;

        _active.Remove(button);
        if (state.Overlay != null)
        {
            button.Controls.Remove(state.Overlay);
            state.Overlay.Dispose();
        }
        button.Text = overrideText ?? state.OriginalText;
        button.Enabled = overrideEnabled ?? state.RestoreEnabled;
        button.Invalidate();

        if (_active.Count == 0)
        {
            _timer.Stop();
        }
    }

    private void Timer_Tick(object sender, EventArgs e)
    {
        if (_active.Count == 0)
        {
            _timer.Stop();
            return;
        }

        foreach (var state in _active.Values)
        {
            if (state.Overlay != null && !state.Overlay.IsDisposed)
                state.Overlay.Invalidate();
        }
    }

    public void Dispose()
    {
        _timer?.Stop();
        _timer?.Dispose();
        foreach (var kv in _active)
        {
            if (kv.Value.Overlay != null)
            {
                if (!kv.Key.IsDisposed) kv.Key.Controls.Remove(kv.Value.Overlay);
                kv.Value.Overlay.Dispose();
            }
        }
        _active.Clear();
        _dotBrush?.Dispose();
    }
}

/// <summary>
/// 상태 뱃지(Driver/Network/Detect/UDP)가 OFF -> ON으로 전환될 때 딱 1회(300ms) 도트 펄스 피드백을
/// 그려주고 즉시 정지하는 초경량 헬퍼 (유휴 CPU 0% · GC 0)
/// </summary>
public sealed class StatusBadgePulser : IDisposable
{
    private readonly Dictionary<Control, long> _pulses = new Dictionary<Control, long>();
    private readonly List<Control> _expired = new List<Control>();
    private readonly Timer _timer;
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private readonly SolidBrush _flashBrush = new SolidBrush(Color.White);
    private const long DurationMs = 320;

    public StatusBadgePulser()
    {
        _timer = new Timer { Interval = 25 };
        _timer.Tick += Timer_Tick;
    }

    public void Trigger(Control badge)
    {
        if (badge == null || badge.IsDisposed) return;
        if (!_pulses.ContainsKey(badge))
        {
            badge.Paint += Badge_Paint;
        }
        _pulses[badge] = _sw.ElapsedMilliseconds;
        badge.Invalidate();
        if (!_timer.Enabled) _timer.Start();
    }

    private void Timer_Tick(object sender, EventArgs e)
    {
        long now = _sw.ElapsedMilliseconds;
        _expired.Clear();

        foreach (var kv in _pulses)
        {
            if (kv.Key.IsDisposed || (now - kv.Value) >= DurationMs)
            {
                _expired.Add(kv.Key);
            }
            else
            {
                kv.Key.Invalidate();
            }
        }

        for (int i = 0; i < _expired.Count; i++)
        {
            var ctrl = _expired[i];
            _pulses.Remove(ctrl);
            if (!ctrl.IsDisposed)
            {
                ctrl.Paint -= Badge_Paint;
                ctrl.Invalidate();
            }
        }

        if (_pulses.Count == 0)
        {
            _timer.Stop();
        }
    }

    private void Badge_Paint(object sender, PaintEventArgs e)
    {
        if (!(sender is Control badge) || !_pulses.TryGetValue(badge, out long startMs)) return;

        float t = Math.Max(0f, Math.Min(1f, (float)(_sw.ElapsedMilliseconds - startMs) / DurationMs));
        int alpha = (int)Math.Round((1f - t) * 145f);
        if (alpha <= 4) return;

        var g = e.Graphics;
        // 1. 부드러운 화이트 플래시 오버레이
        _flashBrush.Color = Color.FromArgb(alpha / 2, Color.White);
        g.FillRectangle(_flashBrush, badge.ClientRectangle);

        // 2. 좌→우 도트 스캔 펄스 바 (3px 도트 3개)
        int scanX = (int)Math.Round(t * (badge.Width - 6));
        _flashBrush.Color = Color.FromArgb(alpha, Color.White);
        g.FillRectangle(_flashBrush, scanX, 2, 3, 3);
        g.FillRectangle(_flashBrush, scanX, (badge.Height - 3) / 2, 3, 3);
        g.FillRectangle(_flashBrush, scanX, badge.Height - 5, 3, 3);
    }

    public void Dispose()
    {
        _timer?.Stop();
        _timer?.Dispose();
        foreach (var ctrl in _pulses.Keys)
        {
            if (!ctrl.IsDisposed) ctrl.Paint -= Badge_Paint;
        }
        _pulses.Clear();
        _flashBrush?.Dispose();
    }
}
