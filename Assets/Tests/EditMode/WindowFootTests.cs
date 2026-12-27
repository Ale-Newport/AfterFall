using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Under an open window the vitals, the messages and the line of the gamepad each have a place, at every scale of the interface.</summary>
    public class WindowFootTests
    {
        /// <summary>The line of the gamepad: 15 px letters with their padding, over the edge it keeps.</summary>
        private const float PadTop = 5f + 30f;

        private static string Sheet()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
                for (string dir = start; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
                {
                    string probe = Path.Combine(dir, "Assets", "_Afterfall", "Resources", "UI", "Afterfall.uss");
                    if (File.Exists(probe)) return File.ReadAllText(probe);
                }
            throw new FileNotFoundException("Could not locate Afterfall.uss.");
        }

        private static float Number(string pattern)
        {
            Match m = Regex.Match(Sheet(), pattern);
            Assert.IsTrue(m.Success, pattern);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // Every window with its width: those as large as what they show end at the padding of their layer, the others where the sheet says.
        [Test]
        public void VitalsMessagesAndTheLineOfThePad_NeverLieOverEachOther([Values(0.8f, 1f, 1.3f, 1.6f)] float scale, [Values(false, true)] bool pad,
            [Values("window--two", "window--three", "window--machine", "window-center", "map-window")] string kind)
        {
            float screen = 1920f / scale, height = 1080f / scale, strip, wide;
            bool tight = screen < 1500f;
            if (kind == "map-window")
            {
                strip = pad ? Number(@"\.helped \.map-window \{ bottom: (\d+)px") : Number(@"\.map-window \{[^}]*bottom: (\d+)px");
                wide = screen * 0.96f;
            }
            else if (kind == "window-center")
            {
                strip = !tight ? height * Number(@"\n\.window-center \{[^}]*bottom: (\d+)%") / 100f
                    : pad ? Number(@"\.tight\.helped \.window-center[^{]*\{ bottom: (\d+)px") : Number(@"\.tight \.window-center \{[^}]*bottom: (\d+)px");
                wide = screen * (tight ? 0.96f : 0.84f);
            }
            else
            {
                strip = pad ? Number(@"\.helped\.window-layer \{ padding-bottom: (\d+)px") : Number(@"\.window-layer \{[^}]*padding: 10px 10px (\d+)px");
                wide = Math.Min(screen - 20f, Number((tight ? @"\.tight " : @"\n") + @"\." + kind + @" \{ width: (\d+)px"));
            }
            float left = (screen - wide) * 0.5f;
            var foot = new WindowFoot(strip, left, wide, screen, pad, true, 0f);
            float free = pad ? PadTop : 0f;
            if (kind != "map-window") Assert.IsTrue(foot.Vitals, "how the survivor does is told under every window but the map");
            Assert.IsTrue(foot.Row, "messages have a place under it, not on its buttons");
            Assert.GreaterOrEqual(foot.Bottom, free);
            Assert.GreaterOrEqual(strip - foot.Bottom, WindowFoot.OneLine * foot.Messages);
            if (foot.Small) Assert.GreaterOrEqual(strip - foot.Bottom, 37f, "two small lines end below the window");
            float begins = screen - foot.Right - foot.Width;
            Assert.GreaterOrEqual(screen - 10f, screen - foot.Right, "nothing past the edge of the screen");
            Assert.GreaterOrEqual(foot.Width, 440f, "a message of two lines fits");
            if (!foot.Vitals) return;
            Assert.GreaterOrEqual(foot.VitalsBottom, free, "the bars stand above the line of the pad");
            Assert.LessOrEqual(foot.VitalsBottom + 34f, strip - 4f, "and below the window");
            Assert.GreaterOrEqual(begins, left + foot.VitalsWidth + 8f, "beside the messages");
        }

        [Test]
        public void WithoutRoom_TheVitalsGo_AndAMessageLiesOverTheEdge()
        {
            var foot = new WindowFoot(27f, 24f, 1150f, 1200f, true, true, 0f);
            Assert.IsFalse(foot.Vitals);
            Assert.IsFalse(foot.Row);
            Assert.Greater(foot.Bottom, 27f);
            Assert.AreEqual(1, foot.Messages);
        }

        // The creative window as low as what it shows, over the hotbar: the messages stand under its right side, where the minimap is.
        [Test]
        public void UnderALowWindow_TheMessagesAreNotOnTheMinimap([Values(0.8f, 1f, 1.3f, 1.6f)] float scale)
        {
            const float map = 18f + 220f, slots = 8f * 70f;
            float screen = 1920f / scale, wide = screen * 0.84f, left = (screen - wide) * 0.5f, hotbar = (screen + slots) * 0.5f;
            var foot = new WindowFoot(330f, left, wide, screen, false, false, hotbar, map);
            Assert.IsTrue(foot.Row);
            float begins = screen - foot.Right - foot.Width, ends = screen - foot.Right;
            if (foot.Map) Assert.LessOrEqual(ends, screen - map - 8f, "they end before it");
            else Assert.Less(screen - map - hotbar, WindowFoot.BesideMap + 40f, "it goes only where there is no room for both");
            Assert.GreaterOrEqual(ends - begins, 199f);
            if (scale <= 1f) Assert.IsTrue(foot.Map);
        }

        [Test]
        public void ANarrowWindow_LeavesTheMinimapAlone()
        {
            var foot = new WindowFoot(120f, 460f, 1000f, 1920f, false, false, 0f, 238f);
            Assert.IsTrue(foot.Map);
            Assert.GreaterOrEqual(foot.Right, 238f);
        }

        [Test]
        public void BesideTheHotbar_MessagesBeginWhereItEnds()
        {
            var foot = new WindowFoot(120f, 300f, 1200f, 1920f, false, false, 1200f);
            Assert.IsFalse(foot.Vitals, "they stand in their corner");
            Assert.GreaterOrEqual(1920f - foot.Right - foot.Width, 1200f);
            // Where the vitals stand in the row there is no hotbar.
            var row = new WindowFoot(120f, 100f, 1720f, 1920f, false, true, 1200f);
            Assert.IsTrue(row.Vitals);
            Assert.AreEqual(new WindowFoot(120f, 100f, 1720f, 1920f, false, true, 0f).Width, row.Width);
        }
    }
}
