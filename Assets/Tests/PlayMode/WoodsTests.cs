using System.Linq;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Farming;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>The trees and bushes grown in code: always the same, whole, and alike in all their levels of detail.</summary>
    public class WoodsTests
    {
        [Test]
        public void EveryTreeGrowsTheSameTwiceAndStaysAlikeFromAfar()
        {
            for (int shape = 0; shape < TreeForge.Shapes; shape++)
            {
                TreeForge.ShapeAt(shape, out TreeKind kind, out int variant);
                Assert.AreEqual(shape, TreeForge.ShapeIndex(kind, variant));
                TreeModel near = TreeForge.Grow(kind, variant, 0), again = TreeForge.Grow(kind, variant, 0);
                CollectionAssert.AreEqual(near.Bark.Points, again.Bark.Points);
                CollectionAssert.AreEqual(near.Crown.Points, again.Crown.Points);
                int triangles = int.MaxValue;
                for (int level = 0; level < TreeForge.Levels; level++)
                {
                    TreeModel t = level == 0 ? near : TreeForge.Grow(kind, variant, level);
                    Whole(t.Bark, $"{kind} {variant} level {level} wood");
                    Whole(t.Crown, $"{kind} {variant} level {level} leaves");
                    int count = (t.Bark.Triangles.Count + t.Crown.Triangles.Count) / 3;
                    Assert.Less(count, triangles, $"{kind} {variant}: level {level} is no simpler than the one before");
                    triangles = count;
                    Assert.AreEqual(near.Height, t.Height, near.Height * 0.12f, $"{kind} {variant} level {level}: height");
                }
            }
        }

        [Test]
        public void WhatLooksLikeATreeCanBeCut_YoungOnesStayLow()
        {
            foreach ((ShrubKind shape, Growth kind) in new[] { (ShrubKind.YoungSpruce, Growth.YoungSpruce), (ShrubKind.YoungBirch, Growth.YoungBirch) })
            {
                Assert.IsNull(Plant.NodeOf(kind));
                for (int variant = 0; variant < TreeForge.ShrubVariants; variant++)
                {
                    float most = TreeForge.Grow(shape, variant, 0).Height * Mathf.Max(Woodland.BushSize(kind, false, 1f), Woodland.BushSize(kind, true, 1f));
                    Assert.Less(most, 3.3f, $"{kind} {variant}");
                }
            }
        }

        [Test]
        public void BushesAndStumpsAreWhole()
        {
            for (int kind = 0; kind < TreeForge.ShrubKinds; kind++)
                for (int variant = 0; variant < TreeForge.ShrubVariants; variant++)
                    for (int level = 0; level < TreeForge.ShrubLevels; level++)
                    {
                        TreeModel t = TreeForge.Grow((ShrubKind)kind, variant, level);
                        Assert.Greater(t.Bark.Triangles.Count + t.Crown.Triangles.Count, 0);
                        Whole(t.Bark, $"{(ShrubKind)kind} {variant} level {level} wood");
                        Whole(t.Crown, $"{(ShrubKind)kind} {variant} level {level} leaves");
                    }
            for (int shape = 0; shape < TreeForge.Shapes; shape++)
            {
                TreeForge.ShapeAt(shape, out TreeKind kind, out int variant);
                TreeModel stump = TreeForge.CutStump(kind, variant);
                Whole(stump.Bark, $"{kind} {variant} stump");
                Assert.That(stump.Height, Is.InRange(0.35f, 0.8f), $"{kind} {variant} stump");
            }
        }

        [Test]
        public void TheSoilOfAPlotIsTurnedEarthAndNoBlackSlab([Values("field", "planter", "pot_planter")] string visual, [Values(0f, 60f, 100f)] float water)
        {
            // As the game shows it: a finished plot, repainted by the water in it.
            var plot = new GameObject("Plot");
            var def = new BuildingDefinition { Id = visual + "_in_a_test", Visual = visual, SizeX = visual == "pot_planter" ? 0.6f : 2.2f, SizeY = visual == "field" ? 0.15f : 0.45f, SizeZ = visual == "pot_planter" ? 0.6f : 1.3f };
            StructureVisuals.Build(plot.transform, def, null, false);
            var view = plot.AddComponent<StructureView>();
            view.Def = def;
            view.BuiltComplete = true;
            view.CacheParts();
            var state = new Structure { DefId = def.Id, State = StructureState.Complete, Crop = new CropState { SeedId = "seed_wheat", Growth = 0.5f, Water = water } };
            view.RefreshVisualState(state, 0.02f, Vector3.zero, "grain");
            MeshRenderer soil = plot.GetComponentsInChildren<MeshRenderer>().Single(r => r.sharedMaterial.name.StartsWith("srf:soil:"));
            Color tint = soil.sharedMaterial.GetColor("_BaseColor").linear;
            Color[] worn = soil.GetComponent<MeshFilter>().sharedMesh.colors;
            float red = worn.Average(c => c.r) * tint.r, green = worn.Average(c => c.g) * tint.g, blue = worn.Average(c => c.b) * tint.b;
            Object.DestroyImmediate(plot);
            Assert.LessOrEqual(worn.Max(c => c.r), 1f, "a mesh may keep its colours in bytes");
            Assert.That(0.2126f * red + 0.7152f * green + 0.0722f * blue, Is.InRange(0.05f, 0.14f), "damp earth beside the dry earth of the field (0.11)");
            Assert.That(red, Is.InRange(green * 1.2f, green * 2.2f));
            Assert.Greater(green, blue * 1.2f);
        }

        [Test]
        public void CropsOfEveryFormFillAPlotOfAnySizeAndStandOnIt()
        {
            foreach (CropKind kind in (CropKind[])System.Enum.GetValues(typeof(CropKind)))
                foreach (var (width, depth) in new[] { (2.1f, 1.2f), (1.9f, 1.1f), (1.4f, 0.65f), (0.5f, 0.5f) })
                    for (int stage = 0; stage < TreeForge.CropStages; stage++)
                    {
                        string what = $"{kind}, {(CropStage)stage}, on {width} x {depth}";
                        TreeModel plot = TreeForge.Grow(kind, width, depth, (CropStage)stage), far = TreeForge.Grow(kind, width, depth, (CropStage)stage, 1);
                        Whole(plot.Crown, what);
                        Whole(far.Crown, what + ", from afar");
                        // Drawn within thirty metres only; from farther off a plot costs a third of it at most.
                        Assert.Less(plot.Crown.Triangles.Count / 3, 11000, what);
                        Assert.Less(far.Crown.Triangles.Count / 3, 3500, what);
                        Assert.LessOrEqual(far.Crown.Triangles.Count, plot.Crown.Triangles.Count, what);
                        Assert.AreEqual(plot.Height, far.Height, plot.Height * 0.35f + 0.03f, what + ": as tall from afar");
                        float left = 0f, right = 0f;
                        for (int i = 0; i < plot.Crown.Points.Count; i++)
                        {
                            Assert.That(plot.Crown.Points[i].Y, Is.GreaterThan(-0.16f), what);
                            Assert.That(Mathf.Abs(plot.Crown.Points[i].X) - width * 0.5f, Is.LessThan(0.62f), what);
                            Assert.That(Mathf.Abs(plot.Crown.Points[i].Z) - depth * 0.5f, Is.LessThan(0.62f), what);
                            left = Mathf.Min(left, plot.Crown.Points[i].X);
                            right = Mathf.Max(right, plot.Crown.Points[i].X);
                        }
                        Assert.Greater(right - left, width * 0.2f, what);
                    }
        }

        [Test]
        public void OnlyWhatCanBeHarvestedLooksRipe()
        {
            // Orange, golden, red: more red than green, and bright.
            float Warm(CropKind kind, CropStage stage)
            {
                TreeModel t = TreeForge.Grow(kind, 2.1f, 1.2f, stage);
                return t.Crown.Colours.Count(c => c.X > c.Y * 1.25f && c.X > 0.3f) / (float)t.Crown.Colours.Count;
            }
            foreach (CropKind kind in new[] { CropKind.Grain, CropKind.Vine, CropKind.Flower })
            {
                Assert.AreEqual(0f, Warm(kind, CropStage.Sprout), $"{kind}, just up");
                Assert.AreEqual(0f, Warm(kind, CropStage.Young), $"{kind}, half grown");
                Assert.AreEqual(0f, Warm(kind, CropStage.Green), $"{kind}, full grown and green");
                Assert.Greater(Warm(kind, CropStage.Ripe), 0.05f, $"{kind}, ripe");
            }
            Assert.AreEqual(CropStage.Ripe, CropPlants.StageOf(1f));
            Assert.AreNotEqual(CropStage.Ripe, CropPlants.StageOf(0.999f), "it cannot be harvested yet");
            float tall = 0f;
            for (int stage = 0; stage < TreeForge.CropStages - 1; stage++)
            {
                float now = TreeForge.Grow(CropKind.Tall, 2.1f, 1.2f, (CropStage)stage).Height;
                Assert.GreaterOrEqual(now, tall);
                tall = now;
            }
        }

        [Test]
        public void ACropStaysWhatWasSownWhenNobodySaysItsForm()
        {
            // The hours of sleep are drawn without asking what a seed grows into.
            var plot = new GameObject("Plot");
            StructureVisuals.Build(plot.transform, new BuildingDefinition { Id = "field_in_a_test", Visual = "field", SizeX = 2.2f, SizeY = 0.15f, SizeZ = 1.3f }, null, false);
            CropPlants plants = plot.GetComponentsInChildren<CropPlants>(true).Single();
            Assert.IsNull(plants.Stage, "nothing grows on a plot that was not sown");
            plants.Show(true, "grain", 0.6f);
            string grain = plants.GetComponentsInChildren<MeshFilter>()[0].sharedMesh.name;
            plants.Show(true, null, 1f);
            string later = plants.GetComponentsInChildren<MeshFilter>()[0].sharedMesh.name;
            CropStage? ripe = plants.Stage;
            plants.Show(false, null, 0f);
            CropStage? none = plants.Stage;
            Object.DestroyImmediate(plot);
            StringAssert.Contains("Grain", grain);
            StringAssert.Contains("Grain", later);
            Assert.AreEqual(CropStage.Ripe, ripe);
            Assert.IsNull(none);
        }

        [Test]
        public void AFieldIsSeenAsFarAsARipeOneAndFromAcrossTheFarm([Values(0f, 0.02f, 0.05f, 0.5f, 1f)] float growth)
        {
            var plot = new GameObject("Plot");
            var def = new BuildingDefinition { Id = "field_in_a_test", Visual = "field", SizeX = 2.2f, SizeY = 0.15f, SizeZ = 1.3f };
            StructureVisuals.Build(plot.transform, def, null, false);
            var view = plot.AddComponent<StructureView>();
            view.Def = def;
            view.BuiltComplete = true;
            view.CacheParts();
            view.RefreshVisualState(new Structure { DefId = def.Id, State = StructureState.Complete, Crop = new CropState { SeedId = "wheat_seed", Growth = growth, Water = 80f } }, 0.02f, Vector3.zero, "grain");
            LODGroup group = plot.GetComponentsInChildren<LODGroup>().Single();
            LOD[] levels = group.GetLODs();
            int shown = levels[levels.Length - 1].renderers.Count(r => r != null && r.enabled && r.gameObject.activeInHierarchy && r.GetComponent<MeshFilter>().sharedMesh != null);
            float size = group.size * group.transform.lossyScale.y, gone = levels[levels.Length - 1].screenRelativeTransitionHeight;
            Object.DestroyImmediate(plot);
            // Seed lies in the ground: a bed that has just been sown is bare.
            Assert.AreEqual(growth >= CropPlants.Up ? 1 : 0, shown, "what has come up is drawn, and nothing before");
            // Low (0.65) and the strategic view (50 degrees).
            Assert.Greater(size * 0.65f / (2f * Mathf.Tan(25f * Mathf.Deg2Rad) * gone), 150f, "metres from which it is seen on Low");
        }

        [Test]
        public void ASownPlotCanBeToldFromBareEarthFromAcrossTheFarm([Values("leafy", "grain", "tall", "vine", "flower")] string form, [Values(0f, 0.1f, 0.35f)] float growth, [Values(0f, 100f)] float water)
        {
            var plot = new GameObject("Plot");
            var def = new BuildingDefinition { Id = "field_in_a_test", Visual = "field", SizeX = 2.2f, SizeY = 0.15f, SizeZ = 1.3f };
            StructureVisuals.Build(plot.transform, def, null, false);
            var view = plot.AddComponent<StructureView>();
            view.Def = def;
            view.BuiltComplete = true;
            view.CacheParts();
            MeshRenderer soil = plot.GetComponentsInChildren<MeshRenderer>().Single(r => r.sharedMaterial.name.StartsWith("srf:soil:"));
            float Green(string seed, float away)
            {
                view.RefreshVisualState(new Structure { DefId = def.Id, State = StructureState.Complete, Crop = new CropState { SeedId = seed, Growth = growth, Water = water } }, 0.02f, new Vector3(0f, 0f, -away), form);
                Color c = soil.sharedMaterial.GetColor("_BaseColor").linear;
                return c.g / c.r;
            }
            float bare = Green("", 30f), near = Green("wheat_seed", 3f), far = Green("wheat_seed", 30f);
            Object.DestroyImmediate(plot);
            Assert.AreEqual(bare, near, 0.001f, "from near by the bed is earth, and the leaves can be seen");
            // Just sown it is a trace, or the bed would look like a painted strip; it grows as the leaves spread.
            Assert.Greater(far, bare * (growth < 0.05f ? 1.06f : growth < 0.2f ? 1.2f : 1.4f), "from afar it has the green of what grows on it");
            if (growth < 0.05f) Assert.Less(far, bare * 1.25f, "nothing covers a bed that has just been sown");
        }

        [Test]
        public void EveryModelHasItsMeshes()
        {
            for (int model = 0; model < WoodsKit.Models; model++)
                for (int level = 0; level < WoodsKit.Levels; level++)
                {
                    WoodsKit.Look look = WoodsKit.Get(model, level);
                    Assert.IsNotNull(look.Mesh, $"model {model} level {level}");
                    Assert.IsTrue(look.Wood || look.Leaves);
                    Assert.AreEqual(look.Leaves, look.Mesh.GetIndexCount(1) > 0);
                }
            Assert.IsTrue(WoodsKit.Bark.enableInstancing && WoodsKit.Crown.enableInstancing);
            for (int i = 0; i < WoodsKit.Trees; i++) Assert.That(WoodsKit.CardHeight[i], Is.EqualTo(WoodsKit.Heights[i]).Within(0.2f));
        }

        [Test]
        public void TheForestFloorLiesUnderTheTreesAndTilesMeet()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, 3, coast: true, northbridge: true, hillside: true);
            for (int x = 10; x <= 14; x++)
                for (int z = 12; z <= 15; z++) layout.EnsureChunk(x, z);
            GroundWeights Paint(int x, int z) =>
                WorldBuilder.PaintSplat(layout, 20261107, x * 512, z * 512, 512, WorldBuilder.CollectFeatures(layout, x * 512, z * 512, 512));
            GroundWeights here = Paint(12, 13), again = Paint(12, 13), east = Paint(13, 13);
            WoodlandField woods = layout.Woods.Field(layout, 20261107, 12, 13);
            float[] a = new float[here.Layers], b = new float[again.Layers], c = new float[east.Layers];
            float under = 0f, open = 0f;
            int deep = 0, clear = 0;
            for (float z = 6660f; z < 7160f; z += 3f)
            {
                for (float x = 6150f; x < 6650f; x += 3f)
                {
                    here.Sample(x, z, a);
                    again.Sample(x, z, b);
                    CollectionAssert.AreEqual(a, b);
                    float cover = woods.Cover(x, z);
                    if (cover > 0.95f && woods.Trail(x, z) > 5f)
                    {
                        under += a[TerrainSurfaces.ForestFloor] + a[TerrainSurfaces.Dirt];
                        deep++;
                    }
                    else if (cover < 0.01f)
                    {
                        open += a[TerrainSurfaces.ForestFloor];
                        clear++;
                    }
                }
                here.Sample(6656f, z, a);
                east.Sample(6656f, z, c);
                for (int i = 0; i < Mathf.Min(a.Length, c.Length); i++) Assert.AreEqual(a[i], c[i], 0.03f, $"layer {i} at the seam, z {z}");
            }
            Assert.Greater(deep, 500);
            Assert.Greater(under / deep, 0.6f, "in closed forest");
            Assert.Less(open / Mathf.Max(1, clear), 0.15f, "in the open");
        }

        /// <summary>The way in to a house of the city crosses the paving before it: beside it lies no strip of earth and dry grass, and tiles still meet.</summary>
        [Test]
        public void AWayInOverPavingHasNoVergeInIt()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, 3, coast: true, northbridge: true, hillside: true);
            for (int x = 1; x <= 4; x++)
                for (int z = 12; z <= 14; z++) layout.EnsureChunk(x, z);
            GroundWeights Paint(int x) => WorldBuilder.PaintSplat(layout, 20261107, x * 512, 13 * 512, 512, WorldBuilder.CollectFeatures(layout, x * 512, 13 * 512, 512));
            GroundWeights here = Paint(2), east = Paint(3);
            var w = new float[here.Layers];
            float Hard(Vector3 p)
            {
                here.Sample(p.x, p.z, w);
                return w[TerrainSurfaces.Asphalt] + w[GroundSurfaces.Paving] + w[GroundSurfaces.RoadPaint];
            }
            int beside = 0;
            float least = 1f;
            foreach (RoadPath way in layout.Roads.Where(r => r.StreetClass == "entrance" && r.Surface.Count == 2))
            {
                Vector3 door = way.Surface[0].ToUnity(), street = way.Surface[1].ToUnity(), at = Vector3.Lerp(door, street, 0.2f), aside = Vector3.Cross(Vector3.up, street - door).normalized;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 near = at + aside * (side * 2.4f), off = at + aside * (side * 8f);
                    // Only where the paving goes on beyond the reach of a verge.
                    if (Mathf.Min(near.x, off.x) < 1024f || Mathf.Max(near.x, off.x) > 1536f || Mathf.Min(near.z, off.z) < 6656f || Mathf.Max(near.z, off.z) > 7168f || Hard(off) < 0.8f) continue;
                    beside++;
                    least = Mathf.Min(least, Hard(near));
                }
            }
            Assert.Greater(beside, 100, "ways in over paving");
            Assert.Greater(least, 0.6f, "hard ground right beside the way");
            var c = new float[east.Layers];
            for (float z = 6660f; z < 7160f; z += 3f)
            {
                here.Sample(1536f, z, w);
                east.Sample(1536f, z, c);
                for (int i = 0; i < Mathf.Min(w.Length, c.Length); i++) Assert.AreEqual(w[i], c[i], 0.03f, $"layer {i} at the seam, z {z}");
            }
        }

        /// <summary>A way in, a track, a side road or a railway ends on or crosses the asphalt of a road without kerbs: no gravel and dry grass lie in its lanes.</summary>
        [Test]
        public void TheAsphaltOfARoadWithoutKerbsIsWhole()
        {
            const int X = 3, Z = 6;
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, 3, coast: true, northbridge: true, hillside: true);
            for (int x = X - 1; x <= X + 1; x++)
                for (int z = Z - 1; z <= Z + 1; z++) layout.EnsureChunk(x, z);
            GroundWeights here = WorldBuilder.PaintSplat(layout, 20261107, X * 512, Z * 512, 512, WorldBuilder.CollectFeatures(layout, X * 512, Z * 512, 512));
            var w = new float[here.Layers];
            int on = 0;
            foreach (RoadPath r in layout.Roads.Where(r => r.Paved && !r.HasPavements && !r.FootOnly && !r.Rail))
                for (int i = 1; i < r.Points.Count; i++)
                {
                    Vector3 from = r.Points[i - 1].ToUnity(), to = r.Points[i].ToUnity(), along = new Vector3(to.x - from.x, 0f, to.z - from.z);
                    float length = along.magnitude;
                    if (length < 0.1f) continue;
                    along /= length;
                    for (float t = 0.5f; t < length; t += 1f)
                        for (int side = -1; side <= 1; side++)
                        {
                            Vector3 p = from + along * t + new Vector3(-along.z, 0f, along.x) * (side * (r.Width * 0.5f - 0.9f));
                            if (p.x < X * 512 || p.x > X * 512 + 512 || p.z < Z * 512 || p.z > Z * 512 + 512) continue;
                            here.Sample(p.x, p.z, w);
                            on++;
                            Assert.Greater(w[TerrainSurfaces.Asphalt] + w[GroundSurfaces.Paving] + w[GroundSurfaces.RoadPaint], 0.6f, $"{r.StreetClass} at {p.x:0.0}, {p.z:0.0}");
                        }
                }
            Assert.Greater(on, 5000, "places on the lanes");
        }

        private static void Whole(TreeMesh m, string what)
        {
            Assert.IsTrue(m.Triangles.All(i => i >= 0 && i < m.Points.Count), what + ": corner without a point");
            Assert.Less(m.Points.Count, 65000, what);
            for (int i = 0; i < m.Points.Count; i++)
            {
                Assert.IsFalse(float.IsNaN(m.Points[i].X + m.Points[i].Y + m.Points[i].Z + m.Normals[i].X + m.Uvs[i].X + m.Uvs[i].Y + m.Colours[i].X + m.Sway[i].X), what + ": not a number");
                Assert.AreEqual(1f, m.Normals[i].Length(), 0.02f, what + ": normal");
                Assert.That(m.Colours[i].W, Is.InRange(0f, 1.001f), what + ": openness");
            }
        }
    }
}
