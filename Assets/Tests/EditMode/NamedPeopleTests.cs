using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The people who can be invited, when the infected come into their street: they run, hide, come back, or are caught.</summary>
    public sealed class NamedPeopleTests
    {
        /// <summary>A calm street with one of its named people, the survivor 12 m away from them and no infected but the test's own.</summary>
        private static GameSession Street(out ColonistState someone, OutbreakMode mode = OutbreakMode.Off, string kind = "survivor:walk:")
        {
            GameSession g = OutbreakTests.Start(mode, 20261107, .25f);
            g = OutbreakTests.StandAt(g, new Vec3(1465, 0, 7069));
            Vec3 me = g.Player.Position;
            long id = g.World.Colonists.Values.Where(c => c.SeedKey.StartsWith(kind)).OrderBy(c => Vec3.DistanceXZ(c.Position, me)).First().Id.Value;
            Vec3 there = g.World.Colonists[new EntityId(id)].Position;
            g = OutbreakTests.StandAt(g, there + new Vec3(0, 0, 12));
            TestSupport.Run(g, 1);
            someone = g.World.Colonists.Values.Where(c => c.SeedKey.StartsWith(kind)).OrderBy(c => Vec3.DistanceXZ(c.Position, there)).First();
            return g;
        }

        private static ZombieState Infected(GameSession g, Vec3 at) =>
            g.Zombies.Spawn(g.World.Layout.Ground(at.X, at.Z), "wanderer", DeterministicRandom.Derive(1, "test:" + at.X));

        [TestCase(OutbreakMode.Off)]
        [TestCase(OutbreakMode.FirstDays)]
        public void WithTheInfectedInTheStreetTheyGoBehindADoorAndComeBackToTheirPlace(OutbreakMode mode)
        {
            GameSession g = Street(out ColonistState someone, mode);
            Vec3 place = someone.Anchor;
            Assert.IsNull(g.Colony.AfraidLine(someone));
            ZombieState z = Infected(g, someone.Position + new Vec3(10, 0, 0));
            bool ran = false;
            for (int i = 0; i < 200 && !g.Colony.IsHidden(someone); i++)
            {
                TestSupport.Run(g, .1);
                ran |= someone.Status == "Running from the infected";
            }
            Assert.IsTrue(ran);
            Assert.IsTrue(g.Colony.IsHidden(someone), someone.Status + " at " + someone.Position);
            Assert.IsTrue(g.Traffic.AtDoor(someone.Position), "On the step of a door");
            CollectionAssert.DoesNotContain(g.Colony.InTheOpen(), someone, "Nothing can take them there");

            // As long as it is out there they stay.
            z.Position = g.World.Layout.Ground(someone.Position.X, someone.Position.Z);
            for (int i = 0; i < 120; i++)
            {
                z.Position = g.World.Layout.Ground(someone.Position.X + 2, someone.Position.Z);
                TestSupport.Run(g, 1);
                Assert.IsTrue(g.Colony.IsHidden(someone));
            }
            Assert.AreEqual(100, someone.Vitals.Health);
            g.World.Zombies.Clear();
            TestSupport.Run(g, 80, .1);
            Assert.IsFalse(g.Colony.IsHidden(someone));
            Assert.IsNull(g.Colony.AfraidLine(someone));
            Assert.IsTrue(BasinWorld.WalkEnd(someone.SeedKey, out Vec3 end));
            TestSupport.Run(g, 40, .1);
            Assert.Less(WorldLayout.DistanceToSegmentXZ(someone.Position.X, someone.Position.Z, place, end, out _), 1.5f, "Back on their walk");
        }

        [Test]
        public void TheSurvivorAtTheDoorBringsThemOutSooner()
        {
            GameSession g = Street(out ColonistState someone);
            var told = new List<string>();
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            {
                ZombieState z = Infected(g, someone.Position + new Vec3(10, 0, 0));
                for (int i = 0; i < 200 && !g.Colony.IsHidden(someone); i++) TestSupport.Run(g, .1);
                Assert.IsTrue(g.Colony.IsHidden(someone));
                g.Player.Position = g.World.Layout.Ground(someone.Position.X, someone.Position.Z);
                // It stays near enough to be heard through any wall, whomever else in the street it would rather run after.
                Vec3 before = g.World.Layout.Ground(someone.Position.X + StreetTraffic.HidingClose - 2, someone.Position.Z);
                for (int i = 0; i < 60; i++)
                {
                    z.Position = before;
                    TestSupport.Run(g, .1);
                }
                Assert.AreEqual(1, told.Count(t => t.StartsWith(someone.Name + ", behind the door: ")), string.Join(" / ", told));
                Assert.IsTrue(g.Colony.IsHidden(someone));
            }
            g.World.Zombies.Clear();
            TestSupport.Run(g, 5);
            Assert.IsFalse(g.Colony.IsHidden(someone));
            OpResult talk = g.Recruit(someone.Id);
            Assert.AreNotEqual("afraid", talk.Code, talk.Message);
        }

        [Test]
        public void WhoeverIsAfraidSaysAShortLineAndKeepsWhatTheyAskFor()
        {
            GameSession g = Street(out ColonistState someone);
            g.Player.Position = g.World.Layout.Ground(someone.Position.X + 1, someone.Position.Z);
            g.EmitNoise(g.Player.Position, 60, "gunshot");
            TestSupport.Run(g, .5);
            string line = g.Colony.AfraidLine(someone), wish = someone.WantsItem;
            Assert.IsNotNull(line);
            g.Player.Position = someone.Position;
            OpResult talk = g.Recruit(someone.Id);
            Assert.AreEqual("afraid", talk.Code);
            Assert.AreEqual($"{someone.Name}: \"{line}\"", talk.Message);
            Assert.AreEqual(wish, someone.WantsItem);
            Assert.IsFalse(someone.Recruited);
        }

        /// <summary>An infected gets hold of someone who cannot get away.</summary>
        private static List<string> Catch(GameSession g, ColonistState someone)
        {
            var told = new List<string>();
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            {
                someone.Vitals.Health = 5;
                Vec3 corner = someone.Position;
                Infected(g, corner + new Vec3(1, 0, 0)).Yaw = -90;
                for (int i = 0; i < 400 && someone.Activity != ColonistActivity.Down; i++)
                {
                    someone.Position = corner;
                    g.World.Outbreak.Hidden.Clear();
                    TestSupport.Run(g, .1);
                }
                g.World.Zombies.Clear();
            }
            return told;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WhoeverIsCaughtIsNotLostWithoutAWordAndTurnsWithTheInfection(bool infection)
        {
            GameSession g = Street(out ColonistState someone);
            if (!infection) g.World.Settings.Infection = InfectionMode.Off;
            string key = someone.SeedKey, name = someone.Name;
            List<string> told = Catch(g, someone);
            Assert.AreEqual(ColonistActivity.Down, someone.Activity, "Caught like anybody else");
            Assert.AreEqual(1, told.Count(t => t == $"The infected have caught {name}."), string.Join(" / ", told));
            Assert.AreEqual("dead", g.Recruit(someone.Id).Code);
            Assert.AreEqual(1, g.World.Outbreak.Lying.Count);
            Assert.IsTrue(g.World.Colonists.ContainsKey(someone.Id), "The body lies there first");

            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = false;
            foreach (GameSession s in new[] { g, copy })
            {
                TestSupport.Run(s, ColonySystem.LiesTo + 2, .1);
                ZombieState up = s.World.Zombies.Values.SingleOrDefault(z => z.Look.StartsWith(key));
                Assert.AreEqual(infection, up != null);
                Assert.IsFalse(s.World.Colonists.Values.Any(c => c.SeedKey == key));
                // Without the infection the dead stay dead, and their body stays where it lies.
                CorpseState body = s.World.Corpses.Values.SingleOrDefault(c => c.Look.StartsWith(key));
                Assert.AreEqual(!infection, body != null);
                if (!infection) Assert.AreEqual(name, body.Name);
                Assert.IsEmpty(s.World.Outbreak.Lying);
                Assert.IsTrue(s.World.Outbreak.Gone.Contains(key));
                Assert.IsFalse(OutbreakTests.Reload(s).World.Colonists.Values.Any(c => c.SeedKey == key), "And nobody makes them again");
            }
        }

        [Test]
        public void TheInfectedLeaveTheirMarkOnWhoeverTheyCatchAndNothingElseDoes()
        {
            GameSession g = Street(out ColonistState someone);
            g.World.Settings.Infection = InfectionMode.Off;
            var struck = new List<PersonStruck>();
            using (g.Events.Subscribe<PersonStruck>(struck.Add)) Catch(g, someone);
            Assert.AreEqual(1, struck.Count(s => s.Down));
            Assert.IsTrue(struck.All(s => s.Amount > 0 && Vec3.DistanceXZ(s.From, s.Position) > .1f));
            Assert.IsTrue(ColonySystem.KilledByInfected(someone));
            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = false;
            Assert.IsTrue(ColonySystem.KilledByInfected(copy.World.Colonists[someone.Id]));
            TestSupport.Run(copy, ColonySystem.LiesTo + 2, .1);
            Assert.IsTrue(copy.World.Corpses.Values.Single(c => c.Look.StartsWith(someone.SeedKey)).Bitten);

            g = Street(out someone);
            struck.Clear();
            using (g.Events.Subscribe<PersonStruck>(struck.Add)) Assert.IsTrue(g.Colony.DamageColonist(someone.Id, 1000, "a fall"));
            Assert.IsEmpty(struck);
            Assert.IsFalse(ColonySystem.KilledByInfected(someone));
            Assert.IsFalse(CorpseRules.Of(someone, g.World).Bitten);
        }

        [Test]
        public void WhoTurnsRisesFromWhereTheyLayAndAsTheyLay()
        {
            GameSession g = Street(out ColonistState someone);
            Catch(g, someone);
            someone.Yaw = 70f;
            foreach (bool onFace in new[] { false, true })
            {
                someone.FellForward = onFace;
                someone.Fall = onFace ? BodyFall.Dropped : BodyFall.Toppled;
                GameSession s = OutbreakTests.Reload(g);
                s.Threats.SpawningEnabled = false;
                ZombieState up = null;
                for (int i = 0; i < 400 && up == null; i++)
                {
                    TestSupport.Run(s, .1);
                    up = s.World.Zombies.Values.SingleOrDefault(z => z.Look.StartsWith(someone.SeedKey));
                }
                Assert.IsNotNull(up);
                Assert.IsTrue(up.IsDown, "Still on the ground");
                Assert.AreEqual((someone.Fall, onFace, 70f), (up.Fall, up.FellForward, up.Yaw), "Nobody turns over in the moment they turn");
            }
        }

        [Test]
        public void WhoeverACarKillsStaysDead()
        {
            GameSession g = Street(out ColonistState someone);
            string key = someone.SeedKey, name = someone.Name;
            VehicleState car = VehicleService.Create(g.World, TestSupport.Content, TestSupport.Content.Vehicle("sedan"), someone.Position + new Vec3(0, 0, -3), 0);
            g.World.Vehicles[car.Id] = car;
            var told = new List<string>();
            g.Events.Subscribe<Notification>(n => told.Add(n.Message));
            Assert.AreEqual("Killed.", g.Vehicles.HitPerson(car.Id, someone.Id, 16).Message);
            Assert.AreEqual(1, told.Count(t => t == $"{name} is dead (a sedan)."), string.Join(" / ", told));
            Assert.IsEmpty(g.World.Outbreak.Lying, "Only whom the infected got gets up again");
            BodyFall fall = someone.Fall;
            bool onFace = someone.FellForward;

            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = false;
            foreach (GameSession s in new[] { g, copy })
            {
                TestSupport.Run(s, CorpseRules.SettleSeconds - 1, .1);
                Assert.IsTrue(s.World.Colonists.Values.Any(c => c.SeedKey == key), "The body is still falling");
                TestSupport.Run(s, ColonySystem.LiesTo + 5, .1);
                Assert.IsFalse(s.World.Zombies.Values.Any(z => z.Look.StartsWith(key)));
                Assert.IsFalse(s.World.Colonists.Values.Any(c => c.SeedKey == key));
                CorpseState body = s.World.Corpses.Values.Single(c => c.Look.StartsWith(key));
                Assert.AreEqual((name, fall, onFace), (body.Name, body.Fall, body.OnFace));
                Assert.IsTrue(s.World.Outbreak.Gone.Contains(key));
            }
        }

        [Test]
        public void ABlowAlreadyRaisedDoesNotReachThemBehindTheDoor()
        {
            GameSession g = Street(out ColonistState someone);
            someone.Vitals.Health = 5;
            Vec3 step = someone.Position;
            ZombieState z = Infected(g, step + new Vec3(1, 0, 0));
            z.Yaw = -90;
            for (int i = 0; i < 200 && z.WindUpTarget != someone.Id; i++)
            {
                someone.Position = step;
                g.World.Outbreak.Hidden.Clear();
                TestSupport.Run(g, .05);
            }
            Assert.AreEqual(someone.Id, z.WindUpTarget, "Its arms are up");
            int landed = 0;
            g.Zombies.ColonistHit += (id, harm, from) => landed++;
            var told = new List<string>();
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            {
                // The door closes behind them before the arms come down.
                someone.Position = step;
                g.World.Outbreak.Scared[someone.Id.Value] = g.Now + ColonySystem.HideSeconds;
                g.World.Outbreak.Hidden.Add(someone.Id.Value);
                for (int i = 0; i < 40 && landed == 0; i++) TestSupport.Run(g, .05);
            }
            Assert.AreEqual(1, landed, "It struck all the same");
            Assert.AreEqual(5, someone.Vitals.Health);
            Assert.IsTrue(g.Colony.IsHidden(someone));
            Assert.IsEmpty(g.World.Outbreak.Lying);
            Assert.IsFalse(told.Any(t => t.Contains("have caught")), string.Join(" / ", told));
        }

        [Test]
        public void AWalkerOfACrossingWhoLeftTheSettlementAndWasCaughtIsNotBackThereAfterALoad()
        {
            GameSession g = Street(out _);
            StreetTraffic.District area = g.Traffic.Nearby.Where(d => d.OnStreet).OrderBy(d => Vec3.DistanceXZ(d.A, g.Player.Position)).First();
            g.Player.Position = g.World.Layout.Ground(area.Position.X, area.Position.Z);
            TestSupport.Build(g.World, "bed", g.Player.Position + new Vec3(4, 0, 0));
            if (area.WantsCount > 0) Assert.IsTrue(g.Player.Inventory.TryAdd(area.WantsItem, area.WantsCount));
            OpResult talk = g.RecruitPedestrian(area);
            Assert.IsTrue(talk.Ok, talk.Message);
            ColonistState someone = g.World.Colonists.Values.Single(c => c.SeedKey == area.SurvivorKey);
            g.Colony.Leave(someone);
            for (int i = 0; i < 120 && someone.Recruited; i++) TestSupport.Run(g, 1);
            Assert.IsFalse(someone.Recruited, "On their own again");

            Catch(g, someone);
            Assert.AreEqual(ColonistActivity.Down, someone.Activity);
            for (int i = 0; i < 60 && g.World.Outbreak.Lying.Count > 0; i++) TestSupport.Run(g, 5, .25);
            Assert.IsTrue(g.World.Outbreak.Gone.Contains(area.SurvivorKey));
            Assert.IsFalse(g.World.Colonists.ContainsKey(someone.Id));
            Assert.IsFalse(area.HasPedestrian);

            StreetTraffic.District loaded = OutbreakTests.Reload(g).Traffic.Districts[area.Index];
            Assert.AreEqual(area.SurvivorKey, loaded.SurvivorKey);
            Assert.IsFalse(loaded.HasPedestrian, "Nobody makes them again");
        }

        [Test]
        public void InAFallenDistrictEverybodyHasADoorwayOfTheirOwn()
        {
            GameSession g = Street(out ColonistState someone, OutbreakMode.FirstDays);
            OutbreakTimeline.Place here = g.Outbreak.PlaceAt(someone.Anchor.X, someone.Anchor.Z);
            g.World.Clock.Advance(g.Outbreak.TimeOf(here.FallsAt + OutbreakTimeline.FallingHours + 1) - g.Now);
            TestSupport.Run(g, 5);
            List<ColonistState> stayed = g.World.Colonists.Values.Where(c => g.World.Outbreak.Inside.Contains(c.Id.Value) && g.Traffic.AtDoor(c.Anchor)).ToList();
            Assert.Greater(stayed.Count, 5);
            int doors = stayed.Select(c => (Math.Round(c.Anchor.X), Math.Round(c.Anchor.Z))).Distinct().Count();
            TestContext.WriteLine($"{stayed.Count} people, {doors} doorways");
            Assert.GreaterOrEqual(doors, stayed.Count * .8);
        }

        [Test]
        public void InAFallenDistrictNobodyStandsOnTheDoorstepUntilTheSurvivorComesToTheDoor()
        {
            GameSession g = Street(out ColonistState first, OutbreakMode.FirstDays);
            OutbreakTimeline.Place here = g.Outbreak.PlaceAt(first.Anchor.X, first.Anchor.Z);
            g.World.Clock.Advance(g.Outbreak.TimeOf(here.FallsAt + OutbreakTimeline.FallingHours + 1) - g.Now);
            for (int i = 0; i < 180; i++)
            {
                TestSupport.Run(g, 1, .25);
                g.World.Zombies.Clear();
            }
            bool Kept(ColonistState c) => !c.Recruited && c.Activity != ColonistActivity.Down && g.World.Outbreak.Inside.Contains(c.Id.Value) && g.Traffic.AtDoor(c.Anchor);
            float Away(ColonistState c) => Vec3.DistanceXZ(c.Position, g.Player.Position);
            List<ColonistState> stayed = g.World.Colonists.Values.Where(Kept).Where(c => Away(c) > ColonySystem.CallRadius && Away(c) < ColonySystem.RoutineNear).ToList();
            Assert.Greater(stayed.Count, 3);
            foreach (ColonistState c in stayed) Assert.IsTrue(g.Colony.IsHidden(c), $"{c.Name}: {c.Status}, {Vec3.DistanceXZ(c.Position, c.Anchor):0.0} m from the door");
            GameSession copy = OutbreakTests.Reload(g);
            Assert.IsTrue(copy.Colony.IsHidden(copy.World.Colonists[stayed[0].Id]), "A save keeps them in");

            ColonistState someone = stayed.OrderBy(Away).First();
            var told = new List<string>();
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            {
                Vec3 step = someone.Position;
                g.Player.Position = g.World.Layout.Ground(step.X + 9, step.Z);
                TestSupport.Run(g, 60, .25);
                Assert.IsTrue(g.Colony.IsHidden(someone), "They call, but do not open yet");
                int Calls() => told.Count(t => t.StartsWith(someone.Name + ", behind a door to the west: "));
                Assert.AreEqual(1, Calls(), string.Join(" / ", told));
                // Off again without having found the door, and back later.
                g.Player.Position = g.World.Layout.Ground(step.X + 30, step.Z);
                TestSupport.Run(g, 5, .25);
                g.Player.Position = g.World.Layout.Ground(step.X + 9, step.Z);
                g.World.Zombies.Clear();
                TestSupport.Run(g, 5, .25);
                Assert.AreEqual(2, Calls(), "They call again whoever comes back: " + string.Join(" / ", told));
                // With one of the infected about they only whisper; once it has gone they still call.
                g.Player.Position = g.World.Layout.Ground(step.X + 30, step.Z);
                Infected(g, step + new Vec3(0, 0, 4));
                TestSupport.Run(g, 5, .25);
                g.Player.Position = g.World.Layout.Ground(step.X + 2, step.Z);
                TestSupport.Run(g, .5, .25);
                Assert.AreEqual(1, told.Count(t => t.StartsWith(someone.Name + ", behind the door: ")), string.Join(" / ", told));
                g.World.Zombies.Clear();
                g.Player.Position = g.World.Layout.Ground(step.X + 9, step.Z);
                TestSupport.Run(g, 90, .25);
                Assert.IsTrue(g.Colony.IsHidden(someone));
                Assert.AreEqual(3, Calls(), "A whisper is no call: " + string.Join(" / ", told));
                g.Player.Position = g.World.Layout.Ground(step.X + 2, step.Z);
                g.World.Zombies.Clear();
                TestSupport.Run(g, 5, .25);
            }
            Assert.IsFalse(g.Colony.IsHidden(someone));
            Assert.AreNotEqual("afraid", g.Recruit(someone.Id).Code);
            if (someone.Recruited) return;
            g.Player.Position = g.World.Layout.Ground(someone.Position.X + 30, someone.Position.Z);
            g.World.Zombies.Clear();
            TestSupport.Run(g, 20, .25);
            Assert.IsTrue(g.Colony.IsHidden(someone), "And in again when the survivor has gone");
        }

        [Test]
        public void ThoseWhoLiveInTheCountryAndColonistsAreNotCountedAmongThem()
        {
            Assert.IsTrue(SurvivorSeeds.OfTheStreets("survivor:walk:1:2") && SurvivorSeeds.OfTheStreets("transit:bus:1:porter") && SurvivorSeeds.OfTheStreets("survivor:ward:1:2"));
            Assert.IsFalse(SurvivorSeeds.OfTheStreets("survivor:kingsmoor") || SurvivorSeeds.OfTheStreets("survivor:station:4") || SurvivorSeeds.OfTheStreets(""));
            GameSession g = Street(out ColonistState someone);
            CollectionAssert.Contains(g.Colony.InTheOpen(), someone);
            someone.Recruited = true;
            CollectionAssert.DoesNotContain(g.Colony.InTheOpen(), someone);
        }

        [Test]
        public void TheirFearGoesOnTheSameAfterAReload()
        {
            GameSession g = Street(out ColonistState someone);
            ZombieState z = Infected(g, someone.Position + new Vec3(10, 0, 0));
            TestSupport.Run(g, 3);
            g.World.Zombies.Clear();
            for (int i = 0; i < 40 && g.Zombies.Noise.Events.Any(StreetTraffic.Frightening); i++) TestSupport.Run(g, .5);
            Assert.IsNotEmpty(g.World.Outbreak.Scared);
            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = false;
            string People(GameSession s) => string.Join("\n", s.World.Colonists.Values.Where(c => Vec3.DistanceXZ(c.Position, s.Player.Position) < 140)
                .OrderBy(c => c.SeedKey, System.StringComparer.Ordinal).Select(c => $"{c.SeedKey} {c.Status} {c.Position}"));
            for (int i = 0; i < 10; i++)
            {
                Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy), $"after {i * 10} s");
                Assert.AreEqual(People(g), People(copy), $"after {i * 10} s");
                TestSupport.Run(g, 10);
                TestSupport.Run(copy, 10);
            }
        }

        [Test]
        public void KeepingTrackOfThemIsCheap()
        {
            GameSession g = Street(out _);
            for (int i = 0; i < 60; i++) Infected(g, g.Player.Position + new Vec3(i % 8 * 9 - 36, 0, i / 8 * 9 - 36));
            TestSupport.Run(g, 3);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            const int rounds = 200;
            for (int i = 0; i < rounds; i++) g.Colony.InTheOpen();
            double open = watch.Elapsed.TotalMilliseconds / rounds;
            watch.Restart();
            for (int i = 0; i < rounds; i++) g.Colony.Tick(0);
            double tick = watch.Elapsed.TotalMilliseconds / rounds;
            TestContext.WriteLine($"{open:0.000} ms to list them, {tick:0.000} ms for everybody's fear ({g.World.Colonists.Count} people, {g.World.Outbreak.Scared.Count} afraid)");
            Assert.Less(open, .2);
            Assert.Less(tick, 2);
        }
    }
}
