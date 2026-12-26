using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The boxes of the readouts at the foot of the screen, worked out from the style sheet: at the wheel all of them are shown at once.</summary>
    public class HudBoxTests
    {
        /// <summary>A line of the row of keys with its margins: a cap of 13 px text with its padding and lower edge, with something to spare for another font.</summary>
        private const float KeyLine = 26f;

        private static string _sheet;

        private static string Sheet()
        {
            if (_sheet != null) return _sheet;
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
                for (string dir = start; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
                {
                    string probe = Path.Combine(dir, "Assets", "_Afterfall", "Resources", "UI", "Afterfall.uss");
                    if (File.Exists(probe)) return _sheet = File.ReadAllText(probe);
                }
            throw new FileNotFoundException("Could not locate Afterfall.uss.");
        }

        private static Dictionary<string, string> Rule(string name)
        {
            Match m = Regex.Match(Sheet(), "^" + Regex.Escape(name) + @"\s*\{([^}]*)\}", RegexOptions.Multiline);
            Assert.IsTrue(m.Success, "no rule " + name);
            var found = new Dictionary<string, string>();
            foreach (string part in m.Groups[1].Value.Split(';'))
            {
                int at = part.IndexOf(':');
                if (at > 0) found[part.Substring(0, at).Trim()] = part.Substring(at + 1).Trim();
            }
            return found;
        }

        /// <summary>A length in panel units; percentages are of <paramref name="whole"/>.</summary>
        private static float Px(string value, float whole)
        {
            value = value.Split(' ')[0];
            bool share = value.EndsWith("%", StringComparison.Ordinal);
            float n = float.Parse(value.TrimEnd('%', 'p', 'x'), CultureInfo.InvariantCulture);
            return share ? n * whole / 100f : n;
        }

        // The panel is laid out for 1920 x 1080 and scales with the screen: every 16:9 screen, 1600 x 900 and 1280 x 720 among them, gives the same boxes.
        [Test]
        public void AtTheWheel_TheKeysRunUnderTheInstruments_AndBesideTheMinimap([Values(0.7f, 1f, 1.25f, 1.6f)] float scale)
        {
            float width = 1920f / scale;
            Dictionary<string, string> row = Rule(".hud-prompt--row"), dial = Rule(".drive-dial"), map = Rule(".minimap"), craft = Rule(".hud-craft");
            float rowTop = Px(row["bottom"], 0f) + 2f * Px(row["padding"], 0f) + 2f * KeyLine, rowEnds = width - Px(row["right"], width);
            float mapBegins = width - Px(map["right"], width) - Px(map["width"], width), mapTop = Px(map["bottom"], 0f) + Px(map["height"], 0f);
            float dialEnds = width - Px(dial["right"], width), dialBottom = Px(dial["bottom"], 0f), dialTop = dialBottom + Px(dial["height"], 0f);
            Assert.GreaterOrEqual(dialBottom, rowTop, "two lines of keys end below the instruments");
            Assert.LessOrEqual(rowEnds, mapBegins, "the keys end before the minimap");
            Assert.LessOrEqual(dialEnds, mapBegins, "and so do the instruments");
            Assert.Greater(Px(craft["bottom"], 0f), mapTop, "work in hand is listed above the minimap");
            // Its face is round: only the corner of its box may reach over the list's.
            float radius = Px(dial["width"], 0f) * 0.5f, off = width - Px(craft["right"], width) - Px(craft["width"], width) - (dialEnds - radius);
            float faceTop = off >= radius ? 0f : dialTop - radius + (float)Math.Sqrt(radius * radius - Math.Max(0f, off) * Math.Max(0f, off));
            Assert.LessOrEqual(faceTop, Px(craft["bottom"], 0f), "the face of the instruments ends below that list");
        }
    }
}
