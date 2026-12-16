using System.Drawing;

namespace GateHelper
{
    partial class MainUI
    {
        /// <summary>
        /// 필수 디자이너 변수입니다.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 사용 중인 모든 리소스를 정리합니다.
        /// </summary>
        /// <param name="disposing">관리되는 리소스를 삭제해야 하면 true이고, 그렇지 않으면 false입니다.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
            if (disposing)
            {
                DisposeDeferredFonts();
            }
        }

        #region Windows Form 디자이너에서 생성한 코드

        /// <summary>
        /// 디자이너 지원에 필요한 메서드입니다. 
        /// 이 메서드의 내용을 코드 편집기로 수정하지 마세요.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainUI));
            this.BtnRDP1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnSearch1 = new MaterialSkin.Controls.MaterialButton();
            this.TxtSearch1 = new MaterialSkin.Controls.MaterialTextBox2();
            this.GroupConnect1 = new System.Windows.Forms.GroupBox();
            this.GroupPreset1 = new System.Windows.Forms.GroupBox();
            this.BtnPreset1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnPreset2 = new MaterialSkin.Controls.MaterialButton();
            this.BtnLoadServers1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnConnect1 = new MaterialSkin.Controls.MaterialButton();
            this.ComboBoxServerList1 = new MaterialSkin.Controls.MaterialComboBox();
            this.GroupFav1 = new System.Windows.Forms.GroupBox();
            this.BtnFav1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnFav2 = new MaterialSkin.Controls.MaterialButton();
            this.BtnFav3 = new MaterialSkin.Controls.MaterialButton();
            this.TabControl1 = new MaterialSkin.Controls.MaterialTabControl();
            this.tabPage1 = new System.Windows.Forms.TabPage();
            this.GroupManagement1 = new System.Windows.Forms.GroupBox();
            this.BtnMgmtAnalyzer = new MaterialSkin.Controls.MaterialButton();
            this.BtnStopCollect = new MaterialSkin.Controls.MaterialButton();
            this.BtnStoCollect = new MaterialSkin.Controls.MaterialButton();
            this.BtnPauseCollect = new MaterialSkin.Controls.MaterialButton();
            this.BtnMoveVariable = new MaterialSkin.Controls.MaterialButton();
            this.BtnStartManagement = new MaterialSkin.Controls.MaterialButton();
            this.tabPage4 = new System.Windows.Forms.TabPage();
            this.OlvServerList = new BrightIdeasSoftware.ObjectListView();
            this.IsInUse = ((BrightIdeasSoftware.OLVColumn)(new BrightIdeasSoftware.OLVColumn()));
            this.ServerName = ((BrightIdeasSoftware.OLVColumn)(new BrightIdeasSoftware.OLVColumn()));
            this.LastConnected = ((BrightIdeasSoftware.OLVColumn)(new BrightIdeasSoftware.OLVColumn()));
            this.Memo = ((BrightIdeasSoftware.OLVColumn)(new BrightIdeasSoftware.OLVColumn()));
            this.IsFavorite = ((BrightIdeasSoftware.OLVColumn)(new BrightIdeasSoftware.OLVColumn()));
            this.ListViewContext1 = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.MenuItem1_Delete = new System.Windows.Forms.ToolStripMenuItem();
            this.MenuItem2_Favorite = new System.Windows.Forms.ToolStripMenuItem();
            this.txtMemoEditor = new System.Windows.Forms.TextBox();
            this.tabPage3 = new System.Windows.Forms.TabPage();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.flowLayoutPanel_DropZone = new System.Windows.Forms.FlowLayoutPanel();
            this.btnAiTrend = new MaterialSkin.Controls.MaterialButton();
            this.BtnWorkLog1 = new MaterialSkin.Controls.MaterialButton();
            this.dummyControlOutsideTab = new MaterialSkin.Controls.MaterialButton();
            this.BtnOpenImages1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnReloadImages1 = new MaterialSkin.Controls.MaterialButton();
            this.GroupRef2 = new System.Windows.Forms.GroupBox();
            this.flowLayoutPanel1 = new System.Windows.Forms.FlowLayoutPanel();
            this.TabSelector1 = new MaterialSkin.Controls.MaterialTabSelector();
            this.TextBoxInput2 = new MaterialSkin.Controls.MaterialTextBox();
            this.BtnStart2 = new MaterialSkin.Controls.MaterialButton();
            this.BtnOpenConfig1 = new MaterialSkin.Controls.MaterialButton();
            this.toolTip_Question1 = new System.Windows.Forms.ToolTip(this.components);
            this.PicBox_Question = new System.Windows.Forms.PictureBox();
            this.toolTip_FavOneClickConnect1 = new System.Windows.Forms.ToolTip(this.components);
            this.BtnStart1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnReConfig1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnOpenLog1 = new MaterialSkin.Controls.MaterialButton();
            this.lblDriverStatus = new System.Windows.Forms.Label();
            this.lblInternetStatus = new System.Windows.Forms.Label();
            this.BtnOption1 = new MaterialSkin.Controls.MaterialButton();
            this.lblPopupStatus = new System.Windows.Forms.Label();
            this.BtnSend1 = new MaterialSkin.Controls.MaterialButton();
            this.BtnRec1 = new MaterialSkin.Controls.MaterialButton();
            this.lblUDPStatus = new System.Windows.Forms.Label();
            this.lblVersion = new System.Windows.Forms.Label();
            this.LblResetUI = new System.Windows.Forms.Label();
            this.BtnOpenLog2 = new MaterialSkin.Controls.MaterialButton();
            this.notifyIcon1 = new System.Windows.Forms.NotifyIcon(this.components);
            this.TxtQuickSearch = new MaterialSkin.Controls.MaterialTextBox2();
            this.BtnQuickConnect = new MaterialSkin.Controls.MaterialButton();
            this.BtnLogValidator = new MaterialSkin.Controls.MaterialButton();
            this.BtnDashboard = new MaterialSkin.Controls.MaterialButton();
            this.PicBox_Arrow = new System.Windows.Forms.PictureBox();
            this.PicBox_Setting = new System.Windows.Forms.PictureBox();
            this.GroupConnect1.SuspendLayout();
            this.GroupPreset1.SuspendLayout();
            this.GroupFav1.SuspendLayout();
            this.TabControl1.SuspendLayout();
            this.tabPage1.SuspendLayout();
            this.GroupManagement1.SuspendLayout();
            this.tabPage4.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.OlvServerList)).BeginInit();
            this.ListViewContext1.SuspendLayout();
            this.tabPage3.SuspendLayout();
            this.groupBox1.SuspendLayout();
            this.GroupRef2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.PicBox_Question)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PicBox_Arrow)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.PicBox_Setting)).BeginInit();
            this.SuspendLayout();
            // 
            // BtnRDP1
            // 
            this.BtnRDP1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnRDP1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnRDP1.Depth = 0;
            this.BtnRDP1.HighEmphasis = true;
            this.BtnRDP1.Icon = null;
            this.BtnRDP1.Location = new System.Drawing.Point(753, 80);
            this.BtnRDP1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnRDP1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnRDP1.Name = "BtnRDP1";
            this.BtnRDP1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnRDP1.Size = new System.Drawing.Size(101, 36);
            this.BtnRDP1.TabIndex = 5;
            this.BtnRDP1.Text = "RDP Check";
            this.BtnRDP1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnRDP1.UseAccentColor = false;
            this.BtnRDP1.UseVisualStyleBackColor = true;
            this.BtnRDP1.Click += new System.EventHandler(this.TestBtn1_Click);
            // 
            // BtnSearch1
            // 
            this.BtnSearch1.AutoSize = false;
            this.BtnSearch1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnSearch1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnSearch1.Depth = 0;
            this.BtnSearch1.HighEmphasis = true;
            this.BtnSearch1.Icon = null;
            this.BtnSearch1.Location = new System.Drawing.Point(267, 23);
            this.BtnSearch1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnSearch1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnSearch1.Name = "BtnSearch1";
            this.BtnSearch1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnSearch1.Size = new System.Drawing.Size(104, 40);
            this.BtnSearch1.TabIndex = 7;
            this.BtnSearch1.Text = "Search";
            this.BtnSearch1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnSearch1.UseAccentColor = false;
            this.BtnSearch1.UseVisualStyleBackColor = true;
            this.BtnSearch1.Click += new System.EventHandler(this.BtnSearch1_Click);
            // 
            // TxtSearch1
            // 
            this.TxtSearch1.AnimateReadOnly = false;
            this.TxtSearch1.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
            this.TxtSearch1.CharacterCasing = System.Windows.Forms.CharacterCasing.Normal;
            this.TxtSearch1.Depth = 0;
            this.TxtSearch1.Font = new System.Drawing.Font("Microsoft Sans Serif", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.TxtSearch1.HideSelection = true;
            this.TxtSearch1.ImeMode = System.Windows.Forms.ImeMode.NoControl;
            this.TxtSearch1.LeadingIcon = null;
            this.TxtSearch1.Location = new System.Drawing.Point(12, 19);
            this.TxtSearch1.Margin = new System.Windows.Forms.Padding(2);
            this.TxtSearch1.MaxLength = 32767;
            this.TxtSearch1.MouseState = MaterialSkin.MouseState.OUT;
            this.TxtSearch1.Name = "TxtSearch1";
            this.TxtSearch1.PasswordChar = '\0';
            this.TxtSearch1.PrefixSuffixText = null;
            this.TxtSearch1.ReadOnly = false;
            this.TxtSearch1.RightToLeft = System.Windows.Forms.RightToLeft.No;
            this.TxtSearch1.SelectedText = "";
            this.TxtSearch1.SelectionLength = 0;
            this.TxtSearch1.SelectionStart = 0;
            this.TxtSearch1.ShortcutsEnabled = true;
            this.TxtSearch1.Size = new System.Drawing.Size(238, 48);
            this.TxtSearch1.TabIndex = 13;
            this.TxtSearch1.TabStop = false;
            this.TxtSearch1.TextAlign = System.Windows.Forms.HorizontalAlignment.Left;
            this.TxtSearch1.TrailingIcon = null;
            this.TxtSearch1.UseSystemPasswordChar = false;
            this.TxtSearch1.KeyDown += new System.Windows.Forms.KeyEventHandler(this.SearchTxt1_KeyDown);
            // 
            // GroupConnect1
            // 
            this.GroupConnect1.Controls.Add(this.GroupPreset1);
            this.GroupConnect1.Controls.Add(this.BtnLoadServers1);
            this.GroupConnect1.Controls.Add(this.BtnConnect1);
            this.GroupConnect1.Controls.Add(this.ComboBoxServerList1);
            this.GroupConnect1.Controls.Add(this.GroupFav1);
            this.GroupConnect1.Controls.Add(this.BtnSearch1);
            this.GroupConnect1.Controls.Add(this.TxtSearch1);
            this.GroupConnect1.Location = new System.Drawing.Point(3, 3);
            this.GroupConnect1.Name = "GroupConnect1";
            this.GroupConnect1.Size = new System.Drawing.Size(388, 345);
            this.GroupConnect1.TabIndex = 7;
            this.GroupConnect1.TabStop = false;
            this.GroupConnect1.Text = "Server Info";
            // 
            // GroupPreset1
            // 
            this.GroupPreset1.Controls.Add(this.BtnPreset1);
            this.GroupPreset1.Controls.Add(this.BtnPreset2);
            this.GroupPreset1.Location = new System.Drawing.Point(13, 258);
            this.GroupPreset1.Name = "GroupPreset1";
            this.GroupPreset1.Size = new System.Drawing.Size(357, 79);
            this.GroupPreset1.TabIndex = 100;
            this.GroupPreset1.TabStop = false;
            this.GroupPreset1.Text = "ID/PW Preset";
            // 
            // BtnPreset1
            // 
            this.BtnPreset1.AutoSize = false;
            this.BtnPreset1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnPreset1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnPreset1.Depth = 0;
            this.BtnPreset1.HighEmphasis = true;
            this.BtnPreset1.Icon = null;
            this.BtnPreset1.Location = new System.Drawing.Point(19, 23);
            this.BtnPreset1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnPreset1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnPreset1.Name = "BtnPreset1";
            this.BtnPreset1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnPreset1.Size = new System.Drawing.Size(100, 40);
            this.BtnPreset1.TabIndex = 14;
            this.BtnPreset1.Text = "Preset1";
            this.BtnPreset1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnPreset1.UseAccentColor = false;
            this.BtnPreset1.UseVisualStyleBackColor = true;
            this.BtnPreset1.Click += new System.EventHandler(this.BtnPreset1_Click);
            // 
            // BtnPreset2
            // 
            this.BtnPreset2.AutoSize = false;
            this.BtnPreset2.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnPreset2.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnPreset2.Depth = 0;
            this.BtnPreset2.HighEmphasis = true;
            this.BtnPreset2.Icon = null;
            this.BtnPreset2.Location = new System.Drawing.Point(127, 23);
            this.BtnPreset2.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnPreset2.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnPreset2.Name = "BtnPreset2";
            this.BtnPreset2.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnPreset2.Size = new System.Drawing.Size(100, 40);
            this.BtnPreset2.TabIndex = 15;
            this.BtnPreset2.Text = "Preset2";
            this.BtnPreset2.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnPreset2.UseAccentColor = false;
            this.BtnPreset2.UseVisualStyleBackColor = true;
            this.BtnPreset2.Click += new System.EventHandler(this.BtnPreset2_Click);
            // 
            // BtnLoadServers1
            // 
            this.BtnLoadServers1.AutoSize = false;
            this.BtnLoadServers1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnLoadServers1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnLoadServers1.Depth = 0;
            this.BtnLoadServers1.HighEmphasis = true;
            this.BtnLoadServers1.Icon = null;
            this.BtnLoadServers1.Location = new System.Drawing.Point(13, 79);
            this.BtnLoadServers1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnLoadServers1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnLoadServers1.Name = "BtnLoadServers1";
            this.BtnLoadServers1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnLoadServers1.Size = new System.Drawing.Size(97, 40);
            this.BtnLoadServers1.TabIndex = 12;
            this.BtnLoadServers1.Text = "SERVER LIST";
            this.BtnLoadServers1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnLoadServers1.UseAccentColor = false;
            this.BtnLoadServers1.UseVisualStyleBackColor = true;
            this.BtnLoadServers1.Click += new System.EventHandler(this.BtnLoadServers1_Click);
            // 
            // BtnConnect1
            // 
            this.BtnConnect1.AutoSize = false;
            this.BtnConnect1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnConnect1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnConnect1.Depth = 0;
            this.BtnConnect1.HighEmphasis = true;
            this.BtnConnect1.Icon = null;
            this.BtnConnect1.Location = new System.Drawing.Point(13, 132);
            this.BtnConnect1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnConnect1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnConnect1.Name = "BtnConnect1";
            this.BtnConnect1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnConnect1.Size = new System.Drawing.Size(357, 41);
            this.BtnConnect1.TabIndex = 99;
            this.BtnConnect1.Text = "Connect";
            this.BtnConnect1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnConnect1.UseAccentColor = false;
            this.BtnConnect1.UseVisualStyleBackColor = true;
            this.BtnConnect1.Click += new System.EventHandler(this.BtnConnect1_Click);
            // 
            // ComboBoxServerList1
            // 
            this.ComboBoxServerList1.AutoResize = false;
            this.ComboBoxServerList1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(255)))), ((int)(((byte)(255)))));
            this.ComboBoxServerList1.Depth = 0;
            this.ComboBoxServerList1.DrawMode = System.Windows.Forms.DrawMode.OwnerDrawVariable;
            this.ComboBoxServerList1.DropDownHeight = 174;
            this.ComboBoxServerList1.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.ComboBoxServerList1.DropDownWidth = 121;
            this.ComboBoxServerList1.Font = new System.Drawing.Font("Microsoft Sans Serif", 14F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel);
            this.ComboBoxServerList1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(222)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))));
            this.ComboBoxServerList1.FormattingEnabled = true;
            this.ComboBoxServerList1.IntegralHeight = false;
            this.ComboBoxServerList1.ItemHeight = 43;
            this.ComboBoxServerList1.Location = new System.Drawing.Point(125, 77);
            this.ComboBoxServerList1.Margin = new System.Windows.Forms.Padding(2);
            this.ComboBoxServerList1.MaxDropDownItems = 4;
            this.ComboBoxServerList1.MouseState = MaterialSkin.MouseState.OUT;
            this.ComboBoxServerList1.Name = "ComboBoxServerList1";
            this.ComboBoxServerList1.Size = new System.Drawing.Size(246, 49);
            this.ComboBoxServerList1.StartIndex = 0;
            this.ComboBoxServerList1.TabIndex = 13;
            // 
            // GroupFav1
            // 
            this.GroupFav1.Controls.Add(this.BtnFav1);
            this.GroupFav1.Controls.Add(this.BtnFav2);
            this.GroupFav1.Controls.Add(this.BtnFav3);
            this.GroupFav1.Location = new System.Drawing.Point(13, 177);
            this.GroupFav1.Name = "GroupFav1";
            this.GroupFav1.Size = new System.Drawing.Size(357, 80);
            this.GroupFav1.TabIndex = 19;
            this.GroupFav1.TabStop = false;
            this.GroupFav1.Text = "Fav";
            // 
            // BtnFav1
            // 
            this.BtnFav1.AutoSize = false;
            this.BtnFav1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnFav1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnFav1.Depth = 0;
            this.BtnFav1.HighEmphasis = true;
            this.BtnFav1.Icon = null;
            this.BtnFav1.Location = new System.Drawing.Point(19, 23);
            this.BtnFav1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnFav1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnFav1.Name = "BtnFav1";
            this.BtnFav1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnFav1.Size = new System.Drawing.Size(100, 40);
            this.BtnFav1.TabIndex = 14;
            this.BtnFav1.Text = "FAV1";
            this.BtnFav1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnFav1.UseAccentColor = false;
            this.BtnFav1.UseVisualStyleBackColor = true;
            this.BtnFav1.Click += new System.EventHandler(this.BtnFav1_Click);
            // 
            // BtnFav2
            // 
            this.BtnFav2.AutoSize = false;
            this.BtnFav2.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnFav2.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnFav2.Depth = 0;
            this.BtnFav2.HighEmphasis = true;
            this.BtnFav2.Icon = null;
            this.BtnFav2.Location = new System.Drawing.Point(127, 23);
            this.BtnFav2.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnFav2.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnFav2.Name = "BtnFav2";
            this.BtnFav2.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnFav2.Size = new System.Drawing.Size(100, 40);
            this.BtnFav2.TabIndex = 15;
            this.BtnFav2.Text = "FAV2";
            this.BtnFav2.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnFav2.UseAccentColor = false;
            this.BtnFav2.UseVisualStyleBackColor = true;
            this.BtnFav2.Click += new System.EventHandler(this.BtnFav2_Click);
            // 
            // BtnFav3
            // 
            this.BtnFav3.AutoSize = false;
            this.BtnFav3.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnFav3.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnFav3.Depth = 0;
            this.BtnFav3.HighEmphasis = true;
            this.BtnFav3.Icon = null;
            this.BtnFav3.Location = new System.Drawing.Point(235, 23);
            this.BtnFav3.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnFav3.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnFav3.Name = "BtnFav3";
            this.BtnFav3.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnFav3.Size = new System.Drawing.Size(100, 40);
            this.BtnFav3.TabIndex = 16;
            this.BtnFav3.Text = "FAV3";
            this.BtnFav3.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnFav3.UseAccentColor = false;
            this.BtnFav3.UseVisualStyleBackColor = true;
            this.BtnFav3.Click += new System.EventHandler(this.BtnTFav3_Click);
            // 
            // TabControl1
            // 
            this.TabControl1.Controls.Add(this.tabPage1);
            this.TabControl1.Controls.Add(this.tabPage4);
            this.TabControl1.Controls.Add(this.tabPage3);
            this.TabControl1.Depth = 0;
            this.TabControl1.Location = new System.Drawing.Point(6, 174);
            this.TabControl1.Margin = new System.Windows.Forms.Padding(2);
            this.TabControl1.MouseState = MaterialSkin.MouseState.HOVER;
            this.TabControl1.Multiline = true;
            this.TabControl1.Name = "TabControl1";
            this.TabControl1.SelectedIndex = 0;
            this.TabControl1.Size = new System.Drawing.Size(589, 377);
            this.TabControl1.TabIndex = 8;
            // 
            // tabPage1
            // 
            this.tabPage1.Controls.Add(this.GroupManagement1);
            this.tabPage1.Controls.Add(this.GroupConnect1);
            this.tabPage1.Location = new System.Drawing.Point(4, 22);
            this.tabPage1.Margin = new System.Windows.Forms.Padding(2);
            this.tabPage1.Name = "tabPage1";
            this.tabPage1.Padding = new System.Windows.Forms.Padding(2);
            this.tabPage1.Size = new System.Drawing.Size(581, 351);
            this.tabPage1.TabIndex = 98;
            this.tabPage1.Text = "SERVER";
            this.tabPage1.UseVisualStyleBackColor = true;
            // 
            // GroupManagement1
            // 
            this.GroupManagement1.Controls.Add(this.BtnMgmtAnalyzer);
            this.GroupManagement1.Controls.Add(this.BtnStopCollect);
            this.GroupManagement1.Controls.Add(this.BtnStoCollect);
            this.GroupManagement1.Controls.Add(this.BtnPauseCollect);
            this.GroupManagement1.Controls.Add(this.BtnMoveVariable);
            this.GroupManagement1.Controls.Add(this.BtnStartManagement);
            this.GroupManagement1.Location = new System.Drawing.Point(407, 13);
            this.GroupManagement1.Margin = new System.Windows.Forms.Padding(2);
            this.GroupManagement1.Name = "GroupManagement1";
            this.GroupManagement1.Padding = new System.Windows.Forms.Padding(2);
            this.GroupManagement1.Size = new System.Drawing.Size(164, 326);
            this.GroupManagement1.TabIndex = 103;
            this.GroupManagement1.TabStop = false;
            this.GroupManagement1.Text = "Management";
            // 
            // BtnMgmtAnalyzer
            // 
            this.BtnMgmtAnalyzer.AutoSize = false;
            this.BtnMgmtAnalyzer.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnMgmtAnalyzer.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnMgmtAnalyzer.Depth = 0;
            this.BtnMgmtAnalyzer.Enabled = false;
            this.BtnMgmtAnalyzer.HighEmphasis = true;
            this.BtnMgmtAnalyzer.Icon = null;
            this.BtnMgmtAnalyzer.Location = new System.Drawing.Point(14, 277);
            this.BtnMgmtAnalyzer.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnMgmtAnalyzer.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnMgmtAnalyzer.Name = "BtnMgmtAnalyzer";
            this.BtnMgmtAnalyzer.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnMgmtAnalyzer.Size = new System.Drawing.Size(136, 40);
            this.BtnMgmtAnalyzer.TabIndex = 11113;
            this.BtnMgmtAnalyzer.Text = "Excel";
            this.BtnMgmtAnalyzer.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnMgmtAnalyzer.UseAccentColor = false;
            this.BtnMgmtAnalyzer.UseVisualStyleBackColor = true;
            this.BtnMgmtAnalyzer.Click += new System.EventHandler(this.BtnMgmtAnalyzer_Click);
            // 
            // BtnStopCollect
            // 
            this.BtnStopCollect.AutoSize = false;
            this.BtnStopCollect.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnStopCollect.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnStopCollect.Depth = 0;
            this.BtnStopCollect.Enabled = false;
            this.BtnStopCollect.HighEmphasis = true;
            this.BtnStopCollect.Icon = null;
            this.BtnStopCollect.Location = new System.Drawing.Point(14, 212);
            this.BtnStopCollect.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnStopCollect.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnStopCollect.Name = "BtnStopCollect";
            this.BtnStopCollect.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnStopCollect.Size = new System.Drawing.Size(136, 40);
            this.BtnStopCollect.TabIndex = 106;
            this.BtnStopCollect.Text = "STOP";
            this.BtnStopCollect.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnStopCollect.UseAccentColor = false;
            this.BtnStopCollect.UseVisualStyleBackColor = true;
            this.BtnStopCollect.Click += new System.EventHandler(this.BtnStopCollect_Click);
            // 
            // BtnStoCollect
            // 
            this.BtnStoCollect.AutoSize = false;
            this.BtnStoCollect.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnStoCollect.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnStoCollect.Depth = 0;
            this.BtnStoCollect.Enabled = false;
            this.BtnStoCollect.HighEmphasis = true;
            this.BtnStoCollect.Icon = null;
            this.BtnStoCollect.Location = new System.Drawing.Point(14, 116);
            this.BtnStoCollect.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnStoCollect.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnStoCollect.Name = "BtnStoCollect";
            this.BtnStoCollect.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnStoCollect.Size = new System.Drawing.Size(136, 40);
            this.BtnStoCollect.TabIndex = 104;
            this.BtnStoCollect.Text = "STO Collect";
            this.BtnStoCollect.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnStoCollect.UseAccentColor = false;
            this.BtnStoCollect.UseVisualStyleBackColor = true;
            this.BtnStoCollect.Click += new System.EventHandler(this.BtnStoCollect_Click);
            // 
            // BtnPauseCollect
            // 
            this.BtnPauseCollect.AutoSize = false;
            this.BtnPauseCollect.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnPauseCollect.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnPauseCollect.Depth = 0;
            this.BtnPauseCollect.Enabled = false;
            this.BtnPauseCollect.HighEmphasis = true;
            this.BtnPauseCollect.Icon = null;
            this.BtnPauseCollect.Location = new System.Drawing.Point(14, 164);
            this.BtnPauseCollect.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnPauseCollect.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnPauseCollect.Name = "BtnPauseCollect";
            this.BtnPauseCollect.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnPauseCollect.Size = new System.Drawing.Size(136, 40);
            this.BtnPauseCollect.TabIndex = 105;
            this.BtnPauseCollect.Text = "PAUSE";
            this.BtnPauseCollect.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnPauseCollect.UseAccentColor = false;
            this.BtnPauseCollect.UseVisualStyleBackColor = true;
            this.BtnPauseCollect.Click += new System.EventHandler(this.BtnPauseCollect_Click);
            // 
            // BtnMoveVariable
            // 
            this.BtnMoveVariable.AutoSize = false;
            this.BtnMoveVariable.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnMoveVariable.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnMoveVariable.Depth = 0;
            this.BtnMoveVariable.Enabled = false;
            this.BtnMoveVariable.HighEmphasis = true;
            this.BtnMoveVariable.Icon = null;
            this.BtnMoveVariable.Location = new System.Drawing.Point(14, 68);
            this.BtnMoveVariable.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnMoveVariable.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnMoveVariable.Name = "BtnMoveVariable";
            this.BtnMoveVariable.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnMoveVariable.Size = new System.Drawing.Size(136, 40);
            this.BtnMoveVariable.TabIndex = 103;
            this.BtnMoveVariable.Text = "Move Variable";
            this.BtnMoveVariable.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnMoveVariable.UseAccentColor = false;
            this.BtnMoveVariable.UseVisualStyleBackColor = true;
            this.BtnMoveVariable.Click += new System.EventHandler(this.BtnMoveVariable_Click);
            // 
            // BtnStartManagement
            // 
            this.BtnStartManagement.AutoSize = false;
            this.BtnStartManagement.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnStartManagement.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnStartManagement.Depth = 0;
            this.BtnStartManagement.Enabled = false;
            this.BtnStartManagement.Font = new System.Drawing.Font("돋움", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.BtnStartManagement.HighEmphasis = true;
            this.BtnStartManagement.Icon = null;
            this.BtnStartManagement.Location = new System.Drawing.Point(14, 20);
            this.BtnStartManagement.Margin = new System.Windows.Forms.Padding(3, 4, 3, 4);
            this.BtnStartManagement.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnStartManagement.Name = "BtnStartManagement";
            this.BtnStartManagement.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnStartManagement.Size = new System.Drawing.Size(136, 40);
            this.BtnStartManagement.TabIndex = 102;
            this.BtnStartManagement.Text = "Start Management";
            this.BtnStartManagement.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnStartManagement.UseAccentColor = false;
            this.BtnStartManagement.UseVisualStyleBackColor = true;
            this.BtnStartManagement.Click += new System.EventHandler(this.BtnStartManagement_Click);
            // 
            // tabPage4
            // 
            this.tabPage4.Controls.Add(this.OlvServerList);
            this.tabPage4.Controls.Add(this.txtMemoEditor);
            this.tabPage4.Location = new System.Drawing.Point(4, 22);
            this.tabPage4.Margin = new System.Windows.Forms.Padding(2);
            this.tabPage4.Name = "tabPage4";
            this.tabPage4.Padding = new System.Windows.Forms.Padding(2);
            this.tabPage4.Size = new System.Drawing.Size(581, 351);
            this.tabPage4.TabIndex = 3;
            this.tabPage4.Text = "HISTORY";
            this.tabPage4.UseVisualStyleBackColor = true;
            // 
            // OlvServerList
            // 
            this.OlvServerList.AllColumns.Add(this.IsInUse);
            this.OlvServerList.AllColumns.Add(this.ServerName);
            this.OlvServerList.AllColumns.Add(this.LastConnected);
            this.OlvServerList.AllColumns.Add(this.Memo);
            this.OlvServerList.AllColumns.Add(this.IsFavorite);
            this.OlvServerList.CellEditActivation = BrightIdeasSoftware.ObjectListView.CellEditActivateMode.DoubleClick;
            this.OlvServerList.CellEditUseWholeCell = false;
            this.OlvServerList.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.IsInUse,
            this.ServerName,
            this.LastConnected,
            this.Memo});
            this.OlvServerList.ContextMenuStrip = this.ListViewContext1;
            this.OlvServerList.Cursor = System.Windows.Forms.Cursors.Default;
            this.OlvServerList.EmptyListMsg = "NO DATA";
            this.OlvServerList.EmptyListMsgFont = new System.Drawing.Font("굴림", 36F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(129)));
            this.OlvServerList.FullRowSelect = true;
            this.OlvServerList.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable;
            this.OlvServerList.HideSelection = false;
            this.OlvServerList.Location = new System.Drawing.Point(0, 1);
            this.OlvServerList.MultiSelect = false;
            this.OlvServerList.Name = "OlvServerList";
            this.OlvServerList.ShowGroups = false;
            this.OlvServerList.Size = new System.Drawing.Size(576, 347);
            this.OlvServerList.TabIndex = 98;
            this.OlvServerList.UseCompatibleStateImageBehavior = false;
            this.OlvServerList.View = System.Windows.Forms.View.Details;
            this.OlvServerList.CellToolTipShowing += new System.EventHandler<BrightIdeasSoftware.ToolTipShowingEventArgs>(this.ObjectListView1_CellToolTipShowing);
            this.OlvServerList.FormatRow += new System.EventHandler<BrightIdeasSoftware.FormatRowEventArgs>(this.ObjectListView1_FormatRow);
            this.OlvServerList.MouseDoubleClick += new System.Windows.Forms.MouseEventHandler(this.ObjectListView1_MouseDoubleClick);
            // 
            // IsInUse
            // 
            this.IsInUse.AspectName = "InUseIcon";
            this.IsInUse.IsEditable = false;
            this.IsInUse.Text = "Use";
            this.IsInUse.Width = 40;
            // 
            // ServerName
            // 
            this.ServerName.AspectName = "ServerName";
            this.ServerName.IsEditable = false;
            this.ServerName.Text = "Name";
            this.ServerName.Width = 180;
            // 
            // LastConnected
            // 
            this.LastConnected.AspectName = "LastConnected";
            this.LastConnected.IsEditable = false;
            this.LastConnected.Text = "LastConnected";
            this.LastConnected.Width = 180;
            // 
            // Memo
            // 
            this.Memo.AspectName = "Memo";
            this.Memo.Text = "Memo";
            this.Memo.Width = 150;
            // 
            // IsFavorite
            // 
            this.IsFavorite.AspectName = "IsFavorite";
            this.IsFavorite.DisplayIndex = 4;
            this.IsFavorite.IsEditable = false;
            this.IsFavorite.IsVisible = false;
            this.IsFavorite.Text = "Fav";
            this.IsFavorite.Width = 122;
            // 
            // ListViewContext1
            // 
            this.ListViewContext1.ImageScalingSize = new System.Drawing.Size(24, 24);
            this.ListViewContext1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.MenuItem1_Delete,
            this.MenuItem2_Favorite});
            this.ListViewContext1.Name = "contextMenuStrip1";
            this.ListViewContext1.ShowImageMargin = false;
            this.ListViewContext1.Size = new System.Drawing.Size(92, 48);
            // 
            // MenuItem1_Delete
            // 
            this.MenuItem1_Delete.Name = "MenuItem1_Delete";
            this.MenuItem1_Delete.Size = new System.Drawing.Size(91, 22);
            this.MenuItem1_Delete.Text = "Delete";
            this.MenuItem1_Delete.Click += new System.EventHandler(this.MenuItem1_Delete_Click);
            // 
            // MenuItem2_Favorite
            // 
            this.MenuItem2_Favorite.Name = "MenuItem2_Favorite";
            this.MenuItem2_Favorite.Size = new System.Drawing.Size(91, 22);
            this.MenuItem2_Favorite.Text = "Favorite";
            this.MenuItem2_Favorite.Click += new System.EventHandler(this.MenuItem2_Favorite_Click);
            // 
            // txtMemoEditor
            // 
            this.txtMemoEditor.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtMemoEditor.Location = new System.Drawing.Point(414, 30);
            this.txtMemoEditor.Name = "txtMemoEditor";
            this.txtMemoEditor.Size = new System.Drawing.Size(100, 21);
            this.txtMemoEditor.TabIndex = 98;
            this.txtMemoEditor.Visible = false;
            // 
            // tabPage3
            // 
            this.tabPage3.Controls.Add(this.groupBox1);
            this.tabPage3.Controls.Add(this.btnAiTrend);
            this.tabPage3.Controls.Add(this.BtnWorkLog1);
            this.tabPage3.Controls.Add(this.dummyControlOutsideTab);
            this.tabPage3.Controls.Add(this.BtnOpenImages1);
            this.tabPage3.Controls.Add(this.BtnReloadImages1);
            this.tabPage3.Controls.Add(this.GroupRef2);
            this.tabPage3.Location = new System.Drawing.Point(4, 22);
            this.tabPage3.Margin = new System.Windows.Forms.Padding(2);
            this.tabPage3.Name = "tabPage3";
            this.tabPage3.Padding = new System.Windows.Forms.Padding(2);
            this.tabPage3.Size = new System.Drawing.Size(581, 351);
            this.tabPage3.TabIndex = 2;
            this.tabPage3.Text = "REFERENCE";
            this.tabPage3.UseVisualStyleBackColor = true;
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.flowLayoutPanel_DropZone);
            this.groupBox1.Location = new System.Drawing.Point(399, 3);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(179, 303);
            this.groupBox1.TabIndex = 107;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "Favorite";
            // 
            // flowLayoutPanel_DropZone
            // 
            this.flowLayoutPanel_DropZone.AllowDrop = true;
            this.flowLayoutPanel_DropZone.AutoScroll = true;
            this.flowLayoutPanel_DropZone.Location = new System.Drawing.Point(5, 19);
            this.flowLayoutPanel_DropZone.Margin = new System.Windows.Forms.Padding(2);
            this.flowLayoutPanel_DropZone.Name = "flowLayoutPanel_DropZone";
            this.flowLayoutPanel_DropZone.Padding = new System.Windows.Forms.Padding(3);
            this.flowLayoutPanel_DropZone.Size = new System.Drawing.Size(169, 279);
            this.flowLayoutPanel_DropZone.TabIndex = 106;
            // 
            // btnAiTrend
            // 
            this.btnAiTrend.AutoSize = false;
            this.btnAiTrend.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.btnAiTrend.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.btnAiTrend.Depth = 0;
            this.btnAiTrend.HighEmphasis = true;
            this.btnAiTrend.Icon = null;
            this.btnAiTrend.Location = new System.Drawing.Point(259, 310);
            this.btnAiTrend.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.btnAiTrend.MouseState = MaterialSkin.MouseState.HOVER;
            this.btnAiTrend.Name = "btnAiTrend";
            this.btnAiTrend.NoAccentTextColor = System.Drawing.Color.Empty;
            this.btnAiTrend.Size = new System.Drawing.Size(95, 40);
            this.btnAiTrend.TabIndex = 103;
            this.btnAiTrend.Text = "AI Trend";
            this.btnAiTrend.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.btnAiTrend.UseAccentColor = false;
            this.btnAiTrend.UseVisualStyleBackColor = true;
            this.btnAiTrend.Click += new System.EventHandler(this.btnAiTrend_Click);
            // 
            // BtnWorkLog1
            // 
            this.BtnWorkLog1.AutoSize = false;
            this.BtnWorkLog1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnWorkLog1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnWorkLog1.Depth = 0;
            this.BtnWorkLog1.HighEmphasis = true;
            this.BtnWorkLog1.Icon = null;
            this.BtnWorkLog1.Location = new System.Drawing.Point(158, 310);
            this.BtnWorkLog1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnWorkLog1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnWorkLog1.Name = "BtnWorkLog1";
            this.BtnWorkLog1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnWorkLog1.Size = new System.Drawing.Size(95, 40);
            this.BtnWorkLog1.TabIndex = 102;
            this.BtnWorkLog1.Text = "Work Log";
            this.BtnWorkLog1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnWorkLog1.UseAccentColor = false;
            this.BtnWorkLog1.UseVisualStyleBackColor = true;
            this.BtnWorkLog1.Click += new System.EventHandler(this.BtnWorkLog1_Click);
            // 
            // dummyControlOutsideTab
            // 
            this.dummyControlOutsideTab.AutoSize = false;
            this.dummyControlOutsideTab.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.dummyControlOutsideTab.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.dummyControlOutsideTab.Depth = 0;
            this.dummyControlOutsideTab.HighEmphasis = true;
            this.dummyControlOutsideTab.Icon = null;
            this.dummyControlOutsideTab.Location = new System.Drawing.Point(526, 8);
            this.dummyControlOutsideTab.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.dummyControlOutsideTab.MouseState = MaterialSkin.MouseState.HOVER;
            this.dummyControlOutsideTab.Name = "dummyControlOutsideTab";
            this.dummyControlOutsideTab.NoAccentTextColor = System.Drawing.Color.Empty;
            this.dummyControlOutsideTab.Size = new System.Drawing.Size(0, 0);
            this.dummyControlOutsideTab.TabIndex = 29;
            this.dummyControlOutsideTab.Text = "ShortCut1";
            this.dummyControlOutsideTab.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.dummyControlOutsideTab.UseAccentColor = true;
            this.dummyControlOutsideTab.UseVisualStyleBackColor = true;
            // 
            // BtnOpenImages1
            // 
            this.BtnOpenImages1.AutoSize = false;
            this.BtnOpenImages1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnOpenImages1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnOpenImages1.Depth = 0;
            this.BtnOpenImages1.HighEmphasis = true;
            this.BtnOpenImages1.Icon = null;
            this.BtnOpenImages1.Location = new System.Drawing.Point(83, 310);
            this.BtnOpenImages1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnOpenImages1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnOpenImages1.Name = "BtnOpenImages1";
            this.BtnOpenImages1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnOpenImages1.Size = new System.Drawing.Size(67, 40);
            this.BtnOpenImages1.TabIndex = 31;
            this.BtnOpenImages1.Text = "Open Images";
            this.BtnOpenImages1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnOpenImages1.UseAccentColor = false;
            this.BtnOpenImages1.UseVisualStyleBackColor = true;
            this.BtnOpenImages1.Click += new System.EventHandler(this.BtnOpenImages1_Click);
            // 
            // BtnReloadImages1
            // 
            this.BtnReloadImages1.AutoSize = false;
            this.BtnReloadImages1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnReloadImages1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnReloadImages1.Depth = 0;
            this.BtnReloadImages1.HighEmphasis = true;
            this.BtnReloadImages1.Icon = null;
            this.BtnReloadImages1.Location = new System.Drawing.Point(10, 310);
            this.BtnReloadImages1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnReloadImages1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnReloadImages1.Name = "BtnReloadImages1";
            this.BtnReloadImages1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnReloadImages1.Size = new System.Drawing.Size(67, 40);
            this.BtnReloadImages1.TabIndex = 32;
            this.BtnReloadImages1.Text = "Reload Images";
            this.BtnReloadImages1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnReloadImages1.UseAccentColor = false;
            this.BtnReloadImages1.UseVisualStyleBackColor = true;
            this.BtnReloadImages1.Click += new System.EventHandler(this.BtnReloadImages1_Click);
            // 
            // GroupRef2
            // 
            this.GroupRef2.Controls.Add(this.flowLayoutPanel1);
            this.GroupRef2.Location = new System.Drawing.Point(3, 3);
            this.GroupRef2.Name = "GroupRef2";
            this.GroupRef2.Size = new System.Drawing.Size(388, 303);
            this.GroupRef2.TabIndex = 7;
            this.GroupRef2.TabStop = false;
            this.GroupRef2.Text = "Reference";
            // 
            // flowLayoutPanel1
            // 
            this.flowLayoutPanel1.AutoScroll = true;
            this.flowLayoutPanel1.Location = new System.Drawing.Point(3, 17);
            this.flowLayoutPanel1.Margin = new System.Windows.Forms.Padding(2);
            this.flowLayoutPanel1.Name = "flowLayoutPanel1";
            this.flowLayoutPanel1.Padding = new System.Windows.Forms.Padding(3);
            this.flowLayoutPanel1.Size = new System.Drawing.Size(380, 281);
            this.flowLayoutPanel1.TabIndex = 29;
            // 
            // TabSelector1
            // 
            this.TabSelector1.BaseTabControl = this.TabControl1;
            this.TabSelector1.CharacterCasing = MaterialSkin.Controls.MaterialTabSelector.CustomCharacterCasing.Normal;
            this.TabSelector1.Depth = 0;
            this.TabSelector1.Font = new System.Drawing.Font("Roboto", 14F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.TabSelector1.ForeColor = System.Drawing.SystemColors.Control;
            this.TabSelector1.Location = new System.Drawing.Point(20, 135);
            this.TabSelector1.Margin = new System.Windows.Forms.Padding(2);
            this.TabSelector1.MouseState = MaterialSkin.MouseState.HOVER;
            this.TabSelector1.Name = "TabSelector1";
            this.TabSelector1.Size = new System.Drawing.Size(365, 30);
            this.TabSelector1.TabIndex = 33;
            this.TabSelector1.TabIndicatorHeight = 3;
            this.TabSelector1.Text = "TabSelector1";
            // 
            // TextBoxInput2
            // 
            this.TextBoxInput2.AnimateReadOnly = false;
            this.TextBoxInput2.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.TextBoxInput2.Depth = 0;
            this.TextBoxInput2.Font = new System.Drawing.Font("Roboto", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.TextBoxInput2.LeadingIcon = null;
            this.TextBoxInput2.Location = new System.Drawing.Point(856, 126);
            this.TextBoxInput2.MaxLength = 50;
            this.TextBoxInput2.MouseState = MaterialSkin.MouseState.OUT;
            this.TextBoxInput2.Multiline = false;
            this.TextBoxInput2.Name = "TextBoxInput2";
            this.TextBoxInput2.Size = new System.Drawing.Size(147, 50);
            this.TextBoxInput2.TabIndex = 11112;
            this.TextBoxInput2.Text = "";
            this.TextBoxInput2.TrailingIcon = null;
            // 
            // BtnStart2
            // 
            this.BtnStart2.AutoSize = false;
            this.BtnStart2.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnStart2.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnStart2.Depth = 0;
            this.BtnStart2.HighEmphasis = true;
            this.BtnStart2.Icon = null;
            this.BtnStart2.Location = new System.Drawing.Point(856, 80);
            this.BtnStart2.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnStart2.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnStart2.Name = "BtnStart2";
            this.BtnStart2.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnStart2.Size = new System.Drawing.Size(147, 40);
            this.BtnStart2.TabIndex = 11111;
            this.BtnStart2.Text = "Auto Login";
            this.BtnStart2.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnStart2.UseAccentColor = false;
            this.BtnStart2.UseVisualStyleBackColor = true;
            this.BtnStart2.Click += new System.EventHandler(this.BtnStart2_Click);
            // 
            // BtnOpenConfig1
            // 
            this.BtnOpenConfig1.AutoSize = false;
            this.BtnOpenConfig1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnOpenConfig1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnOpenConfig1.Depth = 0;
            this.BtnOpenConfig1.HighEmphasis = true;
            this.BtnOpenConfig1.Icon = null;
            this.BtnOpenConfig1.Location = new System.Drawing.Point(236, 73);
            this.BtnOpenConfig1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnOpenConfig1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnOpenConfig1.Name = "BtnOpenConfig1";
            this.BtnOpenConfig1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnOpenConfig1.Size = new System.Drawing.Size(67, 40);
            this.BtnOpenConfig1.TabIndex = 20;
            this.BtnOpenConfig1.Text = "Open Config";
            this.BtnOpenConfig1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnOpenConfig1.UseAccentColor = false;
            this.BtnOpenConfig1.UseVisualStyleBackColor = true;
            this.BtnOpenConfig1.Click += new System.EventHandler(this.BtnOpenConfig1_Click);
            // 
            // PicBox_Question
            // 
            this.PicBox_Question.Image = global::GateHelper.Properties.Resources.question;
            this.PicBox_Question.Location = new System.Drawing.Point(351, 653);
            this.PicBox_Question.Name = "PicBox_Question";
            this.PicBox_Question.Size = new System.Drawing.Size(35, 33);
            this.PicBox_Question.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            this.PicBox_Question.TabIndex = 95;
            this.PicBox_Question.TabStop = false;
            this.toolTip_Question1.SetToolTip(this.PicBox_Question, "C# Windows Forms based Selenium V");
            this.PicBox_Question.Click += new System.EventHandler(this.PicBox_Question_Click);
            // 
            // BtnStart1
            // 
            this.BtnStart1.AutoSize = false;
            this.BtnStart1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnStart1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnStart1.Depth = 0;
            this.BtnStart1.Font = new System.Drawing.Font("돋움", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.BtnStart1.HighEmphasis = true;
            this.BtnStart1.Icon = null;
            this.BtnStart1.Location = new System.Drawing.Point(17, 73);
            this.BtnStart1.Margin = new System.Windows.Forms.Padding(3, 4, 3, 4);
            this.BtnStart1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnStart1.Name = "BtnStart1";
            this.BtnStart1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnStart1.Size = new System.Drawing.Size(136, 40);
            this.BtnStart1.TabIndex = 22;
            this.BtnStart1.Text = "Start Operation";
            this.BtnStart1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnStart1.UseAccentColor = true;
            this.BtnStart1.UseVisualStyleBackColor = true;
            this.BtnStart1.Click += new System.EventHandler(this.BtnStart1_Click);
            // 
            // BtnReConfig1
            // 
            this.BtnReConfig1.AutoSize = false;
            this.BtnReConfig1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnReConfig1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnReConfig1.Depth = 0;
            this.BtnReConfig1.HighEmphasis = true;
            this.BtnReConfig1.Icon = null;
            this.BtnReConfig1.Location = new System.Drawing.Point(162, 73);
            this.BtnReConfig1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnReConfig1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnReConfig1.Name = "BtnReConfig1";
            this.BtnReConfig1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnReConfig1.Size = new System.Drawing.Size(67, 40);
            this.BtnReConfig1.TabIndex = 23;
            this.BtnReConfig1.Text = "Re Config";
            this.BtnReConfig1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnReConfig1.UseAccentColor = false;
            this.BtnReConfig1.UseVisualStyleBackColor = true;
            this.BtnReConfig1.Click += new System.EventHandler(this.BtnReConfig1_Click);
            // 
            // BtnOpenLog1
            // 
            this.BtnOpenLog1.AutoSize = false;
            this.BtnOpenLog1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnOpenLog1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnOpenLog1.Depth = 0;
            this.BtnOpenLog1.HighEmphasis = true;
            this.BtnOpenLog1.Icon = null;
            this.BtnOpenLog1.Location = new System.Drawing.Point(309, 73);
            this.BtnOpenLog1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnOpenLog1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnOpenLog1.Name = "BtnOpenLog1";
            this.BtnOpenLog1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnOpenLog1.Size = new System.Drawing.Size(67, 40);
            this.BtnOpenLog1.TabIndex = 24;
            this.BtnOpenLog1.Text = "Open Log";
            this.BtnOpenLog1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnOpenLog1.UseAccentColor = false;
            this.BtnOpenLog1.UseVisualStyleBackColor = true;
            this.BtnOpenLog1.Click += new System.EventHandler(this.BtnOpenLog1_Click);
            // 
            // lblDriverStatus
            // 
            this.lblDriverStatus.AutoSize = true;
            this.lblDriverStatus.Location = new System.Drawing.Point(24, 613);
            this.lblDriverStatus.Name = "lblDriverStatus";
            this.lblDriverStatus.Size = new System.Drawing.Size(37, 12);
            this.lblDriverStatus.TabIndex = 29;
            this.lblDriverStatus.Text = "Driver";
            // 
            // lblInternetStatus
            // 
            this.lblInternetStatus.AutoSize = true;
            this.lblInternetStatus.Location = new System.Drawing.Point(23, 583);
            this.lblInternetStatus.Name = "lblInternetStatus";
            this.lblInternetStatus.Size = new System.Drawing.Size(46, 12);
            this.lblInternetStatus.TabIndex = 30;
            this.lblInternetStatus.Text = "Internet";
            // 
            // BtnDashboard
            // 
            this.BtnDashboard.AutoSize = false;
            this.BtnDashboard.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnDashboard.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnDashboard.Depth = 0;
            this.BtnDashboard.HighEmphasis = true;
            this.BtnDashboard.Icon = null;
            this.BtnDashboard.Location = new System.Drawing.Point(213, 613);
            this.BtnDashboard.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnDashboard.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnDashboard.Name = "BtnDashboard";
            this.BtnDashboard.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnDashboard.Size = new System.Drawing.Size(95, 33);
            this.BtnDashboard.TabIndex = 37;
            this.BtnDashboard.Text = "DASHBOARD";
            this.BtnDashboard.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnDashboard.UseAccentColor = false;
            this.BtnDashboard.UseVisualStyleBackColor = true;
            this.BtnDashboard.Click += new System.EventHandler(this.BtnDashboard_Click);
            // 
            // BtnOption1
            // 
            this.BtnOption1.AutoSize = false;
            this.BtnOption1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnOption1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnOption1.Depth = 0;
            this.BtnOption1.HighEmphasis = true;
            this.BtnOption1.Icon = null;
            this.BtnOption1.Location = new System.Drawing.Point(314, 613);
            this.BtnOption1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnOption1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnOption1.Name = "BtnOption1";
            this.BtnOption1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnOption1.Size = new System.Drawing.Size(70, 33);
            this.BtnOption1.TabIndex = 38;
            this.BtnOption1.Text = "OPTION";
            this.BtnOption1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnOption1.UseAccentColor = false;
            this.BtnOption1.UseVisualStyleBackColor = true;
            this.BtnOption1.Click += new System.EventHandler(this.BtnOption1_Click);
            // 
            // lblPopupStatus
            // 
            this.lblPopupStatus.AutoSize = true;
            this.lblPopupStatus.Location = new System.Drawing.Point(24, 643);
            this.lblPopupStatus.Name = "lblPopupStatus";
            this.lblPopupStatus.Size = new System.Drawing.Size(40, 12);
            this.lblPopupStatus.TabIndex = 45;
            this.lblPopupStatus.Text = "Detect";
            // 
            // BtnSend1
            // 
            this.BtnSend1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnSend1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnSend1.Depth = 0;
            this.BtnSend1.HighEmphasis = true;
            this.BtnSend1.Icon = null;
            this.BtnSend1.Location = new System.Drawing.Point(953, 174);
            this.BtnSend1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnSend1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnSend1.Name = "BtnSend1";
            this.BtnSend1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnSend1.Size = new System.Drawing.Size(81, 36);
            this.BtnSend1.TabIndex = 97;
            this.BtnSend1.Text = "BC Send";
            this.BtnSend1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnSend1.UseAccentColor = false;
            this.BtnSend1.UseVisualStyleBackColor = true;
            // 
            // BtnRec1
            // 
            this.BtnRec1.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnRec1.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnRec1.Depth = 0;
            this.BtnRec1.HighEmphasis = true;
            this.BtnRec1.Icon = null;
            this.BtnRec1.Location = new System.Drawing.Point(874, 174);
            this.BtnRec1.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnRec1.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnRec1.Name = "BtnRec1";
            this.BtnRec1.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnRec1.Size = new System.Drawing.Size(71, 36);
            this.BtnRec1.TabIndex = 98;
            this.BtnRec1.Text = "BC Rec";
            this.BtnRec1.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnRec1.UseAccentColor = false;
            this.BtnRec1.UseVisualStyleBackColor = true;
            // 
            // lblUDPStatus
            // 
            this.lblUDPStatus.AutoSize = true;
            this.lblUDPStatus.Location = new System.Drawing.Point(24, 672);
            this.lblUDPStatus.Name = "lblUDPStatus";
            this.lblUDPStatus.Size = new System.Drawing.Size(29, 12);
            this.lblUDPStatus.TabIndex = 99;
            this.lblUDPStatus.Text = "UDP";
            // 
            // lblVersion
            // 
            this.lblVersion.AutoSize = true;
            this.lblVersion.Location = new System.Drawing.Point(4, 3);
            this.lblVersion.Name = "lblVersion";
            this.lblVersion.Size = new System.Drawing.Size(48, 12);
            this.lblVersion.TabIndex = 100;
            this.lblVersion.Text = "Version";
            // 
            // LblResetUI
            // 
            this.LblResetUI.AutoSize = true;
            this.LblResetUI.BackColor = System.Drawing.Color.Transparent;
            this.LblResetUI.Cursor = System.Windows.Forms.Cursors.Hand;
            this.LblResetUI.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(129)));
            this.LblResetUI.ForeColor = System.Drawing.Color.White;
            this.LblResetUI.Location = new System.Drawing.Point(413, 3);
            this.LblResetUI.Name = "LblResetUI";
            this.LblResetUI.Size = new System.Drawing.Size(32, 21);
            this.LblResetUI.TabIndex = 201;
            this.LblResetUI.Text = "🔄";
            this.LblResetUI.Click += new System.EventHandler(this.BtnResetUI_Click);
            // 
            // BtnOpenLog2
            // 
            this.BtnOpenLog2.AutoSize = false;
            this.BtnOpenLog2.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnOpenLog2.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnOpenLog2.Depth = 0;
            this.BtnOpenLog2.Enabled = false;
            this.BtnOpenLog2.HighEmphasis = true;
            this.BtnOpenLog2.Icon = null;
            this.BtnOpenLog2.Location = new System.Drawing.Point(767, 554);
            this.BtnOpenLog2.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnOpenLog2.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnOpenLog2.Name = "BtnOpenLog2";
            this.BtnOpenLog2.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnOpenLog2.Size = new System.Drawing.Size(56, 26);
            this.BtnOpenLog2.TabIndex = 101;
            this.BtnOpenLog2.Text = "Log";
            this.BtnOpenLog2.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnOpenLog2.UseAccentColor = false;
            this.BtnOpenLog2.UseVisualStyleBackColor = true;
            this.BtnOpenLog2.Click += new System.EventHandler(this.BtnOpenLog2_Click);
            // 
            // notifyIcon1
            // 
            this.notifyIcon1.Icon = ((System.Drawing.Icon)(resources.GetObject("notifyIcon1.Icon")));
            this.notifyIcon1.Text = "notifyIcon1";
            // 
            // TxtQuickSearch
            // 
            this.TxtQuickSearch.AnimateReadOnly = false;
            this.TxtQuickSearch.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
            this.TxtQuickSearch.CharacterCasing = System.Windows.Forms.CharacterCasing.Normal;
            this.TxtQuickSearch.Depth = 0;
            this.TxtQuickSearch.Font = new System.Drawing.Font("Microsoft Sans Serif", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel);
            this.TxtQuickSearch.HideSelection = true;
            this.TxtQuickSearch.ImeMode = System.Windows.Forms.ImeMode.NoControl;
            this.TxtQuickSearch.LeadingIcon = null;
            this.TxtQuickSearch.Location = new System.Drawing.Point(118, 549);
            this.TxtQuickSearch.Margin = new System.Windows.Forms.Padding(2);
            this.TxtQuickSearch.MaxLength = 32767;
            this.TxtQuickSearch.MouseState = MaterialSkin.MouseState.OUT;
            this.TxtQuickSearch.Name = "TxtQuickSearch";
            this.TxtQuickSearch.PasswordChar = '\0';
            this.TxtQuickSearch.PrefixSuffixText = null;
            this.TxtQuickSearch.ReadOnly = false;
            this.TxtQuickSearch.RightToLeft = System.Windows.Forms.RightToLeft.No;
            this.TxtQuickSearch.SelectedText = "";
            this.TxtQuickSearch.SelectionLength = 0;
            this.TxtQuickSearch.SelectionStart = 0;
            this.TxtQuickSearch.ShortcutsEnabled = true;
            this.TxtQuickSearch.Size = new System.Drawing.Size(135, 48);
            this.TxtQuickSearch.TabIndex = 104;
            this.TxtQuickSearch.TabStop = false;
            this.TxtQuickSearch.TextAlign = System.Windows.Forms.HorizontalAlignment.Left;
            this.TxtQuickSearch.TrailingIcon = null;
            this.TxtQuickSearch.UseSystemPasswordChar = false;
            this.TxtQuickSearch.KeyDown += new System.Windows.Forms.KeyEventHandler(this.TxtQuickSearch_KeyDown);
            // 
            // BtnQuickConnect
            // 
            this.BtnQuickConnect.AutoSize = false;
            this.BtnQuickConnect.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnQuickConnect.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnQuickConnect.Depth = 0;
            this.BtnQuickConnect.Enabled = false;
            this.BtnQuickConnect.HighEmphasis = true;
            this.BtnQuickConnect.Icon = null;
            this.BtnQuickConnect.Location = new System.Drawing.Point(263, 547);
            this.BtnQuickConnect.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnQuickConnect.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnQuickConnect.Name = "BtnQuickConnect";
            this.BtnQuickConnect.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnQuickConnect.Size = new System.Drawing.Size(121, 50);
            this.BtnQuickConnect.TabIndex = 105;
            this.BtnQuickConnect.Text = "Connect";
            this.BtnQuickConnect.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnQuickConnect.UseAccentColor = false;
            this.BtnQuickConnect.UseVisualStyleBackColor = true;
            this.BtnQuickConnect.Click += new System.EventHandler(this.BtnQuickConnect_Click);
            // 
            // BtnLogValidator
            // 
            this.BtnLogValidator.AutoSize = false;
            this.BtnLogValidator.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BtnLogValidator.Density = MaterialSkin.Controls.MaterialButton.MaterialButtonDensity.Default;
            this.BtnLogValidator.Depth = 0;
            this.BtnLogValidator.Enabled = false;
            this.BtnLogValidator.HighEmphasis = true;
            this.BtnLogValidator.Icon = null;
            this.BtnLogValidator.Location = new System.Drawing.Point(831, 547);
            this.BtnLogValidator.Margin = new System.Windows.Forms.Padding(4, 6, 4, 6);
            this.BtnLogValidator.MouseState = MaterialSkin.MouseState.HOVER;
            this.BtnLogValidator.Name = "BtnLogValidator";
            this.BtnLogValidator.NoAccentTextColor = System.Drawing.Color.Empty;
            this.BtnLogValidator.Size = new System.Drawing.Size(88, 33);
            this.BtnLogValidator.TabIndex = 106;
            this.BtnLogValidator.Text = "Validator";
            this.BtnLogValidator.Type = MaterialSkin.Controls.MaterialButton.MaterialButtonType.Contained;
            this.BtnLogValidator.UseAccentColor = false;
            this.BtnLogValidator.UseVisualStyleBackColor = true;
            this.BtnLogValidator.Click += new System.EventHandler(this.BtnLV_Click);
            // 
            // PicBox_Arrow
            // 
            this.PicBox_Arrow.Image = global::GateHelper.Properties.Resources.arrow_right;
            this.PicBox_Arrow.Location = new System.Drawing.Point(269, 653);
            this.PicBox_Arrow.Name = "PicBox_Arrow";
            this.PicBox_Arrow.Size = new System.Drawing.Size(35, 33);
            this.PicBox_Arrow.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            this.PicBox_Arrow.TabIndex = 26;
            this.PicBox_Arrow.TabStop = false;
            this.PicBox_Arrow.Click += new System.EventHandler(this.PicBox_Arrow_Click);
            // 
            // PicBox_Setting
            // 
            this.PicBox_Setting.Image = global::GateHelper.Properties.Resources.sun;
            this.PicBox_Setting.Location = new System.Drawing.Point(310, 653);
            this.PicBox_Setting.Name = "PicBox_Setting";
            this.PicBox_Setting.Size = new System.Drawing.Size(35, 33);
            this.PicBox_Setting.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            this.PicBox_Setting.TabIndex = 25;
            this.PicBox_Setting.TabStop = false;
            this.PicBox_Setting.Click += new System.EventHandler(this.PicBox_Setting_Click);
            // 
            // MainUI
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.SystemColors.Control;
            this.ClientSize = new System.Drawing.Size(1114, 714);
            this.Controls.Add(this.BtnLogValidator);
            this.Controls.Add(this.BtnQuickConnect);
            this.Controls.Add(this.TxtQuickSearch);
            this.Controls.Add(this.BtnOpenLog2);
            this.Controls.Add(this.LblResetUI);
            this.Controls.Add(this.lblVersion);
            this.Controls.Add(this.lblUDPStatus);
            this.Controls.Add(this.BtnRec1);
            this.Controls.Add(this.BtnSend1);
            this.Controls.Add(this.lblPopupStatus);
            this.Controls.Add(this.BtnOption1);
            this.Controls.Add(this.BtnDashboard);
            this.Controls.Add(this.lblInternetStatus);
            this.Controls.Add(this.lblDriverStatus);
            this.Controls.Add(this.PicBox_Arrow);
            this.Controls.Add(this.PicBox_Setting);
            this.Controls.Add(this.BtnOpenLog1);
            this.Controls.Add(this.BtnReConfig1);
            this.Controls.Add(this.BtnStart1);
            this.Controls.Add(this.PicBox_Question);
            this.Controls.Add(this.BtnOpenConfig1);
            this.Controls.Add(this.BtnStart2);
            this.Controls.Add(this.TextBoxInput2);
            this.Controls.Add(this.TabSelector1);
            this.Controls.Add(this.TabControl1);
            this.Controls.Add(this.BtnRDP1);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Margin = new System.Windows.Forms.Padding(2);
            this.Name = "MainUI";
            this.Padding = new System.Windows.Forms.Padding(2, 43, 2, 2);
            this.Sizable = false;
            this.Text = "GATE HELPER";
            this.Load += new System.EventHandler(this.MainUI_Load);
            this.GroupConnect1.ResumeLayout(false);
            this.GroupPreset1.ResumeLayout(false);
            this.GroupFav1.ResumeLayout(false);
            this.TabControl1.ResumeLayout(false);
            this.tabPage1.ResumeLayout(false);
            this.GroupManagement1.ResumeLayout(false);
            this.tabPage4.ResumeLayout(false);
            this.tabPage4.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.OlvServerList)).EndInit();
            this.ListViewContext1.ResumeLayout(false);
            this.tabPage3.ResumeLayout(false);
            this.groupBox1.ResumeLayout(false);
            this.GroupRef2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.PicBox_Question)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.PicBox_Arrow)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.PicBox_Setting)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private MaterialSkin.Controls.MaterialButton BtnRDP1;
        private MaterialSkin.Controls.MaterialButton BtnSearch1;
        private System.Windows.Forms.GroupBox GroupConnect1;
        private MaterialSkin.Controls.MaterialTabControl TabControl1;
        private System.Windows.Forms.TabPage tabPage1;
        private MaterialSkin.Controls.MaterialTabSelector TabSelector1;
        private MaterialSkin.Controls.MaterialButton BtnConnect1;
        private MaterialSkin.Controls.MaterialTextBox2 TxtSearch1;
        private MaterialSkin.Controls.MaterialComboBox ComboBoxServerList1;
        private MaterialSkin.Controls.MaterialButton BtnLoadServers1;
        private MaterialSkin.Controls.MaterialButton BtnFav1;
        private MaterialSkin.Controls.MaterialButton BtnFav2;
        private MaterialSkin.Controls.MaterialButton BtnFav3;
        private MaterialSkin.Controls.MaterialButton BtnStart2;
        private MaterialSkin.Controls.MaterialTextBox TextBoxInput2;
        private System.Windows.Forms.GroupBox GroupFav1;
        private MaterialSkin.Controls.MaterialButton BtnOpenConfig1;
        private System.Windows.Forms.ToolTip toolTip_Question1;
        private System.Windows.Forms.PictureBox PicBox_Question;
        private System.Windows.Forms.ToolTip toolTip_FavOneClickConnect1;
        private MaterialSkin.Controls.MaterialButton BtnStart1;
        private MaterialSkin.Controls.MaterialButton BtnReConfig1;
        private MaterialSkin.Controls.MaterialButton BtnOpenLog1;
        private System.Windows.Forms.PictureBox PicBox_Setting;
        private System.Windows.Forms.PictureBox PicBox_Arrow;
        private System.Windows.Forms.TabPage tabPage3;
        private System.Windows.Forms.TabPage tabPage4;
        private System.Windows.Forms.GroupBox GroupRef2;
        private System.Windows.Forms.FlowLayoutPanel flowLayoutPanel1;
        private MaterialSkin.Controls.MaterialButton BtnOpenImages1;
        private MaterialSkin.Controls.MaterialButton BtnReloadImages1;
        private MaterialSkin.Controls.MaterialButton dummyControlOutsideTab;
        private System.Windows.Forms.Label lblDriverStatus;
        private System.Windows.Forms.Label lblInternetStatus;
        private System.Windows.Forms.ContextMenuStrip ListViewContext1;
        private System.Windows.Forms.ToolStripMenuItem MenuItem1_Delete;
        private System.Windows.Forms.ToolStripMenuItem MenuItem2_Favorite;
        private MaterialSkin.Controls.MaterialButton BtnOption1;
        private System.Windows.Forms.Label lblPopupStatus;
        private System.Windows.Forms.TextBox txtMemoEditor;
        private BrightIdeasSoftware.ObjectListView OlvServerList;
        private BrightIdeasSoftware.OLVColumn LastConnected;
        private BrightIdeasSoftware.OLVColumn Memo;
        private BrightIdeasSoftware.OLVColumn IsFavorite;
        private BrightIdeasSoftware.OLVColumn IsInUse;
        private BrightIdeasSoftware.OLVColumn ServerName;
        private System.Windows.Forms.GroupBox GroupPreset1;
        private MaterialSkin.Controls.MaterialButton BtnPreset1;
        private MaterialSkin.Controls.MaterialButton BtnPreset2;
        private MaterialSkin.Controls.MaterialButton BtnSend1;
        private MaterialSkin.Controls.MaterialButton BtnRec1;
        private System.Windows.Forms.Label lblUDPStatus;
        private System.Windows.Forms.Label lblVersion;
        private System.Windows.Forms.Label LblResetUI;
        private MaterialSkin.Controls.MaterialButton BtnOpenLog2;
        private MaterialSkin.Controls.MaterialButton BtnWorkLog1;
        private System.Windows.Forms.NotifyIcon notifyIcon1;
        private MaterialSkin.Controls.MaterialButton btnAiTrend;
        private MaterialSkin.Controls.MaterialButton BtnStartManagement;
        private System.Windows.Forms.GroupBox GroupManagement1;
        private MaterialSkin.Controls.MaterialButton BtnMoveVariable;
        private MaterialSkin.Controls.MaterialButton BtnStoCollect;
        private MaterialSkin.Controls.MaterialButton BtnPauseCollect;
        private MaterialSkin.Controls.MaterialTextBox2 TxtQuickSearch;
        private MaterialSkin.Controls.MaterialButton BtnQuickConnect;
        private MaterialSkin.Controls.MaterialButton BtnStopCollect;
        private System.Windows.Forms.FlowLayoutPanel flowLayoutPanel_DropZone;
        private System.Windows.Forms.GroupBox groupBox1;
        private MaterialSkin.Controls.MaterialButton BtnLogValidator;
        private MaterialSkin.Controls.MaterialButton BtnMgmtAnalyzer;
        private MaterialSkin.Controls.MaterialButton BtnDashboard;
    }
}

