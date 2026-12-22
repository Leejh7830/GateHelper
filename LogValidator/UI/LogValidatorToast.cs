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
    /// [단일 고정 라이트 프리셋] 메인 테마(다크/라이트/컬러스킴)와 완전히 독립된 LogValidator 전용 고정 팔레트.
    /// 타이틀바·캔버스·테두리 및 모든 자식 컨트롤(그리드/탭/트리/입력창/버튼)에 고정 라이트 색상을 적용합니다.
    /// </summary>
    public static class LogValidatorFixedTheme
    {
        public static readonly Color TitleStatusBack = Color.FromArgb(34, 48, 63);
        public static readonly Color TitleActionBack = Color.FromArgb(44, 62, 80);
        public static readonly Color CanvasBack = Color.FromArgb(245, 247, 250);
        public static readonly Color SurfaceWhite = Color.White;
        public static readonly Color TextPrimary = Color.FromArgb(30, 34, 42);
        public static readonly Color TextMuted = Color.FromArgb(95, 102, 115);
        public static readonly Color PrimaryButtonBack = Color.FromArgb(55, 90, 160);
        public static readonly Color SecondaryButtonBack = Color.FromArgb(108, 117, 130);
        public static readonly Color SelectionBack = Color.FromArgb(204, 228, 255);
        public static readonly Color UnfocusedSelectionBack = Color.FromArgb(224, 238, 252);

        private static readonly Font DefaultBtnFont = new Font("Malgun Gothic", 9.5f, FontStyle.Bold);

        public static void StylePrimaryButton(Button btn)
        {
            if (btn == null) return;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = PrimaryButtonBack;
            btn.ForeColor = Color.White;
            btn.Font = DefaultBtnFont;
            btn.Cursor = Cursors.Hand;
            btn.UseVisualStyleBackColor = false;
        }

        public static void StyleSecondaryButton(Button btn)
        {
            if (btn == null) return;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = SecondaryButtonBack;
            btn.ForeColor = Color.White;
            btn.Font = DefaultBtnFont;
            btn.Cursor = Cursors.Hand;
            btn.UseVisualStyleBackColor = false;
        }

        public static void Apply(Form form)
        {
            if (form == null || form.IsDisposed) return;
            form.BackColor = CanvasBack;
            form.ForeColor = TextPrimary;
            ApplyRecursive(form.Controls);
        }

        private static void ApplyRecursive(Control.ControlCollection controls)
        {
            if (controls == null) return;
            foreach (Control ctrl in controls)
            {
                if (ctrl == null || ctrl.IsDisposed) continue;

                if (ctrl is BrightIdeasSoftware.ObjectListView olv)
                {
                    olv.BackColor = SurfaceWhite;
                    olv.ForeColor = TextPrimary;
                    olv.UseCustomSelectionColors = true;
                    olv.SelectedBackColor = SelectionBack;
                    olv.SelectedForeColor = Color.Black;
                    olv.UnfocusedSelectedBackColor = UnfocusedSelectionBack;
                    olv.UnfocusedSelectedForeColor = Color.Black;
                }
                else if (ctrl is TreeView tv)
                {
                    tv.BackColor = SurfaceWhite;
                    tv.ForeColor = TextPrimary;
                }
                else if (ctrl is RichTextBox rtb)
                {
                    rtb.BackColor = SurfaceWhite;
                    rtb.ForeColor = TextPrimary;
                }
                else if (ctrl is TextBox tb)
                {
                    tb.BackColor = SurfaceWhite;
                    tb.ForeColor = TextPrimary;
                }
                else if (ctrl is ListBox lb)
                {
                    lb.BackColor = SurfaceWhite;
                    lb.ForeColor = TextPrimary;
                }
                else if (ctrl is TabPage tp)
                {
                    tp.BackColor = CanvasBack;
                    tp.ForeColor = TextPrimary;
                }
                else if (ctrl is SplitContainer sc)
                {
                    sc.BackColor = Color.FromArgb(220, 226, 234);
                    sc.Panel1.BackColor = CanvasBack;
                    sc.Panel1.ForeColor = TextPrimary;
                    sc.Panel2.BackColor = CanvasBack;
                    sc.Panel2.ForeColor = TextPrimary;
                }
                else if (ctrl is Panel p)
                {
                    // 명시적 흰색/강조색 패널은 유지하고 시스템 기본·어두운 배경만 고정 라이트로 정규화
                    if (p.BackColor == SystemColors.Control || p.BackColor.GetBrightness() < 0.45f)
                        p.BackColor = CanvasBack;
                    p.ForeColor = TextPrimary;
                }
                else if (ctrl is Label lbl)
                {
                    if (lbl.ForeColor == SystemColors.ControlText || lbl.ForeColor == Color.White)
                        lbl.ForeColor = TextPrimary;
                }

                if (ctrl.HasChildren)
                    ApplyRecursive(ctrl.Controls);
            }
        }
    }

    /// <summary>
    /// [단일 고정 프리셋] 메인 테마(다크/라이트)와 무관하게 LogValidator 전용 고정 타이틀바·라이트 캔버스와
    /// OptionForm과 동일한 정적 Pen(제로 리소스) 2px 외곽 테두리를 그려 시각적 일관성과 가독성을 보장합니다.
    /// </summary>
    public static class LogValidatorFormBorder
    {
        private static readonly SolidBrush FixedStatusBrush = new SolidBrush(LogValidatorFixedTheme.TitleStatusBack);
        private static readonly SolidBrush FixedActionBrush = new SolidBrush(LogValidatorFixedTheme.TitleActionBack);
        private static readonly SolidBrush FixedBackdropBrush = new SolidBrush(LogValidatorFixedTheme.CanvasBack);
        private static readonly Pen FixedBorderPen = new Pen(Color.FromArgb(120, 135, 155), 2f);
        private static readonly Pen TitleGlyphPen = new Pen(Color.White, 1.5f);
        private static readonly Font TitleFont = new Font("Malgun Gothic", 11.5f, FontStyle.Bold);

        public static void Draw(Form form, Graphics graphics, MaterialSkin.MaterialSkinManager skinManager = null)
        {
            if (form == null || graphics == null) return;

            // 1) 고정 슬레이트-네이비 타이틀바 (MaterialForm 0..24 상태바 + 24..64 액션바) — 메인 테마 침투 차단
            graphics.FillRectangle(FixedStatusBrush, 0, 0, form.Width, 24);
            graphics.FillRectangle(FixedActionBrush, 0, 24, form.Width, 40);

            if (!string.IsNullOrEmpty(form.Text))
            {
                TextRenderer.DrawText(
                    graphics,
                    form.Text,
                    TitleFont,
                    new Rectangle(14, 24, Math.Max(40, form.Width - 28), 40),
                    Color.White,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }

            // 2) MaterialForm 우상단 창 버튼(×, □, ─) 흰색 아이콘을 고정 상태바 위에 깔끔하게 재출력
            if (form.ControlBox)
            {
                int right = form.Width - 2;
                // Close (X) : [right - 24 .. right]
                int cx = right - 12;
                graphics.DrawLine(TitleGlyphPen, cx - 4, 8, cx + 4, 16);
                graphics.DrawLine(TitleGlyphPen, cx + 4, 8, cx - 4, 16);
                right -= 24;

                if (form.MaximizeBox)
                {
                    int mx = right - 12;
                    graphics.DrawRectangle(TitleGlyphPen, mx - 4, 8, 8, 8);
                    right -= 24;
                }

                if (form.MinimizeBox)
                {
                    int nx = right - 12;
                    graphics.DrawLine(TitleGlyphPen, nx - 4, 15, nx + 4, 15);
                }
            }

            // 3) 타이틀바(0..64px) 아래 영역을 고정 라이트 캔버스로 통일
            if (form.Height > 64)
            {
                graphics.FillRectangle(FixedBackdropBrush, 0, 64, form.Width, form.Height - 64);
            }

            // 4) 2px 외곽 테두리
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
