using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The street view of a city building agrees with the building somebody walks into.</summary>
    public sealed class FacadesTests
    {
        private const int Seed = 20261107;

        internal static List<PropPlacement> Blocks(bool coast)
        {
            WorldLayout layout = WorldGenerator.Generate(Seed, 3, coast: coast, hillside: coast);
            var chunks = coast
                ? new[] { (WorldLayout.ChunkOf(1360), WorldLayout.ChunkOf(6970)), (WorldLayout.ChunkOf(1360) + 1, WorldLayout.ChunkOf(6970)), (WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657)), (WorldLayout.ChunkOf(1541), WorldLayout.ChunkOf(3456)) }
                : new[] { (78, 59), (77, 59), (65, 66) };
            var list = new List<PropPlacement>();
            foreach ((int x, int z) in chunks) list.AddRange(layout.EnsureChunk(x, z).Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));
            return list;
        }

        [Test]
        public void TheStreetFront_HasTheShopTheNameAndTheDoorsOfThePlan([Values(true, false)] bool coast)
        {
            List<PropPlacement> blocks = Blocks(coast);
            Assert.Greater(blocks.Count, 40);
            var trades = new HashSet<GroundTrade>();
            var problems = new List<string>();
            foreach (PropPlacement b in blocks)
            {
                StreetFront front = BuildingPlans.FrontOf(b);
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                trades.Add(front.Trade);
                void Agree(bool ok, string what)
                {
                    if (!ok) problems.Add($"{plan.Id} ({plan.Name}): {what}");
                }
                bool Has(string room) => plan.Rooms.Any(r => r.Floor == 0 && r.Name == room);
                Agree(Has("Shop") == (front.Trade == GroundTrade.Shop), "shop " + front.Trade);
                Agree(Has("Café") == (front.Trade == GroundTrade.Cafe || front.Trade == GroundTrade.Pub), "café " + front.Trade);
                Agree(Has("Lobby") == (front.Trade == GroundTrade.Lobby), "lobby " + front.Trade);
                Agree(front.Trade != GroundTrade.Pub || plan.Use == Programme.Pub, "pub " + plan.Use);
                Agree(front.Trade != GroundTrade.Market || plan.Use == Programme.MarketHall, "market " + plan.Use);
                Agree(front.Name.Length == 0 || front.Name == plan.Name, "name " + front.Name);

                StreetFront real = BuildingPlans.FrontOf(plan);
                Agree(real.Trade == front.Trade && real.Glazed == front.Glazed && real.TallFront == front.TallFront, "trade " + real.Trade + " against " + front.Trade);
                Agree(Math.Abs(real.From - front.From) < 0.01f && Math.Abs(real.To - front.To) < 0.01f, $"stretch {real.To} against {front.To}");
                float[] doors = plan.Fixtures.Where(f => f.Key.EndsWith("door:entrance", StringComparison.Ordinal)).Select(f => f.X).OrderBy(x => x).ToArray();
                float[] seen = front.Doors.OrderBy(x => x).ToArray();
                Agree(doors.Length == seen.Length && doors.Zip(seen, (x, y) => Math.Abs(x - y)).All(d => d < 0.01f), $"doors {string.Join(" ", doors)} against {string.Join(" ", seen)}");

                Agree(doors.Length == real.Doors.Count && doors.Zip(real.Doors, (x, y) => Math.Abs(x - y)).All(d => d < 0.01f), "doors of the finished plan");

                // Every window of a shop's front is one of the bays, with its height; no bay is without its window.
                PlanWall wall = plan.Walls.First(w => w.Exterior && w.Floor == 0 && w.AlongX && w.Z0 > 0f);
                PlanOpening[] windows = wall.Openings.Where(o => o.Kind == PlanOpeningKind.Window).ToArray();
                if (front.TallFront) Agree(windows.All(o => Math.Abs(o.Bottom - 0.6f) < 0.01f && Math.Abs(o.Top - 2.9f) < 0.01f), "window height");
                if (front.Trade == GroundTrade.None || front.Trade == GroundTrade.Public || front.Trade == GroundTrade.Market) continue;
                Agree(real.Bays.Count == front.Bays.Count && real.Bays.Zip(front.Bays, (x, y) => Math.Abs(x - y)).All(d => d < 0.01f), "bays");
                float[] at = real.Windows.Where(x => x < front.To).OrderBy(x => x).ToArray(), bays = front.Bays.Where(x => x < front.To).ToArray();
                Agree(at.Length == bays.Length && at.Zip(bays, (x, y) => Math.Abs(x - y)).All(d => d < 0.02f), $"windows {string.Join(" ", at)} against {string.Join(" ", bays)}");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems.Take(12)));
            if (!coast) return;
            foreach (GroundTrade t in new[] { GroundTrade.None, GroundTrade.Shop, GroundTrade.Pub, GroundTrade.Market, GroundTrade.Lobby, GroundTrade.Public }) Assert.Contains(t, trades.ToList());
        }

        [Test]
        public void TheNameOfABuilding_IsWrittenAsItIsRead([Values(true, false)] bool coast)
        {
            foreach (PropPlacement b in Blocks(coast))
            {
                string name = BuildingPlans.PlaceCityBlock(b).Plan.Name;
                StringAssert.DoesNotContain("'s's", name);
                Assert.AreEqual(name, Persistence.SavedNames.Now(name), "a name of today stays as it is in a save");
            }
        }

        [Test]
        public void TheWindowsFromAfar_AreThoseOfThePlan([Values(true, false)] bool coast)
        {
            int seen = 0, bare = 0;
            var problems = new List<string>();
            foreach (PropPlacement b in Blocks(coast))
            {
                WallWindows windows = BuildingPlans.WindowsOf(b);
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                Assert.AreEqual(plan.Floors <= 8 || plan.Hillside, windows != null, plan.Id);
                if (windows == null) continue;
                Assert.AreSame(windows, BuildingPlans.WindowsOf(plan), "the shell asks for the same");
                var real = new HashSet<(int, int, int)>();
                foreach (PlanWall w in plan.Walls)
                {
                    if (!w.Exterior) continue;
                    int side = w.AlongX ? (w.Z0 > 0f ? 0 : 2) : (w.X0 > 0f ? 1 : 3);
                    float length = w.AlongX ? plan.Width : plan.Depth, start = w.AlongX ? Math.Min(w.X0, w.X1) : Math.Min(w.Z0, w.Z1);
                    foreach (PlanOpening o in w.Openings.Where(o => o.Kind == PlanOpeningKind.Window))
                    {
                        int bay = WallWindows.BayAt(length, start + o.Center);
                        real.Add((side, w.Floor, bay));
                        if (!windows.Has(side, w.Floor, bay)) problems.Add($"{plan.Id}: no window at side {side}, floor {w.Floor}, bay {bay}");
                        // The street draws a window in the middle of its bay: the real one has to be there.
                        if (Math.Abs(WallWindows.Middle(length, bay) - start - o.Center) > 0.05f) problems.Add($"{plan.Id}: a window beside the middle of bay {bay} of side {side}");
                        if ((windows.TallRow(side, w.Floor) >> bay & 1UL) != 0UL != o.Bottom < 0.75f) problems.Add($"{plan.Id}: the height of the window in bay {bay} of side {side}");
                    }
                }
                for (int side = 0; side < 4; side++)
                    for (int floor = 0; floor < plan.Floors; floor++)
                        for (int bay = 0; bay < WallWindows.Bays((side & 1) == 0 ? plan.Width : plan.Depth); bay++)
                        {
                            if (!windows.Has(side, floor, bay)) bare++;
                            else if (!real.Contains((side, floor, bay))) problems.Add($"{plan.Id}: a window that is not there at side {side}, floor {floor}, bay {bay}");
                            else seen++;
                        }
            }
            Assert.IsEmpty(problems, $"{problems.Count}:\n" + string.Join("\n", problems.Take(12)));
            Assert.Greater(seen, 1000);
            Assert.Greater(bare, 100, "walls without a window behind them are what this is for");
        }

        // Every kind of building, the halls and churches among them: what the shader does not paint is laid onto the walls, both
        // from the street and on the shell, in the size it has in the plan.
        [Test]
        public void EveryWindowOfEveryKindOfBuilding_IsPaintedInItsOwnSizeOrLaid([Values(true, false)] bool coast)
        {
            var kinds = new Dictionary<string, (int Painted, int Laid)>();
            var problems = new List<string>();
            foreach (PropPlacement b in Blocks(coast))
            {
                WallWindows windows = BuildingPlans.WindowsOf(b);
                if (windows == null) continue;
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                StreetFront front = BuildingPlans.FrontOf(b);
                kinds.TryGetValue(b.Kind, out (int Painted, int Laid) count);
                var laid = windows.Laid.ToList();
                foreach (PlanWall w in plan.Walls.Where(w => w.Exterior))
                {
                    int side = w.AlongX ? (w.Z0 > 0f ? 0 : 2) : (w.X0 > 0f ? 1 : 3);
                    float length = w.AlongX ? plan.Width : plan.Depth, start = w.AlongX ? Math.Min(w.X0, w.X1) : Math.Min(w.Z0, w.Z1), floor = plan.FloorY(w.Floor);
                    foreach (PlanOpening o in w.Openings.Where(o => o.Kind == PlanOpeningKind.Window))
                    {
                        float along = start + o.Center;
                        string what = $"{plan.Id}: a window {o.Bottom:0.00} to {o.Top:0.00} m up, {o.Width:0.00} m wide, on side {side}, floor {w.Floor}";
                        if (laid.RemoveAll(l => l.Side == side && Math.Abs(l.Along - along) < 0.001f && Math.Abs(l.Width - o.Width) < 0.001f && Math.Abs(l.Bottom - floor - o.Bottom) < 0.001f && Math.Abs(l.Top - floor - o.Top) < 0.001f) == 1)
                        {
                            count.Laid++;
                            continue;
                        }
                        count.Painted++;
                        if (plan.Facade == BuildingPlans.Sheeting) problems.Add(what + " has no facade to paint it");
                        if ((windows.PaintedRow(side, w.Floor) >> WallWindows.BayAt(length, along) & 1UL) == 0UL) problems.Add(what + " is neither painted nor laid");
                        bool tall = o.Bottom < 0.75f, shop = side == 0 && w.Floor == 0 && along > front.From && along < front.To;
                        if (Math.Abs(o.Bottom - (tall ? 0.6f : 0.9f)) > 0.05f || Math.Abs(o.Top - (tall ? 2.9f : 2.3f)) > 0.05f) problems.Add(what + " is painted in another size");
                        if (Math.Abs(o.Width - 1.6f) > 0.05f && !shop) problems.Add(what + " is painted 1.6 m wide");
                    }
                }
                if (laid.Count > 0) problems.Add($"{plan.Id}: {laid.Count} windows laid where there are none");
                if (BuildingPlans.ShapeOf(b).PaintedWindows == windows.Laid.Count > 0) problems.Add($"{plan.Id}: the skyline takes its windows for another kind");
                kinds[b.Kind] = count;
            }
            TestContext.WriteLine(string.Join("; ", kinds.Select(k => $"{k.Key} {k.Value.Painted} painted, {k.Value.Laid} laid")));
            Assert.IsEmpty(problems, $"{problems.Count}:\n" + string.Join("\n", problems.Take(12)));
            Assert.Greater(kinds["city_church"].Laid, 0);
            if (coast) Assert.Greater(kinds["city_shed"].Laid, 0);
            Assert.Greater(kinds["city_midrise"].Painted, 0);
        }

        // What the facade's shader paints in each bay of a stretch that has windows (AfterfallFacade.hlsl): the glass from 1 to 2.6 m
        // in, the shutters of a front out to 0.61 and 2.99 m, and the height of an ordinary and of a tall window.
        [Test]
        public void TheWallsFromAfar_ShowEveryPaintedWindowOfThePlan_AndNoneCutOffAtACorner([Values(true, false)] bool coast)
        {
            int seen = 0, ends = 0;
            var problems = new List<string>();
            foreach (PropPlacement b in Blocks(coast))
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                WallWindows windows = BuildingPlans.WindowsOf(b);
                var real = new HashSet<(int, int, int)>();
                foreach (PlanWall w in plan.Walls.Where(w => w.Exterior))
                {
                    float start = w.AlongX ? Math.Min(w.X0, w.X1) : Math.Min(w.Z0, w.Z1);
                    foreach (PlanOpening o in w.Openings.Where(o => o.Kind == PlanOpeningKind.Window && plan.Facade != BuildingPlans.Sheeting && WallWindows.Paints(o)))
                        real.Add((w.AlongX ? (w.Z0 > 0f ? 0 : 2) : (w.X0 > 0f ? 1 : 3), w.Floor, (int)Math.Round((start + o.Center) * 10f)));
                }
                var drawn = new HashSet<(int, int, int)>();
                float area = 0f;
                foreach (WallStretch s in new WallStretches(plan.Width, plan.Depth, BuildingPlans.FrontOf(b), windows, 0UL).Between(-0.75f, plan.TotalHeight))
                {
                    area += (s.To - s.From) * (s.Top - s.Bottom);
                    float length = (s.Side & 1) == 0 ? plan.Width : plan.Depth;
                    if (WallWindows.WideEnds(length)) ends++;
                    if (s.Bays == WallBay.Blank) continue;
                    float low = s.Bays == WallBay.Tall ? 0.75f : 1.05f, high = s.Bays == WallBay.Tall ? 3.05f : 2.45f;
                    for (int floor = 0; floor <= plan.Floors; floor++)
                    {
                        float storey = floor * BuildingPlans.CityBay;
                        if (Math.Min(s.Top, storey + high) - Math.Max(s.Bottom, storey + low) < 0.01f) continue;
                        if (s.Bottom > storey + low + 0.01f || s.Top < storey + high - 0.01f) problems.Add($"{plan.Id}: windows of floor {floor} cut off at {s.Bottom:0.00} or {s.Top:0.00}");
                        // One bay more at either end than there are: that is where a part of one would show.
                        for (int bay = -1; bay <= WallWindows.Bays(length); bay++)
                        {
                            float middle = WallWindows.Middle(length, bay), left = Math.Max(s.From, middle - 1.19f), right = Math.Min(s.To, middle + 1.19f);
                            if (right - left < 0.01f) continue;
                            if (right - left < 2.37f) problems.Add($"{plan.Id}: {right - left:0.00} m of a window at the edge of side {s.Side}, floor {floor}");
                            else if (!drawn.Add((s.Side, floor, (int)Math.Round(middle * 10f)))) problems.Add($"{plan.Id}: bay {bay} of side {s.Side}, floor {floor} twice");
                        }
                    }
                }
                Assert.AreEqual(2f * (plan.Width + plan.Depth) * (plan.TotalHeight + 0.75f), area, 0.5f, plan.Id + ": the walls are covered once");
                seen += drawn.Count;
                if (windows == null) continue; // a tower of the older city has one in every bay
                if (!drawn.SetEquals(real)) problems.Add($"{plan.Id}: {drawn.Except(real).Count()} windows that are not there, {real.Except(drawn).Count()} missing");
            }
            Assert.IsEmpty(problems, $"{problems.Count}:\n" + string.Join("\n", problems.Take(12)));
            Assert.Greater(seen, 1000);
            Assert.Greater(ends, 100, "walls that are not whole bays long");
        }

        // The coast's towns, the suburbs of the city as they were parcelled first and are now, and its districts with drawn and with
        // mapped streets.
        [TestCase("coast", 1, 7, 1, 100)]
        [TestCase("first suburbs", 96, 80, 0, 40)]
        [TestCase("suburbs", 96, 80, 0, 100)]
        [TestCase("centre", 72, 63, 0, 10)]
        [TestCase("mapped", 54, 44, 0, 20)]
        public void AFrontGarden_EndsAtThePavement(string where, int cx, int cz, int around, int least)
        {
            WorldLayout layout = where == "coast" ? WorldGenerator.Generate(Seed, 3, coast: true, hillside: true) : WorldGenerator.Generate(Seed, 3, where == "first suburbs" ? 2 : WorldGenerator.CurrentBasinParcelRevision);
            int houses = 0, gardens = 0, slabs = 0;
            var problems = new List<string>();
            for (int z = cz - around; z <= cz + around; z++)
                for (int x = cx - around; x <= cx + around; x++)
                {
                    ChunkContent chunk = layout.EnsureChunk(x, z);
                    if (chunk == null || !chunk.Blocks.Any(b => b.Kind == "city_semi")) continue;
                    var streets = layout.Roads.Where(r => r.Points.Any(p => Math.Abs(p.X - chunk.MinX - 256f) < 1200f && Math.Abs(p.Z - chunk.MinZ - 256f) < 1200f)).ToList();
                    for (int nz = z - 1; nz <= z + 1; nz++)
                        for (int nx = x - 1; nx <= x + 1; nx++)
                            if (layout.EnsureChunk(nx, nz) is ChunkContent near) streets.AddRange(near.Streets);
                    var paved = streets.Where(r => !r.Rail && !r.FootOnly).SelectMany(r => Enumerable.Range(1, r.Points.Count - 1).Select(i => new StreetSegment(r, r.Points[i - 1], r.Points[i]))).ToList();
                    foreach (PropPlacement b in chunk.Blocks)
                    {
                        if (b.Kind != "city_semi") continue;
                        houses++;
                        BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(b);
                        // Metres from the back of a pavement, or from the edge of a road without one, straight on from the front.
                        float Off(float out_, float aside = 0f)
                        {
                            Afterfall.Core.Vec3 p = BuildingPlans.CityOrigin(b, shape) + WorldGenerator.Rotate(new Afterfall.Core.Vec3(aside, 0f, shape.Depth * 0.5f + out_), b.Yaw);
                            return paved.Min(s => s.Edge(p.X, p.Z) - s.Pavement);
                        }
                        Assert.GreaterOrEqual(b.Garden, 0f);
                        foreach (float door in BuildingPlans.FrontOf(b).Doors)
                            for (int i = 0; FrontPaths.SlabAt(b.GardenAt(door), i, out float from, out float to); i++)
                            {
                                slabs++;
                                Assert.Greater(to, from);
                                // No corner of a slab lies on the pavement, that of a street alongside neither.
                                float over = Math.Min(Off(to, door - FrontPaths.Width * 0.5f), Off(to, door + FrontPaths.Width * 0.5f));
                                if (over < 0f) problems.Add($"{b.Position.X:0}, {b.Position.Z:0}: slab {i} at the door {door:0.0} lies {-over:0.00} m over the pavement");
                            }
                        if (b.Garden == 0f) continue;
                        gardens++;
                        float left = Off(b.Garden);
                        if (Math.Abs(left) > 0.1f) problems.Add($"{b.Position.X:0}, {b.Position.Z:0}: the path of {b.Garden:0.0} m ends {left:0.0} m from the pavement");
                    }
                }
            Assert.Greater(gardens, least, $"of {houses} houses");
            Assert.Greater(slabs, least, "there are paths");
            Assert.IsEmpty(problems, $"{problems.Count} of {gardens}:\n" + string.Join("\n", problems.Take(12)));
        }

        [Test]
        public void AFrontPath_HasNoSlabWhereNotOneFits()
        {
            static int Slabs(float path)
            {
                int n = 0;
                while (FrontPaths.SlabAt(path, n, out float from, out float to))
                {
                    Assert.Greater(to - from, 0.11f, "no sliver");
                    Assert.LessOrEqual(to, path - 0.35f + 1e-4f, "none over the pavement, nor where its paint runs out");
                    n++;
                }
                return n;
            }
            foreach (float path in new[] { 0f, 0.9f, 1.1f, 1.45f, 1.8f, 17f }) Assert.AreEqual(0, Slabs(path), $"{path} m");
            Assert.AreEqual(1, Slabs(1.9f));
            Assert.AreEqual(3, Slabs(2.95f));
            Assert.AreEqual(6, Slabs(4.55f));
        }

        [Test]
        public void TownLamps_LightTheTownsAndKeepTheirPlace()
        {
            WorldLayout layout = WorldGenerator.Generate(Seed, 3, coast: true, hillside: true), again = WorldGenerator.Generate(Seed, 3, coast: true, hillside: true);
            int x = WorldLayout.ChunkOf(952), z = WorldLayout.ChunkOf(3657);
            ChunkContent town = layout.EnsureChunk(x, z);
            again.EnsureChunk(x, z + 1); // the order in which chunks are made does not matter
            Assert.Greater(town.TownLamps.Count, 10, "the town's streets are dark");
            CollectionAssert.AreEqual(town.TownLamps, again.EnsureChunk(x, z).TownLamps);
            var others = town.StreetSides.Where(s => s.Detail == ChunkContent.Kerb.Lamp).Select(s => s.Point).ToList();
            for (int i = 0; i < town.TownLamps.Count; i++)
            {
                Afterfall.Core.Vec3 at = town.TownLamps[i].Point;
                for (int j = 0; j < i; j++) Assert.GreaterOrEqual(Afterfall.Core.Vec3.DistanceXZ(at, town.TownLamps[j].Point), 19f);
                foreach (Afterfall.Core.Vec3 other in others) Assert.GreaterOrEqual(Afterfall.Core.Vec3.DistanceXZ(at, other), 19f);
                foreach (PropPlacement b in town.Blocks)
                {
                    Afterfall.Core.Vec3 local = WorldGenerator.Rotate(at - b.Position, -b.Yaw);
                    Assert.IsFalse(Math.Abs(local.X) < b.Size.X * 0.5f && Math.Abs(local.Z) < b.Size.Z * 0.5f, $"a lamp stands inside {b.Kind} at {b.Position.X:0}, {b.Position.Z:0}");
                }
            }
            // The older basin has none: nobody has run its supply for years.
            Assert.IsEmpty(WorldGenerator.Generate(Seed, 3).EnsureChunk(78, 59).TownLamps);
        }
    }
}
