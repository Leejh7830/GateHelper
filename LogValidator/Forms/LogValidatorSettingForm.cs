using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;
using MaterialSkin;
using MaterialSkin.Controls;

namespace GateHelper.LogValidator
{
    public partial class LogValidatorSettingForm : MaterialForm
    {
        private readonly MaterialSkinManager _skinManager = MaterialSkinManager.Instance;
        private Label _lblPreview;

        public LogValidatorSettingForm()
        {
            InitializeComponent();
            _skinManager.AddFormToManage(this);
            this.FormClosing += (s, e) => _skinManager?.RemoveFormToManage(this);

            ConfigureSettingLayout();
        }

        /// <summary>
        /// [LV-9] 3개 설비 코드 입력창에 명확한 라벨·세로 스크롤·실시간 조합 미리보기를 구성합니다.
        /// </summary>
        private void ConfigureSettingLayout()
        {
            this.Text = "Log Validator — Equipment Settings";
            this.Sizable = false;

            const int startX = 16;
            const int gap = 12;
            const int boxW = 152;
            const int labelY = 74;
            const int boxY = 98;
            const int boxH = 148;

            bool isDark = _skinManager.Theme == MaterialSkinManager.Themes.DARK;
            var headerFore = isDark ? Color.FromArgb(230, 235, 240) : Color.FromArgb(35, 35, 35);
            var previewFore = isDark ? Color.FromArgb(170, 178, 188) : Color.DimGray;

            var lblFactory = CreateColumnLabel("Factory Prefix (공장)", startX, labelY, boxW, headerFore);
            var lblZone = CreateColumnLabel("Line Zone (구역)", startX + (boxW + gap), labelY, boxW, headerFore);
            var lblEquip = CreateColumnLabel("Equipment Type (설비)", startX + (boxW + gap) * 2, labelY, boxW, headerFore);
            this.Controls.AddRange(new Control[] { lblFactory, lblZone, lblEquip });

            ConfigureBox(txtFactoryPrefixes, startX, boxY, boxW, boxH);
            ConfigureBox(txtLineZones, startX + (boxW + gap), boxY, boxW, boxH);
            ConfigureBox(txtEquipmentTypes, startX + (boxW + gap) * 2, boxY, boxW, boxH);

            _lblPreview = new Label
            {
                Location = new Point(startX, boxY + boxH + 10),
                Size = new Size(boxW * 3 + gap * 2, 42),
                Font = new Font("Malgun Gothic", 8.5f),
                ForeColor = previewFore,
                AutoEllipsis = true
            };
            this.Controls.Add(_lblPreview);

            btnSave.Location = new Point(332, 316);
            btnSave.Size = new Size(78, 36);
            btnSave.Text = "✓ Save";

            btnCancel.Location = new Point(418, 316);
            btnCancel.Size = new Size(82, 36);
            btnCancel.Text = "✕ Cancel";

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

        private static void ConfigureBox(MaterialMultiLineTextBox2 box, int x, int y, int w, int h)
        {
            box.Location = new Point(x, y);
            box.Size = new Size(w, h);
            box.ScrollBars = ScrollBars.Vertical;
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
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            var config = LogValidatorConfigManager.Current;
            config.FactoryPrefixes = TextToCleanList(txtFactoryPrefixes.Text);
            config.LineZones = TextToCleanList(txtLineZones.Text);
            config.EquipmentTypes = TextToCleanList(txtEquipmentTypes.Text);

            LogValidatorConfigManager.Save();
            this.DialogResult = DialogResult.OK;
            this.Close();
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
