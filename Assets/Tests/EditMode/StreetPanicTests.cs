using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What walkers, drivers and named people of the coast do when the infected come.</summary>
    public sealed class StreetPanicTests
    {
        /// <summary>A crossing in the middle of Northbridge on the first noon, with the survivor beside it and no infected but the test's own.</summary>
        internal static GameSession City(out StreetTraffic.District area, OutbreakMode mode = OutbreakMode.FirstDays)
        {
            GameSession g = OutbreakTests.Start(mode, 20261107, .25f);
            var middle = new Vec3(1465, 0, 7069);
            area = g.Traffic.Districts.OrderBy(d => Vec3.DistanceXZ(d.A, middle)).First();
            // Beside the crossing, off the road.
            Vec3 a = area.A, back = (area.A - area.B).Normalized;
            g = OutbreakTests.StandAt(g, a + back * 3 + new Vec3(-back.Z, 0, back.X) * 14);
            area = g.Traffic.Districts[area.Index];
            TestSupport.Run(g, 1.5);
            return g;
        }

        private static int InTheOpen(GameSession g, Vec3 at, float radius) =>
            g.Traffic.Nearby.Count(d => d.OnStreet && Vec3.DistanceXZ(d.Position, at) < radius) +
            g.Traffic.People.Count(p => p.Alive && p.Mood != StreetMood.Cower && Vec3.DistanceXZ(p.At, at) < radius);

        [Test]
        public void AShotEmptiesTheCrossingWithinFifteenSeconds()
        {
            GameSession g = City(out StreetTraffic.District area);
            Vec3 at = area.A;
            Assert.IsTrue(area.OnStreet);
            int before = InTheOpen(g, at, 60);
            Assert.Greater(before, 0);
            g.EmitNoise(g.Player.Position, 80, "gunshot");
            bool ran = false;
            for (int i = 0; i < 60; i++)
            {
                TestSupport.Run(g, .25);
                ran |= g.Traffic.People.Any(p => p.Mood == StreetMood.Flee);
            }
            Assert.IsTrue(ran, "Somebody ran");
            Assert.AreEqual(0, g.Traffic.Nearby.Count(d => d.OnStreet && Vec3.DistanceXZ(d.Position, at) < 60));
            Assert.IsFalse(g.Traffic.People.Any(p => p.Mood == StreetMood.Flee && Vec3.DistanceXZ(p.At, at) < 30), "Everyone near has got somewhere");
            Assert.IsTrue(g.Traffic.People.Any(p => p.Mood == StreetMood.Shelter), "Some of them behind a door");
        }

        [Test]
        public void EverydayNoiseFrightensNobody()
        {
            GameSession g = City(out StreetTraffic.District area);
            foreach (string source in new[] { "car horn", "engine", "footsteps", "construction", "door", "harvest" }) g.EmitNoise(g.Player.Position, 60, source);
            TestSupport.Run(g, 2);
            Assert.IsEmpty(g.Traffic.People);
            Assert.IsTrue(area.OnStreet);
        }

        [Test]
        public void WithoutAnOutbreakAShotOrTheInfectedEmptyALivingStreetToo()
        {
            GameSession g = City(out StreetTraffic.District area, OutbreakMode.Off);
            Assert.IsNull(g.Outbreak);
            Assert.IsEmpty(g.Traffic.People);
            Assert.IsTrue(g.World.Outbreak.Drivers.Values.All(d => d.Mood == DriverMood.Calm), "At most somebody makes room for a bus");
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            TestSupport.Run(g, 15);
            Assert.IsFalse(area.OnStreet);
            Assert.IsTrue(g.Traffic.People.Any(p => p.Mood == StreetMood.Shelter));
            for (int i = 0; i < 40 && g.Zombies.Noise.Events.Any(StreetTraffic.Frightening); i++) TestSupport.Run(g, .5);

            // Saved and gone on with like any other panic, and still no outbreak.
            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = false;
            Assert.IsNull(copy.Outbreak);
            Assert.IsFalse(copy.World.Outbreak.Started);
            Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy));
            TestSupport.Run(g, 30);
            TestSupport.Run(copy, 30);
            Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy));
            TestSupport.Run(g, 170, .1);
            Assert.IsEmpty(g.Traffic.People);
            Assert.IsTrue(area.OnStreet, "Back at the crossing: nothing has fallen here");

            // The infected themselves, without a sound.
            Vec3 at = area.Position;
            g.Zombies.Spawn(g.World.Layout.Ground(at.X + 12, at.Z), "wanderer", DeterministicRandom.Derive(1, "test"));
            TestSupport.Run(g, 2);
            Assert.IsFalse(area.OnStreet, "They have seen it");
            Assert.IsNotNull(area.Panic);

            // An outbreak begun now takes the street as it is.
            int afraid = g.Traffic.People.Count;
            Assert.IsTrue(g.StartOutbreak(OutbreakMode.FirstDays).Ok);
            Assert.GreaterOrEqual(g.Traffic.People.Count, afraid);
            TestSupport.Run(g, 2);
            Assert.IsTrue(OutbreakTests.Reload(g).World.Outbreak.Started);
        }

        [Test]
        public void ACrowdIsSeenFromFarDownTheStreetButNotAStray()
        {
            GameSession g = City(out StreetTraffic.District area, OutbreakMode.Off);
            Vec3 at = g.World.Layout.Ground(area.Position.X, area.Position.Z);
            int crowds = 0;
            for (int bearing = 0; bearing < 360; bearing += 15)
            {
                Vec3 there = at + new Vec3((float)Math.Sin(bearing * Math.PI / 180), 0, (float)Math.Cos(bearing * Math.PI / 180)) * 38;
                for (int i = 0; i < 8; i++)
                {
                    g.Zombies.Spawn(g.World.Layout.Ground(there.X + i % 3 * 2 - 2, there.Z + i / 3 * 2 - 2), "wanderer", DeterministicRandom.Derive(i, "test"));
                    if (i > 0) continue;
                    g.Traffic.Panic(0);
                    Assert.IsFalse(g.Traffic.Frightens(at, out _), "One of them that far off");
                }
                g.Traffic.Panic(0);
                if (g.Traffic.Frightens(at, out Vec3 from))
                {
                    crowds++;
                    Assert.Less(Vec3.DistanceXZ(from, there), 5);
                    Assert.IsTrue(g.Traffic.Unsafe(at), "Whoever sees them from a door stays behind it");
                }
                g.World.Zombies.Clear();
                g.World.Outbreak.People.Clear();
            }
            Assert.That(crowds, Is.InRange(2, 23), "Down the open streets, not through the houses");
        }

        [Test]
        public void NobodyDrivesIntoAFallenDistrict()
        {
            GameSession g = City(out _);
            List<OutbreakTimeline.Place> falling = g.Outbreak.Places.Where(p => !p.HoldsOut).OrderBy(p => p.FallsAt).ToList();
            g.World.Clock.Advance(g.Outbreak.TimeOf(falling[falling.Count / 2].FallsAt + OutbreakTimeline.FallingHours + .5) - g.Now);
            g.World.Outbreak.Settled = false;
            TestSupport.Run(g, 1);
            int driving = 0;
            foreach (StreetTraffic.Car car in g.Traffic.LocalCars.Concat(g.Traffic.Cars).Where(c => c.OnDuty))
            {
                driving++;
                for (double t = 0; t < car.Route.Period; t += 6)
                    Assert.AreNotEqual(DistrictStage.Fallen, g.Outbreak.StageAt(car.Route.Sample(t, out _, out _), g.Now), car.Vehicle.SeedKey);
            }
            Assert.Greater(driving, 10, "The districts that still stand have their traffic");
        }

        [Test]
        public void AnAlarmFrightensOnlyThoseBesideIt()
        {
            GameSession g = City(out StreetTraffic.District area);
            Vec3 at = area.Position;
            // Whoever runs past would be a reason of its own.
            foreach (ColonistState c in g.World.Colonists.Values.Where(c => !c.Recruited && Vec3.DistanceXZ(c.Position, at) < 90).ToList()) g.World.Colonists.Remove(c.Id);
            g.EmitNoise(g.World.Layout.Ground(at.X + StreetTraffic.AlarmFright + 8, at.Z), AlarmRules.Loudness, "alarm");
            TestSupport.Run(g, 1);
            Assert.IsTrue(area.OnStreet, "Down the street it is only noise");
            g.EmitNoise(g.World.Layout.Ground(at.X + 15, at.Z), AlarmRules.Loudness, "alarm");
            TestSupport.Run(g, 1);
            Assert.IsNotNull(area.Panic);
            Assert.AreEqual(0f, StreetTraffic.FrightReach(new NoiseEvent { Position = at, Radius = 60, Source = "engine" }));
        }

        [Test]
        public void NobodyRunsThroughABuilding()
        {
            GameSession g = City(out StreetTraffic.District area);
            var map = new StreetMap(g.World.Layout);
            int legs = 0;
            for (int shot = 0; shot < 3; shot++)
            {
                g.EmitNoise(g.Player.Position, 90, "gunshot");
                var last = new Dictionary<int, Vec3>();
                for (int i = 0; i < 80; i++)
                {
                    TestSupport.Run(g, .2, .1);
                    foreach (StreetPerson p in g.Traffic.People)
                    {
                        if (!p.Alive) continue;
                        Assert.IsFalse(map.Inside(p.At, -.05f), $"{p.Key} is inside a wall ({p.Mood}) at {p.At}");
                        if (last.TryGetValue(p.Key, out Vec3 from) && Vec3.DistanceXZ(from, p.At) > .05f)
                        {
                            legs++;
                            Assert.LessOrEqual(Vec3.DistanceXZ(from, p.At), StreetPerson.RunSpeed * .21f, "Nobody jumps");
                        }
                        last[p.Key] = p.At;
                    }
                }
            }
            Assert.Greater(legs, 60);
        }

        /// <summary>An infected on top of the crossing's walker.</summary>
        private static ZombieState Bite(GameSession g, StreetTraffic.District area)
        {
            Vec3 at = area.Position;
            ZombieState z = g.Zombies.Spawn(g.World.Layout.Ground(at.X + .8f, at.Z), "wanderer", DeterministicRandom.Derive(1, "test:" + area.Index));
            z.Yaw = -90;
            for (int i = 0; i < 60 && !area.Taken; i++) TestSupport.Run(g, .1);
            Assert.IsTrue(area.Taken, "The infected got them");
            return z;
        }

        [Test]
        public void ACaughtWalkerLiesInTheStreetThenGetsUpAsOneOfThem()
        {
            GameSession g = City(out StreetTraffic.District area);
            var heard = new List<string>();
            using (g.Events.Subscribe<StreetSound>(s => heard.Add(s.Clip)))
            {
                ZombieState biter = Bite(g, area);
                Assert.Contains(StreetSound.Scream, heard);
                Assert.AreEqual(StreetMood.Down, area.Panic.Mood);
                Assert.IsTrue(area.Shown, "The body is there to see");
                g.Player.Position = g.World.Layout.Ground(area.Panic.At.X + 2, area.Panic.At.Z);
                OpResult talk = g.RecruitPedestrian(area);
                Assert.IsFalse(talk.Ok);
                g.Player.Position = g.World.Layout.Ground(area.A.X + 45, area.A.Z + 12);
                g.World.Zombies.Remove(biter.Id);

                // The street remembers after a reload, down to the second they get up.
                GameSession copy = OutbreakTests.Reload(g);
                copy.Threats.SpawningEnabled = false;
                copy.World.Zombies.Clear();
                StreetTraffic.District same = copy.Traffic.Districts[area.Index];
                Assert.IsTrue(same.Taken);
                Assert.IsFalse(copy.Traffic.CanMeet(same));
                foreach (GameSession s in new[] { g, copy })
                {
                    // The views follow the world's version: it changes in the very step in which they get up.
                    ZombieState Up() => s.World.Zombies.Values.SingleOrDefault(z => z.Look == area.Look);
                    int version = s.World.Version;
                    for (int i = 0; i < 28 * 20; i++)
                    {
                        bool before = Up() != null;
                        s.Update(.05);
                        if (!before && Up() != null) Assert.Greater(s.World.Version, version);
                        version = s.World.Version;
                    }
                    ZombieState turned = Up();
                    Assert.IsNotNull(turned, "They get up, looking as they did");
                    Assert.IsFalse(s.Traffic.Districts[area.Index].Shown);
                    Assert.IsFalse(s.Traffic.Districts[area.Index].OnStreet);
                }
                ZombieState one = g.World.Zombies.Values.Single(z => z.Look == area.Look), two = copy.World.Zombies.Values.Single(z => z.Look == area.Look);
                Assert.AreEqual(one.Archetype, two.Archetype);
                Assert.AreEqual(area.Look, OutbreakTests.Reload(g).World.Zombies.Values.Single(z => z.Look.Length > 0).Look);
            }
        }

        [Test]
        public void ABiteIsToldWithItsPlaceAndIsStillToSeeAfterAReload()
        {
            GameSession g = City(out StreetTraffic.District area);
            var struck = new List<PersonStruck>();
            using (g.Events.Subscribe<PersonStruck>(struck.Add)) Bite(g, area);
            PersonStruck bite = struck.Single();
            Assert.IsTrue(bite.Down);
            Assert.Greater(bite.Amount, 0);
            Assert.Less(Vec3.DistanceXZ(bite.Position, area.Panic.At), 1.5f, "There is blood where they stood");
            Assert.That(Vec3.DistanceXZ(bite.From, bite.Position), Is.InRange(.1f, 3f), "from the side of whoever bit them");
            Assert.IsTrue(area.Panic.Bitten);
            Assert.IsTrue(OutbreakTests.Reload(g).Traffic.Districts[area.Index].Panic.Bitten);

            // A game that did not keep it: it follows from how they came to lie there.
            foreach (bool hurt in new[] { false, true })
            {
                JObject file = SaveSerializer.ParseObject(SaveSerializer.Serialize(g.World, "old", 1));
                foreach (JObject person in file["payload"]["World"]["Outbreak"]["People"].Children<JObject>())
                {
                    Assert.IsTrue(person.Remove("Bitten"));
                    if (hurt) person["Hurt"] = true;
                }
                file["checksum"] = SaveSerializer.Checksum((JObject)file["payload"]);
                WorldState old = SaveSerializer.Deserialize(file.ToString(), TestSupport.Content, new List<string>());
                Assert.AreEqual(!hurt, old.Outbreak.People.Single(p => p.Key == area.Index).Bitten);
            }
        }

        [Test]
        public void TheDeadKeepTheBiteTheyDiedOf()
        {
            GameSession g = City(out StreetTraffic.District area);
            g.World.Settings.Infection = InfectionMode.Off;
            g.World.Zombies.Remove(Bite(g, area).Id);
            for (int i = 0; i < 300 && !g.World.Corpses.Values.Any(c => c.Look == area.Look); i++) TestSupport.Run(g, .2);
            Assert.IsTrue(g.World.Corpses.Values.Single(c => c.Look == area.Look).Bitten);
            Assert.IsTrue(OutbreakTests.Reload(g).World.Corpses.Values.Single(c => c.Look == area.Look).Bitten);
        }

        [Test]
        public void APanicGoesOnTheSameAfterAReload()
        {
            GameSession g = City(out StreetTraffic.District area);
            g.EmitNoise(g.Player.Position, 80, "gunshot");
            TestSupport.Run(g, 3);
            // Let the last scream die down first: a sound is not saved.
            for (int i = 0; i < 40 && g.Zombies.Noise.Events.Any(StreetTraffic.Frightening); i++) TestSupport.Run(g, .5);
            Assert.IsNotEmpty(g.Traffic.People);
            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = false;
            Assert.IsEmpty(copy.World.Zombies);
            Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy));
            for (int i = 0; i < 12; i++)
            {
                TestSupport.Run(g, 10);
                TestSupport.Run(copy, 10);
                Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy), $"apart after {(i + 1) * 10} s");
            }
        }

        [Test]
        public void PeopleComeBackWhenItHasBeenQuiet()
        {
            GameSession g = City(out StreetTraffic.District area);
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            TestSupport.Run(g, 20);
            Assert.IsNotEmpty(g.Traffic.People);
            TestSupport.Run(g, 200, .1);
            Assert.IsEmpty(g.Traffic.People, string.Join(", ", g.Traffic.People.Select(p => p.Mood + " " + p.Timer)));
            Assert.IsTrue(area.OnStreet, "Back at the crossing");
        }

        [Test]
        public void InAFallingDistrictTheyStayIndoors()
        {
            GameSession g = City(out StreetTraffic.District area);
            g.World.Clock.Advance(g.Outbreak.TimeOf(g.Outbreak.PlaceAt(area.A.X, area.A.Z).FallsAt + 1) - g.Now);
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            TestSupport.Run(g, 150, .1);
            Assert.IsFalse(area.OnStreet);
            Assert.IsTrue(area.Indoors || area.Panic != null);
            Assert.IsFalse(g.Traffic.Nearby.Any(d => d.OnStreet && Vec3.DistanceXZ(d.A, g.Player.Position) < 50), "Nobody comes back out");
        }

        [Test]
        public void WhoeverIsKilledTurnsHoweverFarTheSurvivorIsUnlessTheInfectionIsOff([Values(true, false)] bool infection)
        {
            GameSession g = City(out StreetTraffic.District area);
            if (!infection) g.World.Settings.Infection = InfectionMode.Off;
            // Farther than any infected may be spawned, but still in the streets the panic follows.
            StreetTraffic.District far = g.Traffic.Nearby.Where(d => d.OnStreet && Vec3.DistanceXZ(d.Position, g.Player.Position) > ThreatDirector.MaxSpawnDistance + 20).OrderBy(d => Vec3.DistanceXZ(d.Position, g.Player.Position)).First();
            g.Traffic.Strike(far.Index, EntityId.None, 10);
            Assert.AreEqual(StreetMood.Down, far.Panic.Mood);
            var moods = new HashSet<StreetMood>();
            for (int i = 0; i < 29 * 5; i++)
            {
                TestSupport.Run(g, .2);
                if (far.Panic != null) moods.Add(far.Panic.Mood);
            }
            Assert.AreEqual(infection, moods.Contains(StreetMood.Rising));
            Assert.AreEqual(infection, !moods.Contains(StreetMood.Dead));
            Assert.AreEqual(infection ? 1 : 0, g.World.Zombies.Values.Count(z => z.Look == far.Look));
        }

        [Test]
        public void NobodyTurnsBesideTheSurvivorsBase()
        {
            GameSession g = City(out StreetTraffic.District area);
            TestSupport.Build(g.World, "storage_crate", g.World.Layout.Ground(area.A.X + 6, area.A.Z + 6));
            g.Traffic.Strike(area.Index, EntityId.None, 10);
            TestSupport.Run(g, 29);
            Assert.IsNull(area.Panic, "The street is done with them");
            Assert.AreEqual(1, g.World.Corpses.Values.Count(c => c.Look == area.Look && !c.WasInfected), "Their body lies there");
            Assert.IsFalse(g.World.Zombies.Values.Any(z => z.Look.Length > 0));
        }

        [Test]
        public void SomeoneFrightenedSaysSoInsteadOfJoining()
        {
            GameSession g = City(out StreetTraffic.District area);
            Vec3 at = area.Position;
            g.Player.Position = g.World.Layout.Ground(at.X + 1, at.Z);
            Assert.IsNull(g.Traffic.AfraidLine(area));
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            TestSupport.Run(g, .5);
            string line = g.Traffic.AfraidLine(area);
            Assert.IsNotNull(line);
            OpResult talk = g.RecruitPedestrian(area);
            Assert.AreEqual("afraid", talk.Code);
            Assert.AreEqual($"{area.Name}: \"{line}\"", talk.Message);
            foreach (bool crouching in new[] { true, false })
                foreach (bool infected in new[] { true, false })
                    for (int i = 0; i < 40; i++)
                    {
                        string said = StreetStories.Afraid(i, "survivor:walk:1:" + i, crouching, infected);
                        Assert.That(said.Length, Is.InRange(5, 60));
                        Assert.AreEqual(said, StreetStories.Afraid(i, "survivor:walk:1:" + i, crouching, infected));
                    }
        }

        [Test]
        public void NamedPeopleRunAndHideToo()
        {
            GameSession g = City(out _);
            ColonistState someone = g.World.Colonists.Values.Where(c => !c.Recruited).OrderBy(c => Vec3.DistanceXZ(c.Position, g.Player.Position)).First();
            g.Player.Position = g.World.Layout.Ground(someone.Position.X + 20, someone.Position.Z);
            TestSupport.Run(g, 1);
            g.EmitNoise(g.Player.Position, 80, "gunshot");
            Vec3 before = someone.Position;
            TestSupport.Run(g, 1);
            Assert.That(someone.Status, Is.EqualTo("Running from the infected").Or.EqualTo("Hiding from the infected"));
            Assert.IsTrue(g.World.Outbreak.Scared.ContainsKey(someone.Id.Value));
            TestSupport.Run(g, 85, .1);
            Assert.IsFalse(g.World.Outbreak.Scared.ContainsKey(someone.Id.Value), "And calms down again");
            Assert.That(someone.Status, Is.Not.EqualTo("Hiding from the infected"), before.ToString());
        }

        /// <summary>Everything upright on the pavements around a point: lamps, trees, benches, stalls and the signals of every junction.</summary>
        internal static List<Vec3> PostsNear(GameSession g, Vec3 at, float radius)
        {
            var posts = new List<Vec3>();
            for (int z = WorldLayout.ChunkOf(at.Z - radius - 70); z <= WorldLayout.ChunkOf(at.Z + radius + 70); z++)
                for (int x = WorldLayout.ChunkOf(at.X - radius - 70); x <= WorldLayout.ChunkOf(at.X + radius + 70); x++)
                {
                    ChunkContent chunk = g.World.Layout.EnsureChunk(x, z);
                    if (chunk == null) continue;
                    posts.AddRange(chunk.TownLamps.Select(l => l.Point));
                    posts.AddRange(chunk.StreetSides.Select(k => k.Point));
                }
            posts.AddRange(g.Traffic.Districts.SelectMany(d => d.Posts));
            posts.RemoveAll(p => Vec3.DistanceXZ(p, at) > radius);
            return posts;
        }

        /// <summary>Whether a post stands within the outline of a vehicle of some kind, or closer to it than so many metres.</summary>
        internal static bool PostInside(List<Vec3> posts, Vec3 car, float yaw, VehicleDefinition kind, float beside = .1f, float ends = .15f)
        {
            float wide = kind.SizeX * .5f + beside, far = kind.SizeZ * .5f + ends;
            double turn = yaw * System.Math.PI / 180;
            float s = (float)System.Math.Sin(turn), c = (float)System.Math.Cos(turn);
            foreach (Vec3 post in posts)
            {
                float dx = post.X - car.X, dz = post.Z - car.Z;
                if (System.Math.Abs(dx * c - dz * s) < wide && System.Math.Abs(dx * s + dz * c) < far) return true;
            }
            return false;
        }

        [Test]
        public void EveryDoorPeopleRunToIsADoorOfTheHouse()
        {
            GameSession g = City(out StreetTraffic.District area);
            var doors = new List<StreetMap.Door>();
            new StreetMap(g.World.Layout).DoorsNear(area.A, 90, doors);
            var blocks = new List<PropPlacement>();
            for (int z = WorldLayout.ChunkOf(area.A.Z - 200); z <= WorldLayout.ChunkOf(area.A.Z + 200); z++)
                for (int x = WorldLayout.ChunkOf(area.A.X - 200); x <= WorldLayout.ChunkOf(area.A.X + 200); x++)
                    blocks.AddRange(g.World.Layout.EnsureChunk(x, z).Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));
            int beside = 0;
            foreach (StreetMap.Door d in doors)
            {
                float nearest = float.MaxValue;
                foreach (PropPlacement b in blocks)
                {
                    if (Vec3.DistanceXZ(b.Position, d.Step) > b.Size.X + b.Size.Z) continue;
                    foreach (float x in BuildingPlans.FrontOf(b).Doors)
                    {
                        float off = Vec3.DistanceXZ(b.Position + WorldGenerator.Rotate(new Vec3(x, 0, b.Size.Z * .5f), b.Yaw), d.Middle);
                        if (off >= nearest) continue;
                        nearest = off;
                        if (off < .3f && System.Math.Abs(x) > 1f) beside++;
                    }
                }
                Assert.Less(nearest, .3f, $"No door of any house at {d.Middle}");
                Assert.That(Vec3.DistanceXZ(d.Step, d.Middle), Is.InRange(.9f, 1.1f), "They stand before it, not in it");
                Assert.That(Vec3.DistanceXZ(d.Middle, d.Kerb), Is.InRange(1f, 30f));
            }
            Assert.Greater(doors.Count, 10);
            Assert.Greater(beside, 5, "Most stand beside the stairs, not in the middle of the front");
        }

        [Test]
        public void DriversPutTheirFootDownFreezeOrLeaveTheirCar()
        {
            GameSession g = City(out _);
            var moods = new HashSet<DriverMood>();
            var horns = 0;
            var keys = new HashSet<string>(g.Traffic.Cars.Concat(g.Traffic.LocalCars).Select(c => c.Vehicle.SeedKey));
            int cars = keys.Count;
            using (g.Events.Subscribe<StreetSound>(s => horns += s.Clip == StreetSound.Horn ? 1 : 0))
                for (int i = 0; i < 40; i++)
                {
                    g.EmitNoise(g.Player.Position, 80, "gunshot");
                    for (int j = 0; j < 20; j++)
                    {
                        TestSupport.Run(g, .5);
                        foreach (DriverNerve n in g.World.Outbreak.Drivers.Values) moods.Add(n.Mood);
                    }
                }
            CollectionAssert.IsSupersetOf(moods, new[] { DriverMood.Rush, DriverMood.Freeze, DriverMood.Bail });
            Assert.Greater(horns, 0);
            List<VehicleState> left = g.World.Vehicles.Values.Where(v => keys.Contains(v.SeedKey)).ToList();
            Assert.IsNotEmpty(left, "At least one car stands empty");
            Assert.LessOrEqual(left.Count, StreetTraffic.LeftNearby + 1);
            foreach (VehicleState v in left)
            {
                Assert.IsTrue(v.KeyInIgnition);
                Assert.IsFalse(v.EngineOn);
                StringAssert.EndsWith(" · " + NumberPlates.Of(new VehicleState { SeedKey = v.SeedKey }), v.LockId, "It wears the plate it was driven with");
                Assert.AreEqual(1, v.DoorsOpen);
                Assert.Greater(v.Fuel, 0);
                Assert.IsFalse(g.Traffic.Districts.Any(d => d.Approaches.Any(h => Vec3.DistanceXZ(h.Bar, v.Position) < 1.5f)), "Not on a stop line");
                Assert.IsFalse(PostInside(PostsNear(g, v.Position, 4), v.Position, v.Yaw, g.Content.Vehicle(v.DefId)), "Not in a lamp, a tree or a signal");
            }
            Assert.AreEqual(cars - left.Count, g.Traffic.Cars.Count + g.Traffic.LocalCars.Count, "Each car is in one place only");
            // Reloading keeps the car where it stands and off the timetable.
            GameSession copy = OutbreakTests.Reload(g);
            Assert.AreEqual(left.Count, copy.World.Vehicles.Values.Count(v => keys.Contains(v.SeedKey)));
            Assert.AreEqual(g.Traffic.Cars.Count, copy.Traffic.Cars.Count);
        }

        [Test]
        public void CarsSteerAroundTheInfectedAndNeverOverThem()
        {
            GameSession g = City(out _);
            // A car on open road with one infected standing in its lane.
            StreetTraffic.Car car = null;
            for (int i = 0; i < 200 && car == null; i++)
            {
                TestSupport.Run(g, .25);
                car = g.Traffic.Cars.Concat(g.Traffic.NearbyCars).FirstOrDefault(c => c.CanPullOver(3) && c.Speed > 7 && c.ToStop > 60 &&
                    Vec3.DistanceXZ(c.Vehicle.Position, g.Player.Position) is float d && d > 45 && d < 130 &&
                    !g.Traffic.Cars.Concat(g.Traffic.NearbyCars).Any(o => o != c && Vec3.DistanceXZ(o.Vehicle.Position, c.Vehicle.Position) < 25));
            }
            Assert.IsNotNull(car);
            Vec3 at = car.Vehicle.Position + car.Forward * 24;
            ZombieState z = g.Zombies.Spawn(g.World.Layout.Ground(at.X, at.Z), "wanderer", DeterministicRandom.Derive(1, "test"));
            float closest = float.MaxValue, aside = 0;
            for (int i = 0; i < 200; i++)
            {
                z.Position = g.World.Layout.Ground(at.X, at.Z);
                z.Mode = ZombieMode.Idle;
                TestSupport.Run(g, .05);
                if (!g.Traffic.Active(car)) break;
                Vec3 delta = z.Position - car.Vehicle.Position;
                float ahead = delta.X * car.Forward.X + delta.Z * car.Forward.Z, lane = System.Math.Abs(delta.X * car.Forward.Z - delta.Z * car.Forward.X);
                aside = System.Math.Max(aside, System.Math.Abs(car.Side - car.Right));
                if (System.Math.Abs(ahead) < 2.1f) closest = System.Math.Min(closest, lane);
            }
            Assert.Greater(aside, .6f, "It steered aside");
            Assert.Greater(closest, 1.1f, "And not over them");
        }

        [Test]
        public void NoCarDrivesIntoAnOccupiedCrossing()
        {
            GameSession g = City(out _);
            int held = 0;
            for (int i = 0; i < 1600; i++)
            {
                if (i % 200 == 0) g.EmitNoise(g.Player.Position, 80, "gunshot");
                TestSupport.Run(g, .05);
                foreach (StreetPerson p in g.Traffic.People)
                {
                    if (!p.InStreet) continue;
                    foreach (StreetTraffic.Car car in g.Traffic.NearbyCars.Concat(g.Traffic.Cars))
                    {
                        Vec3 delta = p.At - car.Vehicle.Position;
                        if (System.Math.Abs(delta.X) > 6 || System.Math.Abs(delta.Z) > 6) continue;
                        float ahead = delta.X * car.Forward.X + delta.Z * car.Forward.Z, lane = System.Math.Abs(delta.X * car.Forward.Z - delta.Z * car.Forward.X);
                        // Someone may run into the side of a car; a moving car must not run into them.
                        if (ahead > 0 && ahead < 2f && lane < .8f && car.Speed > 5f) held++;
                    }
                }
            }
            Assert.Less(held, 4, "Cars brake for people running across");
        }

        [Test]
        public void ACrossingLeftBehindWithSomebodyOnItIsFreeAgainOnTheWayBack()
        {
            GameSession g = City(out StreetTraffic.District area, OutbreakMode.Off);
            Vec3 here = g.Player.Position;
            for (int i = 0; i < 3000 && !(area.Walking && area.Progress > .4f && area.Progress < .6f); i++) TestSupport.Run(g, .1, .1);
            Assert.That(area.Progress, Is.InRange(.4f, .6f), "Half way across");
            g.Traffic.Strike(area.Index, EntityId.None, 100);
            TestSupport.Run(g, .5);
            Assert.AreEqual(StreetMood.Down, area.Panic?.Mood);

            // Away and back while they lie there: whoever was afraid is forgotten in between.
            g.Player.Position = g.World.Layout.Ground(here.X, here.Z - 600);
            TestSupport.Run(g, 20, .1);
            Assert.IsEmpty(g.Traffic.People);
            g.Player.Position = here;

            // Metres to the line; it jumps up again when a car has gone over it.
            float ToLine(StreetTraffic.Car car) => (car.Stops.First(s => s.Head.Group == area.Index).Metres - car.Metres + car.Route.Length) % car.Route.Length;
            List<StreetTraffic.Car> cars = g.Traffic.Cars.Concat(g.Traffic.LocalCars).Where(c => c.Stops.Any(s => s.Head.Group == area.Index)).ToList();
            Assert.IsNotEmpty(cars, "Somebody drives here");
            List<float> left = cars.Select(ToLine).ToList();
            int over = 0;
            for (int i = 0; i < 4 * NorthbridgeJunction.Cycle * 10; i++)
            {
                TestSupport.Run(g, .1, .1);
                Assert.IsEmpty(g.Traffic.People);
                for (int c = 0; c < cars.Count; c++)
                {
                    float now = ToLine(cars[c]);
                    if (now > left[c] + 5) over++;
                    left[c] = now;
                }
            }
            TestContext.WriteLine($"{over} times over the line, {cars.Count} cars");
            Assert.Greater(over, 0, "Nobody is on the crossing any more, and the light has been green four times");
        }

        [Test]
        public void TheFourTimesASecondPassIsCheap()
        {
            GameSession g = City(out _);
            for (int i = 0; i < 40; i++)
            {
                Vec3 p = g.Player.Position;
                g.Zombies.Spawn(g.World.Layout.Ground(p.X + i % 8 * 14 - 50, p.Z + i / 8 * 20 - 40), "wanderer", DeterministicRandom.Derive(i, "test"));
            }
            TestSupport.Run(g, 5);
            var watch = new System.Diagnostics.Stopwatch();
            const int rounds = 200;
            g.Traffic.Panic(0);
            watch.Start();
            for (int i = 0; i < rounds; i++) g.Traffic.Panic(0);
            watch.Stop();
            double ms = watch.Elapsed.TotalMilliseconds / rounds;
            TestContext.WriteLine($"{ms:0.000} ms with {g.Traffic.Nearby.Count} crossings, {g.Traffic.People.Count} people, {g.World.Zombies.Count} infected");
            Assert.Less(ms, 1.0, "Budget 0.3 ms on an idle machine");
        }
    }
}
