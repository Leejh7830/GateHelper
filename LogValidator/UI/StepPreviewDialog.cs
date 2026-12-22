using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using BrightIdeasSoftware;
using GateHelper.LogValidator.Models;

namespace GateHelper.LogValidator.UI
{
    /// <summary>
    /// [4차 구조 분리] LogValidatorForm의 시나리오 스텝 읽기 전용 미리보기 팝업을 독립 관리합니다.
    /// </summary>
    public sealed class StepPreviewDialog
    {
        private readonly Dictionary<string, Form> _openPreviews = new Dictionary<string, Form>();

        public void Show(Form owner, ObjectListView referenceGrid, string scenarioName, List<ScenarioStepModel> steps)
        {
            if (owner == null || owner.IsDisposed || steps == null || steps.Count == 0) return;

            if (_openPreviews.TryGetValue(scenarioName, out var existing) && !existing.IsDisposed)
            {
                existing.BringToFront();
                return;
            }

            var popup = new Form
            {
                Text = $"Step Preview — {scenarioName}",
                Size = new Size(820, 480),
                StartPosition = FormStartPosition.Manual,
                FormBorderStyle = FormBorderStyle.SizableToolWindow,
                Font = new Font("Malgun Gothic", 9.5f),
                TopMost = true,
                BackColor = LogValidatorFixedTheme.CanvasBack,
                ForeColor = LogValidatorFixedTheme.TextPrimary
            };

            var olv = new ObjectListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                ShowGroups = false,
                Font = new Font("Malgun Gothic", 9.5f),
                BackColor = LogValidatorFixedTheme.SurfaceWhite,
                ForeColor = LogValidatorFixedTheme.TextPrimary,
                UseCustomSelectionColors = true,
                SelectedBackColor = LogValidatorFixedTheme.SelectionBack,
                SelectedForeColor = Color.Black
            };
            LogValidatorOlvGuard.AttachSafeToolTipFont(olv);

            var colStep = new OLVColumn("Step", "StepNo") { Width = 48, TextAlign = HorizontalAlignment.Center };
            var colEvent = new OLVColumn("Event Name", "EventName") { Width = 180 };
            var colPattern = new OLVColumn("Masking Pattern", "MaskingPattern") { Width = 300 };
            var colDir = new OLVColumn("Dir", "Direction") { Width = 55, TextAlign = HorizontalAlignment.Center };
            var colOpt = new OLVColumn("Opt", "IsOptional") { Width = 40, TextAlign = HorizontalAlignment.Center };
            var colTimeout = new OLVColumn("Timeout", "TimeoutSeconds") { Width = 62, TextAlign = HorizontalAlignment.Center };
            var colGroup = new OLVColumn("Group", "GroupId") { Width = 60, TextAlign = HorizontalAlignment.Center };

            colDir.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                if (st == null) return "";
                return st.Direction?.ToUpper() == "TX" ? "→" : "←";
            };
            colOpt.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                return (st != null && st.IsOptional) ? "O" : "";
            };
            colTimeout.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                return (st != null && st.TimeoutSeconds > 0) ? $"{st.TimeoutSeconds}s" : "";
            };
            colGroup.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                if (st == null || st.GroupId <= 0) return "";
                return $"{st.GroupType ?? "AND"} {st.GroupId}";
            };

            olv.AllColumns.AddRange(new[] { colStep, colEvent, colPattern, colDir, colOpt, colTimeout, colGroup });
            olv.RebuildColumns();

            var groupColors = new[]
            {
                Color.FromArgb(210, 235, 255),
                Color.FromArgb(210, 250, 210),
                Color.FromArgb(255, 238, 190),
                Color.FromArgb(255, 210, 235),
                Color.FromArgb(235, 210, 255)
            };

            olv.RowFormatter = row =>
            {
                var st = row.RowObject as ScenarioStepModel;
                if (st == null || st.GroupId <= 0)
                {
                    row.BackColor = olv.BackColor;
                    row.ForeColor = olv.ForeColor;
                    return;
                }
                row.BackColor = groupColors[(st.GroupId - 1) % groupColors.Length];
                row.ForeColor = Color.Black;
            };

            olv.SetObjects(steps);
            olv.BuildList(true);

            var btnClose = new Button
            {
                Text = "Close",
                Dock = DockStyle.Bottom,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                BackColor = LogValidatorFixedTheme.SecondaryButtonBack,
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold)
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => popup.Close();

            var lblCount = new Label
            {
                Text = $"Total {steps.Count} steps",
                Dock = DockStyle.Bottom,
                Height = 22,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 0, 0),
                ForeColor = Color.Gray,
                Font = new Font("Malgun Gothic", 8.5f)
            };

            popup.Controls.Add(olv);
            popup.Controls.Add(lblCount);
            popup.Controls.Add(btnClose);
            _openPreviews[scenarioName] = popup;
            popup.FormClosed += (s, e) =>
            {
                olv.Dispose();
                _openPreviews.Remove(scenarioName);
            };

            popup.Show(owner);
            popup.Location = new Point(
                owner.Left + (owner.Width - popup.Width) / 2,
                owner.Top + (owner.Height - popup.Height) / 2
            );
        }
    }
}
