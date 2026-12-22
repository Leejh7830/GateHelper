using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace GateHelper.Dashboard
{
    #region [ 0. 대시보드 커스텀 컨트롤 전용 GDI+ 정적 캐시 ]
    /// <summary>
    /// 대시보드 커스텀 컨트롤 6종 전용 GDI+ 정적 캐시 (프레임당 GC 할당 0 보장)
    /// </summary>
    internal static class DashboardGdiCache
    {
        // 폰트 캐시
        public static readonly Font FontValueLarge = new Font("맑은 고딕", 13.5F, FontStyle.Bold);
        public static readonly Font FontBannerTitle = new Font("맑은 고딕", 11.5F, FontStyle.Bold);
        public static readonly Font FontTitleBold = new Font("맑은 고딕", 9.5F, FontStyle.Bold);
        public static readonly Font FontMainBold = new Font("맑은 고딕", 9.0F, FontStyle.Bold);
        public static readonly Font FontMainRegular = new Font("맑은 고딕", 9.0F, FontStyle.Regular);
        public static readonly Font FontSubBold = new Font("맑은 고딕", 8.5F, FontStyle.Bold);
        public static readonly Font FontSubRegular = new Font("맑은 고딕", 8.5F, FontStyle.Regular);
        public static readonly Font FontCatBold = new Font("맑은 고딕", 8.0F, FontStyle.Bold);
        public static readonly Font FontSmallBold = new Font("맑은 고딕", 7.5F, FontStyle.Bold);
        public static readonly Font FontSmallRegular = new Font("맑은 고딕", 7.5F, FontStyle.Regular);
        public static readonly Font FontHourRegular = new Font("맑은 고딕", 7.0F, FontStyle.Regular);
        public static readonly Font FontMicroRegular = new Font("맑은 고딕", 6.0F, FontStyle.Regular);

        // 3-테마 정적 팔레트 캐시 (Dark / Light / RetroPaper — 프레임당 GC 할당 0 보장)
        public sealed class ThemePalette
        {
            public SolidBrush BgCard;
            public SolidBrush BgDark;
            public SolidBrush BgContent;
            public SolidBrush TrendBg;
            public SolidBrush OffSegment;
            public SolidBrush TextTitle;
            public SolidBrush TextPrimary;
            public SolidBrush TextSecondary;
            public SolidBrush TextMuted;
            public SolidBrush AccentCyan;
            public SolidBrush AccentAmber;
            public SolidBrush CountFail;
            public Pen BorderOuter;
            public Pen BorderSoft;
            public Pen GridDot;
            public Pen TrackRing;
            public Pen TrackNoData;
            public Pen GoldHour;

            // Heatmap 전용
            public SolidBrush ToggleBgHover;
            public SolidBrush ToggleBgNormal;
            public Pen ToggleBorderHover;
            public Pen ToggleBorderNormal;
            public SolidBrush ToggleForeHover;
            public SolidBrush ToggleForeNormal;
            public SolidBrush[] GrassLevels;
            public Pen CardToday;
            public Pen CardHover;
            public Pen CardNormal;
            public SolidBrush DateToday;
            public SolidBrush DateNormal;
            public SolidBrush CountZero;
            public SolidBrush CountToday;
            public SolidBrush CountActive;
            public SolidBrush MicroActive;
            public SolidBrush MicroOff;
            public Pen MicroActivePen;
            public Pen MicroOffPen;
            public SolidBrush MicroTextActive;
            public SolidBrush MicroTextOff;
            public SolidBrush[] BlockLevels;
            public SolidBrush HourActive;
            public SolidBrush HourMuted;
        }

        private static readonly ThemePalette DarkPalette = new ThemePalette
        {
            BgCard = new SolidBrush(Color.FromArgb(40, 40, 44)),
            BgDark = new SolidBrush(Color.FromArgb(32, 32, 35)),
            BgContent = new SolidBrush(Color.FromArgb(37, 37, 40)),
            TrendBg = new SolidBrush(Color.FromArgb(32, 32, 36)),
            OffSegment = new SolidBrush(Color.FromArgb(60, 60, 65)),
            TextTitle = new SolidBrush(Color.Gainsboro),
            TextPrimary = new SolidBrush(Color.White),
            TextSecondary = new SolidBrush(Color.Silver),
            TextMuted = new SolidBrush(Color.DarkGray),
            AccentCyan = new SolidBrush(Color.FromArgb(0, 195, 255)),
            AccentAmber = new SolidBrush(Color.FromArgb(241, 196, 15)),
            CountFail = new SolidBrush(Color.FromArgb(240, 140, 130)),
            BorderOuter = new Pen(Color.FromArgb(65, 65, 70), 1),
            BorderSoft = new Pen(Color.FromArgb(60, 60, 65), 1),
            GridDot = new Pen(Color.FromArgb(48, 48, 54), 1) { DashStyle = DashStyle.Dot },
            TrackRing = new Pen(Color.FromArgb(45, 45, 50), 13),
            TrackNoData = new Pen(Color.FromArgb(55, 55, 60), 13),
            GoldHour = new Pen(Color.Gold, 1.5f),
            ToggleBgHover = new SolidBrush(Color.FromArgb(52, 54, 62)),
            ToggleBgNormal = new SolidBrush(Color.FromArgb(42, 43, 49)),
            ToggleBorderHover = new Pen(Color.FromArgb(0, 220, 255), 1f),
            ToggleBorderNormal = new Pen(Color.FromArgb(70, 72, 80), 1f),
            ToggleForeHover = new SolidBrush(Color.FromArgb(0, 240, 255)),
            ToggleForeNormal = new SolidBrush(Color.FromArgb(175, 185, 200)),
            GrassLevels = new[] {
                new SolidBrush(Color.FromArgb(40, 41, 46)),
                new SolidBrush(Color.FromArgb(23, 76, 44)),
                new SolidBrush(Color.FromArgb(30, 117, 59)),
                new SolidBrush(Color.FromArgb(39, 163, 79)),
                new SolidBrush(Color.FromArgb(50, 200, 96))
            },
            CardToday = new Pen(Color.FromArgb(0, 220, 255), 1.5f),
            CardHover = new Pen(Color.FromArgb(140, 160, 180), 1f),
            CardNormal = new Pen(Color.FromArgb(58, 60, 66), 1f),
            DateToday = new SolidBrush(Color.Cyan),
            DateNormal = new SolidBrush(Color.WhiteSmoke),
            CountZero = new SolidBrush(Color.Gray),
            CountToday = new SolidBrush(Color.Gold),
            CountActive = new SolidBrush(Color.LightGreen),
            MicroActive = new SolidBrush(Color.FromArgb(46, 204, 113)),
            MicroOff = new SolidBrush(Color.FromArgb(30, 31, 35)),
            MicroActivePen = new Pen(Color.FromArgb(30, 140, 75), 1f),
            MicroOffPen = new Pen(Color.FromArgb(48, 49, 54), 1f),
            MicroTextActive = new SolidBrush(Color.White),
            MicroTextOff = new SolidBrush(Color.DimGray),
            BlockLevels = new[] {
                new SolidBrush(Color.FromArgb(42, 43, 48)),
                new SolidBrush(Color.FromArgb(0, 110, 140)),
                new SolidBrush(Color.FromArgb(0, 180, 210)),
                new SolidBrush(Color.FromArgb(0, 240, 255))
            },
            HourActive = new SolidBrush(Color.Gold),
            HourMuted = new SolidBrush(Color.Gray)
        };

        private static readonly ThemePalette LightPalette = new ThemePalette
        {
            BgCard = new SolidBrush(Color.White),
            BgDark = new SolidBrush(Color.FromArgb(248, 250, 252)),
            BgContent = new SolidBrush(Color.White),
            TrendBg = new SolidBrush(Color.FromArgb(250, 251, 253)),
            OffSegment = new SolidBrush(Color.FromArgb(226, 232, 240)),
            TextTitle = new SolidBrush(Color.FromArgb(51, 65, 85)),
            TextPrimary = new SolidBrush(Color.FromArgb(15, 23, 42)),
            TextSecondary = new SolidBrush(Color.FromArgb(100, 116, 139)),
            TextMuted = new SolidBrush(Color.FromArgb(120, 134, 154)),
            AccentCyan = new SolidBrush(Color.FromArgb(2, 132, 199)),
            AccentAmber = new SolidBrush(Color.FromArgb(180, 83, 9)),
            CountFail = new SolidBrush(Color.FromArgb(220, 38, 38)),
            BorderOuter = new Pen(Color.FromArgb(216, 222, 230), 1),
            BorderSoft = new Pen(Color.FromArgb(222, 228, 236), 1),
            GridDot = new Pen(Color.FromArgb(226, 232, 240), 1) { DashStyle = DashStyle.Dot },
            TrackRing = new Pen(Color.FromArgb(226, 232, 240), 13),
            TrackNoData = new Pen(Color.FromArgb(226, 232, 240), 13),
            GoldHour = new Pen(Color.FromArgb(217, 119, 6), 1.5f),
            ToggleBgHover = new SolidBrush(Color.FromArgb(224, 242, 254)),
            ToggleBgNormal = new SolidBrush(Color.FromArgb(241, 245, 249)),
            ToggleBorderHover = new Pen(Color.FromArgb(2, 132, 199), 1f),
            ToggleBorderNormal = new Pen(Color.FromArgb(203, 213, 225), 1f),
            ToggleForeHover = new SolidBrush(Color.FromArgb(3, 105, 161)),
            ToggleForeNormal = new SolidBrush(Color.FromArgb(71, 85, 105)),
            GrassLevels = new[] {
                new SolidBrush(Color.FromArgb(241, 245, 249)),
                new SolidBrush(Color.FromArgb(220, 252, 231)),
                new SolidBrush(Color.FromArgb(187, 247, 208)),
                new SolidBrush(Color.FromArgb(134, 239, 172)),
                new SolidBrush(Color.FromArgb(74, 222, 128))
            },
            CardToday = new Pen(Color.FromArgb(2, 132, 199), 1.5f),
            CardHover = new Pen(Color.FromArgb(100, 116, 139), 1f),
            CardNormal = new Pen(Color.FromArgb(216, 222, 230), 1f),
            DateToday = new SolidBrush(Color.FromArgb(3, 105, 161)),
            DateNormal = new SolidBrush(Color.FromArgb(30, 41, 59)),
            CountZero = new SolidBrush(Color.FromArgb(148, 163, 184)),
            CountToday = new SolidBrush(Color.FromArgb(180, 83, 9)),
            CountActive = new SolidBrush(Color.FromArgb(21, 128, 61)),
            MicroActive = new SolidBrush(Color.FromArgb(22, 163, 74)),
            MicroOff = new SolidBrush(Color.FromArgb(226, 232, 240)),
            MicroActivePen = new Pen(Color.FromArgb(21, 128, 61), 1f),
            MicroOffPen = new Pen(Color.FromArgb(203, 213, 225), 1f),
            MicroTextActive = new SolidBrush(Color.White),
            MicroTextOff = new SolidBrush(Color.FromArgb(148, 163, 184)),
            BlockLevels = new[] {
                new SolidBrush(Color.FromArgb(235, 240, 246)),
                new SolidBrush(Color.FromArgb(125, 211, 252)),
                new SolidBrush(Color.FromArgb(14, 165, 233)),
                new SolidBrush(Color.FromArgb(3, 105, 161))
            },
            HourActive = new SolidBrush(Color.FromArgb(180, 83, 9)),
            HourMuted = new SolidBrush(Color.FromArgb(100, 116, 139))
        };

        private static readonly ThemePalette RetroPalette = new ThemePalette
        {
            BgCard = new SolidBrush(Color.FromArgb(247, 246, 241)),
            BgDark = new SolidBrush(Color.FromArgb(243, 241, 234)),
            BgContent = new SolidBrush(Color.FromArgb(247, 246, 241)),
            TrendBg = new SolidBrush(Color.FromArgb(250, 249, 245)),
            OffSegment = new SolidBrush(Color.FromArgb(224, 220, 208)),
            TextTitle = new SolidBrush(Color.FromArgb(43, 51, 72)),
            TextPrimary = new SolidBrush(Color.FromArgb(31, 36, 48)),
            TextSecondary = new SolidBrush(Color.FromArgb(92, 88, 78)),
            TextMuted = new SolidBrush(Color.FromArgb(118, 113, 101)),
            AccentCyan = new SolidBrush(Color.FromArgb(43, 51, 72)),
            AccentAmber = new SolidBrush(Color.FromArgb(166, 94, 0)),
            CountFail = new SolidBrush(Color.FromArgb(196, 43, 68)),
            BorderOuter = new Pen(Color.FromArgb(198, 192, 176), 1),
            BorderSoft = new Pen(Color.FromArgb(206, 200, 185), 1),
            GridDot = new Pen(Color.FromArgb(218, 213, 200), 1) { DashStyle = DashStyle.Dot },
            TrackRing = new Pen(Color.FromArgb(222, 218, 206), 13),
            TrackNoData = new Pen(Color.FromArgb(222, 218, 206), 13),
            GoldHour = new Pen(Color.FromArgb(230, 57, 86), 1.5f),
            ToggleBgHover = new SolidBrush(Color.FromArgb(226, 229, 238)),
            ToggleBgNormal = new SolidBrush(Color.FromArgb(236, 234, 226)),
            ToggleBorderHover = new Pen(Color.FromArgb(43, 51, 72), 1f),
            ToggleBorderNormal = new Pen(Color.FromArgb(190, 184, 168), 1f),
            ToggleForeHover = new SolidBrush(Color.FromArgb(30, 36, 52)),
            ToggleForeNormal = new SolidBrush(Color.FromArgb(72, 76, 88)),
            GrassLevels = new[] {
                new SolidBrush(Color.FromArgb(236, 234, 226)),
                new SolidBrush(Color.FromArgb(214, 236, 220)),
                new SolidBrush(Color.FromArgb(175, 220, 188)),
                new SolidBrush(Color.FromArgb(118, 194, 144)),
                new SolidBrush(Color.FromArgb(62, 158, 98))
            },
            CardToday = new Pen(Color.FromArgb(43, 51, 72), 1.5f),
            CardHover = new Pen(Color.FromArgb(110, 116, 134), 1f),
            CardNormal = new Pen(Color.FromArgb(202, 196, 180), 1f),
            DateToday = new SolidBrush(Color.FromArgb(43, 51, 72)),
            DateNormal = new SolidBrush(Color.FromArgb(31, 36, 48)),
            CountZero = new SolidBrush(Color.FromArgb(140, 135, 122)),
            CountToday = new SolidBrush(Color.FromArgb(214, 51, 82)),
            CountActive = new SolidBrush(Color.FromArgb(31, 122, 76)),
            MicroActive = new SolidBrush(Color.FromArgb(43, 138, 86)),
            MicroOff = new SolidBrush(Color.FromArgb(224, 220, 208)),
            MicroActivePen = new Pen(Color.FromArgb(31, 110, 68), 1f),
            MicroOffPen = new Pen(Color.FromArgb(198, 192, 176), 1f),
            MicroTextActive = new SolidBrush(Color.White),
            MicroTextOff = new SolidBrush(Color.FromArgb(135, 130, 118)),
            BlockLevels = new[] {
                new SolidBrush(Color.FromArgb(230, 227, 218)),
                new SolidBrush(Color.FromArgb(148, 160, 188)),
                new SolidBrush(Color.FromArgb(72, 84, 114)),
                new SolidBrush(Color.FromArgb(43, 51, 72))
            },
            HourActive = new SolidBrush(Color.FromArgb(214, 51, 82)),
            HourMuted = new SolidBrush(Color.FromArgb(110, 106, 96))
        };

        private static ThemePalette CreateDarkVariant(Color bgCard, Color bgDark, Color bgContent, Color border, Color accent, Color accentAlt)
        {
            return new ThemePalette
            {
                BgCard = new SolidBrush(bgCard),
                BgDark = new SolidBrush(bgDark),
                BgContent = new SolidBrush(bgContent),
                TrendBg = new SolidBrush(bgDark),
                OffSegment = new SolidBrush(border),
                TextTitle = new SolidBrush(Color.FromArgb(220, 228, 236)),
                TextPrimary = new SolidBrush(Color.White),
                TextSecondary = new SolidBrush(Color.FromArgb(182, 194, 206)),
                TextMuted = new SolidBrush(Color.FromArgb(148, 160, 174)),
                AccentCyan = new SolidBrush(accent),
                AccentAmber = new SolidBrush(accentAlt),
                CountFail = new SolidBrush(Color.FromArgb(240, 140, 130)),
                BorderOuter = new Pen(border, 1),
                BorderSoft = new Pen(border, 1),
                GridDot = new Pen(border, 1) { DashStyle = DashStyle.Dot },
                TrackRing = new Pen(border, 13),
                TrackNoData = new Pen(border, 13),
                GoldHour = new Pen(accentAlt, 1.5f),
                ToggleBgHover = new SolidBrush(border),
                ToggleBgNormal = new SolidBrush(bgCard),
                ToggleBorderHover = new Pen(accent, 1f),
                ToggleBorderNormal = new Pen(border, 1f),
                ToggleForeHover = new SolidBrush(accent),
                ToggleForeNormal = new SolidBrush(Color.FromArgb(195, 206, 218)),
                GrassLevels = DarkPalette.GrassLevels,
                CardToday = new Pen(accent, 1.5f),
                CardHover = new Pen(Color.FromArgb(160, 178, 196), 1f),
                CardNormal = new Pen(border, 1f),
                DateToday = new SolidBrush(accent),
                DateNormal = new SolidBrush(Color.WhiteSmoke),
                CountZero = new SolidBrush(Color.FromArgb(148, 160, 174)),
                CountToday = new SolidBrush(accentAlt),
                CountActive = new SolidBrush(Color.LightGreen),
                MicroActive = DarkPalette.MicroActive,
                MicroOff = new SolidBrush(bgDark),
                MicroActivePen = DarkPalette.MicroActivePen,
                MicroOffPen = new Pen(border, 1f),
                MicroTextActive = DarkPalette.MicroTextActive,
                MicroTextOff = new SolidBrush(Color.FromArgb(130, 142, 154)),
                BlockLevels = new[] {
                    new SolidBrush(bgCard),
                    new SolidBrush(Color.FromArgb(accent.R / 2, accent.G / 2, accent.B / 2)),
                    new SolidBrush(Color.FromArgb((accent.R * 3) / 4, (accent.G * 3) / 4, (accent.B * 3) / 4)),
                    new SolidBrush(accent)
                },
                HourActive = new SolidBrush(accentAlt),
                HourMuted = new SolidBrush(Color.FromArgb(148, 160, 174))
            };
        }

        private static readonly ThemePalette NordPalette = CreateDarkVariant(
            Color.FromArgb(59, 66, 82), Color.FromArgb(46, 52, 64), Color.FromArgb(52, 59, 74),
            Color.FromArgb(76, 86, 106), Color.FromArgb(136, 192, 208), Color.FromArgb(235, 203, 139));

        private static readonly ThemePalette ForestPalette = CreateDarkVariant(
            Color.FromArgb(27, 54, 42), Color.FromArgb(19, 40, 31), Color.FromArgb(23, 47, 36),
            Color.FromArgb(45, 92, 70), Color.FromArgb(116, 198, 157), Color.FromArgb(241, 196, 15));

        private static readonly ThemePalette AmberPalette = CreateDarkVariant(
            Color.FromArgb(54, 44, 37), Color.FromArgb(38, 31, 26), Color.FromArgb(46, 37, 31),
            Color.FromArgb(87, 69, 55), Color.FromArgb(251, 191, 36), Color.FromArgb(245, 158, 11));

        private static readonly ThemePalette SagePalette = new ThemePalette
        {
            BgCard = new SolidBrush(Color.FromArgb(248, 252, 250)),
            BgDark = new SolidBrush(Color.FromArgb(238, 244, 241)),
            BgContent = new SolidBrush(Color.FromArgb(248, 252, 250)),
            TrendBg = new SolidBrush(Color.FromArgb(250, 253, 251)),
            OffSegment = new SolidBrush(Color.FromArgb(214, 228, 221)),
            TextTitle = new SolidBrush(Color.FromArgb(42, 72, 62)),
            TextPrimary = new SolidBrush(Color.FromArgb(26, 40, 35)),
            TextSecondary = new SolidBrush(Color.FromArgb(84, 106, 98)),
            TextMuted = new SolidBrush(Color.FromArgb(112, 132, 124)),
            AccentCyan = new SolidBrush(Color.FromArgb(58, 90, 80)),
            AccentAmber = new SolidBrush(Color.FromArgb(192, 96, 62)),
            CountFail = new SolidBrush(Color.FromArgb(196, 48, 56)),
            BorderOuter = new Pen(Color.FromArgb(190, 212, 202), 1),
            BorderSoft = new Pen(Color.FromArgb(200, 220, 211), 1),
            GridDot = new Pen(Color.FromArgb(212, 226, 219), 1) { DashStyle = DashStyle.Dot },
            TrackRing = new Pen(Color.FromArgb(216, 230, 223), 13),
            TrackNoData = new Pen(Color.FromArgb(216, 230, 223), 13),
            GoldHour = new Pen(Color.FromArgb(217, 119, 87), 1.5f),
            ToggleBgHover = new SolidBrush(Color.FromArgb(216, 234, 226)),
            ToggleBgNormal = new SolidBrush(Color.FromArgb(236, 244, 240)),
            ToggleBorderHover = new Pen(Color.FromArgb(58, 90, 80), 1f),
            ToggleBorderNormal = new Pen(Color.FromArgb(182, 206, 195), 1f),
            ToggleForeHover = new SolidBrush(Color.FromArgb(35, 59, 52)),
            ToggleForeNormal = new SolidBrush(Color.FromArgb(70, 94, 86)),
            GrassLevels = LightPalette.GrassLevels,
            CardToday = new Pen(Color.FromArgb(58, 90, 80), 1.5f),
            CardHover = new Pen(Color.FromArgb(107, 148, 134), 1f),
            CardNormal = new Pen(Color.FromArgb(196, 216, 207), 1f),
            DateToday = new SolidBrush(Color.FromArgb(42, 72, 62)),
            DateNormal = new SolidBrush(Color.FromArgb(31, 45, 40)),
            CountZero = new SolidBrush(Color.FromArgb(136, 154, 146)),
            CountToday = new SolidBrush(Color.FromArgb(192, 96, 62)),
            CountActive = new SolidBrush(Color.FromArgb(35, 116, 78)),
            MicroActive = new SolidBrush(Color.FromArgb(64, 145, 108)),
            MicroOff = new SolidBrush(Color.FromArgb(218, 232, 225)),
            MicroActivePen = new Pen(Color.FromArgb(45, 106, 79), 1f),
            MicroOffPen = new Pen(Color.FromArgb(190, 210, 200), 1f),
            MicroTextActive = new SolidBrush(Color.White),
            MicroTextOff = new SolidBrush(Color.FromArgb(128, 146, 138)),
            BlockLevels = new[] {
                new SolidBrush(Color.FromArgb(226, 238, 232)),
                new SolidBrush(Color.FromArgb(149, 198, 178)),
                new SolidBrush(Color.FromArgb(82, 138, 118)),
                new SolidBrush(Color.FromArgb(58, 90, 80))
            },
            HourActive = new SolidBrush(Color.FromArgb(192, 96, 62)),
            HourMuted = new SolidBrush(Color.FromArgb(104, 124, 116))
        };

        private static readonly ThemePalette CyanPalette = CreateDarkVariant(
            Color.FromArgb(18, 30, 48), Color.FromArgb(11, 18, 30), Color.FromArgb(14, 24, 38),
            Color.FromArgb(30, 64, 92), Color.FromArgb(56, 189, 248), Color.FromArgb(125, 211, 252));

        private static readonly ThemePalette VioletPalette = CreateDarkVariant(
            Color.FromArgb(26, 21, 50), Color.FromArgb(16, 13, 32), Color.FromArgb(21, 17, 42),
            Color.FromArgb(62, 48, 108), Color.FromArgb(167, 139, 250), Color.FromArgb(196, 181, 253));

        private static readonly ThemePalette EmeraldPalette = CreateDarkVariant(
            Color.FromArgb(15, 36, 32), Color.FromArgb(9, 22, 20), Color.FromArgb(12, 29, 26),
            Color.FromArgb(28, 76, 66), Color.FromArgb(52, 211, 153), Color.FromArgb(110, 231, 183));

        public static ThemePalette Current
        {
            get
            {
                switch (ThemeManager.ActiveMode)
                {
                    case AppThemeMode.Light: return LightPalette;
                    case AppThemeMode.RetroPaper: return RetroPalette;
                    case AppThemeMode.Nord: return NordPalette;
                    case AppThemeMode.Forest: return ForestPalette;
                    case AppThemeMode.Amber: return AmberPalette;
                    case AppThemeMode.Sage: return SagePalette;
                    case AppThemeMode.Cyan: return CyanPalette;
                    case AppThemeMode.Violet: return VioletPalette;
                    case AppThemeMode.Emerald: return EmeraldPalette;
                    default: return DarkPalette;
                }
            }
        }

        // 고정 세그먼트 활성 브러시
        public static readonly SolidBrush BrushSegGreen = new SolidBrush(Color.FromArgb(46, 204, 113));
        public static readonly SolidBrush BrushSegYellow = new SolidBrush(Color.FromArgb(241, 196, 15));
        public static readonly SolidBrush BrushSegRed = new SolidBrush(Color.FromArgb(231, 76, 60));
    }
    #endregion

    #region [ 1. 세그먼트 게이지 (Segmented RAM Gauge) ]
    /// <summary>
    /// 초록(안전) -> 노랑(주의) -> 빨강(경고) 칸으로 구성된 모던 세그먼트 게이지
    /// </summary>
    public class SegmentedGaugeControl : Control
    {
        private int _totalSegments = 16;
        private double _value = 0;
        private double _maximum = 512;
        private string _title = "RAM USAGE";
        private string _valueText = "0 MB";
        private string _statusText = "쾌적";
        private Color _statusColor = Color.LightGreen;

        public SegmentedGaugeControl()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            this.Size = new Size(320, 95);
            this.Font = new Font("맑은 고딕", 9F, FontStyle.Regular);
        }

        public double Value
        {
            get => _value;
            set { _value = Math.Max(0, value); Invalidate(); }
        }

        public double Maximum
        {
            get => _maximum;
            set { _maximum = Math.Max(1, value); Invalidate(); }
        }

        public string Title
        {
            get => _title;
            set { _title = value; Invalidate(); }
        }

        public string ValueText
        {
            get => _valueText;
            set { _valueText = value; Invalidate(); }
        }

        public void SetGaugeData(double value, double maximum, string valueText, string statusText, Color statusColor)
        {
            _value = value;
            _maximum = maximum;
            _valueText = valueText;
            _statusText = statusText;
            _statusColor = statusColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var pal = DashboardGdiCache.Current;

            // 배경
            g.FillRectangle(pal.BgCard, ClientRectangle);

            // 상단 타이틀 & 수치
            g.DrawString(_title, DashboardGdiCache.FontTitleBold, pal.TextTitle, new PointF(10, 8));

            var valSize = g.MeasureString(_valueText, DashboardGdiCache.FontValueLarge);
            g.DrawString(_valueText, DashboardGdiCache.FontValueLarge, pal.TextPrimary, new PointF(Width - valSize.Width - 10, 5));

            // 세그먼트 바 영역
            int barY = 36;
            int barHeight = 22;
            int barWidth = Width - 20;
            int barX = 10;
            int spacing = 3;

            double ratio = Math.Min(1.0, Math.Max(0.0, _value / _maximum));
            int activeSegments = (int)Math.Round(ratio * _totalSegments);

            int segWidth = (barWidth - (spacing * (_totalSegments - 1))) / _totalSegments;

            for (int i = 0; i < _totalSegments; i++)
            {
                int segX = barX + i * (segWidth + spacing);
                Rectangle segRect = new Rectangle(segX, barY, segWidth, barHeight);

                // 세그먼트 색상 결정 (초록 60% -> 노랑 85% -> 빨강 100%)
                double segRatio = (double)(i + 1) / _totalSegments;
                Brush segBrush;
                if (segRatio <= 0.60)
                {
                    segBrush = DashboardGdiCache.BrushSegGreen;
                }
                else if (segRatio <= 0.85)
                {
                    segBrush = DashboardGdiCache.BrushSegYellow;
                }
                else
                {
                    segBrush = DashboardGdiCache.BrushSegRed;
                }

                if (i < activeSegments)
                {
                    g.FillRectangle(segBrush, segRect);
                }
                else
                {
                    // 비활성 칸
                    g.FillRectangle(pal.OffSegment, segRect);
                }
            }

            // 하단 상태 문구 (동적 상태 색상)
            using (var statusBrush = new SolidBrush(_statusColor))
            {
                g.DrawString($"상태: {_statusText}", DashboardGdiCache.FontMainRegular, statusBrush, new PointF(10, 68));
            }

            // 하단 최대치 라벨
            string maxStr = $"표시 기준: {_maximum:N0} MB";
            var sz = g.MeasureString(maxStr, DashboardGdiCache.FontMainRegular);
            g.DrawString(maxStr, DashboardGdiCache.FontMainRegular, pal.TextMuted, new PointF(Width - sz.Width - 10, 68));

            // 테두리
            g.DrawRectangle(pal.BorderOuter, 0, 0, Width - 1, Height - 1);
        }
    }
    #endregion

    #region [ 2. 실시간 CPU & RAM 꺾은선 트렌드 차트 (Sparkline Trend Chart) ]
    /// <summary>
    /// 최근 40개 샘플 동안의 CPU 점유율과 RAM 변화를 실시간 네온 곡선으로 그리는 고성능 차트
    /// </summary>
    public class RealtimeTrendChartControl : Control
    {
        private static readonly Pen PenRamCurve = new Pen(Color.FromArgb(46, 204, 113), 2f) { LineJoin = LineJoin.Round };
        private static readonly Pen PenCpuCurve = new Pen(Color.FromArgb(0, 210, 255), 2f) { LineJoin = LineJoin.Round };
        private static readonly SolidBrush BrushRamDot = new SolidBrush(Color.FromArgb(46, 204, 113));
        private static readonly SolidBrush BrushCpuDot = new SolidBrush(Color.FromArgb(0, 210, 255));

        private readonly List<float> _cpuHistory = new List<float>();
        private readonly List<float> _ramHistory = new List<float>();
        private const int MaxSamples = 40;

        private float _currentCpu = 0f;
        private float _currentRamMb = 0f;

        public RealtimeTrendChartControl()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            this.Size = new Size(380, 150);

            // 초기 더미 데이터 채우기 (0으로 평평하게 시작)
            for (int i = 0; i < MaxSamples; i++)
            {
                _cpuHistory.Add(0f);
                _ramHistory.Add(0f);
            }
        }

        public void AddSample(float cpuPercent, float ramMb)
        {
            _currentCpu = cpuPercent;
            _currentRamMb = ramMb;

            _cpuHistory.Add(cpuPercent);
            if (_cpuHistory.Count > MaxSamples) _cpuHistory.RemoveAt(0);

            _ramHistory.Add(ramMb);
            if (_ramHistory.Count > MaxSamples) _ramHistory.RemoveAt(0);

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var pal = DashboardGdiCache.Current;

            // 1. 배경
            g.FillRectangle(pal.TrendBg, ClientRectangle);

            // 2. 모안 눈금 격자선 (Grid lines)
            int gridSteps = 4;
            for (int i = 1; i < gridSteps; i++)
            {
                int y = Height * i / gridSteps;
                g.DrawLine(pal.GridDot, 10, y, Width - 10, y);
            }

            // 차트 플롯 영역
            int padLeft = 12;
            int padRight = 12;
            int padTop = 32;
            int padBottom = 24;
            int plotW = Width - padLeft - padRight;
            int plotH = Height - padTop - padBottom;

            if (plotW <= 0 || plotH <= 0 || _cpuHistory.Count < 2) return;

            // 3. RAM 및 CPU 곡선 그리기 (초록 RAM 배경 곡선 + 파랑 CPU 전경 곡선)
            DrawCurve(g, _ramHistory, 0f, 512f, PenRamCurve, BrushRamDot, Color.FromArgb(24, 46, 204, 113), padLeft, padTop, plotW, plotH);
            DrawCurve(g, _cpuHistory, 0f, 30f, PenCpuCurve, BrushCpuDot, Color.FromArgb(32, 0, 170, 230), padLeft, padTop, plotW, plotH);

            // 4. 상단 헤더 & 범례 (Legend)
            g.DrawString("▲ 리소스 트렌드", DashboardGdiCache.FontTitleBold, pal.TextPrimary, new PointF(10, 8));

            // 지표 텍스트
            string ramStr = $"RAM: {_currentRamMb:F0} MB";
            string cpuStr = $"CPU: {_currentCpu:F1}%";

            var ramSz = g.MeasureString(ramStr, DashboardGdiCache.FontMainBold);
            var cpuSz = g.MeasureString(cpuStr, DashboardGdiCache.FontMainBold);

            // 우측 끝에서부터 동적으로 안전 배치하여 절대 겹치지 않도록 처리
            float ramTextX = Width - ramSz.Width - 10;
            float ramDotX = ramTextX - 11;

            float cpuTextX = ramDotX - cpuSz.Width - 14;
            float cpuDotX = cpuTextX - 11;

            // CPU 지표
            g.FillEllipse(BrushCpuDot, cpuDotX, 12, 7, 7);
            g.DrawString(cpuStr, DashboardGdiCache.FontMainBold, ThemeManager.IsDarkBased(ThemeManager.ActiveMode) ? BrushCpuDot : pal.AccentCyan, new PointF(cpuTextX, 8));

            // RAM 지표
            g.FillEllipse(BrushRamDot, ramDotX, 12, 7, 7);
            g.DrawString(ramStr, DashboardGdiCache.FontMainBold, ThemeManager.IsDarkBased(ThemeManager.ActiveMode) ? BrushRamDot : pal.CountActive, new PointF(ramTextX, 8));

            // 하단 축 라벨
            g.DrawString("-40초", DashboardGdiCache.FontMainRegular, pal.TextMuted, new PointF(padLeft, Height - 18));
            g.DrawString("현재 (0초)", DashboardGdiCache.FontMainRegular, pal.TextMuted, new PointF(Width - padRight - 55, Height - 18));

            // 외곽선
            g.DrawRectangle(pal.BorderOuter, 0, 0, Width - 1, Height - 1);
        }

        private void DrawCurve(Graphics g, List<float> data, float minVal, float maxVal, Pen linePen, Brush dotBrush, Color fillGradientColor, int x0, int y0, int w, int h)
        {
            if (data.Count < 2) return;

            PointF[] points = new PointF[data.Count];
            float stepX = (float)w / (data.Count - 1);
            float range = Math.Max(0.001f, maxVal - minVal);

            for (int i = 0; i < data.Count; i++)
            {
                float val = data[i];
                float norm = Math.Max(0f, Math.Min(1f, (val - minVal) / range));
                float y = y0 + h - (norm * h);
                points[i] = new PointF(x0 + i * stepX, y);
            }

            // 영역 그라데이션 채우기
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddLines(points);
                path.AddLine(points[points.Length - 1], new PointF(points[points.Length - 1].X, y0 + h));
                path.AddLine(new PointF(points[points.Length - 1].X, y0 + h), new PointF(points[0].X, y0 + h));
                path.CloseFigure();

                using (var fillBrush = new LinearGradientBrush(
                    new Point(0, y0), new Point(0, y0 + h),
                    fillGradientColor, Color.FromArgb(0, fillGradientColor)))
                {
                    g.FillPath(fillBrush, path);
                }
            }

            // 네온 곡선 그리기
            g.DrawLines(linePen, points);

            // 마지막 현재 지점 네온 포인트
            var lastPt = points[points.Length - 1];
            g.FillEllipse(dotBrush, lastPt.X - 3.5f, lastPt.Y - 3.5f, 7f, 7f);
        }
    }
    #endregion

    #region [ 3. 서버 접속 비중 도넛 원형 차트 (Donut Chart) ]
    /// <summary>
    /// 최다 접속 서버들의 비중을 시각화하는 모던 네온 도넛 차트
    /// </summary>
    public class DonutChartControl : Control
    {
        public class DonutSlice
        {
            public string Label { get; set; }
            public int Value { get; set; }
            public Color Color { get; set; }
        }

        private readonly List<DonutSlice> _slices = new List<DonutSlice>();
        private string _centerTitle = "총 접속 횟수";
        private string _centerSub = "0회";
        private string _bottomTitle = "서버별 접속 분포";
        private string _bottomHighlight = "● 접속 이력 없음";

        public static readonly Color[] Palette = new[]
        {
            Color.FromArgb(0, 195, 255),   // 1위: 네온 시안
            Color.FromArgb(46, 204, 113),  // 2위: 에메랄드 그린
            Color.FromArgb(241, 196, 15),  // 3위: 앰버 옐로우
            Color.FromArgb(155, 89, 182),  // 4위: 퍼플
            Color.FromArgb(230, 126, 34),  // 5위: 오렌지
            Color.FromArgb(127, 140, 141)  // 6위+: 슬레이트 그레이
        };

        private static readonly Pen[] SlicePens = new[]
        {
            new Pen(Palette[0], 13) { StartCap = LineCap.Flat, EndCap = LineCap.Flat },
            new Pen(Palette[1], 13) { StartCap = LineCap.Flat, EndCap = LineCap.Flat },
            new Pen(Palette[2], 13) { StartCap = LineCap.Flat, EndCap = LineCap.Flat },
            new Pen(Palette[3], 13) { StartCap = LineCap.Flat, EndCap = LineCap.Flat },
            new Pen(Palette[4], 13) { StartCap = LineCap.Flat, EndCap = LineCap.Flat },
            new Pen(Palette[5], 13) { StartCap = LineCap.Flat, EndCap = LineCap.Flat }
        };

        public DonutChartControl()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            this.Size = new Size(190, 255);
        }

        public void SetData(List<KeyValuePair<string, int>> serverCounts, int? totalAllCount = null)
        {
            _slices.Clear();
            if (serverCounts == null || serverCounts.Count == 0)
            {
                _centerSub = "0회";
                _centerTitle = "총 접속 횟수";
                _bottomTitle = "서버별 접속 분포";
                _bottomHighlight = "● 접속 이력 없음";
                Invalidate();
                return;
            }

            int total = totalAllCount.HasValue && totalAllCount.Value >= 0
                ? Math.Max(totalAllCount.Value, serverCounts.Sum(x => x.Value))
                : serverCounts.Sum(x => x.Value);
            _centerSub = $"{total:N0}회";
            _centerTitle = "총 접속 횟수";
            _bottomTitle = "서버별 접속 분포";

            var top1 = serverCounts[0];
            string topServerName = top1.Key;
            _bottomHighlight = $"● 가장 많이 접속: {topServerName}";

            int colorIdx = 0;
            foreach (var kv in serverCounts.Take(5))
            {
                _slices.Add(new DonutSlice
                {
                    Label = kv.Key,
                    Value = kv.Value,
                    Color = Palette[colorIdx % Palette.Length]
                });
                colorIdx++;
            }

            int top5Sum = _slices.Sum(x => x.Value);
            int remain = total - top5Sum;
            if (remain > 0)
            {
                _slices.Add(new DonutSlice
                {
                    Label = "기타 서버",
                    Value = remain,
                    Color = Palette[5]
                });
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var pal = DashboardGdiCache.Current;

            // 배경
            g.FillRectangle(pal.BgContent, ClientRectangle);

            int total = _slices.Sum(s => s.Value);
            int ringSize = Math.Min(Width, Height) - 34;
            if (ringSize > 156) ringSize = 156;
            int ringX = (Width - ringSize) / 2;
            int ringY = 16;
            int thickness = 13;

            // 1. 도넛 링 그리기
            if (total == 0)
            {
                // 데이터 없음 원형 플레이스홀더 (트랙 Pen)
                g.DrawEllipse(pal.TrackNoData, ringX + thickness / 2, ringY + thickness / 2, ringSize - thickness, ringSize - thickness);
            }
            else
            {
                // 트랙 배경 링
                g.DrawEllipse(pal.TrackRing, ringX + thickness / 2, ringY + thickness / 2, ringSize - thickness, ringSize - thickness);

                // 슬라이스 그리기 (-90도 상단부터 시계 방향 회전)
                float startAngle = -90f;
                for (int i = 0; i < _slices.Count; i++)
                {
                    var slice = _slices[i];
                    float sweepAngle = ((float)slice.Value / total) * 360f;
                    Pen pen = (i < SlicePens.Length) ? SlicePens[i] : SlicePens[SlicePens.Length - 1];
                    g.DrawArc(pen, ringX + thickness / 2, ringY + thickness / 2, ringSize - thickness, ringSize - thickness, startAngle, sweepAngle);
                    startAngle += sweepAngle;
                }
            }

            float cx = Width / 2f;
            float cy = ringY + ringSize / 2f;

            // 2. 링 내부: 총 접속수 & 설명 텍스트 (오른쪽 차트와 완벽 대칭)
            var numSz = g.MeasureString(_centerSub, DashboardGdiCache.FontValueLarge);
            var labelSz = g.MeasureString(_centerTitle, DashboardGdiCache.FontSubRegular);

            // 중앙 위: 숫자 (예: 15회)
            g.DrawString(_centerSub, DashboardGdiCache.FontValueLarge, pal.TextPrimary, cx - numSz.Width / 2f, cy - numSz.Height + 2);

            // 중앙 아래: 설명 (예: 총 접속 횟수)
            g.DrawString(_centerTitle, DashboardGdiCache.FontSubRegular, pal.TextSecondary, cx - labelSz.Width / 2f, cy + 5);

            // 3. 링 하단: 기능 명칭 & 최다 점유 서버 하이라이트
            string titleStr = _bottomTitle;
            string highlightStr = _bottomHighlight;

            var titleSz = g.MeasureString(titleStr, DashboardGdiCache.FontTitleBold);

            // 긴 서버명 말줄임 처리
            string displayHighlight = highlightStr;
            float maxTextW = Width - 16;
            if (g.MeasureString(displayHighlight, DashboardGdiCache.FontMainBold).Width > maxTextW)
            {
                while (displayHighlight.Length > 8 && g.MeasureString(displayHighlight + "...", DashboardGdiCache.FontMainBold).Width > maxTextW)
                {
                    displayHighlight = displayHighlight.Substring(0, displayHighlight.Length - 1);
                }
                displayHighlight += "...";
            }
            var hlSz = g.MeasureString(displayHighlight, DashboardGdiCache.FontMainBold);

            int bottomBaseY = ringY + ringSize + 10;

            // 타이틀 (서버별 접속 분포)
            g.DrawString(titleStr, DashboardGdiCache.FontTitleBold, pal.TextTitle, cx - titleSz.Width / 2f, bottomBaseY);

            // 하이라이트
            g.DrawString(displayHighlight, DashboardGdiCache.FontMainBold, pal.AccentCyan, cx - hlSz.Width / 2f, bottomBaseY + 22);

            // 테두리
            g.DrawRectangle(pal.BorderOuter, 0, 0, Width - 1, Height - 1);
        }
    }
    #endregion

    #region [ 4. 원형 프로그레스 게이지 (Circular Ring Gauge) ]
    /// <summary>
    /// 자동 로그인 성공률이나 시스템 헬스를 원형 링 게이지로 그리는 컨트롤
    /// </summary>
    public class CircularProgressControl : Control
    {
        private static readonly Pen PenArcGreen = new Pen(Color.FromArgb(46, 204, 113), 13) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        private static readonly Pen PenArcYellow = new Pen(Color.FromArgb(241, 196, 15), 13) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        private static readonly Pen PenArcRed = new Pen(Color.FromArgb(231, 76, 60), 13) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        private double _value = 0.0;
        private double _maximum = 100.0;
        private int _successCount = 0;
        private int _failCount = 0;
        private string _savedTimeText = "0분";
        private string _titleText = "GateOne 자동 로그인";
        private Color _ringColor = Color.FromArgb(46, 204, 113);

        public CircularProgressControl()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            this.Size = new Size(190, 255);
        }

        public double Value
        {
            get => _value;
            set { _value = Math.Max(0.0, Math.Min(_maximum, value)); Invalidate(); }
        }

        public Color RingColor
        {
            get => _ringColor;
            set { _ringColor = value; Invalidate(); }
        }

        public string SubTitle
        {
            get => _savedTimeText;
            set { _savedTimeText = value; Invalidate(); }
        }

        public string TitleText
        {
            get => _titleText;
            set { _titleText = value; Invalidate(); }
        }

        public void SetProgress(double rate, int successCount, int failCount, string savedTimeFormatted, string title = "GateOne 자동 로그인")
        {
            _value = Math.Max(0.0, Math.Min(_maximum, rate));
            _successCount = successCount;
            _failCount = failCount;
            _savedTimeText = string.IsNullOrWhiteSpace(savedTimeFormatted) ? "0분" : savedTimeFormatted;
            _titleText = string.IsNullOrWhiteSpace(title) ? "GateOne 자동 로그인" : title;

            if (_value >= 90.0) _ringColor = Color.FromArgb(46, 204, 113);
            else if (_value >= 70.0) _ringColor = Color.FromArgb(241, 196, 15);
            else _ringColor = Color.FromArgb(231, 76, 60);

            Invalidate();
        }

        public void SetProgress(double rate, string mainText, string title, string subText)
        {
            _value = Math.Max(0.0, Math.Min(_maximum, rate));
            _titleText = title ?? "GateOne 자동 로그인";
            _savedTimeText = subText ?? "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var pal = DashboardGdiCache.Current;

            // 배경
            g.FillRectangle(pal.BgContent, ClientRectangle);

            int ringSize = Math.Min(Width, Height) - 34;
            if (ringSize > 156) ringSize = 156;
            int ringX = (Width - ringSize) / 2;
            int ringY = 16;
            int thickness = 13;

            // 1. 트랙 배경 링
            g.DrawEllipse(pal.TrackNoData, ringX + thickness / 2, ringY + thickness / 2, ringSize - thickness, ringSize - thickness);

            // 2. 활성 아크
            float sweep = (float)(_value / _maximum * 360.0);
            if (sweep > 0.5f)
            {
                Pen arcPen = (_value >= 90.0) ? PenArcGreen : ((_value >= 70.0) ? PenArcYellow : PenArcRed);
                g.DrawArc(arcPen, ringX + thickness / 2, ringY + thickness / 2, ringSize - thickness, ringSize - thickness, -90f, sweep);
            }

            float cx = Width / 2f;
            float cy = ringY + ringSize / 2f;

            // 3. 링 내부: 성공률 & 분리된 카운트
            string percentStr = $"{_value:F1}%";
            string countStr = $"성공 {_successCount}회 · 실패 {_failCount}회";

            var numSz = g.MeasureString(percentStr, DashboardGdiCache.FontValueLarge);
            var countSz = g.MeasureString(countStr, DashboardGdiCache.FontSubRegular);

            // 중앙 위: 퍼센트 (100.0%)
            g.DrawString(percentStr, DashboardGdiCache.FontValueLarge, pal.TextPrimary, cx - numSz.Width / 2f, cy - numSz.Height + 2);

            // 중앙 아래: 명확한 카운트 (성공 3회 · 실패 0회)
            Brush countBrush = _failCount > 0 ? pal.CountFail : pal.TextSecondary;
            g.DrawString(countStr, DashboardGdiCache.FontSubRegular, countBrush, cx - countSz.Width / 2f, cy + 5);

            // 4. 링 하단: 기능 명칭 & 절약 시간 연동
            string titleStr = _titleText;
            string savedStr = $"● 예상 절약: {_savedTimeText}";

            var titleSz = g.MeasureString(titleStr, DashboardGdiCache.FontTitleBold);
            var savedSz = g.MeasureString(savedStr, DashboardGdiCache.FontMainBold);

            int bottomBaseY = ringY + ringSize + 10;

            // 타이틀 (GateOne 자동 로그인)
            g.DrawString(titleStr, DashboardGdiCache.FontTitleBold, pal.TextTitle, cx - titleSz.Width / 2f, bottomBaseY);

            // 절약 시간 하이라이트
            g.DrawString(savedStr, DashboardGdiCache.FontMainBold, pal.AccentAmber, cx - savedSz.Width / 2f, bottomBaseY + 22);

            // 테두리
            g.DrawRectangle(pal.BorderOuter, 0, 0, Width - 1, Height - 1);
        }
    }
    #endregion

    #region [ 5. 접속 활동 리듬 위젯: 최근 7일 주간 잔디 & 오늘 24시간 타임라인 (HourlyHeatmapControl) ]
    public enum RhythmMode
    {
        Weekly7Days,
        Today24Hours
    }

    /// <summary>
    /// 최근 7일 주간 접속 활동 리듬(GitHub 스타일 풍성한 잔디)과 오늘 24시간 타임라인을 원클릭으로 토글 전환하는 위젯
    /// </summary>
    public class HourlyHeatmapControl : Control
    {
        private static readonly StringFormat SfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        private static readonly StringFormat SfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near };

        public RhythmMode CurrentMode { get; set; } = RhythmMode.Weekly7Days;

        private List<DailyActivityItem> _weeklyItems = new List<DailyActivityItem>();
        private int[] _todayHourly = new int[24];
        private int _screenUnlockCount = 0;
        private int _hoveredIndex = -1;
        private bool _isHoverToggle = false;
        private Rectangle _toggleBtnRect = Rectangle.Empty;
        private readonly ToolTip _tip = new ToolTip();

        private const int ToggleBtnY = 4;
        private const int ToggleBtnH = 18;
        private const int ContentStartY = 30; // 토글 버튼과 요일 카드 간의 세로 여백을 8px로 확보
        private const int CardH = 38;
        private const int BlockH = 22;

        public HourlyHeatmapControl()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint |
                          ControlStyles.UserPaint |
                          ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            this.Size = new Size(755, 74);
            this.Font = new Font("맑은 고딕", 8.5F, FontStyle.Regular);

            _tip.InitialDelay = 250;
            _tip.ReshowDelay = 100;
            _tip.AutoPopDelay = 6000;

            this.MouseMove += HourlyHeatmapControl_MouseMove;
            this.MouseClick += HourlyHeatmapControl_MouseClick;
            this.MouseLeave += (s, e) =>
            {
                _hoveredIndex = -1;
                _isHoverToggle = false;
                this.Cursor = Cursors.Default;
                _tip.Hide(this);
                Invalidate();
            };
        }

        public void SetData(List<DailyActivityItem> weeklyItems, int[] todayHourly, int screenUnlockCount)
        {
            if (weeklyItems != null)
            {
                _weeklyItems = weeklyItems;
            }
            if (todayHourly != null && todayHourly.Length == 24)
            {
                _todayHourly = (int[])todayHourly.Clone();
            }
            _screenUnlockCount = screenUnlockCount;
            Invalidate();
        }

        public void SetData(int[] hourlyCounts, int screenUnlockCount)
        {
            if (hourlyCounts != null && hourlyCounts.Length == 24)
            {
                _todayHourly = (int[])hourlyCounts.Clone();
            }
            _screenUnlockCount = screenUnlockCount;
            Invalidate();
        }

        private void HourlyHeatmapControl_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _toggleBtnRect.Contains(e.Location))
            {
                CurrentMode = (CurrentMode == RhythmMode.Weekly7Days)
                    ? RhythmMode.Today24Hours
                    : RhythmMode.Weekly7Days;
                _hoveredIndex = -1;
                _tip.Hide(this);
                Invalidate();
            }
        }

        private void HourlyHeatmapControl_MouseMove(object sender, MouseEventArgs e)
        {
            if (_toggleBtnRect.Contains(e.Location))
            {
                if (!_isHoverToggle)
                {
                    _isHoverToggle = true;
                    this.Cursor = Cursors.Hand;
                    _hoveredIndex = -1;
                    string hint = (CurrentMode == RhythmMode.Weekly7Days)
                        ? "오늘 24시간 타임라인으로 화면을 전환합니다."
                        : "최근 7일 접속 현황으로 화면을 전환합니다.";
                    _tip.SetToolTip(this, hint);
                    Invalidate();
                }
                return;
            }
            else
            {
                if (_isHoverToggle)
                {
                    _isHoverToggle = false;
                    this.Cursor = Cursors.Default;
                    _tip.Hide(this);
                    Invalidate();
                }
            }

            int newHover = -1;

            if (CurrentMode == RhythmMode.Weekly7Days)
            {
                int startX = 12;
                int gap = 6;
                int count = Math.Min(7, _weeklyItems.Count);
                if (count > 0)
                {
                    int totalCardW = Width - startX - 12 - (Math.Max(0, count - 1) * gap);
                    int cardW = Math.Max(30, totalCardW / count);
                    int startY = ContentStartY;
                    int cardH = CardH;

                    for (int i = 0; i < count; i++)
                    {
                        int cx = startX + i * (cardW + gap);
                        var rect = new Rectangle(cx, startY, cardW, cardH);
                        if (rect.Contains(e.Location))
                        {
                            newHover = i;
                            break;
                        }
                    }
                }
            }
            else
            {
                int blockW = (Width - 28) / 24;
                int startX = 14;
                int startY = ContentStartY;
                int blockH = BlockH;

                for (int h = 0; h < 24; h++)
                {
                    int bx = startX + (h * blockW);
                    var rect = new Rectangle(bx, startY, blockW - 2, blockH);
                    if (rect.Contains(e.Location))
                    {
                        newHover = h;
                        break;
                    }
                }
            }

            if (newHover != _hoveredIndex)
            {
                _hoveredIndex = newHover;
                if (_hoveredIndex >= 0)
                {
                    if (CurrentMode == RhythmMode.Weekly7Days && _hoveredIndex < _weeklyItems.Count)
                    {
                        var item = _weeklyItems[_hoveredIndex];
                        int dawn = 0, morn = 0, aft = 0, night = 0;
                        if (item.HourlyCounts != null && item.HourlyCounts.Length == 24)
                        {
                            for (int h = 0; h < 6; h++) dawn += item.HourlyCounts[h];
                            for (int h = 6; h < 12; h++) morn += item.HourlyCounts[h];
                            for (int h = 12; h < 18; h++) aft += item.HourlyCounts[h];
                            for (int h = 18; h < 24; h++) night += item.HourlyCounts[h];
                        }
                        string tipText = $"{item.Date:yyyy-MM-dd} ({item.Date:ddd}){(item.IsToday ? " [오늘]" : "")}\n" +
                                         $"서버 접속 합계: {item.TotalCount:N0}회\n" +
                                         $"● 새벽(00~06): {dawn}회  ● 오전(06~12): {morn}회\n" +
                                         $"● 오후(12~18): {aft}회  ● 야간(18~24): {night}회";
                        _tip.SetToolTip(this, tipText);
                    }
                    else if (CurrentMode == RhythmMode.Today24Hours && _hoveredIndex < 24)
                    {
                        int cnt = _todayHourly[_hoveredIndex];
                        _tip.SetToolTip(this, $"{_hoveredIndex:D2}:00 ~ {_hoveredIndex:D2}:59\n오늘 서버 접속: {cnt:N0}회");
                    }
                }
                else
                {
                    _tip.Hide(this);
                }
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var pal = DashboardGdiCache.Current;

            // 1. 배경
            g.FillRectangle(pal.BgDark, ClientRectangle);

            // 2. 우측 상단 모드 전환 토글 버튼
            int btnW = 142;
            _toggleBtnRect = new Rectangle(Width - btnW - 12, ToggleBtnY, btnW, ToggleBtnH);

            Brush btnBrush = _isHoverToggle ? pal.ToggleBgHover : pal.ToggleBgNormal;
            Pen pen = _isHoverToggle ? pal.ToggleBorderHover : pal.ToggleBorderNormal;
            Brush foreBrush = _isHoverToggle ? pal.ToggleForeHover : pal.ToggleForeNormal;

            g.FillRectangle(btnBrush, _toggleBtnRect);
            g.DrawRectangle(pen, _toggleBtnRect);
            string toggleText = (CurrentMode == RhythmMode.Weekly7Days)
                ? "◈ 오늘 24시간 보기 ❯"
                : "◈ 최근 7일 주간 보기 ❯";
            g.DrawString(toggleText, DashboardGdiCache.FontSmallBold, foreBrush, _toggleBtnRect, SfCenter);

            // 3. 모드별 렌더링
            if (CurrentMode == RhythmMode.Weekly7Days)
            {
                PaintWeeklyMode(g, pal);
            }
            else
            {
                PaintToday24HoursMode(g, pal);
            }

            // 4. 컨트롤 외곽 테두리
            g.DrawRectangle(pal.BorderSoft, 0, 0, Width - 1, Height - 1);
        }

        private void PaintWeeklyMode(Graphics g, DashboardGdiCache.ThemePalette pal)
        {
            int totalWeek = _weeklyItems.Sum(x => x.TotalCount);
            string title = _screenUnlockCount > 0
                ? $"◈ 최근 7일 접속 현황 (주간 접속 {totalWeek:N0}회 · 누적 잠금 해제 {_screenUnlockCount:N0}회)"
                : $"◈ 최근 7일 접속 현황 (주간 총 {totalWeek:N0}회 접속)";

            g.DrawString(title, DashboardGdiCache.FontSubBold, pal.TextTitle, 14, 5);

            int count = Math.Min(7, _weeklyItems.Count);
            if (count == 0) return;

            int startX = 12;
            int gap = 6;
            int totalCardW = Width - startX - 12 - (Math.Max(0, count - 1) * gap);
            int cardW = Math.Max(30, totalCardW / count);
            int startY = ContentStartY;
            int cardH = CardH;

            for (int i = 0; i < count; i++)
            {
                var item = _weeklyItems[i];
                int cx = startX + i * (cardW + gap);
                var cardRect = new Rectangle(cx, startY, cardW, cardH);

                // 카드 배경색 (잔디 농도)
                int cnt = item.TotalCount;
                Brush cardBrush;
                if (cnt == 0) cardBrush = pal.GrassLevels[0];
                else if (cnt <= 3) cardBrush = pal.GrassLevels[1];
                else if (cnt <= 8) cardBrush = pal.GrassLevels[2];
                else if (cnt <= 15) cardBrush = pal.GrassLevels[3];
                else cardBrush = pal.GrassLevels[4];

                g.FillRectangle(cardBrush, cardRect);

                // 카드 테두리
                Pen borderPen;
                if (item.IsToday)
                {
                    borderPen = pal.CardToday;
                }
                else if (i == _hoveredIndex)
                {
                    borderPen = pal.CardHover;
                }
                else
                {
                    borderPen = pal.CardNormal;
                }

                g.DrawRectangle(borderPen, cardRect);

                // 날짜 텍스트 (좌측 상단)
                Brush dateBrush = item.IsToday ? pal.DateToday : pal.DateNormal;
                g.DrawString(item.DateLabel ?? "", DashboardGdiCache.FontSmallBold, dateBrush, cx + 5, startY + 3);

                // 접속 횟수 (우측 상단)
                string countStr = $"{cnt}회";
                Brush countBrush;
                if (cnt == 0) countBrush = pal.CountZero;
                else if (item.IsToday) countBrush = pal.CountToday;
                else countBrush = pal.CountActive;

                g.DrawString(countStr, DashboardGdiCache.FontSmallBold, countBrush, new RectangleF(cx + 5, startY + 3, cardW - 10, 14), SfRight);

                // 하단 4대 시간대 마이크로 큐브 (새벽, 오전, 오후, 야간)
                int microW = Math.Max(12, (cardW - 10 - 6) / 4);
                int microH = 12;
                int microY = startY + 22;
                string[] quarterLabels = { "새", "오", "후", "야" };

                for (int q = 0; q < 4; q++)
                {
                    int qCnt = 0;
                    if (item.HourlyCounts != null && item.HourlyCounts.Length == 24)
                    {
                        for (int h = q * 6; h < (q + 1) * 6; h++)
                        {
                            qCnt += item.HourlyCounts[h];
                        }
                    }

                    int qx = cx + 5 + q * (microW + 2);
                    var qRect = new Rectangle(qx, microY, microW, microH);

                    Brush qBrush = qCnt > 0 ? pal.MicroActive : pal.MicroOff;
                    Pen qPen = qCnt > 0 ? pal.MicroActivePen : pal.MicroOffPen;

                    g.FillRectangle(qBrush, qRect);
                    g.DrawRectangle(qPen, qRect);

                    Brush qTextBrush = qCnt > 0 ? pal.MicroTextActive : pal.MicroTextOff;
                    g.DrawString(quarterLabels[q], DashboardGdiCache.FontMicroRegular, qTextBrush, qRect, SfCenter);
                }
            }
        }

        private void PaintToday24HoursMode(Graphics g, DashboardGdiCache.ThemePalette pal)
        {
            int todayTotal = _todayHourly.Sum();
            int currentHour = DateTime.Now.Hour;
            string title = _screenUnlockCount > 0
                ? $"◈ 오늘 24시간 타임라인 (오늘 접속 {todayTotal:N0}회 · 누적 잠금 해제 {_screenUnlockCount:N0}회 · 현재 {currentHour:D2}시)"
                : $"◈ 오늘 24시간 타임라인 (오늘 총 {todayTotal:N0}회 접속 · 현재 {currentHour:D2}시)";

            g.DrawString(title, DashboardGdiCache.FontSubBold, pal.TextTitle, 14, 5);

            int blockW = (Width - 28) / 24;
            int startX = 14;
            int startY = ContentStartY;
            int blockH = BlockH;
            int maxVal = _todayHourly.Max();

            for (int h = 0; h < 24; h++)
            {
                int bx = startX + (h * blockW);
                int count = _todayHourly[h];

                Brush blockBrush;
                if (count == 0)
                {
                    blockBrush = pal.BlockLevels[0];
                }
                else
                {
                    double ratio = (double)count / Math.Max(2, maxVal);
                    if (ratio <= 0.33) blockBrush = pal.BlockLevels[1];
                    else if (ratio <= 0.66) blockBrush = pal.BlockLevels[2];
                    else blockBrush = pal.BlockLevels[3];
                }

                g.FillRectangle(blockBrush, bx, startY, blockW - 2, blockH);

                if (h == currentHour)
                {
                    g.DrawRectangle(pal.GoldHour, bx - 1, startY - 1, blockW - 1, blockH + 1);
                }

                if (h % 3 == 0 || h == currentHour)
                {
                    string hStr = $"{h:D2}";
                    g.DrawString(hStr, DashboardGdiCache.FontHourRegular, (h == currentHour ? pal.HourActive : pal.HourMuted), new PointF(bx - 1, startY + blockH + 2));
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { _tip?.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
    #endregion

}
