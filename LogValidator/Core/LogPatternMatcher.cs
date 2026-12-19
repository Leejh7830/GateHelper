using System.Text.RegularExpressions;

namespace GateHelper.LogValidator.Core
{
    /// <summary>
    /// 시나리오 마스킹 패턴(* 와일드카드)을 정규식으로 변환하는 공용 유틸리티.
    /// LogValidatorEngine(실제 검증)과 LogScenarioForm(편집기 미리보기)이
    /// 100% 동일한 매칭 규칙을 공유하도록 보장합니다.
    /// </summary>
    public static class LogPatternMatcher
    {
        /// <summary>
        /// 와일드카드(*) 기반 마스킹 패턴을 전체 줄 매칭(^...$) 정규식 문자열로 변환합니다.
        /// 빈 패턴이거나 공백만 있는 경우 null을 반환하여 전체 로그 오매칭을 차단합니다.
        /// </summary>
        public static string BuildRegexPattern(string scenarioPattern)
        {
            if (string.IsNullOrWhiteSpace(scenarioPattern))
                return null;

            string escaped = Regex.Escape(scenarioPattern);
            return $"^{escaped.Replace(@"\*", "(.*?)")}$";
        }

        /// <summary>
        /// 마스킹 패턴에서 컴파일된 Regex 인스턴스를 생성합니다.
        /// 패턴이 비어 있으면 null을 반환합니다.
        /// </summary>
        public static Regex BuildRegex(string scenarioPattern)
        {
            string pattern = BuildRegexPattern(scenarioPattern);
            if (string.IsNullOrEmpty(pattern))
                return null;

            return new Regex(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
        }

        /// <summary>
        /// 컴파일된 Regex와 로그 메시지를 안전하게 비교합니다.
        /// </summary>
        public static bool IsMatch(Regex compiledRegex, string logMessage)
        {
            if (compiledRegex == null || logMessage == null)
                return false;

            return compiledRegex.IsMatch(logMessage);
        }
    }
}
