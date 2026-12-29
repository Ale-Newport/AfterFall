using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;
using static Afterfall.Tests.EditMode.InfectedPopulationTests;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What the infected hear, how they call each other, and how groups, hordes and raids move.</summary>
    public sealed class InfectedCrowdTests
    {
        /// <summary>Counts the rays that perception asks for; the world is open ground.</summary>
        private sealed class CountingAdapter : IZombieWorldAdapter
        {
            private readonly DirectZombieAdapter _direct = new DirectZombieAdapter();
            public int Rays;
            public float Walked;

            public bool HasLineOfSight(ZombieState zombie, Vec3 target)
            {
                Rays++;
                return true;
            }

            public ZombieNavStatus GetNavStatus(ZombieState zombie) => _direct.GetNavStatus(zombie);

            public void Apply(ZombieState zombie, ZombieArchetype archetype, ZombieDecision decision, float dt)
            {
                Vec3 from = zombie.Position;
                _direct.Apply(zombie, archetype, decision, dt);
                Walked += Vec3.DistanceXZ(from, zombie.Position);
            }
        }

        /// <summary>A quiet valley with nobody in it but the infected a test puts there.</summary>
        private static GameSession Empty(out CountingAdapter adapter)
        {
            GameSession s = TestSupport.NewSession();
            s.Threats.SpawningEnabled = false;
            s.World.Settings.Nerves = false; // the survivor's own look at them is not counted here
            s.World.Zombies.Clear();
            s.World.Colonists.Clear();
            adapter = new CountingAdapter();
            s.Zombies.Adapter = adapter;
            At(s, 30);
            return s;
        }

        private static ZombieState Put(GameSession s, Vec3 offset, float yaw = 0f, string archetype = "wanderer")
        {
            ZombieState z = s.Zombies.Spawn(s.Player.Position + offset, archetype, new DeterministicRandom(7));
            z.Yaw = yaw;
            z.IdleTimer = 1000f;
            return z;
        }

        [Test]
        public void NoRayIsCast_ForAnyoneOutsideTheirView()
        {
            GameSession s = Empty(out CountingAdapter adapter);
            Put(s, new Vec3(0f, 0f, 15f), 0f); // looks away from the survivor
            TestSupport.Run(s, 2);
            Assert.AreEqual(0, adapter.Rays);
            Put(s, new Vec3(0f, 0f, 14f), 180f);
            TestSupport.Run(s, 0.6);
            Assert.Greater(adapter.Rays, 0);
        }

        [Test]
        public void FarAway_TheyThinkLessOften_ButWalkJustAsFar()
        {
            float Walk(float distance, out long thoughts)
            {
                GameSession s = Empty(out CountingAdapter adapter);
                ZombieState z = Put(s, new Vec3(0f, 0f, distance), 0f);
                z.Mode = ZombieMode.Wander;
                z.MoveTarget = z.Position + new Vec3(0f, 0f, 60f);
                long before = s.Zombies.Thoughts;
                TestSupport.Run(s, 20);
                thoughts = s.Zombies.Thoughts - before;
                return adapter.Walked;
            }
            float near = Walk(20f, out long often), middle = Walk(45f, out long sometimes), far = Walk(120f, out long rarely);
            Assert.That(often, Is.InRange(190, 205));
            Assert.That(sometimes, Is.InRange(90, 105));
            Assert.That(rarely, Is.InRange(37, 43));
            Assert.AreEqual(near, middle, 0.4f);
            Assert.AreEqual(near, far, 0.7f);
        }

        [Test]
        public void AFarOne_TurnsAtOnceWhenItHearsSomethingNew()
        {
            GameSession s = Empty(out _);
            ZombieState z = Put(s, new Vec3(0f, 0f, 90f));
            z.Lag = 0f;
            s.EmitNoise(z.Position + new Vec3(20f, 0f, 0f), 30f, "gunshot");
            s.Zombies.Tick(0.1);
            Assert.AreEqual(ZombieMode.Investigate, z.Mode);
        }

        [Test]
        public void TheLoudestNoiseWins_NotTheNearest()
        {
            var board = new NoiseBoard();
            board.Emit(new Vec3(4f, 0f, 0f), 4.5f, 0, "footsteps");
            board.Emit(new Vec3(-20f, 0f, 0f), 60f, 0, "gunshot");
            Assert.IsTrue(board.TryHear(Vec3.Zero, 1f, out NoiseEvent heard));
            Assert.AreEqual("gunshot", heard.Source);
            Assert.IsFalse(board.TryHear(new Vec3(100f, 0f, 0f), 1f, out _));
        }

        [Test]
        public void WallsMuffle_BothWays_ButNotWithinOneBuilding()
        {
            var board = new NoiseBoard { Shell = p => p.X > 0f ? 5 : 0 };
            var inside = new Vec3(1f, 0f, 0f);
            board.Emit(inside, 20f, 0, "device");
            Assert.IsTrue(board.TryHear(new Vec3(18f, 0f, 0f), 1f, out _), "another room of the same building");
            Assert.IsTrue(board.TryHear(new Vec3(-9f, 0f, 0f), 1f, out _), "outside, near the wall");
            Assert.IsFalse(board.TryHear(new Vec3(-13f, 0f, 0f), 1f, out _), "outside, in what would be reach without it");
            board.Expire(10);
            board.Emit(new Vec3(-1f, 0f, 0f), 20f, 10, "gunshot");
            Assert.IsFalse(board.TryHear(new Vec3(13f, 0f, 0f), 1f, out _), "and the street is quieter from inside");
            board.Expire(20);
            board.Emit(inside, 20f, 20, "bell", true);
            Assert.IsTrue(board.TryHear(new Vec3(-18f, 0f, 0f), 1f, out _), "what rings over the roof is heard in the street as far as it reaches");
            Assert.IsFalse(board.TryHear(new Vec3(15f, 0f, 0f), 1f, out _), "and less far in the rooms below");
        }

        [Test]
        public void TheSurvivorsOwnRoof_AndTheBuildingsOfTheWorld_AreWalls()
        {
            GameSession s = TestSupport.NewSession();
            Vec3 p = s.Player.Position;
            Assert.AreEqual(0, s.Zombies.Noise.Shell(p));
            BuildingDefinition roof = TestSupport.Content.Buildings.Values.First(b => b.Snap == SnapMode.Roof);
            TestSupport.Build(s.World, roof.Id, p + new Vec3(0f, 2.9f, 0f));
            Assert.AreNotEqual(0, s.Zombies.Noise.Shell(p));
            Assert.AreEqual(0, s.Zombies.Noise.Shell(p + new Vec3(12f, 0f, 0f)));

            GameSession city = Downtown();
            Vec3 at = city.Player.Position;
            int inside = 0;
            var buildings = new HashSet<long>();
            for (int x = -100; x <= 100; x += 4)
                for (int z = -100; z <= 100; z += 4)
                {
                    long b = city.Zombies.Noise.Shell(city.World.Layout.Ground(at.X + x, at.Z + z));
                    if (b == 0) continue;
                    inside++;
                    buildings.Add(b);
                }
            Assert.Greater(inside, 300);
            Assert.Greater(buildings.Count, 4, "Each building is a space of its own");
        }

        [Test]
        public void SeeingPrey_OneCallsTheOthers_WhoComeToLookButDoNotCallInTurn()
        {
            GameSession s = Empty(out _);
            int moans = 0;
            s.Events.Subscribe<InfectedMoaned>(_ => moans++);
            ZombieState sees = Put(s, new Vec3(0f, 0f, 14f), 180f);
            // A row behind it, each within earshot of the one before but out of sight of the survivor.
            var row = new List<ZombieState>();
            for (int i = 1; i <= 4; i++) row.Add(Put(s, new Vec3(0f, 0f, 14f + i * 13f), 0f));
            for (int i = 0; i < 6; i++) s.Zombies.Tick(0.1);
            Assert.AreEqual(ZombieMode.Chase, sees.Mode);
            Assert.AreEqual(1, moans);
            Assert.AreEqual(ZombieMode.Investigate, row[0].Mode, "The one behind it comes to look");
            for (int i = 1; i < row.Count; i++) Assert.AreEqual(ZombieMode.Idle, row[i].Mode, "The call goes no further by itself");
            Assert.IsTrue(s.Zombies.Noise.Events.Any(n => n.Source == "moan" && n.Radius <= InfectedPopulation.LoudNoise), "and does not empty the streets");
        }

        [Test]
        public void TheSameOne_CallsRarely()
        {
            GameSession s = Empty(out _);
            int moans = 0;
            s.Events.Subscribe<InfectedMoaned>(_ => moans++);
            ZombieState z = Put(s, new Vec3(0f, 0f, 14f), 180f);
            for (int i = 0; i < 8; i++)
            {
                s.Zombies.Tick(0.1);
                z.Position = s.Player.Position + new Vec3(0f, 0f, 14f);
                z.Yaw = 180f;
                z.Mode = ZombieMode.Idle;
            }
            Assert.AreEqual(1, moans);
        }

        [Test]
        public void ARunningGenerator_IsHeardAndBringsThem()
        {
            GameSession s = Empty(out _);
            Vec3 at = s.Player.Position + new Vec3(40f, 0f, 0f);
            Structure g = TestSupport.Build(s.World, "generator", at);
            ZombieState z = Put(s, new Vec3(40f, 0f, 14f));
            Run(s, 3);
            Assert.AreEqual(ZombieMode.Idle, z.Mode);
            g.Generator.Fuel.AddUpTo("fuel_can", 2);
            Structure lamp = TestSupport.Build(s.World, "workshop", at + new Vec3(3f, 0f, 0f));
            s.World.Tech.Unlocked.Add("metalworking");
            lamp.Machine.RecipeId = "gears";
            lamp.Machine.Input.AddUpTo("iron_ingot", 20);
            Run(s, 6);
            Assert.IsTrue(g.Generator.Running, "the generator runs");
            Assert.AreNotEqual(ZombieMode.Idle, z.Mode);
        }

        [Test]
        public void GunfireAndBlasts_RaiseTheHeat()
        {
            GameSession s = Empty(out _);
            float before = s.World.Threat.Heat;
            s.EmitNoise(s.Player.Position, 60f, "gunshot");
            Assert.AreEqual(before + ThreatDirector.ShotHeat, s.World.Threat.Heat, 1e-3f);
            s.EmitNoise(s.Player.Position, DeviceRules.BlastHeard, "device");
            Assert.AreEqual(before + ThreatDirector.ShotHeat + ThreatDirector.BlastHeat, s.World.Threat.Heat, 1e-3f);
            s.EmitNoise(s.Player.Position, 13f, "footsteps");
            s.EmitNoise(s.Player.Position, 12f, "device");
            Assert.AreEqual(before + ThreatDirector.ShotHeat + ThreatDirector.BlastHeat, s.World.Threat.Heat, 1e-3f);
            for (int i = 0; i < 200; i++) s.EmitNoise(s.Player.Position, 60f, "gunshot");
            Assert.AreEqual(100f, s.World.Threat.Heat);
        }

        [Test]
        public void ALoudNoise_EmptiesTheStreetsAroundIt_AndSaysSo()
        {
            GameSession s = Downtown();
            Run(s, 20);
            int warned = 0;
            s.Events.Subscribe<ThreatWarningIssued>(e =>
            {
                warned++;
                StringAssert.Contains("coming", e.Message);
            });
            int hidden = s.World.Population.Groups.Sum(g => g.Count);
            s.EmitNoise(s.Player.Position, 90f, "device");
            int drawn = s.World.Population.Groups.Where(g => g.Kind == InfectedGroupKind.Drawn).Sum(g => g.Count);
            Assert.Greater(drawn, hidden + 5);
            Assert.AreEqual(1, warned);
            for (int i = 0; i < 5; i++) s.EmitNoise(s.Player.Position, 60f, "gunshot");
            Assert.AreEqual(drawn, s.World.Population.Groups.Sum(g => g.Count), "A burst of shots is one noise");
            int near = s.World.Zombies.Values.Count(z => Vec3.Distance(z.Position, s.Player.Position) < 60f);
            Run(s, 75, 0.1, () => s.Player.Vitals.Health = 100f);
            Assert.Greater(s.World.Zombies.Values.Count(z => !z.IsDead && Vec3.Distance(z.Position, s.Player.Position) < 60f), near + 3, "and they arrive");
        }

        private static int Drawn(GameSession s) => s.World.Population.Groups.Where(g => g.Kind == InfectedGroupKind.Drawn).Sum(g => g.Count);

        [Test]
        public void AnAlarmThatGoesOnRinging_EmptiesTheStreetsOnce_AndIsAnnouncedOnce()
        {
            GameSession s = Downtown();
            s.World.Settings.InfectedRespawn = InfectedReturn.Off;
            Run(s, 5);
            // Only the clock moves from here on, so the groups stay as they are drawn.
            int warned = 0;
            s.Events.Subscribe<ThreatWarningIssued>(_ => warned++);
            Vec3 at = s.Player.Position, further = at + new Vec3(70f, 0f, 0f);
            s.EmitNoise(at, 120f, "alarm");
            int one = Drawn(s);
            Assert.Greater(one, 10);
            Assert.AreEqual(1, warned);
            // The light bar of a car down the street sounds in between: a noise of its own, and only once as well.
            s.EmitNoise(further, 55f, "siren");
            int both = Drawn(s);
            Assert.Greater(both, one);
            Assert.AreEqual(1, warned, "they were told a moment ago");
            for (int second = 1; second <= 90; second++)
            {
                s.World.Clock.Advance(1);
                s.EmitNoise(further, 55f, "siren");
                if (second % 3 == 0) s.EmitNoise(at, 120f, "alarm");
                if (second == 45)
                {
                    GameSession copy = Reload(s);
                    int before = Drawn(copy);
                    copy.EmitNoise(at, 120f, "alarm");
                    Assert.AreEqual(before, Drawn(copy), "also after loading a save");
                }
            }
            Assert.AreEqual(both, Drawn(s));
            Assert.AreEqual(1, warned);
            // Something much louder is new, and so is the same alarm on another day.
            s.EmitNoise(at, 160f, "device");
            Assert.Greater(Drawn(s), both);
            both = Drawn(s);
            s.World.Clock.Advance(60);
            s.EmitNoise(at, 120f, "alarm");
            Assert.Greater(Drawn(s), both);
            Assert.AreEqual(1, s.World.Population.Noises.Count, "what is over is forgotten");
        }

        [Test]
        public void AQuietNoise_EmptiesNoStreet()
        {
            GameSession s = Downtown();
            Run(s, 10);
            s.EmitNoise(s.Player.Position, 13f, "footsteps");
            s.EmitNoise(s.Player.Position, ThreatDirector.GeneratorNoise, "generator");
            Assert.IsEmpty(s.World.Population.Groups);
        }

        [Test]
        public void AHorde_GathersFarAway_IsHeardBeforeItIsSeen_AndTurnsTowardNoise()
        {
            GameSession s = Downtown(98.0);
            Run(s, 2);
            var said = new List<string>();
            s.Events.Subscribe<ThreatWarningIssued>(e => said.Add(e.Message));
            InfectedGroup horde = null;
            for (int i = 0; i < 20 && horde == null; i++) horde = s.Population.GatherHorde(s.Now, s.World.Clock.SecondsPerGameHour);
            Assert.IsNotNull(horde);
            Assert.That(horde.Count, Is.InRange(8, 55));
            Assert.GreaterOrEqual(Vec3.DistanceXZ(horde.Position, s.Player.Position), 200f);
            // It passes 200 m away.
            horde.Position = s.World.Layout.Ground(X, Z + 260f);
            horde.Goal = s.World.Layout.Ground(X, Z - 260f);
            horde.MovesAt = s.Now;
            horde.EndsAt = s.Now + 3600;
            for (int i = 0; i < 60; i++)
            {
                Run(s, 1);
                Assert.IsTrue(horde.Warned || s.World.Zombies.Values.All(z => z.Group != horde.Id), "Nobody of it shows up before the survivor has heard it");
            }
            Assert.IsTrue(horde.Warned);
            Assert.IsTrue(said.Any(m => m.Contains("horde") && m.Contains("north")), string.Join(" / ", said));
            Run(s, 60);
            Assert.Greater(s.World.Zombies.Values.Count(z => z.Group == horde.Id), 3, "It walks past as bodies");

            Vec3 thrown = s.World.Layout.Ground(X + 90f, Z + 90f);
            s.EmitNoise(thrown, 60f, "device");
            Assert.AreEqual(0f, Vec3.DistanceXZ(horde.Goal, thrown), 0.01f, "A loud noise turns it");
            Run(s, 3);
            Assert.IsTrue(s.World.Zombies.Values.Where(z => z.Group == horde.Id).All(z => Vec3.DistanceXZ(z.March, thrown) < 0.01f), "with everyone in it");
        }

        [Test]
        public void AMemberOfAHorde_WalksAStreetAtATime_AllTheWay()
        {
            GameSession s = Downtown(98.0);
            s.Threats.SpawningEnabled = false;
            s.World.Zombies.Clear();
            s.Player.Position = s.World.Layout.Ground(X, Z);
            // 150 m to the west, far out of the survivor's hearing and sight, on the way to a place 200 m further north.
            ZombieState z = s.Zombies.Spawn(s.World.Layout.Ground(X - 150f, Z - 60f), "wanderer", new DeterministicRandom(3));
            Vec3 goal = new Vec3(X - 150f, 0f, Z + 140f);
            z.Group = 77;
            z.March = goal;
            s.Threats.SpawningEnabled = true;
            s.Population.ActiveCap = 1;
            float far = 0f;
            for (int i = 0; i < 400 && z.Group != 0; i++)
            {
                Run(s, 1);
                if (z.Mode == ZombieMode.Investigate) far = Math.Max(far, Vec3.DistanceXZ(z.Position, z.MoveTarget));
            }
            Assert.LessOrEqual(far, 50f, "Its way is always over ground near it");
            Assert.AreEqual(0, z.Group, "It arrived and lives there now");
            Assert.Less(Vec3.DistanceXZ(z.Position, goal), 9f);
        }

        private static readonly float X = 1360f, Z = 6970f;

        private static GameSession LoudBase(out Vec3 home)
        {
            GameSession s = Downtown(94.0); // the fifth day, 05:12: still night
            Assert.IsTrue(s.World.Clock.IsNight);
            home = s.World.Layout.Ground(X, Z);
            TestSupport.Build(s.World, "storage_crate", home);
            s.Player.Position = s.World.Layout.Ground(X + 4f, Z);
            s.World.Threat.Heat = 60f;
            return s;
        }

        [Test]
        public void ARaid_IsMadeOfThoseWhoLiveThere()
        {
            GameSession s = LoudBase(out Vec3 home);
            s.World.Settings.InfectedRespawn = InfectedReturn.Off;
            s.Population.Tick(0.5);
            int everyone = Total(s);
            s.Threats.Tick(1);
            Assert.Greater(s.World.Threat.PendingRaidAt, 0);
            InfectedGroup raid = s.World.Population.Groups.Single(g => g.Kind == InfectedGroupKind.Raid);
            Assert.That(raid.Count, Is.InRange(4, 16));
            Assert.AreEqual(everyone, Total(s), "They came out of the streets, not out of nothing");
            Assert.IsTrue(s.Threats.IsValidSpawn(s.World.Threat.PendingRaidOrigin, ThreatDirector.MinSpawnDistance));
            Run(s, 40);
            Assert.Less(s.World.Threat.PendingRaidAt, 0);
            Assert.Greater(s.World.Zombies.Values.Count(z => z.Group == raid.Id && Vec3.DistanceXZ(z.March, home) < 1f), 2, "They set out for the base");
        }

        private static int Total(GameSession s) =>
            s.World.Population.Cells.Values.Sum(c => c.Change) + s.World.Zombies.Values.Count(z => !z.IsDead) + s.World.Population.Groups.Sum(g => g.Count);

        [Test]
        public void WhereEveryoneIsDead_NobodyRaids()
        {
            GameSession s = LoudBase(out Vec3 home);
            s.Population.Tick(0.5);
            s.World.Zombies.Clear();
            for (int z = InfectedLand.Of(home.Z - 900f); z <= InfectedLand.Of(home.Z + 900f); z++)
                for (int x = InfectedLand.Of(home.X - 900f); x <= InfectedLand.Of(home.X + 900f); x++)
                    s.World.Population.Cells[InfectedLand.Key(x, z)] = new InfectedCell { Change = -100, SeenHour = 94f };
            var said = new List<string>();
            s.Events.Subscribe<Notification>(n => said.Add(n.Message));
            s.Threats.Tick(1);
            Assert.Less(s.World.Threat.PendingRaidAt, 0);
            Assert.IsEmpty(s.World.Population.Groups);
            Assert.AreEqual(1, said.Count(m => m.Contains("nothing out there answers")), "The survivor learns that the work paid off");
        }

        [Test]
        public void ARaidCalledOff_GoesBackIntoTheStreets()
        {
            GameSession s = LoudBase(out _);
            s.World.Settings.InfectedRespawn = InfectedReturn.Off;
            s.Population.Tick(0.5);
            int everyone = Total(s);
            s.Threats.Tick(1);
            s.Population.CallOffRaid();
            Assert.IsEmpty(s.World.Population.Groups.Where(g => g.Kind == InfectedGroupKind.Raid));
            Assert.AreEqual(everyone, Total(s));
        }

        [Test]
        public void ADistantCrate_DoesNotDragTheBaseAway()
        {
            GameSession s = TestSupport.NewSession();
            Vec3 home = s.Player.Position + new Vec3(5f, 0f, 5f);
            for (int i = 0; i < 4; i++) TestSupport.Build(s.World, "storage_crate", home + new Vec3(i * 2f, 0f, 0f));
            TestSupport.Build(s.World, "storage_crate", home + new Vec3(-180f, 0f, 40f));
            Vec3 c = s.Threats.BaseCenter(out bool any);
            Assert.IsTrue(any);
            Assert.Less(Vec3.DistanceXZ(c, home), 5f);
        }

        [Test]
        public void OnlyAFew_BatterTheSameDoor()
        {
            GameSession s = Empty(out _);
            Vec3 p = s.Player.Position;
            string barricade = TestSupport.Content.Buildings.Values.First(b => b.Id.Contains("barricade")).Id;
            Structure b = TestSupport.Build(s.World, barricade, p + new Vec3(0f, 0f, 40f));
            b.Health = 1e6f;
            var crowd = new List<ZombieState>();
            for (int i = 0; i < 9; i++)
            {
                ZombieState z = Put(s, new Vec3(-1.6f + i * 0.4f, 0f, 41.5f), 180f);
                z.Mode = ZombieMode.Investigate;
                z.MoveTarget = p + new Vec3(0f, 0f, 20f);
                z.StallTime = ZombieSystem.StallSeconds + 1f;
                crowd.Add(z);
            }
            int most = 0;
            for (int i = 0; i < 40; i++)
            {
                foreach (ZombieState z in crowd) z.Position = new Vec3(z.Position.X, p.Y, p.Z + 41.5f);
                s.Zombies.Tick(0.1);
                most = Math.Max(most, crowd.Count(z => z.BreachTarget == b.Id));
            }
            Assert.That(most, Is.InRange(1, ZombieSystem.MostBatterers));
        }

        [Test]
        public void AHundredAndFifty_FitInTheFrame()
        {
            GameSession s = Downtown(70.5);
            s.Population.ActiveCap = 150;
            Run(s, 60);
            for (int i = s.Zombies.AliveCount; i < 150; i++)
            {
                Vec3 p = s.World.Layout.Ground(X + 40f + i % 12 * 3f, Z - 60f + i / 12 * 6f);
                s.Zombies.Spawn(p, "wanderer", new DeterministicRandom((ulong)i + 1));
            }
            const double frame = 1.0 / 60.0;
            var clock = Stopwatch.StartNew();
            int frames = 0;
            for (double t = 0; t < 30; t += frame, frames++)
            {
                if (frames % 300 == 0) s.EmitNoise(s.Player.Position, 60f, "gunshot");
                s.Update(frame);
            }
            double each = clock.Elapsed.TotalMilliseconds / frames;
            string report = $"{s.Zombies.AliveCount} infected, {each:0.000} ms/frame";
            foreach (TickScheduler.Entry e in s.Scheduler.Entries.Where(e => e.System.Name.StartsWith("Infected"))) report += $"; {e.System.Name}: avg {e.AverageTickMs:0.000} ms, max {e.MaxTickMs:0.00} ms";
            Console.WriteLine(report);
            Assert.Less(each, 2.0, report);
        }
    }
}
