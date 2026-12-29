using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Colonist morale, and the survivors met around the larger worlds.</summary>
    public sealed class MoraleTests
    {
        private const int Seed = 20261107;

        private static GameSession Base(out ColonistState c, out Structure crate)
        {
            GameSession s = TestSupport.NewSession(7070);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.1);
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            c = s.World.Colonists.Values.First();
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            return s;
        }

        private static double Hours(GameSession s, float hours) => hours * s.World.Clock.SecondsPerGameHour;

        [Test]
        public void Rules_WeighNeedsComfortsCompanyAndMemories()
        {
            var c = new ColonistState { Name = "Test" };
            c.Vitals.Hunger = 80f;
            c.Vitals.Thirst = 80f;
            c.Vitals.Warmth = 80f;
            var reasons = new List<(string Reason, float Points)>();
            var good = new MoraleCircumstances { HasBed = true, BedSheltered = true, Companions = 2, StoredFood = 20 };
            float happy = MoraleRules.Target(c, good, 0, reasons);
            Assert.AreEqual(50f + 6f + 4f + 8f + 6f + 5f, happy, 0.01f, "fed, warm, a bed under a roof, company, food in store");
            Assert.AreEqual("a bed under a roof", reasons[0].Reason, "the largest reason first");

            c.Vitals.Hunger = 20f;
            c.Vitals.Warmth = 25f;
            var poor = new MoraleCircumstances { HasBed = false, Companions = 1, StoredFood = 5 };
            float sad = MoraleRules.Target(c, poor, 0, reasons);
            Assert.AreEqual(50f - 15f - 12f - 10f + 3f, sad, 0.01f, "hungry, cold, no bed, one companion");
            MoraleRules.Remember(c, "Mara died", -10f, 0, 50, 48f);
            Assert.AreEqual(sad - 10f, MoraleRules.Target(c, poor, 10, null), 0.01f);
            Assert.AreEqual(sad, MoraleRules.Target(c, poor, 48 * 50 + 1, null), 0.01f, "memories fade");

            Assert.AreEqual(0.7f, MoraleRules.WorkFactor(0f), 1e-4f);
            Assert.AreEqual(1f, MoraleRules.WorkFactor(50f), 1e-4f);
            Assert.AreEqual(1.15f, MoraleRules.WorkFactor(100f), 1e-4f);

            // It moves a few points an hour, and a strike starts below 15 and ends above 30.
            var d = new ColonistState { Name = "Low", Morale = 22f };
            d.Vitals.Hunger = 5f;
            d.Vitals.Thirst = 5f;
            d.Vitals.Warmth = 5f;
            var bad = new MoraleCircumstances { HasBed = false, Companions = 0, StoredFood = 0 };
            Assert.AreEqual(0f, MoraleRules.Target(d, bad, 0, null), 0.01f);
            MoraleRules.Step(d, bad, 0, 50, 50, null);
            Assert.AreEqual(22f - MoraleRules.PointsPerHour, d.Morale, 0.01f, "one game hour");
            Assert.IsFalse(d.Striking);
            MoraleRules.Step(d, bad, 50, 50, 50, null);
            Assert.IsTrue(d.Striking);
            d.Morale = 29f;
            MoraleRules.Step(d, good, 100, 0, 50, null);
            Assert.IsTrue(d.Striking, "not back to work at 29");
            d.Morale = 31f;
            MoraleRules.Step(d, good, 100, 0, 50, null);
            Assert.IsFalse(d.Striking);
        }

        [Test]
        public void UnhappyColonists_StopWorking_UntilTheirLifeImproves()
        {
            GameSession s = Base(out ColonistState c, out Structure crate);
            Vec3 p = s.Player.Position;
            s.ReportPlayerTransform(new Vec3(p.X + 40, p.Y, p.Z), 0, new PlayerActivity());
            // A fright on top of hunger and thirst with nothing in store: morale sinks below the strike line.
            c.Morale = 16f;
            c.Vitals.Hunger = 20f;
            c.Vitals.Thirst = 20f;
            MoraleRules.Remember(c, "a terrible fright", -30f, s.World.Clock.ElapsedSeconds, s.World.Clock.SecondsPerGameHour, 6f);
            TestSupport.Run(s, Hours(s, 1f), 0.25);
            Assert.IsTrue(c.Striking, $"morale {c.Morale:0.0} heading for {c.MoraleTarget:0.0}");
            StringAssert.StartsWith("Refuses to work", c.Status);
            Assert.IsTrue(s.Construction.PlaceBlueprint("workbench", new Vec3(p.X + 8, p.Y, p.Z - 5), 0, new PlacementProbe(), null, out Structure bp).Ok);
            crate.Storage.TryAdd("wood", 6);
            crate.Storage.TryAdd("stone", 4);
            TestSupport.Run(s, 40, 0.1);
            Assert.IsFalse(bp.IsComplete, "a striking colonist does not build");
            // Food in store: they eat, their mood turns and they go back to work.
            crate.Storage.TryAdd("canned_food", 12);
            crate.Storage.TryAdd("water_bottle", 12);
            for (int i = 0; i < 40 && c.Striking; i++) TestSupport.Run(s, Hours(s, 0.5f), 0.25);
            Assert.IsFalse(c.Striking, $"morale {c.Morale:0.0}, heading for {c.MoraleTarget:0.0}: {string.Join(", ", c.MoraleReasons.Select(r => r.Reason + " " + r.Points))}");
            for (int i = 0; i < 60 && s.World.Clock.IsNight; i++) TestSupport.Run(s, 30, 0.25); // they sleep at night
            TestSupport.Run(s, 120, 0.1);
            Assert.IsTrue(bp.IsComplete, $"back at work ({c.Status})");
        }

        [Test]
        public void ADeath_SaddensTheOthers_ForTwoDays_AndMemoriesAreSaved()
        {
            GameSession s = Base(out ColonistState c, out Structure crate);
            ColonistState other = s.World.Colonists.Values.First(x => x.Id != c.Id);
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z + 3));
            other.Position = new Vec3(p.X + 2, p.Y, p.Z - 2);
            Assert.IsTrue(s.Recruit(other.Id).Ok);
            Assert.IsTrue(c.MoraleMemories.Any(m => m.Reason == $"{other.Name} joined" && m.Amount > 0), "a new face cheers the others");
            Assert.IsTrue(other.MoraleMemories.Any(m => m.Reason == "found a home"));
            s.Colony.DamageColonist(other.Id, 1000f, "the infected");
            Assert.AreEqual(ColonistActivity.Down, other.Activity);
            MoraleMemory grief = c.MoraleMemories.Single(m => m.Reason == $"{other.Name} died");
            Assert.AreEqual(-20f, grief.Amount);
            Assert.AreEqual(s.World.Clock.ElapsedSeconds + Hours(s, 48f), grief.Until, 1.0);

            string text = SaveSerializer.Serialize(s.World, "t", 1);
            WorldState w = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            ColonistState back = w.Colonists[c.Id];
            Assert.AreEqual(c.MoraleMemories.Count, back.MoraleMemories.Count);
            Assert.AreEqual(grief.Until, back.MoraleMemories.Single(m => m.Reason == grief.Reason).Until, 1e-6);
            Assert.AreEqual(c.Morale, back.Morale, 1e-4f);
        }

        [Test]
        public void Morale_SetsTheirPace_AtWork()
        {
            GameSession slow = Base(out ColonistState a, out Structure crateA);
            GameSession fast = Base(out ColonistState b, out Structure crateB);
            float Built(GameSession s, ColonistState c, Structure crate, float morale)
            {
                Vec3 p = s.Player.Position;
                s.ReportPlayerTransform(new Vec3(p.X + 40, p.Y, p.Z), 0, new PlayerActivity());
                Assert.IsTrue(s.Construction.PlaceBlueprint("workbench", new Vec3(p.X + 6, p.Y, p.Z - 4), 0, new PlacementProbe(), null, out Structure bp).Ok);
                crate.Storage.TryAdd("wood", 6);
                crate.Storage.TryAdd("stone", 4);
                crate.Storage.TryAdd("canned_food", 20);
                double t = 0;
                while (!bp.IsComplete && t < 120)
                {
                    c.Morale = morale; // held for the comparison
                    s.Update(0.1);
                    t += 0.1;
                }
                Assert.IsTrue(bp.IsComplete);
                return (float)t;
            }
            float low = Built(slow, a, crateA, 20f), high = Built(fast, b, crateB, 95f);
            Assert.Less(high, low, $"a cheerful colonist builds faster ({high:0.0} s against {low:0.0} s)");
        }

        [Test]
        public void AMiserableColonist_WarnsThenLeaves_AndCanBeTalkedRound()
        {
            GameSession s = Base(out ColonistState c, out Structure crate);
            Vec3 p = s.Player.Position;
            s.ReportPlayerTransform(new Vec3(p.X + 200, p.Y, p.Z), 0, new PlayerActivity());
            var warnings = new List<string>();
            s.Events.Subscribe<Afterfall.Domain.Events.Notification>(n => warnings.Add(n.Message));
            Structure bed = s.World.Structures[c.HomeBed];
            // Something awful keeps them on strike.
            c.Morale = 5f;
            MoraleRules.Remember(c, "a terrible fright", -80f, s.World.Clock.ElapsedSeconds, s.World.Clock.SecondsPerGameHour, 72f);
            crate.Storage.TryAdd("canned_food", 20);
            crate.Storage.TryAdd("water_bottle", 20);
            c.MiserableHours = MoraleRules.LeaveWarnHours - 0.5f;
            TestSupport.Run(s, Hours(s, 1f), 0.25);
            Assert.IsTrue(c.Striking);
            Assert.IsTrue(warnings.Any(w => w.Contains("I'm leaving")), "a warning halfway");
            Assert.IsTrue(c.Recruited && !c.Leaving);

            // Short steps: once gone, they are out of sight within half a minute.
            for (int i = 0; i < 2000 && !c.Leaving; i++) TestSupport.Run(s, 2, 0.25);
            Assert.IsTrue(c.Leaving, $"after {MoraleRules.LeaveAfterHours} hours on strike they go ({c.MiserableHours:0.0} h)");
            Assert.IsFalse(c.HomeBed.IsValid);
            Assert.AreSame(bed, s.Colony.FreeBed(), "their bed is free again");

            // Saved halfway out.
            string text = SaveSerializer.Serialize(s.World, "t", 1);
            ColonistState half = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>()).Colonists[c.Id];
            Assert.IsTrue(half.Leaving && half.Anchored);
            Assert.AreEqual(c.Anchor.X, half.Anchor.X, 1e-3f);

            for (int i = 0; i < 400 && c.Recruited; i++) TestSupport.Run(s, 1, 0.1);
            Assert.IsFalse(c.Recruited, "out of sight of the settlement they are a survivor again");
            Assert.Greater(Vec3.DistanceXZ(c.Position, bed.Position), ColonySystem.LeaveDistance - 5f);
            StringAssert.Contains("another try", c.Story);

            // Talked round: a free bed is enough.
            s.ReportPlayerTransform(c.Position + new Vec3(1f, 0f, 0f), 0, new PlayerActivity());
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            Assert.IsTrue(c.Recruited && !c.Leaving && c.MiserableHours == 0f);
            Assert.AreEqual(bed.Id, c.HomeBed);

            // What a leaving colonist carries is left behind where they stood.
            Assert.IsTrue(c.Carry.TryAdd("wood", 3));
            s.Colony.Leave(c);
            Assert.IsTrue(c.Leaving);
            Assert.AreEqual(0, c.Carry.Count("wood"));
            Assert.IsTrue(s.World.Drops.Values.Any(d => d.Label.Contains(c.Name) && d.Contents.Count("wood") == 3), "what they carried is left behind");
        }

        [Test]
        public void Survivors_GoAboutTheirDay_AroundTheirHideout()
        {
            GameSession s = TestSupport.NewSession(7070);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            ColonistState c = s.World.Colonists.Values.First(x => !x.Recruited);
            Vec3 hideout = c.Position;
            Vec3 p = c.Position;
            // Morning, the survivor 30 m away.
            while (s.World.Clock.IsNight || s.World.Clock.Hours24 > 12.0) s.World.Clock.Advance(600);
            s.ReportPlayerTransform(new Vec3(p.X + 30, p.Y, p.Z), 0, new PlayerActivity());
            float furthest = 0f;
            var doing = new HashSet<string>();
            for (int i = 0; i < 400; i++)
            {
                TestSupport.Run(s, 2, 0.25);
                furthest = System.Math.Max(furthest, Vec3.DistanceXZ(c.Position, hideout));
                doing.Add(c.Status);
            }
            Assert.IsTrue(c.Anchored);
            Assert.AreEqual(hideout.X, c.Anchor.X, 1e-3f, "their hideout is where they were found");
            Assert.Greater(furthest, 1.5f, "they move about");
            Assert.LessOrEqual(furthest, ColonySystem.RoutineRadius + 1f, "but stay near their hideout");
            Assert.Greater(doing.Count, 2, string.Join(", ", doing));

            // Night: back at the hideout.
            while (!s.World.Clock.IsNight) s.World.Clock.Advance(300);
            TestSupport.Run(s, 30, 0.25);
            Assert.Less(Vec3.DistanceXZ(c.Position, hideout), 1.2f);
            Assert.AreEqual("Holed up for the night", c.Status);

            // Someone comes to talk: they stop.
            s.ReportPlayerTransform(c.Position + new Vec3(2f, 0f, 0f), 0, new PlayerActivity());
            TestSupport.Run(s, 1, 0.25);
            Assert.AreEqual("Talking to you", c.Status);

            // Far from the survivor they wait where they are.
            while (s.World.Clock.IsNight) s.World.Clock.Advance(300);
            s.ReportPlayerTransform(new Vec3(p.X + 400, p.Y, p.Z), 0, new PlayerActivity());
            Vec3 at = c.Position;
            TestSupport.Run(s, 200, 0.25);
            Assert.AreEqual(at.X, c.Position.X, 1e-4f);
            Assert.AreEqual(at.Z, c.Position.Z, 1e-4f);
        }

        [Test]
        public void SurvivorsWithTheInfectedNear_RunHomeAndHide_AndAreSeenToBeAfraid()
        {
            GameSession s = TestSupport.NewSession(7070);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            ColonistState c = s.World.Colonists.Values.First(x => !x.Recruited);
            Vec3 hideout = c.Position;
            while (s.World.Clock.IsNight || s.World.Clock.Hours24 > 12.0) s.World.Clock.Advance(600);
            s.ReportPlayerTransform(hideout + new Vec3(30f, 0f, 0f), 0, new PlayerActivity());
            TestSupport.Run(s, 1, 0.25);
            Assert.IsTrue(c.Anchored);
            Assert.IsFalse(ColonySystem.IsAfraid(c));

            c.Position = hideout + new Vec3(0f, 0f, 9f);
            ZombieState z = s.Zombies.Spawn(hideout + new Vec3(0f, 0f, 24f), "wanderer", new DeterministicRandom(1));
            int ran = 0, hid = 0;
            for (int i = 0; i < 60; i++)
            {
                // It has heard something and stays where it is.
                z.Position = hideout + new Vec3(0f, 0f, 18f);
                z.Mode = ZombieMode.Investigate;
                TestSupport.Run(s, 0.25, 0.25);
                Assert.IsTrue(ColonySystem.IsAfraid(c), c.Status);
                if (ColonySystem.IsFleeing(c)) ran++;
                else hid++;
            }
            Assert.Greater(ran, 3, "They run back");
            Assert.Greater(hid, 10, "and hide there");
            Assert.Less(Vec3.DistanceXZ(c.Position, hideout), 1.2f);

            s.World.Zombies.Remove(z.Id);
            TestSupport.Run(s, 1, 0.25);
            Assert.IsFalse(ColonySystem.IsAfraid(c), c.Status);
        }

        [Test]
        public void SomeSurvivors_AskForSomethingFirst()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 2;
            GameSession s = NewGameFactory.Create(TestSupport.Content, Seed, settings);
            ColonistState c = s.World.Colonists.Values.FirstOrDefault(x => x.WantsItem.Length > 0);
            Assert.IsNotNull(c, "at least one of the region's survivors asks for something");
            s.World.Player.Position = c.Position + new Vec3(1f, 0f, 0f);
            TestSupport.Build(s.World, "bed", c.Position + new Vec3(3f, 0f, 0f));
            int have = s.Player.Inventory.Count(c.WantsItem);
            if (have > 0) s.Player.Inventory.TryRemove(c.WantsItem, have);
            OpResult no = s.Recruit(c.Id);
            Assert.AreEqual("wants", no.Code);
            StringAssert.Contains(c.Story, no.Message);
            Assert.IsTrue(s.Player.Inventory.TryAdd(c.WantsItem, c.WantsCount + 1));
            string item = c.WantsItem;
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            Assert.IsTrue(c.Recruited);
            Assert.AreEqual(1, s.Player.Inventory.Count(item), "they took what they asked for");
        }

        [Test]
        public void Region_HasSevenSurvivors_OnOpenGround_EachOnce()
        {
            WorldLayout l = WorldGenerator.Generate(Seed, 2);
            Assert.AreEqual(7, l.Survivors.Count, "the valley's two and five around the region");
            Assert.AreEqual(l.Survivors.Count, l.Survivors.Select(x => x.Name).Distinct().Count(), "different people");
            // (Mara and Eli hide inside the farmhouse and the workshop; the others stand outside.)
            foreach (SurvivorSeed sv in l.Survivors.Where(x => x.Key.Length > 0))
            {
                Assert.IsFalse(l.IsWater(sv.Position.X, sv.Position.Z), sv.Name);
                foreach (PropPlacement p in l.Props)
                {
                    Vec3 local = WorldGenerator.Rotate(new Vec3(sv.Position.X - p.Position.X, 0, sv.Position.Z - p.Position.Z), -p.Yaw);
                    Assert.IsFalse(System.Math.Abs(local.X) < p.Size.X * 0.5f && System.Math.Abs(local.Z) < p.Size.Z * 0.5f, $"{sv.Name} stands in a {p.Kind}");
                }
                Assert.IsNotEmpty(sv.Story);
            }

            // A save from before they existed gets them once, on load.
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 2;
            GameSession s = NewGameFactory.Create(TestSupport.Content, Seed, settings);
            Assert.AreEqual(7, s.World.Colonists.Count);
            foreach (ColonistState c in s.World.Colonists.Values.Where(x => x.SeedKey.Length > 0).ToList()) s.World.Colonists.Remove(c.Id);
            WorldState old = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "t", 1), TestSupport.Content, new List<string>());
            Assert.AreEqual(2, old.Colonists.Count);
            Assert.AreEqual(5, WorldSeeding.EnsureSurvivors(old, TestSupport.Content));
            Assert.AreEqual(0, WorldSeeding.EnsureSurvivors(old, TestSupport.Content), "once");
            Assert.AreEqual(7, old.Colonists.Count);
        }

        [Test]
        public void Basin_TownsVillagesAndSomeStations_HaveSurvivors()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            GameSession s = NewGameFactory.Create(TestSupport.Content, Seed, settings);
            WorldLayout l = s.World.Layout;
            PoiInfo town = l.Pois.First(p => p.Id == "kingsmoor");
            ChunkContent c = l.EnsureChunk(WorldLayout.ChunkOf(town.Center.X), WorldLayout.ChunkOf(town.Center.Z));
            SurvivorSeed seed = c.Survivors.Single(x => x.Key == "survivor:kingsmoor");
            Assert.AreEqual("survivor:kingsmoor", seed.Key);
            Assert.Less(Vec3.DistanceXZ(seed.Position, town.Center), 30f, "on the square");
            Assert.IsFalse(s.World.Colonists.Values.Any(x => x.SeedKey == seed.Key), "not met until the town is reached");
            s.World.Player.Position = l.Ground(town.Center.X + 20f, town.Center.Z);
            s.Streaming.Warm(s.World.Player.Position);
            Assert.AreEqual(1, s.World.Colonists.Values.Count(x => x.SeedKey == seed.Key), "made when the chunk is seeded");
            s.Streaming.Warm(s.World.Player.Position);
            Assert.AreEqual(1, s.World.Colonists.Values.Count(x => x.SeedKey == seed.Key), "once");
            // Stations in the city: about one in three has someone in its ticket hall.
            var basin = (BasinWorld)l.Chunks;
            int stations = 0, people = 0;
            foreach ((Vec3 centre, string name) in basin.Stations)
            {
                ChunkContent sc = l.EnsureChunk(WorldLayout.ChunkOf(centre.X), WorldLayout.ChunkOf(centre.Z));
                stations++;
                people += sc.Survivors.Count(x => x.Key.StartsWith("survivor:station:", System.StringComparison.Ordinal));
            }
            TestContext.WriteLine($"{people} survivors in {stations} stations");
            Assert.Greater(people, 2);
            Assert.Less(people, stations);
        }
    }
}
