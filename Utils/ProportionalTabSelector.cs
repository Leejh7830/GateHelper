using MaterialSkin;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper
{
    /// <summary>
    /// MaterialTabSelector의 최소 탭 폭(160px) 및 좌측 50px 패딩 제약을 해소하여,
    /// 기본 폼 너비(365px)에서도 모든 탭(SERVER / HISTORY / REFERENCE)을 균등 1/N 비율로 표시하는 초경량 탭 셀렉터.
    /// 캐시된 Font/Brush 재사용으로 OnPaint GC 0 · 유휴 CPU 0%를 보장합니다.
    /// </summary>
    public sealed class ProportionalTabSelector : Control
    {
        private readonly TabControl _tabControl;
        private readonly Control _mirrorTarget;

        private Font _activeFont = new Font("맑은 고딕", 9.5f, FontStyle.Bold);
        private Font _normalFont = new Font("맑은 고딕", 9.5f, FontStyle.Regular);
        private SolidBrush _bgBrush = new SolidBrush(Color.FromArgb(55, 71, 79));
        private SolidBrush _hoverBrush = new SolidBrush(Color.FromArgb(28, 255, 255, 255));
        private SolidBrush _indicatorBrush = new SolidBrush(Color.FromArgb(0, 176, 255));

        private int _hoverIndex = -1;
        private ToolTip _tabToolTip;
        private string[] _tabTips;
        private int _lastTipIndex = -1;
        private bool _disposed;

        public ProportionalTabSelector(TabControl baseTabControl, Control mirrorTarget)
        {
            _tabControl = baseTabControl ?? throw new ArgumentNullException(nameof(baseTabControl));
            _mirrorTarget = mirrorTarget ?? throw new ArgumentNullException(nameof(mirrorTarget));

            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            this.Cursor = Cursors.Hand;
            this.TabStop = false;

            SyncBoundsFromTarget();

            _mirrorTarget.Visible = false;
            _mirrorTarget.LocationChanged += MirrorTarget_BoundsChanged;
            _mirrorTarget.SizeChanged += MirrorTarget_BoundsChanged;
            _tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;
            ThemeManager.ActiveModeChanged += ThemeManager_ActiveModeChanged;

            if (_mirrorTarget.Parent != null)
            {
                _mirrorTarget.Parent.Controls.Add(this);
                this.BringToFront();
            }
        }

        private void MirrorTarget_BoundsChanged(object sender, EventArgs e)
        {
            SyncBoundsFromTarget();
        }

        private void SyncBoundsFromTarget()
        {
            if (_disposed || _mirrorTarget == null || _mirrorTarget.IsDisposed) return;
            this.Bounds = _mirrorTarget.Bounds;
            this.Invalidate();
        }

        private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!_disposed) this.Invalidate();
        }

        private void ThemeManager_ActiveModeChanged(AppThemeMode mode)
        {
            if (!_disposed && !this.IsDisposed) this.Invalidate();
        }

        public Rectangle GetTabRect(int index)
        {
            int count = _tabControl.TabCount;
            if (count <= 0 || index < 0 || index >= count) return Rectangle.Empty;

            int x0 = (int)Math.Round(index * (double)this.Width / count);
            int x1 = (int)Math.Round((index + 1) * (double)this.Width / count);
            return new Rectangle(x0, 0, Math.Max(1, x1 - x0), this.Height);
        }

        public void SetTabTooltips(ToolTip toolTip, string[] tips)
        {
            _tabToolTip = toolTip;
            _tabTips = tips;
            _lastTipIndex = -1;
        }

        private int HitTestTab(int x)
        {
            int count = _tabControl.TabCount;
            if (count <= 0 || this.Width <= 0) return -1;
            int idx = (int)((long)x * count / this.Width);
            if (idx < 0) idx = 0;
            if (idx >= count) idx = count - 1;
            return idx;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTestTab(e.X);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                this.Invalidate();
            }
            if (_tabToolTip != null && _tabTips != null && idx != _lastTipIndex)
            {
                _lastTipIndex = idx;
                string tip = (idx >= 0 && idx < _tabTips.Length) ? _tabTips[idx] : string.Empty;
                _tabToolTip.SetToolTip(this, tip);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                this.Invalidate();
            }
            if (_lastTipIndex != -1)
            {
                _lastTipIndex = -1;
                _tabToolTip?.SetToolTip(this, string.Empty);
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            int idx = HitTestTab(e.X);
            if (idx >= 0 && idx < _tabControl.TabCount && _tabControl.SelectedIndex != idx)
            {
                _tabControl.SelectedIndex = idx;
                this.Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_disposed || _tabControl == null || _tabControl.IsDisposed) return;

            var skin = MaterialSkinManager.Instance;
            Color primary = skin.ColorScheme.PrimaryColor;
            Color accent = skin.ColorScheme.AccentColor;
            Color textOnPrimary = skin.ColorScheme.TextColor;

            _bgBrush.Color = primary;
            _indicatorBrush.Color = accent;
            _hoverBrush.Color = Color.FromArgb(28, 255, 255, 255);

            Graphics g = e.Graphics;
            g.FillRectangle(_bgBrush, this.ClientRectangle);

            int count = _tabControl.TabCount;
            int selected = _tabControl.SelectedIndex;
            const int indicatorHeight = 3;

            for (int i = 0; i < count; i++)
            {
                Rectangle tabRect = GetTabRect(i);

                if (i == _hoverIndex && i != selected)
                {
                    g.FillRectangle(_hoverBrush, tabRect);
                }

                bool isSelected = (i == selected);
                Color textColor = isSelected
                    ? textOnPrimary
                    : Color.FromArgb(175, textOnPrimary.R, textOnPrimary.G, textOnPrimary.B);

                var textRect = new Rectangle(tabRect.X + 2, tabRect.Y, Math.Max(1, tabRect.Width - 4), Math.Max(1, tabRect.Height - indicatorHeight));
                string title = _tabControl.TabPages[i].Text ?? string.Empty;

                TextRenderer.DrawText(
                    g,
                    title,
                    isSelected ? _activeFont : _normalFont,
                    textRect,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                if (isSelected)
                {
                    g.FillRectangle(_indicatorBrush, tabRect.X, this.Height - indicatorHeight, tabRect.Width, indicatorHeight);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                ThemeManager.ActiveModeChanged -= ThemeManager_ActiveModeChanged;
                if (_mirrorTarget != null && !_mirrorTarget.IsDisposed)
                {
                    _mirrorTarget.LocationChanged -= MirrorTarget_BoundsChanged;
                    _mirrorTarget.SizeChanged -= MirrorTarget_BoundsChanged;
                }
                if (_tabControl != null && !_tabControl.IsDisposed)
                {
                    _tabControl.SelectedIndexChanged -= TabControl_SelectedIndexChanged;
                }
                _activeFont?.Dispose();
                _activeFont = null;
                _normalFont?.Dispose();
                _normalFont = null;
                _bgBrush?.Dispose();
                _bgBrush = null;
                _hoverBrush?.Dispose();
                _hoverBrush = null;
                _indicatorBrush?.Dispose();
                _indicatorBrush = null;
            }
            base.Dispose(disposing);
        }
    }
}
