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
            OlvWorkLog.UseExplorerTheme = false;
            OlvWorkLog.UseTranslucentSelection = false;
            OlvWorkLog.UseCustomSelectionColors = false;
            OlvWorkLog.HeaderUsesThemes = false;
            OlvWorkLog.ShowItemToolTips = false;
            OlvWorkLog.RowHeight = 32;

            colNo.AspectGetter = row => $"#{((WorkLogEntry)row).No}";
            colNo.Width = 48;
            colStatus.Width = 68;

            colPriority.AspectGetter = row =>
            {
                var entry = (WorkLogEntry)row;
                switch (entry.Priority)
                {
                    case "HIGH": return "★긴급";
                    case "LOW": return "낮음";
                    default: return "보통";
                }
            };
            colPriority.Width = 62;

            colTitle.FillsFreeSpace = true;
            colTitle.MinimumWidth = 120;
            colTitle.Width = 220;

            colImages.AspectGetter = row =>
            {
                var entry = (WorkLogEntry)row;
                return entry.HasImage ? $"[{entry.ImagePaths.Count}]" : "";
            };
            colImages.Width = 38;

            colDate.AspectToStringFormat = "{0:yyyy-MM-dd}";
            colDate.Width = 104;
            colDate.TextAlign = HorizontalAlignment.Center;

            // ObjectListView 정석 커스텀 셀 렌더러 (포커스 유무와 무관하게 3대 색상 룰·상태 뱃지·선택 바 100% 렌더링)
            OlvWorkLog.DefaultRenderer = new WorkLogCellRenderer(this);

            // 행 포맷터 (비-OwnerDraw 폴백 및 데이터 상태 동기화용)
            OlvWorkLog.FormatRow += (s, e) =>
            {
                if (!(e.Model is WorkLogEntry entry)) return;

                var p = CurrentPalette;
                bool isDone = entry.Status == "DONE";
                bool isHigh = !isDone && entry.Priority == "HIGH";
                bool isOverdue = !isDone && !isHigh && (DateTime.Now.Date - entry.Date.Date).TotalDays >= 7;

                if (isDone)
                {
                    e.Item.BackColor = p.BrushRowDone.Color;
                    e.Item.ForeColor = p.DoneText;
                    e.Item.Font = _regularFont;
                }
                else if (isHigh)
                {
                    e.Item.BackColor = p.BrushRowHigh.Color;
                    e.Item.ForeColor = p.HighText;
                    e.Item.Font = _boldFont;
                }
                else if (isOverdue)
                {
                    e.Item.BackColor = p.BrushRowOverdue.Color;
                    e.Item.ForeColor = p.OverdueText;
                    e.Item.Font = _regularFont;
                }
                else
                {
                    e.Item.BackColor = p.BrushRowDefault.Color;
                    e.Item.ForeColor = p.TextPrimary;
                    e.Item.Font = _regularFont;
                }
            };

            // 커스텀 컬럼 헤더 렌더링
            OlvWorkLog.DrawColumnHeader += (s, e) =>
            {
                var p = CurrentPalette;
                e.Graphics.FillRectangle(p.BrushHeaderBg, e.Bounds);
                var align = (e.ColumnIndex == 0 || e.ColumnIndex == 1 || e.ColumnIndex == 2 || e.ColumnIndex == 4 || e.ColumnIndex == 5)
                    ? (TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter)
                    : (TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, e.Bounds, p.HeaderText, align);
            };
        }

        private static readonly StringFormat _sfCenter = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };

        private static readonly StringFormat _sfLeftEllipsis = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };

        private sealed class WorkLogCellRenderer : BaseRenderer
        {
            private readonly WorkLogForm _owner;

            public WorkLogCellRenderer(WorkLogForm owner)
            {
                _owner = owner;
            }

            public override void Render(Graphics g, Rectangle r)
            {
                if (!(this.RowObject is WorkLogEntry entry))
                {
                    base.Render(g, r);
                    return;
                }

                var p = CurrentPalette;
                bool isSelected = this.ListItem != null && this.ListItem.Selected;
                bool isDone = entry.Status == "DONE";
                bool isHigh = !isDone && entry.Priority == "HIGH";
                bool isOverdue = !isDone && !isHigh && (DateTime.Now.Date - entry.Date.Date).TotalDays >= 7;

                // 1. 배경 칠하기 (포커스 유무와 관계없이 Windows 기본 회색/파랑 덮어쓰기 원천 차단)
                Brush bgBrush;
                if (isSelected)
                {
                    if (isDone) bgBrush = p.BrushSelectedDone;
                    else if (isHigh) bgBrush = p.BrushSelectedHigh;
                    else if (isOverdue) bgBrush = p.BrushSelectedOverdue;
                    else bgBrush = p.BrushSelectedDefault;
                }
                else
                {
                    if (isDone) bgBrush = p.BrushRowDone;
                    else if (isHigh) bgBrush = p.BrushRowHigh;
                    else if (isOverdue) bgBrush = p.BrushRowOverdue;
                    else bgBrush = p.BrushRowDefault;
                }
                g.FillRectangle(bgBrush, r);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                var col = this.Column;
                var regFont = _owner._regularFont ?? _owner.OlvWorkLog.Font;
                var boldFont = _owner._boldFont ?? regFont;

                // 선택된 행의 첫 번째 컬럼 좌측에 3px 선택 인디케이터 바 표시
                if (isSelected && col == _owner.colNo)
                {
                    Brush barBrush = isHigh ? p.BrushHighText : p.BrushAccent;
                    g.FillRectangle(barBrush, r.X, r.Y, 3, r.Height);
                }

                // 2. 컬럼별 셀 콘텐츠 렌더링 (BaseRenderer의 BufferedGraphics/Transform과 100% 호환되는 GDI+ DrawString 사용)
                if (col == _owner.colStatus)
                {
                    _owner.DrawStatusBadge(g, entry.Status, r);
                }
                else if (col == _owner.colPriority)
                {
                    Brush pBrush = isDone ? p.BrushDoneText :
                                   isHigh ? p.BrushHighText :
                                   (entry.Priority == "LOW" ? p.BrushTextMuted : p.BrushTextSecondary);
                    string pText = entry.Priority == "HIGH" ? "★긴급" : (entry.Priority == "LOW" ? "낮음" : "보통");
                    g.DrawString(pText, isHigh ? boldFont : regFont, pBrush, r, _sfCenter);
                }
                else if (col == _owner.colNo)
                {
                    Brush noBrush = isDone ? p.BrushDoneText :
                                    isHigh ? p.BrushHighText :
                                    p.BrushAccent;
                    g.DrawString($"#{entry.No}", isHigh ? boldFont : regFont, noBrush, r, _sfCenter);
                }
                else if (col == _owner.colTitle)
                {
                    Brush titleBrush;
                    Font titleFont = (isSelected || isHigh) ? boldFont : regFont;

                    if (isDone) titleBrush = p.BrushDoneText;
                    else if (isHigh) titleBrush = p.BrushHighText;
                    else if (isOverdue) titleBrush = p.BrushOverdueText;
                    else titleBrush = p.BrushTextPrimary;

                    var titleRect = new RectangleF(r.X + 4, r.Y, Math.Max(0, r.Width - 6), r.Height);
                    g.DrawString(entry.Title ?? "", titleFont, titleBrush, titleRect, _sfLeftEllipsis);
                }
                else if (col == _owner.colImages)
                {
                    if (entry.HasImage)
                    {
                        Brush imgBrush = isDone ? p.BrushDoneText : p.BrushImageCountText;
                        g.DrawString($"[{entry.ImagePaths.Count}]", boldFont, imgBrush, r, _sfCenter);
                    }
                }
                else if (col == _owner.colDate)
                {
                    Brush dateBrush;
                    Font dateFont = (isHigh || isOverdue) ? boldFont : regFont;

                    if (isDone) dateBrush = p.BrushDoneText;
                    else if (isHigh) dateBrush = p.BrushHighText;
                    else if (isOverdue) dateBrush = p.BrushDateOverdueText;
                    else dateBrush = p.BrushTextSecondary;

                    string dtText = entry.Date.ToString("yyyy-MM-dd");
                    g.DrawString(dtText, dateFont, dateBrush, r, _sfCenter);
                }
                else
                {
                    Brush foreBrush = isDone ? p.BrushDoneText :
                                      isHigh ? p.BrushHighText :
                                      isOverdue ? p.BrushOverdueText : p.BrushTextSecondary;
                    g.DrawString(this.GetText() ?? "", isHigh ? boldFont : regFont, foreBrush, r, _sfLeftEllipsis);
                }
            }
        }

        private void DrawStatusBadge(Graphics g, string status, Rectangle bounds)
        {
            var p = CurrentPalette;
            var badgeRect = new Rectangle(bounds.X + 4, bounds.Y + 5, Math.Max(10, bounds.Width - 8), Math.Max(10, bounds.Height - 10));
            Brush bg;
            Pen borderPen;
            Brush textBrush;

            switch (status)
            {
                case "ING..":
                    bg = p.BrushBadgeIng;
                    borderPen = p.PenStatusIng;
                    textBrush = p.BrushStatusIngText;
                    break;
                case "DONE":
                    bg = p.BrushBadgeDone;
                    borderPen = p.PenStatusDone;
                    textBrush = p.BrushStatusDoneText;
                    break;
                case "FIXED":
                    bg = p.BrushBadgeFixed;
                    borderPen = p.PenStatusFixed;
                    textBrush = p.BrushStatusFixedText;
                    break;
                case "OPEN":
                default:
                    bg = p.BrushBadgeOpen;
                    borderPen = p.PenStatusOpen;
                    textBrush = p.BrushStatusOpenText;
                    break;
            }

            g.FillRectangle(bg, badgeRect);
            g.DrawRectangle(borderPen, badgeRect);
            g.DrawString(status, _boldFont ?? OlvWorkLog.Font, textBrush, badgeRect, _sfCenter);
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
