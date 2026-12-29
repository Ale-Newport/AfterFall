using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Afterfall.Core;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// A tile of the ground is painted once the chunks around it are known: before that a street on its border may belong to a
    /// neighbour, and ends in a meadow along a straight edge.
    /// </summary>
    public sealed class GroundOrderTests
    {
        private const int Seed = 20261107;

        private static WorldLayout Old() => WorldGenerator.Generate(Seed, 3);
        private static WorldLayout Coast() => WorldGenerator.Generate(Seed, 3, WorldGenerator.CurrentBasinParcelRevision, coast: true, northbridge: true, hillside: true);

        // What is painted on a tile, as WorldBuilder.CollectFeatures gathers it.
        private static HashSet<string> On(WorldLayout layout, int cx, int cz)
        {
            const float size = WorldLayout.ChunkSize;
            float ox = cx * size, oz = cz * size;
            var found = new HashSet<string>();
            foreach (RoadPath r in layout.Roads)
                for (int i = 0; i + 1 < r.Surface.Count; i++)
                {
                    Vec3 a = r.Surface[i], b = r.Surface[i + 1];
                    float m = r.Width * 0.5f + 12f;
                    if (Math.Max(a.X, b.X) < ox - m || Math.Min(a.X, b.X) > ox + size + m || Math.Max(a.Z, b.Z) < oz - m || Math.Min(a.Z, b.Z) > oz + size + m) continue;
                    found.Add($"{(r.HasPavements ? "street" : "way")} {r.StreetClass} {a.X:0.0},{a.Z:0.0} to {b.X:0.0},{b.Z:0.0}");
                }
            foreach (ChunkContent c in layout.GeneratedChunks)
                foreach (PropPlacement p in c.Props.Concat(c.Blocks))
                    if (p.Position.X > ox - 40f && p.Position.X < ox + size + 40f && p.Position.Z > oz - 40f && p.Position.Z < oz + size + 40f) found.Add($"{p.Kind} {p.Position.X:0.0},{p.Position.Z:0.0}");
            return found;
        }

        [TestCase(true, 33300f, 33900f, TestName = "WhatNeighboursSendIntoATile_IsKnownOnceItIsPainted_AtTheTerraces")]
        [TestCase(true, 39980f, 30250f, TestName = "WhatNeighboursSendIntoATile_IsKnownOnceItIsPainted_InTheQuarter")]
        [TestCase(false, 7043f, 2194f, TestName = "WhatNeighboursSendIntoATile_IsKnownOnceItIsPainted_OnTheCoast")]
        public void WhatNeighboursSendIntoATile_IsKnownOnceItIsPainted(bool old, float x, float z)
        {
            WorldLayout layout = old ? Old() : Coast();
            int streets = 0;
            // The tile there and those a street on its border runs along.
            foreach ((int cx, int cz) in new[] { (WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z)), (WorldLayout.ChunkOf(x) - 1, WorldLayout.ChunkOf(z)), (WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z) - 1) })
            {
                WorldLayout l = cx == WorldLayout.ChunkOf(x) && cz == WorldLayout.ChunkOf(z) ? layout : old ? Old() : Coast();
                l.EnsureChunk(cx, cz);
                Assert.AreEqual(GroundTurn.Wait, GroundOrder.For(l, cx, cz, GroundNeed.Ahead, 0f), "Its own chunk is not enough");
                HashSet<string> early = On(l, cx, cz);
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++) l.EnsureChunk(cx + i, cz + j);
                Assert.AreEqual(GroundTurn.Paint, GroundOrder.For(l, cx, cz, GroundNeed.Ahead, 0f));
                HashSet<string> painted = On(l, cx, cz);
                var missing = painted.Except(early).ToList();
                streets += missing.Count(m => m.StartsWith("street", StringComparison.Ordinal));
                TestContext.WriteLine($"{cx},{cz}: {early.Count} early, {painted.Count} later; streets missing before: {missing.Count(m => m.StartsWith("street", StringComparison.Ordinal))}, e.g. {missing.FirstOrDefault()}");
                for (int j = -2; j <= 2; j++)
                    for (int i = -2; i <= 2; i++) l.EnsureChunk(cx + i, cz + j);
                Assert.IsEmpty(On(l, cx, cz).Except(painted).ToList(), "Nothing comes from farther away: once is enough");
            }
            if (old) Assert.Greater(streets, 0, "Painted with its own chunk alone, a tile here lacks a street");
        }

        [Test]
        public void ATileWaitsForItsNeighbours_ButNobodyStandsBeforeAHole()
        {
            var layout = new WorldLayout { Height = new Flat(20), Chunks = new Empty() };
            foreach (GroundNeed need in Enum.GetValues(typeof(GroundNeed)))
                Assert.AreEqual(GroundTurn.Wait, GroundOrder.For(layout, 5, 5, need, 1000f), $"{need}: without its own chunk there is nothing to paint");
            layout.EnsureChunk(5, 5);
            Assert.AreEqual(GroundTurn.Early, GroundOrder.For(layout, 5, 5, GroundNeed.Underfoot, 0f), "At once where somebody stands");
            foreach (GroundNeed need in new[] { GroundNeed.Ahead, GroundNeed.OnTheWay, GroundNeed.Arrival })
            {
                Assert.AreEqual(GroundTurn.Wait, GroundOrder.For(layout, 5, 5, need, 0f), $"{need}");
                Assert.AreEqual(GroundTurn.Early, GroundOrder.For(layout, 5, 5, need, 20f), $"{need}: not for good");
            }
            Assert.Less(GroundOrder.Patience(GroundNeed.OnTheWay), GroundOrder.Patience(GroundNeed.Arrival));
            Assert.LessOrEqual(GroundOrder.Patience(GroundNeed.Arrival), 10f, "A loading page is no waiting room");

            Assert.IsFalse(GroundOrder.Again(layout, 5, 5), "Painted early, it is not painted again before the rest is known");
            for (int z = 4; z <= 6; z++)
                for (int x = 4; x <= 6; x++) layout.EnsureChunk(x, z);
            Assert.IsTrue(GroundOrder.Again(layout, 5, 5));
            Assert.AreEqual(GroundTurn.Paint, GroundOrder.For(layout, 5, 5, GroundNeed.Ahead, 0f));
            Assert.IsFalse(GroundOrder.Again(layout, 6, 6), "but its neighbour not yet");
        }

        [Test]
        public void AtTheEdgeOfTheMap_NothingIsWaitedForThatIsNotThere([Values(0, 19)] int x, [Values(0, 19)] int z)
        {
            var layout = new WorldLayout { Height = new Flat(20), Chunks = new Empty() };
            Stopwatch clock = Stopwatch.StartNew();
            while (GroundOrder.For(layout, x, z, GroundNeed.Ahead, 0f) == GroundTurn.Wait)
            {
                Assert.Less(clock.Elapsed.TotalSeconds, 60.0);
                layout.RequestWithNeighbours(x, z);
                Thread.Sleep(1);
                layout.IntegrateReady(4);
            }
            Assert.AreEqual(4, layout.GeneratedChunkCount);
            Assert.AreEqual(0, layout.PendingChunks);
        }

        // As the streamer asks: for a tile and its neighbours again and again, never making land itself.
        [Test]
        public void AskingForATile_BringsItsNeighboursToo()
        {
            WorldLayout layout = Old();
            int x = WorldLayout.ChunkOf(33300f), z = WorldLayout.ChunkOf(33900f);
            Stopwatch clock = Stopwatch.StartNew();
            double own = 0;
            while (GroundOrder.For(layout, x, z, GroundNeed.Arrival, 0f) == GroundTurn.Wait)
            {
                Assert.Less(clock.Elapsed.TotalSeconds, 120.0);
                layout.RequestWithNeighbours(x, z, true);
                Assert.LessOrEqual(layout.PendingChunks, WorldLayout.MaxPendingChunks + 1);
                Thread.Sleep(1);
                layout.IntegrateReady(4);
                if (own == 0 && layout.HasChunk(x, z)) own = clock.Elapsed.TotalSeconds;
            }
            TestContext.WriteLine($"Its own chunk after {own:0.00} s, all around it after {clock.Elapsed.TotalSeconds:0.00} s");
            Assert.AreEqual(9, layout.GeneratedChunkCount);
        }

        [Test]
        public void TheSmallWorlds_ArePaintedAtOnce([Values(1, 2)] int version)
        {
            WorldLayout layout = WorldGenerator.Generate(Seed, version);
            Assert.IsFalse(layout.IsChunked);
            for (int z = 0; z * WorldLayout.ChunkSize < layout.Size; z++)
                for (int x = 0; x * WorldLayout.ChunkSize < layout.Size; x++)
                    foreach (GroundNeed need in Enum.GetValues(typeof(GroundNeed))) Assert.AreEqual(GroundTurn.Paint, GroundOrder.For(layout, x, z, need, 0f));
        }

        private sealed class Flat : HeightSource
        {
            public Flat(int across) => Size = across * WorldLayout.ChunkSize;
            public override int Resolution => 2;
            public override float Size { get; }
            public override float MaxHeight => 1f;
            public override float Get(int x, int z) => 0f;
        }

        private sealed class Empty : IChunkSource
        {
            public float CoarseHeight(float x, float z) => 0f;
            public float MapHeight(float x, float z) => 0f;
            public void BuildTile(int tx, int tz, int res, float cell, float[] heights) { }
            public void Populate(WorldLayout layout, ChunkContent chunk) { }
        }
    }
}
