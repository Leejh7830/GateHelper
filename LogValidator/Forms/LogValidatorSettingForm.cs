using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;
using GateHelper.LogValidator.Services;
using GateHelper.LogValidator.UI;
using MaterialSkin;
using MaterialSkin.Controls;

namespace GateHelper.LogValidator
{
    public partial class LogValidatorSettingForm : MaterialForm
    {
        private Label _lblPreview;
        private TextBox _txtIdleResetPatterns;
        private TextBox _txtInPatterns;
        private TextBox _txtOutPatterns;
        private TextBox _txtPortRoles;

        public LogValidatorSettingForm()
        {
            InitializeComponent();
            // [단일 고정 라이트 프리셋] 메인 테마 매니저에 등록하지 않고 독립 라이트 프리셋 유지
            this.ResizeRedraw = true;

            ConfigureSettingLayout();
            LogValidatorFixedTheme.Apply(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            LogValidatorFormBorder.Draw(this, e.Graphics);
        }

        /// <summary>
        /// [LV-9] 3개 설비 코드 입력창에 명확한 라벨·세로 스크롤·실시간 조합 미리보기를 구성합니다.
        /// </summary>
        private void ConfigureSettingLayout()
        {
            this.Text = "Log Validator — Equipment & Rule Settings";
            this.Sizable = false;
            this.ClientSize = new Size(516, 608);

            const int startX = 16;
            const int gap = 12;
            const int boxW = 152;
            const int fullW = boxW * 3 + gap * 2;
            const int labelY = 74;
            const int boxY = 98;
            const int boxH = 140;

            // [단일 고정 프리셋] 메인 테마와 무관하게 가독성이 보장되는 고정 라이트 팔레트 사용
            var headerFore = Color.FromArgb(35, 40, 50);
            var previewFore = Color.DimGray;
            var inputBack = Color.White;
            var inputFore = Color.FromArgb(30, 34, 42);

            var lblFactory = CreateColumnLabel("Factory Prefix (공장)", startX, labelY, boxW, headerFore);
            var lblZone = CreateColumnLabel("Line Zone (구역)", startX + (boxW + gap), labelY, boxW, headerFore);
            var lblEquip = CreateColumnLabel("Equipment Type (설비)", startX + (boxW + gap) * 2, labelY, boxW, headerFore);
            this.Controls.AddRange(new Control[] { lblFactory, lblZone, lblEquip });

            ConfigureBox(txtFactoryPrefixes, startX, boxY, boxW, boxH);
            ConfigureBox(txtLineZones, startX + (boxW + gap), boxY, boxW, boxH);
            ConfigureBox(txtEquipmentTypes, startX + (boxW + gap) * 2, boxY, boxW, boxH);

            _lblPreview = new Label
            {
                Location = new Point(startX, boxY + boxH + 8),
                Size = new Size(fullW, 38),
                Font = new Font("Malgun Gothic", 8.5f),
                ForeColor = previewFore,
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };
            this.Controls.Add(_lblPreview);

            // [Y1 & Y2] 설비 독립적 선언 기반 분석 규칙 영역 (유휴 리셋 · IN/OUT 패턴 · 포트 역할)
            int ruleRow1LabelY = 296;
            int ruleRow1BoxY = 318;
            int ruleRow1BoxH = 82;

            var lblIdle = CreateColumnLabel("Idle-Reset 패턴 (Y1)", startX, ruleRow1LabelY, boxW, headerFore);
            var lblInPat = CreateColumnLabel("IN 이벤트 패턴 (Y2)", startX + (boxW + gap), ruleRow1LabelY, boxW, headerFore);
            var lblOutPat = CreateColumnLabel("OUT 이벤트 패턴 (Y2)", startX + (boxW + gap) * 2, ruleRow1LabelY, boxW, headerFore);

            _txtIdleResetPatterns = CreateRuleTextBox(startX, ruleRow1BoxY, boxW, ruleRow1BoxH, inputBack, inputFore);
            _txtInPatterns = CreateRuleTextBox(startX + (boxW + gap), ruleRow1BoxY, boxW, ruleRow1BoxH, inputBack, inputFore);
            _txtOutPatterns = CreateRuleTextBox(startX + (boxW + gap) * 2, ruleRow1BoxY, boxW, ruleRow1BoxH, inputBack, inputFore);

            int ruleRow2LabelY = 412;
            int ruleRow2BoxY = 434;
            int ruleRow2BoxH = 104;
            var lblPortRoles = CreateColumnLabel("포트 역할 선언 (Y2) — 형식: Unit패턴=InOnly | OutOnly | Bidirectional[,용량]", startX, ruleRow2LabelY, fullW, headerFore);
            _txtPortRoles = CreateRuleTextBox(startX, ruleRow2BoxY, fullW, ruleRow2BoxH, inputBack, inputFore);

            this.Controls.AddRange(new Control[]
            {
                lblIdle, lblInPat, lblOutPat,
                _txtIdleResetPatterns, _txtInPatterns, _txtOutPatterns,
                lblPortRoles, _txtPortRoles
            });

            // [하단 버튼 UI 정리] 프리셋 채우기(좌) · Save/Cancel(우) 높이·정렬·폭 완전 통일
            int bottomBtnY = 552;
            const int bottomBtnH = 36;

            var btnFillPreset = new Button
            {
                Text = "STO 프리셋 채우기",
                Location = new Point(startX, bottomBtnY),
                Size = new Size(152, bottomBtnH),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(46, 125, 90),
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold)
            };
            btnFillPreset.FlatAppearance.BorderSize = 0;
            btnFillPreset.Click += (s, e) => FillPresetRulesIntoInputs("STO");
            this.Controls.Add(btnFillPreset);

            // 디자이너 MaterialButton 숨기고 고정 프리셋 플랫 버튼으로 통일(AutoSize 겹침·다크테마 깨짐 원천 차단)
            btnSave.Visible = false;
            btnCancel.Visible = false;

            var btnSaveFlat = new Button
            {
                Text = "✓ Save",
                Location = new Point(startX + fullW - 180, bottomBtnY),
                Size = new Size(86, bottomBtnH),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(55, 90, 160),
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold)
            };
            btnSaveFlat.FlatAppearance.BorderSize = 0;
            btnSaveFlat.Click += btnSave_Click;

            var btnCancelFlat = new Button
            {
                Text = "✕ Cancel",
                Location = new Point(startX + fullW - 86, bottomBtnY),
                Size = new Size(86, bottomBtnH),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(110, 118, 130),
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold)
            };
            btnCancelFlat.FlatAppearance.BorderSize = 0;
            btnCancelFlat.Click += btnCancel_Click;

            this.Controls.Add(btnSaveFlat);
            this.Controls.Add(btnCancelFlat);

            txtFactoryPrefixes.TextChanged += (s, e) => UpdatePreview();
            txtLineZones.TextChanged += (s, e) => UpdatePreview();
            txtEquipmentTypes.TextChanged += (s, e) => UpdatePreview();
        }

        private static Label CreateColumnLabel(string text, int x, int y, int width, Color foreColor)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 20),
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                ForeColor = foreColor,
                AutoSize = false
            };
        }

        private static void ConfigureBox(TextBox box, int x, int y, int w, int h)
        {
            box.Location = new Point(x, y);
            box.Size = new Size(w, h);
            box.Multiline = true;
            box.AcceptsReturn = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = LogValidatorFixedTheme.SurfaceWhite;
            box.ForeColor = LogValidatorFixedTheme.TextPrimary;
            box.Font = new Font("Consolas", 9f);
        }

        private static TextBox CreateRuleTextBox(int x, int y, int w, int h, Color backColor, Color foreColor)
        {
            return new TextBox
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f),
                BackColor = backColor,
                ForeColor = foreColor,
                AcceptsReturn = true
            };
        }

        private void UpdatePreview()
        {
            if (_lblPreview == null) return;
            var temp = new LogValidatorConfig
            {
                FactoryPrefixes = TextToCleanList(txtFactoryPrefixes.Text),
                LineZones = TextToCleanList(txtLineZones.Text),
                EquipmentTypes = TextToCleanList(txtEquipmentTypes.Text)
            };
            var combined = temp.CombinedEquipmentList;
            if (combined.Count == 0)
            {
                _lblPreview.Text = "생성 조합 (0개): 비어 있으면 기본 패턴(J1[EAFP]STO/OHS/CNV)이 사용됩니다.";
                return;
            }

            string sample = string.Join(", ", combined.Take(10));
            if (combined.Count > 10) sample += $" ... 외 {combined.Count - 10}개";
            _lblPreview.Text = $"생성 조합 ({combined.Count}개): {sample}";
        }

        private void LogValidatorSettingForm_Load(object sender, EventArgs e)
        {
            LogValidatorConfigManager.Load();
            var config = LogValidatorConfigManager.Current;

            txtFactoryPrefixes.Text = string.Join(Environment.NewLine, config.FactoryPrefixes);
            txtLineZones.Text = string.Join(Environment.NewLine, config.LineZones);
            txtEquipmentTypes.Text = string.Join(Environment.NewLine, config.EquipmentTypes);
            UpdatePreview();

            LogValidatorRuleConfigManager.Load();
            var rules = LogValidatorRuleConfigManager.Current;
            _txtIdleResetPatterns.Text = string.Join(Environment.NewLine, rules.IdleResetPatterns ?? new List<string>());
            _txtInPatterns.Text = string.Join(Environment.NewLine, rules.InEventPatterns ?? new List<string>());
            _txtOutPatterns.Text = string.Join(Environment.NewLine, rules.OutEventPatterns ?? new List<string>());
            _txtPortRoles.Text = FormatPortRoleLines(rules.PortRoles);
        }

        private void FillPresetRulesIntoInputs(string presetId)
        {
            var manifest = new PresetPackService().LoadManifest(presetId);
            if (manifest == null || manifest.Rules == null) return;

            var currentDraft = new LogValidatorRuleConfig
            {
                IdleResetPatterns = TextToPatternLines(_txtIdleResetPatterns.Text),
                InEventPatterns = TextToPatternLines(_txtInPatterns.Text),
                OutEventPatterns = TextToPatternLines(_txtOutPatterns.Text),
                PortRoles = ParsePortRoleLines(_txtPortRoles.Text, out _)
            };
            bool hasExisting = PresetPackService.HasCustomRules(currentDraft);
            if (hasExisting)
            {
                var dr = MessageBox.Show(
                    "현재 입력된 IN/OUT 패턴 및 포트 역할 내용을 프리셋 값으로 덮어쓰시겠습니까?",
                    "프리셋 채우기",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
            }

            _txtIdleResetPatterns.Text = string.Join(Environment.NewLine, manifest.Rules.IdleResetPatterns ?? new List<string>());
            _txtInPatterns.Text = string.Join(Environment.NewLine, manifest.Rules.InEventPatterns ?? new List<string>());
            _txtOutPatterns.Text = string.Join(Environment.NewLine, manifest.Rules.OutEventPatterns ?? new List<string>());
            _txtPortRoles.Text = FormatPortRoleLines(manifest.Rules.PortRoles);
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            // [Z2] 포트 역할 오타를 조용히 버리지 않고 사용자에게 즉시 알림
            var parsedPortRoles = ParsePortRoleLines(_txtPortRoles.Text, out var invalidLines);
            if (invalidLines.Count > 0)
            {
                var dr = MessageBox.Show(
                    "포트 역할 선언 중 형식이 올바르지 않은 줄이 있습니다:\n\n" +
                    string.Join("\n", invalidLines.Take(5)) +
                    "\n\n올바른 형식: Unit패턴=InOnly | OutOnly | Bidirectional[,용량]\n" +
                    "이 줄들을 제외하고 저장하시겠습니까? (아니오를 누르면 수정할 수 있습니다)",
                    "포트 역할 형식 경고",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes) return;
            }

            var config = LogValidatorConfigManager.Current;
            config.FactoryPrefixes = TextToCleanList(txtFactoryPrefixes.Text);
            config.LineZones = TextToCleanList(txtLineZones.Text);
            config.EquipmentTypes = TextToCleanList(txtEquipmentTypes.Text);
            LogValidatorConfigManager.Save();

            var rules = LogValidatorRuleConfigManager.Current;
            rules.IdleResetPatterns = TextToPatternLines(_txtIdleResetPatterns.Text);
            rules.InEventPatterns = TextToPatternLines(_txtInPatterns.Text);
            rules.OutEventPatterns = TextToPatternLines(_txtOutPatterns.Text);
            rules.PortRoles = parsedPortRoles;
            LogValidatorRuleConfigManager.Save();

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private static List<string> TextToPatternLines(string rawText)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(rawText)) return list;
            foreach (var line in rawText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed) && !list.Contains(trimmed))
                    list.Add(trimmed);
            }
            return list;
        }

        private static string FormatPortRoleLines(List<PortRoleRule> rules)
        {
            if (rules == null || rules.Count == 0) return string.Empty;
            var lines = new List<string>();
            foreach (var r in rules)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.UnitIdPattern) || r.Role == PortRole.Unassigned) continue;
                string cap = r.SlotCapacity > 0 ? $",{r.SlotCapacity}" : "";
                lines.Add($"{r.UnitIdPattern}={r.Role}{cap}");
            }
            return string.Join(Environment.NewLine, lines);
        }

        private static List<PortRoleRule> ParsePortRoleLines(string rawText, out List<string> invalidLines)
        {
            var list = new List<PortRoleRule>();
            invalidLines = new List<string>();
            if (string.IsNullOrWhiteSpace(rawText)) return list;

            foreach (var rawLine in rawText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

                int eqIdx = line.IndexOf('=');
                if (eqIdx <= 0 || eqIdx >= line.Length - 1)
                {
                    invalidLines.Add(line);
                    continue;
                }

                string unitPat = line.Substring(0, eqIdx).Trim();
                string rhs = line.Substring(eqIdx + 1).Trim();
                string[] rhsParts = rhs.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (rhsParts.Length == 0)
                {
                    invalidLines.Add(line);
                    continue;
                }

                if (Enum.TryParse(rhsParts[0].Trim(), ignoreCase: true, out PortRole role) && role != PortRole.Unassigned)
                {
                    int cap = 0;
                    if (rhsParts.Length >= 2 && !int.TryParse(rhsParts[1].Trim(), out cap))
                    {
                        invalidLines.Add(line);
                        continue;
                    }

                    list.Add(new PortRoleRule
                    {
                        UnitIdPattern = unitPat,
                        Role = role,
                        SlotCapacity = Math.Max(0, cap)
                    });
                }
                else
                {
                    invalidLines.Add(line);
                }
            }
            return list;
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }

        private List<string> TextToCleanList(string rawText)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(rawText)) return list;

            string[] tokens = rawText.Split(new[] { "\r\n", "\r", "\n", "," }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var token in tokens)
            {
                string clean = token.Trim().ToUpper();
                if (!string.IsNullOrEmpty(clean) && !list.Contains(clean))
                {
                    list.Add(clean);
                }
            }
            return list;
        }
    }
}
