using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The first hours: what lies about on the coast, the starting house, taking furniture apart, breaking in, alarms and planks.</summary>
    public class ScavengingTests
    {
        private const int Seed = 20261107;

        private static GameSession Coast(Action<GameSettings> change = null)
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            change?.Invoke(settings);
            return NewGameFactory.Create(TestSupport.Content, Seed, settings);
        }

        private static GameSession Bare(int seed = 5)
        {
            WorldState w = TestSupport.BareWorld(seed);
            w.Layout = WorldGenerator.Generate(seed, 1, 0);
            w.Player.Position = w.Layout.PlayerSpawn;
            return new GameSession(TestSupport.Content, w);
        }

        private static WorldState Reload(WorldState w)
        {
            var warnings = new List<string>();
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "scavenging", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            Assert.IsEmpty(SaveValidator.Validate(loaded));
            return loaded;
        }

        private static OpResult Keep(Func<OpResult> step, GameSession g, int most = 100)
        {
            OpResult r = OpResult.Fail("none", "");
            for (int i = 0; i < most; i++)
            {
                r = step();
                if (!r.Ok || r.Message.Length > 0) return r;
                g.World.Clock.Advance(0.2);
                g.Player.Vitals.Stamina = g.Player.Vitals.MaxStamina;
            }
            return r;
        }

        /// <summary>A closed door the world made, a step from the survivor.</summary>
        private static Structure Door(GameSession g, string def = "door_interior", string key = "house:f0:door:test")
        {
            Structure s = TestSupport.Build(g.World, def, g.Player.Position + new Vec3(0f, 0f, 1.2f));
            s.PlayerBuilt = false;
            s.SeedKey = key;
            return s;
        }

        private static void Hold(GameSession g, string item)
        {
            Assert.IsTrue(g.Player.Inventory.TryAdd(item, 1));
            for (int i = 0; i < g.Player.Inventory.SlotCount; i++)
                if (g.Player.Inventory.GetSlot(i).ItemId == item) g.Player.SelectedHotbar = i;
        }

        // ------------------------------------------------------------------ the first minutes

        [Test]
        public void BasicsLieWithinSightOfTheArrivalStop()
        {
            GameSession g = Coast();
            var near = g.World.ResourceNodes.Values.Where(n => Vec3.DistanceXZ(n.Position, g.World.Layout.PlayerSpawn) < BasinWorld.StartFindsRadius + 15f)
                .GroupBy(n => n.DefId).ToDictionary(x => x.Key, x => x.Count());
            Assert.GreaterOrEqual(near["branch_pile"], 4);
            Assert.GreaterOrEqual(near["rock_small"], 2);
            Assert.GreaterOrEqual(near["plant_fiber"], 2);
            Assert.GreaterOrEqual(near["scrap_pile"], 2);
            var basin = (BasinWorld)g.World.Layout.Chunks;
            Assert.IsFalse(g.World.StructureAtKey(basin.Stops[0].Key).Storage.IsEmpty, "The arrival stop's crate holds something.");
        }

        [Test]
        public void NoPlantToGatherGrowsOutOfThePavingByTheArrivalStop([Values(Seed, 1, 7, 42, 2024, 31337)] int seed)
        {
            WorldLayout l = WorldGenerator.Generate(seed, 3, WorldGenerator.CurrentBasinParcelRevision, coast: true, northbridge: true, hillside: true);
            int cx = WorldLayout.ChunkOf(l.PlayerSpawn.X), cz = WorldLayout.ChunkOf(l.PlayerSpawn.Z);
            var finds = new List<NodeSeed>();
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++) finds.AddRange(l.EnsureChunk(x, z).Nodes.Where(n => n.Key.StartsWith(BasinWorld.FindsPrefix + "start:")));
            Assert.AreEqual(10, finds.Count);
            foreach (NodeSeed n in finds.Where(n => n.DefId == "plant_fiber"))
            {
                Assert.Less(Vec3.DistanceXZ(n.Position, l.PlayerSpawn), BasinWorld.StartFindsRadius + 15f, "still a short walk away");
                Assert.AreEqual(l.CoarseHeightAt(n.Position.X, n.Position.Z), n.Position.Y, 2.5f);
                for (int i = 0; i < l.FixedRoadCount; i++)
                    for (int k = 0; k + 1 < l.Roads[i].Points.Count; k++)
                    {
                        var s = new StreetSegment(l.Roads[i], l.Roads[i].Points[k], l.Roads[i].Points[k + 1]);
                        if (s.Use == StreetUse.Kerbed) Assert.Greater(s.Edge(n.Position.X, n.Position.Z), s.Pavement, $"{n.Key} at {n.Position}");
                    }
            }
        }

        [Test]
        public void CoastHasWrecksAndPumpsOffTheRoads()
        {
            WorldLayout l = WorldGenerator.Generate(Seed, 3, WorldGenerator.CurrentBasinParcelRevision, coast: true, northbridge: true, hillside: true);
            int cx = WorldLayout.ChunkOf(l.PlayerSpawn.X), cz = WorldLayout.ChunkOf(l.PlayerSpawn.Z);
            var nodes = new List<NodeSeed>();
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++) nodes.AddRange(l.EnsureChunk(x, z).Nodes);
            Assert.GreaterOrEqual(nodes.Count(n => n.DefId == "wreck_car"), 6);
            Assert.GreaterOrEqual(nodes.Count(n => n.DefId == "fuel_pump"), 2);
            Assert.AreEqual(nodes.Count, nodes.Select(n => n.Key).Distinct().Count(), "Every find has its own key.");
            foreach (NodeSeed n in nodes.Where(n => n.Key.StartsWith(BasinWorld.FindsPrefix)))
                Assert.AreEqual(l.CoarseHeightAt(n.Position.X, n.Position.Z), n.Position.Y, 2.5f, n.Key);
        }

        [Test]
        public void FindsReachOldSavesOnceAndStayGathered()
        {
            GameSession g = Coast();
            WorldState w = g.World;
            // As a save from before the finds: the chunk was seeded, and has none.
            string start = BasinWorld.FindsPrefix + "start:0";
            ResourceNodeState first = w.ResourceNodes.Values.Single(n => n.SeedKey == start);
            first.RemainingHarvests = 0;
            first.Depleted = true;
            first.Touched = true;
            first.RespawnAt = double.MaxValue;
            var resumed = new GameSession(TestSupport.Content, Reload(w));
            Assert.AreEqual(1, resumed.World.ResourceNodes.Values.Count(n => n.SeedKey == start));
            Assert.IsTrue(resumed.World.ResourceNodes.Values.Single(n => n.SeedKey == start).Depleted);
            Assert.AreEqual(1, resumed.World.ResourceNodes.Values.Count(n => n.SeedKey == BasinWorld.FindsPrefix + "start:1"));
        }

        [Test]
        public void PlantsUnderAFloor_StayAwayOverASave_AndGoFromOldOnes()
        {
            GameSession g = Coast();
            ResourceNodeState[] plants = g.World.ResourceNodes.Values.Where(n => n.DefId == "plant_fiber").OrderBy(n => Vec3.DistanceXZ(n.Position, g.Player.Position)).Take(2).ToArray();
            string first = plants[0].SeedKey, second = plants[1].SeedKey;
            Structure floor = TestSupport.Build(g.World, "foundation", plants[0].Position);
            g.Construction.Complete(floor);
            Assert.IsFalse(g.World.HasNodeKey(first));
            // As a save from before: the floor stands and the plant with it, picked once so that it was saved.
            TestSupport.Build(g.World, "foundation", plants[1].Position);
            plants[1].RemainingHarvests = 1;
            plants[1].Touched = true;
            Assert.IsTrue(g.World.HasNodeKey(second));
            var resumed = new GameSession(TestSupport.Content, Reload(g.World));
            TestSupport.Run(resumed, 1.0);
            Assert.Greater(resumed.World.ResourceNodes.Count, 20, "the woods are back");
            Assert.IsFalse(resumed.World.HasNodeKey(first), "the plant was made again from the layout");
            Assert.IsFalse(resumed.World.HasNodeKey(second), "the plant of an old save");
            // Pulled down, the ground is open again.
            foreach (Structure s in resumed.World.Structures.Values.Where(s => s.DefId == "foundation" && s.PlayerBuilt).ToList()) resumed.World.RemoveStructure(s.Id);
            var later = new GameSession(TestSupport.Content, Reload(resumed.World));
            TestSupport.Run(later, 1.0);
            Assert.IsTrue(later.World.HasNodeKey(first));
        }

        [Test]
        public void CoastGamesBeginWithAHouseOfTheirOwn()
        {
            GameSession g = Coast();
            WorldState w = g.World;
            StartingHome home = w.Home;
            Assert.IsNotNull(home);
            Assert.That(Vec3.DistanceXZ(home.Door, w.Player.Position), Is.InRange(5f, 300f));
            StringAssert.IsMatch(@"^\d+ \w+", home.Name);
            Structure door = w.Structures.Values.Single(s => s.DefId == FrontDoors.DefId && s.LockId == home.Name && Vec3.DistanceXZ(s.Position, home.Door) < 4f);
            Assert.IsFalse(door.DoorLocked);
            Assert.IsTrue(DoorRules.HasKey(w.Player.Inventory, door), "The survivor has their own key.");
            var inside = w.Structures.Values.Where(s => s.SeedKey.StartsWith(home.Plan) && s.Storage != null).ToList();
            Structure kitchen = inside.Single(s => s.Storage.Count("matchbox") > 0 && s.Storage.Count("water_bottle") >= 2 && s.Storage.Count("bandage") > 0);
            Assert.GreaterOrEqual(kitchen.Storage.Count("canned_food"), 2);
            var acts = new List<string>();
            foreach (LootEntry e in TestSupport.Content.LootTables[StartingHouse.Supplies].Entries)
            {
                Assert.GreaterOrEqual(kitchen.Storage.Count(e.ItemId), e.Min, e.ItemId + " is not thrown out by the others");
                acts.AddRange(WoundRules.ActsOf(TestSupport.Content.Items.Get(e.ItemId)));
            }
            CollectionAssert.IsSupersetOf(acts, new[] { WoundRules.Dress, WoundRules.Disinfect, WoundRules.CutDressing }, "A first wound can be treated properly.");
            Assert.IsTrue(inside.Any(s => s.Storage.Count(StartingHouse.Bag) > 0));
            Assert.IsTrue(w.Navigation.HasWaypoint);
            Assert.AreEqual(1, w.Navigation.Markers.Count);

            var resumed = new GameSession(TestSupport.Content, Reload(w));
            Assert.AreEqual(home.Name, resumed.World.Home.Name);
            Assert.AreEqual(1, resumed.World.Navigation.Markers.Count);
            resumed.Player.Position = home.Door;
            resumed.Update(0.2);
            Assert.IsTrue(resumed.World.Home.Reached);
            Assert.IsFalse(resumed.World.Navigation.HasWaypoint);
            Assert.IsNull(TestSupport.NewSession().World.Home, "The valley begins at its camp.");
        }

        [Test]
        public void HintsNamePlacesOfTheWorldBeingPlayed()
        {
            GameSession valley = Bare();
            StringAssert.Contains("Old Quarry", valley.Tech.DescribeRequirements("metalworking"));
            var coast = new TechnologyService(TestSupport.Content.Techs, new TechnologyState(), null) { Coast = true };
            foreach (string tech in TestSupport.Content.Techs.Keys)
            {
                StringAssert.DoesNotContain("Old Quarry", coast.DescribeRequirements(tech));
                StringAssert.DoesNotContain("Ridge", coast.DescribeRequirements(tech));
            }
            StringAssert.Contains("(0/1)", coast.DescribeRequirements("metalworking"));
        }

        [Test]
        public void TheBedOneWakesInIsKept()
        {
            GameSession g = Coast();
            WorldState w = g.World;
            PlacedPlan house = Around(w.Layout, w.Home.Door).SelectMany(c => c.Blocks).Where(b => b.Kind == "city_semi")
                .Select(b => BuildingPlans.PlaceCityBlock(b)).First(p => p.Plan.Id != w.Home.Plan);
            g.City.SeedFloors(house, 0, house.Plan.Floors - 1);
            Structure bed = w.Structures.Values.First(s => s.SeedKey.StartsWith(house.Plan.Id + ":", StringComparison.Ordinal) && TestSupport.Content.Building(s.DefId).IsBed);
            Structure other = w.Structures.Values.First(s => s != bed && s.SeedKey.StartsWith(house.Plan.Id + ":f0:", StringComparison.Ordinal));
            Vec3 home = g.Player.Position;
            g.Player.Position = bed.Position + new Vec3(0.8f, 0f, 0f);
            OpResult r = g.RestOn(g.SpotOn(bed));
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(bed.Id, g.Player.SpawnStructureId);
            // As a save from before beds were kept.
            bed.Touched = false;
            var resumed = new GameSession(TestSupport.Content, Reload(w));
            foreach (GameSession s in new[] { g, resumed })
            {
                if (s == g) bed.Touched = true;
                s.Player.Position = home + new Vec3(0f, 0f, 3000f);
                s.City.Prune(s.Player.Position);
                Assert.IsFalse(s.World.Structures.ContainsKey(other.Id), "The floor below is dropped.");
                Assert.IsTrue(s.World.Structures.ContainsKey(bed.Id));
                s.Player.Vitals.Health = 0f;
                Assert.IsTrue(s.Respawn().Ok);
                Assert.Less(Vec3.DistanceXZ(s.Player.Position, bed.Position), 2f);
            }
        }

        // ------------------------------------------------------------------ taking furniture apart

        [Test]
        public void WoodenFurnitureComesApartForPlanksAndNails()
        {
            GameSession g = Bare();
            string key = WorldState.FittingKey("plan", 3, "sideboard");
            Vec3 at = g.Player.Position + new Vec3(1f, 0f, 0f);
            Assert.AreEqual("tool_required", g.DismantleFitting("sideboard", key, at, 0.2).Code);
            Assert.AreEqual("fixed", g.DismantleFitting("sofa", WorldState.FittingKey("plan", 4, "sofa"), at, 0.2).Code);
            Assert.IsTrue(g.Player.Inventory.TryAdd("crowbar", 1));
            Assert.AreEqual("range", g.DismantleFitting("sideboard", key, at + new Vec3(9f, 0f, 0f), 0.2).Code);
            Assert.IsTrue(g.UseFitting("sideboard", key, at, out Inventory shelf).Ok);
            shelf.ClearAll();
            Assert.IsTrue(shelf.TryAdd("battery", 2));

            OpResult r = Keep(() => g.DismantleFitting("sideboard", key, at, 0.2), g);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.That(g.Player.Inventory.Count("planks"), Is.InRange(2, 3));
            Assert.That(g.Player.Inventory.Count("nails"), Is.InRange(3, 6));
            Assert.AreEqual(2, g.World.Drops.Values.Single().Contents.Count("battery"), "What lay in it is on the floor.");
            Assert.IsNull(g.World.StoreAt(key));
            Assert.AreEqual("missing", g.DismantleFitting("sideboard", key, at, 0.2).Code);
            Assert.IsFalse(g.UseFitting("sideboard", key, at, out _).Ok);
            WorldState loaded = Reload(g.World);
            CollectionAssert.AreEquivalent(new[] { 3 }, loaded.RemovedIn("plan"));
            Assert.IsNull(loaded.RemovedIn("pla"));
        }

        [Test]
        public void LettingGoStartsTheWorkOver()
        {
            GameSession g = Bare();
            Assert.IsTrue(g.Player.Inventory.TryAdd("hammer", 1));
            string key = WorldState.FittingKey("plan", 0, "table");
            Vec3 at = g.Player.Position;
            Assert.IsTrue(g.DismantleFitting("table", key, at, 0.4).Ok);
            Assert.Greater(g.HeldWork01, 0.05f);
            float before = g.HeldWork01;
            g.World.Clock.Advance(3.0);
            Assert.IsTrue(g.DismantleFitting("table", key, at, 0.1).Ok);
            Assert.Less(g.HeldWork01, before);
        }

        [Test]
        public void ADismantledCupboardIsNeverMadeAgain()
        {
            GameSession g = Coast();
            WorldState w = g.World;
            Structure cupboard = w.Structures.Values.First(s => s.SeedKey.StartsWith(w.Home.Plan) && s.DefId == "loot_cabinet" && s.Storage.Count("matchbox") > 0);
            string key = cupboard.SeedKey, planId = w.Home.Plan;
            g.Player.Position = cupboard.Position;
            Assert.IsTrue(g.Player.Inventory.TryAdd("hammer", 1));
            OpResult r = Keep(() => g.DismantleStructure(cupboard.Id, 0.2), g);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsNull(w.StructureAtKey(key));
            Assert.IsTrue(w.Drops.Values.Any(d => d.Contents.Count("matchbox") > 0));
            // The floor is dropped and made again: everything but the cupboard returns.
            foreach (Structure s in w.Structures.Values.Where(s => s.SeedKey.StartsWith(planId)).ToList()) w.RemoveStructure(s.Id);
            w.SeededFloors.RemoveWhere(f => f.StartsWith(planId));
            var again = new GameSession(TestSupport.Content, Reload(w));
            PropPlacement block = null;
            foreach (ChunkContent c in Around(again.World.Layout, w.Home.Door))
                block = block ?? c.Blocks.FirstOrDefault(b => BuildingPlans.IsCityBlock(b.Kind) && BuildingPlans.CityBlockPlanId(b) == planId);
            PlacedPlan placed = BuildingPlans.PlaceCityBlock(block);
            Assert.Greater(again.City.SeedFloors(placed, 0, placed.Plan.Floors - 1), 4);
            Assert.IsNull(again.World.StructureAtKey(key));
        }

        private static IEnumerable<ChunkContent> Around(WorldLayout l, Vec3 p)
        {
            for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                {
                    ChunkContent c = l.EnsureChunk(WorldLayout.ChunkOf(p.X) + x, WorldLayout.ChunkOf(p.Z) + z);
                    if (c != null) yield return c;
                }
        }

        // ------------------------------------------------------------------ loot in fitted furniture

        [Test]
        public void FurnitureHoldsALittleAndTheSameEveryTime()
        {
            var content = TestSupport.Content;
            double Average(string kind, int n = 400)
            {
                int stacks = 0;
                for (int i = 0; i < n; i++)
                {
                    Inventory inv = TestSupport.NewInventory(8);
                    FittedLoot.Fill(content, inv, kind, "plan:fitting:" + i + ":" + kind, 7, 1f);
                    for (int k = 0; k < inv.SlotCount; k++) stacks += inv.GetSlot(k).IsEmpty ? 0 : 1;
                }
                return stacks / (double)n;
            }
            Assert.That(Average("kitchen"), Is.InRange(0.8, 2.0));
            Assert.That(Average("sideboard"), Is.InRange(0.4, 1.5));
            Assert.That(Average("display"), Is.InRange(1.2, 3.0));
            Assert.That(Average("dining"), Is.InRange(0.1, 0.6), "Most tables are bare.");
            Assert.That(Average("mailboxes"), Is.InRange(0.6, 2.4));
            Assert.AreEqual(0, Average("sofa", 20));
            Inventory a = TestSupport.NewInventory(8), b = TestSupport.NewInventory(8);
            FittedLoot.Fill(content, a, "desk", "k", 3, 1f);
            FittedLoot.Fill(content, b, "desk", "k", 3, 1f);
            for (int i = 0; i < a.SlotCount; i++) Assert.AreEqual(a.GetSlot(i).ItemId, b.GetSlot(i).ItemId);
        }

        [Test]
        public void NoSchematicsLieAboutInLivingRooms()
        {
            foreach (string kind in new[] { "tv", "coffee_table", "sideboard", "nightstand" })
                for (int i = 0; i < 200; i++)
                {
                    var rng = DeterministicRandom.Derive(i, kind);
                    string table = FittedLoot.TableFor(kind, rng, out _);
                    Assert.IsFalse(TestSupport.Content.LootTables[table].Entries.Any(e => e.ItemId == "schematic_generator"), kind);
                }
        }

        [Test]
        public void OpenedFurnitureKeepsWhatIsLeftInIt()
        {
            GameSession g = Bare(11);
            string key = null;
            Inventory found = null;
            for (int i = 0; i < 60 && key == null; i++)
            {
                string k = WorldState.FittingKey("plan", i, "kitchen");
                Assert.IsTrue(g.UseFitting("kitchen", k, g.Player.Position, out Inventory inv).Ok);
                if (inv.IsEmpty) continue;
                key = k;
                found = inv;
            }
            Assert.IsNotNull(key, "Some kitchens hold something.");
            found.ClearAll();
            var resumed = new GameSession(TestSupport.Content, Reload(g.World));
            Assert.IsTrue(resumed.UseFitting("kitchen", key, resumed.Player.Position, out Inventory after).Ok);
            Assert.IsTrue(after.IsEmpty, "Emptied furniture stays empty.");
        }

        // ------------------------------------------------------------------ breaking in

        private static float Loudest(GameSession g, Vec3 at)
        {
            float most = 0f;
            foreach (NoiseEvent n in g.Zombies.Noise.Events)
                if (Vec3.Distance(n.Position, at) < 3f) most = Math.Max(most, n.Radius);
            return most;
        }

        [Test]
        public void ACrowbarForcesALockForGood()
        {
            GameSession g = Bare();
            Structure door = Door(g);
            Assert.AreEqual("cannot_force", g.PryDoor(door.Id, 0.2).Code, "Not locked.");
            door.LockId = "the flat";
            door.DoorLocked = true;
            Assert.AreEqual("tool_required", g.PryDoor(door.Id, 0.2).Code);
            Assert.IsTrue(g.Player.Inventory.TryAdd("crowbar", 1));
            Assert.IsFalse(g.ToggleDoor(door.Id).Ok);
            int beats = 0;
            OpResult r = Keep(() =>
            {
                beats++;
                return g.PryDoor(door.Id, 0.2);
            }, g);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.That(beats * 0.2, Is.InRange(BreakInRules.PrySeconds - 0.3, BreakInRules.PrySeconds + 0.5));
            Assert.IsTrue(door.DoorOpen);
            Assert.AreEqual(BreakInRules.PryNoise, Loudest(g, door.Position), 0.01f);
            Assert.IsTrue(g.ToggleDoor(door.Id).Ok, "It still shuts.");
            Assert.IsFalse(g.SetDoorLocked(door.Id, true).Ok, "It never locks again.");
            Structure loaded = Reload(g.World).Structures[door.Id];
            Assert.IsTrue(loaded.LockBroken);
            Assert.IsFalse(loaded.DoorLocked);
        }

        [Test]
        public void AShoulderSeldomOpensADoorAndAlwaysTires()
        {
            GameSession g = Bare();
            Structure door = Door(g);
            door.LockId = "the flat";
            door.DoorLocked = true;
            Assert.IsTrue(g.ShoulderDoor(door.Id).Ok || door.LockBroken);
            Assert.Less(g.Player.Vitals.Stamina, g.Player.Vitals.MaxStamina);
            Assert.AreEqual("busy", g.ShoulderDoor(door.Id).Code);
            int tries = 0, opened = 0;
            for (int i = 0; i < 1200; i++)
            {
                g.World.Clock.Advance(BreakInRules.ShoulderSeconds);
                g.Player.Vitals.Stamina = g.Player.Vitals.MaxStamina;
                g.Player.Vitals.Health = g.Player.Vitals.MaxHealth;
                g.Player.Vitals.Wounds.Clear();
                door.LockId = "the flat";
                door.DoorLocked = true;
                door.DoorOpen = false;
                Assert.IsTrue(g.ShoulderDoor(door.Id).Ok);
                tries++;
                if (door.DoorOpen) opened++;
            }
            Assert.AreEqual(BreakInRules.ShoulderChance, opened / (float)tries, 0.03f);
            g.Player.Vitals.Stamina = 1f;
            g.World.Clock.Advance(3.0);
            door.LockId = "the flat";
            door.DoorLocked = true;
            door.DoorOpen = false;
            Assert.AreEqual("exhausted", g.ShoulderDoor(door.Id).Code);
        }

        [Test]
        public void AnAxeGoesThroughPlanksThenTheDoor()
        {
            GameSession g = Bare();
            Structure door = Door(g);
            door.LockId = "the flat";
            door.DoorLocked = true;
            door.PlankHealth = 2 * PlankRules.PlankHealth;
            Hold(g, "stone_axe");
            float whole = door.Health;
            int blows = 0;
            while (PlankRules.Boarded(door) && blows++ < 40)
            {
                if (PlankRules.Boarded(door)) Assert.AreEqual(whole, door.Health, 35f);
                Swing(g, door);
            }
            Assert.That(blows, Is.InRange(5, 14));
            while (!DoorRules.IsPassable(door, TestSupport.Content.Building(door.DefId)) && blows++ < 80) Swing(g, door);
            Assert.Less(blows, 80);
            Assert.IsTrue(door.LockBroken);
            Assert.AreEqual(BreakInRules.BlowNoise, Loudest(g, door.Position), 0.01f);
            Assert.IsFalse(g.StrikeDoor(door.Id).Ok, "Nothing left to break.");
        }

        [Test]
        public void ABlowAtADoorIsASwingLikeAnyOther()
        {
            GameSession g = Bare();
            Structure door = Door(g);
            door.LockId = "the flat";
            door.DoorLocked = true;
            Hold(g, "stone_axe");
            (float Harm, float Effort) Blow()
            {
                door.Health = TestSupport.Content.Building(door.DefId).MaxHealth;
                float health = door.Health;
                Swing(g, door);
                Assert.AreEqual(g.Now + g.EquippedItem.Tool.Cooldown * g.Modifier(Mod.MeleeCooldown), g.Player.NextActionTime, 1e-6);
                return (health - door.Health, g.Player.Vitals.MaxStamina - g.Player.Vitals.Stamina);
            }
            var fresh = Blow();
            Assert.AreEqual(BreakInRules.BlowDamage(g.EquippedItem), fresh.Harm, 0.01f);
            g.Player.EnsureCondition().Fatigue = 95f;
            var tired = Blow();
            Assert.AreEqual(fresh.Harm * g.Modifier(Mod.MeleeDamage), tired.Harm, 0.01f);
            Assert.AreEqual(fresh.Effort * g.Modifier(Mod.MeleeStamina), tired.Effort, 0.05f);
            Assert.Less(tired.Harm, fresh.Harm);
            Assert.Greater(tired.Effort, fresh.Effort);
        }

        private static void Swing(GameSession g, Structure door)
        {
            g.World.Clock.Advance(3.0);
            g.Player.Vitals.Stamina = g.Player.Vitals.MaxStamina;
            if (g.EquippedItem == null) Hold(g, "stone_axe");
            OpResult r = g.StrikeDoor(door.Id);
            Assert.IsTrue(r.Ok, r.Message);
        }

        [Test]
        public void OnlyHeavyToolsBreakDoors()
        {
            ItemCatalog items = TestSupport.Content.Items;
            Assert.IsTrue(BreakInRules.BreaksDoors(items.Get("stone_axe")));
            Assert.IsTrue(BreakInRules.BreaksDoors(items.Get("sledgehammer")));
            Assert.IsFalse(BreakInRules.BreaksDoors(items.Get("hammer")));
            Assert.IsFalse(BreakInRules.BreaksDoors(items.Get("screwdriver")));
            Assert.IsFalse(BreakInRules.BreaksDoors(null));
            foreach (string id in new[] { "stone_axe", "sledgehammer" })
                Assert.That(BreakInRules.BlowDamage(items.Get(id)), Is.InRange(BreakInRules.BlowLeast, BreakInRules.BlowMost));
        }

        /// <summary>A key whose alarm still works in this seed, going by the odds of a home.</summary>
        private static string Alarmed(int seed)
        {
            for (int i = 0; i < 1000; i++)
                if (AlarmRules.Armed(seed, "house" + i + ":f0:door:flat", false)) return "house" + i + ":f0:door:flat";
            throw new InvalidOperationException("No alarm in a thousand homes.");
        }

        [Test]
        public void ForcingAnAlarmedDoorRingsUntilItIsSilencedOnce()
        {
            GameSession g = Bare(9);
            Structure door = Door(g, key: Alarmed(9));
            door.LockId = "the flat";
            door.DoorLocked = true;
            Assert.IsTrue(g.Player.Inventory.TryAdd("crowbar", 1));
            Assert.IsTrue(Keep(() => g.PryDoor(door.Id, 0.2), g).Ok);
            BuildingAlarm alarm = g.World.Alarms.Single();
            Assert.Less(Vec3.Distance(alarm.Position, door.Position), 4f);
            int heard = 0;
            for (int i = 0; i < 24; i++)
            {
                g.Update(0.25);
                if (g.Zombies.Noise.TryHear(door.Position + new Vec3(0f, 0f, AlarmRules.Loudness - 5f), 1f, out _)) heard++;
            }
            Assert.Greater(heard, 4, "The infected hear it far away.");

            // Reloading neither stops it nor starts it over.
            var resumed = new GameSession(TestSupport.Content, Reload(g.World));
            BuildingAlarm still = resumed.World.Alarms.Single();
            Assert.AreEqual(alarm.Until, still.Until, 1e-9);
            Assert.AreEqual(alarm.NextRing, still.NextRing, 1e-9);

            Assert.IsTrue(Keep(() => g.SilenceAlarm(alarm.Key, 0.2), g).Ok);
            Assert.IsEmpty(g.World.Alarms);
            door.LockId = "the flat";
            door.DoorLocked = true;
            door.DoorOpen = false;
            Assert.IsTrue(Keep(() => g.PryDoor(door.Id, 0.2), g).Ok);
            Assert.IsEmpty(g.World.Alarms, "A silenced alarm stays silent.");

            // Left alone, the other one rings itself out.
            resumed.World.Clock.Advance(AlarmRules.RingSeconds + 1.0);
            TestSupport.Run(resumed, 0.6);
            Assert.IsEmpty(resumed.World.Alarms);
        }

        [Test]
        public void SilencingNeedsATool()
        {
            GameSession g = Bare(9);
            g.World.Alarms.Add(new BuildingAlarm { Key = "a", Position = g.Player.Position + new Vec3(1f, 1.5f, 0f), Until = g.Now + 90.0, NextRing = g.Now });
            Assert.AreEqual("tool_required", g.SilenceAlarm("a", 0.2).Code);
            Assert.AreEqual("missing", g.SilenceAlarm("b", 0.2).Code);
            Assert.IsTrue(g.Player.Inventory.TryAdd("screwdriver", 1));
            float before = Loudest(g, g.Player.Position);
            Assert.IsTrue(Keep(() => g.SilenceAlarm("a", 0.2), g).Ok);
            Assert.AreEqual(before, Loudest(g, g.Player.Position), 0.01f, "A screwdriver is quiet.");
        }

        [Test]
        public void AlarmsAreRareInHomesAndDieWithTheirBatteries()
        {
            int homes = 0, shops = 0;
            for (int i = 0; i < 2000; i++)
            {
                if (AlarmRules.Armed(3, "a" + i, false)) homes++;
                if (AlarmRules.Armed(3, "a" + i, true)) shops++;
            }
            Assert.AreEqual(AlarmRules.HomeChance, homes / 2000f, 0.02f);
            Assert.AreEqual(AlarmRules.ShopChance, shops / 2000f, 0.04f);
            GameSession g = Bare(9);
            Structure door = Door(g, key: Alarmed(9));
            door.LockId = "the flat";
            door.DoorLocked = true;
            Assert.IsTrue(g.Player.Inventory.TryAdd("crowbar", 1));
            g.World.Clock.Advance(AlarmRules.LastDay * g.World.Clock.DayLengthSeconds);
            Assert.IsTrue(Keep(() => g.PryDoor(door.Id, 0.2), g).Ok);
            Assert.IsEmpty(g.World.Alarms);
        }

        [TestCase(OutbreakMode.FirstDays, 1)]
        [TestCase(OutbreakMode.WeeksLater, 0)]
        public void WeeksAfterTheFallNoAlarmHasABatteryLeft(OutbreakMode mode, int ringing)
        {
            GameSession g = Bare(9);
            g.World.Settings.Outbreak = mode;
            g.World.Outbreak.Begin(mode == OutbreakMode.WeeksLater ? -OutbreakTimeline.WeeksLaterHours * g.World.Clock.SecondsPerGameHour : 0.0);
            Structure door = Door(g, key: Alarmed(9));
            door.LockId = "the flat";
            door.DoorLocked = true;
            Assert.IsTrue(g.Player.Inventory.TryAdd("crowbar", 1));
            Assert.AreEqual(ringing == 0, AlarmRules.BatteriesFlat(g.World));
            Assert.IsTrue(Keep(() => g.PryDoor(door.Id, 0.2), g).Ok);
            Assert.AreEqual(ringing, g.World.Alarms.Count);
        }

        [Test]
        public void ShopsAreOpenUntilTheirDistrictIsEvacuated()
        {
            GameSession g = Coast(s => s.Outbreak = OutbreakMode.FirstDays);
            WorldState w = g.World;
            OutbreakTimeline.Place here = g.Outbreak.PlaceAt(w.Home.Door.X, w.Home.Door.Z);
            Assert.AreEqual(DistrictStage.Calm, g.Outbreak.StageOf(here, g.Now));
            var shops = new List<PlacedPlan>();
            var homes = new List<PlacedPlan>();
            foreach (ChunkContent c in Around(w.Layout, w.Home.Door))
                foreach (PropPlacement b in c.Blocks)
                {
                    if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                    PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                    if (placed.Plan.Id == w.Home.Plan || g.Outbreak.PlaceAt(placed.Origin.X, placed.Origin.Z) != here || FrontDoors.LocksOf(placed.Plan, w.Seed, out _).Count == 0) continue;
                    List<PlacedPlan> kind = AlarmRules.IsShop(placed.Plan, true) ? shops : homes;
                    if (kind.Count < 4) kind.Add(placed);
                }
            Assert.IsNotEmpty(shops);
            Assert.IsNotEmpty(homes);
            int Locked(List<PlacedPlan> of) => of.Count(p => w.Structures.Values.Any(s => s.DoorLocked && s.LockId.Length > 0 && s.DefId == FrontDoors.DefId && s.SeedKey.StartsWith(p.Plan.Id + ":", StringComparison.Ordinal)));
            foreach (PlacedPlan p in shops.Concat(homes)) g.City.SeedFloors(p, 0, 0);
            Assert.AreEqual(0, Locked(shops), "They are open for business.");
            Assert.AreEqual(homes.Count, Locked(homes), "People lock up when they are out.");

            // Nobody went in. When the district has fallen and the survivor comes back, their owners have locked them.
            w.Clock.Advance(g.Outbreak.TimeOf(here.FallsAt) - g.Now);
            g.City.Prune(w.Home.Door + new Vec3(5000f, 0f, 5000f));
            foreach (PlacedPlan p in shops) Assert.Greater(g.City.SeedFloors(p, 0, 0), 0);
            Assert.AreEqual(shops.Count, Locked(shops));
        }

        [Test]
        public void SomeCoastHousesAreLockedAndOldGamesHaveNone()
        {
            GameSession g = Coast();
            WorldState w = g.World;
            int locked = 0, doors = 0, spares = 0;
            foreach (ChunkContent c in Around(w.Layout, w.Home.Door))
                foreach (PropPlacement b in c.Blocks)
                {
                    if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                    BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                    Dictionary<string, string> locks = FrontDoors.LocksOf(plan, w.Seed, out Dictionary<string, string> keys);
                    doors += plan.Fixtures.Count(FrontDoors.IsStreetDoor);
                    locked += locks.Count;
                    spares += keys.Count;
                    foreach (KeyValuePair<string, string> k in keys) Assert.IsTrue(locks.ContainsValue(k.Value), "A spare key fits a locked door.");
                }
            Assert.Greater(doors, 40);
            Assert.That(locked / (double)doors, Is.InRange(0.2, 0.45));
            Assert.Greater(spares, 0);
            Structure own = w.Structures.Values.Single(s => s.DefId == FrontDoors.DefId && s.LockId == w.Home.Name);
            Assert.IsFalse(own.DoorLocked);

            // The seeded doors follow the same rule, and a game that never chose it keeps every door open.
            GameSession old = Coast(s => s.LockedHouses = false);
            foreach (ChunkContent c in Around(old.World.Layout, old.World.Home.Door))
                foreach (PropPlacement b in c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)).Take(6))
                    old.City.SeedFloors(BuildingPlans.PlaceCityBlock(b), 0, 0);
            Assert.IsFalse(old.World.Structures.Values.Any(s => s.DefId == FrontDoors.DefId && s.DoorLocked));
            int seeded = 0;
            foreach (ChunkContent c in Around(w.Layout, w.Home.Door))
                foreach (PropPlacement b in c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)))
                    if (seeded++ < 40) g.City.SeedFloors(BuildingPlans.PlaceCityBlock(b), 0, 0);
            Assert.IsTrue(w.Structures.Values.Any(s => s.DefId == FrontDoors.DefId && s.DoorLocked));
        }

        // ------------------------------------------------------------------ planks

        [Test]
        public void PlanksHoldADoorShutUntilTheyAreTakenOff()
        {
            GameSession g = Bare();
            Structure door = Door(g);
            BuildingDefinition def = TestSupport.Content.Building(door.DefId);
            Inventory bag = g.Player.Inventory;
            Assert.AreEqual("cannot_board", g.BoardDoor(door.Id, 0.2).Code, "No planks.");
            Assert.IsTrue(bag.TryAdd("planks", 6));
            Assert.IsTrue(bag.TryAdd("nails", 12));
            Assert.AreEqual("tool_required", g.BoardDoor(door.Id, 0.2).Code);
            Assert.IsTrue(bag.TryAdd("hammer", 1));
            Assert.IsTrue(g.ToggleDoor(door.Id).Ok);
            Assert.AreEqual("cannot_board", g.BoardDoor(door.Id, 0.2).Code, "Open.");
            Assert.IsTrue(g.ToggleDoor(door.Id).Ok);
            for (int i = 1; i <= PlankRules.MaxPlanks; i++)
            {
                Assert.IsTrue(Keep(() => g.BoardDoor(door.Id, 0.2), g).Ok);
                Assert.AreEqual(i, PlankRules.Count(door));
            }
            Assert.AreEqual("cannot_board", g.BoardDoor(door.Id, 0.2).Code, "Full.");
            Assert.AreEqual(2, bag.Count("planks"));
            Assert.AreEqual(4, bag.Count("nails"));
            Assert.IsFalse(g.ToggleDoor(door.Id).Ok, "Nobody opens a boarded door.");
            Assert.IsFalse(DoorRules.IsPassable(door, def));

            Structure loaded = Reload(g.World).Structures[door.Id];
            Assert.AreEqual(4, PlankRules.Count(loaded));

            // Battering breaks the planks first.
            float whole = door.Health;
            Assert.IsFalse(g.Construction.Damage(door, 150f, "a test"));
            Assert.AreEqual(whole, door.Health, 0.001f);
            Assert.AreEqual(3, PlankRules.Count(door));
            Assert.IsTrue(Keep(() => g.UnboardDoor(door.Id, 0.2), g).Ok);
            Assert.AreEqual(4, bag.Count("planks"));
            Assert.AreEqual(7, bag.Count("nails"));
            Assert.IsTrue(g.ToggleDoor(door.Id).Ok);
            Assert.AreEqual("cannot_board", g.BoardDoor(door.Id, 0.2).Code);
        }

        [TestCase("stone_axe", false)]
        [TestCase("hammer", true)]
        [TestCase("crowbar", true)]
        public void PlanksComeOff_WithTheToolsThePromptAsksFor(string tool, bool takesThemOff)
        {
            GameSession g = Bare();
            Structure door = Door(g);
            door.PlankHealth = PlankRules.PlankHealth;
            Assert.IsTrue(g.Player.Inventory.TryAdd(tool, 1));
            Assert.IsTrue(g.CarriedTool(DismantleRules.Tools).Found, "Furniture comes apart with any of the three.");
            Assert.AreEqual(takesThemOff, g.CarriedTool(PlankRules.RemoveTools).Found);
            OpResult r = Keep(() => g.UnboardDoor(door.Id, 0.2), g);
            Assert.AreEqual(takesThemOff, r.Ok, r.Message);
            if (!takesThemOff) Assert.AreEqual("tool_required", r.Code);
            Assert.AreEqual(!takesThemOff, PlankRules.Boarded(door));
        }

        [Test]
        public void TiredHandsTakeLongerOverPlanks()
        {
            GameSession g = Bare();
            Structure door = Door(g);
            Assert.IsTrue(g.Player.Inventory.TryAdd("crowbar", 1));
            int Beats()
            {
                door.PlankHealth = 2 * PlankRules.PlankHealth;
                int n = 0;
                OpResult r = Keep(() =>
                {
                    n++;
                    return g.UnboardDoor(door.Id, 0.2);
                }, g, 400);
                Assert.IsTrue(r.Ok, r.Message);
                Assert.IsFalse(PlankRules.Boarded(door));
                return n;
            }
            int fresh = Beats();
            g.Player.EnsureCondition().Fatigue = 95f;
            float speed = g.Modifier(Mod.BuildSpeed);
            Assert.Less(speed, 0.9f);
            Assert.AreEqual(fresh / speed, Beats(), 2f);
        }

        [Test]
        public void WhatIsLeftOfABlowReachesTheDoor()
        {
            GameSession g = Bare();
            Structure door = Door(g);
            door.PlankHealth = 30f;
            float whole = door.Health;
            Assert.IsFalse(g.Construction.Damage(door, 50f, "a test"));
            Assert.IsFalse(PlankRules.Boarded(door));
            Assert.AreEqual(whole - 20f, door.Health, 0.01f);
        }

        // ------------------------------------------------------------------ the journal

        [Test]
        public void TheJournalTicksThingsOffAsTheyHappen()
        {
            GameSession g = Bare();
            Journal j = g.Journal;
            Assert.IsNull(j.All.FirstOrDefault(o => o.Trigger == ObjectiveTrigger.Home), "No starting house, no going home.");
            Assert.AreEqual("drink", j.Next.Id);
            ObjectiveDefinition rest = j.All.Single(o => o.Id == "board");
            Assert.IsFalse(j.Offered(rest));
            var met = new List<string>();
            g.Events.Subscribe<ObjectiveMet>(e => met.Add(e.Id));
            Assert.IsTrue(g.Player.Inventory.TryAdd("water_bottle", 1));
            for (int i = 0; i < g.Player.Inventory.SlotCount; i++)
                if (g.Player.Inventory.GetSlot(i).ItemId == "water_bottle") Assert.IsTrue(g.UseItem(i).Ok);
            TestSupport.Run(g, 1.5);
            CollectionAssert.AreEqual(new[] { "drink" }, met);
            Assert.AreEqual("eat", j.Next.Id);
            for (int i = 0; i < 4; i++) g.Did(Deeds.Search);
            Assert.AreEqual(4, j.Progress(j.All.Single(o => o.Id == "search")));

            var resumed = new GameSession(TestSupport.Content, Reload(g.World));
            resumed.Events.Subscribe<ObjectiveMet>(e => met.Add(e.Id));
            TestSupport.Run(resumed, 1.5);
            Assert.AreEqual(1, met.Count, "Nothing is announced twice.");
            Assert.AreEqual("eat", resumed.Journal.Next.Id);
            Assert.AreEqual(4, resumed.Journal.Progress(resumed.Journal.All.Single(o => o.Id == "search")));
        }

        [Test]
        public void ANewGameOnTheCoastBeginsWithGoingHome()
        {
            GameSession g = Coast();
            Assert.IsNotNull(g.World.Home);
            Assert.AreEqual(ObjectiveTrigger.Home, g.Journal.Next.Trigger, "from the first minute, not only once it was saved and loaded");
            var resumed = new GameSession(TestSupport.Content, Reload(g.World));
            CollectionAssert.AreEqual(resumed.Journal.All.Select(o => o.Id), g.Journal.All.Select(o => o.Id));
            g.Threats.SpawningEnabled = false;
            g.Player.Position = g.World.Home.Door;
            TestSupport.Run(g, 2);
            Assert.IsTrue(g.World.ObjectivesMet.ContainsKey("go_home"));
        }

        [Test]
        public void AToolIsLookedForBeforeItIsNeeded()
        {
            GameSession g = Bare();
            List<string> order = g.Journal.All.Select(o => o.Id).ToList();
            Assert.Less(order.IndexOf("tool"), order.IndexOf("take_apart"));
            var met = new List<string>();
            g.Events.Subscribe<ObjectiveMet>(e => met.Add(e.Id));
            Assert.IsTrue(g.Player.Inventory.TryAdd("screwdriver", 1));
            TestSupport.Run(g, 1.5);
            CollectionAssert.DoesNotContain(met, "tool", "It takes no furniture apart.");
            Assert.IsTrue(g.Player.Inventory.TryAdd("crowbar", 1));
            TestSupport.Run(g, 1.5);
            CollectionAssert.Contains(met, "tool", "A found one is as good as a made one.");
        }

        [Test]
        public void WhatASurvivorKnowsAndCarriesFromTheStartIsNoNews()
        {
            foreach (string job in new[] { "electrician", "builder", "burglar" })
            {
                GameSession g = Bare();
                var met = new List<string>();
                g.Events.Subscribe<ObjectiveMet>(e => met.Add(e.Id));
                var who = new SurvivorChoice { Name = "Mara Bell", Occupation = job, Traits = new List<string>() };
                foreach (TraitDefinition t in TestSupport.Content.Traits.Values.Where(t => t.IsWeakness))
                    if (CharacterRules.PointsLeft(TestSupport.Content.Occupations[job], who.Traits.Select(x => TestSupport.Content.Traits[x])) < 0) who.Traits.Add(t.Id);
                OpResult r = g.BeginAs(who);
                Assert.IsTrue(r.Ok, r.Message);
                TestSupport.Run(g, 2.5);
                Assert.IsEmpty(met, job);
                Assert.IsTrue(g.World.ObjectivesMet.ContainsKey("weapon"), job + " has one in hand all the same.");
            }
        }

        [Test]
        public void ASaveFromBeforeTheJournalStartsWithWhatWasDone()
        {
            GameSession g = Bare();
            WorldState w = g.World;
            w.Clock.Advance(1.5 * w.Clock.DayLengthSeconds);
            g.Tech.Record(UnlockTrigger.BuildStructure, "workbench");
            g.Tech.Record(UnlockTrigger.CraftItem, "stone_axe");
            JObject env = SaveSerializer.ParseObject(SaveSerializer.Serialize(w, "old", 1));
            var world = (JObject)env["payload"]["World"];
            Assert.IsTrue(world.Remove("Objectives"));
            world.Remove("Deeds");
            env["checksum"] = SaveSerializer.Checksum((JObject)env["payload"]);
            var warnings = new List<string>();
            WorldState old = SaveSerializer.Deserialize(env.ToString(), TestSupport.Content, warnings);
            var resumed = new GameSession(TestSupport.Content, old);
            var met = new List<string>();
            resumed.Events.Subscribe<ObjectiveMet>(e => met.Add(e.Id));
            foreach (string id in new[] { "drink", "eat", "rest", "first_night", "workbench", "tool" }) Assert.IsTrue(old.ObjectivesMet.ContainsKey(id), id);
            foreach (string id in new[] { "week", "drive", "search", "board" }) Assert.IsFalse(old.ObjectivesMet.ContainsKey(id), id);
            TestSupport.Run(resumed, 1.5);
            Assert.IsEmpty(met, "What was done before is ticked without a word.");
        }

        [Test]
        public void EveryObjectiveCanBeReached()
        {
            var content = TestSupport.Content;
            Assert.GreaterOrEqual(content.Objectives.Count, 20);
            var done = new HashSet<string>();
            int before;
            do
            {
                before = done.Count;
                foreach (ObjectiveDefinition o in content.Objectives.Values)
                {
                    Assert.IsNull(ObjectiveRules.Problem(o, content), o.Id);
                    if (o.After.All(done.Contains)) done.Add(o.Id);
                }
            }
            while (done.Count > before);
            Assert.AreEqual(content.Objectives.Count, done.Count, "No objective waits for itself.");
        }

        [Test]
        public void TwoSavesOfOneStateAreTheSame()
        {
            GameSession g = Coast();
            foreach (string key in new[] { "z:fitting:1:table", "a:fitting:2:desk", "m:fitting:0:tv" }) g.World.RemovedFittings.Add(key);
            g.World.SpentAlarms.Add("b");
            g.World.SpentAlarms.Add("a");
            g.Did(Deeds.Search);
            g.Did(Deeds.Eat);
            g.Player.FavouriteRecipes.Add(TestSupport.Content.Recipes.Keys.Last());
            g.Player.FavouriteRecipes.Add(TestSupport.Content.Recipes.Keys.First());
            string a = SaveSerializer.Serialize(g.World, "same", 1);
            string b = SaveSerializer.Serialize(Reload(g.World), "same", 1);
            string Body(string text) => SaveSerializer.ParseObject(text)["payload"]["World"].ToString();
            Assert.AreEqual(Body(a), Body(b));
        }

        // ------------------------------------------------------------------ the crafting list

        [Test]
        public void TheCraftingListAgreesWithTheCraftingRules()
        {
            GameSession g = Bare();
            TestSupport.Build(g.World, "workbench", g.Player.Position + new Vec3(2f, 0f, 0f));
            Structure crate = TestSupport.Build(g.World, "storage_crate", g.Player.Position + new Vec3(-2f, 0f, 0f));
            Assert.IsTrue(crate.Storage.TryAdd("hammer", 1));
            foreach (string item in new[] { "wood", "stone", "plant_fiber", "planks", "nails", "scrap_metal", "cloth" }) g.Player.Inventory.TryAdd(item, 8);
            RecipeBook book = g.RecipeBook;
            Assert.IsTrue(book.Refresh());
            Assert.Greater(book.All.Count, 500);
            foreach (RecipeEntry e in book.All)
            {
                CraftCheck c = g.CheckRecipe(e.Recipe.Id);
                Assert.AreEqual(c.CanCraft, e.Standing == RecipeStanding.Ready, e.Recipe.Id);
                Assert.AreEqual(c.Locked, e.Standing == RecipeStanding.Locked, e.Recipe.Id);
                if (!c.Locked) Assert.AreEqual(c.StationMissing, e.Standing == RecipeStanding.NoStation, e.Recipe.Id);
                Assert.AreEqual(e.Standing == RecipeStanding.OneShort, e.Lacks.Length > 0, e.Recipe.Id);
                if (e.Standing == RecipeStanding.Ready || e.Standing == RecipeStanding.OneShort || e.Standing == RecipeStanding.Short)
                    Assert.AreEqual(e.Standing == RecipeStanding.Ready ? 0 : e.Standing == RecipeStanding.OneShort ? 1 : 2, Math.Min(2, e.Short), e.Recipe.Id);
            }
            Assert.IsTrue(book.All.Any(e => e.Standing == RecipeStanding.Ready));

            // It only checks again when something it depends on changed.
            Assert.IsFalse(book.Refresh());
            int revision = book.Revision;
            g.World.Clock.Advance(1.0);
            Assert.IsFalse(book.Refresh(), "A look round that finds the same.");
            Assert.AreEqual(revision, book.Revision);
            Assert.IsTrue(g.Player.Inventory.TryAdd("rope", 1));
            Assert.IsTrue(book.Refresh());
            crate.Storage.ClearAll();
            g.World.Clock.Advance(1.0);
            Assert.IsTrue(book.Refresh(), "The hammer in the crate is gone.");
        }

        [Test]
        public void TheCraftingListIsSortedAndFiltered()
        {
            GameSession g = Bare();
            foreach (string item in new[] { "wood", "stone", "plant_fiber", "planks", "cloth" }) g.Player.Inventory.TryAdd(item, 8);
            RecipeBook book = g.RecipeBook;
            book.Refresh();
            var shown = new List<RecipeEntry>();
            book.Select("", null, "", false, false, shown);
            Assert.AreEqual(book.All.Count, shown.Count);
            for (int i = 1; i < shown.Count; i++) Assert.LessOrEqual(shown[i - 1].Standing, shown[i].Standing);

            string far = shown.Last().Recipe.Id;
            Assert.IsTrue(g.ToggleFavouriteRecipe(far));
            book.Select("", null, "", false, false, shown);
            Assert.AreEqual(far, shown[0].Recipe.Id, "A favourite stays on top.");
            book.Select("", null, "", false, true, shown);
            Assert.AreEqual(1, shown.Count);
            CollectionAssert.AreEqual(new[] { far }, Reload(g.World).Player.FavouriteRecipes);
            Assert.IsFalse(g.ToggleFavouriteRecipe(far));
            Assert.IsFalse(g.ToggleFavouriteRecipe("no such recipe"));

            book.Select("", null, "planks", false, false, shown);
            Assert.IsNotEmpty(shown);
            Assert.IsTrue(shown.All(e => e.Recipe.Inputs.Any(a => a.ItemId == "planks")));
            book.Select("", null, "hammer", false, false, shown);
            Assert.IsNotEmpty(shown, "A tool is used by the recipes that need it.");
            book.Select("", null, "", true, false, shown);
            Assert.IsTrue(shown.Count > 0 && shown.All(e => e.Standing == RecipeStanding.Ready));
            book.Select("Food", new[] { "soup" }, "", false, false, shown);
            Assert.IsTrue(shown.Count > 0 && shown.All(e => e.Group == "Food"));

            foreach (string group in RecipeGroups.All) Assert.IsTrue(book.All.Any(e => e.Group == group), group);
            CollectionAssert.IsEmpty(book.All.Where(e => e.Group == RecipeGroups.Other).Select(e => e.Recipe.Category).Distinct(), "Every category has a heading.");
        }

        // ------------------------------------------------------------------ looting by hand

        private static GameSession Looter(out Structure crate, params (string Item, int Quantity)[] things)
        {
            GameSession g = Bare();
            g.World.Settings.TimedLooting = true;
            g.Player.Inventory.ClearAll();
            crate = TestSupport.Build(g.World, "loot_crate", g.Player.Position + new Vec3(1.5f, 0f, 0f));
            crate.PlayerBuilt = false;
            crate.Storage.ClearAll();
            foreach ((string item, int quantity) in things) Assert.IsTrue(crate.Storage.TryAdd(item, quantity));
            return g;
        }

        private static float Work(GameSession g, float most = 60f)
        {
            float t = 0f;
            for (; g.Looting.Busy && t < most; t += 0.05f) g.Update(0.05);
            return t;
        }

        [Test]
        public void LootingTakesTimeByWeight()
        {
            GameSession g = Looter(out Structure crate, ("bandage", 2), ("stone", 10));
            Assert.IsTrue(g.Unsearched(crate.Storage.Id));
            Assert.AreEqual("unsearched", g.Loot(crate.Storage.Id, 0, g.Player.Inventory.Id, 2).Code);
            Assert.IsTrue(g.OpenStore(crate.Storage.Id).Ok);
            Assert.That(Work(g), Is.InRange(LootRules.SearchLeast - 0.01f, LootRules.SearchMost + 0.1f));
            Assert.IsFalse(g.Unsearched(crate.Storage.Id));
            Assert.AreEqual(1, g.World.Deeds[Deeds.Search]);
            Assert.IsTrue(g.OpenStore(crate.Storage.Id).Ok);
            Assert.IsFalse(g.Looting.Busy, "The second look takes no time.");

            ItemStack stones = crate.Storage.GetSlot(1);
            float seconds = LootRules.SecondsFor(TestSupport.Content.Items, stones, 10);
            Assert.AreEqual(LootRules.SecondsPerStack + LootRules.SecondsPerKg * Inventory.StackWeight(TestSupport.Content.Items, stones), seconds, 0.01f);
            Assert.Less(LootRules.SecondsFor(TestSupport.Content.Items, stones, 1), seconds);
            Assert.IsTrue(g.Loot(crate.Storage.Id, 1, g.Player.Inventory.Id, 10).Ok);
            TestSupport.Run(g, seconds * 0.5);
            Assert.AreEqual(0, g.Player.Inventory.Count("stone"), "Still in the crate.");
            Assert.AreEqual(seconds, seconds * 0.5f + Work(g), 0.2f);
            Assert.AreEqual(10, g.Player.Inventory.Count("stone"));
            Assert.AreEqual(LootRules.Noise, Loudest(g, g.Player.Position), 0.01f);

            // Everything, then all of it back.
            Assert.IsTrue(g.LootAll(crate.Storage.Id).Ok);
            Work(g);
            Assert.IsTrue(crate.Storage.IsEmpty);
            Assert.AreEqual("empty", g.LootAll(crate.Storage.Id).Code);
            for (int i = 0; i < g.Player.Inventory.SlotCount; i++)
                if (!g.Player.Inventory.GetSlot(i).IsEmpty) Assert.IsTrue(g.Loot(g.Player.Inventory.Id, i, crate.Storage.Id, 99).Ok);
            Assert.AreEqual(2, g.Looting.Moves.Count);
            Work(g);
            Assert.IsTrue(g.Player.Inventory.IsEmpty);
            Assert.AreEqual(2, crate.Storage.Count("bandage"));
        }

        [Test]
        public void SteppingAwayOrBeingHurtLosesNothing()
        {
            GameSession g = Looter(out Structure crate, ("bandage", 2), ("stone", 10), ("wood", 10));
            Vec3 at = g.Player.Position;
            Assert.IsTrue(g.OpenStore(crate.Storage.Id).Ok);
            g.Player.Position = at + new Vec3(-1.4f, 0f, 0f);
            TestSupport.Run(g, 0.2);
            Assert.IsTrue(g.Looting.Busy, "The first look counts from where it began.");
            g.Player.Position = at + new Vec3(-2.6f, 0f, 0f);
            TestSupport.Run(g, 0.2);
            Assert.IsFalse(g.Looting.Busy);
            Assert.IsTrue(g.Unsearched(crate.Storage.Id), "It was not looked through.");
            g.Player.Position = at;
            g.OpenStore(crate.Storage.Id);
            Work(g);

            Assert.IsTrue(g.LootAll(crate.Storage.Id).Ok);
            Assert.AreEqual(3, g.Looting.Moves.Count);
            Assert.IsTrue(g.Loot(crate.Storage.Id, 2, g.Player.Inventory.Id, 10).Ok, "Asked again, it is left out.");
            Assert.AreEqual(2, g.Looting.Moves.Count);
            g.DamagePlayer(5f, "a test");
            Assert.IsFalse(g.Looting.Busy);
            Assert.AreEqual(10, crate.Storage.Count("stone") + g.Player.Inventory.Count("stone"));
            Assert.IsTrue(g.LootAll(crate.Storage.Id).Ok);
            g.StopLooting();
            TestSupport.Run(g, 5.0);
            Assert.IsTrue(g.Player.Inventory.IsEmpty);

            // What was taken away meanwhile, or does not fit, ends it without a fuss.
            Assert.IsTrue(g.LootAll(crate.Storage.Id).Ok);
            crate.Storage.ClearAll();
            Work(g);
            Assert.IsTrue(g.Player.Inventory.IsEmpty);
            Assert.IsTrue(crate.Storage.TryAdd("stone", 5));
            Assert.IsTrue(g.LootAll(crate.Storage.Id).Ok);
            g.Player.Vitals.Health = 0f;
            TestSupport.Run(g, 0.2);
            Assert.IsFalse(g.Looting.Busy);
            Assert.AreEqual("dead", g.LootAll(crate.Storage.Id).Code);
        }

        [Test]
        public void LootingIsInstantWithoutTheRuleAndInOldGames()
        {
            GameSession g = Looter(out Structure crate, ("bandage", 2));
            g.World.Settings.TimedLooting = false;
            Assert.IsTrue(g.OpenStore(crate.Storage.Id).Ok);
            Assert.IsFalse(g.Unsearched(crate.Storage.Id));
            Assert.IsTrue(g.LootAll(crate.Storage.Id).Ok);
            Assert.AreEqual(2, g.Player.Inventory.Count("bandage"));

            JObject env = SaveSerializer.ParseObject(SaveSerializer.Serialize(Looter(out _).World, "old", 1));
            var settings = (JObject)env["payload"]["World"]["Settings"];
            Assert.IsTrue(settings.Remove("TimedLooting"));
            env["checksum"] = SaveSerializer.Checksum((JObject)env["payload"]);
            Assert.IsFalse(SaveSerializer.Deserialize(env.ToString(), TestSupport.Content, new List<string>()).Settings.TimedLooting);
        }

        [Test]
        public void WhatIsDroppedLiesWhereTheViewFindsRoomForIt()
        {
            GameSession g = Bare();
            g.Player.Inventory.TryAdd("nails", 10);
            int slot = Enumerable.Range(0, g.Player.Inventory.SlotCount).First(i => g.Player.Inventory.GetSlot(i).ItemId == "nails");
            Assert.IsTrue(g.DropFromSlot(slot, 5).Ok);
            Vec3 ahead = g.World.Drops.Values.Single().Position;
            Assert.AreEqual(0.9f, Vec3.DistanceXZ(ahead, g.Player.Position), 0.01f, "an arm's length ahead when nothing says otherwise");

            // A cupboard stands 40 cm ahead: the drop stops short of it.
            g.RestingPlace = (feet, wanted) =>
            {
                Assert.AreEqual(0f, Vec3.Distance(feet, g.Player.Position), 0.001f);
                Assert.AreEqual(0f, Vec3.Distance(wanted, ahead), 0.001f);
                return feet + (wanted - feet) * 0.4f;
            };
            Assert.IsTrue(g.DropFromSlot(slot, 5).Ok);
            Vec3 near = g.World.Drops.Values.Select(d => d.Position).OrderBy(p => Vec3.DistanceXZ(p, g.Player.Position)).First();
            Assert.AreEqual(0.36f, Vec3.DistanceXZ(near, g.Player.Position), 0.01f);
        }

        [Test]
        public void AHalfSearchedCupboardIsRememberedAsSuch()
        {
            GameSession g = Bare();
            g.World.Settings.TimedLooting = true;
            Assert.IsTrue(g.UseFitting("kitchen", "plan:fitting:1:kitchen", g.Player.Position, out Inventory store).Ok);
            Assert.IsTrue(g.OpenStore(store.Id).Ok);
            var resumed = new GameSession(TestSupport.Content, Reload(g.World));
            Assert.IsTrue(resumed.Unsearched(store.Id));
            Assert.IsFalse(resumed.Looting.Busy);
            Work(g);
            Assert.IsFalse(new GameSession(TestSupport.Content, Reload(g.World)).Unsearched(store.Id));
        }
    }
}
