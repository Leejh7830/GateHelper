using BrightIdeasSoftware;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;
using GateHelper.LogValidator.Services;
using GateHelper.LogValidator.UI;
using MaterialSkin;
using MaterialSkin.Controls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace GateHelper.LogValidator
{
    public partial class LogScenarioForm : MaterialForm
    {
        private readonly LogParser _logParser = new LogParser(); // 💡 ScenarioForm 드롭존에서 직접 사용

        private List<RawLogModel> _rawLogList = new List<RawLogModel>();
        private List<UnitTemplateModel> _unitTemplateList = new List<UnitTemplateModel>();
        private List<ScenarioStepModel> _scenarioLadderList = new List<ScenarioStepModel>();

        // 💡 스텝 행 드래그 순서 변경용 추적 필드
        private ScenarioStepModel _draggingStep = null;
        private Point _dragStartPoint;

        // 💡 우측 컨트롤 패널 슬라이드 토글 및 토스트 공용 헬퍼 ([4차 구조 분리])
        private SidePanelAnimator _sideAnimator;
        private readonly LogValidatorToast _toast = new LogValidatorToast();
        private const int SIDE_PANEL_WIDTH = 200; // pnlControlButtons 너비와 동일

        private UnitTemplateModel _selectedTemplateForEdit = null;

        private string _originalLogBackup = string.Empty; // [수동 마스킹 보존 락] 원본 로그 백업용
        private ScenarioStepModel _selectedLadderStepForEdit;
        private string _currentScenarioDirectory; // [LV-4] 하위 폴더 시나리오 편집 시 원본 저장 경로 유지
        private string _loadedFilePath; // 현재 편집 중인 시나리오 파일 전체 경로 (중복 창 방지 및 자체 저장/이름변경 감지용)
        private DateTime _loadedFileWriteTimeUtc = DateTime.MinValue; // 외부 수정 충돌 감지용 마지막 쓰기 시각
        private string _savedSnapshot = string.Empty; // [UX-8(d)] 스냅샷 기반 미저장 변경 감지
        private string _builderBaselineName = string.Empty; // [F2] 빌더 단순 선택과 실제 수정을 구분하기 위한 기준값
        private string _builderBaselinePattern = string.Empty;
        private TextBox _txtRawLogFind; // [UX-8(a)] 원시 로그 최소 찾기 입력창
        private int _rawFindIndex = -1;

        public string LoadedFilePath => _loadedFilePath;

        public void SetTargetDirectory(string directoryPath)
        {
            if (!string.IsNullOrEmpty(directoryPath) && Directory.Exists(directoryPath))
            {
                _currentScenarioDirectory = directoryPath;
            }
        }

        /// <summary>
        /// [사용자 결정: 시나리오 편집기 전체 1개 단일 실행]
        /// 이미 열린 편집기를 활성화하고, 다른 파일 요청 시 미저장 변경사항을 확인한 뒤 전환합니다.
        /// </summary>
        public void TrySwitchToFile(string filePath, string targetDirectory)
        {
            if (this.WindowState == FormWindowState.Minimized)
                this.WindowState = FormWindowState.Normal;
            this.BringToFront();
            this.Activate();

            if (string.IsNullOrEmpty(filePath))
            {
                if (!HasUnsavedChanges() && _scenarioLadderList.Count == 0 && string.IsNullOrEmpty(_loadedFilePath))
                {
                    SetTargetDirectory(targetDirectory);
                }
                ShowToast("이미 열린 시나리오 편집기를 활성화했습니다.");
                return;
            }

            if (!string.IsNullOrEmpty(_loadedFilePath))
            {
                try
                {
                    if (string.Equals(Path.GetFullPath(_loadedFilePath), Path.GetFullPath(filePath), StringComparison.OrdinalIgnoreCase))
                        return;
                }
                catch { }
            }

            if (HasUnsavedChanges())
            {
                var confirm = MessageBox.Show(
                    $"현재 편집 중인 시나리오에 저장되지 않은 변경사항이 있습니다.\n저장하지 않고 '{Path.GetFileName(filePath)}'(으)로 전환하시겠습니까?",
                    "시나리오 전환 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes) return;
            }

            LoadScenarioFile(filePath);
        }

        // 💡 [성능 최적화] 마스킹 패턴을 정규식으로 변환할 때마다 새로 생성하지 않고 캐싱하여 재사용
        private Dictionary<string, Regex> _previewRegexCache = new Dictionary<string, Regex>();

        public LogScenarioForm()
        {
            InitializeComponent();
            // [단일 고정 라이트 프리셋] 메인 테마 매니저에 등록하지 않고 독립 라이트 프리셋 유지
            this.ResizeRedraw = true;

            InitializeRawLogGridView();
            InitializeUnitRepositoryGridView();
            InitializeScenarioLadderGridView();
            LogValidatorOlvGuard.AttachSafeToolTipFont(olvScenarioRawLog);
            LogValidatorOlvGuard.AttachSafeToolTipFont(olvUnitRepository);
            LogValidatorOlvGuard.AttachSafeToolTipFont(olvScenarioLadder);
            InitializeDropZone();
            InitializeBuilderContextMenu(); // 💡 생성자에서 1회만 생성 (선택 시마다 재생성하던 버그 수정)
            InitializeUnitRepositoryContextMenu(); // 유닛 카드 우클릭 삭제 메뉴
            InitializeSideToggle();         // 💡 우측 컨트롤 패널 슬라이드 토글
            ApplyPhase3UiPolish();          // 💡 [LV-12 / LV-13] 리사이즈 Anchor, 재드롭, BMP 버튼 텍스트 적용

            // 영속 저장된 유닛 템플릿 카드 자동 복원
            _unitTemplateList = UnitTemplateRepository.LoadTemplates();
            olvUnitRepository.SetObjects(_unitTemplateList);

            // [단일 고정 라이트 프리셋] 버튼·그리드·입력창·패널 전체 고정 라이트 팔레트 일괄 적용
            LogValidatorFixedTheme.StylePrimaryButton(btnRegisterUnit);
            LogValidatorFixedTheme.StylePrimaryButton(btnNewScenario);
            LogValidatorFixedTheme.StylePrimaryButton(btnLoadScenario);
            LogValidatorFixedTheme.StylePrimaryButton(btnSaveScenario);
            LogValidatorFixedTheme.StyleSecondaryButton(btnClose);
            LogValidatorFixedTheme.Apply(this);

            MarkScenarioClean();            // 💡 [UX-8(d)] 초기 깨끗한 스냅샷 기록
            CaptureBuilderBaseline();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            LogValidatorFormBorder.Draw(this, e.Graphics);
        }

        private string BuildScenarioSnapshot()
        {
            string name = txtScenarioName?.Text?.Trim() ?? string.Empty;
            string stepsJson = JsonSerializer.Serialize(_scenarioLadderList);
            return $"{name}\n{stepsJson}";
        }

        private void MarkScenarioClean()
        {
            _savedSnapshot = BuildScenarioSnapshot();
        }

        private void CaptureBuilderBaseline()
        {
            _builderBaselineName = txtEventName?.Text ?? string.Empty;
            _builderBaselinePattern = rtbMaskedPreview?.Text ?? string.Empty;
        }

        private bool HasUnsavedChanges()
        {
            bool ladderDirty = !string.Equals(_savedSnapshot, BuildScenarioSnapshot(), StringComparison.Ordinal);
            bool builderDirty = !string.Equals(txtEventName?.Text ?? string.Empty, _builderBaselineName, StringComparison.Ordinal)
                || !string.Equals(rtbMaskedPreview?.Text ?? string.Empty, _builderBaselinePattern, StringComparison.Ordinal);
            return ladderDirty || builderDirty;
        }

        private string FormatValidationIssues(List<ScenarioValidationIssue> issues)
        {
            var sb = new System.Text.StringBuilder();
            int limit = Math.Min(issues.Count, 10);
            for (int i = 0; i < limit; i++)
            {
                var issue = issues[i];
                string tag = issue.Severity == ScenarioIssueSeverity.Error ? "[오류]" : "[경고]";
                sb.AppendLine($"• {tag} {issue.Message}");
            }
            if (issues.Count > limit)
            {
                sb.AppendLine($"... 외 {issues.Count - limit}건");
            }
            return sb.ToString().TrimEnd();
        }

        private void ApplyPhase3UiPolish()
        {
            // [LV-12] 리사이즈 대응 Anchor / Dock
            olvUnitRepository.Dock = DockStyle.Fill;
            groupBox1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtEventName.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            rtbMaskedPreview.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            btnRegisterUnit.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            // [LV-12] 최초 드롭 이후에도 다른 로그 파일을 바로 재드롭 가능하도록 그리드에 핸들러 연결
            olvScenarioRawLog.DragEnter += PnlDropZone_DragEnter;
            olvScenarioRawLog.DragDrop += PnlDropZone_DragDrop;

            // [LV-13] 서러게이트 이모지 → BMP 표준 기호 통일 (Pitfall #5/#8)
            btnRegisterUnit.Text = "✓ Register";
            btnNewScenario.Text = "+ New";
            btnLoadScenario.Text = "↗ Load";
            btnSaveScenario.Text = "★ Save";
            btnClose.Text = "✕ Close";

            // [UX-8(a)] 편집기 좌측 원시 로그 최소 찾기(Find) 바 추가
            InitializeRawLogFindBar();
        }

        private void InitializeRawLogFindBar()
        {
            var pnlFind = new Panel
            {
                Dock = DockStyle.Top,
                Height = 30,
                Padding = new Padding(4, 3, 4, 3)
            };

            var lblFind = new Label
            {
                Text = "Find:",
                AutoSize = false,
                Width = 36,
                Dock = DockStyle.Left,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold)
            };

            _txtRawLogFind = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Malgun Gothic", 9f)
            };
            _txtRawLogFind.TextChanged += (s, e) => _rawFindIndex = -1;
            _txtRawLogFind.KeyDown += (s, ke) =>
            {
                if (ke.KeyCode == Keys.Enter)
                {
                    ke.Handled = true;
                    ke.SuppressKeyPress = true;
                    FindInRawLog(ke.Shift ? -1 : 1);
                }
            };

            var btnPrev = new Button
            {
                Text = "◀",
                Width = 28,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Malgun Gothic", 8f, FontStyle.Bold)
            };
            btnPrev.FlatAppearance.BorderSize = 1;
            btnPrev.Click += (s, e) => FindInRawLog(-1);

            var btnNext = new Button
            {
                Text = "▶",
                Width = 28,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Malgun Gothic", 8f, FontStyle.Bold)
            };
            btnNext.FlatAppearance.BorderSize = 1;
            btnNext.Click += (s, e) => FindInRawLog(1);

            pnlFind.Controls.Add(_txtRawLogFind);
            pnlFind.Controls.Add(lblFind);
            pnlFind.Controls.Add(btnPrev);
            pnlFind.Controls.Add(btnNext);

            splitContainer1.Panel1.Controls.Add(pnlFind);
            pnlFind.SendToBack();
            olvScenarioRawLog.BringToFront();
            pnlDropZone.BringToFront();
        }

        private void FindInRawLog(int direction)
        {
            if (_rawLogList == null || _rawLogList.Count == 0 || _txtRawLogFind == null) return;
            string keyword = _txtRawLogFind.Text;
            if (string.IsNullOrWhiteSpace(keyword)) return;

            int count = _rawLogList.Count;
            int start = _rawFindIndex < 0 ? (direction >= 0 ? 0 : count - 1) : _rawFindIndex + direction;

            for (int step = 0; step < count; step++)
            {
                int idx = ((start + step * direction) % count + count) % count;
                var log = _rawLogList[idx];
                if (log?.LogMessage != null && log.LogMessage.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _rawFindIndex = idx;
                    olvScenarioRawLog.SelectedObject = log;
                    int visibleRows = olvScenarioRawLog.Height / Math.Max(1, olvScenarioRawLog.RowHeightEffective);
                    olvScenarioRawLog.TopItemIndex = Math.Max(0, idx - visibleRows / 2);
                    olvScenarioRawLog.EnsureModelVisible(log);
                    return;
                }
            }

            ShowToast($"'{keyword}' 일치 항목이 없습니다.", 2000);
        }

        // 💡 [신규 UX 고도화 인터락] 검증기에서 우클릭 소환 시 파일 경로를 직접 물고 열리는 생성자
        public LogScenarioForm(string autoLoadFilePath) : this()
        {
            _loadedFilePath = autoLoadFilePath;
            // 폼이 로드되어 완전히 활성화된 시점에 안전하게 파일 로드 엔진 트리거
            this.Load += (s, e) =>
            {
                if (!string.IsNullOrEmpty(autoLoadFilePath) && File.Exists(autoLoadFilePath))
                {
                    try
                    {
                        // 💡 기존 편집기 내부에 이미 무결하게 구현되어 있는 
                        // "파일 선택 후 리스트뷰에 세팅하는 로직"의 핵심 메서드를 직접 강제 호출합니다.
                        // (메서드명이 다를 경우 현재 편집기 내부의 JSON 로드 실행 메서드명으로 매핑해 주십시오)
                        LoadScenarioFile(autoLoadFilePath);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"시나리오 자동 타겟 로드 실패: {ex.Message}");
                    }
                }
            };
        }

        #region [1. Grid & Column Setup]

        private void InitializeRawLogGridView()
        {
            olvScenarioRawLog.Columns.Clear();

            var colLineNo = new OLVColumn("Line", "LineNo") { Width = 60, TextAlign = HorizontalAlignment.Center };
            var colMessage = new OLVColumn("Log Message", "LogMessage") { Width = 750 };

            olvScenarioRawLog.Columns.AddRange(new ColumnHeader[] { colLineNo, colMessage });
            olvScenarioRawLog.View = View.Details;
            olvScenarioRawLog.FullRowSelect = true;
            olvScenarioRawLog.GridLines = true;
            olvScenarioRawLog.Visible = false;

            olvScenarioRawLog.RowFormatter = rowObject =>
            {
                var logModel = rowObject.RowObject as RawLogModel;
                if (logModel != null && _scenarioLadderList != null && _scenarioLadderList.Count > 0)
                {
                    bool isMatchedRule = false;
                    foreach (var step in _scenarioLadderList)
                    {
                        if (string.IsNullOrEmpty(step.MaskingPattern)) continue;

                        // 💡 [LV-3] 엔진과 동일한 공용 LogPatternMatcher 사용 (Regex.Escape + ^...$ 통일)
                        if (!_previewRegexCache.TryGetValue(step.MaskingPattern, out Regex cachedRegex))
                        {
                            cachedRegex = LogPatternMatcher.BuildRegex(step.MaskingPattern);
                            _previewRegexCache[step.MaskingPattern] = cachedRegex;
                        }

                        if (LogPatternMatcher.IsMatch(cachedRegex, logModel.LogMessage))
                        {
                            isMatchedRule = true;
                            break;
                        }
                    }

                    bool isInitialSequenceZone = logModel.LogMessage != null && logModel.LogMessage.Contains("CreateLogIfNecessary");

                    if (isMatchedRule || isInitialSequenceZone)
                    {
                        rowObject.BackColor = System.Drawing.Color.FromArgb(255, 243, 205);
                        rowObject.ForeColor = System.Drawing.Color.Black;
                    }
                    else
                    {
                        rowObject.BackColor = olvScenarioRawLog.BackColor;
                        rowObject.ForeColor = olvScenarioRawLog.ForeColor;
                    }
                }
            };
        }

        private void InitializeUnitRepositoryGridView()
        {
            olvUnitRepository.Columns.Clear();

            // 💡 [폰트 무결성 인터락] 사다리와 동일한 스케일의 맑은 고딕(Bold)을 주입하여 한글 찌그러짐 원천 차단
            olvUnitRepository.Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold);

            // 폰트가 커짐에 따라 리스트 행 높이(RowHeight)도 촘촘하지 않게 여유 공간을 부여 (선택 사항)
            olvUnitRepository.RowHeight = 30;

            var colName = new OLVColumn("Unit Name", "EventName")
            {
                Width = olvUnitRepository.Width - 25,
                TextAlign = HorizontalAlignment.Left
            };

            olvUnitRepository.Columns.AddRange(new ColumnHeader[] { colName });
            olvUnitRepository.View = View.Details;
            olvUnitRepository.FullRowSelect = true;
            olvUnitRepository.GridLines = true;

            olvUnitRepository.ShowGroups = false;
            olvUnitRepository.HeaderUsesThemes = false;
            olvUnitRepository.ShowItemToolTips = false;
            olvUnitRepository.SelectedIndexChanged += olvUnitRepository_SelectedIndexChanged;
        }

        private void InitializeScenarioLadderGridView()
        {
            olvScenarioLadder.Columns.Clear();

            // 💡 [폰트 무결성 인터락] 한글 축소 왜곡 및 자간 찌그러짐을 방지하기 위해 가독성이 검증된 맑은 고딕(Bold)으로 통합 스케일 셋업
            olvScenarioLadder.Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold);

            var colStep = new OLVColumn("Step", "StepNo") { Width = 50, TextAlign = HorizontalAlignment.Center };

            var colEQP = new OLVColumn("EQP", "EventName") { Width = 130, TextAlign = HorizontalAlignment.Center };
            // 1. EQP 컬럼 보정
            colEQP.AspectGetter = row => {
                var step = (ScenarioStepModel)row;
                string dir = step.Direction?.Trim().ToUpper(); // 💡 공백 제거 및 대문자 강제 변환
                return dir == "TX" ? step.EventName : string.Empty;
            };

            var colServer = new OLVColumn("SERVER", "EventName") { Width = 130, TextAlign = HorizontalAlignment.Center };
            // 2. SERVER 컬럼 보정
            colServer.AspectGetter = row => {
                var step = (ScenarioStepModel)row;
                string dir = step.Direction?.Trim().ToUpper(); // 💡 공백 제거 및 대문자 강제 변환
                return dir == "RX" ? step.EventName : string.Empty;
            };

            var colLine = new OLVColumn("Flow Line", "Direction") { Width = 90, TextAlign = HorizontalAlignment.Center };
            // 3. Flow Line(화살표) 컬럼 보정
            colLine.AspectGetter = row => {
                string dir = ((ScenarioStepModel)row).Direction?.Trim().ToUpper();
                return dir == "TX" ? "───▶" : "◀───";
            };


            var colPattern = new OLVColumn("Message Format / Rules", "MaskingPattern") { Width = 480 };
            colPattern.AspectGetter = row =>
            {
                string rawPattern = ((ScenarioStepModel)row).MaskingPattern;
                if (string.IsNullOrEmpty(rawPattern)) return string.Empty;

                string formatted = Regex.Replace(rawPattern, @"\d{2}:\d{2}:\d{2}", "[TIME]");
                formatted = Regex.Replace(formatted, @"set:\s*\d+", "set: [VALUE]");
                return formatted;
            };

            olvScenarioLadder.Columns.AddRange(new ColumnHeader[] { colStep, colEQP, colLine, colServer, colPattern });

            olvScenarioLadder.Sorting = SortOrder.None;
            foreach (OLVColumn col in olvScenarioLadder.Columns)
            {
                col.Sortable = false;
            }

            olvScenarioLadder.RowHeight = 45;

            olvScenarioLadder.View = View.Details;
            olvScenarioLadder.FullRowSelect = true;
            olvScenarioLadder.GridLines = true;
            olvScenarioLadder.AllowDrop = true;
            olvScenarioLadder.ShowItemToolTips = false;

            olvScenarioLadder.MouseDown += (s, me) => _dragStartPoint = me.Location;
            olvScenarioLadder.MouseMove += olvScenarioLadder_MouseMove;

            olvScenarioLadder.MouseMove += OlvScenarioLadder_HoverCursor;
            olvScenarioLadder.MouseLeave += (s, e) => olvScenarioLadder.Cursor = Cursors.Default;

            rtbMaskedPreview.AllowDrop = true;
            rtbMaskedPreview.DragEnter += (s, e) =>
            {
                e.Effect = e.Data.GetDataPresent(typeof(ScenarioStepModel))
                    ? DragDropEffects.Copy
                    : DragDropEffects.None;
            };
            rtbMaskedPreview.DragDrop += (s, e) =>
            {
                var step = e.Data.GetData(typeof(ScenarioStepModel)) as ScenarioStepModel;
                if (step == null) return;
                LoadStepIntoBuilder(step);
            };

            olvScenarioLadder.DoubleClick += olvScenarioLadder_DoubleClick;

            InitializeScenarioLadderContextMenu();
        }

        private void LoadStepIntoBuilder(ScenarioStepModel step)
        {
            if (step == null) return;
            txtEventName.Text = step.EventName;
            _originalLogBackup = step.MaskingPattern ?? "";
            _selectedLadderStepForEdit = step;
            _selectedTemplateForEdit = null;
            RenderHighlightLog(rtbMaskedPreview, step.MaskingPattern ?? "");
            CaptureBuilderBaseline();
        }

        /// <summary>
        /// 마우스가 스텝 행 위에 있으면 SizeAll(이동 가능) 커서로 변경,
        /// 빈 영역이면 기본 화살표 커서로 되돌립니다.
        /// 드래그 자체와는 무관하게 순수 시각적 피드백만 담당합니다.
        /// </summary>
        private void OlvScenarioLadder_HoverCursor(object sender, MouseEventArgs e)
        {
            // 드래그 중(왼쪽 버튼 누른 채 이동)에는 olvScenarioLadder_MouseMove가 DoDragDrop을 처리하므로
            // 여기서는 호버 상태(버튼 안 누른 상태)일 때만 커서를 갱신
            if (e.Button != MouseButtons.None) return;

            var item = olvScenarioLadder.GetItemAt(e.X, e.Y);
            olvScenarioLadder.Cursor = item != null ? Cursors.SizeAll : Cursors.Default;
        }

        private void InitializeDropZone()
        {
            pnlDropZone.AllowDrop = true;
            pnlDropZone.DragEnter += PnlDropZone_DragEnter;
            pnlDropZone.DragDrop += PnlDropZone_DragDrop;

            lblRawLogDrag.AllowDrop = true;
            lblRawLogDrag.DragEnter += PnlDropZone_DragEnter;
            lblRawLogDrag.DragDrop += PnlDropZone_DragDrop;

            pnlDropZone.BringToFront();
            pnlDropZone.Dock = DockStyle.Fill;

            txtEventName.Font = new Font("Malgun Gothic", 11.0f, FontStyle.Regular);
        }

        #endregion

        #region [2. Raw Log Parsing & Handler]

        private void PnlDropZone_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
        }

        private void PnlDropZone_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            try
            {
                string filePath = files[0];

                string sourceFileName = System.IO.Path.GetFileName(filePath);
                string logType = "PREVIEW"; // 시나리오 편집기에서는 로그 타입 검증이 무의미하므로 더미값 주입

                _rawLogList = _logParser.ParseLogFile(filePath, logType, sourceFileName);
                _rawFindIndex = -1;

                pnlDropZone.Visible = false;
                olvScenarioRawLog.Visible = true;
                olvScenarioRawLog.SetObjects(_rawLogList);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"로그 파일 파싱 오류:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void olvRawLog_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (olvScenarioRawLog.SelectedObject == null) return;

            var selectedRow = olvScenarioRawLog.SelectedObject as RawLogModel;
            if (selectedRow == null || string.IsNullOrEmpty(selectedRow.LogMessage) || selectedRow.LogMessage == "*") return;

            _selectedTemplateForEdit = null;
            _selectedLadderStepForEdit = null; // [P5] 원시 로그 선택 전환 시 이전 사다리 수정 대상 해제
            txtEventName.Text = $"EVT_{selectedRow.LineNo}";

            // 💡 순정 원본 raw 데이터를 버퍼에 대피 및 바인딩
            _originalLogBackup = selectedRow.LogMessage;

            RenderHighlightLog(rtbMaskedPreview, selectedRow.LogMessage);
            CaptureBuilderBaseline();
            // 💡 컨텍스트메뉴는 생성자에서 1회 생성 완료 - 여기서 재생성 불필요
        }

        private void RenderHighlightLog(RichTextBox rtb, string originalLog)
        {
            int currentSelectionStart = rtb.SelectionStart;
            int currentSelectionLength = rtb.SelectionLength;

            rtb.Clear();
            rtb.BackColor = olvScenarioRawLog.BackColor;
            rtb.ForeColor = olvScenarioRawLog.ForeColor;
            rtb.Text = originalLog;

            // 💡 무분별한 오토 마스킹을 전면 폐기하고, 오직 사용자가 지정한 가변 기호('*') 구역만 무결하게 추적하여 노란색 블록으로 강조합니다.
            MatchCollection manualMatches = Regex.Matches(rtb.Text, @"\*+");
            foreach (Match match in manualMatches)
            {
                rtb.Select(match.Index, match.Length);
                rtb.SelectionBackColor = Color.Yellow;
                rtb.SelectionColor = Color.Black;
            }

            rtb.Select(currentSelectionStart, currentSelectionLength);
        }

        private void InitializeBuilderContextMenu()
        {
            var cms = new ContextMenuStrip();

            // 메뉴 1: 우클릭 마스킹 처리 인터락
            var menuMask = new ToolStripMenuItem("선택 영역 마스킹 (*)", null, (s, e) =>
            {
                if (string.IsNullOrEmpty(rtbMaskedPreview.SelectedText)) return;

                int selStart = rtbMaskedPreview.SelectionStart;
                int selLen = rtbMaskedPreview.SelectionLength;
                string currentText = rtbMaskedPreview.Text;

                string modifiedText = currentText.Remove(selStart, selLen).Insert(selStart, "*");
                RenderHighlightLog(rtbMaskedPreview, modifiedText);

                rtbMaskedPreview.Select(selStart + 1, 0);
            });

            // 메뉴 2: 완전 원본 데이터 복원 롤백 스위치
            var menuUndo = new ToolStripMenuItem("원본 로그로 되돌리기 (Undo)", null, (s, e) =>
            {
                if (string.IsNullOrEmpty(_originalLogBackup)) return;
                RenderHighlightLog(rtbMaskedPreview, _originalLogBackup);
            });

            cms.Opening += (s, e) =>
            {
                menuMask.Enabled = (rtbMaskedPreview.SelectionLength > 0);
                menuUndo.Enabled = !string.IsNullOrEmpty(_originalLogBackup);
            };

            cms.Items.Add(menuMask);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuUndo);

            rtbMaskedPreview.ContextMenuStrip = cms;
        }

        private void InitializeUnitRepositoryContextMenu()
        {
            var cms = new ContextMenuStrip();
            var menuDeleteCard = new ToolStripMenuItem("카드 삭제 (Delete Card)", null, (s, e) =>
            {
                var selected = olvUnitRepository.SelectedObject as UnitTemplateModel;
                if (selected == null) return;

                var confirm = MessageBox.Show(
                    $"'{selected.EventName}' 유닛 카드를 삭제하시겠습니까?\n(이미 시나리오 사다리에 추가된 스텝은 영향을 받지 않습니다.)",
                    "유닛 카드 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes) return;

                _unitTemplateList.Remove(selected);
                if (_selectedTemplateForEdit == selected)
                {
                    _selectedTemplateForEdit = null;
                    txtEventName.Text = string.Empty;
                    rtbMaskedPreview.Clear();
                    CaptureBuilderBaseline();
                }

                olvUnitRepository.SetObjects(_unitTemplateList);
                if (UnitTemplateRepository.SaveTemplates(_unitTemplateList, out string saveErr))
                {
                    ShowToast($"✓ 유닛 카드가 삭제되었습니다 ({selected.EventName})");
                }
                else
                {
                    MessageBox.Show($"유닛 카드 목록 파일 저장에 실패했습니다:\n{saveErr}", "유닛 카드 저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    ShowToast($"⚠ 카드 삭제 후 파일 저장 실패 ({selected.EventName})");
                }
            });

            cms.Opening += (s, e) =>
            {
                menuDeleteCard.Enabled = (olvUnitRepository.SelectedObject is UnitTemplateModel);
            };

            cms.Items.Add(menuDeleteCard);
            olvUnitRepository.ContextMenuStrip = cms;
        }

        #endregion

        #region [3. Register & Update Interlock Engine]

        private void btnRegister_Click(object sender, EventArgs e)
        {
            string eventName = txtEventName.Text.Trim().ToUpper();
            string patternText = rtbMaskedPreview.Text.Trim();

            if (string.IsNullOrEmpty(eventName) || string.IsNullOrEmpty(patternText))
            {
                MessageBox.Show("이벤트명과 마스킹 패턴이 입력되지 않았습니다.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_selectedLadderStepForEdit != null)
            {
                // 💡 [LV-5] 사다리 스텝을 드래그해 편집한 경우 해당 스텝을 직접 갱신
                _selectedLadderStepForEdit.EventName = eventName;
                _selectedLadderStepForEdit.MaskingPattern = patternText;
                _previewRegexCache.Clear();

                olvScenarioLadder.RefreshObject(_selectedLadderStepForEdit);
                RefreshStepTooltips();
                if (olvScenarioRawLog.Visible)
                    olvScenarioRawLog.BuildList(true);

                _selectedLadderStepForEdit = null;
                ShowToast($"✓ Step이 수정되었습니다 ({eventName})");
            }
            else if (_selectedTemplateForEdit != null)
            {
                if (_unitTemplateList.Exists(u => u != _selectedTemplateForEdit && u.EventName == eventName))
                {
                    MessageBox.Show("이미 존재하는 다른 유닛 명칭입니다.", "Duplicate Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _selectedTemplateForEdit.EventName = eventName;
                _selectedTemplateForEdit.MaskingPattern = patternText;

                olvUnitRepository.RefreshObject(_selectedTemplateForEdit);
                _selectedTemplateForEdit = null;
                if (!UnitTemplateRepository.SaveTemplates(_unitTemplateList, out string saveErr))
                {
                    MessageBox.Show($"유닛 카드 파일 저장에 실패했습니다:\n{saveErr}", "유닛 카드 저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            else
            {
                if (_unitTemplateList.Exists(u => u.EventName == eventName))
                {
                    MessageBox.Show("이미 등록된 유닛 명칭입니다. 다른 이름을 사용하십시오.", "Duplicate Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var newUnit = new UnitTemplateModel { EventName = eventName, MaskingPattern = patternText };
                _unitTemplateList.Add(newUnit);
                olvUnitRepository.SetObjects(_unitTemplateList);
                if (!UnitTemplateRepository.SaveTemplates(_unitTemplateList, out string saveErr))
                {
                    MessageBox.Show($"유닛 카드 파일 저장에 실패했습니다:\n{saveErr}", "유닛 카드 저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            txtEventName.Text = string.Empty;
            rtbMaskedPreview.Clear();
            CaptureBuilderBaseline();
        }

        #endregion

        #region [4. Sequence Builder & Editor Engine]

        private void olvUnitRepository_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (olvUnitRepository.SelectedObject == null) return;

            var selectedTemplate = olvUnitRepository.SelectedObject as UnitTemplateModel;
            if (selectedTemplate == null) return;

            _selectedTemplateForEdit = selectedTemplate;
            _selectedLadderStepForEdit = null; // [P5] 유닛 템플릿 선택 전환 시 이전 사다리 수정 대상 해제
            txtEventName.Text = selectedTemplate.EventName;
            RenderHighlightLog(rtbMaskedPreview, selectedTemplate.MaskingPattern);
            CaptureBuilderBaseline();
        }

        private void olvUnitRepository_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (olvUnitRepository.SelectedObject == null) return;

            var selectedTemplate = olvUnitRepository.SelectedObject as UnitTemplateModel;
            if (selectedTemplate == null) return;

            olvUnitRepository.DoDragDrop(selectedTemplate, DragDropEffects.Copy);
        }

        private void olvScenarioLadder_MouseMove(object sender, MouseEventArgs e)
        {
            // 💡 왼쪽 버튼 누른 채로 일정 거리 이상 움직이면 드래그 시작
            if (e.Button != MouseButtons.Left) return;
            if (Math.Abs(e.X - _dragStartPoint.X) < 4 && Math.Abs(e.Y - _dragStartPoint.Y) < 4) return;

            var item = olvScenarioLadder.GetItemAt(e.X, e.Y) as OLVListItem;
            if (item == null) item = olvScenarioLadder.SelectedItem as OLVListItem;

            var step = item?.RowObject as ScenarioStepModel;
            if (step == null) return;

            _draggingStep = step;
            // ScenarioStepModel 자체를 DataObject에 담아 DoDragDrop 실행
            olvScenarioLadder.DoDragDrop(step, DragDropEffects.Move);
            _draggingStep = null;
        }

        private void olvScenarioLadder_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(UnitTemplateModel)))
                e.Effect = DragDropEffects.Copy;        // 유닛 목록 → 스텝 추가
            else if (e.Data.GetDataPresent(typeof(ScenarioStepModel)))
                e.Effect = DragDropEffects.Move;        // 스텝 행 → 순서 변경
            else
                e.Effect = DragDropEffects.None;
        }

        /// <summary>
        /// 사다리 그리드 내부에서 드래그 앤 드롭을 통한 행 순서 변경 및 그룹 무결성을 검증합니다.
        /// </summary>
        private void olvScenarioLadder_DragDrop(object sender, DragEventArgs e)
        {
            // ── Case 1: 유닛 목록에서 드래그 → 스텝 추가 ──
            var droppedTemplate = e.Data.GetData(typeof(UnitTemplateModel)) as UnitTemplateModel;
            if (droppedTemplate != null)
            {
                Point clientPoint = olvScenarioLadder.PointToClient(new Point(e.X, e.Y));
                int flowLineLeftBoundary = olvScenarioLadder.Columns[0].Width + olvScenarioLadder.Columns[1].Width;
                string determinedDirection = (clientPoint.X < flowLineLeftBoundary) ? "TX" : "RX";

                var newStep = new ScenarioStepModel
                {
                    StepNo = _scenarioLadderList.Count + 1,
                    EventName = droppedTemplate.EventName,
                    MaskingPattern = droppedTemplate.MaskingPattern,
                    Direction = determinedDirection
                };

                _scenarioLadderList.Add(newStep);
                olvScenarioLadder.SetObjects(_scenarioLadderList);
                RefreshStepTooltips();
                return;
            }

            // ── Case 2: 스텝 행 드래그 → 순서 변경 ──
            var draggedStep = e.Data.GetData(typeof(ScenarioStepModel)) as ScenarioStepModel;
            if (draggedStep == null) return;

            // 💡 [최종 교정] 그룹 스텝 이동 원천 차단 인터락
            if (draggedStep.GroupId > 0)
            {
                // 못 움직인다고 경고만 주고 확인을 누르면 아무 일 없이 리턴합니다.
                MessageBox.Show($"[Step {draggedStep.StepNo}] 스텝은 그룹으로 묶여 있어 개별 이동할 수 없습니다.\n순서를 변경하려면 먼저 [그룹 해제]를 진행해 주세요.",
                    "이동 불가 안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Point dropPoint = olvScenarioLadder.PointToClient(new Point(e.X, e.Y));
            var targetItem = olvScenarioLadder.GetItemAt(dropPoint.X, dropPoint.Y) as OLVListItem;

            int fromIndex = _scenarioLadderList.IndexOf(draggedStep);
            int toIndex = targetItem != null ? _scenarioLadderList.IndexOf(targetItem.RowObject as ScenarioStepModel) : _scenarioLadderList.Count - 1;

            if (fromIndex < 0 || toIndex < 0 || fromIndex == toIndex) return;

            // 💡 [LV-5] 비그룹 스텝을 다른 그룹의 한가운데로 드롭해 그룹 연속성이 찢어지는 현상 차단
            if (ScenarioLadderOps.WouldSplitExistingGroup(_scenarioLadderList, fromIndex, toIndex))
            {
                MessageBox.Show("다른 그룹 내부로 스텝을 끼워 넣을 수 없습니다.\n그룹의 바깥쪽(앞 또는 뒤)으로 이동해 주세요.",
                    "이동 불가 안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _scenarioLadderList.RemoveAt(fromIndex);
            _scenarioLadderList.Insert(toIndex, draggedStep);

            ReIndexScenarioSteps();
            RefreshAndGroupVisual();
            RefreshStepTooltips();
        }

        private void olvScenarioLadder_DoubleClick(object sender, EventArgs e)
        {
            if (olvScenarioLadder.SelectedObject == null) return;

            var clickedStep = olvScenarioLadder.SelectedObject as ScenarioStepModel;
            if (clickedStep == null) return;

            clickedStep.Direction = (clickedStep.Direction == "TX") ? "RX" : "TX";
            olvScenarioLadder.RefreshObject(clickedStep);
        }

        /// <summary>
        /// 사다리 그리드의 다중 선택 기반 AND/OR 그룹화, 개별 타임아웃, 옵션 토글 및 관리 메뉴를 무결하게 통합 초기화합니다.
        /// </summary>
        private void InitializeScenarioLadderContextMenu()
        {
            var cms = new ContextMenuStrip();

            // 연속 선택 검증 헬퍼
            Func<List<ScenarioStepModel>> GetSelectedConsecutiveSteps = () =>
            {
                var selected = olvScenarioLadder.SelectedObjects.Cast<ScenarioStepModel>().OrderBy(s => s.StepNo).ToList();
                if (selected.Count < 2) return null;

                for (int i = 0; i < selected.Count - 1; i++)
                {
                    if (selected[i + 1].StepNo - selected[i].StepNo != 1) return null;
                }
                return selected;
            };

            // 0. [UX-8(b)] 스텝 수정 (Edit Step — 기존 드래그 편집 로직 재사용)
            var menuEditStep = new ToolStripMenuItem("스텝 수정 (Edit Step)", null, (s, e) =>
            {
                var selected = olvScenarioLadder.SelectedObject as ScenarioStepModel;
                if (selected == null) return;
                LoadStepIntoBuilder(selected);
            });

            // 1. AND 그룹 설정
            var menuGroupAnd = new ToolStripMenuItem("AND 그룹 설정", null, (s, e) =>
            {
                var steps = GetSelectedConsecutiveSteps();
                if (steps == null) return;

                // 💡 [중복 그룹 가드 인터락] 선택된 스텝 중 이미 GroupId가 0보다 큰(그룹화된) 스텝이 있는지 검사
                var alreadyGrouped = steps.Where(st => st.GroupId > 0).ToList();
                if (alreadyGrouped.Count > 0)
                {
                    // 3번 스텝처럼 중복된 첫 번째 스텝의 정보를 사용자에게 명확히 고지
                    var firstConflict = alreadyGrouped.First();
                    MessageBox.Show($"[Step {firstConflict.StepNo}] '{firstConflict.EventName}' 스텝은 이미 다른 그룹에 포함되어 있습니다.\n\n기존 그룹을 먼저 [그룹 해제]한 후 다시 시도해 주세요.",
                        "그룹 중복 설정 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // 💡 [P3] Optional 스텝은 그룹에 포함될 수 없음 (엔진 정책과 일관성 유지)
                var optionalConflict = steps.FirstOrDefault(st => st.IsOptional);
                if (optionalConflict != null)
                {
                    MessageBox.Show($"[Step {optionalConflict.StepNo}] '{optionalConflict.EventName}' 스텝은 Optional로 설정되어 있어 그룹으로 묶을 수 없습니다.\n먼저 Optional을 해제해 주세요.",
                        "그룹 설정 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int newGroupId = _scenarioLadderList.Select(st => st.GroupId).DefaultIfEmpty(0).Max() + 1;
                foreach (var step in steps) { step.GroupId = newGroupId; step.GroupType = "AND"; }

                olvScenarioLadder.RefreshObjects(steps);
                RefreshAndGroupVisual();
                RefreshStepTooltips();
            });

            // 2. OR 그룹 설정
            var menuGroupOr = new ToolStripMenuItem("OR 그룹 설정", null, (s, e) =>
            {
                var steps = GetSelectedConsecutiveSteps();
                if (steps == null) return;

                // 💡 [중복 그룹 가드 인터락] OR 그룹도 동일하게 방어막 주입
                var alreadyGrouped = steps.Where(st => st.GroupId > 0).ToList();
                if (alreadyGrouped.Count > 0)
                {
                    var firstConflict = alreadyGrouped.First();
                    MessageBox.Show($"[Step {firstConflict.StepNo}] '{firstConflict.EventName}' 스텝은 이미 다른 그룹에 포함되어 있습니다.\n\n기존 그룹을 먼저 [그룹 해제]한 후 다시 시도해 주세요.",
                        "그룹 중복 설정 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // 💡 [P3] Optional 스텝은 그룹에 포함될 수 없음
                var optionalConflict = steps.FirstOrDefault(st => st.IsOptional);
                if (optionalConflict != null)
                {
                    MessageBox.Show($"[Step {optionalConflict.StepNo}] '{optionalConflict.EventName}' 스텝은 Optional로 설정되어 있어 그룹으로 묶을 수 없습니다.\n먼저 Optional을 해제해 주세요.",
                        "그룹 설정 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int newGroupId = _scenarioLadderList.Select(st => st.GroupId).DefaultIfEmpty(0).Max() + 1;
                foreach (var step in steps) { step.GroupId = newGroupId; step.GroupType = "OR"; }

                olvScenarioLadder.RefreshObjects(steps);
                RefreshAndGroupVisual();
                RefreshStepTooltips();
            });

            // 3. 그룹 해제
            var menuUnGroup = new ToolStripMenuItem("그룹 해제", null, (s, e) =>
            {
                // 선택된 스텝들의 대상 그룹 ID를 모두 추출 (0은 제외)
                var selectedSteps = olvScenarioLadder.SelectedObjects.Cast<ScenarioStepModel>().ToList();
                var targetGroupIds = selectedSteps.Where(st => st.GroupId > 0).Select(st => st.GroupId).Distinct().ToList();

                if (targetGroupIds.Count == 0) return;

                // 💡 [연쇄 해제 인터락] 선택한 스텝뿐만 아니라, 전체 목록에서 동일한 GroupId를 가진 스텝을 전부 찾아 해제합니다.
                var stepsToUnGroup = new List<ScenarioStepModel>();
                foreach (var currentStep in _scenarioLadderList)
                {
                    if (targetGroupIds.Contains(currentStep.GroupId))
                    {
                        currentStep.GroupId = 0;
                        currentStep.GroupType = "AND"; // 기본값으로 초기화
                        stepsToUnGroup.Add(currentStep);
                    }
                }

                // 변경된 모든 객체를 화면에 한 번에 리프레시합니다.
                olvScenarioLadder.RefreshObjects(stepsToUnGroup);
                RefreshAndGroupVisual();
                RefreshStepTooltips();
            });

            // 4. 타임아웃 설정 (기존 복구)
            var menuTimeout = new ToolStripMenuItem("TimeOut Setting (Sec)", null, (s, e) =>
            {
                var selected = olvScenarioLadder.SelectedObject as ScenarioStepModel;
                if (selected == null) return;

                int index = _scenarioLadderList.IndexOf(selected);
                if (index == _scenarioLadderList.Count - 1)
                {
                    MessageBox.Show("The last step has no next step. Timeout cannot be set.", "TimeOut N/A", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (selected.IsOptional)
                {
                    MessageBox.Show("This step is set as Optional (may be skipped).\nTimeout cannot be applied to an optional step.", "TimeOut N/A", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string currentVal = selected.TimeoutSeconds > 0 ? selected.TimeoutSeconds.ToString() : "";
                string input = ShowInputDialog($"[Step {selected.StepNo}] {selected.EventName}\n\nEnter the allowed wait time (seconds) until the next step.\n(Enter 0 or leave blank to disable timeout)", "TimeOut Setting", currentVal);

                if (input == null) return;

                if (string.IsNullOrWhiteSpace(input) || input.Trim() == "0")
                    selected.TimeoutSeconds = 0;
                else if (double.TryParse(input.Trim(), out double seconds) && seconds > 0)
                    selected.TimeoutSeconds = seconds;
                else
                {
                    MessageBox.Show("Please enter a valid number.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                olvScenarioLadder.RefreshObject(selected);
                RefreshStepTooltips();
            });

            // 5. 옵션 설정 토글 (기존 복구)
            var menuOptional = new ToolStripMenuItem("Optional Step Toggle", null, (s, e) =>
            {
                var selected = olvScenarioLadder.SelectedObject as ScenarioStepModel;
                if (selected == null) return;

                int index = _scenarioLadderList.IndexOf(selected);
                if (index == 0)
                {
                    MessageBox.Show("The first step cannot be optional.\nIt is the cycle start point.", "Optional N/A", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (!selected.IsOptional && selected.GroupId > 0)
                {
                    MessageBox.Show($"[Step {selected.StepNo}] 스텝은 그룹({selected.GroupType} {selected.GroupId})에 포함되어 있어 Optional로 설정할 수 없습니다.\n먼저 [그룹 해제]를 진행해 주세요.",
                        "Optional N/A", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (!selected.IsOptional && selected.TimeoutSeconds > 0)
                {
                    MessageBox.Show($"This step has a timeout of {selected.TimeoutSeconds}s set.\nRemove the timeout before setting it as optional.", "Optional N/A", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                selected.IsOptional = !selected.IsOptional;
                olvScenarioLadder.RefreshObject(selected);
                RefreshStepTooltips();
            });

            // 6. Move Up
            var menuMoveUp = new ToolStripMenuItem("Move Up", null, (s, e) =>
            {
                var selected = olvScenarioLadder.SelectedObject as ScenarioStepModel;
                if (selected == null) return;
                if (selected.GroupId > 0)
                {
                    MessageBox.Show($"[Step {selected.StepNo}] 스텝은 그룹으로 묶여 있어 개별 이동할 수 없습니다.\n순서를 변경하려면 먼저 [그룹 해제]를 진행해 주세요.",
                        "이동 불가 안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                int index = _scenarioLadderList.IndexOf(selected);
                if (index <= 0) return;

                int targetIndex = ScenarioLadderOps.ComputeMoveUpTargetIndex(_scenarioLadderList, index);

                _scenarioLadderList.RemoveAt(index);
                _scenarioLadderList.Insert(targetIndex, selected);
                ReIndexScenarioSteps();
                RefreshAndGroupVisual();
                RefreshStepTooltips();
            });

            // 7. Move Down
            var menuMoveDown = new ToolStripMenuItem("Move Down", null, (s, e) =>
            {
                var selected = olvScenarioLadder.SelectedObject as ScenarioStepModel;
                if (selected == null) return;
                if (selected.GroupId > 0)
                {
                    MessageBox.Show($"[Step {selected.StepNo}] 스텝은 그룹으로 묶여 있어 개별 이동할 수 없습니다.\n순서를 변경하려면 먼저 [그룹 해제]를 진행해 주세요.",
                        "이동 불가 안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                int index = _scenarioLadderList.IndexOf(selected);
                if (index < 0 || index >= _scenarioLadderList.Count - 1) return;

                int targetIndex = ScenarioLadderOps.ComputeMoveDownTargetIndex(_scenarioLadderList, index);

                _scenarioLadderList.RemoveAt(index);
                _scenarioLadderList.Insert(targetIndex, selected);
                ReIndexScenarioSteps();
                RefreshAndGroupVisual();
                RefreshStepTooltips();
            });

            // 8. Delete Selected (다중 선택 삭제 지원 + 1개만 남은 고아 그룹 자동 해제)
            var menuDelete = new ToolStripMenuItem("Delete Selected", null, (s, e) =>
            {
                var toRemove = olvScenarioLadder.SelectedObjects.Cast<ScenarioStepModel>().ToList();
                if (toRemove.Count == 0) return;

                foreach (var item in toRemove)
                {
                    if (ReferenceEquals(_selectedLadderStepForEdit, item))
                        _selectedLadderStepForEdit = null;
                    _scenarioLadderList.Remove(item);
                }

                ScenarioLadderOps.CleanupOrphanGroups(_scenarioLadderList);
                _previewRegexCache.Clear();
                ReIndexScenarioSteps();
                RefreshAndGroupVisual();
                RefreshStepTooltips();
            });

            // 💡 개별/다중 선택 컨텍스트 유연 제어
            cms.Opening += (s, e) =>
            {
                int selectionCount = olvScenarioLadder.SelectedObjects.Count;
                bool hasSelection = (selectionCount > 0);
                bool isSingleSelection = (selectionCount == 1);
                bool isConsecutive = (GetSelectedConsecutiveSteps() != null);

                menuEditStep.Enabled = isSingleSelection;
                menuGroupAnd.Enabled = isConsecutive;
                menuGroupOr.Enabled = isConsecutive;
                menuUnGroup.Enabled = hasSelection;

                // 타임아웃과 옵션 토글은 1개의 행을 타겟팅할 때만 활성화
                menuTimeout.Enabled = isSingleSelection;
                menuOptional.Enabled = isSingleSelection;

                menuMoveUp.Enabled = isSingleSelection && _scenarioLadderList.IndexOf(olvScenarioLadder.SelectedObject as ScenarioStepModel) > 0;
                menuMoveDown.Enabled = isSingleSelection && _scenarioLadderList.IndexOf(olvScenarioLadder.SelectedObject as ScenarioStepModel) < _scenarioLadderList.Count - 1;
                menuDelete.Enabled = hasSelection;
            };

            // 메뉴판 조합 생성
            cms.Items.Add(menuEditStep);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuGroupAnd);
            cms.Items.Add(menuGroupOr);
            cms.Items.Add(menuUnGroup);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuTimeout);
            cms.Items.Add(menuOptional);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuMoveUp);
            cms.Items.Add(menuMoveDown);
            cms.Items.Add(menuDelete);

            olvScenarioLadder.ContextMenuStrip = cms;
        }

        // 💡 Timeout + Optional 설정을 통합해서 툴팁으로 표시
        private void RefreshStepTooltips()
        {
            olvScenarioLadder.ShowItemToolTips = true;
            olvScenarioLadder.CellToolTipGetter = (col, rowObj) =>
            {
                var step = rowObj as ScenarioStepModel;
                if (step == null) return null;

                var parts = new System.Collections.Generic.List<string>();

                if (step.TimeoutSeconds > 0)
                {
                    int idx = _scenarioLadderList.IndexOf(step);
                    if (idx >= 0 && idx < _scenarioLadderList.Count - 1)
                    {
                        var next = _scenarioLadderList[idx + 1];
                        parts.Add($"⏱ Timeout: {step.TimeoutSeconds}s  ({step.EventName} → {next.EventName})");
                    }
                }

                if (step.IsOptional)
                    parts.Add("〇 Optional: this step may be skipped");

                if (step.GroupId > 0)
                {
                    var groupMembers = _scenarioLadderList
                        .Where(s => s.GroupId == step.GroupId)
                        .Select(s => s.EventName);
                    string gtype = step.GroupType == "OR" ? "OR" : "AND";
                    string desc = step.GroupType == "OR" ? "any one" : "any order";
                    parts.Add($"⊕ {gtype} Group {step.GroupId}: [{string.Join(", ", groupMembers)}] — {desc}");
                }

                return parts.Count > 0 ? string.Join("\n", parts) : null;
            };
        }

        /// <summary>
        /// AND/OR 그룹 스텝의 배경색과 글자색을 그룹별로 구분하여 시각적으로 투명하게 표시합니다.
        /// </summary>
        private void RefreshAndGroupVisual()
        {
            // 그룹 ID별 파스텔톤 색상 팔레트 (다크 테마 대비 검은 글씨 레이어 바인딩용)
            var groupColors = new[]
            {
                System.Drawing.Color.FromArgb(220, 240, 255), // 연파랑
                System.Drawing.Color.FromArgb(220, 255, 220), // 연초록
                System.Drawing.Color.FromArgb(255, 240, 200), // 연노랑
                System.Drawing.Color.FromArgb(255, 220, 240), // 연핑크
                System.Drawing.Color.FromArgb(240, 220, 255), // 연보라
    };

                olvScenarioLadder.RowFormatter = row =>
            {
                var step = row.RowObject as ScenarioStepModel;

                // 그룹이 지정되지 않은 일반 행은 시스템 기본 테마 색상을 따릅니다.
                if (step == null || step.GroupId <= 0)
                {
                    row.BackColor = olvScenarioLadder.BackColor;
                    row.ForeColor = olvScenarioLadder.ForeColor;
                    return;
                }

                // 💡 [교정] 그룹 배경색이 밝으므로 글자색을 반드시 Black으로 강제 락인(Lock-in)합니다.
                int colorIdx = (step.GroupId - 1) % groupColors.Length;
                row.BackColor = groupColors[colorIdx];
                row.ForeColor = System.Drawing.Color.Black;
            };

            olvScenarioLadder.BuildList(true);
        }

        // 💡 간단한 텍스트 입력 다이얼로그 (별도 Form 없이 인라인 구현)
        private string ShowInputDialog(string message, string title, string defaultValue = "")
        {
            Form dlg = new Form
            {
                Width = 420,
                Height = 200,
                Text = title,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = this.BackColor,
                ForeColor = this.ForeColor,
            };

            var lbl = new Label
            {
                Text = message,
                Left = 12,
                Top = 10,
                Width = 380,
                Height = 100,
                AutoSize = false,
                BackColor = this.BackColor,
                ForeColor = this.ForeColor
            };
            var txt = new TextBox { Text = defaultValue, Left = 12, Top = 118, Width = 180 };
            var btnOk = new Button { Text = "OK", Left = 200, Top = 115, Width = 80, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Left = 290, Top = 115, Width = 80, DialogResult = DialogResult.Cancel };

            dlg.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnCancel });
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            return dlg.ShowDialog(this) == DialogResult.OK ? txt.Text : null;
        }

        // 💡 [사다리 단계 재인덱싱] 드롭, 이동, 삭제 등으로 인해 StepNo가 꼬일 수 있으므로 항상 최신화
        private void ReIndexScenarioSteps()
        {
            ScenarioLadderOps.ReIndexSteps(_scenarioLadderList);
            olvScenarioLadder.SetObjects(_scenarioLadderList);
        }

        #endregion

        #region [5. Scenario Command Engine]

        private string GetScenarioDirectoryPath()
        {
            string baseMetaPath = Util.CreateMetaFolderAndGetPath();
            string scenarioFolderPath = Path.Combine(baseMetaPath, "Scenarios");

            if (!Directory.Exists(scenarioFolderPath))
            {
                Directory.CreateDirectory(scenarioFolderPath);
            }
            return scenarioFolderPath;
        }

        private void btnNew_Click(object sender, EventArgs e)
        {
            if (HasUnsavedChanges())
            {
                var dialogResult = MessageBox.Show("저장되지 않은 변경사항이 모두 초기화됩니다. 계속하시겠습니까?", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dialogResult == DialogResult.No) return;
            }

            _scenarioLadderList.Clear();
            _previewRegexCache.Clear();
            _currentScenarioDirectory = null;
            _loadedFilePath = null;
            _loadedFileWriteTimeUtc = DateTime.MinValue;
            _selectedLadderStepForEdit = null;
            _selectedTemplateForEdit = null;
            olvScenarioLadder.SetObjects(_scenarioLadderList);
            txtScenarioName.Text = string.Empty;
            txtEventName.Text = string.Empty;
            rtbMaskedPreview.Clear();
            CaptureBuilderBaseline();
            MarkScenarioClean();
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            if (_scenarioLadderList.Count == 0)
            {
                MessageBox.Show("저장할 사다리 시퀀스 데이터가 비어 있습니다.", "Empty Save Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string scenarioName = txtScenarioName.Text.Trim();

            if (string.IsNullOrEmpty(scenarioName))
            {
                MessageBox.Show("시나리오 명칭을 반드시 먼저 입력해 주십시오.", "Required Scenario Name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtScenarioName.Focus();
                return;
            }

            // 💡 [LV7] 파일명 금지 문자 및 경로 이탈(../, \, /) 차단
            if (!ScenarioLadderOps.IsValidScenarioName(scenarioName))
            {
                MessageBox.Show("시나리오 명칭에 파일명으로 사용할 수 없는 문자(\\ / : * ? \" < > | ..)가 포함되어 있습니다.",
                    "Invalid Scenario Name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtScenarioName.Focus();
                return;
            }

            // 저장 전 구조 검증 경고 (저장을 막지 않되 오류/경고 항목을 사전 안내)
            var validationIssues = ScenarioLadderOps.ValidateSteps(_scenarioLadderList);
            if (validationIssues.Count > 0)
            {
                var proceed = MessageBox.Show(
                    $"시나리오 구조 검증에서 {validationIssues.Count}건의 항목이 발견되었습니다.\n\n{FormatValidationIssues(validationIssues)}\n\n그래도 저장하시겠습니까?",
                    "시나리오 구조 검증 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (proceed != DialogResult.Yes) return;
            }

            try
            {
                // 💡 [LV-4] 하위 폴더에서 불러온 시나리오는 원본 폴더에 그대로 저장
                string scenariosRoot = GetScenarioDirectoryPath();
                string targetDir = ScenarioLadderOps.ResolveSaveDirectory(_currentScenarioDirectory, scenariosRoot);
                string targetFilePath = Path.Combine(targetDir, $"{scenarioName}.json");

                bool isSameLoadedFile = !string.IsNullOrEmpty(_loadedFilePath) &&
                    string.Equals(Path.GetFullPath(targetFilePath), Path.GetFullPath(_loadedFilePath), StringComparison.OrdinalIgnoreCase);
                bool isLoadedInsideScenarios = ScenarioLadderOps.IsInsideScenariosDirectory(_loadedFilePath, scenariosRoot);
                bool deleteOldFileAfterSave = false;
                string oldFilePathToDelete = null;

                if (isSameLoadedFile)
                {
                    // [G2] 편집 중인 파일이 외부/검증기에서 삭제된 경우 조용히 재생성하지 않고 확인
                    if (!File.Exists(targetFilePath))
                    {
                        var recreateConfirm = MessageBox.Show(
                            $"'{scenarioName}.json' 파일이 열린 이후 외부(또는 검증기)에서 삭제되었습니다.\n현재 편집 내용으로 파일을 다시 생성하시겠습니까?",
                            "삭제된 파일 재생성 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                        if (recreateConfirm != DialogResult.Yes) return;
                    }
                    // 본인 파일을 그대로 저장할 때는 덮어쓰기 팝업을 생략하되, 외부 수정 충돌은 감지
                    else if (_loadedFileWriteTimeUtc != DateTime.MinValue)
                    {
                        DateTime diskWriteUtc = File.GetLastWriteTimeUtc(targetFilePath);
                        if (Math.Abs((diskWriteUtc - _loadedFileWriteTimeUtc).TotalSeconds) > 2.0)
                        {
                            var conflictConfirm = MessageBox.Show(
                                $"'{scenarioName}.json' 파일이 열린 이후 외부(또는 다른 창)에서 수정되었습니다.\n현재 편집 내용으로 덮어쓰시겠습니까?",
                                "외부 수정 충돌 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                            if (conflictConfirm != DialogResult.Yes) return;
                        }
                    }
                }
                else if (!string.IsNullOrEmpty(_loadedFilePath) && isLoadedInsideScenarios && File.Exists(_loadedFilePath))
                {
                    // [G1] 이름 변경(기존 삭제)은 Scenarios 폴더 내부 파일로 한정 — 외부 폴더 원본은 절대 삭제하지 않음
                    if (File.Exists(targetFilePath))
                    {
                        var overwriteConfirm = MessageBox.Show(
                            $"'{scenarioName}.json' 파일이 이미 존재합니다.\n덮어쓰시겠습니까?",
                            "덮어쓰기 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                        if (overwriteConfirm != DialogResult.Yes) return;
                    }

                    var renameChoice = MessageBox.Show(
                        $"시나리오 이름이 '{Path.GetFileName(_loadedFilePath)}' → '{scenarioName}.json'(으)로 변경되었습니다.\n\n[예(Y)] 이름 변경 (기존 파일 삭제)\n[아니오(N)] 다른 이름으로 복제 저장 (기존 파일 유지)\n[취소] 저장 취소",
                        "이름 변경 / 복제 저장", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (renameChoice == DialogResult.Cancel) return;
                    if (renameChoice == DialogResult.Yes)
                    {
                        deleteOldFileAfterSave = true;
                        oldFilePathToDelete = _loadedFilePath;
                    }
                }
                else if (File.Exists(targetFilePath))
                {
                    var confirmResult = MessageBox.Show(
                        $"'{scenarioName}.json' 파일이 이미 존재합니다.\n덮어쓰시겠습니까?",
                        "덮어쓰기 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

                    if (confirmResult != DialogResult.Yes) return;
                }

                ScenarioRepository.SaveSteps(targetFilePath, _scenarioLadderList);

                bool oldFileDeleteFailed = false;
                string oldFileDeleteError = null;
                if (deleteOldFileAfterSave && !string.IsNullOrEmpty(oldFilePathToDelete) && File.Exists(oldFilePathToDelete))
                {
                    try { File.Delete(oldFilePathToDelete); }
                    catch (Exception delEx)
                    {
                        oldFileDeleteFailed = true;
                        oldFileDeleteError = delEx.Message;
                        System.Diagnostics.Debug.WriteLine($"기존 시나리오 파일 삭제 실패: {delEx.Message}");
                    }
                }

                _loadedFilePath = targetFilePath;
                _loadedFileWriteTimeUtc = File.GetLastWriteTimeUtc(targetFilePath);
                _currentScenarioDirectory = ScenarioLadderOps.IsInsideScenariosDirectory(targetFilePath, scenariosRoot)
                    ? Path.GetDirectoryName(targetFilePath)
                    : null;
                MarkScenarioClean();

                if (oldFileDeleteFailed)
                {
                    MessageBox.Show(
                        $"새 시나리오 '{scenarioName}.json'은(는) 저장되었으나 기존 파일 삭제에 실패했습니다.\n기존 파일: {Path.GetFileName(oldFilePathToDelete)}\n사유: {oldFileDeleteError}",
                        "기존 파일 삭제 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    ShowToast($"⚠ 저장 완료 (기존 파일 삭제 실패)");
                }
                else
                {
                    ShowToast(deleteOldFileAfterSave
                        ? $"✓ 이름이 변경되어 저장되었습니다  ({scenarioName}.json)"
                        : $"✓ 저장되었습니다  ({scenarioName}.json)");
                }

                // 💡 [실시간 크로스 폼 인터락] 저장이 완료되었음을 글로벌 브로커를 통해 검증기 창에 즉각 통지
                Core.ScenarioEventBroker.PublishScenarioSaved();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"시나리오 다이렉트 파일 출력 결함 발생:\n{ex.Message}", "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnLoad_Click(object sender, EventArgs e)
        {
            // 💡 1. [기존 안전 인터락 보존] 미저장 변경사항 가드 (스냅샷 + 빌더 초안 통합)
            if (HasUnsavedChanges())
            {
                var dialogResult = MessageBox.Show("저장되지 않은 변경사항이 있습니다.\n불러오기를 진행하면 현재 작업 내용이 덮어써집니다. 계속하시겠습니까?", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dialogResult == DialogResult.No) return;
            }

            string targetDir = ScenarioLadderOps.ResolveSaveDirectory(_currentScenarioDirectory, GetScenarioDirectoryPath());

            using (var openFileDialog = new OpenFileDialog())
            {
                openFileDialog.InitialDirectory = targetDir;
                openFileDialog.Filter = "Scenario Files (*.json)|*.json";
                openFileDialog.Title = "Load Scenario Steps from Scenarios Repository";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    // 💡 2. 추출한 독립 로드 메서드로 파일 경로만 패스
                    LoadScenarioFile(openFileDialog.FileName);
                }
            }
        }

        /// <summary>
        /// 💡 [추출된 독립 로드 마스터 엔진]
        /// 주입된 파일 경로를 기반으로 JSON 시나리오 자산을 파싱하여 사다리 그리드 및 UI에 매핑합니다.
        /// 일반 버튼 로드와 검증기(Validator) 우클릭 자동 소환 양쪽에서 이 메서드를 공유합니다.
        /// </summary>
        public void LoadScenarioFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;

            try
            {
                var loadedSteps = ScenarioRepository.LoadSteps(filePath);

                if (loadedSteps != null)
                {
                    _scenarioLadderList = loadedSteps;
                    // [P4] _meta/Scenarios 하위 폴더에서 연 경우에만 원본 경로를 유지하고, 외부 파일은 기본 Scenarios 폴더에 저장
                    _currentScenarioDirectory = ScenarioLadderOps.IsInsideScenariosDirectory(filePath, GetScenarioDirectoryPath())
                        ? Path.GetDirectoryName(filePath)
                        : null;
                    _loadedFilePath = filePath;
                    _loadedFileWriteTimeUtc = File.GetLastWriteTimeUtc(filePath);
                    _selectedLadderStepForEdit = null;
                    _selectedTemplateForEdit = null;
                    _previewRegexCache.Clear();

                    // 💡 [교정] 화면에 뿌리기 전에 꼬여있거나 0으로 채워진 StepNo를 1, 2, 3... 순서대로 강제 재배정합니다.
                    ReIndexScenarioSteps();

                    olvScenarioLadder.BuildList(true);
                    txtScenarioName.Text = Path.GetFileNameWithoutExtension(filePath);
                    txtEventName.Text = string.Empty;
                    rtbMaskedPreview.Clear();
                    CaptureBuilderBaseline();
                    RefreshStepTooltips();
                    RefreshAndGroupVisual();
                    MarkScenarioClean();

                    // 로드 시 외부/수동 편집 JSON 구조 검증 (로드를 막지 않고 경고만 요약 안내)
                    var issues = ScenarioLadderOps.ValidateSteps(_scenarioLadderList);
                    if (issues.Count > 0)
                    {
                        MessageBox.Show(
                            $"불러온 시나리오에서 {issues.Count}건의 구조 검증 항목이 감지되었습니다.\n(파일은 정상 로드되었으며 편집기에서 바로 수정할 수 있습니다.)\n\n{FormatValidationIssues(issues)}",
                            "시나리오 구조 검증 안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"시나리오 파일 로드 파싱 결함:\n{ex.Message}", "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        #endregion

        private void LogScenarioForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            // [UX-8(d)] 미저장 변경사항이 있으면 닫기 전 사용자 확인 (No 선택 시 취소, 리소스 정리 전 가드)
            if (e.CloseReason == CloseReason.UserClosing && HasUnsavedChanges())
            {
                var confirm = MessageBox.Show(
                    "저장되지 않은 변경사항이 있습니다.\n저장하지 않고 닫으시겠습니까?",
                    "미저장 변경사항 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }

            try
            {
                _sideAnimator?.Dispose();
                _toast.Dispose();

                if (olvScenarioLadder != null && !olvScenarioLadder.IsDisposed)
                {
                    olvScenarioLadder.ContextMenuStrip = null;
                    LogValidatorOlvGuard.AttachSafeToolTipFont(olvScenarioLadder);
                }
                LogValidatorOlvGuard.AttachSafeToolTipFont(olvScenarioRawLog);
                LogValidatorOlvGuard.AttachSafeToolTipFont(olvUnitRepository);
            }
            catch (Exception)
            {
                // 메인 스레드 종료 루프에 간섭을 주지 않기 위해 예외 흡수 가드
            }
        }

        // 💡 [신규 UX 고도화] 유닛 저장소 더블클릭 시 사다리 최하단 즉시 인입 인터락 (기본값: EQP)
        private void olvUnitRepository_DoubleClick(object sender, EventArgs e)
        {
            if (olvUnitRepository.SelectedObject == null) return;

            var clickedTemplate = olvUnitRepository.SelectedObject as UnitTemplateModel;
            if (clickedTemplate == null) return;

            // 더블클릭 인입은 마우스 좌표가 없으므로 공정 표준 선행 신호인 "TX (EQP)"를 기본 방향으로 확정합니다.
            var newStep = new ScenarioStepModel
            {
                StepNo = _scenarioLadderList.Count + 1,
                EventName = clickedTemplate.EventName,
                MaskingPattern = clickedTemplate.MaskingPattern,
                Direction = "TX"
            };

            _scenarioLadderList.Add(newStep);
            olvScenarioLadder.SetObjects(_scenarioLadderList);

            RefreshStepTooltips(); // 💡 컨텍스트메뉴 재생성 불필요, 툴팁만 갱신
        }

        private void rtbMaskedPreview_TextChanged(object sender, EventArgs e)
        {
            // [LV-12] RenderHighlightLog가 테마 색상을 관리하므로 여기서 Black 강제 덮어쓰기 제거
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void ShowToast(string message, int durationMs = 3000)
        {
            _toast.Show(this, message, durationMs);
        }

        private void InitializeSideToggle()
        {
            _sideAnimator = new SidePanelAnimator(this, splitContainer2.Panel2, pnlControlButtons, SIDE_PANEL_WIDTH, startExpanded: true);
        }
    }
}