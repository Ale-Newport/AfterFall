using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The woodland between the resource nodes: where it stands, that it stays out of the way, and what becomes of a plant that is worked on.</summary>
    public class NatureTests
    {
        private const int Seed = 20261107;

        private static WorldLayout Coast(int seed = Seed) => WorldGenerator.Generate(seed, 3, 3, coast: true, northbridge: true, hillside: true);

        private static Woodland.Tile Grow(WorldLayout l, int tx, int tz, int seed = Seed) =>
            new Woodland().Plants(l, seed, l.IsChunked ? l.EnsureChunk(tx, tz) : null, tx, tz);

        private static bool Solid(Growth k) => k <= Growth.Boulder;

        [Test]
        public void SamePlaceGrowsTheSameWoodland_WhateverWasLookedAtBefore()
        {
            WorldLayout a = Coast(), b = Coast();
            b.EnsureChunk(11, 13);
            Grow(b, 11, 13);
            Plant[] p = Grow(a, 12, 13).Plants, q = Grow(b, 12, 13).Plants;
            Assert.Greater(p.Length, 1500, "a wooded tile");
            Assert.AreEqual(p.Length, q.Length);
            for (int i = 0; i < p.Length; i++)
            {
                Assert.AreEqual(p[i].Slot, q[i].Slot);
                Assert.AreEqual(p[i].X, q[i].X);
                Assert.AreEqual(p[i].Y, q[i].Y);
                Assert.AreEqual(p[i].Z, q[i].Z);
                Assert.AreEqual(p[i].Kind, q[i].Kind);
                Assert.AreEqual(p[i].Scale, q[i].Scale);
            }
            Assert.AreEqual(p.Length, p.Select(x => x.Slot).Distinct().Count(), "every slot is named once");
            Assert.AreNotEqual(p.Length, Grow(Coast(4), 12, 13, 4).Plants.Length, "another seed grows another wood");
        }

        [Test]
        public void ItLeavesTheNodesAlone_AndKeepsClearOfThemAndOfItself()
        {
            WorldLayout l = Coast(), untouched = Coast();
            ChunkContent c = l.EnsureChunk(12, 13), d = untouched.EnsureChunk(12, 13);
            Woodland.Tile t = Grow(l, 12, 13);
            Assert.AreEqual(d.Nodes.Count, c.Nodes.Count);
            for (int i = 0; i < c.Nodes.Count; i++)
            {
                Assert.AreEqual(d.Nodes[i].Key, c.Nodes[i].Key);
                Assert.AreEqual(d.Nodes[i].Position.X, c.Nodes[i].Position.X);
            }
            var solid = t.Plants.Where(p => Solid(p.Kind)).ToList();
            foreach (Plant p in solid)
                foreach (NodeSeed n in c.Nodes)
                    Assert.Greater(Vec3.DistanceXZ(n.Position, p.Position), 1.9f, $"{p.Kind} beside {n.DefId}");
            // Somebody has to fit between two trunks.
            solid.Sort((a, b) => a.X.CompareTo(b.X));
            for (int i = 0; i < solid.Count; i++)
                for (int j = i + 1; j < solid.Count && solid[j].X - solid[i].X < 2f; j++)
                    Assert.Greater(Vec3.DistanceXZ(solid[i].Position, solid[j].Position), 1.75f, $"{solid[i].Kind} and {solid[j].Kind}");
            foreach (Plant p in t.Plants)
            {
                Assert.AreEqual(12, WorldLayout.ChunkOf(p.X));
                Assert.AreEqual(13, WorldLayout.ChunkOf(p.Z));
                Assert.AreEqual(l.HeightAt(p.X, p.Z), p.Y, 0.01f);
            }
        }

        [Test]
        public void NothingGrowsOnRoadsInWaterOrInHouses()
        {
            WorldLayout l = Coast();
            int plants = 0;
            foreach ((int x, int z) in new[] { (12, 13), (5, 9), (3, 16), (8, 4), (2, 12), (10, 15) })
            {
                ChunkContent c = l.EnsureChunk(x, z);
                var houses = c.Blocks.Concat(c.Props).Where(p => p.Size.X > 3f && p.Size.Z > 3f).ToList();
                var ways = l.Roads.Where(r => !r.FootOnly).SelectMany(r => r.Points.Skip(1).Select((p, i) => (A: r.Points[i], B: p, Half: r.Width * 0.5f)))
                    .Where(w => Math.Max(w.A.X, w.B.X) > c.MinX - 20f && Math.Min(w.A.X, w.B.X) < c.MinX + 532f && Math.Max(w.A.Z, w.B.Z) > c.MinZ - 20f && Math.Min(w.A.Z, w.B.Z) < c.MinZ + 532f).ToList();
                foreach (Plant p in Grow(l, x, z).Plants)
                {
                    plants++;
                    Assert.IsFalse(l.IsWater(p.X, p.Z), "in the water");
                    foreach (var w in ways)
                        Assert.Greater(WorldLayout.DistanceToSegmentXZ(p.X, p.Z, w.A, w.B, out _), w.Half + (p.Kind <= Growth.DeadTree ? 2.2f : 0.9f), $"{p.Kind} on a road of {x},{z}");
                    foreach (PropPlacement h in houses)
                    {
                        Vec3 at = WorldGenerator.Rotate(new Vec3(p.X - h.Position.X, 0f, p.Z - h.Position.Z), -h.Yaw);
                        Assert.IsFalse(Math.Abs(at.X) < h.Size.X * 0.5f + 0.5f && Math.Abs(at.Z) < h.Size.Z * 0.5f + 0.5f, $"{p.Kind} in a {h.Kind}");
                    }
                }
            }
            Assert.Greater(plants, 4000);
        }

        [TestCase(1, 0, 0)]
        [TestCase(2, 1, 2)]
        public void TheSmallerWorldsHaveTheirForestsToo(int version, int tx, int tz)
        {
            WorldLayout l = WorldGenerator.Generate(Seed, version);
            Woodland.Tile t = Grow(l, tx, tz);
            int trees = t.Plants.Count(p => p.Kind <= Growth.DeadTree);
            Assert.Greater(trees, 1200);
            Assert.Greater(t.Plants.Count(p => !Solid(p.Kind)), 500);
            Assert.AreEqual(5, t.Plants.Where(p => p.Kind <= Growth.DeadTree).Select(p => p.Kind).Distinct().Count(), "all five kinds of tree");
            foreach (PoiInfo poi in l.Pois)
                if (poi.Kind != "lake") Assert.IsFalse(t.Plants.Any(p => Vec3.DistanceXZ(poi.Center, p.Position) < poi.Radius), poi.Name);
        }

        [Test]
        public void TheInsideOfAForest_HasUndergrowthAndRoomToWalk()
        {
            WorldLayout l = Coast();
            Plant[] all = Grow(l, 12, 13).Plants;
            WoodlandField f = l.Woods.Field(l, Seed, 12, 13);
            int squares = 0, bare = 0, choked = 0;
            for (float z = f.MinZ + 15f; z < f.MinZ + 500f; z += 30f)
                for (float x = f.MinX + 15f; x < f.MinX + 500f; x += 30f)
                {
                    if (f.Cover(x, z) < 0.9f || f.Cover(x - 15f, z) < 0.9f || f.Cover(x + 15f, z) < 0.9f || f.Cover(x, z - 15f) < 0.9f || f.Cover(x, z + 15f) < 0.9f) continue;
                    int low = all.Count(p => p.Kind > Growth.DeadTree && Math.Abs(p.X - x) < 15f && Math.Abs(p.Z - z) < 15f);
                    squares++;
                    if (low < 5) bare++;
                    if (low > 55) choked++;
                }
            Assert.Greater(squares, 40);
            Assert.Less(bare, squares * 0.1f, "squares of 30 m with almost nothing between the trunks");
            Assert.AreEqual(0, choked);
        }

        [Test]
        public void ThePaintAndThePlantingAgreeWhereTheForestIs()
        {
            WorldLayout l = Coast();
            WoodlandField f = l.Woods.Field(l, Seed, 12, 13), next = l.Woods.Field(l, Seed, 13, 13);
            foreach (Plant p in Grow(l, 12, 13).Plants)
                if (p.Kind <= Growth.DeadTree) Assert.IsTrue(f.Cover(p.X, p.Z) > 0.04f && f.Trail(p.X, p.Z) > 1.9f || p.Kind == Growth.Oak || p.Kind == Growth.Birch);
            for (float z = f.MinZ; z <= f.MinZ + 512f; z += 13f)
            {
                Assert.AreEqual(f.Cover(f.MinX + 512f, z), next.Cover(next.MinX, z), 0.001f, "no seam between two tiles");
                Assert.AreEqual(f.Trail(f.MinX + 512f, z), next.Trail(next.MinX, z), 0.02f);
            }
        }

        [Test]
        public void TheGroundChangesByDegrees_WhereTheSurveyHasSteps()
        {
            var basin = (BasinWorld)Coast().Chunks;
            float steepest = 0f, farm = 0f, wood = 0f, town = 0f;
            for (float z = 900f; z < 9000f; z += 397f)
            {
                BiomeSample last = basin.GroundBiome(3000f, z);
                for (float x = 3000.5f; x < 4500f; x += 0.5f)
                {
                    BiomeSample b = basin.GroundBiome(x, z);
                    steepest = Math.Max(steepest, Math.Max(Math.Abs(b.Farm - last.Farm), Math.Max(Math.Abs(b.Forest - last.Forest), Math.Abs(b.City - last.City))));
                    farm = Math.Max(farm, b.Farm);
                    wood = Math.Max(wood, b.Forest);
                    town = Math.Max(town, b.City);
                    last = b;
                }
            }
            Assert.Less(steepest, 0.12f, "a step in half a metre");
            Assert.Greater(farm, 0.7f);
            Assert.Greater(wood, 0.75f);
            Assert.Greater(town, 0.7f);
        }

        [Test]
        public void PlantingATileIsQuick()
        {
            WorldLayout l = Coast();
            l.EnsureChunk(12, 13);
            Grow(l, 12, 13);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int plants = 0;
            for (int i = 0; i < 4; i++) plants = Grow(l, 12, 13).Plants.Length;
            double ms = sw.Elapsed.TotalMilliseconds / 4;
            TestContext.Progress.WriteLine($"Woodland: {plants} plants on a tile in {ms:0.0} ms");
            Assert.Less(ms, 400, "it is planted on a worker while the chunk streams in");
        }

        private static Woodland.Tile Low(WorldLayout l, int tx, int tz) => new Woodland().Undergrowth(l, Seed, l.EnsureChunk(tx, tz), tx, tz);

        [Test]
        public void TheFloorOfAForest_IsCovered_AtFixedPlaces_AndOffTheRoads()
        {
            WorldLayout l = Coast();
            Plant[] low = Low(l, 12, 13).Plants, again = Low(Coast(), 12, 13).Plants;
            Assert.AreEqual(low.Length, again.Length);
            for (int i = 0; i < low.Length; i++)
            {
                Assert.AreEqual(low[i].Slot, again[i].Slot);
                Assert.AreEqual(low[i].X, again[i].X);
                Assert.AreEqual(low[i].Kind, again[i].Kind);
                Assert.IsNull(low[i].NodeId, "nobody can work on it");
                Assert.AreEqual(l.HeightAt(low[i].X, low[i].Z), low[i].Y, 0.01f);
            }
            var own = new HashSet<int>(Grow(l, 12, 13).Plants.Select(p => p.Slot));
            Assert.IsFalse(low.Any(p => own.Contains(p.Slot)), "a slot names one plant");
            foreach (Growth k in new[] { Growth.Fern, Growth.Heath, Growth.Grass, Growth.Stones }) Assert.Greater(low.Count(p => p.Kind == k), 60, k.ToString());

            WoodlandField f = l.Woods.Field(l, Seed, 12, 13);
            int squares = 0, bare = 0, patches = 0;
            for (float z = f.MinZ + 6f; z < f.MinZ + 506f; z += 12f)
                for (float x = f.MinX + 6f; x < f.MinX + 506f; x += 12f)
                {
                    if (f.Cover(x, z) < 0.9f || f.Trail(x, z) < 8f) continue;
                    int here = low.Count(p => Math.Abs(p.X - x) < 6f && Math.Abs(p.Z - z) < 6f);
                    squares++;
                    patches += here;
                    if (here == 0) bare++;
                }
            Assert.Greater(squares, 200);
            Assert.Less(bare, squares * 0.12f, "squares of 12 m with nothing but litter");
            Assert.That(patches / (float)squares, Is.InRange(3.5f, 11f), "patches on 144 square metres: a floor with gaps in it, neither bare nor closed");

            foreach ((int x, int z) in new[] { (12, 13), (5, 9), (3, 16), (8, 4), (10, 15) })
            {
                ChunkContent c = l.EnsureChunk(x, z);
                var ways = l.Roads.Where(r => !r.FootOnly).SelectMany(r => r.Points.Skip(1).Select((p, i) => (A: r.Points[i], B: p, Half: r.Width * 0.5f)))
                    .Where(w => Math.Max(w.A.X, w.B.X) > c.MinX - 20f && Math.Min(w.A.X, w.B.X) < c.MinX + 532f && Math.Max(w.A.Z, w.B.Z) > c.MinZ - 20f && Math.Min(w.A.Z, w.B.Z) < c.MinZ + 532f).ToList();
                foreach (Plant p in Low(l, x, z).Plants)
                {
                    Assert.IsFalse(l.IsWater(p.X, p.Z), "in the water");
                    foreach (var w in ways) Assert.Greater(WorldLayout.DistanceToSegmentXZ(p.X, p.Z, w.A, w.B, out _), w.Half + 0.9f, $"{p.Kind} on a road of {x},{z}");
                }
            }
            // The wood does not end at a line: long grass stands outside of it too, and further out there is nothing but the meadow.
            int fringe = 0, far = 0;
            foreach (Plant p in low.Where(p => f.Cover(p.X, p.Z) < 0.02f && FieldPattern.Edge(p.X, p.Z, out _, out _, out _, out _) > 6f && l.Height.SlopeDegrees(p.X, p.Z) < 20f))
            {
                bool beside = new[] { (6f, 0f), (-6f, 0f), (0f, 6f), (0f, -6f), (16f, 0f), (-16f, 0f), (0f, 16f), (0f, -16f) }.Any(d => f.Cover(p.X + d.Item1, p.Z + d.Item2) >= 0.02f);
                if (beside) fringe++;
                else far++;
            }
            Assert.Greater(fringe, 100);
            Assert.AreEqual(0, far);
            Assert.Greater(Low(l, 11, 16).Plants.Count(p => p.Kind == Growth.Stones && l.Height.SlopeDegrees(p.X, p.Z) > 24f), 40, "stones lie on a slope");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Low(l, 12, 13);
            TestContext.Progress.WriteLine($"Undergrowth: {low.Length} patches on a tile, with its trees in {sw.Elapsed.TotalMilliseconds:0.0} ms");
        }

        [Test]
        public void AHedgeIsClosed_WhereItStands()
        {
            WorldLayout l = Coast();
            var basin = (BasinWorld)l.Chunks;
            int places = 0, open = 0;
            foreach ((int tx, int tz) in new[] { (5, 9), (4, 8), (6, 7), (5, 6), (4, 10) })
            {
                Woodland.Tile t = Grow(l, tx, tz);
                WoodlandField f = l.Woods.Field(l, Seed, tx, tz);
                var bushes = t.Plants.Where(p => p.Kind == Growth.Hazel || p.Kind == Growth.Bramble || p.Kind <= Growth.Oak).ToList();
                // Where another thing stands or a road runs there is no hedge: only stretches with bushes on both sides count.
                for (float z = f.MinZ + 8f; z < f.MinZ + 504f; z += 1.5f)
                    for (float x = f.MinX + 8f; x < f.MinX + 504f; x += 1.5f)
                    {
                        float edge = FieldPattern.Edge(x, z, out int column, out int row, out float wx, out float wz);
                        if (edge > 1.6f || basin.HedgeStands(column, row, wx, wz) < 1f || basin.Biome(x, z).Farm < 0.5f || f.Cover(x, z) > 0.02f || l.IsWater(x, z)) continue;
                        if (bushes.Count(p => Vec3.DistanceXZ(p.Position, new Vec3(x, 0f, z)) < 7f) < 8) continue;
                        places++;
                        if (!bushes.Any(p => Vec3.DistanceXZ(p.Position, new Vec3(x, 0f, z)) < 1.9f)) open++;
                    }
            }
            Assert.Greater(places, 200, "hedges were found");
            Assert.Less(open, places * 0.05f, $"{open} of {places} places in a hedge have no bush within two steps");
        }

        // ------------------------------------------------------------------ working on it

        private static Plant PlantBeside(GameSession s, Func<Plant, bool> which)
        {
            Woodland.Tile t = WoodlandRules.TileAt(s.World, s.Player.Position.X, s.Player.Position.Z);
            Plant p = t.Plants.Where(which).OrderBy(x => Vec3.DistanceXZ(x.Position, s.Player.Position)).First();
            s.Player.Position = new Vec3(p.X + 1.2f, p.Y, p.Z);
            return p;
        }

        [Test]
        public void ATreeOfTheWoodland_IsCutLikeAnyOther_AndStaysCutInASave()
        {
            GameSession s = TestSupport.NewSession(7071);
            Plant p = PlantBeside(s, x => x.Kind == Growth.Spruce);
            int nodes = s.World.ResourceNodes.Count;
            var got = new List<ItemAmount>();

            OpResult bare = s.HarvestGrowth(p.X, p.Z, p.Slot, got, out ResourceNodeState node);
            Assert.IsFalse(bare.Ok);
            Assert.AreEqual("tool_required", bare.Code);
            Assert.IsNull(node);
            Assert.AreEqual(nodes, s.World.ResourceNodes.Count, "a stroke that takes nothing leaves nothing behind");

            Assert.IsTrue(s.Player.Inventory.TryAdd("stone_axe", 1));
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == "stone_axe") s.Player.SelectedHotbar = i;
            for (int i = 0; i < 40 && (node == null || !node.Depleted); i++)
            {
                s.Player.NextActionTime = 0;
                s.Player.Vitals.Stamina = 100f;
                got.Clear();
                OpResult r = s.HarvestGrowth(p.X, p.Z, p.Slot, got, out node);
                Assert.IsTrue(r.Ok, r.Message);
                foreach (ItemAmount a in got) s.Player.Inventory.TryRemove(a.ItemId, a.Quantity);
            }
            Assert.IsTrue(node.Depleted);
            Assert.AreEqual("tree_spruce", node.DefId);
            Assert.AreEqual(nodes + 1, s.World.ResourceNodes.Count);

            WorldState l = WorldStateMapper.FromDto(WorldStateMapper.ToDto(s.World), TestSupport.Content, new List<string>());
            Assert.IsTrue(l.TryGetNodeByKey(node.SeedKey, out ResourceNodeState back));
            Assert.IsTrue(back.Depleted);
            Assert.AreEqual(p.X, back.Position.X);
            Assert.AreEqual(0, l.WoodlandClearings.Count, "a new world has no clearings");
            Assert.IsTrue(WoodlandRules.TryFind(l, p.X, p.Z, p.Slot, out _, out Plant again));
            Assert.AreEqual(p.X, again.X, "the same tree in the same slot after loading");
        }

        [Test]
        public void YoungTreesAndBushes_CannotBeWorked()
        {
            GameSession s = TestSupport.NewSession(7071);
            foreach (Growth k in new[] { Growth.YoungSpruce, Growth.Hazel, Growth.Bramble })
            {
                Plant p = PlantBeside(s, x => x.Kind == k);
                Assert.IsNull(p.NodeId);
                Assert.AreEqual("missing", s.HarvestGrowth(p.X, p.Z, p.Slot, null, out _).Code);
            }
            foreach (Growth k in Enum.GetValues(typeof(Growth)))
                if (Plant.NodeOf(k) != null) Assert.IsNotNull(TestSupport.Content.Node(Plant.NodeOf(k)), k.ToString());
        }

        [Test]
        public void AnOldStump_CanBeChoppedOutOfTheWay()
        {
            GameSession s = TestSupport.NewSession(7071);
            Plant p = PlantBeside(s, x => x.Kind == Growth.Stump);
            Assert.AreEqual("tool_required", s.HarvestGrowth(p.X, p.Z, p.Slot, null, out _).Code);
            Assert.IsTrue(s.Player.Inventory.TryAdd("stone_axe", 1));
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == "stone_axe") s.Player.SelectedHotbar = i;
            var got = new List<ItemAmount>();
            ResourceNodeState node = null;
            for (int i = 0; i < 6 && (node == null || !node.Depleted); i++)
            {
                s.Player.NextActionTime = 0;
                s.Player.Vitals.Stamina = 100f;
                Assert.IsTrue(s.HarvestGrowth(p.X, p.Z, p.Slot, got, out node).Ok);
            }
            Assert.IsTrue(node.Depleted);
            Assert.AreEqual("stump_old", node.DefId);
            Assert.AreEqual(0.0, TestSupport.Content.Node("stump_old").RespawnSeconds, "it does not come back under what is built there");
            Assert.IsTrue(got.All(a => a.ItemId == "wood") && got.Sum(a => a.Quantity) >= 2);
        }

        [Test]
        public void ATreeUnderABuilding_JoinsTheAreaWhenItIsTakenDown_InARunningGameAndInALoadedOne()
        {
            GameSession Area()
            {
                GameSession s = TestSupport.NewSession(7072);
                Plant p = PlantBeside(s, x => x.Kind == Growth.Pine);
                s.World.Exploration.Reveal(p.Position, 60f);
                TestSupport.Build(s.World, "storage_crate", p.Position + new Vec3(2f, 0f, 0f));
                Assert.IsTrue(s.AddWorkZone(p.Position, 20f, out WorkZone zone).Ok);
                zone.Gather = GatherKinds.Wood;
                TestSupport.Run(s, 6, 0.25);
                return s;
            }
            List<string> Growths(WorldState w) => w.ResourceNodes.Values.Where(WoodlandRules.IsGrowth).OrderBy(n => n.Id.Value).Select(n => n.Id.Value + " " + n.SeedKey).ToList();
            GameSession running = Area();
            int covered = Growths(running.World).Count;
            Assert.Greater(covered, 8, "the area was looked through");
            var loaded = new GameSession(TestSupport.Content, WorldStateMapper.FromDto(WorldStateMapper.ToDto(running.World), TestSupport.Content, new List<string>()));
            foreach (GameSession s in new[] { running, loaded })
            {
                Structure crate = s.World.Structures.Values.Single(x => x.PlayerBuilt && x.DefId == "storage_crate");
                s.World.RemoveStructure(crate.Id);
                TestSupport.Run(s, 6, 0.25);
            }
            Assert.Greater(Growths(running.World).Count, covered, "the pine under the crate has joined them");
            CollectionAssert.AreEqual(Growths(running.World), Growths(loaded.World), "the same trees under the same ids");
        }

        [Test]
        public void AGatheringArea_TakesInTheWoodlandInside_AndIsTheSameAfterLoading()
        {
            GameSession s = TestSupport.NewSession(7072);
            Plant p = PlantBeside(s, x => x.Kind == Growth.Pine);
            s.World.Exploration.Reveal(p.Position, 60f);
            int before = s.World.ResourceNodes.Count;
            Assert.IsTrue(s.AddWorkZone(p.Position, 20f, out WorkZone zone).Ok);
            zone.Gather = GatherKinds.Wood;
            int made = WoodlandRules.Enlist(s.World, TestSupport.Content, zone);
            Assert.Greater(made, 8, "the trees of the area");
            Assert.AreEqual(before + made, s.World.ResourceNodes.Count);
            Assert.AreEqual(0, WoodlandRules.Enlist(s.World, TestSupport.Content, zone), "a second look finds nothing new");
            foreach (ResourceNodeState n in s.World.ResourceNodes.Values)
                if (n.SeedKey.Contains(":w"))
                {
                    Assert.IsTrue(zone.Contains(n.Position));
                    Assert.AreNotEqual("boulder_mossy", n.DefId, "stone is not asked for");
                }
            WorldState l = WorldStateMapper.FromDto(WorldStateMapper.ToDto(s.World), TestSupport.Content, new List<string>());
            Assert.AreEqual(s.World.ResourceNodes.Count, l.ResourceNodes.Count);
            foreach (ResourceNodeState n in s.World.ResourceNodes.Values)
                Assert.IsTrue(l.ResourceNodes.TryGetValue(n.Id, out ResourceNodeState back) && back.SeedKey == n.SeedKey, "the same node under the same id");
        }

        [Test]
        public void AnOldWorldKeepsItsBaseOpen_ForGood()
        {
            GameSession s = TestSupport.NewSession(7073);
            Plant p = PlantBeside(s, x => x.Kind == Growth.Spruce);
            TestSupport.Build(s.World, "storage_crate", p.Position);
            WorldDto old = WorldStateMapper.ToDto(s.World);
            old.WoodlandClearings = null; // as it was written before there was any woodland
            WorldState l = WorldStateMapper.FromDto(old, TestSupport.Content, new List<string>());
            Assert.Greater(l.WoodlandClearings.Count, 0);
            Woodland.Tile t = WoodlandRules.TileAt(l, p.X, p.Z);
            Assert.IsFalse(t.Plants.Any(x => Vec3.DistanceXZ(x.Position, p.Position) < 7f), "no tree has grown into the base");
            Assert.Greater(t.Plants.Length, 1000, "and the rest of the forest stands");
            WorldDto first = WorldStateMapper.ToDto(l), second = WorldStateMapper.ToDto(WorldStateMapper.FromDto(WorldStateMapper.ToDto(l), TestSupport.Content, new List<string>()));
            Assert.AreEqual(first.WoodlandClearings.Count, second.WoodlandClearings.Count);
            for (int i = 0; i < first.WoodlandClearings.Count; i++) CollectionAssert.AreEqual(first.WoodlandClearings[i], second.WoodlandClearings[i]);
        }
    }
}
