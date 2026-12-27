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

            // The check sees one that hangs across the way.
            BuildingPlan flat = BuildingPlans.MillbrookApartments();
            PlanWall wall = flat.Walls.First(w => !w.Exterior && !w.AlongX && w.Openings.Any(o => o.Kind == PlanOpeningKind.Door));
            BuildingPlanValidator.OpeningCentre(wall, wall.Openings.First(o => o.Kind == PlanOpeningKind.Door), out float doorX, out float doorZ);
            flat.Decor.Add(new PlanDecor { Floor = wall.Floor, Kind = "picture", X = doorX + wall.Thickness * 0.5f + BuildingPlans.PictureBack, Z = doorZ, Yaw = 90f });
            Assert.That(BuildingPlanValidator.Check(flat), Has.Some.Contains("hangs in an opening"));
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
