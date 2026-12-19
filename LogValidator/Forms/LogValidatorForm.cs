using BrightIdeasSoftware;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;
using GateHelper.LogValidator.Services;
using MaterialSkin;
using MaterialSkin.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace GateHelper.LogValidator
{
    public partial class LogValidatorForm : MaterialForm
    {
        private readonly MaterialSkinManager _skinManager = MaterialSkinManager.Instance;
        private readonly LogValidatorService _logValidatorService = new LogValidatorService(); // 💡 파일 로딩/분류/정렬/검증 서비스

        private List<RawLogModel> _validatorRawLogList = new List<RawLogModel>();
        private List<ScenarioEvaluator> _currentRepositoryList = new List<ScenarioEvaluator>();
        private readonly string _scenarioBaseDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "_meta", "Scenarios");

        private int _currentSelectedStartLineNo = -1;

        // 💡 PerformLogTracking이 설정한 RowFormatter를 저장
        // ApplyFilterToActiveGrid가 이 위에 합성해서 하이라이팅과 필터가 동시에 보이도록 함
        private RowFormatterDelegate _trackingFormatter = null;

        // 💡 텍스트 필터 ▶ 버튼으로 순회 시 현재 위치 추적 (-1이면 아직 시작 안 함)
        private int _filterMatchIndex = -1;

        // 💡 현재 로드된 파일 경로 목록 - UI 표시 및 초기화 판단에 사용
        private readonly List<string> _loadedFilePaths = new List<string>();

        // 💡 파일 목록 패널 컨트롤 (코드에서 동적 생성 - Designer의 tabPage1 위에 올라감)
        private Panel _fileListPanel;
        private FlowLayoutPanel _fileTagContainer;
        private bool _fileListExpanded = false;

        // 💡 유닛 필터 캐시: 드롭 시 UnitID별 로그를 미리 그룹화해두고 선택 시 탭 생성에 활용
        private Dictionary<string, List<RawLogModel>> _unitGroupCache = new Dictionary<string, List<RawLogModel>>();
        private Button _btnUnitFilter;

        // 💡 FormatCell 콜백에서 매번 new Font() 생성을 방지하기 위해 한 번만 생성 후 재사용
        private System.Drawing.Font _boldResultFont;
        private System.Drawing.Font _fileTagFont;

        // 💡 [LV-7 / LV-8] 타이머·비동기 재진입 관리 필드 (폼 종료 시 일괄 정리)
        private System.Windows.Forms.Timer _navDelayTimer;
        private System.Windows.Forms.Timer _flashTimer;
        private System.Windows.Forms.Timer _sideAnimTimer;
        private System.Windows.Forms.Timer _toastWaitTimer;
        private System.Windows.Forms.Timer _filterDebounceTimer;
        private System.Threading.CancellationTokenSource _validationCts;
        private int _validationGeneration = 0;
        private bool _isValidating = false;

        // 💡 사이클 하이라이팅 색상 - 사용자가 팔레트로 변경 가능
        private System.Drawing.Color _highlightColor = System.Drawing.Color.FromArgb(255, 243, 205); // 기본: 연노랑

        // 💡 우측 메뉴 패널 슬라이드 토글용 필드
        private Button _btnSideToggle;
        private bool _sidePanelVisible = false;
        private bool _isSideAnimating = false; // 💡 Enabled 대신 사용하는 애니메이션 중복 클릭 방지 플래그
        private const int SIDE_PANEL_WIDTH = 150;

        public LogValidatorForm()
        {
            InitializeComponent();
            _skinManager.AddFormToManage(this);

            tabPage1.Text = "All Logs";
            // [LV-11] 디자이너에 잔존한 빈 더미 tabPage2 제거
            if (tabControl1.TabPages.Contains(tabPage2))
                tabControl1.TabPages.Remove(tabPage2);

            InitializeValidatorRawLogGridView();
            InitializeScenarioRepositoryGridView();
            InitializeValidationResultGridView();
            InitializeValidatorDropZone();
            InitializeFileListPanel();    // 💡 파일 목록 패널 (tabPage1 상단에 코드로 생성)

            InitializeScenarioTreeViewInterlock();
            InitializeRuntimeFilter();

            btnReset.Click += btnReset_Click;

            InitializeSideToggle();
            InitializeHighlightColorButton(); // 💡 하이라이팅 색상 팔레트 버튼
            ApplyPhase3UiPolish();            // 💡 [LV-11 / LV-13] 필터 툴바 이동·BMP 버튼 텍스트·빈 목록 안내

            ScenarioEventBroker.OnScenarioSaved += OnRuntimeScenarioRefresh;
        }

        /// <summary>
        /// [LV-11 / LV-13] 타이틀바와 겹치던 필터 컨트롤을 좌측 본문 상단 툴바로 이동하고
        /// 빈 드롭존 안내 및 서러게이트 이모지 없는 BMP 버튼 텍스트를 적용합니다.
        /// </summary>
        private void ApplyPhase3UiPolish()
        {
            // 1) txtLogFilter / btnFilterNext를 MaterialForm 타이틀바(Y=10)에서 본문 상단 툴바로 이동
            this.Controls.Remove(txtLogFilter);
            this.Controls.Remove(btnFilterNext);

            var pnlFilterBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                Padding = new Padding(4, 2, 4, 2),
                BackColor = System.Drawing.Color.Transparent
            };

            txtLogFilter.Hint = "Regex Filter (Enter / ▶)";
            txtLogFilter.Location = new System.Drawing.Point(4, 2);
            txtLogFilter.Size = new System.Drawing.Size(260, 48);
            txtLogFilter.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            btnFilterNext.Location = new System.Drawing.Point(270, 6);
            btnFilterNext.Size = new System.Drawing.Size(64, 40);
            btnFilterNext.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            pnlFilterBar.SizeChanged += (s, e) =>
            {
                int w = Math.Max(140, pnlFilterBar.ClientSize.Width - btnFilterNext.Width - 18);
                txtLogFilter.Width = w;
                btnFilterNext.Left = txtLogFilter.Right + 6;
            };

            pnlFilterBar.Controls.Add(txtLogFilter);
            pnlFilterBar.Controls.Add(btnFilterNext);
            splitContainer1.Panel1.Controls.Add(pnlFilterBar);
            pnlFilterBar.BringToFront();
            tabControl1.BringToFront();

            // 2) 빈 로그 그리드 드래그 안내 문구
            olvValidatorRawLog.EmptyListMsg = "여기에 로그 파일(.log, .txt) 또는 폴더를 드래그 앤 드롭하세요.";

            // 3) [LV-13] 서러게이트 이모지 → BMP 기호 통일
            materialButton1.Text = "▶ Validation";
            btnReset.Text = "↻ Reset";
            btnOpenFolder.Text = "■ Open Folder";
            btnOpenScenarioEditor.Text = "◈ Scenario Editor";
            btnClose.Text = "✕ Close";
        }

        #region [1. Grid Setup & Context Menu]

        private void InitializeValidatorRawLogGridView()
        {
            olvValidatorRawLog.Columns.Clear();
            olvValidatorRawLog.Font = new System.Drawing.Font("Malgun Gothic", 10.5f, System.Drawing.FontStyle.Regular);

            var colLineNo = new OLVColumn("Line", "LineNo") { Width = 55, TextAlign = HorizontalAlignment.Center };
            var colTime = new OLVColumn("Time", "LogTime") { Width = 110, TextAlign = HorizontalAlignment.Center };
            var colSourceFile = new OLVColumn("Source File", "SourceFileName") { Width = 155, TextAlign = HorizontalAlignment.Center };
            var colMessage = new OLVColumn("Log Message", "LogMessage") { Width = 750 };

            // 💡 LogTime을 HH:mm:ss.fff 형식으로 표시 (날짜 제외)
            // MinValue(파싱 실패)인 경우 빈 문자열로 표시
            colTime.AspectGetter = row =>
            {
                if (row is RawLogModel log)
                    return log.LogTime == DateTime.MinValue ? "" : log.LogTime.ToString("HH:mm:ss.fff");
                return "";
            };

            olvValidatorRawLog.Columns.AddRange(new ColumnHeader[] { colLineNo, colTime, colMessage, colSourceFile });
            olvValidatorRawLog.View = View.Details;
            olvValidatorRawLog.FullRowSelect = true;
            olvValidatorRawLog.GridLines = true;
            olvValidatorRawLog.ShowItemToolTips = false;

            // 💡 Time Jump UI: Designer에서 만든 컨트롤에 이벤트 연결
            InitializeTimeJumpUI();
        }

        private void InitializeTimeJumpUI()
        {
            // 💡 btnTimeJump 클릭 시 cmbDateFilter(날짜) + dtpTimeJump(시간) 조합으로 점프
            btnTimeJump.Click += (s, e) =>
            {
                if (_validatorRawLogList == null || _validatorRawLogList.Count == 0)
                {
                    MessageBox.Show("로드된 로그가 없습니다.\n먼저 로그 파일을 드롭해 주세요.",
                        "Jump 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (cmbDateFilter.SelectedItem == null)
                {
                    MessageBox.Show("날짜가 선택되지 않았습니다.\n날짜 목록에서 선택해 주세요.",
                        "Jump 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                DateTime selectedDate = (DateTime)cmbDateFilter.SelectedItem;
                TimeSpan selectedTime = dtpTimeJump.Value.TimeOfDay;
                DateTime target = selectedDate.Date + selectedTime;

                // 💡 현재 활성 탭의 로그 목록에서 탐색 (유닛탭이면 해당 유닛 로그만)
                var activeList = GetActiveLogList();
                var activeGrid = GetActiveGrid();

                RawLogModel closest = null;
                TimeSpan minDiff = TimeSpan.MaxValue;

                foreach (var log in activeList)
                {
                    if (log.LogTime == DateTime.MinValue) continue;
                    TimeSpan diff = (log.LogTime - target).Duration();
                    if (diff < minDiff) { minDiff = diff; closest = log; }
                }

                if (closest == null)
                {
                    MessageBox.Show("시간 정보가 있는 로그를 찾을 수 없습니다.\n파싱 가능한 로그가 없는 것 같습니다.",
                        "Jump 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int idx = activeList.IndexOf(closest);
                activeGrid.SelectedObject = closest;

                int visibleRows = activeGrid.Height / Math.Max(1, activeGrid.RowHeightEffective);
                int centeredTop = idx - (visibleRows / 2);
                activeGrid.TopItemIndex = Math.Max(0, centeredTop);
                activeGrid.Focus();

                FlashJumpedRow(closest);
            };
        }

        /// <summary>
        /// Time Jump로 이동한 행을 짧게 깜빡여 시각적으로 강조합니다.
        /// 해당 행은 SelectedObject로 선택되어 있어서 시스템 강조색(파란색)이 RowFormatter보다
        /// 위에 그려지므로, 선택 상태에서도 보이도록 SelectedBackColor 자체를 잠깐 바꿉니다.
        /// 검증 결과 하이라이팅(PerformLogTracking)이 켜져 있는 경우를 위해
        /// 깜빡임 종료 후 이전 RowFormatter와 선택색을 그대로 복원합니다.
        /// </summary>
        private void FlashJumpedRow(RawLogModel targetRow)
        {
            // 💡 현재 활성 탭의 그리드에 깜빡임 적용
            var activeGrid = GetActiveGrid();

            var flashColor = System.Drawing.Color.FromArgb(255, 140, 0);
            var normalColor = activeGrid.BackColor;

            var previousFormatter = activeGrid.RowFormatter;
            bool hadCustomHighlight = activeGrid.UseCustomSelectionColors;
            var previousHighlightBack = activeGrid.SelectedBackColor;
            var previousHighlightFore = activeGrid.SelectedForeColor;

            int blinkCount = 0;
            const int MAX_BLINKS = 4;

            _flashTimer?.Stop();
            _flashTimer?.Dispose();
            _flashTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _flashTimer.Tick += (s, e) =>
            {
                if (this.IsDisposed || activeGrid.IsDisposed)
                {
                    _flashTimer?.Stop();
                    _flashTimer?.Dispose();
                    _flashTimer = null;
                    return;
                }

                bool isOn = (blinkCount % 2 == 0);

                activeGrid.UseCustomSelectionColors = true;
                activeGrid.SelectedBackColor = isOn ? flashColor : normalColor;
                activeGrid.SelectedForeColor = System.Drawing.Color.Black;

                activeGrid.RowFormatter = row =>
                {
                    if (row.RowObject == targetRow)
                    {
                        row.BackColor = isOn ? flashColor : normalColor;
                        row.ForeColor = System.Drawing.Color.Black;
                    }
                    else
                    {
                        previousFormatter?.Invoke(row);
                    }
                };
                activeGrid.BuildList(true);

                blinkCount++;
                if (blinkCount >= MAX_BLINKS)
                {
                    _flashTimer?.Stop();
                    _flashTimer?.Dispose();
                    _flashTimer = null;

                    activeGrid.UseCustomSelectionColors = hadCustomHighlight;
                    activeGrid.SelectedBackColor = previousHighlightBack;
                    activeGrid.SelectedForeColor = previousHighlightFore;
                    activeGrid.RowFormatter = previousFormatter;
                    activeGrid.BuildList(true);
                }
            };
            _flashTimer.Start();
        }

        /// <summary>
        /// 로그 드롭 후 cmbDateFilter에 날짜 목록을 채웁니다.
        /// 항상 표시하고, 날짜가 1개면 자동 선택됩니다.
        /// </summary>
        private void RefreshDateFilter()
        {
            cmbDateFilter.Items.Clear();

            if (_validatorRawLogList == null || _validatorRawLogList.Count == 0) return;

            // 💡 로그에서 유효한 날짜만 추출 → 중복 제거 → 오름차순 정렬
            var dates = _validatorRawLogList
                .Where(l => l.LogTime != DateTime.MinValue)
                .Select(l => l.LogTime.Date)
                .Distinct()
                .OrderBy(d => d)
                .ToList();

            // 💡 "MM/dd (ddd)" 형식으로 표시하기 위해 FormattingEnabled + Format 이벤트 사용
            // Format 이벤트는 최초 1회만 등록 (중복 등록 방지)
            cmbDateFilter.FormattingEnabled = true;
            cmbDateFilter.Format -= CmbDateFilter_Format;
            cmbDateFilter.Format += CmbDateFilter_Format;

            foreach (var date in dates)
                cmbDateFilter.Items.Add(date);

            if (cmbDateFilter.Items.Count > 0)
                cmbDateFilter.SelectedIndex = 0;
        }

        private void CmbDateFilter_Format(object sender, ListControlConvertEventArgs e)
        {
            if (e.Value is DateTime d)
                e.Value = d.ToString("MM/dd (ddd)");
        }

        private void InitializeScenarioRepositoryGridView()
        {
            olvScenarioRepository.Columns.Clear();
            olvScenarioRepository.Font = new System.Drawing.Font("Malgun Gothic", 10.5f, System.Drawing.FontStyle.Bold);
            olvScenarioRepository.RowHeight = 30;
            olvScenarioRepository.CheckBoxes = true;
            olvScenarioRepository.ShowGroups = false; // 그룹화 중복 타이틀 제거 락
            olvScenarioRepository.ShowItemToolTips = false;

            var colName = new OLVColumn("Scenario Unit Name", "ScenarioName") { Width = olvScenarioRepository.Width - 40 };

            olvScenarioRepository.Columns.AddRange(new ColumnHeader[] { colName });
            olvScenarioRepository.View = View.Details;
            olvScenarioRepository.FullRowSelect = true; // 💡 행 전체 선택 활성화로 1클릭 영역 인프라 확보
            olvScenarioRepository.GridLines = true;

            // 💡 [우클릭 편집기 소환 인터락 셋업]
            InitializeRepositoryContextMenu();

            // 존재하지 않는 속성들을 전면 폐기하고, 순정 CellClick 이벤트 내에서 
            // 사용자가 체크박스 기호 자체를 누르든, 우측 글자나 빈 여백을 누르든 
            // 중복 연산 버그 없이 정확히 '단 1회'만 토글되도록 인터락을 락인(Lock-in)합니다.
            olvScenarioRepository.CellClick += (s, e) =>
            {
                if (e.Model is ScenarioEvaluator selectedEval)
                {
                    // 마우스 우클릭 시에는 체크박스가 돌지 않도록 좌클릭 분기 가드
                    if (Control.MouseButtons == MouseButtons.Left)
                    {
                        // 현재 대상 객체의 체크 상태를 조사
                        bool isChecked = olvScenarioRepository.IsChecked(selectedEval);

                        if (isChecked)
                        {
                            olvScenarioRepository.UncheckObject(selectedEval);
                        }
                        else
                        {
                            olvScenarioRepository.CheckObject(selectedEval);
                        }

                        // 변경된 그래픽 상태를 UI 스레드 레이어에 즉시 새로고침
                        olvScenarioRepository.RefreshObject(selectedEval);

                        // 💡 [핵심 인터락 가드] 컴포넌트 내부의 순정 체크 트리거가 
                        // 후속으로 중복 가동되어 상태를 다시 뒤집는 현상을 완벽히 차단합니다.
                        e.Handled = true;
                    }
                }
            };
        }

        private void InitializeRepositoryContextMenu()
        {
            var cms = new ContextMenuStrip();

            // 💡 View Steps: 시나리오 스텝 구성을 읽기 전용 팝업으로 빠르게 확인
            var menuViewSteps = new ToolStripMenuItem("View Steps", null, (s, e) =>
            {
                var selected = olvScenarioRepository.SelectedObject as ScenarioEvaluator;
                if (selected == null) return;
                if (treeScenarioGroup.SelectedNode?.Tag == null) return;

                string dir = treeScenarioGroup.SelectedNode.Tag.ToString();
                string fullPath = Path.Combine(dir, $"{selected.ScenarioName}.json");
                if (!File.Exists(fullPath)) return;

                string json = File.ReadAllText(fullPath);
                var steps = System.Text.Json.JsonSerializer.Deserialize<List<ScenarioStepModel>>(
                    json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (steps == null || steps.Count == 0) return;

                ShowStepPreview(selected.ScenarioName, steps);
            });

            var menuEdit = new ToolStripMenuItem("시나리오 편집 (Edit)", null, (s, e) =>
            {
                if (olvScenarioRepository.SelectedObject == null) return;

                var selected = olvScenarioRepository.SelectedObject as ScenarioEvaluator;
                if (selected == null) return;

                if (treeScenarioGroup.SelectedNode == null || treeScenarioGroup.SelectedNode.Tag == null) return;
                string currentActiveDirectory = treeScenarioGroup.SelectedNode.Tag.ToString();
                string fullPath = Path.Combine(currentActiveDirectory, $"{selected.ScenarioName}.json");

                LogScenarioForm scenarioForm = new LogScenarioForm(fullPath);
                scenarioForm.Show();
            });

            cms.Opening += (s, e) =>
            {
                bool has = (olvScenarioRepository.SelectedObject != null);
                menuViewSteps.Enabled = has;
                menuEdit.Enabled = has;
            };

            cms.Items.Add(menuViewSteps);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuEdit);
            olvScenarioRepository.ContextMenuStrip = cms;
        }

        /// <summary>
        /// 시나리오 스텝 미리보기 팝업을 표시합니다.
        /// 읽기 전용으로 스텝 구성을 빠르게 확인하는 용도입니다.
        /// </summary>
        // 💡 Step Preview 중복 방지: 같은 시나리오 팝업이 여러 개 열리지 않도록 추적
        private readonly Dictionary<string, Form> _openPreviews = new Dictionary<string, Form>();

        private void ShowStepPreview(string scenarioName, List<ScenarioStepModel> steps)
        {
            // 이미 열려있으면 앞으로 가져오기
            if (_openPreviews.TryGetValue(scenarioName, out var existing) && !existing.IsDisposed)
            {
                existing.BringToFront();
                return;
            }

            var popup = new Form
            {
                Text = $"Step Preview — {scenarioName}",
                Size = new System.Drawing.Size(820, 480),
                StartPosition = FormStartPosition.Manual,
                FormBorderStyle = FormBorderStyle.SizableToolWindow,
                Font = new System.Drawing.Font("Malgun Gothic", 9.5f),
                TopMost = true,
                // 💡 테마 색상 적용 - 다크/라이트 모두 대응
                BackColor = this.BackColor,
                ForeColor = this.ForeColor,
            };

            var olv = new ObjectListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                ShowGroups = false,
                Font = new System.Drawing.Font("Malgun Gothic", 9.5f),
                // 💡 메인 그리드와 동일한 색상 이어받기
                BackColor = olvValidatorRawLog.BackColor,
                ForeColor = olvValidatorRawLog.ForeColor,
            };

            var colStep = new OLVColumn("Step", "StepNo") { Width = 48, TextAlign = HorizontalAlignment.Center };
            var colEvent = new OLVColumn("Event Name", "EventName") { Width = 180 };
            var colPattern = new OLVColumn("Masking Pattern", "MaskingPattern") { Width = 300 };
            var colDir = new OLVColumn("Dir", "Direction") { Width = 55, TextAlign = HorizontalAlignment.Center };
            var colOpt = new OLVColumn("Opt", "IsOptional") { Width = 40, TextAlign = HorizontalAlignment.Center };
            var colTimeout = new OLVColumn("Timeout", "TimeoutSeconds") { Width = 62, TextAlign = HorizontalAlignment.Center };
            var colGroup = new OLVColumn("Group", "GroupId") { Width = 60, TextAlign = HorizontalAlignment.Center };

            // 💡 1번: TX/RX 대신 화살표로 표시
            // TX = EQP → SERVER (오른쪽 화살표 →)
            // RX = SERVER → EQP (왼쪽 화살표 ←)
            colDir.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                if (st == null) return "";
                return st.Direction?.ToUpper() == "TX" ? "→" : "←";
            };

            // Optional — true면 O, false면 빈칸
            colOpt.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                return (st != null && st.IsOptional) ? "O" : "";
            };

            // Timeout — 0이면 빈칸
            colTimeout.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                return (st != null && st.TimeoutSeconds > 0) ? $"{st.TimeoutSeconds}s" : "";
            };

            // Group — 0이면 빈칸, 양수면 "AND 1" / "OR 1" 형태
            colGroup.AspectGetter = row =>
            {
                var st = row as ScenarioStepModel;
                if (st == null || st.GroupId <= 0) return "";
                return $"{st.GroupType ?? "AND"} {st.GroupId}";
            };

            olv.AllColumns.AddRange(new[] { colStep, colEvent, colPattern, colDir, colOpt, colTimeout, colGroup });
            olv.RebuildColumns();

            // 💡 그룹 스텝 배경색 표시 (편집기와 동일한 팔레트)
            var groupColors = new[]
            {
                System.Drawing.Color.FromArgb(210, 235, 255),
                System.Drawing.Color.FromArgb(210, 250, 210),
                System.Drawing.Color.FromArgb(255, 238, 190),
                System.Drawing.Color.FromArgb(255, 210, 235),
                System.Drawing.Color.FromArgb(235, 210, 255),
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
                row.ForeColor = System.Drawing.Color.Black;
            };

            olv.SetObjects(steps);
            olv.BuildList(true);

            var btnClose = new Button
            {
                Text = "Close",
                Dock = DockStyle.Bottom,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                Font = new System.Drawing.Font("Malgun Gothic", 9f),
            };
            btnClose.Click += (s, e) => popup.Close();

            var lblCount = new Label
            {
                Text = $"Total {steps.Count} steps",
                Dock = DockStyle.Bottom,
                Height = 22,
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 0, 0),
                ForeColor = System.Drawing.Color.Gray,
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f),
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

            popup.Show(this);
            popup.Location = new System.Drawing.Point(
                this.Left + (this.Width - popup.Width) / 2,
                this.Top + (this.Height - popup.Height) / 2
            );
        }

        private void InitializeValidationResultGridView()
        {
            olvValidationResult.Columns.Clear();
            olvValidationResult.Font = new System.Drawing.Font("Malgun Gothic", 10.5f, System.Drawing.FontStyle.Bold);
            olvValidationResult.RowHeight = 35;
            olvValidationResult.ShowGroups = false;
            olvValidationResult.ShowItemToolTips = false;

            // 💡 FormatCell에서 재사용할 Bold 폰트를 여기서 1회만 생성
            // FormatCell은 스크롤/리페인트마다 호출되므로 매번 new Font()를 생성하면 GDI 핸들이 누적됨
            _boldResultFont = new System.Drawing.Font(olvValidationResult.Font, System.Drawing.FontStyle.Bold);

            // [컬럼 명세]
            var colName = new OLVColumn("Scenario Name", "ScenarioName") { Width = 220 };
            colName.AspectGetter = row => row is ScenarioEvaluator ? ((ScenarioEvaluator)row).ScenarioName : ((StepValidationReport)row).StepDisplayHeader;

            var colStatus = new OLVColumn("Status", "Status") { Width = 100, TextAlign = HorizontalAlignment.Center };
            colStatus.AspectGetter = row => row is ScenarioEvaluator ? ((ScenarioEvaluator)row).Status.ToString().ToUpper() : ((StepValidationReport)row).StepStatus?.ToUpper();

            var colProgress = new OLVColumn("Progress", "Progress") { Width = 130, TextAlign = HorizontalAlignment.Center };
            colProgress.AspectGetter = row => row is ScenarioEvaluator ? ((ScenarioEvaluator)row).Progress : ((StepValidationReport)row).StepProgress;

            var colMsg = new OLVColumn("Validation Message", "Message") { Width = 450 };
            colMsg.AspectGetter = row => row is ScenarioEvaluator ? ((ScenarioEvaluator)row).Message : ((StepValidationReport)row).StepMessage;

            olvValidationResult.Columns.AddRange(new ColumnHeader[] { colName, colStatus, colProgress, colMsg });
            olvValidationResult.View = View.Details;
            olvValidationResult.FullRowSelect = true;
            olvValidationResult.GridLines = true;

            olvValidationResult.UseCellFormatEvents = true;
            olvValidationResult.OwnerDraw = true;

            // [통합 스타일 엔진: 행 배경색 + 텍스트 강조]
            olvValidationResult.FormatCell += (s, e) =>
            {
                // 1. 부모 행 배경색 (연빨강/연초록) + [LV-11] 다크 테마 가독성을 위해 검정 글씨 명시
                if (e.Model is ScenarioEvaluator parentRow)
                {
                    if (parentRow.Status == EvaluationResultStatus.FAILED)
                    {
                        e.SubItem.BackColor = System.Drawing.Color.FromArgb(255, 218, 218);
                        e.SubItem.ForeColor = System.Drawing.Color.Black;
                    }
                    else if (parentRow.Status == EvaluationResultStatus.SUCCESS)
                    {
                        e.SubItem.BackColor = System.Drawing.Color.FromArgb(224, 255, 224);
                        e.SubItem.ForeColor = System.Drawing.Color.Black;
                    }
                }

                // 2. Status 셀 텍스트 강조 (뱃지 배경 없음)
                if (e.Column == colStatus)
                {
                    if (e.Model is ScenarioEvaluator parent)
                    {
                        if (parent.Status == EvaluationResultStatus.FAILED)
                        {
                            e.SubItem.ForeColor = System.Drawing.Color.FromArgb(220, 53, 69);
                            e.SubItem.Font = _boldResultFont;
                        }
                        else if (parent.Status == EvaluationResultStatus.SUCCESS)
                        {
                            e.SubItem.ForeColor = System.Drawing.Color.MediumSeaGreen;
                            e.SubItem.Font = _boldResultFont;
                        }
                    }
                    else if (e.Model is StepValidationReport child)
                    {
                        if (child.StepStatus == "FAILED")
                        {
                            e.SubItem.ForeColor = System.Drawing.Color.FromArgb(176, 42, 55);
                            e.SubItem.Font = _boldResultFont;
                        }
                    }
                }
            };

            // [트리 파이프라인]
            olvValidationResult.CanExpandGetter = row => (row is ScenarioEvaluator parent) && parent.StepReports.Count > 0;
            olvValidationResult.ChildrenGetter = row => (row is ScenarioEvaluator parent) ? parent.StepReports : null;

            // [더블클릭 및 핫키]
            EventHandler handleSelect = (s, e) =>
            {
                var selected = olvValidationResult.SelectedObject;
                if (selected is ScenarioEvaluator parent)
                {
                    olvValidationResult.ToggleExpansion(parent);
                    if (parent.StepReports.Count > 0) olvValidationResult.SelectedObject = parent.StepReports[0];
                }
                else if (selected is StepValidationReport child)
                {
                    PerformLogTracking(child);
                }
            };

            olvValidationResult.DoubleClick += handleSelect;
            _navDelayTimer = new System.Windows.Forms.Timer { Interval = 50 };
            _navDelayTimer.Tick += (st, et) =>
            {
                _navDelayTimer.Stop();
                if (this.IsDisposed || olvValidationResult.IsDisposed) return;
                // [LV-11] 방향키 탐색 시에는 자식 사이클만 추적하고 부모 행 자동 접힘/펼침은 유발하지 않음
                if (olvValidationResult.SelectedObject is StepValidationReport child)
                {
                    PerformLogTracking(child);
                }
            };
            olvValidationResult.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
                {
                    _navDelayTimer.Stop();
                    _navDelayTimer.Start();
                }
            };
        }

        // 💡 핫키 및 더블클릭 공통 로직 추출
        /// <summary>
        /// 현재 사용자가 보고 있는 탭의 그리드를 반환합니다.
        /// 유닛 탭이 선택된 경우 해당 탭의 그리드를, 전체탭이면 olvValidatorRawLog를 반환합니다.
        /// 텍스트 필터, 하이라이팅, Time Jump 등 모든 그리드 조작에 이 메서드를 통해 일관되게 적용합니다.
        /// </summary>
        private ObjectListView GetActiveGrid()
        {
            if (tabControl1.SelectedIndex > 0 && tabControl1.SelectedTab != null)
            {
                var subGrid = tabControl1.SelectedTab.Controls.OfType<ObjectListView>().FirstOrDefault();
                if (subGrid != null) return subGrid;
            }
            return olvValidatorRawLog;
        }

        /// <summary>
        /// 현재 활성 그리드에서 표시 중인 로그 목록을 반환합니다.
        /// 유닛 탭이면 해당 유닛의 캐시 데이터를, 전체탭이면 전체 로그를 반환합니다.
        /// </summary>
        private List<RawLogModel> GetActiveLogList()
        {
            if (tabControl1.SelectedIndex > 0 && tabControl1.SelectedTab != null)
            {
                string unitId = tabControl1.SelectedTab.Text;
                if (_unitGroupCache.ContainsKey(unitId))
                    return _unitGroupCache[unitId];
            }
            return _validatorRawLogList;
        }

        private void PerformLogTracking(StepValidationReport childReport)
        {
            if (childReport == null || childReport.StartLineNo <= 0) return;

            _currentSelectedStartLineNo = childReport.StartLineNo;

            var matchedLinesSet = new HashSet<(int, string)>(childReport.MatchedLineNumbers ?? new List<(int, string)>());

            // 💡 현재 활성 탭의 그리드와 로그 목록 기준으로 탐색
            var activeGrid = GetActiveGrid();
            var activeList = GetActiveLogList();

            int targetJumpIndex = -1;
            for (int i = 0; i < activeList.Count; i++)
            {
                var l = activeList[i];
                if (l != null && l.LineNo == childReport.StartLineNo && l.SourceFileName == childReport.StartSourceFileName)
                {
                    targetJumpIndex = i;
                    break;
                }
            }

            // 💡 현재 탭에서 매칭 행이 없으면 전체탭으로 자동 전환 후 재탐색
            if (targetJumpIndex == -1 && tabControl1.SelectedIndex > 0)
            {
                tabControl1.SelectedIndex = 0;
                activeGrid = olvValidatorRawLog;
                activeList = _validatorRawLogList;

                for (int i = 0; i < activeList.Count; i++)
                {
                    var l = activeList[i];
                    if (l != null && l.LineNo == childReport.StartLineNo && l.SourceFileName == childReport.StartSourceFileName)
                    {
                        targetJumpIndex = i;
                        break;
                    }
                }
            }

            if (targetJumpIndex != -1)
            {
                activeGrid.SelectedObject = null;

                // 💡 하이라이팅 RowFormatter를 _trackingFormatter에 저장
                // ApplyFilterToActiveGrid가 이 위에 합성해서 필터와 동시 동작 가능
                // 💡 RowFormatter 속성에 람다 설정 후 속성값을 _trackingFormatter에 저장
                // RowFormatterDelegate 타입 불일치 방지를 위해 직접 람다 할당 대신 속성 경유
                activeGrid.RowFormatter = rowObject =>
                {
                    var logModel = rowObject.RowObject as RawLogModel;
                    if (logModel != null)
                    {
                        bool isMatched = matchedLinesSet.Contains((logModel.LineNo, logModel.SourceFileName));
                        rowObject.BackColor = isMatched ? _highlightColor : activeGrid.BackColor;
                        rowObject.ForeColor = isMatched ? System.Drawing.Color.Black : activeGrid.ForeColor;
                    }
                };
                _trackingFormatter = activeGrid.RowFormatter;

                activeGrid.BuildList(true);

                int visibleRows = activeGrid.Height / Math.Max(1, activeGrid.RowHeightEffective);
                int centeredTop = targetJumpIndex - (visibleRows / 2);
                activeGrid.TopItemIndex = Math.Max(0, centeredTop);

                activeGrid.BuildList(true);
                activeGrid.Invalidate();
            }
        }

        private void InitializeValidatorDropZone()
        {
            olvValidatorRawLog.AllowDrop = true;

            olvValidatorRawLog.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
                else e.Effect = DragDropEffects.None;
            };

            // 💡 async void: UI 이벤트 핸들러에서 async를 쓸 때는 async void가 올바른 패턴
            olvValidatorRawLog.DragDrop += async (s, e) =>
            {
                string[] droppedPaths = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (droppedPaths == null || droppedPaths.Length == 0) return;

                try
                {
                    Cursor.Current = Cursors.WaitCursor;
                    ResetAllLogData();
                    _validatorRawLogList = await _logValidatorService.LoadLogFilesAsync(droppedPaths);
                    _loadedFilePaths.AddRange(droppedPaths);

                    olvValidatorRawLog.BeginUpdate();
                    olvValidatorRawLog.SetObjects(_validatorRawLogList);
                    olvValidatorRawLog.EndUpdate();

                    LogValidatorConfigManager.Load();
                    BuildUnitTabsAndGrids(_validatorRawLogList);
                    UpdateFileListPanel();
                    RefreshDateFilter(); // 💡 날짜 콤보박스 갱신

                    if (_logValidatorService.LastLoadWarnings.Count > 0)
                    {
                        ShowToast($"⚠ {_logValidatorService.LastLoadWarnings.Count}개 파일 로드 건너뜀 (잠금/권한 오류)", 4000);
                    }
                }
                catch (Exception ex)
                {
                    olvValidatorRawLog.EndUpdate();
                    MessageBox.Show($"로그 로드 오류:\n{ex.Message}", "Drop Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    // 💡 finally: 예외가 발생해도 커서가 WaitCursor에 멈추지 않도록 보장
                    Cursor.Current = Cursors.Default;
                }
            };
        }

        // 💡 Designer에서 만든 btnReset과 연결되는 클릭 핸들러
        private void btnReset_Click(object sender, EventArgs e)
        {
            if (_validatorRawLogList == null || _validatorRawLogList.Count == 0) return;

            var result = MessageBox.Show(
                "로드된 모든 로그와 검증 결과를 초기화합니다.\n계속하시겠습니까?",
                "초기화 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result != DialogResult.Yes) return;

            ResetAllLogData();
            UpdateFileListPanel();
            ShowToast("✓ 초기화되었습니다");
        }

        // 💡 우측 메뉴 슬라이드 토글
        // ─────────────────────────────────────────────
        private void InitializeHighlightColorButton()
        {
            // 💡 팔레트 버튼: panel1 오른쪽 끝에 배치 (Abnormal Logs 레이블 왼쪽)
            // 클릭 시 ColorDialog → 선택한 색으로 하이라이팅 + 텍스트 필터 색상 동시 변경
            var btnColor = new Button
            {
                Size = new System.Drawing.Size(28, 28),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                BackColor = _highlightColor,
                Text = "■",
                Font = new System.Drawing.Font("Malgun Gothic", 10f, System.Drawing.FontStyle.Bold),
            };
            btnColor.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(180, 180, 180);
            btnColor.FlatAppearance.BorderSize = 1;

            // [LV-11] pnlTimeJump 우측에 상대 배치해 좁은 화면에서도 겹침 원천 차단
            btnColor.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            btnColor.Location = new System.Drawing.Point(
                pnlTimeJump.Right + 8,
                (panel1.Height - btnColor.Height) / 2
            );
            panel1.SizeChanged += (s, e) =>
                btnColor.Location = new System.Drawing.Point(
                    pnlTimeJump.Right + 8,
                    (panel1.Height - btnColor.Height) / 2);

            btnColor.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog())
                {
                    dlg.Color = _highlightColor;
                    dlg.FullOpen = true; // 전체 팔레트 표시
                    dlg.AnyColor = true;
                    dlg.CustomColors = new[] { _highlightColor.ToArgb() };

                    if (dlg.ShowDialog() != DialogResult.OK) return;

                    _highlightColor = dlg.Color;
                    btnColor.BackColor = _highlightColor;

                    // 이미 하이라이팅된 상태라면 즉시 갱신
                    if (_currentSelectedStartLineNo > 0)
                    {
                        var activeGrid = GetActiveGrid();
                        activeGrid.BuildList(true);
                    }

                    // 텍스트 필터 하이라이팅도 갱신
                    ApplyFilterToActiveGrid();
                }
            };

            panel1.Controls.Add(btnColor);
            btnColor.BringToFront();
        }

        private void InitializeSideToggle()
        {
            _btnSideToggle = new Button
            {
                Text = "〈",
                Font = new System.Drawing.Font("Malgun Gothic", 8f, System.Drawing.FontStyle.Bold),
                Size = new System.Drawing.Size(16, 80),
                FlatStyle = FlatStyle.Flat,
                BackColor = System.Drawing.Color.FromArgb(70, 100, 160),
                ForeColor = System.Drawing.Color.White,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right,
            };
            _btnSideToggle.FlatAppearance.BorderSize = 0;
            _btnSideToggle.Click += (s, e) => ToggleSidePanel();

            splitContainer2.Panel2.Controls.Add(_btnSideToggle);
            _btnSideToggle.BringToFront();

            // [LV-11] 초기 상태: 핵심 액션 패널(Validation/Reset 등) 기본 펼침 (발견성 개선)
            _btnSideToggle.Text = "〉";
            panel2.Visible = true;
            panel2.Width = SIDE_PANEL_WIDTH;
            _sidePanelVisible = true;
        }

        private void ToggleSidePanel()
        {
            // 💡 Enabled=false 대신 플래그로 중복 클릭 방지
            // Button.Enabled=false는 WinForms가 BackColor를 무시하고 강제로 회색 표시하는 문제가 있음
            if (_isSideAnimating) return;
            _isSideAnimating = true;

            _sidePanelVisible = !_sidePanelVisible;
            _btnSideToggle.Text = _sidePanelVisible ? "〉" : "〈";

            if (_sidePanelVisible)
            {
                panel2.Width = 0;
                panel2.Visible = true;
                AnimateSidePanel(opening: true);
            }
            else
            {
                AnimateSidePanel(opening: false);
            }
        }

        private void AnimateSidePanel(bool opening)
        {
            const int STEP = 15;
            const int INTERVAL = 10;

            _sideAnimTimer?.Stop();
            _sideAnimTimer?.Dispose();
            _sideAnimTimer = new System.Windows.Forms.Timer { Interval = INTERVAL };
            _sideAnimTimer.Tick += (s, e) =>
            {
                if (this.IsDisposed || panel2.IsDisposed)
                {
                    _sideAnimTimer?.Stop();
                    _sideAnimTimer?.Dispose();
                    _sideAnimTimer = null;
                    _isSideAnimating = false;
                    return;
                }

                if (opening)
                {
                    int next = panel2.Width + STEP;
                    if (next >= SIDE_PANEL_WIDTH)
                    {
                        panel2.Width = SIDE_PANEL_WIDTH;
                        _sideAnimTimer.Stop();
                        _sideAnimTimer.Dispose();
                        _sideAnimTimer = null;
                        _isSideAnimating = false;
                    }
                    else
                    {
                        panel2.Width = next;
                    }
                }
                else
                {
                    int next = panel2.Width - STEP;
                    if (next <= 0)
                    {
                        panel2.Width = 0;
                        panel2.Visible = false;
                        _sideAnimTimer.Stop();
                        _sideAnimTimer.Dispose();
                        _sideAnimTimer = null;
                        _isSideAnimating = false;
                    }
                    else
                    {
                        panel2.Width = next;
                    }
                }
            };
            _sideAnimTimer.Start();
        }

        // ─────────────────────────────────────────────
        // 💡 파일 목록 패널: tabPage1(전체 탭) 상단에 접이식 UI로 추가
        // ─────────────────────────────────────────────
        private void InitializeFileListPanel()
        {
            const int TOGGLE_HEIGHT = 24;

            // 토글 헤더 버튼 ([LV-11] 다크/라이트 테마 대응)
            bool isDarkTheme = _skinManager.Theme == MaterialSkinManager.Themes.DARK;
            var btnToggle = new Button
            {
                Text = "▶  로드된 파일  (0개)",
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f),
                Height = TOGGLE_HEIGHT,
                FlatStyle = FlatStyle.Flat,
                BackColor = isDarkTheme ? System.Drawing.Color.FromArgb(52, 56, 62) : System.Drawing.Color.FromArgb(245, 245, 245),
                ForeColor = isDarkTheme ? System.Drawing.Color.FromArgb(220, 225, 232) : System.Drawing.Color.FromArgb(80, 80, 80),
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 0, 0),
                Cursor = Cursors.Hand,
                Dock = DockStyle.Top
            };
            btnToggle.FlatAppearance.BorderColor = isDarkTheme ? System.Drawing.Color.FromArgb(75, 80, 88) : System.Drawing.Color.FromArgb(210, 210, 210);
            btnToggle.FlatAppearance.BorderSize = 1;
            btnToggle.Name = "btnFileListToggle";

            // 파일 태그가 들어갈 FlowLayoutPanel (초기에는 숨김)
            _fileTagContainer = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(4),
                BackColor = isDarkTheme ? System.Drawing.Color.FromArgb(42, 46, 52) : System.Drawing.Color.FromArgb(250, 250, 250),
                Visible = false,
                Dock = DockStyle.Top
            };

            // 💡 Dock: Top/Fill 충돌 회피 전략:
            // _fileListPanel은 tabPage1에 절대좌표(Anchor)로 배치하고,
            // olvValidatorRawLog의 위치/크기를 패널 높이에 맞춰 직접 조정한다.
            _fileListPanel = new Panel
            {
                Location = new System.Drawing.Point(0, 0),
                Height = TOGGLE_HEIGHT,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Padding = new Padding(0)
            };
            _fileListPanel.Controls.Add(_fileTagContainer);
            _fileListPanel.Controls.Add(btnToggle);

            // olvValidatorRawLog를 Dock:Fill에서 Anchor로 전환하여 패널 아래부터 채우도록 설정
            olvValidatorRawLog.Dock = DockStyle.None;
            olvValidatorRawLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            // 패널 높이 반영해서 그리드 위치/크기 계산
            Action recalcLayout = () =>
            {
                int panelH = _fileListPanel.Height;
                int tabW = tabPage1.ClientSize.Width;
                int tabH = tabPage1.ClientSize.Height;
                _fileListPanel.Width = tabW;
                olvValidatorRawLog.Location = new System.Drawing.Point(0, panelH);
                olvValidatorRawLog.Size = new System.Drawing.Size(tabW, tabH - panelH);
            };

            // 토글 클릭 시 펼침/접기 + 레이아웃 재계산
            btnToggle.Click += (s, e) =>
            {
                _fileListExpanded = !_fileListExpanded;
                _fileTagContainer.Visible = _fileListExpanded;
                _fileListPanel.Height = _fileListExpanded
                    ? TOGGLE_HEIGHT + _fileTagContainer.Height
                    : TOGGLE_HEIGHT;
                btnToggle.Text = (_fileListExpanded ? "▼" : "▶") +
                    $"  로드된 파일  ({_loadedFilePaths.Count}개)";
                recalcLayout();
            };

            // tabPage1 크기 변경 시 레이아웃 재계산 (폼 리사이즈 대응)
            tabPage1.SizeChanged += (s, e) => recalcLayout();

            // 💡 Unit Filter 버튼: _fileListPanel 오른쪽 끝에 배치
            // 클릭 시 ContextMenuStrip으로 UnitID 목록 표시
            _btnUnitFilter = new Button
            {
                Text = "+ Unit Filter ▼",
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f),
                Height = TOGGLE_HEIGHT,
                FlatStyle = FlatStyle.Flat,
                BackColor = System.Drawing.Color.FromArgb(55, 90, 160),
                ForeColor = System.Drawing.Color.White,
                Cursor = Cursors.Default, // 비활성 시 Hand 커서 표시 방지
                Dock = DockStyle.Right,
                Width = 120,
                Enabled = false, // 로그 드롭 전엔 비활성
            };
            _btnUnitFilter.FlatAppearance.BorderSize = 0;
            _btnUnitFilter.Click += (s, e) =>
            {
                // 버튼 바로 아래에 드롭다운 표시
                _btnUnitFilter.ContextMenuStrip?.Show(
                    _btnUnitFilter, 0, _btnUnitFilter.Height);
            };
            _fileListPanel.Controls.Add(_btnUnitFilter);

            tabPage1.Controls.Add(_fileListPanel);
            tabPage1.Controls.Add(olvValidatorRawLog);

            // 초기 레이아웃 적용
            recalcLayout();
        }

        /// <summary>
        /// 파일 목록 패널을 현재 _loadedFilePaths 기준으로 갱신합니다.
        /// </summary>
        private void UpdateFileListPanel()
        {
            if (_fileTagContainer == null) return;

            // 기존 동적 태그 컨트롤 명시적 Dispose 후 비우기 (핸들 누수 방지)
            while (_fileTagContainer.Controls.Count > 0)
            {
                var oldCtrl = _fileTagContainer.Controls[0];
                _fileTagContainer.Controls.RemoveAt(0);
                oldCtrl.Dispose();
            }

            if (_fileTagFont == null)
                _fileTagFont = new System.Drawing.Font("Malgun Gothic", 8.5f);

            bool isDarkTheme = _skinManager.Theme == MaterialSkinManager.Themes.DARK;
            foreach (string path in _loadedFilePaths)
            {
                bool isFolder = System.IO.Directory.Exists(path);
                string displayName = isFolder
                    ? "[DIR] " + System.IO.Path.GetFileName(path)
                    : "[FILE] " + System.IO.Path.GetFileName(path);

                var tag = new Label
                {
                    Text = displayName,
                    AutoSize = true,
                    Font = _fileTagFont,
                    ForeColor = isDarkTheme ? System.Drawing.Color.FromArgb(190, 220, 255) : System.Drawing.Color.FromArgb(40, 80, 140),
                    BackColor = isDarkTheme ? System.Drawing.Color.FromArgb(55, 70, 95) : System.Drawing.Color.FromArgb(230, 240, 255),
                    Padding = new Padding(6, 3, 6, 3),
                    Margin = new Padding(3, 3, 3, 3),
                    Cursor = Cursors.Default,
                    BorderStyle = BorderStyle.FixedSingle
                };
                _fileTagContainer.Controls.Add(tag);
            }

            var btnToggle = _fileListPanel?.Controls["btnFileListToggle"] as Button;

            // 💡 자동으로 펼치지 않음 - 사용자가 필요할 때 직접 펼치는 방식
            // 파일 수는 헤더 텍스트로 표시해서 접힌 상태에서도 몇 개 로드됐는지 확인 가능
            if (btnToggle != null)
                btnToggle.Text = (_fileListExpanded ? "▼" : "▶") +
                    $"  로드된 파일  ({_loadedFilePaths.Count}개)";

            // 💡 태그 추가 후 FlowLayoutPanel 높이가 확정되므로 그 시점에 패널/그리드 레이아웃 재계산
            _fileTagContainer.PerformLayout();
            if (_fileListPanel != null)
            {
                const int TOGGLE_HEIGHT = 24;
                _fileListPanel.Height = _fileListExpanded
                    ? TOGGLE_HEIGHT + _fileTagContainer.Height
                    : TOGGLE_HEIGHT;

                int panelH = _fileListPanel.Height;
                int tabW = tabPage1.ClientSize.Width;
                int tabH = tabPage1.ClientSize.Height;
                _fileListPanel.Width = tabW;
                olvValidatorRawLog.Location = new System.Drawing.Point(0, panelH);
                olvValidatorRawLog.Size = new System.Drawing.Size(tabW, tabH - panelH);
            }
        }

        /// <summary>
        /// 로드된 로그 데이터, 검증 결과, UI를 전부 초기 상태로 되돌립니다.
        /// </summary>
        private void ResetAllLogData()
        {
            // [Q1] 진행 중인 비동기 검증이 있으면 즉시 취소하고 세대 번호 증가로 낡은 결과 반영 차단
            _validationGeneration++;
            try { _validationCts?.Cancel(); } catch { }
            _validationCts?.Dispose();
            _validationCts = null;
            _isValidating = false;
            Cursor.Current = Cursors.Default;
            if (!this.IsDisposed && materialButton1 != null && !materialButton1.IsDisposed)
                materialButton1.Enabled = true;

            // 데이터 초기화
            _validatorRawLogList.Clear();
            _loadedFilePaths.Clear();

            // 그리드 초기화
            olvValidatorRawLog.ClearObjects();
            olvValidatorRawLog.RowFormatter = null;
            olvValidatorRawLog.DefaultRenderer = null; // 💡 텍스트 필터 HighlightRenderer 잔류 방지
            olvValidatorRawLog.ModelFilter = null; // 💡 텍스트 필터 ModelFilter 잔류 방지
            olvValidationResult.ClearObjects();
            _currentSelectedStartLineNo = -1;
            _trackingFormatter = null;
            _filterMatchIndex = -1;

            // 유닛 탭 초기화 (tabPage1 제외)
            while (tabControl1.TabPages.Count > 1)
                tabControl1.TabPages.RemoveAt(1);

            // 변칙 경고 레이블 초기화
            lblAnomalyWarning.Visible = false;

            // 날짜 콤보박스 초기화
            cmbDateFilter.Items.Clear();

            // 💡 유닛 캐시 초기화 및 Unit Filter 버튼 비활성화
            _unitGroupCache.Clear();
            if (_btnUnitFilter != null)
            {
                _btnUnitFilter.Enabled = false;
                _btnUnitFilter.Cursor = Cursors.Default;
                var oldMenu = _btnUnitFilter.ContextMenuStrip;
                _btnUnitFilter.ContextMenuStrip = null;
                oldMenu?.Dispose();
            }

            // 파일 목록 패널 접기
            _fileListExpanded = false;
            if (_fileTagContainer != null)
            {
                _fileTagContainer.Visible = false;
                while (_fileTagContainer.Controls.Count > 0)
                {
                    var oldCtrl = _fileTagContainer.Controls[0];
                    _fileTagContainer.Controls.RemoveAt(0);
                    oldCtrl.Dispose();
                }
            }

            var btnToggle = _fileListPanel?.Controls["btnFileListToggle"] as Button;
            if (btnToggle != null) btnToggle.Text = "▶  로드된 파일  (0개)";

            // 💡 패널 높이를 접힌 상태(24px)로 복원하고 그리드 레이아웃 재계산
            if (_fileListPanel != null)
            {
                _fileListPanel.Height = 24;
                int tabW = tabPage1.ClientSize.Width;
                int tabH = tabPage1.ClientSize.Height;
                _fileListPanel.Width = tabW;
                olvValidatorRawLog.Location = new System.Drawing.Point(0, 24);
                olvValidatorRawLog.Size = new System.Drawing.Size(tabW, tabH - 24);
            }
        }

        #endregion

        #region [2. TreeView Control & Real-time Reloading]

        private void InitializeScenarioTreeViewInterlock()
        {
            if (!Directory.Exists(_scenarioBaseDirectory))
            {
                Directory.CreateDirectory(_scenarioBaseDirectory);
            }

            treeScenarioGroup.Nodes.Clear();
            treeScenarioGroup.Font = new System.Drawing.Font("Malgun Gothic", 10.0f, System.Drawing.FontStyle.Regular);

            var rootNode = new TreeNode("📁 Scenarios") { Tag = _scenarioBaseDirectory };

            string[] subDirectories = Directory.GetDirectories(_scenarioBaseDirectory);
            foreach (var dir in subDirectories)
            {
                var subNode = new TreeNode($"📁 {Path.GetFileName(dir)}") { Tag = dir };
                rootNode.Nodes.Add(subNode);
            }

            treeScenarioGroup.Nodes.Add(rootNode);
            treeScenarioGroup.ExpandAll();
            treeScenarioGroup.AfterSelect += TreeScenarioGroup_AfterSelect;

            treeScenarioGroup.SelectedNode = rootNode;
        }

        private void TreeScenarioGroup_AfterSelect(object sender, TreeViewEventArgs e)
        {
            LoadFilesFromTargetNode(e.Node);
        }

        /// <summary>
        /// 지정된 노드의 물리 경로를 기반으로 우측 시나리오 유닛 목록을 채우는 격리 메서드
        /// </summary>
        private void LoadFilesFromTargetNode(TreeNode node)
        {
            if (node == null || node.Tag == null) return;
            string targetDirectoryPath = node.Tag.ToString();

            try
            {
                if (!Directory.Exists(targetDirectoryPath)) return;

                string[] jsonFiles = Directory.GetFiles(targetDirectoryPath, "*.json");
                _currentRepositoryList = new List<ScenarioEvaluator>();

                foreach (var file in jsonFiles)
                {
                    _currentRepositoryList.Add(new ScenarioEvaluator
                    {
                        ScenarioName = Path.GetFileNameWithoutExtension(file),
                        Status = EvaluationResultStatus.Ready,
                        Steps = new List<ScenarioStepModel>()
                    });
                }

                olvScenarioRepository.SetObjects(_currentRepositoryList);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"자산 동적 로드 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 💡 [브로커 수신 핸들러] 편집기단에서 저장 신호가 오면, 현재 선택된 트리 폴더 문맥을 그대로 유지한 채 목록만 강제 갱신합니다.
        /// </summary>
        private void OnRuntimeScenarioRefresh()
        {
            if (treeScenarioGroup.InvokeRequired)
            {
                treeScenarioGroup.Invoke(new MethodInvoker(() => LoadFilesFromTargetNode(treeScenarioGroup.SelectedNode)));
            }
            else
            {
                LoadFilesFromTargetNode(treeScenarioGroup.SelectedNode);
            }
        }

        #endregion

        #region [3. Validation Execution Engine]

        private async void btnStartValidation_Click(object sender, EventArgs e)
        {
            if (_isValidating) return;

            // 💡 전체탭 + 유닛탭 모두 이전 하이라이팅/필터 초기화
            olvValidatorRawLog.RowFormatter = null;
            olvValidatorRawLog.DefaultRenderer = null;
            olvValidatorRawLog.ModelFilter = null;
            olvValidatorRawLog.Refresh();

            // 유닛탭 그리드도 초기화 (이전 하이라이팅 잔류 방지)
            for (int i = 1; i < tabControl1.TabPages.Count; i++)
            {
                var subGrid = tabControl1.TabPages[i].Controls.OfType<ObjectListView>().FirstOrDefault();
                if (subGrid != null)
                {
                    subGrid.RowFormatter = null;
                    subGrid.DefaultRenderer = null;
                    subGrid.ModelFilter = null;
                    subGrid.Refresh();
                }
            }
            _currentSelectedStartLineNo = -1;
            _trackingFormatter = null; // 💡 이전 하이라이팅 포맷터 초기화

            if (_validatorRawLogList == null || _validatorRawLogList.Count == 0)
            {
                MessageBox.Show("No log files loaded.\nPlease drop log files on the left grid.", "Validation Guard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var checkedObjects = olvScenarioRepository.CheckedObjects;
            if (checkedObjects == null || checkedObjects.Count == 0)
            {
                MessageBox.Show("No scenario selected.\nPlease check at least one scenario.", "Validation Guard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (treeScenarioGroup.SelectedNode == null || treeScenarioGroup.SelectedNode.Tag == null) return;
            string currentActiveDirectory = treeScenarioGroup.SelectedNode.Tag.ToString();

            _isValidating = true;
            int myGeneration = ++_validationGeneration;
            try { _validationCts?.Cancel(); } catch { }
            _validationCts?.Dispose();
            _validationCts = new System.Threading.CancellationTokenSource();
            var token = _validationCts.Token;

            materialButton1.Enabled = false;
            Cursor.Current = Cursors.WaitCursor;
            try
            {
                var checkedEvaluators = checkedObjects.Cast<ScenarioEvaluator>().ToList();
                var reports = await _logValidatorService.RunValidationAsync(_validatorRawLogList, checkedEvaluators, currentActiveDirectory, token);
                if (!this.IsDisposed && !olvValidationResult.IsDisposed && myGeneration == _validationGeneration && !token.IsCancellationRequested)
                {
                    olvValidationResult.SetObjects(reports);
                }
            }
            catch (OperationCanceledException)
            {
                // 리셋/재드롭/폼 종료에 의한 정상 취소
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed && myGeneration == _validationGeneration)
                    MessageBox.Show($"Validation error:\n{ex.Message}", "Execution Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (myGeneration == _validationGeneration)
                {
                    _isValidating = false;
                    if (!this.IsDisposed && !materialButton1.IsDisposed)
                        materialButton1.Enabled = true;
                    Cursor.Current = Cursors.Default;
                }
            }
        }

        #endregion

        #region [4. Dynamic Unit Tab & Grid Generation]

        // 💡 [최종 조립 정규식 엔진] 세팅 데이터 기반으로 런타임에 빌드될 전역 정규식 객체
        private Regex _dynamicUnitRegex;

        /// <summary>
        /// 세팅 창의 설비 조합 리스트를 기반으로 최적화된 컴파일 정규식을 조립합니다.
        /// </summary>
        private void BuildDynamicRegexPattern()
        {
            var config = LogValidatorConfigManager.Current;
            var combinedList = config.CombinedEquipmentList;

            if (combinedList == null || combinedList.Count == 0)
            {
                // 💡 [선택적 매칭(?:\-\d+)? 이식 기본 패턴 가드]
                _dynamicUnitRegex = new Regex(@"J1[EAFP](?:STO|OHS|CNV)\d+(?:\-\d+)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
                return;
            }

            string escapedTypes = string.Join("|", combinedList.Select(Regex.Escape));

            // 💡 [교정된 핵심 정규식 패턴]
            // 규격: (설비조합)(숫자1자이상) + [선택부: (-숫자1자이상)]
            // 예시: J1ESTO12345 (매칭 성공), J1ESTO12345-101 (매칭 성공)
            string finalPattern = $@"\b({escapedTypes})\d+(?:\-\d+)?\b";

            _dynamicUnitRegex = new Regex(finalPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// 파일 드롭 완료 후 UnitID를 추출해 캐시에 저장합니다.
        /// 탭은 자동 생성하지 않고 Unit Filter 버튼으로 원하는 유닛만 선택해서 추가합니다.
        /// </summary>
        private void BuildUnitTabsAndGrids(List<RawLogModel> totalLogs)
        {
            if (totalLogs == null || totalLogs.Count == 0) return;

            BuildDynamicRegexPattern();

            // 기존 유닛 탭 제거 (tabPage1 제외)
            while (tabControl1.TabPages.Count > 1)
                tabControl1.TabPages.RemoveAt(1);

            // 💡 UnitID 추출 - 캐시에만 저장, 탭은 자동 생성하지 않음
            foreach (var log in totalLogs)
            {
                if (string.IsNullOrEmpty(log.LogMessage)) { log.UnitID = "SYSTEM"; continue; }
                Match match = _dynamicUnitRegex.Match(log.LogMessage);
                log.UnitID = match.Success ? match.Value.ToUpper() : "SYSTEM";
            }

            // 💡 UnitID별 그룹을 캐시에 저장 (Unit Filter 버튼 클릭 시 꺼내 쓸 데이터)
            _unitGroupCache = totalLogs
                .GroupBy(l => l.UnitID)
                .OrderBy(g => g.Key)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Unit Filter 버튼 활성화 및 드롭다운 갱신
            RefreshUnitFilterButton();

            RunAnomalyDetectionEngine(totalLogs);
        }

        /// <summary>
        /// Unit Filter 버튼 드롭다운을 현재 캐시 기준으로 갱신합니다.
        /// 이미 탭이 열려있는 유닛은 체크 표시로 구분합니다.
        /// </summary>
        private System.Drawing.Font _unitFilterMenuFont;

        private void RefreshUnitFilterButton()
        {
            if (_btnUnitFilter == null) return;

            _btnUnitFilter.Enabled = _unitGroupCache.Count > 0;
            _btnUnitFilter.Cursor = _unitGroupCache.Count > 0 ? Cursors.Hand : Cursors.Default;

            // 💡 메뉴 아이템 폰트를 1회만 생성해서 재사용 (호출마다 new Font 생성 방지)
            if (_unitFilterMenuFont == null)
                _unitFilterMenuFont = new System.Drawing.Font("Malgun Gothic", 9f);

            var cms = new ContextMenuStrip();

            foreach (var unitId in _unitGroupCache.Keys)
            {
                bool alreadyOpen = tabControl1.TabPages.Cast<TabPage>()
                    .Any(tp => tp.Text == unitId);

                string label = (alreadyOpen ? "✓ " : "    ") + unitId +
                               $"  ({_unitGroupCache[unitId].Count}줄)";

                var item = new ToolStripMenuItem(label);
                item.Tag = unitId;
                item.Checked = alreadyOpen;
                item.Font = _unitFilterMenuFont;

                item.Click += (s, e) =>
                {
                    string uid = (string)((ToolStripMenuItem)s).Tag;

                    // 💡 클로저 버그 수정: alreadyOpen은 드롭다운 생성 시점에 캡처된 값이므로
                    // 클릭 시점에 실제 탭 상태를 재확인해야 올바르게 동작함
                    bool isNowOpen = tabControl1.TabPages.Cast<TabPage>()
                        .Any(tp => tp.Text == uid);

                    if (isNowOpen)
                    {
                        var existing = tabControl1.TabPages.Cast<TabPage>()
                            .FirstOrDefault(tp => tp.Text == uid);
                        if (existing != null)
                            tabControl1.TabPages.Remove(existing);
                    }
                    else
                    {
                        AddUnitTab(uid);
                    }
                    RefreshUnitFilterButton();
                };

                cms.Items.Add(item);
            }

            if (cms.Items.Count == 0)
            {
                cms.Items.Add(new ToolStripMenuItem("(No units detected)") { Enabled = false });
            }

            // 버튼 바로 아래에 드롭다운 표시 (이전 ContextMenuStrip 해제)
            var oldCms = _btnUnitFilter.ContextMenuStrip;
            _btnUnitFilter.ContextMenuStrip = cms;
            oldCms?.Dispose();
        }

        /// <summary>
        /// 선택한 UnitID의 그리드 탭을 tabControl1에 추가합니다.
        /// </summary>
        private void AddUnitTab(string unitId)
        {
            if (!_unitGroupCache.ContainsKey(unitId)) return;

            // 이미 열려있으면 해당 탭으로 포커스만 이동
            var existing = tabControl1.TabPages.Cast<TabPage>()
                .FirstOrDefault(tp => tp.Text == unitId);
            if (existing != null)
            {
                tabControl1.SelectedTab = existing;
                return;
            }

            var data = _unitGroupCache[unitId];
            // 💡 TabPage/OLV 색상을 olvValidatorRawLog에서 이어받아 다크/라이트 테마 자동 대응
            var page = new TabPage(unitId)
            {
                BackColor = olvValidatorRawLog.BackColor,
            };

            var grid = new ObjectListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                Font = olvValidatorRawLog.Font,
                ShowItemToolTips = false,
                ShowGroups = false,
                BackColor = olvValidatorRawLog.BackColor,
                ForeColor = olvValidatorRawLog.ForeColor,
                HeaderUsesThemes = olvValidatorRawLog.HeaderUsesThemes,
            };

            // 메인 그리드와 동일한 컬럼 구조 이식
            foreach (OLVColumn col in olvValidatorRawLog.Columns)
            {
                grid.AllColumns.Add(new OLVColumn(col.Text, col.AspectName)
                {
                    Width = col.Width,
                    TextAlign = col.TextAlign
                });
            }
            // 💡 Time 컬럼의 AspectGetter도 동일하게 설정
            var timeCol = grid.AllColumns.FirstOrDefault(c => c.Text == "Time");
            if (timeCol != null)
            {
                timeCol.AspectGetter = row =>
                {
                    if (row is RawLogModel log)
                        return log.LogTime == DateTime.MinValue ? "" : log.LogTime.ToString("HH:mm:ss.fff");
                    return "";
                };
            }

            grid.RebuildColumns();
            grid.BeginUpdate();
            grid.SetObjects(data);
            grid.EndUpdate();

            // 💡 탭 우클릭 → Remove로 닫기
            var cms = new ContextMenuStrip();
            cms.Items.Add(new ToolStripMenuItem("Remove Tab", null, (s, e) =>
            {
                tabControl1.TabPages.Remove(page);
                RefreshUnitFilterButton();
            }));
            page.ContextMenuStrip = cms;

            page.Controls.Add(grid);
            tabControl1.TabPages.Add(page);
            tabControl1.SelectedTab = page;
        }

        #endregion

        #region [5. Anomaly Log Detection & Interlock]

        /// <summary>
        /// 단일 파일 내에 타 설비 로그가 비정상적으로 섞여 들어왔는지 부모 호기 기준으로 검증하고 결과를 상시 표출합니다.
        /// </summary>
        private void RunAnomalyDetectionEngine(List<RawLogModel> totalLogs)
        {
            // [상태 A 방어]: 파일이 비어있거나 파싱 실패 시 초기화 가드
            if (totalLogs == null || totalLogs.Count == 0)
            {
                lblAnomalyWarning.Visible = false;
                toolTipAnomaly.RemoveAll();
                return;
            }

            // 💡 [도메인 인터락 가드]: 하이픈(-) 뒷자리를 잘라내어 "순수 부모 호기명"을 반환하는 로컬 함수
            string GetParentUnit(string unitId)
            {
                if (string.IsNullOrEmpty(unitId) || unitId == "SYSTEM") return "SYSTEM";
                int hyphenIdx = unitId.IndexOf('-');
                return hyphenIdx > 0 ? unitId.Substring(0, hyphenIdx) : unitId;
            }

            // 1. 순수 시스템 로그("SYSTEM")를 제외한 데이터에서 '부모 호기 ID' 기준으로 지분율 집계
            var validParents = totalLogs
                .Where(l => !string.IsNullOrEmpty(l.UnitID) && l.UnitID != "SYSTEM")
                .GroupBy(l => GetParentUnit(l.UnitID))
                .Select(g => new { ParentID = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToList();

            // 호기 식별이 불가능한 순수 공통 덤프 파일일 경우의 가드
            if (validParents.Count == 0)
            {
                lblAnomalyWarning.Visible = true;
                lblAnomalyWarning.Text = "Abnormal Logs: 0 (System Only)";
                lblAnomalyWarning.ForeColor = System.Drawing.Color.DimGray;
                toolTipAnomaly.RemoveAll();
                return;
            }

            // 💡 [대표 부모 호기 락인]: 지분율 1위인 부모 호기(예: J1FSTO11308)를 이 파일의 마스터 주인으로 정의
            string masterParentID = validParents[0].ParentID;

            // 2. 부모 호기 자체가 마스터랑 다른 이질적인 행들만 "오염된 변칙 로그"로 적출
            var abnormalLogs = totalLogs
                .Where(l => l.UnitID != "SYSTEM" && GetParentUnit(l.UnitID) != masterParentID)
                .OrderBy(l => l.LineNo)
                .ToList();

            int anomalyCount = abnormalLogs.Count;

            // 3. [상태 B & C 분기 트리거 가동]: 결과 값에 따른 상시 가시화 제어
            lblAnomalyWarning.Visible = true;
            toolTipAnomaly.RemoveAll();

            if (anomalyCount == 0)
            {
                // 🟢 [상태 B: 무결성 검증 통과 영수증 표출]
                lblAnomalyWarning.Text = "Abnormal Logs: 0";
                lblAnomalyWarning.ForeColor = System.Drawing.Color.SeaGreen; // 차분하고 안전한 그린 시그널
                toolTipAnomaly.SetToolTip(lblAnomalyWarning, $"[Master Parent Unit: {masterParentID}]\n백엔드 무결성 스캔 완료: 이질적인 타 호기 데이터가 발견되지 않았습니다.");
            }
            else
            {
                // 🔴 [상태 C: 변칙 데이터 혼입 감지]
                lblAnomalyWarning.Text = $"⚠️ Abnormal Logs: {anomalyCount}";
                lblAnomalyWarning.ForeColor = System.Drawing.Color.Crimson; // 강렬한 경고 레드

                StringBuilder tipBuilder = new StringBuilder();
                tipBuilder.AppendLine($"[Master Parent Unit: {masterParentID}]");
                tipBuilder.AppendLine("Detected foreign unit logs in this file:");
                tipBuilder.AppendLine("-----------------------------------------");

                var displayLimit = abnormalLogs.Take(15);
                foreach (var ab in displayLimit)
                {
                    tipBuilder.AppendLine($"Line {ab.LineNo,-5} : ({ab.UnitID})");
                }

                if (anomalyCount > 15)
                {
                    tipBuilder.AppendLine($"... and {anomalyCount - 15} more lines.");
                }

                toolTipAnomaly.SetToolTip(lblAnomalyWarning, tipBuilder.ToString());
            }
        }

        #endregion

        #region [6. Real-time Regex Filtering]

        private void InitializeRuntimeFilter()
        {
            if (txtLogFilter == null) return;

            // 💡 [LV-8] 200ms 디바운스 타이머로 타이핑 중 대용량 그리드 연속 재빌드 방지
            _filterDebounceTimer = new System.Windows.Forms.Timer { Interval = 200 };
            _filterDebounceTimer.Tick += (s, e) =>
            {
                _filterDebounceTimer.Stop();
                if (this.IsDisposed) return;
                ApplyFilterToActiveGrid();
            };

            txtLogFilter.TextChanged += (s, e) =>
            {
                _filterMatchIndex = -1; // 키워드 바뀌면 순회 초기화
                _filterDebounceTimer.Stop();
                _filterDebounceTimer.Start();
            };

            // 💡 탭 전환 시 이전 탭 그리드 필터 초기화 후 새 탭에 재적용
            tabControl1.SelectedIndexChanged += (s, e) =>
            {
                _filterMatchIndex = -1; // 탭 전환 시 순회 초기화
                foreach (TabPage tp in tabControl1.TabPages)
                {
                    var g = tp.Controls.OfType<ObjectListView>().FirstOrDefault();
                    if (g != null && g != GetActiveGrid())
                    {
                        g.ModelFilter = null;
                        g.DefaultRenderer = null;
                        if (_trackingFormatter != null)
                            g.RowFormatter = _trackingFormatter;
                    }
                }
                ApplyFilterToActiveGrid();
            };
        }

        /// <summary>
        /// 텍스트 필터 ▶ 버튼: 현재 필터링되어 화면에 표시 중인 행들 중에서 
        /// 키워드 매칭 행을 순서대로 순회하며 화면 중앙에 포커싱합니다.
        /// </summary>
        private void NavigateToNextFilterMatch()
        {
            string keyword = txtLogFilter.Text;
            if (string.IsNullOrWhiteSpace(keyword)) return;

            var activeGrid = GetActiveGrid();

            // 💡 [교정]: 원본 리스트가 아니라, 현재 그리드 화면에 필터링되어 노출 중인 객체 리스트를 획득합니다.
            var filteredObjects = activeGrid.FilteredObjects.Cast<RawLogModel>().ToList();
            if (filteredObjects.Count == 0) return;

            var matchObjects = new List<RawLogModel>();
            try
            {
                // 💡 [최적화 / Q5]: 루프 외부에서 정규식 객체를 1회만 컴파일 생성 + 200ms 매칭 타임아웃 가드
                var regex = new Regex(keyword, RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(200));

                for (int i = 0; i < filteredObjects.Count; i++)
                {
                    var log = filteredObjects[i];
                    if (log.LogMessage != null && regex.IsMatch(log.LogMessage))
                    {
                        matchObjects.Add(log);
                    }
                }
            }
            catch { return; } // 일시적 정규식 문법 오류 가드

            if (matchObjects.Count == 0) return;

            // 💡 인덱스 포인터 순환 제어
            _filterMatchIndex++;
            if (_filterMatchIndex >= matchObjects.Count)
                _filterMatchIndex = 0;

            var targetRow = matchObjects[_filterMatchIndex];

            // 💡 [교정]: 필터링된 상태의 그리드 내부 가시적 인덱스를 정확하게 추적합니다.
            int gridIndex = activeGrid.IndexOf(targetRow);
            if (gridIndex < 0) return;

            activeGrid.SelectedObject = targetRow;

            // 💡 화면 중앙 스크롤 뷰포트 포커싱
            int visibleRows = activeGrid.Height / Math.Max(1, activeGrid.RowHeightEffective);
            int centeredTop = gridIndex - (visibleRows / 2);
            activeGrid.TopItemIndex = Math.Max(0, centeredTop);

            activeGrid.Focus();

            // 💡 현재 위치 시각적 깜빡임 이펙트 공급
            FlashJumpedRow(targetRow);
        }

        private void ApplyFilterToActiveGrid()
        {
            string keyword = txtLogFilter.Text;
            ObjectListView activeGrid = GetActiveGrid();

            if (string.IsNullOrWhiteSpace(keyword))
            {
                activeGrid.ModelFilter = null;
                activeGrid.DefaultRenderer = null;
                if (_trackingFormatter != null)
                {
                    activeGrid.RowFormatter = _trackingFormatter;
                    activeGrid.BuildList(true);
                }
                else
                {
                    activeGrid.RowFormatter = null;
                }
            }
            else
            {
                try
                {
                    // [R3] 전체 행 필터링 경로에도 50ms 타임아웃 정규식(ModelFilter)을 적용해 악성 패턴 프리징 차단
                    var compiledFilterRegex = new Regex(keyword, RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(50));
                    var highlightFilter = TextMatchFilter.Regex(activeGrid, keyword);

                    activeGrid.ModelFilter = new ModelFilter(model =>
                    {
                        if (!(model is RawLogModel log)) return false;
                        try { return compiledFilterRegex.IsMatch(log.LogMessage ?? ""); }
                        catch (RegexMatchTimeoutException) { return false; }
                    });
                    activeGrid.DefaultRenderer = new HighlightTextRenderer(highlightFilter);

                    float brightness = _highlightColor.GetBrightness();
                    System.Drawing.Color textColor = brightness < 0.5f
                        ? System.Drawing.Color.White
                        : System.Drawing.Color.Black;

                    activeGrid.RowFormatter = row =>
                    {
                        bool matched = false;
                        if (row.RowObject is RawLogModel log)
                        {
                            try { matched = compiledFilterRegex.IsMatch(log.LogMessage ?? ""); }
                            catch (RegexMatchTimeoutException) { matched = false; }
                        }

                        if (matched)
                        {
                            row.BackColor = _highlightColor;
                            row.ForeColor = textColor;
                        }
                        else
                        {
                            _trackingFormatter?.Invoke(row);
                        }
                    };
                    activeGrid.BuildList(true);
                }
                catch (Exception)
                {
                    // 정규식 타이핑 중간 예외 흡수
                }
            }
        }

        #endregion




        // ─────────────────────────────────────────────
        // 💡 토스트 알림: MessageBox 대신 가볍게 나타났다 사라지는 알림
        // LogScenarioForm의 저장 토스트와 동일한 페이드인/아웃 방식
        // ─────────────────────────────────────────────
        private Form _toastForm;
        private System.Windows.Forms.Timer _toastFadeTimer;

        private void ShowToast(string message, int durationMs = 3000)
        {
            _toastFadeTimer?.Stop();
            _toastFadeTimer?.Dispose();
            _toastFadeTimer = null;
            _toastWaitTimer?.Stop();
            _toastWaitTimer?.Dispose();
            _toastWaitTimer = null;
            _toastForm?.Dispose();
            _toastForm = null;

            var lbl = new Label
            {
                Text = message,
                Font = new System.Drawing.Font("Malgun Gothic", 9.5f, System.Drawing.FontStyle.Regular),
                ForeColor = System.Drawing.Color.White,
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
            };

            _toastForm = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = true,
                BackColor = System.Drawing.Color.FromArgb(45, 45, 48),
                Opacity = 0,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(18, 10, 18, 10),
            };
            _toastForm.Controls.Add(lbl);

            _toastForm.Load += (s, e) =>
            {
                int x = this.Left + (this.Width - _toastForm.Width) / 2;
                int y = this.Top + this.Height - _toastForm.Height - 80;
                _toastForm.Location = new System.Drawing.Point(x, y);
            };

            _toastForm.Show(this);

            FadeToast(targetOpacity: 1.0, onComplete: () =>
            {
                if (this.IsDisposed || _toastForm == null || _toastForm.IsDisposed) return;
                _toastWaitTimer?.Stop();
                _toastWaitTimer?.Dispose();
                _toastWaitTimer = new System.Windows.Forms.Timer { Interval = durationMs };
                _toastWaitTimer.Tick += (s, e) =>
                {
                    _toastWaitTimer?.Stop();
                    _toastWaitTimer?.Dispose();
                    _toastWaitTimer = null;
                    if (this.IsDisposed || _toastForm == null || _toastForm.IsDisposed) return;

                    FadeToast(targetOpacity: 0.0, onComplete: () =>
                    {
                        _toastForm?.Dispose();
                        _toastForm = null;
                    });
                };
                _toastWaitTimer.Start();
            });
        }

        private void FadeToast(double targetOpacity, Action onComplete)
        {
            if (this.IsDisposed || _toastForm == null || _toastForm.IsDisposed) { onComplete?.Invoke(); return; }

            const double STEP = 0.08;
            const int INTERVAL = 20;

            _toastFadeTimer?.Stop();
            _toastFadeTimer?.Dispose();
            _toastFadeTimer = new System.Windows.Forms.Timer { Interval = INTERVAL };
            _toastFadeTimer.Tick += (s, e) =>
            {
                if (this.IsDisposed || _toastForm == null || _toastForm.IsDisposed)
                {
                    _toastFadeTimer?.Stop();
                    _toastFadeTimer?.Dispose();
                    _toastFadeTimer = null;
                    return;
                }

                double current = _toastForm.Opacity;
                double next = current < targetOpacity
                    ? Math.Min(current + STEP, targetOpacity)
                    : Math.Max(current - STEP, targetOpacity);

                _toastForm.Opacity = next;

                if (Math.Abs(next - targetOpacity) < 0.001)
                {
                    _toastFadeTimer.Stop();
                    _toastFadeTimer.Dispose();
                    _toastFadeTimer = null;
                    onComplete?.Invoke();
                }
            };
            _toastFadeTimer.Start();
        }

        private void LogValidatorForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            try
            {
                // [LV-6] MaterialSkinManager 등록 해제 (방어적 정리)
                _skinManager?.RemoveFormToManage(this);

                // [Q1] 진행 중인 비동기 검증 취소 및 CTS 해제
                _validationGeneration++;
                try { _validationCts?.Cancel(); } catch { }
                _validationCts?.Dispose();
                _validationCts = null;

                // 좀비 메모리 방지
                ScenarioEventBroker.OnScenarioSaved -= OnRuntimeScenarioRefresh;

                // [LV-7] 모든 타이머 및 토스트 리소스 일괄 정리
                _navDelayTimer?.Stop();
                _navDelayTimer?.Dispose();
                _navDelayTimer = null;

                _flashTimer?.Stop();
                _flashTimer?.Dispose();
                _flashTimer = null;

                _sideAnimTimer?.Stop();
                _sideAnimTimer?.Dispose();
                _sideAnimTimer = null;

                _filterDebounceTimer?.Stop();
                _filterDebounceTimer?.Dispose();
                _filterDebounceTimer = null;

                _toastWaitTimer?.Stop();
                _toastWaitTimer?.Dispose();
                _toastWaitTimer = null;

                _toastFadeTimer?.Stop();
                _toastFadeTimer?.Dispose();
                _toastFadeTimer = null;

                _toastForm?.Dispose();
                _toastForm = null;

                if (_btnUnitFilter != null)
                {
                    var oldMenu = _btnUnitFilter.ContextMenuStrip;
                    _btnUnitFilter.ContextMenuStrip = null;
                    oldMenu?.Dispose();
                }

                if (olvValidationResult != null)
                    olvValidationResult.ContextMenuStrip = null;

                if (olvScenarioRepository != null)
                    olvScenarioRepository.ContextMenuStrip = null;
            }
            catch (Exception)
            {
                // 메인 UI 스레드 종료 루프에 절대 간섭을 주지 않기 위해 예외 흡수
            }
        }

        // [LV-7 / Pitfall #16] OLV 파괴(base.Dispose) 이후에 바인딩된 GDI 폰트 안전 해제
        private void DisposeCustomResources()
        {
            _boldResultFont?.Dispose();
            _boldResultFont = null;
            _unitFilterMenuFont?.Dispose();
            _unitFilterMenuFont = null;
            _fileTagFont?.Dispose();
            _fileTagFont = null;
        }

        private void btnOpenFolder_Click(object sender, EventArgs e)
        {
            // 현재 트리에서 선택된 시나리오 폴더를 탐색기로 열기
            if (treeScenarioGroup.SelectedNode?.Tag == null) return;

            string folderPath = treeScenarioGroup.SelectedNode.Tag.ToString();
            if (!System.IO.Directory.Exists(folderPath))
            {
                MessageBox.Show("Folder not found.", "Open Folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            System.Diagnostics.Process.Start("explorer.exe", folderPath);
        }

        private void btnOpenScenarioEditor_Click(object sender, EventArgs e)
        {
            // 시나리오 편집기를 빈 상태로 열기 (파일 없이 새로 작성 모드)
            // 기존에는 시나리오 우클릭 → 편집으로만 접근 가능했으나 여기서 바로 열 수 있음
            if (treeScenarioGroup.SelectedNode?.Tag == null)
            {
                MessageBox.Show("Please select a scenario folder from the tree first.",
                    "Scenario Editor", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string folderPath = treeScenarioGroup.SelectedNode.Tag.ToString();

            // 선택된 시나리오가 있으면 해당 파일로, 없으면 빈 편집기로 오픈
            var selectedEval = olvScenarioRepository.SelectedObject as ScenarioEvaluator;
            if (selectedEval != null)
            {
                string fullPath = System.IO.Path.Combine(folderPath, $"{selectedEval.ScenarioName}.json");
                new LogScenarioForm(fullPath).Show();
            }
            else
            {
                new LogScenarioForm().Show();
            }
        }

        private void btnFilterNext_Click(object sender, EventArgs e)
        {
            NavigateToNextFilterMatch();
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close(); // FormClosing 이벤트가 자동으로 호출되어 리소스 정리
        }


    }
}