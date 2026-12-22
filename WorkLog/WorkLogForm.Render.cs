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

        /// <summary>
        /// 시안 A (노션/리니어 클린 도큐먼트 스타일) 우측 워크스페이스 레이아웃 구성
        /// </summary>
        private void InitPlanARightPanelLayout()
        {
            _tabFontActive = new Font("맑은 고딕", 9.5F, FontStyle.Bold);
            _tabFontNormal = new Font("맑은 고딕", 9.5F, FontStyle.Regular);

            splitMain.Panel2.SuspendLayout();
            splitDetail.SuspendLayout();
            splitDetail.Panel1.SuspendLayout();
            splitDetail.Panel2.SuspendLayout();

            // 우측 패널 전체 여백 확보 (노션/리니어 도큐먼트 캔버스 감성)
            splitMain.Panel2.Padding = new Padding(14, 8, 14, 10);

            // 1. 최상단 미니멀 메타 & 액션 바 (좌: #번호 + 실시간 자동저장 상태 / 우: 삭제 단독 배치)
            pnlDetailHeader.Height = 34;
            pnlDetailHeader.Padding = new Padding(0, 2, 0, 2);
            lblDetailNo.Location = new Point(0, 4);
            lblDetailNo.Size = new Size(58, 24);
            lblDetailNo.Font = new Font("Consolas", 10.5F, FontStyle.Bold);
            lblDetailNo.Cursor = Cursors.Hand;
            lblDetailNo.Click += lblDetailNo_Click;
            _toolTip.SetToolTip(lblDetailNo, "클릭하여 업무 번호(#No)를 직접 수정합니다.");

            _txtEditNo = new TextBox
            {
                Location = new Point(0, 4),
                Size = new Size(58, 24),
                Font = new Font("Consolas", 10.5F, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center,
                BorderStyle = BorderStyle.FixedSingle,
                MaxLength = 6,
                Visible = false
            };
            _txtEditNo.KeyPress += (s, ev) =>
            {
                if (!char.IsControl(ev.KeyChar) && !char.IsDigit(ev.KeyChar))
                    ev.Handled = true;
            };
            _txtEditNo.KeyDown += (s, ev) =>
            {
                if (ev.KeyCode == Keys.Enter)
                {
                    ev.Handled = true;
                    ev.SuppressKeyPress = true;
                    CommitEditEntryNo();
                }
                else if (ev.KeyCode == Keys.Escape)
                {
                    ev.Handled = true;
                    ev.SuppressKeyPress = true;
                    CancelEditEntryNo();
                }
            };
            _txtEditNo.Leave += (s, ev) => CommitEditEntryNo();
            pnlDetailHeader.Controls.Add(_txtEditNo);
            _txtEditNo.BringToFront();

            lblLastUpdated.Location = new Point(66, 9);
            btnSaveEntry.Visible = false;
            pnlDetailActions.Size = new Size(68, 30);
            btnDeleteEntry.Location = new Point(4, 2);
            btnDeleteEntry.Size = new Size(64, 26);
            btnDeleteEntry.Text = "삭제";

            // 2. 시원한 보더리스 대형 제목 영역 (📌 제목 박스 제거)
            lblTitleBadge.Visible = false;
            pnlTitleTag.Height = 44;
            pnlTitleTag.Padding = new Padding(0, 2, 0, 4);
            pnlTitleWrapper.Dock = DockStyle.Fill;
            pnlTitleWrapper.Padding = new Padding(2, 5, 2, 6);
            txtTitle.BorderStyle = BorderStyle.None;

            // 3. 속성 칩 바 (제목 바로 아래: 상태 칩 · 중요도 칩 · 기준 일시 · 우측 캡처 카운트)
            _pnlPropertyBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                Padding = new Padding(0, 4, 0, 4)
            };

            pnlDetailHeader.Controls.Remove(btnStatusToggle);
            pnlDetailHeader.Controls.Remove(btnPriorityToggle);
            pnlDetailHeader.Controls.Remove(dtpDate);
            pnlImageBar.Controls.Remove(lblImageTitle);

            btnStatusToggle.Location = new Point(0, 4);
            btnStatusToggle.Size = new Size(92, 26);
            btnPriorityToggle.Location = new Point(98, 4);
            btnPriorityToggle.Size = new Size(80, 26);
            dtpDate.Location = new Point(184, 5);
            dtpDate.Size = new Size(154, 23);

            lblImageTitle.AutoSize = false;
            lblImageTitle.TextAlign = ContentAlignment.MiddleRight;
            lblImageTitle.Size = new Size(110, 24);
            lblImageTitle.Location = new Point(_pnlPropertyBar.Width - 110, 5);
            lblImageTitle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblImageTitle.Font = new Font("맑은 고딕", 8.5F, FontStyle.Bold);

            _pnlPropertyBar.Controls.Add(btnStatusToggle);
            _pnlPropertyBar.Controls.Add(btnPriorityToggle);
            _pnlPropertyBar.Controls.Add(dtpDate);
            _pnlPropertyBar.Controls.Add(lblImageTitle);

            // splitMain.Panel2 Dock 순서 정렬 (Top: Header -> Title -> PropertyBar, Fill: splitDetail)
            splitMain.Panel2.Controls.Clear();
            splitMain.Panel2.Controls.Add(splitDetail);
            splitMain.Panel2.Controls.Add(_pnlPropertyBar);
            splitMain.Panel2.Controls.Add(pnlTitleTag);
            splitMain.Panel2.Controls.Add(pnlDetailHeader);

            // 4. 모던 언더라인 탭 에디터 (촌스러운 WinForms 기본 흰색 TabControl 완전 교체)
            tabDetail.Visible = false;
            tabContent.Controls.Remove(txtContent);
            tabMemo.Controls.Remove(txtMemo);

            _pnlModernTabs = new Panel
            {
                Dock = DockStyle.Top,
                Height = 34
            };
            _pnlModernTabs.Paint += (s, ev) =>
            {
                var p = CurrentPalette;
                ev.Graphics.DrawLine(p.PenTitleBoxNormal, 0, _pnlModernTabs.Height - 1, _pnlModernTabs.Width, _pnlModernTabs.Height - 1);
            };

            _btnTabContent = CreateModernTabButton("업무 본문", 0, 88, () => SwitchDetailTab(false));
            _btnTabMemo = CreateModernTabButton("후속 조치 / 메모", 94, 126, () => SwitchDetailTab(true));
            _pnlModernTabs.Controls.Add(_btnTabContent);
            _pnlModernTabs.Controls.Add(_btnTabMemo);

            _pnlEditorHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(4, 10, 4, 6)
            };
            txtContent.Dock = DockStyle.Fill;
            txtMemo.Dock = DockStyle.Fill;
            txtMemo.Visible = false;
            _pnlEditorHost.Controls.Add(txtContent);
            _pnlEditorHost.Controls.Add(txtMemo);

            splitDetail.Panel1.Controls.Add(_pnlEditorHost);
            splitDetail.Panel1.Controls.Add(_pnlModernTabs);
            splitDetail.SplitterWidth = 6;

            // 5. 세련된 스크린샷 고스트 툴바 (촌스러운 버튼/이모지 제거, 깔끔한 좌/우 정렬)
            pnlImageBar.Height = 34;
            pnlImageBar.Padding = new Padding(0, 4, 0, 4);
            pnlImageBar.Paint += (s, ev) =>
            {
                var p = CurrentPalette;
                ev.Graphics.DrawLine(p.PenTitleBoxNormal, 0, 0, pnlImageBar.Width, 0);
            };

            btnToggleText.Location = new Point(0, 4);
            btnToggleText.Size = new Size(84, 25);
            btnToggleText.FlatAppearance.BorderSize = 0;

            btnActualSize.Text = "1:1";
            btnActualSize.Size = new Size(40, 25);
            btnFitScreen.Text = "맞춤";
            btnFitScreen.Size = new Size(44, 25);
            btnPopout.Text = "↗ 팝아웃";
            btnPopout.Size = new Size(68, 25);
            btnCopyImage.Text = "복사";
            btnCopyImage.Size = new Size(44, 25);
            btnOpenExternal.Text = "원본";
            btnOpenExternal.Size = new Size(44, 25);
            btnDeleteImage.Text = "삭제";
            btnDeleteImage.Size = new Size(44, 25);
            btnPasteImage.Text = "+ 캡처";
            btnPasteImage.Size = new Size(64, 25);

            _flowImageActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };

            Button[] actionBtns = { btnActualSize, btnFitScreen, btnPopout, btnCopyImage, btnOpenExternal, btnDeleteImage, btnPasteImage };
            foreach (var b in actionBtns)
            {
                pnlImageBar.Controls.Remove(b);
                b.Margin = new Padding(3, 0, 0, 0);
                b.FlatAppearance.BorderSize = (b == btnPasteImage) ? 1 : 0;
                _flowImageActions.Controls.Add(b);
            }
            pnlImageBar.Controls.Add(_flowImageActions);

            splitDetail.Panel2.ResumeLayout(false);
            splitDetail.Panel1.ResumeLayout(false);
            splitDetail.ResumeLayout(false);
            splitMain.Panel2.ResumeLayout(false);

            SwitchDetailTab(false);
        }

        private Button CreateModernTabButton(string text, int x, int width, Action onClick)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, 0),
                Size = new Size(width, 33),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter,
                UseVisualStyleBackColor = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, e) => onClick();
            btn.Paint += (s, ev) =>
            {
                bool active = (btn == _btnTabContent && !_isMemoTabActive) || (btn == _btnTabMemo && _isMemoTabActive);
                if (active)
                {
                    var p = CurrentPalette;
                    ev.Graphics.FillRectangle(p.BrushAccent, 4, btn.Height - 2, btn.Width - 8, 2);
                }
            };
            return btn;
        }

        private void SwitchDetailTab(bool showMemo)
        {
            _isMemoTabActive = showMemo;
            txtContent.Visible = !showMemo;
            txtMemo.Visible = showMemo;
            UpdateModernTabStyles();
        }

        private void UpdateModernTabStyles()
        {
            if (_btnTabContent == null || _btnTabMemo == null) return;
            var p = CurrentPalette;
            _btnTabContent.BackColor = p.CanvasBg;
            _btnTabMemo.BackColor = p.CanvasBg;
            _btnTabContent.FlatAppearance.MouseOverBackColor = p.ToolbarBg;
            _btnTabMemo.FlatAppearance.MouseOverBackColor = p.ToolbarBg;
            _btnTabContent.ForeColor = !_isMemoTabActive ? p.TextPrimary : p.TextMuted;
            _btnTabMemo.ForeColor = _isMemoTabActive ? p.TextPrimary : p.TextMuted;
            _btnTabContent.Font = !_isMemoTabActive ? _tabFontActive : _tabFontNormal;
            _btnTabMemo.Font = _isMemoTabActive ? _tabFontActive : _tabFontNormal;
            _btnTabContent.Invalidate();
            _btnTabMemo.Invalidate();
        }

        private void pnlTitleWrapper_Paint(object sender, PaintEventArgs e)
        {
            var p = CurrentPalette;
            var g = e.Graphics;

            // 시안 A: 보더리스 도큐먼트 제목 + 하단 1px 구분선 (포커스 시 2px Accent 강조 밑줄)
            int y = pnlTitleWrapper.Height - 1;
            if (txtTitle.Focused)
            {
                g.FillRectangle(p.BrushAccent, 0, y - 1, pnlTitleWrapper.Width, 2);
            }
            else
            {
                var pen = _titleBoxHovered ? p.PenTitleBoxHover : p.PenTitleBoxNormal;
                g.DrawLine(pen, 0, y, pnlTitleWrapper.Width, y);
            }
        }

        private void pnlTitleWrapper_SizeChanged(object sender, EventArgs e)
        {
            pnlTitleWrapper.Invalidate();
        }
    }
}
