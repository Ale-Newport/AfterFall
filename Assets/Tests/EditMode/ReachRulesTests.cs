using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What is offered without the crosshair on it, and what waits while there is a fight.</summary>
    public class ReachRulesTests
    {
        [Test]
        public void WhatIsNear_IsMeantOnlyWhereTheSurvivorLooks([Values(-190f, 0f, 90f, 355f)] float view)
        {
            for (float off = -180f; off <= 180f; off += 5f)
            {
                double a = (view + off) * System.Math.PI / 180.0;
                bool meant = ReachRules.Meant(KeyTarget.Door, view, 0f, (float)System.Math.Sin(a) * 1.5f, (float)System.Math.Cos(a) * 1.5f, 2.1f);
                if (System.Math.Abs(off) < ReachRules.Cone - 1f) Assert.IsTrue(meant, $"{off} degrees aside");
                if (System.Math.Abs(off) > ReachRules.Cone + 1f) Assert.IsFalse(meant, $"{off} degrees aside");
            }
        }

        [Test]
        public void WhatLiesAtTheFeet_IsMeantWhateverWayTheyLook()
        {
            Assert.IsTrue(ReachRules.Meant(KeyTarget.Other, 0f, 0f, 0.1f, -0.3f, 0.4f));
            Assert.IsFalse(ReachRules.Meant(KeyTarget.Other, 0f, 0f, 0.1f, -0.9f, 0.4f));
        }

        [Test]
        public void WhoeverLooksIntoTheSky_DoesNotMeanTheFireBesideThem()
        {
            const float fire = 0.4f, door = 2.1f;
            bool Before(float pitch, float top, float north = 1.4f) => ReachRules.Meant(KeyTarget.Other, 0f, pitch, 0f, north, top);
            Assert.IsTrue(Before(0f, fire), "straight ahead");
            Assert.IsTrue(Before(-40f, fire), "down at it");
            Assert.IsTrue(Before(15f, fire), "a little up, as over uneven ground");
            Assert.IsFalse(Before(30f, fire), "it is not in the picture, and X held would tear it down");
            Assert.IsTrue(Before(30f, door), "what is taller than they are is still before them");
            Assert.IsTrue(Before(30f, fire, 0.3f), "right at the feet it counts as before");
        }

        [Test]
        public void AWindow_IsNeverMeantByItsNearness()
        {
            Assert.IsFalse(ReachRules.Meant(KeyTarget.Window, 0f, 0f, 0f, 1f, 2.3f));
            Assert.IsFalse(ReachRules.Meant(KeyTarget.Window, 0f, 0f, 0f, 0.1f, 2.3f));
        }

        private static Reached Taken(KeyTarget at, bool fight = false, bool striking = false, bool aiming = false, bool inHand = false, bool blocked = false) =>
            ReachRules.InFight(at, fight, striking, aiming, inHand, blocked);

        [Test]
        public void InAFight_TheDeadWait_ButWorkBegunAtThemGoesOn()
        {
            Assert.AreEqual(Reached.LeftAlone, Taken(KeyTarget.Body, fight: true), "one is after the survivor");
            Assert.AreEqual(Reached.LeftAlone, Taken(KeyTarget.Body, striking: true), "a blow");
            Assert.AreEqual(Reached.LeftAlone, Taken(KeyTarget.Body, aiming: true), "an aimed shot");
            Assert.AreEqual(Reached.Offered, Taken(KeyTarget.Body));
            Assert.AreEqual(Reached.Offered, Taken(KeyTarget.Body, fight: true, inHand: true), "nobody stops digging without a word");
        }

        [Test]
        public void AWindow_IsBoardedUpUnderAttack_AndNeverLosesItsKeys()
        {
            Assert.AreEqual(Reached.Offered, Taken(KeyTarget.Window, fight: true), "the planks are for just that");
            Assert.AreEqual(Reached.Offered, Taken(KeyTarget.Window, fight: true, striking: true), "the blow goes into it");
            Assert.AreEqual(Reached.Unnamed, Taken(KeyTarget.Window, fight: true, blocked: true));
            Assert.AreEqual(Reached.Unnamed, Taken(KeyTarget.Window, aiming: true));
            for (int i = 0; i < 32; i++)
            {
                Reached window = Taken(KeyTarget.Window, (i & 1) != 0, (i & 2) != 0, (i & 4) != 0, (i & 8) != 0, (i & 16) != 0);
                Assert.AreNotEqual(Reached.LeftAlone, window, "a key held at it would go to what stands beside it, or do nothing without a word");
                Assert.AreEqual(Reached.Offered, Taken(KeyTarget.Door, (i & 1) != 0, (i & 2) != 0, (i & 4) != 0, (i & 8) != 0, (i & 16) != 0), "a door is shut in its face");
            }
        }
    }
}
