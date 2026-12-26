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
                bool meant = ReachRules.Meant(KeyTarget.Door, view, (float)System.Math.Sin(a) * 1.5f, (float)System.Math.Cos(a) * 1.5f);
                if (System.Math.Abs(off) < ReachRules.Cone - 1f) Assert.IsTrue(meant, $"{off} degrees aside");
                if (System.Math.Abs(off) > ReachRules.Cone + 1f) Assert.IsFalse(meant, $"{off} degrees aside");
            }
        }

        [Test]
        public void WhatLiesAtTheFeet_IsMeantWhateverWayTheyLook()
        {
            Assert.IsTrue(ReachRules.Meant(KeyTarget.Other, 0f, 0.1f, -0.3f));
            Assert.IsFalse(ReachRules.Meant(KeyTarget.Other, 0f, 0.1f, -0.9f));
        }

        [Test]
        public void AWindow_IsNeverMeantByItsNearness()
        {
            Assert.IsFalse(ReachRules.Meant(KeyTarget.Window, 0f, 0f, 1f));
            Assert.IsFalse(ReachRules.Meant(KeyTarget.Window, 0f, 0f, 0.1f));
        }

        [Test]
        public void InAFight_TheDeadWait_AndAWindowOnlyWhileOneOfThemIsInIt()
        {
            Assert.IsTrue(ReachRules.Waits(KeyTarget.Body, true, false, false), "one is after the survivor");
            Assert.IsTrue(ReachRules.Waits(KeyTarget.Body, false, true, false), "a blow or an aimed shot");
            Assert.IsFalse(ReachRules.Waits(KeyTarget.Body, false, false, false));
            Assert.IsFalse(ReachRules.Waits(KeyTarget.Window, true, false, false), "out through the window is a way to get off");
            Assert.IsTrue(ReachRules.Waits(KeyTarget.Window, true, false, true));
            Assert.IsTrue(ReachRules.Waits(KeyTarget.Window, false, true, false));
            Assert.IsFalse(ReachRules.Waits(KeyTarget.Door, true, true, true), "a door is shut in its face");
        }
    }
}
