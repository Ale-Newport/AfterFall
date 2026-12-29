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
