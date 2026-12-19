using BrightIdeasSoftware;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;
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
        private readonly MaterialSkinManager _skinManager = MaterialSkinManager.Instance;
        private readonly LogParser _logParser = new LogParser(); // 💡 ScenarioForm 드롭존에서 직접 사용

        private List<RawLogModel> _rawLogList = new List<RawLogModel>();
        private List<UnitTemplateModel> _unitTemplateList = new List<UnitTemplateModel>();
        private List<ScenarioStepModel> _scenarioLadderList = new List<ScenarioStepModel>();

        // 💡 스텝 행 드래그 순서 변경용 추적 필드
        private ScenarioStepModel _draggingStep = null;
        private Point _dragStartPoint;

        // 💡 우측 컨트롤 패널 슬라이드 토글용 필드
        private Button _btnSideToggle;
        private bool _sidePanelVisible = false;
        private bool _isSideAnimating = false; // 💡 Enabled 대신 사용하는 애니메이션 중복 클릭 방지 플래그
        private const int SIDE_PANEL_WIDTH = 200; // pnlControlButtons 너비와 동일

        private UnitTemplateModel _selectedTemplateForEdit = null;

        private string _originalLogBackup = string.Empty; // [수동 마스킹 보존 락] 원본 로그 백업용
        private ScenarioStepModel _selectedLadderStepForEdit;
        private string _currentScenarioDirectory; // [LV-4] 하위 폴더 시나리오 편집 시 원본 저장 경로 유지

        // 💡 [성능 최적화] 마스킹 패턴을 정규식으로 변환할 때마다 새로 생성하지 않고 캐싱하여 재사용
        private Dictionary<string, Regex> _previewRegexCache = new Dictionary<string, Regex>();

        public LogScenarioForm()
        {
            InitializeComponent();
            _skinManager.AddFormToManage(this);

            InitializeRawLogGridView();
            InitializeUnitRepositoryGridView();
            InitializeScenarioLadderGridView();
            InitializeDropZone();
            InitializeBuilderContextMenu(); // 💡 생성자에서 1회만 생성 (선택 시마다 재생성하던 버그 수정)
            InitializeSideToggle();         // 💡 우측 컨트롤 패널 슬라이드 토글
            ApplyPhase3UiPolish();          // 💡 [LV-12 / LV-13] 리사이즈 Anchor, 재드롭, BMP 버튼 텍스트 적용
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
        }

        // 💡 [신규 UX 고도화 인터락] 검증기에서 우클릭 소환 시 파일 경로를 직접 물고 열리는 생성자
        public LogScenarioForm(string autoLoadFilePath) : this()
        {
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

                // 이름과 패턴을 패널에 로드
                txtEventName.Text = step.EventName;
                _originalLogBackup = step.MaskingPattern ?? "";
                _selectedLadderStepForEdit = step;
                _selectedTemplateForEdit = null;
                RenderHighlightLog(rtbMaskedPreview, step.MaskingPattern ?? "");
            };

            olvScenarioLadder.DoubleClick += olvScenarioLadder_DoubleClick;

            InitializeScenarioLadderContextMenu();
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
            }

            txtEventName.Text = string.Empty;
            rtbMaskedPreview.Clear();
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
        }

        private void olvUnitRepository_MouseDown(object sender, MouseEventArgs e)
        {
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
            if (WouldSplitExistingGroup(fromIndex, toIndex))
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

                // 바로 위 스텝이 그룹이면 그룹 전체를 건너뛰어 그룹 연속성 보존
                int targetIndex = index - 1;
                int neighborGroupId = _scenarioLadderList[targetIndex].GroupId;
                if (neighborGroupId > 0)
                {
                    while (targetIndex > 0 && _scenarioLadderList[targetIndex - 1].GroupId == neighborGroupId)
                        targetIndex--;
                }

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

                // 바로 아래 스텝이 그룹이면 그룹 전체를 건너뛰어 그룹 연속성 보존
                int targetIndex = index + 1;
                int neighborGroupId = _scenarioLadderList[targetIndex].GroupId;
                if (neighborGroupId > 0)
                {
                    while (targetIndex < _scenarioLadderList.Count - 1 && _scenarioLadderList[targetIndex + 1].GroupId == neighborGroupId)
                        targetIndex++;
                }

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

                CleanupOrphanGroups();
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

        // 💡 [LV-5] 드래그 이동이 기존 그룹의 연속성을 깨뜨리는지 사전 검사
        private bool WouldSplitExistingGroup(int fromIndex, int toIndex)
        {
            var simulated = new List<ScenarioStepModel>(_scenarioLadderList);
            var moving = simulated[fromIndex];
            simulated.RemoveAt(fromIndex);
            simulated.Insert(toIndex, moving);

            var seenFinishedGroups = new HashSet<int>();
            int prevGroupId = 0;
            foreach (var st in simulated)
            {
                if (st.GroupId > 0)
                {
                    if (st.GroupId != prevGroupId && seenFinishedGroups.Contains(st.GroupId))
                        return true;
                }
                if (prevGroupId > 0 && st.GroupId != prevGroupId)
                    seenFinishedGroups.Add(prevGroupId);
                prevGroupId = st.GroupId;
            }
            return false;
        }

        // 💡 [LV-5] 스텝 삭제 후 멤버가 1개만 남은 고아 그룹 자동 해제
        private void CleanupOrphanGroups()
        {
            var groupCounts = _scenarioLadderList
                .Where(st => st.GroupId > 0)
                .GroupBy(st => st.GroupId)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var st in _scenarioLadderList)
            {
                if (st.GroupId > 0 && groupCounts.TryGetValue(st.GroupId, out int cnt) && cnt < 2)
                {
                    st.GroupId = 0;
                    st.GroupType = ValidatorConstants.GROUP_AND;
                }
            }
        }

        // 💡 [사다리 단계 재인덱싱] 드롭, 이동, 삭제 등으로 인해 StepNo가 꼬일 수 있으므로 항상 최신화
        private void ReIndexScenarioSteps()
        {
            for (int i = 0; i < _scenarioLadderList.Count; i++)
            {
                _scenarioLadderList[i].StepNo = i + 1;
            }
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
            if (_scenarioLadderList.Count > 0)
            {
                var dialogResult = MessageBox.Show("작성 중인 시나리오 사다리가 완전히 초기화됩니다. 계속하시겠습니까?", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dialogResult == DialogResult.No) return;
            }

            _scenarioLadderList.Clear();
            _previewRegexCache.Clear();
            _currentScenarioDirectory = null;
            _selectedLadderStepForEdit = null;
            olvScenarioLadder.SetObjects(_scenarioLadderList);
            txtScenarioName.Text = string.Empty;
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
            if (scenarioName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                scenarioName.Contains("..") || scenarioName.Contains("/") || scenarioName.Contains("\\"))
            {
                MessageBox.Show("시나리오 명칭에 파일명으로 사용할 수 없는 문자(\\ / : * ? \" < > | ..)가 포함되어 있습니다.",
                    "Invalid Scenario Name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtScenarioName.Focus();
                return;
            }

            try
            {
                // 💡 [LV-4] 하위 폴더에서 불러온 시나리오는 원본 폴더에 그대로 저장
                string targetDir = (!string.IsNullOrEmpty(_currentScenarioDirectory) && Directory.Exists(_currentScenarioDirectory))
                    ? _currentScenarioDirectory
                    : GetScenarioDirectoryPath();
                string targetFilePath = Path.Combine(targetDir, $"{scenarioName}.json");

                // 💡 동일한 이름의 파일이 이미 있으면 덮어쓰기 확인
                // 기존엔 확인 없이 바로 저장되어 실수로 덮어쓸 위험이 있었음
                if (File.Exists(targetFilePath))
                {
                    var confirmResult = MessageBox.Show(
                        $"'{scenarioName}.json' 파일이 이미 존재합니다.\n덮어쓰시겠습니까?",
                        "덮어쓰기 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                    if (confirmResult != DialogResult.Yes) return;
                }

                // 💡 DefaultIgnoreCondition: TimeoutSeconds=0, IsOptional=false처럼
                // 기본값인 필드는 JSON에서 생략 → 기존 시나리오 파일과 포맷 혼재 방지
                var jsonOptions = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
                };
                string jsonString = JsonSerializer.Serialize(_scenarioLadderList, jsonOptions);
                File.WriteAllText(targetFilePath, jsonString);

                ShowToast($"✓ 저장되었습니다  ({scenarioName}.json)");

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
            // 💡 1. [기존 안전 인터락 보존] 데이터 덮어쓰기 사전 가드
            if (_scenarioLadderList.Count > 0)
            {
                var dialogResult = MessageBox.Show("불러오기를 진행하면 현재 사다리가 덮어써집니다. 진행하시겠습니까?", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dialogResult == DialogResult.No) return;
            }

            string targetDir = GetScenarioDirectoryPath();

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
                string jsonString = File.ReadAllText(filePath);

                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var loadedSteps = JsonSerializer.Deserialize<List<ScenarioStepModel>>(jsonString, options);

                if (loadedSteps != null)
                {
                    // [Q4] 구버전/수동 편집 JSON의 Optional 그룹 자동 정규화
                    foreach (var st in loadedSteps)
                    {
                        if (st.GroupId > 0 && st.IsOptional)
                            st.IsOptional = false;
                    }

                    _scenarioLadderList = loadedSteps;
                    // [P4] _meta/Scenarios 하위 폴더에서 연 경우에만 원본 경로를 유지하고, 외부 파일은 기본 Scenarios 폴더에 저장
                    string loadedDir = Path.GetDirectoryName(filePath);
                    string scenariosRoot = Path.GetFullPath(GetScenarioDirectoryPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string fullLoadedDir = string.IsNullOrEmpty(loadedDir) ? string.Empty : Path.GetFullPath(loadedDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    bool isInsideScenarios = fullLoadedDir.Equals(scenariosRoot, StringComparison.OrdinalIgnoreCase) ||
                                             fullLoadedDir.StartsWith(scenariosRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                    _currentScenarioDirectory = isInsideScenarios ? loadedDir : null;
                    _selectedLadderStepForEdit = null;
                    _previewRegexCache.Clear();

                    // 💡 [교정] 화면에 뿌리기 전에 꼬여있거나 0으로 채워진 StepNo를 1, 2, 3... 순서대로 강제 재배정합니다.
                    ReIndexScenarioSteps();

                    olvScenarioLadder.BuildList(true);
                    txtScenarioName.Text = Path.GetFileNameWithoutExtension(filePath);
                    RefreshStepTooltips();
                    RefreshAndGroupVisual();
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
            try
            {
                // [LV-6] MaterialSkinManager 방어적 해제
                _skinManager?.RemoveFormToManage(this);

                // [LV-7] 토스트 및 슬라이드 애니메이션 타이머 일괄 정리
                _sideAnimTimer?.Stop();
                _sideAnimTimer?.Dispose();
                _sideAnimTimer = null;

                _toastWaitTimer?.Stop();
                _toastWaitTimer?.Dispose();
                _toastWaitTimer = null;

                _toastFadeTimer?.Stop();
                _toastFadeTimer?.Dispose();
                _toastFadeTimer = null;

                _toastForm?.Dispose();
                _toastForm = null;

                if (olvScenarioLadder != null)
                    olvScenarioLadder.ContextMenuStrip = null;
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

        // ─────────────────────────────────────────────
        // 💡 토스트 알림: MessageBox 대신 가볍게 나타났다 사라지는 알림
        // 저장처럼 반복적으로 발생하는 가벼운 완료 알림에 사용
        // 폼 중앙(MessageBox가 떴던 자리)에서 위로 슬라이드업 → 대기 → 아래로 슬라이드다운
        // ─────────────────────────────────────────────
        private Form _toastForm;
        private System.Windows.Forms.Timer _toastFadeTimer;
        private System.Windows.Forms.Timer _toastWaitTimer;
        private System.Windows.Forms.Timer _sideAnimTimer;

        /// <summary>
        /// 페이드인 → 대기 → 페이드아웃 방식의 토스트 알림.
        /// 별도의 투명 폼(TopMost, 테두리 없음)을 LogScenarioForm 위에 겹쳐서 표시하고,
        /// Opacity 속성으로 부드럽게 나타나고 사라지게 합니다.
        /// (일반 Panel/Label은 Opacity를 지원하지 않아 Form으로 구현)
        /// </summary>
        private void ShowToast(string message, int durationMs = 3000)
        {
            // 💡 이전 토스트가 떠 있으면 정리 후 새로 생성 (중복 방지)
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
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular), // 💡 다른 컨트롤과 동일한 폰트로 통일
                ForeColor = Color.White,
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
            };

            _toastForm = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = true,
                BackColor = Color.FromArgb(45, 45, 48),
                Opacity = 0, // 💡 페이드인 시작값: 완전 투명
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(18, 10, 18, 10),
            };
            _toastForm.Controls.Add(lbl);

            // 💡 메인 폼(this) 중앙 하단 쪽에 위치 - 화면 좌표 기준으로 계산
            _toastForm.Load += (s, e) =>
            {
                int x = this.Left + (this.Width - _toastForm.Width) / 2;
                int y = this.Top + this.Height - _toastForm.Height - 80;
                _toastForm.Location = new Point(x, y);
            };

            _toastForm.Show(this);

            // 💡 페이드인 (Opacity 0 → 1)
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

                    // 💡 페이드아웃 (Opacity 1 → 0) 후 폼 제거
                    FadeToast(targetOpacity: 0.0, onComplete: () =>
                    {
                        _toastForm?.Dispose();
                        _toastForm = null;
                    });
                };
                _toastWaitTimer.Start();
            });
        }

        /// <summary>
        /// 토스트 폼의 Opacity를 현재값에서 targetOpacity까지 부드럽게 변화시킵니다.
        /// </summary>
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

        // ─────────────────────────────────────────────
        // 💡 우측 컨트롤 패널 슬라이드 토글
        // txtScenarioName, lblCurrentScenario 포함된 pnlControlButtons를 슬라이드로 열고 닫음
        // ─────────────────────────────────────────────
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

            // splitContainer2.Panel2 (olvScenarioLadder + pnlControlButtons가 있는 패널)에 추가
            splitContainer2.Panel2.Controls.Add(_btnSideToggle);
            _btnSideToggle.BringToFront();

            // [LV-12] 초기 상태: 핵심 저장/불러오기 패널 기본 펼침 (발견성 개선)
            _btnSideToggle.Text = "〉";
            pnlControlButtons.Visible = true;
            pnlControlButtons.Width = SIDE_PANEL_WIDTH;
            _sidePanelVisible = true;
        }

        private void ToggleSidePanel()
        {
            // 💡 Enabled=false 대신 플래그로 중복 클릭 방지 (회색 변색 방지)
            if (_isSideAnimating) return;
            _isSideAnimating = true;

            _sidePanelVisible = !_sidePanelVisible;
            _btnSideToggle.Text = _sidePanelVisible ? "〉" : "〈";

            if (_sidePanelVisible)
            {
                pnlControlButtons.Width = 0;
                pnlControlButtons.Visible = true;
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
                if (this.IsDisposed || pnlControlButtons.IsDisposed)
                {
                    _sideAnimTimer?.Stop();
                    _sideAnimTimer?.Dispose();
                    _sideAnimTimer = null;
                    _isSideAnimating = false;
                    return;
                }

                if (opening)
                {
                    int next = pnlControlButtons.Width + STEP;
                    if (next >= SIDE_PANEL_WIDTH)
                    {
                        pnlControlButtons.Width = SIDE_PANEL_WIDTH;
                        _sideAnimTimer.Stop();
                        _sideAnimTimer.Dispose();
                        _sideAnimTimer = null;
                        _isSideAnimating = false;
                    }
                    else
                    {
                        pnlControlButtons.Width = next;
                    }
                }
                else
                {
                    int next = pnlControlButtons.Width - STEP;
                    if (next <= 0)
                    {
                        pnlControlButtons.Width = 0;
                        pnlControlButtons.Visible = false;
                        _sideAnimTimer.Stop();
                        _sideAnimTimer.Dispose();
                        _sideAnimTimer = null;
                        _isSideAnimating = false;
                    }
                    else
                    {
                        pnlControlButtons.Width = next;
                    }
                }
            };
            _sideAnimTimer.Start();
        }
    }
}