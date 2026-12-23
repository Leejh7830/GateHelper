using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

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

    public static readonly DotIconShape LockClosed = ParseGrid(new[]
    {
        ".............",
        "....#####....",
        "...##...##...",
        "...##...##...",
        "...##...##...",
        "..#########..",
        "..#########..",
        "..####.####..",
        "..####.####..",
        "..#########..",
        "..#########..",
        ".............",
        "............."
    });

    public static readonly DotIconShape LockOpen = ParseGrid(new[]
    {
        ".............",
        "....#####....",
        "...##...##...",
        "........##...",
        "........##...",
        "..#########..",
        "..#########..",
        "..####.####..",
        "..####.####..",
        "..#########..",
        "..#########..",
        ".............",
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
