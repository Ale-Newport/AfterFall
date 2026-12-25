using System.Collections.Generic;
using System.Linq;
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
                default: return null;
            }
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
