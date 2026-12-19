using BrightIdeasSoftware;
using System.Collections.Generic;
using System.Drawing;

namespace GateHelper
{
    /// <summary>
    /// OlvServerList 전용 계정(Key) 열 전용 9x5 도트 열쇠 렌더러.
    /// 정적 좌표 배열과 단일 SolidBrush 재사용으로 Render당 GC 0 · 유휴 CPU 0%를 보장합니다.
    /// </summary>
    public sealed class DotKeyRenderer : BaseRenderer
    {
        private static readonly Point[] KeyDots = ParseDots(new[]
        {
            "..###....",
            ".#...#...",
            ".#...####",
            ".#...#.#.",
            "..###..#."
        });

        private SolidBrush _brush = new SolidBrush(Color.FromArgb(56, 189, 248));
        private bool _disposed;

        public override void Render(Graphics g, Rectangle r)
        {
            DrawBackground(g, r);

            if (_disposed || _brush == null) return;
            var si = RowObject as Util_ServerList.ServerInfo;
            if (si == null || !ServerCredentialManager.HasCredential(si.ServerName)) return;

            const int scale = 2;
            const int gridW = 9;
            const int gridH = 5;
            int ox = r.X + (r.Width - gridW * scale) / 2;
            int oy = r.Y + (r.Height - gridH * scale) / 2;

            _brush.Color = GetKeyAccentColor(ThemeManager.ActiveMode);
            for (int i = 0; i < KeyDots.Length; i++)
            {
                Point p = KeyDots[i];
                g.FillRectangle(_brush, ox + p.X * scale, oy + p.Y * scale, scale, scale);
            }
        }

        private static Color GetKeyAccentColor(AppThemeMode mode)
        {
            switch (mode)
            {
                case AppThemeMode.Nord:
                    return Color.FromArgb(136, 192, 208);
                case AppThemeMode.Forest:
                    return Color.FromArgb(82, 183, 136);
                case AppThemeMode.Amber:
                    return Color.FromArgb(245, 158, 11);
                case AppThemeMode.Light:
                    return Color.FromArgb(2, 132, 199);
                case AppThemeMode.RetroPaper:
                    return ThemeManager.RetroNavy;
                case AppThemeMode.Sage:
                    return Color.FromArgb(46, 125, 100);
                case AppThemeMode.Cyan:
                    return Color.FromArgb(56, 189, 248);
                case AppThemeMode.Violet:
                    return Color.FromArgb(167, 139, 250);
                case AppThemeMode.Emerald:
                    return Color.FromArgb(52, 211, 153);
                case AppThemeMode.Dark:
                default:
                    return Color.FromArgb(56, 189, 248);
            }
        }

        private static Point[] ParseDots(string[] lines)
        {
            var pts = new List<Point>();
            for (int y = 0; y < lines.Length; y++)
            {
                string row = lines[y];
                for (int x = 0; x < row.Length; x++)
                {
                    if (row[x] == '#')
                    {
                        pts.Add(new Point(x, y));
                    }
                }
            }
            return pts.ToArray();
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                _brush?.Dispose();
                _brush = null;
            }
            base.Dispose(disposing);
        }
    }
}
