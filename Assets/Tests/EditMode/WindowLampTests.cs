using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>A window that is lit from the end of the street has a lamp burning in its room, and a dark one has none: at every hour, in every kind of building.</summary>
    public sealed class WindowLampTests
    {
        private static string Shader(string name) => File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", name + ".hlsl"));

        // The share of homes with a lamp lit at some hours (CityLights), and the hours at which the shops shut.
        private static readonly (float Hour, float Homes)[] Night = { (0f, 0.16f), (3f, 0.06f), (6.5f, 0.24f), (17.5f, 0.38f), (19.5f, 0.46f), (20.1f, 0.445f), (20.3f, 0.44f), (22f, 0.4f), (22.5f, 0.33f), (22.7f, 0.31f), (23.2f, 0.24f), (23.8f, 0.177f) };

        private static readonly int[] Styles = { 0, 0x2b1f7, 0x1c0de5, 0x5a5a5a5, 0x7fffffff, 1234567890 };

        private static int SideOf(PlanWindow w) => w.Wall.AlongX ? (w.OutZ > 0f ? 0 : 2) : (w.OutX > 0f ? 1 : 3);

        private static PlanRoom RoomOf(PlanWindow w) => w.Plan.RoomAt(w.Floor, w.X - w.OutX * 0.46f, w.Z - w.OutZ * 0.46f);

        // Every kind of building of the coast, some of each: the streets of four quarters and the towers.
        private static List<PropPlacement> Houses()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, coast: true, hillside: true);
            var all = new List<PropPlacement>();
            for (int x = 1; x <= 4; x++)
                for (int z = 6; z <= 14; z += 2) all.AddRange(layout.EnsureChunk(x, z).Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));
            all.AddRange(FacadesTests.Blocks(true));
            // No street of the coast has flats over a shop or a café that are nothing else.
            all.AddRange(all.Where(b => b.Kind == "city_midrise").Take(24).Select(b => new PropPlacement { Kind = b.Kind, Position = b.Position, Yaw = b.Yaw, Size = b.Size, Variant = b.Variant & 7 | 8, InteriorRevision = b.InteriorRevision, MetreKey = b.MetreKey }).ToList());
            return all.GroupBy(b => (b.Kind, b.Variant >> 4, BuildingPlans.FrontOf(b).Trade)).SelectMany(g => g.OrderBy(b => FacadeDice.Hash((int)b.Position.X, (int)b.Position.Z, 3)).Take(14)).ToList();
        }

        [Test]
        public void EveryPaintedWindow_IsLitWhileALampBurnsInItsRoom()
        {
            var problems = new List<string>();
            var kinds = new Dictionary<string, int>();
            var trades = new HashSet<GroundTrade>();
            int lit = 0, dark = 0, moved = 0, windows = 0, shop = 0, lampless = 0;
            foreach (PropPlacement b in Houses())
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(b);
                WallWindows drawn = BuildingPlans.WindowsOf(b);
                StreetFront front = BuildingPlans.FrontOf(b), real = BuildingPlans.FrontOf(plan);
                bool office = WindowLamps.Office(b.Kind, (Programme)(b.Variant >> 4));
                Assert.AreEqual(office, WindowLamps.Office(plan), plan.Id);
                for (int floor = 0; floor < plan.Floors; floor++)
                {
                    List<RoomLamp> hung = RoomLight.Lamps(plan, floor);
                    foreach (PlanWindow w in PlanWindows.On(plan, floor))
                    {
                        if (plan.Facade == BuildingPlans.Sheeting || !WallWindows.Paints(w.Opening)) continue;
                        int side = SideOf(w), bay = WallWindows.BayAt(w.Wall.AlongX ? plan.Width : plan.Depth, w.Wall.AlongX ? w.X : w.Z);
                        // The shop's own glass shows its lamps by its hours (Shopfront).
                        if (side == 0 && floor == 0 && real.Behind(w.X))
                        {
                            shop++;
                            if (!WindowLamps.InShop(real, RoomOf(w))) problems.Add(w.Key + " is behind the glass of a shop and in another room");
                            continue;
                        }
                        windows++;
                        kinds.TryGetValue(b.Kind + (office ? " office" : ""), out int n);
                        kinds[b.Kind + (office ? " office" : "")] = n + 1;
                        PlanRoom room = RoomOf(w);
                        bool lamps = hung.Any(l => l.Room == room);
                        if (!lamps) lampless++;
                        foreach (int style in Styles)
                        {
                            // From the street, on the shell and before the real window: the same bay of the dice.
                            int far = WindowLamps.Of(drawn, front, style, office, shape.Width, shape.Depth, side, floor, bay);
                            int near = WindowLamps.Of(plan, style, side, floor, w.Wall.AlongX ? w.X : w.Z), natural = WindowLamps.Natural(style, office, shape.Width, shape.Depth, side, bay);
                            if (far != near) problems.Add($"{w.Key}: in bay {far} from afar and {near} nearby");
                            // Which hand of its two bays it is on decides where the walls of the painted room are.
                            if (((far - natural) & 1) != 0) problems.Add($"{w.Key}: painted in the other half of a room, {far} for {natural}");
                            if (far != natural) moved++;
                            foreach ((float hour, float homes) in Night)
                            {
                                float burns = WindowLamps.Burning(plan, floor == 0 ? real : null, style, room, homes, hour, out _);
                                bool burning = lamps && burns > WindowLamps.AfterHours, seen = WindowLamps.Seen(far, floor, homes, hour) >= 1f;
                                if (burning) lit++;
                                else dark++;
                                if (burning != seen) problems.Add($"{w.Key} ({room.Name}, {plan.Use}): {(seen ? "lit" : "dark")} from the street and {(burning ? "lit" : "dark")} inside at {hour:0.0}, style {style}");
                            }
                        }
                    }
                }
                trades.Add(front.Trade);
            }
            Assert.IsEmpty(problems, $"{problems.Count}:\n" + string.Join("\n", problems.Take(12)));
            TestContext.WriteLine($"{windows} windows ({string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value))}), {shop} of shops, {lampless} of rooms without a lamp, {moved / (float)(windows * Styles.Length):p0} painted elsewhere, {lit / (float)(lit + dark):p0} lit");
            foreach (string kind in new[] { "city_terrace", "city_semi", "city_midrise", "city_midrise office", "city_tower office" }) Assert.Greater(kinds.TryGetValue(kind, out int seenOf) ? seenOf : 0, 200, kind);
            foreach (GroundTrade t in new[] { GroundTrade.None, GroundTrade.Shop, GroundTrade.Pub, GroundTrade.Cafe, GroundTrade.Market, GroundTrade.Lobby, GroundTrade.Public }) Assert.Contains(t, trades.ToList());
            Assert.Greater(moved, 1000, "rooms with windows in several bays are what this is for");
        }

        [Test]
        public void AsManyWindowsAreLit_AsTheHourSays()
        {
            int homes = 0, homesLit = 0, offices = 0, officesLit = 0;
            foreach (PropPlacement b in Houses())
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                bool office = WindowLamps.Office(plan);
                if (plan.Facade == BuildingPlans.Sheeting) continue;
                foreach (int style in Styles)
                    for (int floor = 1; floor < plan.Floors; floor++)
                        foreach (PlanWindow w in PlanWindows.On(plan, floor).Where(w => WallWindows.Paints(w.Opening)))
                        {
                            bool lit = WindowLamps.Seen(WindowLamps.Of(plan, style + (int)b.Position.X * 1024, SideOf(w), floor, w.Wall.AlongX ? w.X : w.Z), floor, 0.46f, 19.5f) > 0f;
                            if (office) offices++;
                            else homes++;
                            if (!lit) continue;
                            if (office) officesLit++;
                            else homesLit++;
                        }
            }
            Assert.AreEqual(0.46f, homesLit / (float)homes, 0.05f, "homes");
            Assert.AreEqual(0.46f / WindowLamps.OfficeThrow, officesLit / (float)offices, 0.06f, "offices");
        }

        // Its two bays are lit together, and no other room's: the wall paints as much of it anew as it takes, and no window twice.
        [Test]
        public void TheWindowsPaintedOverTheWall_AreThoseWithAnotherLamp()
        {
            int over = 0;
            foreach (PropPlacement b in Houses())
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                WallWindows windows = BuildingPlans.WindowsOf(b);
                StreetFront front = BuildingPlans.FrontOf(b);
                bool office = WindowLamps.Office(plan);
                ulong shop = 0UL;
                for (int bay = 0; bay < WallWindows.Bays(plan.Width); bay++)
                    if (front.Behind(WallWindows.Middle(plan.Width, bay))) shop |= 1UL << bay;
                var painted = new HashSet<(int, int, int)>();
                // The outside of a house of which one storey is built, below it and above.
                foreach ((float y0, float y1) in new[] { (-0.75f, plan.FloorY(1) - plan.SlabThickness), (plan.FloorY(1) - plan.SlabThickness, plan.TotalHeight) })
                    foreach (MovedWindow m in windows.MovedBetween(plan.Width, plan.Depth, y0, y1, shop))
                    {
                        Assert.IsTrue(m.Bottom > y0 && m.Top < y1, $"{plan.Id}: a window past the end of its wall, {m.Bottom} to {m.Top}");
                        Assert.IsTrue(painted.Add((m.Side, m.Floor, m.Bay)), plan.Id + ": twice");
                        PlanWindow real = PlanWindows.On(plan, m.Floor).Single(w => SideOf(w) == m.Side && Math.Abs((w.Wall.AlongX ? w.X : w.Z) - m.Middle) < 0.05f);
                        Assert.AreEqual(plan.FloorY(m.Floor) + real.Opening.Bottom, m.Bottom, 0.02f);
                        Assert.AreEqual(plan.FloorY(m.Floor) + real.Opening.Top, m.Top, 0.02f);
                        over++;
                    }
                for (int floor = 0; floor < plan.Floors; floor++)
                    foreach (PlanWindow w in PlanWindows.On(plan, floor).Where(w => plan.Facade != BuildingPlans.Sheeting && WallWindows.Paints(w.Opening)))
                    {
                        int side = SideOf(w), bay = WallWindows.BayAt(w.Wall.AlongX ? plan.Width : plan.Depth, w.Wall.AlongX ? w.X : w.Z);
                        if (side == 0 && floor == 0 && front.Behind(w.X)) continue;
                        bool elsewhere = WindowLamps.Of(windows, front, 77, office, plan.Width, plan.Depth, side, floor, bay) != WindowLamps.Natural(77, office, plan.Width, plan.Depth, side, bay);
                        Assert.AreEqual(elsewhere, painted.Contains((side, floor, bay)), w.Key);
                    }
            }
            Assert.Greater(over, 300);
        }

        [Test]
        public void ThePanesOfAStreetDoor_AreLitWithTheHallBehindThem()
        {
            int doors = 0, lit = 0;
            foreach (PropPlacement b in Houses())
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                StreetFront front = BuildingPlans.FrontOf(b);
                List<RoomLamp> hung = RoomLight.Lamps(plan, 0);
                foreach (float x in front.Doors)
                {
                    PlanRoom hall = plan.RoomAt(0, x, plan.Depth * 0.5f - 0.61f);
                    Assert.IsNotNull(hall, $"{plan.Id}: nothing behind the door at {x}");
                    foreach (int style in Styles)
                        foreach ((float hour, float homes) in Night)
                        {
                            float seen = WindowLamps.Seen(WindowLamps.OfDoor(BuildingPlans.WindowsOf(b), front, style, WindowLamps.Office(plan), plan.Width, plan.Depth, x), 0, homes, hour);
                            bool burning = hung.Any(l => l.Room == hall) && WindowLamps.Burning(plan, front, style, hall, homes, hour, out _) > WindowLamps.AfterHours;
                            Assert.AreEqual(burning, seen >= 1f, $"{plan.Id}: {hall.Name} at {hour:0.0}");
                            if (burning) lit++;
                        }
                    doors++;
                }
            }
            Assert.Greater(doors, 60);
            Assert.Greater(lit, 100);
        }

        [Test]
        public void BehindPlainGlass_NoLampIsSeenToBurn()
        {
            int rooms = 0;
            foreach (PropPlacement b in Houses().Where(b => BuildingPlans.WindowsOf(b).Laid.Count > 0))
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                foreach (PlanWindow w in Enumerable.Range(0, plan.Floors).SelectMany(f => PlanWindows.On(plan, f)))
                {
                    if (plan.Facade != BuildingPlans.Sheeting && WallWindows.Paints(w.Opening)) continue;
                    Assert.AreEqual(0f, WindowLamps.Burning(plan, w.Floor == 0 ? BuildingPlans.FrontOf(plan) : null, 5, RoomOf(w), 1f, 21f, out _), w.Key);
                    rooms++;
                }
            }
            Assert.Greater(rooms, 40);
        }

        // Two numbers beside those of the cloth say what else lies on a wall.
        [Test]
        public void TheShaderKnowsTheGlassThatIsLaidOntoTheWalls()
        {
            string facade = Shader("AfterfallFacade"), code = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "Presentation", "World", "Facades.cs"));
            Assert.Less(Enum.GetValues(typeof(WindowCloth)).Cast<WindowCloth>().Max(c => (int)c), 8);
            StringAssert.Contains("DoorCode = 9f / 255f;", code);
            StringAssert.Contains("bool door = i.mode == 3 && code == 9u;", facade);
            StringAssert.Contains("LaidGlass = new Color(1f, 1f, 1f, 10f / 255f);", code);
            StringAssert.Contains("if (i.mode == 3 && code == 10u)", facade);
        }

        // The rule is written down twice, for the walls' shader and for the rooms.
        [Test]
        public void TheShaderAndTheRooms_ThrowTheSameDice()
        {
            string mains = Shader("AfterfallMains"), facade = Shader("AfterfallFacade");
            string N(float v) => v.ToString("0.0##", CultureInfo.InvariantCulture);
            StringAssert.Contains($"#define AF_OFFICE_BAYS {WindowLamps.Offices}\n", mains);
            StringAssert.Contains($"#define AF_SET_BAYS {WindowLamps.Set}\n", mains);
            Assert.AreEqual(16, WindowLamps.Group);
            StringAssert.Contains("int pair = cell.x >> 1;", mains);
            StringAssert.Contains("float4 r = AfterfallCityRandom(pair, cell.y, 5);", mains);
            StringAssert.Contains($"float on = office ? AfterfallCityRandom(cell.x >> 4, cell.y, 9).x * {N(WindowLamps.OfficeThrow)} : r.x;", mains);
            StringAssert.Contains("half lamp = _AfterfallCity.w > on ? power : 0.0h;", mains);
            StringAssert.Contains("uint kind = (uint)(cell.x - AF_SET_BAYS) >> 4, tone = kind >> 2;", mains);
            StringAssert.Contains("return AfterfallShopLit(kind & 3u) * power;", mains);
            StringAssert.Contains($"return hours == 0u ? 0.0h : hours == 2u ? 1.0h : _AfterfallCity.y > 12.0 && _AfterfallCity.y < (hours == 1u ? {N(WindowLamps.LateShut)} : {N(WindowLamps.Shut)}) ? 1.0h : {N(WindowLamps.AfterHoursSeen)}h;", mains);
            StringAssert.Contains("AfterfallShopLit(hours)", facade);

            // The homes end before the offices, and those before the lamps no dice decide; a storey of an office is one throw on all sides.
            foreach (PropPlacement b in Houses())
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                bool office = WindowLamps.Office(plan);
                for (int number = 0; number < 32; number++)
                {
                    int[] bays = Enumerable.Range(0, 4).SelectMany(side => new[] { 0, WallWindows.Bays((side & 1) == 0 ? plan.Width : plan.Depth) - 1 }.Select(bay => WindowLamps.Natural(number << 10, office, plan.Width, plan.Depth, side, bay))).ToArray();
                    if (office) Assert.AreEqual(1, bays.Select(x => x / WindowLamps.Group).Distinct().Count(), plan.Id);
                    Assert.GreaterOrEqual(bays.Min(), office ? WindowLamps.Offices : 0);
                    Assert.Less(bays.Max(), office ? WindowLamps.Set : WindowLamps.Offices - 8);
                }
            }
        }
    }
}
