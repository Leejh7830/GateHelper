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
        private SolidBrush _litBrush = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
        private SolidBrush _offBrush = new SolidBrush(Color.FromArgb(70, 255, 255, 255));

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
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor,
                true);
            this.BackColor = Color.Transparent;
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
            if (_disposed || !_isActive || _litBrush == null || _offBrush == null) return;

            int totalW = (DotCount - 1) * DotPitch + DotSize;
            int startX = (this.Width - totalW) / 2;
            int y = (this.Height - DotSize) / 2;

            // Contained 버튼 내부 배경 위에서 모든 테마에 선명하게 보이는 밝은 도트 컬러
            _litBrush.Color = Color.FromArgb(240, 255, 255, 255);
            _offBrush.Color = Color.FromArgb(65, 255, 255, 255);

            // 좌 → 우 감소
            int offThreshold = DotCount - _activeDots;
            Graphics g = e.Graphics;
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
                _litBrush?.Dispose();
                _litBrush = null;
                _offBrush?.Dispose();
                _offBrush = null;
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// TxtQuickSearch 전용 실시간 매핑 필터 드롭다운 ListBox.
    /// 테마 대응 OwnerDraw + 캐시된 Font/Brush 재사용으로 깜빡임 및 GC를 최소화합니다.
    /// </summary>
    public sealed class QuickSearchDropdown : ListBox
    {
        private Font _kwFont = new Font("맑은 고딕", 9f, FontStyle.Bold);
        private Font _srvFont = new Font("맑은 고딕", 8.5f, FontStyle.Regular);
        private SolidBrush _bgBrush = new SolidBrush(Color.FromArgb(38, 42, 50));
        private SolidBrush _selBgBrush = new SolidBrush(Color.FromArgb(56, 82, 112));
        private int _hoverIndex = -1;

        public event Action<KeyValuePair<string, string>> ItemPicked;

        public QuickSearchDropdown()
        {
            this.DrawMode = DrawMode.OwnerDrawFixed;
            this.ItemHeight = 24;
            this.IntegralHeight = false;
            this.BorderStyle = BorderStyle.FixedSingle;
            this.Visible = false;
            this.TabStop = false;
            this.Cursor = Cursors.Hand;
            this.DoubleBuffered = true;
        }

        public void ShowMatches(Control anchorLeft, Control anchorRight, List<KeyValuePair<string, string>> matches)
        {
            if (matches == null || matches.Count == 0 || anchorLeft == null || anchorLeft.Parent == null)
            {
                HideDropdown();
                return;
            }

            ApplyThemePalette();

            this.BeginUpdate();
            try
            {
                this.Items.Clear();
                for (int i = 0; i < matches.Count; i++)
                {
                    this.Items.Add(matches[i]);
                }
                if (this.Items.Count > 0)
                {
                    this.SelectedIndex = 0;
                }
            }
            finally
            {
                this.EndUpdate();
            }

            Control parent = anchorLeft.Parent;
            int y = anchorLeft.Bottom + 2;
            int maxHeightBelow = Math.Max(this.ItemHeight + 4, parent.ClientSize.Height - y - 6);
            int visibleCount = Math.Min(matches.Count, 5);
            int desiredHeight = Math.Min(visibleCount * this.ItemHeight + 4, maxHeightBelow);
            int width = anchorRight != null
                ? Math.Max(anchorLeft.Width, anchorRight.Right - anchorLeft.Left)
                : anchorLeft.Width;

            this.Bounds = new Rectangle(anchorLeft.Left, y, width, desiredHeight);
            this._hoverIndex = -1;
            this.Visible = true;
            this.BringToFront();
        }

        public void HideDropdown()
        {
            if (this.Visible)
            {
                this.Visible = false;
            }
            _hoverIndex = -1;
        }

        public bool TryGetSelected(out KeyValuePair<string, string> item)
        {
            if (this.Visible && this.SelectedIndex >= 0 && this.SelectedIndex < this.Items.Count)
            {
                item = (KeyValuePair<string, string>)this.Items[this.SelectedIndex];
                return true;
            }
            item = default(KeyValuePair<string, string>);
            return false;
        }

        public void MoveSelection(int delta)
        {
            if (!this.Visible || this.Items.Count == 0) return;
            int next = this.SelectedIndex + delta;
            if (next < 0) next = this.Items.Count - 1;
            else if (next >= this.Items.Count) next = 0;
            this.SelectedIndex = next;
        }

        private void ApplyThemePalette()
        {
            AppThemeMode mode = ThemeManager.ActiveMode;
            switch (mode)
            {
                case AppThemeMode.Light:
                    this.BackColor = Color.White;
                    _bgBrush.Color = Color.White;
                    _selBgBrush.Color = Color.FromArgb(224, 242, 254);
                    break;
                case AppThemeMode.RetroPaper:
                    this.BackColor = ThemeManager.RetroSurface;
                    _bgBrush.Color = ThemeManager.RetroSurface;
                    _selBgBrush.Color = Color.FromArgb(224, 220, 208);
                    break;
                case AppThemeMode.Sage:
                    this.BackColor = Color.FromArgb(247, 251, 249);
                    _bgBrush.Color = Color.FromArgb(247, 251, 249);
                    _selBgBrush.Color = Color.FromArgb(218, 234, 226);
                    break;
                case AppThemeMode.Nord:
                    this.BackColor = Color.FromArgb(59, 66, 82);
                    _bgBrush.Color = Color.FromArgb(59, 66, 82);
                    _selBgBrush.Color = Color.FromArgb(76, 86, 106);
                    break;
                case AppThemeMode.Forest:
                    this.BackColor = Color.FromArgb(24, 48, 37);
                    _bgBrush.Color = Color.FromArgb(24, 48, 37);
                    _selBgBrush.Color = Color.FromArgb(45, 106, 79);
                    break;
                case AppThemeMode.Amber:
                    this.BackColor = Color.FromArgb(44, 36, 30);
                    _bgBrush.Color = Color.FromArgb(44, 36, 30);
                    _selBgBrush.Color = Color.FromArgb(87, 69, 55);
                    break;
                case AppThemeMode.Dark:
                default:
                    this.BackColor = Color.FromArgb(38, 42, 50);
                    _bgBrush.Color = Color.FromArgb(38, 42, 50);
                    _selBgBrush.Color = Color.FromArgb(56, 72, 92);
                    break;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = this.IndexFromPoint(e.Location);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                if (idx >= 0 && idx < this.Items.Count)
                {
                    this.SelectedIndex = idx;
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int idx = this.IndexFromPoint(e.Location);
            if (idx >= 0 && idx < this.Items.Count)
            {
                var picked = (KeyValuePair<string, string>)this.Items[idx];
                HideDropdown();
                ItemPicked?.Invoke(picked);
            }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= this.Items.Count) return;

            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            e.Graphics.FillRectangle(isSelected ? _selBgBrush : _bgBrush, e.Bounds);

            var pair = (KeyValuePair<string, string>)this.Items[e.Index];

            bool isLight = ThemeManager.ActiveMode == AppThemeMode.Light ||
                           ThemeManager.ActiveMode == AppThemeMode.RetroPaper ||
                           ThemeManager.ActiveMode == AppThemeMode.Sage;

            Color kwColor = isLight ? Color.FromArgb(2, 132, 199) : Color.FromArgb(56, 189, 248);
            Color srvColor = isLight ? Color.FromArgb(51, 65, 85) : Color.FromArgb(226, 232, 240);

            int padX = 8;
            int splitX = e.Bounds.X + (int)(e.Bounds.Width * 0.44);

            var kwRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y, Math.Max(40, splitX - e.Bounds.X - padX), e.Bounds.Height);
            var srvRect = new Rectangle(splitX, e.Bounds.Y, Math.Max(40, e.Bounds.Right - splitX - padX), e.Bounds.Height);

            TextRenderer.DrawText(e.Graphics, pair.Key, _kwFont, kwRect, kwColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(e.Graphics, "➔ " + pair.Value, _srvFont, srvRect, srvColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _kwFont?.Dispose();
                _kwFont = null;
                _srvFont?.Dispose();
                _srvFont = null;
                _bgBrush?.Dispose();
                _bgBrush = null;
                _selBgBrush?.Dispose();
                _selBgBrush = null;
            }
            base.Dispose(disposing);
        }
    }
}
