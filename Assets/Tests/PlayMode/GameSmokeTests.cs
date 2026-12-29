using System.Collections;
using System.IO;
using System.Linq;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ItemIcons = Afterfall.Presentation.UI.ItemIcons;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>
    /// End-to-end smoke tests that load the real main scene, start a game through the
    /// bootstrap and drive it with simulated keyboard input.
    /// </summary>
    public class GameSmokeTests : SimulatedInput
    {
        private const string MainScene = "Assets/_Afterfall/Scenes/Main.unity";
        private Keyboard _keyboard;
        private Mouse _mouse;

        public override void Setup()
        {
            base.Setup();
#if UNITY_EDITOR
            GameBootstrap.PlayModeSaveRoot = Path.Combine(Application.temporaryCachePath, "AfterfallSmoke", System.Guid.NewGuid().ToString("N"));
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
#if UNITY_EDITOR
            GameBootstrap.PlayModeSaveRoot = null;
#endif
            base.TearDown();
        }

        [Test]
        public void OnlyNearbySectorsInvalidateTheLocalMap()
        {
            var layout = WorldGenerator.Generate(20261107, 3, 3);
            var origin = new Vector2(5 * WorldLayout.ChunkSize, 5 * WorldLayout.ChunkSize);
            ulong Coverage(Vector2 corner) => Afterfall.Presentation.UI.MapTextures.DetailCoverage(layout, corner);
            ulong city = Coverage(origin);
            ulong edge = Coverage(Vector2.zero);
            Assert.NotNull(layout.EnsureChunk(0, 0));
            Assert.AreEqual(city, Coverage(origin));
            Assert.AreNotEqual(edge, Coverage(Vector2.zero));
            Assert.NotNull(layout.EnsureChunk(4, 5)); // crossing the west edge
            ulong border = Coverage(origin);
            Assert.AreNotEqual(city, border);
            Assert.NotNull(layout.EnsureChunk(6, 6));
            Assert.AreNotEqual(border, Coverage(origin));
        }

        [Test]
        public void StationaryPlayersAtMapEdgesKeepTheExistingDetailTexture()
        {
            const float size = 10240;
            foreach (float x in new[] { 0, 17, 512, size - 14, size })
                foreach (float z in new[] { 0, 100, size - 150, size })
                {
                    var origin = new Vector2(x < 1024 ? 0 : size - 1024, z < 1024 ? 0 : size - 1024);
                    bool Moved(float a, float b) => Afterfall.Presentation.UI.MapTextures.MovedBeyondDetail(
                        new Afterfall.Core.Vec3(a, 0, b), origin, size);
                    Assert.IsFalse(Moved(x, z));
                    Assert.IsTrue(Moved(size * .5f, z));
                    Assert.IsTrue(Moved(x, size * .5f));
                }
        }

        [Test]
        public void GroundPaintMatchesAtSharedEdgesAndTracksTheOriginalBiome()
        {
            var basin = (BasinWorld)WorldGenerator.Generate(20261107, 3, 3).Chunks;
            double sum = 0;
            float peak = 0;
            int n = 0;
            void Compare(float a, float b)
            {
                float error = Mathf.Abs(a - b);
                peak = Mathf.Max(error, peak);
                sum += error;
                n++;
            }
            foreach (var (x, z) in new[] { (79, 55), (81, 95), (31, 4), (14, 81), (101, 47), (26, 100) })
            {
                int x0 = x * 512, z0 = z * 512;
                var rows = new WorldBuilder.PaintBiomes(basin, x0, z0);
                var next = new WorldBuilder.PaintBiomes(basin, x0 + 512, z0);
                for (int j = 0; j <= 512; j += 5)
                {
                    float wz = z0 + j + .375f;
                    rows.BeginRow(wz);
                    next.BeginRow(wz);
                    Assert.AreEqual(next.Sample(x0 + 512).Forest, rows.Sample(x0 + 512).Forest, .000001f);
                    for (int i = 0; i < 512; i += 7)
                    {
                        float wx = x0 + i + .75f;
                        var exact = basin.Biome(wx, wz);
                        var paint = rows.Sample(wx);
                        Compare(exact.Forest, paint.Forest);
                        Compare(exact.Mountain, paint.Mountain);
                        Compare(exact.Moor, paint.Moor);
                        Compare(exact.Marsh, paint.Marsh);
                        Compare(exact.Badlands, paint.Badlands);
                        Compare(exact.Beach, paint.Beach);
                        Compare(exact.City, paint.City);
                        Compare(exact.Farm, paint.Farm);
                        Compare(exact.Snow, paint.Snow);
                    }
                }
                // A second paint worker may start midway or at the last row.
                rows.BeginRow(z0 + 512);
                rows.BeginRow(z0 + 256);
                Assert.AreEqual(basin.Biome(x0 + 64, z0 + 256).Snow, rows.Sample(x0 + 64).Snow);
            }
            Debug.Log($"[Biome paint] {n} channels, mean {sum / n:F7}, maximum {peak:F7}");
            Assert.Less(sum / n, .0005);
            Assert.Less(peak, .02f);
        }

        [Test]
        public void AbandonedGroundDoesNotPublishPartialRows()
        {
            var layout = WorldGenerator.Generate(20261107, 3, 3);
            var chunk = layout.EnsureChunk(5, 5);
            var features = WorldBuilder.CollectFeatures(layout, chunk.MinX, chunk.MinZ, 512);
            var pool = new GroundWeights.Pool();
            int checks = 0;
            var result = WorldBuilder.PaintSplat(layout, 20261107, chunk.MinX, chunk.MinZ, 512, features,
                false, pool, () => ++checks > 2);
            Assert.IsNull(result);
            Assert.AreEqual(4, checks, "Start, first row, cancellation and release");
        }

        [Test]
        public void CancelledPaintLeavesNoResidueAtPageEdges()
        {
            var layout = WorldGenerator.Generate(20261107, 3, coast: true);
            var pool = new GroundWeights.Pool();
            var old = new WorldBuilder.TileFeatures { Segments = System.Array.Empty<WorldBuilder.Segment>() };
            var next = new WorldBuilder.TileFeatures { Segments = System.Array.Empty<WorldBuilder.Segment>() };
            // The first stamp straddles four pages. The next paint must clear
            // all rented pages, including texels outside its own footprint.
            old.Freight.Add(new Afterfall.Core.Vec3(1088, 0, 3648));
            next.Freight.Add(new Afterfall.Core.Vec3(1090, 0, 3650));
            int checks = 0;
            Assert.IsNull(WorldBuilder.PaintSplat(layout, 20261107, 1024, 3584, 512, old,
                false, pool, () => ++checks > 3));
            var reused = WorldBuilder.PaintSplat(layout, 20261107, 1024, 3584, 512, next, false, pool);
            var fresh = WorldBuilder.PaintSplat(layout, 20261107, 1024, 3584, 512, next, false);
            float[] a = new float[reused.Layers], b = new float[fresh.Layers];
            for (int z = 3638; z <= 3658; z++)
                for (int x = 1078; x <= 1098; x++)
                {
                    reused.Sample(x, z, a);
                    fresh.Sample(x, z, b);
                    CollectionAssert.AreEqual(b, a);
                }
        }

        [Test]
        public void VehicleTerrainQueueFollowsTravelBeforeNearbyScenery()
        {
            Vector3 car = new Vector3(513, 85, 513);
            Vector3 east = Vector3.right * 26f;
            float lane = TerrainStreamer.TileRank(car, east, 2, 1);
            Assert.Less(TerrainStreamer.TileRank(car, east, 1, 1), lane);
            Assert.Less(lane, 0, "The next road sector needs the priority slot");
            Assert.Less(lane, TerrainStreamer.TileRank(car, east, 0, 1));
            Assert.Less(lane, TerrainStreamer.TileRank(car, east, 1, 0));
            Assert.GreaterOrEqual(TerrainStreamer.TileRank(car, east, 2, 0), 0);
            Assert.Less(TerrainStreamer.TileRank(car, -east, 0, 1), 0);
            Assert.GreaterOrEqual(TerrainStreamer.TileRank(car, Vector3.zero, 0, 1), 0);
            Assert.GreaterOrEqual(TerrainStreamer.TileRank(car, east * .1f, 2, 1), 0);
        }

        [Test]
        public void VehicleTerrainQueueKeepsBothSidesOfADiagonalCrossingInOrder()
        {
            Vector3 car = new Vector3(65000, 12, 64960);
            Vector3 northeast = new Vector3(13, 1, 13);
            float first = TerrainStreamer.TileRank(car, northeast, 127, 126);
            float second = TerrainStreamer.TileRank(car, northeast, 127, 127);
            Assert.Less(first, second);
            Assert.Less(second, 0);
            Assert.GreaterOrEqual(TerrainStreamer.TileRank(car, northeast, 126, 127), 0);
        }

        [Test]
        public void HolesCloseByAreFilledBeforeGroundIsPaintedAgain()
        {
            Vector3 car = new Vector3(513, 85, 513), east = Vector3.right * 26f;
            GroundNeed Need(Vector3 from, Vector3 velocity, int x, int z) => TerrainStreamer.NeedOf(TerrainStreamer.TileRank(from, velocity, x, z));
            Assert.AreEqual(GroundNeed.Underfoot, Need(car, east, 1, 1), "where it stands");
            Assert.AreEqual(GroundNeed.OnTheWay, Need(car, east, 2, 1), "the next sector of its road");
            Assert.AreEqual(GroundNeed.Underfoot, Need(car + Vector3.right * 480f, east, 2, 1), "and once it is right before it");
            Assert.AreEqual(GroundNeed.Underfoot, Need(car, Vector3.zero, 0, 1), "a step away");
            Assert.AreEqual(GroundNeed.Ahead, Need(car + Vector3.right * 200f, Vector3.zero, 0, 1));
            Assert.AreEqual(GroundNeed.Ahead, TerrainStreamer.NeedOf(TerrainStreamer.RepaintRank));
            Assert.Less(TerrainStreamer.TileRank(car, Vector3.zero, 0, 1), TerrainStreamer.RepaintRank);
            Assert.Less(TerrainStreamer.TileRank(car, east, 2, 1), TerrainStreamer.RepaintRank);
            Assert.Less(TerrainStreamer.RepaintRank, TerrainStreamer.TileRank(car + Vector3.right * 200f, Vector3.zero, 0, 1));
        }

        [Test]
        public void AirfieldHasMeasuredMarkingsAndPavedCargoStops()
        {
            var layout = WorldGenerator.Generate(20261107, 3, 3);
            var poi = layout.Pois.Single(p => p.Id == "centre_air");
            var chunk = layout.EnsureChunk(WorldLayout.ChunkOf(poi.Center.X), WorldLayout.ChunkOf(poi.Center.Z));
            var features = WorldBuilder.CollectFeatures(layout, chunk.MinX, chunk.MinZ, 512);
            Assert.AreEqual(2, features.Freight.Count);
            Assert.AreEqual(9, features.Segments.Count(r => r.Marked));
            var runway = features.Segments.Single(r => r.StreetClass == "runway");
            Assert.AreEqual(350f, runway.StreetLength);
            Assert.AreEqual(350f, runway.Length);
        }

        [TestCase(513, 3)]
        [TestCase(257, 1)]
        public void StagedHeightUploadMatchesOneShotAcrossAllRows(int side, int calls)
        {
            var direct = new TerrainData { heightmapResolution = side };
            var staged = new TerrainData { heightmapResolution = side };
            try
            {
                var heights = new float[side, side];
                for (int z = 0; z < side; z++)
                    for (int x = 0; x < side; x++)
                        heights[z, x] = (z * side + x) / (float)(side * side);
                direct.SetHeights(0, 0, heights);
                float[,] band = null;
                int row = 0;
                for (int i = 1; i <= calls; i++)
                    Assert.AreEqual(i == calls, TerrainStreamer.UploadRows(staged, heights, ref band, ref row));
                staged.SyncHeightmap();
                var expected = direct.GetHeights(0, 0, side, side);
                var actual = staged.GetHeights(0, 0, side, side);
                for (int z = 0; z < side; z++)
                    for (int x = 0; x < side; x++)
                        if (actual[z, x] != expected[z, x]) Assert.Fail($"Different terrain height at ({x}, {z})");
            }
            finally
            {
                Object.Destroy(direct);
                Object.Destroy(staged);
            }
        }

        [TestCase(10)]
        [TestCase(12)]
        public void PackedTerrainPreservesChannelsAndOrientation(int count)
        {
            var layers = Enumerable.Range(0, count).Select(i => new TerrainLayer()).ToArray();
            var data = new TerrainData { alphamapResolution = 64, terrainLayers = layers };
            var control = data.alphamapTextures;
            try
            {
                var weights = new GroundWeights(64, count, 0, 0, 63);
                var values = new float[count];
                for (int z = 0; z < 64; z++)
                    for (int x = 0; x < 64; x++)
                    {
                        System.Array.Clear(values, 0, values.Length);
                        values[(x + z * 3) % count] = .75f;
                        values[(x + z * 3 + 1) % count] = .25f;
                        weights.Set(x, z, values);
                    }
                Assert.AreEqual(control.Length, weights.MapCount);
                for (int i = 0; i < weights.MapCount; i++) weights.Upload(data, i);
                data.SetBaseMapDirty();
                var samples = data.GetAlphamaps(0, 0, 64, 64);
                for (int z = 0; z < 64; z += 7)
                    for (int x = 0; x < 64; x++)
                    {
                        weights.Sample(x, z, values);
                        for (int i = 0; i < count; i++)
                        {
                            float expected = i == (x + z * 3) % count ? .75f : i == (x + z * 3 + 1) % count ? .25f : 0f;
                            Assert.AreEqual(expected, samples[z, x, i], .005f);
                            Assert.AreEqual(expected, values[i], .005f);
                        }
                    }
            }
            finally
            {
                Object.Destroy(data);
                foreach (var texture in control) Object.Destroy(texture);
                foreach (var layer in layers) Object.Destroy(layer);
            }
        }

        [Test]
        public void RenderScaleRequiresSustainedGpuPressureAndRecoversGradually()
        {
            var budget = new GpuBudget();
            void Frames(int count, double gpu, double wall)
            {
                for (int i = 0; i < count; i++) budget.Sample(gpu, wall);
            }

            Frames(45, 7, 45); // CPU or display stall
            Frames(45, 22, 10); // timing backlog with steady delivery
            Frames(1, 100, 100);
            Frames(44, 7, 9);
            Assert.AreEqual(1f, budget.Scale);
            Frames(45, 23, 24);
            Assert.AreEqual(.85f, budget.Scale);
            Frames(90, 23, 24);
            Assert.AreEqual(.75f, budget.Scale);
            Frames(270, 14, 14);
            Frames(269, 8, 9);
            Assert.AreEqual(.75f, budget.Scale);
            Frames(1, 8, 9);
            Assert.AreEqual(.85f, budget.Scale);
            Frames(270, 8, 9);
            Assert.AreEqual(1f, budget.Scale);
            Frames(45, 25, 30);
            Frames(90, 0, 30);
            Assert.AreEqual(1f, budget.Scale, "missing GPU timings must restore full resolution");
        }

        private static CityMesher.Raising Raise(CityMesher.Prepared chunk, Transform parent)
        {
            var raising = new CityMesher.Raising(chunk, parent);
            while (raising.Step()) { }
            raising.Root.SetActive(true);
            return raising;
        }

        private static ChunkContent TwoHouses()
        {
            var chunk = new ChunkContent(2, 13);
            for (int i = 0; i < 2; i++)
                chunk.Blocks.Add(new PropPlacement { Kind = "city_midrise", Position = new Afterfall.Core.Vec3(chunk.MinX + 40 + i * 30, 0, chunk.MinZ + 60), Size = new Afterfall.Core.Vec3(21.6f, 11.7f, 14.4f), Variant = 245, InteriorRevision = 5 });
            return chunk;
        }

        [UnityTest]
        public IEnumerator AHouseLeavesTheMergedStreetAndComesBackWithTheRestUntouched()
        {
            CityMesher.Prepare();
            var parent = new GameObject("Two houses");
            try
            {
                CityMesher.Raising street = Raise(CityMesher.PrepareDetailed(TwoHouses()), parent.transform);
                yield return new WaitUntil(() => street.Drawn.Settled);
                Mesh[] meshes = street.Root.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).ToArray();
                int[][] whole = meshes.Select(Indices).ToArray();
                street.Drawn.Show(0, false);
                yield return null;
                int gone = 0, kept = 0;
                for (int m = 0; m < meshes.Length; m++)
                {
                    int[] now = Indices(meshes[m]);
                    for (int i = 0; i < now.Length; i += 3)
                    {
                        if (now[i] == whole[m][i] && now[i + 1] == whole[m][i + 1] && now[i + 2] == whole[m][i + 2]) kept++;
                        else if (now[i] == 0 && now[i + 1] == 0 && now[i + 2] == 0) gone++;
                        else Assert.Fail($"{meshes[m].name}: a triangle is neither there nor gone");
                    }
                }
                Assert.Greater(gone, 1000);
                Assert.Greater(kept, 1000);
                street.Drawn.Show(1, false);
                street.Drawn.Show(1, true);
                street.Drawn.Show(0, true);
                yield return null;
                for (int m = 0; m < meshes.Length; m++) CollectionAssert.AreEqual(whole[m], Indices(meshes[m]), meshes[m].name);
                street.Abandon();
            }
            finally { Object.Destroy(parent); }
        }

        // As the graphics card has them: the mesh is not kept in main memory.
        private static int[] Indices(Mesh mesh)
        {
            using GraphicsBuffer buffer = mesh.GetIndexBuffer();
            var all = new ushort[buffer.count];
            buffer.GetData(all);
            return System.Array.ConvertAll(all, i => (int)i);
        }

        [UnityTest]
        public IEnumerator AStreetDrawnAgainMakesNoNewArrays()
        {
            CityMesher.Prepare();
            var parent = new GameObject("A street twice");
            var kit = new CityMesher.Kit();
            ChunkContent chunk = TwoHouses();
            void Draw()
            {
                CityMesher.Raising street = Raise(CityMesher.PrepareDetailed(chunk, kit), parent.transform);
                street.Abandon();
                kit.Recycle();
            }
            try
            {
                Draw();
                int made = MeshBuffers.Made;
                Draw();
                Draw();
                Assert.AreEqual(made, MeshBuffers.Made);
                Assert.LessOrEqual(MeshBuffers.Held, MeshBuffers.Most);
            }
            finally { Object.Destroy(parent); }
            yield return null;
        }

        [Test]
        public void ATowerKeepsItsRibsAndBandsABlockAway()
        {
            // As CityMesher asks for them: all of it, what is left a block away, and only the outline.
            var wall = new Color(.5f, .5f, .5f);
            Mesh Tower(int style, int floors, bool far, bool ribbed)
            {
                var m = new MeshBuilder();
                float top = floors * BuildingPlans.CityFloorHeight + 1f;
                Frontage.Accents(m, style, 25.2f, 18f, top, floors, false, skyline: far && !(ribbed && floors >= 9), metro: true, wall: ribbed ? wall : (Color?)null);
                if (ribbed) HillsideArchitecture.FromAfar(m, style, 25.2f, 18f, top, floors, false, Programme.Standard, null, wall);
                else HillsideArchitecture.Build(m, style, 25.2f, 18f, top, floors, false, Programme.Standard, null, far);
                return m.Build("Tower");
            }
            int Corner(float v) => Mathf.RoundToInt(v * 100f);
            for (int look = 0; look < 16; look++)
            {
                // The roofline and the bands by turns, the ribs at the sides along with them.
                int style = (look & 3) << 12 | (look >> 2) << 6 | (look >> 2) << 16;
                Mesh near = Tower(style, 14, false, false), away = Tower(style, 14, true, true), outline = Tower(style, 14, true, false);
                var there = new System.Collections.Generic.HashSet<(int, int, int)>(near.vertices.Select(v => (Corner(v.x), Corner(v.y), Corner(v.z))));
                Assert.IsTrue(away.vertices.All(v => there.Contains((Corner(v.x), Corner(v.y), Corner(v.z)))), $"look {look}: nothing stands elsewhere than nearby");
                int triangles = (int)away.GetIndexCount(0) / 3, plain = (int)outline.GetIndexCount(0) / 3;
                Assert.That(triangles - plain, Is.InRange(200, 2000), $"look {look}: {plain} triangles for the outline");
                // A lower house keeps its corners, bands and piers as well, in a few faces (HouseShapeTests): a street of them lost all its colours a block away.
                Assert.That((int)Tower(style, 6, true, true).GetIndexCount(0) / 3, Is.InRange(16, 400), $"look {look}: a lower house");
            }
        }

        [UnityTest]
        public IEnumerator SmallStreetFurnitureStaysInItsOwnCell()
        {
            CityMesher.Prepare();
            var chunk = new ChunkContent(2, 13);
            var pieces = new[] { ChunkContent.Kerb.Bench, ChunkContent.Kerb.Bin,
                ChunkContent.Kerb.Telephone, ChunkContent.Kerb.Planter, ChunkContent.Kerb.Sign };
            for (int i = 0; i < pieces.Length; i++)
            {
                float x = chunk.MinX + (i < 2 ? 48 : 300) + i * 4;
                chunk.StreetSides.Add((new Afterfall.Core.Vec3(x, 0, chunk.MinZ + 64), 90, pieces[i]));
            }
            var parent = new GameObject("Local street furniture");
            try
            {
                var root = Raise(CityMesher.PrepareDetailed(chunk), parent.transform).Root;
                var groups = root.GetComponentsInChildren<LODGroup>().OrderBy(g => g.localReferencePoint.x).ToArray();
                Assert.AreEqual(2, groups.Length);
                int count = 0;
                for (int i = 0; i < groups.Length; i++)
                {
                    var close = groups[i].GetLODs().Single().renderers;
                    Assert.AreEqual(i == 0 ? 2 : 3, close.Length, "one batch per local material");
                    foreach (var renderer in close)
                    {
                        var bounds = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
                        Assert.That(bounds.min.x, Is.GreaterThan(256f * i));
                        Assert.That(bounds.max.x, Is.LessThan(256f * i + 128f));
                        count++;
                    }
                }
                Assert.AreEqual(count, root.GetComponentsInChildren<MeshRenderer>().Length,
                    "no second copy in a chunk-wide batch");
            }
            finally { Object.Destroy(parent); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator StreetCellsKeepCrossingsAndMarketAwningsAtDistance()
        {
            CityMesher.Prepare();
            var chunk = new ChunkContent(2, 13);
            void Place(int x, ChunkContent.Kerb kind) =>
                chunk.StreetSides.Add((new Afterfall.Core.Vec3(chunk.MinX + x, 0, chunk.MinZ + 20), 0, kind));

            // No buildings in this chunk. The first cell contains only a crossing.
            Place(20, ChunkContent.Kerb.Signal);
            Place(152, ChunkContent.Kerb.Books);
            Place(164, ChunkContent.Kerb.Repairs);
            Place(275, ChunkContent.Kerb.Lamp);
            Place(290, ChunkContent.Kerb.Tree);
            var parent = new GameObject("Street test");
            try
            {
                var cellRoot = Raise(CityMesher.PrepareDetailed(chunk), parent.transform).Root;
                var groups = cellRoot.GetComponentsInChildren<LODGroup>().OrderBy(g => g.localReferencePoint.x).ToArray();
                Assert.AreEqual(3, groups.Length);
                Assert.IsEmpty(cellRoot.GetComponentsInChildren<Collider>());
                for (int i = 0; i < groups.Length; i++)
                {
                    var levels = groups[i].GetLODs();
                    Assert.AreEqual(2, levels.Length);
                    Assert.AreEqual(0f, levels[1].screenRelativeTransitionHeight);
                    var far = levels[1].renderers.Single().GetComponent<MeshFilter>().sharedMesh;
                    int near = levels[0].renderers.Sum(r => (int)r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0));
                    Assert.That((int)far.GetIndexCount(0), Is.InRange(3, near - 1));
                    Assert.That(far.bounds.center.x, Is.InRange(128f * i, 128f * (i + 1)));
                    Assert.Greater(far.bounds.max.y, i == 1 ? 3f : 5f);
                    Assert.IsTrue(levels[0].renderers.All(r => r.sharedMaterial.shader.isSupported));
                }
                Assert.Greater(groups[1].GetLODs()[1].renderers.Single().bounds.size.x, 15f);
            }
            finally { Object.Destroy(parent); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator OneSeesIntoATelephoneBox()
        {
            CityMesher.Prepare();
            var chunk = new ChunkContent(2, 13);
            chunk.StreetSides.Add((new Afterfall.Core.Vec3(chunk.MinX + 20, 0, chunk.MinZ + 20), 0, ChunkContent.Kerb.Telephone));
            var parent = new GameObject("Telephone test");
            try
            {
                Renderer[] parts = Raise(CityMesher.PrepareDetailed(chunk), parent.transform).Root.GetComponentsInChildren<Renderer>();
                Renderer glass = parts.Single(r => r.name == "Shelter glass"), box = parts.Single(r => r.name == "Street posts");
                Assert.GreaterOrEqual(glass.sharedMaterial.renderQueue, (int)UnityEngine.Rendering.RenderQueue.Transparent);
                Assert.IsTrue(glass.sharedMaterial.shader.isSupported);
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, glass.shadowCastingMode, "light falls into the box");
                Mesh panes = glass.GetComponent<MeshFilter>().sharedMesh;
                // By its place on a wall a pane would give way to a painted one farther off (HousePane.shader).
                Assert.IsFalse(panes.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0));
                Assert.IsTrue(box.bounds.Contains(glass.bounds.min) && box.bounds.Contains(glass.bounds.max), "the panes stand between the posts");
                // Frame, roof and telephone: a city has one at many a corner.
                Assert.LessOrEqual((panes.GetIndexCount(0) + box.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)) / 3, 160);
            }
            finally { Object.Destroy(parent); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator StreamedMeshesAreReleasedWithoutDestroyingSharedProps()
        {
            var root = new GameObject("Cell");
            var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.up, Vector3.right }, triangles = new[] { 0, 1, 2 } };
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            StreamedMeshes.TakeOwnership(root);
            var prop = new GameObject("Shared prop");
            prop.transform.SetParent(root.transform, false);
            var shared = new Mesh();
            prop.AddComponent<MeshFilter>().sharedMesh = shared;
            try
            {
                Assert.IsFalse(mesh.isReadable);
                Object.Destroy(root);
                yield return null;
                yield return null;
                Assert.IsTrue(mesh == null);
                Assert.IsTrue(shared != null && shared.isReadable);
            }
            finally
            {
                if (root != null) Object.Destroy(root);
                if (mesh != null) Object.Destroy(mesh);
                if (shared != null) Object.Destroy(shared);
            }
        }

        [UnityTest]
        public IEnumerator StreamingReleasesRuntimeControlTexturesAndKeepsSharedLayers()
        {
            var layers = Enumerable.Range(0, 9).Select(i => new TerrainLayer()).ToArray();
            try
            {
                var unmanaged = new TerrainData { alphamapResolution = 64, terrainLayers = layers };
                var control = unmanaged.alphamapTextures;
                Object.Destroy(unmanaged);
                yield return null;
                yield return null;
                Debug.Log($"[Terrain lifetime] {control.Count(texture => texture != null)} of {control.Length} control maps survive destruction of TerrainData alone");
                foreach (var texture in control) if (texture != null) Object.Destroy(texture);
                var owned = new TerrainData { alphamapResolution = 64, terrainLayers = layers };
                var maps = owned.alphamapTextures;
                Assert.AreEqual(3, maps.Length);
                var tile = Terrain.CreateTerrainGameObject(owned);
                tile.AddComponent<RuntimeTerrainTile>().Initialize(owned);
                Object.Destroy(tile);
                yield return null;
                yield return null;
                Assert.IsTrue(owned == null);
                Assert.IsTrue(maps.All(texture => texture == null));
                Assert.IsTrue(layers.All(layer => layer != null));
            }
            finally { foreach (var layer in layers) Object.Destroy(layer); }
        }

        [Test]
        public void TreesHaveThreeLevelsAndKeepATrunkCollider()
        {
            foreach (string species in new[] { "pine", "birch", "spruce", "oak", "dead" })
                for (int variant = 0; variant < 4; variant++)
                {
                    var root = new GameObject("Tree LOD test");
                    try
                    {
                        var def = new ResourceNodeDefinition { Visual = "tree_" + species };
                        NodeVisuals.Build(root.transform, def, new ResourceNodeState { Id = new Afterfall.Core.EntityId(variant + 4) });
                        var group = root.GetComponentInChildren<LODGroup>();
                        Assert.IsNotNull(group);
                        var levels = group.GetLODs();
                        Assert.AreEqual(3, levels.Length);
                        // The meshes are not readable: their indices can be counted but not fetched.
                        long[] indices = levels.Select(l => l.renderers.Single().GetComponent<MeshFilter>().sharedMesh).Select(m => Enumerable.Range(0, m.subMeshCount).Sum(s => (long)m.GetIndexCount(s))).ToArray();
                        for (int i = 1; i < indices.Length; i++) Assert.Less(indices[i], indices[i - 1], $"{species} {variant}, level {i}");
                        Assert.IsNotNull(root.GetComponentInChildren<CapsuleCollider>());
                        // In a running game the trees are drawn all together, so a node is its colliders alone.
                        var bare = new GameObject("Drawn elsewhere");
                        bare.transform.SetParent(root.transform);
                        NodeVisuals.Build(bare.transform, def, new ResourceNodeState { Id = new Afterfall.Core.EntityId(variant + 4) }, true);
                        Assert.IsEmpty(bare.GetComponentsInChildren<Renderer>());
                        Assert.AreEqual(root.GetComponentInChildren<CapsuleCollider>().height, bare.GetComponentInChildren<CapsuleCollider>().height);
                        Assert.IsTrue(bare.GetComponentInChildren<BoxCollider>().isTrigger);
                    }
                    finally { Object.DestroyImmediate(root); }
                }
        }

        [Test]
        public void FacadeAfterPlainGeometryKeepsUVsAligned()
        {
            var builder = new MeshBuilder();
            builder.Box(Vector3.zero, Vector3.one);
            var plain = builder.Build("Plain");
            builder.FacadeQuad(Vector3.zero, Vector3.right * 2, 1, 4, Vector3.forward, 3);
            builder.Box(Vector3.up, Vector3.one);
            var mixed = builder.Build("Mixed");
            try
            {
                Assert.IsEmpty(plain.uv);
                var uv = mixed.uv;
                Assert.AreEqual(mixed.vertexCount, uv.Length);
                int start = plain.vertexCount;
                for (int i = 0; i < start; i++) Assert.AreEqual(Vector2.zero, uv[i]);
                Assert.AreEqual(new Vector2(3, 1), uv[start]);
                Assert.AreEqual(new Vector2(5, 4), uv[start + 2]);
                for (int i = start + 4; i < uv.Length; i++) Assert.AreEqual(Vector2.zero, uv[i]);
                Assert.AreEqual(24, plain.vertexCount);
            }
            finally
            {
                Object.DestroyImmediate(plain);
                Object.DestroyImmediate(mixed);
            }
        }

        [TestCase(0f, 24, 12)]
        [TestCase(.03f, 96, 44)]
        public void BoxFacesShareOnlyCoplanarVertices(float bevel, int vertices, int triangles)
        {
            var builder = new MeshBuilder();
            var centre = new Vector3(7, 2, -3);
            builder.Box(centre, new Vector3(3, 2, 1), Quaternion.Euler(8, 72, 0), bevel);
            var mesh = builder.Build("Planar boxes");
            try
            {
                var points = mesh.vertices;
                var normals = mesh.normals;
                var indices = mesh.triangles;
                Assert.AreEqual(vertices, points.Length);
                Assert.AreEqual(triangles * 3, indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = points[indices[i]];
                    var b = points[indices[i + 1]];
                    var c = points[indices[i + 2]];
                    var n = Vector3.Cross(b - a, c - a).normalized;
                    Assert.Greater(Vector3.Dot(n, a - centre), 0f);
                    Assert.Greater(Vector3.Dot(n, normals[indices[i]]), .999f);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void CottageDistanceViewRetainsRoofAndPhysicalFittings()
        {
            for (int i = 0; i < 4; i++)
            {
                var house = PropBuilder.Build(new PropPlacement
                {
                    Kind = "house", Size = new Afterfall.Core.Vec3(8, 3, 6), InteriorRevision = 3, Variant = i
                });
                try
                {
                    var lod = house.GetComponent<LODGroup>();
                    var levels = lod.GetLODs();
                    Assert.AreEqual(2, levels.Length);
                    var proxy = levels[1].renderers.Single().GetComponent<MeshFilter>().sharedMesh;
                    Assert.Greater(proxy.bounds.max.y, 4.5f);
                    Assert.Greater(levels[0].renderers.Length, 1);
                    Assert.Less(proxy.vertexCount, levels[0].renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount));
                    lod.ForceLOD(1);
                    var solids = house.GetComponentsInChildren<Collider>();
                    Assert.IsTrue(solids.Any(c => c.enabled && c.name == "Shower screen"));
                    Assert.IsTrue(solids.Any(c => c.enabled && c.name == "Toilet"));
                    CollectionAssert.AreEquivalent(new[] { "toilet", "shower", "sofa", "bed" },
                        house.GetComponentsInChildren<FittingView>().Select(f => f.Kind));
                }
                finally { Object.DestroyImmediate(house); }
            }
        }

        private static IEnumerator StartGame(int seed, bool coast = false)
        {
            SceneManager.LoadScene(MainScene);
            yield return null;
            GameBootstrap boot = Object.FindAnyObjectByType<GameBootstrap>();
            Assert.IsNotNull(boot, "Main scene must contain the bootstrap");
            Assert.IsNull(boot.ContentError, "content must load without errors");
            boot.StartNewGame(DifficultyPreset.Exploration, seed, worldVersion: coast ? 3 : 1, coast: coast);
            float timeout = Time.realtimeSinceStartup + 90f;
            while ((boot.Game == null || !boot.Game.Running) && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsNotNull(boot.Game);
            Assert.IsTrue(boot.Game.Running, "world finished building");
            boot.Game.Session.Threats.SpawningEnabled = false;
        }

        private static GameController Game => Object.FindAnyObjectByType<GameBootstrap>().Game;

        [UnityTest]
        public IEnumerator StandingAndWalkingKeepSmallWeightShiftsAndFullFootTravel()
        {
            yield return StartGame(4332);
            var rig = HumanoidRig.Create(Game.transform, PlayerCharacter.SurvivorPalette, false);
            var chest = rig.transform.Find("Body/Chest");
            var arm = chest.Find("ArmL");
            var foot = rig.transform.Find("Body/LegL/ShinL/FootL");
            Assert.IsTrue(GaitClips.Available);
            Assert.IsNotNull(GaitClips.Idle);
            float Range(float speed, float time, int steps, System.Func<float> sample)
            {
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i < steps; i++)
                {
                    rig.Animate(speed, false, true, time / steps);
                    float value = sample();
                    low = Mathf.Min(low, value);
                    high = Mathf.Max(high, value);
                }
                return high - low;
            }
            foreach (float speed in new[] { PlayerCharacter.RunSpeed, PlayerCharacter.SprintSpeed })
            {
                float duration = GaitClips.Stride(speed) / speed;
                Assert.GreaterOrEqual(duration, .5f);
                // The first 30 cm are covered by the same part of the stance at any speed.
                Assert.AreEqual(.3f / GaitClips.Run.stride, GaitClips.Advance(0, speed, .3f / speed), .0001f);
                foreach (int frames in new[] { 15, 60 })
                {
                    float phase = .07f;
                    for (int i = 0; i < frames; i++) phase = GaitClips.Advance(phase, speed, duration / frames);
                    Assert.AreEqual(.07f, phase, .0001f);
                }
            }
            float sway = Range(0, GaitClips.Idle.duration, 360, () => chest.position.x);
            Assert.That(sway, Is.InRange(.008f, .028f));
            foreach (float speed in new[] { 1.3f, 3.6f })
            {
                float time = GaitClips.Stride(speed) / speed;
                float Arc() => Mathf.DeltaAngle(0, arm.localEulerAngles.x);
                float swing = Range(speed, time, 120, Arc);
                if (speed < 2) Assert.That(swing, Is.InRange(12f, 20f));
                else Assert.That(swing, Is.InRange(42f, 57f));
                Assert.AreEqual(swing, Range(speed, time, 30, Arc), 2f);
                Assert.Greater(Range(speed, time, 120, () => foot.position.z), .35f);
                Debug.Log($"Gait {speed:F1} m/s, arm excursion {swing:F1} degrees, idle sway {sway * 100:F2} cm peak to peak");
            }
            Object.Destroy(rig.gameObject);
        }

        [UnityTest]
        public IEnumerator DistantParkedCarKeepsWorkingDoorAndCollision()
        {
            yield return StartGame(20261107, coast: true);
            var game = Game;
            var view = Object.FindObjectsByType<VehicleView>(FindObjectsSortMode.None).First(v => v.Def.Doors > 0);
            var state = game.Session.World.Vehicles[view.Id];
            var lod = view.GetComponentInChildren<LODGroup>();
            // Shut, each level draws the whole car by itself, the next one with fewer faces.
            Renderer[] Shown(int level) => lod.GetLODs()[level].renderers.Where(r => r.enabled && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).ToArray();
            Assert.AreEqual(VehicleKit.Levels, lod.lodCount);
            uint faces = uint.MaxValue;
            for (int i = 0; i < lod.lodCount; i++)
            {
                uint now = 0;
                foreach (Renderer r in Shown(i))
                {
                    Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    for (int part = 0; part < mesh.subMeshCount; part++) now += mesh.GetIndexCount(part) / 3;
                }
                Assert.That(now, Is.InRange(200u, faces - 1), $"level {i}");
                faces = now;
            }
            var door = view.transform.Find("Model/Door front left");
            var hit = door.Find("DoorCollider").GetComponent<BoxCollider>();
            state.Locked = false;
            lod.ForceLOD(1);
            Assert.IsTrue(Afterfall.Domain.Vehicles.VehicleRules.SetDoor(state, view.Def, 0, true, game.Session.Player.Inventory).Ok);
            yield return new WaitForSeconds(.8f);
            Assert.IsTrue(hit.enabled && hit.gameObject.activeInHierarchy);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, door.localRotation), 45f);
            Assert.IsTrue(Shown(1).Any(r => r.transform.IsChildOf(door)), "The door is seen to swing from across the street too");
            lod.ForceLOD(0);
            Assert.IsTrue(Afterfall.Domain.Vehicles.VehicleRules.SetDoor(state, view.Def, 0, false, game.Session.Player.Inventory).Ok);
            yield return new WaitForSeconds(.8f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, door.localRotation), .1f);
            Assert.IsFalse(Shown(0).Any(r => r.transform.IsChildOf(door)), "Shut, it is one with the car again");
            Assert.IsTrue(hit.enabled && hit.gameObject.activeInHierarchy);
            lod.ForceLOD(-1);
        }

        [UnityTest]
        public IEnumerator StepsAndTyresHearTheGroundThatIsPainted()
        {
            yield return StartGame(4332);
            var heard = new System.Collections.Generic.HashSet<Afterfall.Domain.Audio.Ground>();
            Vector3 middle = Game.Player.transform.position;
            for (int i = 0; i < 1600; i++)
            {
                Vector3 at = middle + new Vector3((i % 40 - 20) * 6f, 80f, (i / 40 - 20) * 6f);
                if (!Physics.Raycast(at, Vector3.down, out RaycastHit hit, 200f, Layers.SolidMask, QueryTriggerInteraction.Ignore) || !(hit.collider is TerrainCollider)) continue;
                var ground = Game.Audio.Place.GroundOf(hit.point, hit.collider);
                if (ground == Afterfall.Domain.Audio.Ground.Water) continue;
                heard.Add(ground);
                bool road = ground == Afterfall.Domain.Audio.Ground.Asphalt || ground == Afterfall.Domain.Audio.Ground.Concrete;
                bool hard = Game.TerrainTiles.SurfaceAt(hit.point) == Afterfall.Domain.Vehicles.RoadSurface.Asphalt || Game.TerrainTiles.SurfaceAt(hit.point) == Afterfall.Domain.Vehicles.RoadSurface.Rock;
                Assert.AreEqual(hard, road, $"{ground} is heard at {hit.point}, the wheels stand on {Game.TerrainTiles.SurfaceAt(hit.point)}");
            }
            Assert.GreaterOrEqual(heard.Count, 3, "a road, a field and a wood within 120 m of the start: " + string.Join(", ", heard));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SoundsGoOnWhenTheAudioDeviceIsExchanged()
        {
            yield return StartGame(4332);
            AudioDirector audio = Game.Audio;
            for (float until = Time.realtimeSinceStartup + 30f; Time.realtimeSinceStartup < until && !audio.Voices.Any(v => v.Held && v.Source.loop);) yield return null;
            for (float until = Time.realtimeSinceStartup + 3.5f; Time.realtimeSinceStartup < until && !audio.StandsStill;) yield return null;
            if (audio.StandsStill) Assert.Ignore("This machine takes no sound now (is its screen locked?).");
            SoundVoice[] loops = audio.Voices.Where(v => v.Held && v.Source.loop).ToArray();
            Assert.IsNotEmpty(loops, "a wind, a field or a wood is heard at the start");
            AudioClip bed = loops[0].Source.clip;
            string named = bed.name;
            var before = new float[4096];
            bed.GetData(before, bed.samples / 2);
            Assert.IsTrue(before.Any(x => x != 0f));

            int renewals = audio.Renewals;
            Assert.IsTrue(AudioSettings.Reset(AudioSettings.GetConfiguration()));
            for (int i = 0; i < 10; i++) yield return null;
            Assert.Greater(audio.Renewals, renewals);
            foreach (SoundVoice loop in loops)
                if (loop.Held) Assert.IsTrue(loop.Playing, loop.Clip + " has fallen silent");

            // The old device took the samples of every clip with it; they are computed again, and heard.
            // How long that takes is up to the machine and what else it does: only standing still is a fault.
            int left = SoundBank.Waiting;
            for (float until = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < until && SoundBank.Waiting > 0;)
            {
                if (SoundBank.Waiting < left)
                {
                    left = SoundBank.Waiting;
                    until = Time.realtimeSinceStartup + 60f;
                }
                yield return null;
            }
            Assert.AreEqual(0, SoundBank.Waiting);
            var after = new float[4096];
            AudioClip again = SoundBank.Get(named);
            again.GetData(after, again.samples / 2);
            CollectionAssert.AreEqual(before, after, "a sound comes out the same every time");
            float loud = 0f;
            var output = new float[1024];
            for (float until = Time.realtimeSinceStartup + 10f; Time.realtimeSinceStartup < until && loud <= 0.0005f;)
            {
                AudioListener.GetOutputData(output, 0);
                loud = Mathf.Max(loud, output.Max(x => Mathf.Abs(x)));
                yield return null;
            }
            Assert.Greater(loud, 0.0005f, "the new device is given something to play");

            // And the next blow is heard, and ends.
            int overdue = audio.Overdue;
            SoundVoice blow = null;
            for (float until = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < until && blow == null;)
            {
                blow = audio.Begin("hit_flesh", Game.Player.transform.position, 1f, 1f);
                yield return null;
            }
            Assert.IsNotNull(blow);
            for (float until = Time.realtimeSinceStartup + 10f; Time.realtimeSinceStartup < until && blow.Playing;) yield return null;
            Assert.IsFalse(blow.Playing);
            Assert.AreEqual(overdue, audio.Overdue, "it ended by itself");
        }

        [UnityTest]
        public IEnumerator QuitDuringTheLoadingScreenCannotStartAnotherWorld()
        {
            SceneManager.LoadScene(MainScene);
            yield return null;
            var app = Object.FindAnyObjectByType<GameBootstrap>();
            app.StartNewGame(DifficultyPreset.Exploration, 4332);
            app.SendMessage("OnApplicationQuit");
            yield return null;
            yield return null;
            Assert.IsNull(app.Game);
        }

        [UnityTest]
        public IEnumerator QuittingJoinsMapWorkersBeforeDestroyingTheWorld()
        {
            yield return StartGame(20261107, coast: true);
            var app = Object.FindAnyObjectByType<GameBootstrap>();
            var game = app.Game;
            Assert.IsFalse(game.Maps.WorkersStopped);
            SoundBank.Ask("bed_forest_day");
            Assert.IsFalse(SoundBank.WorkerStopped);
            // Invoke the same quit notification without terminating the test runner.
            app.SendMessage("OnApplicationQuit");
            Assert.IsFalse(game.Running);
            Assert.IsTrue(SoundBank.WorkerStopped);
            Assert.IsFalse(game.TerrainTiles.enabled);
            Assert.IsFalse(game.Chunks.enabled);
            Assert.IsFalse(game.NavBaking);
            yield return null;
            yield return null;
            Assert.IsTrue(game.Maps.WorkersStopped);
            Assert.AreEqual(0, game.TerrainTiles.PaintingTiles);
            Assert.AreEqual(0, game.Session.World.Layout.PendingChunks);
            app.SendMessage("OnApplicationQuit");
            Assert.IsTrue(game.Maps.WorkersStopped);
            Assert.IsTrue(SoundBank.WorkerStopped);
            SoundBank.Prepare();
            Assert.IsFalse(SoundBank.WorkerStopped, "A new scene can resume pending sounds");
            SoundBank.Stop();
        }

        [UnityTest]
        public IEnumerator Teleport_ReportsArrivalOnlyForTheRequestThatLanded()
        {
            yield return StartGame(4321);
            var gc = Game;
            yield return new WaitForFixedUpdate();
            int arrivals = 0;
            Vector3 camp = gc.Player.transform.position;
            Assert.IsTrue(gc.IsWorldReadyAt(camp));
            yield return gc.TeleportTo(camp, "Camp", false, 0f, () => arrivals++);
            Assert.AreEqual(1, arrivals);
            gc.Session.Creative.EnableDeveloperTools();
            yield return gc.TeleportTo(new Vector3(-500, 0, -500), "Off map", true, 0f, () => arrivals++);
            Assert.IsFalse(gc.Teleporting);
            Assert.AreEqual(1, arrivals, "A resident origin tile cannot certify a rejected destination");
        }

        [UnityTest]
        public IEnumerator NewGame_BuildsCoherentWorld()
        {
            yield return StartGame(4321);
            GameController gc = Game;
            Assert.IsNotNull(gc.TerrainTiles);
            Assert.Greater(gc.TerrainTiles.LoadedTiles, 0);
            Assert.IsNotNull(Camera.main, "a main camera exists");
            Assert.Greater(Object.FindObjectsByType<ResourceNodeView>(FindObjectsSortMode.None).Length, 300);
            Vector3 p = gc.Player.transform.position;
            Assert.Less(Mathf.Abs(p.y - gc.GroundHeight(p)), 1.5f, "player stands on the terrain");
            yield return new WaitForSeconds(1f);
            Assert.Less(Mathf.Abs(gc.Player.transform.position.y - gc.GroundHeight(gc.Player.transform.position)), 1.0f, "player did not fall through the world");
        }

        [UnityTest]
        public IEnumerator Keyboard_MovesPlayer()
        {
            yield return StartGame(4322);
            GameController gc = Game;
            Vector3 start = gc.Player.transform.position;
            Press(_keyboard.wKey);
            yield return new WaitForSeconds(1.5f);
            Release(_keyboard.wKey);
            float moved = Vector3.Distance(new Vector3(start.x, 0, start.z), new Vector3(gc.Player.transform.position.x, 0, gc.Player.transform.position.z));
            Assert.Greater(moved, 2f, "W walks the character forward");
            Assert.AreEqual(gc.Player.transform.position.x, gc.Session.Player.Position.X, 0.05f, "simulation receives the physical position");
        }

        [UnityTest]
        public IEnumerator Tab_SwitchesToStrategicCameraAndBack()
        {
            yield return StartGame(4323);
            GameController gc = Game;
            // Running is set by the loading coroutine. Let the controller finish
            // its first input-map update before sending a single press per toggle.
            yield return null;
            Assert.IsTrue(gc.Input.ToggleTactical.enabled);
            Assert.IsFalse(gc.Ui.WindowOpen);

            IEnumerator Toggle(bool expected)
            {
                Press(_keyboard.tabKey, queueEventOnly: true);
                float deadline = Time.realtimeSinceStartup + 3f;
                while (gc.CameraRig.TacticalActive != expected && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Release(_keyboard.tabKey, queueEventOnly: true);
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(expected, gc.CameraRig.TacticalActive, "one Tab press toggles the camera once");
                Assert.IsFalse(gc.Input.ToggleTactical.IsPressed(), "Tab released before next toggle");
            }

            yield return Toggle(true);
            Assert.Greater(Camera.main.transform.position.y, gc.Player.transform.position.y + 15f, "camera is elevated");
            yield return Toggle(false);
            Assert.Less(Vector3.Distance(Camera.main.transform.position, gc.Player.transform.position), 12f, "back behind the survivor");
        }

        [UnityTest]
        public IEnumerator BackpackWarmsOnlyCarriedItemsAndVisibleRecipes()
        {
            yield return StartGame(4332);
            var gc = Game;
            var catalog = gc.Session.Content.Items;
            var pack = gc.Session.Player.Inventory;
            var id = "smoke_icon_" + System.Guid.NewGuid().ToString("N");
            var carried = new Afterfall.Domain.Items.ItemDefinition { Id = id, Name = "Carried" };
            var unused = new Afterfall.Domain.Items.ItemDefinition { Id = id + "_spare", Name = "Spare" };
            catalog.Add(carried);
            catalog.Add(unused);
            // Put it beyond the hotbar so only the backpack prefetch can discover it.
            int slot = pack.SlotCount - 1;
            Assert.IsTrue(pack.GetSlot(slot).IsEmpty);
            Assert.IsTrue(pack.TryAdd(id, 1));
            int from = Enumerable.Range(0, pack.SlotCount).First(i => pack.GetSlot(i).ItemId == id);
            if (from != slot) pack.MoveSlot(from, slot);
            Assert.AreEqual(id, pack.GetSlot(slot).ItemId);
            float timeout = Time.realtimeSinceStartup + 10f;
            while (!ItemIcons.IsReady(carried) && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(ItemIcons.IsReady(carried));
            Assert.AreEqual(128, ItemIcons.Get(carried).width);

            gc.Ui.OpenInventory();
            try
            {
                // The list makes rows for what is in view only, once it has been laid out.
                var list = gc.Ui.CurrentWindow.Root.Q<ListView>(className: "recipe-list");
                Assert.IsNotNull(list);
                int recipes = list.itemsSource.Count;
                Assert.Greater(recipes, 500);
                foreach (int at in new[] { 0, recipes - 1 })
                {
                    yield return null;
                    list.ScrollToItem(at);
                    yield return null;
                    yield return null;
                    var rows = list.Query<Button>(className: "recipe-row").Where(r => r.worldBound.Overlaps(list.worldBound)).ToList();
                    Assert.That(rows.Count, Is.InRange(2, 40), "rows are made for what is in view");
                    timeout = Time.realtimeSinceStartup + 10f;
                    bool Drawn() => rows.All(r => r.Q<VisualElement>(className: "item-icon").style.backgroundImage.value.texture != null);
                    while (!Drawn() && Time.realtimeSinceStartup < timeout) yield return null;
                    Assert.IsTrue(Drawn(), "visible recipes have icons");
                }
                Assert.IsFalse(ItemIcons.IsReady(unused));
            }
            finally { gc.Ui.CloseWindow(); }
        }

        [UnityTest]
        public IEnumerator Harvesting_AddsItemsToInventory()
        {
            yield return StartGame(4324);
            GameController gc = Game;
            ResourceNodeView branches = Object.FindObjectsByType<ResourceNodeView>(FindObjectsSortMode.None)
                .Where(v => v.Def.Id == "branch_pile")
                .OrderBy(v => Vector3.Distance(v.transform.position, gc.Player.transform.position))
                .First();
            gc.Player.Teleport(branches.transform.position + new Vector3(1.2f, 0.2f, 0f));
            yield return null;
            gc.HarvestTarget(branches);
            // The harvest lands at the pick-up animation's contact moment, not on the click.
            float until = Time.realtimeSinceStartup + 3f;
            while (gc.Session.Player.Inventory.Count("wood") == 0 && Time.realtimeSinceStartup < until) yield return null;
            Assert.Greater(gc.Session.Player.Inventory.Count("wood"), 0);
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_RestoresPlayerAndInventory()
        {
            yield return StartGame(4325);
            GameController gc = Game;
            gc.Session.Player.Inventory.TryAdd("stone", 7);
            Vector3 target = gc.Player.transform.position + new Vector3(5f, 0f, 3f);
            target.y = gc.GroundHeight(target) + 0.1f;
            gc.Player.Teleport(target);
            yield return null;
            yield return null;
            GameBootstrap boot = Object.FindAnyObjectByType<GameBootstrap>();
#if UNITY_EDITOR
            Assert.AreNotEqual(Path.GetFullPath(GameBootstrap.SaveDirectory), Path.GetFullPath(boot.Saves.Store.Directory));
            StringAssert.StartsWith(Path.GetFullPath(Application.temporaryCachePath), Path.GetFullPath(boot.Saves.Store.Directory));
#endif
            gc.Save("playmode_test");
            boot.LoadGame("playmode_test");
            float timeout = Time.realtimeSinceStartup + 90f;
            while ((boot.Game == null || boot.Game == gc || !boot.Game.Running) && Time.realtimeSinceStartup < timeout) yield return null;
            GameController loaded = boot.Game;
            Assert.AreNotSame(gc, loaded);
            Assert.AreEqual(7, loaded.Session.Player.Inventory.Count("stone"));
            Assert.Less(Vector3.Distance(loaded.Player.transform.position, target), 1.0f);
            boot.Saves.Store.Delete("playmode_test");
        }
    }
}
