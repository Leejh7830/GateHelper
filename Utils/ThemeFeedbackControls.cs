using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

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
/// 상태 뱃지(Driver/Network/Detect)가 OFF -> ON으로 전환될 때 딱 1회(460ms) 전구간 가로 스캔 펄스 피드백을
/// 그려주고 즉시 정지하는 초경량 헬퍼 (유휴 CPU 0% · GC 0)
/// </summary>
public sealed class StatusBadgePulser : IDisposable
{
    private readonly Dictionary<Control, long> _pulses = new Dictionary<Control, long>();
    private readonly List<Control> _expired = new List<Control>();
    private readonly Timer _timer;
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private readonly SolidBrush _flashBrush = new SolidBrush(Color.White);
    private const long DurationMs = 460;

    public StatusBadgePulser()
    {
        _timer = new Timer { Interval = 16 };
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
        if (t >= 1f) return;

        var g = e.Graphics;
        int w = badge.Width;
        int h = badge.Height;
        if (w <= 0 || h <= 0) return;

        // 1. 초기 소프트 플래시 (초반 35% 구간에서 자연스럽게 감쇠)
        if (t < 0.35f)
        {
            int flashAlpha = Math.Max(0, Math.Min(255, (int)Math.Round((1f - t / 0.35f) * 85f)));
            if (flashAlpha > 2)
            {
                _flashBrush.Color = Color.FromArgb(flashAlpha, Color.White);
                g.FillRectangle(_flashBrush, badge.ClientRectangle);
            }
        }

        // 2. 처음(좌측 끝)부터 끝(우측 끝)까지 선명하게 통과하는 가로 스캔 빔 + 3-도트 헤드
        float env = t < 0.08f
            ? (t / 0.08f)
            : (t > 0.86f ? (1f - t) / 0.14f : 1f);
        int baseAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(env * 230f)));
        if (baseAlpha <= 3) return;

        const int beamW = 22;
        int headX = (int)Math.Round(-4 + t * (w + 8));

        // 2-a. 넓은 후광 꼬리
        int tailAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(baseAlpha * 0.24f)));
        _flashBrush.Color = Color.FromArgb(tailAlpha, Color.White);
        g.FillRectangle(_flashBrush, headX - beamW, 0, beamW, h);

        // 2-b. 중간 밝기 트레일
        int midAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(baseAlpha * 0.50f)));
        _flashBrush.Color = Color.FromArgb(midAlpha, Color.White);
        g.FillRectangle(_flashBrush, headX - 9, 0, 9, h);

        // 2-c. 선명한 스캔 바 + 상·중·하 3px 도트 헤드
        int barAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(baseAlpha * 0.85f)));
        _flashBrush.Color = Color.FromArgb(barAlpha, Color.White);
        g.FillRectangle(_flashBrush, headX - 2, 0, 3, h);

        int dotAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(env * 255f)));
        _flashBrush.Color = Color.FromArgb(dotAlpha, Color.White);
        g.FillRectangle(_flashBrush, headX, 1, 3, 3);
        g.FillRectangle(_flashBrush, headX, Math.Max(0, (h - 3) / 2), 3, 3);
        g.FillRectangle(_flashBrush, headX, Math.Max(0, h - 4), 3, 3);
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
