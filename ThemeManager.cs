using BrightIdeasSoftware;
using MaterialSkin;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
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
    Sage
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

    private AppThemeMode _currentMode;

    // 전역 현재 테마 상태 및 실시간 변경 알림 (DashboardForm, WorkLogForm 등 서브 폼 동기화용)
    public static AppThemeMode ActiveMode { get; private set; } = AppThemeMode.Dark;
    public static event Action<AppThemeMode> ActiveModeChanged;

    // 하단 아이콘(확장/테마/도움말) 테마별 색조 캐시 (제로 리소스: 모드·키별 1회 생성 후 재사용)
    private static readonly Dictionary<string, Bitmap> _tintedIconCache = new Dictionary<string, Bitmap>();

    public static Color GetIconAccentColor(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.RetroPaper: return RetroNavy;
            case AppThemeMode.Nord: return Color.FromArgb(136, 192, 208);
            case AppThemeMode.Forest: return Color.FromArgb(82, 183, 136);
            case AppThemeMode.Amber: return Color.FromArgb(245, 158, 11);
            case AppThemeMode.Sage: return Color.FromArgb(75, 115, 102);
            case AppThemeMode.Light: return Color.FromArgb(63, 81, 181);
            case AppThemeMode.Dark:
            default: return Color.FromArgb(92, 107, 192);
        }
    }

    public static Image GetThemedIcon(string key, Image source, AppThemeMode mode)
    {
        if (source == null) return null;
        string cacheKey = $"{key}_{mode}";
        if (_tintedIconCache.TryGetValue(cacheKey, out Bitmap cached))
            return cached;

        Color tint = GetIconAccentColor(mode);
        float r = tint.R / 255f;
        float g = tint.G / 255f;
        float b = tint.B / 255f;

        var bmp = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (var gr = Graphics.FromImage(bmp))
        using (var attrs = new ImageAttributes())
        {
            var cm = new ColorMatrix(new float[][]
            {
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { r, g, b, 0, 1 }
            });
            attrs.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            gr.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height),
                0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attrs);
        }

        _tintedIconCache[cacheKey] = bmp;
        return bmp;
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
            || mode == AppThemeMode.Amber;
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
