using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper
{
    internal readonly struct QuickSearchDropdownPalette
    {
        public readonly bool IsLight;
        public readonly Color BackColor;
        public readonly Color SelectedBackColor;
        public readonly Color DividerColor;
        public readonly Color KeywordColor;
        public readonly Color SubColor;
        public readonly Color ServerColor;
        public readonly Color NoticeTitleColor;
        public readonly Color NoticeSubColor;

        public QuickSearchDropdownPalette(
            bool isLight,
            Color backColor,
            Color selectedBackColor,
            Color dividerColor,
            Color keywordColor,
            Color subColor,
            Color serverColor,
            Color noticeTitleColor,
            Color noticeSubColor)
        {
            IsLight = isLight;
            BackColor = backColor;
            SelectedBackColor = selectedBackColor;
            DividerColor = dividerColor;
            KeywordColor = keywordColor;
            SubColor = subColor;
            ServerColor = serverColor;
            NoticeTitleColor = noticeTitleColor;
            NoticeSubColor = noticeSubColor;
        }
    }

    /// <summary>
    /// QuickSearchDropdown의 10종 테마 팔레트 매핑 및 입력 일치 구간 Bold 하이라이트 렌더링을 전담합니다.
    /// </summary>
    internal static class QuickSearchDropdownRenderer
    {
        public static QuickSearchDropdownPalette GetPalette(AppThemeMode mode)
        {
            switch (mode)
            {
                case AppThemeMode.Light:
                    return new QuickSearchDropdownPalette(
                        true,
                        Color.FromArgb(250, 251, 253),
                        Color.FromArgb(224, 235, 252),
                        Color.FromArgb(226, 232, 240),
                        Color.FromArgb(30, 58, 138),
                        Color.FromArgb(15, 118, 110),
                        Color.FromArgb(15, 23, 42),
                        Color.FromArgb(51, 65, 85),
                        Color.FromArgb(100, 116, 139));

                case AppThemeMode.RetroPaper:
                    return new QuickSearchDropdownPalette(
                        true,
                        Color.FromArgb(247, 246, 241),
                        Color.FromArgb(226, 229, 238),
                        Color.FromArgb(218, 214, 204),
                        Color.FromArgb(43, 51, 72),
                        Color.FromArgb(176, 42, 65),
                        Color.FromArgb(31, 36, 48),
                        Color.FromArgb(43, 51, 72),
                        Color.FromArgb(107, 114, 128));

                case AppThemeMode.Sage:
                    return new QuickSearchDropdownPalette(
                        true,
                        Color.FromArgb(243, 247, 245),
                        Color.FromArgb(217, 232, 226),
                        Color.FromArgb(209, 222, 216),
                        Color.FromArgb(45, 79, 68),
                        Color.FromArgb(168, 72, 42),
                        Color.FromArgb(26, 40, 35),
                        Color.FromArgb(45, 79, 68),
                        Color.FromArgb(95, 116, 108));

                case AppThemeMode.Nord:
                    return new QuickSearchDropdownPalette(
                        false,
                        Color.FromArgb(46, 52, 64),
                        Color.FromArgb(67, 76, 94),
                        Color.FromArgb(59, 66, 82),
                        Color.FromArgb(136, 192, 208),
                        Color.FromArgb(163, 190, 140),
                        Color.FromArgb(236, 239, 244),
                        Color.FromArgb(216, 222, 233),
                        Color.FromArgb(148, 163, 184));

                case AppThemeMode.Forest:
                    return new QuickSearchDropdownPalette(
                        false,
                        Color.FromArgb(19, 40, 31),
                        Color.FromArgb(35, 74, 56),
                        Color.FromArgb(32, 60, 47),
                        Color.FromArgb(116, 198, 157),
                        Color.FromArgb(250, 204, 21),
                        Color.FromArgb(236, 253, 245),
                        Color.FromArgb(209, 250, 229),
                        Color.FromArgb(134, 179, 158));

                case AppThemeMode.Amber:
                    return new QuickSearchDropdownPalette(
                        false,
                        Color.FromArgb(41, 33, 28),
                        Color.FromArgb(74, 57, 45),
                        Color.FromArgb(62, 49, 41),
                        Color.FromArgb(251, 191, 36),
                        Color.FromArgb(253, 186, 116),
                        Color.FromArgb(254, 243, 199),
                        Color.FromArgb(245, 232, 214),
                        Color.FromArgb(186, 164, 145));

                case AppThemeMode.Cyan:
                    return new QuickSearchDropdownPalette(
                        false,
                        Color.FromArgb(14, 22, 36),
                        Color.FromArgb(25, 50, 78),
                        Color.FromArgb(30, 46, 68),
                        Color.FromArgb(56, 189, 248),
                        Color.FromArgb(110, 231, 183),
                        Color.White,
                        Color.FromArgb(224, 242, 254),
                        Color.FromArgb(148, 163, 184));

                case AppThemeMode.Violet:
                    return new QuickSearchDropdownPalette(
                        false,
                        Color.FromArgb(20, 17, 38),
                        Color.FromArgb(46, 38, 82),
                        Color.FromArgb(40, 35, 68),
                        Color.FromArgb(196, 181, 253),
                        Color.FromArgb(125, 211, 252),
                        Color.White,
                        Color.FromArgb(237, 233, 254),
                        Color.FromArgb(167, 158, 196));

                case AppThemeMode.Emerald:
                    return new QuickSearchDropdownPalette(
                        false,
                        Color.FromArgb(12, 28, 25),
                        Color.FromArgb(24, 58, 52),
                        Color.FromArgb(25, 48, 44),
                        Color.FromArgb(52, 211, 153),
                        Color.FromArgb(125, 211, 252),
                        Color.White,
                        Color.FromArgb(209, 250, 229),
                        Color.FromArgb(140, 178, 170));

                case AppThemeMode.Dark:
                default:
                    return new QuickSearchDropdownPalette(
                        false,
                        Color.FromArgb(20, 25, 35),
                        Color.FromArgb(35, 59, 94),
                        Color.FromArgb(42, 52, 70),
                        Color.FromArgb(255, 209, 102),
                        Color.FromArgb(110, 231, 183),
                        Color.White,
                        Color.FromArgb(226, 232, 240),
                        Color.FromArgb(148, 163, 184));
            }
        }

        /// <summary>
        /// #14: 공백 정규화(#4)와 일치하는 원본 문자열 내 매칭 구간(start, length)을 계산합니다.
        /// 보이는 항목(최대 4건)의 OnDrawItem에서만 호출되어 실시간 부하가 거의 없습니다.
        /// </summary>
        internal static bool FindNormalizedMatchSpan(string raw, string normalizedQuery, out int matchStart, out int matchLength)
        {
            matchStart = -1;
            matchLength = 0;
            if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(normalizedQuery)) return false;

            var normChars = new List<char>(raw.Length);
            var rawStartMap = new List<int>(raw.Length);
            var rawEndMap = new List<int>(raw.Length);

            int i = 0;
            while (i < raw.Length)
            {
                if (char.IsWhiteSpace(raw[i]))
                {
                    int wsStart = i;
                    while (i < raw.Length && char.IsWhiteSpace(raw[i])) i++;
                    if (normChars.Count > 0 && i < raw.Length)
                    {
                        normChars.Add(' ');
                        rawStartMap.Add(wsStart);
                        rawEndMap.Add(i);
                    }
                }
                else
                {
                    normChars.Add(char.ToLowerInvariant(raw[i]));
                    rawStartMap.Add(i);
                    rawEndMap.Add(i + 1);
                    i++;
                }
            }

            if (normChars.Count < normalizedQuery.Length) return false;
            string normStr = new string(normChars.ToArray());
            int idx = normStr.IndexOf(normalizedQuery, StringComparison.Ordinal);
            if (idx < 0) return false;

            int endNormIdx = idx + normalizedQuery.Length - 1;
            matchStart = rawStartMap[idx];
            matchLength = rawEndMap[endNormIdx] - matchStart;
            return matchLength > 0;
        }

        internal static void DrawHighlightedLeftText(
            Graphics g,
            string text,
            string normalizedQuery,
            Font regFont,
            Font boldFont,
            Rectangle rect,
            Color color)
        {
            if (string.IsNullOrEmpty(text) || rect.Width <= 0) return;

            const TextFormatFlags baseFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            if (!FindNormalizedMatchSpan(text, normalizedQuery, out int start, out int len))
            {
                TextRenderer.DrawText(g, text, regFont, rect, color,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }

            string prefix = start > 0 ? text.Substring(0, start) : string.Empty;
            string match = text.Substring(start, len);
            string suffix = (start + len < text.Length) ? text.Substring(start + len) : string.Empty;

            int curX = rect.X;
            int remW = rect.Width;

            if (prefix.Length > 0 && remW > 0)
            {
                int w = TextRenderer.MeasureText(g, prefix, regFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
                if (w >= remW)
                {
                    TextRenderer.DrawText(g, prefix, regFont, new Rectangle(curX, rect.Y, remW, rect.Height), color,
                        baseFlags | TextFormatFlags.EndEllipsis);
                    return;
                }
                TextRenderer.DrawText(g, prefix, regFont, new Rectangle(curX, rect.Y, w, rect.Height), color, baseFlags);
                curX += w;
                remW -= w;
            }

            if (match.Length > 0 && remW > 0)
            {
                int w = TextRenderer.MeasureText(g, match, boldFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
                if (w >= remW || suffix.Length == 0)
                {
                    TextRenderer.DrawText(g, match, boldFont, new Rectangle(curX, rect.Y, remW, rect.Height), color,
                        baseFlags | TextFormatFlags.EndEllipsis);
                    return;
                }
                TextRenderer.DrawText(g, match, boldFont, new Rectangle(curX, rect.Y, w, rect.Height), color, baseFlags);
                curX += w;
                remW -= w;
            }

            if (suffix.Length > 0 && remW > 0)
            {
                TextRenderer.DrawText(g, suffix, regFont, new Rectangle(curX, rect.Y, remW, rect.Height), color,
                    baseFlags | TextFormatFlags.EndEllipsis);
            }
        }

        internal static void DrawHighlightedRightServerText(
            Graphics g,
            string serverName,
            string normalizedQuery,
            Font regFont,
            Font boldFont,
            Rectangle rect,
            Color color)
        {
            string arrow = "➔ ";
            string srv = serverName ?? string.Empty;
            string full = arrow + srv;
            if (rect.Width <= 0) return;

            const TextFormatFlags baseFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            if (!FindNormalizedMatchSpan(srv, normalizedQuery, out int start, out int len))
            {
                TextRenderer.DrawText(g, full, regFont, rect, color,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }

            string prefix = arrow + (start > 0 ? srv.Substring(0, start) : string.Empty);
            string match = srv.Substring(start, len);
            string suffix = (start + len < srv.Length) ? srv.Substring(start + len) : string.Empty;

            int wPre = TextRenderer.MeasureText(g, prefix, regFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
            int wMatch = TextRenderer.MeasureText(g, match, boldFont, new Size(int.MaxValue, rect.Height), baseFlags).Width;
            int wSuf = suffix.Length > 0
                ? TextRenderer.MeasureText(g, suffix, regFont, new Size(int.MaxValue, rect.Height), baseFlags).Width
                : 0;
            int totalW = wPre + wMatch + wSuf;

            if (totalW <= rect.Width)
            {
                int curX = rect.Right - totalW;
                TextRenderer.DrawText(g, prefix, regFont, new Rectangle(curX, rect.Y, wPre, rect.Height), color, baseFlags);
                curX += wPre;
                TextRenderer.DrawText(g, match, boldFont, new Rectangle(curX, rect.Y, wMatch, rect.Height), color, baseFlags);
                curX += wMatch;
                if (suffix.Length > 0)
                {
                    TextRenderer.DrawText(g, suffix, regFont, new Rectangle(curX, rect.Y, wSuf, rect.Height), color, baseFlags);
                }
            }
            else
            {
                // 폭이 부족하면 좌측 기준 말줄임으로 깨짐 방지
                DrawHighlightedLeftText(g, full, normalizedQuery, regFont, boldFont, rect, color);
            }
        }

    }
}
