using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper
{
    /// <summary>
    /// BtnQuickConnect(MaterialButton) 바로 하단에 5초 도트 카운트다운 게이지(좌→우 감소)를 그려주는 초경량 커스텀 컨트롤.
    /// MaterialForm/MaterialButton의 Paint 이벤트 미호출 함정을 피해 독립 Control.OnPaint로 100% 확실하게 렌더링하며,
    /// 도트 개수가 바뀔 때만 갱신하고 만료/취소 시 숨김 + 타이머 즉시 정지로 유휴 CPU 0% · GC 0을 유지합니다.
    /// </summary>
    public sealed class QuickConnectDotGauge : Control
    {
        private const int DotCount = 12;
        private const int DotSize = 3;
        private const int DotPitch = 9; // 11 * 9 + 3 = 102px (121px 버튼 내부 하단 중앙 정렬)

        private readonly Control _button;
        private readonly Timer _timer;
        private readonly Stopwatch _sw = new Stopwatch();
        private SolidBrush _bgBrush = new SolidBrush(Color.FromArgb(55, 71, 79));
        private SolidBrush _litBrush = new SolidBrush(Color.FromArgb(245, 255, 255, 255));
        private SolidBrush _offBrush = new SolidBrush(Color.FromArgb(75, 255, 255, 255));

        private Action _onExpired;
        private int _durationMs = 5000;
        private int _activeDots = 0;
        private bool _isActive = false;
        private bool _disposed = false;

        public QuickConnectDotGauge(Control targetButton)
        {
            _button = targetButton ?? throw new ArgumentNullException(nameof(targetButton));

            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint,
                true);
            this.TabStop = false;
            this.Enabled = false; // 클릭 시 부모 버튼으로 자연스럽게 통과
            this.Visible = false;

            SyncPosition();
            _button.SizeChanged += Button_BoundsChanged;

            // 버튼 내부 하단에 자식으로 배치
            _button.Controls.Add(this);
            this.BringToFront();

            _timer = new Timer { Interval = 50 };
            _timer.Tick += Timer_Tick;
        }

        private void Button_BoundsChanged(object sender, EventArgs e)
        {
            SyncPosition();
        }

        private void SyncPosition()
        {
            if (_disposed || _button == null || _button.IsDisposed) return;
            int w = Math.Max(20, _button.Width - 12);
            int h = DotSize + 2;
            this.Bounds = new Rectangle(6, Math.Max(0, _button.Height - h - 4), w, h);
        }

        public void Start(int durationMs, Action onExpired)
        {
            if (_disposed) return;

            _durationMs = Math.Max(500, durationMs);
            _onExpired = onExpired;
            _activeDots = DotCount;
            _isActive = true;
            _sw.Restart();

            SyncPosition();
            this.Visible = true;
            this.BringToFront();
            this.Invalidate();

            if (!_timer.Enabled)
            {
                _timer.Start();
            }
        }

        public void Cancel()
        {
            if (_disposed) return;
            if (!_isActive && !_timer.Enabled && !this.Visible) return;

            _isActive = false;
            _activeDots = 0;
            _onExpired = null;
            _timer.Stop();
            this.Visible = false;
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_disposed || !_isActive || _button == null || _button.IsDisposed)
            {
                Cancel();
                return;
            }

            Form host = this.FindForm();
            if (host != null && host.WindowState == FormWindowState.Minimized)
            {
                if (_sw.ElapsedMilliseconds >= _durationMs)
                {
                    var expiredCb = _onExpired;
                    Cancel();
                    expiredCb?.Invoke();
                }
                return;
            }

            long elapsed = _sw.ElapsedMilliseconds;
            if (elapsed >= _durationMs)
            {
                var expiredCb = _onExpired;
                Cancel();
                expiredCb?.Invoke();
                return;
            }

            double remainRatio = Math.Max(0.0, 1.0 - (double)elapsed / _durationMs);
            int nextDots = (int)Math.Ceiling(remainRatio * DotCount);
            if (nextDots != _activeDots)
            {
                _activeDots = nextDots;
                this.Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_disposed || !_isActive || _bgBrush == null || _litBrush == null || _offBrush == null) return;

            var scheme = MaterialSkin.MaterialSkinManager.Instance.ColorScheme;
            var mb = _button as MaterialSkin.Controls.MaterialButton;
            Color primary = (mb != null && mb.UseAccentColor) ? scheme.AccentColor : scheme.PrimaryColor;
            Color textOnPrimary = scheme.TextColor;

            // 라이트/다크 모든 테마에서 Contained 버튼 본체(PrimaryColor)와 100% 일체화되도록 배경 직접 채움
            _bgBrush.Color = primary;
            Graphics g = e.Graphics;
            g.FillRectangle(_bgBrush, this.ClientRectangle);

            int totalW = (DotCount - 1) * DotPitch + DotSize;
            int startX = (this.Width - totalW) / 2;
            int y = (this.Height - DotSize) / 2;

            // PrimaryColor 밝기에 따라 고대비 도트 색상 자동 선택
            double lum = (0.299 * primary.R + 0.587 * primary.G + 0.114 * primary.B);
            Color baseDot = lum > 170 ? Color.FromArgb(30, 41, 59) : textOnPrimary;
            _litBrush.Color = Color.FromArgb(245, baseDot.R, baseDot.G, baseDot.B);
            _offBrush.Color = Color.FromArgb(65, baseDot.R, baseDot.G, baseDot.B);

            // 좌 → 우 감소
            int offThreshold = DotCount - _activeDots;
            for (int i = 0; i < DotCount; i++)
            {
                SolidBrush b = (i >= offThreshold) ? _litBrush : _offBrush;
                g.FillRectangle(b, startX + i * DotPitch, y, DotSize, DotSize);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                _isActive = false;
                _timer?.Stop();
                _timer?.Dispose();
                if (_button != null && !_button.IsDisposed)
                {
                    _button.SizeChanged -= Button_BoundsChanged;
                }
                _bgBrush?.Dispose();
                _bgBrush = null;
                _litBrush?.Dispose();
                _litBrush = null;
                _offBrush?.Dispose();
                _offBrush = null;
            }
            base.Dispose(disposing);
        }
    }
}
