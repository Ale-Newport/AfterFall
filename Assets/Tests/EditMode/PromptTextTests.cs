using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Prompts in short lines (PromptText).</summary>
    public class PromptTextTests
    {
        private static List<PromptLine> Split(string prompt)
        {
            var lines = new List<PromptLine>();
            PromptText.Split(prompt, lines);
            return lines;
        }

        private static string[] Told(string prompt) => Split(prompt).Select(l => l.Kind + ": " + l).ToArray();

        [Test]
        public void ALockedDoor_SaysWhatItIs_ThenOneLineForEachKey() =>
            CollectionAssert.AreEqual(new[]
            {
                "Title: Locked", "Note: Needs the key to Elm Wharf Store", "Action: [Hold X] Force it with your crowbar", "Action: [Hold F] Board up"
            }, Told("Locked — needs the key to Elm Wharf Store  · [Hold X] Force it with your crowbar  · [Hold F] Board up"));

        [Test]
        public void LongRemarks_AndFacts_GetLinesOfTheirOwn()
        {
            CollectionAssert.AreEqual(new[] { "Action: [E] Unlock and open", "Note: You have the key to 12 Elm Avenue", "Action: [R] Unlock only" },
                Told("[E] Unlock and open (you have the key to 12 Elm Avenue) · [R] Unlock only"));
            CollectionAssert.AreEqual(new[] { "Action: [E] Search Cupboard (empty)" }, Told("[E] Search Cupboard (empty)"), "a short remark stays");
            CollectionAssert.AreEqual(new[] { "Action: [E] Let Daisy go", "Note: Fleece 40 % grown · fed 80 % · water 60 %", "Action: [Hold X] Untie the bow tie" },
                Told("[E] Let Daisy go · fleece 40 % grown · fed 80 % · water 60 % · [Hold X] Untie the bow tie"));
            CollectionAssert.AreEqual(new[] { "Action: [E] Open the hood", "Action: [R] Inspect", "Note: Pickup: fuel 12 L" }, Told("[E] Open the hood · [R] Inspect\nPickup: fuel 12 L"));
        }

        [Test]
        public void HeldWork_IsALineAndABar()
        {
            PromptLine line = Split("Smashing a window… 43%").Single();
            Assert.AreEqual("Smashing a window…", line.Text);
            Assert.AreEqual(0.43f, line.Progress, 1e-5);
            Assert.AreEqual(-1f, Split("[E] Open door")[0].Progress);
        }

        [Test]
        public void Nothing_IsNoLine()
        {
            Assert.IsEmpty(Split(null));
            Assert.IsEmpty(Split(""));
            Assert.AreEqual(1, Split("[E]").Count + Split("Oak (exhausted)").Count);
        }
    }
}
