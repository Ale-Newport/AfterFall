using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The slab at the end of a bridge joins the deck to the road, over the cut bank and up or down to the ground.</summary>
    public sealed class BridgeApproachTests
    {
        [Test]
        public void OverABankThatIsCutAtAnAngle_TheSlabGoesOn()
        {
            // On the right the bank breaks off 1.5 m before the deck begins, as at Ashford.
            float Ground(float x, float z) => z < x * 0.4f - 0.2f ? -11f : 0f;
            List<BridgeApproach.Point> top = BridgeApproach.Profile(11f, Ground);
            Assert.AreEqual(0f, top[0].Z);
            for (float z = 0.1f; z < BridgeApproach.Beyond - BridgeApproach.Bevel; z += 0.1f)
                Assert.AreEqual(BridgeApproach.Over, BridgeApproach.TopAt(top, z), 0.001f, "level with the road at " + z);
            Assert.Less(top[top.Count - 1].Y, 0f, "its end is sunk into the road");
            Assert.AreEqual(BridgeApproach.Beyond, top[top.Count - 1].Z);
        }

        [Test]
        public void DownToALowerRoad_ItIsARamp()
        {
            List<BridgeApproach.Point> top = BridgeApproach.Profile(8f, (x, z) => -0.28f);
            Assert.AreEqual(0f, BridgeApproach.TopAt(top, 0f), 0.02f);
            for (int i = 0; i + 2 < top.Count; i++) Assert.Less(Math.Abs(top[i + 1].Y - top[i].Y) / (top[i + 1].Z - top[i].Z), 0.15f, "no step");
        }

        [Test]
        public void WhereTheRoadStandsOverTheDeck_TheRampBeginsOnTheDeck()
        {
            List<BridgeApproach.Point> top = BridgeApproach.Profile(8f, (x, z) => z > -1.2f ? 0.4f : -6f);
            Assert.Less(top[0].Z, -3f);
            Assert.AreEqual(0f, top[0].Y, 0.02f);
            Assert.AreEqual(0.4f, BridgeApproach.TopAt(top, -1f), 0.03f, "up on the ground where that begins");
            Assert.Less((top[1].Y - top[0].Y) / (top[1].Z - top[0].Z), 0.15f);
        }

        [Test]
        public void AshfordBridge_JoinsItsRoadAcrossItsWholeWidth()
        {
            WorldLayout l = WorldGenerator.Generate(20261107, 2);
            PropPlacement b = l.Props.Where(p => p.Kind == "bridge").OrderBy(p => Math.Abs(p.Position.X - 1000f) + Math.Abs(p.Position.Z - 480f)).First();
            double yaw = b.Yaw * Math.PI / 180.0;
            float dx = (float)Math.Sin(yaw), dz = (float)Math.Cos(yaw), rise = (float)Math.Tan(b.Pitch * Math.PI / 180.0);
            float deepest = 0f;
            foreach (int end in new[] { -1, 1 })
            {
                float Ground(float x, float outward)
                {
                    float along = end * (b.Size.Z * 0.5f + outward);
                    return l.HeightAt(b.Position.X + dx * along + dz * x, b.Position.Z + dz * along - dx * x) - b.Position.Y - along * rise;
                }
                List<BridgeApproach.Point> top = BridgeApproach.Profile(b.Size.X, Ground);
                float half = b.Size.X * 0.5f - BridgeApproach.Kerb;
                for (float x = -half; x <= half; x += half / 8f)
                {
                    float before = 0f;
                    for (float z = 0f; z <= 5f; z += 0.1f)
                    {
                        deepest = Math.Min(deepest, Ground(x, z));
                        float road = Math.Max(Ground(x, z), BridgeApproach.TopAt(top, z));
                        Assert.Less(Math.Abs(road - before), 0.08f, $"a step in the road at end {end}, {x:0.0} m across and {z:0.0} m out");
                        before = road;
                    }
                }
            }
            Assert.Less(deepest, -1f, "without the slab there is a hole before the deck");
        }
    }
}
