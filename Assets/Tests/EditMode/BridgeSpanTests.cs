using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>A bridge carries its road: below the deck none of it is painted, and beyond its ends it is whole before the slab ends that joins the two.</summary>
    public sealed class BridgeSpanTests
    {
        private const int Seed = 20261107;

        // Forty meters of deck along the X axis, for a road ten meters wide.
        private static readonly BridgeSpan Deck = new BridgeSpan(new PropPlacement { Kind = "bridge", Position = new Vec3(100f, 5f, 50f), Yaw = 90f, Size = new Vec3(12f, 1f, 40f) });

        private static List<Vec3> Way(params float[] xz)
        {
            var points = new List<Vec3>();
            for (int i = 0; i < xz.Length; i += 2) points.Add(new Vec3(xz[i], 0f, xz[i + 1]));
            return points;
        }

        [Test]
        public void OnTheDeckNothingIsPainted_AndUnderTheSlabTheRoadBeginsAgain()
        {
            for (float x = 80.5f; x <= 119.5f; x += 0.5f) Assert.AreEqual(0f, Deck.Painted(x, 50f), "on the deck at " + x);
            float before = 0f;
            for (float x = 119.5f; x < 125f; x += 0.1f)
            {
                float now = Deck.Painted(x, 53f);
                Assert.GreaterOrEqual(now, before);
                Assert.AreEqual(now, Deck.Painted(200f - x, 47f), 1e-3f, "the same at the other end");
                before = now;
            }
            Assert.AreEqual(1f, Deck.Painted(121.05f, 50f));
            Assert.Less(BridgeSpan.Whole + 1f, BridgeApproach.Beyond - BridgeApproach.Bevel, "Whole a texel of the ground before even the shortest slab ends");
        }

        [Test]
        public void TheRoadThatCrossesTheBridgeIsCarried_WithItsBends()
        {
            // It turns a little on the deck, and its last point before the river lies on it.
            Assert.IsTrue(Deck.Carries(Way(0f, 40f, 60f, 49f, 85f, 50f, 116f, 50.5f, 150f, 55f, 220f, 90f), out int first, out int last));
            Assert.AreEqual(1, first);
            Assert.AreEqual(4, last);
        }

        [Test]
        public void WhatPassesUnderItOrBesideIt_IsNot()
        {
            Assert.IsFalse(Deck.Carries(Way(100f, 0f, 100f, 100f), out _, out _), "a road under the bridge");
            Assert.IsFalse(Deck.Carries(Way(60f, 10f, 140f, 90f), out _, out _), "one that passes at an angle");
            Assert.IsFalse(Deck.Carries(Way(0f, 62f, 200f, 62f), out _, out _), "one beside it");
            Assert.IsFalse(Deck.Carries(Way(0f, 50f, 78f, 50f), out _, out _), "a street that ends before the river");
        }

        private static List<PropPlacement> BridgesOf(WorldLayout layout)
        {
            var all = layout.IsChunked ? new List<PropPlacement>() : layout.Props.Where(p => p.Kind == "bridge").ToList();
            if (layout.Chunks is BasinWorld basin)
            {
                all.AddRange(basin.Bridges);
                // The two copied bridges only appear in their own chunks. Count them independently of streaming.
                if (!basin.IsCoast) all.AddRange(WorldGenerator.GenerateBasinRegion(Seed, WorldGenerator.CurrentBasinParcelRevision).Props.Where(p => p.Kind == "bridge"));
            }
            return all;
        }

        [Test]
        public void EveryBridgeCarriesOneRoad_AndNoOtherRunsAlongBelowIt([Values(1, 2, 3)] int version)
        {
            WorldLayout layout = WorldGenerator.Generate(Seed, version);
            List<PropPlacement> bridges = BridgesOf(layout);
            Assert.AreEqual(version == 1, bridges.Count == 0);
            Assert.AreEqual(bridges.Count, layout.BridgeSpans.Length);
            foreach (PropPlacement bridge in bridges)
            {
                var deck = new BridgeSpan(bridge);
                double yaw = bridge.Yaw * Math.PI / 180.0;
                int carried = 0;
                foreach (RoadPath road in layout.Roads)
                {
                    bool on = deck.Carries(road.Surface, out int first, out int last);
                    if (on)
                    {
                        carried++;
                        Assert.AreEqual(bridge.Variant == 1, road.Rail);
                        foreach (int end in new[] { first, last }) Assert.GreaterOrEqual(deck.Outward(road.Surface[end].X, road.Surface[end].Z), BridgeSpan.Whole, "The road goes on beyond the deck");
                    }
                    for (int i = 0; i + 1 < road.Surface.Count; i++)
                    {
                        if (on && i >= first && i < last) continue;
                        for (int k = 0; k <= 20; k++)
                        {
                            Vec3 p = Vec3.Lerp(road.Surface[i], road.Surface[i + 1], k / 20f);
                            double aside = Math.Abs((p.X - bridge.Position.X) * Math.Cos(yaw) - (p.Z - bridge.Position.Z) * Math.Sin(yaw));
                            Assert.IsFalse(deck.Outward(p.X, p.Z) < -1f && aside < (bridge.Size.X + road.Width) * 0.5f, $"A road {road.Width} m wide is painted below a deck at {p.X:0}, {p.Z:0}");
                        }
                    }
                }
                Assert.AreEqual(1, carried);
            }
        }

        // The paint of a tile is made once its neighbours are there: were a bridge known only with its own chunk, the ground would depend on the order.
        [Test]
        public void TheBridgesAreKnownBeforeAnyChunk()
        {
            WorldLayout layout = WorldGenerator.Generate(Seed, 3);
            var basin = (BasinWorld)layout.Chunks;
            BridgeSpan[] early = layout.BridgeSpans;
            foreach (PropPlacement p in basin.Bridges.Take(4)) layout.EnsureChunk(WorldLayout.ChunkOf(p.Position.X), WorldLayout.ChunkOf(p.Position.Z));
            int found = 0;
            foreach (ChunkContent c in layout.GeneratedChunks)
                foreach (PropPlacement p in c.Props)
                    if (p.Kind == "bridge")
                    {
                        found++;
                        Assert.IsTrue(early.Any(b => b.Outward(p.Position.X, p.Position.Z) == new BridgeSpan(p).Outward(p.Position.X, p.Position.Z)));
                    }
            Assert.GreaterOrEqual(found, 4);
            Assert.AreEqual(early.Length, layout.BridgeSpans.Length);
        }
    }
}
