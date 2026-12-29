using System;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The line at the foot of the screen says what the gamepad's buttons do to the stack in the frame.</summary>
    public class PadWordsTests
    {
        private static string Line(SlotAction does) => PadWords.Slot(does, "A", "X", "RB");

        [Test]
        public void AStackThatGoesToTheOtherSide_IsMoved()
        {
            Assert.AreEqual("A move · RB move half", Line(SlotAction.Move));
            Assert.AreEqual("A take · RB take half", Line(SlotAction.Take));
            Assert.AreEqual("A put in · RB put in half", Line(SlotAction.PutIn));
        }

        [Test]
        public void OnlyWhereAStackCanBeUsed_IsTheButtonForItNamed()
        {
            foreach (SlotAction does in Enum.GetValues(typeof(SlotAction)))
            {
                Assert.AreEqual(PadWords.Uses(does), Line(does).Contains("X "), $"{does}: \"{Line(does)}\"");
                Assert.AreEqual(does == SlotAction.Choose, PadWords.Uses(does), does.ToString());
            }
        }

        [Test]
        public void TheWayOut_EndsTheLine_WhereThereIsOne()
        {
            Assert.AreEqual("A move · RB move half · B close", PadWords.With(Line(SlotAction.Move), "B", "close"));
            Assert.AreEqual("B close", PadWords.With(Line(SlotAction.None), "B", "close"));
            Assert.AreEqual("A choose", PadWords.With("A choose", "B", ""));
        }
    }
}
