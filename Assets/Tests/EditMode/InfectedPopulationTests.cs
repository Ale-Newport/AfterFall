using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>How many infected there are, where they step out, and that whoever is killed stays dead.</summary>
    public sealed class InfectedPopulationTests
    {
        private const float X = 1360f, Z = 6970f;

        internal static GameSession Coast(int seed = 20261107)
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            return NewGameFactory.Create(TestSupport.Content, seed, settings);
        }

        internal static GameSession Region(int seed = 99)
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 2;
            return NewGameFactory.Create(TestSupport.Content, seed, settings);
        }

        /// <summary>The survivor on a Northbridge avenue on the fourth day, with everything around made.</summary>
        internal static GameSession Downtown(double hours = 74.0, int seed = 20261107)
        {
            GameSession s = Coast(seed);
            Move(s, X, Z);
            At(s, hours);
            return s;
        }

        internal static void Move(GameSession s, float x, float z)
        {
            s.Streaming.Warm(s.World.Layout.Ground(x, z));
            s.Player.Position = s.World.Layout.Ground(x, z);
        }

        /// <summary>Puts the clock at a number of game hours since the world began (74 is 9 in the morning).</summary>
        internal static void At(GameSession s, double hours)
        {
            double ahead = hours * s.World.Clock.SecondsPerGameHour - s.World.Clock.ElapsedSeconds;
            if (ahead > 0) s.World.Clock.Advance(ahead);
        }

        /// <summary>Runs without letting the survivor or anything else die of hunger or be moved.</summary>
        internal static void Run(GameSession s, double seconds, double step = 0.1, Action each = null)
        {
            for (double t = 0; t < seconds; t += step)
            {
                s.Player.Vitals.Hunger = s.Player.Vitals.Thirst = 100f;
                s.Player.Vitals.Health = 100f;
                s.Update(step);
                each?.Invoke();
            }
        }

        internal static GameSession Reload(GameSession s, Action<JObject> edit = null)
        {
            string text = SaveSerializer.Serialize(s.World, "test", 0);
            if (edit != null)
            {
                JObject o = JObject.Parse(text);
                edit(o);
                o["checksum"] = SaveSerializer.Checksum(SaveSerializer.ParseObject(o["payload"].ToString(Newtonsoft.Json.Formatting.None)));
                text = o.ToString(Newtonsoft.Json.Formatting.None);
            }
            return new GameSession(TestSupport.Content, SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>()));
        }

        private static List<long> Around(Vec3 p, float range)
        {
            var keys = new List<long>();
            for (int z = InfectedLand.Of(p.Z - range); z <= InfectedLand.Of(p.Z + range); z++)
                for (int x = InfectedLand.Of(p.X - range); x <= InfectedLand.Of(p.X + range); x++) keys.Add(InfectedLand.Key(x, z));
            return keys;
        }

        /// <summary>Everyone counted: what has changed in the land, the bodies, and the groups on the move.</summary>
        private static int Everyone(GameSession s) =>
            s.World.Population.Cells.Values.Sum(c => c.Change) + s.World.Zombies.Values.Count(z => !z.IsDead) + s.World.Population.Groups.Sum(g => g.Count);

        private static void KillAll(GameSession s)
        {
            foreach (ZombieState z in s.World.Zombies.Values.Where(z => !z.IsDead).ToList()) s.Zombies.Damage(z.Id, 9999f, z.Position);
        }

        [Test]
        public void TheSquaresHoldTheSame_WhateverOrderTheyAreAskedIn_AndWithoutMakingGround()
        {
            GameSession a = Coast(), b = Coast();
            int made = a.World.Layout.GeneratedChunkCount;
            List<long> keys = Around(new Vec3(X, 0f, Z), 900f);
            List<int> forward = keys.Select(k => a.Population.Land.Holds(k, 1f)).ToList();
            keys.Reverse();
            List<int> backward = keys.Select(k => b.Population.Land.Holds(k, 1f)).ToList();
            backward.Reverse();
            CollectionAssert.AreEqual(forward, backward);
            Assert.AreEqual(made, a.World.Layout.GeneratedChunkCount, "Counting infected makes no ground");
            Assert.Greater(forward.Sum(), 300, "Downtown is full of them");
            foreach (long k in keys)
                for (float share = 0f; share < 1f; share += 0.1f)
                    Assert.LessOrEqual(b.Population.Land.Holds(k, share), b.Population.Land.Holds(k, share + 0.1f), "More of a share never means fewer infected");
        }

        [Test]
        public void SquareKeys_GoBackAndForth()
        {
            foreach (int x in new[] { -3, -1, 0, 7, 1023 })
                foreach (int z in new[] { -5, -1, 0, 12, 1000 })
                {
                    InfectedLand.FromKey(InfectedLand.Key(x, z), out int bx, out int bz);
                    Assert.AreEqual((x, z), (bx, bz));
                }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EveryWorld_StartsQuiet(int version)
        {
            GameSession s = version == 1 ? TestSupport.NewSession() : version == 2 ? Region() : Coast();
            Vec3 start = s.Player.Position;
            foreach (ZombieState z in s.World.Zombies.Values) Assert.GreaterOrEqual(Vec3.DistanceXZ(z.Position, start), InfectedLand.QuietStart, "Nobody stands near the start");
            foreach (long k in Around(start, 90f))
            {
                Vec3 c = InfectedLand.Centre(k);
                if (Vec3.DistanceXZ(c, start) < 90f) Assert.AreEqual(0, s.Population.Hidden(k), "Nor is anyone hidden there");
            }
            var born = new List<Vec3>();
            s.Events.Subscribe<ZombieSpawned>(e => born.Add(s.World.Zombies[e.ZombieId].Position));
            Run(s, 240);
            Assert.IsTrue(born.TrueForAll(p => Vec3.DistanceXZ(p, start) >= InfectedLand.QuietStart * 0.9f), "and nobody steps out there on the first day");
            Assert.Less(s.Zombies.AliveCount, 30, "The first hours are gentle");
            Assert.IsEmpty(s.World.Population.Groups.Where(g => g.Kind == InfectedGroupKind.Horde), "and have no hordes");
        }

        [Test]
        public void TheFirstDays_FillUpSlowly()
        {
            Assert.AreEqual(0.2f, InfectedPopulation.FirstDays(7.2), 1e-4f);
            Assert.AreEqual(0.6f, InfectedPopulation.FirstDays(36), 1e-4f);
            Assert.AreEqual(1f, InfectedPopulation.FirstDays(400), 1e-4f);
        }

        [Test]
        public void TheyStepOut_FarEnough_OutOfSight_AwayFromTheBase_OnOpenGround()
        {
            GameSession s = Downtown(70.5); // half past five in the morning, still dark
            Vec3 home = s.World.Layout.Ground(X + 6f, Z + 4f);
            TestSupport.Build(s.World, "storage_crate", home);
            Vec3 far = s.World.Layout.Ground(X - 70f, Z);
            TestSupport.Build(s.World, "storage_crate", far);
            int born = 0;
            s.Events.Subscribe<ZombieSpawned>(e =>
            {
                Vec3 p = s.World.Zombies[e.ZombieId].Position;
                born++;
                float d = Vec3.Distance(p, s.Player.Position);
                Assert.GreaterOrEqual(d, ThreatDirector.MinSpawnDistance - 0.01f);
                Assert.IsTrue(d > InfectedPopulation.DrawnDistance || !s.Threats.InFrontOfSurvivor(p), $"In front of the survivor at {d:0} m");
                Assert.GreaterOrEqual(Vec3.DistanceXZ(p, home), ThreatDirector.BaseExclusionRadius);
                Assert.GreaterOrEqual(Vec3.DistanceXZ(p, far), ThreatDirector.BaseExclusionRadius);
                Assert.IsFalse(s.World.Layout.IsWater(p.X, p.Z), "in the water");
                Assert.AreEqual(BuildingFootprints.Outside, s.Buildings.At(s.World.Layout, p), "inside a wall");
            });
            float turn = 0f;
            Run(s, 120, 0.1, () => s.Player.Yaw = turn += 0.7f);
            Assert.Greater(born, 25, "A city street at night has plenty about");
        }

        [Test]
        public void TheCameraDecides_WhatIsInSight()
        {
            GameSession s = Downtown(70.5);
            s.Threats.InView = p => true;
            var near = new List<float>();
            s.Events.Subscribe<ZombieSpawned>(e => near.Add(Vec3.Distance(s.World.Zombies[e.ZombieId].Position, s.Player.Position)));
            Run(s, 20);
            Assert.IsNotEmpty(near);
            Assert.IsTrue(near.TrueForAll(d => d > InfectedPopulation.DrawnDistance), "All of the street in sight: they only come into the world beyond the farthest one drawn");
        }

        [Test]
        public void WhoeverIsKilled_StaysDead_AcrossSavesAndTravel()
        {
            GameSession s = Downtown();
            s.World.Settings.InfectedRespawn = InfectedReturn.Off;
            Run(s, 60);
            List<long> streets = Around(s.Player.Position, 120f);
            int before = streets.Sum(s.Population.Total), killed = 0;
            for (int i = 0; i < 40 && streets.Sum(s.Population.Total) > 0; i++)
            {
                killed += s.Zombies.AliveCount;
                KillAll(s);
                s.World.Clock.Advance(1);
                Run(s, 10);
            }
            Assert.Greater(killed, 40);
            int left = streets.Sum(s.Population.Total);
            Assert.Less(left, before / 4, $"{before} before, {killed} killed, {left} left");

            GameSession back = Reload(s);
            Assert.AreEqual(left, streets.Sum(back.Population.Total), "Loading brings nobody back");
            Vec3 there = back.Player.Position;
            // A crowd that was already on its way through the city may arrive meanwhile; it is counted among the living throughout.
            int everyone = Everyone(back), onTheWay = back.World.Population.Groups.Sum(g => g.Count);
            Move(back, X + 900f, Z);
            Run(back, 30);
            Move(back, there.X, there.Z);
            Run(back, 30);
            Assert.LessOrEqual(Everyone(back), everyone + 4, "nor does going away for a minute");
            Assert.LessOrEqual(streets.Sum(back.Population.Total), left + onTheWay + 4, "nor do they stand in these streets again");
        }

        [Test]
        public void NobodyAppearsOrVanishes_BetweenTheLandTheBodiesAndTheGroups()
        {
            GameSession s = Downtown(96.0);
            s.World.Settings.InfectedRespawn = InfectedReturn.Off;
            s.World.Settings.Infection = InfectionMode.Off; // the survivor, caught by so many, does not become one of them
            Run(s, 5);
            int everyone = Everyone(s);
            for (int leg = 0; leg < 6; leg++)
            {
                s.EmitNoise(s.Player.Position, 90f, "device");
                Assert.IsNotNull(s.Population);
                Run(s, 90);
                Move(s, X + leg * 130f, Z + (leg % 2) * 200f);
                Assert.AreEqual(everyone, Everyone(s), $"after leg {leg}: only the dead leave the count");
            }
        }

        [Test]
        public void SwitchedOff_NothingChanges()
        {
            GameSession s = Downtown();
            Run(s, 10);
            s.Threats.SpawningEnabled = false;
            s.World.Zombies.Clear();
            string cells = Snapshot(s);
            for (int i = 0; i < 4; i++)
            {
                s.EmitNoise(s.Player.Position, 90f, "device");
                Run(s, 60);
            }
            Assert.AreEqual(0, s.World.Zombies.Count);
            Assert.AreEqual(cells, Snapshot(s));
        }

        private static string Snapshot(GameSession s) =>
            string.Join(";", s.World.Population.Cells.OrderBy(c => c.Key).Select(c => c.Key + ":" + c.Value.Change)) + "|" + s.World.Population.Groups.Count + "|" + s.World.Population.Rng.State;

        [Test]
        public void AFallingDistrict_OnlyEverAddsToWhatIsThere()
        {
            GameSession s = Downtown();
            s.World.Settings.InfectedRespawn = InfectedReturn.Off;
            float fallen = 0f;
            s.Population.Intensity = _ => fallen;
            s.World.Zombies.Clear();
            Run(s, 20);
            Assert.AreEqual(0, s.World.Zombies.Count, "Nobody in a district that still stands");
            fallen = 0.5f;
            Run(s, 60);
            Assert.Greater(s.Zombies.AliveCount, 5);
            long square = Around(s.Player.Position, 100f).OrderByDescending(s.Population.Total).First();
            while (s.Population.Total(square) > 0)
            {
                KillAll(s);
                Run(s, 5);
            }
            fallen = 1f;
            float share = s.World.Settings.EnemyDensity;
            Assert.AreEqual(s.Population.Land.Holds(square, share) - s.Population.Land.Holds(square, share * 0.5f), s.Population.Total(square), 1, "Only the newcomers: the dead do not get up");
        }

        [Test]
        public void AnOldSave_StartsFromWhatTheLandHolds()
        {
            GameSession s = Downtown();
            Run(s, 30);
            Assert.IsNotNull(JObject.Parse(SaveSerializer.Serialize(s.World, "x", 0)).SelectToken("..Population.Cells"));
            GameSession old = Reload(s, o =>
            {
                foreach (JProperty p in o.Descendants().OfType<JProperty>().Where(p => p.Name == "Population" || p.Name == "InfectedRespawn" ||
                    p.Name == "Lag" || p.Name == "MoansAt").ToList()) p.Remove();
            });
            Assert.AreEqual(InfectedReturn.Slow, old.World.Settings.InfectedRespawn);
            Assert.IsEmpty(old.World.Population.Cells);
            int bodies = old.Zombies.AliveCount;
            Assert.Greater(bodies, 0);
            List<long> streets = Around(old.Player.Position, 400f);
            int land = streets.Sum(k => old.Population.Land.Holds(k, old.Population.ShareAt(InfectedLand.Centre(k))));
            old.Scheduler.Advance(0.5);
            Assert.AreEqual(land, streets.Sum(old.Population.Total), bodies * 0.2 + 1, "The bodies in the save come out of the squares they stand in");
        }

        [Test]
        public void SavesAreTheSame_AndALoadedGameGoesOnLikeTheOther()
        {
            GameSession a = TestSupport.NewSession(4711);
            At(a, 80);
            Run(a, 30);
            a.EmitNoise(a.Player.Position, 90f, "device");
            Run(a, 7.3);
            string first = SaveSerializer.Serialize(a.World, "x", 0);
            Assert.AreEqual(Body(first), Body(SaveSerializer.Serialize(a.World, "x", 0)), "Two saves of one state are the same");
            GameSession b = Reload(a);
            Assert.AreEqual(Body(first), Body(SaveSerializer.Serialize(b.World, "x", 0)), "Nothing is lost on the way");
            Run(a, 400);
            Run(b, 400);
            Assert.AreEqual(Infected(a), Infected(b), "and the loaded game goes on exactly like the other");
        }

        /// <summary>The world alone, without the time of saving.</summary>
        private static string Body(string save) => JObject.Parse(save)["payload"]["World"].ToString();

        private static string Infected(GameSession s)
        {
            JToken world = JObject.Parse(SaveSerializer.Serialize(s.World, "x", 0)).SelectToken("payload.World");
            return world["Zombies"] + "\n" + world["Population"];
        }

        [TestCase(InfectedReturn.Off, 0f)]
        [TestCase(InfectedReturn.Slow, 0.05f)]
        [TestCase(InfectedReturn.Normal, 0.25f)]
        public void NewcomersReturn_AsTheSettingSays(InfectedReturn setting, float perDay)
        {
            InfectedPopulation.Returning(setting, out _, out float rate);
            Assert.AreEqual(perDay, rate);
            GameSession s = Region();
            s.World.Settings.InfectedRespawn = setting;
            At(s, 80);
            Run(s, 2);
            // A town two kilometres from anywhere the survivor is, cleared long ago: every square around it too, so nobody drifts in.
            Vec3 player = s.Player.Position;
            var cleared = new List<long>();
            for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++)
                {
                    long k = InfectedLand.Key(x, z);
                    int holds = s.Population.Hidden(k);
                    if (holds == 0 || Vec3.DistanceXZ(InfectedLand.Centre(k), player) < 300f) continue;
                    s.World.Population.Cells[k] = new InfectedCell { Change = -holds, SeenHour = 0f };
                    cleared.Add(k);
                }
            int missing = -cleared.Sum(k => s.World.Population.Cells[k].Change);
            Assert.Greater(missing, 60);
            Assert.AreEqual(0, cleared.Sum(s.Population.Hidden));
            // Ten more days, an hour at a time.
            for (int hour = 0; hour < 240; hour++)
            {
                s.World.Clock.Advance(s.World.Clock.SecondsPerGameHour);
                // No horde takes anyone out of these streets: only who comes back is counted.
                s.World.Population.NextHordeAt = double.MaxValue;
                s.Population.Tick(0.5);
                Assert.IsEmpty(s.World.Population.Groups);
            }
            int back = cleared.Sum(s.Population.Hidden);
            if (setting == InfectedReturn.Off) Assert.Less(back, missing * 0.1f, "Only the few who wander over from streets nobody cleared");
            else if (setting == InfectedReturn.Slow) Assert.That(back / (float)missing, Is.InRange(0.2f, 0.6f));
            else Assert.Greater(back, missing * 0.75f);
        }

        [Test]
        public void ThereAreNeverMoreBodiesThanTheCap_AndTheNearestCount()
        {
            GameSession s = Downtown(70.5);
            s.Population.ActiveCap = 40;
            int most = 0;
            Run(s, 90, 0.1, () => most = Math.Max(most, s.Zombies.AliveCount));
            Assert.That(most, Is.InRange(35, 40));
            Assert.AreEqual(40, s.Threats.TargetPopulation);
        }

        [Test]
        public void ANoiseBeforeAnythingHasTicked_IsInTheSave()
        {
            GameSession s = Downtown(70.5);
            Assert.IsFalse(s.World.Population.Adopted);
            s.EmitNoise(s.Player.Position, 90f, "device");
            Assert.IsNotEmpty(s.World.Population.Groups);
            GameSession loaded = Reload(s);
            Assert.AreEqual(s.World.Population.Groups.Sum(g => g.Count), loaded.World.Population.Groups.Sum(g => g.Count));
            Assert.AreEqual(Everyone(s), Everyone(loaded));
            Assert.AreEqual(s.World.Population.Rng.State, loaded.World.Population.Rng.State);
        }

        [Test]
        public void RemovingAllInfected_EmptiesTheStreetsToo()
        {
            GameSession s = Downtown(70.5);
            Run(s, 20);
            Assert.Greater(s.Zombies.AliveCount, 0);
            Assert.IsFalse(s.Creative.RemoveAllInfected().Ok, "Not in a survival game");
            s.World.Settings.DeveloperTools = true;
            Assert.IsTrue(s.Creative.RemoveAllInfected().Ok);
            Run(s, 60);
            Assert.AreEqual(0, s.Zombies.AliveCount, "Nobody else steps out");
        }

        [Test]
        public void ALowerCap_SendsThoseNobodySeesBack()
        {
            GameSession s = Downtown(70.5);
            Run(s, 60);
            int before = s.Zombies.AliveCount, everyone = Everyone(s);
            Assert.Greater(before, 45);
            s.Population.ActiveCap = 20;
            var gone = new List<float>();
            for (int i = 0; i < 20; i++)
            {
                Dictionary<EntityId, Vec3> were = s.World.Zombies.ToDictionary(z => z.Key, z => z.Value.Position);
                s.Population.Tick(0.5);
                foreach (KeyValuePair<EntityId, Vec3> z in were)
                {
                    if (s.World.Zombies.ContainsKey(z.Key)) continue;
                    gone.Add(Vec3.DistanceXZ(z.Value, s.Player.Position));
                    Assert.IsFalse(s.Threats.IsInView(z.Value), "Nobody vanishes in sight");
                }
            }
            Assert.Greater(gone.Count, 5);
            Assert.GreaterOrEqual(gone.Min(), 70f, "or right beside the survivor");
            Assert.AreEqual(everyone, Everyone(s), "They are still in the streets");
        }

        [Test]
        public void ADayDowntown_IsFair()
        {
            // The survivor walks a loop through the city for a whole day and night, past a base, with the odd gunshot.
            GameSession s = Downtown(72.0);
            Vec3 home = s.World.Layout.Ground(X, Z);
            TestSupport.Build(s.World, "storage_crate", home);
            Structure generator = TestSupport.Build(s.World, "generator", s.World.Layout.Ground(X + 3f, Z));
            var crowds = new List<double>();
            var unfair = new Dictionary<EntityId, string>();
            int born = 0, warned = 0;
            double now() => s.World.Clock.ElapsedSeconds;
            s.Events.Subscribe<ThreatWarningIssued>(e =>
            {
                warned++;
                crowds.Add(now());
            });
            s.Events.Subscribe<ZombieSpawned>(e =>
            {
                born++;
                Vec3 p = s.World.Zombies[e.ZombieId].Position;
                float d = Vec3.Distance(p, s.Player.Position);
                if (!s.Threats.IsValidSpawn(p, ThreatDirector.MinSpawnDistance) && d <= ThreatDirector.MaxSpawnDistance) unfair[e.ZombieId] = $"Unfair at {d:0} m";
                if (d <= InfectedPopulation.DrawnDistance && s.Threats.IsInView(p)) unfair[e.ZombieId] = $"In sight at {d:0} m";
            });
            double angle = 0;
            int step = 0;
            Run(s, s.World.Clock.DayLengthSeconds, 0.1, () =>
            {
                // 1.6 m/s around a circle of 150 m through the base.
                angle += 0.16 / 150.0;
                float x = X - 150f + 150f * (float)Math.Cos(angle), z = Z + 150f * (float)Math.Sin(angle);
                s.Player.Yaw = (float)(-angle * 180.0 / Math.PI);
                Vec3 at = s.World.Layout.Ground(x, z);
                if (step % 50 == 0) s.Streaming.Warm(at);
                s.Player.Position = at;
                if (++step % 9000 == 0) s.EmitNoise(at, 60f, "gunshot");
                if (step == 12000) generator.Generator.Fuel.AddUpTo("fuel_can", 5);
                Assert.LessOrEqual(s.Zombies.AliveCount, s.Population.ActiveCap + 1);
                // Whoever wears a named or street person's face was killed in the street and got up there: they came from nowhere else.
                foreach (KeyValuePair<EntityId, string> u in unfair)
                    if (s.World.Zombies.TryGetValue(u.Key, out ZombieState z2) && string.IsNullOrEmpty(z2.Look)) Assert.Fail(u.Value);
                unfair.Clear();
            });
            Assert.Greater(born, 60);
            Assert.Greater(warned, 1);
        }
    }
}
