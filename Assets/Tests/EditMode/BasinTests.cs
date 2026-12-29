using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>World version 3: the 64 km Kessel Basin, generated in chunks around the survivor.</summary>
    public sealed class BasinTests
    {
        private const int Seed = 20261107;

        private static GameSession NewBasinGame()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            return NewGameFactory.Create(TestSupport.Content, Seed, settings);
        }

        [Test]
        public void TheRailwaysOfTheBasin_EndAtBufferStopsOnClearGround()
        {
            WorldLayout layout = WorldGenerator.Generate(Seed, 3, 3);
            List<RoadPath> lines = layout.Roads.Where(r => r.Rail && r.Points[0].X > 2048f).ToList();
            Assert.AreEqual(3, lines.Count);
            foreach (RoadPath line in lines)
            {
                Vec3 end = line.Points[line.Points.Count - 1];
                var c = new ChunkContent(WorldLayout.ChunkOf(end.X), WorldLayout.ChunkOf(end.Z));
                layout.Chunks.Populate(layout, c);
                PropPlacement stop = c.Props.Single(p => p.Kind == BasinWorld.RailEndKind);
                Assert.AreSame(stop, c.Props[c.Props.Count - 1], "After all that stood there already");
                Assert.Less(Vec3.DistanceXZ(stop.Position, end), 0.05f);
                float rise = (float)Math.Tan(stop.Pitch * Math.PI / 180);
                Vec3 beyond = end + WorldGenerator.Rotate(new Vec3(0f, 0f, 1.4f), stop.Yaw), before = end - WorldGenerator.Rotate(new Vec3(0f, 0f, 6f), stop.Yaw);
                Assert.Less(line.Points.Zip(line.Points.Skip(1), (a, b) => WorldLayout.DistanceToSegmentXZ(before.X, before.Z, a, b, out _)).Min(), 0.6f, "It faces away from the track");
                Assert.That(layout.HeightAt(beyond.X, beyond.Z), Is.InRange(stop.Position.Y + 1.4f * rise - 0.12f, stop.Position.Y + 1.4f * rise + 0.3f), "Its ballast runs out on the ground at " + end);
                // The line to the docks stops on the open ground of a park.
                foreach (PropPlacement p in c.Blocks.Concat(c.Props).Where(p => p != stop && p.Kind != "rail" && p.Kind != "city_park"))
                    Assert.IsFalse(FleetRules.Touch(stop.Position, stop.Yaw, 1.7f, 1.5f, p.Position, p.Yaw, p.Size.X * 0.5f, p.Size.Z * 0.5f), $"{p.Kind} at {end}");
                Assert.IsFalse(c.Nodes.Any(n => Vec3.DistanceXZ(n.Position, end) < 2f) || c.Vehicles.Any(v => Vec3.DistanceXZ(v.Position, end) < 5f));
            }
            var centre = new ChunkContent(WorldLayout.ChunkOf(lines[0].Points[0].X), WorldLayout.ChunkOf(lines[0].Points[0].Z));
            layout.Chunks.Populate(layout, centre);
            Assert.IsFalse(centre.Props.Any(p => p.Kind == BasinWorld.RailEndKind), "The lines go on from one another where they meet");
        }

        [Test]
        public void Basin_CedarRiseParcelRevision_PreservesOldSavesAndBuildsPairedHomes()
        {
            GameSession game = NewBasinGame();
            Assert.AreEqual(WorldGenerator.CurrentBasinParcelRevision, game.World.Settings.BasinParcelRevision);
            var oldSave = WorldStateMapper.ToDto(game.World);
            oldSave.Settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            oldSave.Settings.WorldVersion = 3;
            Assert.AreEqual(0, oldSave.Settings.BasinParcelRevision);
            WorldLayout restored = WorldStateMapper.FromDto(oldSave, TestSupport.Content, new List<string>()).Layout;
            var widths = new HashSet<float>();
            var oldWidths = new HashSet<float>();
            for (int z = 43; z <= 44; z++)
                for (int x = 53; x <= 54; x++)
                {
                    foreach (var b in restored.EnsureChunk(x, z).Blocks.Where(b => b.Kind == "city_semi"))
                        oldWidths.Add(BuildingPlans.ShapeOf(b).Width);
                    foreach (var b in game.World.Layout.EnsureChunk(x, z).Blocks.Where(b => b.Kind == "city_semi"))
                    {
                        var shape = BuildingPlans.ShapeOf(b);
                        if (!widths.Add(shape.Width) || shape.Width < 14.4f) continue;
                        var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                        Assert.IsEmpty(BuildingPlanValidator.Check(plan), plan.Name);
                        Assert.AreEqual(2, plan.Stairs.Count, plan.Name);
                        Assert.AreEqual(2, plan.Fixtures.Count(f => f.Key.EndsWith("door:entrance", StringComparison.Ordinal)), plan.Name);
                    }
                }
            Assert.IsTrue(oldWidths.Any(w => Math.Abs(w - 10.8f) < 0.01f));
            Assert.IsTrue(oldWidths.All(w => w < 14.4f));
            Assert.GreaterOrEqual(widths.Count(w => w >= 14.4f), 2);
        }

        [Test]
        public void Basin_RevisionThree_RegionalKitsKeepOriginalStorageKeys()
        {
            Dictionary<string, ContainerSeed> Inventory(int revision)
            {
                var world = WorldGenerator.Generate(Seed, 3, revision);
                var result = new Dictionary<string, ContainerSeed>();
                int side = WorldLayout.ChunkOf(BasinWorld.BlockSize);
                for (int z = 0; z < side; z++)
                    for (int x = 0; x < side; x++)
                        foreach (var item in world.EnsureChunk(x, z).Containers)
                            if (item.Key.StartsWith("r:c", StringComparison.Ordinal))
                                result.Add(item.Key, item);
                return result;
            }
            // The road refit changed the parcel list. Each contract owns its own source indices.
            List<ContainerSeed> Additions(int revision)
            {
                var source = WorldGenerator.GenerateBasinRegion(Seed, revision).Containers;
                var fitted = Inventory(revision);
                Assert.IsNotEmpty(source);
                for (int i = 0; i < source.Count; i++)
                {
                    string key = "r:c" + i;
                    var current = fitted[key];
                    Assert.AreEqual(source[i].DefId, current.DefId, key);
                    Assert.AreEqual(source[i].LootTable, current.LootTable, key);
                    Assert.AreEqual(source[i].PoiId, current.PoiId, key);
                    if (revision < 3) Assert.AreEqual(source[i].Position, current.Position, key);
                    fitted.Remove(key);
                }
                return fitted.Values.ToList();
            }
            Assert.IsEmpty(Additions(2));
            var additions = Additions(3);
            Assert.IsTrue(additions.All(c => c.Key.StartsWith("r:c3:", StringComparison.Ordinal)));
            Assert.IsTrue(additions.Any(c => c.PoiId == "gas" && c.DefId == "loot_counter"));
            Assert.IsTrue(additions.Any(c => c.PoiId == "millbrook" && c.DefId == "loot_desk"));
            Assert.AreEqual(4, additions.Count(c => c.PoiId == "millbrook" && c.DefId == "stove"));
        }

        [Test]
        public void Basin_RevisionThree_CottageBathroomUsesStableKeysAndKeepsTheOldPackage()
        {
            var game = NewBasinGame();
            var world = game.World;
            var keys = new HashSet<string>();
            int count = 0;
            foreach (var at in new[] { (0, 0), (27, 17), (56, 83), (81, 95) })
            {
                var c = world.Layout.EnsureChunk(at.Item1, at.Item2);
                foreach (var home in c.Props.Where(p => p.Kind == "house"))
                {
                    string key = CottageBathroom.Key(home);
                    Assert.IsTrue(keys.Add(key));
                    Assert.AreEqual(3, home.InteriorRevision);
                    Assert.AreEqual(8f, home.Size.X);
                    Assert.AreEqual(6f, home.Size.Z);
                    var door = c.Fixtures.Single(f => f.Key == key + ":door");
                    var sink = c.Fixtures.Single(f => f.Key == key + ":basin");
                    Assert.AreEqual("door_interior", door.DefId);
                    Assert.AreEqual("loot_sink", sink.DefId);
                    Assert.AreEqual("bathroom", sink.LootTable);
                    var location = WorldGenerator.Rotate(door.Position - home.Position, -home.Yaw);
                    Assert.AreEqual(CottageBathroom.WallX, location.X, .01f);
                    Assert.AreEqual(CottageBathroom.DoorZ, location.Z, .01f);
                    count++;
                }
            }
            Assert.Greater(count, 4);
            var doorState = world.Structures.Values.First(o => o.SeedKey.StartsWith("bath:", StringComparison.Ordinal) &&
                o.DefId == "door_interior");
            string basinKey = doorState.SeedKey.Substring(0, doorState.SeedKey.Length - 4) + "basin";
            var basin = world.Structures.Values.Single(o => o.SeedKey == basinKey);
            Assert.NotNull(basin.Storage);
            world.Player.Position = doorState.Position + new Vec3(1, 0, 0);
            Assert.IsTrue(game.ToggleDoor(doorState.Id).Ok);
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(world, "bath", 1), TestSupport.Content, new List<string>());
            Assert.IsTrue(loaded.Settings.HasCottageUpgrades());
            Assert.IsTrue(loaded.Structures[doorState.Id].DoorOpen);
            Assert.AreEqual(basinKey, loaded.Structures[basin.Id].SeedKey);
            Assert.NotNull(loaded.Structures[basin.Id].Storage);

            var old = WorldStateMapper.ToDto(world);
            old.Structures.RemoveAll(o => o.SeedKey.StartsWith("bath:", StringComparison.Ordinal));
            old.Settings.BasinContent = GameSettings.FirstParcelThreeContent;
            var restored = WorldStateMapper.FromDto(old, TestSupport.Content, new List<string>());
            var earlier = restored.Layout.EnsureChunk(27, 17);
            Assert.IsTrue(earlier.Props.Any(p => p.Kind == "house"));
            Assert.IsFalse(earlier.Fixtures.Any(f => f.Key.StartsWith("bath:", StringComparison.Ordinal)));
            Assert.IsFalse(earlier.Props.Any(p => p.Kind == "house" && p.InteriorRevision >= 3));
        }

        [Test]
        public void Basin_LinksKeepOldCottagesAndEveryParcelAndJoinExistingWays()
        {
            var game = NewBasinGame();
            Assert.IsTrue(game.World.Settings.HasDistrictLinks());
            var dto = WorldStateMapper.ToDto(game.World);
            dto.Settings.BasinContent = GameSettings.CottageContent;
            var old = WorldStateMapper.FromDto(dto, TestSupport.Content, new List<string>());
            Assert.IsFalse(old.Settings.HasDistrictLinks());
            Assert.IsTrue(old.Settings.HasCottageUpgrades());
            var current = game.World.Layout;
            foreach (var entry in new Dictionary<string, int>
            {
                ["atlas_market"] = 14, ["atlas_quay"] = 1, ["centre_air"] = 12,
                ["centre_civic"] = 6, ["centre_cross"] = 4, ["centre_depot"] = 5
            })
            {
                var poi = current.Pois.Single(p => p.Id == entry.Key);
                int x = WorldLayout.ChunkOf(poi.Center.X), z = WorldLayout.ChunkOf(poi.Center.Z);
                var chunk = current.EnsureChunk(x, z);
                var before = old.Layout.EnsureChunk(x, z);
                Assert.AreEqual(before.Streets.Count + entry.Value, chunk.Streets.Count, entry.Key);
                CollectionAssert.AreEqual(before.Blocks.Select(BuildingPlans.CityBlockPlanId), chunk.Blocks.Select(BuildingPlans.CityBlockPlanId));
                if (entry.Key == "centre_air") Assert.AreEqual(6, chunk.Streets.Count(r => r.Airside));
                if (entry.Key.StartsWith("centre_", StringComparison.Ordinal))
                {
                    var freight = chunk.Fixtures.Where(o => o.Key.StartsWith("freight:", StringComparison.Ordinal)).ToList();
                    Assert.AreEqual(entry.Key == "centre_air" ? 2 : 1, freight.Count);
                    foreach (var crate in freight)
                    {
                        Assert.IsTrue(TestSupport.Content.LootTables.ContainsKey(crate.LootTable));
                        Assert.IsFalse(before.Fixtures.Any(o => o.Key == crate.Key));
                        foreach (var b in chunk.Blocks)
                        {
                            var delta = WorldGenerator.Rotate(crate.Position - b.Position, -b.Yaw);
                            Assert.IsTrue(Math.Abs(delta.X) > b.Size.X / 2 + .75f || Math.Abs(delta.Z) > b.Size.Z / 2 + .75f, crate.Key);
                        }
                    }
                }
                if (!entry.Key.StartsWith("atlas_", StringComparison.Ordinal)) continue;
                foreach (var link in chunk.Streets.Skip(before.Streets.Count))
                {
                    Assert.IsTrue(link.FootOnly);
                    foreach (var end in link.Points)
                        Assert.IsTrue(before.Streets.Any(r => Enumerable.Range(1, r.Points.Count - 1).Any(i =>
                            WorldLayout.DistanceToSegmentXZ(end.X, end.Z, r.Points[i - 1], r.Points[i], out _) < .02f)), entry.Key + " " + end);
                }
            }
        }

        [TestCase(Seed)]
        [TestCase(737)]
        [TestCase(47317)]
        public void Basin_AldwaterDeckMeetsDryLandAndOpenWater(int seed)
        {
            var layout = WorldGenerator.Generate(seed, 3, 3);
            int landings = 0;
            foreach (int x in new[] { 101, 103 })
            {
                var chunk = layout.EnsureChunk(x, 52);
                var dock = chunk.Props.SingleOrDefault(o => o.Kind == "landing");
                if (dock == null) continue;
                landings++;
                Vec3 p = dock.Position;
                Assert.IsTrue(layout.WaterAt(p.X, p.Z - 17, out float water));
                Assert.Greater(p.Y, water);
                Assert.IsFalse(layout.WaterAt(p.X, p.Z + 21, out _));
                Assert.Less(Math.Abs(layout.HeightAt(p.X, p.Z + 21) - p.Y), .25f);
                Assert.IsTrue(chunk.Streets.Any(r => r.FootOnly && Vec3.DistanceXZ(r.Points.Last(), p + new Vec3(0, 0, 21)) < .1f));
                var crate = chunk.Fixtures.Single(o => o.Key == "freight:landing:" + x);
                Assert.AreEqual(p.Y, crate.Position.Y);
                Assert.Less(Math.Abs(crate.Position.X - p.X), dock.Size.X * .5f - .75f);
            }
            Assert.GreaterOrEqual(landings, seed == Seed ? 2 : 1);
        }

        [Test]
        public void Basin_FittedStorageSurvivesReloadWithoutRemoteOrCrossFloorTransfers()
        {
            var game = NewBasinGame();
            Vec3 at = game.Player.Position;
            Assert.IsTrue(game.UseFitting("desk", "a:desk", at, out var desk).Ok);
            desk.ClearAll(); // whatever was found in it
            Assert.IsTrue(desk.TryAdd("bandage", 1));
            Assert.IsTrue(game.UseFitting("desk", "b:desk", at, out var other).Ok);
            Assert.AreNotEqual(desk.Id, other.Id);
            var save = SaveSerializer.Serialize(game.World, "desk", 1);
            var restored = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(save, TestSupport.Content, new List<string>()));
            Assert.IsTrue(restored.UseFitting("desk", "a:desk", at, out var kept).Ok);
            Assert.AreEqual(desk.Id, kept.Id);
            Assert.AreEqual(1, kept.Count("bandage"));
            Assert.AreEqual(2, restored.World.FittedStores.Count);
            restored.Player.Position = at + new Vec3(0, 3, 0);
            Assert.IsFalse(restored.CanAccess(kept.Id, out _));
            Assert.IsFalse(restored.Transfer(kept.Id, 0, restored.Player.Inventory.Id, 1).Ok);
            restored.Player.Position = at + new Vec3(6, 0, 0);
            Assert.IsFalse(restored.UseFitting("desk", "a:desk", at, out _).Ok);
            restored.Player.Position = at;
            Assert.IsTrue(restored.Transfer(kept.Id, 0, restored.Player.Inventory.Id, 1).Ok);
            Assert.IsTrue(kept.IsEmpty);
        }

        [Test]
        public void Basin_WashingConsumesWaterAndRestAndCraftingRequireProximity()
        {
            var g = NewBasinGame();
            Vec3 at = g.Player.Position;
            var v = g.Player.Vitals;
            var bag = g.Player.Inventory;
            bag.ClearAll();
            v.Bladder = 90f;
            v.Hygiene = 50f;
            Assert.IsTrue(g.UseFitting("toilet", null, at, out _).Ok);
            Assert.AreEqual(0, v.Bladder);
            Assert.IsFalse(g.UseFitting("shower", null, at, out _).Ok);
            Assert.AreEqual(46, v.Hygiene);
            Assert.IsTrue(bag.TryAdd("water_bottle", 2));
            Assert.IsTrue(g.UseFitting("shower", null, at, out _).Ok);
            Assert.AreEqual(100, v.Hygiene);
            Assert.IsFalse(g.UseFitting("bathtub", null, at, out _).Ok);
            Assert.AreEqual(1, bag.Count("water_bottle"));
            g.Worn.SetSlotRaw(0, new ItemStack("bandage", 1, state: new ItemState(dirt: .7f)));
            Assert.IsTrue(g.UseFitting("washer", null, at, out _).Ok);
            Assert.AreEqual(0f, g.Worn.GetSlot(0).State.Dirt);
            Assert.AreEqual(1f, g.Worn.GetSlot(0).State.Wet);
            Assert.AreEqual(2, bag.Count("empty_bottle"));
            v.Stamina = 25;
            Assert.IsTrue(g.UseFitting("sofa", null, at, out _).Ok);
            Assert.AreEqual(25, v.Stamina, "resting takes a moment");
            TestSupport.Run(g, GameSession.RestDuration + 1, .25);
            Assert.GreaterOrEqual(v.Stamina, 50);
            Assert.IsTrue(g.UseFitting("workbench", null, at, out _).Ok);
            Assert.IsTrue(g.StationsInRange().Contains("workbench"));
            g.Player.Position = at + new Vec3(100, 0, 0);
            Assert.IsFalse(g.StationsInRange().Contains("workbench"));
            float rested = v.Stamina;
            Assert.IsFalse(g.UseFitting("bed", null, at, out _).Ok);
            Assert.AreEqual(rested, v.Stamina);
            Assert.IsFalse(g.Resting);
        }

        [Test]
        public void Basin_RevisionThree_AccessPathsJoinBothStreetsWithoutReplacingParcels()
        {
            var old = WorldGenerator.Generate(Seed, 3, 3, cottageUpgrades: false);
            var current = WorldGenerator.Generate(Seed, 3, 3);
            var mill = current.EnsureChunk(0, 0);
            var walk = mill.Streets.Single(r => r.FootOnly && r.Points[0].X == 209f);
            Assert.AreEqual(2f, walk.Width);
            Assert.AreEqual(314.8f, walk.Points[0].Z);
            var end = walk.Points.Last();
            Assert.AreEqual(264f - (end.X - 200f) * 6f / 62f, end.Z, .001f);
            Assert.IsFalse(old.EnsureChunk(0, 0).Streets.Any(r => r.FootOnly && r.Points[0].X == 209f));

            var bank = current.EnsureChunk(56, 83);
            var before = old.EnsureChunk(56, 83);
            var junction = new Vec3(29009.73f, 0, 42654.25f);
            var path = bank.Streets.Single(r => r.FootOnly && Vec3.DistanceXZ(r.Points[0], junction) < 1f);
            Assert.AreEqual(2f, path.Width);
            Assert.Less(Vec3.DistanceXZ(path.Points.Last(), new Vec3(28951.3f, 0, 42666.44f)), 1.5f);
            Assert.IsFalse(before.Streets.Any(r => r.FootOnly && Vec3.DistanceXZ(r.Points[0], junction) < 1f));
            CollectionAssert.AreEqual(before.Blocks.Select(BuildingPlans.CityBlockPlanId), bank.Blocks.Select(BuildingPlans.CityBlockPlanId));
            var home = BuildingPlans.PlaceCityBlock(bank.Blocks.Single(b => BuildingPlans.CityBlockPlanId(b) ==
                "cb|city_semi|28952_42683|14.4|7.8|10.8|4|3"));
            var front = home.Plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", StringComparison.Ordinal));
            Assert.Less(Vec3.DistanceXZ(path.Points.Last(), home.ToWorld(front.X, front.Z, 0)), 13f);
        }

        [Test]
        public void Basin_RevisionThree_ClinicDeskKeepsTheSupplyCrateAccessible()
        {
            var world = WorldGenerator.Generate(Seed, 3, 3);
            var sector = world.EnsureChunk(WorldLayout.ChunkOf(14050), WorldLayout.ChunkOf(8880));
            var clinics = sector.Props.Where(p => p.Kind == "clinic").ToArray();
            Assert.IsNotEmpty(clinics);
            foreach (var clinic in clinics)
            {
                var bodies = new Dictionary<string, FurnitureBox>();
                var uses = new Dictionary<string, FurnitureBox>();
                foreach (var item in sector.Containers)
                {
                    Vec3 p = WorldGenerator.Rotate(item.Position - clinic.Position, -clinic.Yaw);
                    if (Math.Abs(p.X) >= clinic.Size.X / 2 || Math.Abs(p.Z) >= clinic.Size.Z / 2) continue;
                    var (width, depth) = FurnitureBox.Dimensions(item.DefId);
                    int side = (int)Math.Round((item.Yaw - clinic.Yaw) / 90) & 3;
                    var box = FurnitureBox.Body(p.X, p.Z, width, depth, side);
                    bodies[item.DefId] = box;
                    uses[item.DefId] = box.Approach(side);
                }
                var desk = bodies["loot_desk"];
                Assert.IsFalse(desk.Hits(uses["loot_crate"], .1f));
                Assert.IsFalse(desk.Hits(bodies["loot_sink"], .1f));
                Assert.IsFalse(uses["loot_desk"].Hits(bodies["loot_crate"]));
            }
        }

        [Test]
        public void Basin_RevisionThree_MeasuresAllInteractiveFurnitureAgainstCatalogue()
        {
            foreach (string id in new[] { "stove", "bed", "bed_double", "loot_counter", "loot_shelf", "loot_drawers",
                "loot_cabinet", "loot_wardrobe", "loot_fridge", "loot_locker", "loot_medcab", "loot_sink",
                "loot_bookshelf", "loot_desk", "loot_crate", "loot_toolbox" })
            {
                var definition = TestSupport.Content.Building(id);
                var size = FurnitureBox.Dimensions(id);
                Assert.AreEqual(definition.SizeX, size.Width, .001f, id);
                Assert.AreEqual(definition.SizeZ, size.Depth, .001f, id);
                Assert.AreEqual(Math.Max(1f, definition.SizeY), FurnitureBox.Height(id), .001f, id);
            }
        }

        [Test]
        public void Basin_RevisionThree_PublicFittingsRespectDoorsAndServiceAreas()
        {
            var layout = WorldGenerator.Generate(Seed, 3, 3);
            var kinds = new HashSet<string>();
            foreach (var poi in layout.Pois.Where(p => p.Id.StartsWith("centre_", StringComparison.Ordinal)))
            {
                var c = layout.EnsureChunk(WorldLayout.ChunkOf(poi.Center.X), WorldLayout.ChunkOf(poi.Center.Z));
                foreach (var b in c.Blocks.Where(o => o.PoiId == poi.Id && (o.Variant >> 4) != 0))
                {
                    var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                    foreach (var d in plan.Decor)
                    {
                        kinds.Add(d.Kind);
                        if (d.TryVolume(out _)) Assert.AreNotEqual(FittingAction.None, GameSession.ActionFor(d.Kind), d.Kind);
                    }
                    foreach (var room in plan.Rooms.Where(r => r.Function == "suite"))
                        Assert.IsEmpty(RoomInspection.Check(plan, room), plan.Id + " " + room.Name);
                }
            }
            CollectionAssert.IsSubsetOf(new[] { "reading", "display", "workbench", "trolley" }, kinds);
        }

        [Test]
        public void Basin_RevisionThree_GridIdentitySurvivesSubCentimetreVariation()
        {
            var site = new PropPlacement
            {
                Kind = "city_tower",
                PoiId = "kesselmouth",
                InteriorRevision = 3,
                Position = new Vec3(38710.832f, 0, 32330.35f),
                Size = new Vec3(34.2f, 217, 32.4f)
            };
            var before = BuildingPlans.CityBlockPlanId(site);
            site.Position = new Vec3(38710.84f, 0, 32330.35f);
            Assert.AreEqual(before, BuildingPlans.CityBlockPlanId(site));
            site.InteriorRevision = 0;
            Assert.AreNotEqual(before, BuildingPlans.CityBlockPlanId(site));
        }

        [Test]
        public void Basin_RevisionThree_CompactKitchensKeepWorkSurfacesAndDoorwayClear()
        {
            var layout = WorldGenerator.Generate(Seed, 3, 3);
            int inspected = 0;
            // Outlying residential blocks in the fixed census, away from the tower district.
            foreach (var (x, z) in new[] { (45, 43), (74, 30) })
            {
                var c = layout.EnsureChunk(x, z);
                foreach (var home in c.Props.Where(p => p.Kind == "house" && p.PoiId == "kesselmouth"))
                {
                    var kitchen = new PlanRoom { X0 = -3.8f, X1 = -.06f, Z0 = -2.8f, Z1 = -.74f, Function = "kitchen-diner" };
                    var plan = new BuildingPlan();
                    foreach (var item in c.Containers)
                    {
                        Vec3 at = WorldGenerator.Rotate(item.Position - home.Position, -home.Yaw);
                        if (at.X < -4 || at.X > 0 || at.Z < -3 || at.Z > -.68f) continue;
                        plan.Fixtures.Add(new PlanFixture { DefId = item.DefId, X = at.X, Z = at.Z, Yaw = item.Yaw - home.Yaw });
                    }
                    Assert.IsEmpty(RoomInspection.Check(plan, kitchen), $"Compact kitchen in sector {x},{z}");
                    inspected++;
                }
            }
            Assert.GreaterOrEqual(inspected, 16);
        }

        [TestCase(Seed)]
        [TestCase(737)]
        public void Basin_RevisionThree_DwellingsHaveIndependentBathroomsAndClearFurniture(int seed)
        {
            var layout = WorldGenerator.Generate(seed, 3, 3);
            var cross = layout.Pois.Single(p => p.Id == "centre_cross");
            var c = layout.EnsureChunk(WorldLayout.ChunkOf(cross.Center.X), WorldLayout.ChunkOf(cross.Center.Z));
            var b = c.Blocks.First(o => o.PoiId == cross.Id && (o.Variant >> 4) == (int)Programme.Flats);
            var p = BuildingPlans.PlaceCityBlock(b).Plan;
            Assert.IsTrue(p.Id.EndsWith("|3", StringComparison.Ordinal));
            Assert.IsNull(BuildingPlans.LocateCityBlock(layout, p.Id.Substring(0, p.Id.Length - 2)));
            Assert.Greater(p.Rooms.Count(r => r.Function == "bedroom"), 0);
            Assert.AreEqual(p.Rooms.Count(r => r.Function == "living kitchen" || r.Function == "studio"),
                p.Rooms.Count(r => r.Function == "bathroom"));
            foreach (var door in p.Fixtures.Where(f => f.DefId == "door_interior" && f.Key.Contains(":door:")))
                Assert.AreEqual(door.Z > 0 ? 0f : 180f, door.Yaw, "open away from the common corridor");
            Assert.IsEmpty(BuildingPlanValidator.Check(p));
            foreach (var r in p.Rooms.Where(r => r.Function.Length > 0))
                Assert.IsEmpty(RoomInspection.Check(p, r), p.Id + " " + r.Name);
            // Corrupt a private test plan, never the cached descriptor shared across worlds.
            var test = new BuildingPlan();
            var room = new PlanRoom { X1 = 5, Z1 = 5, Function = "utility" };
            test.Decor.Add(new PlanDecor { Kind = "washer", X = 1, Z = 1 });
            test.Fixtures.Add(new PlanFixture { DefId = "loot_sink", X = 1, Z = 1 });
            Assert.IsTrue(RoomInspection.Check(test, room).Any(issue => issue.Contains("overlaps")));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Basin_ParcelContract_AppliesToUnseenSectorsAndRejectsUnknownPackages(int revision)
        {
            var dto = WorldStateMapper.ToDto(NewBasinGame().World);
            dto.Settings.BasinParcelRevision = revision;
            dto.Settings.BasinContent = GameSettings.ContentForRevision(revision);
            var restored = WorldStateMapper.FromDto(dto, TestSupport.Content, new List<string>());
            var expected = WorldGenerator.Generate(Seed, 3, revision);
            string[] Keys(WorldLayout l, int x, int z) => l.EnsureChunk(x, z).Blocks
                .Select(BuildingPlans.CityBlockPlanId).ToArray();
            var a = Keys(expected, 53, 43);
            var b = Keys(expected, 78, 58);
            Assert.IsNotEmpty(a);
            CollectionAssert.AreEqual(b, Keys(restored.Layout, 78, 58));
            CollectionAssert.AreEqual(a, Keys(restored.Layout, 53, 43));
            dto.Settings.BasinContent = "unknown";
            Assert.Throws<SaveCorruptException>(() => WorldStateMapper.FromDto(dto, TestSupport.Content, new List<string>()));
        }

        [TestCase(Seed)]
        [TestCase(737)]
        [TestCase(47317)]
        public void Basin_Atlas_FitsOneOwnerWithReachableFrontages(int seed)
        {
            var layout = WorldGenerator.Generate(seed, 3);
            var districts = layout.Pois.Where(p => p.Id.StartsWith("atlas_", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(7, districts.Count);
            var plans = new HashSet<string>();
            var errors = new List<string>();
            foreach (var poi in districts)
            {
                var chunk = layout.EnsureChunk(WorldLayout.ChunkOf(poi.Center.X), WorldLayout.ChunkOf(poi.Center.Z));
                var buildings = chunk.Blocks.Where(b => b.Parcel != null).ToList();
                TestContext.WriteLine($"{poi.Name} {chunk.X},{chunk.Z}: {buildings.Count} fitted buildings");
                Assert.IsTrue(chunk.Streets.Any(r => r.SourceWay != 0));
                foreach (var b in buildings)
                {
                    var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                    Assert.IsTrue(plans.Add(plan.Id));
                    Assert.AreEqual(poi.Id, b.PoiId);
                    Assert.IsFalse(layout.CoarseWaterAt(b.Position.X, b.Position.Z, out _));
                    Assert.IsTrue(chunk.Streets.Any(r => r.SourceWay == b.Parcel.FrontageWay &&
                        WorldLayout.DistanceToSegmentXZ(b.Parcel.Access.X, b.Parcel.Access.Z, r.Points[0], r.Points[1], out _) < 0.02f));
                    foreach (string error in BuildingPlanValidator.Check(plan)) errors.Add($"{plan.Id} {error}");
                }
            }
            Assert.AreEqual(233, plans.Count);
            Assert.AreEqual(0, errors.Count, string.Join("\n", errors.Take(6)));
            Assert.IsFalse(WorldGenerator.Generate(seed, 3, 1).Pois.Any(p => p.Id.StartsWith("atlas_", StringComparison.Ordinal)));
        }

        [Test]
        public void Basin_PublicCentres_UseRealPlansFixturesAndIndependentFrontDoors()
        {
            var layout = WorldGenerator.Generate(Seed, 3);
            var programmes = new HashSet<Programme>();
            var keys = new HashSet<string>();
            var issues = new List<string>();
            foreach (var poi in layout.Pois.Where(p => p.Id.StartsWith("centre_", StringComparison.Ordinal)))
            {
                var c = layout.EnsureChunk(WorldLayout.ChunkOf(poi.Center.X), WorldLayout.ChunkOf(poi.Center.Z));
                foreach (var b in c.Blocks.Where(b => b.PoiId == poi.Id))
                {
                    var p = BuildingPlans.PlaceCityBlock(b).Plan;
                    programmes.Add(p.Use);
                    issues.AddRange(BuildingPlanValidator.Check(p));
                    foreach (var fixture in p.Fixtures)
                    {
                        Assert.IsTrue(keys.Add(fixture.Key), fixture.Key);
                        Assert.NotNull(TestSupport.Content.Building(fixture.DefId), fixture.DefId);
                        if (fixture.LootTable.Length > 0) Assert.IsTrue(TestSupport.Content.LootTables.ContainsKey(fixture.LootTable), fixture.LootTable);
                    }
                    Assert.IsTrue(p.Fixtures.Any(f => f.Key.EndsWith("door:entrance", StringComparison.Ordinal)), p.Id);
                }
                if (poi.Id == "centre_air") Assert.IsTrue(c.Streets.Any(r => r.StreetClass == "runway" && !r.HasPavements));
            }
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(Programme)), programmes);
            Assert.AreEqual(0, issues.Count, string.Join("\n", issues.Take(8)));
        }

        [Test]
        public void Basin_EvictionDropsOnlyDerivedDataAndRecreatesIdenticalFixtures()
        {
            var game = NewBasinGame();
            var layout = game.World.Layout;
            var player = game.World.Player.Position;
            var poi = layout.Pois.Single(p => p.Id == "centre_cross");
            int x = WorldLayout.ChunkOf(poi.Center.X), z = WorldLayout.ChunkOf(poi.Center.Z);
            int roads = layout.Roads.Count;
            long bytes = layout.DescriptorBytes;
            var c = layout.EnsureChunk(x, z);
            var b = c.Blocks.First(o => (o.Variant >> 4) == (int)Programme.Store);
            var placed = BuildingPlans.PlaceCityBlock(b);
            int before = layout.GeneratedChunkCount;
            Assert.AreEqual(placed.Plan.Id, BuildingPlans.LocateCityBlock(layout, placed.Plan.Id)?.Plan.Id);
            Assert.IsNull(BuildingPlans.LocateCityBlock(layout, "cb|city_tower|NaN_0|1|2|3|0"));
            Assert.IsNull(BuildingPlans.LocateCityBlock(layout, "cb|city_tower|0_0|1|2|3|999"));
            Assert.AreEqual(before, layout.GeneratedChunkCount);
            game.City.Activate(placed);
            game.City.SeedFloors(placed, 0, 0);
            string key = placed.Plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", StringComparison.Ordinal)).Key;
            var door = game.World.Structures.Values.Single(o => o.SeedKey == key);
            game.World.Player.Position = door.Position + new Vec3(0, 0, 1);
            var opened = game.ToggleDoor(door.Id);
            Assert.IsTrue(opened.Ok, opened.Message);
            Assert.IsTrue(door.DoorOpen);
            game.World.Player.Position = player;
            game.City.Deactivate(placed.Plan.Id);
            Assert.AreEqual(0, layout.TrimDescriptors(player, poi.Center, 1, 1), "Protect the camera");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(1, layout.TrimDescriptors(player, player, 1, 1));
                Assert.AreEqual(roads, layout.Roads.Count);
                Assert.AreEqual(bytes, layout.DescriptorBytes);
                Assert.IsNull(layout.GetChunk(x, z));
                var next = layout.EnsureChunk(x, z);
                var same = next.Blocks.Single(o => BuildingPlans.CityBlockPlanId(o) == placed.Plan.Id);
                game.City.SeedFloors(BuildingPlans.PlaceCityBlock(same), 0, 0);
                Assert.IsTrue(game.World.Structures.Values.Single(o => o.SeedKey == key).DoorOpen);
            }
        }

        [Test]
        public void Basin_BaggageRoom_PreservesMovedDamagedStorageAndDoorAcrossReentry()
        {
            var game = NewBasinGame();
            var world = game.World;
            var layout = world.Layout;
            var spawn = world.Player.Position;
            var poi = layout.Pois.Single(p => p.Id == "centre_air");
            int x = WorldLayout.ChunkOf(poi.Center.X), z = WorldLayout.ChunkOf(poi.Center.Z);
            var block = layout.EnsureChunk(x, z).Blocks.Single(b => (b.Variant >> 4) == (int)Programme.Terminal);
            var placed = BuildingPlans.PlaceCityBlock(block);
            game.City.Activate(placed);
            game.City.SeedFloors(placed, 0, 0);
            string prefix = placed.Plan.Id + ":f0:suite2:";
            var door = world.Structures.Values.Single(o => o.SeedKey == prefix + "door");
            var piece = world.Structures.Values.Single(o => o.SeedKey == prefix + "goods");
            var bag = piece.Storage;
            Assert.IsTrue(GameSession.CanSlide(piece));
            Assert.IsFalse(game.SlideStorage(bag.Id, 1, (_, __) => true).Ok);
            world.Player.Position = door.Position + new Vec3(0, 0, 1f);
            Assert.IsTrue(game.ToggleDoor(door.Id).Ok);
            world.Player.Position = piece.Position + WorldGenerator.Rotate(new Vec3(0, 0, 1.5f), piece.Yaw);
            if (bag.IsEmpty) Assert.IsTrue(bag.TryAdd("planks", 1));
            Assert.IsFalse(game.SlideStorage(bag.Id, 1, (_, __) => true).Ok);
            for (int i = 0; i < bag.SlotCount; i++)
            {
                var stack = bag.GetSlot(i);
                if (!stack.IsEmpty) Assert.IsTrue(bag.TryRemove(stack.ItemId, stack.Quantity));
            }
            Vec3 original = piece.Position;
            Assert.IsFalse(game.SlideStorage(bag.Id, 1, (_, __) => false).Ok);
            Assert.AreEqual(original, piece.Position);
            var result = game.SlideStorage(bag.Id, -1, (_, __) => true);
            Assert.IsTrue(result.Ok, result.Message);
            Assert.AreEqual(GameSession.SlideMetres, Vec3.DistanceXZ(original, piece.Position), .006f);
            piece.Health -= 17;
            world.Player.Position = spawn;
            game.City.Deactivate(placed.Plan.Id);
            game.City.Prune(spawn);
            Assert.IsTrue(layout.TrimDescriptors(spawn, spawn, 1, 1) > 0);
            Assert.IsNull(layout.GetChunk(x, z));
            var restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(world, "storage", 1), TestSupport.Content, new List<string>());
            var resumed = new GameSession(TestSupport.Content, restored);
            var returned = BuildingPlans.LocateCityBlock(restored.Layout, placed.Plan.Id);
            resumed.City.Activate(returned);
            Assert.AreEqual(0, resumed.City.SeedFloors(returned, 0, 0));
            var moved = restored.Structures.Values.Single(o => o.SeedKey == piece.SeedKey);
            Assert.AreEqual(piece.Id, moved.Id);
            Assert.AreEqual(bag.Id, moved.Storage.Id);
            Assert.IsTrue(moved.Storage.IsEmpty);
            Assert.AreEqual(piece.Health, moved.Health);
            Assert.Less(Vec3.DistanceXZ(moved.Position, piece.Position), .02f);
            Assert.IsTrue(restored.Structures[door.Id].DoorOpen);
            Assert.IsTrue(restored.StructuresNear(moved.Position, .2f).Contains(moved));
        }

        [Test]
        public void Basin_FullStreamingQueue_ReservesOneRequestForTheDestination()
        {
            var layout = WorldGenerator.Generate(Seed, 3);
            for (int x = 0; x < WorldLayout.MaxPendingChunks; x++)
                Assert.IsTrue(layout.RequestChunk(x, 0));
            int target = WorldLayout.MaxPendingChunks;
            Assert.IsFalse(layout.RequestChunk(target, 0));
            Assert.IsTrue(layout.RequestChunk(target, 0, destination: true));
            Assert.IsTrue(layout.RequestChunk(target, 0, destination: true), "Repeated probes share the same request");
            Assert.IsFalse(layout.RequestChunk(target + 1, 0, destination: true));
            Assert.AreEqual(target + 1, layout.PendingChunks);
            for (int x = 0; x <= target; x++) layout.EnsureChunk(x, 0);
            Assert.AreEqual(0, layout.PendingChunks);
        }

        [Test]
        public void Basin_ConcurrentHeightReaders_ShareTheColdBuildAndCanRetryAFailure()
        {
            var layout = WorldGenerator.Generate(Seed, 3);
            var source = new CountingHeightSource(layout.Chunks);
            var heights = new TiledHeightField(source, layout.ChunksAcross, layout.MaxHeight);
            Assert.Throws<InvalidOperationException>(() => heights.Tile(73, 60));
            Assert.IsFalse(heights.IsCached(73, 60));
            const int readers = 8;
            using (var start = new Barrier(readers))
            {
                var tasks = Enumerable.Range(0, readers).Select(_ => Task.Factory.StartNew(() =>
                {
                    if (!start.SignalAndWait(TimeSpan.FromSeconds(15))) throw new TimeoutException();
                    return heights.Tile(73, 60);
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
                Task.WaitAll(tasks);
                Assert.IsTrue(tasks.All(t => ReferenceEquals(tasks[0].Result, t.Result)));
            }
            Assert.AreEqual(2, source.Calls, "One failed attempt and one shared retry");
            Assert.AreEqual(1, heights.TilesBuilt);
        }

        [Test]
        public void HeightScratchDoesNotLeakAcrossSectorsOrConcurrentReaders()
        {
            var source = WorldGenerator.Generate(20261107, 3, 3).Chunks;
            float[] Height(int x, int z)
            {
                var h = new float[513 * 513];
                source.BuildTile(x, z, 513, 1, h);
                return h;
            }
            var a = Height(79, 55);
            Height(28, 87);
            var b = Height(81, 95);
            var first = Task.Run(() => Height(79, 55));
            var second = Task.Run(() => Height(81, 95));
            var third = Height(79, 55);
            Assert.IsTrue(a.AsSpan().SequenceEqual(first.Result));
            Assert.IsTrue(b.AsSpan().SequenceEqual(second.Result));
            Assert.IsTrue(a.AsSpan().SequenceEqual(third));
        }

        [Test]
        public void FastHeightSamplingMatchesCanonicalCornersAcrossEveryTileEdge()
        {
            var height = WorldGenerator.Generate(20261107, 3, coast: true).Height;
            // Sample interior cells and both sides of every shared seam, including world limits.
            float[] offsets = { -1.25f, -.875f, -.25f, 0, .125f, .75f, 14.375f };
            int count = 0;
            for (int tile = 0; tile <= 20; tile++)
                foreach (float dx in offsets)
                    foreach (float dz in offsets)
                    {
                        float x = tile * 512 + dx, z = (20 - tile) * 512 + dz;
                        int u = (int)Math.Floor(x), v = (int)Math.Floor(z);
                        float Bottom(int row)
                        {
                            float left = height.Get(u, row);
                            return left + (height.Get(u + 1, row) - left) * (x - u);
                        }
                        float low = Bottom(v);
                        Assert.AreEqual(low + (Bottom(v + 1) - low) * (z - v), height.Sample(x, z));
                        count++;
                    }
            Assert.AreEqual(1029, count);
        }

        private sealed class CountingHeightSource : IChunkSource
        {
            private readonly IChunkSource _inner;
            public int Calls;
            public CountingHeightSource(IChunkSource inner) => _inner = inner;
            public float CoarseHeight(float x, float z) => _inner.CoarseHeight(x, z);
            public float MapHeight(float x, float z) => _inner.MapHeight(x, z);
            public void Populate(WorldLayout layout, ChunkContent chunk) => _inner.Populate(layout, chunk);
            public void BuildTile(int x, int z, int resolution, float cell, float[] heights)
            {
                if (Interlocked.Increment(ref Calls) == 1) throw new InvalidOperationException("First build failed");
                _inner.BuildTile(x, z, resolution, cell, heights);
            }
        }

        private static void TravelTo(GameSession s, float x, float z, int seconds = 3)
        {
            s.World.Player.Position = s.World.Layout.Ground(x, z);
            s.Streaming.Warm(s.World.Player.Position);
            for (int i = 0; i < seconds * 4; i++) s.Update(0.25);
        }

        [Test]
        public void TerrainPaintFieldsRepeatForASeedRegardlessOfWorkerOrder()
        {
            var first = new BasinSurfaceNoise(Seed);
            var same = new BasinSurfaceNoise(Seed);
            var different = new BasinSurfaceNoise(Seed + 1);
            var samples = new float[64];
            System.Threading.Tasks.Parallel.For(0, samples.Length, i => samples[i] = first.Soil(33500 + i, 2048 - i));
            for (int i = samples.Length - 1; i >= 0; i--)
            {
                Assert.AreEqual(samples[i], same.Soil(33500 + i, 2048 - i));
                Assert.That(samples[i], Is.InRange(-1f, 1f));
            }
            Assert.AreNotEqual(samples[0], different.Soil(33500, 2048));
            Assert.AreNotEqual(samples[0], first.Outcrops(33500, 2048));
        }

        [Test]
        public void Basin_IsSixtyFourKilometres_AndBuiltOnlyWhereTheSurvivorGoes()
        {
            var sw = Stopwatch.StartNew();
            WorldLayout l = WorldGenerator.Generate(Seed, 3);
            Assert.Less(sw.ElapsedMilliseconds, 20000, "planning the basin stays a loading-screen job");
            Assert.AreEqual(65536f, l.Size, 0.1f);
            Assert.IsTrue(l.IsChunked);
            Assert.AreEqual(0, l.GeneratedChunkCount, "nothing is generated until asked");
            foreach (string id in new[] { "kesselmouth", "harrowgate", "cragholm", "redrock", "kingsmoor", "dunmere", "gullhaven", "saltcombe", "fenwick", "greyspine", "highmoor", "scar", "millbrook", "ashford" })
                Assert.IsNotNull(l.Poi(id), id);
            PoiInfo city = l.Poi("kesselmouth");
            Assert.Greater(Math.PI * city.Radius * city.Radius / 1e6, 1300.0, "Kesselmouth covers about the area of Greater London (~1,570 km²)");

            // The same seed is the same world, chunk by chunk, whatever order they are made in.
            WorldLayout m = WorldGenerator.Generate(Seed, 3);
            ChunkContent a1 = l.EnsureChunk(78, 59), a2 = l.EnsureChunk(30, 70);
            ChunkContent b2 = m.EnsureChunk(30, 70), b1 = m.EnsureChunk(78, 59);
            Assert.AreEqual(a1.Blocks.Count, b1.Blocks.Count);
            Assert.AreEqual(a1.Nodes.Count, b1.Nodes.Count);
            Assert.AreEqual(a2.Nodes.Count, b2.Nodes.Count);
            for (int i = 0; i < a1.Blocks.Count; i += 7) Assert.AreEqual(a1.Blocks[i].Position.X, b1.Blocks[i].Position.X, 1e-3f);
            for (int i = 0; i < 50; i++)
            {
                float x = 39000f + i * 37.3f, z = 29000f + i * 21.7f;
                Assert.AreEqual(l.HeightAt(x, z), m.HeightAt(x, z), 1e-3f);
            }
        }

        [Test]
        public void Basin_HasItsBiomes()
        {
            WorldLayout l = WorldGenerator.Generate(Seed, 3);
            var b = (BasinWorld)l.Chunks;
            Assert.Greater(l.HeightAt(6000f, 30000f), 480f, "the Greyspine is high");
            Assert.Greater(b.Biome(6000f, 30000f).Snow, 0.5f, "with snow");
            Assert.Greater(b.Biome(30000f, 55000f).Moor, 0.7f);
            Assert.Greater(b.Biome(11000f, 6500f).Badlands, 0.7f);
            Assert.Greater(b.Biome(40000f, 30000f).City, 0.9f);
            Assert.Greater(b.Biome(30000f, 5000f).Farm, 0.5f);
            Assert.Greater(b.Biome(19000f, 44000f).Forest, 0.5f);
            Assert.IsTrue(l.CoarseWaterAt(63000f, 20000f, out float sea) && Math.Abs(sea - BasinWorld.Sea) < 0.01f, "the sea in the east");
            Assert.IsTrue(l.WaterAt(51200f, 55700f, out _), "a lake in the lake district");
            // The Aldwater flows downhill to the sea through the city.
            foreach (RiverPath r in l.Rivers.Where(r => r.Name.StartsWith("Aldwater", StringComparison.Ordinal)))
                for (int i = 1; i < r.Points.Count; i++) Assert.LessOrEqual(r.Points[i].Y, r.Points[i - 1].Y + 1e-3f);
            Vec3 river = l.Rivers.First(r => r.Name == "Aldwater" && r.Width > 80f).Points[400];
            Assert.IsTrue(l.WaterAt(river.X, river.Z, out _), $"the river holds water in the city at {river}");
        }

        [Test]
        public void City_HasStreetsBuildingsLootAndParks_WithoutOverlaps()
        {
            WorldLayout l = WorldGenerator.Generate(Seed, 3);
            int blocks = 0, enterable = 0, containers = 0, streets = 0, parks = 0;
            var kinds = new HashSet<string>();
            for (int z = 56; z <= 62; z += 2)
                for (int x = 60; x <= 104; x += 4)
                {
                    ChunkContent c = l.EnsureChunk(x, z);
                    blocks += c.Blocks.Count;
                    enterable += c.Props.Count(p => p.PoiId == "kesselmouth");
                    containers += c.Containers.Count;
                    streets += c.Streets.Count;
                    parks += c.Props.Count(p => p.Kind == "city_park");
                    foreach (PropPlacement p in c.Blocks) kinds.Add(p.Kind);
                    // Buildings in a chunk never overlap each other or stand in water.
                    var all = c.Blocks.Concat(c.Props.Where(p => p.PoiId == "kesselmouth")).ToList();
                    for (int i = 0; i < all.Count; i++)
                    {
                        Assert.IsFalse(l.WaterAt(all[i].Position.X, all[i].Position.Z, out _), $"{all[i].Kind} in water at {all[i].Position}");
                        for (int j = i + 1; j < all.Count; j++)
                            Assert.Greater(Vec3.DistanceXZ(all[i].Position, all[j].Position), Math.Min(Math.Min(all[i].Size.X, all[i].Size.Z), Math.Min(all[j].Size.X, all[j].Size.Z)) * 0.45f,
                                $"{all[i].Kind} and {all[j].Kind} overlap at {all[i].Position}");
                    }
                }
            Assert.Greater(blocks, 5000, "a dense city along the Aldwater");
            Assert.Greater(enterable, 100, "buildings to enter and search");
            Assert.Greater(containers, 200);
            Assert.Greater(streets, 1000);
            Assert.Greater(parks, 5);
            foreach (string k in new[] { "city_tower", "city_midrise", "city_terrace", "city_semi" }) Assert.IsTrue(kinds.Contains(k), k);
            Assert.Greater(l.Props.Count(p => p.Kind == "bridge"), 0, "the Aldwater is bridged");
        }

        [Test]
        public void NewBasinGame_SeedsAroundTheSurvivor_AndForgetsUntouchedTreesFarAway()
        {
            GameSession s = NewBasinGame();
            WorldState w = s.World;
            Assert.Greater(w.SeededChunks.Count, 0);
            Assert.Greater(w.ResourceNodes.Count, 500, "trees and rocks around the camp");
            Assert.Greater(w.Structures.Values.Count(x => !x.PlayerBuilt), 20, "containers and fixtures of Millbrook");
            Assert.Greater(w.Vehicles.Count, 0);
            int nearStart = w.ResourceNodes.Count;

            // Fell a tree at the camp, then go to the city.
            ResourceNodeState tree = w.ResourceNodes.Values.Where(n => n.DefId == "tree_pine").OrderBy(n => Vec3.DistanceXZ(n.Position, w.Player.Position)).First();
            tree.RemainingHarvests -= 1;
            tree.Touched = true;
            string treeKey = tree.SeedKey;
            Assert.IsNotEmpty(treeKey);

            TravelTo(s, 40500f, 31500f);
            Assert.IsTrue(w.SeededChunks.Contains(ChunkContent.ChunkKey(WorldLayout.ChunkOf(40500f), WorldLayout.ChunkOf(31500f))));
            Assert.IsTrue(w.ResourceNodes.Values.Any(n => n.SeedKey == treeKey), "the felled tree is kept");
            Assert.Less(w.ResourceNodes.Values.Count(n => n.Position.X < 2048f && n.Position.Z < 2048f), nearStart / 4, "untouched trees far away are let go");
            Assert.Greater(w.Structures.Values.Count(x => x.PoiId == "kesselmouth"), 20, "city loot near the survivor");

            // Save in the city, load, and the world is the same.
            string text = SaveSerializer.Serialize(w, "t", 1);
            WorldState loaded = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            var s2 = new GameSession(TestSupport.Content, loaded);
            Assert.AreEqual(w.SeededChunks.Count, loaded.SeededChunks.Count);
            Assert.AreEqual(w.Structures.Count, loaded.Structures.Count);
            Assert.AreEqual(w.Vehicles.Count, loaded.Vehicles.Count);
            Assert.IsTrue(loaded.ResourceNodes.Values.Any(n => n.SeedKey == treeKey && n.RemainingHarvests == tree.RemainingHarvests));
            Assert.AreEqual(w.ResourceNodes.Values.Count(n => n.Position.X > 30000f), loaded.ResourceNodes.Values.Count(n => n.Position.X > 30000f), "the trees around the survivor are back");
            Assert.Less(text.Length, 6_000_000, "untouched trees are not saved");

            // Coming back seeds nothing twice.
            int structures = loaded.Structures.Count;
            TravelTo(s2, 300f, 300f);
            Assert.AreEqual(structures, loaded.Structures.Count, "Millbrook was seeded already");
            Assert.AreEqual(1, loaded.ResourceNodes.Values.Count(n => n.SeedKey == treeKey), "the felled tree is not made again");
        }

        [Test]
        public void Basin_CityHasStationsFlatsAndSupermarkets_WithOpenableDoors()
        {
            WorldLayout l = WorldGenerator.Generate(Seed, 3);
            var b = (BasinWorld)l.Chunks;
            var stations = b.Stations.ToList();
            Assert.GreaterOrEqual(stations.Count, 6, "stations along the three lines: " + string.Join(", ", stations.Select(s => s.Name)));
            Assert.IsTrue(stations.Any(s => s.Name == "Kesselmouth Central"), "a central station where the lines meet");
            Assert.IsTrue(stations.Any(s => s.Name == "Harrowgate Station"), "and one at the end of the western line");

            // Every station is built, with its platform, in the chunk that holds it.
            var plans = new List<PlacedPlan>();
            foreach ((Vec3 centre, string name) in stations)
            {
                ChunkContent c = l.EnsureChunk(WorldLayout.ChunkOf(centre.X), WorldLayout.ChunkOf(centre.Z));
                PlacedPlan st = c.Plans.FirstOrDefault(p => p.Plan.Id.StartsWith(BuildingPlans.StationKind + "|", StringComparison.Ordinal));
                Assert.IsNotNull(st, name);
                Assert.IsTrue(c.Props.Any(p => p.Kind == "platform"), name + " has a platform");
                var freight = c.Fixtures.Single(o => o.Key.StartsWith("freight:rail:", StringComparison.Ordinal));
                var platform = c.Props.Single(p => p.Kind == "platform");
                var offset = WorldGenerator.Rotate(freight.Position - platform.Position, -platform.Yaw);
                Assert.AreEqual(23f, offset.Z, .02f);
                Assert.AreEqual(1.6f, Math.Abs(offset.X), .02f);
                Assert.AreEqual(0f, offset.Y, .02f);
                foreach (PropPlacement blk in c.Blocks)
                    Assert.Greater(Vec3.DistanceXZ(blk.Position, centre), Math.Max(blk.Size.X, blk.Size.Z) * 0.5f, $"no city building stands in {name}");
                plans.Add(st);
            }

            // A stretch of the city has blocks of flats and a supermarket.
            for (int z = 56; z <= 62; z++)
                for (int x = 70; x <= 104; x++)
                    plans.AddRange(l.EnsureChunk(x, z).Plans.Where(p => p.Plan.Id.Contains("|")));
            plans = plans.GroupBy(p => p.Plan.Id).Select(g => g.First()).ToList(); // the stretch holds some of the stations again
            var flats = plans.Where(p => p.Plan.Id.StartsWith(BuildingPlans.FlatsKind + "|", StringComparison.Ordinal)).ToList();
            Assert.Greater(flats.Count, 10, "blocks of flats");
            Assert.IsTrue(flats.Any(f => f.Plan.Floors >= 5), "some of them five storeys or more");
            Assert.IsTrue(plans.Any(p => p.Plan.Id.StartsWith(BuildingPlans.SupermarketKind + "|", StringComparison.Ordinal)), "a supermarket");

            var keys = new HashSet<string>();
            foreach (PlacedPlan pp in plans)
            {
                BuildingPlan plan = pp.Plan;
                Assert.AreEqual(Math.Max(0, plan.Floors - 1), plan.Stairs.Count, plan.Name + ": a flight up from every floor but the top");
                Assert.AreEqual(plan.Id, BuildingPlans.Get(plan.Id).Id, "the view rebuilds the same plan from its id");
                foreach (PlanFixture f in plan.Fixtures) Assert.IsTrue(keys.Add(f.Key), "fixture keys are unique across buildings: " + f.Key);
                // Every locked door's key is inside the building, in a container that is not behind that door.
                foreach (PlanFixture door in plan.Fixtures.Where(f => f.Locked))
                    Assert.IsTrue(plan.Fixtures.Any(f => f.KeysInside.Contains(door.LockId) && !f.Key.Contains(door.Key.Substring(door.Key.LastIndexOf(':') + 1).Replace("door:", ""))), $"{plan.Name}: the key to {door.LockId} is in the building");
            }
        }

        [Test]
        public void AnUntouchedWreck_ComesBackWithAnotherId_AndTheSameLook()
        {
            GameSession s = NewBasinGame();
            TravelTo(s, 40500f, 31500f);
            Dictionary<string, (EntityId Id, int Look)> Wrecks(GameSession g) =>
                g.World.ResourceNodes.Values.Where(n => n.DefId == "wreck_car" && n.SeedKey.Length > 0 && !n.Touched && n.Position.X > 30000f).ToDictionary(n => n.SeedKey, n => (n.Id, n.LookOf(8)));
            var before = Wrecks(s);
            Assert.Greater(before.Count, 8);
            Assert.Greater(before.Values.Select(w => w.Look).Distinct().Count(), 4, "they are of many kinds");

            void Same(GameSession g, string when)
            {
                var after = Wrecks(g);
                int met = 0, renamed = 0;
                foreach (var pair in before)
                {
                    if (!after.TryGetValue(pair.Key, out var now)) continue;
                    met++;
                    if (now.Id != pair.Value.Id) renamed++;
                    Assert.AreEqual(pair.Value.Look, now.Look, when + ": " + pair.Key);
                }
                Assert.Greater(met, before.Count / 2, when);
                Assert.Greater(renamed, 0, when + ": the wrecks were made again");
            }
            var loaded = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "w", 1), TestSupport.Content, new List<string>()));
            TravelTo(loaded, 40500f, 31500f);
            Same(loaded, "after loading");
            TravelTo(s, 44500f, 31500f);
            Assert.Less(Wrecks(s).Keys.Count(before.ContainsKey), before.Count / 2, "put away with their chunks");
            TravelTo(s, 40500f, 31500f);
            Same(s, "after a long way");
        }

        [Test]
        public void AWreckWithoutAKey_LooksByItsPlace()
        {
            var node = new ResourceNodeState { Id = new EntityId(5), Position = new Vec3(196f, 3f, 268f) };
            int look = node.LookOf(8);
            node.Id = new EntityId(6);
            Assert.AreEqual(look, node.LookOf(8));
            Assert.Greater(Enumerable.Range(0, 40).Select(i => new ResourceNodeState { Position = new Vec3(196f + i, 3f, 268f) }.LookOf(8)).Distinct().Count(), 4);
        }

        [Test]
        public void Basin_UntouchedFittingsFarAway_AreDroppedFromSaves_AndComeBackTheSame()
        {
            GameSession s = NewBasinGame();
            WorldState w = s.World;
            TravelTo(s, 39980f, 30250f);
            var city = w.Structures.Values.Where(st => st.SeedKey.StartsWith("c", StringComparison.Ordinal) && st.Storage != null && !st.Storage.IsEmpty).ToList();
            Assert.Greater(city.Count, 20, "the city's containers are seeded around the survivor");
            // Loot one container: its chunk is the player's now and keeps everything.
            Structure looted = city[0];
            ItemStack first = Enumerable.Range(0, looted.Storage.SlotCount).Select(looted.Storage.GetSlot).First(st => !st.IsEmpty);
            Assert.IsTrue(looted.Storage.TryRemove(first.ItemId, 1));
            Assert.IsTrue(looted.Touched, "taking something marks a seeded container touched");
            // A seed key names the chunk that generated it ("c{x}_{z}:…"), which can be a neighbour of where it stands.
            long ChunkOfKey(string k)
            {
                int us = k.IndexOf('_'), colon = k.IndexOf(':');
                return ChunkContent.ChunkKey(int.Parse(k.Substring(1, us - 1)), int.Parse(k.Substring(us + 1, colon - us - 1)));
            }
            long lootedChunk = ChunkOfKey(looted.SeedKey);
            // Remember an untouched container elsewhere and its loot.
            Structure kept = city.First(st => !st.Touched && ChunkOfKey(st.SeedKey) != lootedChunk);
            string keptKey = kept.SeedKey;
            string Loot(Structure st) => string.Join(",", Enumerable.Range(0, st.Storage.SlotCount).Select(st.Storage.GetSlot).Where(x => !x.IsEmpty).Select(x => $"{x.ItemId}x{x.Quantity}{x.Tag}").OrderBy(x => x, StringComparer.Ordinal));
            string keptLoot = Loot(kept);
            int before = w.Structures.Count;
            int sizeBefore = SaveSerializer.Serialize(w, "t", 1).Length;

            TravelTo(s, 20000f, 30250f, 12); // 20 km away: past the keep radius, and a prune pass or two
            Assert.Greater(w.DormantChunks.Count, 0, "far chunks' untouched fittings are dropped");
            Assert.IsFalse(w.Structures.Values.Any(st => st.SeedKey == keptKey), "the untouched container is gone from the world");
            Assert.IsTrue(w.Structures.ContainsKey(looted.Id), "the looted container's chunk keeps its fittings");
            Assert.IsFalse(w.DormantChunks.Contains(lootedChunk));
            Assert.Less(w.Structures.Count, before);

            // The save remembers which chunks are dormant, and is smaller for it.
            string text = SaveSerializer.Serialize(w, "t", 1);
            WorldState loaded = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            CollectionAssert.AreEquivalent(w.DormantChunks, loaded.DormantChunks);
            Assert.IsTrue(loaded.Structures[looted.Id].Touched, "touched is saved");
            TestContext.WriteLine($"Save {sizeBefore / 1024} KB in the city, {text.Length / 1024} KB after leaving it ({w.DormantChunks.Count} dormant chunks)");

            // Back in the city everything is there again, the untouched container with the same loot.
            TravelTo(s, 39980f, 30250f);
            Structure again = w.Structures.Values.FirstOrDefault(st => st.SeedKey == keptKey);
            Assert.IsNotNull(again, "the dormant chunk woke when the survivor came back");
            Assert.AreEqual(keptLoot, Loot(again), "remade exactly as it was generated");
            Assert.IsFalse(again.Touched);
            Assert.IsFalse(w.DormantChunks.Contains(ChunkOfKey(again.SeedKey)));
        }

        [Test]
        public void Basin_EveryCityBuilding_IsARealBuildingWithEveryFloorReachableAndFurnished()
        {
            WorldLayout l = WorldGenerator.Generate(Seed, 3);
            var blocks = new List<PropPlacement>();
            foreach ((int x, int z) in new[] { (78, 59), (77, 59), (65, 66), (100, 58), (60, 58) })
                blocks.AddRange(l.EnsureChunk(x, z).Blocks);
            Assert.Greater(blocks.Count, 100);
            var kinds = new HashSet<string>();
            var sw = Stopwatch.StartNew();
            int floors = 0, fixtures = 0, decor = 0, tallest = 0, houses = 0, homes = 0, pictures = 0;
            foreach (PropPlacement b in blocks)
            {
                Assert.IsTrue(BuildingPlans.IsCityBlock(b.Kind), b.Kind);
                PlacedPlan pp = BuildingPlans.PlaceCityBlock(b);
                BuildingPlan p = pp.Plan;
                Assert.IsNotNull(p, b.Kind);
                kinds.Add(b.Kind);
                BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(b);
                Assert.AreEqual(shape.Floors, p.Floors);
                // The building fits its block (a block too shallow for a stair gets the 9 m a stair needs).
                Assert.LessOrEqual(p.Width, Math.Max(b.Size.X, 9f) + 0.01f, "the building fits its block");
                Assert.LessOrEqual(p.Depth, Math.Max(b.Size.Z, 9f) + 0.01f);
                // Terraces and semis are rows of houses, each with its own front door and stair.
                int entrances = p.Fixtures.Count(f => f.Floor == 0 && f.Key.EndsWith("door:entrance", StringComparison.Ordinal));
                Assert.GreaterOrEqual(entrances, 1, $"{p.Name}: a way in");
                Assert.AreEqual(Math.Max(0, p.Floors - 1) * entrances, p.Stairs.Count, $"{p.Name}: a flight up from every floor but the top, in every house");
                if (b.Kind == "city_terrace" || b.Kind == "city_semi")
                {
                    houses++;
                    homes += entrances;
                    Assert.AreEqual(entrances, p.Rooms.Count(r => r.Floor == 0 && r.Name.EndsWith("hall", StringComparison.Ordinal)), $"{p.Name}: a hall behind every front door");
                    foreach (PlanRoom r in p.Rooms.Where(r => !r.Name.EndsWith("hall", StringComparison.Ordinal) && !r.Name.EndsWith("landing", StringComparison.Ordinal)))
                        Assert.Less(Math.Min(r.X1 - r.X0, r.Z1 - r.Z0), 9f, $"{p.Name}: {r.Name} is a room, not a hangar");
                    Assert.IsTrue(p.Rooms.Any(r => r.Name.Contains("bedroom")), $"{p.Name}: somewhere to sleep");
                    Assert.IsTrue(p.Rooms.Any(r => r.Name.Contains("kitchen")) || p.Rooms.Any(r => r.Name == "Shop"), $"{p.Name}: a kitchen");
                }
                pictures += p.Decor.Count(d => d.Kind == "picture");
                floors += p.Floors;
                fixtures += p.Fixtures.Count;
                decor += p.Decor.Count;
                tallest = Math.Max(tallest, p.Floors);
                float hx = p.Width * 0.5f, hz = p.Depth * 0.5f;
                var keys = new HashSet<string>();
                foreach (PlanFixture f in p.Fixtures)
                {
                    Assert.IsTrue(keys.Add(f.Key), $"{p.Name}: unique fixture key {f.Key}");
                    Assert.IsTrue(Math.Abs(f.X) <= hx && Math.Abs(f.Z) <= hz, $"{p.Name}: {f.Key} inside the building");
                    Assert.IsTrue(f.Floor >= 0 && f.Floor < p.Floors);
                }
                foreach (PlanDecor d in p.Decor)
                    Assert.IsTrue(Math.Abs(d.X) <= hx && Math.Abs(d.Z) <= hz, $"{p.Name}: {d.Kind} inside the building");
                // Nothing stands on a stair flight, nor in a doorway.
                foreach (PlanStair st in p.Stairs)
                {
                    float x0 = Math.Min(st.X0, st.X1), x1 = Math.Max(st.X0, st.X1), z0 = Math.Min(st.ZStart, st.ZEnd), z1 = Math.Max(st.ZStart, st.ZEnd);
                    foreach (PlanDecor d in p.Decor)
                        if (d.Floor == st.FromFloor || d.Floor == st.FromFloor + 1)
                            Assert.IsFalse(d.X > x0 && d.X < x1 && d.Z > z0 && d.Z < z1, $"{p.Name}: {d.Kind} on the stair of floor {st.FromFloor}");
                }
                foreach (PlanFixture door in p.Fixtures.Where(f => f.DefId.StartsWith("door", StringComparison.Ordinal)))
                {
                    foreach (PlanFixture f in p.Fixtures)
                        if (f != door && f.Floor == door.Floor && !f.DefId.StartsWith("door", StringComparison.Ordinal))
                            Assert.Greater(Math.Sqrt((f.X - door.X) * (f.X - door.X) + (f.Z - door.Z) * (f.Z - door.Z)), 0.85, $"{p.Name}: {f.Key} blocks {door.Key}");
                    foreach (PlanDecor d in p.Decor)
                        if (d.Floor == door.Floor && d.Kind != "rug")
                            Assert.Greater(Math.Sqrt((d.X - door.X) * (d.X - door.X) + (d.Z - door.Z) * (d.Z - door.Z)), 0.85, $"{p.Name}: {d.Kind} blocks {door.Key}");
                }
                foreach (PlanFixture door in p.Fixtures.Where(f => f.Locked))
                    Assert.IsTrue(p.Fixtures.Any(f => f.KeysInside.Contains(door.LockId)), $"{p.Name}: the key to {door.LockId} is in the building");
                // Every floor has rooms, and windows on its outer walls.
                for (int f = 0; f < p.Floors; f++)
                {
                    Assert.IsTrue(p.Rooms.Any(r => r.Floor == f), $"{p.Name}: rooms on floor {f}");
                    Assert.IsTrue(p.Walls.Any(w => w.Floor == f && w.Exterior && w.Openings.Any(o => o.Kind == PlanOpeningKind.Window)), $"{p.Name}: windows on floor {f}");
                }
                if (p.Floors >= 2) Assert.IsTrue(p.Fixtures.Any(f => f.Floor == p.Floors - 1) || p.Decor.Any(d => d.Floor == p.Floors - 1), $"{p.Name}: the top floor is furnished");
            }
            TestContext.WriteLine($"{blocks.Count} buildings ({string.Join(", ", kinds)}), {floors} floors, {fixtures} fixtures, {decor} decor ({pictures} pictures); {houses} rows of houses holding {homes} homes; tallest {tallest} floors; {sw.ElapsedMilliseconds} ms");
            Assert.Greater(homes, houses, "rows of houses are divided into homes");
            Assert.Greater(pictures, blocks.Count, "pictures on the walls");
            Assert.GreaterOrEqual(kinds.Count, 4);
            Assert.Greater(tallest, 20, "real skyscrapers");
        }

        [Test]
        public void Basin_CityBuildingFloors_AreSeededWhenReached_AndDroppedUntouched()
        {
            GameSession s = NewBasinGame();
            WorldState w = s.World;
            TravelTo(s, 39980f, 30250f);
            PropPlacement tower = w.Layout.EnsureChunk(78, 59).Blocks.Where(b => b.Kind == "city_tower").OrderByDescending(b => b.Size.Y).First();
            PlacedPlan pp = BuildingPlans.PlaceCityBlock(tower);
            Assert.Greater(pp.Plan.Floors, 10);
            s.City.Activate(pp);
            int before = w.Structures.Count;
            int made = s.City.SeedFloors(pp, 0, 3);
            Assert.AreEqual(pp.Plan.Fixtures.Count(f => f.Floor <= 3), made, "every door and piece of furniture of the reached floors");
            Assert.AreEqual(0, s.City.SeedFloors(pp, 0, 3), "seeded once");
            Assert.AreEqual(before + made, w.Structures.Count);
            // Inside, on floor 2, the survivor is under a roof in a named room.
            Vec3 inside = pp.ToWorld(pp.Plan.Width * 0.25f, 0f, 2);
            Assert.IsTrue(Afterfall.Domain.Weather.Climate.IsSheltered(w, s.Content, inside + new Vec3(0, 0.1f, 0)), "a city building is shelter");
            Assert.IsNotNull(w.Layout.RoomAt(inside + new Vec3(0, 0.1f, 0), out PlacedPlan at));
            Assert.AreEqual(pp.Plan.Id, at.Plan.Id);

            // Loot floor 3. The first floor may be a café whose counters rolled no loot.
            // Preserve a non-empty reference from another seeded, untouched floor.
            Structure looted = w.Structures.Values.First(st => st.SeedKey.StartsWith(pp.Plan.Id + ":f3:", StringComparison.Ordinal) && st.Storage != null && !st.Storage.IsEmpty);
            ItemStack item = Enumerable.Range(0, looted.Storage.SlotCount).Select(looted.Storage.GetSlot).First(x => !x.IsEmpty);
            looted.Storage.TryRemove(item.ItemId, 1);
            Structure kept = w.Structures.Values.Where(st => st.Storage != null && !st.Storage.IsEmpty)
                .First(st => st.SeedKey.StartsWith(pp.Plan.Id + ":f1:", StringComparison.Ordinal) ||
                    st.SeedKey.StartsWith(pp.Plan.Id + ":f2:", StringComparison.Ordinal));
            int untouched = kept.SeedKey.StartsWith(pp.Plan.Id + ":f1:", StringComparison.Ordinal) ? 1 : 2;
            string keptKey = kept.SeedKey;
            string Loot(Structure st) => string.Join(",", Enumerable.Range(0, st.Storage.SlotCount).Select(st.Storage.GetSlot).Where(x => !x.IsEmpty).Select(x => $"{x.ItemId}x{x.Quantity}{x.Tag}").OrderBy(x => x, StringComparer.Ordinal));
            string keptLoot = Loot(kept);

            TravelTo(s, 20000f, 30250f, 12);
            Assert.IsFalse(w.SeededFloors.Contains(CityInteriors.FloorKey(pp.Plan.Id, untouched)), "an untouched floor far away is dropped");
            Assert.IsFalse(w.HasStructureKey(keptKey));
            Assert.IsTrue(w.SeededFloors.Contains(CityInteriors.FloorKey(pp.Plan.Id, 3)), "the looted floor is kept");
            Assert.IsTrue(w.Structures.ContainsKey(looted.Id));

            string text = SaveSerializer.Serialize(w, "t", 1);
            WorldState loaded = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            CollectionAssert.AreEquivalent(w.SeededFloors, loaded.SeededFloors);

            TravelTo(s, 39980f, 30250f);
            s.City.SeedFloors(pp, 0, 3);
            Structure again = w.Structures.Values.First(st => st.SeedKey == keptKey);
            Assert.AreEqual(keptLoot, Loot(again), "made again the same");
            Assert.AreEqual(1, w.Structures.Values.Count(st => st.SeedKey == looted.SeedKey), "the looted container is not made twice");
        }
    }
}
