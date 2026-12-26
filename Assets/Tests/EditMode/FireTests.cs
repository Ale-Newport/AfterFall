using System;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Smoke as it is seen and as it counts (<see cref="SmokeField"/>): how it spreads, what holds it in, when it thins.</summary>
    public class FireTests
    {
        /// <summary>Two rooms side by side: a wall at x = 3 with a doorway in it, a ceiling, and level ground outside at will.</summary>
        private sealed class Rooms : ISmokeSpace
        {
            public float Wall = 3f, DoorAt = 100f, DoorHalf = 0.5f, Ceiling = 2.6f, Step;
            public int Asked;

            public float Way(Vec3 a, Vec3 b)
            {
                Asked++;
                if ((a.X - Wall) * (b.X - Wall) >= 0f) return 1f;
                float t = (Wall - a.X) / (b.X - a.X), z = a.Z + (b.Z - a.Z) * t;
                return Math.Abs(z - DoorAt) < DoorHalf ? 1f : t;
            }

            public void Column(Vec3 at, float up, out float floor, out float ceiling)
            {
                floor = at.X < -3f ? Step : 0f;
                ceiling = Ceiling < at.Y + up ? Ceiling : at.Y + up;
            }
        }

        private static readonly Vec3 High = new Vec3(0f, 1.2f, 0f);

        [Test]
        public void Smoke_StopsAtAWall_AndFillsTheRoomUpToIt()
        {
            var f = new SmokeField(Vec3.Zero, 6f, 3.3f, new Rooms());
            Assert.IsTrue(f.Bounded);
            Assert.IsTrue(f.Holds(new Vec3(2.9f, 1.2f, 0f), 6f), "right up to the wall there is smoke");
            Assert.IsFalse(f.Holds(new Vec3(3.1f, 1.2f, 0f), 6f), "a hand's breadth behind it there is none");
            Assert.IsFalse(f.Holds(new Vec3(4.5f, 1.2f, 2f), 6f));
            Assert.IsTrue(f.Holds(new Vec3(-5f, 1.2f, 0f), 6f), "on the open side it goes as far as it can");
            Assert.IsFalse(f.Hides(new Vec3(3.4f, 1.2f, -5f), new Vec3(3.4f, 1.2f, 5f), 6f), "sight along the far side of the wall is clear");
            Assert.IsTrue(f.Hides(new Vec3(2f, 1.2f, -5f), new Vec3(2f, 1.2f, 5f), 6f));
        }

        [Test]
        public void Smoke_GoesThroughADoorway_ButTheLongWayRound()
        {
            var f = new SmokeField(Vec3.Zero, 6f, 3.3f, new Rooms { DoorAt = 1f });
            Assert.IsTrue(f.Holds(new Vec3(4f, 1.2f, 1.3f), 6f), "smoke comes through the door");
            // Straight through the wall it would be 5 m; round by the doorway it is over 6.
            Assert.IsFalse(f.Holds(new Vec3(3.4f, 1.2f, -3.6f), 6f), "the corner beside the door is too far round");
            f.Square(SmokeField.Side / 2 + 7, SmokeField.Side / 2 - 3, out float far, out _, out _, out _);
            Assert.Greater(far, Vec3.DistanceXZ(Vec3.Zero, new Vec3(3.75f, 0f, -1.25f)) + 0.15f, "behind the wall the way is longer than the crow flies");
        }

        [Test]
        public void Smoke_StaysUnderTheCeiling_AndFollowsTheFloor()
        {
            var f = new SmokeField(Vec3.Zero, 6f, 3.3f, new Rooms { Step = 0.5f });
            Assert.IsTrue(f.Holds(new Vec3(1f, 2.5f, 0f), 6f));
            Assert.IsFalse(f.Holds(new Vec3(1f, 2.7f, 0f), 6f), "nobody upstairs chokes on it");
            f.Square(SmokeField.Side / 2 - 9, SmokeField.Side / 2, out _, out _, out float floor, out _);
            Assert.AreEqual(0.5f, floor, 1e-3f, "up a step");
            var open = new SmokeField(Vec3.Zero, 6f, 3.3f, null);
            Assert.IsFalse(open.Bounded);
            Assert.IsTrue(open.Holds(new Vec3(1f, 3.2f, 0f), 6f));
            Assert.IsFalse(open.Holds(new Vec3(1f, 3.6f, 0f), 6f), "from a roof one looks over it");
        }

        [Test]
        public void Smoke_InTheOpen_IsRound_WhateverHoldsItIn()
        {
            // A wall far away must not change its shape: straight ways stay straight.
            var free = new SmokeField(Vec3.Zero, 6f, 3.3f, null);
            var rooms = new Rooms { Wall = 50f, Ceiling = 50f };
            var walled = new SmokeField(Vec3.Zero, 6f, 3.3f, rooms);
            for (int i = 0; i < 36; i++)
            {
                var way = new Vec3((float)Math.Cos(i * Math.PI / 18), 0f, (float)Math.Sin(i * Math.PI / 18));
                foreach (SmokeField f in new[] { free, walled })
                {
                    Assert.IsTrue(f.Holds(way * 5.8f + High, 6f), $"{i * 10} degrees");
                    Assert.IsFalse(f.Holds(way * 6.2f + High, 6f), $"{i * 10} degrees");
                }
            }
            Assert.AreEqual(free.Reached, walled.Reached, 12);
            Assert.Less(rooms.Asked, 9000, "a few thousandths of a second of asking");
        }

        [Test]
        public void Smoke_SwellsInSeconds_AndIsSeenThroughWhenItNoLongerHides()
        {
            Assert.AreEqual(DeviceRules.SmokeAtOnce, DeviceRules.SmokeReach(6f, 0f), 1e-3f);
            Assert.That(DeviceRules.SmokeReach(6f, 1f), Is.InRange(4f, 4.8f));
            Assert.Greater(DeviceRules.SmokeReach(6f, 3f), 5.7f);
            Assert.AreEqual(1f, DeviceRules.SmokeThickness(30f, 20f));
            Assert.Greater(DeviceRules.SmokeThickness(30f, 27f), 0.4f);
            Assert.That(DeviceRules.SmokeThickness(30f, 30f), Is.InRange(0.05f, 0.15f), "at its end only a haze is left");
            Assert.Less(DeviceRules.SmokeThickness(30f, 34f), 0.03f);
        }

        [Test]
        public void Smoke_HidesWhatStandsBehindIt_NotWhatIsWithinReach()
        {
            var f = new SmokeField(Vec3.Zero, 6f, 3.3f, null);
            Vec3 a = new Vec3(-1f, 1.2f, 0f);
            Assert.IsFalse(f.Hides(a, a + new Vec3(1.2f, 0f, 0f), 6f), "at arm's length one sees them even in the thick of it");
            Assert.IsTrue(f.Hides(a, a + new Vec3(3f, 0f, 0f), 6f));
            Assert.IsTrue(f.Hides(new Vec3(-20f, 1.2f, 0f), new Vec3(20f, 1.2f, 0f), 6f));
            Assert.IsFalse(f.Hides(new Vec3(-20f, 1.2f, 5.98f), new Vec3(20f, 1.2f, 5.98f), 6f), "grazing its edge");
            Assert.IsFalse(f.Hides(new Vec3(-20f, 1.2f, 7f), new Vec3(20f, 1.2f, 7f), 6f));
            Assert.IsTrue(f.Hides(new Vec3(0f, 1.2f, 0f), new Vec3(0f, 9f, 0f), 6f), "straight up out of it");
        }

        [Test]
        public void ASmokeBomb_InARoom_ChokesNobodyNextDoor_AndIsTheSameAfterLoading()
        {
            GameSession s = TestSupport.NewSession(4117);
            s.Threats.SpawningEnabled = false;
            Vec3 at = s.Player.Position;
            s.Devices.Space = new Beside(at, 1.5f);
            s.Player.Inventory.TryAdd("smoke_bomb", 1);
            s.Player.NextActionTime = 0;
            int slot = Enumerable.Range(0, s.Player.Inventory.SlotCount).First(i => s.Player.Inventory.GetSlot(i).ItemId == "smoke_bomb");
            Assert.IsTrue(s.ThrowItem(slot, at + new Vec3(2.5f, 0f, 0f), EntityId.None).Ok);
            Structure bomb = s.World.Structures.Values.Single(x => x.SourceItem == "smoke_bomb");
            for (int i = 0; i < 40 && bomb.EndsAt < 0.0; i++) TestSupport.Run(s, 0.1, 0.1);
            TestSupport.Run(s, 4.0, 0.1);
            Assert.IsNotNull(s.Devices.SmokeOf(bomb));
            Assert.IsFalse(s.Devices.SmokeAt(at), "the wall keeps it out");
            Assert.IsFalse(s.InSmoke);
            Assert.IsTrue(s.Devices.SmokeAt(bomb.Position + new Vec3(1f, 0f, 1f)));

            GameSession t = CorpseTests.Reload(s);
            Structure same = t.World.Structures.Values.Single(x => x.SourceItem == "smoke_bomb");
            t.Devices.Space = new Beside(at, 1.5f);
            Assert.AreEqual(s.Devices.AgeOf(bomb, s.Content.Items.Get("smoke_bomb").Device), t.Devices.AgeOf(same, t.Content.Items.Get("smoke_bomb").Device), 1e-3f);
            Assert.IsTrue(t.Devices.SmokeAt(same.Position + new Vec3(1f, 0f, 1f)), "as thick as before");
            Assert.IsFalse(t.Devices.SmokeAt(at));
            t.Devices.Space = null;
            Assert.IsTrue(t.Devices.SmokeAt(at), "without the wall it would be there");
        }

        /// <summary>A wall without a door beside a place, east of which the smoke is let go.</summary>
        private sealed class Beside : ISmokeSpace
        {
            private readonly float _x, _y;

            public Beside(Vec3 from, float east)
            {
                _x = from.X + east;
                _y = from.Y;
            }

            public float Way(Vec3 a, Vec3 b) => (a.X - _x) * (b.X - _x) >= 0f ? 1f : (_x - a.X) / (b.X - a.X);

            public void Column(Vec3 at, float up, out float floor, out float ceiling)
            {
                floor = _y;
                ceiling = at.Y + up;
            }
        }
    }
}
