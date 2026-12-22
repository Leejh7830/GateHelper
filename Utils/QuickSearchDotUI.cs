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
            Color primary = scheme.PrimaryColor;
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
            Color primary = scheme.PrimaryColor;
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
        private Font _kwFont = new Font("맑은 고딕", 9f, FontStyle.Bold);
        private Font _subFont = new Font("맑은 고딕", 8f, FontStyle.Regular);
        private Font _srvFont = new Font("맑은 고딕", 8.5f, FontStyle.Regular);
        private SolidBrush _bgBrush = new SolidBrush(Color.FromArgb(38, 42, 50));
        private SolidBrush _selBgBrush = new SolidBrush(Color.FromArgb(56, 82, 112));
        private ToolTip _itemToolTip = new ToolTip { InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
        private int _hoverIndex = -1;
        private int _kwColumnWidth = 90;
        private QuickSearchPopupHost _popupHost;
        private Form _boundOwnerForm;
        private bool _isPopupOpen;

        private const int WM_MOUSEACTIVATE = 0x0021;
        private static readonly IntPtr MA_NOACTIVATE = new IntPtr(3);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int SW_HIDE = 0;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public new bool Visible => _isPopupOpen;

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

        public event Action<Util.ServerMappingCandidate> ItemPicked;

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

        public void ShowMatches(Control anchorLeft, Control anchorRight, List<Util.ServerMappingCandidate> matches)
        {
            if (matches == null || matches.Count == 0 || anchorLeft == null || anchorLeft.Parent == null)
            {
                HideDropdown();
                return;
            }

            ApplyThemePalette();

            // DPI 배율(100%/125%/150%)에서도 2줄 텍스트가 세로로 잘리지 않도록 실제 폰트 높이 기준으로 ItemHeight 보정
            int line1H = TextRenderer.MeasureText("Ag한", _kwFont, Size.Empty, TextFormatFlags.NoPrefix).Height;
            int line2H = TextRenderer.MeasureText("Ag한", _subFont, Size.Empty, TextFormatFlags.NoPrefix).Height;
            int computedItemH = Math.Max(42, line1H + line2H + 8);
            if (this.ItemHeight != computedItemH)
            {
                this.ItemHeight = computedItemH;
            }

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

            // 왼쪽(공정명·호기명 중 긴 쪽) 및 오른쪽(서버명) 길이를 측정하여 드롭다운 폭을 자동 확장
            int maxKwW = 56;
            int maxSrvW = 80;
            for (int i = 0; i < matches.Count; i++)
            {
                var m = matches[i];
                int leftW;
                if (!string.IsNullOrEmpty(m.ProcessName))
                {
                    int pW = TextRenderer.MeasureText(m.ProcessName, _kwFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    int kW = string.IsNullOrEmpty(m.DisplayKeyword)
                        ? 0
                        : TextRenderer.MeasureText(m.DisplayKeyword, _subFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    leftW = Math.Max(pW, kW);
                }
                else
                {
                    leftW = TextRenderer.MeasureText(m.DisplayKeyword ?? string.Empty, _kwFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                }
                int srvW = TextRenderer.MeasureText("➔ " + (m.TargetServer ?? string.Empty), _srvFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                if (leftW > maxKwW) maxKwW = leftW;
                if (srvW > maxSrvW) maxSrvW = srvW;
            }

            const int padX = 8;
            const int gap = 10;
            int scrollW = hasScrollBar ? SystemInformation.VerticalScrollBarWidth : 0;
            int maxAllowedWidth = Math.Max(baseWidth, Math.Min(parent.ClientSize.Width - 16, workArea.Width - 16));
            int neededWidth = padX * 2 + maxKwW + gap + maxSrvW + scrollW + 6;
            int width = Math.Min(maxAllowedWidth, Math.Max(baseWidth, neededWidth));

            int usableW = Math.Max(80, width - padX * 2 - scrollW);
            // 오른쪽 서버 열에 필요한 폭을 먼저 확보하고, 남는 여유 폭을 왼쪽 공정명/호기명 열에 우선 배분 (#1/#2 잘림 방지)
            int reservedSrvW = Math.Min(maxSrvW + 8, Math.Max(88, (int)(usableW * 0.45)));
            int maxLeftW = Math.Max(64, usableW - reservedSrvW - gap);
            _kwColumnWidth = Math.Min(maxKwW + 6, maxLeftW);

            // 우측 끝을 버튼 우측에 맞추고 왼쪽으로 자연스럽게 확장 (모니터 작업영역 좌우 경계 보호)
            int screenX = Math.Min(anchorBottomLeftScreen.X, anchorRightEdgeScreen.X - width);
            if (screenX < workArea.Left + 4) screenX = workArea.Left + 4;
            if (screenX + width > workArea.Right - 4) screenX = Math.Max(workArea.Left + 4, workArea.Right - 4 - width);

            this._hoverIndex = -1;
            if (_popupHost != null && !_popupHost.IsDisposed)
            {
                if (!_popupHost.IsHandleCreated)
                {
                    var _ = _popupHost.Handle;
                }
                bool shown = SetWindowPos(_popupHost.Handle, HWND_TOPMOST, screenX, screenY, width, desiredHeight, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                _isPopupOpen = shown;
            }
        }

        public void HideDropdown()
        {
            _isPopupOpen = false;
            if (_popupHost != null && !_popupHost.IsDisposed && _popupHost.IsHandleCreated)
            {
                ShowWindow(_popupHost.Handle, SW_HIDE);
            }
            _hoverIndex = -1;
        }

        public bool TryGetSelected(out Util.ServerMappingCandidate item)
        {
            if (_isPopupOpen && this.SelectedIndex >= 0 && this.SelectedIndex < this.Items.Count)
            {
                item = (Util.ServerMappingCandidate)this.Items[this.SelectedIndex];
                return true;
            }
            item = null;
            return false;
        }

        public void MoveSelection(int delta)
        {
            if (!_isPopupOpen || this.Items.Count == 0) return;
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
                case AppThemeMode.Cyan:
                    this.BackColor = Color.FromArgb(14, 24, 38);
                    _bgBrush.Color = Color.FromArgb(14, 24, 38);
                    _selBgBrush.Color = Color.FromArgb(24, 52, 78);
                    break;
                case AppThemeMode.Violet:
                    this.BackColor = Color.FromArgb(22, 18, 42);
                    _bgBrush.Color = Color.FromArgb(22, 18, 42);
                    _selBgBrush.Color = Color.FromArgb(44, 34, 82);
                    break;
                case AppThemeMode.Emerald:
                    this.BackColor = Color.FromArgb(12, 30, 27);
                    _bgBrush.Color = Color.FromArgb(12, 30, 27);
                    _selBgBrush.Color = Color.FromArgb(20, 62, 54);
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
                    var item = (Util.ServerMappingCandidate)this.Items[idx];
                    string leftTip = !string.IsNullOrEmpty(item.ProcessName)
                        ? (string.IsNullOrEmpty(item.DisplayKeyword) ? item.ProcessName : $"{item.ProcessName} ({item.DisplayKeyword})")
                        : item.DisplayKeyword;
                    _itemToolTip?.SetToolTip(this, $"{leftTip} ➔ {item.TargetServer}");
                }
                else
                {
                    _itemToolTip?.SetToolTip(this, string.Empty);
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int idx = this.IndexFromPoint(e.Location);
            if (idx >= 0 && idx < this.Items.Count)
            {
                var picked = (Util.ServerMappingCandidate)this.Items[idx];
                HideDropdown();
                ItemPicked?.Invoke(picked);
            }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= this.Items.Count) return;

            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            e.Graphics.FillRectangle(isSelected ? _selBgBrush : _bgBrush, e.Bounds);

            var item = (Util.ServerMappingCandidate)this.Items[e.Index];

            bool isLight = ThemeManager.ActiveMode == AppThemeMode.Light ||
                           ThemeManager.ActiveMode == AppThemeMode.RetroPaper ||
                           ThemeManager.ActiveMode == AppThemeMode.Sage;

            Color kwColor = isLight ? Color.FromArgb(2, 132, 199) : Color.FromArgb(56, 189, 248);
            Color subColor = isLight ? Color.FromArgb(100, 116, 139) : Color.FromArgb(156, 163, 175);
            Color srvColor = isLight ? Color.FromArgb(51, 65, 85) : Color.FromArgb(226, 232, 240);

            int padX = 8;
            int kwW = Math.Min(_kwColumnWidth, Math.Max(48, e.Bounds.Width - padX * 2 - 44));
            int splitX = e.Bounds.X + padX + kwW;

            if (!string.IsNullOrEmpty(item.ProcessName))
            {
                int topH = Math.Max(18, (e.Bounds.Height - 6) / 2);
                var topRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y + 3, kwW, topH);
                var botRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y + 3 + topH, kwW, Math.Max(14, e.Bounds.Height - topH - 5));

                TextRenderer.DrawText(e.Graphics, item.ProcessName, _kwFont, topRect, kwColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                if (!string.IsNullOrEmpty(item.DisplayKeyword))
                {
                    TextRenderer.DrawText(e.Graphics, item.DisplayKeyword, _subFont, botRect, subColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
            else
            {
                var kwRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y, kwW, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, item.DisplayKeyword ?? string.Empty, _kwFont, kwRect, kwColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            var srvRect = new Rectangle(splitX + 4, e.Bounds.Y, Math.Max(40, e.Bounds.Right - (splitX + 4) - padX), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, "➔ " + (item.TargetServer ?? string.Empty), _srvFont, srvRect, srvColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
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
                _kwFont?.Dispose();
                _kwFont = null;
                _subFont?.Dispose();
                _subFont = null;
                _srvFont?.Dispose();
                _srvFont = null;
                _bgBrush?.Dispose();
                _bgBrush = null;
                _selBgBrush?.Dispose();
                _selBgBrush = null;
                _itemToolTip?.Dispose();
                _itemToolTip = null;
            }
            base.Dispose(disposing);
        }
    }
}
