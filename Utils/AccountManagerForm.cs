using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    /// <summary>
    /// 기본 프리셋 A/B와 서버별 전용 계정을 _meta/server_credentials.json 한곳에서 통합 관리하는 폼.
    /// </summary>
    internal class AccountManagerForm : Form
    {
        private readonly List<string> _knownServers;
        private readonly bool _isDarkMode;

        // 상단: 기본 프리셋 A/B 컨트롤
        private readonly TextBox _txtNameA;
        private readonly TextBox _txtIdA;
        private readonly TextBox _txtPwA;
        private readonly TextBox _txtNameB;
        private readonly TextBox _txtIdB;
        private readonly TextBox _txtPwB;
        private readonly Button _btnPeekPresetPw;
        private readonly Button _btnSavePresets;
        private readonly Label _lblSaveCheck;
        private readonly Timer _saveBlinkTimer;

        // 하단: 서버별 전용 계정 목록 컨트롤
        private readonly TextBox _txtSearch;
        private readonly DataGridView _dgvAccounts;
        private readonly Label _lblCount;

        private List<ServerCredentialEntry> _allEntries = new List<ServerCredentialEntry>();

        public bool PresetsChanged { get; private set; }
        public bool CredentialsChanged { get; private set; }

        public AccountManagerForm(IEnumerable<string> knownServers, bool isDarkMode)
        {
            _knownServers = knownServers?.Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
                ?? new List<string>();
            _isDarkMode = isDarkMode;

            var presetA = ServerCredentialManager.GetPreset(PresetManager.Preset.A, decryptPassword: true);
            var presetB = ServerCredentialManager.GetPreset(PresetManager.Preset.B, decryptPassword: true);

            this.Text = "통합 계정 관리 (기본 프리셋 & 서버별 전용 계정)";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size(650, 540);
            this.Font = new Font("맑은 고딕", 9F, FontStyle.Regular);

            Color bg = isDarkMode ? Color.FromArgb(36, 38, 42) : Color.FromArgb(245, 246, 248);
            Color cardBg = isDarkMode ? Color.FromArgb(46, 48, 54) : Color.White;
            Color fg = isDarkMode ? Color.FromArgb(236, 239, 244) : Color.FromArgb(30, 32, 36);
            Color subFg = isDarkMode ? Color.FromArgb(165, 172, 182) : Color.FromArgb(95, 102, 112);
            Color inputBg = isDarkMode ? Color.FromArgb(56, 59, 66) : Color.White;
            Color borderColor = isDarkMode ? Color.FromArgb(70, 74, 82) : Color.FromArgb(210, 214, 220);

            this.BackColor = bg;
            this.ForeColor = fg;

            // =====================================================================
            // 1. 상단 섹션: 기본 프리셋 A / B (통합 계정 저장소)
            // =====================================================================
            var grpPresets = new GroupBox
            {
                Text = " 기본 프리셋 A / B (선택 입력 · 미입력 시 서버별 전용 계정만 사용 가능) ",
                Location = new Point(14, 12),
                Size = new Size(622, 150),
                ForeColor = isDarkMode ? Color.FromArgb(120, 205, 255) : Color.FromArgb(0, 95, 175),
                BackColor = cardBg
            };

            // 헤더 라벨
            grpPresets.Controls.Add(MakeHeaderLabel("구분", 14, 24, 62, subFg));
            grpPresets.Controls.Add(MakeHeaderLabel("버튼 이름", 80, 24, 128, subFg));
            grpPresets.Controls.Add(MakeHeaderLabel("접속 ID", 216, 24, 185, subFg));
            grpPresets.Controls.Add(MakeHeaderLabel("접속 PW", 409, 24, 198, subFg));

            // Preset A 행
            grpPresets.Controls.Add(new Label
            {
                Text = "Preset A",
                Location = new Point(14, 48),
                Size = new Size(62, 24),
                ForeColor = fg,
                Font = new Font("맑은 고딕", 9F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            });
            _txtNameA = MakeInput(presetA?.Name, 80, 47, 128, inputBg, fg);
            _txtIdA = MakeInput(presetA?.UserId, 216, 47, 185, inputBg, fg);
            _txtPwA = MakeInput(presetA?.Password, 409, 47, 198, inputBg, fg, isPassword: true);

            // Preset B 행
            grpPresets.Controls.Add(new Label
            {
                Text = "Preset B",
                Location = new Point(14, 82),
                Size = new Size(62, 24),
                ForeColor = fg,
                Font = new Font("맑은 고딕", 9F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            });
            _txtNameB = MakeInput(presetB?.Name, 80, 81, 128, inputBg, fg);
            _txtIdB = MakeInput(presetB?.UserId, 216, 81, 185, inputBg, fg);
            _txtPwB = MakeInput(presetB?.Password, 409, 81, 198, inputBg, fg, isPassword: true);

            _btnPeekPresetPw = MakeActionButton("비밀번호 표시", 80, 113, 108, 26, isDarkMode ? Color.FromArgb(60, 64, 72) : Color.FromArgb(230, 234, 240), subFg);
            _btnPeekPresetPw.Font = new Font("맑은 고딕", 8.3F, FontStyle.Regular);
            _btnPeekPresetPw.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    _txtPwA.UseSystemPasswordChar = false;
                    _txtPwB.UseSystemPasswordChar = false;
                }
            };
            EventHandler hidePresetPw = (s, e) =>
            {
                _txtPwA.UseSystemPasswordChar = true;
                _txtPwB.UseSystemPasswordChar = true;
            };
            _btnPeekPresetPw.MouseUp += (s, e) => hidePresetPw(s, EventArgs.Empty);
            _btnPeekPresetPw.MouseLeave += hidePresetPw;
            _btnPeekPresetPw.LostFocus += hidePresetPw;

            _btnSavePresets = MakeActionButton("프리셋 저장", 495, 112, 112, 28, Color.FromArgb(0, 120, 215), Color.White);
            _btnSavePresets.Click += BtnSavePresets_Click;

            _lblSaveCheck = new Label
            {
                Text = "✔ 저장됨",
                Location = new Point(382, 114),
                Size = new Size(106, 24),
                ForeColor = isDarkMode ? Color.FromArgb(72, 220, 130) : Color.FromArgb(20, 150, 75),
                Font = new Font("맑은 고딕", 9F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                Visible = false
            };

            _saveBlinkTimer = new Timer { Interval = 90 };
            _saveBlinkTimer.Tick += (s, e) =>
            {
                _saveBlinkTimer.Stop();
                _lblSaveCheck.Visible = true;
            };

            EventHandler hideCheckOnEdit = (s, e) =>
            {
                _saveBlinkTimer.Stop();
                _lblSaveCheck.Visible = false;
            };
            _txtNameA.TextChanged += hideCheckOnEdit;
            _txtIdA.TextChanged += hideCheckOnEdit;
            _txtPwA.TextChanged += hideCheckOnEdit;
            _txtNameB.TextChanged += hideCheckOnEdit;
            _txtIdB.TextChanged += hideCheckOnEdit;
            _txtPwB.TextChanged += hideCheckOnEdit;

            grpPresets.Controls.AddRange(new Control[]
            {
                _txtNameA, _txtIdA, _txtPwA,
                _txtNameB, _txtIdB, _txtPwB,
                _btnPeekPresetPw, _lblSaveCheck, _btnSavePresets
            });

            // =====================================================================
            // 2. 하단 섹션: 서버별 전용 계정 관리 (server_credentials.json 연동)
            // =====================================================================
            var grpServers = new GroupBox
            {
                Text = " 서버별 전용 계정 (접속 시 프리셋보다 우선 적용) ",
                Location = new Point(14, 172),
                Size = new Size(622, 312),
                ForeColor = isDarkMode ? Color.FromArgb(120, 225, 170) : Color.FromArgb(20, 130, 75),
                BackColor = cardBg
            };

            var lblSearch = new Label
            {
                Text = "검색:",
                Location = new Point(14, 28),
                Size = new Size(38, 22),
                ForeColor = subFg,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _txtSearch = MakeInput("", 54, 26, 235, inputBg, fg);
            _txtSearch.TextChanged += (s, e) => BindGrid();

            var btnAdd = MakeActionButton("+ 서버 계정 추가", 300, 24, 126, 28, Color.FromArgb(36, 138, 86), Color.White);
            btnAdd.Click += BtnAddServer_Click;

            var btnEdit = MakeActionButton("수정", 434, 24, 82, 28, isDarkMode ? Color.FromArgb(64, 68, 76) : Color.FromArgb(228, 232, 238), fg);
            btnEdit.Click += BtnEditServer_Click;

            var btnDelete = MakeActionButton("삭제", 524, 24, 82, 28, isDarkMode ? Color.FromArgb(115, 48, 48) : Color.FromArgb(245, 220, 220), isDarkMode ? Color.FromArgb(255, 200, 200) : Color.FromArgb(155, 30, 30));
            btnDelete.Click += BtnDeleteServer_Click;

            _dgvAccounts = new DataGridView
            {
                Location = new Point(14, 62),
                Size = new Size(592, 234),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = isDarkMode ? Color.FromArgb(30, 32, 36) : Color.White,
                GridColor = borderColor,
                BorderStyle = BorderStyle.FixedSingle,
                EnableHeadersVisualStyles = false
            };

            _dgvAccounts.ColumnHeadersDefaultCellStyle.BackColor = isDarkMode ? Color.FromArgb(52, 55, 62) : Color.FromArgb(236, 239, 244);
            _dgvAccounts.ColumnHeadersDefaultCellStyle.ForeColor = fg;
            _dgvAccounts.ColumnHeadersDefaultCellStyle.Font = new Font("맑은 고딕", 9F, FontStyle.Bold);
            _dgvAccounts.ColumnHeadersHeight = 30;
            _dgvAccounts.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            _dgvAccounts.DefaultCellStyle.BackColor = isDarkMode ? Color.FromArgb(34, 36, 40) : Color.White;
            _dgvAccounts.DefaultCellStyle.ForeColor = fg;
            _dgvAccounts.DefaultCellStyle.SelectionBackColor = isDarkMode ? Color.FromArgb(56, 90, 138) : Color.FromArgb(195, 220, 255);
            _dgvAccounts.DefaultCellStyle.SelectionForeColor = isDarkMode ? Color.White : Color.Black;
            _dgvAccounts.RowTemplate.Height = 27;

            _dgvAccounts.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColServer", HeaderText = "서버명", FillWeight = 40 });
            _dgvAccounts.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColUserId", HeaderText = "전용 ID", FillWeight = 26 });
            _dgvAccounts.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColPassword", HeaderText = "비밀번호", FillWeight = 14 });
            _dgvAccounts.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColUpdated", HeaderText = "수정일시", FillWeight = 20 });

            _dgvAccounts.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) BtnEditServer_Click(s, EventArgs.Empty);
            };

            grpServers.Controls.AddRange(new Control[] { lblSearch, _txtSearch, btnAdd, btnEdit, btnDelete, _dgvAccounts });

            // =====================================================================
            // 3. 하단 상태바 & 닫기 버튼
            // =====================================================================
            _lblCount = new Label
            {
                Location = new Point(16, 498),
                Size = new Size(518, 24),
                AutoEllipsis = true,
                ForeColor = subFg,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var btnClose = MakeActionButton("닫기", 544, 494, 92, 32, isDarkMode ? Color.FromArgb(64, 68, 76) : Color.FromArgb(222, 226, 232), fg);
            btnClose.DialogResult = DialogResult.OK;

            this.Controls.AddRange(new Control[] { grpPresets, grpServers, _lblCount, btnClose });
            this.CancelButton = btnClose;

            ReloadEntries();
        }

        private static Label MakeHeaderLabel(string text, int x, int y, int w, Color foreColor)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 18),
                ForeColor = foreColor,
                Font = new Font("맑은 고딕", 8.2F, FontStyle.Regular)
            };
        }

        private static TextBox MakeInput(string text, int x, int y, int w, Color backColor, Color foreColor, bool isPassword = false)
        {
            return new TextBox
            {
                Text = text ?? string.Empty,
                Location = new Point(x, y),
                Size = new Size(w, 24),
                BackColor = backColor,
                ForeColor = foreColor,
                BorderStyle = BorderStyle.FixedSingle,
                UseSystemPasswordChar = isPassword
            };
        }

        private static Button MakeActionButton(string text, int x, int y, int w, int h, Color backColor, Color foreColor)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = foreColor,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _saveBlinkTimer?.Stop();
            _saveBlinkTimer?.Dispose();
            base.OnFormClosed(e);
        }

        private void BtnSavePresets_Click(object sender, EventArgs e)
        {
            ServerCredentialManager.SavePresets(
                _txtNameA.Text, _txtIdA.Text, _txtPwA.Text,
                _txtNameB.Text, _txtIdB.Text, _txtPwB.Text);

            PresetsChanged = true;

            _saveBlinkTimer.Stop();
            if (_lblSaveCheck.Visible)
            {
                _lblSaveCheck.Visible = false;
                _saveBlinkTimer.Start();
            }
            else
            {
                _lblSaveCheck.Visible = true;
            }
        }

        private void ReloadEntries()
        {
            _allEntries = ServerCredentialManager.GetAllEntries();
            BindGrid();
        }

        private void BindGrid()
        {
            string query = _txtSearch.Text?.Trim() ?? string.Empty;
            var filtered = string.IsNullOrEmpty(query)
                ? _allEntries
                : _allEntries.Where(x =>
                    (x.ServerName != null && x.ServerName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (x.UserId != null && x.UserId.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();

            _dgvAccounts.Rows.Clear();
            foreach (var entry in filtered)
            {
                int rowIdx = _dgvAccounts.Rows.Add(
                    entry.ServerName,
                    entry.UserId,
                    "●●●●●●",
                    entry.UpdatedAt.ToString("yyyy-MM-dd HH:mm"));
                _dgvAccounts.Rows[rowIdx].Tag = entry;
            }

            int listTotal = _knownServers.Count;
            int listRegistered = _knownServers.Count(s => ServerCredentialManager.HasCredential(s));
            int listUnregistered = Math.Max(0, listTotal - listRegistered);
            string summaryText = _allEntries.Count > listRegistered
                ? $"총 등록 {_allEntries.Count} (목록 중 등록 {listRegistered} / 전체 {listTotal} / 미등록 {listUnregistered})"
                : $"등록 {listRegistered} / 목록 기준 전체 {listTotal} / 미등록 {listUnregistered}";

            _lblCount.Text = string.IsNullOrEmpty(query)
                ? $"{summaryText} (DPAPI 암호화)"
                : $"검색 결과: {filtered.Count}개 · {summaryText}";
        }

        private ServerCredentialEntry GetSelectedEntry()
        {
            if (_dgvAccounts.SelectedRows.Count == 0) return null;
            return _dgvAccounts.SelectedRows[0].Tag as ServerCredentialEntry;
        }

        private void BtnAddServer_Click(object sender, EventArgs e)
        {
            using (var dlg = new ServerCredentialDialog(string.Empty, string.Empty, string.Empty, _isDarkMode, allowEditServerName: true, knownServers: _knownServers))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ResultAction != CredentialDialogAction.Save) return;

                ServerCredentialManager.SaveCredential(dlg.ServerNameValue, dlg.UserId, dlg.Password);
                CredentialsChanged = true;
                LogMessage($"[통합 계정 관리] '{dlg.ServerNameValue}' 서버 전용 ID({dlg.UserId}) 추가됨.", Level.Info);
                ReloadEntries();
            }
        }

        private void BtnEditServer_Click(object sender, EventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry == null)
            {
                ToastNotification.Show("수정할 서버 항목을 목록에서 선택해 주세요.", "안내", ToastIcon.Info);
                return;
            }

            ServerCredentialManager.TryGetCredential(entry.ServerName, out string existingId, out string existingPw);

            using (var dlg = new ServerCredentialDialog(entry.ServerName, existingId, existingPw, _isDarkMode))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.ResultAction == CredentialDialogAction.Save)
                {
                    ServerCredentialManager.SaveCredential(entry.ServerName, dlg.UserId, dlg.Password);
                    CredentialsChanged = true;
                    LogMessage($"[통합 계정 관리] '{entry.ServerName}' 서버 전용 ID({dlg.UserId}) 수정됨.", Level.Info);
                    ReloadEntries();
                }
                else if (dlg.ResultAction == CredentialDialogAction.Remove)
                {
                    ServerCredentialManager.RemoveCredential(entry.ServerName);
                    CredentialsChanged = true;
                    LogMessage($"[통합 계정 관리] '{entry.ServerName}' 서버 전용 계정 해제됨.", Level.Info);
                    ReloadEntries();
                }
            }
        }

        private void BtnDeleteServer_Click(object sender, EventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry == null)
            {
                ToastNotification.Show("삭제할 서버 항목을 목록에서 선택해 주세요.", "안내", ToastIcon.Info);
                return;
            }

            var confirm = MessageBox.Show(
                this,
                $"'{entry.ServerName}' 서버의 전용 계정({entry.UserId})을 삭제하시겠습니까?",
                "전용 계정 삭제 확인",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);

            if (confirm == DialogResult.Yes)
            {
                ServerCredentialManager.RemoveCredential(entry.ServerName);
                CredentialsChanged = true;
                LogMessage($"[통합 계정 관리] '{entry.ServerName}' 서버 전용 계정 삭제됨.", Level.Info);
                ReloadEntries();
            }
        }
    }
}
