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
        public void TheRoomGraph_LinksTheApartmentsFromTheStreetToTheTopFlat()
        {
            BuildingPlan p = BuildingPlans.MillbrookApartments();
            RoomGraph g = BuildingPlanValidator.Graph(p);
            int hall0 = g.Rooms.FindIndex(r => r.Floor == 0 && r.Name == "Stair hall");
            int hall2 = g.Rooms.FindIndex(r => r.Floor == 2 && r.Name == "Stair hall");
            int bath3 = g.Rooms.FindIndex(r => r.Name == "Flat 3 · bathroom");
            Assert.IsTrue(g.Links[g.Outside].Any(l => l.To == hall0 && l.Via == "door"), "the front door opens into the stair hall");
            Assert.IsTrue(g.Links[hall0].Any(l => l.Via == "stairs"), "the stairs rise from the hall");
            HashSet<int> reach = g.Reachable(g.Outside);
            Assert.IsTrue(reach.Contains(hall2) && reach.Contains(bath3), "the top flat's bathroom can be reached");
            Assert.IsEmpty(BuildingPlanValidator.Check(p));
            Assert.IsFalse(g.Links.Any(ls => ls.Any(l => l.Via == "open")), "every room of the apartments is walled: no open-plan links");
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
            Assert.IsTrue(problems.Any(x => x.Contains("Flat 2 · bathroom") && x.Contains("cannot be reached")), string.Join("\n", problems));
            Assert.IsTrue(problems.Any(x => x.Contains("sofa") && x.Contains("blocks a doorway")), string.Join("\n", problems));
            Assert.IsTrue(problems.Any(x => x.Contains("door:flat2_bath") && x.Contains("not in a doorway")), string.Join("\n", problems));
        }
    }
}
