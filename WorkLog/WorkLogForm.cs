using BrightIdeasSoftware;
using MaterialSkin;
using MaterialSkin.Controls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public partial class WorkLogForm : MaterialForm
    {
        private readonly WorkLogRepository _repo = new WorkLogRepository();
        private readonly WorkLogService _service = new WorkLogService();
        private readonly WorkLogUndoManager _undoManager = new WorkLogUndoManager();
        private readonly Dictionary<TextBox, ImeCompositionWatcher> _imeWatchers = new Dictionary<TextBox, ImeCompositionWatcher>();
        private readonly MaterialSkinManager _materialSkinManager;

        private List<WorkLogEntry> _items = new List<WorkLogEntry>();
        private WorkLogData _data;

        private WorkLogEntry _selectedEntry = null;
        private int _currentImageIndex = -1;
        private Image _currentViewerImage = null;

        private string _currentSearchQuery = string.Empty;
        private string _quickFilter = "ALL"; // ALL, ING, OPEN, TODAY, HIGH
        private bool _isBinding = false;
        private bool _isApplyingUndoRedo = false;
        private bool _isDirty = false;
        private TextEditAction _pendingEditAction = TextEditAction.Auto;

        private Timer _searchDebounceTimer;
        private Timer _saveDebounceTimer;
        private DateTime _lastPasteTime = DateTime.MinValue;

        private ContextMenuStrip _menuStatus;
        private ContextMenuStrip _menuPriority;
        private ContextMenuStrip _menuBackup;
        private ToolTip _toolTip;

        // GDI+ 캐시 브러시 & 폰트 (제로 리소스 준수)
        private Font _regularFont;
        private Font _boldFont;
        private float _detailFontSize = 14f;
        private Font _detailFont;
        private Font _titleFont;
        private Font _tabFontActive;
        private Font _tabFontNormal;

        // 시안 A (노션/리니어 스타일) 우측 워크스페이스 동적 컨테이너
        private Panel _pnlPropertyBar;
        private Panel _pnlModernTabs;
        private Panel _pnlEditorHost;
        private Button _btnTabContent;
        private Button _btnTabMemo;
        private FlowLayoutPanel _flowImageActions;
        private TextBox _txtEditNo;
        private bool _cancelingEditNo = false;
        private bool _isMemoTabActive = false;

        private bool _titleBoxHovered = false;

        // 재사용 GraphicsPath 캐시 (제로 GC 할당 · 인스턴스 생명주기 일치)
        private GraphicsPath _badgePath;
        private GraphicsPath _titleWrapperPath;

        public WorkLogForm()
        {
            InitializeComponent();
            _materialSkinManager = MaterialSkinManager.Instance;
            _materialSkinManager.AddFormToManage(this);

            this.Load += WorkLogForm_Load;
            this.FormClosing += WorkLogForm_FormClosing;
        }

        private void WorkLogForm_Load(object sender, EventArgs e)
        {
            InitializeLogFile();
            InitListView();
            InitTimers();
            InitDropdownMenus();
            InitToolTips();
            InitPlanARightPanelLayout();
            InitImeCompositionWatchers();
            WireEvents();
            LoadData();

            lblDetailNo.Paint += BadgeLabel_Paint;

            pnlTitleWrapper.Paint += pnlTitleWrapper_Paint;
            pnlTitleWrapper.Click += (s, ev) => txtTitle.Focus();
            pnlTitleWrapper.MouseEnter += (s, ev) => { _titleBoxHovered = true; pnlTitleWrapper.Invalidate(); };
            pnlTitleWrapper.MouseLeave += (s, ev) => { _titleBoxHovered = false; pnlTitleWrapper.Invalidate(); };
            txtTitle.Enter += (s, ev) => pnlTitleWrapper.Invalidate();
            txtTitle.Leave += (s, ev) => pnlTitleWrapper.Invalidate();

            // MaterialSkin 매니저의 폰트 덮어쓰기 방지: 시안 A 대형 보더리스 제목 폰트(14.5pt Bold) 고정 및 FontChanged 가드 적용
            _titleFont = new Font("맑은 고딕", 14.5F, FontStyle.Bold);
            txtTitle.Font = _titleFont;

            OlvWorkLog.FontChanged += (s, ev) =>
            {
                if (_regularFont != null && !OlvWorkLog.IsDisposed && !ReferenceEquals(OlvWorkLog.Font, _regularFont))
                    OlvWorkLog.Font = _regularFont;
            };
            txtContent.FontChanged += (s, ev) =>
            {
                if (_detailFont != null && !txtContent.IsDisposed && !ReferenceEquals(txtContent.Font, _detailFont))
                    txtContent.Font = _detailFont;
            };
            txtMemo.FontChanged += (s, ev) =>
            {
                if (_detailFont != null && !txtMemo.IsDisposed && !ReferenceEquals(txtMemo.Font, _detailFont))
                    txtMemo.Font = _detailFont;
            };
            txtTitle.FontChanged += (s, ev) =>
            {
                if (_titleFont != null && !txtTitle.IsDisposed && !ReferenceEquals(txtTitle.Font, _titleFont))
                    txtTitle.Font = _titleFont;
            };

            ApplyWorkLogTheme();
            ThemeManager.ActiveModeChanged += OnWorkLogThemeChanged;
        }


        private void InitTimers()
        {
            _searchDebounceTimer = new Timer { Interval = 250 };
            _searchDebounceTimer.Tick += (s, e) =>
            {
                _searchDebounceTimer.Stop();
                ApplyFilter();
            };

            _saveDebounceTimer = new Timer { Interval = 600 };
            _saveDebounceTimer.Tick += (s, e) =>
            {
                _saveDebounceTimer.Stop();
                SaveData();
            };
        }

        private void InitDropdownMenus()
        {
            // 1. 상태(Status) 드롭다운 메뉴
            _menuStatus = new ContextMenuStrip();
            _menuStatus.BackColor = Color.FromArgb(22, 27, 34);
            _menuStatus.ForeColor = Color.FromArgb(230, 237, 243);
            _menuStatus.ShowImageMargin = false;
            _menuStatus.Font = new Font("맑은 고딕", 9F, FontStyle.Bold);

            var statuses = new[]
            {
                new { Key = "OPEN", Text = "⏳  OPEN  (대기)", Color = Color.FromArgb(0, 229, 255) },
                new { Key = "ING..", Text = "🔥  ING..  (진행 중)", Color = Color.FromArgb(255, 193, 7) },
                new { Key = "DONE", Text = "✅  DONE  (완료)", Color = Color.FromArgb(0, 230, 118) },
                new { Key = "FIXED", Text = "🟣  FIXED (수정/검증)", Color = Color.FromArgb(187, 134, 252) }
            };

            foreach (var st in statuses)
            {
                var item = new ToolStripMenuItem(st.Text)
                {
                    ForeColor = st.Color,
                    BackColor = Color.FromArgb(22, 27, 34),
                    Padding = new Padding(10, 6, 10, 6)
                };
                string key = st.Key;
                item.Click += (s, e) => SetEntryStatus(key);
                _menuStatus.Items.Add(item);
            }

            // 2. 중요도(Priority) 드롭다운 메뉴
            _menuPriority = new ContextMenuStrip();
            _menuPriority.BackColor = Color.FromArgb(22, 27, 34);
            _menuPriority.ForeColor = Color.FromArgb(230, 237, 243);
            _menuPriority.ShowImageMargin = false;
            _menuPriority.Font = new Font("맑은 고딕", 9F, FontStyle.Bold);

            var priorities = new[]
            {
                new { Key = "HIGH", Text = "🔥  긴급 (HIGH)", Color = Color.FromArgb(255, 82, 82) },
                new { Key = "NORMAL", Text = "보통 (NORMAL)", Color = Color.FromArgb(88, 166, 255) },
                new { Key = "LOW", Text = "낮음 (LOW)", Color = Color.FromArgb(140, 160, 180) }
            };

            foreach (var pr in priorities)
            {
                var item = new ToolStripMenuItem(pr.Text)
                {
                    ForeColor = pr.Color,
                    BackColor = Color.FromArgb(22, 27, 34),
                    Padding = new Padding(10, 6, 10, 6)
                };
                string key = pr.Key;
                item.Click += (s, e) => SetEntryPriority(key);
                _menuPriority.Items.Add(item);
            }

            // 3. 직전 백업(.bak) 복원 메뉴 (자동 저장 상태 라벨 클릭 시 표시)
            _menuBackup = new ContextMenuStrip();
            _menuBackup.BackColor = Color.FromArgb(22, 27, 34);
            _menuBackup.ForeColor = Color.FromArgb(230, 237, 243);
            _menuBackup.ShowImageMargin = false;
            _menuBackup.Font = new Font("맑은 고딕", 9F, FontStyle.Regular);

            lblLastUpdated.Cursor = Cursors.Hand;
            lblLastUpdated.Click += lblLastUpdated_Click;
        }

        private void InitToolTips()
        {
            _toolTip = new ToolTip
            {
                BackColor = Color.FromArgb(22, 27, 34),
                ForeColor = Color.FromArgb(230, 237, 243),
                AutoPopDelay = 5000,
                InitialDelay = 300,
                ReshowDelay = 150
            };

            _toolTip.SetToolTip(btnFilterAll, "전체 업무 로그를 표시합니다.");
            _toolTip.SetToolTip(btnFilterIng, "현재 진행 중(ING..)인 업무만 필터링합니다.");
            _toolTip.SetToolTip(btnFilterOpen, "아직 착수하지 않은 대기(OPEN) 업무만 필터링합니다.");
            _toolTip.SetToolTip(btnFilterToday, "오늘 등록되었거나 오늘 작업/수정된 업무만 필터링합니다.");
            _toolTip.SetToolTip(btnFilterHigh, "중요도가 '🔥 긴급(HIGH)'인 업무만 필터링합니다.");
            _toolTip.SetToolTip(chkHideDone, "완료(DONE/FIXED)된 업무를 목록에서 숨깁니다.");
            _toolTip.SetToolTip(btnZoomIn, "목록 글자 크기 확대 (Ctrl + 휠 위)");
            _toolTip.SetToolTip(btnZoomOut, "목록 글자 크기 축소 (Ctrl + 휠 아래)");
            _toolTip.SetToolTip(btnStatusToggle, "클릭하여 업무 상태(대기/진행/완료/수정)를 드롭다운에서 선택합니다.");
            _toolTip.SetToolTip(btnPriorityToggle, "클릭하여 업무 중요도(긴급/보통/낮음)를 드롭다운에서 선택합니다.");
            _toolTip.SetToolTip(dtpDate, "업무 기준 일시 (사용자가 직접 클릭하여 변경 가능)");
            _toolTip.SetToolTip(lblLastUpdated, "업무가 마지막으로 수정/저장된 시스템 일시");
            _toolTip.SetToolTip(lblDetailNo, "업무 고유 번호 (#No)");
            _toolTip.SetToolTip(lblTitleBadge, "업무 제목");
            _toolTip.SetToolTip(btnSaveEntry, "현재 업무 로그를 즉시 저장합니다. (평상시에는 자동 저장됩니다)");
            _toolTip.SetToolTip(btnDeleteEntry, "현재 선택된 업무 항목과 첨부된 이미지를 삭제합니다.");
            _toolTip.SetToolTip(btnDetailZoomIn, "상세 본문/메모 글자 크기 확대 (Ctrl + 휠 위)");
            _toolTip.SetToolTip(btnDetailZoomOut, "상세 본문/메모 글자 크기 축소 (Ctrl + 휠 아래)");
        }


        private void WireEvents()
        {
            OlvWorkLog.SelectionChanged += OlvWorkLog_SelectionChanged;
            txtSearch.TextChanged += (s, e) =>
            {
                _searchDebounceTimer.Stop();
                _searchDebounceTimer.Start();
            };

            // 편의 단축키: 검색창에서 ESC 입력 시 검색어 즉시 초기화
            txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && !string.IsNullOrEmpty(txtSearch.Text))
                {
                    txtSearch.Text = "";
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };

            // 편의 단축키: 제목 입력 후 Enter 입력 시 맑은 고딕 본문(상세 내용)으로 자동 포커스 이동
            txtTitle.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    txtContent.Focus();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };

            // 마우스 휠 목록/본문 글자 크기 줌 (Ctrl + 마우스 휠)
            OlvWorkLog.MouseWheel += (s, e) =>
            {
                if ((Control.ModifierKeys & Keys.Control) == Keys.Control && _data != null)
                {
                    if (e.Delta > 0) UpdateFontSize(_service.ClampFontSize(_data.FontSize, 1f));
                    else if (e.Delta < 0) UpdateFontSize(_service.ClampFontSize(_data.FontSize, -1f));
                    SaveData();
                    if (e is HandledMouseEventArgs hme) hme.Handled = true;
                }
            };

            txtContent.MouseWheel += (s, e) =>
            {
                if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
                {
                    if (e.Delta > 0) UpdateDetailFontSize(_detailFontSize + 1f);
                    else if (e.Delta < 0) UpdateDetailFontSize(_detailFontSize - 1f);
                    SaveData();
                    if (e is HandledMouseEventArgs hme) hme.Handled = true;
                }
            };

            txtMemo.MouseWheel += (s, e) =>
            {
                if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
                {
                    if (e.Delta > 0) UpdateDetailFontSize(_detailFontSize + 1f);
                    else if (e.Delta < 0) UpdateDetailFontSize(_detailFontSize - 1f);
                    SaveData();
                    if (e is HandledMouseEventArgs hme) hme.Handled = true;
                }
            };

            // 스크린샷 드래그 앤 드롭 지원
            zoomViewer.AllowDrop = true;
            zoomViewer.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files != null && files.Length > 0)
                    {
                        string ext = Path.GetExtension(files[0])?.ToLower();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                        {
                            e.Effect = DragDropEffects.Copy;
                            return;
                        }
                    }
                }
                e.Effect = DragDropEffects.None;
            };

            zoomViewer.DragDrop += async (s, e) =>
            {
                if (_selectedEntry == null)
                {
                    MessageBox.Show("스크린샷을 첨부할 업무 항목을 먼저 선택해주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files != null && files.Length > 0)
                    {
                        int addedCount = 0;
                        var blockedMessages = new List<string>();

                        foreach (string file in files)
                        {
                            string ext = Path.GetExtension(file)?.ToLower();
                            if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                            {
                                try
                                {
                                    using (var safeBmp = WorkLogRepository.LoadValidatedBitmap(file))
                                    {
                                        int nextIdx = _selectedEntry.ImagePaths.Count + 1;
                                        string savedName = await _repo.SaveImageAsync(safeBmp, _selectedEntry.No, nextIdx);
                                        if (savedName != null)
                                        {
                                            _selectedEntry.ImagePaths.Add(savedName);
                                            addedCount++;
                                        }
                                    }
                                }
                                catch (InvalidOperationException ex)
                                {
                                    LogMessage($"[WorkLog] 드래그앤드롭 이미지 상한 초과 차단 '{file}': {ex.Message}", Level.Warning);
                                    blockedMessages.Add($"{Path.GetFileName(file)}: {ex.Message}");
                                }
                                catch (Exception ex)
                                {
                                    LogException(ex, Level.Error);
                                }
                            }
                        }

                        if (addedCount > 0)
                        {
                            _selectedEntry.Touch();
                            OlvWorkLog.RefreshObject(_selectedEntry);
                            BuildThumbnailStrip();
                            LoadImageToViewer(_selectedEntry.ImagePaths.Count - 1);
                            SaveData();
                        }

                        if (blockedMessages.Count > 0)
                        {
                            MessageBox.Show(string.Join("\r\n", blockedMessages), "이미지 크기 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }
            };

            // 폼 전역 키다운 (Ctrl+V 이미지 붙여넣기, Ctrl+S 즉시 저장)
            this.KeyPreview = true;
            this.KeyDown += WorkLogForm_KeyDown;
            zoomViewer.KeyDown += WorkLogForm_KeyDown;
            OlvWorkLog.KeyDown += WorkLogForm_KeyDown;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // 텍스트 입력창(제목·본문·메모) 및 일반 영역에서 자체 다단계 Undo/Redo 가로채기
            // (검색창과 #번호 편집창은 기본 TextBox 동작 유지)
            bool inSearchOrNo = txtSearch.Focused || (_txtEditNo != null && _txtEditNo.Focused);
            if (!inSearchOrNo && _selectedEntry != null)
            {
                if (keyData == (Keys.Control | Keys.Z))
                {
                    PerformUndo();
                    return true;
                }
                if (keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z))
                {
                    PerformRedo();
                    return true;
                }
            }

            // 붙여넣기/잘라내기 시 별도 Undo 단계 분리 힌트 기록
            if (txtTitle.Focused || txtContent.Focused || txtMemo.Focused)
            {
                if (keyData == (Keys.Control | Keys.V) || keyData == (Keys.Shift | Keys.Insert))
                    _pendingEditAction = TextEditAction.Paste;
                else if (keyData == (Keys.Control | Keys.X) || keyData == (Keys.Shift | Keys.Delete))
                    _pendingEditAction = TextEditAction.Cut;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void WorkLogForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Handled) return;

            if (e.Control && e.KeyCode == Keys.V)
            {
                // 제목·본문·메모·검색창·번호수정창 등 텍스트 입력창에 포커스가 있을 때는 일반 텍스트 붙여넣기 허용 (캡처 붙여넣기 차단)
                if (txtTitle.Focused || txtContent.Focused || txtMemo.Focused || txtSearch.Focused || txtTags.Focused || (_txtEditNo != null && _txtEditNo.Focused))
                    return;

                PasteClipboardImage();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.S)
            {
                SaveData();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        // --- 데이터 로드 & 저장 ---

        private void LoadData()
        {
            try
            {
                _data = _repo.Load();
                _items = _data.Items ?? new List<WorkLogEntry>();

                // 최초 실행 또는 데이터가 비어있을 때 이해하기 쉬운 고품질 가이드/샘플 데이터 생성
                if (_items.Count == 0)
                {
                    _items = _service.CreateSampleEntries();
                }
                _data.Items = _items;

                // 스플리터 위치 복원 (최소 560px 확보하여 좌측 그리드의 연-월-일/제목/중요도가 시원하게 표시되도록 보정)
                if (_data.SplitterDistance < 560) _data.SplitterDistance = 580;
                if (_data.SplitterDistance > splitMain.Width - 560)
                    _data.SplitterDistance = Math.Max(480, splitMain.Width - 560);
                if (_data.SplitterDistance >= 480 && _data.SplitterDistance < splitMain.Width - 200)
                    splitMain.SplitterDistance = _data.SplitterDistance;

                // 상하 스플리터 위치 복원 (본문 높이 140px로 최적화)
                if (_data.DetailSplitterDistance > 200 || _data.DetailSplitterDistance < 90)
                    _data.DetailSplitterDistance = 140;
                splitDetail.SplitterDistance = _data.DetailSplitterDistance;

                _quickFilter = string.IsNullOrEmpty(_data.QuickFilter) ? "ALL" : _data.QuickFilter;
                chkHideDone.Checked = _data.HideDone;

                float loadedFontSize = (_data.FontSize >= 8f && _data.FontSize <= 24f) ? _data.FontSize : 10f;
                float loadedDetailSize = (_data.DetailFontSize >= 8f && _data.DetailFontSize <= 24f) ? _data.DetailFontSize : 14f;
                UpdateFontSize(loadedFontSize);
                UpdateDetailFontSize(loadedDetailSize);
                UpdateQuickFilterButtonsUI();
                UpdateStatsHud();
                ApplyFilter();

                // 첫 항목 선택 및 상세 바인딩
                if (OlvWorkLog.GetItemCount() > 0)
                {
                    var first = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                    OlvWorkLog.SelectObject(first);
                    if (first != null) BindDetailView(first);
                    else ClearDetailView();
                }
                else
                {
                    ClearDetailView();
                }

                LogMessage($"WorkLog Studio Loaded. Items: {_items.Count}", Level.Info);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
            }
        }

        private bool SaveData()
        {
            _saveDebounceTimer?.Stop();
            if (_data == null) _data = new WorkLogData();
            _data.Items = _items;
            _data.HideDone = chkHideDone.Checked;
            _data.QuickFilter = _quickFilter;
            _data.SplitterDistance = splitMain.SplitterDistance;
            _data.DetailSplitterDistance = splitDetail.SplitterDistance;
            _data.DetailFontSize = _detailFontSize;

            bool saved = _repo.Save(_data);

            if (saved)
                _isDirty = false;

            if (!this.IsDisposed)
            {
                if (!saved)
                    ShowAutoSaveFailedStatus();
                else if (_selectedEntry != null)
                    UpdateLastUpdatedText(_selectedEntry.LastUpdated);
            }

            return saved;
        }

        private void UpdateStatsHud()
        {
            var stats = _service.GetStats(_items);
            lblStatsTotal.Text = $"전체: {stats.Total}건";
            lblStatsIng.Text = $"🔥 진행: {stats.Ing}건";
            lblStatsOpen.Text = $"⏳ 대기: {stats.Open}건";
            lblStatsDone.Text = $"✅ 완료: {stats.Done + stats.Fixed}건 ({stats.DonePercent}%)";

            // 동적 체이닝: 건수 증가 시 텍스트 겹침/잘림 원천 방지
            lblStatsIng.Left = lblStatsTotal.Right + 12;
            lblStatsOpen.Left = lblStatsIng.Right + 12;
            lblStatsDone.Left = lblStatsOpen.Right + 12;
            pnlStatsSep.Left = lblStatsDone.Right + 14;
            btnAddNew.Left = pnlStatsSep.Right + 12;
        }

        // --- 필터링 & 검색 ---

        private void ApplyFilter()
        {
            _currentSearchQuery = txtSearch.Text?.Trim() ?? "";
            OlvWorkLog.BeginUpdate();
            try
            {
                var filtered = _service.FilterItems(_items, _currentSearchQuery, chkHideDone.Checked, _quickFilter);
                OlvWorkLog.SetObjects(filtered);
            }
            finally
            {
                OlvWorkLog.EndUpdate();
            }

            // 필터링 후 선택 유지
            if (_selectedEntry != null && OlvWorkLog.Objects != null)
            {
                var cur = OlvWorkLog.Objects.Cast<WorkLogEntry>().FirstOrDefault(x => x.No == _selectedEntry.No);
                if (cur != null)
                {
                    OlvWorkLog.SelectObject(cur);
                    OlvWorkLog.EnsureModelVisible(cur);
                    BindDetailView(cur);
                }
                else if (OlvWorkLog.GetItemCount() > 0)
                {
                    var first = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                    OlvWorkLog.SelectObject(first);
                    if (first != null) BindDetailView(first);
                    else ClearDetailView();
                }
                else
                {
                    ClearDetailView();
                }
            }
            else if (OlvWorkLog.GetItemCount() > 0)
            {
                var first = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                OlvWorkLog.SelectObject(first);
                if (first != null) BindDetailView(first);
                else ClearDetailView();
            }
            else
            {
                ClearDetailView();
            }
        }

        private void btnFilter_Click(object sender, EventArgs e)
        {
            if (sender == btnFilterAll) _quickFilter = "ALL";
            else if (sender == btnFilterIng) _quickFilter = "ING";
            else if (sender == btnFilterOpen) _quickFilter = "OPEN";
            else if (sender == btnFilterToday) _quickFilter = "TODAY";
            else if (sender == btnFilterHigh) _quickFilter = "HIGH";

            UpdateQuickFilterButtonsUI();
            ApplyFilter();
        }

        private void UpdateQuickFilterButtonsUI()
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            bool isRetro = ThemeManager.ActiveMode == AppThemeMode.RetroPaper;
            bool isSage = ThemeManager.ActiveMode == AppThemeMode.Sage;

            Button[] btns = { btnFilterAll, btnFilterIng, btnFilterOpen, btnFilterToday, btnFilterHigh };
            string[] tags = { "ALL", "ING", "OPEN", "TODAY", "HIGH" };
            Color[] colors = {
                p.TextPrimary,
                p.StatusIngText,
                p.StatusOpenText,
                p.StatusDoneText,
                p.HighText
            };

            Color[] activeBgs = isDark
                ? new[] { Color.FromArgb(50, 70, 95), Color.FromArgb(55, 42, 18), Color.FromArgb(20, 50, 65), Color.FromArgb(20, 55, 35), Color.FromArgb(65, 25, 30) }
                : (isRetro
                    ? new[] { Color.FromArgb(43, 51, 72), Color.FromArgb(245, 224, 178), Color.FromArgb(205, 224, 240), Color.FromArgb(202, 230, 212), Color.FromArgb(246, 210, 216) }
                    : (isSage
                        ? new[] { Color.FromArgb(58, 90, 80), Color.FromArgb(250, 236, 202), Color.FromArgb(218, 236, 244), Color.FromArgb(212, 238, 224), Color.FromArgb(252, 226, 229) }
                        : new[] { Color.FromArgb(219, 234, 254), Color.FromArgb(254, 243, 199), Color.FromArgb(224, 242, 254), Color.FromArgb(209, 250, 229), Color.FromArgb(254, 226, 226) }));

            Color[] normalBgs = isDark
                ? new[] { p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg }
                : new[] { p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg, p.ButtonBg };

            for (int i = 0; i < btns.Length; i++)
            {
                bool active = (_quickFilter == tags[i]);
                btns[i].BackColor = active ? activeBgs[i] : normalBgs[i];
                btns[i].ForeColor = (active && (isDark || ((isRetro || isSage) && i == 0))) ? Color.White : colors[i];
                btns[i].FlatAppearance.BorderColor = active ? colors[i] : p.ButtonBorder;
                btns[i].FlatAppearance.BorderSize = 1;
                btns[i].Font = new Font("맑은 고딕", 8.25F, active ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        private void chkHideDone_CheckedChanged(object sender, EventArgs e)
        {
            ApplyFilter();
            SaveData();
        }


        // --- 폰트 크기 조절 ---

        private void UpdateFontSize(float size)
        {
            if (_data == null) return;
            float clamped = _service.ClampFontSize(size, 0);

            // 이미 동일한 폰트 크기가 적용되어 있으면 중복 재생성 방지 (Win32 SysHeader32 0x0 소실 버그 원천 차단)
            if (_regularFont != null && Math.Abs(_regularFont.Size - clamped) < 0.01f && Math.Abs(_data.FontSize - clamped) < 0.01f)
                return;

            _data.FontSize = clamped;

            var oldRegular = _regularFont;
            var oldBold = _boldFont;

            _regularFont = new Font("맑은 고딕", _data.FontSize, FontStyle.Regular);
            _boldFont = new Font("맑은 고딕", _data.FontSize, FontStyle.Bold);

            OlvWorkLog.BeginUpdate();
            try
            {
                OlvWorkLog.Font = _regularFont;
                OlvWorkLog.RowHeight = Math.Max(28, (int)(_data.FontSize * 3.0));

                // 폰트 크기에 맞춰 고정 열 너비 동적 보정 (스플리터 폭 안에서 6개 열이 밀리지 않고 일자도 잘리지 않도록 최적화)
                int dateW = TextRenderer.MeasureText("2026-12-31", _boldFont).Width + 12;
                int noW = TextRenderer.MeasureText("#999", _boldFont).Width + 10;
                int statusW = TextRenderer.MeasureText("FIXED", _boldFont).Width + 16;
                int prioW = TextRenderer.MeasureText("★긴급", _boldFont).Width + 12;

                colDate.Width = Math.Max(100, dateW);
                colNo.Width = Math.Max(46, noW);
                colStatus.Width = Math.Max(66, statusW);
                colPriority.Width = Math.Max(60, prioW);
                colImages.Width = 38;

                OlvWorkLog.BuildList(true);
            }
            finally
            {
                OlvWorkLog.EndUpdate();
            }
            OlvWorkLog.PerformLayout();
            OlvWorkLog.Refresh();

            oldRegular?.Dispose();
            oldBold?.Dispose();
        }

        private void btnZoomIn_Click(object sender, EventArgs e)
        {
            if (_data == null) return;
            float next = _service.ClampFontSize(_data.FontSize, 1f);
            if (Math.Abs(next - _data.FontSize) < 0.01f) return;
            UpdateFontSize(next);
            SaveData();
        }

        private void btnZoomOut_Click(object sender, EventArgs e)
        {
            if (_data == null) return;
            float next = _service.ClampFontSize(_data.FontSize, -1f);
            if (Math.Abs(next - _data.FontSize) < 0.01f) return;
            UpdateFontSize(next);
            SaveData();
        }

        // --- 상세 본문/메모 폰트 크기 조절 ---

        private void UpdateDetailFontSize(float size)
        {
            if (_data == null) return;
            float clamped = _service.ClampFontSize(size, 0);
            if (_detailFont != null && Math.Abs(_detailFont.Size - clamped) < 0.01f && Math.Abs(_detailFontSize - clamped) < 0.01f)
                return;

            _detailFontSize = clamped;
            _data.DetailFontSize = _detailFontSize;

            var oldDetail = _detailFont;
            _detailFont = new Font("맑은 고딕", _detailFontSize, FontStyle.Regular);

            txtContent.Font = _detailFont;
            txtMemo.Font = _detailFont;

            oldDetail?.Dispose();
        }

        private void btnDetailZoomIn_Click(object sender, EventArgs e)
        {
            UpdateDetailFontSize(_detailFontSize + 1f);
            SaveData();
        }

        private void btnDetailZoomOut_Click(object sender, EventArgs e)
        {
            UpdateDetailFontSize(_detailFontSize - 1f);
            SaveData();
        }

        // --- 폼 종료 자원 정리 ---

        private void WorkLogForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            ThemeManager.ActiveModeChanged -= OnWorkLogThemeChanged;
            _materialSkinManager?.RemoveFormToManage(this);

            // 미저장 변경이 있을 때만 종료 저장 (변경 없이 닫을 때 직전 백업 .bak 덮어쓰기 방지)
            bool pendingSave = _isDirty || (_saveDebounceTimer != null && _saveDebounceTimer.Enabled);
            _saveDebounceTimer?.Stop();
            if (pendingSave)
            {
                SaveData();
            }

            _searchDebounceTimer?.Dispose();
            _saveDebounceTimer?.Dispose();
            _regularFont?.Dispose();
            _boldFont?.Dispose();
            _detailFont?.Dispose();
            _titleFont?.Dispose();
            _tabFontActive?.Dispose();
            _tabFontNormal?.Dispose();
            _currentViewerImage?.Dispose();
            _toolTip?.Dispose();
            _menuStatus?.Dispose();
            _menuPriority?.Dispose();
            _menuBackup?.Dispose();
            DisposeImeCompositionWatchers();
            _titleWrapperPath?.Dispose();
            _titleWrapperPath = null;
            _badgePath?.Dispose();
            _badgePath = null;

            // 썸네일 해제
            foreach (Control c in flowThumbnails.Controls)
            {
                if (c is Button btn && btn.Image != null)
                {
                    btn.Image.Dispose();
                }
            }
        }
    }
}
