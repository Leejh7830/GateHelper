using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public partial class WorkLogForm
    {
        // --- 마스터-디테일 바인딩 ---

        private void OlvWorkLog_SelectionChanged(object sender, EventArgs e)
        {
            if (OlvWorkLog.SelectedObject is WorkLogEntry entry)
            {
                BindDetailView(entry);
            }
            else
            {
                ClearDetailView();
            }
        }

        private void BindDetailView(WorkLogEntry entry)
        {
            _isBinding = true;
            _selectedEntry = entry;

            SetDetailControlsEnabled(true);

            lblDetailNo.Text = $"#{entry.No}";
            txtTitle.Text = entry.Title;
            txtTags.Text = entry.Tags;
            txtContent.Text = entry.Content;
            txtMemo.Text = entry.Memo;
            dtpDate.Value = entry.Date;
            UpdateLastUpdatedText(entry.LastUpdated);

            UpdateStatusButtonUI(entry.Status);
            UpdatePriorityButtonUI(entry.Priority);

            // 이미지 썸네일 스트립 및 뷰어 갱신
            BuildThumbnailStrip();

            _isBinding = false;
        }

        private void ClearDetailView()
        {
            _isBinding = true;
            _selectedEntry = null;

            lblDetailNo.Text = "#--";
            lblLastUpdated.Text = "";
            _toolTip.SetToolTip(lblLastUpdated, "마지막 자동 저장 일시: 없음");
            txtTitle.Text = "";
            txtTags.Text = "";
            txtContent.Text = "";
            txtMemo.Text = "";
            var p = CurrentPalette;
            btnStatusToggle.Text = "[ - ▼ ]";
            btnStatusToggle.ForeColor = p.TextMuted;
            btnStatusToggle.FlatAppearance.BorderColor = p.ButtonBorder;
            btnStatusToggle.BackColor = p.HeaderBg;

            btnPriorityToggle.Text = "- ▼";
            btnPriorityToggle.ForeColor = p.TextMuted;
            btnPriorityToggle.FlatAppearance.BorderColor = p.ButtonBorder;
            btnPriorityToggle.BackColor = p.HeaderBg;

            _currentViewerImage?.Dispose();
            _currentViewerImage = null;
            zoomViewer.ClearImage();
            flowThumbnails.Controls.Clear();
            flowThumbnails.Visible = false;
            lblImageTitle.Text = "📸 캡처 (0장)";

            SetDetailControlsEnabled(false);
            _isBinding = false;
        }

        private void SetDetailControlsEnabled(bool enabled)
        {
            txtTitle.Enabled = enabled;
            txtContent.Enabled = enabled;
            txtMemo.Enabled = enabled;
            dtpDate.Enabled = enabled;
            btnStatusToggle.Enabled = enabled;
            btnPriorityToggle.Enabled = enabled;
            btnSaveEntry.Enabled = enabled;
            btnDeleteEntry.Enabled = enabled;
            btnPasteImage.Enabled = enabled;
        }

        private void UpdateStatusButtonUI(string status)
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            btnStatusToggle.Text = $"● {status} ▼";
            btnStatusToggle.FlatStyle = FlatStyle.Flat;
            btnStatusToggle.FlatAppearance.BorderSize = 1;

            switch (status)
            {
                case "ING..":
                    btnStatusToggle.ForeColor = p.StatusIngText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusIngText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(46, 40, 24) : p.BrushBadgeIng.Color;
                    break;
                case "DONE":
                    btnStatusToggle.ForeColor = p.StatusDoneText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusDoneText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(18, 42, 32) : p.BrushBadgeDone.Color;
                    break;
                case "FIXED":
                    btnStatusToggle.ForeColor = p.StatusFixedText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusFixedText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(38, 24, 52) : p.BrushBadgeFixed.Color;
                    break;
                case "OPEN":
                default:
                    btnStatusToggle.ForeColor = p.StatusOpenText;
                    btnStatusToggle.FlatAppearance.BorderColor = p.StatusOpenText;
                    btnStatusToggle.BackColor = isDark ? Color.FromArgb(18, 40, 48) : p.BrushBadgeOpen.Color;
                    break;
            }
        }

        private void UpdatePriorityButtonUI(string priority)
        {
            var p = CurrentPalette;
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            btnPriorityToggle.FlatStyle = FlatStyle.Flat;
            btnPriorityToggle.FlatAppearance.BorderSize = 1;

            switch (priority)
            {
                case "HIGH":
                    btnPriorityToggle.Text = "🔥 긴급 ▼";
                    btnPriorityToggle.ForeColor = p.HighText;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.HighText;
                    btnPriorityToggle.BackColor = isDark ? Color.FromArgb(51, 24, 28) : p.BrushRowHigh.Color;
                    break;
                case "LOW":
                    btnPriorityToggle.Text = "낮음 ▼";
                    btnPriorityToggle.ForeColor = p.TextMuted;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.ButtonBorder;
                    btnPriorityToggle.BackColor = p.ButtonBg;
                    break;
                case "NORMAL":
                default:
                    btnPriorityToggle.Text = "보통 ▼";
                    btnPriorityToggle.ForeColor = p.Accent;
                    btnPriorityToggle.FlatAppearance.BorderColor = p.Accent;
                    btnPriorityToggle.BackColor = isDark ? Color.FromArgb(24, 40, 56) : p.BrushBadgeOpen.Color;
                    break;
            }
        }

        // --- 인라인 텍스트 및 속성 편집 동기화 ---

        private void txtDetail_TextChanged(object sender, EventArgs e)
        {
            if (_isBinding || _selectedEntry == null) return;

            _selectedEntry.Title = txtTitle.Text;
            _selectedEntry.Tags = txtTags.Text;
            _selectedEntry.Content = txtContent.Text;
            _selectedEntry.Memo = txtMemo.Text;
            _selectedEntry.Touch();
            ShowAutoSavingStatus();

            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void dtpDate_ValueChanged(object sender, EventArgs e)
        {
            if (_isBinding || _selectedEntry == null) return;
            _selectedEntry.Date = dtpDate.Value;
            _selectedEntry.Touch();
            ShowAutoSavingStatus();
            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void btnStatusToggle_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;
            _menuStatus.Show(btnStatusToggle, 0, btnStatusToggle.Height);
        }

        private void SetEntryStatus(string newStatus)
        {
            if (_selectedEntry == null) return;

            _selectedEntry.Status = newStatus;
            _selectedEntry.Touch();
            ShowAutoSavingStatus();
            UpdateStatusButtonUI(newStatus);

            OlvWorkLog.RefreshObject(_selectedEntry);
            UpdateStatsHud();
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void btnPriorityToggle_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;
            _menuPriority.Show(btnPriorityToggle, 0, btnPriorityToggle.Height);
        }

        private void SetEntryPriority(string newPriority)
        {
            if (_selectedEntry == null) return;

            _selectedEntry.Priority = newPriority;
            _selectedEntry.Touch();
            ShowAutoSavingStatus();
            UpdatePriorityButtonUI(newPriority);

            OlvWorkLog.RefreshObject(_selectedEntry);
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void lblDetailNo_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null || _txtEditNo == null) return;
            _txtEditNo.Text = _selectedEntry.No.ToString();
            _txtEditNo.Visible = true;
            _txtEditNo.BringToFront();
            _txtEditNo.Focus();
            _txtEditNo.SelectAll();
        }

        private void CancelEditEntryNo()
        {
            if (_txtEditNo == null || !_txtEditNo.Visible) return;
            _cancelingEditNo = true;
            try
            {
                _txtEditNo.Visible = false;
                lblDetailNo.Invalidate();
            }
            finally
            {
                _cancelingEditNo = false;
            }
        }

        private void CommitEditEntryNo()
        {
            if (_cancelingEditNo || _txtEditNo == null || !_txtEditNo.Visible) return;
            string raw = _txtEditNo.Text.Trim();
            _txtEditNo.Visible = false;

            if (_selectedEntry == null) return;
            if (!int.TryParse(raw, out int newNo) || newNo <= 0)
            {
                lblDetailNo.Invalidate();
                return;
            }
            if (newNo == _selectedEntry.No)
            {
                lblDetailNo.Invalidate();
                return;
            }

            // 중복 번호 방지 (선택 유지 및 검색 정합성 보호)
            if (_items.Any(x => x != _selectedEntry && x.No == newNo))
            {
                MessageBox.Show($"이미 #{newNo} 번호를 사용 중인 업무가 있습니다.\r\n다른 번호를 입력해주세요.",
                    "번호 중복", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                lblDetailNo.Invalidate();
                return;
            }

            _selectedEntry.No = newNo;
            _selectedEntry.Touch();
            lblDetailNo.Text = $"#{newNo}";
            lblDetailNo.Invalidate();
            OlvWorkLog.RefreshObject(_selectedEntry);
            SaveData();
        }

        private void ShowAutoSavingStatus()
        {
            lblLastUpdated.Text = "● 저장 중...";
            lblLastUpdated.ForeColor = CurrentPalette.StatusIngText;
        }

        private void ShowAutoSaveFailedStatus()
        {
            lblLastUpdated.Text = "⚠ 저장 실패";
            lblLastUpdated.ForeColor = CurrentPalette.HighText;
            _toolTip.SetToolTip(lblLastUpdated, "파일 잠금 또는 디스크 오류로 저장에 실패했습니다. (Ctrl+S로 재시도)");
        }

        private void UpdateLastUpdatedText(DateTime dt)
        {
            lblLastUpdated.Text = $"✓ 자동 저장됨 ({dt:MM-dd HH:mm})";
            lblLastUpdated.ForeColor = CurrentPalette.TextMuted;
            _toolTip.SetToolTip(lblLastUpdated, $"마지막 자동 저장: {dt:yyyy-MM-dd HH:mm:ss} (Ctrl+S 즉시 저장)");
        }

        private void btnSaveEntry_Click(object sender, EventArgs e)
        {
            if (SaveData())
            {
                MessageBox.Show("업무 로그가 안전하게 저장되었습니다.", "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show("업무 로그 저장에 실패했습니다.\r\n파일이 다른 프로그램에서 열려 있거나 디스크 쓰기 권한이 부족할 수 있습니다.",
                    "저장 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDeleteEntry_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null) return;

            var res = MessageBox.Show($"정말 [#{_selectedEntry.No} - {_selectedEntry.Title}] 항목을 삭제하시겠습니까?\n첨부된 스크린샷 이미지도 함께 정리됩니다.",
                "업무 삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            // 연결된 이미지 삭제
            if (_selectedEntry.ImagePaths != null && _selectedEntry.ImagePaths.Count > 0)
            {
                _repo.DeleteImages(_selectedEntry.ImagePaths);
            }

            _items.Remove(_selectedEntry);
            OlvWorkLog.RemoveObject(_selectedEntry);
            SaveData();
            UpdateStatsHud();

            if (OlvWorkLog.GetItemCount() > 0)
            {
                var next = OlvWorkLog.GetModelObject(0) as WorkLogEntry;
                OlvWorkLog.SelectObject(next);
                if (next != null) BindDetailView(next);
                else ClearDetailView();
            }
            else
            {
                ClearDetailView();
            }
        }

        private void btnAddNew_Click(object sender, EventArgs e)
        {
            // 새 업무 등록 시 현재 필터로 인해 새로 생성된 항목이 목록에서 가려지는 현상 원천 방지
            if (_quickFilter != "ALL")
            {
                _quickFilter = "ALL";
                UpdateQuickFilterButtonsUI();
            }
            if (!string.IsNullOrEmpty(txtSearch.Text))
            {
                txtSearch.Text = "";
            }

            var newEntry = _service.CreateNewEntry(_items);
            _items.Add(newEntry);
            SaveData();
            UpdateStatsHud();
            ApplyFilter();

            int newIdx = OlvWorkLog.IndexOf(newEntry);
            if (newIdx >= 0)
            {
                OlvWorkLog.SelectedIndex = newIdx;
            }
            else
            {
                OlvWorkLog.SelectObject(newEntry);
            }
            OlvWorkLog.EnsureModelVisible(newEntry);
            BindDetailView(newEntry);
            txtTitle.Focus();
            txtTitle.SelectAll();
        }

        // --- 스크린샷 & 고화질 딥 줌 뷰어 시스템 ---

        private void BuildThumbnailStrip()
        {
            // 기존 썸네일 컨트롤 안전 정리
            foreach (Control c in flowThumbnails.Controls)
            {
                if (c is Button btn && btn.Image != null)
                {
                    btn.Image.Dispose();
                }
                c.Dispose();
            }
            flowThumbnails.Controls.Clear();

            if (_selectedEntry == null || _selectedEntry.ImagePaths == null || _selectedEntry.ImagePaths.Count == 0)
            {
                lblImageTitle.Text = "📸 캡처 (0장)";
                _currentViewerImage?.Dispose();
                _currentViewerImage = null;
                zoomViewer.ClearImage();
                _currentImageIndex = -1;
                flowThumbnails.Visible = false;
                return;
            }

            int count = _selectedEntry.ImagePaths.Count;
            lblImageTitle.Text = $"📸 캡처 ({count}장)";
            flowThumbnails.Visible = (count > 1); // 1장 이하일 때는 하단 바 숨겨서 세로 높이 극대화


            for (int i = 0; i < count; i++)
            {
                int idx = i;
                string fileName = _selectedEntry.ImagePaths[i];
                string fullPath = _repo.GetFullImagePath(fileName);

                var p = CurrentPalette;
                var btnThumb = new Button
                {
                    Size = new Size(56, 40),
                    Margin = new Padding(2, 3, 5, 3),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = p.ButtonBg,
                    Cursor = Cursors.Hand,
                    Text = "",
                    ImageAlign = ContentAlignment.MiddleCenter
                };
                btnThumb.FlatAppearance.BorderSize = (i == 0) ? 2 : 1;
                btnThumb.FlatAppearance.BorderColor = (i == 0) ? p.Accent : p.ButtonBorder;

                if (File.Exists(fullPath))
                {
                    try
                    {
                        btnThumb.Image = WorkLogRepository.LoadValidatedThumbnail(fullPath, 52, 36);
                    }
                    catch (InvalidOperationException ex)
                    {
                        LogMessage($"[WorkLog] 썸네일 상한 초과 차단 '{fullPath}': {ex.Message}", Level.Warning);
                        btnThumb.Text = $"#{i + 1}";
                        btnThumb.ForeColor = p.HighText;
                        _toolTip.SetToolTip(btnThumb, ex.Message);
                    }
                    catch
                    {
                        btnThumb.Text = $"#{i + 1}";
                        btnThumb.ForeColor = p.TextSecondary;
                    }
                }
                else
                {
                    btnThumb.Text = $"#{i + 1}";
                    btnThumb.ForeColor = p.TextMuted;
                }

                btnThumb.Click += (s, e) => LoadImageToViewer(idx);
                flowThumbnails.Controls.Add(btnThumb);
            }

            // 기본으로 첫 번째 이미지 로드
            LoadImageToViewer(0);
        }

        private void LoadImageToViewer(int index)
        {
            if (_selectedEntry == null || _selectedEntry.ImagePaths == null || index < 0 || index >= _selectedEntry.ImagePaths.Count)
            {
                _currentViewerImage?.Dispose();
                _currentViewerImage = null;
                zoomViewer.ClearImage();
                _currentImageIndex = -1;
                return;
            }

            _currentImageIndex = index;
            string fileName = _selectedEntry.ImagePaths[index];
            string fullPath = _repo.GetFullImagePath(fileName);

            if (File.Exists(fullPath))
            {
                try
                {
                    _currentViewerImage?.Dispose();
                    _currentViewerImage = null;
                    // 파일 크기·픽셀 상한 검증 후 독립 Bitmap 생성 (파일 락 및 GDI 누수 방지)
                    _currentViewerImage = WorkLogRepository.LoadValidatedBitmap(fullPath);
                    zoomViewer.SetImage(_currentViewerImage, fullPath, autoFit: true);
                }
                catch (InvalidOperationException ex)
                {
                    _currentViewerImage = null;
                    zoomViewer.ClearImage();
                    LogMessage($"[WorkLog] 뷰어 이미지 상한 초과 차단 '{fullPath}': {ex.Message}", Level.Warning);
                    ToastNotification.Show($"{Path.GetFileName(fullPath)}: {ex.Message}", "이미지 크기 제한", ToastIcon.Warning);
                }
                catch (Exception ex)
                {
                    _currentViewerImage = null;
                    zoomViewer.ClearImage();
                    LogException(ex, Level.Error);
                }
            }
            else
            {
                zoomViewer.ClearImage();
            }

            // 썸네일 버튼 하이라이트 갱신 (테마 연동 2px Accent 테두리)
            var p = CurrentPalette;
            for (int i = 0; i < flowThumbnails.Controls.Count; i++)
            {
                if (flowThumbnails.Controls[i] is Button btn)
                {
                    btn.BackColor = p.ButtonBg;
                    btn.FlatAppearance.BorderSize = (i == index) ? 2 : 1;
                    btn.FlatAppearance.BorderColor = (i == index) ? p.Accent : p.ButtonBorder;
                }
            }
        }

        private async void PasteClipboardImage()
        {
            if (_selectedEntry == null)
            {
                MessageBox.Show("스크린샷을 첨부할 업무 항목을 먼저 선택해주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if ((DateTime.Now - _lastPasteTime).TotalMilliseconds < 800) return;
            _lastPasteTime = DateTime.Now;

            if (!Clipboard.ContainsImage() && !Clipboard.ContainsFileDropList())
            {
                MessageBox.Show("클립보드에 이미지가 없습니다.\r\n화면 캡처(Win+Shift+S 등) 또는 이미지 파일 복사(Ctrl+C) 후 다시 붙여넣어 주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Image clipImg = null;
                string blockedMessage = null;

                if (Clipboard.ContainsImage())
                {
                    clipImg = Clipboard.GetImage();
                    if (clipImg != null)
                    {
                        try
                        {
                            WorkLogRepository.ValidateImageDimensions(clipImg);
                        }
                        catch
                        {
                            clipImg.Dispose();
                            throw;
                        }
                    }
                }
                else if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList();
                    foreach (string f in files)
                    {
                        string ext = Path.GetExtension(f)?.ToLower();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                        {
                            try
                            {
                                clipImg = WorkLogRepository.LoadValidatedBitmap(f);
                                break;
                            }
                            catch (InvalidOperationException ex)
                            {
                                LogMessage($"[WorkLog] 클립보드 파일 상한 초과 차단 '{f}': {ex.Message}", Level.Warning);
                                if (blockedMessage == null)
                                    blockedMessage = $"{Path.GetFileName(f)}: {ex.Message}";
                            }
                            catch (Exception ex)
                            {
                                LogException(ex, Level.Error);
                            }
                        }
                    }
                }

                if (clipImg == null)
                {
                    if (blockedMessage != null)
                        MessageBox.Show(blockedMessage, "이미지 크기 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Bitmap safeBmp = new Bitmap(clipImg);
                clipImg.Dispose();

                int nextIndex = _selectedEntry.ImagePaths.Count + 1;
                string fileName = await _repo.SaveImageAsync(safeBmp, _selectedEntry.No, nextIndex);
                safeBmp.Dispose();

                if (fileName != null)
                {
                    _selectedEntry.ImagePaths.Add(fileName);
                    _selectedEntry.Touch();

                    OlvWorkLog.RefreshObject(_selectedEntry);
                    BuildThumbnailStrip();
                    // 방금 추가된 마지막 이미지로 전환
                    LoadImageToViewer(_selectedEntry.ImagePaths.Count - 1);
                    SaveData();
                }
            }
            catch (InvalidOperationException ex)
            {
                LogMessage($"[WorkLog] 클립보드 이미지 상한 초과 차단: {ex.Message}", Level.Warning);
                MessageBox.Show(ex.Message, "이미지 크기 제한", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error);
                MessageBox.Show("이미지 저장 중 오류가 발생했습니다: " + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnToggleText_Click(object sender, EventArgs e)
        {
            var p = CurrentPalette;
            splitDetail.Panel1Collapsed = !splitDetail.Panel1Collapsed;
            btnToggleText.Text = splitDetail.Panel1Collapsed ? "▼ 본문 펼치기" : "▲ 본문 접기";
            btnToggleText.ForeColor = splitDetail.Panel1Collapsed ? p.StatusIngText : p.Accent;
        }

        private void btnPasteImage_Click(object sender, EventArgs e) => PasteClipboardImage();

        private void btnActualSize_Click(object sender, EventArgs e) => zoomViewer.ZoomToActualSize();

        private void btnFitScreen_Click(object sender, EventArgs e) => zoomViewer.FitToScreen();

        private void btnPopout_Click(object sender, EventArgs e)
        {
            if (_currentViewerImage == null || zoomViewer.CurrentImage == null)
            {
                MessageBox.Show("팝아웃할 스크린샷이 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string title = _selectedEntry != null ? $"[#{_selectedEntry.No}] {_selectedEntry.Title}" : "";
            var popup = new WorkLogImagePopupForm(_currentViewerImage, zoomViewer.CurrentFilePath, title);
            popup.Show(this);
        }

        private void btnCopyImage_Click(object sender, EventArgs e) => zoomViewer.CopyToClipboard();

        private void btnOpenExternal_Click(object sender, EventArgs e) => zoomViewer.OpenInExternalViewer();

        private void btnDeleteImage_Click(object sender, EventArgs e)
        {
            if (_selectedEntry == null || _currentImageIndex < 0 || _currentImageIndex >= _selectedEntry.ImagePaths.Count)
                return;

            string fileName = _selectedEntry.ImagePaths[_currentImageIndex];
            var res = MessageBox.Show($"현재 스크린샷 ({fileName})을 삭제하시겠습니까?", "스크린샷 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            _repo.DeleteImages(new List<string> { fileName });
            _selectedEntry.ImagePaths.RemoveAt(_currentImageIndex);
            _selectedEntry.Touch();

            OlvWorkLog.RefreshObject(_selectedEntry);
            BuildThumbnailStrip();
            SaveData();
        }

        // --- 1-Click 일일 업무 보고서 생성기 ---

        private void btnDailyReport_Click(object sender, EventArgs e)
        {
            string report = _service.GenerateDailyReport(_items);
            Clipboard.SetText(report);
            MessageBox.Show("오늘의 일일 업무 보고서가 클립보드에 복사되었습니다!\r\n\r\n메신저(Slack, Teams, 잔디)나 메일에 바로 [Ctrl+V] 하세요.",
                "보고서 복사 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
