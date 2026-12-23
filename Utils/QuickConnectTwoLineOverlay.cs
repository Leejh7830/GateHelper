using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper
{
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
}
