using MaterialSkin;
using MaterialSkin.Controls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using static GateHelper.LogManager;

namespace GateHelper
{
    public partial class OptionForm : MaterialForm
    {
        private readonly MaterialSkinManager materialSkinManager;

        // ⭐ 외부로 노출할 속성: MainUI가 이 속성을 통해 변경된 설정을 가져갑니다.
        public AppSettings AppSettings { get; private set; }
        public bool IsDarkModeEnabled { get; private set; }

        // UI 보조 요소
        private MaterialLabel _descriptionLabel;
        private Dictionary<Control, string> _descriptions;
        private QuickConnectTwoLineOverlay _mappingTwoLineOverlay;
        private static readonly Pen DarkBorderPen = new Pen(Color.FromArgb(110, 130, 155), 2f);
        private static readonly Pen LightBorderPen = new Pen(Color.FromArgb(120, 135, 155), 2f);
        private static readonly Pen DarkGroupPen = new Pen(Color.FromArgb(88, 102, 120), 1f);
        private static readonly Pen LightGroupPen = new Pen(Color.FromArgb(190, 198, 210), 1f);
        private static readonly Font KeyCapFont = new Font("맑은 고딕", 8.5f, FontStyle.Bold);
        private bool _keyCapFontGuardAttached;

        // [세션 한정 숨김 해금] 비활성화된 옵션 컨트롤을 10초 내 5회 클릭 시 현재 실행 세션 동안만 무음 활성화
        private static readonly HashSet<string> _sessionUnlockedControls = new HashSet<string>();
        private readonly Dictionary<string, Queue<DateTime>> _unlockClickHistory = new Dictionary<string, Queue<DateTime>>();
        private DisabledOptionUnlockFilter _unlockMessageFilter;
        private const int UnlockRequiredClicks = 5;
        private const double UnlockWindowSeconds = 10.0;

        // ⭐ AppSettings 객체와 isDarkMode 상태를 인자로 받는 새로운 생성자
        public OptionForm(AppSettings appSettings, bool isDarkMode)
        {
            InitializeComponent();

            this.AppSettings = appSettings;
            this.IsDarkModeEnabled = isDarkMode;
            this.Sizable = false; // MaterialForm 테두리 드래그 크기 조절 방지 (고정 다이얼로그)

            materialSkinManager = MaterialSkinManager.Instance;
            materialSkinManager.AddFormToManage(this);
            materialSkinManager.Theme = isDarkMode ?
                                        MaterialSkinManager.Themes.DARK :
                                        MaterialSkinManager.Themes.LIGHT;

            InitializeTooltipsAndDescription();

            // 폼 레벨 마우스 이벤트: disabled 컨트롤은 자신이 마우스 이벤트를 받지 않으므로 폼에서 검사
            this.MouseMove += OptionForm_MouseMove;
            this.MouseLeave += (s, e) =>
            {
                if (_descriptionLabel != null) _descriptionLabel.Text = string.Empty;
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var pen = IsDarkModeEnabled ? DarkBorderPen : LightBorderPen;
            e.Graphics.DrawRectangle(pen, 1, 1, this.Width - 2, this.Height - 2);

            // RDP 배너 + 전역 단축키 2개(총 3개) 옵션을 깔끔한 테두리 박스로 묶어 시각적 구분
            var groupPen = IsDarkModeEnabled ? DarkGroupPen : LightGroupPen;
            var groupRect = new Rectangle(11, 314, this.ClientSize.Width - 22, 98);
            e.Graphics.DrawRectangle(groupPen, groupRect);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            RemoveUnlockMessageFilter();
            _mappingTwoLineOverlay?.Dispose();
            _mappingTwoLineOverlay = null;
            materialSkinManager?.RemoveFormToManage(this);
            base.OnFormClosing(e);
        }


        // 옵션설명라벨
        private void InitializeTooltipsAndDescription()
        {
            _descriptions = new Dictionary<Control, string>
            {
                { CBox_RemoveDuplicate, "서버 목록에서 중복 항목을 자동으로 제거합니다." },
                { CBox_ServerClickConnect, "목록의 서버를 더블클릭하면 바로 접속됩니다." },
                { CBox_TestMode, "실제 접속 없이 테스트 모드로 동작합니다." },
                { CBox_AutoLogin, "Config 계정으로 자동 로그인하며,\n메일 인증번호(OTP)를 자동 입력합니다." },
                { CBox_SaveOption, "현재 설정된 옵션을 저장하여\n다음 실행 시 그대로 적용됩니다." },
                { CBox_EncryptCredentialsOnStart, "시작 시 설정 파일의 비밀번호를\n자동으로 암호화합니다." },
                { BtnOpenMappingConfig, "서버 매핑 마스터 엑셀 설정 파일을 엽니다." },
                { BtnGeminiApiKey, "Gemini AI API Key를 등록 및 관리합니다." },
                { CBox_AutoPreloadAiTrend, "시작 시 AI 데일리 브리핑을\n백그라운드에서 미리 분석합니다." },
                { CBox_EnablePerfProfiling, "서버 접속 속도 향상을 위한 테스트기능입니다.\n(문제 발생 시 해제하면 기존 방식으로 동작)" },
                { CBox_ShowRdpServerBanner, "활성화된 원격 데스크톱(RDP) 창 상단에\n클릭 통과 반투명 서버명 배너를 표시합니다." },
                { BtnRdpBannerSettings, "RDP 서버명 배너의 색상·크기·투명도를\n실시간 미리보기로 설정합니다." },
                { CBox_EnableRdpSwitcherHotkey, "단축키로 실행 중인 RDP 창 목록을 띄워\n클릭으로 바로 전환합니다." },
                { LblRdpSwitcherKey, "클릭하면 RDP 목록 팝업 단축키를 변경합니다." },
                { CBox_EnableBringMainHotkey, "단축키로 GateHelper 메인 창을\n즉시 화면 맨 앞으로 가져옵니다." },
                { LblBringMainKey, "클릭하면 Main 앞으로 이동 단축키를 변경합니다." }
            };

            // 설명 라벨을 동적으로 생성하여 버튼과 SAVE/CANCEL 버튼 사이에 배치
            if (_descriptionLabel == null)
            {
                _descriptionLabel = new MaterialLabel
                {
                    AutoSize = false,
                    Size = new Size(this.ClientSize.Width - 34, 44),
                    Location = new Point(17, 478),
                    Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                    Font = new Font("Roboto", 11F, FontStyle.Regular), // 폰트조절안됨
                    Text = string.Empty
                };
                this.Controls.Add(_descriptionLabel);
            }

            // 중앙 업데이트 함수를 모든 대상에 연결: Enabled 컨트롤은 자체 이벤트로, Disabled는 폼 MouseMove로 처리됨
            foreach (var kvp in _descriptions)
            {
                var ctrl = kvp.Key;
                var desc = kvp.Value;

                // 컨트롤 레벨에서 마우스 이동/진입을 감지하면 화면 좌표로 중앙 함수 호출
                ctrl.MouseMove += (s, e) =>
                {
                    UpdateDescriptionFromScreenPoint(((Control)s).PointToScreen(e.Location));
                };
                ctrl.MouseEnter += (s, e) =>
                {
                    UpdateDescriptionFromScreenPoint(Cursor.Position);
                };
                ctrl.MouseLeave += (s, e) =>
                {
                    if (_descriptionLabel != null) _descriptionLabel.Text = string.Empty;
                };

                // 키보드 포커스는 직접 설명 표시(접근성)
                ctrl.GotFocus += (s, e) => { if (_descriptionLabel != null) _descriptionLabel.Text = desc; };
                ctrl.LostFocus += (s, e) => { if (_descriptionLabel != null) _descriptionLabel.Text = string.Empty; };
            }
        }

        // 옵션설명라벨(중앙 처리 함수 추가)
        private void UpdateDescriptionFromScreenPoint(Point screenPt)
        {
            if (_descriptionLabel == null || _descriptions == null) return;

            try
            {
                string desc = null;

                // Controls 역순으로 검사 (Z-order 상 위에 있는 컨트롤 우선)
                for (int i = this.Controls.Count - 1; i >= 0; i--)
                {
                    var ctrl = this.Controls[i];
                    if (ctrl == _descriptionLabel) continue;

                    Rectangle rect = ctrl.RectangleToScreen(ctrl.ClientRectangle);
                    if (!rect.Contains(screenPt)) continue;

                    // 해당 컨트롤 또는 부모 체인에서 설명을 찾음
                    Control current = ctrl;
                    while (current != null && current != this)
                    {
                        if (_descriptions.TryGetValue(current, out desc)) break;
                        current = current.Parent;
                    }

                    if (desc != null) break;
                }

                _descriptionLabel.Text = desc ?? string.Empty;
            }
            catch
            {
                _descriptionLabel.Text = string.Empty;
            }
        }

        private void OptionForm_Load(object sender, EventArgs e)
        {
            if (AppSettings != null)
            {
                CBox_RemoveDuplicate.Checked = AppSettings.RemoveDuplicates;
                CBox_AutoLogin.Checked = AppSettings.AutoLogin;
                CBox_ServerClickConnect.Checked = AppSettings.ServerClickConnect;
                CBox_SaveOption.Checked = AppSettings.SaveOption;
                CBox_EncryptCredentialsOnStart.Checked = AppSettings.EncryptCredentialsOnStart;
                CBox_ShowRdpServerBanner.Checked = AppSettings.ShowRdpServerBanner;
                CBox_EnableRdpSwitcherHotkey.Checked = AppSettings.EnableRdpSwitcherHotkey;
                CBox_EnableBringMainHotkey.Checked = AppSettings.EnableBringMainHotkey;
                LblRdpSwitcherKey.Text = GlobalHotkeyManager.NormalizeHotkeyText(AppSettings.RdpSwitcherHotkey, "ScrollLock");
                LblBringMainKey.Text = GlobalHotkeyManager.NormalizeHotkeyText(AppSettings.BringMainHotkey, "Pause");
                ApplyHotkeyKeyCapStyle();

                // [SERVER MAPPING 2줄 표시] MaterialButton 단일 줄 한계 보완
                if (_mappingTwoLineOverlay == null)
                {
                    _mappingTwoLineOverlay = new QuickConnectTwoLineOverlay(BtnOpenMappingConfig, bottomReservedPx: 3);
                }
                _mappingTwoLineOverlay.SetServerText("SERVER MAPPING");

                // 기본 비활성화 대상 옵션 초기화 (세션 중 해금된 항목만 활성화 복원, 프로그램 종료 시 초기화)
                CBox_TestMode.Enabled = _sessionUnlockedControls.Contains(CBox_TestMode.Name);
                CBox_AutoPreloadAiTrend.Enabled = _sessionUnlockedControls.Contains(CBox_AutoPreloadAiTrend.Name);
                BtnGeminiApiKey.Enabled = _sessionUnlockedControls.Contains(BtnGeminiApiKey.Name);

                // [PERF 옵션] 기본 체크·활성화 상태로 시작 (문제 시 사용자가 바로 해제 가능)
                CBox_EnablePerfProfiling.Enabled = true;
                CBox_EnablePerfProfiling.Checked = AppSettings.EnablePerfProfiling;

                CBox_TestMode.Checked = CBox_TestMode.Enabled && AppSettings.TestMode;
                CBox_AutoPreloadAiTrend.Checked = CBox_AutoPreloadAiTrend.Enabled && AppSettings.AutoPreloadAiTrend;

                if (HasAnyLockedOptionControl() && _unlockMessageFilter == null)
                {
                    _unlockMessageFilter = new DisabledOptionUnlockFilter(this);
                    Application.AddMessageFilter(_unlockMessageFilter);
                }
            }

            Focus();
        }

        private void BtnOK_Click(object sender, EventArgs e)
        {
            if (AppSettings != null)
            {
                // ⭐ UI의 변경사항을 AppSettings 객체에 저장 (AutoScreenUnlock은 메인 자물쇠 버튼이 단일 출처이므로 여기서 덮어쓰지 않음)
                AppSettings.RemoveDuplicates = CBox_RemoveDuplicate.Checked;
                AppSettings.AutoLogin = CBox_AutoLogin.Checked;
                AppSettings.TestMode = CBox_TestMode.Enabled && CBox_TestMode.Checked;
                AppSettings.ServerClickConnect = CBox_ServerClickConnect.Checked;
                AppSettings.SaveOption = CBox_SaveOption.Checked;
                AppSettings.EncryptCredentialsOnStart = CBox_EncryptCredentialsOnStart.Checked;
                AppSettings.AutoPreloadAiTrend = CBox_AutoPreloadAiTrend.Enabled && CBox_AutoPreloadAiTrend.Checked;
                AppSettings.EnablePerfProfiling = CBox_EnablePerfProfiling.Enabled && CBox_EnablePerfProfiling.Checked;
                AppSettings.ShowRdpServerBanner = CBox_ShowRdpServerBanner.Checked;
                AppSettings.EnableRdpSwitcherHotkey = CBox_EnableRdpSwitcherHotkey.Checked;
                AppSettings.RdpSwitcherHotkey = LblRdpSwitcherKey.Text;
                AppSettings.EnableBringMainHotkey = CBox_EnableBringMainHotkey.Checked;
                AppSettings.BringMainHotkey = LblBringMainKey.Text;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void OptionForm_MouseMove(object sender, MouseEventArgs e)
        {
            // 마우스 위치를 화면 좌표로 변환해 중앙 처리 함수 호출
            UpdateDescriptionFromScreenPoint(this.PointToScreen(e.Location));
        }

        private bool HasAnyLockedOptionControl()
        {
            foreach (Control ctrl in this.Controls)
            {
                if ((ctrl is MaterialCheckbox || ctrl is MaterialButton) && !ctrl.Enabled)
                {
                    return true;
                }
            }
            return false;
        }

        private void RemoveUnlockMessageFilter()
        {
            if (_unlockMessageFilter != null)
            {
                Application.RemoveMessageFilter(_unlockMessageFilter);
                _unlockMessageFilter = null;
            }
        }

        internal void HandleDisabledOptionClick(Point screenPt)
        {
            if (this.IsDisposed || !this.Visible) return;

            Control matched = null;
            int bestDistY = int.MaxValue;
            int rowRight = this.PointToScreen(new Point(this.ClientSize.Width - 17, 0)).X;

            foreach (Control ctrl in this.Controls)
            {
                if (ctrl == null || ctrl.IsDisposed || !ctrl.Visible || ctrl.Enabled) continue;
                if (!(ctrl is MaterialCheckbox) && !(ctrl is MaterialButton)) continue;

                Rectangle hitRect = ctrl.RectangleToScreen(ctrl.ClientRectangle);
                if (ctrl is MaterialCheckbox && rowRight > hitRect.Right)
                {
                    hitRect.Width = rowRight - hitRect.Left;
                }

                if (!hitRect.Contains(screenPt)) continue;

                int centerY = (hitRect.Top + hitRect.Bottom) / 2;
                int distY = Math.Abs(screenPt.Y - centerY);
                if (distY < bestDistY)
                {
                    bestDistY = distY;
                    matched = ctrl;
                }
            }

            if (matched == null) return;

            if (!_unlockClickHistory.TryGetValue(matched.Name, out var clicks))
            {
                clicks = new Queue<DateTime>();
                _unlockClickHistory[matched.Name] = clicks;
            }

            DateTime now = DateTime.UtcNow;
            while (clicks.Count > 0 && (now - clicks.Peek()).TotalSeconds > UnlockWindowSeconds)
            {
                clicks.Dequeue();
            }
            clicks.Enqueue(now);

            if (clicks.Count >= UnlockRequiredClicks)
            {
                clicks.Clear();
                _sessionUnlockedControls.Add(matched.Name);
                matched.Enabled = true;
                matched.Invalidate();

                if (!HasAnyLockedOptionControl())
                {
                    RemoveUnlockMessageFilter();
                }
            }
        }

        private sealed class DisabledOptionUnlockFilter : IMessageFilter
        {
            private const int WM_LBUTTONDOWN = 0x0201;
            private const int WM_LBUTTONDBLCLK = 0x0203;
            private readonly OptionForm _owner;

            public DisabledOptionUnlockFilter(OptionForm owner)
            {
                _owner = owner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK)
                {
                    if (_owner != null && !_owner.IsDisposed && _owner.Visible)
                    {
                        Control target = Control.FromHandle(m.HWnd);
                        if (target == _owner || (target != null && _owner.Contains(target)))
                        {
                            _owner.HandleDisabledOptionClick(Cursor.Position);
                        }
                    }
                }
                return false;
            }
        }

        private void ApplyHotkeyKeyCapStyle()
        {
            Color bg = IsDarkModeEnabled ? Color.FromArgb(44, 52, 66) : Color.FromArgb(236, 240, 246);
            Color fg = IsDarkModeEnabled ? Color.FromArgb(56, 189, 248) : Color.FromArgb(30, 58, 138);

            if (!_keyCapFontGuardAttached)
            {
                _keyCapFontGuardAttached = true;
                EventHandler guard = (s, e) =>
                {
                    var ctrl = s as Control;
                    if (ctrl != null && !ReferenceEquals(ctrl.Font, KeyCapFont))
                    {
                        ctrl.Font = KeyCapFont;
                    }
                };
                if (LblRdpSwitcherKey != null) LblRdpSwitcherKey.FontChanged += guard;
                if (LblBringMainKey != null) LblBringMainKey.FontChanged += guard;
                if (BtnRdpBannerSettings != null) BtnRdpBannerSettings.FontChanged += guard;
            }

            if (LblRdpSwitcherKey != null)
            {
                LblRdpSwitcherKey.Font = KeyCapFont;
                LblRdpSwitcherKey.BackColor = bg;
                LblRdpSwitcherKey.ForeColor = fg;
                LblRdpSwitcherKey.BringToFront();
            }
            if (LblBringMainKey != null)
            {
                LblBringMainKey.Font = KeyCapFont;
                LblBringMainKey.BackColor = bg;
                LblBringMainKey.ForeColor = fg;
                LblBringMainKey.BringToFront();
            }
            if (BtnRdpBannerSettings != null)
            {
                BtnRdpBannerSettings.Font = KeyCapFont;
                BtnRdpBannerSettings.BackColor = bg;
                BtnRdpBannerSettings.ForeColor = fg;
                BtnRdpBannerSettings.FlatAppearance.BorderColor = IsDarkModeEnabled
                    ? Color.FromArgb(72, 86, 108)
                    : Color.FromArgb(148, 163, 184);
                BtnRdpBannerSettings.FlatAppearance.MouseOverBackColor = IsDarkModeEnabled
                    ? Color.FromArgb(56, 68, 86)
                    : Color.FromArgb(220, 228, 240);
                BtnRdpBannerSettings.BringToFront();
            }
        }

        private void BtnSetRdpSwitcherKey_Click(object sender, EventArgs e)
        {
            using (var overlay = new HotkeyCaptureOverlayForm(this, "RDP Window List", LblBringMainKey.Text))
            {
                if (overlay.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(overlay.CapturedHotkey))
                {
                    LblRdpSwitcherKey.Text = overlay.CapturedHotkey;
                }
            }
        }

        private void BtnSetBringMainKey_Click(object sender, EventArgs e)
        {
            using (var overlay = new HotkeyCaptureOverlayForm(this, "Bring Main to Front", LblRdpSwitcherKey.Text))
            {
                if (overlay.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(overlay.CapturedHotkey))
                {
                    LblBringMainKey.Text = overlay.CapturedHotkey;
                }
            }
        }

        // RDP 배너 스타일 설정 다이얼로그 열기 (실시간 미리보기 포함)
        private void BtnRdpBannerSettings_Click(object sender, EventArgs e)
        {
            if (AppSettings == null) return;

            using (var dlg = new RdpBannerSettingsForm(
                AppSettings.RdpBannerColor,
                AppSettings.RdpBannerSize,
                AppSettings.RdpBannerOpacity,
                IsDarkModeEnabled))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    AppSettings.RdpBannerColor = dlg.SelectedColor;
                    AppSettings.RdpBannerSize = dlg.SelectedSize;
                    AppSettings.RdpBannerOpacity = dlg.SelectedOpacity;
                }
            }
        }

        // 매핑 설정 엑셀 파일 열기
        private void BtnOpenMappingConfig_Click(object sender, EventArgs e)
        {
            LogMessage("BtnOpenMappingConfig Click", Level.Info);

            // 1. 파일 상태 검증 및 경로 획득
            string mappingFilePath = Util.EnsureMappingFileExists();

            if (!File.Exists(mappingFilePath))
            {
                MessageBox.Show("매핑 설정 파일을 찾을 수 없거나 생성에 실패했습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                // 2. OS 기본 프로그램(Excel 등)을 통해 파일 독립 실행 + 현재 파일 검증 리포트 표시
                Process.Start(new ProcessStartInfo(mappingFilePath) { UseShellExecute = true });
                Util.LoadServerMappingCache(forceReload: true, showUiPopup: true);

                LogMessage("[OPEN] 사용자가 매핑 마스터 엑셀 파일을 열었습니다.", Level.Info);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "매핑 설정 파일 오픈 중 예외 발생");
                MessageBox.Show($"파일을 열 수 없습니다.\n\n오류 내용: {ex.Message}", "실행 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Gemini API Key 설정 다이얼로그 열기
        private void BtnGeminiApiKey_Click(object sender, EventArgs e)
        {
            LogMessage("BtnGeminiApiKey Click", Level.Info);

            string currentKey = AppSettings?.GeminiApiKey;
            if (string.IsNullOrEmpty(currentKey))
            {
                currentKey = Util_Option.LoadUserOptions()?.GeminiApiKey ?? "";
            }

            using (var form = new GateHelper.AiTrend.GeminiApiKeyForm(currentKey))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    if (AppSettings != null)
                    {
                        AppSettings.GeminiApiKey = form.CurrentApiKey;
                        bool hasKey = !string.IsNullOrWhiteSpace(AppSettings.GeminiApiKey);
                        CBox_AutoPreloadAiTrend.Enabled = hasKey;
                        if (!hasKey) CBox_AutoPreloadAiTrend.Checked = false;
                    }
                }
            }
        }
    } // OptionForm END
}