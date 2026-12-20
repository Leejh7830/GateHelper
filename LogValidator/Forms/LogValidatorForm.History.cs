using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using GateHelper.LogValidator.Models;
using GateHelper.LogValidator.Services;
using MaterialSkin;

namespace GateHelper.LogValidator
{
    public partial class LogValidatorForm
    {
        private readonly LogValidatorHistoryService _historyService = new LogValidatorHistoryService();
        private List<HistoryProbeResult> _latestHistoryProbes = new List<HistoryProbeResult>();
        private CancellationTokenSource _historyProbeCts;
        private int _historyProbeGeneration = 0;

        // 빈 상태 중앙 카드 (최근 기록 리스트 + 하단 [+ 새 로그 불러오기])
        private Panel _emptyHistoryOverlay;
        private ListBox _lstRecentHistory;
        private Label _lblEmptyHistoryStatus;
        private Button _btnClearHistory;

        // 상단 파일 바 버튼 (로드 후에도 언제든 최근 기록 / 새 로그 전환)
        private Button _btnTopRecentHistory;
        private Button _btnTopOpenNewLog;
        private ContextMenuStrip _recentHistoryMenu;
        private DateTime _recentMenuClosedUtc = DateTime.MinValue;

        // 제로 리소스: OwnerDraw ListBox용 정적 Font/Brush 캐시
        private static readonly Font _histItemFont = new Font("Malgun Gothic", 9.5f, FontStyle.Regular);
        private static readonly Font _histItemBoldFont = new Font("Malgun Gothic", 9.5f, FontStyle.Bold);
        private static readonly SolidBrush _histMissingBrush = new SolidBrush(Color.Crimson);
        private static readonly SolidBrush _histPartialBrush = new SolidBrush(Color.DarkOrange);
        private static readonly SolidBrush _histModifiedBrush = new SolidBrush(Color.SteelBlue);
        private static readonly SolidBrush _histNormalDarkBrush = new SolidBrush(Color.FromArgb(230, 235, 242));
        private static readonly SolidBrush _histNormalLightBrush = new SolidBrush(Color.FromArgb(35, 38, 44));
        private static readonly SolidBrush _histSelBackBrush = new SolidBrush(Color.FromArgb(55, 95, 165));
        private static readonly SolidBrush _histDarkBackBrush = new SolidBrush(Color.FromArgb(42, 46, 52));
        private static readonly SolidBrush _histLightBackBrush = new SolidBrush(Color.White);

        private void InitializeRecentHistoryUi()
        {
            bool isDark = _skinManager.Theme == MaterialSkinManager.Themes.DARK;

            // 1) 상단 파일 바에 [+ 새 로그], [↺ 최근 기록 ▼] 버튼 추가
            if (_fileListPanel != null)
            {
                const int barH = 24;
                _recentHistoryMenu = new ContextMenuStrip();
                _recentHistoryMenu.Opening += (s, e) =>
                {
                    if (_btnTopRecentHistory != null && !_btnTopRecentHistory.IsDisposed)
                        _btnTopRecentHistory.Text = "↺ 최근 기록 ▲";
                };
                _recentHistoryMenu.Closed += (s, e) =>
                {
                    _recentMenuClosedUtc = DateTime.UtcNow;
                    if (_btnTopRecentHistory != null && !_btnTopRecentHistory.IsDisposed)
                        _btnTopRecentHistory.Text = "↺ 최근 기록 ▼";
                };

                _btnTopRecentHistory = new Button
                {
                    Text = "↺ 최근 기록 ▼",
                    Font = new Font("Malgun Gothic", 8.5f),
                    Height = barH,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = isDark ? Color.FromArgb(62, 68, 78) : Color.FromArgb(228, 233, 240),
                    ForeColor = isDark ? Color.White : Color.FromArgb(35, 38, 44),
                    Cursor = Cursors.Hand,
                    Dock = DockStyle.Right,
                    Width = 104
                };
                _btnTopRecentHistory.FlatAppearance.BorderSize = 0;
                _btnTopRecentHistory.Click += (s, e) => ToggleRecentHistoryDropdown();

                _btnTopOpenNewLog = new Button
                {
                    Text = "+ 새 로그",
                    Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold),
                    Height = barH,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(46, 125, 90),
                    ForeColor = Color.White,
                    Cursor = Cursors.Hand,
                    Dock = DockStyle.Right,
                    Width = 80
                };
                _btnTopOpenNewLog.FlatAppearance.BorderSize = 0;
                _btnTopOpenNewLog.Click += async (s, e) => await OpenNewLogDialogAsync();

                _fileListPanel.Controls.Add(_btnTopRecentHistory);
                _fileListPanel.Controls.Add(_btnTopOpenNewLog);
            }

            // 2) 빈 상태(로그 미로드) 중앙 최근 기록 + 하단 [+ 새 로그 불러오기] 오버레이 패널
            _emptyHistoryOverlay = new Panel
            {
                BackColor = isDark ? Color.FromArgb(36, 40, 46) : Color.FromArgb(248, 250, 253),
                BorderStyle = BorderStyle.FixedSingle,
                Size = new Size(460, 350),
                AllowDrop = true
            };
            AttachOverlayDropHandlers(_emptyHistoryOverlay);

            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(12, 6, 10, 4) };
            var lblTitle = new Label
            {
                Text = "최근 분석 기록 (클릭하여 불러오기)",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Malgun Gothic", 10f, FontStyle.Bold),
                ForeColor = isDark ? Color.FromArgb(230, 235, 242) : Color.FromArgb(35, 40, 50)
            };
            _btnClearHistory = new Button
            {
                Text = "기록 전체 삭제",
                Dock = DockStyle.Right,
                Width = 96,
                FlatStyle = FlatStyle.Flat,
                BackColor = isDark ? Color.FromArgb(72, 52, 56) : Color.FromArgb(245, 230, 232),
                ForeColor = isDark ? Color.FromArgb(255, 180, 185) : Color.Crimson,
                Font = new Font("Malgun Gothic", 8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnClearHistory.FlatAppearance.BorderSize = 0;
            _btnClearHistory.Click += (s, e) => ConfirmAndClearAllHistory();
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(_btnClearHistory);

            _lblEmptyHistoryStatus = new Label
            {
                Text = "로그 파일(.log, .txt)을 드래그 앤 드롭하거나 아래 버튼으로 불러오세요.",
                Dock = DockStyle.Top,
                Height = 24,
                Padding = new Padding(12, 0, 12, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Malgun Gothic", 8.5f),
                ForeColor = isDark ? Color.Silver : Color.DimGray
            };

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 8, 12, 8) };
            var btnOpenNew = new Button
            {
                Text = "+ 새 로그 불러오기",
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(46, 125, 90),
                ForeColor = Color.White,
                Font = new Font("Malgun Gothic", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnOpenNew.FlatAppearance.BorderSize = 0;
            btnOpenNew.Click += async (s, e) => await OpenNewLogDialogAsync();
            pnlBottom.Controls.Add(btnOpenNew);

            _lstRecentHistory = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 30,
                IntegralHeight = false,
                BackColor = isDark ? Color.FromArgb(42, 46, 52) : Color.White,
                AllowDrop = true
            };
            AttachOverlayDropHandlers(_lstRecentHistory);
            _lstRecentHistory.DrawItem += LstRecentHistory_DrawItem;
            _lstRecentHistory.MouseClick += async (s, e) =>
            {
                int idx = _lstRecentHistory.IndexFromPoint(e.Location);
                if (idx >= 0 && idx < _lstRecentHistory.Items.Count && _lstRecentHistory.Items[idx] is HistoryProbeResult probe)
                {
                    await HandleHistoryEntrySelectedAsync(probe);
                }
            };

            _emptyHistoryOverlay.Controls.Add(_lstRecentHistory);
            _emptyHistoryOverlay.Controls.Add(_lblEmptyHistoryStatus);
            _emptyHistoryOverlay.Controls.Add(pnlHeader);
            _emptyHistoryOverlay.Controls.Add(pnlBottom);

            tabPage1.Controls.Add(_emptyHistoryOverlay);
            _emptyHistoryOverlay.BringToFront();

            Action centerOverlay = () =>
            {
                if (_emptyHistoryOverlay == null || _emptyHistoryOverlay.IsDisposed) return;
                int topY = (_fileListPanel?.Height ?? 24) + 12;
                int availW = Math.Max(320, tabPage1.ClientSize.Width - 24);
                int availH = Math.Max(220, tabPage1.ClientSize.Height - topY - 12);
                int cardW = Math.Min(520, availW);
                int cardH = Math.Min(360, availH);
                _emptyHistoryOverlay.Size = new Size(cardW, cardH);
                _emptyHistoryOverlay.Location = new Point(
                    Math.Max(12, (tabPage1.ClientSize.Width - cardW) / 2),
                    topY + Math.Max(0, (availH - cardH) / 2));
            };

            tabPage1.SizeChanged += (s, e) => centerOverlay();
            this.Shown += (s, e) =>
            {
                centerOverlay();
                RefreshRecentHistoryAsync();
            };

            centerOverlay();
            UpdateEmptyHistoryOverlayVisibility();
        }

        private void AttachOverlayDropHandlers(Control ctrl)
        {
            ctrl.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
                else e.Effect = DragDropEffects.None;
            };
            ctrl.DragDrop += async (s, e) =>
            {
                string[] droppedPaths = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (droppedPaths == null || droppedPaths.Length == 0) return;
                await HandleDroppedLogPathsAsync(droppedPaths);
            };
        }

        private void LstRecentHistory_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstRecentHistory.Items.Count) return;

            bool isDark = _skinManager.Theme == MaterialSkinManager.Themes.DARK;
            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            var backBrush = isSelected
                ? _histSelBackBrush
                : (isDark ? _histDarkBackBrush : _histLightBackBrush);
            e.Graphics.FillRectangle(backBrush, e.Bounds);

            if (_lstRecentHistory.Items[e.Index] is HistoryProbeResult probe)
            {
                Brush textBrush;
                Font font = _histItemFont;

                if (isSelected)
                {
                    textBrush = Brushes.White;
                    if (probe.Status == HistoryAvailabilityStatus.AllMissing) font = _histItemBoldFont;
                }
                else
                {
                    switch (probe.Status)
                    {
                        case HistoryAvailabilityStatus.AllMissing:
                            textBrush = _histMissingBrush;
                            font = _histItemBoldFont;
                            break;
                        case HistoryAvailabilityStatus.PartialMissing:
                            textBrush = _histPartialBrush;
                            font = _histItemBoldFont;
                            break;
                        case HistoryAvailabilityStatus.AllAvailableModified:
                            textBrush = _histModifiedBrush;
                            break;
                        default:
                            textBrush = isDark ? _histNormalDarkBrush : _histNormalLightBrush;
                            break;
                    }
                }

                string text = probe.BuildDisplayLine();
                var textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 6, Math.Max(20, e.Bounds.Width - 20), e.Bounds.Height - 10);
                e.Graphics.DrawString(text, font, textBrush, textRect);
            }
        }

        private void UpdateEmptyHistoryOverlayVisibility()
        {
            if (_emptyHistoryOverlay == null || _emptyHistoryOverlay.IsDisposed) return;
            bool isEmpty = _validatorRawLogList == null || _validatorRawLogList.Count == 0;
            _emptyHistoryOverlay.Visible = isEmpty;
            if (isEmpty) _emptyHistoryOverlay.BringToFront();
            if (_btnTopRecentHistory != null && !_btnTopRecentHistory.IsDisposed)
                _btnTopRecentHistory.Text = isEmpty ? "↺ 최근 기록 ▲" : "↺ 최근 기록 ▼";
        }

        /// <summary>
        /// 비동기(Task.Run)로 최근 기록의 파일 존재 여부 및 수정 시각 변경을 사전 검사해 UI에 반영합니다.
        /// </summary>
        private async void RefreshRecentHistoryAsync()
        {
            int myGen = ++_historyProbeGeneration;
            try { _historyProbeCts?.Cancel(); } catch { }
            _historyProbeCts?.Dispose();
            _historyProbeCts = new CancellationTokenSource();
            var ct = _historyProbeCts.Token;

            try
            {
                var probes = await _historyService.ProbeAllAsync(ct);
                if (this.IsDisposed || !this.IsHandleCreated || myGen != _historyProbeGeneration || ct.IsCancellationRequested)
                    return;

                _latestHistoryProbes = probes ?? new List<HistoryProbeResult>();
                BindRecentHistoryListBox();
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
            }
        }

        private void BindRecentHistoryListBox()
        {
            if (_lstRecentHistory == null || _lstRecentHistory.IsDisposed) return;

            _lstRecentHistory.BeginUpdate();
            _lstRecentHistory.Items.Clear();
            foreach (var p in _latestHistoryProbes)
                _lstRecentHistory.Items.Add(p);
            _lstRecentHistory.EndUpdate();

            if (_lblEmptyHistoryStatus != null && !_lblEmptyHistoryStatus.IsDisposed)
            {
                if (_latestHistoryProbes.Count == 0)
                    _lblEmptyHistoryStatus.Text = "저장된 최근 기록이 없습니다. 파일을 드래그하거나 아래 버튼으로 열어주세요.";
                else
                {
                    int missingCnt = _latestHistoryProbes.Count(p => p.Status == HistoryAvailabilityStatus.AllMissing);
                    _lblEmptyHistoryStatus.Text = missingCnt > 0
                        ? $"최근 기록 {_latestHistoryProbes.Count}건 (빨간색 {missingCnt}건은 파일 없음)"
                        : $"최근 기록 {_latestHistoryProbes.Count}건 — 클릭하면 바로 불러옵니다.";
                }
            }

            if (_btnClearHistory != null && !_btnClearHistory.IsDisposed)
                _btnClearHistory.Enabled = _latestHistoryProbes.Count > 0;
        }

        private void ToggleRecentHistoryDropdown()
        {
            if (_recentHistoryMenu == null || _btnTopRecentHistory == null) return;

            // 로그가 아직 로드되지 않은 빈 상태에서는 중앙 최근 기록 카드 자체를 토글(중복 드롭다운 방지)
            if ((_validatorRawLogList == null || _validatorRawLogList.Count == 0) &&
                _emptyHistoryOverlay != null && !_emptyHistoryOverlay.IsDisposed)
            {
                _emptyHistoryOverlay.Visible = !_emptyHistoryOverlay.Visible;
                if (_emptyHistoryOverlay.Visible)
                {
                    _emptyHistoryOverlay.BringToFront();
                    RefreshRecentHistoryAsync();
                }
                _btnTopRecentHistory.Text = _emptyHistoryOverlay.Visible ? "↺ 최근 기록 ▲" : "↺ 최근 기록 ▼";
                return;
            }

            // 이미 열려 있을 때 버튼을 다시 누르면 MouseDown에서 닫히고 직후 Click이 들어오므로 재오픈을 막아 토글 완성
            if (_recentHistoryMenu.Visible)
            {
                _recentHistoryMenu.Close();
                return;
            }
            if ((DateTime.UtcNow - _recentMenuClosedUtc).TotalMilliseconds < 250)
                return;

            ShowRecentHistoryDropdown();
        }

        private void ShowRecentHistoryDropdown()
        {
            if (_recentHistoryMenu == null || _btnTopRecentHistory == null) return;
            _recentHistoryMenu.Items.Clear();

            if (_latestHistoryProbes.Count == 0)
            {
                var emptyItem = new ToolStripMenuItem("(최근 분석 기록 없음)") { Enabled = false };
                _recentHistoryMenu.Items.Add(emptyItem);
            }
            else
            {
                foreach (var probe in _latestHistoryProbes)
                {
                    var captured = probe;
                    var item = new ToolStripMenuItem(probe.BuildDisplayLine());
                    if (probe.Status == HistoryAvailabilityStatus.AllMissing)
                        item.ForeColor = Color.Crimson;
                    else if (probe.Status == HistoryAvailabilityStatus.PartialMissing)
                        item.ForeColor = Color.DarkOrange;
                    else if (probe.Status == HistoryAvailabilityStatus.AllAvailableModified)
                        item.ForeColor = Color.SteelBlue;

                    item.Click += async (s, e) => await HandleHistoryEntrySelectedAsync(captured);
                    _recentHistoryMenu.Items.Add(item);
                }

                _recentHistoryMenu.Items.Add(new ToolStripSeparator());
                var clearItem = new ToolStripMenuItem("기록 전체 삭제") { ForeColor = Color.Crimson };
                clearItem.Click += (s, e) => ConfirmAndClearAllHistory();
                _recentHistoryMenu.Items.Add(clearItem);
            }

            _recentHistoryMenu.Show(_btnTopRecentHistory, 0, _btnTopRecentHistory.Height);
            // 백그라운드로 최신 파일 상태도 비동기 재검사
            RefreshRecentHistoryAsync();
        }

        private async Task OpenNewLogDialogAsync()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "새 로그 파일 불러오기";
                ofd.Filter = "Log Files (*.log;*.txt)|*.log;*.txt|All Files (*.*)|*.*";
                ofd.Multiselect = true;
                if (ofd.ShowDialog(this) != DialogResult.OK || ofd.FileNames == null || ofd.FileNames.Length == 0)
                    return;

                await HandleDroppedLogPathsAsync(ofd.FileNames);
            }
        }

        private async Task HandleHistoryEntrySelectedAsync(HistoryProbeResult probe)
        {
            if (probe == null || probe.Entry == null) return;

            // 클릭 시점 최신 상태로 1회 재확인(백그라운드)
            var fresh = await Task.Run(() => LogValidatorHistoryService.ProbeEntry(probe.Entry));
            if (this.IsDisposed || !this.IsHandleCreated) return;

            if (fresh.Status == HistoryAvailabilityStatus.AllMissing)
            {
                var dr = MessageBox.Show(
                    $"로그 파일을 찾을 수 없습니다 (삭제되었거나 이동됨):\n\n" +
                    string.Join("\n", fresh.MissingPaths.Take(5)) +
                    "\n\n이 항목을 최근 기록에서 제거할까요?",
                    "로그 파일 없음",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (dr == DialogResult.Yes)
                {
                    _historyService.RemoveEntry(probe.Entry.Id);
                    RefreshRecentHistoryAsync();
                }
                return;
            }

            if (fresh.Status == HistoryAvailabilityStatus.PartialMissing)
            {
                var dr = MessageBox.Show(
                    $"일부 로그 파일({fresh.MissingPaths.Count}개)을 찾을 수 없습니다:\n" +
                    string.Join("\n", fresh.MissingPaths.Take(3).Select(Path.GetFileName)) +
                    $"\n\n남은 {fresh.ExistingPaths.Count}개 파일만 불러올까요?",
                    "일부 로그 파일 누락",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (dr != DialogResult.Yes) return;
            }

            await HandleDroppedLogPathsAsync(fresh.ExistingPaths.ToArray(), recordHistory: false);

            // [AD2] 저장된 시나리오 폴더 노드까지 복원 후 체크 시나리오 적용 (삭제·개명된 시나리오는 제외하고 안내)
            RestoreCheckedScenariosFromHistory(probe.Entry.ScenarioDirectory, probe.Entry.CheckedScenarioNames);

            // 최신 시각으로 기록 갱신
            RecordCurrentSessionToHistory();

            // [AD3] PartialMissing과 파일 변경이 함께 발생한 경우에도 변경 토스트 안내
            if (fresh.ModifiedPaths.Count > 0)
            {
                ShowToast($"⚠ 저장 이후 수정된 파일({fresh.ModifiedPaths.Count}개)이 포함되어 최신 내용으로 불러왔습니다.", 3500);
            }
        }

        private void RestoreCheckedScenariosFromHistory(string savedScenarioDirectory, List<string> savedNames)
        {
            // [AD2 / AE1] 저장 당시 시나리오 폴더가 존재하면 먼저 선택·로드하고, 사라졌으면 타 폴더 오매칭을 막고 체크 초기화
            if (!string.IsNullOrWhiteSpace(savedScenarioDirectory) && treeScenarioGroup != null)
            {
                var targetNode = FindTreeNodeByDirectory(treeScenarioGroup.Nodes, savedScenarioDirectory);
                if (targetNode == null)
                {
                    olvScenarioRepository.UncheckAll();
                    if (savedNames != null && savedNames.Count > 0)
                        ShowToast("이전 시나리오 폴더를 찾을 수 없어 시나리오 체크를 복원하지 않았습니다.", 3500);
                    return;
                }
                if (treeScenarioGroup.SelectedNode != targetNode)
                {
                    treeScenarioGroup.SelectedNode = targetNode;
                    LoadFilesFromTargetNode(targetNode);
                }
            }

            // [AE1] 저장된 체크 목록이 비어 있는 세션도 이전 화면의 잔류 체크를 반드시 초기화
            olvScenarioRepository.UncheckAll();
            if (savedNames == null || savedNames.Count == 0 || olvScenarioRepository.Objects == null) return;

            var targetSet = new HashSet<string>(savedNames, StringComparer.OrdinalIgnoreCase);
            var available = olvScenarioRepository.Objects.OfType<ScenarioEvaluator>().ToList();
            var toCheck = available.Where(ev => targetSet.Contains(ev.ScenarioName)).ToList();

            if (toCheck.Count > 0)
            {
                olvScenarioRepository.CheckObjects(toCheck);
            }

            int missingScenarioCount = targetSet.Count - toCheck.Count;
            if (missingScenarioCount > 0)
            {
                ShowToast($"이전 시나리오 중 {missingScenarioCount}개가 삭제/변경되어 제외되었습니다.", 3500);
            }
        }

        private static TreeNode FindTreeNodeByDirectory(TreeNodeCollection nodes, string targetDir)
        {
            if (nodes == null || string.IsNullOrWhiteSpace(targetDir)) return null;
            string normalizedTarget = targetDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            foreach (TreeNode node in nodes)
            {
                if (node.Tag is string dir &&
                    string.Equals(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), normalizedTarget, StringComparison.OrdinalIgnoreCase))
                {
                    return node;
                }
                var child = FindTreeNodeByDirectory(node.Nodes, normalizedTarget);
                if (child != null) return child;
            }
            return null;
        }

        private void RecordCurrentSessionToHistory()
        {
            if (_loadedFilePaths == null || _loadedFilePaths.Count == 0) return;
            string scenDir = (treeScenarioGroup.SelectedNode?.Tag as string) ?? string.Empty;
            var checkedNames = olvScenarioRepository.CheckedObjects != null
                ? olvScenarioRepository.CheckedObjects.OfType<ScenarioEvaluator>().Select(e => e.ScenarioName).ToList()
                : new List<string>();

            _historyService.RecordSession(_loadedFilePaths, scenDir, checkedNames);
            RefreshRecentHistoryAsync();
        }

        private void ConfirmAndClearAllHistory()
        {
            var dr = MessageBox.Show(
                "저장된 최근 분석 기록을 모두 삭제하시겠습니까?",
                "기록 전체 삭제",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;

            // [AD1] 진행 중인 비동기 사전 검사를 즉시 무효화·취소해 삭제된 기록이 되살아나는 경합 차단
            _historyProbeGeneration++;
            try { _historyProbeCts?.Cancel(); } catch { }
            _historyProbeCts?.Dispose();
            _historyProbeCts = null;

            _historyService.ClearAll();
            _latestHistoryProbes.Clear();
            BindRecentHistoryListBox();
            ShowToast("✓ 최근 분석 기록이 모두 삭제되었습니다.", 2000);
        }

        private void DisposeRecentHistoryResources()
        {
            _historyProbeGeneration++;
            try { _historyProbeCts?.Cancel(); } catch { }
            _historyProbeCts?.Dispose();
            _historyProbeCts = null;
            _recentHistoryMenu?.Dispose();
            _recentHistoryMenu = null;
        }
    }
}
