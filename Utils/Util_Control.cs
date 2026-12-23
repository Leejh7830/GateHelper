using MaterialSkin.Controls;
using OpenQA.Selenium;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using static GateHelper.Util_Element;


namespace GateHelper
{
    internal class Util_Control
    {

        public static void MoveFormToTop(Form form)
        {
            Thread.Sleep(500);
            form.TopMost = true;
            form.Activate();
            form.TopMost = false;
        }

        public static void MoveControl(Control control, int x, int y)
        {
            control.Location = new Point(x, y);
        }

        public static void MovePictureBoxIcons(Form form, PictureBox pictureBoxA, PictureBox pictureBoxB, PictureBox pictureBoxC, Control pictureBoxOption, Control btnLogValidator, Control txtQuickSearch, Control btnQuickConnect, Size formOriginalSize, bool isExpanded, Control btnDashboard = null, PictureBox pictureBoxLock = null)
        {
            int iconSpacing = 10;
            int xPos;
            int yPos;

            int formWidth = isExpanded ? form.ClientSize.Width : formOriginalSize.Width;
            int formHeight = isExpanded ? form.ClientSize.Height : formOriginalSize.Height;

            // 우측부터 릴리즈(C) ← 테마(B) ← 자물쇠(Lock) ← 확장(A) 순 배치
            xPos = formWidth - pictureBoxC.Width - iconSpacing;
            yPos = formHeight - pictureBoxC.Height - 10;
            pictureBoxC.Location = new Point(xPos, yPos);

            xPos -= pictureBoxB.Width + iconSpacing;
            pictureBoxB.Location = new Point(xPos, yPos);

            if (pictureBoxLock != null)
            {
                xPos -= pictureBoxLock.Width + iconSpacing;
                pictureBoxLock.Location = new Point(xPos, yPos);
            }

            xPos -= pictureBoxA.Width + iconSpacing;
            pictureBoxA.Location = new Point(xPos, yPos);

            pictureBoxOption.Location = new Point(pictureBoxB.Location.X + 10, pictureBoxB.Location.Y - pictureBoxOption.Height - iconSpacing);

            if (btnDashboard != null)
            {
                btnDashboard.Location = new Point(pictureBoxOption.Location.X - btnDashboard.Width - 6, pictureBoxOption.Location.Y);
            }

            Control leftPivot = btnDashboard ?? pictureBoxOption;
            if (btnLogValidator != null && btnLogValidator.Visible && btnLogValidator.Parent == form)
            {
                btnLogValidator.Location = new Point(leftPivot.Location.X - btnLogValidator.Width - iconSpacing, pictureBoxOption.Location.Y);
            }

            int quickY = pictureBoxOption.Location.Y - btnQuickConnect.Height - 8;
            btnQuickConnect.Location = new Point(pictureBoxOption.Location.X + pictureBoxOption.Width - btnQuickConnect.Width, quickY);
            txtQuickSearch.Location = new Point(btnQuickConnect.Location.X - txtQuickSearch.Width - iconSpacing, quickY + (btnQuickConnect.Height - txtQuickSearch.Height) / 2);
        }

        public static void FillSearchFields(IWebDriver driver, string serverName, string serverIP)
        {
            string[] fieldsToClear = {
                "//*[@id='id_IPADDR']",
                "//*[@id='id_DEVNAME']",
                "//*[@id='id_HOSTNAME']",
                "//*[@id='id_GNAME']",
                "//*[@id='id_ACCESS_AUTH_GROUP']"
            };

            foreach (var xpath in fieldsToClear)
            {
                SendKeysToElement(driver, xpath, "");
            }

            if (!string.IsNullOrEmpty(serverIP))
            {
                SendKeysToElement(driver, "//*[@id='id_IPADDR']", serverIP);
            }
            else if (!string.IsNullOrEmpty(serverName))
            {
                SendKeysToElement(driver, "//*[@id='id_DEVNAME']", serverName);
            }
        }

        public static void ToggleFormLayout(
            Form form,
            PictureBox arrowPicBox,
            PictureBox settingPicBox,
            PictureBox questionPicBox,
            Control BtnOption1,
            Control BtnLogValidator,
            Control TxtQuickSearch,
            Control BtnQuickConnect,
            Size formOriginalSize,
            Size formExtendedSize,
            Control tabSelector,
            Size tabSelectorOriginalSize,
            Control groupConnect,
            Size groupConnectOriginalSize,
            Size tabControlSize,
            ref bool changeArrow,
            Control btnDashboard = null,
            PictureBox lockPicBox = null)
        {
            if (changeArrow)
            {
                arrowPicBox.Image = Properties.Resources.arrow_left;
                form.Size = formExtendedSize;

                tabSelector.Size = new Size(tabControlSize.Width - 40, 30);
                groupConnect.Size = new Size(tabControlSize.Width - 10, tabControlSize.Height - 10);

                changeArrow = false;

                MovePictureBoxIcons(form, arrowPicBox, settingPicBox, questionPicBox, BtnOption1, BtnLogValidator, TxtQuickSearch, BtnQuickConnect, formOriginalSize, true, btnDashboard, lockPicBox);
            }
            else
            {
                arrowPicBox.Image = Properties.Resources.arrow_right;
                form.Size = formOriginalSize;
                tabSelector.Size = tabSelectorOriginalSize;
                groupConnect.Size = groupConnectOriginalSize;

                changeArrow = true;

                MovePictureBoxIcons(form, arrowPicBox, settingPicBox, questionPicBox, BtnOption1, BtnLogValidator, TxtQuickSearch, BtnQuickConnect, formOriginalSize, false, btnDashboard, lockPicBox);
            }
        }

        private static readonly Pen _presetNeonGlowPen = new Pen(Color.FromArgb(95, 0, 230, 118), 5f);
        private static readonly Pen _presetNeonCorePen = new Pen(Color.FromArgb(0, 230, 118), 2f);
        private static readonly Pen _presetDividerPen = new Pen(Color.FromArgb(110, 115, 125), 1f);
        private static Control _selectedPresetButton;
        private static int _presetDividerX = -1;

        public static void ConfigurePresetGroupDivider(Control parentContainer, int dividerX)
        {
            if (parentContainer == null) return;
            _presetDividerX = dividerX;
            parentContainer.Paint -= PresetContainer_Paint;
            parentContainer.Paint += PresetContainer_Paint;
            parentContainer.Invalidate();
        }

        public static void ApplyPresetSelection(Control btnA, Control btnB, bool isASelected, bool isBSelected)
        {
            _selectedPresetButton = isASelected ? btnA : (isBSelected ? btnB : null);

            ApplySinglePresetStyle(btnA, isASelected);
            ApplySinglePresetStyle(btnB, isBSelected);

            // MaterialButton은 OnPaint에서 base.OnPaint를 호출하지 않으므로 부모 컨테이너(GroupBox)에서 외부 네온 테두리를 그립니다.
            var parent = btnA?.Parent ?? btnB?.Parent;
            if (parent != null)
            {
                parent.Paint -= PresetContainer_Paint;
                parent.Paint += PresetContainer_Paint;
                parent.Invalidate();
            }
        }

        private static void ApplySinglePresetStyle(Control btn, bool isSelected)
        {
            if (btn == null) return;

            try
            {
                btn.Enabled = true;

                if (btn is MaterialButton mb)
                {
                    mb.Type = isSelected
                        ? MaterialButton.MaterialButtonType.Contained
                        : MaterialButton.MaterialButtonType.Outlined;
                    // 미선택 Outlined 버튼은 HighEmphasis=false(TextMediumEmphasisColor)로 설정하여
                    // 다크/포레스트/노드/앰버/라이트 전 테마에서 배경에 묻히지 않고 살짝 연한 색으로 선명히 표시
                    mb.HighEmphasis = isSelected;
                    mb.UseAccentColor = false;
                    mb.Invalidate();
                }
                else
                {
                    btn.BackColor = isSelected ? ColorTranslator.FromHtml("#2E7D32") : SystemColors.Control;
                    btn.ForeColor = isSelected ? Color.White : SystemColors.ControlText;
                }

                btn.Invalidate();
            }
            catch { }
        }

        private static void PresetContainer_Paint(object sender, PaintEventArgs e)
        {
            if (!(sender is Control container)) return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // 1. 프리셋 버튼과 계정 관리 버튼 사이 세로 구분선
            if (_presetDividerX > 0)
            {
                e.Graphics.DrawLine(_presetDividerPen, _presetDividerX, 22, _presetDividerX, container.Height - 15);
            }

            // 2. 선택된 프리셋 버튼 외곽 초록색 네온 글로우 테두리 (#00E676)
            if (_selectedPresetButton != null && _selectedPresetButton.Parent == container && _selectedPresetButton.Visible)
            {
                var r = _selectedPresetButton.Bounds;
                var glowRect = new Rectangle(r.X - 2, r.Y - 2, r.Width + 3, r.Height + 3);
                var coreRect = new Rectangle(r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);

                e.Graphics.DrawRectangle(_presetNeonGlowPen, glowRect);
                e.Graphics.DrawRectangle(_presetNeonCorePen, coreRect);
            }
        }
    }
}