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
        // [MGMT] 통합관리시스템 자동오픈
        private async void BtnStartManagement_Click(object sender, EventArgs e)
        {
            MessageBox.Show(
                "보조 사이트(Mgmt)를 사용하는 동안 드라이버 충돌 방지를 위해" +
                "\n메인 사이트의 '팝업 자동 감지'기능이 일시적으로 비활성화됩니다." +
                "\n\n작업을 마치고 Mgmt 탭을 닫으면 팝업 감지가 재개됩니다.",
                "시스템 안내",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            // 1. 드라이버 상태 체크
            if (!chromeDriverManager.IsDriverReady(_driver)) return;

            // 2. 포커스 복구 로직을 최상단으로 이동 (안전한 명령 수행을 위한 기초 공사)
            try
            {
                var current = _driver.CurrentWindowHandle;
            }
            catch
            {
                // 포커스를 잃었다면 무조건 메인으로 복귀시켜 이후 명령(WindowHandles 조회 등)이 가능하게 함
                _driver.SwitchTo().Window(mainHandle);
            }

            // 3. [인터락] 이미 보조 사이트가 열려있는지 확인
            if (!string.IsNullOrEmpty(managementHandle) && _driver.WindowHandles.Contains(managementHandle))
            {
                LogMessage("보조 사이트가 이미 열려 있습니다. 해당 탭으로 이동합니다.", Level.Info);

                // [추가] 사용자에게 상황을 명확히 알림
                MessageBox.Show("보조 사이트가 이미 실행 중입니다.\n기존에 열려 있는 탭으로 이동합니다.",
                                "알림", MessageBoxButtons.OK, MessageBoxIcon.Information);

                // 기존 탭으로 포커스 이동
                _driver.SwitchTo().Window(managementHandle);

                // 프로그램 폼을 맨 위로 올려 시인성 확보
                Util_Control.MoveFormToTop(this);
                return;
            }

            // 4. URL 유효성 검사
            if (string.IsNullOrWhiteSpace(_config.ManagementUrl))
            {
                MessageBox.Show("ManagementUrl 설정이 비어있습니다.");
                return;
            }

            try
            {
                // 5. 새 탭 오픈 및 로그인 시도
                _driver.SwitchTo().NewWindow(WindowType.Tab);
                _driver.Navigate().GoToUrl(_config.ManagementUrl);

                // 핸들 저장과 동시에 인터락 플래그ON
                _bgMonitor?.SetManagementActiveManually(_driver.CurrentWindowHandle);

                LogMessage("[플래그 ON] MGMT탭 열림 감지 -> 팝업감지 중지", Level.Info);

                await Task.Run(() => PerformManagementLogin());
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "보조 사이트 오픈 중 오류");
            }
        }


        // [MGMT] MGMT LOGIN
        private void PerformManagementLogin()
        {
            bool idResult = Util_Element.SendKeysToElement(_driver, "//*[@id=\"validationCustom01\"]", _config.ManagementUserID);
            bool pwResult = Util_Element.SendKeysToElement(_driver, "//*[@id=\"LoginContainer\"]/section/div/form/div[1]/div[2]/input", _config.ManagementUserPW);

            // 3. ID와 PW 입력이 모두 성공했을 때만 로그인 버튼 클릭
            if (idResult && pwResult)
            {
                bool clickResult = Util_Element.ClickElementByXPath(_driver, "//*[@id=\"loginButton\"]");

                if (clickResult)
                    LogMessage("MGMT 자동 로그인 완료", Level.Info);
            }
            else
            {
                LogMessage("MGMT 로그인 필드를 찾지 못해 자동 로그인을 중단합니다.", Level.Error);
            }
        }

        // [MGMT] Variable Menu Click
        private async void BtnMoveVariable_Click(object sender, EventArgs e)
        {
            // 1. 유효성 검사
            if (_driver == null || string.IsNullOrEmpty(managementHandle))
            {
                LogMessage("The MGMT screen is not open or the browser connection is lost.", Level.Error);
                MessageBox.Show("The MGMT screen is not open or the browser connection is lost.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                LogMessage("BtnMoveVariable_Click", Level.Info);

                // 2. 보조 사이트로 시선 전환
                _driver.SwitchTo().Window(managementHandle);

                // 3. 상단 메뉴 클릭 (Util_Element 메서드 활용)
                bool step1 = await Task.Run(() => Util_Element.ClickElementByXPath(_driver, "//*[@id=\"topNavArea\"]/nav/div[2]/a[3]"));
                if (!step1) return;

                // 4. 메뉴가 열리는 물리적인 시간을 위한 아주 짧은 대기
                await Task.Delay(500);

                // 5. 💡 [수정] 정확한 일치(Exact Match) 텍스트 추적 방식으로 전면 개조
                // normalize-space(.) = 'Variable Search' 구문을 사용하여 다른 유사 메뉴(Monitoring Variable Search)를 완전히 배제합니다.
                string targetXPath = "//*[@id=\"mes_container\"]//a[normalize-space(.)='Variable Search']";

                bool step2Result = await Task.Run(() => Util_Element.ClickElementByXPath(_driver, targetXPath));

                if (step2Result)
                {
                    LogMessage("Variable Search 메뉴 이동 완료 (정확한 텍스트 매칭)", Level.Info);
                }
                else
                {
                    LogMessage("텍스트 매칭 실패. 내부 Span 구조 직접 탐색으로 폴백(Fallback)을 시도합니다.", Level.Warning);

                    // 💡 [방어막] 태그가 복잡하게 꼬여 <a> 태그 검사가 실패할 경우, 글자가 정확히 일치하는 <span> 엘리먼트 자체를 직접 저격 클릭
                    string fallbackSpanXPath = "//*[@id=\"mes_container\"]//span[text()='Variable Search']";
                    bool fallbackResult = await Task.Run(() => Util_Element.ClickElementByXPath(_driver, fallbackSpanXPath));

                    if (fallbackResult)
                    {
                        LogMessage("Variable Search 메뉴 이동 완료 (Span 텍스트 기반)", Level.Info);
                    }
                    else
                    {
                        LogMessage("메뉴 클릭에 최종 실패했습니다.", Level.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "메뉴 이동 중 치명적 오류 발생");
            }
        }



        // ==========================================================
        // [MGMT] 설비 고속 순회 + 소프트웨어 인터락 내장 (다중 타겟 동시 수집 지원)
        // ==========================================================
        private async void BtnStoCollect_Click(object sender, EventArgs e)
        {
            // 1. 기본 검증 및 엑셀 파일 인터락
            if (_driver == null || string.IsNullOrEmpty(managementHandle))
            {
                LogMessage("The MGMT screen is not open or the browser connection is lost.", Level.Error);
                MessageBox.Show("The MGMT screen is not open or the browser connection is lost.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string filePath = Path.Combine(desktopPath, "Integrated_Equipment_Data.xlsx");
            if (!Util_Mgmt.CheckExcelFileInterlock(filePath)) return;

            try
            {
                _driver.SwitchTo().Window(managementHandle);

                // 1. 실제 설비 리스트 스캔 (Selenium 직접 탐색 — Task.Run 제거)
                LogMessage("현재 화면의 설비 목록을 스캔합니다...", Level.Info);
                var machineList = Util_MgmtElement.ScanMachineList(_driver);

                // 설비를 찾지 못하면 사용자에게 알리고 중단
                if (machineList.Count == 0)
                {
                    LogMessage("화면에서 설비를 찾을 수 없습니다.", Level.Warning);
                    MessageBox.Show(
                        "화면에서 설비를 찾을 수 없습니다. 트리를 펼쳐서 설비 목록이 표시된 상태에서 다시 시도해 주십시오.",
                        "설비 없음", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                LogMessage($"{machineList.Count}대 발견. 수집 옵션 선택 대기 중...", Level.Info);

                // 2. 설비별 체크박스 선택 다이얼로그
                var (selectedMachines, isSemChecked, isPortChecked) = Util_Mgmt.ShowCollectionSelectDialog(machineList);

                if (selectedMachines.Count == 0 || (!isSemChecked && !isPortChecked))
                {
                    LogMessage("선택된 수집 항목이 없거나 작업이 취소되었습니다.", Level.Info);
                    return;
                }

                int machineCount = selectedMachines.Count;
                string eqpTypesString = string.Join(", ", selectedMachines);
                LogMessage($"[수집 옵션] 선택 설비 {machineCount}대, SEM: {isSemChecked}, Port: {isPortChecked}", Level.Info);

                SetCollectionInterlock(false);
                _cancelTokenSource = new System.Threading.CancellationTokenSource();

                Stopwatch sw = Stopwatch.StartNew();
                int successMachineCount = 0;
                int collectedSemCount = 0;
                int collectedPortCount = 0;
                int expectedPortCount = 0;
                List<string> failedMachines = new List<string>();

                // 3. 메모리 workbook 생성 (기존 파일 있으면 열어서 누적, 없으면 새로 생성)
                //    수집 중에는 메모리에만 쌓고, 루프 완료 후 1회 저장
                using (var workbook = File.Exists(filePath) ? new ClosedXML.Excel.XLWorkbook(filePath) : new ClosedXML.Excel.XLWorkbook())
                {
                    string nameBasedXPath = "//span[contains(@class, 'wj-node-text') and text()='{0}']";

                    // 로그 압축: 이전 호기의 "완료/실패" 라인과 다음 호기의 "시작" 라인을 한 줄로 병합
                    string pendingResultLine = null;
                    Level pendingResultLevel = Level.Info;

                    if (machineCount > 0)
                    {
                        LogMessage($"[1/{machineCount}] {selectedMachines[0]} 수집 시작", Level.Info);
                    }

                    await Task.Run(async () =>
                    {
                        for (int i = 0; i < machineCount; i++)
                    {
                        try { await Task.Run(() => _pauseEvent.Wait(_cancelTokenSource.Token)); }
                        catch (OperationCanceledException) { break; }
                        if (_cancelTokenSource.Token.IsCancellationRequested) { break; }

                        // 이전 호기 결과 + 이번 호기 시작을 한 줄로 병합 출력 (첫 호기는 이미 위에서 단독 출력됨)
                        if (pendingResultLine != null)
                        {
                            LogMessage($"{pendingResultLine} → [{i + 1}/{machineCount}] {selectedMachines[i]} 수집 시작", pendingResultLevel);
                            pendingResultLine = null;
                        }

                        string currentMachineName = selectedMachines[i];
                        string machineXPath = string.Format(nameBasedXPath, currentMachineName);
                        var keys = Util_Mgmt.GetEquipmentKeywords(currentMachineName);

                        var result = await Util_Mgmt.ProcessSingleMachineAsync(
                            _driver, workbook, machineXPath, currentMachineName, keys, isSemChecked, isPortChecked, _cancelTokenSource.Token);

                        if (result.errorMessage != null && result.errorMessage.Contains("BROWSER_CLOSED"))
                        {
                            pendingResultLine = $"[{i + 1}/{machineCount}] {result.machineName} 실패: 브라우저 강제 종료가 감지되어 전체 작업을 즉시 중단합니다.";
                            pendingResultLevel = Level.Error;
                            failedMachines.Add(result.machineName);
                            break; // 💡 브라우저가 꺼지면 남은 루프를 모두 파기하고 즉각 중단!
                        }

                        if (result.isSuccess)
                        {
                            pendingResultLine = $"[{i + 1}/{machineCount}] {result.machineName} 수집 완료";
                            pendingResultLevel = Level.Info;
                            successMachineCount++;
                            collectedSemCount += result.semCount;
                            collectedPortCount += result.portCount;
                            expectedPortCount += result.expectedPortCount;
                        }
                        else
                        {
                            pendingResultLine = $"[{i + 1}/{machineCount}] {result.machineName} 실패: {result.errorMessage}";
                            pendingResultLevel = Level.Error;
                            failedMachines.Add(result.machineName);
                        }
                    }

                    // 마지막 호기는 다음 시작 라인과 합칠 대상이 없으므로 단독 출력
                    if (pendingResultLine != null)
                    {
                        LogMessage(pendingResultLine, pendingResultLevel);
                    }
                    }); // Task.Run END
                    sw.Stop();

                    // 4. 루프 완료 후 1회 저장 (취소/실패 여부 무관하게 수집된 데이터는 저장)
                    if (successMachineCount > 0)
                        Util_Mgmt.FlushWorkbookToFile(workbook, filePath);
                }

                // 🔍 [검증] SEM 기대치(=성공 대수, SEM 옵션 체크 시)와 Port 기대치(발견 개수 합산) 계산
                int expectedSemCount = isSemChecked ? successMachineCount : 0;

                // 5. 최종 리포트 출력
                Util_Mgmt.ShowFinalReport(eqpTypesString, machineCount, successMachineCount, collectedSemCount, collectedPortCount, sw.Elapsed, failedMachines, expectedSemCount, expectedPortCount);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "수집 루프 치명적 오류");
                MessageBox.Show($"수집 루프 실행 중 오류가 발생했습니다.\n\n{ex.Message}", "에러 발생", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _cancelTokenSource?.Dispose();
                _cancelTokenSource = null;
                _pauseEvent.Set();
                SetCollectionInterlock(true);
                LogMessage("데이터 수집 루틴 종료", Level.Info);
            }
        }

        /// <summary>
        /// 데이터 수집 중 충돌을 방지하기 위해 주요 UI 컨트롤의 활성화 상태를 일괄 제어합니다.
        /// </summary>
        private void SetCollectionInterlock(bool isEnabled)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(() => SetCollectionInterlock(isEnabled)));
                return;
            }

            BtnStoCollect.Enabled = isEnabled;
            BtnQuickConnect.Enabled = isEnabled;
            TxtQuickSearch.Enabled = isEnabled;
            BtnConnect1.Enabled = isEnabled;
            BtnSearch1.Enabled = isEnabled;
            BtnFav1.Enabled = isEnabled;
            BtnFav2.Enabled = isEnabled;
            BtnFav3.Enabled = isEnabled;
            BtnStartManagement.Enabled = isEnabled;
            BtnMoveVariable.Enabled = isEnabled;
            ComboBoxServerList1.Enabled = isEnabled;

            // 💡 [수정] 중지 및 일시 정지 버튼은 반대로 동작 (수집 중에만 활성화)
            if (BtnStopCollect != null)
            {
                BtnStopCollect.Enabled = !isEnabled;
                if (isEnabled) BtnStopCollect.Text = "수집 중지";
            }

            if (BtnPauseCollect != null)
            {
                BtnPauseCollect.Enabled = !isEnabled;
                if (isEnabled) BtnPauseCollect.Text = "일시 정지"; // 초기화
            }
        }

        // [MGMT] 수집 일시 정지 / 재개 토글
        private void BtnPauseCollect_Click(object sender, EventArgs e)
        {
            // 신호등이 파란불(진행 중)일 때 누르면 -> 빨간불(정지)로 변경
            if (_pauseEvent.IsSet)
            {
                LogMessage("[일시 정지] 수집이 일시 정지되었습니다. 현재 호기 처리가 끝나면 대기합니다.", Level.Warning);
                BtnPauseCollect.Text = "RESUME";
                _pauseEvent.Reset(); // 빗장 걸기 (스레드 블로킹 대기)
            }
            // 신호등이 빨간불(대기 중)일 때 누르면 -> 파란불(진행)로 변경
            else
            {
                LogMessage("[수집 재개] 수집 루프가 다시 가동됩니다.", Level.Info);
                BtnPauseCollect.Text = "PAUSE";
                _pauseEvent.Set(); // 빗장 풀기 (스레드 블로킹 해제)
            }
        }

        // [MGMT] 수집 강제 중지
        private void BtnStopCollect_Click(object sender, EventArgs e)
        {
            // 취소 토큰이 살아있고, 아직 취소 명령이 내려지지 않은 상태일 때만 작동
            if (_cancelTokenSource != null && !_cancelTokenSource.IsCancellationRequested)
            {
                LogMessage("[긴급 정지] 사용자가 수집 중단 명령을 내렸습니다. 현재 진행 중인 호기까지만 저장 후 종료합니다.", Level.Warning);

                // 중복 클릭 방지 및 시각적 피드백
                BtnStopCollect.Text = "중지하는 중...";
                BtnStopCollect.Enabled = false;

                // 전역 취소 신호 발송 (이 신호가 루프 안의 IsCancellationRequested를 true로 만듭니다)
                _cancelTokenSource.Cancel();
            }
        }


        private static readonly Font _quickSearchInputFont = new Font("맑은 고딕", 13f, FontStyle.Regular, GraphicsUnit.Pixel);
        private Point _quickSearchMouseDownScreenPt;
        private bool _quickSearchMouseDownArmed;

        // ==========================================================
        // [Server Mapping] 실시간 필터 드롭다운 + Hint + 5초 도트 게이지 초기화
        // ==========================================================
        private void InitializeQuickSearchUI()
        {
            TxtQuickSearch.Font = _quickSearchInputFont;
            var initInnerBox = TxtQuickSearch.Controls.OfType<TextBox>().FirstOrDefault();
            if (initInnerBox != null)
            {
                initInnerBox.Font = _quickSearchInputFont;
            }

            UpdateQuickSearchHint();
            BtnQuickConnect.Text = "검색 대기";
            BtnQuickConnect.Enabled = false;

            _quickConnectGauge = new QuickConnectDotGauge(BtnQuickConnect);
            _quickConnectTwoLineOverlay = new QuickConnectTwoLineOverlay(BtnQuickConnect);

            _quickSearchDropdown = new QuickSearchDropdown();
            _quickSearchDropdown.ItemPicked += candidate =>
            {
                ApplyQuickSearchSelection(candidate.SelectedText, candidate.TargetServer);
            };
            _quickSearchDropdown.DropdownClosed += () =>
            {
                if (!TxtQuickSearch.ContainsFocus)
                {
                    Util.FlushPendingMappingValidationReport();
                }
            };
            _quickSearchDropdown.Leave += (s, ev) =>
            {
                if (!TxtQuickSearch.ContainsFocus && !_quickSearchDropdown.IsCursorOverPopup())
                {
                    _quickSearchDropdown.HideDropdown();
                }
            };

            TxtQuickSearch.TextChanged -= TxtQuickSearch_TextChanged;
            TxtQuickSearch.TextChanged += TxtQuickSearch_TextChanged;

            TxtQuickSearch.Enter -= TxtQuickSearch_Enter;
            TxtQuickSearch.Enter += TxtQuickSearch_Enter;

            TxtQuickSearch.Leave -= TxtQuickSearch_Leave;
            TxtQuickSearch.Leave += TxtQuickSearch_Leave;

            TxtQuickSearch.LocationChanged -= TxtQuickSearch_LocationChanged;
            TxtQuickSearch.LocationChanged += TxtQuickSearch_LocationChanged;

            // F3 추가 요구 1 + #11: 입력칸 클릭 토글 (MaterialTextBox2 내부 TextBox에 직접 바인딩하여 중복 발화 방지)
            var innerBox = initInnerBox ?? TxtQuickSearch.Controls.OfType<TextBox>().FirstOrDefault();
            Control clickTarget = (Control)innerBox ?? TxtQuickSearch;
            clickTarget.MouseDown -= TxtQuickSearch_InputMouseDown;
            clickTarget.MouseDown += TxtQuickSearch_InputMouseDown;
            clickTarget.MouseUp -= TxtQuickSearch_InputMouseUp;
            clickTarget.MouseUp += TxtQuickSearch_InputMouseUp;

            this.Activated -= MainUI_Activated_RefreshMapping;
            this.Activated += MainUI_Activated_RefreshMapping;

            this.Deactivate -= MainUI_Deactivate_HideDropdown;
            this.Deactivate += MainUI_Deactivate_HideDropdown;

            if (toolTip_Question1 != null)
            {
                toolTip_Question1.SetToolTip(TxtQuickSearch, "키워드 입력 시 실시간 필터링 · 클릭으로 드롭다운 토글 · Enter 선택 후 한 번 더 Enter 시 즉시 접속");
            }
        }

        private void TxtQuickSearch_InputMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _quickSearchMouseDownScreenPt = Control.MousePosition;
                _quickSearchMouseDownArmed = true;
            }
            else
            {
                _quickSearchMouseDownArmed = false;
            }
        }

        private void TxtQuickSearch_InputMouseUp(object sender, MouseEventArgs e)
        {
            if (!_quickSearchMouseDownArmed || e.Button != MouseButtons.Left || _isQuickSearching)
            {
                _quickSearchMouseDownArmed = false;
                return;
            }
            _quickSearchMouseDownArmed = false;

            // 드래그 텍스트 선택·더블클릭 단어 선택 등 커서 편집 동작은 방해하지 않음
            Point curPt = Control.MousePosition;
            if (Math.Abs(curPt.X - _quickSearchMouseDownScreenPt.X) > 4 ||
                Math.Abs(curPt.Y - _quickSearchMouseDownScreenPt.Y) > 4)
            {
                return;
            }

            var innerBox = TxtQuickSearch.Controls.OfType<TextBox>().FirstOrDefault();
            int selLen = innerBox != null ? innerBox.SelectionLength : TxtQuickSearch.SelectionLength;
            if (selLen > 0)
            {
                return;
            }

            if (_quickSearchDropdown == null) return;

            if (_quickSearchDropdown.Visible)
            {
                _quickSearchDropdown.HideDropdown();
                return;
            }

            string q = TxtQuickSearch.Text.Trim();
            if (string.IsNullOrEmpty(q)) return;

            RefreshMappingCacheIfChanged(deferUiPopup: true);
            ShowQuickSearchResults(q);
        }

        private void ShowQuickSearchResults(string query)
        {
            if (_quickSearchDropdown == null) return;

            var matches = Util.FilterServerMappings(query, 0);
            if (matches.Count > 0)
            {
                _quickSearchDropdown.ShowMatches(TxtQuickSearch, BtnQuickConnect, matches, query);
            }
            else if (Util.ServerMappingCount == 0)
            {
                // #3: 매핑 파일 자체에 유효 행이 0건인 경우와 오타 구분 표시
                _quickSearchDropdown.ShowEmptyNotice(
                    TxtQuickSearch,
                    BtnQuickConnect,
                    "매핑 데이터 없음",
                    "ServerMappingMaster.xlsx에 등록된 항목이 없습니다");
            }
            else
            {
                _quickSearchDropdown.ShowEmptyNotice(
                    TxtQuickSearch,
                    BtnQuickConnect,
                    "검색 결과 없음",
                    "일치하는 공정·호기·서버가 없습니다");
            }
        }

        private void UpdateQuickSearchHint()
        {
            int count = Util.ServerMappingCount;
            string nextHint = count > 0 ? $"키워드 ({count}건)" : "키워드 입력";
            if (!string.Equals(TxtQuickSearch.Hint, nextHint, StringComparison.Ordinal))
            {
                TxtQuickSearch.Hint = nextHint;
                TxtQuickSearch.Invalidate();
            }
        }

        private void RefreshMappingCacheIfChanged(bool deferUiPopup = false)
        {
            if (Util.LoadServerMappingCache(forceReload: false, showUiPopup: true, deferUiPopup: deferUiPopup))
            {
                UpdateQuickSearchHint();
            }
        }

        private void MainUI_Activated_RefreshMapping(object sender, EventArgs e)
        {
            bool typing = TxtQuickSearch != null && TxtQuickSearch.ContainsFocus;
            RefreshMappingCacheIfChanged(deferUiPopup: typing);
            if (!typing)
            {
                Util.FlushPendingMappingValidationReport();
            }
        }

        private void MainUI_Deactivate_HideDropdown(object sender, EventArgs e)
        {
            _quickSearchDropdown?.HideDropdown();
        }

        private void TxtQuickSearch_LocationChanged(object sender, EventArgs e)
        {
            _quickSearchDropdown?.HideDropdown();
        }

        private void TxtQuickSearch_Enter(object sender, EventArgs e)
        {
            // #7: 입력칸 진입·타이핑 중에는 검증 모달을 미룸
            RefreshMappingCacheIfChanged(deferUiPopup: true);
        }

        private void TxtQuickSearch_Leave(object sender, EventArgs e)
        {
            // F3 본편: WS_EX_NOACTIVATE 팝업은 Focused가 되지 않으므로 커서 위치 기준으로 클릭 순간 조기 닫힘 방지
            if (_quickSearchDropdown != null && _quickSearchDropdown.IsCursorOverPopup())
                return;

            _quickSearchDropdown?.HideDropdown();
            // #7: 입력이 끝난 시점에 미뤄둔 매핑 검증 리포트를 1회 표시
            Util.FlushPendingMappingValidationReport();
        }

        private void TxtQuickSearch_TextChanged(object sender, EventArgs e)
        {
            if (_suppressQuickSearchTextChanged || _isQuickSearching) return;

            string text = TxtQuickSearch.Text.Trim();

            // 이미 매칭된 키워드에서 텍스트가 바뀌면 대기 상태 초기화
            if (!string.Equals(text, _lastMatchedQuickKeyword, StringComparison.OrdinalIgnoreCase))
            {
                _quickConnectGauge?.Cancel();
                _quickConnectTwoLineOverlay?.HideOverlay();
                _lastMatchedQuickKeyword = string.Empty;
                if (BtnQuickConnect.Enabled || BtnQuickConnect.Text != "검색 대기")
                {
                    BtnQuickConnect.Enabled = false;
                    BtnQuickConnect.Text = "검색 대기";
                }
            }

            if (string.IsNullOrEmpty(text))
            {
                _quickSearchDropdown?.HideDropdown();
                return;
            }

            // 변경 감지 캐싱: 엑셀 수정 시각/크기가 안 바뀌었으면 0ms 스킵 (#7: 입력 중 모달 미루기)
            RefreshMappingCacheIfChanged(deferUiPopup: true);
            ShowQuickSearchResults(text);
        }

        private void ApplyQuickSearchSelection(string keyword, string targetServer)
        {
            _suppressQuickSearchTextChanged = true;
            try
            {
                TxtQuickSearch.Text = keyword;
                TxtQuickSearch.SelectionStart = keyword.Length;
                TxtQuickSearch.SelectionLength = 0;
            }
            finally
            {
                _suppressQuickSearchTextChanged = false;
            }

            _lastMatchedQuickKeyword = keyword;
            _quickSearchDropdown?.HideDropdown();

            BtnQuickConnect.Text = targetServer;
            BtnQuickConnect.Enabled = true;
            _quickConnectTwoLineOverlay?.SetServerText(targetServer);
            LogMessage($"[매핑 검색] '{keyword}' ➔ '{targetServer}' 발견", Level.Info);

            // 5초 도트 카운트다운 게이지 가동 (좌→우 감소, #11: 재확정 시 카운트 초기화·재시작)
            _quickConnectGauge?.Start(5000, () =>
            {
                if (this.IsDisposed) return;
                _quickConnectTwoLineOverlay?.HideOverlay();
                BtnQuickConnect.Enabled = false;
                BtnQuickConnect.Text = "검색 대기";
                _lastMatchedQuickKeyword = string.Empty;
                LogMessage("[시간 초과] 사용자가 5초간 접속 버튼을 누르지 않아 검색 대기 상태로 초기화되었습니다.", Level.Info);
            });

            FocusQuickSearchInput();
        }

        private void FocusQuickSearchInput()
        {
            if (TxtQuickSearch == null || TxtQuickSearch.IsDisposed) return;

            // MaterialTextBox2.Focus()는 외부 래퍼 컨트롤에 포커스를 주어 내부 TextBox의 KeyDown이 끊길 수 있으므로
            // 내부 TextBox 자식에 직접 포커스를 부여합니다.
            var innerBox = TxtQuickSearch.Controls.OfType<TextBox>().FirstOrDefault();
            if (innerBox != null)
            {
                if (!innerBox.Focused)
                {
                    innerBox.Focus();
                }
                innerBox.SelectionStart = innerBox.TextLength;
                innerBox.SelectionLength = 0;
            }
            else if (!TxtQuickSearch.ContainsFocus)
            {
                TxtQuickSearch.Focus();
            }
        }

        // ==========================================================
        // [이벤트 1] 텍스트박스 키 입력 (↑/↓ 드롭다운 탐색 + 1차 Enter 선택 / 2차 Enter 즉시 접속)
        // ==========================================================
        private async void TxtQuickSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Down)
            {
                if (_quickSearchDropdown != null)
                {
                    if (_quickSearchDropdown.Visible)
                    {
                        _quickSearchDropdown.MoveSelection(1);
                    }
                    else
                    {
                        string q = TxtQuickSearch.Text.Trim();
                        if (!string.IsNullOrEmpty(q))
                        {
                            RefreshMappingCacheIfChanged(deferUiPopup: true);
                            ShowQuickSearchResults(q);
                        }
                    }
                    e.SuppressKeyPress = true;
                }
                return;
            }

            if (e.KeyCode == System.Windows.Forms.Keys.Up)
            {
                if (_quickSearchDropdown != null && _quickSearchDropdown.Visible)
                {
                    _quickSearchDropdown.MoveSelection(-1);
                    e.SuppressKeyPress = true;
                }
                return;
            }

            if (e.KeyCode == System.Windows.Forms.Keys.Escape)
            {
                if (_quickSearchDropdown != null && _quickSearchDropdown.Visible)
                {
                    _quickSearchDropdown.HideDropdown();
                    e.SuppressKeyPress = true;
                }
                return;
            }

            if (e.KeyCode == System.Windows.Forms.Keys.Enter)
            {
                e.SuppressKeyPress = true; // 띵 소리 방지

                if (_isQuickSearching) return;

                // 1) 드롭다운이 열려 있으면 현재 하이라이트된 후보 확정 (안내 행은 TryGetSelected=false)
                if (_quickSearchDropdown != null && _quickSearchDropdown.TryGetSelected(out var picked))
                {
                    ApplyQuickSearchSelection(picked.SelectedText, picked.TargetServer);
                    return;
                }

                string keyword = TxtQuickSearch.Text.Trim();
                if (string.IsNullOrEmpty(keyword)) return;

                // 2) 이미 매칭 완료된 상태에서 Enter 한 번 더 누르면 즉시 접속
                if (BtnQuickConnect.Enabled &&
                    string.Equals(keyword, _lastMatchedQuickKeyword, StringComparison.OrdinalIgnoreCase))
                {
                    BtnQuickConnect_Click(BtnQuickConnect, EventArgs.Empty);
                    return;
                }

                // 3) 직접 입력 후 Enter 검색 (변경 감지 캐싱 활용, #7: 입력 흐름 보호를 위해 팝업은 보류 큐 사용)
                try
                {
                    _isQuickSearching = true;
                    TxtQuickSearch.Enabled = false;
                    BtnQuickConnect.Text = "검색 중...";

                    bool reloaded = await Task.Run(() => Util.LoadServerMappingCache(forceReload: false, showUiPopup: true, deferUiPopup: true));
                    if (reloaded)
                    {
                        UpdateQuickSearchHint();
                    }

                    string targetServer = Util.SearchServerByKeyword(keyword);

                    if (!string.IsNullOrEmpty(targetServer))
                    {
                        ApplyQuickSearchSelection(keyword, targetServer);
                    }
                    else
                    {
                        _quickConnectGauge?.Cancel();
                        _quickConnectTwoLineOverlay?.HideOverlay();
                        _lastMatchedQuickKeyword = string.Empty;
                        BtnQuickConnect.Text = "결과 없음";
                        BtnQuickConnect.Enabled = false;
                        LogMessage($"[매핑 검색] '{keyword}'에 대한 매핑 서버가 없습니다.", Level.Warning);
                    }
                }
                finally
                {
                    TxtQuickSearch.Enabled = true;
                    FocusQuickSearchInput();
                    _isQuickSearching = false;
                }
            }
        }

        // ==========================================================
        // [이벤트 2] 접속 버튼 클릭 (로컬 ➔ 웹 하이브리드 접속)
        // ==========================================================
        private async void BtnQuickConnect_Click(object sender, EventArgs e)
        {
            _quickConnectGauge?.Cancel();
            _quickConnectTwoLineOverlay?.HideOverlay();
            _quickSearchDropdown?.HideDropdown();
            _lastMatchedQuickKeyword = string.Empty;

            string targetServer = BtnQuickConnect.Text;

            // 방어 코드 ("결과 없음", "검색 중...", "검색 대기" 등 예외 텍스트일 때 클릭 방지)
            if (string.IsNullOrEmpty(targetServer) || targetServer == "결과 없음" ||
                targetServer == "검색 중..." || targetServer == "검색 대기") return;

            if (!chromeDriverManager.IsDriverReady(_driver) || !Util.SwitchToMainHandle(_driver, mainHandle))
            {
                BtnQuickConnect.Text = "검색 대기";
                BtnQuickConnect.Enabled = false;
                return;
            }

            // 중복 클릭 방지 + 중앙 도트 웨이브 스피너 시작
            _buttonDotSpinner?.Start(BtnQuickConnect, restoreEnabled: false);

            try
            {
                // 통합된 스마트 접속 엔진 호출
                await ExecuteSmartConnection(targetServer);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "빠른 매핑 접속 중 오류 발생");
            }
            finally
            {
                // 접속 시도가 끝나면 스피너 정지 및 텍스트를 복구하고 완전히 비활성화 상태로 유지
                if (_buttonDotSpinner != null)
                    _buttonDotSpinner.Stop(BtnQuickConnect, overrideText: "검색 대기", overrideEnabled: false);
                else
                {
                    BtnQuickConnect.Text = "검색 대기";
                    BtnQuickConnect.Enabled = false;
                }
            }
        }

        private void BtnLV_Click(object sender, EventArgs e)
        {
            using (LogValidatorMain laMain = new LogValidatorMain())
            {
                laMain.StartPosition = FormStartPosition.CenterParent;
                laMain.ShowDialog(this);
            }
        }

        private void BtnMgmtAnalyzer_Click(object sender, EventArgs e)
        {
            using (var form = new ExcelAnalyzerForm())
            {
                form.StartPosition = FormStartPosition.CenterParent;
                form.ShowDialog(this);
            }
        }

        private void BtnResetUI_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                "UI 화면이 깨지거나 화면 밖으로 벗어났습니까?\n" +
                $"확인을 누르시면 기본 런타임 창 크기({FormOriginalSize.Width}x{FormOriginalSize.Height})로 강제 원복합니다.\n\n" +
                "(※ 이 작업은 백그라운드 크롬 연결을 끊지 않고 창 크기만 강제로 되돌립니다.)",
                "UI 원복 확인", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);

            if (result != DialogResult.OK) return;

            // 프로그램 재시작 시 ChromeDriver 연결이 끊어지는 것을 방지하기 위해 폼 크기만 강제 복원
            this.SuspendLayout();
            
            this.WindowState = FormWindowState.Normal;
            
            // 폼을 원상복구(축소) 상태로 되돌리기 위해 강제로 확장 상태인 것처럼 설정한 뒤 토글 로직을 실행합니다.
            changeArrow = false;
            Util_Control.ToggleFormLayout(
                this, PicBox_Arrow, PicBox_Setting, PicBox_Question, BtnOption1, BtnLogValidator, TxtQuickSearch, BtnQuickConnect,
                FormOriginalSize, FormExtendedSize, TabSelector1,
                tabSelector1OriginalSize, GroupConnect1, groupConnect1OriginalSize, TabControl1.Size, ref changeArrow, BtnDashboard);
            
            this.PerformLayout();
            this.ResumeLayout(true);
            this.Refresh();
        }
    }
}
