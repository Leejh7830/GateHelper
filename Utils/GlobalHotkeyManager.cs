using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GateHelper
{
    /// <summary>
    /// 전역 단축키(RegisterHotKey) 관리, 게임 스타일 화면 암전 키 캡처 오버레이,
    /// 및 실행 중인 RDP 목록 클릭 전환 팝업을 통합 제공합니다. (Zero-Resource: 유휴 CPU 0%)
    /// </summary>
    public static class GlobalHotkeyManager
    {
        public const int WM_HOTKEY = 0x0312;
        public const int HOTKEY_ID_RDP_SWITCHER = 0x4701;

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;

        private const int SW_RESTORE = 9;
        private const int SW_SHOW = 5;
        private const int SW_MINIMIZE = 6;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_SHOWWINDOW = 0x0040;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        public static void MinimizeWindows(IEnumerable<IntPtr> hwnds)
        {
            if (hwnds == null) return;
            foreach (var h in hwnds)
            {
                if (h == IntPtr.Zero) continue;
                try { ShowWindow(h, SW_MINIMIZE); } catch { }
            }
        }

        /// <summary>
        /// Windows 포그라운드 잠금(작업표시줄 깜빡임만 되는 현상)을 우회해
        /// 대상 창을 확실하게 복원하고 화면 최상단으로 가져옵니다.
        /// </summary>
        public static void ForceBringWindowToFront(IntPtr hwnd, bool keepTopMost = false)
        {
            if (hwnd == IntPtr.Zero) return;

            try
            {
                if (IsIconic(hwnd))
                {
                    ShowWindow(hwnd, SW_RESTORE);
                }
                else
                {
                    ShowWindow(hwnd, SW_SHOW);
                }

                uint curThread = GetCurrentThreadId();
                IntPtr fgHwnd = GetForegroundWindow();
                uint fgThread = fgHwnd != IntPtr.Zero ? GetWindowThreadProcessId(fgHwnd, IntPtr.Zero) : 0;
                uint targetThread = GetWindowThreadProcessId(hwnd, IntPtr.Zero);

                bool attachFg = fgThread != 0 && fgThread != curThread && AttachThreadInput(curThread, fgThread, true);
                bool attachTarget = targetThread != 0 && targetThread != curThread && targetThread != fgThread && AttachThreadInput(curThread, targetThread, true);
                try
                {
                    SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    if (!keepTopMost)
                    {
                        SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    }
                    BringWindowToTop(hwnd);
                    SetForegroundWindow(hwnd);
                }
                finally
                {
                    if (attachTarget) AttachThreadInput(curThread, targetThread, false);
                    if (attachFg) AttachThreadInput(curThread, fgThread, false);
                }
            }
            catch { }
        }

        public static List<string> ApplyHotkeys(IntPtr ownerHwnd, AppSettings settings)
        {
            var failedKeys = new List<string>();
            if (ownerHwnd == IntPtr.Zero) return failedKeys;
            UnregisterAll(ownerHwnd);
            if (settings == null) return failedKeys;

            if (settings.EnableRdpSwitcherHotkey)
            {
                string keyText = NormalizeHotkeyText(settings.RdpSwitcherHotkey, "ScrollLock");
                if (TryParseHotkey(keyText, out uint mods, out uint vk))
                {
                    if (!RegisterHotKey(ownerHwnd, HOTKEY_ID_RDP_SWITCHER, mods | MOD_NOREPEAT, vk))
                    {
                        failedKeys.Add($"RDP 전환·메인 활성화({keyText})");
                        LogManager.LogMessage($"[단축키] RDP 전환·메인 활성화 통합 단축키({keyText}) 등록 실패 (다른 앱과 충돌 가능).", LogManager.Level.Warning);
                    }
                }
            }

            return failedKeys;
        }

        public static string NormalizeHotkeyText(string text, string fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            return TryParseHotkey(text.Trim(), out _, out _) ? text.Trim() : fallback;
        }

        public static void UnregisterAll(IntPtr ownerHwnd)
        {
            if (ownerHwnd == IntPtr.Zero) return;
            try { UnregisterHotKey(ownerHwnd, HOTKEY_ID_RDP_SWITCHER); } catch { }
        }

        public static bool TryParseHotkey(string text, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string[] parts = text.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            string mainPart = parts[parts.Length - 1].Trim();
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string mod = parts[i].Trim();
                if (mod.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || mod.Equals("Control", StringComparison.OrdinalIgnoreCase))
                    modifiers |= MOD_CONTROL;
                else if (mod.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                    modifiers |= MOD_ALT;
                else if (mod.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                    modifiers |= MOD_SHIFT;
                else
                    return false; // 알 수 없는 보조키(예: Win)는 조용히 무시하지 않고 파싱 실패 처리
            }

            Keys parsedKey;
            if (mainPart.Length == 1 && mainPart[0] >= '0' && mainPart[0] <= '9')
            {
                // .NET Enum.TryParse("8")은 Keys.D8(0x38)이 아니라 정수값 8(Keys.Back)으로 파싱되므로 명시 매핑
                parsedKey = Keys.D0 + (mainPart[0] - '0');
            }
            else if (mainPart.Contains(",") || mainPart.StartsWith("-") || mainPart.StartsWith("+") || mainPart.All(char.IsDigit))
            {
                return false; // 음수/쉼표 조합/임의 숫자 문자열이 가상 키 코드로 오인되는 현상 차단
            }
            else if (mainPart.Equals("ScrollLock", StringComparison.OrdinalIgnoreCase) || mainPart.Equals("Scroll", StringComparison.OrdinalIgnoreCase))
            {
                parsedKey = Keys.Scroll;
            }
            else if (mainPart.Equals("Pause", StringComparison.OrdinalIgnoreCase))
            {
                parsedKey = Keys.Pause;
            }
            else if (!Enum.TryParse(mainPart, true, out parsedKey) || !Enum.IsDefined(typeof(Keys), parsedKey))
            {
                return false;
            }

            if (parsedKey == Keys.None) return false;
            vk = (uint)(parsedKey & Keys.KeyCode);
            return vk != 0;
        }

        public static string FormatHotkey(Keys keyCode, Keys modifiers)
        {
            var parts = new List<string>(4);
            if ((modifiers & Keys.Control) == Keys.Control) parts.Add("Ctrl");
            if ((modifiers & Keys.Alt) == Keys.Alt) parts.Add("Alt");
            if ((modifiers & Keys.Shift) == Keys.Shift) parts.Add("Shift");

            string keyName;
            if (keyCode == Keys.Scroll) keyName = "ScrollLock";
            else if (keyCode == Keys.Pause) keyName = "Pause";
            else if (keyCode >= Keys.D0 && keyCode <= Keys.D9) keyName = ((char)('0' + (keyCode - Keys.D0))).ToString();
            else keyName = keyCode.ToString();

            parts.Add(keyName);
            return string.Join("+", parts);
        }

        public static bool AreSameHotkey(string keyA, string keyB)
        {
            if (TryParseHotkey(keyA, out uint mA, out uint vA) && TryParseHotkey(keyB, out uint mB, out uint vB))
            {
                return mA == mB && vA == vB;
            }
            return string.Equals(keyA?.Trim(), keyB?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsAllowedHotkey(Keys keyCode, Keys modifiers, out string reason)
        {
            reason = string.Empty;

            // 보조키 단독 입력 무시
            if (keyCode == Keys.None ||
                keyCode == Keys.ControlKey || keyCode == Keys.LControlKey || keyCode == Keys.RControlKey ||
                keyCode == Keys.ShiftKey || keyCode == Keys.LShiftKey || keyCode == Keys.RShiftKey ||
                keyCode == Keys.Menu || keyCode == Keys.LMenu || keyCode == Keys.RMenu ||
                keyCode == Keys.LWin || keyCode == Keys.RWin)
            {
                reason = string.Empty; // 아직 메인 키 대기 중
                return false;
            }

            bool hasCtrlOrAlt = (modifiers & (Keys.Control | Keys.Alt)) != Keys.None;

            // 단독 키일 때는 일상 타이핑/기본 조작 키 차단
            if (!hasCtrlOrAlt)
            {
                bool isSafeSingle =
                    keyCode == Keys.Scroll ||
                    keyCode == Keys.Pause ||
                    keyCode == Keys.Insert ||
                    keyCode == Keys.Home ||
                    keyCode == Keys.End ||
                    keyCode == Keys.PageUp ||
                    keyCode == Keys.PageDown ||
                    (keyCode >= Keys.F1 && keyCode <= Keys.F12);

                if (!isSafeSingle)
                {
                    reason = "일반 문자/조작 키는 Ctrl 또는 Alt와 함께 조합해 주세요.";
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// 게임 옵션처럼 화면 전체를 반투명 어둡게 덮고 중앙 네온 카드에서 원하는 단축키를 1회 캡처하는 모달 오버레이.
    /// </summary>
    public sealed class HotkeyCaptureOverlayForm : Form
    {
        public string CapturedHotkey { get; private set; }

        private readonly string _title;
        private readonly string _disallowedDuplicate;
        private readonly Panel _cardPanel;
        private readonly Label _lblTitle;
        private readonly Label _lblPrompt;
        private readonly Label _lblSub;

        private static readonly Pen CardOuterGlowPen = new Pen(Color.FromArgb(95, 56, 189, 248), 3f);
        private static readonly Pen CardInnerNeonPen = new Pen(Color.FromArgb(56, 189, 248), 1.5f);

        public HotkeyCaptureOverlayForm(Control anchorOwner, string actionTitle, string otherAssignedKey)
        {
            _title = actionTitle ?? "단축키 설정";
            _disallowedDuplicate = otherAssignedKey?.Trim() ?? string.Empty;

            Rectangle screenBounds = anchorOwner != null
                ? Screen.FromControl(anchorOwner).Bounds
                : Screen.PrimaryScreen.Bounds;

            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.Bounds = screenBounds;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.BackColor = Color.FromArgb(10, 14, 22);
            this.Opacity = 0.72;
            this.KeyPreview = true;

            _cardPanel = new Panel
            {
                Size = new Size(420, 148),
                BackColor = Color.FromArgb(18, 25, 38)
            };
            _cardPanel.Location = new Point(
                (screenBounds.Width - _cardPanel.Width) / 2,
                (screenBounds.Height - _cardPanel.Height) / 2);
            _cardPanel.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(CardOuterGlowPen, 1, 1, _cardPanel.Width - 3, _cardPanel.Height - 3);
                e.Graphics.DrawRectangle(CardInnerNeonPen, 0, 0, _cardPanel.Width - 1, _cardPanel.Height - 1);
            };

            _lblTitle = new Label
            {
                Text = $"{_title} — 단축키 설정",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(16, 18, _cardPanel.Width - 32, 24)
            };

            _lblPrompt = new Label
            {
                Text = "원하는 키를 누르세요...",
                ForeColor = Color.FromArgb(56, 189, 248),
                Font = new Font("맑은 고딕", 14.5f, FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(16, 50, _cardPanel.Width - 32, 40)
            };

            _lblSub = new Label
            {
                Text = "단독 키(ScrollLock, Pause, F8 등) 또는 Ctrl/Alt 조합 · ESC 취소",
                ForeColor = Color.FromArgb(165, 180, 200),
                Font = new Font("맑은 고딕", 8.5f, FontStyle.Regular),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(16, 102, _cardPanel.Width - 32, 24)
            };

            _cardPanel.Controls.Add(_lblTitle);
            _cardPanel.Controls.Add(_lblPrompt);
            _cardPanel.Controls.Add(_lblSub);
            this.Controls.Add(_cardPanel);

            // 카드 바깥 어두운 영역 클릭 시 취소
            this.MouseDown += (s, e) =>
            {
                if (!_cardPanel.Bounds.Contains(e.Location))
                {
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                }
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            this.Activate();
            this.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            Keys mods = keyData & Keys.Modifiers;

            if (keyCode == Keys.Escape && mods == Keys.None)
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
                return true;
            }

            if (!GlobalHotkeyManager.IsAllowedHotkey(keyCode, mods, out string reason))
            {
                if (!string.IsNullOrEmpty(reason))
                {
                    _lblSub.ForeColor = Color.FromArgb(251, 191, 36);
                    _lblSub.Text = reason;
                }
                return true;
            }

            string formatted = GlobalHotkeyManager.FormatHotkey(keyCode, mods);
            if (!string.IsNullOrEmpty(_disallowedDuplicate) &&
                GlobalHotkeyManager.AreSameHotkey(formatted, _disallowedDuplicate))
            {
                _lblSub.ForeColor = Color.FromArgb(251, 191, 36);
                _lblSub.Text = $"'{formatted}' 키는 다른 기능에 이미 지정되어 있습니다.";
                return true;
            }

            CapturedHotkey = formatted;
            this.DialogResult = DialogResult.OK;
            this.Close();
            return true;
        }
    }

    /// <summary>
    /// 현재 실행 중인 모든 mstsc.exe(RDP) 창 목록을 네온 플로팅 팝업으로 표시하고,
    /// 마우스 클릭 1회로 해당 RDP 창을 즉시 복원·전환하는 초경량 팝업.
    /// </summary>
    public sealed class RdpSwitcherPopupForm : Form
    {
        private static RdpSwitcherPopupForm _activeInstance;

        private static readonly Pen OuterGlowPen = new Pen(Color.FromArgb(95, 56, 189, 248), 3f);
        private static readonly Pen InnerNeonPen = new Pen(Color.FromArgb(56, 189, 248), 1.5f);
        private static readonly Pen MainSeparatorPen = new Pen(Color.FromArgb(62, 82, 108), 1f);
        private readonly int _separatorY;

        public static void ToggleOrShow(Form owner)
        {
            if (_activeInstance != null && !_activeInstance.IsDisposed && _activeInstance.Visible)
            {
                _activeInstance.Close();
                _activeInstance = null;
                return;
            }

            // 1. GateHelper 메인 창을 먼저 최상단으로 복원·활성화 (팝업보다 먼저 올려야 팝업 Deactivate 오발 방지)
            if (owner != null && !owner.IsDisposed)
            {
                if (owner.WindowState == FormWindowState.Minimized)
                {
                    owner.WindowState = FormWindowState.Normal;
                }
                GlobalHotkeyManager.ForceBringWindowToFront(owner.Handle, keepTopMost: owner.TopMost);
            }

            // 2. 실행 중인 RDP 창 목록 조회 (없으면 메인 창 활성화 상태 유지 + 안내 토스트)
            var windows = RdpBannerOverlayManager.GetOpenRdpWindows();
            if (windows.Count == 0)
            {
                if (owner != null && !owner.IsDisposed) owner.Activate();
                ToastNotification.Show("실행 중인 RDP 창이 없습니다.", "알림", ToastIcon.Info, 1800);
                return;
            }

            // 3. 최상단 RDP 전환 팝업 표시 및 포커스 확보 (통합 키 재입력 시 1번 분기에서 토글 닫힘)
            _activeInstance = new RdpSwitcherPopupForm(windows, owner);
            _activeInstance.FormClosed += (s, e) => { _activeInstance = null; };
            _activeInstance.Show();
            GlobalHotkeyManager.ForceBringWindowToFront(_activeInstance.Handle, keepTopMost: true);
            _activeInstance.Activate();
        }

        private RdpSwitcherPopupForm(List<RdpWindowEntry> windows, Form owner)
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.BackColor = Color.FromArgb(14, 18, 26);
            this.DoubleBuffered = true;
            this.KeyPreview = true;

            int rowHeight = 36;
            int headerHeight = 34;
            int mainRowHeight = 36;
            int mainRowGap = 16;
            int bottomPad = 10;
            int width = 340;
            int maxVisible = Math.Min(windows.Count, 12);
            int listHeight = maxVisible * (rowHeight + 4);
            int totalHeight = headerHeight + mainRowHeight + mainRowGap + listHeight + bottomPad;
            _separatorY = headerHeight + mainRowHeight + (mainRowGap / 2);

            this.ClientSize = new Size(width, totalHeight);

            // [멀티모니터 대응] MainUI 위치가 아닌 현재 커서가 있는 모니터 중앙에 표시
            Rectangle screenArea = Screen.FromPoint(Cursor.Position).WorkingArea;

            this.Location = new Point(
                screenArea.Left + (screenArea.Width - width) / 2,
                screenArea.Top + Math.Max(40, (screenArea.Height - totalHeight) / 3));

            var lblHeader = new Label
            {
                Text = $"실행 중인 RDP 목록 ({windows.Count})",
                ForeColor = Color.FromArgb(56, 189, 248),
                Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Bounds = new Rectangle(14, 6, width - 28, 24)
            };
            this.Controls.Add(lblHeader);

            // 최상단 고정 항목: "메인 (RDP 전체 최소화)" — 클릭 시 열린 RDP 전체 최소화 후 MainUI 최상단 소환
            var allRdpHandles = windows.Select(w => w.Hwnd).ToList();
            var btnMain = new Button
            {
                Text = "■  메인 (RDP 전체 최소화)",
                Location = new Point(10, headerHeight),
                Size = new Size(width - 20, mainRowHeight),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(18, 44, 38),
                ForeColor = Color.FromArgb(52, 211, 153),
                Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0),
                Cursor = Cursors.Hand
            };
            btnMain.FlatAppearance.BorderSize = 1;
            btnMain.FlatAppearance.BorderColor = Color.FromArgb(52, 211, 153);
            btnMain.FlatAppearance.MouseOverBackColor = Color.FromArgb(24, 62, 54);
            btnMain.Click += (s, e) =>
            {
                this.Close();
                GlobalHotkeyManager.MinimizeWindows(allRdpHandles);
                if (owner != null && !owner.IsDisposed)
                {
                    if (owner.WindowState == FormWindowState.Minimized)
                        owner.WindowState = FormWindowState.Normal;
                    GlobalHotkeyManager.ForceBringWindowToFront(owner.Handle, keepTopMost: owner.TopMost);
                    owner.Activate();
                }
            };
            this.Controls.Add(btnMain);

            // 12개 초과 시에도 모든 RDP 창에 접근할 수 있도록 스크롤 컨테이너 사용
            var listHost = new Panel
            {
                Location = new Point(4, headerHeight + mainRowHeight + mainRowGap),
                Size = new Size(width - 8, listHeight),
                BackColor = Color.FromArgb(14, 18, 26),
                AutoScroll = windows.Count > 12
            };
            this.Controls.Add(listHost);

            int btnWidth = windows.Count > 12 ? (listHost.Width - 28) : (listHost.Width - 12);
            int y = 0;
            for (int i = 0; i < windows.Count; i++)
            {
                var entry = windows[i];
                IntPtr targetHwnd = entry.Hwnd;
                bool isActive = entry.IsActive;

                var btn = new Button
                {
                    Text = isActive ? $"●  {entry.Label}" : $"○  {entry.Label}",
                    Location = new Point(6, y),
                    Size = new Size(btnWidth, rowHeight),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = isActive ? Color.FromArgb(24, 52, 78) : Color.FromArgb(22, 30, 44),
                    ForeColor = isActive ? Color.FromArgb(56, 189, 248) : Color.FromArgb(236, 242, 250),
                    Font = new Font("맑은 고딕", 9.5f, isActive ? FontStyle.Bold : FontStyle.Regular),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(8, 0, 8, 0),
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = isActive ? Color.FromArgb(56, 189, 248) : Color.FromArgb(44, 58, 78);
                btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 64, 96);
                btn.Click += (s, e) =>
                {
                    this.Close();
                    if (!RdpBannerOverlayManager.ActivateRdpWindow(targetHwnd))
                    {
                        ToastNotification.Show("해당 RDP 창이 이미 닫혔습니다.", "알림", ToastIcon.Warning, 1800);
                    }
                };
                listHost.Controls.Add(btn);
                y += rowHeight + 4;
            }

            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) this.Close();
            };
            this.Deactivate += (s, e) =>
            {
                if (!this.IsDisposed) this.Close();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.DrawLine(MainSeparatorPen, 12, _separatorY, this.Width - 12, _separatorY);
            e.Graphics.DrawRectangle(OuterGlowPen, 1, 1, this.Width - 3, this.Height - 3);
            e.Graphics.DrawRectangle(InnerNeonPen, 0, 0, this.Width - 1, this.Height - 1);
        }
    }
}
