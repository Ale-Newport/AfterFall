using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The public ground floors of hotels and office towers, and the wide windows behind shopfronts.</summary>
    public class LobbyTests
    {
        private static IEnumerable<BuildingPlan> CityFronts()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, WorldGenerator.CurrentBasinParcelRevision, coast: true, northbridge: true, hillside: true);
            var seen = new HashSet<string>();
            for (int cx = WorldLayout.ChunkOf(1360) - 2; cx <= WorldLayout.ChunkOf(1360) + 2; cx++)
                for (int cz = WorldLayout.ChunkOf(6970) - 2; cz <= WorldLayout.ChunkOf(6970) + 2; cz++)
                    foreach (PropPlacement b in layout.EnsureChunk(cx, cz).Blocks)
                        if (BuildingPlans.IsCityBlock(b.Kind) && BuildingPlans.FrontOf(b).TallFront && seen.Add(b.Kind + b.Variant + b.Size.X + b.Size.Z)) yield return BuildingPlans.Get(BuildingPlans.CityBlockPlanId(b));
        }

        [Test]
        public void EveryLobbyIsFurnished_AndSomethingIsInItsDesks()
        {
            int lobbies = 0, desks = 0;
            var problems = new List<string>();
            foreach (BuildingPlan p in CityFronts())
            {
                PlanRoom lobby = p.Rooms.FirstOrDefault(r => r.Floor == 0 && r.Name == "Lobby");
                if (lobby == null) continue;
                lobbies++;
                string at = $"{p.Id} ({lobby.X1 - lobby.X0:0.0} by {lobby.Z1 - lobby.Z0:0.0} m)";
                problems.AddRange(BuildingPlanValidator.Check(p).Select(e => at + ": " + e));
                problems.AddRange(RoomInspection.Check(p, lobby).Select(e => at + ": " + e));
                List<PlanDecor> pieces = p.Decor.Where(d => d.Floor == 0 && d.X > lobby.X0 && d.X < lobby.X1).ToList();
                bool desk = pieces.Any(d => d.Kind == "reception");
                if (desk)
                {
                    desks++;
                    if (!p.Fixtures.Any(f => f.Key.EndsWith(":f0:lounge:drawers", System.StringComparison.Ordinal) && f.LootTable == "office")) problems.Add(at + ": nothing to search behind the desk");
                }
                float area = (lobby.X1 - lobby.X0) * (lobby.Z1 - lobby.Z0);
                int solid = pieces.Count(d => d.TryBody(out _));
                if (solid < area / 24f) problems.Add($"{at}: {solid} pieces in {area:0} square metres");
                if (!pieces.Any(d => d.Kind == "directory")) problems.Add(at + ": no board");
            }
            Assert.That(lobbies, Is.GreaterThan(4));
            Assert.That(desks, Is.GreaterThan(lobbies / 2));
            Assert.IsEmpty(problems, string.Join("\n", problems.Take(20)));
        }

        [Test]
        public void WhatALobbyGained_ComesLastInThePlan()
        {
            // Furniture is saved by its number in the plan: the upper floors' pieces keep theirs.
            foreach (BuildingPlan p in CityFronts().Where(p => p.Rooms.Any(r => r.Floor == 0 && r.Name == "Lobby")).Take(6))
            {
                int first = p.Decor.FindIndex(d => d.Kind == "reception" || d.Kind == "directory" || d.Kind == "pillar");
                Assert.That(first, Is.GreaterThan(0));
                Assert.That(p.Decor.Skip(first).All(d => d.Floor == 0), Is.True, p.Id);
                Assert.That(p.Decor.Take(first).Max(d => d.Floor), Is.EqualTo(p.Floors - 1).Or.GreaterThan(0), p.Id);
            }
        }

        [Test]
        public void AShopfrontsWindowsAreAsWideInsideAsFromTheStreet()
        {
            int wide = 0, narrow = 0;
            foreach (BuildingPlan p in CityFronts())
            {
                StreetFront front = BuildingPlans.FrontOf(p);
                foreach (float bay in front.Bays.Where(b => b > front.From && b < front.To))
                    if (front.Wide.Any(x => System.Math.Abs(x - bay) < 0.1f)) wide++;
                    else narrow++;
                Assert.IsEmpty(BuildingPlanValidator.Check(p), p.Id);
            }
            Assert.That(wide, Is.GreaterThan(20));
            Assert.That(narrow, Is.LessThan(wide / 5), "bays whose window stays narrow");
        }
    }
}
