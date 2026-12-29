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
            float mapBegins = width - Px(map["right"], width) - Px(map["width"], width), mapTop = MapTop(4);
            float dialEnds = width - Px(dial["right"], width), dialBottom = Px(dial["bottom"], 0f), dialTop = dialBottom + Px(dial["height"], 0f);
            Assert.GreaterOrEqual(dialBottom, rowTop, "two lines of keys end below the instruments");
            Assert.LessOrEqual(rowEnds, mapBegins, "the keys end before the minimap");
            Assert.LessOrEqual(dialEnds, mapBegins, "and so do the instruments");
            Assert.Greater(Px(craft["bottom"], 0f), mapTop, "work in hand is listed above the minimap");
            // Its face is round: only the corner of its box may reach over the list's.
            float radius = Px(dial["width"], 0f) * 0.5f, off = width - Px(craft["right"], width) - Px(craft["width"], width) - (dialEnds - radius);
            float faceTop = off >= radius ? 0f : dialTop - radius + (float)Math.Sqrt(radius * radius - Math.Max(0f, off) * Math.Max(0f, off));
            Assert.LessOrEqual(faceTop, Px(craft["bottom"], 0f), "the face of the instruments ends below that list");
            // The words over the face stand clear of it (it begins a unit below the top of its box), and end below the list too.
            Dictionary<string, string> lamps = Rule(".drive-lamps"), lamp = Rule(".drive-lamp");
            float wordTop = Px(lamps["top"], 0f), word = 1.3f * Px(lamp["font-size"], 0f) + 2f * Px(lamp["padding"], 0f);
            Assert.LessOrEqual(wordTop + word, -1f, "ENGINE, BATTERY, BRAKE and LIGHTS do not touch the rim");
            Assert.LessOrEqual(dialTop - wordTop, Px(craft["bottom"], 0f));
        }

        // Colours are mixed in linear light, and a sunlit cloud is not far from white.
        [Test]
        public void WhatCanBeDoneHere_IsReadBeforeACloud([Values(".prompt-text", ".prompt-title", ".prompt-note")] string line)
        {
            float[] back = Rgba(Rule(".hud-prompt")["background-color"]), ink = Rgba(Rule(line)["color"]);
            float behind = Light(back) * back[3] + 0.8f * (1f - back[3]);
            Assert.GreaterOrEqual((Light(ink) + 0.05f) / (behind + 0.05f), 4.5f, "contrast of " + line);
        }

        /// <summary>The parts of a colour from 0 to 1, the last its opacity.</summary>
        private static float[] Rgba(string value)
        {
            string[] parts = value.Substring(value.IndexOf('(') + 1).TrimEnd(')').Split(',');
            var c = new[] { 0f, 0f, 0f, 1f };
            for (int i = 0; i < parts.Length; i++) c[i] = float.Parse(parts[i], CultureInfo.InvariantCulture) / (i < 3 ? 255f : 1f);
            return c;
        }

        private static float Light(float[] c)
        {
            double Linear(float v) => v <= 0.04045f ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            return (float)(0.2126 * Linear(c[0]) + 0.7152 * Linear(c[1]) + 0.0722 * Linear(c[2]));
        }

        /// <summary>How high the minimap reaches with that many lines under it.</summary>
        private static float MapTop(int lines)
        {
            Dictionary<string, string> map = Rule(".minimap"), face = Rule(".minimap-face");
            float below = lines == 0 ? 0f : lines * Px(Rule(".minimap-line")["height"], 0f) + 2f * Px(Rule(".minimap-info")["padding"], 0f);
            return Px(map["bottom"], 0f) + Math.Max(Px(map["min-height"], 0f), Px(face["height"], 0f) + Px(face["margin-bottom"], 0f) + below);
        }

        [Test]
        public void UnderTheMinimap_EveryLineIsOnTheScreen_AndOneMoreLiftsTheMap()
        {
            // The box hangs from its lower edge and grows upwards, so nothing of it can fall off the screen.
            Assert.IsFalse(Rule(".minimap").ContainsKey("top"));
            Assert.IsFalse(Rule(".minimap").ContainsKey("height"), "it is as high as what it holds");
            Assert.GreaterOrEqual(Px(Rule(".minimap")["bottom"], 0f), 10f);
            // The turn, the waypoint and the place stand under it all the time in a town: the map does not hop as they come and go.
            Assert.AreEqual(MapTop(0), MapTop(3), 0.01f, "the turn, the waypoint and the place have room below it");
            Assert.Greater(MapTop(4), MapTop(3), "the compass lifts it by a line");
            foreach (string part in new[] { "white-space", "overflow", "text-overflow" }) Assert.IsTrue(Rule(".minimap-line").ContainsKey(part), "a line is never broken in two");
            Assert.AreEqual("0", Rule(".minimap-left")["flex-shrink"], "the way left is never cut, the name of the place is");
        }

        [Test]
        public void WhatIsReadAgainstTheSky_HasADarkBacking()
        {
            foreach (string name in new[] { ".hud-clock", ".hud-saving", ".hud-warning", ".hud-condition-name", ".waypoint-label", ".drive-lamp" })
            {
                Match m = Regex.Match(Rule(name)["background-color"], @"rgba\(\d+, \d+, \d+, ([\d.]+)\)");
                Assert.IsTrue(m.Success, name);
                Assert.GreaterOrEqual(float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), 0.55f, name);
            }
            // The clock ends above the messages and the panels of the strategic view: 20 px letters with their padding.
            float clock = Px(Rule(".hud-top")["top"], 0f) + 1.3f * Px(Rule(".hud-clock")["font-size"], 0f) + 2f * Px(Rule(".hud-clock")["padding"], 0f);
            Assert.LessOrEqual(clock, Px(Rule(".toasts")["top"], 0f));
            Assert.LessOrEqual(clock, Px(Rule(".tactical-right")["top"], 0f));
        }

        [Test]
        public void TheKeysOfAPrompt_StandWhereTheirPlaceIsReckonedFrom()
        {
            Dictionary<string, string> box = Rule(".hud-prompt");
            Assert.AreEqual(Afterfall.Services.PromptPlace.Usual * 100f, Px(box["left"], 100f), 1e-3f);
            Assert.AreEqual(Afterfall.Services.PromptPlace.Widest, Px(box["max-width"], 1920f), 1e-3f);
            // Long words break behind their key: neither the key gives way nor do the words go to a line of their own.
            Assert.AreEqual("row", Rule(".prompt-words")["flex-direction"]);
            Assert.IsFalse(Rule(".prompt-words").ContainsKey("flex-wrap"));
            Assert.AreEqual("0", Rule(".prompt-key")["flex-shrink"]);
            Assert.AreEqual("normal", Rule(".prompt-text")["white-space"]);
            // The row knows its room beforehand, or the box is made for one line and the second hangs out of it.
            string[] edge = box["padding"].Split(' ');
            Assert.AreEqual(Px(box["max-width"], 1920f) - Px(edge[1], 0f) - Px(edge[3], 0f), Px(Rule(".prompt-words")["max-width"], float.NaN), 1e-3f, "the room between the edges of the box, in units");
            Assert.AreEqual("none", Rule(".hud-prompt--row .prompt-words")["max-width"], "in the row of keys nothing breaks");
        }

        [Test]
        public void TheLineOfKeysAtTheTop_IsNeverWiderThanItsBacking()
        {
            Dictionary<string, string> line = Rule(".hud-mode-line"), words = Rule(".hud-mode");
            Assert.AreEqual(line["left"], line["right"], "in the middle of the screen");
            Assert.AreEqual("100%", words["max-width"], "a share of the row would be taken twice");
            Assert.AreEqual("center", line["justify-content"]);
            Assert.AreEqual("normal", words["white-space"], "what has no room goes on in a second line");
            Assert.IsFalse(words.ContainsKey("left") || words.ContainsKey("translate"));
        }

        [Test]
        public void TheNameOfTheWaypoint_EndsWhereItsPlaceIsReckonedToEnd()
        {
            Dictionary<string, string> name = Rule(".waypoint-label");
            Assert.LessOrEqual(Px(name["top"], 0f) + 1.3f * Px(name["font-size"], 0f) + 2f * Px(name["padding"], 0f), Afterfall.Services.WaypointPlace.Under);
        }
    }
}
