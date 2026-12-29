using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    public sealed class StreetsTests
    {
        private static readonly Lazy<WorldLayout> Coast = new Lazy<WorldLayout>(() => WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true));

        private static RoadPath Road(float width, bool kerbed, string use, params (float X, float Z)[] points)
        {
            var road = new RoadPath { Width = width, HasPavements = kerbed, StreetClass = use };
            foreach (var p in points) road.Points.Add(new Vec3(p.X, 0f, p.Z));
            return road;
        }

        private static StreetPlan Plan(int x, int z, params RoadPath[] roads)
        {
            var source = new StreetPlan.Source(x, z);
            foreach (RoadPath r in roads) source.Add(r);
            return StreetPlan.Build(source);
        }

        private static StreetPlan CoastPlan(int cx, int cz)
        {
            var source = new StreetPlan.Source(cx, cz);
            for (int i = 0; i < Coast.Value.FixedRoadCount; i++) source.Add(Coast.Value.Roads[i]);
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    ChunkContent c = Coast.Value.EnsureChunk(x, z);
                    foreach (RoadPath r in c.Streets) source.Add(r);
                    if (x != cx || z != cz) continue;
                    foreach (var side in c.StreetSides)
                        if (side.Detail == ChunkContent.Kerb.Tree) source.Trees.Add(side.Point);
                }
            source.Central = true;
            source.Reserved = StreetTraffic.OnRoute;
            return StreetPlan.Build(source);
        }

        [Test]
        public void NothingStandsBeforeTheLensOfTheMainMenu()
        {
            MenuView view = MenuView.Dusk;
            Vec3 centre = NorthbridgeJunction.Centre;
            double up = Math.Tan(view.FieldOfView * 0.5 * Math.PI / 180.0);
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                var eye = view.Eye(t);
                double dx = view.LookAt.x - eye.x, dy = view.LookAt.y - eye.y, dz = view.LookAt.z - eye.z, flat = Math.Sqrt(dx * dx + dz * dz), far = Math.Sqrt(flat * flat + dy * dy);
                // To the right of the picture's middle and how deep in it, in metres, at the height of the lens.
                (double Side, double Deep) At(double x, double z) => (((x - eye.x) * dz - (z - eye.z) * dx) / flat, ((x - eye.x) * dx + (z - eye.z) * dz) / flat);
                // The posts of the crossing (CityMesher.Crossing): the mast with its lights, and the one across the street from it.
                for (int arm = 0; arm < 4; arm++)
                    foreach (float across in new[] { -6.62f, 6.62f })
                    {
                        Vec3 post = NorthbridgeJunction.Point(arm, 10f, across);
                        (double side, double deep) = At(post.X - centre.X, post.Z - centre.Z);
                        double edge = 0.35; // half a box of lights, cornerwise
                        if (deep > 8.0 || deep < -edge) continue;
                        // A mast at arm's length must be out of the widest screen, the post four metres away out of a common one.
                        double wide = Math.Sqrt(side * side + deep * deep) < 3.0 ? 21.0 / 9.0 : 16.0 / 9.0;
                        Assert.That(Math.Abs(side) - edge, Is.GreaterThan((deep + (wide > 2.0 ? edge : 0.0)) * up * wide), $"arm {arm}, {across:0.0} across, {t:0.00} of the way: {side:0.0} m aside, {deep:0.0} m deep");
                    }
                (double beside, double off) = At(view.Survivor.x, view.Survivor.y);
                Assert.That(0.5 + beside / off / (up * 16.0 / 9.0) * 0.5, Is.InRange(0.6, 0.75), "the survivor stands to the right of the menu");
                double feet = (-eye.y * flat - off * dy) / (off * flat - eye.y * dy); // the tangent under the picture's middle
                Assert.That(0.5 - feet / up * 0.5, Is.LessThan(0.985), "down to his feet");
            }
            StreetPlan plan = CoastPlan((int)Math.Floor(centre.X / 512f), (int)Math.Floor(centre.Z / 512f));
            Assert.That(plan.EdgeAt(centre.X + view.Survivor.x, centre.Z + view.Survivor.y), Is.InRange(0.45f, 3f), "on the pavement, at the kerb");
        }

        [Test]
        public void ThePavedEdgeIsAStraightLineAtAnyAngleToTheGroundsTexels()
        {
            // The coast's ground has a texel every metre; the shader reads between them and lays the edge where paving outweighs grass.
            for (int degrees = 0; degrees < 180; degrees += 7)
            {
                double yaw = degrees * Math.PI / 180;
                float dx = (float)Math.Sin(yaw), dz = (float)Math.Cos(yaw);
                float Paving(int x, int z) => StreetEdge.Rim(x * dz - z * dx - 0.37f, 0.22f, 1f);
                float Read(float x, float z)
                {
                    int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
                    float u = x - i, v = z - j;
                    return (Paving(i, j) * (1f - u) + Paving(i + 1, j) * u) * (1f - v) + (Paving(i, j + 1) * (1f - u) + Paving(i + 1, j + 1) * u) * v;
                }
                for (float along = -12f; along < 12f; along += 0.13f)
                {
                    float On(float side) => Read(dx * along + dz * (0.37f + side), dz * along - dx * (0.37f + side));
                    Assert.Greater(On(-0.12f), 0.5f, $"Paved to its edge, {degrees} degrees, {along:0.0} m along");
                    Assert.Less(On(0.12f), 0.5f, $"No tooth into the grass, {degrees} degrees, {along:0.0} m along");
                }
            }
        }

        /// <summary>How much of the ground is paved at a place that no paving covers: between these lots and the pavements of these streets.</summary>
        private static float Leftover(float x, float z, IEnumerable<PavedLot> lots, IEnumerable<StreetSegment> streets) => Leftover(x, z, lots, streets, out _);

        private static float Leftover(float x, float z, IEnumerable<PavedLot> lots, IEnumerable<StreetSegment> streets, out float yard)
        {
            var ground = new LeftoverGround();
            foreach (PavedLot lot in lots)
            {
                float beyond = lot.Beyond(x, z, out float towardX, out float towardZ);
                ground.Add(beyond, towardX, towardZ, true);
            }
            foreach (StreetSegment s in streets)
            {
                float along = Math.Max(0f, Math.Min(s.Length, (x - s.Ax) * s.Dx + (z - s.Az) * s.Dz)), dx = s.Ax + s.Dx * along - x, dz = s.Az + s.Dz * along - z, d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d > 0.01f) ground.Add(d - s.Half - s.Pavement, dx / d, dz / d, false);
            }
            return ground.Paved(1f, out yard);
        }

        private static PavedLot Lot(float x, float z, float yaw = 0f, float edge = 2f) => new PavedLot(new PropPlacement { Position = new Vec3(x, 0f, z), Size = new Vec3(12f, 8f, 10f), Yaw = yaw }, edge);

        private static StreetSegment[] Kerbed(params (float X, float Z)[] points)
        {
            RoadPath road = Road(8f, true, "", points);
            return Enumerable.Range(1, points.Length - 1).Select(i => new StreetSegment(road, road.Points[i - 1], road.Points[i])).ToArray();
        }

        [Test]
        public void ALotsPavingIsMeasuredFromItsWallsHoweverItStands()
        {
            for (float yaw = 0f; yaw < 360f; yaw += 35f)
            {
                PavedLot lot = Lot(100f, 50f, yaw);
                Vec3 at = new Vec3(100f, 0f, 50f) + WorldGenerator.Rotate(new Vec3(1f, 0f, 5f + 2f + 3f), yaw), way = WorldGenerator.Rotate(new Vec3(0f, 0f, -1f), yaw);
                Assert.AreEqual(3f, lot.Beyond(at.X, at.Z, out float x, out float z), 1e-3f);
                Assert.AreEqual(way.X, x, 1e-3f);
                Assert.AreEqual(way.Z, z, 1e-3f);
            }
            Assert.Less(Lot(0f, 0f).Beyond(1f, 1f, out float under, out float beneath), 0f);
            Assert.AreEqual(0f, Math.Abs(under) + Math.Abs(beneath), "nothing lies either way under a building");
        }

        [Test]
        public void AStripTooNarrowForALawnIsPaved_AndALawnStays()
        {
            // The pavement of the street ends 5.8 m from its middle; the lot begins 7 m in front of the middle of its building.
            StreetSegment[] street = Kerbed((-60f, 0f), (60f, 0f));
            float pavement = street[0].Half + street[0].Pavement;
            foreach (float gap in new[] { 1f, 2f, 2.6f })
                for (float z = 0.1f; z < gap; z += 0.2f) Assert.Greater(Leftover(0f, pavement + z, new[] { Lot(0f, pavement + gap + 7f) }, street), 0.99f, $"{gap} m, {z:0.0} m from the pavement");
            foreach (float gap in new[] { 4.7f, 6f, 9f })
                for (float z = 0.1f; z < gap; z += 0.2f) Assert.AreEqual(0f, Leftover(0f, pavement + z, new[] { Lot(0f, pavement + gap + 7f) }, street), 1e-4f, $"{gap} m, {z:0.0} m from the pavement");
        }

        [Test]
        public void BetweenTwoYards_TheGroundIsMoreOfTheYard_AndSlabsLieOnlyAtASidewalk()
        {
            // Two lots back to back, their paving two metres apart, and no street near: a strip of slabs between two asphalt yards looks dropped there.
            PavedLot[] yards = { Lot(0f, -8f), Lot(0f, 8f) };
            float all = Leftover(0f, 0f, yards, new StreetSegment[0], out float yard);
            Assert.Greater(all, 0.99f, "the strip is paved");
            Assert.AreEqual(all, yard, 1e-5f, "all of it with the yards' own asphalt");

            // In front of one lot, along a street: slabs.
            StreetSegment[] street = Kerbed((-60f, 0f), (60f, 0f));
            float pavement = street[0].Half + street[0].Pavement;
            all = Leftover(0f, pavement + 1f, new[] { Lot(0f, pavement + 2f + 7f) }, street, out yard);
            Assert.Greater(all, 0.99f);
            Assert.AreEqual(0f, yard, "the sidewalk's slabs go on to the lot");

            // Two lots a gap apart, and a street before them: the gap is the yards' from front to back.
            PavedLot[] row = { Lot(-7.5f, pavement + 9f, 0f, 1f), Lot(7.5f, pavement + 9f, 0f, 1f) };
            for (float z = 5f; z < 13f; z += 0.5f)
            {
                all = Leftover(0f, pavement + z, row, street, out yard);
                Assert.Greater(all, 0.99f, $"{z} m from the sidewalk");
                Assert.AreEqual(all, yard, 1e-5f, $"{z} m from the sidewalk");
            }
        }

        [Test]
        public void BesideWhatLiesTheSameWay_NothingIsPaved()
        {
            // Behind a row of lots that touch, in the bend of a street, and beside a street alone.
            PavedLot[] row = { Lot(0f, 0f), Lot(12f, 0f), Lot(24f, 1f) };
            for (float x = -4f; x < 28f; x += 0.5f) Assert.AreEqual(0f, Leftover(x, 8.6f, row, new StreetSegment[0]), 1e-4f, $"behind the row at {x}");
            StreetSegment[] bend = Kerbed((-40f, 0f), (0f, 0f), (30f, 25f));
            for (float x = -30f; x < 0f; x += 0.5f)
            {
                Assert.AreEqual(0f, Leftover(x, 6.5f, new PavedLot[0], bend), 1e-4f, $"inside the bend at {x}");
                Assert.AreEqual(0f, Leftover(x, -6.5f, new PavedLot[0], bend), 1e-4f, $"outside the bend at {x}");
            }
        }

        // At a corner of the city more than a dozen of them lie around one place, and the next tile hears of the streets in another order.
        [Test]
        public void WhatIsLeftOver_IsTheSameInAnyOrder_HoweverMuchLiesAround()
        {
            var rng = DeterministicRandom.Derive(7, "leftover");
            var ground = new LeftoverGround();
            int paved = 0, open = 0;
            for (int n = 0; n < 400; n++)
            {
                var sides = new List<(float Beyond, float X, float Z, bool Yard)>();
                for (int i = 0; i < 14; i++)
                {
                    double way = rng.NextFloat() * Math.PI * 2.0;
                    sides.Add((rng.Range(1.4f, 9f), (float)Math.Cos(way), (float)Math.Sin(way), i % 2 == 0));
                }
                float first = -1f, yards = 0f;
                for (int turn = 0; turn < 6; turn++)
                {
                    ground.Clear();
                    foreach (var side in sides) ground.Add(side.Beyond, side.X, side.Z, side.Yard);
                    float now = ground.Paved(1f, out float yard);
                    if (first < 0f) (first, yards) = (now, yard);
                    Assert.AreEqual(first, now, 1e-5f, "in any order");
                    Assert.AreEqual(yards, yard, 1e-5f, "in any order");
                    Assert.LessOrEqual(yard, now, "no more yard than is paved");
                    for (int i = sides.Count - 1; i > 0; i--)
                    {
                        int j = rng.Range(0, i + 1);
                        (sides[i], sides[j]) = (sides[j], sides[i]);
                    }
                }
                if (first > 0.99f) paved++;
                else if (first < 0.01f) open++;
                ground.Clear();
                Assert.AreEqual(0f, ground.Paved(1f, out _), "nothing of the last place is left");
            }
            Assert.Greater(paved, 20);
            Assert.Greater(open, 60);
        }

        // The wedge in front of a pub in Northbridge, between the rounded corners of two lots and the pavement, lay there as wet
        // grass; and the next ground plan along the street is as much a matter of the surfaces alone, whatever is added first.
        [Test]
        public void TheWedgeBetweenTwoLotsAndThePavement_IsNoHole()
        {
            WorldLayout coast = Coast.Value;
            var blocks = new List<PropPlacement>();
            for (int z = 13; z <= 15; z++)
                for (int x = 2; x <= 4; x++) blocks.AddRange(coast.EnsureChunk(x, z).Blocks);
            List<PavedLot> lots = blocks.Where(b => b.InteriorRevision >= 4 && b.Kind == "city_midrise" && Math.Abs(b.Position.X - 1689f) < 60f && Math.Abs(b.Position.Z - 7391f) < 60f).Select(b => new PavedLot(b, 6.625f)).ToList();
            List<StreetSegment> streets = coast.Roads.Where(r => r.HasPavements).SelectMany(r => Enumerable.Range(1, r.Points.Count - 1).Select(i => new StreetSegment(r, r.Points[i - 1], r.Points[i])))
                .Where(s => s.Edge(1689f, 7391f) < 60f).ToList();
            int open = 0;
            for (float z = 7384f; z < 7398f; z += 0.5f)
                for (float x = 1682f; x < 1696f; x += 0.5f)
                {
                    float lot = lots.Min(l => l.Beyond(x, z, out _, out _)), pavement = streets.Min(s => s.Edge(x, z) - s.Pavement);
                    if (lot < 0f || pavement < 0f || pavement > 4f) continue;
                    open++;
                    float paved = Leftover(x, z, lots, streets);
                    Assert.Greater(paved, 0.6f, $"{x}, {z}: {lot:0.0} m from a lot, {pavement:0.0} m from the pavement");
                    Assert.AreEqual(paved, Leftover(x, z, Enumerable.Reverse(lots), Enumerable.Reverse(streets)), 1e-3f, "in any order");
                }
            Assert.Greater(open, 20, "the wedge is there");
        }

        [Test]
        public void TrafficLightsStandOnlyWhereAStreetWithPavementsComesIn()
        {
            var world = new WorldState(20261107, new GameSettings(), new SimulationClock(6000000), new IdAllocator(), Coast.Value.Size) { Layout = Coast.Value, Player = new PlayerState() };
            var traffic = new StreetTraffic(world);
            var ways = new List<StreetSegment>();
            foreach (RoadPath r in Coast.Value.Roads)
                if (!r.Rail)
                    for (int i = 1; i < r.Points.Count; i++) ways.Add(new StreetSegment(r, r.Points[i - 1], r.Points[i]));
            // The street under a point that runs a given way, or across it.
            StreetSegment Under(Vec3 p, float dx, float dz, float along) =>
                ways.Where(s => Math.Abs(s.Dx * dx + s.Dz * dz) > along).Aggregate((a, b) => b.Edge(p.X, p.Z) < a.Edge(p.X, p.Z) ? b : a);
            int lights = 0, open = 0, dark = 0, walks = 0;
            foreach (StreetTraffic.District d in traffic.Districts)
            {
                bool pavements = false;
                foreach (StreetTraffic.Signal way in d.Approaches)
                {
                    double yaw = way.Heading * Math.PI / 180;
                    StreetSegment street = Under(way.Bar, (float)Math.Sin(yaw), (float)Math.Cos(yaw), 0.9f);
                    bool kerbed = street.Use == StreetUse.Kerbed;
                    pavements |= kerbed;
                    if (!d.Heads.Contains(way)) continue;
                    lights++;
                    if (!kerbed) open++;
                    Assert.IsTrue(kerbed || street.Half >= 4.5f, $"{d.Key}: a light at {way.Pole} stops a street with pavements or a main road, not {street.Half * 2f} m of lane");
                }
                Assert.AreEqual(pavements, d.Lit, $"{d.Key}: lights where a street with pavements comes in, and nowhere else");
                Assert.IsTrue(d.Heads.All(h => d.Approaches.Contains(h) && d.Posts.Any(p => p.Equals(h.Pole))), d.Key);
                Vec3 over = (d.B - d.A).Normalized;
                bool paved = Under(Vec3.Lerp(d.A, d.B, 0.5f), over.Z, -over.X, 0.5f).Use == StreetUse.Kerbed;
                Assert.AreEqual(d.Lit && paved, d.WalkPosted, $"{d.Key}: people have a light where they cross from pavement to pavement");
                Assert.AreEqual(d.Heads.Length + (d.WalkPosted ? 2 : 0), d.Posts.Length, d.Key);
                if (!d.Lit) dark++;
                if (d.WalkPosted) walks++;
            }
            TestContext.WriteLine($"{lights} lights, {open} of them at main roads without pavements that meet such a street; {walks} crossings with lights for people on foot; {dark} of {traffic.Districts.Count} without any light");
            Assert.Greater(lights, 2000);
            Assert.Greater(walks, 700);
            Assert.Greater(dark, 400);
            // Around the start of the game: a stop line on every street and main road, lit or not, none on a lane.
            var source = new StreetPlan.Source(1, 7);
            foreach (RoadPath r in Coast.Value.Roads) source.Add(r);
            foreach (StreetTraffic.District d in traffic.Districts) source.Add(d);
            StreetPlan plan = StreetPlan.Build(source);
            int bars = 0;
            foreach (StreetTraffic.Signal head in traffic.Districts.SelectMany(d => d.Approaches))
            {
                double yaw = head.Heading * Math.PI / 180;
                float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw), lane = head.Width * 0.23f;
                float x = head.Bar.X - fx * 2.35f - fz * lane, z = head.Bar.Z - fz * 2.35f + fx * lane;
                if (WorldLayout.ChunkOf(x) != 1 || WorldLayout.ChunkOf(z) != 7) continue;
                bool drawn = plan.Marks.Any(m => m.Art == StreetArt.Band && Math.Abs(m.X - x) < 0.05f && Math.Abs(m.Z - z) < 0.05f);
                Assert.AreEqual(head.Lined, drawn, $"Stop line at {x:0.0}, {z:0.0} on a street of {head.Width} m");
                if (drawn) bars++;
            }
            Assert.Greater(bars, 10);
        }

        [Test]
        public void NoStubOfKerbLiesInTheRoadWhereTwoCarriagewaysPart()
        {
            int islands = 0;
            foreach (var (x, z) in new[] { (1, 7), (0, 6), (3, 12), (3, 13), (3, 7) })
            {
                var source = new StreetPlan.Source(x, z);
                foreach (RoadPath r in Coast.Value.Roads) source.Add(r);
                foreach (List<KerbPoint> run in StreetPlan.Build(source).Kerbs)
                {
                    KerbPoint a = run[0], b = run[run.Count - 1];
                    if (Math.Abs(a.X - b.X) > 0.01f || Math.Abs(a.Z - b.Z) > 0.01f) continue;
                    islands++;
                    Assert.Greater(b.Along, StreetPlan.SmallestIsland, $"An island {b.Along:0.0} m round at {a.X:0.0}, {a.Z:0.0}");
                }
            }
            Assert.Greater(islands, 5, "The real islands keep their kerbs");
        }

        /// <summary>The meter grid the outline is traced on may cut off the pointed end of an island, whose slabs then lie in the road without a stone round them.</summary>
        [Test]
        public void TheStonesOfAnIslandGoRoundItsTip()
        {
            StreetPlan plan = CoastPlan(1, 7);
            int slabs = 0;
            for (float x = 1018f; x < 1024f; x += 0.1f)
                for (float z = 3610f; z < 3616f; z += 0.1f)
                {
                    float edge = plan.EdgeAt(x, z);
                    if (edge < 0.1f) continue;
                    slabs++;
                    Assert.GreaterOrEqual(StreetPlan.Standing(plan.Kerbs, x, z), 0f, $"no stone within a meter of the slabs at {x:0.0}, {z:0.0}");
                }
            Assert.Greater(slabs, 20);
        }

        /// <summary>What a hand on a stone asks: whether it stands there, is dropped, or is none.</summary>
        [Test]
        public void TheStonesOfACrossingAreDropped_AndNoneLiesInTheOpen()
        {
            StreetPlan plan = CoastPlan(WorldLayout.ChunkOf(1360f), WorldLayout.ChunkOf(6970f));
            int dropped = 0, standing = 0;
            foreach (List<KerbPoint> run in plan.Kerbs)
                foreach (KerbPoint p in run)
                {
                    float at = StreetPlan.Standing(plan.Kerbs, p.X + p.Nx * 0.1f, p.Z + p.Nz * 0.1f);
                    if (p.Height < 0f) continue;
                    if (p.Height < 0.2f) dropped++;
                    else if (p.Height > 0.99f) standing++;
                    Assert.AreEqual(p.Height, at, 0.25f, $"at {p.X:0.0}, {p.Z:0.0}");
                }
            Assert.Greater(dropped, 20);
            Assert.Greater(standing, 500);
            Assert.AreEqual(-1f, StreetPlan.Standing(plan.Kerbs, plan.Kerbs[0][0].X + 4000f, 0f));
        }

        [Test]
        public void ALaneWithoutKerbsHasNoSquareRepairs()
        {
            int kerbed = 0;
            for (int i = 0; i < 12; i++)
            {
                float z = 40f + i * 37f;
                Assert.IsFalse(Plan(0, 0, Road(4f, false, "local", (20f, z), (490f, z))).Marks.Any(m => m.Art == StreetArt.PatchA || m.Art == StreetArt.PatchB), "A lane");
                kerbed += Plan(0, 0, Road(6f, true, "local", (20f, z), (490f, z))).Marks.Count(m => m.Art == StreetArt.PatchA || m.Art == StreetArt.PatchB);
            }
            Assert.Greater(kerbed, 20, "The streets keep theirs");
        }

        [Test]
        public void AStraightStreetHasAKerbAlongEachSide()
        {
            StreetPlan plan = Plan(0, 0, Road(8f, true, "residential", (60f, 200f), (460f, 200f)));
            // The street ends inside the chunk, so one line runs all the way round it.
            Assert.AreEqual(1, plan.Kerbs.Count);
            int beside = 0;
            foreach (KerbPoint p in plan.Kerbs[0])
            {
                Assert.AreEqual(0f, plan.EdgeAt(p.X, p.Z), 0.02f);
                Assert.AreEqual(1f, p.Nx * p.Nx + p.Nz * p.Nz, 0.01f);
                Assert.AreEqual(1f, p.Height, 0.001f);
                if (p.X < 66f || p.X > 454f) continue;
                beside++;
                Assert.AreEqual(4f, Math.Abs(p.Z - 200f), 0.02f);
                Assert.Greater((p.Z - 200f) * p.Nz, 3.9f, "The kerb faces the road");
            }
            Assert.Greater(beside, 200);
            Assert.AreEqual(2f * 400f + Math.PI * 8f, plan.Kerbs[0][plan.Kerbs[0].Count - 1].Along, 2f);
            Assert.Greater(plan.Marks.Count(m => m.Art == StreetArt.Line || m.Art == StreetArt.Band), 20, "The street has painted lines");
        }

        [Test]
        public void CornersAreRoundedAndNoKerbCrossesAMouth()
        {
            StreetPlan plan = Plan(0, 0, Road(9f, true, "secondary", (20f, 250f), (490f, 250f)), Road(9f, true, "secondary", (250f, 20f), (250f, 490f)));
            Assert.AreEqual(4, plan.Kerbs.Count(k => k.Any(p => Math.Abs(p.X - 250f) < 20f && Math.Abs(p.Z - 250f) < 20f)) + (plan.Kerbs.Count == 1 ? 3 : 0), "Four corners");
            float nearest = float.MaxValue;
            foreach (List<KerbPoint> run in plan.Kerbs)
                foreach (KerbPoint p in run)
                {
                    float dx = Math.Abs(p.X - 250f), dz = Math.Abs(p.Z - 250f);
                    Assert.IsFalse(dx < 4.4f && dz < 200f || dz < 4.4f && dx < 200f, $"A kerb stands on the road at {p.X:0.0}, {p.Z:0.0}");
                    nearest = Math.Min(nearest, (float)Math.Sqrt(dx * dx + dz * dz));
                }
            // A square corner would lie 4.5 m each way, 6.36 m from the middle.
            Assert.Greater(nearest, 6.8f, "The corners are not rounded");
            Assert.Less(nearest, 9f);
        }

        [Test]
        public void ADriveMeetsTheStreetWithoutAStepAndAWiderRoadEndsTheKerb()
        {
            RoadPath street = Road(8f, true, "residential", (20f, 200f), (490f, 200f));
            StreetPlan plan = Plan(0, 0, street, Road(4f, false, "driveway", (150f, 200f), (150f, 240f)), Road(7f, false, "track", (300f, 200f), (300f, 260f)));
            float At(float x) => plan.Kerbs.SelectMany(k => k).Where(p => p.Z > 200f).OrderBy(p => Math.Abs(p.X - x)).First().Height;
            Assert.Less(At(150f), 0.01f);
            Assert.GreaterOrEqual(At(150f), 0f);
            Assert.AreEqual(1f, At(170f), 0.01f);
            Assert.AreEqual(-1f, At(300f), 0.01f);
        }

        [Test]
        public void StreetsContinueAcrossAChunkBorder()
        {
            RoadPath a = Road(10f, true, "secondary", (300f, 100f), (700f, 130f), (900f, 90f)), b = Road(7f, true, "residential", (470f, 340f), (580f, -40f));
            StreetPlan west = Plan(0, 0, a, b), east = Plan(1, 0, b, a);
            List<KerbPoint> Ends(StreetPlan p) => p.Kerbs.SelectMany(k => new[] { k[0], k[k.Count - 1] }).Where(e => Math.Abs(e.X - 512f) < 0.001f).OrderBy(e => e.Z).ToList();
            List<KerbPoint> left = Ends(west), right = Ends(east);
            Assert.AreEqual(left.Count, right.Count);
            Assert.Greater(left.Count, 1);
            for (int i = 0; i < left.Count; i++)
            {
                Assert.AreEqual(left[i].Z, right[i].Z, 0.001f);
                Assert.AreEqual(left[i].Height, right[i].Height, 0.01f);
                Assert.AreEqual(1f, left[i].Nx * right[i].Nx + left[i].Nz * right[i].Nz, 0.01f);
            }
            Assert.IsTrue(west.Marks.All(m => m.X < 512f) && east.Marks.All(m => m.X >= 512f), "Each mark belongs to one chunk");
        }

        [Test]
        public void TheSameRoadsInAnyOrderGiveTheSameStreet()
        {
            RoadPath[] roads =
            {
                Road(9f, true, "secondary", (20f, 250f), (490f, 262f)), Road(7f, true, "residential", (250f, 20f), (262f, 490f)),
                Road(5f, false, "service", (120f, 252f), (120f, 330f)), Road(2f, false, "footway", (330f, 200f), (330f, 300f))
            };
            StreetPlan a = Plan(0, 0, roads), b = Plan(0, 0, roads.Reverse().ToArray());
            Assert.AreEqual(a.Kerbs.Sum(k => k.Count), b.Kerbs.Sum(k => k.Count));
            Assert.AreEqual(a.Marks.Count, b.Marks.Count);
            string Print(StreetPlan p) => string.Join("\n", p.Marks.Select(m => $"{m.Art} {m.X:0.00} {m.Z:0.00} {m.Strength:0.00}").OrderBy(t => t, StringComparer.Ordinal));
            Assert.AreEqual(Print(a), Print(b));
        }

        [Test]
        public void NorthbridgesCentreIsMarkedOutOnTheRoad()
        {
            int cx = WorldLayout.ChunkOf(1360f), cz = WorldLayout.ChunkOf(6970f);
            StreetPlan plan = CoastPlan(cx, cz);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            StreetPlan again = CoastPlan(cx, cz);
            clock.Stop();
            Assert.Less(clock.ElapsedMilliseconds, 4000, "A chunk's streets take too long to plan");
            Assert.AreEqual(plan.Marks.Count, again.Marks.Count);
            Assert.Greater(plan.Kerbs.Count, 10);
            foreach (List<KerbPoint> run in plan.Kerbs)
                foreach (KerbPoint p in run)
                {
                    Assert.IsTrue(p.X >= cx * 512f - 0.01f && p.X <= cx * 512f + 512.01f && p.Z >= cz * 512f - 0.01f && p.Z <= cz * 512f + 512.01f);
                    Assert.AreEqual(0f, plan.EdgeAt(p.X, p.Z), 0.05f);
                    // Whoever asks the world finds the kerb where the stones lie, on both sides of it.
                    foreach (float d in new[] { -0.6f, 0f, 0.6f })
                    {
                        float x = p.X + p.Nx * d, z = p.Z + p.Nz * d;
                        Assert.AreEqual(plan.EdgeAt(x, z), Coast.Value.KerbAt(x, z), 0.001f, $"at {x:0.0}, {z:0.0}");
                    }
                }
            foreach (StreetMark m in plan.Marks)
            {
                Assert.AreEqual(1f, m.Dx * m.Dx + m.Dz * m.Dz, 0.01f, m.Art.ToString());
                Assert.IsTrue(m.Strength > 0f && m.Strength <= 1f && m.HalfLength > 0f && m.HalfWidth > 0f, m.Art.ToString());
                if (m.Art == StreetArt.Band || m.Art == StreetArt.ArrowAhead || m.Art == StreetArt.ArrowBoth)
                    Assert.Less(plan.EdgeAt(m.X, m.Z), 0.1f, $"{m.Art} at {m.X:0}, {m.Z:0} is painted beside the road");
            }
            foreach (StreetArt art in new[] { StreetArt.Line, StreetArt.Band, StreetArt.Seal, StreetArt.Manhole, StreetArt.Drain, StreetArt.TreePit, StreetArt.Leaves, StreetArt.Paper })
                Assert.IsTrue(plan.Marks.Any(m => m.Art == art), $"No {art} in the centre of Northbridge");
            // The four signalled crossings of the central junction are there and lie on the road.
            Assert.GreaterOrEqual(plan.Marks.Count(m => m.Art == StreetArt.Band && Math.Abs(Vec3.DistanceXZ(new Vec3(m.X, 0f, m.Z), NorthbridgeJunction.Centre) - 10.8f) < 1.6f), 24);
        }

        private static GroundWetness After(float seconds, float rain, float daylight, GroundWetness ground = null)
        {
            ground ??= new GroundWetness();
            for (float t = 0f; t < seconds; t += 0.5f) ground.Step(0.5f, rain, daylight);
            return ground;
        }

        [Test]
        public void ADownpourSoaksTheGroundInAboutAMinuteAndAHalf()
        {
            Assert.Less(After(70f, 1f, 1f).Film, 0.95f);
            Assert.AreEqual(1f, After(95f, 1f, 1f).Film, 0.001f);
            Assert.AreEqual(0f, After(30f, 1f, 1f).Puddles, 0.001f, "Puddles before the ground is soaked");
            Assert.Greater(After(150f, 1f, 1f).Puddles, 0.3f);
            Assert.Less(After(95f, 0.6f, 1f).Film, After(95f, 1f, 1f).Film);
        }

        [Test]
        public void TheGroundDriesInAboutEightMinutesAndMoreSlowlyAtNight()
        {
            var day = new GroundWetness();
            day.Settle(1f);
            Assert.AreEqual(1f, day.Film);
            Assert.AreEqual(1f, day.Puddles);
            After(420f, 0f, 1f, day);
            Assert.Greater(day.Film, 0f);
            After(70f, 0f, 1f, day);
            Assert.AreEqual(0f, day.Film);
            Assert.AreEqual(0f, day.Puddles, "Standing water on dry ground");
            var night = new GroundWetness();
            night.Settle(1f);
            After(490f, 0f, 0.15f, night);
            Assert.Greater(night.Film, 0.5f);
        }

        [Test]
        public void AnyStepLengthIsSafeAndDrizzleLeavesNoPuddles()
        {
            var ground = new GroundWetness();
            ground.Step(8f * 3600f, 1f, 0.15f);
            Assert.AreEqual(1f, ground.Film);
            ground.Step(0f, 0f, 1f);
            ground.Step(-50f, 0f, 1f);
            ground.Step(float.NaN, 0f, 1f);
            Assert.AreEqual(1f, ground.Film);
            ground.Step(8f * 3600f, 0f, 0.15f);
            Assert.AreEqual(0f, ground.Film);
            ground.Settle(0.1f);
            Assert.Greater(ground.Film, 0.3f);
            Assert.AreEqual(0f, ground.Puddles);
            ground.Settle(0f);
            Assert.AreEqual(0f, ground.Film);
        }
    }
}
