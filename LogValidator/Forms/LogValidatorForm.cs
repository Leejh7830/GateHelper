using BrightIdeasSoftware;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;
using GateHelper.LogValidator.Services;
using GateHelper.LogValidator.UI;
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
        private DateTime _unitFilterMenuClosedUtc = DateTime.MinValue;

        // 💡 FormatCell 콜백에서 매번 new Font() 생성을 방지하기 위해 한 번만 생성 후 재사용
        private System.Drawing.Font _boldResultFont;
        private System.Drawing.Font _fileTagFont;

        // 💡 [LV-7 / LV-8] 타이머·비동기 재진입 및 [4차 구조 분리] 공용 헬퍼 필드
        private System.Windows.Forms.Timer _navDelayTimer;
        private System.Windows.Forms.Timer _flashTimer;
        private System.Windows.Forms.Timer _filterDebounceTimer;
        private System.Threading.CancellationTokenSource _validationCts;
        private int _validationGeneration = 0;
        private bool _isValidating = false;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        // 💡 [UX-1 / UX-2 / UX-3 / UX-4] 필터 내비게이션, 깜빡임 원본 보관, 시나리오 폴더 추적
        private TextBox _txtFilterInput;
        private Panel _pnlFilterBox;
        private Button _btnFilterPrev;
        private Button _btnFilterNextFlat;
        private Label _lblFilterCount;
        private bool _suppressFilterTextChanged = false;
        private ObjectListView _flashGrid;
        private RowFormatterDelegate _flashOriginalFormatter;
        private bool _flashOriginalUseCustom;
        private System.Drawing.Color _flashOriginalSelectedBack;
        private System.Drawing.Color _flashOriginalSelectedFore;
        private bool _flashActive = false;
        private string _lastLoadedScenarioDir;
        private System.Drawing.Font _tooltipFont;

        // 💡 [이상 탐지 1차] 이상 우선 요약 바 및 뷰 모드 전환 상태
        private Label _lblResultKpi;
        private Button _btnResultViewMode;
        private ValidationRunResult _lastValidationResult;
        private bool _showingAnomaliesView = false;

        // 💡 [Zero-Resource] 검색 하이라이트 렌더러용 정적 캐시 브러시/펜 (매 페인트 GC 할당 0)
        private static readonly System.Drawing.SolidBrush _searchHighlightBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 232, 118));
        private static readonly System.Drawing.Pen _searchHighlightPen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(217, 140, 0), 1f);

        // 💡 사이클 하이라이팅 색상 - 사용자가 팔레트로 변경 가능
        private System.Drawing.Color _highlightColor = System.Drawing.Color.FromArgb(255, 243, 205); // 기본: 연노랑

        // 💡 [4차 구조 분리] 공용 슬라이드/토스트/스텝 미리보기 헬퍼
        private SidePanelAnimator _sideAnimator;
        private readonly LogValidatorToast _toast = new LogValidatorToast();
        private readonly StepPreviewDialog _stepPreviewDialog = new StepPreviewDialog();
        private const int SIDE_PANEL_WIDTH = 150;

        public LogValidatorForm()
        {
            InitializeComponent();
            // [단일 고정 라이트 프리셋] 메인 테마 매니저에 등록하지 않고 독립 라이트 프리셋 유지
            this.ResizeRedraw = true;

            tabPage1.Text = "All Logs";
            // [LV-11] 디자이너에 잔존한 빈 더미 tabPage2 제거
            if (tabControl1.TabPages.Contains(tabPage2))
                tabControl1.TabPages.Remove(tabPage2);

            InitializeValidatorRawLogGridView();
            InitializeScenarioRepositoryGridView();
            InitializeValidationResultGridView();
            LogValidatorOlvGuard.AttachSafeToolTipFont(olvValidatorRawLog);
            LogValidatorOlvGuard.AttachSafeToolTipFont(olvScenarioRepository);
            LogValidatorOlvGuard.AttachSafeToolTipFont(olvValidationResult);
            InitializeValidatorDropZone();
            InitializeFileListPanel();    // 💡 파일 목록 패널 (tabPage1 상단에 코드로 생성)

            InitializeScenarioTreeViewInterlock();

            btnReset.Click += btnReset_Click;

            InitializeSideToggle();
            InitializeHighlightColorButton(); // 💡 하이라이팅 색상 팔레트 버튼
            ApplyPhase3UiPolish();            // 💡 [LV-11 / LV-13] 필터 툴바 이동·호버 버그 수정·BMP 버튼 텍스트
            InitializeRuntimeFilter();        // 💡 _txtFilterInput 생성 직후 디바운스 필터 이벤트 연결
            InitializeRecentHistoryUi();      // 💡 최근 분석 기록 리스트 + 새 로그 불러오기 UI

            // [단일 고정 라이트 프리셋] 버튼·그리드·탭·트리·패널 전체에 고정 라이트 팔레트 일괄 적용
            LogValidatorFixedTheme.StylePrimaryButton(materialButton1);
            LogValidatorFixedTheme.StylePrimaryButton(btnTimeJump);
            LogValidatorFixedTheme.StylePrimaryButton(btnOpenFolder);
            LogValidatorFixedTheme.StylePrimaryButton(btnOpenScenarioEditor);
            LogValidatorFixedTheme.StyleSecondaryButton(btnReset);
            btnReset.BackColor = System.Drawing.Color.FromArgb(196, 65, 80);
            LogValidatorFixedTheme.StyleSecondaryButton(btnClose);
            LogValidatorFixedTheme.Apply(this);

            ScenarioEventBroker.OnScenarioSaved += OnRuntimeScenarioRefresh;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            LogValidatorFormBorder.Draw(this, e.Graphics);
        }

        /// <summary>
        /// [LV-11 / LV-13] 타이틀바와 겹치던 필터 컨트롤을 좌측 본문 상단 툴바로 이동하고
        /// 빈 드롭존 안내 및 서러게이트 이모지 없는 BMP 버튼 텍스트를 적용합니다.
        /// </summary>
        private void ApplyPhase3UiPolish()
        {
            // 1) [단일 고정 프리셋 + 호버 검은색 버그 수정]
            // MaterialTextBox2는 호버 시 검은색으로 변해 글자가 안 보이는 문제가 있어
            // 고정 라이트 팔레트 기반 표준 TextBox + 1px 테두리 패널로 교체
            this.Controls.Remove(txtLogFilter);
            this.Controls.Remove(btnFilterNext);
            txtLogFilter.Visible = false;
            btnFilterNext.Visible = false;

            var pnlFilterBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                Padding = new Padding(4, 4, 4, 4),
                BackColor = System.Drawing.Color.FromArgb(245, 247, 250)
            };

            _pnlFilterBox = new Panel
            {
                Location = new System.Drawing.Point(4, 5),
                Size = new System.Drawing.Size(260, 36),
                BackColor = System.Drawing.Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8, 7, 8, 5),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _txtFilterInput = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                BackColor = System.Drawing.Color.White,
                ForeColor = System.Drawing.Color.FromArgb(30, 34, 42),
                Font = new System.Drawing.Font("Malgun Gothic", 10f, System.Drawing.FontStyle.Regular)
            };
            _txtFilterInput.HandleCreated += (s, e) =>
            {
                SendMessage(_txtFilterInput.Handle, EM_SETCUEBANNER, (IntPtr)1, "Regex Filter (Enter / Shift+Enter)");
            };
            _pnlFilterBox.Controls.Add(_txtFilterInput);

            _lblFilterCount = new Label
            {
                Text = "",
                Size = new System.Drawing.Size(58, 36),
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f, System.Drawing.FontStyle.Bold),
                ForeColor = System.Drawing.Color.DimGray,
                BackColor = System.Drawing.Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            _btnFilterPrev = new Button
            {
                Text = "◀",
                Size = new System.Drawing.Size(44, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = System.Drawing.Color.FromArgb(55, 90, 160),
                ForeColor = System.Drawing.Color.White,
                Font = new System.Drawing.Font("Malgun Gothic", 10f, System.Drawing.FontStyle.Bold),
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnFilterPrev.FlatAppearance.BorderSize = 0;
            _btnFilterPrev.Click += (s, e) => NavigateFilterMatch(-1);

            _btnFilterNextFlat = new Button
            {
                Text = "▶",
                Size = new System.Drawing.Size(44, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = System.Drawing.Color.FromArgb(55, 90, 160),
                ForeColor = System.Drawing.Color.White,
                Font = new System.Drawing.Font("Malgun Gothic", 10f, System.Drawing.FontStyle.Bold),
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnFilterNextFlat.FlatAppearance.BorderSize = 0;
            _btnFilterNextFlat.Click += (s, e) => NavigateFilterMatch(1);

            Action layoutFilterBar = () =>
            {
                int rightEdge = pnlFilterBar.ClientSize.Width - 6;
                _btnFilterNextFlat.Location = new System.Drawing.Point(rightEdge - _btnFilterNextFlat.Width, 5);
                _btnFilterPrev.Location = new System.Drawing.Point(_btnFilterNextFlat.Left - _btnFilterPrev.Width - 4, 5);
                _lblFilterCount.Location = new System.Drawing.Point(_btnFilterPrev.Left - _lblFilterCount.Width - 4, 5);
                _pnlFilterBox.Width = Math.Max(120, _lblFilterCount.Left - _pnlFilterBox.Left - 6);
            };
            pnlFilterBar.SizeChanged += (s, e) => layoutFilterBar();

            pnlFilterBar.Controls.Add(_pnlFilterBox);
            pnlFilterBar.Controls.Add(_lblFilterCount);
            pnlFilterBar.Controls.Add(_btnFilterPrev);
            pnlFilterBar.Controls.Add(_btnFilterNextFlat);
            splitContainer1.Panel1.Controls.Add(pnlFilterBar);
            pnlFilterBar.BringToFront();
            tabControl1.BringToFront();
            layoutFilterBar();

            _txtFilterInput.KeyDown += (s, ke) =>
            {
                if (ke.KeyCode == Keys.Enter)
                {
                    ke.Handled = true;
                    ke.SuppressKeyPress = true;
                    if (_filterDebounceTimer != null && _filterDebounceTimer.Enabled)
                    {
                        _filterDebounceTimer.Stop();
                        ApplyFilterToActiveGrid();
                    }
                    NavigateFilterMatch(ke.Shift ? -1 : 1);
                }
            };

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
            // 선택 행(기본 진파랑+흰 글씨)과 검색 노란 하이라이트가 겹쳐 글자가 안 보이는 현상 차단
            olvValidatorRawLog.UseCustomSelectionColors = true;
            olvValidatorRawLog.SelectedBackColor = System.Drawing.Color.FromArgb(204, 228, 255);
            olvValidatorRawLog.SelectedForeColor = System.Drawing.Color.Black;
            olvValidatorRawLog.UnfocusedSelectedBackColor = System.Drawing.Color.FromArgb(224, 238, 252);
            olvValidatorRawLog.UnfocusedSelectedForeColor = System.Drawing.Color.Black;
            AttachLogCopyContextMenu(olvValidatorRawLog);

            // 💡 Time Jump UI: Designer에서 만든 컨트롤에 이벤트 연결
            InitializeTimeJumpUI();
        }

        private void AttachLogCopyContextMenu(ObjectListView grid)
        {
            var cms = new ContextMenuStrip();
            var itemCopyMsg = new ToolStripMenuItem("Copy Log Message", null, (s, e) =>
            {
                var selected = grid.SelectedObjects.Cast<RawLogModel>().ToList();
                if (selected.Count == 0) return;
                Clipboard.SetText(string.Join(Environment.NewLine, selected.Select(l => l.LogMessage ?? "")));
            });
            cms.Opening += (s, e) => itemCopyMsg.Enabled = grid.SelectedObjects.Count > 0;
            cms.Items.Add(itemCopyMsg);
            grid.ContextMenuStrip = cms;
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

                // [V1 / W3] 필터 적용 중(디바운스 대기 중 포함)이면 activeGrid.IndexOf로 가시 인덱스를 확인하고, 가려졌으면 필터 해제 후 점프
                int idx = activeGrid.IndexOf(closest);
                if (idx < 0 && (!string.IsNullOrWhiteSpace(GetFilterText()) || activeGrid.ModelFilter != null))
                {
                    ClearFilterSilently();
                    idx = activeGrid.IndexOf(closest);
                    ShowToast("필터가 해제되고 해당 시각으로 이동했습니다.", 2000);
                }
                if (idx < 0) return;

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
        /// <summary>
        /// [UX-3] 진행 중인 깜빡임이 있으면 원본 선택색과 RowFormatter를 먼저 원복해
        /// 연타 또는 탭 전환 시 주황색/임시 포맷터가 영구 오염되는 현상을 차단합니다.
        /// </summary>
        private void RestoreFlashState()
        {
            _flashTimer?.Stop();
            _flashTimer?.Dispose();
            _flashTimer = null;

            if (_flashActive && _flashGrid != null && !_flashGrid.IsDisposed)
            {
                _flashGrid.UseCustomSelectionColors = _flashOriginalUseCustom;
                _flashGrid.SelectedBackColor = _flashOriginalSelectedBack;
                _flashGrid.SelectedForeColor = _flashOriginalSelectedFore;
                _flashGrid.RowFormatter = _flashOriginalFormatter;
                _flashGrid.BuildList(true);
            }

            _flashActive = false;
            _flashGrid = null;
            _flashOriginalFormatter = null;
        }

        private void FlashJumpedRow(RawLogModel targetRow)
        {
            // [UX-3] 기존 깜빡임 상태를 반드시 원복한 뒤 깨끗한 원본을 캡처
            RestoreFlashState();

            var activeGrid = GetActiveGrid();
            var flashColor = System.Drawing.Color.FromArgb(255, 140, 0);
            var normalColor = activeGrid.BackColor;

            _flashGrid = activeGrid;
            _flashOriginalFormatter = activeGrid.RowFormatter;
            _flashOriginalUseCustom = activeGrid.UseCustomSelectionColors;
            _flashOriginalSelectedBack = activeGrid.SelectedBackColor;
            _flashOriginalSelectedFore = activeGrid.SelectedForeColor;
            _flashActive = true;

            int blinkCount = 0;
            const int MAX_BLINKS = 4;

            _flashTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _flashTimer.Tick += (s, e) =>
            {
                if (this.IsDisposed || _flashGrid == null || _flashGrid.IsDisposed)
                {
                    _flashTimer?.Stop();
                    _flashTimer?.Dispose();
                    _flashTimer = null;
                    _flashActive = false;
                    return;
                }

                bool isOn = (blinkCount % 2 == 0);

                _flashGrid.UseCustomSelectionColors = true;
                _flashGrid.SelectedBackColor = isOn ? flashColor : normalColor;
                _flashGrid.SelectedForeColor = System.Drawing.Color.Black;

                var origFmt = _flashOriginalFormatter;
                _flashGrid.RowFormatter = row =>
                {
                    if (row.RowObject == targetRow)
                    {
                        row.BackColor = isOn ? flashColor : normalColor;
                        row.ForeColor = System.Drawing.Color.Black;
                    }
                    else
                    {
                        origFmt?.Invoke(row);
                    }
                };
                _flashGrid.BuildList(true);

                blinkCount++;
                if (blinkCount >= MAX_BLINKS)
                {
                    RestoreFlashState();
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

            // [UX-5] 첫 유효 로그의 시각으로 dtpTimeJump 자동 초기화
            var firstValid = _validatorRawLogList.FirstOrDefault(l => l.LogTime != DateTime.MinValue);
            if (firstValid != null)
            {
                dtpTimeJump.Value = DateTime.Today.Add(firstValid.LogTime.TimeOfDay);
            }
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

                var steps = ScenarioRepository.LoadSteps(fullPath);
                if (steps == null || steps.Count == 0) return;

                _stepPreviewDialog.Show(this, olvValidatorRawLog, selected.ScenarioName, steps);
            });

            var menuEdit = new ToolStripMenuItem("시나리오 편집 (Edit)", null, (s, e) =>
            {
                if (olvScenarioRepository.SelectedObject == null) return;

                var selected = olvScenarioRepository.SelectedObject as ScenarioEvaluator;
                if (selected == null) return;

                if (treeScenarioGroup.SelectedNode == null || treeScenarioGroup.SelectedNode.Tag == null) return;
                string currentActiveDirectory = treeScenarioGroup.SelectedNode.Tag.ToString();
                string fullPath = Path.Combine(currentActiveDirectory, $"{selected.ScenarioName}.json");

                OpenScenarioEditor(fullPath, currentActiveDirectory);
            });

            var menuDuplicate = new ToolStripMenuItem("시나리오 복제 (Duplicate)", null, (s, e) =>
            {
                var selected = olvScenarioRepository.SelectedObject as ScenarioEvaluator;
                if (selected == null || treeScenarioGroup.SelectedNode?.Tag == null) return;

                string currentDir = treeScenarioGroup.SelectedNode.Tag.ToString();
                string srcPath = Path.Combine(currentDir, $"{selected.ScenarioName}.json");
                if (!File.Exists(srcPath))
                {
                    MessageBox.Show($"원본 파일을 찾을 수 없습니다:\n{srcPath}", "복제 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string copyName = $"{selected.ScenarioName}_Copy";
                string dstPath = Path.Combine(currentDir, $"{copyName}.json");
                int suffix = 2;
                while (File.Exists(dstPath))
                {
                    copyName = $"{selected.ScenarioName}_Copy{suffix++}";
                    dstPath = Path.Combine(currentDir, $"{copyName}.json");
                }

                try
                {
                    File.Copy(srcPath, dstPath, false);
                    Core.ScenarioEventBroker.PublishScenarioSaved();
                    ShowToast($"✓ 복제되었습니다 ({copyName}.json)");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"시나리오 복제 실패:\n{ex.Message}", "복제 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            });

            var menuDelete = new ToolStripMenuItem("시나리오 삭제 (Delete)", null, (s, e) =>
            {
                var selected = olvScenarioRepository.SelectedObject as ScenarioEvaluator;
                if (selected == null || treeScenarioGroup.SelectedNode?.Tag == null) return;

                string currentDir = treeScenarioGroup.SelectedNode.Tag.ToString();
                string fullPath = Path.Combine(currentDir, $"{selected.ScenarioName}.json");
                if (!File.Exists(fullPath))
                {
                    MessageBox.Show($"삭제할 파일을 찾을 수 없습니다:\n{fullPath}", "삭제 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var confirm = MessageBox.Show(
                    $"시나리오 파일 '{selected.ScenarioName}.json'을(를) 영구 삭제하시겠습니까?\n이 작업은 되돌릴 수 없습니다.",
                    "시나리오 삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes) return;

                try
                {
                    File.Delete(fullPath);
                    Core.ScenarioEventBroker.PublishScenarioSaved();
                    ShowToast($"✓ 삭제되었습니다 ({selected.ScenarioName}.json)");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"시나리오 삭제 실패:\n{ex.Message}", "삭제 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            });

            var menuSelectAll = new ToolStripMenuItem("전체 선택 (Select All)", null, (s, e) =>
            {
                olvScenarioRepository.CheckAll();
            });

            var menuUnselectAll = new ToolStripMenuItem("전체 해제 (Unselect All)", null, (s, e) =>
            {
                olvScenarioRepository.UncheckAll();
            });

            cms.Opening += (s, e) =>
            {
                bool has = (olvScenarioRepository.SelectedObject != null);
                bool hasItems = olvScenarioRepository.GetItemCount() > 0;
                menuViewSteps.Enabled = has;
                menuEdit.Enabled = has;
                menuDuplicate.Enabled = has;
                menuDelete.Enabled = has;
                menuSelectAll.Enabled = hasItems;
                menuUnselectAll.Enabled = hasItems;
            };

            cms.Items.Add(menuViewSteps);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuEdit);
            cms.Items.Add(menuDuplicate);
            cms.Items.Add(menuDelete);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuSelectAll);
            cms.Items.Add(menuUnselectAll);
            olvScenarioRepository.ContextMenuStrip = cms;
        }

        private void InitializeValidationResultGridView()
        {
            olvValidationResult.Columns.Clear();
            olvValidationResult.Font = new System.Drawing.Font("Malgun Gothic", 10.5f, System.Drawing.FontStyle.Bold);
            olvValidationResult.RowHeight = 35;
            olvValidationResult.ShowGroups = false;
            // [UX-7 / Pitfall #16] 잘린 결과 텍스트 확인용 툴팁 활성화 + TrueType 폰트 명시
            olvValidationResult.ShowItemToolTips = true;
            _tooltipFont = new System.Drawing.Font("Malgun Gothic", 9f);
            if (olvValidationResult.CellToolTip != null) olvValidationResult.CellToolTip.Font = _tooltipFont;
            if (olvValidationResult.HeaderToolTip != null) olvValidationResult.HeaderToolTip.Font = _tooltipFont;

            var resultCms = new ContextMenuStrip();
            resultCms.Items.Add(new ToolStripMenuItem("모두 펼치기 (Expand All)", null, (s, e) => olvValidationResult.ExpandAll()));
            resultCms.Items.Add(new ToolStripMenuItem("모두 접기 (Collapse All)", null, (s, e) => olvValidationResult.CollapseAll()));
            resultCms.Items.Add(new ToolStripSeparator());
            resultCms.Items.Add(new ToolStripMenuItem("결과 요약 복사 (Copy Summary)", null, (s, e) => CopyValidationResultSummary()));
            olvValidationResult.ContextMenuStrip = resultCms;

            // 💡 FormatCell에서 재사용할 Bold 폰트를 여기서 1회만 생성
            // FormatCell은 스크롤/리페인트마다 호출되므로 매번 new Font()를 생성하면 GDI 핸들이 누적됨
            _boldResultFont = new System.Drawing.Font(olvValidationResult.Font, System.Drawing.FontStyle.Bold);

            // [컬럼 명세] (ScenarioEvaluator / StepValidationReport / AnomalyReportItem 공용 지원)
            var colName = new OLVColumn("Scenario Name", "ScenarioName") { Width = 220 };
            colName.AspectGetter = row =>
            {
                if (row is ScenarioEvaluator ev) return ev.ScenarioName;
                if (row is StepValidationReport rep) return rep.StepDisplayHeader;
                if (row is AnomalyReportItem an) return an.DisplayHeader;
                return "";
            };

            var colStatus = new OLVColumn("Status", "Status") { Width = 100, TextAlign = HorizontalAlignment.Center };
            colStatus.AspectGetter = row =>
            {
                if (row is ScenarioEvaluator ev) return ev.Status.ToString().ToUpper();
                if (row is StepValidationReport rep) return rep.StepStatus?.ToUpper();
                if (row is AnomalyReportItem an) return an.CategoryLabel;
                return "";
            };

            var colProgress = new OLVColumn("Progress", "Progress") { Width = 130, TextAlign = HorizontalAlignment.Center };
            colProgress.AspectGetter = row =>
            {
                if (row is ScenarioEvaluator ev) return ev.Progress;
                if (row is StepValidationReport rep) return rep.StepProgress;
                if (row is AnomalyReportItem an) return an.StepInfo;
                return "";
            };

            var colMsg = new OLVColumn("Validation Message", "Message") { Width = 450 };
            colMsg.AspectGetter = row =>
            {
                if (row is ScenarioEvaluator ev) return ev.Message;
                if (row is StepValidationReport rep) return rep.StepMessage;
                if (row is AnomalyReportItem an) return an.SummaryMessage;
                return "";
            };

            olvValidationResult.Columns.AddRange(new ColumnHeader[] { colName, colStatus, colProgress, colMsg });
            olvValidationResult.View = View.Details;
            olvValidationResult.FullRowSelect = true;
            olvValidationResult.GridLines = true;

            olvValidationResult.UseCellFormatEvents = true;
            olvValidationResult.OwnerDraw = true;
            // [Pitfall #14] 비포커스 선택 행이 Windows 기본 회색으로 덮여 SUCCESS/FAILED 색상이 가려지는 현상 차단
            olvValidationResult.HideSelection = true;
            olvValidationResult.UseExplorerTheme = false;
            olvValidationResult.UseTranslucentSelection = false;
            olvValidationResult.UseCustomSelectionColors = true;
            olvValidationResult.SelectedBackColor = System.Drawing.Color.FromArgb(198, 226, 255);
            olvValidationResult.SelectedForeColor = System.Drawing.Color.Black;

            // [통합 스타일 엔진: 행 배경색 + 텍스트 강조]
            olvValidationResult.FormatCell += (s, e) =>
            {
                // 1. 부모 행 / 이상 항목 배경색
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
                else if (e.Model is AnomalyReportItem anomalyRow)
                {
                    if (anomalyRow.Category == AnomalyCategory.UnexpectedSignal)
                    {
                        e.SubItem.BackColor = System.Drawing.Color.FromArgb(255, 240, 210);
                        e.SubItem.ForeColor = System.Drawing.Color.Black;
                    }
                    else if (anomalyRow.Category == AnomalyCategory.Incomplete)
                    {
                        e.SubItem.BackColor = System.Drawing.Color.FromArgb(240, 242, 245);
                        e.SubItem.ForeColor = System.Drawing.Color.DimGray;
                    }
                    else
                    {
                        e.SubItem.BackColor = System.Drawing.Color.FromArgb(255, 222, 222);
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
                        if (child.StepStatus == ValidatorConstants.STATUS_FAILED)
                        {
                            e.SubItem.ForeColor = System.Drawing.Color.FromArgb(176, 42, 55);
                            e.SubItem.Font = _boldResultFont;
                        }
                        else if (child.StepStatus == ValidatorConstants.STATUS_INCOMPLETE)
                        {
                            e.SubItem.ForeColor = System.Drawing.Color.SlateGray;
                            e.SubItem.Font = _boldResultFont;
                        }
                    }
                    else if (e.Model is AnomalyReportItem an)
                    {
                        e.SubItem.Font = _boldResultFont;
                        if (an.Category == AnomalyCategory.UnexpectedSignal)
                            e.SubItem.ForeColor = System.Drawing.Color.DarkOrange;
                        else if (an.Category == AnomalyCategory.DirectionViolation)
                            e.SubItem.ForeColor = System.Drawing.Color.MediumVioletRed;
                        else if (an.Category == AnomalyCategory.Incomplete)
                            e.SubItem.ForeColor = System.Drawing.Color.SlateGray;
                        else
                            e.SubItem.ForeColor = System.Drawing.Color.FromArgb(200, 35, 51);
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
                else if (selected is AnomalyReportItem anomaly)
                {
                    PerformAnomalyTracking(anomaly);
                }
            };

            olvValidationResult.DoubleClick += handleSelect;
            _navDelayTimer = new System.Windows.Forms.Timer { Interval = 50 };
            _navDelayTimer.Tick += (st, et) =>
            {
                _navDelayTimer.Stop();
                if (this.IsDisposed || olvValidationResult.IsDisposed) return;
                if (olvValidationResult.SelectedObject is StepValidationReport child)
                {
                    PerformLogTracking(child);
                }
                else if (olvValidationResult.SelectedObject is AnomalyReportItem anomaly)
                {
                    PerformAnomalyTracking(anomaly);
                }
            };

            InitializeResultSummaryBar();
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

        private string GetFilterText()
        {
            return _txtFilterInput != null ? _txtFilterInput.Text : (txtLogFilter?.Text ?? string.Empty);
        }

        private void InitializeResultSummaryBar()
        {
            var pnlSummary = new Panel
            {
                Dock = DockStyle.Top,
                Height = 30,
                Padding = new Padding(6, 3, 6, 3),
                BackColor = System.Drawing.Color.FromArgb(245, 247, 250)
            };

            _lblResultKpi = new Label
            {
                Text = "검증 대기 중",
                Dock = DockStyle.Fill,
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                Font = new System.Drawing.Font("Malgun Gothic", 9f, System.Drawing.FontStyle.Bold),
                ForeColor = System.Drawing.Color.DimGray
            };

            _btnResultViewMode = new Button
            {
                Text = "이상 우선 보기",
                Dock = DockStyle.Right,
                Width = 112,
                FlatStyle = FlatStyle.Flat,
                BackColor = System.Drawing.Color.FromArgb(70, 100, 160),
                ForeColor = System.Drawing.Color.White,
                Cursor = Cursors.Hand,
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f, System.Drawing.FontStyle.Bold),
                Enabled = false
            };
            _btnResultViewMode.FlatAppearance.BorderSize = 0;
            _btnResultViewMode.Click += (s, e) =>
            {
                if (_lastValidationResult == null) return;
                _showingAnomaliesView = !_showingAnomaliesView;
                RenderValidationResultView();
            };

            var btnApplyPreset = new Button
            {
                Text = "STO 프리셋",
                Dock = DockStyle.Right,
                Width = 86,
                FlatStyle = FlatStyle.Flat,
                BackColor = System.Drawing.Color.FromArgb(46, 125, 90),
                ForeColor = System.Drawing.Color.White,
                Cursor = Cursors.Hand,
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f, System.Drawing.FontStyle.Bold)
            };
            btnApplyPreset.FlatAppearance.BorderSize = 0;
            btnApplyPreset.Click += (s, e) => ApplyPresetPackInteractive("STO");

            var spacer = new Panel { Dock = DockStyle.Right, Width = 6, BackColor = System.Drawing.Color.Transparent };

            pnlSummary.Controls.Add(_lblResultKpi);
            pnlSummary.Controls.Add(btnApplyPreset);
            pnlSummary.Controls.Add(spacer);
            pnlSummary.Controls.Add(_btnResultViewMode);
            splitContainer2.Panel2.Controls.Add(pnlSummary);
            olvValidationResult.BringToFront();
        }

        /// <summary>
        /// [프리셋 팩] 내장 프리셋(시나리오 + IN/OUT 패턴 + 포트 역할)을 원클릭 적용합니다.
        /// 기존 파일/규칙이 있으면 절대 조용히 덮어쓰지 않고 사용자 확인을 받습니다.
        /// </summary>
        private void ApplyPresetPackInteractive(string presetId)
        {
            var presetService = new PresetPackService();
            var manifest = presetService.LoadManifest(presetId);
            if (manifest == null)
            {
                MessageBox.Show($"프리셋 '{presetId}'을(를) 찾을 수 없습니다.", "Preset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string targetDir = (treeScenarioGroup.SelectedNode?.Tag as string);
            if (string.IsNullOrWhiteSpace(targetDir))
                targetDir = Util.GetMetaPath("Scenarios");

            LogValidatorRuleConfigManager.Load();
            var rules = LogValidatorRuleConfigManager.Current;

            bool overwriteFiles = false;
            bool overwriteRules = false;

            if (presetService.HasExistingDataConflict(presetId, targetDir, rules))
            {
                var dr = MessageBox.Show(
                    $"{manifest.DisplayName}\n\n{manifest.Description}\n\n" +
                    "이미 존재하는 시나리오 파일 또는 포트 규칙 설정이 있습니다.\n" +
                    "• [예(Y)] : 기존 파일 및 규칙을 프리셋 값으로 덮어쓰기\n" +
                    "• [아니오(N)] : 없는 시나리오만 추가 (기존 파일·규칙 유지)\n" +
                    "• [취소] : 적용 취소",
                    "프리셋 적용 확인",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (dr == DialogResult.Cancel) return;
                overwriteFiles = (dr == DialogResult.Yes);
                overwriteRules = (dr == DialogResult.Yes);
            }

            var applyResult = presetService.ApplyPreset(presetId, targetDir, rules, overwriteFiles, overwriteRules);
            if (applyResult.RulesApplied)
                LogValidatorRuleConfigManager.Save();

            if (treeScenarioGroup.SelectedNode != null)
                LoadFilesFromTargetNode(treeScenarioGroup.SelectedNode);

            // [AA4] 프리셋 적용 직후 해당 프리셋 시나리오들을 자동 체크해 바로 검증 가능하도록 단축
            var presetScenarioNames = new HashSet<string>(
                presetService.GetScenarioFileNames(presetId).Select(f => Path.GetFileNameWithoutExtension(f)),
                StringComparer.OrdinalIgnoreCase);
            if (presetScenarioNames.Count > 0 && olvScenarioRepository.Objects != null)
            {
                var toCheck = olvScenarioRepository.Objects
                    .OfType<ScenarioEvaluator>()
                    .Where(ev => presetScenarioNames.Contains(ev.ScenarioName))
                    .ToList();
                if (toCheck.Count > 0)
                    olvScenarioRepository.CheckObjects(toCheck);
            }

            MessageBox.Show(applyResult.FormatSummary(), "프리셋 적용 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RenderValidationResultView()
        {
            if (_lastValidationResult == null || olvValidationResult.IsDisposed) return;

            if (_showingAnomaliesView)
            {
                olvValidationResult.SetObjects(_lastValidationResult.Anomalies);
                _btnResultViewMode.Text = "시나리오 트리";
            }
            else
            {
                olvValidationResult.SetObjects(_lastValidationResult.Evaluators);
                _btnResultViewMode.Text = "이상 우선 보기";
            }
            olvValidationResult.SelectedObject = null;
        }

        private void PerformAnomalyTracking(AnomalyReportItem anomaly)
        {
            if (anomaly == null || anomaly.LineNo <= 0) return;
            PerformLogTracking(new StepValidationReport
            {
                StartLineNo = anomaly.LineNo,
                StartSourceFileName = anomaly.SourceFileName,
                MatchedLineNumbers = anomaly.MatchedLineNumbers
            });
        }

        private void CopyValidationResultSummary()
        {
            var sb = new StringBuilder();
            if (_lastValidationResult != null)
            {
                sb.AppendLine($"[Summary] Anomalies={_lastValidationResult.TotalAnomalyCount} (Unexpected={_lastValidationResult.UnexpectedSignalCount}, Direction={_lastValidationResult.DirectionViolationCount}, Failed={_lastValidationResult.TotalFailedCycles}) | Passed={_lastValidationResult.TotalPassedCycles} | Boundary={_lastValidationResult.TotalIncompleteCycles}");
                if (_lastValidationResult.Inventory != null && _lastValidationResult.Inventory.IsConfigured)
                {
                    var inv = _lastValidationResult.Inventory;
                    sb.AppendLine($"[Inventory] Fixed(IN={inv.FixedInCount}, OUT={inv.FixedOutCount}, Net={inv.NetFixedInventory}, PreExistingBoundary={inv.BoundaryPreExistingOutCount}) | Bidirectional(IN={inv.BidirectionalInCount}, OUT={inv.BidirectionalOutCount})");
                }
                if (_lastValidationResult.TimestampFallbackCount > 0 || _lastValidationResult.AllUnitsUnidentified)
                {
                    sb.AppendLine($"[Diagnostics] TimestampFallback={_lastValidationResult.TimestampFallbackCount}/{_lastValidationResult.TotalLogCount} | UnidentifiedUnit={_lastValidationResult.UnidentifiedUnitCount}/{_lastValidationResult.TotalLogCount}");
                }
                if (_lastValidationResult.Anomalies.Count > 0)
                {
                    sb.AppendLine("--- Anomalies / Boundary ---");
                    foreach (var an in _lastValidationResult.Anomalies)
                    {
                        sb.AppendLine($"{an.CategoryLabel}\t{an.DisplayHeader}\t{an.StepInfo}\t{an.SummaryMessage}");
                    }
                }
                sb.AppendLine("--- Scenarios ---");
                foreach (var ev in _lastValidationResult.Evaluators)
                {
                    sb.AppendLine($"{ev.ScenarioName}\t{ev.Status}\t{ev.Progress}\t{ev.Message}");
                }
            }
            else
            {
                var roots = olvValidationResult.Roots?.Cast<ScenarioEvaluator>().ToList();
                if (roots == null || roots.Count == 0) return;
                foreach (var ev in roots)
                {
                    sb.AppendLine($"{ev.ScenarioName}\t{ev.Status}\t{ev.Progress}\t{ev.Message}");
                }
            }

            Clipboard.SetText(sb.ToString());
            ShowToast("✓ 검증 결과 요약이 클립보드에 복사되었습니다.", 2000);
        }

        private void PerformLogTracking(StepValidationReport childReport)
        {
            if (childReport == null || childReport.StartLineNo <= 0) return;

            RestoreFlashState();

            // [UX-2 / W3] 필터가 켜져 있거나 디바운스 대기 중 ModelFilter가 살아 있으면 동기적으로 해제
            var currentGrid = GetActiveGrid();
            if (!string.IsNullOrWhiteSpace(GetFilterText()) || (currentGrid != null && currentGrid.ModelFilter != null))
            {
                ClearFilterSilently();
                ShowToast("필터가 해제되고 해당 사이클로 이동했습니다.", 2000);
            }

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
            AttachLogDropHandlers(olvValidatorRawLog);
        }

        private void AttachLogDropHandlers(ObjectListView grid)
        {
            grid.AllowDrop = true;

            grid.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
                else e.Effect = DragDropEffects.None;
            };

            grid.DragDrop += async (s, e) =>
            {
                string[] droppedPaths = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (droppedPaths == null || droppedPaths.Length == 0) return;
                await HandleDroppedLogPathsAsync(droppedPaths);
            };
        }

        private async System.Threading.Tasks.Task HandleDroppedLogPathsAsync(string[] droppedPaths, bool recordHistory = true)
        {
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
                UpdateEmptyHistoryOverlayVisibility();
                RefreshDateFilter();

                if (recordHistory && _validatorRawLogList.Count > 0)
                    RecordCurrentSessionToHistory();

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
                Cursor.Current = Cursors.Default;
            }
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
        private static readonly System.Drawing.Pen _swatchBorderPen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(130, 138, 150), 1f);
        private System.Drawing.SolidBrush _swatchBrush;

        private void InitializeHighlightColorButton()
        {
            // 💡 [단일 고정 프리셋] 하이라이트 색상 선택 버튼: 깔끔한 컬러 스와치 + "색상" 라벨
            _swatchBrush = new System.Drawing.SolidBrush(_highlightColor);
            var btnColor = new Button
            {
                Size = new System.Drawing.Size(66, 28),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = System.Drawing.Color.FromArgb(245, 247, 250),
                ForeColor = System.Drawing.Color.FromArgb(40, 44, 52),
                Text = "색상",
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 8, 0),
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f, System.Drawing.FontStyle.Bold),
            };
            btnColor.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(185, 192, 202);
            btnColor.FlatAppearance.BorderSize = 1;
            btnColor.Paint += (s, pe) =>
            {
                var swatchRect = new System.Drawing.Rectangle(8, 7, 14, 14);
                if (_swatchBrush != null)
                    pe.Graphics.FillRectangle(_swatchBrush, swatchRect);
                pe.Graphics.DrawRectangle(_swatchBorderPen, swatchRect);
            };
            btnColor.Disposed += (s, e) => { _swatchBrush?.Dispose(); _swatchBrush = null; };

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
                    _swatchBrush?.Dispose();
                    _swatchBrush = new System.Drawing.SolidBrush(_highlightColor);
                    btnColor.Invalidate();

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
            _sideAnimator = new SidePanelAnimator(this, splitContainer2.Panel2, panel2, SIDE_PANEL_WIDTH, startExpanded: true);
        }

        // ─────────────────────────────────────────────
        // 💡 파일 목록 패널: tabPage1(전체 탭) 상단에 접이식 UI로 추가
        // ─────────────────────────────────────────────
        private void InitializeFileListPanel()
        {
            const int TOGGLE_HEIGHT = 24;

            // 토글 헤더 버튼 ([단일 고정 프리셋])
            var btnToggle = new Button
            {
                Text = "▶  로드된 파일  (0개)",
                Font = new System.Drawing.Font("Malgun Gothic", 8.5f),
                Height = TOGGLE_HEIGHT,
                FlatStyle = FlatStyle.Flat,
                BackColor = System.Drawing.Color.FromArgb(245, 245, 245),
                ForeColor = System.Drawing.Color.FromArgb(60, 64, 72),
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 0, 0),
                Cursor = Cursors.Hand,
                Dock = DockStyle.Top
            };
            btnToggle.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(210, 210, 210);
            btnToggle.FlatAppearance.BorderSize = 1;
            btnToggle.Name = "btnFileListToggle";

            // 파일 태그가 들어갈 FlowLayoutPanel (초기에는 숨김)
            _fileTagContainer = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(4),
                BackColor = System.Drawing.Color.FromArgb(250, 250, 250),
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
                var menu = _btnUnitFilter.ContextMenuStrip;
                if (menu == null) return;
                if (menu.Visible)
                {
                    menu.Close();
                    return;
                }
                if ((DateTime.UtcNow - _unitFilterMenuClosedUtc).TotalMilliseconds < 150)
                    return;

                menu.Show(_btnUnitFilter, 0, _btnUnitFilter.Height);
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
                    ForeColor = System.Drawing.Color.FromArgb(40, 80, 140),
                    BackColor = System.Drawing.Color.FromArgb(230, 240, 255),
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
            RestoreFlashState();

            // [Q1] 진행 중인 비동기 검증이 있으면 즉시 취소하고 세대 번호 증가로 낡은 결과 반영 차단
            _validationGeneration++;
            try { _validationCts?.Cancel(); } catch { }
            _validationCts?.Dispose();
            _validationCts = null;
            _isValidating = false;
            Cursor.Current = Cursors.Default;
            if (!this.IsDisposed && materialButton1 != null && !materialButton1.IsDisposed)
                materialButton1.Enabled = true;

            // [UX-9] 검색창 텍스트 및 디바운스 타이머까지 동기 초기화
            ClearFilterSilently();

            // 데이터 초기화
            _validatorRawLogList.Clear();
            _loadedFilePaths.Clear();

            // 그리드 초기화
            olvValidatorRawLog.ClearObjects();
            olvValidatorRawLog.RowFormatter = null;
            olvValidatorRawLog.DefaultRenderer = null; // 💡 텍스트 필터 HighlightRenderer 잔류 방지
            olvValidatorRawLog.ModelFilter = null; // 💡 텍스트 필터 ModelFilter 잔류 방지
            UpdateEmptyHistoryOverlayVisibility();
            olvValidationResult.ClearObjects();
            _lastValidationResult = null;
            _showingAnomaliesView = false;
            if (_lblResultKpi != null)
            {
                _lblResultKpi.Text = "검증 대기 중";
                _lblResultKpi.ForeColor = System.Drawing.Color.DimGray;
            }
            if (_btnResultViewMode != null)
            {
                _btnResultViewMode.Enabled = false;
                _btnResultViewMode.Text = "이상 우선 보기";
            }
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

                // [UX-4] 같은 폴더 리로드 시 기존 체크 상태 보존 (폴더가 바뀌면 초기화)
                HashSet<string> previouslyChecked = null;
                if (string.Equals(targetDirectoryPath, _lastLoadedScenarioDir, StringComparison.OrdinalIgnoreCase))
                {
                    previouslyChecked = new HashSet<string>(
                        olvScenarioRepository.CheckedObjects.Cast<ScenarioEvaluator>().Select(ev => ev.ScenarioName),
                        StringComparer.OrdinalIgnoreCase);
                }

                _lastLoadedScenarioDir = targetDirectoryPath;
                _currentRepositoryList = ScenarioRepository.LoadEvaluatorsFromDirectory(targetDirectoryPath);
                olvScenarioRepository.SetObjects(_currentRepositoryList);

                if (previouslyChecked != null && previouslyChecked.Count > 0)
                {
                    var toRecheck = _currentRepositoryList.Where(ev => previouslyChecked.Contains(ev.ScenarioName)).ToList();
                    if (toRecheck.Count > 0)
                        olvScenarioRepository.CheckObjects(toRecheck);
                }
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

            RestoreFlashState();
            // [V3] 검증 시작 시 검색창 텍스트까지 동기 초기화
            ClearFilterSilently();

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

            LogValidatorRuleConfigManager.Load();
            bool hasPortRules = LogValidatorRuleConfigManager.Current != null && LogValidatorRuleConfigManager.Current.HasPortLifecycleRules;

            var checkedObjects = olvScenarioRepository.CheckedObjects;
            bool hasCheckedScenarios = checkedObjects != null && checkedObjects.Count > 0;
            if (!hasCheckedScenarios && !hasPortRules)
            {
                MessageBox.Show("선택된 시나리오와 포트 규칙이 모두 없습니다.\n시나리오를 1개 이상 체크하거나 [STO 프리셋] / 설정에서 포트 규칙을 적용해 주세요.", "Validation Guard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string currentActiveDirectory = (treeScenarioGroup.SelectedNode?.Tag as string) ?? Util.GetMetaPath("Scenarios");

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
                var checkedEvaluators = hasCheckedScenarios
                    ? checkedObjects.Cast<ScenarioEvaluator>().ToList()
                    : new List<ScenarioEvaluator>();
                var runResult = await _logValidatorService.RunValidationWithAnomaliesAsync(_validatorRawLogList, checkedEvaluators, currentActiveDirectory, token);
                if (!this.IsDisposed && !olvValidationResult.IsDisposed && myGeneration == _validationGeneration && !token.IsCancellationRequested)
                {
                    _lastValidationResult = runResult;

                    // [이상 탐지 1·2차 / X2·Y2·Y3·Z2·Z3] 1줄 KPI 갱신
                    if (_lblResultKpi != null)
                    {
                        var kpiParts = new List<string>();
                        if (runResult.TotalAnomalyCount > 0)
                        {
                            string detail = runResult.DirectionViolationCount > 0
                                ? $"비기대 {runResult.UnexpectedSignalCount} · 방향 {runResult.DirectionViolationCount} · 실패 {runResult.TotalFailedCycles}"
                                : $"비기대 {runResult.UnexpectedSignalCount} · 실패 {runResult.TotalFailedCycles}";
                            kpiParts.Add($"⚠ 이상: {runResult.TotalAnomalyCount}건 ({detail})");
                        }
                        else
                        {
                            kpiParts.Add("✓ 이상: 0건");
                        }

                        kpiParts.Add($"정상: {runResult.TotalPassedCycles}건");
                        kpiParts.Add($"경계: {runResult.TotalIncompleteCycles}건");

                        if (runResult.Inventory != null && runResult.Inventory.IsConfigured)
                        {
                            var inv = runResult.Inventory;
                            string invText = $"재고: IN {inv.FixedInCount}-OUT {inv.FixedOutCount}={inv.NetFixedInventory}";
                            if (inv.BidirectionalInCount > 0 || inv.BidirectionalOutCount > 0)
                                invText += $" (겸용 {inv.BidirectionalInCount}/{inv.BidirectionalOutCount})";
                            kpiParts.Add(invText);
                        }
                        else
                        {
                            // [Z2] 2차 포트 규칙 비활성 상태를 조용히 숨기지 않고 명시
                            kpiParts.Add("포트규칙: 미설정");
                        }

                        // [Y3 / Z3] 실제 포맷 불일치(유효 시각 비율 < 20%) 또는 전체 UnitID 미식별 시에만 경고 점등
                        if (runResult.HasTimestampFormatWarning)
                            kpiParts.Add($"⚠ 시각미파싱 {runResult.TimestampFallbackCount}/{runResult.TotalLogCount}");
                        if (runResult.AllUnitsUnidentified)
                            kpiParts.Add("⚠ UnitID 미식별(SYSTEM)");

                        _lblResultKpi.Text = string.Join("  |  ", kpiParts);
                        _lblResultKpi.ForeColor = runResult.TotalAnomalyCount > 0
                            ? System.Drawing.Color.Crimson
                            : ((runResult.HasTimestampFormatWarning || runResult.AllUnitsUnidentified)
                                ? System.Drawing.Color.DarkOrange
                                : (runResult.TotalPassedCycles > 0 || (runResult.Inventory != null && runResult.Inventory.IsConfigured) ? System.Drawing.Color.SeaGreen : System.Drawing.Color.DimGray));
                    }
                    if (_btnResultViewMode != null)
                    {
                        _btnResultViewMode.Enabled = true;
                    }

                    _showingAnomaliesView = runResult.TotalAnomalyCount > 0;
                    RenderValidationResultView();
                    RecordCurrentSessionToHistory();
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

        /// <summary>
        /// 파일 드롭 완료 후 UnitAnomalyAnalyzer를 통해 UnitID를 추출·그룹핑합니다.
        /// </summary>
        private void BuildUnitTabsAndGrids(List<RawLogModel> totalLogs)
        {
            if (totalLogs == null || totalLogs.Count == 0) return;

            while (tabControl1.TabPages.Count > 1)
                tabControl1.TabPages.RemoveAt(1);

            _unitGroupCache = UnitAnomalyAnalyzer.AssignAndGroupUnits(totalLogs, LogValidatorConfigManager.Current);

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
            cms.Opening += (s, e) =>
            {
                if (_btnUnitFilter != null && !_btnUnitFilter.IsDisposed)
                    _btnUnitFilter.Text = "+ Unit Filter ▲";
            };
            cms.Closed += (s, e) =>
            {
                _unitFilterMenuClosedUtc = DateTime.UtcNow;
                if (_btnUnitFilter != null && !_btnUnitFilter.IsDisposed)
                    _btnUnitFilter.Text = "+ Unit Filter ▼";
            };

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
            else if (tabControl1.TabPages.Count > 1)
            {
                cms.Items.Add(new ToolStripSeparator());
                var closeAllItem = new ToolStripMenuItem("열린 유닛 탭 모두 닫기")
                {
                    Font = _unitFilterMenuFont,
                    ForeColor = System.Drawing.Color.Crimson
                };
                closeAllItem.Click += (s, e) =>
                {
                    while (tabControl1.TabPages.Count > 1)
                    {
                        var tp = tabControl1.TabPages[tabControl1.TabPages.Count - 1];
                        tabControl1.TabPages.Remove(tp);
                        tp.Dispose();
                    }
                    RefreshUnitFilterButton();
                };
                cms.Items.Add(closeAllItem);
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
                UseCustomSelectionColors = true,
                SelectedBackColor = System.Drawing.Color.FromArgb(204, 228, 255),
                SelectedForeColor = System.Drawing.Color.Black,
                UnfocusedSelectedBackColor = System.Drawing.Color.FromArgb(224, 238, 252),
                UnfocusedSelectedForeColor = System.Drawing.Color.Black,
            };
            LogValidatorOlvGuard.AttachSafeToolTipFont(grid);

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

            // [UX-6] 유닛 탭 그리드에서도 파일 재드롭 및 로그 메시지 복사 지원
            AttachLogDropHandlers(grid);
            AttachLogCopyContextMenu(grid);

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

        private void RunAnomalyDetectionEngine(List<RawLogModel> totalLogs)
        {
            var result = UnitAnomalyAnalyzer.DetectAnomalies(totalLogs);

            if (result.IsEmpty)
            {
                lblAnomalyWarning.Visible = false;
                toolTipAnomaly.RemoveAll();
                return;
            }

            if (result.IsSystemOnly)
            {
                lblAnomalyWarning.Visible = true;
                lblAnomalyWarning.Text = "Abnormal Logs: 0 (System Only)";
                lblAnomalyWarning.ForeColor = System.Drawing.Color.DimGray;
                toolTipAnomaly.RemoveAll();
                return;
            }

            lblAnomalyWarning.Visible = true;
            toolTipAnomaly.RemoveAll();

            if (result.AnomalyCount == 0)
            {
                lblAnomalyWarning.Text = "Abnormal Logs: 0";
                lblAnomalyWarning.ForeColor = System.Drawing.Color.SeaGreen;
                toolTipAnomaly.SetToolTip(lblAnomalyWarning, result.TooltipText);
            }
            else
            {
                lblAnomalyWarning.Text = $"⚠ Abnormal Logs: {result.AnomalyCount}";
                lblAnomalyWarning.ForeColor = System.Drawing.Color.Crimson;
                toolTipAnomaly.SetToolTip(lblAnomalyWarning, result.TooltipText);
            }
        }

        #endregion

        #region [6. Real-time Regex Filtering]

        private void InitializeRuntimeFilter()
        {
            if (_txtFilterInput == null) return;

            // 💡 [LV-8] 200ms 디바운스 타이머로 타이핑 중 대용량 그리드 연속 재빌드 방지
            _filterDebounceTimer = new System.Windows.Forms.Timer { Interval = 200 };
            _filterDebounceTimer.Tick += (s, e) =>
            {
                _filterDebounceTimer.Stop();
                if (this.IsDisposed) return;
                ApplyFilterToActiveGrid();
            };

            _txtFilterInput.TextChanged += (s, e) =>
            {
                if (_suppressFilterTextChanged) return;
                _filterMatchIndex = -1; // 키워드 바뀌면 순회 초기화
                _filterDebounceTimer.Stop();
                _filterDebounceTimer.Start();
            };

            // 💡 탭 전환 시 이전 탭 그리드 필터 초기화 및 깜빡임 원복 후 새 탭에 재적용
            tabControl1.SelectedIndexChanged += (s, e) =>
            {
                RestoreFlashState();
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
        /// [UX-2 / UX-9 / V1 / V3] TextChanged 디바운스를 유발하지 않고 검색창과 활성 그리드 필터를 즉시 동기 해제합니다.
        /// </summary>
        private void ClearFilterSilently()
        {
            _filterDebounceTimer?.Stop();
            _filterMatchIndex = -1;

            if (_txtFilterInput != null && !string.IsNullOrEmpty(_txtFilterInput.Text))
            {
                _suppressFilterTextChanged = true;
                try { _txtFilterInput.Text = string.Empty; }
                finally { _suppressFilterTextChanged = false; }
            }

            var activeGrid = GetActiveGrid();
            if (activeGrid != null && !activeGrid.IsDisposed)
            {
                activeGrid.ModelFilter = null;
                activeGrid.DefaultRenderer = null;
            }

            if (_lblFilterCount != null)
                _lblFilterCount.Text = string.Empty;
        }

        private void NavigateFilterMatch(int direction)
        {
            string keyword = GetFilterText();
            if (string.IsNullOrWhiteSpace(keyword)) return;

            var activeGrid = GetActiveGrid();
            var filteredObjects = activeGrid.FilteredObjects.Cast<RawLogModel>().ToList();
            if (filteredObjects.Count == 0)
            {
                if (_lblFilterCount != null) _lblFilterCount.Text = "0 / 0";
                return;
            }

            var matchObjects = new List<RawLogModel>();
            try
            {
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
            catch { return; }

            if (matchObjects.Count == 0)
            {
                if (_lblFilterCount != null) _lblFilterCount.Text = "0 / 0";
                return;
            }

            if (direction >= 0)
            {
                _filterMatchIndex++;
                if (_filterMatchIndex >= matchObjects.Count)
                    _filterMatchIndex = 0;
            }
            else
            {
                _filterMatchIndex--;
                if (_filterMatchIndex < 0)
                    _filterMatchIndex = matchObjects.Count - 1;
            }

            if (_lblFilterCount != null)
                _lblFilterCount.Text = $"{_filterMatchIndex + 1} / {matchObjects.Count}";

            var targetRow = matchObjects[_filterMatchIndex];
            int gridIndex = activeGrid.IndexOf(targetRow);
            if (gridIndex < 0) return;

            activeGrid.SelectedObject = targetRow;

            int visibleRows = activeGrid.Height / Math.Max(1, activeGrid.RowHeightEffective);
            int centeredTop = gridIndex - (visibleRows / 2);
            activeGrid.TopItemIndex = Math.Max(0, centeredTop);

            activeGrid.Focus();
            FlashJumpedRow(targetRow);
        }

        private void ApplyFilterToActiveGrid()
        {
            string keyword = GetFilterText();
            ObjectListView activeGrid = GetActiveGrid();

            if (string.IsNullOrWhiteSpace(keyword))
            {
                activeGrid.ModelFilter = null;
                activeGrid.DefaultRenderer = null;
                if (_lblFilterCount != null) _lblFilterCount.Text = string.Empty;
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
                    // [T2] 잘못된 정규식 타이핑 중간에 지연 컴파일 필터가 그리드에 장착되지 않도록 먼저 정규식 검증
                    var compiledFilterRegex = new Regex(keyword, RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(200));

                    // [S1 / R3 원복] 전체 컬럼(Line/Time/Log Message/Source File) 검색 및 HighlightTextRenderer 일치를 위해
                    // ObjectListView 공식 TextMatchFilter.Regex 조합 복원
                    var filter = TextMatchFilter.Regex(activeGrid, keyword);
                    activeGrid.ModelFilter = filter;
                    activeGrid.DefaultRenderer = new HighlightTextRenderer(filter)
                    {
                        FillBrush = _searchHighlightBrush,
                        FramePen = _searchHighlightPen,
                        UseRoundedRectangle = true
                    };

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
                    if (_lblFilterCount != null)
                    {
                        // [W2] 순회 대상(NavigateFilterMatch)과 동일한 LogMessage 매칭 수로 분모 통일
                        int msgMatchCount = 0;
                        foreach (var obj in activeGrid.FilteredObjects)
                        {
                            if (obj is RawLogModel log && log.LogMessage != null)
                            {
                                try
                                {
                                    if (compiledFilterRegex.IsMatch(log.LogMessage))
                                        msgMatchCount++;
                                }
                                catch (RegexMatchTimeoutException) { }
                            }
                        }
                        _lblFilterCount.Text = msgMatchCount > 0 ? $"0 / {msgMatchCount}" : "0 / 0";
                    }
                }
                catch (Exception)
                {
                    // 정규식 타이핑 중간 예외 흡수
                }
            }
        }

        #endregion




        private void ShowToast(string message, int durationMs = 3000)
        {
            _toast.Show(this, message, durationMs);
        }

        private void LogValidatorForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            try
            {
                _validationGeneration++;
                try { _validationCts?.Cancel(); } catch { }
                _validationCts?.Dispose();
                _validationCts = null;

                DisposeRecentHistoryResources();

                ScenarioEventBroker.OnScenarioSaved -= OnRuntimeScenarioRefresh;

                _navDelayTimer?.Stop();
                _navDelayTimer?.Dispose();
                _navDelayTimer = null;

                _flashTimer?.Stop();
                _flashTimer?.Dispose();
                _flashTimer = null;

                _filterDebounceTimer?.Stop();
                _filterDebounceTimer?.Dispose();
                _filterDebounceTimer = null;

                _sideAnimator?.Dispose();
                _toast.Dispose();

                if (_btnUnitFilter != null)
                {
                    var oldMenu = _btnUnitFilter.ContextMenuStrip;
                    _btnUnitFilter.ContextMenuStrip = null;
                    oldMenu?.Dispose();
                }

                if (olvValidationResult != null && !olvValidationResult.IsDisposed)
                {
                    olvValidationResult.ContextMenuStrip = null;
                    LogValidatorOlvGuard.AttachSafeToolTipFont(olvValidationResult);
                }

                if (olvScenarioRepository != null && !olvScenarioRepository.IsDisposed)
                {
                    olvScenarioRepository.ContextMenuStrip = null;
                    LogValidatorOlvGuard.AttachSafeToolTipFont(olvScenarioRepository);
                }

                if (olvValidatorRawLog != null && !olvValidatorRawLog.IsDisposed)
                {
                    olvValidatorRawLog.ModelFilter = null;
                    olvValidatorRawLog.RowFormatter = null;
                    olvValidatorRawLog.DefaultRenderer = null;
                    olvValidatorRawLog.ContextMenuStrip = null;
                    LogValidatorOlvGuard.AttachSafeToolTipFont(olvValidatorRawLog);
                }

                // 동적 생성된 유닛 탭 OLV도 종료 직전 필터/포맷터 분리 및 안전 툴팁 폰트 보장
                if (tabControl1 != null && !tabControl1.IsDisposed)
                {
                    for (int i = 1; i < tabControl1.TabPages.Count; i++)
                    {
                        var subGrid = tabControl1.TabPages[i].Controls.OfType<ObjectListView>().FirstOrDefault();
                        if (subGrid != null && !subGrid.IsDisposed)
                        {
                            subGrid.ModelFilter = null;
                            subGrid.RowFormatter = null;
                            subGrid.DefaultRenderer = null;
                            subGrid.ContextMenuStrip = null;
                            LogValidatorOlvGuard.AttachSafeToolTipFont(subGrid);
                        }
                    }
                }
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
            _tooltipFont?.Dispose();
            _tooltipFont = null;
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

        private void OpenScenarioEditor(string fullPath, string folderPath)
        {
            if (!string.IsNullOrEmpty(fullPath))
            {
                string normalizedTarget = Path.GetFullPath(fullPath);
                foreach (Form openForm in Application.OpenForms)
                {
                    if (openForm is LogScenarioForm existing && !existing.IsDisposed && !string.IsNullOrEmpty(existing.LoadedFilePath))
                    {
                        try
                        {
                            if (string.Equals(Path.GetFullPath(existing.LoadedFilePath), normalizedTarget, StringComparison.OrdinalIgnoreCase))
                            {
                                if (existing.WindowState == FormWindowState.Minimized)
                                    existing.WindowState = FormWindowState.Normal;
                                existing.BringToFront();
                                existing.Activate();
                                return;
                            }
                        }
                        catch { }
                    }
                }

                new LogScenarioForm(fullPath).Show();
                return;
            }

            var blankEditor = new LogScenarioForm();
            blankEditor.SetTargetDirectory(folderPath);
            blankEditor.Show();
        }

        private void btnOpenScenarioEditor_Click(object sender, EventArgs e)
        {
            // 시나리오 편집기를 열기 (선택된 시나리오가 있으면 기존 창 재사용/오픈, 없으면 선택 폴더 기준 빈 편집기)
            if (treeScenarioGroup.SelectedNode?.Tag == null)
            {
                MessageBox.Show("Please select a scenario folder from the tree first.",
                    "Scenario Editor", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string folderPath = treeScenarioGroup.SelectedNode.Tag.ToString();

            var selectedEval = olvScenarioRepository.SelectedObject as ScenarioEvaluator;
            if (selectedEval != null)
            {
                string fullPath = System.IO.Path.Combine(folderPath, $"{selectedEval.ScenarioName}.json");
                OpenScenarioEditor(fullPath, folderPath);
            }
            else
            {
                OpenScenarioEditor(null, folderPath);
            }
        }

        private void btnFilterNext_Click(object sender, EventArgs e)
        {
            NavigateFilterMatch(1);
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close(); // FormClosing 이벤트가 자동으로 호출되어 리소스 정리
        }


    }
}