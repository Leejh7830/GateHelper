using System;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper.LogValidator.UI
{
    /// <summary>
    /// [4차 구조 분리] LogValidatorMain, LogValidatorForm, LogScenarioForm에 중복되어 있던
    /// 페이드인/아웃 토스트 알림과 타이머 정리를 단일 공용 헬퍼로 통합합니다.
    /// </summary>
    public sealed class LogValidatorToast : IDisposable
    {
        private Form _toastForm;
        private Timer _fadeTimer;
        private Timer _waitTimer;
        private bool _disposed;

        public void Show(Form owner, string message, int durationMs = 3000)
        {
            if (_disposed || owner == null || owner.IsDisposed) return;

            ClearActiveToast();

            var lbl = new Label
            {
                Text = message,
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular),
                ForeColor = Color.White,
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };

            _toastForm = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = true,
                BackColor = Color.FromArgb(45, 45, 48),
                Opacity = 0,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(18, 10, 18, 10)
            };
            _toastForm.Controls.Add(lbl);

            _toastForm.Load += (s, e) =>
            {
                if (_toastForm == null || _toastForm.IsDisposed || owner.IsDisposed) return;
                int x = owner.Left + (owner.Width - _toastForm.Width) / 2;
                int y = owner.Top + owner.Height - _toastForm.Height - 80;
                _toastForm.Location = new Point(x, y);
            };

            _toastForm.Show(owner);

            Fade(owner, 1.0, () =>
            {
                if (_disposed || owner.IsDisposed || _toastForm == null || _toastForm.IsDisposed) return;
                _waitTimer?.Stop();
                _waitTimer?.Dispose();
                _waitTimer = new Timer { Interval = durationMs };
                _waitTimer.Tick += (s, e) =>
                {
                    _waitTimer?.Stop();
                    _waitTimer?.Dispose();
                    _waitTimer = null;
                    if (_disposed || owner.IsDisposed || _toastForm == null || _toastForm.IsDisposed) return;

                    Fade(owner, 0.0, ClearActiveToast);
                };
                _waitTimer.Start();
            });
        }

        private void Fade(Form owner, double targetOpacity, Action onComplete)
        {
            if (_disposed || owner.IsDisposed || _toastForm == null || _toastForm.IsDisposed)
            {
                onComplete?.Invoke();
                return;
            }

            const double STEP = 0.08;
            const int INTERVAL = 20;

            _fadeTimer?.Stop();
            _fadeTimer?.Dispose();
            _fadeTimer = new Timer { Interval = INTERVAL };
            _fadeTimer.Tick += (s, e) =>
            {
                if (_disposed || owner.IsDisposed || _toastForm == null || _toastForm.IsDisposed)
                {
                    _fadeTimer?.Stop();
                    _fadeTimer?.Dispose();
                    _fadeTimer = null;
                    return;
                }

                double current = _toastForm.Opacity;
                double next = current < targetOpacity
                    ? Math.Min(current + STEP, targetOpacity)
                    : Math.Max(current - STEP, targetOpacity);

                _toastForm.Opacity = next;

                if (Math.Abs(next - targetOpacity) < 0.001)
                {
                    _fadeTimer.Stop();
                    _fadeTimer.Dispose();
                    _fadeTimer = null;
                    onComplete?.Invoke();
                }
            };
            _fadeTimer.Start();
        }

        private void ClearActiveToast()
        {
            _fadeTimer?.Stop();
            _fadeTimer?.Dispose();
            _fadeTimer = null;

            _waitTimer?.Stop();
            _waitTimer?.Dispose();
            _waitTimer = null;

            _toastForm?.Dispose();
            _toastForm = null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ClearActiveToast();
        }
    }

    /// <summary>
    /// [단일 고정 프리셋] 메인 테마(다크/라이트)와 무관하게 LogValidator 전용 고정 라이트 캔버스와
    /// OptionForm과 동일한 정적 Pen(제로 리소스) 2px 외곽 테두리를 그려 시각적 일관성과 가독성을 보장합니다.
    /// </summary>
    public static class LogValidatorFormBorder
    {
        private static readonly SolidBrush FixedBackdropBrush = new SolidBrush(Color.FromArgb(245, 247, 250));
        private static readonly Pen FixedBorderPen = new Pen(Color.FromArgb(120, 135, 155), 2f);

        public static void Draw(Form form, Graphics graphics, MaterialSkin.MaterialSkinManager skinManager)
        {
            if (form == null || graphics == null) return;
            // MaterialForm 타이틀바(0..64px) 아래 영역을 고정 라이트 캔버스로 통일 (메인 다크테마 침투 차단)
            if (form.Height > 64)
            {
                graphics.FillRectangle(FixedBackdropBrush, 0, 64, form.Width, form.Height - 64);
            }
            graphics.DrawRectangle(FixedBorderPen, 1, 1, form.Width - 2, form.Height - 2);
        }
    }

    /// <summary>
    /// [00d2562 종료 크래시 방지] ObjectListView 내부 ToolTipControl이 종료 시 비-트루타입 시스템 폰트를 읽어
    /// Font.FromHfont(ArgumentException: "트루타입 글꼴만 지원됩니다") → ListView.Dispose(NullReferenceException)로
    /// 연쇄 예외가 발생하는 현상을 정적 TrueType 폰트 바인딩으로 원천 차단합니다.
    /// </summary>
    public static class LogValidatorOlvGuard
    {
        private static readonly Font SafeToolTipFont = new Font("Malgun Gothic", 9.0f, FontStyle.Regular);

        public static void AttachSafeToolTipFont(BrightIdeasSoftware.ObjectListView olv)
        {
            if (olv == null || olv.IsDisposed) return;
            try
            {
                if (olv.CellToolTip != null)
                    olv.CellToolTip.Font = SafeToolTipFont;
                if (olv.HeaderToolTip != null)
                    olv.HeaderToolTip.Font = SafeToolTipFont;
            }
            catch
            {
                // 핸들 미생성/종료 중 예외 방지
            }
        }
    }
}
