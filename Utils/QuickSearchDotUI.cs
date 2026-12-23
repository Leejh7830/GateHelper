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

    /// <summary>
    /// MaterialButton은 단일 줄 텍스트만 렌더링하므로, 긴 서버명이 잘릴 때 버튼 내부 상단(게이지 위)에
    /// 2줄 중앙 정렬로 깔끔하게 표시해 주는 초경량 오버레이 컨트롤입니다. (Enabled=false로 클릭 그대로 통과)
    /// </summary>
    public sealed class QuickConnectTwoLineOverlay : Control
    {
        private readonly Control _button;
        private readonly int _bottomReservedPx;
        private Font _lineFont = new Font("맑은 고딕", 8.0f, FontStyle.Bold);
        private SolidBrush _bgBrush = new SolidBrush(Color.FromArgb(55, 71, 79));
        private string _line1 = string.Empty;
        private string _line2 = string.Empty;
        private string _hiddenButtonText;
        private bool _disposed;

        public QuickConnectTwoLineOverlay(Control targetButton, int bottomReservedPx = 10)
        {
            _button = targetButton ?? throw new ArgumentNullException(nameof(targetButton));
            _bottomReservedPx = Math.Max(2, bottomReservedPx);

            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint,
                true);
            this.TabStop = false;
            this.Enabled = false;
            this.Visible = false;

            SyncPosition();
            _button.SizeChanged += Button_SizeChanged;
            _button.Controls.Add(this);
            this.BringToFront();
        }

        private void Button_SizeChanged(object sender, EventArgs e)
        {
            SyncPosition();
        }

        private void SyncPosition()
        {
            if (_disposed || _button == null || _button.IsDisposed) return;
            // 하단 예약 영역(도트 게이지 등)을 비우고 버튼 내부 중앙에 배치
            this.Bounds = new Rectangle(4, 3, Math.Max(20, _button.Width - 8), Math.Max(20, _button.Height - 3 - _bottomReservedPx));
        }

        /// <summary>
        /// 서버명이 버튼 1줄 폭을 넘으면 2줄로 자동 분할해 표시하고, 1줄에 들어가면 숨겨 기본 렌더링을 유지합니다.
        /// </summary>
        public void SetServerText(string serverName)
        {
            if (_disposed || _button == null || _button.IsDisposed) return;
            if (string.IsNullOrWhiteSpace(serverName))
            {
                HideOverlay();
                return;
            }

            SyncPosition();
            int singleLineWidth = TextRenderer.MeasureText(serverName, _button.Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
            if (singleLineWidth <= _button.Width - 14)
            {
                HideOverlay();
                return;
            }

            // 긴 원본 문자열이 MaterialButton 기본 1줄 렌더링으로 오버레이 좌우 바깥에 삐져나오는 현상 원천 차단
            _hiddenButtonText = serverName;
            if (!string.IsNullOrEmpty(_button.Text))
            {
                _button.Text = string.Empty;
            }

            SplitIntoTwoLines(serverName, this.Width - 4, out _line1, out _line2);
            this.Visible = true;
            this.BringToFront();
            this.Invalidate();
        }

        public void HideOverlay()
        {
            if (_disposed) return;
            _line1 = string.Empty;
            _line2 = string.Empty;
            if (this.Visible) this.Visible = false;

            if (_hiddenButtonText != null && _button != null && !_button.IsDisposed && string.IsNullOrEmpty(_button.Text))
            {
                _button.Text = _hiddenButtonText;
            }
            _hiddenButtonText = null;
        }

        private void SplitIntoTwoLines(string text, int maxLineWidth, out string l1, out string l2)
        {
            // 1차: 전체 길이의 중앙 근처에서 구분자('-', '_', ' ')를 우선 탐색해 자연스럽게 2줄 분할
            int mid = text.Length / 2;
            int bestSplit = -1;
            int bestDist = int.MaxValue;

            for (int i = 2; i < text.Length - 2; i++)
            {
                char ch = text[i];
                if (ch == '-' || ch == '_' || ch == ' ')
                {
                    int splitPos = i + 1; // 구분자를 1줄 끝에 포함
                    int dist = Math.Abs(splitPos - mid);
                    string cand1 = text.Substring(0, splitPos);
                    int w1 = TextRenderer.MeasureText(cand1, _lineFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    if (w1 <= maxLineWidth && dist < bestDist)
                    {
                        bestDist = dist;
                        bestSplit = splitPos;
                    }
                }
            }

            // 2차: 적절한 구분자가 없으면 1줄 폭에 맞는 최대 문자 위치에서 분할
            if (bestSplit < 0)
            {
                bestSplit = 1;
                for (int i = 1; i < text.Length; i++)
                {
                    int w = TextRenderer.MeasureText(text.Substring(0, i), _lineFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    if (w <= maxLineWidth) bestSplit = i;
                    else break;
                }
            }

            l1 = text.Substring(0, bestSplit).Trim();
            l2 = text.Substring(bestSplit).Trim();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_disposed || !this.Visible || _bgBrush == null || _lineFont == null) return;

            var scheme = MaterialSkin.MaterialSkinManager.Instance.ColorScheme;
            var mb = _button as MaterialSkin.Controls.MaterialButton;
            Color primary = (mb != null && mb.UseAccentColor) ? scheme.AccentColor : scheme.PrimaryColor;
            Color textOnPrimary = scheme.TextColor;

            _bgBrush.Color = primary;
            e.Graphics.FillRectangle(_bgBrush, this.ClientRectangle);

            double lum = 0.299 * primary.R + 0.587 * primary.G + 0.114 * primary.B;
            Color fore = lum > 170 ? Color.FromArgb(30, 41, 59) : textOnPrimary;

            int halfH = this.Height / 2;
            var r1 = new Rectangle(2, 0, Math.Max(1, this.Width - 4), halfH);
            var r2 = new Rectangle(2, halfH - 1, Math.Max(1, this.Width - 4), this.Height - halfH + 1);

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics, _line1, _lineFont, r1, fore, flags);
            TextRenderer.DrawText(e.Graphics, _line2, _lineFont, r2, fore, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                if (_button != null && !_button.IsDisposed)
                {
                    _button.SizeChanged -= Button_SizeChanged;
                }
                _lineFont?.Dispose();
                _lineFont = null;
                _bgBrush?.Dispose();
                _bgBrush = null;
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
        // #14: 비일치(Regular) / 일치(Bold) 구분용 정적 수명 캐시 폰트 (OnDrawItem 내 GC 할당 0)
        private Font _kwRegFont = new Font("맑은 고딕", 9f, FontStyle.Regular);
        private Font _kwBoldFont = new Font("맑은 고딕", 9f, FontStyle.Bold);
        private Font _subRegFont = new Font("맑은 고딕", 8.5f, FontStyle.Regular);
        private Font _subBoldFont = new Font("맑은 고딕", 8.5f, FontStyle.Bold);
        private Font _srvRegFont = new Font("맑은 고딕", 8.5f, FontStyle.Regular);
        private Font _srvBoldFont = new Font("맑은 고딕", 8.5f, FontStyle.Bold);

        private SolidBrush _bgBrush = new SolidBrush(Color.FromArgb(20, 25, 35));
        private SolidBrush _selBgBrush = new SolidBrush(Color.FromArgb(35, 59, 94));
        private Pen _rowDividerPen = new Pen(Color.FromArgb(42, 52, 70), 1f);
        private Color _kwColor = Color.FromArgb(255, 209, 102);
        private Color _subColor = Color.FromArgb(110, 231, 183);
        private Color _srvColor = Color.White;
        private Color _noticeTitleColor = Color.FromArgb(226, 232, 240);
        private Color _noticeSubColor = Color.FromArgb(148, 163, 184);

        private ToolTip _itemToolTip = new ToolTip { InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
        private int _hoverIndex = -1;
        private int _kwColumnWidth = 90;
        private int _lockedPopupWidth = 0;
        private int _wheelDeltaAccum = 0;
        private string _currentNormalizedQuery = string.Empty;
        private bool _isLightTheme = false;
        private bool _lastAppliedScrollDark = false;
        private bool _hasAppliedScrollTheme = false;

        private QuickSearchPopupHost _popupHost;
        private Form _boundOwnerForm;
        private Control _anchorInput;
        private Rectangle _popupScreenBounds = Rectangle.Empty;
        private bool _isPopupOpen;
        private PopupOutsideMessageFilter _outsideFilter;
        private PostPickDoubleClickGuard _postPickGuard;

        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int WM_VSCROLL = 0x0115;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCRBUTTONDOWN = 0x00A4;

        private static readonly IntPtr MA_NOACTIVATE = new IntPtr(3);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int SW_HIDE = 0;
        private const int SW_SHOWNA = 8;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public new bool Visible => _isPopupOpen;

        public bool IsCursorOverPopup()
        {
            if (!_isPopupOpen || _popupHost == null || _popupHost.IsDisposed || _popupScreenBounds.IsEmpty) return false;
            return _popupScreenBounds.Contains(Control.MousePosition);
        }

        private void ClearItemToolTip()
        {
            if (_itemToolTip == null || !this.IsHandleCreated) return;
            try
            {
                _itemToolTip.Hide(this);
                _itemToolTip.SetToolTip(this, string.Empty);
            }
            catch { }
        }

        private bool IsCursorOverAnchorInput()
        {
            if (_anchorInput == null || _anchorInput.IsDisposed || !_anchorInput.IsHandleCreated) return false;
            Rectangle rect = _anchorInput.RectangleToScreen(_anchorInput.ClientRectangle);
            return rect.Contains(Control.MousePosition);
        }

        private sealed class QuickSearchPopupHost : Form
        {
            private const int WS_POPUP = unchecked((int)0x80000000);
            private const int WS_EX_TOPMOST = 0x00000008;
            private const int WS_EX_TOOLWINDOW = 0x00000080;
            private const int WS_EX_NOACTIVATE = 0x08000000;
            private const int WM_MOUSEACTIVATE = 0x0021;
            private static readonly IntPtr MA_NOACTIVATE = new IntPtr(3);

            public QuickSearchPopupHost()
            {
                this.AutoScaleMode = AutoScaleMode.None;
                this.FormBorderStyle = FormBorderStyle.None;
                this.StartPosition = FormStartPosition.Manual;
                this.ShowInTaskbar = false;
                this.Padding = Padding.Empty;
                this.Margin = Padding.Empty;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.Style = WS_POPUP;
                    cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                    return cp;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_MOUSEACTIVATE)
                {
                    m.Result = MA_NOACTIVATE;
                    return;
                }
                base.WndProc(ref m);
            }
        }

        /// <summary>
        /// F3 보충 + #17: 팝업이 열려 있는 동안에만 등록되어 바깥 클릭 닫기(폼 여백 포함)와 팝업 위 휠 스크롤을 처리합니다.
        /// </summary>
        private sealed class PopupOutsideMessageFilter : IMessageFilter
        {
            private readonly QuickSearchDropdown _owner;

            public PopupOutsideMessageFilter(QuickSearchDropdown owner)
            {
                _owner = owner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (_owner == null || _owner.IsDisposed || !_owner._isPopupOpen)
                    return false;

                if (m.Msg == WM_MOUSEWHEEL)
                {
                    if (_owner.IsCursorOverPopup())
                    {
                        int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                        _owner.HandleWheelDelta(delta);
                        return true;
                    }
                    return false;
                }

                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN || m.Msg == WM_MBUTTONDOWN ||
                    m.Msg == WM_NCLBUTTONDOWN || m.Msg == WM_NCRBUTTONDOWN)
                {
                    if (!_owner.IsCursorOverPopup() && !_owner.IsCursorOverAnchorInput())
                    {
                        _owner.HideDropdown();
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// #9: 항목 클릭 직후 더블클릭의 두 번째 클릭이 팝업 아래 메인 폼 컨트롤에 닿지 않도록 350ms·반경 8px 내 1회만 흡수합니다.
        /// </summary>
        private sealed class PostPickDoubleClickGuard : IMessageFilter
        {
            private readonly QuickSearchDropdown _owner;
            private readonly int _expireTick;
            private readonly Point _pickScreenPt;
            private bool _active;

            public PostPickDoubleClickGuard(QuickSearchDropdown owner, Point pickScreenPt)
            {
                _owner = owner;
                _pickScreenPt = pickScreenPt;
                _expireTick = unchecked(Environment.TickCount + 350);
                _active = true;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (!_active) return false;

                int remaining = unchecked(_expireTick - Environment.TickCount);
                if (remaining <= 0)
                {
                    Detach();
                    return false;
                }

                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK)
                {
                    Point cur = Control.MousePosition;
                    bool nearPick = Math.Abs(cur.X - _pickScreenPt.X) <= 8 && Math.Abs(cur.Y - _pickScreenPt.Y) <= 8;
                    Detach();
                    if (nearPick)
                    {
                        return true;
                    }
                }
                return false;
            }

            public void Detach()
            {
                if (!_active) return;
                _active = false;
                try { Application.RemoveMessageFilter(this); } catch { }
                if (_owner != null && ReferenceEquals(_owner._postPickGuard, this))
                {
                    _owner._postPickGuard = null;
                }
            }
        }

        public event Action<Util.ServerMappingCandidate> ItemPicked;
        public event Action DropdownClosed;

        public QuickSearchDropdown()
        {
            this.DrawMode = DrawMode.OwnerDrawFixed;
            this.ItemHeight = 42;
            this.IntegralHeight = false;
            this.BorderStyle = BorderStyle.FixedSingle;
            this.TabStop = false;
            this.Cursor = Cursors.Hand;
            this.DoubleBuffered = true;
            this.Dock = DockStyle.Fill;

            _popupHost = new QuickSearchPopupHost();
            _popupHost.Controls.Add(this);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == WM_VSCROLL && _isPopupOpen)
            {
                SyncSelectionIntoViewport();
            }
        }

        private void EnsureOwnerHooks(Form ownerForm)
        {
            if (ownerForm == null || ReferenceEquals(_boundOwnerForm, ownerForm)) return;
            UnhookOwnerForm();
            _boundOwnerForm = ownerForm;
            _boundOwnerForm.LocationChanged += OwnerForm_HideDropdown;
            _boundOwnerForm.SizeChanged += OwnerForm_HideDropdown;
            _boundOwnerForm.Deactivate += OwnerForm_HideDropdown;
            _boundOwnerForm.VisibleChanged += OwnerForm_HideDropdown;
            _boundOwnerForm.FormClosing += OwnerForm_FormClosing;
        }

        private void UnhookOwnerForm()
        {
            if (_boundOwnerForm == null) return;
            _boundOwnerForm.LocationChanged -= OwnerForm_HideDropdown;
            _boundOwnerForm.SizeChanged -= OwnerForm_HideDropdown;
            _boundOwnerForm.Deactivate -= OwnerForm_HideDropdown;
            _boundOwnerForm.VisibleChanged -= OwnerForm_HideDropdown;
            _boundOwnerForm.FormClosing -= OwnerForm_FormClosing;
            _boundOwnerForm = null;
        }

        private void OwnerForm_HideDropdown(object sender, EventArgs e)
        {
            HideDropdown();
        }

        private void OwnerForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            HideDropdown();
        }

        private void AttachOutsideFilter()
        {
            if (_outsideFilter != null) return;
            _outsideFilter = new PopupOutsideMessageFilter(this);
            Application.AddMessageFilter(_outsideFilter);
        }

        private void DetachOutsideFilter()
        {
            if (_outsideFilter == null) return;
            try { Application.RemoveMessageFilter(_outsideFilter); } catch { }
            _outsideFilter = null;
        }

        private void ArmPostPickDoubleClickGuard(Point screenPoint)
        {
            _postPickGuard?.Detach();
            _postPickGuard = new PostPickDoubleClickGuard(this, screenPoint);
            Application.AddMessageFilter(_postPickGuard);
        }

        public void ShowEmptyNotice(Control anchorLeft, Control anchorRight, string title, string subtitle)
        {
            var notice = new List<Util.ServerMappingCandidate>(1)
            {
                new Util.ServerMappingCandidate
                {
                    ProcessName = title ?? "검색 결과 없음",
                    DisplayKeyword = subtitle ?? string.Empty,
                    TargetServer = string.Empty,
                    SelectedText = string.Empty,
                    IsEmptyNotice = true
                }
            };
            ShowMatches(anchorLeft, anchorRight, notice, string.Empty);
        }

        public void ShowMatches(Control anchorLeft, Control anchorRight, List<Util.ServerMappingCandidate> matches, string query = null)
        {
            if (matches == null || matches.Count == 0 || anchorLeft == null || anchorLeft.Parent == null)
            {
                HideDropdown();
                return;
            }

            _anchorInput = anchorLeft;
            _currentNormalizedQuery = Util.NormalizeSpacing(query);
            ApplyThemePalette();

            // DPI 배율(100%/125%/150%)에서도 2줄 텍스트가 세로로 잘리지 않도록 실제 폰트 높이 기준으로 ItemHeight 보정
            int line1H = TextRenderer.MeasureText("Ag한", _kwBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Height;
            int line2H = TextRenderer.MeasureText("Ag한", _subBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Height;
            int computedItemH = Math.Max(42, line1H + line2H + 8);
            if (this.ItemHeight != computedItemH)
            {
                this.ItemHeight = computedItemH;
            }

            bool isNoticeOnly = matches.Count == 1 && matches[0].IsEmptyNotice;

            this.BeginUpdate();
            try
            {
                this.Items.Clear();
                for (int i = 0; i < matches.Count; i++)
                {
                    this.Items.Add(matches[i]);
                }
                if (isNoticeOnly)
                {
                    this.SelectedIndex = -1;
                }
                else if (this.Items.Count > 0)
                {
                    this.SelectedIndex = 0;
                }
            }
            finally
            {
                this.EndUpdate();
            }

            Control parent = anchorLeft.Parent;
            Form ownerForm = anchorLeft.FindForm();
            EnsureOwnerHooks(ownerForm);

            int visibleCount = Math.Min(matches.Count, 4); // 사용자 확정: 2줄 표시 기준 최대 4건
            int neededHeight = visibleCount * this.ItemHeight + 4;

            // 항상 입력칸 바로 아래로만 열기 (최상위 비활성화 팝업 호스트로 폼 하단 밖까지 확장, 위로 열기 금지)
            Point anchorBottomLeftScreen = parent.PointToScreen(new Point(anchorLeft.Left, anchorLeft.Bottom));
            Point anchorRightEdgeScreen = anchorRight != null
                ? parent.PointToScreen(new Point(anchorRight.Right, anchorLeft.Bottom))
                : new Point(anchorBottomLeftScreen.X + anchorLeft.Width, anchorBottomLeftScreen.Y);
            Rectangle workArea = Screen.FromControl(anchorLeft).WorkingArea;

            int screenY = anchorBottomLeftScreen.Y + 2;
            int maxHeightBelowScreen = Math.Max(this.ItemHeight + 4, workArea.Bottom - screenY - 4);
            int desiredHeight = Math.Min(neededHeight, maxHeightBelowScreen);
            bool hasScrollBar = matches.Count > visibleCount || (matches.Count * this.ItemHeight + 4 > desiredHeight);

            int baseWidth = anchorRight != null
                ? Math.Max(anchorLeft.Width, anchorRight.Right - anchorLeft.Left)
                : anchorLeft.Width;

            // F3-3 + #15: 후보가 많아도 상위 최대 40건만 측정해 O(1) 타이핑 반응성 유지
            int maxKwW = 56;
            int maxSrvW = isNoticeOnly ? 0 : 80;
            int measureCount = Math.Min(matches.Count, 40);
            for (int i = 0; i < measureCount; i++)
            {
                var m = matches[i];
                int leftW;
                if (!string.IsNullOrEmpty(m.ProcessName))
                {
                    int pW = TextRenderer.MeasureText(m.ProcessName, _kwBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    int kW = string.IsNullOrEmpty(m.DisplayKeyword)
                        ? 0
                        : TextRenderer.MeasureText(m.DisplayKeyword, _subBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    leftW = Math.Max(pW, kW);
                }
                else
                {
                    leftW = TextRenderer.MeasureText(m.DisplayKeyword ?? string.Empty, _kwBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                }
                if (leftW > maxKwW) maxKwW = leftW;

                if (!m.IsEmptyNotice)
                {
                    int srvW = TextRenderer.MeasureText("➔ " + (m.TargetServer ?? string.Empty), _srvBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    if (srvW > maxSrvW) maxSrvW = srvW;
                }
            }

            const int padX = 8;
            const int gap = 10;
            int scrollW = hasScrollBar ? SystemInformation.VerticalScrollBarWidth : 0;

            // #15: 최상위 팝업이므로 폼 너비 제한을 풀어 작업영역 안에서 긴 이름을 최대한 다 표시 (최대 720px 상한)
            int maxAllowedWidth = Math.Max(baseWidth, Math.Min(workArea.Width - 16, 720));
            int neededWidth = isNoticeOnly
                ? padX * 2 + maxKwW + 12
                : padX * 2 + maxKwW + gap + maxSrvW + scrollW + 8;
            int rawWidth = Math.Min(maxAllowedWidth, Math.Max(baseWidth, neededWidth));

            // #15: 열려 있는 동안 타이핑으로 목록이 좌우로 출렁이지 않게 최소 폭 유지 (닫혔다 새로 열 때 초기화)
            if (_isPopupOpen && _lockedPopupWidth > rawWidth)
            {
                rawWidth = Math.Min(maxAllowedWidth, _lockedPopupWidth);
            }
            _lockedPopupWidth = rawWidth;
            int width = rawWidth;

            int usableW = Math.Max(80, width - padX * 2 - scrollW);
            if (isNoticeOnly)
            {
                _kwColumnWidth = usableW;
            }
            else
            {
                int reservedSrvW = Math.Min(maxSrvW + 8, Math.Max(88, (int)(usableW * 0.45)));
                int maxLeftW = Math.Max(64, usableW - reservedSrvW - gap);
                _kwColumnWidth = Math.Min(maxKwW + 6, maxLeftW);
            }

            // 우측 끝을 버튼 우측에 맞추고 왼쪽으로 자연스럽게 확장 (모니터 작업영역 좌우 경계 보호)
            int screenX = Math.Min(anchorBottomLeftScreen.X, anchorRightEdgeScreen.X - width);
            if (screenX < workArea.Left + 4) screenX = workArea.Left + 4;
            if (screenX + width > workArea.Right - 4) screenX = Math.Max(workArea.Left + 4, workArea.Right - 4 - width);

            this._hoverIndex = -1;
            if (_isPopupOpen)
            {
                ClearItemToolTip();
            }

            if (_popupHost != null && !_popupHost.IsDisposed)
            {
                _popupHost.BackColor = this.BackColor;
                if (!_popupHost.IsHandleCreated)
                {
                    var _ = _popupHost.Handle;
                }
                if (!this.IsHandleCreated)
                {
                    var _ = this.Handle;
                }

                // Form.Visible=false 상태에서 SetWindowPos만 호출하면 WinForms Dock 레이아웃이 안 돌아
                // 회색 빈 창이 되므로, 자식 ListBox 크기·표시를 명시적으로 동기화하고 즉시 리페인트합니다.
                this.SetBounds(0, 0, width, desiredHeight);
                ShowWindow(this.Handle, SW_SHOWNA);
                bool shown = SetWindowPos(_popupHost.Handle, HWND_TOPMOST, screenX, screenY, width, desiredHeight, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                _isPopupOpen = shown;
                if (shown)
                {
                    _popupScreenBounds = new Rectangle(screenX, screenY, width, desiredHeight);
                    ApplyScrollBarTheme();
                    AttachOutsideFilter();
                    this.Invalidate();
                    this.Update();
                }
                else
                {
                    _popupScreenBounds = Rectangle.Empty;
                    DetachOutsideFilter();
                }
            }
        }

        public void HideDropdown()
        {
            bool wasOpen = _isPopupOpen;
            _isPopupOpen = false;
            _lockedPopupWidth = 0;
            _popupScreenBounds = Rectangle.Empty;
            DetachOutsideFilter();
            ClearItemToolTip();

            if (_popupHost != null && !_popupHost.IsDisposed && _popupHost.IsHandleCreated)
            {
                ShowWindow(_popupHost.Handle, SW_HIDE);
            }
            _hoverIndex = -1;
            _wheelDeltaAccum = 0;

            if (wasOpen)
            {
                DropdownClosed?.Invoke();
            }
        }

        public bool TryGetSelected(out Util.ServerMappingCandidate item)
        {
            if (_isPopupOpen && this.SelectedIndex >= 0 && this.SelectedIndex < this.Items.Count)
            {
                var candidate = (Util.ServerMappingCandidate)this.Items[this.SelectedIndex];
                if (candidate != null && !candidate.IsEmptyNotice)
                {
                    item = candidate;
                    return true;
                }
            }
            item = null;
            return false;
        }

        public void MoveSelection(int delta)
        {
            if (!_isPopupOpen || this.Items.Count == 0) return;
            if (this.Items.Count == 1 && ((Util.ServerMappingCandidate)this.Items[0]).IsEmptyNotice) return;

            int current = this.SelectedIndex;
            int next = current < 0 ? 0 : current + delta;
            if (next < 0) next = this.Items.Count - 1;
            else if (next >= this.Items.Count) next = 0;
            this.SelectedIndex = next;
        }

        /// <summary>
        /// #17 + G3: 휠 델타를 120(WHEEL_DELTA) 단위로 누적해 이동하므로 일반 휠(1노치=1칸)과 트랙패드·고해상도 휠 모두 안정적으로 동작합니다.
        /// </summary>
        public void HandleWheelDelta(int delta)
        {
            if (!_isPopupOpen || this.Items.Count == 0 || delta == 0) return;
            if (this.Items.Count == 1 && ((Util.ServerMappingCandidate)this.Items[0]).IsEmptyNotice) return;

            const int WheelNotch = 120;
            // 방향 전환 시 잔여 누적값 초기화
            if ((_wheelDeltaAccum > 0 && delta < 0) || (_wheelDeltaAccum < 0 && delta > 0))
            {
                _wheelDeltaAccum = 0;
            }
            _wheelDeltaAccum += delta;

            int notches = _wheelDeltaAccum / WheelNotch;
            if (notches == 0) return;
            _wheelDeltaAccum -= notches * WheelNotch;

            int step = -notches; // 위로(+120) → 인덱스 감소(-1), 아래로(-120) → 인덱스 증가(+1)
            int current = this.SelectedIndex < 0 ? 0 : this.SelectedIndex;
            int next = Math.Max(0, Math.Min(this.Items.Count - 1, current + step));
            if (next != this.SelectedIndex)
            {
                this.SelectedIndex = next;
            }
        }

        /// <summary>
        /// #17: 스크롤바 드래그로 보이는 구간이 바뀌었을 때 선택 항목이 화면 밖이면 보이는 구간 안으로 동기화합니다.
        /// </summary>
        private void SyncSelectionIntoViewport()
        {
            if (this.Items.Count == 0) return;
            if (this.Items.Count == 1 && ((Util.ServerMappingCandidate)this.Items[0]).IsEmptyNotice) return;

            int visibleRows = Math.Max(1, this.ClientSize.Height / Math.Max(1, this.ItemHeight));
            int first = Math.Max(0, this.TopIndex);
            int last = Math.Min(this.Items.Count - 1, first + visibleRows - 1);

            if (this.SelectedIndex < first)
            {
                this.SelectedIndex = first;
            }
            else if (this.SelectedIndex > last)
            {
                this.SelectedIndex = last;
            }
        }

        /// <summary>
        /// #22: ThemeManager.ActiveMode 10종 전체에 맞춘 드롭다운 팔레트 적용
        /// </summary>
        private void ApplyThemePalette()
        {
            AppThemeMode mode = ThemeManager.ActiveMode;
            switch (mode)
            {
                case AppThemeMode.Light:
                    _isLightTheme = true;
                    this.BackColor = Color.FromArgb(250, 251, 253);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(224, 235, 252);
                    _rowDividerPen.Color = Color.FromArgb(226, 232, 240);
                    _kwColor = Color.FromArgb(30, 58, 138);
                    _subColor = Color.FromArgb(15, 118, 110);
                    _srvColor = Color.FromArgb(15, 23, 42);
                    _noticeTitleColor = Color.FromArgb(51, 65, 85);
                    _noticeSubColor = Color.FromArgb(100, 116, 139);
                    break;

                case AppThemeMode.RetroPaper:
                    _isLightTheme = true;
                    this.BackColor = Color.FromArgb(247, 246, 241);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(226, 229, 238);
                    _rowDividerPen.Color = Color.FromArgb(218, 214, 204);
                    _kwColor = Color.FromArgb(43, 51, 72);
                    _subColor = Color.FromArgb(176, 42, 65);
                    _srvColor = Color.FromArgb(31, 36, 48);
                    _noticeTitleColor = Color.FromArgb(43, 51, 72);
                    _noticeSubColor = Color.FromArgb(107, 114, 128);
                    break;

                case AppThemeMode.Sage:
                    _isLightTheme = true;
                    this.BackColor = Color.FromArgb(243, 247, 245);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(217, 232, 226);
                    _rowDividerPen.Color = Color.FromArgb(209, 222, 216);
                    _kwColor = Color.FromArgb(45, 79, 68);
                    _subColor = Color.FromArgb(168, 72, 42);
                    _srvColor = Color.FromArgb(26, 40, 35);
                    _noticeTitleColor = Color.FromArgb(45, 79, 68);
                    _noticeSubColor = Color.FromArgb(95, 116, 108);
                    break;

                case AppThemeMode.Nord:
                    _isLightTheme = false;
                    this.BackColor = Color.FromArgb(46, 52, 64);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(67, 76, 94);
                    _rowDividerPen.Color = Color.FromArgb(59, 66, 82);
                    _kwColor = Color.FromArgb(136, 192, 208);
                    _subColor = Color.FromArgb(163, 190, 140);
                    _srvColor = Color.FromArgb(236, 239, 244);
                    _noticeTitleColor = Color.FromArgb(216, 222, 233);
                    _noticeSubColor = Color.FromArgb(148, 163, 184);
                    break;

                case AppThemeMode.Forest:
                    _isLightTheme = false;
                    this.BackColor = Color.FromArgb(19, 40, 31);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(35, 74, 56);
                    _rowDividerPen.Color = Color.FromArgb(32, 60, 47);
                    _kwColor = Color.FromArgb(116, 198, 157);
                    _subColor = Color.FromArgb(250, 204, 21);
                    _srvColor = Color.FromArgb(236, 253, 245);
                    _noticeTitleColor = Color.FromArgb(209, 250, 229);
                    _noticeSubColor = Color.FromArgb(134, 179, 158);
                    break;

                case AppThemeMode.Amber:
                    _isLightTheme = false;
                    this.BackColor = Color.FromArgb(41, 33, 28);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(74, 57, 45);
                    _rowDividerPen.Color = Color.FromArgb(62, 49, 41);
                    _kwColor = Color.FromArgb(251, 191, 36);
                    _subColor = Color.FromArgb(253, 186, 116);
                    _srvColor = Color.FromArgb(254, 243, 199);
                    _noticeTitleColor = Color.FromArgb(245, 232, 214);
                    _noticeSubColor = Color.FromArgb(186, 164, 145);
                    break;

                case AppThemeMode.Cyan:
                    _isLightTheme = false;
                    this.BackColor = Color.FromArgb(14, 22, 36);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(25, 50, 78);
                    _rowDividerPen.Color = Color.FromArgb(30, 46, 68);
                    _kwColor = Color.FromArgb(56, 189, 248);
                    _subColor = Color.FromArgb(110, 231, 183);
                    _srvColor = Color.White;
                    _noticeTitleColor = Color.FromArgb(224, 242, 254);
                    _noticeSubColor = Color.FromArgb(148, 163, 184);
                    break;

                case AppThemeMode.Violet:
                    _isLightTheme = false;
                    this.BackColor = Color.FromArgb(20, 17, 38);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(46, 38, 82);
                    _rowDividerPen.Color = Color.FromArgb(40, 35, 68);
                    _kwColor = Color.FromArgb(196, 181, 253);
                    _subColor = Color.FromArgb(125, 211, 252);
                    _srvColor = Color.White;
                    _noticeTitleColor = Color.FromArgb(237, 233, 254);
                    _noticeSubColor = Color.FromArgb(167, 158, 196);
                    break;

                case AppThemeMode.Emerald:
                    _isLightTheme = false;
                    this.BackColor = Color.FromArgb(12, 28, 25);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(24, 58, 52);
                    _rowDividerPen.Color = Color.FromArgb(25, 48, 44);
                    _kwColor = Color.FromArgb(52, 211, 153);
                    _subColor = Color.FromArgb(125, 211, 252);
                    _srvColor = Color.White;
                    _noticeTitleColor = Color.FromArgb(209, 250, 229);
                    _noticeSubColor = Color.FromArgb(140, 178, 170);
                    break;

                case AppThemeMode.Dark:
                default:
                    _isLightTheme = false;
                    this.BackColor = Color.FromArgb(20, 25, 35);
                    _bgBrush.Color = this.BackColor;
                    _selBgBrush.Color = Color.FromArgb(35, 59, 94);
                    _rowDividerPen.Color = Color.FromArgb(42, 52, 70);
                    _kwColor = Color.FromArgb(255, 209, 102);
                    _subColor = Color.FromArgb(110, 231, 183);
                    _srvColor = Color.White;
                    _noticeTitleColor = Color.FromArgb(226, 232, 240);
                    _noticeSubColor = Color.FromArgb(148, 163, 184);
                    break;
            }
        }

        private void ApplyScrollBarTheme()
        {
            if (!this.IsHandleCreated) return;
            bool wantDark = !_isLightTheme;
            if (_hasAppliedScrollTheme && _lastAppliedScrollDark == wantDark) return;
            _hasAppliedScrollTheme = true;
            _lastAppliedScrollDark = wantDark;
            try
            {
                SetWindowTheme(this.Handle, wantDark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch { }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            HandleWheelDelta(e.Delta);
        }

        private bool IsItemTextTruncated(Util.ServerMappingCandidate item)
        {
            if (item == null || item.IsEmptyNotice) return false;
            const int padX = 8;
            int boundsW = Math.Max(80, this.ClientSize.Width);
            int kwW = Math.Min(_kwColumnWidth, Math.Max(48, boundsW - padX * 2 - 44));
            int srvW = Math.Max(40, boundsW - (padX + kwW + 4) - padX);

            if (!string.IsNullOrEmpty(item.ProcessName))
            {
                if (TextRenderer.MeasureText(item.ProcessName, _kwBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width > kwW)
                    return true;
                if (!string.IsNullOrEmpty(item.DisplayKeyword) &&
                    TextRenderer.MeasureText(item.DisplayKeyword, _subBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width > kwW)
                    return true;
            }
            else if (!string.IsNullOrEmpty(item.DisplayKeyword))
            {
                if (TextRenderer.MeasureText(item.DisplayKeyword, _kwBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width > kwW)
                    return true;
            }

            if (TextRenderer.MeasureText("➔ " + (item.TargetServer ?? string.Empty), _srvBoldFont, Size.Empty, TextFormatFlags.NoPrefix).Width > srvW)
                return true;

            return false;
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
                    var item = (Util.ServerMappingCandidate)this.Items[idx];
                    if (item.IsEmptyNotice)
                    {
                        ClearItemToolTip();
                        return;
                    }

                    this.SelectedIndex = idx;

                    // #16: 실제로 잘린(말줄임된) 항목에만 호버 툴팁 표시
                    if (IsItemTextTruncated(item))
                    {
                        string leftTip = !string.IsNullOrEmpty(item.ProcessName)
                            ? (string.IsNullOrEmpty(item.DisplayKeyword) ? item.ProcessName : $"{item.ProcessName} ({item.DisplayKeyword})")
                            : item.DisplayKeyword;
                        try { _itemToolTip?.SetToolTip(this, $"{leftTip} ➔ {item.TargetServer}"); } catch { }
                    }
                    else
                    {
                        ClearItemToolTip();
                    }
                }
                else
                {
                    ClearItemToolTip();
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            // #2: 왼쪽 클릭만 선택 확정 (우클릭·가운데 클릭은 선택·닫힘·무장 모두 무시)
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            base.OnMouseDown(e);

            if (e.X < 0 || e.X >= this.ClientSize.Width || e.Y < 0 || e.Y >= this.ClientSize.Height)
                return;

            int idx = this.IndexFromPoint(e.Location);
            if (idx >= 0 && idx < this.Items.Count)
            {
                var picked = (Util.ServerMappingCandidate)this.Items[idx];
                if (picked == null || picked.IsEmptyNotice)
                    return;

                // #9: 더블클릭 두 번째 클릭이 팝업 아래 컨트롤에 관통되지 않도록 단기 가드 무장
                Point screenPt = this.PointToScreen(e.Location);
                HideDropdown();
                ArmPostPickDoubleClickGuard(screenPt);
                ItemPicked?.Invoke(picked);
            }
        }

        /// <summary>
        /// #14: 공백 정규화(#4)와 일치하는 원본 문자열 내 매칭 구간(start, length)을 계산합니다.
        /// 보이는 항목(최대 4건)의 OnDrawItem에서만 호출되어 실시간 부하가 거의 없습니다.
        /// </summary>
        internal static bool FindNormalizedMatchSpan(string raw, string normalizedQuery, out int matchStart, out int matchLength)
        {
            matchStart = -1;
            matchLength = 0;
            if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(normalizedQuery)) return false;

            var normChars = new List<char>(raw.Length);
            var rawStartMap = new List<int>(raw.Length);
            var rawEndMap = new List<int>(raw.Length);

            int i = 0;
            while (i < raw.Length)
            {
                if (char.IsWhiteSpace(raw[i]))
                {
                    int wsStart = i;
                    while (i < raw.Length && char.IsWhiteSpace(raw[i])) i++;
                    if (normChars.Count > 0 && i < raw.Length)
                    {
                        normChars.Add(' ');
                        rawStartMap.Add(wsStart);
                        rawEndMap.Add(i);
                    }
                }
                else
                {
                    normChars.Add(char.ToLowerInvariant(raw[i]));
                    rawStartMap.Add(i);
                    rawEndMap.Add(i + 1);
                    i++;
                }
            }

            if (normChars.Count < normalizedQuery.Length) return false;
            string normStr = new string(normChars.ToArray());
            int idx = normStr.IndexOf(normalizedQuery, StringComparison.Ordinal);
            if (idx < 0) return false;

            int endNormIdx = idx + normalizedQuery.Length - 1;
            matchStart = rawStartMap[idx];
            matchLength = rawEndMap[endNormIdx] - matchStart;
            return matchLength > 0;
        }

        private static void DrawHighlightedLeftText(
            Graphics g,
            string text,
            string normalizedQuery,
            Font regFont,
            Font boldFont,
            Rectangle rect,
            Color color)
        {
            if (string.IsNullOrEmpty(text) || rect.Width <= 0) return;

            const TextFormatFlags baseFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            if (!FindNormalizedMatchSpan(text, normalizedQuery, out int start, out int len))
            {
                TextRenderer.DrawText(g, text, regFont, rect, color,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }

            string prefix = start > 0 ? text.Substring(0, start) : string.Empty;
            string match = text.Substring(start, len);
            string suffix = (start + len < text.Length) ? text.Substring(start + len) : string.Empty;

            int curX = rect.X;
            int remW = rect.Width;

            if (prefix.Length > 0 && remW > 0)
            {
                int w = TextRenderer.MeasureText(g, prefix, regFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
                if (w >= remW)
                {
                    TextRenderer.DrawText(g, prefix, regFont, new Rectangle(curX, rect.Y, remW, rect.Height), color,
                        baseFlags | TextFormatFlags.EndEllipsis);
                    return;
                }
                TextRenderer.DrawText(g, prefix, regFont, new Rectangle(curX, rect.Y, w, rect.Height), color, baseFlags);
                curX += w;
                remW -= w;
            }

            if (match.Length > 0 && remW > 0)
            {
                int w = TextRenderer.MeasureText(g, match, boldFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
                if (w >= remW || suffix.Length == 0)
                {
                    TextRenderer.DrawText(g, match, boldFont, new Rectangle(curX, rect.Y, remW, rect.Height), color,
                        baseFlags | TextFormatFlags.EndEllipsis);
                    return;
                }
                TextRenderer.DrawText(g, match, boldFont, new Rectangle(curX, rect.Y, w, rect.Height), color, baseFlags);
                curX += w;
                remW -= w;
            }

            if (suffix.Length > 0 && remW > 0)
            {
                TextRenderer.DrawText(g, suffix, regFont, new Rectangle(curX, rect.Y, remW, rect.Height), color,
                    baseFlags | TextFormatFlags.EndEllipsis);
            }
        }

        private static void DrawHighlightedRightServerText(
            Graphics g,
            string serverName,
            string normalizedQuery,
            Font regFont,
            Font boldFont,
            Rectangle rect,
            Color color)
        {
            string arrow = "➔ ";
            string srv = serverName ?? string.Empty;
            string full = arrow + srv;
            if (rect.Width <= 0) return;

            const TextFormatFlags baseFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            if (!FindNormalizedMatchSpan(srv, normalizedQuery, out int start, out int len))
            {
                TextRenderer.DrawText(g, full, regFont, rect, color,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }

            string prefix = arrow + (start > 0 ? srv.Substring(0, start) : string.Empty);
            string match = srv.Substring(start, len);
            string suffix = (start + len < srv.Length) ? srv.Substring(start + len) : string.Empty;

            int wPre = TextRenderer.MeasureText(g, prefix, regFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
            int wMatch = TextRenderer.MeasureText(g, match, boldFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
            int wSuf = suffix.Length > 0
                ? TextRenderer.MeasureText(g, suffix, regFont, new Size(int.MaxValue, rect.Height), baseFlags).Width
                : 0;
            int totalW = wPre + wMatch + wSuf;

            if (totalW <= rect.Width)
            {
                int curX = rect.Right - totalW;
                TextRenderer.DrawText(g, prefix, regFont, new Rectangle(curX, rect.Y, wPre, rect.Height), color, baseFlags);
                curX += wPre;
                TextRenderer.DrawText(g, match, boldFont, new Rectangle(curX, rect.Y, wMatch, rect.Height), color, baseFlags);
                curX += wMatch;
                if (suffix.Length > 0)
                {
                    TextRenderer.DrawText(g, suffix, regFont, new Rectangle(curX, rect.Y, wSuf, rect.Height), color, baseFlags);
                }
            }
            else
            {
                // 폭이 부족하면 좌측 기준 말줄임으로 깨짐 방지
                DrawHighlightedLeftText(g, full, normalizedQuery, regFont, boldFont, rect, color);
            }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= this.Items.Count) return;

            var item = (Util.ServerMappingCandidate)this.Items[e.Index];
            if (item == null) return;

            if (item.IsEmptyNotice)
            {
                e.Graphics.FillRectangle(_bgBrush, e.Bounds);
                const int pad = 10;
                int topH = Math.Max(18, (e.Bounds.Height - 6) / 2);
                var titleRect = new Rectangle(e.Bounds.X + pad, e.Bounds.Y + 3, Math.Max(40, e.Bounds.Width - pad * 2), topH);
                var subRect = new Rectangle(e.Bounds.X + pad, e.Bounds.Y + 3 + topH, Math.Max(40, e.Bounds.Width - pad * 2), Math.Max(14, e.Bounds.Height - topH - 5));
                TextRenderer.DrawText(e.Graphics, item.ProcessName ?? "검색 결과 없음", _kwBoldFont, titleRect, _noticeTitleColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (!string.IsNullOrEmpty(item.DisplayKeyword))
                {
                    TextRenderer.DrawText(e.Graphics, item.DisplayKeyword, _subRegFont, subRect, _noticeSubColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                return;
            }

            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            e.Graphics.FillRectangle(isSelected ? _selBgBrush : _bgBrush, e.Bounds);

            int padX = 8;
            int kwW = Math.Min(_kwColumnWidth, Math.Max(48, e.Bounds.Width - padX * 2 - 44));
            int splitX = e.Bounds.X + padX + kwW;

            if (!string.IsNullOrEmpty(item.ProcessName))
            {
                int topH = Math.Max(18, (e.Bounds.Height - 6) / 2);
                var topRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y + 3, kwW, topH);
                var botRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y + 3 + topH, kwW, Math.Max(14, e.Bounds.Height - topH - 5));

                DrawHighlightedLeftText(e.Graphics, item.ProcessName, _currentNormalizedQuery, _kwRegFont, _kwBoldFont, topRect, _kwColor);

                if (!string.IsNullOrEmpty(item.DisplayKeyword))
                {
                    DrawHighlightedLeftText(e.Graphics, item.DisplayKeyword, _currentNormalizedQuery, _subRegFont, _subBoldFont, botRect, _subColor);
                }
            }
            else
            {
                var kwRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y, kwW, e.Bounds.Height);
                DrawHighlightedLeftText(e.Graphics, item.DisplayKeyword ?? string.Empty, _currentNormalizedQuery, _kwRegFont, _kwBoldFont, kwRect, _kwColor);
            }

            var srvRect = new Rectangle(splitX + 4, e.Bounds.Y, Math.Max(40, e.Bounds.Right - (splitX + 4) - padX), e.Bounds.Height);
            DrawHighlightedRightServerText(e.Graphics, item.TargetServer, _currentNormalizedQuery, _srvRegFont, _srvBoldFont, srvRect, _srvColor);

            if (e.Index < this.Items.Count - 1 && _rowDividerPen != null)
            {
                e.Graphics.DrawLine(_rowDividerPen, e.Bounds.Left + 6, e.Bounds.Bottom - 1, e.Bounds.Right - 6, e.Bounds.Bottom - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DetachOutsideFilter();
                _postPickGuard?.Detach();
                _postPickGuard = null;
                UnhookOwnerForm();
                var host = _popupHost;
                _popupHost = null;
                if (host != null && !host.IsDisposed)
                {
                    try
                    {
                        host.Controls.Remove(this);
                        host.Dispose();
                    }
                    catch { }
                }
                _kwRegFont?.Dispose();
                _kwRegFont = null;
                _kwBoldFont?.Dispose();
                _kwBoldFont = null;
                _subRegFont?.Dispose();
                _subRegFont = null;
                _subBoldFont?.Dispose();
                _subBoldFont = null;
                _srvRegFont?.Dispose();
                _srvRegFont = null;
                _srvBoldFont?.Dispose();
                _srvBoldFont = null;
                _bgBrush?.Dispose();
                _bgBrush = null;
                _selBgBrush?.Dispose();
                _selBgBrush = null;
                _rowDividerPen?.Dispose();
                _rowDividerPen = null;
                _itemToolTip?.Dispose();
                _itemToolTip = null;
            }
            base.Dispose(disposing);
        }
    }
}
