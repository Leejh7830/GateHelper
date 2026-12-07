using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    public static class PresetManager
    {
        public enum Preset { None, A, B }

        /// <summary>
        /// 통합 계정 저장소(ServerCredentialManager)에서 프리셋 A/B를 읽어 적용합니다.
        /// silent == true인 경우(초기 자동 적용 등) 미설정이어도 팝업 알림을 띄우지 않습니다.
        /// </summary>
        public static bool TryApplyPreset(
            Preset preset,
            Control btnA,
            Control btnB,
            out string gateId,
            out string gatePw,
            bool silent = false)
        {
            gateId = null;
            gatePw = null;

            var entry = ServerCredentialManager.GetPreset(preset, decryptPassword: true);
            string id = entry?.UserId;
            string pw = entry?.Password;

            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrEmpty(pw))
            {
                if (!silent)
                {
                    string presetLabel = preset == Preset.A ? "Preset A" : "Preset B";
                    MessageBox.Show(
                        $"{presetLabel}의 ID/PW가 설정되어 있지 않습니다.\n[계정 관리] 버튼에서 ID/PW를 입력해 주세요.",
                        "알림",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                return false;
            }

            gateId = id;
            gatePw = pw;

            // UI 갱신은 Util_Control에 위임
            Util_Control.ApplyPresetSelection(btnA, btnB, preset == Preset.A, preset == Preset.B);

            LogMessage($"GateID/PW {preset} set.", Level.Info);
            return true;
        }
    }
}
