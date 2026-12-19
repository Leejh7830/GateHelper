namespace GateHelper
{
    public class AppSettings
    {
        public bool RemoveDuplicates { get; set; }
        public bool AutoLogin { get; set; }
        public bool AutoScreenUnlock { get; set; }
        public bool TestMode { get; set; }
        public bool ServerClickConnect { get; set; }
        public bool UseUDP { get; set; }
        public bool SaveOption { get; set; }

        // 옵션: Start Operation 시 설정 파일의 비밀번호를 자동 암호화할지 여부
        public bool EncryptCredentialsOnStart { get; set; }

        // AI 샌드박스 옵션: Gemini API Key
        public string GeminiApiKey { get; set; }

        // AI 샌드박스 옵션: 프로그램 시작 시 AI 데일리 브리핑 백그라운드 자동 예열 여부
        public bool AutoPreloadAiTrend { get; set; }

        // 진단 옵션: 접속/로그인 구간별 성능(ms) 및 메모리/GDI 핸들 추이([PERF]) 로그 기록 (세션 한정, 프로그램 종료 시 초기화)
        [Newtonsoft.Json.JsonIgnore]
        public bool EnablePerfProfiling { get; set; }

        // RDP 오버레이 옵션: 활성 RDP 창 상단에 반투명 클릭 통과 서버명 배너 표시
        public bool ShowRdpServerBanner { get; set; }
        public string RdpBannerColor { get; set; }
        public string RdpBannerSize { get; set; }
        public int RdpBannerOpacity { get; set; }

        // 전역 단축키 옵션 (최초 기본 OFF, 기본 키 ScrollLock / Pause)
        public bool EnableRdpSwitcherHotkey { get; set; }
        public string RdpSwitcherHotkey { get; set; }
        public bool EnableBringMainHotkey { get; set; }
        public string BringMainHotkey { get; set; }

        public AppSettings() // 옵션 변수들
        {
            RemoveDuplicates = true;
            AutoLogin = false;
            AutoScreenUnlock = false;
            TestMode = false;
            ServerClickConnect = true;
            UseUDP = false;
            SaveOption = false;
            EncryptCredentialsOnStart = false;
            GeminiApiKey = "";
            AutoPreloadAiTrend = false;
            EnablePerfProfiling = true;
            ShowRdpServerBanner = false;
            RdpBannerColor = "Cyan";
            RdpBannerSize = "Medium";
            RdpBannerOpacity = 80;
            EnableRdpSwitcherHotkey = false;
            RdpSwitcherHotkey = "ScrollLock";
            EnableBringMainHotkey = false;
            BringMainHotkey = "Pause";
        }
    }
}
