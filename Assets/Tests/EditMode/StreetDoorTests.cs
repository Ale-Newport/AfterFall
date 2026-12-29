using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The street doors people run to: which one it is, whether it opens, and who waits where.</summary>
    public sealed class StreetDoorTests
    {
        private static List<StreetMap.Door> DoorsAround(GameSession g, Vec3 at, float radius)
        {
            var doors = new List<StreetMap.Door>();
            new StreetMap(g.World.Layout).DoorsNear(at, radius, doors);
            return doors;
        }

        private static PlacedPlan House(GameSession g, StreetMap.Door door) => BuildingPlans.LocateCityBlock(g.World.Layout, door.Key.Substring(0, door.Key.IndexOf(":f0:", StringComparison.Ordinal)));

        /// <summary>The first walker who runs to a door that has not been made yet, a moment after a shot.</summary>
        private static StreetPerson RunToADoor(GameSession g, out StreetMap.Door door)
        {
            g.EmitNoise(g.Player.Position, 80, "gunshot");
            StreetPerson someone = null;
            for (int i = 0; i < 40 && someone == null; i++)
            {
                TestSupport.Run(g, .1);
                someone = g.Traffic.People.FirstOrDefault(p => p.Mood == StreetMood.Flee && p.ToDoor && p.Path.Count == 2);
            }
            Assert.IsNotNull(someone, "Somebody runs to a door");
            Assert.IsTrue(g.Traffic.DoorAt(someone.Path[1], out door));
            Assert.IsTrue(door.Real);
            return someone;
        }

        [Test]
        public void EveryDoorIsTheOneItsHouseWillHave()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            List<StreetMap.Door> doors = DoorsAround(g, area.A, 120);
            Assert.Greater(doors.Count, 15);
            int locked = 0, shops = 0;
            foreach (StreetMap.Door door in doors)
            {
                Assert.IsTrue(door.Real, "A street of the city has real doors");
                PlacedPlan house = House(g, door);
                PlanFixture f = house.Plan.Fixtures.SingleOrDefault(x => x.Key == door.Key);
                Assert.IsNotNull(f, $"{door.Key} is no door of {house.Plan.Id}");
                Vec3 at = house.ToWorld(f.X, f.Z, 0), before = door.Local(at);
                Assert.That(before.X, Is.EqualTo(0).Within(.06f), "In the middle of its doorway");
                Assert.That(before.Z, Is.InRange(-.4f, .05f), "And in its wall");
                Assert.AreEqual(AlarmRules.IsShop(house.Plan, true), door.Shop, door.Key);
                Assert.IsTrue(g.Traffic.DoorAt(door.Step, out StreetMap.Door same) && same.Same(door));
                shops += door.Shop ? 1 : 0;

                // What is said about it from the street is how the survivor will find it.
                bool opens = g.Traffic.Opens(door);
                locked += opens ? 0 : 1;
                if (g.World.StructureAtKey(door.Key) == null) g.City.SeedFloors(house, 0, 0);
                Structure made = g.World.StructureAtKey(door.Key);
                Assert.AreEqual(!opens, made.DoorLocked, door.Key);
                Assert.AreEqual(opens, g.Traffic.Opens(door));
                made.DoorLocked = false;
                made.PlankHealth = PlankRules.PlankHealth;
                Assert.IsFalse(g.Traffic.Opens(door), "Nobody gets in through planks");
                made.PlankHealth = 0;
                made.Health = 1;
                made.DoorLocked = true;
                Assert.IsTrue(g.Traffic.Opens(door), "It hangs off its hinges");
            }
            TestContext.WriteLine($"{doors.Count} doors, {locked} locked, {shops} of shops");
            Assert.That(locked, Is.InRange(1, doors.Count / 2));
            Assert.Greater(shops, 0);
        }

        [Test]
        public void WhoeverWaitsAtADoorStandsClearOfItsLeafAndOfTheOthers()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            foreach (StreetMap.Door door in DoorsAround(g, area.A, 90))
                for (int i = 0; i < StreetMap.Door.Places; i++)
                {
                    Vec3 at = door.Place(i), from = door.Local(at);
                    // The leaf turns about its hinge on the other side, 1.48 m long.
                    Assert.Greater(Math.Sqrt((from.X + .73) * (from.X + .73) + from.Z * from.Z), 1.48 + .05, $"Place {i} is in the way of the leaf");
                    Assert.Less(from.Z, Math.Max(1.7f, Vec3.DistanceXZ(door.Middle, door.Kerb)), "Not in the road");
                    Assert.IsTrue(g.Traffic.DoorAt(at, out StreetMap.Door same) && same.Same(door), "They know which door they wait for");
                    for (int j = 0; j < i; j++) Assert.Greater(Vec3.DistanceXZ(at, door.Place(j)), .75f, $"Places {i} and {j}");
                }
        }

        [Test]
        public void EveryDoorOfTheCoastIsFoundFromEveryPlaceBeforeIt()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays, 20261107, .25f);
            WorldLayout layout = g.World.Layout;
            var map = new StreetMap(layout);
            var doors = new List<StreetMap.Door>();
            int looked = 0, windows = 0, across = 0;
            // One crossing in forty: the wards, the towns down the coast and the villages.
            foreach (StreetTraffic.District area in g.Traffic.Districts.Where((_, i) => i % 40 == 0))
            {
                for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++) layout.EnsureChunk(WorldLayout.ChunkOf(area.A.X) + x, WorldLayout.ChunkOf(area.A.Z) + z);
                doors.Clear();
                map.DoorsNear(area.A, 90, doors);
                foreach (StreetMap.Door door in doors.Where(d => d.Real))
                {
                    looked++;
                    PlacedPlan house = House(g, door);
                    // Its house may stand on the other side of the border between two chunks.
                    if (WorldLayout.ChunkOf(door.Step.X) != WorldLayout.ChunkOf(door.House.X) || WorldLayout.ChunkOf(door.Step.Z) != WorldLayout.ChunkOf(door.House.Z)) across++;
                    for (int i = 0; i < StreetMap.Door.Places; i++)
                    {
                        Assert.IsTrue(map.DoorAt(door.Place(i), out StreetMap.Door same) && same.Same(door), $"Place {i} of {door.Key}");
                        Assert.IsFalse(map.Inside(door.Place(i), .2f), $"Place {i} of {door.Key} is in a house");
                        Assert.IsTrue(g.Traffic.GoodToStand(door.Place(i), door.Place(i)), $"Place {i} of {door.Key} is in the road");
                    }
                    if (door.Window == 0f) continue;
                    windows++;
                    StreetFront front = BuildingPlans.FrontOf(house.Plan);
                    Assert.IsTrue(front.TallFront, door.Key);
                    float at = WorldGenerator.Rotate(new Vec3(door.At(door.Window, 0f).X - house.Origin.X, 0f, door.At(door.Window, 0f).Z - house.Origin.Z), -house.Yaw).X;
                    Assert.IsTrue(front.Bays.Any(bay => Math.Abs(bay - at) < .3f), $"{door.Key}: no window at {at:0.0}");
                }
            }
            TestContext.WriteLine($"{looked} doors, {across} across a border, {windows} beside a shop's window");
            Assert.Greater(looked, 200);
            Assert.Greater(across, 5);
            Assert.Greater(windows, 10);
        }

        [Test]
        public void PeopleWithNamesWaitBehindOneAnotherToo()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            List<ColonistState> named = g.World.Colonists.Values.Where(c => !c.Recruited && SurvivorSeeds.OfTheStreets(c.SeedKey)).OrderBy(c => Vec3.DistanceXZ(c.Position, area.A)).Take(5).ToList();
            for (int i = 0; i < named.Count; i++) named[i].Position = g.World.Layout.Ground(area.A.X + i * .9f, area.A.Z);
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            int together = 0;
            for (int i = 0; i < 200; i++)
            {
                TestSupport.Run(g, .1);
                List<Vec3> goals = named.Where(c => c.HasMoveTarget && g.Traffic.RunsToDoor(c.MoveTarget)).Select(c => c.MoveTarget)
                    .Concat(g.Traffic.People.Where(p => p.Mood == StreetMood.Flee && p.ToDoor && p.Path.Count > 0).Select(p => p.Path.Last())).ToList();
                for (int a = 0; a < goals.Count; a++)
                    for (int b = 0; b < a; b++)
                    {
                        Assert.Greater(Vec3.DistanceXZ(goals[a], goals[b]), .75f, "Nobody runs to where somebody else will stand");
                        if (Vec3.DistanceXZ(goals[a], goals[b]) < 4f) together++;
                    }
            }
            Assert.Greater(together, 0, "Two of them ran to the same door");
            Assert.IsTrue(named.All(g.Colony.IsHidden), "And all of them got behind one");
        }

        [Test]
        public void WhoeverIsBoardedUpInAHouseStaysThere()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            TestSupport.Run(g, 25);
            StreetPerson walker = g.Traffic.People.First(p => p.Mood == StreetMood.Shelter);
            ColonistState named = g.World.Colonists.Values.First(g.Colony.IsHidden);
            var planks = new List<Structure>();
            foreach (Vec3 at in new[] { walker.At, named.Position })
            {
                Assert.IsTrue(g.Traffic.DoorAt(at, out StreetMap.Door door));
                if (g.World.StructureAtKey(door.Key) == null) g.City.SeedFloors(House(g, door), 0, 0);
                planks.Add(g.World.StructureAtKey(door.Key));
                planks.Last().PlankHealth = PlankRules.PlankHealth;
                Assert.IsTrue(g.Traffic.ShutIn(at));
            }
            TestSupport.Run(g, 180);
            Assert.AreEqual(StreetMood.Shelter, walker.Mood, "Nobody walks out through planks");
            Assert.IsTrue(g.Colony.IsHidden(named));
            foreach (Structure door in planks) door.PlankHealth = 0;
            TestSupport.Run(g, 30);
            Assert.AreNotEqual(StreetMood.Shelter, walker.Mood);
            Assert.IsFalse(g.Colony.IsHidden(named));
        }

        /// <summary>So many people more on foot in one spot, frightened now.</summary>
        private static List<StreetPerson> Crowd(GameSession g, Vec3 at, int count)
        {
            var crowd = new List<StreetPerson>();
            for (int i = 0; i < count; i++)
            {
                Vec3 spot = g.World.Layout.Ground(at.X + i % 3 * .9f, at.Z + i / 3 * .9f);
                crowd.Add(new StreetPerson { Key = StreetPerson.DriverKey + 5000 + i, Look = "driver:1:" + i, Mood = StreetMood.Alert, At = spot, Threat = spot + new Vec3(-25, 0, 0), Timer = .1f + .2f * i });
            }
            g.World.Outbreak.People.AddRange(crowd);
            return crowd;
        }

        [Test]
        public void SeveralToOneDoorStandBehindOneAnother()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            List<StreetPerson> crowd = Crowd(g, area.A, 7);
            int together = 0;
            for (int i = 0; i < 160; i++)
            {
                TestSupport.Run(g, .1);
                List<StreetPerson> going = crowd.Where(p => p.ToDoor && p.Path.Count > 0).ToList();
                foreach (StreetPerson a in going)
                    foreach (StreetPerson b in going)
                    {
                        if (a.Key >= b.Key || !g.Traffic.DoorAt(a.Path.Last(), out StreetMap.Door one) || !g.Traffic.DoorAt(b.Path.Last(), out StreetMap.Door two) || !one.Same(two)) continue;
                        together++;
                        Assert.Greater(Vec3.DistanceXZ(a.Path.Last(), b.Path.Last()), .75f, "Nobody stands in another");
                    }
            }
            Assert.Greater(together, 10, "Two of them ran to the same door at some time");
            Assert.Greater(crowd.Count(p => p.Mood == StreetMood.Shelter), 3, "And most of them got in");
        }

        [Test]
        public void WhoeverFindsADoorLockedTriesItAndRunsOnToAnother()
        {
            GameSession g = StreetPanicTests.City(out _);
            StreetPerson someone = RunToADoor(g, out StreetMap.Door door);
            PlacedPlan house = House(g, door);
            if (g.World.StructureAtKey(door.Key) == null) g.City.SeedFloors(house, 0, 0);
            g.World.StructureAtKey(door.Key).DoorLocked = true;
            int key = someone.Key;
            StreetPerson Them(GameSession s) => s.Traffic.People.FirstOrDefault(p => p.Key == key);
            for (int i = 0; i < 300 && !someone.AtShutDoor; i++) TestSupport.Run(g, .05);
            Assert.IsTrue(someone.AtShutDoor, someone.Mood + " at " + someone.At);
            Assert.IsTrue(someone.InStreet && someone.Alive, "They can still be caught there");
            Assert.Less(Vec3.DistanceXZ(someone.At, door.Middle), 2f);
            Vec3 toDoor = door.Middle - someone.At;
            Assert.AreEqual(Math.Atan2(toDoor.X, toDoor.Z) * 180 / Math.PI, someone.Yaw, 1, "Facing the door");
            Assert.IsFalse(g.Traffic.People.Any(p => p != someone && p.Mood == StreetMood.Flee && p.ToDoor && g.Traffic.DoorAt(p.Path.Last(), out StreetMap.Door d) && d.Same(door) &&
                Vec3.DistanceXZ(p.At, someone.At) < 15), "Those behind them have turned round");

            // Saved with the hand on the handle, they go on the same.
            string then = OutbreakTests.Payload(g);
            GameSession copy = OutbreakTests.Reload(g);
            Assert.AreEqual(then, OutbreakTests.Payload(copy));
            Assert.IsTrue(Them(copy).AtShutDoor);
            Assert.AreEqual(1, Them(copy).Shut.Count);

            var doors = new List<StreetMap.Door>();
            for (int i = 0; i < 400 && someone.Mood != StreetMood.Shelter && someone.Mood != StreetMood.Cower; i++)
            {
                TestSupport.Run(g, .05);
                if (someone.Mood == StreetMood.Flee && someone.ToDoor && g.Traffic.DoorAt(someone.Path.Last(), out StreetMap.Door next)) doors.Add(next);
            }
            Assert.IsNotEmpty(doors, "There is another door in the street");
            Assert.IsFalse(doors.Any(d => d.Same(door)), "Not the locked one again");
            if (someone.Mood == StreetMood.Shelter)
            {
                Assert.IsTrue(g.Traffic.DoorAt(someone.At, out StreetMap.Door inside));
                Assert.IsTrue(g.Traffic.Opens(inside), "Behind a door that opens");
            }
        }

        [Test]
        public void ACrowdAtLockedDoorsGoesOnTheSameAfterAReload()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            List<StreetMap.Door> doors = DoorsAround(g, area.A, 90);
            for (int i = 0; i < doors.Count; i += 2)
            {
                if (g.World.StructureAtKey(doors[i].Key) == null) g.City.SeedFloors(House(g, doors[i]), 0, 0);
                g.World.StructureAtKey(doors[i].Key).DoorLocked = true;
            }
            Crowd(g, area.A, 9);
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            // Saved while somebody has a hand on a handle.
            for (int i = 0; i < 400 && !g.Traffic.People.Any(p => p.AtShutDoor); i++) TestSupport.Run(g, .05);
            Assert.IsTrue(g.Traffic.People.Any(p => p.AtShutDoor && p.Shut.Count > 0));
            GameSession copy = OutbreakTests.Reload(g);
            TestSupport.Run(g, 40);
            TestSupport.Run(copy, 40);
            Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy));
        }

        [Test]
        public void NobodyEverHidesBehindALockedDoor()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            int behind = 0, tried = 0, n = 0;
            foreach (StreetMap.Door door in DoorsAround(g, area.A, 80))
            {
                if (g.World.StructureAtKey(door.Key) == null) g.City.SeedFloors(House(g, door), 0, 0);
                g.World.StructureAtKey(door.Key).DoorLocked = n++ % 2 == 0;
            }
            for (int shot = 0; shot < 3; shot++)
            {
                Crowd(g, area.A + new Vec3(shot * 12, 0, 0), 5);
                g.EmitNoise(g.Player.Position, 100, "gunshot");
                for (int i = 0; i < 100; i++)
                {
                    TestSupport.Run(g, .25);
                    foreach (StreetPerson p in g.Traffic.People)
                    {
                        if (p.AtShutDoor) tried++;
                        if (p.Mood != StreetMood.Shelter) continue;
                        behind++;
                        Assert.IsTrue(g.Traffic.DoorAt(p.At, out StreetMap.Door door), "Behind a door");
                        Assert.IsTrue(g.Traffic.Opens(door), "Behind one that opens");
                    }
                }
                g.World.Outbreak.People.RemoveAll(p => p.IsDriver);
            }
            Assert.Greater(behind, 0);
            Assert.Greater(tried, 0, "Every other door is locked: somebody found out");
        }

        [Test]
        public void NobodyRunsToADoorWithPlanksAcross()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            foreach (StreetMap.Door door in DoorsAround(g, area.A, 60))
            {
                if (g.World.StructureAtKey(door.Key) == null) g.City.SeedFloors(House(g, door), 0, 0);
                g.World.StructureAtKey(door.Key).PlankHealth = PlankRules.PlankHealth * 2;
            }
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            for (int i = 0; i < 60; i++)
            {
                TestSupport.Run(g, .25);
                foreach (StreetPerson p in g.Traffic.People)
                    if (p.Mood == StreetMood.Flee && p.ToDoor && g.Traffic.DoorAt(p.Path.Last(), out StreetMap.Door to))
                        Assert.IsFalse(PlankRules.Boarded(g.World.StructureAtKey(to.Key)), "They see the planks from the street");
            }
        }

        [Test]
        public void ComingOutTakesAMomentAtTheDoor()
        {
            GameSession g = StreetPanicTests.City(out _);
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            StreetPerson someone = null;
            Vec3 at = default;
            for (int i = 0; i < 2400 && someone == null; i++)
            {
                List<StreetPerson> inside = g.Traffic.People.Where(p => p.Mood == StreetMood.Shelter).ToList();
                TestSupport.Run(g, .1);
                someone = inside.FirstOrDefault(p => p.Mood == StreetMood.Return);
                if (someone != null) at = someone.At;
            }
            Assert.IsNotNull(someone, "Somebody comes out again");
            Assert.That(someone.Timer, Is.InRange(StreetTraffic.OutSeconds - .3f, StreetTraffic.OutSeconds));
            TestSupport.Run(g, .5);
            Assert.AreEqual(0, Vec3.DistanceXZ(at, someone.At), 1e-3, "The door has to open first");
            TestSupport.Run(g, 2.5);
            Assert.Greater(Vec3.DistanceXZ(at, someone.At), 1f, "And then they walk");
        }

        [Test]
        public void WhenSomebodyWithANameRunsTheWalkersBesideThemTakeNoticeAndTheOtherWayRound()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            ColonistState someone = g.World.Colonists.Values.Where(c => !c.Recruited && c.SeedKey.Length > 0).OrderBy(c => Vec3.DistanceXZ(c.Position, area.Position)).First();
            someone.Position = g.World.Layout.Ground(area.Position.X + 6, area.Position.Z + 4);
            Assert.IsFalse(g.Traffic.Alarms(area.Position, out _), "A calm morning");
            g.World.Outbreak.Scared[someone.Id.Value] = g.Now + 60;
            someone.MoveTarget = someone.Position + new Vec3(40, 0, 0);
            someone.HasMoveTarget = true;
            someone.Activity = ColonistActivity.Moving;
            Assert.IsTrue(g.Traffic.Alarms(area.Position, out Vec3 from));
            Assert.Less(from.X, someone.Position.X, "Whatever it is, it is behind them");
            Assert.IsFalse(g.Traffic.Alarms(someone.Position, out _, someone.Id.Value), "Nobody is frightened by themselves");
            g.Traffic.Panic(.25);
            Assert.IsNotNull(area.Panic, "The walker at the light has noticed");

            // Whoever hides, or crouches, sets nobody running.
            g.World.Outbreak.People.Clear();
            someone.Activity = ColonistActivity.Resting;
            Assert.IsFalse(g.Traffic.Alarms(area.Position, out _));
        }
    }
}
