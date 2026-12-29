using System;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Map projection, the cartographic rasterizer and its tiles.</summary>
    public sealed class MapTests
    {
        private static WorldLayout _layout;
        private static MapFeatures _features;

        private static WorldLayout Layout => _layout ?? (_layout = WorldGenerator.Generate(20261107));
        private static MapFeatures Features => _features ?? (_features = MapFeatures.Build(Layout));

        [Test]
        public void RecycledDetailPixelsMatchAFreshRasterAfterCancellation()
        {
            var pixels = MapRasterizer.Render(Layout, Features, 0, 0, 128, 128, 128, 128);
            Assert.IsNull(MapRasterizer.Render(Layout, Features, 0, 0, 128, 128, 128, 128,
                false, new System.Threading.CancellationToken(true), pixels));
            var expected = MapRasterizer.Render(Layout, Features, 192, 192, 320, 320, 128, 128);
            var actual = MapRasterizer.Render(Layout, Features, 192, 192, 320, 320, 128, 128, false, reuse: pixels);
            Assert.AreSame(pixels, actual);
            CollectionAssert.AreEqual(expected, actual);
            Assert.AreNotSame(pixels, MapRasterizer.Render(Layout, Features, 0, 0, 32, 32, 32, 32, reuse: pixels));
        }

        [Test]
        public void WorldToScreen_RoundTrips_AtAnyRotation()
        {
            foreach (float rot in new[] { 0f, 37f, 90f, 180f, 271.5f })
            {
                var v = new MapView(200f, 300f, 0.75f, 400f, 300f, rot);
                v.WorldToScreen(200f, 300f, out float cx, out float cy);
                Assert.AreEqual(200f, cx, 1e-3);
                Assert.AreEqual(150f, cy, 1e-3);
                v.WorldToScreen(231.5f, 278.25f, out float px, out float py);
                v.ScreenToWorld(px, py, out float x, out float z);
                Assert.AreEqual(231.5f, x, 1e-3);
                Assert.AreEqual(278.25f, z, 1e-3);
            }
        }

        [Test]
        public void NorthUp_PutsNorthAtTheTop_EastToTheRight()
        {
            var v = new MapView(100f, 100f, 1f, 200f, 200f);
            v.WorldToScreen(100f, 150f, out float nx, out float ny);
            Assert.AreEqual(100f, nx, 1e-3);
            Assert.AreEqual(50f, ny, 1e-3, "north is up");
            v.WorldToScreen(130f, 100f, out float ex, out float ey);
            Assert.AreEqual(130f, ex, 1e-3, "east is right");
            Assert.AreEqual(100f, ey, 1e-3);
        }

        [Test]
        public void HeadingUp_PutsTheDirectionFacedAtTheTop()
        {
            // Facing east (bearing 90°): a point due east must appear straight above the player.
            var v = new MapView(100f, 100f, 1f, 200f, 200f, 90f);
            v.WorldToScreen(140f, 100f, out float px, out float py);
            Assert.AreEqual(100f, px, 1e-3);
            Assert.AreEqual(60f, py, 1e-3);
            // North is then on the left.
            v.WorldToScreen(100f, 140f, out float qx, out float qy);
            Assert.AreEqual(60f, qx, 1e-3);
            Assert.AreEqual(100f, qy, 1e-3);
            Assert.IsTrue(v.Contains(px, py) && !v.Contains(-1f, 10f));
        }

        [Test]
        public void Raster_ShowsWaterRoadsBuildingsAndForest()
        {
            WorldLayout l = Layout;
            const int res = 512;
            float size = l.Size;
            byte[] map = MapRasterizer.Render(l, Features, 0f, 0f, size, size, res, res);
            Assert.AreEqual(res * res * 4, map.Length);

            int[] Pixel(float x, float z)
            {
                int col = Math.Min(res - 1, (int)(x / size * res)), row = Math.Min(res - 1, (int)(z / size * res));
                int o = (row * res + col) * 4;
                return new[] { (int)map[o], map[o + 1], map[o + 2], map[o + 3] };
            }

            int[] lake = Pixel(l.LakeCenter.X, l.LakeCenter.Z);
            Assert.Greater(lake[2], lake[0] + 30, "the lake is blue");

            RoadPath main = l.Roads[0];
            Vec3 a = main.Points[3], b = main.Points[4];
            int[] road = Pixel((a.X + b.X) * 0.5f, (a.Z + b.Z) * 0.5f);
            Assert.Greater(road[0], 220, "paved roads are drawn light");
            Assert.Greater(road[1], 200);

            PropPlacement house = l.Props.Find(p => p.Kind == "warehouse");
            int[] roof = Pixel(house.Position.X, house.Position.Z);
            Assert.Less(roof[0] + roof[1] + roof[2], 3 * 170, "buildings are dark footprints");

            // Somewhere in the western forest is greener (relative to red) than the open fields.
            float bestForest = 0f;
            float bx = 0, bz = 0;
            for (float x = 20; x < 240; x += 8)
            {
                for (float z = 20; z < 400; z += 8)
                {
                    float f = Features.ForestAt(x, z);
                    if (f > bestForest && !l.IsWater(x, z))
                    {
                        bestForest = f;
                        bx = x;
                        bz = z;
                    }
                }
            }
            Assert.Greater(bestForest, 0.5f);
            int[] wood = Pixel(bx, bz);
            Assert.Greater(wood[1], wood[0] + 15, "woodland is green");
            Assert.AreEqual(255, wood[3]);
        }

        [Test]
        public void Tiles_MatchTheWholeMap_AtTheirSeams()
        {
            WorldLayout l = Layout;
            float size = l.Size;
            byte[] whole = MapRasterizer.Render(l, Features, 0f, 0f, size, size, 256, 256);
            // The south-east quarter as its own tile, at the same metres per pixel.
            byte[] tile = MapRasterizer.Render(l, Features, size * 0.5f, 0f, size, size * 0.5f, 128, 128);
            int worst = 0;
            for (int row = 0; row < 128; row++)
            {
                for (int col = 0; col < 128; col++)
                {
                    int o = (row * 128 + col) * 4;
                    int ow = (row * 256 + col + 128) * 4;
                    for (int ch = 0; ch < 4; ch++) worst = Math.Max(worst, Math.Abs(tile[o + ch] - whole[ow + ch]));
                }
            }
            Assert.LessOrEqual(worst, 1, "a tile is pixel-for-pixel the same part of the whole map");
        }

        [Test]
        public void Raster_IsDeterministic()
        {
            byte[] a = MapRasterizer.Render(Layout, Features, 100f, 100f, 300f, 300f, 64, 64);
            byte[] b = MapRasterizer.Render(Layout, MapFeatures.Build(Layout), 100f, 100f, 300f, 300f, 64, 64);
            CollectionAssert.AreEqual(a, b);
            Assert.Greater(Features.BuildingCount, 10);
            Assert.Greater(Features.RoadSegmentCount, 10);
        }

        private static WorldLayout _coast;
        private static WorldLayout Coast => _coast ?? (_coast = WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true));

        /// <summary>Only the ground round the survivor is made. The map draws the whole coast, or the city ends in a straight line somewhere.</summary>
        [Test]
        public void TheHousesOfTheCoast_AreOnTheMap_WhetherTheirGroundIsMadeOrNot()
        {
            WorldLayout l = Coast;
            MapFeatures all = MapFeatures.Build(l);
            Assert.Greater(all.BuildingCount, 1000);
            // A kilometer of the city, before and after its ground is made.
            float x0 = 1024f, z0 = 6656f, x1 = 2048f, z1 = 7680f;
            MapFeatures before = MapFeatures.Build(l, x0, z0, x1, z1);
            Assert.Greater(before.BuildingCount, 50);
            byte[] first = MapRasterizer.Render(l, before, x0, z0, x1, z1, 256, 256);
            // What the map takes from the survey is what stands there: every house of the chunks, in its place and size.
            var surveyed = ((BasinWorld)l.Chunks).SurveyedHouses(x0, z0, x1, z1).ToDictionary(p => (p.Position.X, p.Position.Z));
            int built = 0;
            for (int cz = WorldLayout.ChunkOf(z0); cz < WorldLayout.ChunkOf(z1); cz++)
                for (int cx = WorldLayout.ChunkOf(x0); cx < WorldLayout.ChunkOf(x1); cx++)
                    foreach (PropPlacement b in l.EnsureChunk(cx, cz).Blocks)
                    {
                        built++;
                        Assert.IsTrue(surveyed.TryGetValue((b.Position.X, b.Position.Z), out PropPlacement s), $"{b.Kind} at {b.Position} is not on the map");
                        Assert.AreEqual((b.Kind, b.Yaw, b.Size.X, b.Size.Z), (s.Kind, s.Yaw, s.Size.X, s.Size.Z));
                    }
            Assert.AreEqual(surveyed.Count, built, "and none on the map that is not there");
            MapFeatures after = MapFeatures.Build(l, x0, z0, x1, z1);
            Assert.AreEqual(before.BuildingCount, after.BuildingCount, "no house twice, and none only where the ground is made");
            Assert.AreEqual(all.BuildingCount, MapFeatures.Build(l).BuildingCount);
            int bare = 0;
            byte[] none = MapRasterizer.Render(l, before.WithoutBuildings(), x0, z0, x1, z1, 256, 256);
            for (int i = 0; i < first.Length; i += 4)
                if (Math.Abs(first[i] - none[i]) > 8) bare++;
            Assert.Greater(bare, 1500, "the houses show");
        }

        /// <summary>At five meters to a pixel a path to a door is as wide as a street. Those paths come with the made ground: they told it from the rest of a town.</summary>
        [Test]
        public void ThePathsToTheDoors_AreOnTheDetailedPiece_AndNotOnTheWholeCoast()
        {
            var l = WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true);
            int before = MapFeatures.Build(l).RoadSegmentCount, near = MapFeatures.Build(l, 1024f, 6656f, 2048f, 7680f).RoadSegmentCount;
            for (int cz = 13; cz < 15; cz++)
                for (int cx = 2; cx < 4; cx++) l.EnsureChunk(cx, cz);
            int ways = l.Roads.Where(r => r.FootOnly).Sum(r => r.Points.Count - 1);
            Assert.Greater(ways, 100);
            Assert.AreEqual(before, MapFeatures.Build(l).RoadSegmentCount, "the whole coast");
            Assert.Greater(MapFeatures.Build(l, 1024f, 6656f, 2048f, 7680f).RoadSegmentCount, near + ways / 2, "a kilometer round the survivor");
        }

        /// <summary>The rim of a house is a pixel wide as a rule, which on the map of the whole coast would be all of many a house: a black square.</summary>
        [Test]
        public void AHouseOnTheWholeCoast_KeepsItsColorInsideItsRim()
        {
            WorldLayout l = Coast;
            const float x0 = 1024f, z0 = 6656f, across = 1280f, pixel = 5f;
            const int res = (int)(across / pixel);
            MapFeatures all = MapFeatures.Build(l);
            byte[] with = MapRasterizer.Render(l, all, x0, z0, x0 + across, z0 + across, res, res), without = MapRasterizer.Render(l, all.WithoutBuildings(), x0, z0, x0 + across, z0 + across, res, res);
            int houses = 0, brown = 0;
            foreach (PropPlacement h in ((BasinWorld)l.Chunks).SurveyedHouses(x0, z0, x0 + across, z0 + across))
            {
                // Those too small for a pixel inside their rim have none.
                if (Math.Min(h.Size.X, h.Size.Z) < 8f) continue;
                int o = ((int)((h.Position.Z - z0) / pixel) * res + (int)((h.Position.X - x0) / pixel)) * 4;
                if (Math.Abs(with[o] - without[o]) < 20) continue;
                houses++;
                if (with[o] + with[o + 1] + with[o + 2] > 3 * 110) brown++;
            }
            Assert.Greater(houses, 200);
            Assert.Greater(brown / (float)houses, 0.95f, "with the color of a house in the middle, not that of its rim");
        }

        [Test]
        public void LevelGround_HasNoContourAcrossIt()
        {
            // The plain south of the city falls by centimeters and crosses a multiple of five meters.
            WorldLayout l = Coast;
            int lines = 0, level = 0;
            const float x0 = 600f, z0 = 7300f, across = 1600f, down = 400f;
            const int w = 800, h = 200;
            byte[] px = MapRasterizer.Render(l, new MapFeatures(), x0, z0, x0 + across, z0 + down, w, h);
            for (int row = 1; row < h - 1; row++)
                for (int col = 0; col < w; col++)
                {
                    float x = x0 + (col + 0.5f) * across / w, z = z0 + (row + 0.5f) * down / h, here = l.MapHeightAt(x, z);
                    float rise = Math.Max(Math.Max(Math.Abs(l.MapHeightAt(x + 36f, z) - here), Math.Abs(l.MapHeightAt(x - 36f, z) - here)),
                        Math.Max(Math.Abs(l.MapHeightAt(x, z + 36f) - here), Math.Abs(l.MapHeightAt(x, z - 36f) - here)));
                    if (rise > 0.1f) continue;
                    level++;
                    int o = (row * w + col) * 4, up = o + w * 4, below = o - w * 4;
                    // A contour is darker than the ground on both sides of it.
                    if (px[o] + 12 < px[up] && px[o] + 12 < px[below]) lines++;
                }
            Assert.Greater(level, 1000);
            Assert.AreEqual(0, lines, $"dark points of a line on {level} points of level ground");
        }

        [Test]
        public void TheDetailedPiece_FadesOutToItsEdges()
        {
            var px = new byte[64 * 48 * 4];
            for (int i = 0; i < px.Length; i++) px[i] = 255;
            MapRasterizer.FadeEdges(px, 64, 48, 8);
            int Alpha(int col, int row) => px[(row * 64 + col) * 4 + 3];
            Assert.AreEqual(0, Alpha(0, 20));
            Assert.AreEqual(0, Alpha(63, 20));
            Assert.AreEqual(0, Alpha(30, 0));
            Assert.AreEqual(0, Alpha(30, 47));
            Assert.AreEqual(255, Alpha(30, 20));
            Assert.AreEqual(255, Alpha(8, 20));
            for (int i = 1; i <= 8; i++) Assert.Greater(Alpha(i, 20), Alpha(i - 1, 20));
            Assert.AreEqual(255, px[0], "only how much of it shows, not its colors");
        }
    }
}
