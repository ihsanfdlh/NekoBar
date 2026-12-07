using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace DynamicIsland
{
    public class IslandTheme
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public Color BgTop { get; set; }
        public Color BgBot { get; set; }
        public Color Border { get; set; }
        public Color Accent { get; set; }
        public Color Accent2 { get; set; }
        public Color NavPillBg { get; set; }
        public Color ActivePill { get; set; }
        public Color ActiveIcon { get; set; }
        public string FontName { get; set; }
    }

    public static class Themes
    {
        public static readonly List<IslandTheme> All = new List<IslandTheme>
        {
            new IslandTheme
            {
                Key = "Claymorphism",
                Name = "Claymorphism",
                Description = "Gaya 3D clay lembut dengan sudut membulat & bayangan empuk",
                BgTop = Color.FromRgb(46, 54, 86),
                BgBot = Color.FromRgb(26, 31, 52),
                Border = Color.FromArgb(140, 224, 231, 255),
                Accent = Color.FromRgb(129, 140, 248),
                Accent2 = Color.FromRgb(244, 114, 182),
                NavPillBg = Color.FromRgb(36, 43, 70),
                ActivePill = Color.FromRgb(248, 250, 252),
                ActiveIcon = Color.FromRgb(30, 36, 60),
                FontName = "Segoe UI"
            },
            new IslandTheme
            {
                Key = "NeoBrutalism",
                Name = "Neo-Brutalism",
                Description = "Warna kontras berani, garis tepi hitam tegas & bayangan solid",
                BgTop = Color.FromRgb(109, 40, 217),
                BgBot = Color.FromRgb(76, 29, 149),
                Border = Color.FromRgb(12, 12, 12),
                Accent = Color.FromRgb(255, 92, 168),
                Accent2 = Color.FromRgb(250, 204, 21),
                NavPillBg = Color.FromRgb(52, 211, 153),
                ActivePill = Color.FromRgb(250, 204, 21),
                ActiveIcon = Color.FromRgb(12, 12, 12),
                FontName = "Segoe UI"
            },
            new IslandTheme
            {
                Key = "Modern",
                Name = "Modern",
                Description = "Gradasi midnight indigo & sky cyan yang elegan",
                BgTop = Color.FromRgb(20, 24, 39),
                BgBot = Color.FromRgb(9, 11, 17),
                Border = Color.FromRgb(46, 54, 80),
                Accent = Color.FromRgb(99, 102, 241),
                Accent2 = Color.FromRgb(56, 189, 248),
                NavPillBg = Color.FromRgb(24, 28, 42),
                ActivePill = Color.FromRgb(248, 250, 252),
                ActiveIcon = Color.FromRgb(15, 23, 42),
                FontName = "Segoe UI"
            },
            new IslandTheme
            {
                Key = "Glasses",
                Name = "Glasses",
                Description = "Efek kaca transparan buram dengan bingkai kristal",
                BgTop = Color.FromArgb(170, 34, 46, 68),
                BgBot = Color.FromArgb(148, 16, 22, 36),
                Border = Color.FromArgb(135, 255, 255, 255),
                Accent = Color.FromRgb(56, 189, 248),
                Accent2 = Color.FromRgb(186, 230, 253),
                NavPillBg = Color.FromArgb(85, 255, 255, 255),
                ActivePill = Color.FromRgb(255, 255, 255),
                ActiveIcon = Color.FromRgb(15, 23, 42),
                FontName = "Segoe UI"
            },
            new IslandTheme
            {
                Key = "Simpel",
                Name = "Simpel",
                Description = "Monokrom matte bersih dan minimalis tanpa distraksi",
                BgTop = Color.FromRgb(18, 18, 20),
                BgBot = Color.FromRgb(18, 18, 20),
                Border = Color.FromRgb(48, 48, 54),
                Accent = Color.FromRgb(228, 228, 231),
                Accent2 = Color.FromRgb(161, 161, 170),
                NavPillBg = Color.FromRgb(28, 28, 32),
                ActivePill = Color.FromRgb(250, 250, 250),
                ActiveIcon = Color.FromRgb(18, 18, 20),
                FontName = "Segoe UI"
            },
            new IslandTheme
            {
                Key = "Terminal",
                Name = "Terminal",
                Description = "Gaya hacker matrix hijau neon dengan font monospace",
                BgTop = Color.FromRgb(5, 14, 8),
                BgBot = Color.FromRgb(2, 8, 4),
                Border = Color.FromRgb(22, 163, 74),
                Accent = Color.FromRgb(34, 197, 94),
                Accent2 = Color.FromRgb(74, 222, 128),
                NavPillBg = Color.FromRgb(10, 26, 15),
                ActivePill = Color.FromRgb(34, 197, 94),
                ActiveIcon = Color.FromRgb(2, 8, 4),
                FontName = "Consolas"
            },
            new IslandTheme
            {
                Key = "Retro",
                Name = "Retro",
                Description = "Nuansa synthwave 80-an dengan sentuhan pink & emas",
                BgTop = Color.FromRgb(42, 16, 54),
                BgBot = Color.FromRgb(16, 8, 26),
                Border = Color.FromRgb(219, 39, 119),
                Accent = Color.FromRgb(236, 72, 153),
                Accent2 = Color.FromRgb(245, 158, 11),
                NavPillBg = Color.FromRgb(52, 20, 66),
                ActivePill = Color.FromRgb(251, 191, 36),
                ActiveIcon = Color.FromRgb(24, 10, 36),
                FontName = "Segoe UI"
            },
            new IslandTheme
            {
                Key = "WarmNeko",
                Name = "Warm Neko",
                Description = "Nuansa hangat persik & obsidian selaras maskot kucing",
                BgTop = Color.FromRgb(34, 24, 18),
                BgBot = Color.FromRgb(10, 10, 13),
                Border = Color.FromRgb(64, 52, 44),
                Accent = Color.FromRgb(217, 167, 126),
                Accent2 = Color.FromRgb(245, 158, 11),
                NavPillBg = Color.FromRgb(28, 24, 21),
                ActivePill = Color.FromRgb(239, 236, 230),
                ActiveIcon = Color.FromRgb(20, 16, 12),
                FontName = "Segoe UI"
            }
        };

        public static IslandTheme Get(string key)
        {
            foreach (var t in All)
            {
                if (string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return All[0];
        }
    }
}
