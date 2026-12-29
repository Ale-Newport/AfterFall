using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Generated interiors pass the architectural checks: reachable rooms, clear doorways, furnished rooms that fit.</summary>
    public sealed class InteriorTests
    {
        private const int Seed = 20261107;

        /// <summary>Every kind of building the generator makes: the valley's apartments and a stretch of the basin's city.</summary>
        private static List<BuildingPlan> AllKinds()
        {
            var plans = new List<BuildingPlan>
            {
                BuildingPlans.MillbrookApartments(),
                BuildingPlans.Get(BuildingPlans.AshfordApartmentsId),
                BuildingPlans.Get(BuildingPlans.EastgateApartmentsId)
            };
            // A supermarket and blocks of flats of every height the generator makes.
            plans.Add(BuildingPlans.Get(BuildingPlans.CityPlanId(BuildingPlans.SupermarketKind, "test", "Test Supermarket", 1)));
            for (int floors = 3; floors <= 6; floors++)
                plans.Add(BuildingPlans.Get(BuildingPlans.CityPlanId(BuildingPlans.FlatsKind, "test" + floors, "Test Flats " + floors, floors)));
            WorldLayout l = WorldGenerator.Generate(Seed, 3);
            var ids = new HashSet<string>();
            foreach ((int x, int z) in new[] { (78, 59), (77, 59), (65, 66), (100, 58), (60, 58), (80, 60), (90, 58), (72, 57) })
            {
                ChunkContent c = l.EnsureChunk(x, z);
                foreach (PlacedPlan pp in c.Plans)
                    if (ids.Add(pp.Plan.Id)) plans.Add(pp.Plan);
                foreach (PropPlacement b in c.Blocks)
                {
                    PlacedPlan pp = BuildingPlans.PlaceCityBlock(b);
                    if (pp != null && ids.Add(pp.Plan.Id)) plans.Add(pp.Plan);
                }
            }
            foreach ((Afterfall.Core.Vec3 centre, string _) in ((BasinWorld)l.Chunks).Stations.Take(3))
            {
                ChunkContent c = l.EnsureChunk(WorldLayout.ChunkOf(centre.X), WorldLayout.ChunkOf(centre.Z));
                foreach (PlacedPlan pp in c.Plans)
                    if (ids.Add(pp.Plan.Id)) plans.Add(pp.Plan);
            }
            return plans;
        }

        [Test]
        public void EveryGeneratedBuilding_PassesTheArchitecturalChecks()
        {
            List<BuildingPlan> plans = AllKinds();
            Assert.Greater(plans.Count, 100);
            var problems = new List<string>();
            var kinds = new HashSet<string>();
            int rooms = 0;
            foreach (BuildingPlan p in plans)
            {
                kinds.Add(p.Id.Split('|')[0]);
                if (p.Id.StartsWith("cb|", StringComparison.Ordinal)) kinds.Add(p.Id.Split('|')[1]);
                rooms += p.Rooms.Count;
                problems.AddRange(BuildingPlanValidator.Check(p));
            }
            TestContext.WriteLine($"{plans.Count} buildings of {kinds.Count} kinds ({string.Join(", ", kinds)}), {rooms} rooms, {problems.Count} problems");
            foreach (var g in problems.GroupBy(x => x.Substring(x.IndexOf(':') + 1).Trim().Split(' ').Skip(1).FirstOrDefault() ?? "").Take(20))
                TestContext.WriteLine(g.First());
            Assert.IsEmpty(problems, string.Join("\n", problems.Take(40)));
        }

        [Test]
        public void ThePictures_HangOnAWallAndNotInADoorway()
        {
            WorldLayout coast = WorldGenerator.Generate(Seed, 3, coast: true, hillside: true);
            var problems = new List<string>();
            int hung = 0, taken = 0;
            foreach ((float x, float z) in new[] { (1360f, 6970f), (1870f, 6970f), (952f, 3657f) })
                foreach (PropPlacement b in coast.EnsureChunk(WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z)).Blocks)
                {
                    if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                    BuildingPlan p = BuildingPlans.PlaceCityBlock(b).Plan;
                    hung += p.Decor.Count(d => d.Kind == "picture");
                    taken += p.Decor.Count(d => d.Kind == PlanDecor.Nothing);
                    problems.AddRange(BuildingPlanValidator.Check(p));
                }
            TestContext.WriteLine($"{hung} pictures, {taken} taken down from openings");
            Assert.IsEmpty(problems, string.Join("\n", problems.Take(40)));
            // The entries stay: saves name the furniture taken out of a building by its place in the list.
            Assert.Greater(taken, 0);
            Assert.Greater(hung, taken * 3);

            // The check sees one that hangs across the way, and one that hangs over another.
            BuildingPlan flat = BuildingPlans.MillbrookApartments();
            PlanWall wall = flat.Walls.First(w => !w.Exterior && !w.AlongX && w.Openings.Any(o => o.Kind == PlanOpeningKind.Door));
            BuildingPlanValidator.OpeningCentre(wall, wall.Openings.First(o => o.Kind == PlanOpeningKind.Door), out float doorX, out float doorZ);
            flat.Decor.Add(new PlanDecor { Floor = wall.Floor, Kind = "picture", X = doorX + 0.1f, Z = doorZ, Yaw = 90f });
            Assert.That(BuildingPlanValidator.Check(flat), Has.Some.Contains("hangs on no wall"), "it floats before the wall");
            WallSpace.Against(flat, flat.Decor[flat.Decor.Count - 1]);
            Assert.That(BuildingPlanValidator.Check(flat), Has.None.Contains("hangs on no wall"));
            Assert.That(BuildingPlanValidator.Check(flat), Has.Some.Contains("hangs over a doorway"));
            PlanDecor across = flat.Decor[flat.Decor.Count - 1];
            across.Z = Math.Min(wall.Z0, wall.Z1) + 0.6f;
            flat.Decor.Add(new PlanDecor { Floor = wall.Floor, Kind = "picture", X = across.X, Z = across.Z + 0.5f, Yaw = 90f });
            Assert.That(BuildingPlanValidator.Check(flat), Has.Some.Contains("hangs over a picture"));
        }

        /// <summary>
        /// In every room of every kind of building, old and new: no picture, print, mirror, hood, cupboard or board over another, over a door or
        /// a window, or behind a wardrobe, a lamp or a flight of stairs.
        /// </summary>
        [Test]
        public void NothingHangsOverAnythingElse_InAnyRoomOfAnyBuilding()
        {
            List<BuildingPlan> plans = AllKinds();
            int older = plans.Count;
            var ids = new HashSet<string>(plans.Select(p => p.Id));
            void Add(WorldLayout l, int cx, int cz)
            {
                foreach (PropPlacement b in l.EnsureChunk(cx, cz).Blocks)
                {
                    PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                    if (placed != null && ids.Add(placed.Plan.Id)) plans.Add(placed.Plan);
                }
            }
            // The city as the first games in it have it.
            Add(WorldGenerator.Generate(Seed, 3, 2), 78, 59);
            foreach (bool hillside in new[] { false, true })
            {
                WorldLayout coast = WorldGenerator.Generate(Seed, 3, WorldGenerator.CurrentBasinParcelRevision, coast: true, northbridge: hillside, hillside: hillside);
                foreach ((float x, float z) in new[] { (1360f, 6970f), (1870f, 6970f), (952f, 3657f), (802f, 6461f) }) Add(coast, WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z));
            }
            var clashes = new List<string>();
            var hung = new Dictionary<string, int>();
            foreach (BuildingPlan p in plans)
            {
                clashes.AddRange(WallSpace.Clashes(p).Select(c => p.Id + ": " + c));
                for (int floor = 0; floor < p.Floors; floor++)
                {
                    List<WallPatch> all = WallSpace.Standing(p, floor);
                    WallSpace.Prints(p, floor, all);
                    foreach (WallPatch patch in all.Where(o => o.Hangs)) hung[patch.What] = hung.TryGetValue(patch.What, out int n) ? n + 1 : 1;
                }
            }
            TestContext.WriteLine($"{older} buildings of every kind and {plans.Count - older} in the city and by the coast: {string.Join(", ", hung.OrderByDescending(h => h.Value).Select(h => h.Value + " " + h.Key))}");
            Assert.IsEmpty(clashes, string.Join("\n", clashes.Take(40)));
            foreach (string what in new[] { "prints over a bed_double", "prints over a sofa", "mirror over a loot_sink", "hood over a stove", "towelrail over a toilet", "cupboard over a loot_cabinet", "cupboard over a kitchen", "a coat_rack" })
                Assert.IsTrue(hung.ContainsKey(what), what);
        }

        [Test]
        public void WhatHangsOverAPieceOfFurniture_YieldsToADoorAndAWardrobe()
        {
            // One wall of 6 m with a sofa's back to it.
            BuildingPlan Room()
            {
                var p = new BuildingPlan { Id = "test|5c", Width = 6f, Depth = 4f, Floors = 1 };
                p.Walls.Add(new PlanWall { X0 = -3f, X1 = 3f, Z0 = -2f, Z1 = -2f });
                p.Decor.Add(new PlanDecor { Kind = "sofa", Z = -1.4f });
                return p;
            }
            WallFitting Over(BuildingPlan p) => WallSpace.Over(p, "sofa", "", 0, 0f, -1.4f, 0f, WallSpace.Standing(p, 0), out _, out _);

            Assert.AreEqual(WallFitting.Prints, Over(Room()));
            BuildingPlan door = Room();
            door.Walls[0].Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Door, Center = 4.7f, Width = 1.6f, Top = 2.3f });
            Assert.AreEqual(WallFitting.None, Over(door), "a doorway beside the sofa");
            BuildingPlan robe = Room();
            robe.Fixtures.Add(new PlanFixture { DefId = "loot_wardrobe", X = 1.4f, Z = -1.6f });
            Assert.AreEqual(WallFitting.None, Over(robe), "a wardrobe that reaches over them");
            robe.Fixtures[0].DefId = "loot_drawers";
            Assert.AreEqual(WallFitting.Prints, Over(robe), "drawers stand below them");
            robe.Fixtures[0].DefId = "loot_wardrobe";
            robe.Fixtures[0].Z = 1.6f;
            Assert.AreEqual(WallFitting.Prints, Over(robe), "a wardrobe across the room");
        }

        [Test]
        public void TheRoomGraph_LinksTheApartmentsFromTheStreetToTheTopFlat()
        {
            BuildingPlan p = BuildingPlans.MillbrookApartments();
            RoomGraph g = BuildingPlanValidator.Graph(p);
            int hall0 = g.Rooms.FindIndex(r => r.Floor == 0 && r.Name == "Stair hall");
            int hall2 = g.Rooms.FindIndex(r => r.Floor == 2 && r.Name == "Stair hall");
            int bath3 = g.Rooms.FindIndex(r => r.Name == "Apt. 3 · bathroom");
            Assert.IsTrue(g.Links[g.Outside].Any(l => l.To == hall0 && l.Via == "door"), "the front door opens into the stair hall");
            Assert.IsTrue(g.Links[hall0].Any(l => l.Via == "stairs"), "the stairs rise from the hall");
            HashSet<int> reach = g.Reachable(g.Outside);
            Assert.IsTrue(reach.Contains(hall2) && reach.Contains(bath3), "the top flat's bathroom can be reached");
            Assert.IsEmpty(BuildingPlanValidator.Check(p));
            Assert.IsFalse(g.Links.Any(ls => ls.Any(l => l.Via == "open")), "every room of the apartments is walled: no open-plan links");
        }

        // Seen from the street a flight of stairs cut across the panes, and in the hall its treads ran through the sill.
        [Test]
        public void AFlightOfStairs_LeavesOutTheWindowItWouldRunAcross_AndNoOther()
        {
            int flights = 0, left = 0;
            var problems = new List<string>();
            BuildingPlan last = null;
            foreach (PropPlacement b in FacadesTests.Blocks(true))
            {
                BuildingPlan p = BuildingPlans.PlaceCityBlock(b).Plan;
                if (!p.Hillside || p.Facade == BuildingPlans.Sheeting) continue;
                foreach (PlanWall w in p.Walls.Where(w => w.Exterior && !w.AlongX))
                {
                    if (!p.Stairs.Any(s => s.FromFloor == w.Floor && Math.Abs((w.X0 > 0f ? Math.Max(s.X0, s.X1) : Math.Min(s.X0, s.X1)) - w.X0) < 0.5f)) continue;
                    flights++;
                    float start = Math.Min(w.Z0, w.Z1);
                    var bare = new List<float>();
                    for (int bay = 0; bay < WallWindows.Bays(p.Depth); bay++)
                    {
                        float at = WallWindows.Middle(p.Depth, bay);
                        bool window = w.Openings.Any(o => o.Kind == PlanOpeningKind.Window && Math.Abs(start + o.Center - at) < 0.05f), across = BuildingPlans.StairAcross(p, w.Floor, Math.Sign(w.X0), at, 1.6f, 0.9f, 2.3f);
                        if (window && across) problems.Add($"{p.Id}: stairs across the window at {at:0.0} on floor {w.Floor}");
                        if (across) bare.Add(at);
                    }
                    if (bare.Count > 2) problems.Add($"{p.Id}: one flight takes {bare.Count} windows on floor {w.Floor}");
                    left += bare.Count;
                    if (bare.Count > 0) last = p;
                }
            }
            TestContext.WriteLine($"{flights} flights along a side wall, {left} bays behind them");
            Assert.IsEmpty(problems, string.Join("\n", problems.Take(12)));
            Assert.Greater(left, 10);

            // The check sees one that is put back. The same plan of an older city keeps its windows: they have states in saves.
            Assert.IsEmpty(BuildingPlanValidator.Check(last));
            PlanStair flight = last.Stairs.First(s => last.Walls.Any(w => w.Exterior && !w.AlongX && w.Floor == s.FromFloor && Math.Abs((w.X0 > 0f ? Math.Max(s.X0, s.X1) : Math.Min(s.X0, s.X1)) - w.X0) < 0.5f));
            PlanWall wall = last.Walls.First(w => w.Exterior && !w.AlongX && w.Floor == flight.FromFloor && Math.Abs((w.X0 > 0f ? Math.Max(flight.X0, flight.X1) : Math.Min(flight.X0, flight.X1)) - w.X0) < 0.5f);
            wall.Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Window, Center = (flight.ZStart + flight.ZEnd) * 0.5f - Math.Min(wall.Z0, wall.Z1), Width = 1.6f, Bottom = 0.9f, Top = 2.3f });
            Assert.That(BuildingPlanValidator.Check(last), Has.Some.Contains("runs across a window"));
        }

        [Test]
        public void TheValidator_CatchesABlockedDoorAndAnUnreachableRoom()
        {
            BuildingPlan p = BuildingPlans.MillbrookApartments();
            // Brick up the bathroom's doorway on the first floor, and stand a sofa in the entrance.
            foreach (PlanWall w in p.Walls.Where(w => w.Floor == 1 && !w.Exterior && !w.AlongX && Math.Abs(w.X0 - 4.5f) < 0.01f))
                w.Openings.Clear();
            p.Decor.Add(new PlanDecor { Floor = 0, Kind = "sofa", X = -3f, Z = 5.4f });
            List<string> problems = BuildingPlanValidator.Check(p);
            Assert.IsTrue(problems.Any(x => x.Contains("Apt. 2 · bathroom") && x.Contains("cannot be reached")), string.Join("\n", problems));
            Assert.IsTrue(problems.Any(x => x.Contains("sofa") && x.Contains("blocks a doorway")), string.Join("\n", problems));
            Assert.IsTrue(problems.Any(x => x.Contains("door:flat2_bath") && x.Contains("not in a doorway")), string.Join("\n", problems));
        }
    }
}
