using System.Collections.Generic;
using System.Linq;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The check that finds what is wrong with the layout of a window.</summary>
    public class PanelTests
    {
        private static readonly PanelRect Screen = new PanelRect(0, 0, 1920, 1080);

        private static PanelBox Box(string name, PanelKind kind, int parent, float x, float y, float width, float height)
        {
            var at = new PanelRect(x, y, width, height);
            return new PanelBox { Name = name, Kind = kind, Parent = parent, Place = at, Ink = at };
        }

        private static List<PanelBox> Window(params PanelBox[] parts)
        {
            var all = new List<PanelBox> { Box("the window", PanelKind.Frame, -1, 100, 100, 800, 600) };
            all.AddRange(parts);
            return all;
        }

        private static string Wrong(List<PanelBox> boxes) => string.Join(" | ", PanelCheck.Find(boxes, Screen));

        [Test]
        public void Sound_Window_HasNothingWrong()
        {
            Assert.AreEqual("", Wrong(Window(
                Box("title", PanelKind.Text, 0, 112, 112, 200, 28),
                Box("close", PanelKind.Control, 0, 800, 112, 88, 26),
                Box("slot 1", PanelKind.Slot, 0, 112, 150, 64, 64),
                Box("slot 2", PanelKind.Slot, 0, 182, 150, 64, 64))));
            Assert.AreEqual("", Wrong(new List<PanelBox>()));
        }

        [Test]
        public void Text_OnTopOfText_IsFound_ButNotInItsOwnButton()
        {
            string found = Wrong(Window(
                Box("title", PanelKind.Text, 0, 112, 112, 200, 28),
                Box("description", PanelKind.Text, 0, 112, 130, 400, 20)));
            StringAssert.Contains("title and description lie over each other", found);
            Assert.AreEqual("", Wrong(Window(
                Box("card", PanelKind.Control, 0, 112, 112, 200, 60),
                Box("name", PanelKind.Text, 1, 116, 116, 100, 20),
                Box("number", PanelKind.Text, 1, 230, 116, 60, 20))));
        }

        [Test]
        public void Letters_DecideWhetherTextsOverlap_NotTheirBoxes()
        {
            PanelBox left = Box("left", PanelKind.Text, 0, 112, 112, 300, 20), right = Box("right", PanelKind.Text, 0, 300, 112, 300, 20);
            left.Ink = new PanelRect(112, 112, 100, 20);
            Assert.AreEqual("", Wrong(Window(left, right)));
            left.Ink = new PanelRect(112, 112, 240, 20);
            StringAssert.Contains("left and right lie over each other", Wrong(Window(left, right)));
        }

        [Test]
        public void AnEmptyBand_IsMeasuredFromEdgeToEdge()
        {
            // A page that ends in its upper half, as the page of tests in the creative panel did.
            List<PanelBox> half = Window(Box("title", PanelKind.Text, 0, 112, 100, 200, 28), Box("button", PanelKind.Control, 0, 112, 140, 200, 260));
            Assert.AreEqual(0.5f, PanelCheck.Bare(half), 0.001f);
            // Something beside it goes on down: that is a column, not a band.
            half.Add(Box("list", PanelKind.List, 0, 500, 140, 380, 540));
            half.Add(Box("row", PanelKind.Control, 3, 500, 140, 380, 900));
            Assert.AreEqual(20f / 600f, PanelCheck.Bare(half), 0.001f, "of the row only what the list shows");
            Assert.AreEqual(0f, PanelCheck.Bare(new List<PanelBox>()));
        }

        [Test]
        public void WordsOnABar_LieOverItOnPurpose()
        {
            PanelBox words = Box("words", PanelKind.Text, 1, 120, 112, 100, 18), beside = Box("beside", PanelKind.Text, 1, 180, 112, 100, 18);
            words.Floats = true;
            Assert.AreEqual("", Wrong(Window(Box("bar", PanelKind.Control, 0, 112, 112, 400, 20), words, beside)));
        }

        [Test]
        public void SqueezedButton_IsFound()
        {
            PanelBox close = Box("close", PanelKind.Control, 0, 800, 112, 88, 6);
            close.NeedsHeight = 24;
            StringAssert.Contains("close is 6 high and needs 24", Wrong(Window(close)));
            close.Place = new PanelRect(800, 112, 88, 23);
            Assert.AreEqual("", Wrong(Window(close)), "rounding to whole pixels is no fault");
        }

        [Test]
        public void TextWiderThanItsPlace_IsFound()
        {
            PanelBox name = Box("name", PanelKind.Text, 0, 112, 112, 80, 20);
            name.NeedsWidth = 130;
            StringAssert.Contains("name is 80 wide and needs 130", Wrong(Window(name)));
        }

        [Test]
        public void Slot_BelowTheWindow_OrOffTheScreen_IsFound()
        {
            StringAssert.Contains("slot 1 runs out of the window (14 below)", Wrong(Window(Box("slot 1", PanelKind.Slot, 0, 112, 650, 64, 64))));
            var tall = new List<PanelBox> { Box("the window", PanelKind.Frame, -1, 100, 100, 800, 1200) };
            StringAssert.Contains("the window is off the screen (220 below)", Wrong(tall));
        }

        [Test]
        public void ContentOfAPanel_HasToStayInIt()
        {
            StringAssert.Contains("row 9 runs out of the panel", Wrong(Window(
                Box("the panel", PanelKind.Frame, 0, 112, 150, 300, 200),
                Box("row 9", PanelKind.Text, 1, 120, 340, 100, 20))));
        }

        private static PanelBox List(float height, float content, float scrolled = 0f)
        {
            PanelBox list = Box("the list", PanelKind.List, 0, 112, 150, 300, height);
            list.ScrollsDown = true;
            list.Content = new PanelRect(112, 150 - scrolled, 300, content);
            return list;
        }

        [Test]
        public void List_MayHideWhatItCanScrollTo()
        {
            Assert.AreEqual("", Wrong(Window(List(200, 900), Box("row 20", PanelKind.Control, 1, 112, 900, 300, 30))), "below, within the content");
            Assert.AreEqual("", Wrong(Window(List(200, 900, 400), Box("row 1", PanelKind.Control, 1, 112, -250, 300, 30))), "above, scrolled past");
            StringAssert.Contains("row 40 cannot be scrolled to in the list", Wrong(Window(List(200, 900), Box("row 40", PanelKind.Control, 1, 112, 1100, 300, 30))));
            StringAssert.Contains("wide cannot be scrolled to in the list (100 to the right)", Wrong(Window(List(200, 900), Box("wide", PanelKind.Control, 1, 112, 160, 400, 30))));
        }

        [Test]
        public void HiddenRow_DoesNotCoverWhatStandsUnderTheList()
        {
            PanelBox under = Box("take all", PanelKind.Control, 0, 112, 360, 100, 26), row = Box("row 8", PanelKind.Control, 1, 112, 355, 300, 30);
            Assert.AreEqual("", Wrong(Window(List(200, 900), row, under)));
            under.Place = under.Ink = new PanelRect(112, 340, 100, 26);
            StringAssert.Contains("the list and take all lie over each other", Wrong(Window(List(200, 900), row, under)));
        }

        [Test]
        public void ListSqueezedToNothing_IsFound()
        {
            StringAssert.Contains("the list shows 20 of 900", Wrong(Window(List(20, 900))));
            Assert.AreEqual("", Wrong(Window(List(20, 20))), "a short list of one line shows all of it");
        }

        [Test]
        public void Readouts_AreBesideAWindow_OrGone()
        {
            var window = new PanelRect(100, 100, 800, 600);
            Assert.AreEqual(0, PanelCheck.Beside(new[] { Box("vitals", PanelKind.Control, 0, 18, 720, 300, 20), Box("prompt", PanelKind.Text, 0, 400, 300, 200, 60) }, window).Count);
            CollectionAssert.AreEqual(new[] { "vitals is half behind the window" }, PanelCheck.Beside(new[] { Box("vitals", PanelKind.Control, 0, 18, 600, 300, 20) }, window).ToArray());
            Assert.AreEqual(0, PanelCheck.Beside(new[] { Box("the layer", PanelKind.Frame, -1, 0, 0, 1920, 1080) }, window).Count, "the layer the readouts stand on is behind every window");
        }

        [Test]
        public void TickBox_WithoutAWidth_IsFound()
        {
            PanelBox box = Box("the tick box", PanelKind.Control, 1, 330, 112, 0, 22), field = Box("a field", PanelKind.Control, 0, 112, 112, 218, 24);
            box.NeedsWidth = 20;
            StringAssert.Contains("the tick box is 0 wide and needs 20", Wrong(Window(field, box)));
            box.Place = box.Ink = new PanelRect(300, 112, 28, 22);
            Assert.AreEqual("", Wrong(Window(field, box)));
        }

        [Test]
        public void Message_OverAButtonOfAWindow_IsFound_ButNotOverAMap()
        {
            PanelBox next = Box("next", PanelKind.Control, 0, 780, 660, 108, 28), map = Box("the picture", PanelKind.Control, 0, 200, 150, 560, 500);
            map.Picture = true;
            List<PanelBox> window = Window(next, map);
            var message = new[] { Box("the messages", PanelKind.Frame, -1, 600, 600, 280, 90), Box("You died.", PanelKind.Text, 0, 640, 664, 230, 24) };
            CollectionAssert.AreEqual(new[] { "the message You died. lies over next" }, PanelCheck.Under(window, message).ToArray());
            message[1] = Box("You died.", PanelKind.Text, 0, 400, 610, 230, 24);
            Assert.AreEqual(0, PanelCheck.Under(window, message).Count);
        }

        [Test]
        public void Message_OverARowTheListHides_IsNoFault()
        {
            PanelBox list = Box("the list", PanelKind.List, 0, 112, 150, 700, 300);
            list.Content = new PanelRect(112, 150, 700, 900);
            list.ScrollsDown = true;
            List<PanelBox> window = Window(list, Box("a row", PanelKind.Control, 1, 112, 500, 700, 30));
            Assert.AreEqual(0, PanelCheck.Under(window, new[] { Box("Game saved.", PanelKind.Text, -1, 300, 505, 200, 24) }).Count);
        }

        [TestCase("Right-click clothing to put it on.", true)]
        [TestCase("Close (Esc)", true)]
        [TestCase("Close (B)", false)]
        [TestCase("Choose a stack to take it out.", false)]
        [TestCase("Show performance overlay (F3)", true)]
        [TestCase("Cursor: X 1508, Z 3600 · 514 m from you", true)]
        [TestCase("Cross: X 1508, Z 3600 · 514 m from you", false)]
        [TestCase("Cruise speed 24 m/s; the mouse wheel changes it in flight.", true)]
        [TestCase("Toggle flight (LB + right stick press)", false)]
        public void ATextForTheMouse_IsFound(string text, bool found) => Assert.AreEqual(found, PanelCheck.ForTheMouse(text));

        [Test]
        public void Message_OverTheHotbar_IsFound()
        {
            var boxes = new List<PanelBox>
            {
                Box("the screen", PanelKind.Frame, -1, 0, 0, 1920, 1080), Box("slot 8", PanelKind.Slot, 0, 1177, 998, 64, 64), Box("Game saved.", PanelKind.Text, 0, 1300, 1030, 180, 28)
            };
            Assert.AreEqual(0, PanelCheck.Overlaps(boxes).Count);
            boxes[2] = Box("Your belongings remain where you fell.", PanelKind.Text, 0, 1190, 1030, 290, 28);
            CollectionAssert.AreEqual(new[] { "slot 8 and Your belongings remain where you fell. lie over each other (51x28)" }, PanelCheck.Overlaps(boxes).ToArray());
        }
    }
}
