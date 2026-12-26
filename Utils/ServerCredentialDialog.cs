using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GateHelper
{
    public enum CredentialDialogAction
    {
        Cancel,
        Save,
        Remove
    }

    /// <summary>
    /// ListView 우클릭 메뉴에서 호출되는 서버 전용 ID/PW 설정 경량 팝업 다이얼로그.
    /// </summary>
    public class ServerCredentialDialog : Form
    {
        private sealed class ServerDropdownItem
        {
            public string ServerName { get; }
            public bool IsRegistered { get; }

            public ServerDropdownItem(string serverName, bool isRegistered)
            {
                ServerName = serverName;
                IsRegistered = isRegistered;
            }

            public override string ToString()
            {
                // 등록 서버는 "✓ ", 미등록 서버는 동일 폭 공백("   ")으로 서버명 세로 정렬 유지
                return (IsRegistered ? "✓ " : "   ") + ServerName;
            }
        }

        private readonly TextBox _txtServerName;
        private readonly ComboBox _cmbServerName;
        private readonly CheckBox _chkUnregisteredOnly;
        private readonly List<string> _allSortedServers = new List<string>();
        private readonly bool _allowEditServerName;
        private readonly TextBox _txtUserId;
        private readonly TextBox _txtPassword;
        private readonly Button _btnPeekPw;
        private readonly Button _btnSave;
        private readonly Button _btnCancel;

        public CredentialDialogAction ResultAction { get; private set; } = CredentialDialogAction.Cancel;
        public string ServerNameValue => _allowEditServerName
            ? ((_cmbServerName?.SelectedItem as ServerDropdownItem)?.ServerName ?? string.Empty).Trim()
            : (_txtServerName?.Text ?? string.Empty).Trim();
        public string UserId => _txtUserId.Text.Trim();
        public string Password => _txtPassword.Text;

        public ServerCredentialDialog(
            string serverName,
            string existingId,
            string existingPw,
            bool isDarkMode,
            bool allowEditServerName = false,
            IEnumerable<string> knownServers = null)
        {
            _allowEditServerName = allowEditServerName;
            int yOffset = allowEditServerName ? 24 : 0;

            this.Text = allowEditServerName ? "서버 전용 ID/PW 추가" : "서버 전용 ID/PW 설정";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size(390, 232 + yOffset);
            this.Font = new Font("맑은 고딕", 9.5F, FontStyle.Regular);

            Color bg = isDarkMode ? Color.FromArgb(40, 42, 46) : Color.FromArgb(248, 249, 250);
            Color fg = isDarkMode ? Color.FromArgb(235, 238, 242) : Color.FromArgb(30, 32, 36);
            Color subFg = isDarkMode ? Color.FromArgb(165, 172, 182) : Color.FromArgb(95, 102, 112);
            Color inputBg = isDarkMode ? Color.FromArgb(52, 55, 62) : Color.White;
            Color readOnlyBg = isDarkMode ? Color.FromArgb(32, 34, 38) : Color.FromArgb(234, 236, 240);

            this.BackColor = bg;
            this.ForeColor = fg;

            var lblGuide = new Label
            {
                Text = "이 서버 접속 시 상단 프리셋 대신 아래 전용 계정으로 자동 로그인합니다.",
                Location = new Point(16, 14),
                Size = new Size(358, 20),
                ForeColor = subFg,
                Font = new Font("맑은 고딕", 8.2F, FontStyle.Regular)
            };

            var lblServer = new Label
            {
                Text = "대상 서버",
                Location = new Point(16, 46),
                Size = new Size(70, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Control serverInputControl;
            if (allowEditServerName)
            {
                _cmbServerName = new ComboBox
                {
                    Location = new Point(92, 44),
                    Size = new Size(280, 25),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    DropDownWidth = 360,
                    MaxDropDownItems = 12,
                    BackColor = inputBg,
                    ForeColor = fg,
                    FlatStyle = FlatStyle.Flat
                };

                if (knownServers != null)
                {
                    _allSortedServers.AddRange(knownServers
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Select(s => s.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(s => s, StringComparer.OrdinalIgnoreCase));
                }

                _chkUnregisteredOnly = new CheckBox
                {
                    Text = "미등록만 보기",
                    Location = new Point(92, 72),
                    AutoSize = true,
                    ForeColor = subFg,
                    Font = new Font("맑은 고딕", 8.5F, FontStyle.Regular),
                    Cursor = Cursors.Hand
                };
                _chkUnregisteredOnly.CheckedChanged += (s, e) => PopulateServerDropdown(ServerNameValue);

                PopulateServerDropdown(serverName);

                serverInputControl = _cmbServerName;
            }
            else
            {
                _txtServerName = new TextBox
                {
                    Text = serverName ?? string.Empty,
                    Location = new Point(92, 45),
                    Size = new Size(280, 25),
                    ReadOnly = true,
                    TabStop = false,
                    BackColor = readOnlyBg,
                    ForeColor = isDarkMode ? Color.FromArgb(110, 210, 255) : Color.FromArgb(0, 95, 175),
                    BorderStyle = BorderStyle.FixedSingle
                };
                serverInputControl = _txtServerName;
            }

            var lblId = new Label
            {
                Text = "접속 ID",
                Location = new Point(16, 82 + yOffset),
                Size = new Size(70, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _txtUserId = new TextBox
            {
                Text = existingId ?? string.Empty,
                Location = new Point(92, 81 + yOffset),
                Size = new Size(280, 25),
                BackColor = inputBg,
                ForeColor = fg,
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblPw = new Label
            {
                Text = "접속 PW",
                Location = new Point(16, 118 + yOffset),
                Size = new Size(70, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _txtPassword = new TextBox
            {
                Text = existingPw ?? string.Empty,
                Location = new Point(92, 117 + yOffset),
                Size = new Size(280, 25),
                UseSystemPasswordChar = true,
                BackColor = inputBg,
                ForeColor = fg,
                BorderStyle = BorderStyle.FixedSingle
            };

            _btnPeekPw = new Button
            {
                Text = "비밀번호 표시",
                Location = new Point(92, 146 + yOffset),
                Size = new Size(108, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = isDarkMode ? Color.FromArgb(58, 61, 68) : Color.FromArgb(230, 234, 240),
                ForeColor = subFg,
                Font = new Font("맑은 고딕", 8.3F, FontStyle.Regular),
                Cursor = Cursors.Hand
            };
            _btnPeekPw.FlatAppearance.BorderSize = 0;
            _btnPeekPw.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    _txtPassword.UseSystemPasswordChar = false;
            };
            EventHandler hidePw = (s, e) => _txtPassword.UseSystemPasswordChar = true;
            _btnPeekPw.MouseUp += (s, e) => hidePw(s, EventArgs.Empty);
            _btnPeekPw.MouseLeave += hidePw;
            _btnPeekPw.LostFocus += hidePw;

            _btnSave = new Button
            {
                Text = "저장",
                Location = new Point(206, 184 + yOffset),
                Size = new Size(80, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 120, 215),
                ForeColor = Color.White
            };
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Click += BtnSave_Click;

            _btnCancel = new Button
            {
                Text = "취소",
                Location = new Point(292, 184 + yOffset),
                Size = new Size(80, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = isDarkMode ? Color.FromArgb(62, 65, 72) : Color.FromArgb(225, 228, 232),
                ForeColor = fg,
                DialogResult = DialogResult.Cancel
            };
            _btnCancel.FlatAppearance.BorderSize = 0;

            var controlsToAdd = new List<Control>
            {
                lblGuide, lblServer, serverInputControl, lblId, _txtUserId, lblPw, _txtPassword,
                _btnPeekPw, _btnSave, _btnCancel
            };
            if (_chkUnregisteredOnly != null)
            {
                controlsToAdd.Add(_chkUnregisteredOnly);
            }
            this.Controls.AddRange(controlsToAdd.ToArray());

            this.AcceptButton = _btnSave;
            this.CancelButton = _btnCancel;

            this.Shown += (s, e) =>
            {
                if (allowEditServerName && string.IsNullOrWhiteSpace(ServerNameValue))
                    _cmbServerName.Focus();
                else if (string.IsNullOrWhiteSpace(_txtUserId.Text))
                    _txtUserId.Focus();
                else
                    _txtPassword.Focus();
            };
        }

        private void PopulateServerDropdown(string targetServerToSelect)
        {
            if (_cmbServerName == null) return;
            bool unregisteredOnly = _chkUnregisteredOnly != null && _chkUnregisteredOnly.Checked;

            _cmbServerName.BeginUpdate();
            try
            {
                _cmbServerName.Items.Clear();
                int selectIdx = -1;
                string trimmedTarget = targetServerToSelect?.Trim();

                foreach (var s in _allSortedServers)
                {
                    bool isRegistered = ServerCredentialManager.HasCredential(s);
                    if (unregisteredOnly && isRegistered) continue;

                    int idx = _cmbServerName.Items.Add(new ServerDropdownItem(s, isRegistered));
                    if (!string.IsNullOrEmpty(trimmedTarget) &&
                        string.Equals(s, trimmedTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        selectIdx = idx;
                    }
                }

                _cmbServerName.SelectedIndex = selectIdx;
            }
            finally
            {
                _cmbServerName.EndUpdate();
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            string targetServer = ServerNameValue;
            if (string.IsNullOrWhiteSpace(targetServer))
            {
                string msg;
                if (_allowEditServerName && (_cmbServerName == null || _cmbServerName.Items.Count == 0))
                {
                    msg = (_chkUnregisteredOnly != null && _chkUnregisteredOnly.Checked && _allSortedServers.Count > 0)
                        ? "미등록 서버가 없습니다.\n'미등록만 보기' 체크를 해제하면 등록된 서버를 선택할 수 있습니다."
                        : "선택 가능한 서버 목록이 없습니다.\n먼저 메인 화면에서 서버 목록을 불러오거나 접속 이력이 있는 서버를 사용해 주세요.";
                }
                else
                {
                    msg = "대상 서버를 드롭다운에서 선택해 주세요.";
                }
                MessageBox.Show(this, msg, "입력 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (_allowEditServerName) _cmbServerName?.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(_txtUserId.Text))
            {
                MessageBox.Show(this, "접속 ID를 입력해 주세요.", "입력 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtUserId.Focus();
                return;
            }
            if (string.IsNullOrEmpty(_txtPassword.Text))
            {
                MessageBox.Show(this, "접속 PW를 입력해 주세요.", "입력 확인", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtPassword.Focus();
                return;
            }

            if (_allowEditServerName && ServerCredentialManager.TryGetCredential(targetServer, out string existingId, out _))
            {
                var confirm = MessageBox.Show(
                    this,
                    $"'{targetServer}' 서버에는 이미 전용 계정(ID: {existingId})이 등록되어 있습니다.\n\n새로운 ID/PW로 덮어쓰시겠습니까?",
                    "기존 전용 계정 덮어쓰기 확인",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);

                if (confirm != DialogResult.Yes)
                {
                    return;
                }
            }

            ResultAction = CredentialDialogAction.Save;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
