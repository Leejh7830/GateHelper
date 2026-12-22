using MaterialSkin;
using MaterialSkin.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GateHelper.Dashboard
{
    public partial class DashboardForm : MaterialForm
    {
        private readonly MaterialSkinManager _materialSkinManager;
        private bool _showOnlyAlerts = false;
        private static readonly Font _gridRegularFont = new Font("맑은 고딕", 9F, FontStyle.Regular);
        private static readonly Font _gridBoldFont = new Font("맑은 고딕", 9F, FontStyle.Bold);
        private ToolTip _cardToolTip;
        private static readonly Pen DarkBorderPen = new Pen(Color.FromArgb(110, 130, 155), 2f);
        private static readonly Pen LightBorderPen = new Pen(Color.FromArgb(120, 135, 155), 2f);

        public DashboardForm()
        {
            InitializeComponent();
            this.Sizable = false; // 고정 카드/차트 레이아웃 유지 (드래그 확장 방지)

            _materialSkinManager = MaterialSkinManager.Instance;
            _materialSkinManager.AddFormToManage(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SyncAllLabelBackgrounds(this);
        }

        private static void SyncAllLabelBackgrounds(Control root)
        {
            if (root == null || root.IsDisposed) return;
            foreach (Control child in root.Controls)
            {
                if (child is Label lbl && !(lbl is MaterialLabel))
                {
                    if (lbl.Parent != null && lbl.BackColor != lbl.Parent.BackColor)
                    {
                        lbl.BackColor = lbl.Parent.BackColor;
                    }
                }
                if (child.HasChildren)
                {
                    SyncAllLabelBackgrounds(child);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            e.Graphics.DrawRectangle(isDark ? DarkBorderPen : LightBorderPen, 1, 1, this.Width - 2, this.Height - 2);
        }

        private void DashboardForm_Load(object sender, EventArgs e)
        {
            ApplyThemeColors();
            ThemeManager.ActiveModeChanged += OnThemeModeChanged;
            DashboardManager.StatsUpdated += OnDashboardStatsUpdated;
            SetupCardInteractions();
            UpdateAllViews();

            // 탭 전환 시 활성 탭 데이터 즉각 자동 동기화 (불필요한 전체 리드로우 방지)
            tabControlMain.SelectedIndexChanged += TabControlMain_SelectedIndexChanged;

            UpdateTimerState();
        }

        private void OnDashboardStatsUpdated()
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            if (this.InvokeRequired)
            {
                try { this.BeginInvoke(new Action(OnDashboardStatsUpdated)); } catch { }
                return;
            }
            UpdateTopKpiCards();
            if (tabControlMain.SelectedTab == tpServer)
            {
                UpdateServerAccessView();
            }
            UpdateLastSyncLabel();
        }

        private void UpdateLastSyncLabel()
        {
            if (lblStoragePath != null && !lblStoragePath.IsDisposed)
            {
                lblStoragePath.Text = $"● 마지막 동기화: {DateTime.Now:HH:mm:ss} · 자동 동기화 중";
            }
        }

        private void OnThemeModeChanged(AppThemeMode mode)
        {
            if (this.IsDisposed) return;
            if (this.InvokeRequired)
            {
                try { this.BeginInvoke(new Action<AppThemeMode>(OnThemeModeChanged), mode); } catch { }
                return;
            }
            ApplyThemeColors();
            UpdateTopKpiCards();
            UpdateResourceAndUptimeViews();
            this.Invalidate(true);
        }

        private void SetupCardInteractions()
        {
            _cardToolTip?.Dispose();
            _cardToolTip = new ToolTip();

            // 1. 가동 시간 카드 클릭 시 리소스 모니터 탭으로 이동
            string uptimeTip = "클릭 시 리소스 & 헬스 모니터 탭으로 이동합니다.";
            foreach (Control c in new Control[] { cardUptime, lblUptimeTitle, lblUptimeMain, lblUptimeSub })
            {
                c.Cursor = Cursors.Hand;
                _cardToolTip.SetToolTip(c, uptimeTip);
                c.Click += (s, ev) => tabControlMain.SelectedTab = tpResource;
            }

            // 2. 활동 카드 클릭 시 서버 접속 통계 탭으로 이동
            string activityTip = "클릭 시 서버 접속 통계 탭으로 이동합니다.";
            foreach (Control c in new Control[] { cardActivity, lblActivityTitle, lblActivityMain, lblActivitySub })
            {
                c.Cursor = Cursors.Hand;
                _cardToolTip.SetToolTip(c, activityTip);
                c.Click += (s, ev) => tabControlMain.SelectedTab = tpServer;
            }

            // 3. 시스템 상태 클릭 시 최근 중요 로그 탭으로 즉시 이동
            string healthTip = "클릭 시 최근 중요 로그(Error/Warning) 탭으로 이동합니다.";
            foreach (Control c in new Control[] { cardHealth, lblHealthTitle, lblHealthMain, lblHealthSub })
            {
                c.Cursor = Cursors.Hand;
                _cardToolTip.SetToolTip(c, healthTip);
                c.Click += (s, ev) =>
                {
                    _showOnlyAlerts = true;
                    btnFilterAlerts.Text = "📋 최근 로그 보기";
                    btnFilterAlerts.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
                    UpdateRecentLogsView();
                    tabControlMain.SelectedTab = tpLogs;
                };
            }

            // 4. 메모리 정리 버튼 및 예상 절약 시간 가정 기준 툴팁
            _cardToolTip.SetToolTip(btnGcCollect, "GateHelper 작업 메모리를 정리합니다. 일시적으로 느려질 수 있습니다.");
            _cardToolTip.SetToolTip(gaugeAutoLogin, "예상 절약 시간 가정: 자동 로그인 25초 · 서버 접속 15초 · 잠금 해제 15초");
        }

        private void DashboardForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            ThemeManager.ActiveModeChanged -= OnThemeModeChanged;
            DashboardManager.StatsUpdated -= OnDashboardStatsUpdated;
            _materialSkinManager?.RemoveFormToManage(this);
            timerRefresh?.Stop();
            try { _cardToolTip?.Dispose(); _cardToolTip = null; } catch { }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateTimerState();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateTimerState();
        }

        private void UpdateTimerState()
        {
            if (timerRefresh == null) return;
            bool shouldRun = this.Visible && this.WindowState != FormWindowState.Minimized;
            if (shouldRun && !timerRefresh.Enabled)
            {
                timerRefresh.Start();
            }
            else if (!shouldRun && timerRefresh.Enabled)
            {
                timerRefresh.Stop();
            }
        }

        private void TabControlMain_SelectedIndexChanged(object sender, EventArgs e)
        {
            // 상단 KPI 카드(가동 시간, 헬스 상태 등)는 항상 최신 상태 유지
            UpdateTopKpiCards();

            // 사용자가 선택한 활성 탭만 경량 동기화 (불필요한 타 탭 중복 계산 방지)
            if (tabControlMain.SelectedTab == tpResource)
            {
                UpdateResourceAndUptimeViews();
            }
            else if (tabControlMain.SelectedTab == tpServer)
            {
                UpdateServerAccessView();
            }
            else if (tabControlMain.SelectedTab == tpLogs)
            {
                UpdateRecentLogsView();
            }
            UpdateLastSyncLabel();
        }

        private void TimerRefresh_Tick(object sender, EventArgs e)
        {
            // 상단 세션 가동 시간은 1초마다 실시간 반영
            UpdateTopKpiCards();

            // 리소스 탭이 열려 있을 때만 실시간 차트/게이지 리드로우 (다른 탭 열람 중에는 CPU/GDI 부하 차단)
            if (tabControlMain.SelectedTab == tpResource)
            {
                UpdateResourceAndUptimeViews();
                UpdateLastSyncLabel();
            }
        }

        private void ApplyThemeColors()
        {
            AppThemeMode mode = ThemeManager.ActiveMode;
            bool isDark = ThemeManager.IsDarkBased(mode);

            Color formBg, cardBg, contentBg, textMain, textSub, textTitle, dgvBg, dgvCellText, dgvSelBg, dgvSelText, dgvHeaderBg, dgvGrid, logDetailBg;
            switch (mode)
            {
                case AppThemeMode.RetroPaper:
                    formBg = Color.FromArgb(236, 234, 226);
                    cardBg = Color.FromArgb(247, 246, 241);
                    contentBg = Color.FromArgb(243, 241, 234);
                    textMain = Color.FromArgb(31, 36, 48);
                    textSub = Color.FromArgb(92, 88, 78);
                    textTitle = Color.FromArgb(43, 51, 72);
                    dgvBg = Color.FromArgb(250, 249, 245);
                    dgvCellText = Color.FromArgb(31, 36, 48);
                    dgvSelBg = Color.FromArgb(218, 224, 238);
                    dgvSelText = Color.FromArgb(15, 23, 42);
                    dgvHeaderBg = Color.FromArgb(232, 229, 220);
                    dgvGrid = Color.FromArgb(212, 207, 194);
                    logDetailBg = Color.FromArgb(250, 249, 245);
                    break;
                case AppThemeMode.Sage:
                    formBg = Color.FromArgb(234, 242, 238);
                    cardBg = Color.FromArgb(248, 252, 250);
                    contentBg = Color.FromArgb(240, 247, 243);
                    textMain = Color.FromArgb(26, 40, 35);
                    textSub = Color.FromArgb(84, 106, 98);
                    textTitle = Color.FromArgb(42, 72, 62);
                    dgvBg = Color.FromArgb(250, 253, 251);
                    dgvCellText = Color.FromArgb(31, 45, 40);
                    dgvSelBg = Color.FromArgb(214, 234, 224);
                    dgvSelText = Color.FromArgb(20, 36, 30);
                    dgvHeaderBg = Color.FromArgb(228, 239, 233);
                    dgvGrid = Color.FromArgb(200, 218, 210);
                    logDetailBg = Color.FromArgb(250, 253, 251);
                    break;
                case AppThemeMode.Nord:
                    formBg = Color.FromArgb(46, 52, 64);
                    cardBg = Color.FromArgb(59, 66, 82);
                    contentBg = Color.FromArgb(52, 59, 74);
                    textMain = Color.FromArgb(236, 239, 244);
                    textSub = Color.FromArgb(182, 194, 206);
                    textTitle = Color.FromArgb(216, 222, 233);
                    dgvBg = Color.FromArgb(46, 52, 64);
                    dgvCellText = Color.FromArgb(229, 233, 240);
                    dgvSelBg = Color.FromArgb(76, 86, 106);
                    dgvSelText = Color.White;
                    dgvHeaderBg = Color.FromArgb(67, 76, 94);
                    dgvGrid = Color.FromArgb(76, 86, 106);
                    logDetailBg = Color.FromArgb(40, 45, 56);
                    break;
                case AppThemeMode.Forest:
                    formBg = Color.FromArgb(19, 40, 31);
                    cardBg = Color.FromArgb(27, 54, 42);
                    contentBg = Color.FromArgb(23, 47, 36);
                    textMain = Color.FromArgb(232, 245, 238);
                    textSub = Color.FromArgb(166, 202, 184);
                    textTitle = Color.FromArgb(208, 234, 220);
                    dgvBg = Color.FromArgb(19, 40, 31);
                    dgvCellText = Color.FromArgb(222, 240, 230);
                    dgvSelBg = Color.FromArgb(45, 92, 70);
                    dgvSelText = Color.White;
                    dgvHeaderBg = Color.FromArgb(32, 66, 51);
                    dgvGrid = Color.FromArgb(45, 86, 67);
                    logDetailBg = Color.FromArgb(15, 33, 25);
                    break;
                case AppThemeMode.Amber:
                    formBg = Color.FromArgb(38, 31, 26);
                    cardBg = Color.FromArgb(54, 44, 37);
                    contentBg = Color.FromArgb(46, 37, 31);
                    textMain = Color.FromArgb(245, 239, 230);
                    textSub = Color.FromArgb(198, 184, 168);
                    textTitle = Color.FromArgb(240, 224, 200);
                    dgvBg = Color.FromArgb(38, 31, 26);
                    dgvCellText = Color.FromArgb(238, 229, 218);
                    dgvSelBg = Color.FromArgb(87, 69, 55);
                    dgvSelText = Color.White;
                    dgvHeaderBg = Color.FromArgb(62, 50, 41);
                    dgvGrid = Color.FromArgb(78, 63, 52);
                    logDetailBg = Color.FromArgb(31, 25, 21);
                    break;
                case AppThemeMode.Cyan:
                    formBg = Color.FromArgb(11, 18, 30);
                    cardBg = Color.FromArgb(18, 30, 48);
                    contentBg = Color.FromArgb(14, 24, 38);
                    textMain = Color.FromArgb(224, 242, 254);
                    textSub = Color.FromArgb(148, 163, 184);
                    textTitle = Color.FromArgb(56, 189, 248);
                    dgvBg = Color.FromArgb(12, 20, 34);
                    dgvCellText = Color.FromArgb(224, 242, 254);
                    dgvSelBg = Color.FromArgb(24, 58, 86);
                    dgvSelText = Color.White;
                    dgvHeaderBg = Color.FromArgb(18, 34, 54);
                    dgvGrid = Color.FromArgb(30, 64, 92);
                    logDetailBg = Color.FromArgb(10, 16, 28);
                    break;
                case AppThemeMode.Violet:
                    formBg = Color.FromArgb(16, 13, 32);
                    cardBg = Color.FromArgb(26, 21, 50);
                    contentBg = Color.FromArgb(21, 17, 42);
                    textMain = Color.FromArgb(237, 233, 254);
                    textSub = Color.FromArgb(167, 158, 198);
                    textTitle = Color.FromArgb(196, 181, 253);
                    dgvBg = Color.FromArgb(18, 14, 36);
                    dgvCellText = Color.FromArgb(237, 233, 254);
                    dgvSelBg = Color.FromArgb(52, 38, 96);
                    dgvSelText = Color.White;
                    dgvHeaderBg = Color.FromArgb(30, 24, 58);
                    dgvGrid = Color.FromArgb(62, 48, 108);
                    logDetailBg = Color.FromArgb(14, 11, 28);
                    break;
                case AppThemeMode.Emerald:
                    formBg = Color.FromArgb(9, 22, 20);
                    cardBg = Color.FromArgb(15, 36, 32);
                    contentBg = Color.FromArgb(12, 29, 26);
                    textMain = Color.FromArgb(209, 250, 229);
                    textSub = Color.FromArgb(134, 188, 172);
                    textTitle = Color.FromArgb(52, 211, 153);
                    dgvBg = Color.FromArgb(10, 24, 22);
                    dgvCellText = Color.FromArgb(209, 250, 229);
                    dgvSelBg = Color.FromArgb(22, 68, 58);
                    dgvSelText = Color.White;
                    dgvHeaderBg = Color.FromArgb(16, 42, 37);
                    dgvGrid = Color.FromArgb(28, 76, 66);
                    logDetailBg = Color.FromArgb(8, 18, 16);
                    break;
                case AppThemeMode.Light:
                    formBg = Color.FromArgb(245, 247, 250);
                    cardBg = Color.White;
                    contentBg = Color.FromArgb(248, 250, 252);
                    textMain = Color.FromArgb(15, 23, 42);
                    textSub = Color.FromArgb(100, 116, 139);
                    textTitle = Color.FromArgb(51, 65, 85);
                    dgvBg = Color.White;
                    dgvCellText = Color.FromArgb(30, 41, 59);
                    dgvSelBg = Color.FromArgb(219, 234, 254);
                    dgvSelText = Color.FromArgb(15, 23, 42);
                    dgvHeaderBg = Color.FromArgb(241, 245, 249);
                    dgvGrid = Color.FromArgb(226, 232, 240);
                    logDetailBg = Color.FromArgb(248, 250, 252);
                    break;
                case AppThemeMode.Dark:
                default:
                    formBg = Color.FromArgb(30, 30, 30);
                    cardBg = Color.FromArgb(45, 45, 48);
                    contentBg = Color.FromArgb(37, 37, 38);
                    textMain = Color.White;
                    textSub = Color.Silver;
                    textTitle = Color.Gainsboro;
                    dgvBg = Color.FromArgb(30, 30, 30);
                    dgvCellText = Color.Gainsboro;
                    dgvSelBg = Color.FromArgb(60, 90, 140);
                    dgvSelText = Color.White;
                    dgvHeaderBg = Color.FromArgb(50, 50, 52);
                    dgvGrid = Color.FromArgb(55, 55, 58);
                    logDetailBg = Color.FromArgb(25, 25, 26);
                    break;
            }
            _ = isDark;

            pnlTopCards.BackColor = formBg;
            pnlBottomBar.BackColor = formBg;
            tpResource.BackColor = formBg;
            tpServer.BackColor = formBg;
            tpLogs.BackColor = formBg;

            // 상단 카드 테마 적용
            foreach (Panel card in new[] { cardUptime, cardActivity, cardHealth, pnlNetworkCard, pnlDriverCard })
            {
                card.BackColor = cardBg;
                card.BorderStyle = BorderStyle.FixedSingle;
            }

            // 카드 라벨 가독성 동기화
            foreach (Label lbl in new[] { lblUptimeTitle, lblActivityTitle, lblHealthTitle, lblNetworkTitle, lblDriverTitle })
            {
                lbl.ForeColor = textTitle;
            }
            foreach (Label lbl in new[] { lblUptimeMain, lblActivityMain })
            {
                lbl.ForeColor = textMain;
            }
            foreach (Label lbl in new[] { lblUptimeSub, lblActivitySub, lblHealthSub, lblNetworkDetails, lblThreadsHandles, lblStoragePath, lblLogTabGuide })
            {
                lbl.ForeColor = textSub;
            }

            pnlResourceContent.BackColor = contentBg;
            pnlServerContent.BackColor = contentBg;
            pnlLogContent.BackColor = contentBg;

            // MaterialSkinManager가 덮어쓴 Label 배경색(검은 띠)을 부모 컨테이너 배경색으로 일괄 동기화
            SyncAllLabelBackgrounds(this);

            // 데이터그리드뷰 테마 스타일
            foreach (DataGridView dgv in new[] { dgvTopServers, dgvRecentLogs })
            {
                dgv.BackgroundColor = dgvBg;
                dgv.DefaultCellStyle.BackColor = dgvBg;
                dgv.DefaultCellStyle.ForeColor = dgvCellText;
                dgv.DefaultCellStyle.Font = _gridRegularFont;
                dgv.DefaultCellStyle.SelectionBackColor = dgvSelBg;
                dgv.DefaultCellStyle.SelectionForeColor = dgvSelText;
                dgv.ColumnHeadersDefaultCellStyle.BackColor = dgvHeaderBg;
                dgv.ColumnHeadersDefaultCellStyle.ForeColor = textMain;
                dgv.ColumnHeadersDefaultCellStyle.Font = _gridBoldFont;
                dgv.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
                dgv.EnableHeadersVisualStyles = false;
                dgv.GridColor = dgvGrid;
            }

            // 서버 통계 그리드 정렬 최적화 (순위 가로 출력 보장 및 줄바꿈 방지, 중앙 정렬)
            colRank.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colRank.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colRank.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            colRank.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

            colServerName.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            colServerName.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            colServerName.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            colServerName.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

            colAccessCount.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colAccessCount.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colAccessCount.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            colAccessCount.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

            colLastConnected.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colLastConnected.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colLastConnected.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            colLastConnected.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

            dgvTopServers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvTopServers.MultiSelect = false;

            txtLogDetail.BackColor = logDetailBg;
            txtLogDetail.ForeColor = dgvCellText;

            gaugeRam?.Invalidate();
            chartTrend?.Invalidate();
            chartServerDonut?.Invalidate();
            gaugeAutoLogin?.Invalidate();
            heatmapHourly?.Invalidate();
        }

        public void UpdateAllViews()
        {
            UpdateTopKpiCards();
            UpdateResourceAndUptimeViews();
            UpdateServerAccessView();
            UpdateRecentLogsView();
            UpdateLastSyncLabel();
        }

        #region [ 1. 상단 KPI 카드 ]

        private void UpdateTopKpiCards()
        {
            var stats = DashboardManager.Stats;
            TimeSpan sessionTime = DashboardManager.GetSessionUptime();
            double totalMinutes = DashboardManager.GetEffectiveTotalUptimeMinutes();

            int totalHours = (int)(totalMinutes / 60);
            int remainMins = (int)(totalMinutes % 60);

            // 가동시간
            lblUptimeMain.Text = $"{totalHours}시간 {remainMins:D2}분";
            lblUptimeSub.Text = $"이번 세션: {sessionTime:hh\\:mm\\:ss}";

            // 활동
            lblActivityMain.Text = $"{stats.TotalLaunchCount:N0}회 실행";
            int totalConnect = stats.TotalConnectAttempts;
            double autoLoginRate = 0.0;
            int totalAuto = stats.AutoLoginSuccessCount + stats.AutoLoginFailureCount;
            if (totalAuto > 0)
            {
                autoLoginRate = Math.Round((double)stats.AutoLoginSuccessCount / totalAuto * 100.0, 1);
            }
            lblActivitySub.Text = $"서버 접속 {totalConnect:N0}회 · 자동 로그인 {autoLoginRate:F1}%";

            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            // 시스템 헬스 (확인/클리어 상태 반영)
            int unackedErrors = stats.GetUnacknowledgedErrorCount();
            if (unackedErrors == 0)
            {
                lblHealthMain.Text = "이상 없음";
                lblHealthMain.ForeColor = isDark ? Color.FromArgb(100, 220, 100) : Color.FromArgb(22, 145, 72);
                if (stats.LastErrorAcknowledgedTime.HasValue)
                {
                    lblHealthSub.Text = $"확인 완료 ({stats.LastErrorAcknowledgedTime.Value:HH:mm}) · 신규 오류 없음";
                }
                else
                {
                    lblHealthSub.Text = "신규 오류 없음";
                }
            }
            else
            {
                lblHealthMain.Text = $"주의 (신규 {unackedErrors}건)";
                lblHealthMain.ForeColor = isDark ? Color.FromArgb(255, 120, 90) : Color.FromArgb(208, 45, 55);
                lblHealthSub.Text = $"미확인 에러 {unackedErrors}건 · 클릭하여 로그 확인";
            }
        }

        #endregion

        #region [ 2. 리소스 및 실시간 타이머 갱신 ]

        private void UpdateResourceAndUptimeViews()
        {
            // 실시간 세션 시간 갱신
            TimeSpan sessionTime = DashboardManager.GetSessionUptime();
            lblUptimeSub.Text = $"이번 세션: {sessionTime:hh\\:mm\\:ss}";

            var snap = DashboardManager.GetResourceSnapshot();

            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            Color okGreen = isDark ? Color.FromArgb(46, 204, 113) : Color.FromArgb(22, 145, 72);
            Color warnAmber = isDark ? Color.FromArgb(241, 196, 15) : Color.FromArgb(180, 105, 0);
            Color dangerRed = isDark ? Color.FromArgb(231, 76, 60) : Color.FromArgb(208, 45, 55);
            Color mutedColor = isDark ? Color.Silver : Color.FromArgb(100, 110, 125);

            // 1. RAM 세그먼트 게이지 (초록/노랑/빨강)
            string ramStatus;
            Color ramColor;
            if (snap.ProcessRamMb <= 150.0)
            {
                ramStatus = "쾌적";
                ramColor = okGreen;
            }
            else if (snap.ProcessRamMb <= 300.0)
            {
                ramStatus = "보통";
                ramColor = warnAmber;
            }
            else
            {
                ramStatus = "주의";
                ramColor = dangerRed;
            }
            gaugeRam.SetGaugeData(snap.ProcessRamMb, 512, $"{snap.ProcessRamMb:F1} MB", ramStatus, ramColor);

            // 2. 실시간 CPU & RAM 꺾은선 트렌드 차트에 샘플 푸시
            chartTrend.AddSample((float)snap.ProcessCpuPercent, (float)snap.ProcessRamMb);

            // 3. 네트워크 핑 카드 갱신 (DashboardManager 단일 상태 문자열 사용)
            if (snap.NetworkPingMs >= 0)
            {
                string statusText = DashboardManager.FormatPingStatus(snap.NetworkPingMs);
                lblNetworkPing.Text = $"{snap.NetworkPingMs} ms · {statusText}";
                lblNetworkPing.ForeColor = snap.NetworkPingMs <= 80 ? okGreen : (snap.NetworkPingMs <= 150 ? warnAmber : dangerRed);
            }
            else
            {
                lblNetworkPing.Text = "측정 중...";
                lblNetworkPing.ForeColor = mutedColor;
            }
            lblNetworkDetails.Text = $"• 외부 네트워크 응답: {snap.NetworkStatusText}\n• 3초마다 응답 시간 측정 중";

            // 4. 드라이버 상태 & 스레드/핸들 정보
            string driverStr = snap.ChromeDriverRunning ? "🟢 ChromeDriver 활성" : "⚪ ChromeDriver 미실행";
            string selStr = snap.IsSeleniumDriverAlive ? "🟢 Selenium 연결됨" : "⚪ Selenium 미연결";
            lblDriverStatus.Text = $"{driverStr}   {selStr}";
            lblDriverStatus.ForeColor = (snap.ChromeDriverRunning || snap.IsSeleniumDriverAlive) ? okGreen : mutedColor;

            lblThreadsHandles.Text = $"스레드 {snap.ThreadCount}개 · 핸들 {snap.HandleCount}개 · 전용메모리 {snap.ProcessPrivateRamMb:F1} MB";
        }

        #endregion

        #region [ 3. 서버 접속 통계 (원형 도넛 차트 & 링 게이지 & 표 & 24시간 잔디 히트맵) ]

        private void UpdateServerAccessView()
        {
            var topServers = DashboardManager.GetTopServers(8);
            int totalAllAccessCount = DashboardManager.Stats.ServerAccessCounts != null
                ? DashboardManager.Stats.ServerAccessCounts.Values.Sum()
                : 0;

            // 1. 도넛 차트에 데이터 + 전체 서버 합계 전달 (9개 이상 서버에서도 총합 일치)
            chartServerDonut.SetData(topServers, totalAllAccessCount);

            // 2. DataGridView에 표 바인딩 (순위 색상 도넛 차트 일치 & 최근 접속 일시 연동)
            dgvTopServers.Rows.Clear();
            var lastConnectedMap = Util_ServerList.GetServerLastConnectedMap();
            int rank = 1;
            foreach (var kv in topServers)
            {
                int currentRank = rank++;
                Color rankColor = (currentRank <= 5)
                    ? DonutChartControl.Palette[currentRank - 1]
                    : DonutChartControl.Palette[5];

                string lastConnectedStr = "-";
                if (lastConnectedMap != null && lastConnectedMap.TryGetValue(kv.Key, out DateTime lastDt) && lastDt > DateTime.MinValue && lastDt.Year > 2000)
                {
                    var now = DateTime.Now;
                    if (lastDt.Date == now.Date)
                    {
                        lastConnectedStr = $"오늘 {lastDt:HH:mm}";
                    }
                    else if (lastDt.Date == now.Date.AddDays(-1))
                    {
                        lastConnectedStr = $"어제 {lastDt:HH:mm}";
                    }
                    else if (lastDt.Year == now.Year)
                    {
                        lastConnectedStr = lastDt.ToString("MM-dd HH:mm");
                    }
                    else
                    {
                        lastConnectedStr = lastDt.ToString("yyyy-MM-dd");
                    }
                }

                int rowIdx = dgvTopServers.Rows.Add($"● {currentRank}위", kv.Key, $"{kv.Value:N0}회", lastConnectedStr);
                var row = dgvTopServers.Rows[rowIdx];
                row.Cells[0].Style.ForeColor = rankColor;
                row.Cells[0].Style.SelectionForeColor = rankColor;
                row.Cells[0].Style.Font = _gridBoldFont;
            }

            if (dgvTopServers.Rows.Count == 0)
            {
                dgvTopServers.Rows.Add("-", "접속 이력 없음", "0회", "-");
            }

            // 3. 자동 로그인 원형 링 게이지 (성공/실패 카운트 분리 & 누적 절약 시간 연동)
            var stats = DashboardManager.Stats;
            int totalAuto = stats.AutoLoginSuccessCount + stats.AutoLoginFailureCount;
            double rate = 0.0;
            if (totalAuto > 0)
            {
                rate = Math.Round((double)stats.AutoLoginSuccessCount / totalAuto * 100.0, 1);
            }

            gaugeAutoLogin.SetProgress(
                rate,
                stats.AutoLoginSuccessCount,
                stats.AutoLoginFailureCount,
                stats.GetEstimatedSavedFormatted()
            );

            // 4. 접속 활동 잔디 & 타임라인 위젯 (최근 7일 주간 잔디 및 오늘 24시간 타임라인)
            heatmapHourly.SetData(
                DashboardManager.GetWeeklyActivity(),
                DashboardManager.GetTodayHourlyCounts(),
                stats.ScreenUnlockCount
            );
        }

        #endregion

        #region [ 4. 최근 중요 로그 ]

        private void UpdateRecentLogsView()
        {
            var logs = DashboardManager.GetRecentLogs(50, _showOnlyAlerts);
            dgvRecentLogs.Rows.Clear();

            int unacked = DashboardManager.Stats.GetUnacknowledgedErrorCount();
            btnAckLogs.Enabled = unacked > 0;
            btnAckLogs.Text = unacked > 0 ? $"✔️ 로그 확인 완료로 표시 ({unacked}건)" : "✔️ 모든 로그 확인됨";

            foreach (var log in logs)
            {
                int rowIndex = dgvRecentLogs.Rows.Add(
                    log.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"),
                    log.Level,
                    log.Caller,
                    log.Message
                );

                var row = dgvRecentLogs.Rows[rowIndex];

                // 확인 완료된 과거 로그는 차분한 톤으로 구별, 신규 미확인 에러는 굵고 선명한 경고색
                if (log.IsAcknowledged)
                {
                    if (log.Level == "Critical")
                    {
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(190, 105, 105);
                    }
                    else if (log.Level == "Error")
                    {
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(195, 125, 105);
                    }
                    else if (log.Level == "Warning")
                    {
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(185, 155, 95);
                    }
                    else
                    {
                        row.DefaultCellStyle.ForeColor = Color.DarkGray;
                    }
                }
                else
                {
                    if (log.Level == "Critical")
                    {
                        row.DefaultCellStyle.ForeColor = Color.IndianRed;
                        row.DefaultCellStyle.Font = _gridBoldFont;
                    }
                    else if (log.Level == "Error")
                    {
                        row.DefaultCellStyle.ForeColor = Color.Coral;
                        row.DefaultCellStyle.Font = _gridBoldFont;
                    }
                    else if (log.Level == "Warning")
                    {
                        row.DefaultCellStyle.ForeColor = Color.Goldenrod;
                    }
                }
            }

            if (dgvRecentLogs.Rows.Count > 0)
            {
                dgvRecentLogs.Rows[0].Selected = true;
                DgvRecentLogs_SelectionChanged(null, null);
            }
            else
            {
                txtLogDetail.Text = "표시할 주의·오류 로그가 없습니다.";
            }
        }

        private void DgvRecentLogs_SelectionChanged(object sender, EventArgs e)
        {
            var row = dgvRecentLogs.CurrentRow ?? (dgvRecentLogs.SelectedRows.Count > 0 ? dgvRecentLogs.SelectedRows[0] : null);
            if (row != null && row.Index >= 0)
            {
                string time = row.Cells[0].Value?.ToString();
                string level = row.Cells[1].Value?.ToString();
                string caller = row.Cells[2].Value?.ToString();
                string msg = row.Cells[3].Value?.ToString();

                txtLogDetail.Text = $"[{time}] [{level}] {caller}\r\n{msg}";
            }
        }

        #endregion

        #region [ 6. 버튼 이벤트들 ]

        private void BtnFilterAlerts_Click(object sender, EventArgs e)
        {
            _showOnlyAlerts = !_showOnlyAlerts;
            btnFilterAlerts.Text = _showOnlyAlerts ? "📋 최근 로그 보기" : "⚠️ 주의/심각만 보기";
            btnFilterAlerts.Type = _showOnlyAlerts ? MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained : MaterialSkin.Controls.MaterialButton.MaterialButtonType.Outlined;
            UpdateRecentLogsView();
        }

        private void BtnAckLogs_Click(object sender, EventArgs e)
        {
            // 1. 에러 확인(클리어) 처리
            DashboardManager.AcknowledgeErrors();

            // 2. 메시지박스 없이, 사용자가 즉시 주의/심각 로그를 모아볼 수 있도록 자동 전환
            _showOnlyAlerts = true;
            btnFilterAlerts.Text = "📋 최근 로그 보기";
            btnFilterAlerts.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;

            // 3. 전체 뷰 갱신 (상단 상태 복구 + 주의/심각 로그 모아서 표시)
            UpdateAllViews();
        }

        private void BtnGcCollect_Click(object sender, EventArgs e)
        {
            try
            {
                double freedMb = DashboardManager.OptimizeSystem();
                UpdateResourceAndUptimeViews();
                ToastNotification.Show($"작업 메모리 약 {freedMb:F1} MB 감소", "메모리 정리 완료", ToastIcon.Success, 3000);
            }
            catch (Exception ex)
            {
                ToastNotification.Show($"메모리 정리 중 오류: {ex.Message}", "오류", ToastIcon.Warning, 3500);
            }
        }

        private void BtnOpenLogDir_Click(object sender, EventArgs e)
        {
            try
            {
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Log");
                if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
                Process.Start("explorer.exe", logDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"로그 폴더 열기 실패: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnResetStats_Click(object sender, EventArgs e)
        {
            var res = MessageBox.Show(
                "누적 가동 시간, 서버 접속 카운트 등 모든 대시보드 통계를 초기화하시겠습니까?\n\n(※ 초기화 후에는 복구할 수 없습니다.)",
                "통계 초기화 확인",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (res == DialogResult.Yes)
            {
                DashboardManager.ResetStats();
                UpdateAllViews();
                MessageBox.Show("대시보드 통계를 초기화했습니다.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        #endregion
    }
}
