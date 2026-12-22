using GateHelper.LogValidator;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.UI;
using MaterialSkin;
using MaterialSkin.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GateHelper.LogValidator
{
    public partial class LogValidatorMain : MaterialForm
    {
        // [단일 고정 라이트 프리셋] 메인 테마 매니저(MaterialSkinManager)에 등록하지 않고 독립 라이트 프리셋 유지
        private readonly LogValidatorToast _toast = new LogValidatorToast();

        public LogValidatorMain()
        {
            InitializeComponent();

            this.ResizeRedraw = true;
            this.FormClosing += LogValidatorMain_FormClosing;

            LogValidatorFixedTheme.StylePrimaryButton(btnOpenValidator);
            LogValidatorFixedTheme.StylePrimaryButton(btnOpenEditor);
            LogValidatorFixedTheme.StylePrimaryButton(btnSettings);
            LogValidatorFixedTheme.StyleSecondaryButton(btnClose);
            LogValidatorFixedTheme.Apply(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            LogValidatorFormBorder.Draw(this, e.Graphics);
        }

        private void LogValidatorMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            _toast.Dispose();
        }

        // 분석창 (LVForm) 호출
        private void btnOpenValidator_Click(object sender, EventArgs e)
        {
            // 이미 실행 중인 검증기 폼이 있는지 검사
            var existingValidator = Application.OpenForms.OfType<LogValidatorForm>().FirstOrDefault();
            if (existingValidator != null)
            {
                if (existingValidator.WindowState == FormWindowState.Minimized)
                    existingValidator.WindowState = FormWindowState.Normal;

                existingValidator.BringToFront();
                existingValidator.Focus();
                MessageBox.Show("Already running Log Validator. Please check the open window.",
                        "중복 실행 방지", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            new LogValidatorForm().Show();
        }

        // 시나리오 편집기 (LSForm) 호출
        private void btnOpenEditor_Click(object sender, EventArgs e)
        {
            // 이미 실행 중인 시나리오 편집기 폼이 있는지 검사
            var existingEditor = Application.OpenForms.OfType<LogScenarioForm>().FirstOrDefault();
            if (existingEditor != null)
            {
                if (existingEditor.WindowState == FormWindowState.Minimized)
                    existingEditor.WindowState = FormWindowState.Normal;

                existingEditor.BringToFront();
                existingEditor.Focus();
                MessageBox.Show("Already running Log Scenario Editor. Please check the open window.",
                        "중복 실행 방지", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            new LogScenarioForm().Show();
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            // 💡 [입출력 동기화 가드] 설정 창을 열기 직전, 디스크에서 최신 JSON 설정을 불러와 동기화합니다.
            LogValidatorConfigManager.Load();

            LogValidatorSettingForm settingForm = new LogValidatorSettingForm();
            if (settingForm.ShowDialog() == DialogResult.OK)
            {
                ShowToast("✓ Settings saved. (열린 검증기는 로그 재드롭 시 반영됩니다)", 3500);
            }
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void ShowToast(string message, int durationMs = 3000)
        {
            _toast.Show(this, message, durationMs);
        }
    }
}
