using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What the fall leaves in the streets lies together as it happened, not strewn evenly.</summary>
    public sealed class StreetScenesTests
    {
        private static List<DecorPiece> Northbridge(out GameSession g)
        {
            g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var pieces = new List<DecorPiece>();
            for (int z = 13; z <= 14; z++)
                for (int x = 2; x <= 3; x++) pieces.AddRange(g.StreetDecor.For(g.World.Layout.EnsureChunk(x, z), g.Now));
            return pieces;
        }

        private static int Near(List<DecorPiece> all, DecorPiece p, DecorKind kind, float reach) =>
            all.Count(o => o.Kind == kind && Vec3.DistanceXZ(o.At, p.At) < reach && Vec3.DistanceXZ(o.At, p.At) > .01f);

        [Test]
        public void ACrashHasItsLuggageAndItsTape()
        {
            List<DecorPiece> all = Northbridge(out _);
            List<DecorPiece> cars = all.Where(p => p.Kind == DecorKind.Wreck).ToList();
            Assert.Greater(cars.Count, 10);
            Assert.Greater(cars.Count(c => Near(all, c, DecorKind.Luggage, 4f) > 0), cars.Count * 2 / 3, "What was in the boot lies beside most of them");
            Assert.Greater(cars.Count(c => Near(all, c, DecorKind.PoliceTape, 7f) > 0), cars.Count / 2, "Every other one is taped off");
        }

        [Test]
        public void ARowOfHousesIsBoardedUpWindowByWindow()
        {
            List<DecorPiece> all = Northbridge(out _);
            List<IGrouping<int, DecorPiece>> houses = all.Where(p => p.Kind == DecorKind.BoardedWindow).GroupBy(p => p.Spot / 16 + (int)Math.Floor(p.At.X / WorldLayout.ChunkSize) * 100000 + (int)Math.Floor(p.At.Z / WorldLayout.ChunkSize) * 10000000).ToList();
            int whole = houses.Where(h => h.Count() > 1).Sum(h => h.Count()), windows = houses.Sum(h => h.Count());
            Assert.Greater(whole, windows * 3 / 4, "Boards go up on a whole front, not on one window here and one there");
            Assert.Greater(all.Where(p => p.Kind == DecorKind.BoardedWindow).Count(p => Near(all, p, DecorKind.BoardedWindow, 45f) >= 5), windows / 2, "and the neighbours do the same");
        }

        [Test]
        public void TheDeadAreLaidOutTogether()
        {
            List<DecorPiece> all = Northbridge(out _);
            List<DecorPiece> dead = all.Where(p => p.Kind == DecorKind.Body).ToList();
            Assert.Greater(dead.Count, 40);
            Assert.Greater(dead.Count(p => Near(all, p, DecorKind.Body, 3f) > 0), dead.Count / 2, "Side by side, most of them");
            foreach (DecorPiece p in dead) Assert.Zero(Near(all, p, DecorKind.Body, .9f), $"Nobody lies on somebody else at {p.At}");
        }

        [Test]
        public void PapersGatherAgainstTheWallsBehindThem()
        {
            List<DecorPiece> papers = Northbridge(out GameSession g).Where(p => p.Kind == DecorKind.Papers).ToList();
            List<DecorPiece> swept = papers.Where(p => p.Drift).ToList();
            Assert.That(swept.Count / (float)papers.Count, Is.InRange(.25f, .75f));
            foreach (DecorPiece p in swept)
            {
                // Its back is to a house front between a third and half a metre away.
                double yaw = p.Yaw * Math.PI / 180;
                Vec3 back = p.At - new Vec3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw)) * .6f;
                bool wall = false;
                for (int z = 13; z <= 14 && !wall; z++)
                    for (int x = 2; x <= 3 && !wall; x++)
                        wall = g.World.Layout.EnsureChunk(x, z).Blocks.Any(b => BuildingPlans.IsCityBlock(b.Kind) && Holds(b, back) && !Holds(b, p.At));
                Assert.IsTrue(wall, $"A wall behind the papers at {p.At}");
            }
        }

        private static bool Holds(PropPlacement b, Vec3 at)
        {
            Vec3 local = WorldGenerator.Rotate(at - b.Position, -b.Yaw);
            return Math.Abs(local.X) < b.Size.X * .5f && Math.Abs(local.Z) < b.Size.Z * .5f;
        }
    }
}
