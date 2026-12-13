using BrightIdeasSoftware;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GateHelper
{
    public partial class WorkLogForm
    {
        private void InitListView()
        {
            OlvWorkLog.FullRowSelect = true;
            OlvWorkLog.ShowGroups = false;
            OlvWorkLog.UseFiltering = true;
            OlvWorkLog.OwnerDraw = true;
            OlvWorkLog.HeaderUsesThemes = false;
            OlvWorkLog.ShowItemToolTips = false;
            OlvWorkLog.RowHeight = 32;

            colNo.AspectGetter = row => $"#{((WorkLogEntry)row).No}";
            colNo.Width = 48;
            colStatus.Width = 70;

            colPriority.AspectGetter = row =>
            {
                var entry = (WorkLogEntry)row;
                switch (entry.Priority)
                {
                    case "HIGH": return "🔥긴급";
                    case "LOW": return "낮음";
                    default: return "보통";
                }
            };
            colPriority.Width = 70;

            colTitle.FillsFreeSpace = true;
            colTitle.MinimumWidth = 200;
            colTitle.Width = 240;

            colImages.AspectGetter = row =>
            {
                var entry = (WorkLogEntry)row;
                return entry.HasImage ? $"📸 {entry.ImagePaths.Count}" : "";
            };
            colImages.Width = 40;

            colDate.AspectToStringFormat = "{0:yyyy-MM-dd}";
            colDate.Width = 95;
            colDate.TextAlign = HorizontalAlignment.Center;

            // 행 포맷터 (3대 핵심 룰: 1. 긴급(빨강), 2. 7일 경과(노랑), 3. DONE(음영), fixed=색상조건 없음 · 3-테마 연동)
            OlvWorkLog.FormatRow += (s, e) =>
            {
                if (!(e.Model is WorkLogEntry entry)) return;

                var p = CurrentPalette;
                bool isDone = entry.Status == "DONE";
                bool isHigh = !isDone && entry.Priority == "HIGH";
                bool isOverdue = !isDone && !isHigh && (DateTime.Now.Date - entry.Date.Date).TotalDays >= 7;

                if (isDone)
                {
                    // 1. DONE(Close): 차분하게 가라앉은 음영 (우선순위 최상위)
                    e.Item.BackColor = p.BrushRowDone.Color;
                    e.Item.ForeColor = p.DoneText;
                    e.Item.Font = _regularFont;
                }
                else if (isHigh)
                {
                    // 2. 긴급(HIGH): 레드 음영 + 볼드
                    e.Item.BackColor = p.BrushRowHigh.Color;
                    e.Item.ForeColor = p.HighText;
                    e.Item.Font = _boldFont;
                }
                else if (isOverdue)
                {
                    // 3. 7일 이상 경과: 웜 옐로우 음영
                    e.Item.BackColor = p.BrushRowOverdue.Color;
                    e.Item.ForeColor = p.OverdueText;
                    e.Item.Font = _regularFont;
                }
                else
                {
                    // 4. 그 외 기본 행
                    e.Item.BackColor = p.BrushRowDefault.Color;
                    e.Item.ForeColor = p.TextPrimary;
                    e.Item.Font = _regularFont;
                }
            };

            // 커스텀 렌더링
            OlvWorkLog.DrawColumnHeader += (s, e) =>
            {
                var p = CurrentPalette;
                e.Graphics.FillRectangle(p.BrushHeaderBg, e.Bounds);
                var align = (e.ColumnIndex == 0 || e.ColumnIndex == 1 || e.ColumnIndex == 2 || e.ColumnIndex == 4 || e.ColumnIndex == 5)
                    ? (TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter)
                    : (TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, e.Bounds, p.HeaderText, align);
            };

            OlvWorkLog.DrawItem += (s, e) => e.DrawBackground();

            OlvWorkLog.DrawSubItem += (s, e) =>
            {
                if (!(e.Item is OLVListItem olvItem) || !(olvItem.RowObject is WorkLogEntry entry))
                {
                    e.DrawDefault = true;
                    return;
                }

                var p = CurrentPalette;
                bool isSelected = e.Item.Selected;
                var g = e.Graphics;

                bool isDone = entry.Status == "DONE";
                bool isHigh = !isDone && entry.Priority == "HIGH";
                bool isOverdue = !isDone && !isHigh && (DateTime.Now.Date - entry.Date.Date).TotalDays >= 7;

                // 배경 칠하기 (3대 핵심 룰: DONE > 긴급 > 7일 경과 > 기본)
                Brush bgBrush;
                if (isSelected)
                {
                    if (isDone)
                        bgBrush = p.BrushSelectedDone;
                    else if (isHigh)
                        bgBrush = p.BrushSelectedHigh;
                    else if (isOverdue)
                        bgBrush = p.BrushSelectedOverdue;
                    else
                        bgBrush = p.BrushSelectedDefault;
                }
                else
                {
                    if (isDone)
                        bgBrush = p.BrushRowDone;
                    else if (isHigh)
                        bgBrush = p.BrushRowHigh;
                    else if (isOverdue)
                        bgBrush = p.BrushRowOverdue;
                    else
                        bgBrush = p.BrushRowDefault;
                }
                g.FillRectangle(bgBrush, e.Bounds);

                var col = OlvWorkLog.GetColumn(e.ColumnIndex);
                if (col == colStatus)
                {
                    // 상태 뱃지 렌더링
                    DrawStatusBadge(g, entry.Status, e.Bounds);
                }
                else if (col == colPriority)
                {
                    Color pColor = isDone ? p.DoneText :
                                   isHigh ? p.HighText :
                                   (entry.Priority == "LOW" ? p.TextMuted : p.TextSecondary);
                    TextRenderer.DrawText(g, colPriority.GetStringValue(entry), isHigh ? _boldFont : _regularFont, e.Bounds,
                        pColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
                else if (col == colNo)
                {
                    Color noColor = isDone ? p.DoneText :
                                    isHigh ? p.HighText :
                                    p.Accent;
                    TextRenderer.DrawText(g, $"#{entry.No}", isHigh ? _boldFont : _regularFont, e.Bounds,
                        noColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
                else if (col == colTitle)
                {
                    Color titleColor;
                    Font titleFont = (isSelected || isHigh) ? _boldFont : _regularFont;

                    if (isDone) titleColor = p.DoneText;
                    else if (isHigh) titleColor = p.HighText;
                    else if (isOverdue) titleColor = p.OverdueText;
                    else titleColor = p.TextPrimary;

                    TextRenderer.DrawText(g, entry.Title, titleFont, e.Bounds,
                        titleColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
                else if (col == colImages)
                {
                    if (entry.HasImage)
                    {
                        Color imgCol = isDone ? p.DoneText : p.ImageCountText;
                        TextRenderer.DrawText(g, $"📸{entry.ImagePaths.Count}", _regularFont, e.Bounds,
                            imgCol, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                    }
                }
                else if (col == colDate)
                {
                    Color dateColor;
                    Font dateFont = (isHigh || isOverdue) ? _boldFont : _regularFont;

                    if (isDone) dateColor = p.DoneText;
                    else if (isHigh) dateColor = p.HighText;
                    else if (isOverdue) dateColor = p.DateOverdueText;
                    else dateColor = p.TextSecondary;

                    string dtText = entry.Date.ToString("yyyy-MM-dd");
                    TextRenderer.DrawText(g, dtText, dateFont, e.Bounds,
                        dateColor, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
                else
                {
                    Color foreColor = isDone ? p.DoneText :
                                      isHigh ? p.HighText :
                                      isOverdue ? p.OverdueText : p.TextSecondary;
                    TextRenderer.DrawText(g, e.SubItem.Text, isHigh ? _boldFont : _regularFont, e.Bounds,
                        foreColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
            };
        }

        private void DrawStatusBadge(Graphics g, string status, Rectangle bounds)
        {
            var p = CurrentPalette;
            var badgeRect = new Rectangle(bounds.X + 4, bounds.Y + 5, bounds.Width - 8, bounds.Height - 10);
            Brush bg;
            Color textCol;

            switch (status)
            {
                case "ING..":
                    bg = p.BrushBadgeIng;
                    textCol = p.StatusIngText;
                    break;
                case "DONE":
                    bg = p.BrushBadgeDone;
                    textCol = p.StatusDoneText;
                    break;
                case "FIXED":
                    bg = p.BrushBadgeFixed;
                    textCol = p.StatusFixedText;
                    break;
                case "OPEN":
                default:
                    bg = p.BrushBadgeOpen;
                    textCol = p.StatusOpenText;
                    break;
            }

            g.FillRectangle(bg, badgeRect);
            using (var borderPen = new Pen(textCol, 1f))
            {
                g.DrawRectangle(borderPen, badgeRect);
            }
            TextRenderer.DrawText(g, status, _boldFont, badgeRect, textCol,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }

        private static GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void BadgeLabel_Paint(object sender, PaintEventArgs e)
        {
            if (!(sender is Label lbl)) return;

            var p = CurrentPalette;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_badgePath == null)
            {
                _badgePath = CreateRoundedRectPath(new Rectangle(0, 0, lbl.Width - 1, lbl.Height - 1), 4);
            }

            // 1. 테마 카드 배경
            g.FillPath(p.BrushBadgePastelBg, _badgePath);

            // 2. 부드러운 안티에일리어싱 테두리 (1.2px)
            g.DrawPath(p.PenBadgeBorder, _badgePath);

            // 3. 텍스트 중앙 렌더링
            TextRenderer.DrawText(g, lbl.Text, lbl.Font, new Rectangle(0, 0, lbl.Width, lbl.Height), p.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void pnlTitleWrapper_Paint(object sender, PaintEventArgs e)
        {
            if (_titleWrapperPath == null) return;
            var p = CurrentPalette;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 1. 입력창 배경
            g.FillPath(p.BrushTitleBoxBg, _titleWrapperPath);

            // 2. 포커스 / 호버 시 강조 테두리 전환
            var pen = txtTitle.Focused ? p.PenTitleBoxFocus : (_titleBoxHovered ? p.PenTitleBoxHover : p.PenTitleBoxNormal);
            g.DrawPath(pen, _titleWrapperPath);
        }

        private void pnlTitleWrapper_SizeChanged(object sender, EventArgs e)
        {
            _titleWrapperPath?.Dispose();
            if (pnlTitleWrapper.Width > 8 && pnlTitleWrapper.Height > 8)
            {
                _titleWrapperPath = CreateRoundedRectPath(new Rectangle(0, 0, pnlTitleWrapper.Width - 1, pnlTitleWrapper.Height - 1), 4);
            }
            else
            {
                _titleWrapperPath = null;
            }
            pnlTitleWrapper.Invalidate();
        }
    }
}
