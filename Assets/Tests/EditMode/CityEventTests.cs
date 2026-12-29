using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What happens in the city by itself: when, how loud, where, and what a save keeps of it.</summary>
    public sealed class CityEventTests
    {
        private static readonly Vec3 Northbridge = new Vec3(1360, 0, 6970);

        /// <summary>A town with a church; the wards of the city have none.</summary>
        private static readonly Vec3 Gullhaven = new Vec3(977, 0, 3617);

        /// <summary>In the middle of a town (Northbridge) with its streets loaded, and nobody spawning on their own.</summary>
        private static GameSession InTown(CityEventRate rate = CityEventRate.Off, bool tools = true, Vec3? where = null)
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.FirstDays), where ?? Northbridge);
            g.World.Settings.CityEvents = rate;
            g.World.Settings.SurvivalDrain = 0;
            if (tools) Assert.IsTrue(g.Creative.EnableDeveloperTools().Ok);
            Streets(g);
            return g;
        }

        private static void Streets(GameSession g)
        {
            int cx = WorldLayout.ChunkOf(g.Player.Position.X), cz = WorldLayout.ChunkOf(g.Player.Position.Z);
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++) g.World.Layout.EnsureChunk(x, z);
        }

        private static List<CityEventHeard> Listen(GameSession g)
        {
            var heard = new List<CityEventHeard>();
            g.Events.Subscribe<CityEventHeard>(heard.Add);
            return heard;
        }

        private static string Payload(GameSession g) =>
            SaveSerializer.ParseObject(SaveSerializer.Serialize(g.World, "events", 1))["payload"]["World"]["CityEvents"].ToString();

        private static CityEvent Make(GameSession g, CityEventKind kind)
        {
            OpResult r = g.Creative.MakeCityEvent(kind);
            Assert.IsTrue(r.Ok, kind + ": " + r.Message);
            return g.World.CityEvents.Active;
        }

        [Test]
        public void TheScheduleFollowsFromTheSeedAndTheRate()
        {
            int Count(int seed, CityEventRate rate, DistrictStage stage) =>
                Enumerable.Range(0, 400).Count(w => CityEventRules.Happens(seed, w, rate, stage, out _));
            Assert.That(Count(5, CityEventRate.Normal, DistrictStage.Falling), Is.InRange(180, 260));
            Assert.That(Count(5, CityEventRate.Rare, DistrictStage.Falling), Is.InRange(50, 115));
            Assert.Less(Count(5, CityEventRate.Normal, DistrictStage.Calm), Count(5, CityEventRate.Normal, DistrictStage.Falling), "A calm day has little to tell");
            Assert.AreEqual(0, Count(5, CityEventRate.Off, DistrictStage.Falling));
            for (int w = 0; w < 50; w++)
            {
                bool a = CityEventRules.Happens(9, w, CityEventRate.Normal, DistrictStage.Fallen, out double m), b = CityEventRules.Happens(9, w, CityEventRate.Normal, DistrictStage.Fallen, out double n);
                Assert.AreEqual(a, b);
                Assert.AreEqual(m, n);
                Assert.That(m, Is.InRange(0, 1));
                CollectionAssert.AreEqual(CityEventRules.Order(9, w, DistrictStage.Falling), CityEventRules.Order(9, w, DistrictStage.Falling));
                CollectionAssert.AllItemsAreUnique(CityEventRules.Order(9, w, DistrictStage.Falling));
                CollectionAssert.DoesNotContain(CityEventRules.Order(9, w, DistrictStage.Fallen), CityEventKind.Sirens, "Nobody is left to come");
                CollectionAssert.DoesNotContain(CityEventRules.Order(9, w, DistrictStage.Calm), CityEventKind.Gunfire);
            }
            Assert.That(CityEventRules.SweepHour(9, false), Is.InRange(CityEventRules.SweepFrom, CityEventRules.SweepTo));
            Assert.Greater(CityEventRules.SweepHour(9, true), OutbreakTimeline.WeeksLaterHours, "Weeks later it is still to come");
        }

        [Test]
        public void SomethingHappensByItself_OneThingAtATime_AndNeverInTheFirstMinutes()
        {
            GameSession g = InTown(CityEventRate.Normal, false);
            g.Threats.SpawningEnabled = false;
            OutbreakTests.At(g, 20);
            List<CityEventHeard> heard = Listen(g);
            double first = -1;
            int most = 0;
            // A day and a half, a second at a time.
            for (int i = 0; i < 36 * 120; i++)
            {
                g.World.Clock.Advance(.75);
                g.Update(.25);
                g.Player.Vitals.Health = 100;
                most = Math.Max(most, g.World.CityEvents.Active == null ? 0 : 1);
                if (heard.Count > 0 && first < 0) first = g.Now;
            }
            Assert.AreEqual(1, most);
            Assert.GreaterOrEqual(first, CityEventRules.QuietSeconds);
            Assert.GreaterOrEqual(heard.Count(h => h.First), 3, string.Join(", ", heard.Where(h => h.First)));
        }

        [Test]
        public void WithTheEventsOffNothingHappens()
        {
            GameSession g = InTown(CityEventRate.Off, false);
            g.Threats.SpawningEnabled = false;
            OutbreakTests.At(g, 40);
            List<CityEventHeard> heard = Listen(g);
            for (int i = 0; i < 12 * 120; i++)
            {
                g.World.Clock.Advance(.75);
                g.Update(.25);
            }
            Assert.IsEmpty(heard);
            Assert.IsNull(g.World.CityEvents.Active);
        }

        [Test]
        public void AJumpInTimeLeavesNothingBehind()
        {
            GameSession g = InTown(CityEventRate.Normal);
            g.Threats.SpawningEnabled = false;
            Make(g, CityEventKind.Gunfire);
            TestSupport.Run(g, 2);
            Assert.IsNotNull(g.World.CityEvents.Active);
            List<CityEventHeard> heard = Listen(g);
            g.World.Clock.Advance(24 * g.World.Clock.SecondsPerGameHour);
            TestSupport.Run(g, 2.5f);
            Assert.IsNull(g.World.CityEvents.Active, "The shots of yesterday are over");
            Assert.LessOrEqual(heard.Count, 1, "What was slept through is not made up for");
        }

        [Test]
        public void EveryEventIsANoiseAtItsPlaceThatTheInfectedFollow()
        {
            GameSession g = InTown(where: Gullhaven);
            g.World.Zombies.Clear();
            foreach (CityEventKind kind in new[] { CityEventKind.Gunfire, CityEventKind.Bell, CityEventKind.Scream, CityEventKind.Transformer, CityEventKind.Fire })
            {
                g.World.CityEvents.Active = null;
                CityEvent e = Make(g, kind);
                float reach = CityEventRules.Reach(kind);
                Assert.IsTrue(g.Zombies.Noise.Events.Any(n => Vec3.DistanceXZ(n.Position, e.At) < 1f && Math.Abs(n.Radius - reach) < .1f), kind + " is heard");
            }
            // Somebody who stands around within its reach goes there.
            g.World.CityEvents.Active = null;
            CityEvent bell = Make(g, CityEventKind.Bell);
            var rng = DeterministicRandom.Derive(4, "test");
            // Out of doors, and near enough: the walls of the church take four tenths of the reach. Further off only a horn that happened to sound called it nearer.
            var streets = new StreetMap(g.World.Layout);
            Vec3 aside = Enumerable.Range(0, 24).Select(i => bell.At + WorldGenerator.Rotate((g.Player.Position - bell.At).Normalized * 45f, i * 15f)).First(p => !streets.Inside(p, 1f));
            var z = g.Zombies.Spawn(g.World.Layout.Ground(aside.X, aside.Z), "wanderer", rng);
            bool follows = false;
            // The horns of frightened drivers beside it may call it for a moment.
            for (int i = 0; i < 60 && !follows; i++)
            {
                TestSupport.Run(g, .25f);
                follows = z.Mode == Afterfall.Domain.AI.ZombieMode.Investigate && Vec3.DistanceXZ(z.MoveTarget, bell.At) < 1f;
            }
            Assert.IsTrue(follows, z.Mode.ToString());
        }

        [Test]
        public void ABellTollsForAMinute_AndOnlyItsFirstStrokeIsNew()
        {
            GameSession g = InTown(where: Gullhaven);
            List<CityEventHeard> heard = Listen(g);
            Make(g, CityEventKind.Bell);
            TestSupport.Run(g, 70, .25f);
            List<CityEventHeard> strokes = heard.Where(h => h.Kind == CityEventKind.Bell).ToList();
            Assert.Greater(strokes.Count, 15);
            Assert.IsTrue(strokes[0].First);
            Assert.AreEqual(1, strokes.Count(h => h.First), "it is told once and not at every stroke");
        }

        [Test]
        public void TheHelicopterComesCirclesAndGoes()
        {
            GameSession g = InTown();
            CityEvent e = Make(g, CityEventKind.Helicopter);
            Assert.That(e.Until - e.Start, Is.InRange(240, 360));
            Vec3 from = CityEventRules.Fly(e, e.Start), last = from;
            Assert.Greater(Vec3.DistanceXZ(from, e.At), 700, "It comes from far off");
            Assert.Greater(Vec3.DistanceXZ(CityEventRules.Fly(e, e.Until), e.At), 700, "and leaves");
            for (double t = 0; t < e.Until - e.Start; t += .5)
            {
                Vec3 at = CityEventRules.Fly(e, e.Start + t);
                Assert.Less(Vec3.Distance(at, last), 48, "It never jumps");
                Assert.Greater(at.Y - g.World.Layout.CoarseHeightAt(at.X, at.Z), 45, "It clears the roofs");
                if (t > 37 && t < e.Until - e.Start - 37) Assert.That(Vec3.DistanceXZ(at, CityEventRules.Beneath(e, e.Start + t)), Is.InRange(120f, 140f));
                last = at;
            }
            // The noise is under it for as long as it circles.
            TestSupport.Run(g, 45);
            Assert.IsTrue(g.Zombies.Noise.Events.Any(n => n.Source == CityEventRules.RotorSource && Vec3.DistanceXZ(n.Position, CityEventRules.Beneath(e, g.Now)) < 5));
        }

        [Test]
        public void TheRadioAnnouncesTheHelicopterAndItComesOnce()
        {
            GameSession g = InTown(CityEventRate.Normal, false);
            g.Threats.SpawningEnabled = false;
            OutbreakTests.CarryRadio(g);
            double sweep = CityEventRules.SweepHour(g.World.Seed, false);
            var news = new List<string>();
            g.Events.Subscribe<BulletinHeard>(b => news.Add(b.Bulletin.Text));
            g.World.CityEvents.Window = long.MaxValue;
            OutbreakTests.At(g, sweep - 1.9);
            Assert.IsTrue(news.Any(t => t.Contains("helicopter")), string.Join(" / ", news));
            Assert.IsTrue(g.World.Outbreak.Radio.Any(t => t.Text.Contains("helicopter")), "It is in the log");
            Assert.IsFalse(g.World.CityEvents.SweepDone);
            g.World.CityEvents.Active = null;
            g.World.Settings.CityEvents = CityEventRate.Rare;
            g.World.Clock.Advance(g.Outbreak.TimeOf(sweep) - g.Now + 1);
            g.World.CityEvents.Window = (long)Math.Floor(g.Now / (3 * g.World.Clock.SecondsPerGameHour));
            TestSupport.Run(g, 2.2f);
            Assert.AreEqual(CityEventKind.Helicopter, g.World.CityEvents.Active?.Kind);
            Assert.IsTrue(g.World.CityEvents.SweepDone);
        }

        [Test]
        public void SirensDriveThroughAndTheTrafficMakesWay()
        {
            GameSession g = InTown();
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            TestSupport.Run(g, 5);
            CityEvent e = Make(g, CityEventKind.Sirens);
            Assert.AreEqual(2, g.Traffic.Sirens.Count);
            float start = Vec3.DistanceXZ(g.Traffic.Sirens[0].Vehicle.Position, g.Player.Position), near = start, aside = 0, closest = float.MaxValue;
            Assert.Greater(start, 200, "They come from out of sight");
            double began = g.Now;
            while (g.World.CityEvents.Active != null && g.Now < began + 240)
            {
                TestSupport.Run(g, .5f);
                foreach (StreetTraffic.Car siren in g.Traffic.Sirens)
                {
                    near = Math.Min(near, Vec3.DistanceXZ(siren.Vehicle.Position, g.Player.Position));
                    foreach (StreetTraffic.Car car in g.Traffic.Cars.Concat(g.Traffic.NearbyCars))
                    {
                        float d = Vec3.DistanceXZ(car.Vehicle.Position, siren.Vehicle.Position);
                        closest = Math.Min(closest, d);
                        if (d < 30) aside = Math.Max(aside, car.Side);
                    }
                }
            }
            Assert.Less(near, 230, "They pass the survivor");
            Assert.IsNull(g.World.CityEvents.Active, "and are gone");
            Assert.IsEmpty(g.Traffic.Sirens);
            Assert.Greater(aside, 1f, "Somebody pulled over");
            Assert.Greater(closest, 1.6f, "They drive through nobody");
            Assert.Less(g.Now - began, 200);
            // Everybody goes back to their lane.
            TestSupport.Run(g, 12);
            Assert.IsTrue(g.Traffic.Cars.All(c => Math.Abs(c.Side) < 1.31f));
        }

        [Test]
        public void AHouseOnFireIsFullOfSmokeForHours()
        {
            GameSession g = InTown();
            g.World.Zombies.Clear();
            Make(g, CityEventKind.Fire);
            CityFire fire = g.World.CityEvents.Fires.Single();
            Assert.That(Vec3.DistanceXZ(fire.At, g.Player.Position), Is.InRange(80, 330));
            TestSupport.Run(g, 8);
            Assert.IsNull(g.World.CityEvents.Active, "The event is over, the fire is not");
            Assert.IsFalse(g.InBurningHouse(g.Player.Position));
            g.Player.Position = fire.At + new Vec3(0, .5f, 0);
            Assert.IsTrue(g.InBurningHouse(g.Player.Position));
            TestSupport.Run(g, .5f);
            Assert.IsTrue(g.InSmoke);
            g.World.Clock.Advance((CityEventRules.FireHours + .1) * g.World.Clock.SecondsPerGameHour);
            g.Player.Vitals.Health = 100;
            TestSupport.Run(g, 1.5f);
            Assert.IsEmpty(g.World.CityEvents.Fires);
            Assert.IsFalse(g.InSmoke);
        }

        [Test]
        public void NothingLoudBeginsBesideABase()
        {
            GameSession g = InTown(where: Gullhaven);
            Vec3 home = g.Player.Position;
            TestSupport.Build(g.World, "storage_crate", home);
            for (int i = 0; i < 12; i++)
            {
                foreach (CityEventKind kind in new[] { CityEventKind.Gunfire, CityEventKind.Bell, CityEventKind.Scream, CityEventKind.Transformer, CityEventKind.Helicopter })
                {
                    g.World.CityEvents.Active = null;
                    g.World.Clock.Advance(.7);
                    if (!g.Creative.MakeCityEvent(kind).Ok) continue;
                    float reach = CityEventRules.Reach(kind) + (kind == CityEventKind.Helicopter ? CityEventRules.MostDrift : 0f);
                    Assert.GreaterOrEqual(Vec3.DistanceXZ(g.World.CityEvents.Active.At, home), Math.Max(reach, ThreatDirector.BaseExclusionRadius) - .5f, kind.ToString());
                }
            }
        }

        private static readonly string[] Sounds =
        {
            CityEventRules.ShotsSource, CityEventRules.BellSource, CityEventRules.SirenSource, CityEventRules.FireSource, CityEventRules.BlastSource, CityEventRules.RotorSource
        };

        /// <summary>Every noise the city makes by itself from now on.</summary>
        private static List<NoiseEvent> Hear(GameSession g)
        {
            var noises = new List<NoiseEvent>();
            g.Zombies.Noise.Emitted += n =>
            {
                if (Sounds.Contains(n.Source)) noises.Add(n);
            };
            return noises;
        }

        private static void EndEvent(GameSession g)
        {
            g.World.CityEvents.Active = null;
            g.World.CityEvents.Fires.Clear();
            g.Traffic.EndSirens();
        }

        /// <summary>Makes an event of a kind, with a base standing at <paramref name="home"/>, and follows it to its end; null where there is no place for it.</summary>
        private static CityEvent Follow(GameSession g, CityEventKind kind, Vec3 home, List<NoiseEvent> noises, Action each = null)
        {
            EndEvent(g);
            noises.Clear();
            g.World.Clock.Advance(.7);
            OpResult r = g.Creative.MakeCityEvent(kind);
            if (!r.Ok)
            {
                Assert.AreEqual("nowhere", r.Code, r.Message);
                return null;
            }
            CityEvent e = g.World.CityEvents.Active;
            while (g.World.CityEvents.Active != null)
            {
                each?.Invoke();
                TestSupport.Run(g, .5, .25);
                Assert.Less(g.Now, e.Until + 60, kind + " ends");
            }
            foreach (NoiseEvent n in noises)
                Assert.GreaterOrEqual(Vec3.DistanceXZ(n.Position, home), n.Radius - .1f, $"{n.Source} {n.Time - e.Start:0} s in, at {n.Position}");
            return e;
        }

        [Test]
        public void NothingTheCityDoesIsHeardAtTheSurvivorsBase()
        {
            GameSession g = InTown();
            Vec3 me = g.Player.Position;
            List<NoiseEvent> noises = Hear(g);

            // The helicopter with the base under the survivor: over the whole of its drifting, from one side and the other.
            Structure home = TestSupport.Build(g.World, "storage_crate", me);
            for (int i = 0; i < 3; i++)
            {
                CityEvent e = Follow(g, CityEventKind.Helicopter, me, noises);
                Assert.IsNotNull(e, "It finds a place farther off");
                Assert.Greater(noises.Count, 200, "where it is heard all the time");
                Assert.Less(Vec3.DistanceXZ(e.At, me), 285f, "and seen from the base");
            }

            // A house on fire near a base, wherever the first one would have been.
            g.World.RemoveStructure(home.Id);
            EndEvent(g);
            Vec3 burnt = Make(g, CityEventKind.Fire).At;
            home = TestSupport.Build(g.World, "storage_crate", burnt + new Vec3(18f, 0f, 0f));
            int fires = 0;
            for (int i = 0; i < 25; i++)
                if (Follow(g, CityEventKind.Fire, home.Position, noises) != null) fires += noises.Count;
            Assert.Greater(fires, 15);

            // Sirens past a base on the main road.
            g.World.RemoveStructure(home.Id);
            EndEvent(g);
            List<Vec3> road = Make(g, CityEventKind.Sirens).Road;
            Vec3 bend = road.OrderBy(p => Vec3.DistanceXZ(p, me)).First();
            home = TestSupport.Build(g.World, "storage_crate", g.World.Layout.Ground(bend.X + 7f, bend.Z + 7f));
            float nearest = float.MaxValue;
            int silent = 0;
            for (int i = 0; i < 3; i++)
            {
                float passed = float.MaxValue;
                CityEvent e = Follow(g, CityEventKind.Sirens, home.Position, noises, () => passed = Math.Min(passed, Vec3.DistanceXZ(g.Traffic.Sirens[0].Vehicle.Position, home.Position)));
                Assert.IsNotNull(e);
                Assert.Greater(noises.Count, 3, "Down the road they are heard");
                nearest = Math.Min(nearest, passed);
                if (passed < CityEventRules.Reach(CityEventKind.Sirens)) silent++;
            }
            Assert.Greater(silent, 0, $"They drive past the base ({nearest:0} m)");

            // The bell of a town with a church: beside it there is none, a little farther off it is.
            g = InTown(where: Gullhaven);
            noises = Hear(g);
            Vec3 church = Make(g, CityEventKind.Bell).At;
            home = TestSupport.Build(g.World, "storage_crate", church + new Vec3(45f, 0f, 0f));
            Assert.IsNull(Follow(g, CityEventKind.Bell, home.Position, noises));
            g.World.RemoveStructure(home.Id);
            home = TestSupport.Build(g.World, "storage_crate", church + new Vec3(CityEventRules.Reach(CityEventKind.Bell) + 2f, 0f, 0f));
            Assert.IsNotNull(Follow(g, CityEventKind.Bell, home.Position, noises));
            Assert.Greater(noises.Count, 15);
        }

        [Test]
        public void ABaseBuiltUnderTheHelicopterIsLeftAlone()
        {
            GameSession g = InTown();
            List<NoiseEvent> noises = Hear(g);
            CityEvent e = Make(g, CityEventKind.Helicopter);
            TestSupport.Run(g, 5);
            Assert.GreaterOrEqual(noises.Count, 4);
            Structure home = TestSupport.Build(g.World, "storage_crate", g.Player.Position);
            noises.Clear();
            TestSupport.Run(g, 5);
            Assert.IsEmpty(noises);
            Assert.AreSame(e, g.World.CityEvents.Active, "It goes on circling");
            g.World.RemoveStructure(home.Id);
            TestSupport.Run(g, 5);
            Assert.GreaterOrEqual(noises.Count, 4);
        }

        [Test]
        public void TheHelicopterIsOneNoiseForAsLongAsItCircles()
        {
            float most = 0f;
            for (int turn = 0; turn < 360; turn++)
            {
                var e = new CityEvent { Kind = CityEventKind.Helicopter, Salt = turn };
                for (int t = 0; t <= 360; t++) most = Math.Max(most, CityEventRules.Beneath(e, t).Magnitude);
            }
            Assert.That(most, Is.InRange(20f, CityEventRules.MostDrift - .1f));

            // The streets under it come out once, whichever way it drifts.
            GameSession g = TestSupport.NewSession();
            for (int turn = 0; turn < 360; turn += 15)
            {
                var e = new CityEvent { Kind = CityEventKind.Helicopter, At = g.Player.Position, Start = g.Now, Salt = turn };
                var draws = new HashSet<DrawingNoise>();
                for (int t = 0; t < 360; t++)
                {
                    g.EmitNoise(CityEventRules.Beneath(e, g.Now), CityEventRules.Reach(e.Kind), CityEventRules.RotorSource);
                    draws.UnionWith(g.World.Population.Noises);
                    g.World.Clock.Advance(1);
                }
                Assert.AreEqual(1, draws.Count, "turned by " + turn);
                g.World.Population.Noises.Clear();
                g.Zombies.Noise.Expire(g.Now + 10);
            }
        }

        [Test]
        public void TheSurvivorsOwnHouseNeverCatchesFire()
        {
            GameSession g = InTown();
            CityFire Burn()
            {
                EndEvent(g);
                Make(g, CityEventKind.Fire);
                return g.World.CityEvents.Fires.Single();
            }

            for (int i = 0; i < 12; i++)
            {
                g.World.Home = null;
                g.World.Safehouse = null;
                g.World.Clock.Advance(.7);
                Vec3 first = Burn().At;
                Assert.AreEqual(first, Burn().At, "The same moment picks the same house");
                g.World.Home = new StartingHome { Door = first + new Vec3(6f, 0f, 4f) };
                Vec3 second = Burn().At;
                Assert.GreaterOrEqual(Vec3.DistanceXZ(second, g.World.Home.Door), 60f, "not the house they woke up in");
                g.World.Safehouse = new Safehouse { Position = second };
                Vec3 third = Burn().At;
                Assert.GreaterOrEqual(Vec3.DistanceXZ(third, second), 60f, "nor the one they call home");
                Assert.GreaterOrEqual(Vec3.DistanceXZ(third, g.World.Home.Door), 60f);
            }
        }

        [Test]
        public void ADeadStationDoesNotAnnounceTheHelicopter()
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.WeeksLater), Northbridge);
            g.World.Settings.SurvivalDrain = 0;
            // One whose battery does not run down with the days this test skips.
            Assert.IsTrue(g.Player.Inventory.TryAdd("radio", 1));
            Assert.IsTrue(g.ToggleRadio(Enumerable.Range(0, g.Player.Inventory.SlotCount).First(n => g.Player.Inventory.GetSlot(n).ItemId == "radio")).Ok);
            var news = new List<string>();
            var warnings = new List<string>();
            g.Events.Subscribe<BulletinHeard>(b => news.Add(b.Bulletin.Text));
            g.Events.Subscribe<ThreatWarningIssued>(w => warnings.Add(w.Message));
            g.World.CityEvents.Window = long.MaxValue;
            double sweep = CityEventRules.SweepHour(g.World.Seed, true);
            OutbreakTests.At(g, sweep - 1.9);
            Assert.IsTrue(g.HearsBroadcast(), "The radio is on");
            Assert.IsFalse(g.HearsNews(), "and only hisses");
            Assert.IsTrue(g.World.CityEvents.SweepTold);
            Assert.IsFalse(news.Concat(g.World.Outbreak.Radio.Select(r => r.Text)).Any(t => t.Contains("helicopter")), string.Join(" / ", news));
            g.World.CityEvents.Active = null;
            g.World.CityEvents.Window = long.MaxValue;
            g.World.Clock.Advance(g.Outbreak.TimeOf(sweep) - g.Now + 1);
            g.World.CityEvents.Window = (long)Math.Floor(g.Now / (CityEventRules.WindowHours * g.World.Clock.SecondsPerGameHour));
            TestSupport.Run(g, 2.2f);
            Assert.AreEqual(CityEventKind.Helicopter, g.World.CityEvents.Active?.Kind);
            Assert.IsTrue(warnings.Any(w => w.Contains("helicopter")), "Its own noise still warns them");
        }

        [Test]
        public void ThePlayerIsToldWhyThereIsNoneHere()
        {
            GameSession g = InTown();
            g.World.Settings.DeveloperTools = false;
            Assert.IsFalse(g.Creative.MakeCityEvent(CityEventKind.Bell).Ok);
            g.World.Settings.DeveloperTools = true;
            Make(g, CityEventKind.Gunfire);
            OpResult twice = g.Creative.MakeCityEvent(CityEventKind.Bell);
            Assert.AreEqual("busy", twice.Code);
            GameSession none = OutbreakTests.Start(OutbreakMode.Off);
            none.Creative.EnableDeveloperTools();
            Assert.AreEqual("none", none.Creative.MakeCityEvent(CityEventKind.Bell).Code);
        }

        [Test]
        public void AnEventSavedHalfWayGoesOnTheSame()
        {
            foreach (CityEventKind kind in new[] { CityEventKind.Sirens, CityEventKind.Gunfire, CityEventKind.Helicopter, CityEventKind.Fire })
            {
                GameSession g = InTown();
                g.Threats.SpawningEnabled = false;
                g.World.Zombies.Clear();
                Make(g, kind);
                TestSupport.Run(g, 10);
                GameSession r = OutbreakTests.Reload(g);
                r.Threats.SpawningEnabled = false;
                Streets(r);
                Assert.AreEqual(g.World.CityEvents.Active?.Kind, r.World.CityEvents.Active?.Kind);
                Assert.AreEqual(Payload(g), Payload(r), kind + ": one state, one save");
                TestSupport.Run(g, 30);
                TestSupport.Run(r, 30);
                Assert.AreEqual(g.World.CityEvents.Active?.Next, r.World.CityEvents.Active?.Next, kind.ToString());
                Assert.AreEqual(g.World.CityEvents.Active?.Left, r.World.CityEvents.Active?.Left, kind.ToString());
                Assert.AreEqual(g.World.CityEvents.Fires.Count, r.World.CityEvents.Fires.Count);
                Assert.AreEqual(g.Traffic.Sirens.Count, r.Traffic.Sirens.Count);
                for (int i = 0; i < g.Traffic.Sirens.Count; i++)
                    Assert.Less(Vec3.DistanceXZ(g.Traffic.Sirens[i].Vehicle.Position, r.Traffic.Sirens[i].Vehicle.Position), 2f, "vehicle " + i);
            }
        }

        [Test]
        public void ASaveFromBeforeTheEventsLoads()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays);
            JObject save = SaveSerializer.ParseObject(SaveSerializer.Serialize(g.World, "old", 1));
            var payload = (JObject)save["payload"];
            var world = (JObject)payload["World"];
            world.Remove("CityEvents");
            Assert.IsTrue(((JObject)world["Settings"]).Remove("CityEvents"));
            save["checksum"] = SaveSerializer.Checksum(payload);
            WorldState w = SaveSerializer.Deserialize(save.ToString(), TestSupport.Content, new List<string>());
            Assert.AreEqual(CityEventRate.Normal, w.Settings.CityEvents);
            Assert.IsNull(w.CityEvents.Active);
            Assert.IsFalse(w.CityEvents.Marked);
            // Without an outbreak there is nothing at all.
            GameSession off = OutbreakTests.Start(OutbreakMode.Off);
            TestSupport.Run(off, 2);
            var plain = (JObject)SaveSerializer.ParseObject(SaveSerializer.Serialize(off.World, "off", 1))["payload"]["World"];
            Assert.IsNull(plain["CityEvents"]);
            Assert.IsFalse(off.World.TickPhases.ContainsKey("City events"));
        }

        [Test]
        public void SmokeStandsOverAPlaceFromItsFallOn_AndThinsOutInWeeks()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays);
            foreach (OutbreakTimeline.Place place in g.Outbreak.Places)
            {
                float At(double hour) => g.Outbreak.SmokeOver(place, g.Outbreak.TimeOf(hour));
                if (place.HoldsOut)
                {
                    Assert.AreEqual(0f, At(2000));
                    continue;
                }
                Assert.AreEqual(0f, At(place.FallsAt - .1));
                Assert.AreEqual(.5f, At(place.FallsAt + OutbreakTimeline.FallingHours / 2), .01f);
                Assert.AreEqual(1f, At(place.FallsAt + OutbreakTimeline.FallingHours + 10), .01f);
                float week = At(place.FallsAt + 200), month = At(place.FallsAt + 720);
                Assert.Less(week, 1f);
                Assert.Less(month, week);
                Assert.Greater(month, .2f);
            }
        }
    }
}
