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
            public float Wall = 3f, DoorAt = 100f, DoorHalf = 0.5f, Ceiling = 2.6f, Step, High = 1e3f;
            public int Asked;
            public bool There = true;

            public float Way(Vec3 a, Vec3 b)
            {
                Asked++;
                if ((a.X - Wall) * (b.X - Wall) >= 0f) return 1f;
                float t = (Wall - a.X) / (b.X - a.X), z = a.Z + (b.Z - a.Z) * t;
                return Math.Abs(z - DoorAt) < DoorHalf || a.Y + (b.Y - a.Y) * t > High ? 1f : t;
            }

            public float Top(Vec3 from) => Math.Abs(from.X - Wall) < 0.1f && from.Y >= High ? High : 0f;

            public bool Stands(Vec3 at) => There;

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
            Assert.IsTrue(f.Holds(new Vec3(2.9f, 1.2f, 0f), 6f), "right up to the wall there is smoke");
            Assert.IsFalse(f.Holds(new Vec3(3.1f, 1.2f, 0f), 6f), "a hand's breadth behind it there is none");
            Assert.IsFalse(f.Holds(new Vec3(4.5f, 1.2f, 2f), 6f));
            Assert.IsTrue(f.Holds(new Vec3(-5f, 1.2f, 0f), 6f), "on the open side it goes as far as it can");
            Assert.IsFalse(f.Hides(new Vec3(3.4f, 1.2f, -5f), new Vec3(3.4f, 1.2f, 5f), 6f), "sight along the far side of the wall is clear");
            Assert.IsTrue(f.Hides(new Vec3(2f, 1.2f, -5f), new Vec3(2f, 1.2f, 5f), 6f));
            Assert.IsTrue(f.Bounded);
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
            Assert.IsTrue(open.Holds(new Vec3(1f, 2.7f, 0f), 6f));
            Assert.IsFalse(open.Holds(new Vec3(1f, 3.2f, 0f), 6f), "from a roof one looks over it");
            Assert.IsFalse(open.Holds(new Vec3(5.6f, 1.9f, 0f), 6f), "it is lower at its rim than in its middle, as it is drawn");
        }

        [Test]
        public void Smoke_RollsOverWhatIsLowerThanItself()
        {
            // Two metres off: sandbags, a fence of barbed wire, a barricade, the wall of a low house, one of two storeys.
            foreach ((float high, bool over) in new[] { (1.0f, true), (1.25f, true), (1.6f, true), (2.4f, true), (3.2f, false), (6f, false) })
            {
                var f = new SmokeField(Vec3.Zero, 6f, 3.3f, new Rooms { Wall = 2f, Ceiling = 50f, High = high });
                Assert.AreEqual(over, f.Holds(new Vec3(3f, 1.2f, 0f), 6f), $"behind {high} m");
                Assert.AreEqual(over, f.Hides(new Vec3(3f, 1.2f, -5f), new Vec3(3f, 1.2f, 5f), 6f), $"along {high} m");
                Assert.AreEqual(high > 1.1f, f.Bounded);
            }
            // The higher it has to climb, the less of it comes down behind.
            float far = 0f;
            foreach (float high in new[] { 1.0f, 1.6f, 2.4f })
            {
                var f = new SmokeField(Vec3.Zero, 6f, 3.3f, new Rooms { Wall = 2f, Ceiling = 50f, High = high });
                f.Spread(100f);
                f.Square(SmokeField.Side / 2 + 6, SmokeField.Side / 2, out float way, out _, out _, out _);
                Assert.Greater(way, far - 1e-3f);
                far = way;
            }
            Assert.Greater(far, 4f);
            // Under a ceiling there is no way over a wall that ends just below it.
            Assert.IsFalse(new SmokeField(Vec3.Zero, 6f, 3.3f, new Rooms { Wall = 2f, High = 2.5f }).Holds(new Vec3(3f, 1.2f, 0f), 6f));
        }

        /// <summary>Level ground with a bank of sandbags across it.</summary>
        private sealed class Bank : ISmokeSpace
        {
            private const float From = 1.6f, To = 2.3f;
            public float High = 1.6f;

            private static bool On(float x) => x > From && x < To;

            public float Way(Vec3 a, Vec3 b)
            {
                if (a.Y > High || (a.X < From && b.X < From) || (a.X > To && b.X > To)) return 1f;
                return On(a.X) ? 0f : Math.Abs(b.X - a.X) < 1e-4f ? 1f : ((a.X < From ? From : To) - a.X) / (b.X - a.X);
            }

            public float Top(Vec3 from) => On(from.X) && from.Y >= High ? High : 0f;

            public bool Stands(Vec3 at) => true;

            public void Column(Vec3 at, float up, out float floor, out float ceiling)
            {
                floor = Top(at);
                ceiling = at.Y + up;
            }
        }

        [Test]
        public void Smoke_ThatRollsOverSomething_DoesNotStandOnItAsAPillar()
        {
            var open = new SmokeField(Vec3.Zero, 6f, 3.3f, null);
            foreach (float high in new[] { 1.3f, 1.6f, 2.2f })
            {
                var f = new SmokeField(Vec3.Zero, 6f, 3.3f, new Bank { High = high });
                Assert.IsTrue(f.Holds(new Vec3(3.3f, 1.2f, 0f), 6f), $"it comes down behind {high} m");
                Assert.Greater(f.Thick(new Vec3(1.95f, high + 0.2f, 0f), 6f), 0f, $"it passes over {high} m");
                for (float x = 0f; x < 4.5f; x += 0.25f)
                    for (float y = 1.2f; y < 7f; y += 0.2f)
                        if (open.Thick(new Vec3(x, y - 1f, 0f), 6f) <= 0f) Assert.AreEqual(0f, f.Thick(new Vec3(x, y, 0f), 6f), $"{high} m high, {x} m off, {y} m up: hardly higher than on level ground");
            }
        }

        [Test]
        public void ABlast_ShowsAboveAWall_AndNotThroughIt()
        {
            var f = new SmokeField(Vec3.Zero, 5f, 8f, new Rooms { Wall = 2f, Ceiling = 50f, High = 3f }, true);
            f.Spread(100f);
            f.Square(SmokeField.Side / 2 + 6, SmokeField.Side / 2, out _, out float open, out _, out float from);
            Assert.Less(open, 0.5f, "along the ground the wall stops it");
            Assert.AreEqual(3f, from, 0.02f, "from the top of the wall on it is seen");
            f.Square(SmokeField.Side / 2 - 6, SmokeField.Side / 2, out _, out open, out _, out from);
            Assert.AreEqual(1f, open);
            Assert.AreEqual(SmokeField.Free, from);
            // Right before the wall as well, or it would be drawn through the foot of it.
            f.Square(SmokeField.Side / 2 + 3, SmokeField.Side / 2, out _, out open, out _, out from);
            Assert.AreEqual(1f, open);
            Assert.AreEqual(3f, from, 0.02f);
            // Over a fence it rolls, at a house of three storeys it ends, and out of a room it does not rise.
            f = new SmokeField(Vec3.Zero, 5f, 8f, new Rooms { Wall = 2f, Ceiling = 50f, High = 1.3f }, true);
            f.Spread(100f);
            f.Square(SmokeField.Side / 2 + 6, SmokeField.Side / 2, out _, out open, out _, out from);
            Assert.AreEqual(1f, open);
            Assert.AreEqual(SmokeField.Free, from);
            foreach (Rooms shut in new[] { new Rooms { Wall = 2f, Ceiling = 50f, High = 9f }, new Rooms { Wall = 2f, High = 3f } })
            {
                f = new SmokeField(Vec3.Zero, 5f, 8f, shut, true);
                f.Spread(100f);
                f.Square(SmokeField.Side / 2 + 6, SmokeField.Side / 2, out _, out open, out _, out from);
                Assert.Less(open, 0.5f);
                Assert.AreEqual(SmokeField.Shut, from);
            }
        }

        [Test]
        public void Smoke_IsWorkedOutAsItSpreads_AndComesOutTheSame()
        {
            var rooms = new Rooms { DoorAt = 1f };
            var atOnce = new SmokeField(Vec3.Zero, 6f, 3.3f, rooms);
            atOnce.Spread(100f);
            var asked = new Rooms { DoorAt = 1f };
            var bit = new SmokeField(Vec3.Zero, 6f, 3.3f, asked);
            Assert.Less(asked.Asked, 20, "nothing much is asked before anybody wants to know");
            int most = 0, before = asked.Asked;
            for (float age = 0f; age < 4f; age += 0.1f)
            {
                float reach = DeviceRules.SmokeReach(6f, age);
                Assert.IsTrue(bit.Holds(new Vec3(-0.5f, 1.2f, 0f), reach));
                Assert.IsFalse(bit.Holds(new Vec3(-reach - 0.3f, 1.2f, 0f), reach), "no farther than it has spread");
                most = Math.Max(most, asked.Asked - before);
                before = asked.Asked;
            }
            Assert.Less(most, rooms.Asked / 3, "a part at a time");
            bit.Spread(100f);
            for (int i = 0; i < SmokeField.Side * SmokeField.Side; i++)
            {
                atOnce.Square(i % SmokeField.Side, i / SmokeField.Side, out float a, out float b, out float c, out float d);
                bit.Square(i % SmokeField.Side, i / SmokeField.Side, out float e, out float f, out float g, out float h);
                Assert.AreEqual((a, b, c, d), (e, f, g, h), $"square {i}");
            }
            Assert.AreEqual(atOnce.Reached, bit.Reached);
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
        public void Smoke_SwellsInSeconds_AndThinsOutAtItsEnd()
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
        public void Smoke_ThatHasThinned_HidesLess_AndInTheEndNothing()
        {
            var f = new SmokeField(Vec3.Zero, 6f, 3.3f, null);
            Vec3 a = new Vec3(-1f, 1.2f, 0f);
            bool Hides(float metres, float beforeTheEnd) => f.Hides(a, a + new Vec3(metres, 0f, 0f), 6f, DeviceRules.SmokeThickness(30f, 30f - beforeTheEnd));
            Assert.IsTrue(Hides(2f, 7f));
            Assert.IsFalse(Hides(2f, 3f), "two metres of it are thin by now");
            Assert.IsTrue(Hides(5f, 3f), "five are not");
            Assert.IsFalse(Hides(5f, 1.5f));
            // Nothing is hidden by what is left of it, not even right across.
            Assert.IsFalse(f.Hides(new Vec3(-20f, 1.2f, 0f), new Vec3(20f, 1.2f, 0f), 6f, DeviceRules.SmokeThickness(30f, 30f)));
            // The light the picture lets through is e^(-2 x thickness x metres) (AfterfallSmoke.hlsl): where nobody is hidden any more there is a tenth of it or more.
            for (float left = 0f; left < 6f; left += 0.25f)
            {
                float thickness = DeviceRules.SmokeThickness(30f, 30f - left);
                bool hidden = Hides(3f, left);
                float through = (float)Math.Exp(-2f * 3f * thickness);
                if (hidden) Assert.Less(through, 0.08f, $"{left} s before the end they are hidden and seen");
                else Assert.Greater(through, 0.02f, $"{left} s before the end they are neither hidden nor seen");
            }
        }

        [Test]
        public void TwoClouds_HideTogether_WhatOneAloneDoesNot()
        {
            GameSession s = TestSupport.NewSession(4119);
            s.Threats.SpawningEnabled = false;
            Vec3 middle = s.Player.Position, a = middle + new Vec3(0f, 0f, -20f), b = middle + new Vec3(0f, 0f, 20f);
            Structure Smokes(float east)
            {
                Structure bomb = TestSupport.Build(s.World, DeviceRules.PlacedDevice, middle + new Vec3(east, 0f, 0f));
                bomb.SourceItem = "smoke_bomb";
                bomb.FuseAt = s.Now;
                s.Devices.Track(bomb);
                return bomb;
            }
            // Beside the line of sight, so that only its rim lies on it.
            float radius = s.Content.Items.Get("smoke_bomb").Device.Radius, aside = radius;
            Structure one = Smokes(aside);
            TestSupport.Run(s, 6.0, 0.1);
            Assert.GreaterOrEqual(one.EndsAt, 0.0);
            float reach = DeviceRules.SmokeReach(radius, 6f);
            var field = new SmokeField(Vec3.Zero, radius, DeviceRules.SmokeHeight(radius), null);
            while (field.Metres(new Vec3(aside, 1.2f, -20f), new Vec3(aside, 1.2f, 20f), reach, 1f, 9f) < 0.9f) aside -= 0.05f;
            one.Position = middle + new Vec3(aside, 0f, 0f);
            one.Smoke = null;
            Assert.IsFalse(s.Devices.Obscures(a, b), "through the rim of one they still see each other");
            Smokes(-aside);
            TestSupport.Run(s, 6.0, 0.1);
            Assert.IsTrue(s.Devices.Obscures(a, b), "two rims are as much smoke as the thick of one");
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

            // The walls of the loaded game are not there yet: the smoke knows its way all the same.
            GameSession t = CorpseTests.Reload(s);
            Structure same = t.World.Structures.Values.Single(x => x.SourceItem == "smoke_bomb");
            foreach (ISmokeSpace walls in new ISmokeSpace[] { null, new Beside(at, 50f) { There = false }, new Beside(at, 1.5f) })
            {
                t.Devices.Space = walls;
                Assert.AreEqual(s.Devices.AgeOf(bomb, s.Content.Items.Get("smoke_bomb").Device), t.Devices.AgeOf(same, t.Content.Items.Get("smoke_bomb").Device), 1e-3f);
                Assert.IsTrue(t.Devices.SmokeAt(same.Position + new Vec3(1f, 0f, 1f)), "as thick as before");
                Assert.IsFalse(t.Devices.SmokeAt(at));
            }
            SmokeField f = s.Devices.SmokeOf(bomb), g = t.Devices.SmokeOf(same);
            for (int i = 0; i < SmokeField.Side * SmokeField.Side; i++)
            {
                f.Square(i % SmokeField.Side, i / SmokeField.Side, out float far, out float open, out float floor, out float ceiling);
                g.Square(i % SmokeField.Side, i / SmokeField.Side, out float far2, out float open2, out float floor2, out float ceiling2);
                Assert.AreEqual((far, open, floor, ceiling), (far2, open2, floor2, ceiling2), $"square {i}");
            }
            Assert.AreEqual((f.Reached, f.Bounded), (g.Reached, g.Bounded));
            // Nobody's smoke is given to what is not a bomb, and a text that is none is passed over.
            Assert.IsNull(SmokeField.Kept(Vec3.Zero, 6f, 3.3f, "wood"));
            Assert.IsNull(SmokeField.Kept(Vec3.Zero, 6f, 3.3f, new string('!', f.Keep().Length)));
        }

        [Test]
        public void Smoke_LetGoWhereNoWallsStandYet_IsWorkedOutAgainOnceTheyDo()
        {
            GameSession s = TestSupport.NewSession(4118);
            s.Threats.SpawningEnabled = false;
            Vec3 at = s.Player.Position;
            var house = new Beside(at, 1.5f) { There = false };
            s.Devices.Space = house;
            Structure bomb = TestSupport.Build(s.World, DeviceRules.PlacedDevice, at + new Vec3(2.5f, 0f, 0f));
            bomb.SourceItem = "smoke_bomb";
            s.Devices.Track(bomb);
            bomb.FuseAt = s.Now;
            TestSupport.Run(s, 3.0, 0.1);
            Assert.GreaterOrEqual(bomb.EndsAt, 0.0);
            Assert.IsTrue(s.Devices.SmokeAt(at), "no wall is there to hold it in");
            Assert.IsNull(bomb.Smoke.Keep(), "a save must not remember it so");
            // The survivor comes nearer and the building is built.
            house.There = true;
            TestSupport.Run(s, 1.0, 0.1);
            Assert.IsFalse(s.Devices.SmokeAt(at), "now it is");
            Assert.IsTrue(s.Devices.SmokeAt(bomb.Position + new Vec3(1f, 0f, 1f)));
            Assert.IsNotNull(bomb.Smoke.Keep());
            SmokeField settled = bomb.Smoke;
            house.There = false;
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreSame(settled, s.Devices.SmokeOf(bomb), "and it stays so when they are gone again");
        }

        [Test]
        public void Smoke_InAHouseThatIsNotBuilt_DoesNotKeepAnotherFromItsWalls()
        {
            GameSession s = TestSupport.NewSession(4118);
            s.Threats.SpawningEnabled = false;
            Vec3 at = s.Player.Position;
            var house = new Beside(at, 1.5f) { There = false, Never = at.X + 100f };
            s.Devices.Space = house;
            // The one far away was set down first and is asked first.
            var bombs = new System.Collections.Generic.List<Structure>();
            foreach (float east in new[] { 120f, 2.5f })
            {
                Structure bomb = TestSupport.Build(s.World, DeviceRules.PlacedDevice, at + new Vec3(east, 0f, 0f));
                bomb.SourceItem = "smoke_bomb";
                s.Devices.Track(bomb);
                bomb.FuseAt = s.Now;
                bombs.Add(bomb);
            }
            TestSupport.Run(s, 1.0, 0.1);
            house.There = true;
            for (int i = 0; i < 20; i++)
            {
                TestSupport.Run(s, 0.1, 0.1);
                foreach (Structure bomb in bombs) s.Devices.SmokeOf(bomb);
            }
            Assert.IsFalse(bombs[0].Smoke.Settled);
            Assert.IsTrue(bombs[1].Smoke.Settled);
            Assert.IsFalse(s.Devices.SmokeAt(at), "the wall holds it in");
        }

        /// <summary>A wall without a door beside a place, east of which the smoke is let go.</summary>
        private sealed class Beside : ISmokeSpace
        {
            private readonly float _x, _y;
            public bool There = true;

            /// <summary>East of here nothing is ever built.</summary>
            public float Never = float.MaxValue;

            public Beside(Vec3 from, float east)
            {
                _x = from.X + east;
                _y = from.Y;
            }

            public float Way(Vec3 a, Vec3 b) => !There || (a.X - _x) * (b.X - _x) >= 0f ? 1f : (_x - a.X) / (b.X - a.X);

            public float Top(Vec3 from) => _y;

            public bool Stands(Vec3 at) => There && at.X < Never;

            public void Column(Vec3 at, float up, out float floor, out float ceiling)
            {
                floor = _y;
                ceiling = at.Y + up;
            }
        }
    }
}
