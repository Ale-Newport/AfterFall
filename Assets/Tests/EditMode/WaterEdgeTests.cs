using System;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Open water: where a hand goes into it, from where it is offered, and to whom.</summary>
    public sealed class WaterEdgeTests
    {
        /// <summary>A dry spot on the shore of the valley's lake with water to its east.</summary>
        private static Vec3 Shore(WorldLayout l)
        {
            for (float x = 4f; x < l.Size; x += 4f)
                for (float z = 4f; z < l.Size; z += 4f)
                    if (!l.IsWater(x, z) && l.IsWater(x + 2.4f, z) && l.IsWater(x + 4f, z)) return l.Ground(x, z);
            Assert.Fail("no shore");
            return default;
        }

        private static float Facing(Vec3 from, Vec3 to) => (float)(Math.Atan2(to.X - from.X, to.Z - from.Z) * 180.0 / Math.PI);

        [Test]
        public void TheHandGoesIntoTheWater_AndNotOntoTheGravelBeforeIt([Values(0f, 90f, 200f, -45f)] float view)
        {
            WorldLayout l = TestSupport.NewSession(4711).World.Layout;
            Vec3 shore = Shore(l);
            Assert.IsTrue(WaterEdge.Nearest(l, shore, view, out Vec3 water));
            Assert.IsTrue(l.WaterAt(water.X, water.Z, out float level));
            Assert.AreEqual(level, water.Y, 1e-4f, "on the surface");
            Assert.LessOrEqual(l.HeightAt(water.X, water.Z), level - WaterEdge.Deep + 1e-4f, "with enough of it to fill a bottle");
            float way = Vec3.DistanceXZ(shore, water);
            Assert.That(way, Is.InRange(WaterEdge.ArmsLength - 0.01f, WaterEdge.Farthest + 0.01f));
            // From where the survivor then stands the surface is about as high as the ground.
            Vec3 stand = water + (shore - water) * (WaterEdge.StandOff(l, shore, water) / way);
            Assert.That(level - l.HeightAt(stand.X, stand.Z), Is.InRange(-0.2f, 0.25f), "within reach of whoever kneels there");
        }

        [Test]
        public void TheFloatLandsBeyondTheDampShore([Values(0f, 90f, 180f, 270f)] float view)
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 1);
            Vec3 shore = Shore(layout);
            Assert.IsTrue(WaterEdge.Cast(layout, shore, view, out Vec3 at));
            Assert.IsTrue(WaterEdge.Under(layout, at.X, at.Z, WaterEdge.Deep, out float level));
            Assert.AreEqual(level, at.Y);
            Assert.AreEqual(WaterEdge.Farthest, Vec3.DistanceXZ(shore, at), 0.001f);
        }

        [Test]
        public void DownASteepBank_TheSurvivorGoesCloserToTheWater()
        {
            // The rivers of the 2 km region lie between banks.
            WorldLayout l = WorldGenerator.Generate(4711, 2, 0);
            int places = 0, steep = 0;
            float highest = 0f, atArmsLength = 0f;
            for (float x = 6f; x < l.Size; x += 9f)
                for (float z = 6f; z < l.Size; z += 9f)
                {
                    if (l.IsWater(x, z) || !(l.IsWater(x + 3f, z) || l.IsWater(x - 3f, z) || l.IsWater(x, z + 3f) || l.IsWater(x, z - 3f))) continue;
                    Vec3 bank = l.Ground(x, z);
                    if (!WaterEdge.Nearest(l, bank, 0f, out Vec3 water) || bank.Y < water.Y) continue;
                    float way = Vec3.DistanceXZ(bank, water), off = WaterEdge.StandOff(l, bank, water);
                    Assert.That(off, Is.InRange(0.2f, WaterEdge.ArmsLength), $"at {x}, {z}");
                    if (way < WaterEdge.ArmsLength) continue;
                    places++;
                    Vec3 near = water + (bank - water) * (off / way), far = water + (bank - water) * (WaterEdge.ArmsLength / way);
                    float over = l.HeightAt(near.X, near.Z) - water.Y;
                    Assert.Less(over, 0.35f, $"at {x}, {z} the feet are too high over the water for a hand to go into it");
                    highest = Math.Max(highest, over);
                    atArmsLength = Math.Max(atArmsLength, l.HeightAt(far.X, far.Z) - water.Y);
                    if (off < WaterEdge.ArmsLength - 0.01f) steep++;
                }
            Assert.Greater(places, 50);
            Assert.Greater(steep, 5, "some of the banks are steep");
            Assert.Greater(atArmsLength, highest + 0.05f, "at arm's length they would stand higher over it");
            Assert.AreEqual(WaterEdge.ArmsLength, WaterEdge.StandOff(null, default, default));
        }

        [Test]
        public void TheNearestWaterIsTaken_AndOfAsNearTheOneAhead()
        {
            WorldLayout l = TestSupport.NewSession(4711).World.Layout;
            Vec3 shore = Shore(l);
            // Out in the lake, with water on all sides, it is right before them, whichever way they look.
            Vec3 lake = shore;
            for (float out_ = 4f; out_ < 60f && lake.Equals(shore); out_ += 2f)
            {
                bool all = true;
                for (int i = 0; i < 16 && all; i++) all = WaterEdge.Under(l, shore.X + out_ + (float)Math.Cos(i) * 1.2f, shore.Z + (float)Math.Sin(i) * 1.2f, WaterEdge.Deep, out _);
                if (all) lake = new Vec3(shore.X + out_, 0f, shore.Z);
            }
            Assert.AreNotEqual(shore, lake, "a place with water all round");
            foreach (float view in new[] { 0f, 77f, 180f, 301f })
            {
                Assert.IsTrue(WaterEdge.Nearest(l, lake, view, out Vec3 water));
                Assert.AreEqual(WaterEdge.ArmsLength, Vec3.DistanceXZ(lake, water), 1e-3f);
                Assert.AreEqual(1.0, Math.Cos((Facing(lake, water) - view) * Math.PI / 180.0), 1e-4, "straight ahead");
            }
        }

        [Test]
        public void FarFromAnyWater_ThereIsNone()
        {
            GameSession s = TestSupport.NewSession(4711);
            Assert.IsFalse(s.WaterInReach(s.Player.Position, out _, out _), "the survivor begins on dry land");
            Assert.IsFalse(WaterEdge.Nearest(s.World.Layout, s.Player.Position, 0f, out Vec3 none));
            Assert.AreEqual(s.Player.Position, none);
            Assert.IsFalse(WaterEdge.Nearest(null, s.Player.Position, 0f, out _));
            Assert.IsFalse(WaterEdge.Cast(s.World.Layout, s.Player.Position, 0f, out _));
        }

        [Test]
        public void WaterIsOffered_OnlyToWhoeverLooksThatWay()
        {
            GameSession s = TestSupport.NewSession(4711);
            Vec3 shore = Shore(s.World.Layout);
            s.Player.Position = shore;
            Assert.IsTrue(WaterEdge.Nearest(s.World.Layout, shore, 90f, out Vec3 water));
            float to = Facing(shore, water);
            Assert.IsTrue(s.WaterMeant(shore, 90f, -10f, out string name, out bool sea), "looking out over the lake");
            Assert.AreEqual("lake", name);
            Assert.IsFalse(sea);
            Assert.IsFalse(s.WaterMeant(shore, 90f, ReachRules.LooksUp + 5f, out name, out _), "looking into the sky");
            Assert.AreEqual("", name);

            // Turning on the spot: offered while there is water before them, and gone when it lies behind.
            WorldLayout l = s.World.Layout;
            int offered = 0, silent = 0;
            for (float view = 0f; view < 360f; view += 5f)
            {
                bool before = false, near = false;
                for (float off = -180f; off < 180f; off += 1f)
                {
                    double a = (view + off) * Math.PI / 180.0;
                    bool wet = false;
                    foreach (float r in new[] { ItemUseService.WaterReach, ItemUseService.WaterReach * 0.4f })
                        wet |= l.IsWater(shore.X + (float)Math.Sin(a) * r, shore.Z + (float)Math.Cos(a) * r);
                    if (!wet) continue;
                    near |= Math.Abs(off) <= ReachRules.WaterCone + 1f;
                    before |= Math.Abs(off) <= 1f;
                }
                bool meant = s.WaterMeant(shore, view, 0f, out _, out _);
                if (before) Assert.IsTrue(meant, $"water straight ahead at {view} degrees");
                if (!near) Assert.IsFalse(meant, $"nothing but land before them at {view} degrees");
                if (meant) offered++;
                else silent++;
            }
            Assert.Greater(offered, 10);
            Assert.Greater(silent, 10, "with the back to the lake nothing is offered");
        }

        [Test]
        public void FromHighAboveIt_WaterIsOutOfReach()
        {
            GameSession s = TestSupport.NewSession(4711);
            Vec3 shore = Shore(s.World.Layout);
            Assert.IsTrue(s.WaterInReach(shore, out _, out _));
            var bridge = new Vec3(shore.X, shore.Y + 4f, shore.Z);
            Assert.IsFalse(s.WaterInReach(bridge, out string name, out _), "from a bridge");
            Assert.AreEqual("", name);
            Assert.IsFalse(s.WaterMeant(bridge, 90f, -20f, out _, out _));
        }

        [Test]
        public void AskingWhetherOneCanDrink_ChangesNothing()
        {
            GameSession s = TestSupport.NewSession(4711);
            s.Player.Vitals.Thirst = 40f;
            Assert.AreEqual("no_water", s.CanDrinkFromWater().Code);
            s.Player.Position = Shore(s.World.Layout);
            for (int i = 0; i < 3; i++) Assert.IsTrue(s.CanDrinkFromWater().Ok);
            Assert.AreEqual(40f, s.Player.Vitals.Thirst);
            Assert.IsTrue(s.DrinkFromWater().Ok);
            Assert.AreEqual(60f, s.Player.Vitals.Thirst, 0.01f);
            Assert.AreEqual("busy", s.CanDrinkFromWater().Code);
            s.Player.NextActionTime = 0;
            s.Player.Vitals.Thirst = 100f;
            Assert.AreEqual("not_thirsty", s.CanDrinkFromWater().Code);
        }
    }
}
