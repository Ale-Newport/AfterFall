using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Where the streets of the coast meet, stop and lead to a door, and which half of them one drives on.</summary>
    public sealed class StreetEndsTests
    {
        // A layout of its own: every chunk looked at here adds its streets to it.
        private static readonly Lazy<WorldLayout> Coast = new Lazy<WorldLayout>(() => WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true));

        private static readonly Lazy<StreetTraffic> Traffic = new Lazy<StreetTraffic>(() => new StreetTraffic(
            new WorldState(20261107, new GameSettings(), new SimulationClock(6000000), new IdAllocator(), Coast.Value.Size) { Layout = Coast.Value, Player = new PlayerState() }));

        private static RoadPath Road(float width, params (float X, float Z)[] points)
        {
            var road = new RoadPath { Width = width, HasPavements = true, StreetClass = "avenue" };
            foreach ((float x, float z) in points) road.Points.Add(new Vec3(x, 0f, z));
            return road;
        }

        // The arrow towards a junction in the middle of a chunk, for somebody who comes from the south on a street that gives way (or none).
        private static (StreetArt Art, bool Left)? ArrowFromTheSouth(float straightOn, params (float X, float Z)[] ways) => ArrowFromTheSouth(null, straightOn, ways);

        private static (StreetArt Art, bool Left)? ArrowFromTheSouth(RoadPath more, float straightOn, params (float X, float Z)[] ways)
        {
            var source = new StreetPlan.Source(0, 0);
            source.Add(Road(8f, (256f, 60f), (256f, 256f)));
            if (more != null) source.Add(more);
            if (straightOn > 0f) source.Add(Road(straightOn, (256f, 256f), (256f, 450f)));
            foreach ((float x, float z) in ways) source.Add(Road(12f, (256f, 256f), (x, z)));
            StreetMark[] arrows = StreetPlan.Build(source).Marks.Where(m => m.Dz > 0.9f && m.Z < 250f && (m.Art == StreetArt.ArrowAhead || m.Art == StreetArt.ArrowTurn || m.Art == StreetArt.ArrowBoth)).ToArray();
            Assert.LessOrEqual(arrows.Select(a => (a.Art, a.Mirrored)).Distinct().Count(), 1, "all of them say the same");
            return arrows.Length == 0 ? ((StreetArt, bool)?)null : (arrows[0].Art, arrows[0].Mirrored);
        }

        [Test]
        public void AnArrowPointsWhereAStreetGoesOff_AndNowhereElse()
        {
            const float street = 12f, path = 4.4f, nothing = 0f;
            (float, float) left = (60f, 256f), right = (450f, 256f);
            Assert.AreEqual((StreetArt.ArrowBoth, false), ArrowFromTheSouth(street, right));
            Assert.AreEqual((StreetArt.ArrowBoth, true), ArrowFromTheSouth(street, left));
            Assert.AreEqual((StreetArt.ArrowTurn, false), ArrowFromTheSouth(path, right), "nobody is sent on into a narrow lane");
            Assert.AreEqual((StreetArt.ArrowTurn, true), ArrowFromTheSouth(path, left));
            Assert.IsNull(ArrowFromTheSouth(nothing, left, right), "both turns: nobody needs telling");
            Assert.IsNull(ArrowFromTheSouth(street, left, right), "every way is open");
            RoadPath from = Road(8f, left, (256f, 256f)), into = Road(8f, (256f, 256f), left);
            from.OneWay = into.OneWay = true;
            Assert.AreEqual((StreetArt.ArrowAhead, false), ArrowFromTheSouth(from, street), "nobody is sent into a one-way street against its traffic");
            Assert.AreEqual((StreetArt.ArrowBoth, true), ArrowFromTheSouth(into, street));
            Assert.AreEqual((StreetArt.ArrowTurn, false), ArrowFromTheSouth(from, nothing, right));
        }

        [Test]
        public void BeforeTheTownsFirstCrossing_TheArrowShowsTheStreetOnTheLeft()
        {
            int cx = WorldLayout.ChunkOf(1040.5f), cz = WorldLayout.ChunkOf(3659f);
            var source = new StreetPlan.Source(cx, cz) { Central = true, Reserved = StreetTraffic.OnRoute };
            for (int i = 0; i < Coast.Value.FixedRoadCount; i++) source.Add(Coast.Value.Roads[i]);
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++)
                    foreach (RoadPath r in Coast.Value.EnsureChunk(x, z).Streets) source.Add(r);
            foreach (StreetTraffic.District d in Traffic.Value.Districts) source.Add(d);
            StreetMark[] near = StreetPlan.Build(source).Marks
                .Where(m => (m.Art == StreetArt.ArrowAhead || m.Art == StreetArt.ArrowBoth || m.Art == StreetArt.ArrowTurn) && Math.Abs(m.X - 1033.5f) < 4f && Math.Abs(m.Z - 3643.2f) < 4f).ToArray();
            Assert.AreEqual(1, near.Length);
            Assert.AreEqual((StreetArt.ArrowBoth, true), (near[0].Art, near[0].Mirrored));
        }

        [Test]
        public void TheKerbIsTheLowestRowOfTheSheet_AndTheRibsOfASheetAreWhereTheShaderLooksForThem()
        {
            // Both shaders fade what the picture is too coarse for, by these places.
            Assert.That(Presentation.Art.StreetAtlas.Kerb.V1, Is.LessThan(0.1875f));
            foreach (StreetArt art in Enum.GetValues(typeof(StreetArt)))
                if (Presentation.Art.StreetAtlas.Of(art).W > 0) Assert.That(Presentation.Art.StreetAtlas.Of(art).V0, Is.GreaterThan(0.1875f), art.ToString());
            foreach ((Presentation.Art.Surface surface, bool level) in new[] { (Presentation.Art.Surface.Corrugated, false), (Presentation.Art.PropSurfaces.CorrugatedHorizontal, true) })
            {
                Assert.AreEqual(level, surface.Ribs < 0, surface.Key);
                Presentation.Art.SurfaceMaps maps = surface.Generate(surface.Resolution);
                int n = maps.Size, turns = 0;
                // The slope across the ribs changes its sign twice for each.
                float Slope(int i) => level ? maps.Detail[((i % n) * n + 7) * 4 + 1] - 0.5f : maps.Detail[(7 * n + i % n) * 4] - 0.5f;
                for (int i = 0; i < n; i++)
                    if (Slope(i) > 0f != Slope(i + 1) > 0f) turns++;
                Assert.AreEqual(Math.Abs(surface.Ribs) * 2, turns, surface.Key);
                // Where the shader lets the ribs go, the sheet is neither darker nor bent to one side.
                for (int channel = 0; channel < 3; channel++)
                {
                    float sum = 0f;
                    for (int i = 0; i < n * n; i++) sum += maps.Detail[i * 4 + channel];
                    Assert.AreEqual(channel < 2 ? 0.5f : 0.99f, sum / (n * n), 0.01f, surface.Key);
                }
            }
        }

        [Test]
        public void AFarKerbHasTheToneOfItsStones()
        {
            byte[] sheet = Presentation.Art.StreetAtlas.Generate().Color[0];
            Presentation.Art.StreetAtlas.Tile tile = Presentation.Art.StreetAtlas.Kerb;
            const int width = Presentation.Art.StreetAtlas.Width;
            Vec3 Mean(float from, float to)
            {
                double r = 0, g = 0, b = 0;
                int n = 0;
                for (int y = (int)(from * tile.H); y < (int)(to * tile.H); y++)
                    for (int x = 0; x < width; x += 3, n++)
                    {
                        int i = (y * width + x) * 4;
                        r += Linear(sheet[i]);
                        g += Linear(sheet[i + 1]);
                        b += Linear(sheet[i + 2]);
                    }
                return new Vec3((float)(r / n), (float)(g / n), (float)(b / n));
            }
            double Linear(byte value) => Math.Pow((value / 255.0 + 0.055) / 1.055, 2.4);
            // What the street shader fades to: from the street the face, from above channel, stones and mortar as wide as they lie.
            Vec3 face = Mean(Presentation.Art.StreetAtlas.KerbFace, Presentation.Art.StreetAtlas.KerbTop);
            Vec3 above = (Mean(0f, Presentation.Art.StreetAtlas.KerbFace) * 0.36f + Mean(Presentation.Art.StreetAtlas.KerbTop, Presentation.Art.StreetAtlas.KerbBack) * 0.18f
                + Mean(Presentation.Art.StreetAtlas.KerbBack, 1f) * 0.44f) * (1f / 0.98f);
            Assert.Less((face - new Vec3(0.175f, 0.17f, 0.155f)).Magnitude, 0.01f, face.ToString());
            Assert.Less((above - new Vec3(0.217f, 0.207f, 0.181f)).Magnitude, 0.01f, above.ToString());
        }

        // Seconds of green two lights have in common in one turn of the clock.
        private static int Common(StreetTraffic.Signal a, int first, StreetTraffic.Signal b, int second)
        {
            int both = 0;
            for (int s = 0; s < NorthbridgeJunction.Cycle; s++)
                if (NorthbridgeJunction.Signal(a.Phase, s + 0.5 + first) == NorthbridgeJunction.Light.Green && NorthbridgeJunction.Signal(b.Phase, s + 0.5 + second) == NorthbridgeJunction.Light.Green) both++;
            return both;
        }

        [Test]
        public void LightsOneBehindTheOther_TurnGreenTogether()
        {
            StreetTraffic.District[] lit = Traffic.Value.Districts.Where(d => d.Lit).ToArray();
            int Alone(StreetTraffic.District d) => ((int)d.Nodes[0].X * 5 + (int)d.Nodes[0].Z * 7 + 11) % NorthbridgeJunction.Cycle;
            int lines = 0, before = 0, now = 0, against = 0, middle = 0;
            for (int i = 0; i < lit.Length; i++)
            {
                bool company = false;
                for (int j = 0; j < lit.Length; j++)
                {
                    if (i == j || StreetTraffic.Apart(lit[i], lit[j]) >= StreetTraffic.OneGo) continue;
                    company = true;
                    if (j < i) continue;
                    foreach (StreetTraffic.Signal a in lit[i].Heads)
                        foreach (StreetTraffic.Signal b in lit[j].Heads)
                        {
                            if (!StreetTraffic.InLine(a, b)) continue;
                            lines++;
                            int common = Common(a, lit[i].Offset, b, lit[j].Offset);
                            before += Common(a, Alone(lit[i]), b, Alone(lit[j]));
                            now += common;
                            if (common < 6) against++;
                        }
                }
                // The middle junction of Northbridge keeps its own clock, and those next to it go by that.
                if (Array.Exists(lit[i].Nodes, n => Vec3.DistanceXZ(n, NorthbridgeJunction.Centre) < StreetTraffic.OneGo))
                    foreach (StreetTraffic.Signal a in StreetTraffic.Middle)
                        foreach (StreetTraffic.Signal b in lit[i].Heads)
                        {
                            if (!StreetTraffic.InLine(a, b)) continue;
                            company = true;
                            middle++;
                            Assert.GreaterOrEqual(Common(a, 0, b, lit[i].Offset), 10, $"After the middle junction the light at {b.Bar} stops nobody whom that let go");
                        }
                if (!company) Assert.AreEqual(Alone(lit[i]), lit[i].Offset, "One that stands alone keeps its clock");
            }
            TestContext.WriteLine($"{lines} lights in line, {before} s of green in common before, {now} s now, {against} against each other; {middle} in line with the middle junction of Northbridge");
            Assert.Greater(middle, 0);
            Assert.Greater(lines, 100);
            Assert.Greater(now, before * 2);
            Assert.Less(against, lines / 12);
        }

        [Test]
        public void OnAWideStreetEveryDriverKeepsToHisOwnHalf()
        {
            var world = new WorldState(20261107, new GameSettings(), new SimulationClock(6000000), new IdAllocator(), Coast.Value.Size) { Layout = Coast.Value, Player = new PlayerState() };
            world.Player.Position = Coast.Value.Ground(1000f, 3757f) + new Vec3(0f, 60f, 0f);
            var traffic = new StreetTraffic(world);
            var wide = Coast.Value.Roads.Take(Coast.Value.FixedRoadCount).Where(r => !r.Rail && r.Paved && r.Width >= 7.9f && r.Width < 11f && Vec3.DistanceXZ(r.Points[0], world.Player.Position) < 700f).ToList();
            // The wide street under a place, for somebody who drives this way, and how far to the right of its middle he is.
            RoadPath Under(Vec3 p, Vec3 way, out float side)
            {
                foreach (RoadPath r in wide)
                {
                    Vec3 a = r.Points[0], on = (r.Points[1] - a).Normalized;
                    float along = on.X * way.X + on.Z * way.Z;
                    side = ((p.X - a.X) * on.Z - (p.Z - a.Z) * on.X) * Math.Sign(along);
                    if (Math.Abs(along) > .995f && WorldLayout.DistanceToSegmentXZ(p.X, p.Z, a, r.Points[1], out _) < r.Width * .5f) return r;
                }
                side = 0f;
                return null;
            }
            // No bend and no narrower street within thirty metres either way.
            bool Straight(Vec3 p, Vec3 way)
            {
                for (float on = -30f; on <= 30f; on += 6f)
                    if (Under(p + way * on, way, out _) == null) return false;
                return true;
            }
            var aside = new List<float>();
            int nose = 0, over = 0;
            for (int tick = 0; tick < 2400; tick++)
            {
                world.Clock.Advance(.25);
                traffic.Step(.25);
                if (tick < 200) continue;
                StreetTraffic.Car[] near = traffic.NearbyCars.Where(c => Vec3.DistanceXZ(c.Vehicle.Position, world.Player.Position) < 230f).ToArray();
                foreach (StreetTraffic.Car c in near)
                {
                    Vec3 p = c.Vehicle.Position;
                    if (Math.Abs(NoseOff(c)) > 12f) nose++;
                    RoadPath r = Under(p, c.Forward, out float side);
                    if (r == null) continue;
                    Assert.Less(side + c.HalfWidth, r.Width * .5f - .2f, $"{c.Vehicle.SeedKey} drives on the kerb at {p}");
                    if (!Straight(p, c.Forward)) continue;
                    aside.Add(side);
                    if (side < c.HalfWidth) over++;
                }
            }
            aside.Sort();
            TestContext.WriteLine($"{aside.Count} places, aside {aside[aside.Count / 10]:0.00} / {aside[aside.Count / 2]:0.00} / {aside[aside.Count * 9 / 10]:0.00} m; {over} times over the line, {nose} noses askew");
            Assert.Greater(aside.Count, 200);
            // Their rounds lie 0.2 to 1.2 m beside the middle. Before a turn they are back on them.
            Assert.Greater(aside[aside.Count / 2], 1.6f, "In the middle of their own half");
            Assert.Less(over, aside.Count / 4, "with nothing over the line, but for the way back before a turn");
            Assert.AreEqual(0, nose, "They move over gently");
        }

        private static float NoseOff(StreetTraffic.Car car)
        {
            double off = car.Vehicle.Yaw - Math.Atan2(car.Forward.X, car.Forward.Z) * 180 / Math.PI;
            return (float)(off - Math.Round(off / 360) * 360);
        }

        [Test]
        public void ALaneThatStopsBeforeTheSea_IsClosed_AndNothingDrivesThrough()
        {
            WorldLayout coast = Coast.Value;
            var rows = new List<PropPlacement>();
            for (int z = 0; z < coast.Size / WorldLayout.ChunkSize && z < 20; z++)
                for (int x = 0; x < 20; x++)
                {
                    ChunkContent c = coast.EnsureChunk(x, z);
                    int first = c.Props.FindIndex(p => p.Kind == BasinWorld.LaneEndKind);
                    if (first < 0) continue;
                    Assert.IsTrue(c.Props.Skip(first).All(p => p.Kind == BasinWorld.LaneEndKind), "After all that stood there already");
                    rows.AddRange(c.Props.Skip(first));
                }
            Assert.That(rows.Count, Is.InRange(8, 16));
            List<RoadPath> roads = coast.Roads.Take(coast.FixedRoadCount).Where(r => !r.Rail).ToList();
            foreach (PropPlacement row in rows)
            {
                Vec3 on = WorldGenerator.Rotate(new Vec3(0f, 0f, 1f), row.Yaw), beyond = row.Position + on * 6f;
                Assert.IsFalse(roads.Any(r => WorldLayout.DistanceToSegmentXZ(beyond.X, beyond.Z, r.Points[0], r.Points[1], out _) < r.Width * 0.5f), $"No way goes on behind the one at {row.Position}");
                Assert.IsTrue(roads.Any(r => WorldLayout.DistanceToSegmentXZ(row.Position.X, row.Position.Z, r.Points[0], r.Points[1], out _) < 0.5f && r.Width <= row.Size.X), $"It closes the whole lane at {row.Position}");
                Assert.IsTrue(Enumerable.Range(1, 11).Any(i => coast.HeightAt(row.Position.X + on.X * i * 2f, row.Position.Z + on.Z * i * 2f) < BasinWorld.Sea + 1.5f), $"The beach lies behind the one at {row.Position}");
                foreach (StreetTraffic.Car car in Traffic.Value.LocalCars)
                    for (double s = 0; s < car.Route.Period; s += 0.25)
                        Assert.Greater(Vec3.DistanceXZ(car.Route.Sample(s, out _, out _), row.Position), 3.5f, $"{car.Vehicle.SeedKey} drives through the one at {row.Position}");
            }
        }

        [Test]
        public void TheAsphaltFromTheStreetLeadsToADoor()
        {
            WorldLayout coast = Coast.Value;
            int ways = 0, laid = 0, slabs = 0;
            foreach ((int cx, int cz) in new[] { (2, 7), (2, 13), (1, 7), (3, 13), (8, 5), (16, 8) })
            {
                ChunkContent c = coast.EnsureChunk(cx, cz);
                foreach (RoadPath way in c.Streets.Where(s => s.StreetClass == "entrance" && s.Points.Count == 2))
                {
                    PropPlacement house = c.Blocks.OrderBy(b => Vec3.DistanceXZ(b.Position + WorldGenerator.Rotate(new Vec3(0f, 0f, b.Size.Z * 0.5f), b.Yaw), way.Points[0])).First();
                    if (!BuildingPlans.IsCityBlock(house.Kind)) continue;
                    List<float> doors = BuildingPlans.FrontOf(house).Doors;
                    if (doors.Count == 0) continue;
                    ways++;
                    if (way.Surface.Count == 0)
                    {
                        slabs++;
                        Assert.IsTrue(house.Paths != null && doors.Any(d => FrontPaths.Leads(house.Paths.At(d))), $"Slabs lead to a door of the {house.Kind} at {house.Position}");
                        continue;
                    }
                    laid++;
                    Vec3 along = WorldGenerator.Rotate(new Vec3(1f, 0f, 0f), house.Yaw), off = way.Surface[0] - way.Points[0];
                    float at = off.X * along.X + off.Z * along.Z;
                    Assert.Less(doors.Min(d => Math.Abs(d - at)), 0.35f, $"The strip at the {house.Kind} at {house.Position} ends at a bare wall");
                }
            }
            TestContext.WriteLine($"{ways} ways in, {laid} of asphalt, {slabs} of slabs");
            Assert.Greater(laid, 40);
            Assert.Greater(slabs, 10);
        }
    }
}
