using System;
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
        /// [SEC9] 조작된 시나리오 패턴 + 긴 로그 줄 조합에서의 ReDoS/멈춤 방지를 위한 기본 매칭 타임아웃 (200ms).
        /// </summary>
        public static readonly TimeSpan DefaultMatchTimeout = TimeSpan.FromMilliseconds(200);

        private static readonly Regex _consecutiveEscapedWildcards = new Regex(
            @"(?:\\\*)+",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// 와일드카드(*) 기반 마스킹 패턴을 전체 줄 매칭(^...$) 정규식 문자열로 변환합니다.
        /// 연속된 와일드카드(** 이상)는 단일 비탐욕 매칭(.*?)으로 축약해 불필요한 백트래킹을 줄입니다.
        /// 빈 패턴이거나 공백만 있는 경우 null을 반환하여 전체 로그 오매칭을 차단합니다.
        /// </summary>
        public static string BuildRegexPattern(string scenarioPattern)
        {
            if (string.IsNullOrWhiteSpace(scenarioPattern))
                return null;

            string escaped = Regex.Escape(scenarioPattern);
            string collapsed = _consecutiveEscapedWildcards.Replace(escaped, ".*?");
            return $"^{collapsed}$";
        }

        /// <summary>
        /// 마스킹 패턴에서 200ms 타임아웃이 적용된 컴파일 Regex 인스턴스를 생성합니다.
        /// 패턴이 비어 있으면 null을 반환합니다.
        /// </summary>
        public static Regex BuildRegex(string scenarioPattern)
        {
            return BuildRegex(scenarioPattern, DefaultMatchTimeout);
        }

        /// <summary>
        /// 마스킹 패턴에서 지정된 타임아웃이 적용된 컴파일 Regex 인스턴스를 생성합니다.
        /// </summary>
        public static Regex BuildRegex(string scenarioPattern, TimeSpan matchTimeout)
        {
            string pattern = BuildRegexPattern(scenarioPattern);
            if (string.IsNullOrEmpty(pattern))
                return null;

            return new Regex(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant, matchTimeout);
        }

        /// <summary>
        /// 컴파일된 Regex와 로그 메시지를 안전하게 비교합니다.
        /// [SEC9] 정규식 매칭 타임아웃 발생 시 예외로 검증이 중단되지 않고 미매칭(false)으로 처리합니다.
        /// </summary>
        public static bool IsMatch(Regex compiledRegex, string logMessage)
        {
            if (compiledRegex == null || logMessage == null)
                return false;

            try
            {
                return compiledRegex.IsMatch(logMessage);
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }
    }
}
