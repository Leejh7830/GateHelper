using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public class ShortcutItem
    {
        public string DisplayName { get; set; }
        public string AbsolutePath { get; set; }
    }

    /// <summary>
    /// 파일 및 폴더 드래그 앤 드롭 바로가기 매니저 (제로 리소스 준수: 상시 타이머 제거, 정적 Font 캐시, IDisposable 100% 해제, 7종 테마 연동)
    /// </summary>
    public class ShortcutManager : IDisposable
    {
        private static readonly Font FontNormal = new Font("맑은 고딕", 8.5f, FontStyle.Regular);
        private static readonly Font FontSmall = new Font("맑은 고딕", 7.5f, FontStyle.Regular);
        private const string EmptyFavHintText = "자주 쓰는 파일·폴더를\r\n여기에 드래그하여\r\n등록하세요.\r\n\r\n(우클릭: 이름변경·삭제)";

        private readonly string _shortcutPath;
        private readonly ToolTip _sharedToolTip;
        private List<ShortcutItem> _shortcutItems = new List<ShortcutItem>();
        private FlowLayoutPanel _targetPanel;
        private readonly Dictionary<ShortcutItem, Button> _buttonMapping = new Dictionary<ShortcutItem, Button>();
        private Color _originalPanelColor;
        private bool _disposed = false;

        public ShortcutManager()
        {
            _shortcutPath = Util.GetMetaPath("Shortcuts.json");
            _sharedToolTip = new ToolTip { InitialDelay = 450 };
            ThemeManager.ActiveModeChanged += OnThemeModeChanged;
        }

        private static bool PathExists(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            return File.Exists(path) || Directory.Exists(path);
        }

        public void BindPanel(FlowLayoutPanel panel)
        {
            _targetPanel = panel;
            _targetPanel.AllowDrop = true;
            _targetPanel.WrapContents = true;
            _targetPanel.AutoScroll = true;

            _originalPanelColor = _targetPanel.BackColor;

            _targetPanel.DragEnter += Panel_DragEnter;
            _targetPanel.DragLeave += Panel_DragLeave;
            _targetPanel.DragDrop += Panel_DragDrop;
            _targetPanel.Paint += Panel_Paint;
            _targetPanel.ControlAdded += (s, ev) => _targetPanel?.Invalidate();
            _targetPanel.ControlRemoved += (s, ev) => _targetPanel?.Invalidate();
            _targetPanel.Resize += (s, ev) =>
            {
                if (_targetPanel != null && !_targetPanel.IsDisposed && _targetPanel.Controls.Count == 0)
                    _targetPanel.Invalidate();
            };
            _targetPanel.VisibleChanged += (s, ev) =>
            {
                if (_targetPanel != null && !_targetPanel.IsDisposed && _targetPanel.Visible)
                {
                    CheckFileIntegrity();
                }
            };

            if (_targetPanel.IsHandleCreated)
                InitializeShortcuts();
            else
                _targetPanel.HandleCreated += (s, ev) => InitializeShortcuts();
        }

        private void OnThemeModeChanged(AppThemeMode mode)
        {
            if (_disposed || _targetPanel == null || _targetPanel.IsDisposed) return;
            if (_targetPanel.InvokeRequired)
            {
                try { _targetPanel.BeginInvoke(new Action<AppThemeMode>(OnThemeModeChanged), mode); } catch { }
                return;
            }
            CheckFileIntegrity();
            _targetPanel.Invalidate();
        }

        private void Panel_Paint(object sender, PaintEventArgs e)
        {
            if (_targetPanel == null || _targetPanel.IsDisposed || _targetPanel.Controls.Count > 0) return;

            Color hintColor = ThemeManager.IsDarkBased(ThemeManager.ActiveMode)
                ? Color.FromArgb(148, 156, 168)
                : Color.FromArgb(120, 128, 140);
            const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            int availW = Math.Max(20, _targetPanel.ClientSize.Width - 20);
            Size textSize = TextRenderer.MeasureText(e.Graphics, EmptyFavHintText, FontNormal, new Size(availW, int.MaxValue), flags);
            int y = Math.Max(8, (_targetPanel.ClientSize.Height - textSize.Height) / 2);
            Rectangle drawRect = new Rectangle(10, y, availW, textSize.Height + 4);
            TextRenderer.DrawText(e.Graphics, EmptyFavHintText, FontNormal, drawRect, hintColor, flags);
        }

        private void InitializeShortcuts()
        {
            LoadData();
            ClearButtons();

            foreach (var item in _shortcutItems)
            {
                RenderButton(item);
            }

            CheckFileIntegrity();
            _targetPanel.Invalidate();
        }

        private void ClearButtons()
        {
            if (_targetPanel == null || _targetPanel.IsDisposed) return;
            foreach (var btn in _buttonMapping.Values)
            {
                if (btn != null && !btn.IsDisposed)
                {
                    btn.Image?.Dispose();
                    btn.Image = null;
                    btn.ContextMenuStrip?.Dispose();
                    btn.ContextMenuStrip = null;
                    btn.Dispose();
                }
            }
            _buttonMapping.Clear();
            _targetPanel.Controls.Clear();
        }

        private void LoadData()
        {
            try
            {
                if (!File.Exists(_shortcutPath)) return;
                string json = File.ReadAllText(_shortcutPath);
                _shortcutItems = JsonConvert.DeserializeObject<List<ShortcutItem>>(json) ?? new List<ShortcutItem>();
            }
            catch (Exception ex)
            {
                LogMessage($"[ShortcutManager] 로드 실패: {ex.Message}", Level.Error);
            }
        }

        private void SaveData()
        {
            try
            {
                string dir = Path.GetDirectoryName(_shortcutPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string json = JsonConvert.SerializeObject(_shortcutItems, Formatting.Indented);
                File.WriteAllText(_shortcutPath, json);
            }
            catch (Exception ex)
            {
                LogMessage($"[ShortcutManager] 저장 실패: {ex.Message}", Level.Error);
            }
        }

        private void CheckFileIntegrity()
        {
            if (_disposed || _targetPanel == null || _targetPanel.IsDisposed) return;

            foreach (var kvp in _buttonMapping)
            {
                ShortcutItem item = kvp.Key;
                Button btn = kvp.Value;
                if (btn == null || btn.IsDisposed) continue;

                bool exists = PathExists(item.AbsolutePath);
                UpdateButtonIntegrityUI(btn, exists);
            }
        }

        private static (Color BackColor, Color ForeColor, Color BorderColor) GetButtonColors(bool exists)
        {
            AppThemeMode mode = ThemeManager.ActiveMode;
            switch (mode)
            {
                case AppThemeMode.Nord:
                    return exists
                        ? (Color.FromArgb(59, 66, 82), Color.FromArgb(236, 239, 244), Color.FromArgb(76, 86, 106))
                        : (Color.FromArgb(46, 52, 64), Color.FromArgb(140, 150, 165), Color.FromArgb(65, 72, 86));
                case AppThemeMode.Forest:
                    return exists
                        ? (Color.FromArgb(27, 54, 42), Color.FromArgb(232, 245, 238), Color.FromArgb(45, 92, 70))
                        : (Color.FromArgb(19, 40, 31), Color.FromArgb(135, 165, 148), Color.FromArgb(35, 65, 50));
                case AppThemeMode.Amber:
                    return exists
                        ? (Color.FromArgb(54, 44, 37), Color.FromArgb(245, 239, 230), Color.FromArgb(87, 69, 55))
                        : (Color.FromArgb(38, 31, 26), Color.FromArgb(165, 150, 136), Color.FromArgb(64, 52, 42));
                case AppThemeMode.Cyan:
                    return exists
                        ? (Color.FromArgb(18, 34, 52), Color.FromArgb(224, 242, 254), Color.FromArgb(56, 189, 248))
                        : (Color.FromArgb(12, 22, 36), Color.FromArgb(130, 165, 195), Color.FromArgb(30, 62, 88));
                case AppThemeMode.Violet:
                    return exists
                        ? (Color.FromArgb(28, 22, 54), Color.FromArgb(237, 233, 254), Color.FromArgb(167, 139, 250))
                        : (Color.FromArgb(18, 14, 36), Color.FromArgb(156, 144, 194), Color.FromArgb(52, 40, 94));
                case AppThemeMode.Emerald:
                    return exists
                        ? (Color.FromArgb(15, 38, 34), Color.FromArgb(209, 250, 229), Color.FromArgb(52, 211, 153))
                        : (Color.FromArgb(10, 24, 22), Color.FromArgb(124, 174, 158), Color.FromArgb(26, 68, 58));
                case AppThemeMode.RetroPaper:
                    return exists
                        ? (Color.FromArgb(247, 246, 241), Color.FromArgb(31, 36, 48), Color.FromArgb(196, 190, 174))
                        : (Color.FromArgb(234, 231, 222), Color.FromArgb(145, 140, 128), Color.FromArgb(208, 203, 190));
                case AppThemeMode.Sage:
                    return exists
                        ? (Color.FromArgb(248, 252, 250), Color.FromArgb(26, 40, 35), Color.FromArgb(186, 208, 198))
                        : (Color.FromArgb(234, 242, 238), Color.FromArgb(132, 152, 144), Color.FromArgb(202, 220, 212));
                case AppThemeMode.Light:
                    return exists
                        ? (Color.FromArgb(242, 245, 249), Color.FromArgb(24, 32, 44), Color.FromArgb(206, 214, 226))
                        : (Color.FromArgb(246, 247, 250), Color.FromArgb(150, 158, 170), Color.FromArgb(222, 228, 236));
                case AppThemeMode.Dark:
                default:
                    return exists
                        ? (Color.FromArgb(50, 50, 54), Color.White, Color.FromArgb(72, 74, 82))
                        : (Color.FromArgb(36, 36, 39), Color.FromArgb(155, 155, 160), Color.FromArgb(55, 55, 60));
            }
        }

        private static Font GetTargetFont(string text)
        {
            return (!string.IsNullOrEmpty(text) && text.Length > 5) ? FontSmall : FontNormal;
        }

        private void UpdateButtonIntegrityUI(Button btn, bool exists)
        {
            var colors = GetButtonColors(exists);
            btn.BackColor = colors.BackColor;
            btn.ForeColor = colors.ForeColor;
            btn.FlatAppearance.BorderColor = colors.BorderColor;
            btn.FlatAppearance.BorderSize = 1;

            Font targetFont = GetTargetFont(btn.Text);
            if (!ReferenceEquals(btn.Font, targetFont))
            {
                btn.Font = targetFont;
            }
        }

        private static string GetResolvedPath(string path)
        {
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                object shell = null;
                object shortcut = null;
                try
                {
                    Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                    if (shellType == null) return path;
                    shell = Activator.CreateInstance(shellType);
                    shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { path });
                    string targetPath = (string)shortcut.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, shortcut, null);
                    return string.IsNullOrWhiteSpace(targetPath) ? path : targetPath;
                }
                catch
                {
                    return path;
                }
                finally
                {
                    if (shortcut != null) try { Marshal.ReleaseComObject(shortcut); } catch { }
                    if (shell != null) try { Marshal.ReleaseComObject(shell); } catch { }
                }
            }
            return path;
        }

        private void Panel_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                _originalPanelColor = _targetPanel.BackColor;
                _targetPanel.BackColor = ThemeManager.IsDarkBased(ThemeManager.ActiveMode)
                    ? Color.FromArgb(45, 56, 76)
                    : Color.FromArgb(224, 236, 248);
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void Panel_DragLeave(object sender, EventArgs e)
        {
            _targetPanel.BackColor = _originalPanelColor;
        }

        private void Panel_DragDrop(object sender, DragEventArgs e)
        {
            _targetPanel.BackColor = _originalPanelColor;

            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            bool isModified = false;

            foreach (string filePath in files)
            {
                string actualPath = GetResolvedPath(filePath);
                bool isDir = Directory.Exists(actualPath);
                if (!isDir && !File.Exists(actualPath)) continue;

                if (_shortcutItems.Any(x => x.AbsolutePath.Equals(actualPath, StringComparison.OrdinalIgnoreCase)))
                    continue;

                string displayName = isDir
                    ? Path.GetFileName(actualPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                    : Path.GetFileNameWithoutExtension(filePath);
                if (string.IsNullOrWhiteSpace(displayName)) displayName = actualPath;

                var newItem = new ShortcutItem { DisplayName = displayName, AbsolutePath = actualPath };
                _shortcutItems.Add(newItem);
                RenderButton(newItem);
                isModified = true;
            }

            if (isModified)
            {
                SaveData();
                LogMessage("새로운 바로가기가 등록되었습니다.", Level.Info);
                CheckFileIntegrity();
                ToastNotification.Show("바로가기가 등록되었습니다.", "바로가기 추가", ToastIcon.Success, 2200);
            }
        }

        private static Bitmap ExtractItemIconBitmap(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    // 폴더용 깔끔한 32x32 픽셀 폴더 아이콘 생성
                    var bmp = new Bitmap(32, 32);
                    using (var g = Graphics.FromImage(bmp))
                    using (var tabBrush = new SolidBrush(Color.FromArgb(218, 165, 32)))
                    using (var bodyBrush = new SolidBrush(Color.FromArgb(245, 198, 68)))
                    using (var borderPen = new Pen(Color.FromArgb(180, 130, 20), 1f))
                    {
                        g.FillRectangle(tabBrush, 3, 6, 11, 5);
                        g.FillRectangle(bodyBrush, 3, 10, 26, 17);
                        g.DrawRectangle(borderPen, 3, 10, 25, 16);
                    }
                    return bmp;
                }

                using (Icon icon = Icon.ExtractAssociatedIcon(path))
                {
                    return icon?.ToBitmap();
                }
            }
            catch
            {
                return null;
            }
        }

        private void RenderButton(ShortcutItem item)
        {
            Button btn = new Button
            {
                FlatStyle = FlatStyle.Flat,
                Text = item.DisplayName,
                Size = new Size(64, 76),
                Margin = new Padding(3),
                ImageAlign = ContentAlignment.TopCenter,
                TextAlign = ContentAlignment.BottomCenter,
                TextImageRelation = TextImageRelation.ImageAboveText,
                Padding = new Padding(0, 6, 0, 2),
                Cursor = Cursors.Hand,
                UseCompatibleTextRendering = true
            };

            bool initialExists = PathExists(item.AbsolutePath);
            UpdateButtonIntegrityUI(btn, initialExists);

            // MaterialSkinManager.AddFormToManage/UpdateBackgrounds가 MainUI의 일반 Button 폰트를 Roboto 14px로 덮어쓰는 현상 원천 차단
            btn.FontChanged += (s, ev) =>
            {
                if (btn.IsDisposed) return;
                Font expected = GetTargetFont(btn.Text);
                if (!ReferenceEquals(btn.Font, expected))
                {
                    btn.Font = expected;
                }
            };

            if (initialExists)
            {
                btn.Image = ExtractItemIconBitmap(item.AbsolutePath);
            }

            _sharedToolTip.SetToolTip(btn, $"이름: {item.DisplayName}\n경로: {item.AbsolutePath}");
            _buttonMapping[item] = btn;

            ContextMenuStrip cms = new ContextMenuStrip { ShowImageMargin = false };

            ToolStripMenuItem menuRename = new ToolStripMenuItem("이름 변경");
            menuRename.Click += (s, ev) =>
            {
                string updatedName = ShowRenameDialog(item.DisplayName);
                if (!string.IsNullOrWhiteSpace(updatedName) && updatedName != item.DisplayName)
                {
                    item.DisplayName = updatedName;
                    btn.Text = updatedName;
                    btn.Font = (updatedName.Length > 5) ? FontSmall : FontNormal;
                    _sharedToolTip.SetToolTip(btn, $"이름: {item.DisplayName}\n경로: {item.AbsolutePath}");
                    SaveData();
                    LogMessage($"이름 변경 완료: '{item.DisplayName}'", Level.Info);
                }
            };

            ToolStripMenuItem menuOpenFolder = new ToolStripMenuItem("위치 열기");
            menuOpenFolder.Click += (s, ev) =>
            {
                if (item != null && Directory.Exists(item.AbsolutePath))
                {
                    Process.Start("explorer.exe", $"\"{item.AbsolutePath}\"");
                }
                else if (item != null && File.Exists(item.AbsolutePath))
                {
                    Process.Start("explorer.exe", $"/select,\"{item.AbsolutePath}\"");
                }
                else
                {
                    ToastNotification.Show("원본 경로를 찾을 수 없습니다.", "위치 열기 실패", ToastIcon.Warning);
                }
            };

            ToolStripMenuItem menuDelete = new ToolStripMenuItem("삭제") { ForeColor = Color.IndianRed };
            menuDelete.Click += (s, ev) =>
            {
                DialogResult dr = MessageBox.Show(
                    $"'{item.DisplayName}' 바로가기를 목록에서 삭제하시겠습니까?\n(원본 파일/폴더는 지워지지 않습니다.)",
                    "삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr == DialogResult.Yes)
                {
                    _targetPanel.Controls.Remove(btn);
                    _buttonMapping.Remove(item);
                    btn.Image?.Dispose();
                    btn.Image = null;
                    btn.ContextMenuStrip?.Dispose();
                    btn.Dispose();

                    _shortcutItems.Remove(item);
                    SaveData();
                    LogMessage($"바로가기 삭제 완료: {item.DisplayName}", Level.Info);
                }
            };

            cms.Items.Add(menuRename);
            cms.Items.Add(menuOpenFolder);
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(menuDelete);
            btn.ContextMenuStrip = cms;

            btn.Click += (s, ev) =>
            {
                if (item == null || string.IsNullOrEmpty(item.AbsolutePath))
                {
                    ToastNotification.Show("올바르지 않은 바로가기 데이터입니다.", "실행 오류", ToastIcon.Error);
                    return;
                }

                string targetPath = item.AbsolutePath;
                if (!PathExists(targetPath))
                {
                    ToastNotification.Show("파일/폴더가 이동되었거나 삭제되어 실행할 수 없습니다.", "실행 실패", ToastIcon.Warning);
                    UpdateButtonIntegrityUI(btn, false);
                    return;
                }

                try
                {
                    if (Directory.Exists(targetPath))
                    {
                        Process.Start("explorer.exe", $"\"{targetPath}\"");
                    }
                    else
                    {
                        var psi = new ProcessStartInfo(targetPath)
                        {
                            UseShellExecute = true,
                            WorkingDirectory = Path.GetDirectoryName(targetPath)
                        };
                        Process.Start(psi);
                    }
                    LogMessage($"바로가기 실행 성공: {targetPath}", Level.Info);
                }
                catch (Exception ex)
                {
                    LogMessage($"바로가기 실행 오류: {ex.Message}", Level.Error);
                    ToastNotification.Show($"실행 중 오류가 발생했습니다.\n{ex.Message}", "실행 오류", ToastIcon.Error);
                }
            };

            _targetPanel.Controls.Add(btn);
        }

        private static string ShowRenameDialog(string currentName)
        {
            bool isDark = ThemeManager.IsDarkBased(ThemeManager.ActiveMode);
            Color dialogBg = isDark ? Color.FromArgb(42, 45, 52) : Color.FromArgb(245, 247, 250);
            Color dialogFg = isDark ? Color.White : Color.FromArgb(24, 30, 40);

            using (Form prompt = new Form
            {
                Width = 320,
                Height = 150,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                Text = "이름 변경",
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = dialogBg,
                ForeColor = dialogFg
            })
            {
                Label textLabel = new Label { Left = 20, Top = 15, Text = "변경할 명칭을 입력하십시오:", Width = 260, ForeColor = dialogFg };
                TextBox textBox = new TextBox
                {
                    Left = 20, Top = 40, Width = 260, Text = currentName,
                    BackColor = isDark ? Color.FromArgb(30, 32, 38) : Color.White,
                    ForeColor = dialogFg
                };
                Button confirmation = new Button { Text = "확인", Left = 110, Width = 80, Top = 75, DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat };
                Button cancel = new Button { Text = "취소", Left = 200, Width = 80, Top = 75, DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat };

                confirmation.FlatAppearance.BorderSize = 1;
                cancel.FlatAppearance.BorderSize = 1;

                prompt.Controls.Add(textBox);
                prompt.Controls.Add(confirmation);
                prompt.Controls.Add(cancel);
                prompt.Controls.Add(textLabel);
                prompt.AcceptButton = confirmation;
                prompt.CancelButton = cancel;
                prompt.Load += (s, ev) => { textBox.Focus(); textBox.SelectAll(); };

                return prompt.ShowDialog() == DialogResult.OK ? textBox.Text : currentName;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ThemeManager.ActiveModeChanged -= OnThemeModeChanged;
            ClearButtons();
            _sharedToolTip?.Dispose();
        }
    }
}
