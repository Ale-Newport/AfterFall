using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>How people go through a street door: it opens before anybody is in it, one after another, and falls shut.</summary>
    public sealed class DoorwayTests
    {
        private const float Dt = 1f / 60f;

        private sealed class Seen
        {
            public int Opened, Shut, Reached;
            public float Closest = float.MaxValue, Seconds;
        }

        // How near a point is to the leaf as it stands now.
        private static double ToLeaf(Doorway door, Doorway.Guest g)
        {
            double a = door.Angle * Math.PI / 180, x = Math.Cos(a), z = Math.Sin(a);
            double along = Math.Max(0, Math.Min(Doorway.Leaf, (g.X - Doorway.Hinge) * x + g.Z * z));
            double dx = g.X - Doorway.Hinge - along * x, dz = g.Z - along * z;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Runs a door until nobody is at it and it is shut, and looks at every frame.</summary>
        private static Seen Watch(Doorway door, Action<float> each = null, float most = 20f)
        {
            var seen = new Seen();
            for (float t = 0; t < most; t += Dt)
            {
                each?.Invoke(t);
                door.Step(Dt);
                seen.Seconds = t;
                seen.Opened += door.Opened ? 1 : 0;
                seen.Shut += door.Shut ? 1 : 0;
                List<Doorway.Guest> there = door.Guests.Where(g => !g.Done).ToList();
                foreach (Doorway.Guest g in there)
                {
                    seen.Reached += g.Reaches ? 1 : 0;
                    if (!door.StandsOpen) Assert.Greater(ToLeaf(door, g), .13, $"In the leaf at {t:0.00} s: {g.X:0.00}, {g.Z:0.00}, door at {door.Angle:0}");
                    if (Math.Abs(g.Z) < .1f) Assert.Less(Math.Abs(g.X), .5f, "Through the doorway, not the wall");
                    if (Math.Abs(g.Z) < .1f && !door.StandsOpen) Assert.Greater(door.Angle, 40, "Nobody goes through a shut door");
                    foreach (Doorway.Guest o in there)
                        if (o != g) seen.Closest = Math.Min(seen.Closest, (float)Math.Sqrt((o.X - g.X) * (o.X - g.X) + (o.Z - g.Z) * (o.Z - g.Z)));
                }
                foreach (Doorway.Guest g in door.Guests.Where(g => g.Done).ToList()) door.Leave(g);
                if (door.Idle && t > .5f) return seen;
            }
            Assert.Fail($"Still {door.Guests.Count} at the door, which stands at {door.Angle}");
            return seen;
        }

        [Test]
        public void OneRunsToTheHandleOpensGoesInAndTheDoorFallsShut([Values(.45f, 1.9f)] float depth)
        {
            var door = new Doorway { Depth = depth };
            door.GoIn(.6f, .8f, true);
            Seen seen = Watch(door);
            Assert.AreEqual(1, seen.Opened);
            Assert.AreEqual(1, seen.Shut);
            Assert.AreEqual(1, seen.Reached);
            Assert.That(seen.Seconds, Is.InRange(1f, 4f));
        }

        [Test]
        public void SeveralGoInOneAfterAnotherThroughOneOpening([Values(.45f, 1.9f)] float depth)
        {
            var door = new Doorway { Depth = depth };
            var kerb = new Vec3(0, 0, 9);
            var map = new StreetMap.Door(default, kerb, 0f, "test", false, default, 0f);
            int came = 0;
            Seen seen = Watch(door, t =>
            {
                if (came >= 5 || t < came * .35f) return;
                Vec3 at = map.Local(map.Place(came++));
                door.GoIn(at.X, at.Z, true);
            });
            Assert.AreEqual(5, came);
            Assert.AreEqual(1, seen.Opened, "It is held for whoever comes right behind");
            Assert.AreEqual(1, seen.Shut);
            Assert.AreEqual(1, seen.Reached, "Only the first has to reach for the handle");
            Assert.Greater(seen.Closest, .38f, "Nobody stands in another");
            Assert.Less(seen.Seconds, 9f);
        }

        [Test]
        public void AsManyAsThereArePlacesForAllGetIn([Values(.45f, 1.9f)] float depth, [Values(1.6f, 5f)] float pavement)
        {
            var door = new Doorway { Depth = depth };
            var map = new StreetMap.Door(default, new Vec3(0, 0, pavement), 0f, "test", false, default, 0f);
            var all = new List<Doorway.Guest>();
            Seen seen = Watch(door, t =>
            {
                if (all.Count >= StreetMap.Door.Places || t < all.Count * .2f) return;
                Vec3 at = map.Local(map.Place(all.Count));
                all.Add(door.GoIn(at.X, at.Z, true));
            });
            TestContext.WriteLine($"{all.Count} in within {seen.Seconds:0.0} s, never nearer than {seen.Closest:0.00} m");
            Assert.AreEqual(StreetMap.Door.Places, all.Count);
            Assert.IsTrue(all.All(g => g.Done && g.Z < 0f), "Nobody is gone from the pavement before they are in");
            Assert.Greater(seen.Closest, .38f);
        }

        /// <summary>Whoever waits leaves the first one room to step back from the leaf as it swings.</summary>
        [Test]
        public void NobodyIsCrowdedByWhoeverWaitsBehindThem([Values(false, true)] bool inLine, [Values(false, true)] bool hurries)
        {
            var door = new Doorway { Depth = 1.9f };
            var map = new StreetMap.Door(default, new Vec3(0, 0, 5f), 0f, "test", false, default, 0f);
            for (int i = 0; i < 3; i++)
            {
                Vec3 at = inLine ? new Vec3(.62f, 0f, 1.2f + .75f * i) : map.Local(map.Place(i));
                door.GoIn(at.X, at.Z, hurries);
            }
            float closest = float.MaxValue;
            Watch(door, _ =>
            {
                foreach (Doorway.Guest a in door.Guests)
                    foreach (Doorway.Guest b in door.Guests)
                        if (a != b && !a.Done && !b.Done && a.Z > .5f && b.Z > .5f) closest = Math.Min(closest, (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)));
            });
            TestContext.WriteLine($"Never nearer than {closest:0.00} m before the door");
            Assert.Greater(closest, .57f);
        }

        [Test]
        public void SomebodyComesOutAndCatchesUpWithTheStreet([Values(.45f, 1.9f)] float depth)
        {
            var door = new Doorway { Depth = depth };
            Doorway.Guest g = door.ComeOut(.6f, .8f);
            Seen seen = Watch(door, t =>
            {
                g.GoalSpeed = 1.76f;
                // The street lets them stand on the step for a moment, then they walk off.
                if (t > StreetTraffic.OutSeconds) g.GoalZ = .8f + 1.76f * (t - StreetTraffic.OutSeconds);
            });
            Assert.AreEqual(1, seen.Opened);
            Assert.AreEqual(1, seen.Shut);
            Assert.AreEqual(0, seen.Reached);
            Assert.IsTrue(g.Done);
            Assert.Greater(g.Z, 1.4f, "On their way down the path");
            Assert.Less(seen.Seconds, 7f);
        }

        [Test]
        public void InAndOutAtOnceDoNotMeetInTheDoorway()
        {
            var door = new Doorway { Depth = 1.9f };
            bool both = false;
            Seen seen = Watch(door, t =>
            {
                if (door.Guests.Count == 0 && !both)
                {
                    door.ComeOut(.6f, 3f);
                    door.GoIn(.6f, .8f, false);
                }
                else both = true;
            });
            Assert.IsTrue(both);
            Assert.Greater(seen.Closest, .5f);
            Assert.AreEqual(1, seen.Shut);
        }

        [Test]
        public void ADoorThatStandsOpenIsLeftAsItIs()
        {
            var door = new Doorway { Depth = 1.9f, StandsOpen = true };
            door.GoIn(.6f, .8f, true);
            for (int i = 0; i < 240; i++)
            {
                door.Step(Dt);
                Assert.IsFalse(door.Opened || door.Shut);
            }
            Assert.IsTrue(door.Guests[0].Done);
        }

        [Test]
        public void ADoorShutInFrontOfSomebodyIsPulledOpenAgainFromWhereItStands()
        {
            // As the picture does it (StreetDoors): while it stands open it follows the leaf of the house.
            var door = new Doorway { Depth = 1.9f, StandsOpen = true };
            door.TakeAngle(Doorway.OpenAngle);
            Doorway.Guest g = door.GoIn(.6f, 3.9f, true);
            float was = door.Angle;
            for (float t = 0; t < 8f && !g.Done; t += Dt)
            {
                if (door.StandsOpen && t > .1f) door.StandsOpen = false;
                if (door.StandsOpen) door.TakeAngle(Doorway.OpenAngle);
                door.Step(Dt);
                Assert.Less(Math.Abs(door.Angle - was), 6f, "The leaf does not jump");
                was = door.Angle;
            }
            Assert.IsTrue(g.Done && g.Z < -1f, "They are in all the same");
        }

        [Test]
        public void NobodyIsNeededAtADoorThatStandsOpen()
        {
            var door = new Doorway { StandsOpen = true };
            door.TakeAngle(Doorway.OpenAngle);
            Assert.IsTrue(door.Idle, "It is not watched for as long as it is open");
            door.StandsOpen = false;
            Assert.IsFalse(door.Idle);
        }

        [Test]
        public void WhoeverTurnsRoundOnTheWayGoesTheOtherWay()
        {
            var door = new Doorway { Depth = 1.9f };
            Doorway.Guest g = door.GoIn(.6f, .8f, true);
            int step = 0;
            Seen seen = Watch(door, t =>
            {
                g.GoalX = .6f;
                g.GoalZ = 3f;
                g.GoalSpeed = 1.76f;
                if (++step == 60) door.Turn(g);
            });
            Assert.IsTrue(g.Out && g.Done);
            Assert.AreEqual(3f, g.Z, .1f);
            Assert.AreEqual(1, seen.Shut);
        }
    }
}
