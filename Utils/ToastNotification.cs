using System;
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

        // 정적 캐시 (토스트 반복 호출 시 Font/Bitmap GDI 누수 0화)
        private static readonly Font FontTitle = new Font("Malgun Gothic", 10, FontStyle.Bold);
        private static readonly Font FontMessage = new Font("Malgun Gothic", 9, FontStyle.Regular);
        private static readonly Font FontHint = new Font("Malgun Gothic", 8, FontStyle.Regular);
        private static readonly Bitmap IconWarning = SystemIcons.Warning.ToBitmap();
        private static readonly Bitmap IconError = SystemIcons.Error.ToBitmap();
        private static readonly Bitmap IconInfo = SystemIcons.Information.ToBitmap();
        private static readonly Bitmap IconSuccess = SystemIcons.Asterisk.ToBitmap();

        private readonly Timer _animationTimer;
        private readonly Timer _autoCloseTimer;
        private readonly int _autoCloseMs;
        private bool _isClosing = false;
        private const double OpacityStep = 0.1;

        // 토스트 표시 시 현재 작업 중인 창/입력칸의 키보드 포커스를 뺏지 않음
        protected override bool ShowWithoutActivation => true;

        public ToastNotification(string message, string title, ToastIcon iconType, int autoCloseMs = 3000)
        {
            _autoCloseMs = autoCloseMs;

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = Color.FromArgb(40, 40, 40); // Dark Gray
            this.ForeColor = Color.White;
            this.Size = new Size(380, 90);
            this.Opacity = 0.0;
            this.Padding = new Padding(15);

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

            // Icon
            PictureBox pbIcon = new PictureBox
            {
                Size = new Size(32, 32),
                Location = new Point(15, 29),
                SizeMode = PictureBoxSizeMode.Zoom
            };

            switch (iconType)
            {
                case ToastIcon.Warning:
                    pbIcon.Image = IconWarning;
                    break;
                case ToastIcon.Error:
                    pbIcon.Image = IconError;
                    break;
                case ToastIcon.Info:
                    pbIcon.Image = IconInfo;
                    break;
                case ToastIcon.Success:
                    pbIcon.Image = IconSuccess;
                    break;
            }

            // Title
            Label lblTitle = new Label
            {
                Text = $"[GateHelper] {title}",
                Font = FontTitle,
                Location = new Point(60, 15),
                AutoSize = true,
                ForeColor = Color.FromArgb(255, 215, 0)
            };

            // Message
            Label lblMessage = new Label
            {
                Text = message,
                Font = FontMessage,
                Location = new Point(60, 38),
                Size = new Size(304, 45),
                ForeColor = Color.FromArgb(220, 220, 220)
            };

            // Close Hint
            Label lblCloseHint = new Label
            {
                Text = "클릭하여 닫기",
                Font = FontHint,
                ForeColor = Color.Gray,
                AutoSize = true,
                Location = new Point(this.Width - 85, 10)
            };

            this.Controls.Add(pbIcon);
            this.Controls.Add(lblTitle);
            this.Controls.Add(lblMessage);
            this.Controls.Add(lblCloseHint);

            // Add click events to dismiss immediately
            this.Click += ToastNotification_Click;
            pbIcon.Click += ToastNotification_Click;
            lblTitle.Click += ToastNotification_Click;
            lblMessage.Click += ToastNotification_Click;
            lblCloseHint.Click += ToastNotification_Click;

            // Positioning at bottom right
            Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(workingArea.Right - this.Width - 20, workingArea.Bottom - this.Height - 20);

            // Animation Timer
            _animationTimer = new Timer { Interval = 20 };
            _animationTimer.Tick += AnimationTimer_Tick;

            // Auto-Close Timer (기본 3초 후 자동 페이드아웃)
            if (_autoCloseMs > 0)
            {
                _autoCloseTimer = new Timer { Interval = _autoCloseMs };
                _autoCloseTimer.Tick += (s, e) =>
                {
                    _autoCloseTimer.Stop();
                    StartFadeOut();
                };
            }
        }

        private void StartFadeOut()
        {
            if (!_isClosing && !this.IsDisposed)
            {
                _isClosing = true;
                _autoCloseTimer?.Stop();
                _animationTimer.Start();
            }
        }

        private void ToastNotification_Click(object sender, EventArgs e)
        {
            StartFadeOut();
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            if (!_isClosing)
            {
                // Fade In
                if (this.Opacity < 1.0)
                {
                    this.Opacity += OpacityStep;
                }
                else
                {
                    this.Opacity = 1.0;
                    _animationTimer.Stop();
                    _autoCloseTimer?.Start();
                }
            }
            else
            {
                // Fade Out
                if (this.Opacity > 0.0)
                {
                    this.Opacity -= OpacityStep;
                }
                else
                {
                    _animationTimer.Stop();
                    this.Close();
                }
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            _animationTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _animationTimer?.Stop();
            _animationTimer?.Dispose();
            _autoCloseTimer?.Stop();
            _autoCloseTimer?.Dispose();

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
