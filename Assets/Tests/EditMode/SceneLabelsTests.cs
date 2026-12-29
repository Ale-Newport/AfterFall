using System.Collections.Generic;
using System.Linq;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Names in the strategic view: none over another or over a panel, and what matters most is named first.</summary>
    public class SceneLabelsTests
    {
        private static readonly string[] Machines = { "Diesel Generator: 1.5 kW", "Machine Workshop: Working", "Stone Furnace: No fuel", "Electric Furnace: Working", "Water Pump (blueprint)" };

        /// <summary>A settlement of twenty machines on a few metres of the picture, its people among them.</summary>
        private static (SceneLabels Names, List<(int Id, string Text)> Asked, int You, int Down) Settlement(SceneLabels names, float shift = 0f)
        {
            names.Clear(1920f, 1080f);
            names.KeepFree(new PanelRect(18f, 50f, 300f, 700f));
            names.KeepFree(new PanelRect(1522f, 50f, 380f, 900f));
            var asked = new List<(int, string)>();
            int Add(long key, string text, float x, float y, SceneLabels.Rank rank)
            {
                int id = names.Add(key, text, x + shift, y, rank);
                asked.Add((id, text));
                return id;
            }
            for (int i = 0; i < 20; i++) Add(i, Machines[i % Machines.Length], 700f + i % 5 * 70f, 420f + i / 5 * 26f, i % Machines.Length == 2 ? SceneLabels.Rank.Stopped : SceneLabels.Rank.Machine);
            Add(100, "Kessel Coast", 830f, 440f, SceneLabels.Rank.Place);
            Add(101, "Gullhaven", 200f, 300f, SceneLabels.Rank.Place);
            Add(102, "Mara: Working", 800f, 450f, SceneLabels.Rank.Person);
            int down = Add(103, "Tom: Down", 805f, 452f, SceneLabels.Rank.Trouble), you = Add(104, "You", 803f, 448f, SceneLabels.Rank.Chosen);
            names.Place();
            return (names, asked, you, down);
        }

        [Test]
        public void InACrowdedSettlement_NoNameLiesOnAnother_OrOnAPanel()
        {
            (SceneLabels names, List<(int Id, string Text)> asked, int you, int down) = Settlement(new SceneLabels());
            var shown = new List<(PanelRect Place, string Text)>();
            foreach ((int id, string text) in asked)
                if (names.Find(id, out float left, out float top)) shown.Add((new PanelRect(left, top, text.Length * 7.4f + 10f, SceneLabels.Line), text));
            for (int i = 0; i < shown.Count; i++)
                for (int k = i + 1; k < shown.Count; k++)
                    Assert.IsTrue(shown[i].Place.Within(shown[k].Place).Empty, $"\"{shown[i].Text}\" lies on \"{shown[k].Text}\"");
            TestContext.WriteLine($"{shown.Count} names, lines behind names: {string.Join("; ", Behind(names, asked))}");
            Assert.Greater(shown.Count, 9, "names are moved before they are left out");
            Assert.IsTrue(names.Find(you, out float x, out float y));
            Assert.AreEqual(448f, y, "the survivor is named right where they are");
            Assert.IsTrue(names.Find(down, out _, out _), "so is one of theirs who is down");
            Assert.IsFalse(names.Find(21, out _, out _), "behind the panel nothing is named");
        }

        /// <summary>Machines on a few metres, seen from 20 m above: each a step from the next, four people among them, open ground all round.</summary>
        private static List<(int Id, string Text)> CloseTogether(SceneLabels names, int machines, SceneLabels.Rank rank, float spread = 1f)
        {
            names.Clear(1920f, 1080f);
            var asked = new List<(int, string)>();
            void Add(long key, string text, float x, float y, SceneLabels.Rank r) => asked.Add((names.Add(key, text, x, y, r), text));
            Add(99, "You", 960f, 560f, SceneLabels.Rank.Chosen);
            for (int i = 0; i < 4; i++) Add(90 + i, "Mara: Hauling", 930f + i * 22f, 540f - i * 9f, SceneLabels.Rank.Person);
            for (int i = 0; i < machines; i++)
                Add(i, i % 2 == 0 ? "Stone Furnace: No recipe chosen" : "Diesel Generator: off", 960f + (i % 4 * 60f - 90f) * spread, 540f + (i / 4 * 34f - 50f) * spread, rank);
            names.Place();
            return asked;
        }

        [Test]
        public void EveryMachineThatStandsStillIsNamed_HoweverCloseTheyStand([Values(3, 8, 14)] int machines)
        {
            var names = new SceneLabels();
            List<(int Id, string Text)> asked = CloseTogether(names, machines, SceneLabels.Rank.Stopped);
            TestContext.WriteLine($"lines behind names: {string.Join("; ", Behind(names, asked))}");
            var shown = new List<PanelRect>();
            foreach ((int id, string text) in asked)
            {
                Assert.IsTrue(names.Find(id, out float left, out float top), $"\"{text}\" ({id}) is left out though the ground around is empty");
                var r = new PanelRect(left, top, text.Length * 7.4f + 10f, SceneLabels.Line);
                foreach (PanelRect other in shown) Assert.IsTrue(r.Within(other).Empty, $"\"{text}\" lies on another");
                shown.Add(r);
            }
        }

        [Test]
        public void WhatWorksByItself_IsNotCarriedFarOff_ToBeNamed()
        {
            var names = new SceneLabels();
            int waiting = 0;
            foreach ((int id, string _) in CloseTogether(names, 14, SceneLabels.Rank.Machine))
                if (!names.Find(id, out float _, out float _)) waiting++;
            Assert.Greater(waiting, 0, "names that matter less wait until the view is closer");
        }

        [Test]
        public void ANameThatWasMoved_HasALineBackToWhatItNames()
        {
            var names = new SceneLabels();
            List<(int Id, string Text)> asked = CloseTogether(names, 14, SceneLabels.Rank.Stopped);
            int lines = 0;
            for (int i = 0; i < asked.Count; i++)
            {
                names.Find(asked[i].Id, out float left, out float top);
                float wide = asked[i].Text.Length * 7.4f + 10f;
                bool led = names.Lead(asked[i].Id, out float x, out float y, out float toX, out float toY);
                if (i == 0)
                {
                    Assert.IsFalse(led, "the survivor's own stands where it belongs");
                    Assert.AreEqual(960f, toX, 0.01f);
                    continue;
                }
                bool over = toX >= left && toX <= left + wide && toY >= top && toY <= top + SceneLabels.Line;
                Assert.IsFalse(led && over, "no line where the name lies over the thing");
                if (!led) continue;
                lines++;
                // Its letters are narrower than what is kept free for them: "Diesel Generator: off" fills 139 of 165.
                Assert.IsTrue(x >= left && x <= left + wide * 0.8f && y >= top && y <= top + SceneLabels.Line, "it begins under the name, not beside it");
                int machine = i - 5;
                if (machine < 0) continue;
                Assert.AreEqual(960f + machine % 4 * 60f - 90f, toX, 0.01f, "and ends at the machine");
                Assert.AreEqual(540f + machine / 4 * 34f - 50f + SceneLabels.Line, toY, 0.01f);
            }
            Assert.Greater(lines, 5);
        }

        /// <summary>The survivor stands right before a workshop seen from above: its name goes over it or beside it, never onto the two.</summary>
        [Test]
        public void TheNameOfTheMachineBesideTheSurvivor_LeavesTheirFigureInSight()
        {
            var names = new SceneLabels();
            names.Clear(1920f, 1080f);
            var figure = new PanelRect(940f, 524f, 40f, 60f);
            names.KeepFree(figure, false);
            int you = names.Add(0, "You", 960f, 500f, SceneLabels.Rank.Chosen), shop = names.Add(1, "Machine Workshop: Working", 975f, 506f, SceneLabels.Rank.Machine);
            names.Place();
            Assert.IsTrue(names.Find(you, out _, out float mine));
            Assert.AreEqual(500f, mine, 0.01f, "right over the survivor");
            Assert.IsTrue(names.Find(shop, out float left, out float top));
            Assert.IsTrue(new PanelRect(left, top, "Machine Workshop: Working".Length * 7.4f + 10f, SceneLabels.Line).Within(figure).Empty);
            Assert.LessOrEqual(top, 506f, "not down on the workshop");
        }

        [Test]
        public void ANameRightBesideItsPlace_HasNoLine()
        {
            var names = new SceneLabels();
            names.Clear(1920f, 1080f);
            // Something stands where the name of the place would be: it goes half its width aside.
            names.KeepFree(new PanelRect(900f, 420f, 60f, 60f));
            int town = names.Add(1, "Survivor's Clearing", 960f, 440f, SceneLabels.Rank.Area);
            names.Place();
            Assert.IsTrue(names.Find(town, out float left, out float top));
            Assert.Greater(left, 960f);
            Assert.AreEqual(440f, top, 0.01f);
            Assert.IsFalse(names.Lead(town, out float _, out float _, out float _, out float _));
        }

        [Test]
        public void ANameCarriedFarOff_ComesBackWhenThereIsRoomAgain()
        {
            var names = new SceneLabels();
            // Machines whose name is more than three lines, or more than half its width, from its place.
            int FarOff(float spread)
            {
                int far = 0;
                foreach ((int id, string text) in CloseTogether(names, 14, SceneLabels.Rank.Stopped, spread))
                {
                    // The people stand close together either way.
                    if (!text.Contains(": ") || text.StartsWith("Mara") || !names.Find(id, out float left, out float top)) continue;
                    names.Lead(id, out float _, out float _, out float toX, out float toY);
                    float wide = text.Length * 7.4f + 10f;
                    if (System.Math.Abs(top + SceneLabels.Line - toY) > 3f * (SceneLabels.Line + SceneLabels.Gap) + 0.1f || System.Math.Abs(left + wide * 0.5f - toX) > wide * 0.6f) far++;
                }
                return far;
            }
            Assert.Greater(FarOff(1f), 0);
            Assert.AreEqual(0, FarOff(4.5f), "seen from closer the machines stand apart");
        }

        [Test]
        public void APersonWalksThroughTheNames_AndThoseNotInTheWayStay()
        {
            var names = new SceneLabels();
            int Walk(float x)
            {
                names.Clear(1920f, 1080f);
                int machine = names.Add(1, "Stone Furnace: Working", 900f, 500f, SceneLabels.Rank.Machine);
                names.Add(2, "Mara: Hauling", x, 500f, SceneLabels.Rank.Person);
                names.Place();
                return machine;
            }
            int m = Walk(500f);
            Assert.IsTrue(names.Find(m, out _, out float top));
            Assert.AreEqual(500f, top);
            m = Walk(880f);
            Assert.IsTrue(names.Find(m, out _, out top));
            Assert.AreNotEqual(500f, top, "it makes room");
            float moved = top;
            m = Walk(660f);
            Assert.IsTrue(names.Find(m, out _, out top));
            Assert.AreEqual(moved, top, "and does not hop back and forth");
        }

        /// <summary>The names behind which the line of another one runs, "line of → behind".</summary>
        private static List<string> Behind(SceneLabels names, List<(int Id, string Text)> asked)
        {
            var found = new List<string>();
            foreach ((int id, string text) in asked)
            {
                if (!names.Find(id, out _, out _) || !names.Lead(id, out float x, out float y, out float toX, out float toY)) continue;
                foreach ((int other, string under) in asked)
                {
                    if (other == id || !names.Find(other, out float left, out float top)) continue;
                    float wide = under.Length * 7.4f + 10f;
                    for (int i = 0; i <= 200; i++)
                    {
                        float px = x + (toX - x) * i / 200f, py = y + (toY - y) * i / 200f;
                        if (px <= left + 1.5f || px >= left + wide - 1.5f || py <= top + 1.5f || py >= top + SceneLabels.Line - 1.5f) continue;
                        found.Add($"{text} ({id}) → {under} ({other})");
                        break;
                    }
                }
            }
            return found;
        }

        [Test]
        public void NoLineRunsBehindAnotherName_WhereThereIsAWayPast([Values(3, 8, 14)] int machines, [Values(1.6f, 2.5f)] float spread)
        {
            var names = new SceneLabels();
            List<(int Id, string Text)> asked = CloseTogether(names, machines, SceneLabels.Rank.Stopped, spread);
            List<string> behind = Behind(names, asked);
            // Among so many there may be one or two with no way out.
            Assert.LessOrEqual(behind.Select(b => b.Substring(0, b.IndexOf('→'))).Distinct().Count(), machines > 8 ? 2 : 0, string.Join("; ", behind));
        }

        // Two settlements as they were seen from above: four machines at a standstill, the survivor between them and people beside a furnace.
        private const string Furnace = "Stone Furnace: No recipe chosen", Workshop = "Machine Workshop: No recipe chosen", Generator = "Diesel Generator: off";

        private static readonly (string Text, float X, float Y, SceneLabels.Rank Rank)[] OnTheCoast =
        {
            ("You", 960f, 489f, SceneLabels.Rank.Chosen), (Furnace, 973f, 474f, SceneLabels.Rank.Stopped), (Furnace, 1000f, 495f, SceneLabels.Rank.Stopped), (Workshop, 914f, 506f, SceneLabels.Rank.Stopped),
            (Generator, 929f, 539f, SceneLabels.Rank.Stopped), ("Bram Kemp: Idle", 974f, 506f, SceneLabels.Rank.Person), ("Abel Novak: Idle", 1022f, 491f, SceneLabels.Rank.Person), ("Nico Novak: Idle", 1022f, 492f, SceneLabels.Rank.Person)
        };

        private static readonly (string Text, float X, float Y, SceneLabels.Rank Rank)[] InTheRegion =
        {
            ("You", 960f, 489f, SceneLabels.Rank.Chosen), (Furnace, 974f, 473f, SceneLabels.Rank.Stopped), (Furnace, 1001f, 494f, SceneLabels.Rank.Stopped), (Workshop, 918f, 508f, SceneLabels.Rank.Stopped),
            (Generator, 937f, 484f, SceneLabels.Rank.Stopped), ("Mara Voss: Idle", 977f, 504f, SceneLabels.Rank.Person), ("Eli Brandt: Idle", 1027f, 492f, SceneLabels.Rank.Person),
            ("Vera Lowe: Idle", 1022f, 484f, SceneLabels.Rank.Person), ("Petra Orme: Idle", 1034f, 484f, SceneLabels.Rank.Person)
        };

        /// <summary>
        /// The names of machines were given out before those of people, and nothing went back: about 0.8 lines on the coast and 1.9 in
        /// the region ran behind a name, over many arrangements a step or so apart.
        /// </summary>
        [Test]
        public void NamesGivenOutEarly_MakeWayForTheLinesOfLaterOnes([Values(false, true)] bool region)
        {
            var random = new Afterfall.Core.DeterministicRandom(17);
            const int Times = 200;
            int behind = 0;
            for (int t = 0; t < Times; t++)
            {
                (string Text, float X, float Y, SceneLabels.Rank Rank)[] all = (region ? InTheRegion : OnTheCoast)
                    .Select(n => n.Rank == SceneLabels.Rank.Chosen ? n : (n.Text, n.X + random.Range(-12f, 12f), n.Y + random.Range(-12f, 12f), n.Rank)).ToArray();
                var names = new SceneLabels();
                List<(int Id, string Text)> asked = null;
                List<(float, float)> Picture()
                {
                    names.Clear(1920f, 1080f);
                    asked = all.Select((n, i) => (names.Add(i, n.Text, n.X, n.Y, n.Rank), n.Text)).ToList();
                    names.Place();
                    return asked.Select(a => names.Find(a.Id, out float left, out float top) ? (left, top) : (-1f, -1f)).ToList();
                }
                for (int i = 0; i < 3; i++) Picture();
                List<(float, float)> settled = Picture();
                CollectionAssert.AreEqual(settled, Picture(), "whoever stands still keeps their name where it is");
                Assert.AreEqual((960f - (3 * 7.4f + 10f) * 0.5f, 489f), settled[0], "the survivor is named where they are, whoever makes way");
                CollectionAssert.DoesNotContain(settled, (-1f, -1f), "nobody loses their name");
                behind += Behind(names, asked).Count;
            }
            TestContext.WriteLine($"{(float)behind / Times:0.00} lines behind names");
            Assert.Less((float)behind / Times, region ? 0.9f : 0.6f);
        }

        [Test]
        public void TheNameOfAMachineThatStandsStill_StaysAndThatOfAPersonMoves()
        {
            var names = new SceneLabels();
            names.Clear(1920f, 1080f);
            int mara = names.Add(1, "Mara: Idle", 905f, 505f, SceneLabels.Rank.Person), furnace = names.Add(2, "Stone Furnace: No fuel", 900f, 500f, SceneLabels.Rank.Stopped);
            names.Place();
            Assert.IsTrue(names.Find(furnace, out _, out float top) && names.Find(mara, out _, out float moved) && moved != 505f);
            Assert.AreEqual(500f, top);
            Assert.IsEmpty(Behind(names, new List<(int, string)> { (mara, "Mara: Idle"), (furnace, "Stone Furnace: No fuel") }));
        }

        [Test]
        public void ACrowdThatStandsStill_KeepsItsNamesWhereTheyAre()
        {
            var names = new SceneLabels();
            List<(float, float)> Once()
            {
                var at = new List<(float, float)>();
                foreach ((int id, string _) in CloseTogether(names, 14, SceneLabels.Rank.Stopped)) at.Add(names.Find(id, out float left, out float top) ? (left, top) : (-1f, -1f));
                return at;
            }
            // Those placed first do not know yet of lines that come later: the second picture may settle that.
            Once();
            Once();
            List<(float, float)> third = Once();
            for (int i = 0; i < 5; i++) CollectionAssert.AreEqual(third, Once());
        }

        /// <summary>A town, a machine at a standstill and the help line at the bottom edge, under which both of them lie.</summary>
        [Test]
        public void NoLineRunsThroughTheTextOfAPanel()
        {
            var help = new PanelRect(300f, 1040f, 1300f, 30f);
            SceneLabels Seen(float townY, SceneLabels.Rank rank, out int name)
            {
                var names = new SceneLabels();
                names.Clear(1920f, 1080f);
                names.KeepFree(help);
                name = names.Add(1, "Gullhaven", 700f, townY, rank);
                names.Place();
                return names;
            }
            for (float y = 960f; y < 1080f; y += 3f)
            {
                SceneLabels names = Seen(y, SceneLabels.Rank.Place, out int town);
                // What is named lies right under the place for its name.
                Assert.AreEqual(y + SceneLabels.Line <= help.Y + 1f, names.Find(town, out _, out float top), $"at {y}: only a town above the help line is named");
                if (names.Lead(town, out _, out _, out _, out float toY)) Assert.LessOrEqual(toY, help.Y + 1f, $"at {y}");

                names = Seen(y, SceneLabels.Rank.Stopped, out int furnace);
                Assert.IsTrue(names.Find(furnace, out _, out top), $"at {y}: a machine that needs something is named all the same");
                if (names.Lead(furnace, out _, out _, out _, out toY)) Assert.IsTrue(top > help.Y || toY <= help.Y + 1.5f, $"at {y}: its line ends at {toY}, within the help line");
            }
        }

        /// <summary>A machine under a panel with no room beside it is named above the panel. Its line ends there, so what lies under the panel keeps its place.</summary>
        [Test]
        public void ALineThatEndsAtAPanel_IsInNobodysWayBeyondIt()
        {
            var names = new SceneLabels();
            names.Clear(1920f, 1080f);
            var panel = new PanelRect(0f, 500f, 1920f, 20f);
            names.KeepFree(panel);
            // Room for a short name only.
            names.KeepFree(new PanelRect(0f, 522f, 640f, 400f), false);
            names.KeepFree(new PanelRect(760f, 522f, 1160f, 400f), false);
            int furnace = names.Add(1, "Stone Furnace: No fuel at all!", 700f, 530f, SceneLabels.Rank.Stopped), mill = names.Add(2, "Mill", 700f, 525f, SceneLabels.Rank.Machine);
            names.Place();
            Assert.IsTrue(names.Find(furnace, out _, out float top) && top < panel.Y, "the long name stands above the panel");
            Assert.IsTrue(names.Lead(furnace, out _, out _, out _, out float toY) && toY <= panel.Y + 1.5f, "its line ends at the panel");
            Assert.IsTrue(names.Find(mill, out float left, out top));
            Assert.AreEqual(525f, top, "nothing is drawn where the short one belongs");
            Assert.AreEqual(700f - (4 * 7.4f + 10f) * 0.5f, left, 0.01f, "nor does it move aside");
        }

        [Test]
        public void WhatIsOffTheScreen_TakesNoRoom()
        {
            var names = new SceneLabels();
            names.Clear(1000f, 600f);
            int off = names.Add(1, "Far", 1400f, 300f, SceneLabels.Rank.Chosen), on = names.Add(2, "Near", 500f, 300f, SceneLabels.Rank.Place);
            names.Place();
            Assert.IsFalse(names.Find(off, out _, out _));
            Assert.IsTrue(names.Find(on, out _, out _));
        }
    }
}
