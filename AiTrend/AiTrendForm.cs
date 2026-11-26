using System;
using System.Drawing;
using System.Windows.Forms;
using MaterialSkin;
using MaterialSkin.Controls;

namespace GateHelper.AiTrend
{
    public partial class AiTrendForm : MaterialForm
    {
        private readonly MaterialSkinManager materialSkinManager;
        private readonly AiTrendControl _aiTrendControl;

        public AiTrendForm()
        {
            InitializeComponent();

            materialSkinManager = MaterialSkinManager.Instance;
            materialSkinManager.AddFormToManage(this);

            // AI Trend 컨트롤 임베드
            _aiTrendControl = new AiTrendControl();
            _aiTrendControl.Dock = DockStyle.Fill;
            this.Controls.Add(_aiTrendControl);

            // 뒤로가기 버튼 클릭 시 창 닫기
            _aiTrendControl.btnBack.Click += (s, e) =>
            {
                this.Close();
            };

            // 창 크기 조절 시 안전 대응
            this.ResizeRedraw = true;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            bool isVis = this.Visible && this.WindowState != FormWindowState.Minimized;
            if (isVis)
            {
                try
                {
                    bool isDark = materialSkinManager.Theme == MaterialSkinManager.Themes.DARK;
                    _aiTrendControl?.ApplyTheme(isDark);
                }
                catch { }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
        }
    }
}
