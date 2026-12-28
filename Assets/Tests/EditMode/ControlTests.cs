using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Progress;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The rules behind rebinding, hints that name the device in use, and moving through windows without a mouse.</summary>
    public class ControlTests
    {
        // ------------------------------------------------------------------ hints

        private static string Pad(string key)
        {
            switch (key)
            {
                case "E": return "X";
                case "X": return "LB + B";
                case "R": return "RB";
                case "F": return "D-pad down";
                case "LMB": return "RT";
                case "RMB": return "LT";
                case "Esc": return "B";
                case "W/S": return "RT/LT";
                case "M": return "View";
                case "G": return "LB + X";
                case "1 to 8": return "D-pad left / D-pad right";
                case "F3": return "";
                case "F6": return "LB + left stick press";
                case "Mouse wheel": return "LB + right stick";
                default: return null;
            }
        }

        [Test]
        public void TheKeysAtTheWheel_GiveWayOnceTheVehicleRolls_AndComeBackWhenItStands()
        {
            var hints = new WheelHints();
            for (int i = 0; i < 600; i++) Assert.IsTrue(hints.Shown(0f, true, 0.1f), "a vehicle that stands");
            float Until(float speed)
            {
                float t = 0f;
                while (hints.Shown(speed, true, 0.1f) && t < 60f) t += 0.1f;
                return t;
            }
            Assert.AreEqual(WheelHints.First, Until(15f), 0.25f, "time to read them on the first stretch");
            Assert.IsFalse(hints.Shown(1.5f, true, 0.1f), "slowing down is no halt");
            Assert.IsTrue(hints.Shown(0f, true, 0.1f), "halted");
            Assert.AreEqual(WheelHints.Again, Until(-4f), 0.25f, "in reverse too, and sooner than at first");
            Assert.IsTrue(hints.Shown(15f, false, 0.1f), "the engine has died: how to start it");
            hints.Reset();
            Assert.AreEqual(WheelHints.First, Until(15f), 0.25f, "somebody has just got in");
        }

        [TestCase("[E] Open", "[X] Open")]
        [TestCase("[Hold X] smash a window (loud)", "[Hold LB + B] smash a window (loud)")]
        [TestCase("[E / LMB] Chop Pine", "[X / RT] Chop Pine")]
        [TestCase("[W/S] drive · [E] get out · [R] trunk", "[RT/LT] drive · [X] get out · [RB] trunk")]
        [TestCase("Bring the materials and hold E to build.", "Bring the materials and hold X to build.")]
        [TestCase("Open the hood first: aim at the front and press E.", "Open the hood first: aim at the front and press X.")]
        [TestCase("it holds them back, and Hold X folds it up again", "it holds them back, and Hold LB + B folds it up again")]
        [TestCase("Select another structure (RMB to cancel).", "Select another structure (LT to cancel).")]
        [TestCase("keep holding F; about 40% to work", "keep holding D-pad down; about 40% to work")]
        [TestCase("Close (Esc)", "Close (B)")]
        [TestCase("Your house is marked on the map [M].", "Your house is marked on the map [View].")]
        [TestCase("[G] lists everything within reach.", "[LB + X] lists everything within reach.")]
        [TestCase("Pick it with [1 to 8].", "Pick it with [D-pad left / D-pad right].")]
        [TestCase("Show performance overlay (F3)", "Show performance overlay")]
        [TestCase("Diagnostics overlay (F3) sections", "Diagnostics overlay sections")]
        [TestCase("It is marked on your map. (F3 for help)", "It is marked on your map.")]
        [TestCase("Tools can be turned on later (F6), which marks the save.", "Tools can be turned on later (LB + left stick press), which marks the save.")]
        [TestCase("Press F3 or [F3], and Esc to go back.", "Press F3 or [F3], and B to go back.")]
        [TestCase("[E] get out · [Mouse wheel] in to the driver's seat", "[X] get out · [LB + right stick] in to the driver's seat")]
        [TestCase("Click. The Pistol is empty: reload [R].", "Click. The Pistol is empty: reload [RB].")]
        public void Hints_NameTheButtonsInUse(string written, string shown) => Assert.AreEqual(shown, ControlHints.Translate(written, Pad));

        [TestCase("[Generator running]")]
        [TestCase("Hold a door open")]
        [TestCase("E. Marsh, farmer · X marks nothing")]
        [TestCase("[Q] not on this pad")]
        [TestCase("press Enter, or hold Everything")]
        [TestCase("RMBX and LMBs")]
        [TestCase("an open [ bracket")]
        [TestCase("")]
        public void Hints_LeaveOtherWordsAlone(string written) => Assert.AreSame(written, ControlHints.Translate(written, Pad));

        /// <summary>The default keys that hints may name: the ones <c>GameInput.NameOf</c> knows.</summary>
        private static readonly string[] Known =
        {
            "A/D", "B", "C", "E", "Esc", "F", "F1", "F3", "F5", "F6", "F7", "F9", "G", "I", "J", "K", "L", "LB", "LMB", "M", "Q", "R", "RMB",
            "S", "Shift", "Space", "Tab", "V", "W", "W/S", "WASD", "X", "1 to 8", "Mouse wheel"
        };

        /// <summary>A key that is still named after every known one was replaced: "(I)", "(F4)", "[P]", "G lists", "hold U".</summary>
        private static readonly Regex LeftOver = new Regex(@"\((?:[A-Z]|F\d{1,2})\)|\[[^\]]*\]|\bF\d{1,2}\b|(?<![\w'’.&-])[B-HJ-Z](?![\w'’.&-])", RegexOptions.CultureInvariant);

        private static IEnumerable<(string Where, string Text)> Guidance()
        {
            foreach (ObjectiveDefinition o in TestSupport.Content.Objectives.Values)
            {
                yield return ("objective " + o.Id, o.Text);
                yield return ("objective " + o.Id, o.Teach);
            }
            yield return ("the guide in the main menu", HelpGuide.Text(null));
            WorldState valley = TestSupport.BareWorld(5);
            yield return ("the guide in the valley", HelpGuide.Text(new GameSession(TestSupport.Content, valley)));
            valley.Home = new StartingHome { Name = "Your house" };
            yield return ("the guide with a home", HelpGuide.Text(new GameSession(TestSupport.Content, valley)));
        }

        /// <summary>The journal and the guide are read with a pad in hand too: a key written so that it is not recognised stays the wrong button.</summary>
        [Test]
        public void TheJournalAndTheGuide_NameKeysThatFollowTheDevice()
        {
            int named = 0;
            foreach ((string where, string text) in Guidance())
            {
                string shown = ControlHints.Translate(text, key =>
                {
                    if (System.Array.IndexOf(Known, key) < 0) return null;
                    named++;
                    return "button";
                }).Replace("[button]", "button").Replace("[Hold button]", "button");
                Match left = LeftOver.Match(shown);
                Assert.IsFalse(left.Success, $"{where}: “{left.Value}” is not a key the game replaces, in “{shown}”.");
            }
            Assert.Greater(named, 25);
        }

        [Test]
        public void DescriptionsOfItemsAndBuildings_NameOnlyKnownKeys()
        {
            var asked = new HashSet<string>();
            string Ask(string key)
            {
                asked.Add(key);
                return "button";
            }
            foreach (BuildingDefinition b in TestSupport.Content.Buildings.Values) ControlHints.Translate(b.Description, Ask);
            foreach (ItemDefinition d in TestSupport.Content.Items.All) ControlHints.Translate(d.Description, Ask);
            CollectionAssert.IsSubsetOf(asked, Known);
            CollectionAssert.Contains(asked, "X", "What can be packed up says how.");
        }

        // ------------------------------------------------------------------ bindings

        private static ControlSlot Slot(string map, string action, string path, ControlUse use, string with = "", string part = "") =>
            new ControlSlot { Map = map, Action = action, Default = path, Path = path, Use = use, With = with, Part = part };

        private static List<ControlSlot> Some() => new List<ControlSlot>
        {
            Slot("Global", "Inventory", "<Keyboard>/i", ControlUse.Always),
            Slot("Player", "Interact", "<Keyboard>/e", ControlUse.Playing),
            Slot("Player", "Shove", "<Keyboard>/v", ControlUse.OnFoot),
            Slot("Player", "Horn", "<Keyboard>/h", ControlUse.Driving),
            Slot("Player", "Move", "<Keyboard>/w", ControlUse.Playing, part: "up"),
            Slot("Tactical", "Rotate View", "<Keyboard>/e", ControlUse.Strategic, part: "positive"),
            Slot("Player", "Jump", "<Gamepad>/buttonSouth", ControlUse.Playing),
            Slot("Global", "Build Menu", "<Gamepad>/buttonSouth", ControlUse.Always, with: "<Gamepad>/leftShoulder")
        };

        [Test]
        public void AKeyIsTaken_OnlyByAnActionThatListensAtTheSameTime()
        {
            List<ControlSlot> all = Some();
            ControlSlot interact = all[1], shove = all[2], horn = all[3];
            Assert.IsEmpty(ControlBindings.Clashes(all), "E on foot and E in the strategic view, A and LB + A, are not the same.");
            Assert.AreSame(all[0], ControlBindings.TakenBy(all, interact, "<Keyboard>/I"), "Whatever the case.");
            Assert.IsNull(ControlBindings.TakenBy(all, shove, "<Keyboard>/h"), "The horn listens only at the wheel.");
            Assert.AreSame(interact, ControlBindings.TakenBy(all, horn, "<Keyboard>/e"));
            Assert.IsNull(ControlBindings.TakenBy(all, interact, "<Keyboard>/e"), "Its own key.");
        }

        [Test]
        public void TakingAKey_ExchangesTheTwo()
        {
            List<ControlSlot> all = Some();
            ControlSlot interact = all[1], inventory = all[0];
            ControlBindings.Give(interact, "<Keyboard>/i", ControlBindings.TakenBy(all, interact, "<Keyboard>/i"));
            Assert.AreEqual("<Keyboard>/i", interact.Path);
            Assert.AreEqual("<Keyboard>/e", inventory.Path);
            // The backpack opens everywhere, so its new key now collides with turning the strategic view.
            Assert.AreEqual(1, ControlBindings.Clashes(all).Count);
        }

        [Test]
        public void ChosenKeys_ComeBackInANewSession()
        {
            List<ControlSlot> all = Some();
            all[4].Path = "<Keyboard>/z";
            all[7].Path = "<Gamepad>/buttonNorth";
            string kept = ControlBindings.Write(all);
            Assert.AreEqual(2, kept.Split('\n').Count(l => l.Length > 0), "Only what was changed is kept.");
            List<ControlSlot> later = Some();
            Assert.AreEqual(2, ControlBindings.Read(kept, later));
            CollectionAssert.AreEqual(all.Select(s => s.Path), later.Select(s => s.Path));
            Assert.AreEqual(0, ControlBindings.Read("Player/Gone||<Keyboard>/e\t<Keyboard>/p\nnonsense\n\t\n", Some()));
            Assert.AreEqual("", ControlBindings.Write(Some()));
        }

        // ------------------------------------------------------------------ moving the focus

        /// <summary>A backpack of 8 by 3 slots, two buttons under it, and a scrolling list on the right with a search field above.</summary>
        private static List<FocusBox> Window()
        {
            var b = new List<FocusBox>();
            for (int i = 0; i < 24; i++) b.Add(new FocusBox(20 + i % 8 * 60, 100 + i / 8 * 60, 56, 56));
            b.Add(new FocusBox(20, 300, 120, 30));
            b.Add(new FocusBox(150, 300, 120, 30));
            b.Add(new FocusBox(560, 60, 300, 28));
            for (int i = 0; i < 10; i++) b.Add(new FocusBox(560, 100 + i * 40, 300, 36, 1, i >= 5));
            return b;
        }

        [Test]
        public void TheStick_MovesThroughAGridAndOutOfIt()
        {
            List<FocusBox> w = Window();
            int Go(int from, FocusFinder.Way way) => FocusFinder.Next(w, from, way);
            Assert.AreEqual(1, Go(0, FocusFinder.Way.Right));
            Assert.AreEqual(8, Go(0, FocusFinder.Way.Down));
            Assert.AreEqual(3, Go(11, FocusFinder.Way.Up));
            Assert.AreEqual(24, Go(16, FocusFinder.Way.Down), "The button under the first slot.");
            Assert.AreEqual(25, Go(24, FocusFinder.Way.Right));
            Assert.AreEqual(27, Go(7, FocusFinder.Way.Right), "The list beside the first row, not the field above it.");
            Assert.AreEqual(-1, Go(0, FocusFinder.Way.Left));
            Assert.AreEqual(26, Go(0, FocusFinder.Way.Up), "Far aside, but the only thing above.");
            Assert.AreEqual(-1, Go(26, FocusFinder.Way.Up));
        }

        [Test]
        public void TheStick_ScrollsAListToItsEndBeforeLeavingIt()
        {
            List<FocusBox> w = Window();
            int at = 27;
            for (int i = 0; i < 9; i++) at = FocusFinder.Next(w, at, FocusFinder.Way.Down);
            Assert.AreEqual(36, at, "Row by row, also the ones out of sight.");
            Assert.AreEqual(-1, FocusFinder.Next(w, at, FocusFinder.Way.Down));
            Assert.AreEqual(26, FocusFinder.Next(w, 27, FocusFinder.Way.Up), "The search field above the first row.");
            Assert.AreEqual(7, FocusFinder.Next(w, 27, FocusFinder.Way.Left));
            for (int i = 0; i < w.Count; i++)
                foreach (FocusFinder.Way way in new[] { FocusFinder.Way.Up, FocusFinder.Way.Down, FocusFinder.Way.Left, FocusFinder.Way.Right })
                {
                    int to = FocusFinder.Next(w, i, way);
                    if (to >= 0) Assert.IsFalse(w[to].Hidden && w[i].List == 0, "Nothing out of sight is reached from outside its list.");
                }
        }

        [Test]
        public void EveryControl_IsReached_OrNamed()
        {
            List<FocusBox> w = Window();
            CollectionAssert.IsEmpty(FocusFinder.Unreached(w, 0));
            Assert.AreEqual(w.Count, FocusFinder.Unreached(w, -1).Count, "Nothing is reached from nowhere.");

            // A foot button is reached from the last row, which stands at the edge of its list by then.
            var list = new List<FocusBox>();
            for (int i = 0; i < 20; i++) list.Add(new FocusBox(0, i * 40, 300, 36, 1, i >= 5));
            list.Add(new FocusBox(0, 220, 300, 30));
            CollectionAssert.IsEmpty(FocusFinder.Unreached(list, 0));

            // Exactly behind another one: every way passes it by.
            CollectionAssert.AreEqual(new[] { 1 }, FocusFinder.Unreached(new List<FocusBox> { new FocusBox(0, 0, 50, 50), new FocusBox(0, 0, 50, 50), new FocusBox(100, 0, 50, 50) }, 0));
        }

        [Test]
        public void AList_IsEnteredAsAWhole_ThoughItsButtonsStandFarToTheRight()
        {
            // A row of choices at the left, a list with a button at the right end of each row, and buttons under it at the left.
            var w = new List<FocusBox> { new FocusBox(0, 0, 100, 26) };
            for (int i = 0; i < 3; i++) w.Add(new FocusBox(1500, 60 + i * 80, 160, 26, 1).In(0, 40, 1700, 700));
            w.Add(new FocusBox(0, 720, 120, 26));
            Assert.AreEqual(1, FocusFinder.Next(w, 0, FocusFinder.Way.Down));
            Assert.AreEqual(3, FocusFinder.Next(w, 4, FocusFinder.Way.Up), "From below its last row comes first.");
            Assert.AreEqual(4, FocusFinder.Next(w, 3, FocusFinder.Way.Down));
            CollectionAssert.IsEmpty(FocusFinder.Unreached(w, 0));
        }

        [Test]
        public void TheFrame_StaysInsideTheList_AndGoesWithARowThatIsScrolledAway()
        {
            FocusBox At(float y) => FocusFinder.InPort(new FocusBox(20, y, 50, 50, 1).In(0, 100, 400, 300));
            Assert.AreEqual((100f, 150f), (At(100).Y, At(100).Bottom), "In sight it is framed whole.");
            Assert.AreEqual((270f, 300f), (At(270).Y, At(270).Bottom), "At the edge of the list the frame ends with it.");
            Assert.AreEqual((100f, 120f), (At(70).Y, At(70).Bottom));
            Assert.AreEqual(0f, At(295).Height, "A line of it is nothing to frame.");
            Assert.AreEqual(0f, At(420).Height);
            Assert.AreEqual(50f, FocusFinder.InPort(new FocusBox(20, 420, 50, 50)).Height, "In no list nothing hides it.");
        }

        [Test]
        public void WhenTheFocusedControlGoes_TheNearestTakesOver()
        {
            List<FocusBox> w = Window();
            FocusBox gone = w[28];
            w.RemoveAt(28);
            Assert.AreEqual(27, FocusFinder.Nearest(w, gone.MiddleX, gone.Y));
            Assert.AreEqual(24, FocusFinder.Nearest(w, 0, 999));
            Assert.AreEqual(-1, FocusFinder.Nearest(new List<FocusBox>(), 0, 0));
        }
    }
}
