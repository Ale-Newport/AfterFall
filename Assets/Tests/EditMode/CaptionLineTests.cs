using Afterfall.Domain.Audio;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The one line of captions: what is about to hurt comes first, then what is new, then what goes on.</summary>
    public sealed class CaptionLineTests
    {
        private const string Lunge = "[An infected lunges — ahead]", Breath = "[An infected draws breath behind you]", Swells = "[The body swells and hisses]", Glass = "[Glass breaks ahead]",
            Climbs = "[Something climbs through a window ahead]", Door = "[Pounding on a door]", Window = "[Pounding on a window]", Shots = "[Shots in the distance]", Moan = "[Infected moan]";

        private static bool Lunges(CaptionLine l, float now) => l.Offer(Lunge, CaptionRank.Danger, "lunge", now);
        private static bool Pounds(CaptionLine l, float now) => l.Offer(Door, CaptionRank.Threat, "breach", now);
        private static bool Once(CaptionLine l, string text, CaptionRank rank, float now) => l.Offer(text, rank, null, now);

        [Test]
        public void ACaptionStandsForAMomentAndIsGone()
        {
            var l = new CaptionLine();
            Assert.IsTrue(Once(l, Shots, CaptionRank.News, 5f));
            Assert.AreEqual(Shots, l.Text);
            Assert.AreEqual(5f + CaptionLine.StandSeconds, l.Until, 1e-4f);
            Assert.IsTrue(l.Offer(Moan, CaptionRank.Background, "idle", l.Until), "then the least of them has the line");
        }

        [Test]
        public void TheBreathOfAScreamer_IsReadWhateverElseHappens()
        {
            // In one tick an infected calls the others and another draws breath.
            var l = new CaptionLine();
            Assert.IsTrue(l.Offer("[An infected calls the others]", CaptionRank.Threat, "call", 10f));
            Assert.IsTrue(Once(l, Breath, CaptionRank.Danger, 10f));
            Assert.IsFalse(l.Offer("[An infected calls the others]", CaptionRank.Threat, "call", 10.4f));
            Assert.IsFalse(l.Offer("[It has seen you]", CaptionRank.Threat, "chase", 10.6f));
            Assert.IsFalse(Lunges(l, 10.8f), "a blow comes again; the breath does not");
            Assert.AreEqual(Breath, l.Text);
            Assert.IsTrue(Once(l, "[A shrill scream]", CaptionRank.Danger, 11.5f));
            Assert.IsFalse(Lunges(l, 12f));
            Assert.IsTrue(Lunges(l, 13.1f));

            // And in the middle of a fight.
            l = new CaptionLine();
            for (float t = 0f; t < 6f; t += 0.7f) Lunges(l, t);
            Assert.IsTrue(Once(l, Swells, CaptionRank.Danger, 6f));
            Assert.IsFalse(Lunges(l, 6.3f));
            Assert.IsFalse(Lunges(l, 7f));
            Assert.AreEqual(Swells, l.Text);
            Assert.IsTrue(Lunges(l, 7.6f));
        }

        [Test]
        public void AWindowThatBreaks_AndWhatClimbsIn_AreToldOverTheBlows()
        {
            var l = new CaptionLine();
            for (float t = 0f; t < 8f; t += 1.3f) l.Offer(Window, CaptionRank.Threat, "breach", t);
            Assert.AreEqual(Window, l.Text);
            // The last blow is told in the same tick in which the pane gives way.
            Assert.IsTrue(Once(l, Glass, CaptionRank.Danger, 9f));
            Assert.IsFalse(l.Offer(Window, CaptionRank.Threat, "breach", 9f));
            Assert.AreEqual(Glass, l.Text);
            Assert.IsTrue(Once(l, Climbs, CaptionRank.Danger, 9.8f));
            Assert.AreEqual(Climbs, l.Text);
        }

        [Test]
        public void WhatGoesOn_DoesNotKeepTheLineFromWhatIsNew()
        {
            // Somebody beats at the door for a minute; what is new gets through every time but in the first moments.
            for (float at = CaptionLine.StandSeconds; at < 60f; at += 3.7f)
            {
                var l = new CaptionLine();
                bool told = false;
                float gone = -1f;
                for (int i = 0; i < 600; i++)
                {
                    float t = i * 0.1f;
                    if (i % 12 == 0) Pounds(l, t);
                    if (told || t < at)
                    {
                        if (told && gone < 0f && l.Text != Shots) gone = t;
                        continue;
                    }
                    told = true;
                    Assert.IsTrue(Once(l, Shots, CaptionRank.News, t), $"at {t}");
                }
                if (!told || gone < 0f) continue;
                Assert.GreaterOrEqual(gone - at, CaptionLine.ReadSeconds - 0.11f, "long enough to be read");
                Assert.LessOrEqual(gone - at, CaptionLine.StandSeconds + 0.1f, "and the door is told again");
            }
        }

        [Test]
        public void TwoThingsThatGoOn_DoNotHoldTheLineTogether()
        {
            var l = new CaptionLine();
            for (float t = 0f; t < 12f; t += 0.5f)
            {
                Pounds(l, t);
                l.Offer("[It has seen you]", CaptionRank.Threat, "chase", t + 0.25f);
            }
            Assert.IsTrue(Once(l, Shots, CaptionRank.News, 12f));
        }

        [Test]
        public void NewsAfterNews_DoesNotHideAFight()
        {
            var l = new CaptionLine();
            float hidden = 0f, longest = 0f;
            for (int i = 0; i < 400; i++)
            {
                float t = i * 0.1f;
                if (i % 9 == 0) Once(l, Shots, CaptionRank.News, t);
                if (i % 5 == 0) Lunges(l, t);
                hidden = l.Text == Lunge ? 0f : hidden + 0.1f;
                longest = System.Math.Max(longest, hidden);
            }
            Assert.Less(longest, CaptionLine.ReadSeconds + 0.6f, "the blows are back once a line could be read");
        }

        [Test]
        public void WhatIsNewHoldsTheLineAgainstWhatMattersLess()
        {
            var l = new CaptionLine();
            Assert.IsTrue(Pounds(l, 0f));
            Assert.IsFalse(Once(l, Shots, CaptionRank.News, 1f));
            Assert.IsFalse(l.Offer(Moan, CaptionRank.Background, "idle", 1f));
            Assert.IsTrue(Lunges(l, 1f), "a danger never waits for it");
            Assert.IsFalse(Pounds(l, 1.2f));
            Pounds(l, 5f);
            Assert.AreEqual(Door, l.Text);
            Lunges(l, 5.2f);
            Assert.AreEqual(Door, l.Text, "told a moment ago: the blows at the door may be read first");
            Lunges(l, 6.6f);
            Assert.AreEqual(Lunge, l.Text);
        }

        [Test]
        public void TheBackgroundNeverPushesAnythingAway_AndGivesWayAtOnce()
        {
            var l = new CaptionLine();
            for (float t = 0f; t < 20f; t += 1f)
            {
                Pounds(l, t);
                Assert.IsFalse(l.Offer(Moan, CaptionRank.Background, "idle", t + 0.5f));
            }
            l = new CaptionLine();
            Assert.IsTrue(l.Offer("[A car radio plays music]", CaptionRank.Background, "radio", 0f));
            Assert.IsFalse(l.Offer(Moan, CaptionRank.Background, "idle", 0.5f));
            Assert.IsTrue(l.Offer(Moan, CaptionRank.Background, "idle", 1.6f));
            Assert.IsTrue(l.Offer("[Infected growl, searching]", CaptionRank.News, "search", 1.7f));
        }

        [Test]
        public void WhatGoesOn_FollowsWithItsWords_AndIsNewAgainAfterAPause()
        {
            var l = new CaptionLine();
            Assert.IsTrue(l.Offer("[Infected lunges ahead]", CaptionRank.Danger, "lunge", 0f));
            Assert.IsTrue(l.Offer("[Infected lunges behind you]", CaptionRank.Danger, "lunge", 0.4f));
            Assert.AreEqual("[Infected lunges behind you]", l.Text);
            // A minute later the first blow of another fight does not wait for the shots to be read.
            Assert.IsTrue(Once(l, Shots, CaptionRank.News, 60f));
            Assert.IsTrue(Lunges(l, 60.2f));
        }

        [Test]
        public void WhatBreaksBesideTheSurvivor_IsADanger_AndNewsFurtherOff()
        {
            Assert.AreEqual(CaptionRank.Danger, CaptionLine.At(3f));
            Assert.AreEqual(CaptionRank.News, CaptionLine.At(45f));
            Assert.AreEqual(CaptionRank.News, CaptionLine.At(12f, 8f), "gas does not reach so far");
        }
    }
}
