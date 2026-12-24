using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GateHelper
{
    public sealed class RdpWindowEntry
    {
        public IntPtr Hwnd { get; }
        public string Label { get; }
        public bool IsActive { get; }

        public RdpWindowEntry(IntPtr hwnd, string label, bool isActive)
        {
            Hwnd = hwnd;
            Label = label;
            IsActive = isActive;
        }
    }
    /// <summary>
    /// 활성 창이 Windows RDP(mstsc.exe / TscShellContainerClass)일 때만
    /// 해당 RDP 창 상단 중앙에 반투명 클릭 통과(Click-Through) 서버명 배너를 표시하는 초경량 오버레이 관리자.
    /// - 옵션 OFF 시 타이머 완전 정지 (CPU 0.0%, 메모리/GDI 0)
    /// - GateHelper를 통해 접속한 서버는 새 RDP 창 HWND와 자동 매핑해 정확한 서버명 표시
    /// - 외부에서 연 RDP 창은 창 제목에서 호스트명을 추출해 폴백 표시
    /// </summary>
    public static class RdpBannerOverlayManager
    {
        private static readonly object _sync = new object();
        private static readonly Dictionary<IntPtr, string> _hwndToServer = new Dictionary<IntPtr, string>();
        private static readonly HashSet<IntPtr> _knownBeforeConnect = new HashSet<IntPtr>();
        private static readonly List<IntPtr> _observedRdpOrder = new List<IntPtr>();

        private static string _pendingServerName;
        private static DateTime _pendingExpiresUtc = DateTime.MinValue;

        private static volatile bool _enabled = false;
        private static bool _isPolling = false;
        private static Timer _pollTimer;
        private static RdpBannerForm _bannerForm;
        private static bool _hookFailLogged = false;
        private static IntPtr _fgHook = IntPtr.Zero;
        private static WinEventDelegate _fgHookProc; // GC 수집 방지용 정적 참조 유지
        private static IntPtr _lastShownHwnd = IntPtr.Zero;
        private static string _lastShownText = string.Empty;
        private static Rectangle _lastShownBounds = Rectangle.Empty;

        private const int ActivePollMs = 100;
        private const int IdlePollMs = 350;
        private const string RdpClassName = "TscShellContainerClass";

        private static string _styleColorKey = "Cyan";
        private static string _styleSizeKey = "Medium";
        private static int _styleOpacityPercent = 80;

        public static bool Enabled => _enabled;

        /// <summary>
        /// 현재 실행 중인 모든 mstsc.exe(RDP) 창 목록과 매핑된 서버명을
        /// 최초 관측(열린) 순서대로 고정하여 반환합니다. (포커스/Z-order 변경에 영향 없음)
        /// </summary>
        public static List<RdpWindowEntry> GetOpenRdpWindows()
        {
            TryBindPendingRdpWindow();
            IntPtr fg = GetForegroundWindow();
            IntPtr activeRdp = fg != IntPtr.Zero ? ResolveRdpRootWindow(fg) : IntPtr.Zero;

            var openMap = new Dictionary<IntPtr, RdpWindowEntry>();
            var openEnumOrder = new List<IntPtr>();
            EnumWindows((hWnd, lParam) =>
            {
                if (IsWindow(hWnd) && IsWindowVisible(hWnd) &&
                    string.Equals(GetWindowClassName(hWnd), RdpClassName, StringComparison.OrdinalIgnoreCase))
                {
                    if (!openMap.ContainsKey(hWnd))
                    {
                        string label = ResolveServerLabel(hWnd);
                        if (string.IsNullOrWhiteSpace(label)) label = "Remote Desktop";
                        openMap[hWnd] = new RdpWindowEntry(hWnd, label, hWnd == activeRdp);
                        openEnumOrder.Add(hWnd);
                    }
                }
                return true;
            }, IntPtr.Zero);

            var result = new List<RdpWindowEntry>(openMap.Count);
            lock (_sync)
            {
                // 닫힌 창은 순서 기록에서 즉시 제거 (오래된 HWND 잔류·재활용 충돌 방지)
                _observedRdpOrder.RemoveAll(h => !openMap.ContainsKey(h));

                // 새로 관측된 창은 맨 뒤에 추가 (다시 열린 창도 맨 뒤에 배치)
                for (int i = 0; i < openEnumOrder.Count; i++)
                {
                    IntPtr h = openEnumOrder[i];
                    if (!_observedRdpOrder.Contains(h))
                    {
                        _observedRdpOrder.Add(h);
                    }
                }

                for (int i = 0; i < _observedRdpOrder.Count; i++)
                {
                    result.Add(openMap[_observedRdpOrder[i]]);
                }
            }

            return result;
        }

        /// <summary>
        /// 지정한 RDP 창이 최소화되어 있으면 복원하고 즉시 맨 앞으로 활성화합니다.
        /// </summary>
        public static bool ActivateRdpWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
            GlobalHotkeyManager.ForceBringWindowToFront(hwnd, keepTopMost: false);
            return true;
        }

        /// <summary>
        /// UI 스레드에서 호출: 배너 색상·크기·투명도 스타일을 반영합니다.
        /// </summary>
        public static void ApplyStyle(string colorKey, string sizeKey, int opacityPercent)
        {
            _styleColorKey = string.IsNullOrWhiteSpace(colorKey) ? "Cyan" : colorKey;
            _styleSizeKey = string.IsNullOrWhiteSpace(sizeKey) ? "Medium" : sizeKey;
            _styleOpacityPercent = Math.Max(40, Math.Min(100, opacityPercent <= 0 ? 80 : opacityPercent));

            if (_bannerForm != null && !_bannerForm.IsDisposed)
            {
                _bannerForm.ApplyStyle(_styleColorKey, _styleSizeKey, _styleOpacityPercent);
                _lastShownBounds = Rectangle.Empty; // 다음 틱에 크기/위치 즉시 재계산
                if (_enabled) PollOnce();
            }
        }

        public static Color ResolveAccentColor(string colorKey)
        {
            switch (colorKey)
            {
                case "Emerald": return Color.FromArgb(52, 211, 153);
                case "Amber": return Color.FromArgb(251, 191, 36);
                case "Rose": return Color.FromArgb(248, 113, 113);
                case "Violet": return Color.FromArgb(167, 139, 250);
                default: return Color.FromArgb(56, 189, 248); // Cyan
            }
        }

        public static void ResolveSizeSpec(string sizeKey, out float fontSizePt, out int heightPx, out int dotSizePx)
        {
            switch (sizeKey)
            {
                case "Small":
                    fontSizePt = 8.5f;
                    heightPx = 26;
                    dotSizePx = 5;
                    break;
                case "Large":
                    fontSizePt = 11.5f;
                    heightPx = 38;
                    dotSizePx = 8;
                    break;
                default: // Medium
                    fontSizePt = 9.5f;
                    heightPx = 30;
                    dotSizePx = 6;
                    break;
            }
        }

        /// <summary>
        /// UI 스레드에서 호출: 옵션 ON/OFF 상태를 반영합니다.
        /// </summary>
        public static void SetEnabled(bool enabled)
        {
            _enabled = enabled;

            if (!enabled)
            {
                UninstallForegroundHook();
                if (_pollTimer != null)
                {
                    _pollTimer.Stop();
                }
                HideBanner();
                return;
            }

            EnsureInitializedOnUiThread();
            InstallForegroundHook();
            if (!_pollTimer.Enabled)
            {
                _pollTimer.Interval = IdlePollMs;
                _pollTimer.Start();
            }
            PollOnce();
        }

        /// <summary>
        /// GateHelper가 특정 서버에 RDP 접속을 완료했을 때 호출 (스레드 안전).
        /// 직후 새로 열리는 mstsc.exe(TscShellContainerClass) 창과 서버명을 자동 바인딩합니다.
        /// </summary>
        public static void NotifyServerConnected(string serverName)
        {
            if (string.IsNullOrWhiteSpace(serverName)) return;

            var existing = SnapshotCurrentRdpWindows();
            lock (_sync)
            {
                _knownBeforeConnect.Clear();
                foreach (var h in existing) _knownBeforeConnect.Add(h);
                _observedRdpOrder.RemoveAll(h => !_knownBeforeConnect.Contains(h));
                foreach (var h in existing) RecordObservedRdpWindowLocked(h);
                _pendingServerName = serverName.Trim();
                _pendingExpiresUtc = DateTime.UtcNow.AddSeconds(25);
            }
        }

        public static void Shutdown()
        {
            _enabled = false;
            try
            {
                UninstallForegroundHook();
                if (_pollTimer != null)
                {
                    _pollTimer.Stop();
                    _pollTimer.Tick -= PollTimer_Tick;
                    _pollTimer.Dispose();
                    _pollTimer = null;
                }
                if (_bannerForm != null)
                {
                    if (!_bannerForm.IsDisposed) _bannerForm.Dispose();
                    _bannerForm = null;
                }
            }
            catch { }

            lock (_sync)
            {
                _hwndToServer.Clear();
                _knownBeforeConnect.Clear();
                _observedRdpOrder.Clear();
                _pendingServerName = null;
            }
            _lastShownHwnd = IntPtr.Zero;
            _lastShownText = string.Empty;
            _lastShownBounds = Rectangle.Empty;
        }

        private static void EnsureInitializedOnUiThread()
        {
            if (_bannerForm == null || _bannerForm.IsDisposed)
            {
                _bannerForm = new RdpBannerForm();
                _bannerForm.ApplyStyle(_styleColorKey, _styleSizeKey, _styleOpacityPercent);
            }

            if (_pollTimer == null)
            {
                _pollTimer = new Timer { Interval = IdlePollMs };
                _pollTimer.Tick += PollTimer_Tick;
            }
        }

        private static void InstallForegroundHook()
        {
            if (_fgHook != IntPtr.Zero) return;
            try
            {
                if (_fgHookProc == null)
                {
                    _fgHookProc = OnWinEventForegroundChanged;
                }
                _fgHook = SetWinEventHook(
                    EVENT_SYSTEM_FOREGROUND,
                    EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero,
                    _fgHookProc,
                    0,
                    0,
                    WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

                if (_fgHook == IntPtr.Zero && !_hookFailLogged)
                {
                    _hookFailLogged = true;
                    LogManager.LogMessage("[RDP 배너] SetWinEventHook 등록 실패 - 폴링 모드로 동작합니다.", LogManager.Level.Warning);
                }
            }
            catch (Exception ex)
            {
                _fgHook = IntPtr.Zero;
                if (!_hookFailLogged)
                {
                    _hookFailLogged = true;
                    LogManager.LogMessage($"[RDP 배너] SetWinEventHook 예외({ex.Message}) - 폴링 모드로 동작합니다.", LogManager.Level.Warning);
                }
            }
        }

        private static void UninstallForegroundHook()
        {
            if (_fgHook != IntPtr.Zero)
            {
                try { UnhookWinEvent(_fgHook); } catch { }
                _fgHook = IntPtr.Zero;
            }
        }

        private static void OnWinEventForegroundChanged(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (!_enabled) return;
            PollOnce();
        }

        private static void SetPollInterval(int intervalMs)
        {
            if (_pollTimer != null && _pollTimer.Interval != intervalMs)
            {
                _pollTimer.Interval = intervalMs;
            }
        }

        private static void PollTimer_Tick(object sender, EventArgs e)
        {
            if (!_enabled)
            {
                _pollTimer?.Stop();
                HideBanner();
                return;
            }
            PollOnce();
        }

        private static void PollOnce()
        {
            if (_isPolling || !_enabled || _bannerForm == null || _bannerForm.IsDisposed) return;
            _isPolling = true;

            try
            {
                TryBindPendingRdpWindow();

                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == _bannerForm.Handle || !IsWindowVisible(fg) || IsIconic(fg))
                {
                    SetPollInterval(IdlePollMs);
                    HideBanner();
                    return;
                }

                // 활성 창 또는 그 루트 소유자 창이 mstsc.exe(TscShellContainerClass)인지 확인
                IntPtr rdpHwnd = ResolveRdpRootWindow(fg);
                if (rdpHwnd == IntPtr.Zero || !IsWindowVisible(rdpHwnd) || IsIconic(rdpHwnd))
                {
                    SetPollInterval(IdlePollMs);
                    HideBanner();
                    return;
                }

                SetPollInterval(ActivePollMs);
                lock (_sync)
                {
                    RecordObservedRdpWindowLocked(rdpHwnd);
                }

                if (!GetWindowRect(rdpHwnd, out RECT rect))
                {
                    HideBanner();
                    return;
                }

                int winW = rect.Right - rect.Left;
                int winH = rect.Bottom - rect.Top;
                if (winW < 200 || winH < 120)
                {
                    HideBanner();
                    return;
                }

                string label = ResolveServerLabel(rdpHwnd);
                if (string.IsNullOrWhiteSpace(label))
                {
                    HideBanner();
                    return;
                }

                Size pillSize = _bannerForm.MeasurePillSize(label);
                int x = rect.Left + (winW - pillSize.Width) / 2;
                // 전체화면/창모드 모두 상단 RDP 연결 바·타이틀 바 바로 아래에 깔끔하게 배치
                int y = rect.Top + 34;

                Rectangle targetBounds = new Rectangle(x, y, pillSize.Width, pillSize.Height);

                // [호버 자동 숨김] 마우스가 배너 영역(+여유 패딩) 위로 올라오면 시야를 가리지 않도록 즉시 숨김, 벗어나면 자동 복귀
                Rectangle hoverZone = Rectangle.Inflate(targetBounds, 8, 6);
                if (hoverZone.Contains(Cursor.Position))
                {
                    HideBanner();
                    return;
                }

                if (_bannerForm.Visible &&
                    _lastShownHwnd == rdpHwnd &&
                    string.Equals(_lastShownText, label, StringComparison.Ordinal) &&
                    _lastShownBounds == targetBounds)
                {
                    // 전체화면 RDP가 자체 TopMost Z-order를 갱신해 배너를 뒤로 깔아버리는 현상 방어
                    _bannerForm.EnsureTopMostZOrder();
                    return;
                }

                _lastShownHwnd = rdpHwnd;
                _lastShownText = label;
                _lastShownBounds = targetBounds;

                _bannerForm.ShowBanner(label, targetBounds);
            }
            catch
            {
                // 일시적 Win32 조회 오류는 무시
            }
            finally
            {
                _isPolling = false;
            }
        }

        private static void RecordObservedRdpWindowLocked(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            if (_observedRdpOrder.Count > 24)
            {
                _observedRdpOrder.RemoveAll(h => !IsWindow(h));
            }
            if (!_observedRdpOrder.Contains(hwnd))
            {
                _observedRdpOrder.Add(hwnd);
            }
        }

        private static void TryBindPendingRdpWindow()
        {
            string pending;
            DateTime expires;
            lock (_sync)
            {
                pending = _pendingServerName;
                expires = _pendingExpiresUtc;
            }

            if (string.IsNullOrEmpty(pending)) return;

            if (DateTime.UtcNow > expires)
            {
                lock (_sync)
                {
                    _pendingServerName = null;
                    _knownBeforeConnect.Clear();
                }
                return;
            }

            var current = SnapshotCurrentRdpWindows();
            lock (_sync)
            {
                if (string.IsNullOrEmpty(_pendingServerName)) return;

                foreach (var h in current)
                {
                    if (!_knownBeforeConnect.Contains(h))
                    {
                        _hwndToServer[h] = _pendingServerName;
                        RecordObservedRdpWindowLocked(h);
                        _pendingServerName = null;
                        _knownBeforeConnect.Clear();
                        break;
                    }
                }
            }
        }

        private static string ResolveServerLabel(IntPtr rdpHwnd)
        {
            lock (_sync)
            {
                if (_hwndToServer.Count > 24)
                {
                    var dead = new List<IntPtr>();
                    foreach (var key in _hwndToServer.Keys)
                    {
                        if (!IsWindow(key)) dead.Add(key);
                    }
                    foreach (var d in dead) _hwndToServer.Remove(d);
                }

                if (_hwndToServer.TryGetValue(rdpHwnd, out string mapped) && !string.IsNullOrWhiteSpace(mapped))
                {
                    return mapped;
                }
            }

            string title = GetWindowTitle(rdpHwnd);
            if (string.IsNullOrWhiteSpace(title)) return string.Empty;

            // "10.x.x.x - 원격 데스크톱 연결" 또는 "ServerName - Remote Desktop Connection"에서 앞부분 추출
            int sep = title.LastIndexOf(" - ", StringComparison.Ordinal);
            if (sep > 0)
            {
                title = title.Substring(0, sep).Trim();
            }
            return title;
        }

        private static IntPtr ResolveRdpRootWindow(IntPtr hwnd)
        {
            if (string.Equals(GetWindowClassName(hwnd), RdpClassName, StringComparison.OrdinalIgnoreCase))
            {
                return hwnd;
            }

            IntPtr root = GetAncestor(hwnd, GA_ROOT);
            if (root != IntPtr.Zero && root != hwnd &&
                string.Equals(GetWindowClassName(root), RdpClassName, StringComparison.OrdinalIgnoreCase))
            {
                return root;
            }

            // RDP 상단 연결 바(BBarWindowClass) 등 소유 팝업이 포커스를 잡은 경우에도 부모 RDP 창 인식
            IntPtr rootOwner = GetAncestor(hwnd, GA_ROOTOWNER);
            if (rootOwner != IntPtr.Zero && rootOwner != hwnd && rootOwner != root &&
                string.Equals(GetWindowClassName(rootOwner), RdpClassName, StringComparison.OrdinalIgnoreCase))
            {
                return rootOwner;
            }

            return IntPtr.Zero;
        }

        private static List<IntPtr> SnapshotCurrentRdpWindows()
        {
            var result = new List<IntPtr>();
            EnumWindows((hWnd, lParam) =>
            {
                if (IsWindowVisible(hWnd) &&
                    string.Equals(GetWindowClassName(hWnd), RdpClassName, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(hWnd);
                }
                return true;
            }, IntPtr.Zero);
            return result;
        }

        private static void HideBanner()
        {
            if (_bannerForm != null && !_bannerForm.IsDisposed && _bannerForm.Visible)
            {
                _bannerForm.Hide();
            }
            _lastShownHwnd = IntPtr.Zero;
            _lastShownText = string.Empty;
            _lastShownBounds = Rectangle.Empty;
        }

        #region Win32 Interop

        private const uint GA_ROOT = 2;
        private const uint GA_ROOTOWNER = 3;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOPMOST = 0x00000008;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        private delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        private const uint GW_HWNDPREV = 3;

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        private static string GetWindowClassName(IntPtr hWnd)
        {
            var sb = new StringBuilder(128);
            int len = GetClassName(hWnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString(0, len) : string.Empty;
        }

        private static string GetWindowTitle(IntPtr hWnd)
        {
            var sb = new StringBuilder(256);
            int len = GetWindowText(hWnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString(0, len) : string.Empty;
        }

        #endregion

        /// <summary>
        /// 클릭 통과 + 비활성화 반투명 사각 네온 배너 폼 (Zero-GC 리소스 캐시).
        /// Form.Opacity가 배경·네온 테두리·폰트 전체에 균일하게 투명도를 적용합니다.
        /// </summary>
        private sealed class RdpBannerForm : Form
        {
            private static readonly SolidBrush BgBrush = new SolidBrush(Color.FromArgb(14, 18, 26));

            private Font _bannerFont = new Font("맑은 고딕", 9.5f, FontStyle.Bold);
            private Pen _outerGlowPen = new Pen(Color.FromArgb(90, 56, 189, 248), 3f);
            private Pen _innerNeonPen = new Pen(Color.FromArgb(255, 56, 189, 248), 1.5f);
            private SolidBrush _accentBrush = new SolidBrush(Color.FromArgb(56, 189, 248));
            private Color _accentColor = Color.FromArgb(56, 189, 248);
            private int _pillHeight = 30;
            private int _dotSize = 6;

            private string _serverText = string.Empty;
            private string _measuredText = null;
            private Size _measuredSize = Size.Empty;

            public RdpBannerForm()
            {
                this.FormBorderStyle = FormBorderStyle.None;
                this.StartPosition = FormStartPosition.Manual;
                this.ShowInTaskbar = false;
                this.TopMost = true;
                this.BackColor = Color.FromArgb(14, 18, 26);
                this.Opacity = 0.80;
                this.DoubleBuffered = true;
                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint,
                    true);
            }

            public void ApplyStyle(string colorKey, string sizeKey, int opacityPercent)
            {
                Color accent = ResolveAccentColor(colorKey);
                ResolveSizeSpec(sizeKey, out float fontSizePt, out int heightPx, out int dotSizePx);

                _accentColor = accent;

                _outerGlowPen?.Dispose();
                _outerGlowPen = new Pen(Color.FromArgb(95, accent), 3f);

                _innerNeonPen?.Dispose();
                _innerNeonPen = new Pen(accent, 1.5f);

                _accentBrush?.Dispose();
                _accentBrush = new SolidBrush(accent);

                if (Math.Abs(_bannerFont.Size - fontSizePt) > 0.01f)
                {
                    _bannerFont?.Dispose();
                    _bannerFont = new Font("맑은 고딕", fontSizePt, FontStyle.Bold);
                }

                _pillHeight = heightPx;
                _dotSize = dotSizePx;
                _measuredText = null;
                this.Opacity = Math.Max(0.40, Math.Min(1.0, opacityPercent / 100.0));
                this.Invalidate();
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                    return cp;
                }
            }

            public Size MeasurePillSize(string text)
            {
                if (string.Equals(_measuredText, text, StringComparison.Ordinal) && !_measuredSize.IsEmpty)
                {
                    return _measuredSize;
                }
                Size sz = TextRenderer.MeasureText(text, _bannerFont, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                int w = Math.Max(140, Math.Min(640, sz.Width + 42 + _dotSize));
                _measuredText = text;
                _measuredSize = new Size(w, _pillHeight);
                return _measuredSize;
            }

            public void EnsureTopMostZOrder()
            {
                if (this.IsDisposed || !this.IsHandleCreated || !this.Visible) return;
                // 실제 다른 창이 배너 위(Z-order 앞)로 올라온 경우에만 SetWindowPos 호출 (불필요한 반복 호출 제거)
                IntPtr prev = GetWindow(this.Handle, GW_HWNDPREV);
                if (prev != IntPtr.Zero)
                {
                    SetWindowPos(this.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
            }

            public void ShowBanner(string text, Rectangle bounds)
            {
                bool textChanged = !string.Equals(_serverText, text, StringComparison.Ordinal);
                _serverText = text;

                if (!this.IsHandleCreated)
                {
                    this.CreateControl();
                }

                SetWindowPos(this.Handle, HWND_TOPMOST, bounds.X, bounds.Y, bounds.Width, bounds.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                if (!this.Visible)
                {
                    this.Visible = true;
                }
                if (textChanged)
                {
                    this.Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.None;

                // 1. 사각 다크 네온 베이스
                g.FillRectangle(BgBrush, 0, 0, this.Width, this.Height);

                // 2. 2중 네온 글로우 직사각 프레임 (바깥 글로우 + 안쪽 선명한 네온선)
                g.DrawRectangle(_outerGlowPen, 1, 1, this.Width - 3, this.Height - 3);
                g.DrawRectangle(_innerNeonPen, 0, 0, this.Width - 1, this.Height - 1);

                // 3. 좌측 네온 포인트 바 + 도트
                g.FillRectangle(_accentBrush, 0, 0, 4, this.Height);
                int dotY = (this.Height - _dotSize) / 2;
                g.FillRectangle(_accentBrush, 12, dotY, _dotSize, _dotSize);

                // 4. 선택 색상과 동일한 네온 폰트 렌더링 (Form.Opacity로 글씨까지 함께 투명도 적용)
                int leftPad = 18 + _dotSize;
                Rectangle textRect = new Rectangle(leftPad, 0, this.Width - leftPad - 10, this.Height);
                TextRenderer.DrawText(
                    g,
                    _serverText,
                    _bannerFont,
                    textRect,
                    _accentColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _bannerFont?.Dispose();
                    _bannerFont = null;
                    _outerGlowPen?.Dispose();
                    _outerGlowPen = null;
                    _innerNeonPen?.Dispose();
                    _innerNeonPen = null;
                    _accentBrush?.Dispose();
                    _accentBrush = null;
                }
                base.Dispose(disposing);
            }
        }
    }

    /// <summary>
    /// RDP 상단 배너의 색상·크기·투명도를 실시간 미리보기로 확인하며 설정하는 초경량 팝업.
    /// </summary>
    public sealed class RdpBannerSettingsForm : Form
    {
        public string SelectedColor { get; private set; }
        public string SelectedSize { get; private set; }
        public int SelectedOpacity { get; private set; }

        private readonly PreviewCanvas _preview;
        private readonly TrackBar _opacityTrack;
        private readonly Label _lblOpacityVal;
        private readonly Dictionary<string, Button> _colorButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _sizeButtons = new Dictionary<string, Button>();

        public RdpBannerSettingsForm(string colorKey, string sizeKey, int opacityPercent, bool isDarkMode)
        {
            SelectedColor = NormalizeColorKey(colorKey);
            SelectedSize = NormalizeSizeKey(sizeKey);
            SelectedOpacity = Math.Max(40, Math.Min(100, opacityPercent <= 0 ? 80 : opacityPercent));

            Color bg = isDarkMode ? Color.FromArgb(38, 42, 49) : Color.FromArgb(248, 250, 252);
            Color fg = isDarkMode ? Color.FromArgb(236, 240, 245) : Color.FromArgb(30, 41, 59);
            Color subFg = isDarkMode ? Color.FromArgb(165, 175, 190) : Color.FromArgb(100, 116, 139);

            this.Text = "RDP 배너 스타일 설정";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size(370, 330);
            this.BackColor = bg;
            this.ForeColor = fg;
            this.Font = new Font("맑은 고딕", 9f);

            var lblPreview = new Label { Text = "실시간 미리보기 (RDP 상단 화면 예시)", Location = new Point(16, 12), AutoSize = true, ForeColor = subFg };
            this.Controls.Add(lblPreview);

            _preview = new PreviewCanvas
            {
                Location = new Point(16, 34),
                Size = new Size(338, 76)
            };
            this.Controls.Add(_preview);

            // 색상 선택
            var lblColor = new Label { Text = "배너 강조 색상", Location = new Point(16, 124), AutoSize = true, ForeColor = fg };
            this.Controls.Add(lblColor);

            var colors = new[]
            {
                new { Key = "Cyan", Label = "Blue" },
                new { Key = "Emerald", Label = "Green" },
                new { Key = "Amber", Label = "Yellow" },
                new { Key = "Rose", Label = "Red" },
                new { Key = "Violet", Label = "Violet" }
            };

            int cx = 16;
            foreach (var c in colors)
            {
                string key = c.Key;
                Color accent = RdpBannerOverlayManager.ResolveAccentColor(key);
                var btn = new Button
                {
                    Text = c.Label,
                    Location = new Point(cx, 146),
                    Size = new Size(62, 28),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = accent,
                    ForeColor = Color.FromArgb(18, 22, 30),
                    Font = new Font("맑은 고딕", 8.5f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 2;
                btn.Click += (s, e) => { SelectedColor = key; RefreshSelectionVisuals(); };
                _colorButtons[key] = btn;
                this.Controls.Add(btn);
                cx += 69;
            }

            // 크기 선택
            var lblSize = new Label { Text = "배너 크기", Location = new Point(16, 186), AutoSize = true, ForeColor = fg };
            this.Controls.Add(lblSize);

            var sizes = new[]
            {
                new { Key = "Small", Label = "작게" },
                new { Key = "Medium", Label = "보통 (기본)" },
                new { Key = "Large", Label = "크게" }
            };

            int sx = 16;
            foreach (var sz in sizes)
            {
                string key = sz.Key;
                var btn = new Button
                {
                    Text = sz.Label,
                    Location = new Point(sx, 208),
                    Size = new Size(106, 28),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = isDarkMode ? Color.FromArgb(52, 58, 68) : Color.White,
                    ForeColor = fg,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 1;
                btn.Click += (s, e) => { SelectedSize = key; RefreshSelectionVisuals(); };
                _sizeButtons[key] = btn;
                this.Controls.Add(btn);
                sx += 116;
            }

            // 투명도 (0% = 완전 불투명/진함, 60% = 많이 투명함 — 숫자가 높을수록 투명)
            int initialTransparency = Math.Max(0, Math.Min(60, 100 - SelectedOpacity));
            var lblOp = new Label { Text = "투명도", Location = new Point(16, 250), AutoSize = true, ForeColor = fg };
            _lblOpacityVal = new Label { Text = $"{initialTransparency}%", Location = new Point(66, 250), AutoSize = true, ForeColor = subFg };
            _opacityTrack = new TrackBar
            {
                Minimum = 0,
                Maximum = 60,
                TickFrequency = 10,
                SmallChange = 5,
                LargeChange = 10,
                Value = initialTransparency,
                Location = new Point(110, 246),
                Size = new Size(244, 30),
                AutoSize = false
            };
            _opacityTrack.ValueChanged += (s, e) =>
            {
                int transparency = _opacityTrack.Value;
                SelectedOpacity = 100 - transparency;
                _lblOpacityVal.Text = $"{transparency}%";
                _preview.UpdateStyle(SelectedColor, SelectedSize, SelectedOpacity);
            };
            this.Controls.Add(lblOp);
            this.Controls.Add(_lblOpacityVal);
            this.Controls.Add(_opacityTrack);

            // SAVE / CANCEL
            var btnOk = new Button
            {
                Text = "SAVE",
                DialogResult = DialogResult.OK,
                Location = new Point(222, 288),
                Size = new Size(60, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(56, 189, 248),
                ForeColor = Color.FromArgb(15, 23, 42),
                Font = new Font("맑은 고딕", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;

            var btnCancel = new Button
            {
                Text = "CANCEL",
                DialogResult = DialogResult.Cancel,
                Location = new Point(288, 288),
                Size = new Size(66, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = isDarkMode ? Color.FromArgb(62, 68, 78) : Color.FromArgb(226, 232, 240),
                ForeColor = fg,
                Font = new Font("맑은 고딕", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            this.Controls.Add(btnOk);
            this.Controls.Add(btnCancel);
            this.AcceptButton = btnOk;
            this.CancelButton = btnCancel;

            RefreshSelectionVisuals();
        }

        private static string NormalizeColorKey(string key)
        {
            switch (key)
            {
                case "Cyan":
                case "Emerald":
                case "Amber":
                case "Rose":
                case "Violet":
                    return key;
                default:
                    return "Cyan";
            }
        }

        private static string NormalizeSizeKey(string key)
        {
            switch (key)
            {
                case "Small":
                case "Medium":
                case "Large":
                    return key;
                default:
                    return "Medium";
            }
        }

        private void RefreshSelectionVisuals()
        {
            Color accent = RdpBannerOverlayManager.ResolveAccentColor(SelectedColor);
            foreach (var kvp in _colorButtons)
            {
                bool active = kvp.Key == SelectedColor;
                kvp.Value.FlatAppearance.BorderColor = active ? Color.White : Color.FromArgb(60, 70, 82);
                kvp.Value.FlatAppearance.BorderSize = active ? 2 : 1;
            }
            foreach (var kvp in _sizeButtons)
            {
                bool active = kvp.Key == SelectedSize;
                kvp.Value.FlatAppearance.BorderColor = active ? accent : Color.FromArgb(100, 110, 125);
                kvp.Value.FlatAppearance.BorderSize = active ? 2 : 1;
            }
            _preview.UpdateStyle(SelectedColor, SelectedSize, SelectedOpacity);
        }

        private sealed class PreviewCanvas : Control
        {
            private string _colorKey = "Cyan";
            private string _sizeKey = "Medium";
            private int _opacity = 80;

            public PreviewCanvas()
            {
                this.DoubleBuffered = true;
                this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            public void UpdateStyle(string colorKey, string sizeKey, int opacity)
            {
                _colorKey = colorKey;
                _sizeKey = sizeKey;
                _opacity = opacity;
                this.Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                // RDP 바탕화면 느낌의 어두운 배경 + 상단 미니 연결바 시뮬레이션
                using (var bg = new SolidBrush(Color.FromArgb(18, 24, 34)))
                {
                    g.FillRectangle(bg, this.ClientRectangle);
                }
                using (var rdpBar = new SolidBrush(Color.FromArgb(37, 99, 235)))
                {
                    g.FillRectangle(rdpBar, (this.Width - 110) / 2, 0, 110, 10);
                }
                using (var framePen = new Pen(Color.FromArgb(55, 65, 81), 1f))
                {
                    g.DrawRectangle(framePen, 0, 0, this.Width - 1, this.Height - 1);
                }

                Color accent = RdpBannerOverlayManager.ResolveAccentColor(_colorKey);
                RdpBannerOverlayManager.ResolveSizeSpec(_sizeKey, out float fontSizePt, out int pillH, out int dotSize);
                int alpha = Math.Max(60, Math.Min(255, (int)(255 * (_opacity / 100.0))));
                int glowAlpha = Math.Max(30, Math.Min(255, (int)(95 * (_opacity / 100.0))));

                const string sample = "Server Name #7";
                using (var font = new Font("맑은 고딕", fontSizePt, FontStyle.Bold))
                {
                    Size sz = TextRenderer.MeasureText(sample, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    int pillW = Math.Min(this.Width - 20, Math.Max(150, sz.Width + 40 + dotSize));
                    int px = (this.Width - pillW) / 2;
                    int py = 18 + (this.Height - 18 - pillH) / 2;
                    var boxRect = new Rectangle(px, py, pillW, pillH);

                    using (var boxBg = new SolidBrush(Color.FromArgb(alpha, 14, 18, 26)))
                    using (var outerGlow = new Pen(Color.FromArgb(glowAlpha, accent), 3f))
                    using (var innerNeon = new Pen(Color.FromArgb(alpha, accent), 1.5f))
                    using (var accentBrush = new SolidBrush(Color.FromArgb(alpha, accent)))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        g.SmoothingMode = SmoothingMode.None;
                        g.FillRectangle(boxBg, boxRect);
                        g.DrawRectangle(outerGlow, boxRect.X + 1, boxRect.Y + 1, boxRect.Width - 3, boxRect.Height - 3);
                        g.DrawRectangle(innerNeon, boxRect.X, boxRect.Y, boxRect.Width - 1, boxRect.Height - 1);
                        g.FillRectangle(accentBrush, boxRect.X, boxRect.Y, 4, boxRect.Height);
                        g.FillRectangle(accentBrush, boxRect.X + 12, boxRect.Y + (pillH - dotSize) / 2, dotSize, dotSize);

                        int leftPad = 18 + dotSize;
                        var textRect = new RectangleF(boxRect.X + leftPad, boxRect.Y, pillW - leftPad - 8, pillH);
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        g.DrawString(sample, font, accentBrush, textRect, sf);
                    }
                }
            }
        }
    }
}
