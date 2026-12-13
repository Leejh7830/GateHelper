using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper
{
    public enum ToastIcon
    {
        Info,
        Warning,
        Error,
        Success
    }

    public class ToastNotification : Form
    {
        private static ToastNotification _activeToast;

        // 정적 캐시 (토스트 반복 호출 시 Font/Brush/좌표 GDI 누수 및 GC 0화 — 앱 전역 수명이므로 FormClosed에서 Dispose 금지)
        private static readonly Font FontTitle = new Font("Malgun Gothic", 10, FontStyle.Bold);
        private static readonly Font FontMessage = new Font("Malgun Gothic", 9, FontStyle.Regular);
        private static readonly Font FontHint = new Font("Malgun Gothic", 8, FontStyle.Regular);

        private static readonly Color ColorSuccess = Color.FromArgb(52, 211, 153);  // #34D399
        private static readonly Color ColorInfo    = Color.FromArgb(56, 189, 248);  // #38BDF8
        private static readonly Color ColorWarning = Color.FromArgb(251, 191, 36);  // #FBBF24
        private static readonly Color ColorError   = Color.FromArgb(248, 113, 113); // #F87171

        private static readonly SolidBrush BrushSuccess = new SolidBrush(ColorSuccess);
        private static readonly SolidBrush BrushInfo    = new SolidBrush(ColorInfo);
        private static readonly SolidBrush BrushWarning = new SolidBrush(ColorWarning);
        private static readonly SolidBrush BrushError   = new SolidBrush(ColorError);
        private static readonly SolidBrush BrushDotOff  = new SolidBrush(Color.FromArgb(34, 255, 255, 255));

        private static readonly Point[] GridSuccess = ParseGrid(new[]
        {
            "...#####...",
            ".##.....##.",
            ".#.......#.",
            "#.......#.#",
            "#......##.#",
            "#.#...##..#",
            "#.##.##...#",
            "#..###....#",
            ".#..#....#.",
            ".##.....##.",
            "...#####..."
        });

        private static readonly Point[] GridInfo = ParseGrid(new[]
        {
            "...#####...",
            ".##.....##.",
            ".#...#...#.",
            "#....#....#",
            "#.........#",
            "#...##....#",
            "#....#....#",
            "#....#....#",
            ".#..###..#.",
            ".##.....##.",
            "...#####..."
        });

        private static readonly Point[] GridWarning = ParseGrid(new[]
        {
            ".....#.....",
            "....###....",
            "....#.#....",
            "...#.#.#...",
            "...#.#.#...",
            "..#..#..#..",
            "..#..#..#..",
            ".#.......#.",
            ".#...#...#.",
            "###########",
            "..........."
        });

        private static readonly Point[] GridError = ParseGrid(new[]
        {
            "...#####...",
            ".##.....##.",
            ".#.#...#.#.",
            "#..##.##..#",
            "#...###...#",
            "#....#....#",
            "#...###...#",
            "#..##.##..#",
            ".#.#...#.#.",
            ".##.....##.",
            "...#####..."
        });

        private const int IconGridSize = 11;
        private const int IconScale = 3;
        private const int IconX = 16;
        private const int IconY = 23;
        private const long IconScanMs = 240;

        private const int GaugeDotCount = 34;
        private const int GaugeDotSize = 4;
        private const int GaugeDotPitch = 10;
        private const int GaugeStartX = 23; // (380 - (33 * 10 + 4)) / 2 = 23
        private const int GaugeY = 83;

        private static readonly Rectangle IconRect = new Rectangle(IconX - 1, IconY - 1, IconGridSize * IconScale + 2, IconGridSize * IconScale + 2);
        private static readonly Rectangle GaugeRect = new Rectangle(GaugeStartX - 1, GaugeY - 1, (GaugeDotCount - 1) * GaugeDotPitch + GaugeDotSize + 2, GaugeDotSize + 2);

        private readonly Timer _animationTimer;
        private readonly Stopwatch _sw = new Stopwatch();
        private readonly int _autoCloseMs;
        private readonly Point[] _iconDots;
        private readonly SolidBrush _accentBrush;

        private bool _isClosing = false;
        private int _lastVisibleIconRow = 0;
        private int _lastActiveGaugeDots = GaugeDotCount;
        private const double OpacityStep = 0.12;

        // 토스트 표시 시 현재 작업 중인 창/입력칸의 키보드 포커스를 뺏지 않음
        protected override bool ShowWithoutActivation => true;

        public ToastNotification(string message, string title, ToastIcon iconType, int autoCloseMs = 3000)
        {
            _autoCloseMs = autoCloseMs;

            this.DoubleBuffered = true;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = Color.FromArgb(40, 40, 40);
            this.ForeColor = Color.White;
            this.Size = new Size(380, 96);
            this.Opacity = 0.0;

            Color accentColor;
            switch (iconType)
            {
                case ToastIcon.Warning:
                    _iconDots = GridWarning;
                    _accentBrush = BrushWarning;
                    accentColor = ColorWarning;
                    break;
                case ToastIcon.Error:
                    _iconDots = GridError;
                    _accentBrush = BrushError;
                    accentColor = ColorError;
                    break;
                case ToastIcon.Success:
                    _iconDots = GridSuccess;
                    _accentBrush = BrushSuccess;
                    accentColor = ColorSuccess;
                    break;
                case ToastIcon.Info:
                default:
                    _iconDots = GridInfo;
                    _accentBrush = BrushInfo;
                    accentColor = ColorInfo;
                    break;
            }

            // 둥근 모서리 리전 생성 후 GDI 핸들 즉시 해제
            IntPtr hrgn = CreateRoundRectRgn(0, 0, Width, Height, 15, 15);
            try
            {
                this.Region = Region.FromHrgn(hrgn);
            }
            finally
            {
                DeleteObject(hrgn);
            }

            // Title
            Label lblTitle = new Label
            {
                Text = $"[GateHelper] {title}",
                Font = FontTitle,
                Location = new Point(62, 14),
                AutoSize = true,
                ForeColor = accentColor,
                BackColor = Color.Transparent
            };

            // Message
            Label lblMessage = new Label
            {
                Text = message,
                Font = FontMessage,
                Location = new Point(62, 36),
                Size = new Size(302, 42),
                ForeColor = Color.FromArgb(220, 224, 232),
                BackColor = Color.Transparent
            };

            // Close Hint
            Label lblCloseHint = new Label
            {
                Text = "클릭하여 닫기",
                Font = FontHint,
                ForeColor = Color.Gray,
                AutoSize = true,
                Location = new Point(this.Width - 85, 10),
                BackColor = Color.Transparent
            };

            this.Controls.Add(lblTitle);
            this.Controls.Add(lblMessage);
            this.Controls.Add(lblCloseHint);

            // 클릭 시 즉시 닫기
            this.Click += ToastNotification_Click;
            lblTitle.Click += ToastNotification_Click;
            lblMessage.Click += ToastNotification_Click;
            lblCloseHint.Click += ToastNotification_Click;

            // 우측 하단 배치
            Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(workingArea.Right - this.Width - 20, workingArea.Bottom - this.Height - 20);

            _animationTimer = new Timer { Interval = 25 };
            _animationTimer.Tick += AnimationTimer_Tick;
        }

        private static Point[] ParseGrid(string[] lines)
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

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            // 1. 11x11 도트 아이콘 (등장 시 240ms 위→아래 스캔)
            int maxRow = _lastVisibleIconRow;
            for (int i = 0; i < _iconDots.Length; i++)
            {
                Point p = _iconDots[i];
                if (p.Y < maxRow)
                {
                    g.FillRectangle(_accentBrush, IconX + p.X * IconScale, IconY + p.Y * IconScale, IconScale, IconScale);
                }
            }

            // 2. 하단 도트 카운트다운 게이지 (좌 → 우 감소)
            if (_autoCloseMs > 0)
            {
                int offThreshold = GaugeDotCount - _lastActiveGaugeDots;
                for (int i = 0; i < GaugeDotCount; i++)
                {
                    SolidBrush b = (i >= offThreshold) ? _accentBrush : BrushDotOff;
                    g.FillRectangle(b, GaugeStartX + i * GaugeDotPitch, GaugeY, GaugeDotSize, GaugeDotSize);
                }
            }
        }

        private void StartFadeOut()
        {
            if (!_isClosing && !this.IsDisposed)
            {
                _isClosing = true;
                if (!_animationTimer.Enabled)
                {
                    _animationTimer.Start();
                }
            }
        }

        private void ToastNotification_Click(object sender, EventArgs e)
        {
            StartFadeOut();
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            if (_isClosing)
            {
                if (this.Opacity > 0.0)
                {
                    this.Opacity = Math.Max(0.0, this.Opacity - OpacityStep);
                }
                else
                {
                    _animationTimer.Stop();
                    this.Close();
                }
                return;
            }

            // 1. Fade In
            if (this.Opacity < 1.0)
            {
                this.Opacity = Math.Min(1.0, this.Opacity + OpacityStep);
            }

            long elapsed = _sw.ElapsedMilliseconds;

            // 2. Icon scan-in (240ms)
            if (_lastVisibleIconRow < IconGridSize)
            {
                int nextRow = Math.Min(IconGridSize, (int)Math.Ceiling((double)elapsed / IconScanMs * IconGridSize));
                if (nextRow != _lastVisibleIconRow)
                {
                    _lastVisibleIconRow = nextRow;
                    Invalidate(IconRect);
                }
            }

            // 3. Bottom dot countdown gauge (좌→우 감소)
            if (_autoCloseMs > 0)
            {
                double remainRatio = Math.Max(0.0, 1.0 - (double)elapsed / _autoCloseMs);
                int activeDots = (int)Math.Ceiling(remainRatio * GaugeDotCount);
                if (activeDots != _lastActiveGaugeDots)
                {
                    _lastActiveGaugeDots = activeDots;
                    Invalidate(GaugeRect);
                }

                if (elapsed >= _autoCloseMs)
                {
                    StartFadeOut();
                }
            }
            else if (this.Opacity >= 1.0 && _lastVisibleIconRow >= IconGridSize)
            {
                // 자동 닫힘 없는 토스트는 등장 완료 시 타이머 즉시 정지 (유휴 CPU 0%)
                _animationTimer.Stop();
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            _sw.Restart();
            _animationTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _animationTimer?.Stop();
            _animationTimer?.Dispose();

            if (ReferenceEquals(_activeToast, this))
            {
                _activeToast = null;
            }
            base.OnFormClosed(e);
        }

        /// <summary>
        /// 우측 하단에 토스트 알림을 표시합니다. 기존 알림이 떠 있으면 겹치지 않도록 교체하고, 기본 3초 후 자동 닫힙니다.
        /// </summary>
        public static void Show(string message, string title = "알림", ToastIcon icon = ToastIcon.Info, int autoCloseMs = 3000)
        {
            if (Application.OpenForms.Count > 0)
            {
                var mainForm = Application.OpenForms[0];
                if (mainForm != null && !mainForm.IsDisposed && mainForm.InvokeRequired)
                {
                    mainForm.BeginInvoke(new Action(() => Show(message, title, icon, autoCloseMs)));
                    return;
                }
            }

            // 기존 토스트가 떠 있으면 즉시 닫아 겹침 방지
            if (_activeToast != null && !_activeToast.IsDisposed)
            {
                try { _activeToast.Close(); } catch { }
                _activeToast = null;
            }

            var toast = new ToastNotification(message, title, icon, autoCloseMs);
            _activeToast = toast;
            toast.Show();
        }

        [System.Runtime.InteropServices.DllImport("Gdi32.dll", EntryPoint = "CreateRoundRectRgn")]
        private static extern IntPtr CreateRoundRectRgn(
            int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

        [System.Runtime.InteropServices.DllImport("Gdi32.dll", EntryPoint = "DeleteObject")]
        private static extern bool DeleteObject(IntPtr hObject);
    }
}
