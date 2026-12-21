using ClosedXML.Excel;
using GateHelper.Dashboard;
using GateHelper.LogValidator;
using GateHelper.Mgmt;
using GateHelper.Mgmt.ExcelAnalyzer;
using MaterialSkin;
using MaterialSkin.Controls;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public partial class MainUI : MaterialForm
    {
        private void MenuItem1_Delete_Click(object sender, EventArgs e)
        {
            var selectedObject = this.OlvServerList.SelectedObject;

            if (selectedObject != null)
            {
                // ServerInfo 객체에서 서버 이름을 직접 가져옵니다.
                string serverName = (selectedObject as Util_ServerList.ServerInfo)?.ServerName;

                DialogResult dialogResult = MessageBox.Show($"'{serverName}' 항목을 삭제하시겠습니까?", "항목 삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (dialogResult == DialogResult.Yes)
                {
                    // ObjectListView의 RemoveObject 메서드를 사용하여 객체를 직접 삭제합니다.
                    this.OlvServerList.RemoveObject(selectedObject);

                    // ObjectListView는 객체가 제거되면 자동으로 재정렬되므로, 
                    // ReorderListViewItems 호출은 필요 없습니다.

                    Util_ServerList.SaveServerDataToFile(OlvServerList);

                    LogMessage($"Server entry '{serverName}' has been removed from the list.", Level.Info);
                }
            }
        }

        private void MenuItem2_Favorite_Click(object sender, EventArgs e)
        {
            var selectedObject = this.OlvServerList.SelectedObject as Util_ServerList.ServerInfo;

            if (selectedObject != null)
            {
                selectedObject.IsFavorite = !selectedObject.IsFavorite;

                // 즐겨찾기 상단 고정 재정렬 및 색상 즉시 갱신
                this.OlvServerList.RefreshObject(selectedObject);
                Util_ServerList.SortByLastConnected(this.OlvServerList);
                this.OlvServerList.EnsureModelVisible(selectedObject);

                Util_ServerList.SaveServerDataToFile(OlvServerList);

                string logMessage = selectedObject.IsFavorite
                    ? $"Server '{selectedObject.ServerName}' Favorited!"
                    : $"Server '{selectedObject.ServerName}' Unfavorited!";

                LogMessage(logMessage, Level.Info);
            }
        }

        private void MenuItem3_Credential_Click(object sender, EventArgs e)
        {
            var selectedObject = this.OlvServerList.SelectedObject as Util_ServerList.ServerInfo;
            if (selectedObject == null || string.IsNullOrWhiteSpace(selectedObject.ServerName))
            {
                ToastNotification.Show("전용 계정을 설정할 서버를 먼저 선택해 주세요.", "알림", ToastIcon.Info);
                return;
            }

            ServerCredentialManager.TryGetCredential(selectedObject.ServerName, out string existingId, out string existingPw);

            using (var dlg = new ServerCredentialDialog(selectedObject.ServerName, existingId, existingPw, _themeManager.IsDarkMode))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.ResultAction == CredentialDialogAction.Save)
                {
                    ServerCredentialManager.SaveCredential(selectedObject.ServerName, dlg.UserId, dlg.Password);
                    this.OlvServerList.RefreshObject(selectedObject);
                    LogMessage($"[전용 계정] '{selectedObject.ServerName}' 서버 전용 ID({dlg.UserId})가 저장되었습니다.", Level.Info);
                }
                else if (dlg.ResultAction == CredentialDialogAction.Remove)
                {
                    ServerCredentialManager.RemoveCredential(selectedObject.ServerName);
                    this.OlvServerList.RefreshObject(selectedObject);
                    LogMessage($"[전용 계정] '{selectedObject.ServerName}' 서버 전용 계정이 해제되었습니다.", Level.Info);
                }
            }
        }

        private void ObjectListView1_FormatRow(object sender, BrightIdeasSoftware.FormatRowEventArgs e)
        {
            // MaterialForm의 큰 Roboto 폰트 상속을 차단하고 기존 리스트뷰 기본 크기(9pt) 고정
            if (_olvRegularFont == null) _olvRegularFont = new Font("맑은 고딕", 9.0f, FontStyle.Regular);
            if (_olvBoldFont == null) _olvBoldFont = new Font("맑은 고딕", 9.0f, FontStyle.Bold);

            var serverInfo = e.Model as Util_ServerList.ServerInfo;
            if (serverInfo != null && serverInfo.IsFavorite)
            {
                e.Item.Font = _olvBoldFont;
                e.Item.ForeColor = ThemeManager.GetFavoriteHighlightColor(ThemeManager.ActiveMode);
            }
            else
            {
                e.Item.Font = _olvRegularFont;
                e.Item.ForeColor = OlvServerList.ForeColor;
            }
        }

        private void ObjectListView1_
            (object sender, BrightIdeasSoftware.CellEditEventArgs e)
        {
            if (e.Column != Memo) return;

            // (선택) 자동반영이 안 되는 설정이라면 수동 반영
            if (e.RowObject is Util_ServerList.ServerInfo si && e.NewValue != null)
            {
                var newText = e.NewValue.ToString();
                if (!string.Equals(si.Memo ?? "", newText ?? "", StringComparison.Ordinal))
                {
                    si.Memo = newText;
                    OlvServerList.RefreshObject(si); // 화면 즉시 반영
                }
            }

            Util_ServerList.SaveServerDataToFile(OlvServerList);
        }

        private void ApplyManageAccountsButtonTheme(bool isDark)
        {
            if (_btnManageAccounts == null) return;
            AppThemeMode mode = _themeManager?.CurrentMode ?? (isDark ? AppThemeMode.Dark : AppThemeMode.Light);
            switch (mode)
            {
                case AppThemeMode.RetroPaper:
                    _btnManageAccounts.BackColor = ThemeManager.RetroSurface;
                    _btnManageAccounts.ForeColor = ThemeManager.RetroText;
                    _btnManageAccounts.FlatAppearance.BorderColor = ThemeManager.RetroNavy;
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(224, 220, 208);
                    break;
                case AppThemeMode.Sage:
                    _btnManageAccounts.BackColor = Color.FromArgb(245, 250, 247);
                    _btnManageAccounts.ForeColor = Color.FromArgb(31, 45, 40);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(75, 115, 102);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(218, 234, 226);
                    break;
                case AppThemeMode.Nord:
                    _btnManageAccounts.BackColor = Color.FromArgb(59, 66, 82);
                    _btnManageAccounts.ForeColor = Color.FromArgb(236, 239, 244);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(136, 192, 208);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(76, 86, 106);
                    break;
                case AppThemeMode.Forest:
                    _btnManageAccounts.BackColor = Color.FromArgb(27, 67, 50);
                    _btnManageAccounts.ForeColor = Color.FromArgb(232, 245, 238);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(82, 183, 136);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 106, 79);
                    break;
                case AppThemeMode.Amber:
                    _btnManageAccounts.BackColor = Color.FromArgb(58, 47, 40);
                    _btnManageAccounts.ForeColor = Color.FromArgb(245, 239, 230);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(245, 158, 11);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(87, 69, 55);
                    break;
                case AppThemeMode.Cyan:
                    _btnManageAccounts.BackColor = Color.FromArgb(16, 30, 48);
                    _btnManageAccounts.ForeColor = Color.FromArgb(56, 189, 248);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(56, 189, 248);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(24, 52, 78);
                    break;
                case AppThemeMode.Violet:
                    _btnManageAccounts.BackColor = Color.FromArgb(26, 20, 50);
                    _btnManageAccounts.ForeColor = Color.FromArgb(196, 181, 253);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(167, 139, 250);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(44, 34, 82);
                    break;
                case AppThemeMode.Emerald:
                    _btnManageAccounts.BackColor = Color.FromArgb(12, 34, 30);
                    _btnManageAccounts.ForeColor = Color.FromArgb(52, 211, 153);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(52, 211, 153);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(20, 62, 54);
                    break;
                case AppThemeMode.Light:
                    _btnManageAccounts.BackColor = Color.FromArgb(232, 236, 242);
                    _btnManageAccounts.ForeColor = Color.FromArgb(40, 44, 52);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(185, 192, 204);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(215, 222, 232);
                    break;
                case AppThemeMode.Dark:
                default:
                    _btnManageAccounts.BackColor = Color.FromArgb(58, 61, 68);
                    _btnManageAccounts.ForeColor = Color.FromArgb(225, 230, 238);
                    _btnManageAccounts.FlatAppearance.BorderColor = Color.FromArgb(95, 100, 110);
                    _btnManageAccounts.FlatAppearance.MouseOverBackColor = Color.FromArgb(72, 76, 86);
                    break;
            }
        }

        private void RefreshPresetButtonTexts()
        {
            var presetA = ServerCredentialManager.GetPreset(PresetManager.Preset.A, decryptPassword: false);
            var presetB = ServerCredentialManager.GetPreset(PresetManager.Preset.B, decryptPassword: false);
            BtnPreset1.Text = string.IsNullOrWhiteSpace(presetA?.Name) ? "Preset1" : presetA.Name;
            BtnPreset2.Text = string.IsNullOrWhiteSpace(presetB?.Name) ? "Preset2" : presetB.Name;
        }

        private void BtnPreset1_Click(object sender, EventArgs e)
        {
            if (PresetManager.TryApplyPreset(PresetManager.Preset.A, BtnPreset1, BtnPreset2, out var id, out var pw))
            {
                GateID = id;
                GatePW = pw;
                _currentPreset = PresetManager.Preset.A;
            }
        }

        private void BtnPreset2_Click(object sender, EventArgs e)
        {
            if (PresetManager.TryApplyPreset(PresetManager.Preset.B, BtnPreset1, BtnPreset2, out var id, out var pw))
            {
                GateID = id;
                GatePW = pw;
                _currentPreset = PresetManager.Preset.B;
            }
        }

        private void BtnManageAccounts_Click(object sender, EventArgs e)
        {
            var knownServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (OlvServerList.Objects != null)
            {
                foreach (var obj in OlvServerList.Objects.OfType<Util_ServerList.ServerInfo>())
                {
                    if (!string.IsNullOrWhiteSpace(obj.ServerName))
                        knownServers.Add(obj.ServerName.Trim());
                }
            }
            if (ComboBoxServerList1.Items != null)
            {
                foreach (var item in ComboBoxServerList1.Items)
                {
                    string s = item?.ToString();
                    if (!string.IsNullOrWhiteSpace(s))
                        knownServers.Add(s.Trim());
                }
            }

            using (var form = new AccountManagerForm(knownServers, _themeManager.IsDarkMode))
            {
                form.ShowDialog(this);

                if (form.PresetsChanged)
                {
                    RefreshPresetButtonTexts();

                    if (_currentPreset == PresetManager.Preset.A)
                    {
                        var pA = ServerCredentialManager.GetPreset(PresetManager.Preset.A, decryptPassword: true);
                        GateID = pA.UserId;
                        GatePW = pA.Password;
                        if (string.IsNullOrWhiteSpace(GateID) || string.IsNullOrEmpty(GatePW))
                        {
                            _currentPreset = PresetManager.Preset.None;
                            Util_Control.ApplyPresetSelection(BtnPreset1, BtnPreset2, false, false);
                        }
                    }
                    else if (_currentPreset == PresetManager.Preset.B)
                    {
                        var pB = ServerCredentialManager.GetPreset(PresetManager.Preset.B, decryptPassword: true);
                        GateID = pB.UserId;
                        GatePW = pB.Password;
                        if (string.IsNullOrWhiteSpace(GateID) || string.IsNullOrEmpty(GatePW))
                        {
                            _currentPreset = PresetManager.Preset.None;
                            Util_Control.ApplyPresetSelection(BtnPreset1, BtnPreset2, false, false);
                        }
                    }
                }

                if (form.CredentialsChanged && OlvServerList.Objects != null)
                {
                    var items = OlvServerList.Objects.Cast<object>().ToList();
                    if (items.Count > 0)
                    {
                        OlvServerList.RefreshObjects(items);
                    }
                }
            }
        }

        // [UDP] 메시지 수신
        private void OnUdpMessageReceived(string msg)
        {
            Util_Rdp.WriteUdpReceiveLog(msg); // UDP 수신 로그 기록

            // 메시지 파싱
            var parts = msg.Split(new[] { " / " }, StringSplitOptions.None);
            if (parts.Length < 2) return;

            string userId = parts[0].Trim();
            string serverNameOrToken = parts[1].Trim();

            if (OlvServerList.InvokeRequired)
            {
                OlvServerList.Invoke(new Action(() => OnUdpMessageReceived(msg)));
                return;
            }

            foreach (var item in OlvServerList.Objects)
            {
                var serverInfo = item as Util_ServerList.ServerInfo;
                if (serverInfo == null) continue;

                // INITIAL_CONNECT/EXIT는 서버명이 아니므로 제외, 서버명인 경우에만 반영
                bool isServerEvent =
                    !string.Equals(serverNameOrToken, "INITIAL_CONNECT", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(serverNameOrToken, "EXIT", StringComparison.OrdinalIgnoreCase);

                if (isServerEvent && string.Equals(serverInfo.ServerName, serverNameOrToken, StringComparison.OrdinalIgnoreCase))
                {
                    serverInfo.IsInUse = true;
                    serverInfo.LastBroadcastMessage = msg;

                    // ✦ 통일 기준: 로컬 수신 시각(DateTime.Now)을 LastConnected에 기록
                    DateTime receivedLocal = DateTime.Now;
                    if (serverInfo.LastConnected == null || receivedLocal > serverInfo.LastConnected)
                        serverInfo.LastConnected = receivedLocal;

                    OlvServerList.RefreshObject(serverInfo);
                }
            }
        }

        // [CP949 마샬링 방어] ObjectListView 내부 ANSI 툴팁 구조체 마샬링 시 0x80070459 예외를 유발하는 문자 정제
        private static string SanitizeForAnsiToolTip(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string cleaned = text.Replace("→", "->").Replace("➔", "->").Replace("•", "-").Replace("·", "/");
            try
            {
                var cp = System.Text.Encoding.Default;
                byte[] bytes = cp.GetBytes(cleaned);
                return cp.GetString(bytes);
            }
            catch
            {
                return cleaned;
            }
        }

        // [UDP] 툴팁 표시, 사용자의 로컬 시간대로 변환하여 표시
        private void ObjectListView1_CellToolTipShowing(object sender, BrightIdeasSoftware.ToolTipShowingEventArgs e)
        {
            if (e.Column != null && e.Column.Name == "IsInUse" && e.Model is Util_ServerList.ServerInfo info)
            {
                if (ServerCredentialManager.TryGetCredential(info.ServerName, out string keyCredId, out _))
                {
                    e.Text = SanitizeForAnsiToolTip($"전용 계정 사용 중 (ID: {keyCredId})\n우클릭 -> '전용 ID/PW 설정'에서 수정/해제");
                    return;
                }

                if (string.IsNullOrEmpty(info.LastBroadcastMessage))
                {
                    e.Text = "전용 계정 미설정 (기본 프리셋 사용)";
                    return;
                }

                string msg = SanitizeForAnsiToolTip(info.LastBroadcastMessage);

                try
                {
                    // 예상 포맷: "userId / serverName / yyyy-MM-dd HH:mm:ss [UTC]"
                    var parts = msg.Split(new[] { " / " }, StringSplitOptions.None);
                    if (parts.Length >= 3)
                    {
                        string userId = parts[0].Trim();
                        string serverName = parts[1].Trim();
                        string timeToken = parts[2].Trim(); // "yyyy-MM-dd HH:mm:ss [UTC]"
                        string timeStr = timeToken.Replace(" [UTC]", "");

                        DateTime utc;
                        // UTC 가정하여 엄격 파싱
                        if (!DateTime.TryParseExact(
                                timeStr,
                                "yyyy-MM-dd HH:mm:ss",
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                                out utc))
                        {
                            // 폴백: 일반 파싱 후 UTC Kind 지정
                            if (!DateTime.TryParse(timeStr, out utc))
                            {
                                e.Text = msg; // 파싱 실패 시 원문 표시
                                return;
                            }
                            if (utc.Kind != DateTimeKind.Utc)
                                utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
                        }

                        // 클라이언트(실행 PC)의 시간대로 변환
                        var localTz = TimeZoneInfo.Local;
                        var localTime = TimeZoneInfo.ConvertTimeFromUtc(utc, localTz);

                        // 시간대 약어 생성 (예: "Korea Standard Time" -> KST, "Eastern Daylight Time" -> EDDT -> EDT)
                        string tzBaseName = localTz.IsDaylightSavingTime(localTime) ? localTz.DaylightName : localTz.StandardName;
                        string tzAbbrev = new string(tzBaseName
                            .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(w => char.ToUpperInvariant(w[0]))
                            .ToArray());

                        e.Text = $"{userId} / {serverName} / {localTime:yyyy-MM-dd HH:mm:ss} ({tzAbbrev})";
                    }
                    else
                    {
                        e.Text = msg; // 포맷 불일치 시 원문
                    }
                }
                catch
                {
                    e.Text = msg; // 예외 시 원문
                }
            }
            else if (e.Column != null && e.Column.Name == "ServerName" && e.Model is Util_ServerList.ServerInfo credInfo)
            {
                if (ServerCredentialManager.TryGetCredential(credInfo.ServerName, out string credId, out _))
                {
                    e.Text = $"전용 계정 사용 중 (ID: {credId})\n우클릭 → '전용 ID/PW 설정'에서 수정/해제";
                }
                else
                {
                    e.Text = null;
                }
            }
            else
            {
                e.Text = null; // 툴팁 없음
            }
        }

        #region [Notify Icon]
        public void ShowTrayNotification(string title, string message, ToolTipIcon iconType)
        {
            if (this.notifyIcon1 != null)
            {
                if (this.InvokeRequired)
                {
                    this.Invoke(new Action(() => ShowTrayNotification(title, message, iconType)));
                    return;
                }

                // 1. 아이콘을 트레이에 보이게 설정
                this.notifyIcon1.Icon = this.Icon ?? SystemIcons.Information;
                this.notifyIcon1.Visible = true;

                this.notifyIcon1.BalloonTipTitle = title;
                this.notifyIcon1.BalloonTipText = message;
                this.notifyIcon1.BalloonTipIcon = iconType;

                this.notifyIcon1.BalloonTipClosed -= HideTrayIcon;
                this.notifyIcon1.BalloonTipClicked -= HideTrayIcon;

                // 3. 이벤트 연결: 사용자가 X를 누르거나(Closed), 클릭했을 때(Clicked)만 실행
                this.notifyIcon1.BalloonTipClosed += HideTrayIcon;
                this.notifyIcon1.BalloonTipClicked += HideTrayIcon;

                this.notifyIcon1.ShowBalloonTip(30000); // 30초 설정 (시스템에 따라 다름)
            }
        }

        // 아이콘을 트레이에서 사라지게 하는 메서드
        private void HideTrayIcon(object sender, EventArgs e)
        {
            if (this.notifyIcon1 != null)
            {
                this.notifyIcon1.Visible = false;
            }
        }
        #endregion

    }
}
