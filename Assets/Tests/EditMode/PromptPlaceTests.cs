using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The box with the keys leaves the person it is about in sight, and does not dance beside them.</summary>
    public class PromptPlaceTests
    {
        private const float Wide = PromptPlace.Widest / 1920f;

        [Test]
        public void WithNobodyThere_ItStandsWhereItAlwaysDoes()
        {
            Assert.AreEqual(PromptPlace.Usual, PromptPlace.Left(0f, PromptPlace.Usual, Wide), 1e-4f);
            Assert.AreEqual(PromptPlace.Usual, PromptPlace.Left(0f, 0.68f, Wide), 1e-4f, "and goes back there at once");
        }

        [Test]
        public void ItStandsClearOfTheShoulder_AndOnTheScreen([Values(0.4f, 0.52f, 0.55f, 0.6f, 0.66f, 0.7f)] float shoulder)
        {
            float left = PromptPlace.Left(shoulder, PromptPlace.Usual, Wide);
            Assert.Greater(left, shoulder);
            Assert.GreaterOrEqual(left, PromptPlace.Usual);
            Assert.LessOrEqual(left + Wide, 1f);
        }

        [Test]
        public void SomebodyNoseToNose_DoesNotPushItOffTheScreen([Values(1f, 1.6f)] float scale)
        {
            float wide = PromptPlace.Widest * scale / 1920f;
            Assert.LessOrEqual(PromptPlace.Left(0.95f, PromptPlace.Usual, wide) + wide, 1f);
        }

        [Test]
        public void SomebodyWhoShiftsFromFootToFoot_DoesNotMakeItDance()
        {
            float left = PromptPlace.Left(0.565f, PromptPlace.Usual, Wide);
            int moves = 0;
            for (int i = 0; i < 40; i++)
            {
                float next = PromptPlace.Left(i % 2 == 0 ? 0.575f : 0.565f, left, Wide);
                if (next != left) moves++;
                left = next;
            }
            Assert.LessOrEqual(moves, 1);
            Assert.AreEqual(PromptPlace.Usual, PromptPlace.Left(0.45f, left, Wide), 1e-4f, "who steps aside gets it back");
        }
    }
}
