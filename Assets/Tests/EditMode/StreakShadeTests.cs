using System;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What a bus between the eye and a light leaves of the light's streak on the wet road.</summary>
    public sealed class StreakShadeTests
    {
        // A bus on the road, its middle there, turned so many degrees; the eye stands at the origin and looks along Z.
        private static StreakShade.Box Bus(float x, float z, float yaw = 0f, float top = 3.1f)
        {
            double turn = yaw * Math.PI / 180;
            return new StreakShade.Box { X = x, Z = z, Foot = 0f, Top = top, AheadX = (float)Math.Sin(turn), AheadZ = (float)Math.Cos(turn), Half = 1.13f, Front = 3.65f, Back = -3.65f };
        }

        private static float Left(float up, float x, float high, float z, params StreakShade.Box[] boxes) => StreakShade.Left(0f, up, 0f, x, high, z, boxes, boxes.Length);

        [Test]
        public void ABusTakesTheStreakOfASignalBehindIt()
        {
            // The signal on its mast hangs higher than the bus: one can see it over the roof from farther back, but not its streak.
            foreach (float bus in new[] { 6f, 9f, 14f, 22f })
                foreach (float signal in new[] { 3.2f, 5.3f })
                    Assert.AreEqual(0f, Left(1.7f, 0f, signal, 45f, Bus(0f, bus)), 1e-6f, $"bus at {bus} m, signal {signal} m high");
            Assert.AreEqual(0f, Left(1.7f, 10f, 3.2f, 40f, Bus(2.5f, 10f, 14f)), 1e-6f, "beside the middle of the picture as well");
        }

        [Test]
        public void WhatStandsElsewhereTakesNothing()
        {
            Assert.AreEqual(1f, Left(1.7f, 0f, 3.2f, 45f), "an empty street");
            Assert.AreEqual(1f, Left(1.7f, 0f, 3.2f, 45f, Bus(4f, 14f)), "in the lane beside it");
            Assert.AreEqual(1f, Left(1.7f, 0f, 3.2f, 45f, Bus(0f, 52f)), "behind the signal");
            Assert.AreEqual(1f, Left(1.7f, 0f, 3.2f, 45f, Bus(0f, -8f)), "behind the eye");
            Assert.AreEqual(1f, Left(2f, 0f, 3.2f, 45f, Bus(0f, 1f)), "the one the eye sits in");
        }

        [Test]
        public void ItCountsWhichWayItStands()
        {
            Assert.AreEqual(1f, Left(1.7f, 0f, 3.2f, 45f, Bus(2.5f, 14f)), "along the street");
            Assert.AreEqual(0f, Left(1.7f, 0f, 3.2f, 45f, Bus(2.5f, 14f, 90f)), 1e-6f, "across it");
        }

        [Test]
        public void AStreetLampRightBehindItShinesOverIt()
        {
            // Nine metres up, at 25 m: its light passes 5.3 m high over the back of the bus on its way to where the road mirrors it, 4 m from the eye.
            Assert.Greater(Left(1.7f, 0f, 9f, 25f, Bus(0f, 20f)), 0.6f);
            Assert.Less(Left(1.7f, 0f, 9f, 60f, Bus(0f, 20f)), 0.2f, "a lamp far down the street does not");
            // With the bus right before the eye the same light would have to pass at 2.6 m, through its rear window.
            Assert.Less(Left(1.7f, 0f, 9f, 16f, Bus(0f, 10f)), 0.4f);
        }

        [Test]
        public void FromAboveOneSeesTheRoadBehindIt()
        {
            // From a balcony the bright part of the streak lies beyond the bus, where nothing stands in its light.
            Assert.Greater(Left(9f, 0f, 5.3f, 60f, Bus(0f, 10f)), 0.6f);
            Assert.AreEqual(0f, Left(1.7f, 0f, 5.3f, 60f, Bus(0f, 10f)), 1e-6f);
        }

        [Test]
        public void ItComesAndGoesInParts_AndTwoTakeNoLessThanOne()
        {
            // As the bus drives away from the eye the road before it gets its light back piece by piece, never less of it.
            float last = 0f;
            for (float z = 6f; z < 40f; z += 0.5f)
            {
                float left = Left(1.7f, 0f, 9f, 42f, Bus(0f, z));
                Assert.That(left, Is.InRange(0f, 1f));
                Assert.GreaterOrEqual(left, last - 0.36f, $"at {z} m");
                Assert.LessOrEqual(Left(1.7f, 0f, 9f, 42f, Bus(0f, z), Bus(0f, 30f)), left + 1e-6f, $"at {z} m");
                last = left;
            }
            Assert.Greater(Left(1.7f, 0f, 5.3f, 45f, Bus(0f, 40.5f)), 0.5f, "under a signal on its mast it leaves the road at the eye its light");
            Assert.AreEqual(0f, Left(1.7f, 0f, 3.2f, 45f, Bus(0f, 40.5f)), 1e-6f, "a signal no higher than its roof is hidden with its streak");
        }
    }
}
