using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    internal class Util_ImageLoader
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".bmp"
        };

        private static readonly HashSet<FlowLayoutPanel> _boundPanels = new HashSet<FlowLayoutPanel>();

        /// <summary>
        /// FlowLayoutPanel에 탐색기 이미지 드래그 앤 드롭 추가 기능을 1회 바인딩합니다.
        /// </summary>
        public static void BindPanelDropSupport(FlowLayoutPanel panel)
        {
            if (panel == null || _boundPanels.Contains(panel)) return;
            _boundPanels.Add(panel);

            panel.AllowDrop = true;
            panel.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Any(f => SupportedExtensions.Contains(Path.GetExtension(f) ?? "")))
                    {
                        e.Effect = DragDropEffects.Copy;
                        return;
                    }
                }
                else if (e.Data.GetDataPresent(typeof(PictureBox)))
                {
                    e.Effect = DragDropEffects.Move;
                    return;
                }
                e.Effect = DragDropEffects.None;
            };

            panel.DragDrop += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;

                string folderPath = Util.GetMetaPath("ReferenceImages");
                if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

                int added = 0;
                foreach (string src in files)
                {
                    string ext = Path.GetExtension(src) ?? "";
                    if (!SupportedExtensions.Contains(ext) || !File.Exists(src)) continue;

                    try
                    {
                        string destName = Path.GetFileName(src);
                        string destPath = Path.Combine(folderPath, destName);
                        if (File.Exists(destPath))
                        {
                            string baseName = Path.GetFileNameWithoutExtension(destName);
                            destPath = Path.Combine(folderPath, $"{baseName}_{DateTime.Now:yyyyMMdd_HHmmssfff}{ext}");
                        }
                        File.Copy(src, destPath, false);
                        added++;
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[ReferenceImages] 파일 복사 실패: {ex.Message}", Level.Error);
                    }
                }

                if (added > 0)
                {
                    LoadReferenceImages(panel);
                    SaveImageOrder(panel);
                    ToastNotification.Show($"참고 이미지 {added}장이 추가되었습니다.", "이미지 추가", ToastIcon.Success, 2500);
                }
            };
        }

        // ReferenceImages 폴더에서 참고 이미지 로드 (독립 Bitmap 복사본 사용 → 파일 락 0%, GDI 누수 0%)
        public static void LoadReferenceImages(FlowLayoutPanel panel)
        {
            if (panel == null || panel.IsDisposed) return;

            BindPanelDropSupport(panel);

            string folderPath = Util.GetMetaPath("ReferenceImages");
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            panel.SuspendLayout();
            try
            {
                // 1. 기존 PictureBox, 이미지, 컨텍스트 메뉴 안전 해제
                foreach (Control control in panel.Controls)
                {
                    if (control is PictureBox pb)
                    {
                        pb.Image?.Dispose();
                        pb.Image = null;
                        pb.ContextMenuStrip?.Dispose();
                        pb.ContextMenuStrip = null;
                    }
                    control.Dispose();
                }
                panel.Controls.Clear();

                // 2. 이미지 파일 수집
                List<string> currentImageFiles = Directory.GetFiles(folderPath, "*.*")
                    .Where(file => SupportedExtensions.Contains(Path.GetExtension(file) ?? ""))
                    .ToList();

                // 3. 저장된 정렬 순서 병합
                List<string> savedOrderList = LoadImageOrder(folderPath);
                List<string> finalImageFiles;

                if (savedOrderList != null && savedOrderList.Count > 0)
                {
                    var savedFileNames = new HashSet<string>(savedOrderList.Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase);
                    finalImageFiles = savedOrderList.Where(File.Exists).ToList();
                    var newFiles = currentImageFiles.Where(path => !savedFileNames.Contains(Path.GetFileName(path)));
                    finalImageFiles.AddRange(newFiles);
                }
                else
                {
                    finalImageFiles = currentImageFiles.OrderBy(Path.GetFileName).ToList();
                }

                // 4. 패널에 즉시 추가 (타이머 난립 제거)
                foreach (string imgPath in finalImageFiles)
                {
                    AddPictureBox(panel, imgPath);
                }
            }
            finally
            {
                panel.ResumeLayout(true);
            }
        }

        public static void EnsureReferenceImagesFolderExists()
        {
            string folderPath = Util.GetMetaPath("ReferenceImages");
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
                LogMessage($"'{folderPath}' 폴더가 생성되었습니다.", Level.Info);
            }
        }

        public static void OpenReferenceImagesFolder()
        {
            string folderPath = Util.GetMetaPath("ReferenceImages");
            if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);
            Process.Start("explorer.exe", folderPath);
        }

        private static Bitmap LoadDetachedBitmap(string imgPath)
        {
            byte[] bytes = File.ReadAllBytes(imgPath);
            using (var ms = new MemoryStream(bytes))
            using (var orig = Image.FromStream(ms))
            {
                return new Bitmap(orig);
            }
        }

        private static void AddPictureBox(FlowLayoutPanel panel, string imgPath)
        {
            Bitmap img;
            try
            {
                img = LoadDetachedBitmap(imgPath);
            }
            catch (Exception ex)
            {
                LogMessage($"Failed to load image from '{imgPath}'. Error: {ex.Message}", Level.Error);
                return;
            }

            PictureBox pic = new PictureBox
            {
                Image = img,
                Tag = imgPath,
                Size = new Size(100, 100),
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(5),
                Cursor = Cursors.Hand,
                AllowDrop = true
            };

            HandleDragAndDrop(pic, panel);

            // 더블 클릭 시 크게 보기
            pic.DoubleClick += (s, e) => ShowImagePreview(imgPath);

            // 우클릭 컨텍스트 메뉴 (크게 보기 / 삭제 / 폴더 열기)
            var cms = new ContextMenuStrip { ShowImageMargin = false };
            var itemView = new ToolStripMenuItem("크게 보기");
            itemView.Click += (s, e) => ShowImagePreview(imgPath);

            var itemOpenFolder = new ToolStripMenuItem("폴더 열기");
            itemOpenFolder.Click += (s, e) => OpenReferenceImagesFolder();

            var itemDelete = new ToolStripMenuItem("이미지 삭제") { ForeColor = Color.IndianRed };
            itemDelete.Click += (s, e) =>
            {
                var confirm = MessageBox.Show(
                    $"'{Path.GetFileName(imgPath)}' 이미지를 삭제하시겠습니까?",
                    "이미지 삭제 확인",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                try
                {
                    if (File.Exists(imgPath)) File.Delete(imgPath);
                    LoadReferenceImages(panel);
                    SaveImageOrder(panel);
                }
                catch (Exception ex)
                {
                    LogMessage($"[ReferenceImages] 이미지 삭제 실패: {ex.Message}", Level.Error);
                    ToastNotification.Show("이미지 삭제 중 오류가 발생했습니다.", "삭제 실패", ToastIcon.Error);
                }
            };

            cms.Items.Add(itemView);
            cms.Items.Add(itemOpenFolder);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(itemDelete);
            pic.ContextMenuStrip = cms;

            panel.Controls.Add(pic);
        }

        private static void HandleDragAndDrop(PictureBox pic, FlowLayoutPanel panel)
        {
            Point dragStart = Point.Empty;

            pic.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    dragStart = e.Location;
            };

            pic.MouseMove += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && dragStart != Point.Empty)
                {
                    if (Math.Abs(e.X - dragStart.X) > 6 || Math.Abs(e.Y - dragStart.Y) > 6)
                    {
                        dragStart = Point.Empty;
                        pic.DoDragDrop(pic, DragDropEffects.Move);
                    }
                }
            };

            pic.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(typeof(PictureBox)))
                    e.Effect = DragDropEffects.Move;
            };

            pic.DragDrop += (s, e) =>
            {
                PictureBox source = e.Data.GetData(typeof(PictureBox)) as PictureBox;
                PictureBox target = (PictureBox)s;

                if (source != null && target != null && source != target)
                {
                    int targetIndex = panel.Controls.GetChildIndex(target);
                    panel.Controls.Remove(source);
                    panel.Controls.Add(source);
                    panel.Controls.SetChildIndex(source, targetIndex);
                    SaveImageOrder(panel);
                }
            };
        }

        // 안전한 미리보기 (독립 Bitmap + using 100% Dispose + ESC 닫기)
        private static void ShowImagePreview(string imgPath)
        {
            if (!File.Exists(imgPath))
            {
                ToastNotification.Show("원본 이미지 파일을 찾을 수 없습니다.", "미리보기 오류", ToastIcon.Warning);
                return;
            }

            Bitmap previewBmp;
            try
            {
                previewBmp = LoadDetachedBitmap(imgPath);
            }
            catch (Exception ex)
            {
                LogMessage($"[ReferenceImages] 미리보기 로드 실패: {ex.Message}", Level.Error);
                return;
            }

            using (previewBmp)
            using (Form preview = new Form
            {
                Text = Path.GetFileName(imgPath),
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(720, 640),
                BackColor = ThemeManager.IsDarkBased(ThemeManager.ActiveMode) ? Color.FromArgb(24, 26, 30) : Color.White,
                KeyPreview = true
            })
            using (PictureBox previewPic = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = previewBmp
            })
            {
                preview.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) preview.Close(); };
                preview.Controls.Add(previewPic);
                preview.ShowDialog();
            }
        }

        public static List<string> LoadImageOrder(string imageFolder)
        {
            string orderPath = Util.GetMetaPath("image_order.dat");
            if (!File.Exists(orderPath)) return null;

            return File.ReadAllLines(orderPath)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(fileName => Path.Combine(imageFolder, fileName))
                .Where(File.Exists)
                .ToList();
        }

        public static void SaveImageOrder(FlowLayoutPanel panel)
        {
            string orderPath = Util.GetMetaPath("image_order.dat");
            string orderDir = Path.GetDirectoryName(orderPath);
            if (!Directory.Exists(orderDir)) Directory.CreateDirectory(orderDir);

            var fileNames = panel.Controls.OfType<PictureBox>()
                .Select(pb => Path.GetFileName(pb.Tag as string))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            File.WriteAllLines(orderPath, fileNames);
        }
    }
}
