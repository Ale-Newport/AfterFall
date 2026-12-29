using System;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// What is put straight on the ground touches it on a slope: bedding and tents slope with it, a crate stands plumb on leveled
    /// earth, a fence follows it along its length.
    /// </summary>
    public sealed class GroundFitTests
    {
        private static readonly Vec3 At = new Vec3(100f, 20f, 100f);

        /// <summary>Ground that rises by so much for every meter east and north.</summary>
        private static Func<float, float, float> Slope(float east, float north) => (x, z) => 20f + (x - 100f) * east + (z - 100f) * north;

        /// <summary>The height of a corner of the foot, and of the ground there.</summary>
        private static void Corner(in GroundPose pose, float width, float depth, float yaw, int sx, int sz, Func<float, float, float> ground, out float foot, out float under)
        {
            double turn = yaw * Math.PI / 180.0;
            float x = width * 0.5f * sx, z = depth * 0.5f * sz, cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            foot = pose.FootAt(x, z);
            under = ground(100f + x * cos + z * sin, 100f - x * sin + z * cos) - 20f;
        }

        [TestCase(0f)]
        [TestCase(37f)]
        [TestCase(200f)]
        public void ASleepingBag_TouchesASlopeAtEveryCorner(float yaw)
        {
            Func<float, float, float> hill = Slope(0.22f, -0.14f);
            GroundPose pose = GroundFit.Fit(GroundStance.Lie, 2f, 0.8f, At, yaw, hill);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Corner(pose, 2f, 0.8f, yaw, sx, sz, hill, out float foot, out float under);
                    Assert.AreEqual(under, foot, 0.002f, $"the corner {sx} {sz}");
                }
            Assert.AreEqual(Math.Atan(Math.Sqrt(0.22 * 0.22 + 0.14 * 0.14)) * 180.0 / Math.PI, pose.Degrees, 0.1, "as steep as the ground");
            Assert.AreEqual(0f, pose.Gap, 0.002f);
        }

        [Test]
        public void OnUnevenGround_NothingComesUpThroughTheBedding()
        {
            Func<float, float, float> bumpy = (x, z) => 20f + 0.1f * (x - 100f) + 0.06f * (float)Math.Sin(x * 2.1) * (float)Math.Cos(z * 1.7);
            GroundPose pose = GroundFit.Fit(GroundStance.Lie, 2.4f, 2f, At, 0f, bumpy);
            for (float x = -1.2f; x <= 1.21f; x += 0.4f)
                for (float z = -1f; z <= 1.01f; z += 0.4f)
                {
                    float over = pose.FootAt(x, z) - (bumpy(100f + x, 100f + z) - 20f);
                    Assert.Greater(over, -0.02f, "over the ground");
                    Assert.Less(over, pose.Gap + 0.02f, "and never farther from it than it says");
                }
            Assert.Less(pose.Gap, GroundFit.MostDip);
        }

        [Test]
        public void ACrate_StandsPlumb_OnTheHighestGround()
        {
            GroundPose pose = GroundFit.Fit(GroundStance.Level, 1.2f, 0.8f, At, 0f, Slope(0.3f, 0f));
            Assert.IsTrue(pose.IsPlumb);
            Assert.AreEqual(0.18f - 0.02f, pose.Lift, 0.002f, "let a little into the ground on its high side");
            Assert.AreEqual(0.36f - 0.02f, pose.Gap, 0.002f, "and that much over it on the low one");
        }

        [Test]
        public void APalisade_FollowsTheGroundAlongItsLength_AndIsDrivenIn()
        {
            GroundPose pose = GroundFit.Fit(GroundStance.Run, 3f, 0.6f, At, 0f, Slope(0.2f, 0.3f));
            Assert.AreEqual(0.2f, pose.RiseX, 0.001f);
            Assert.AreEqual(0f, pose.RiseZ, "upright across the slope");
            Assert.AreEqual(0f, pose.Lift, 0.002f, "half of what it slopes across goes into the ground");
        }

        [Test]
        public void OnLevelGround_EverythingStandsAsItIsPut()
        {
            foreach (GroundStance stance in new[] { GroundStance.Level, GroundStance.Lie, GroundStance.Run })
            {
                GroundPose pose = GroundFit.Fit(stance, 2f, 1f, At, 45f, Slope(0f, 0f));
                Assert.IsTrue(pose.IsPlumb, stance.ToString());
                Assert.AreEqual(0f, pose.Lift, 1e-4f, stance.ToString());
                Assert.IsFalse(EarthPad.Needed(stance, pose), stance.ToString());
            }
        }

        [Test]
        public void EveryPiece_KnowsWhatItDoesOnASlope()
        {
            ContentDatabase db = TestSupport.Content;
            foreach (string lies in new[] { "laid_sleeping_bag", "pitched_tent", "pitched_hide_tent", "pitched_improvised_tent", "bed", "campfire", "tilled_plot", "set_snare", "set_cage_trap", "set_spring_trap", "placed_device" })
                Assert.AreEqual(GroundStance.Lie, GroundFit.StanceOf(db.Building(lies), null), lies);
            foreach (string runs in new[] { "barricade", "sandbag_wall", "barbed_wire_fence" })
                Assert.AreEqual(GroundStance.Run, GroundFit.StanceOf(db.Building(runs), null), runs);
            foreach (string plumb in new[] { "storage_crate", "workbench", "furnace", "workshop", "water_pump", "generator", "battery_bank", "power_pole", "fireplace", "quern" })
                Assert.AreEqual(GroundStance.Level, GroundFit.StanceOf(db.Building(plumb), null), plumb);
            FurnitureStats Of(string item) => db.Items.Get(item).Furniture;
            Assert.AreEqual(GroundStance.Lie, GroundFit.StanceOf(db.Building("placed_bed"), Of("single_mattress")), "a mattress lies as the ground does");
            Assert.AreEqual(GroundStance.Level, GroundFit.StanceOf(db.Building("placed_furniture"), Of("round_table")), "a table stands plumb");
        }

        [Test]
        public void WhereTheGroundFallsAway_ItSaysSo()
        {
            var s = TestSupport.NewSession(4711);
            BuildingDefinition crate = TestSupport.Content.Building("storage_crate"), bag = TestSupport.Content.Building("laid_sleeping_bag");
            PlacementResult At(BuildingDefinition def, float gap, float slope) => PlacementRules.Evaluate(def, new PlacementProbe
            {
                Gap = gap, MaxGap = GroundFit.MostGap(GroundFit.StanceOf(def, null)), SlopeDegrees = slope
            }, s.World.Tech, s.Tech, s.Player.Inventory);
            Assert.IsFalse(At(crate, 0.6f, 20f).Reasons.Any(r => r.Contains("uneven")), "earth is heaped up under it");
            StringAssert.Contains("Ground too uneven", string.Join(" ", At(crate, 0.9f, 20f).Reasons));
            Assert.IsFalse(At(bag, 0.05f, 18f).Reasons.Any(r => r.Contains("uneven") || r.Contains("steep")), "a slope one can still sleep on");
            StringAssert.Contains("Ground too uneven", string.Join(" ", At(bag, 0.4f, 10f).Reasons));
            StringAssert.Contains("steep", string.Join(" ", At(bag, 0.05f, 24f).Reasons));
        }

        /// <summary>A bare world whose ground rises to the east.</summary>
        private static WorldState Hillside(float east)
        {
            WorldState w = TestSupport.BareWorld();
            var land = new HeightField(201, 200f, 100f);
            for (int z = 0; z < 201; z++)
                for (int x = 0; x < 201; x++) land.Set(x, z, 20f + (x - 100f) * east);
            w.Layout = new WorldLayout { Height = land };
            return w;
        }

        [Test]
        public void InTheWorld_OnlyWhatStandsOnTheGroundItself_FollowsIt()
        {
            WorldState w = Hillside(0.15f);
            ContentDatabase db = TestSupport.Content;
            Structure tent = TestSupport.Build(w, "pitched_tent", new Vec3(100f, 20f, 100f));
            Assert.AreEqual(0.15f, GroundFit.Of(w, db, tent).RiseX, 0.01f);
            Structure lost = TestSupport.Build(w, "campfire", new Vec3(120f, 23f, 100f));
            lost.PlayerBuilt = false;
            Assert.IsTrue(GroundFit.Of(w, db, lost).IsPlumb, "the world's own things stand as they were made");
            foreach (string piece in new[] { "pitched_tent", "sandbag_wall" })
            {
                Structure post = TestSupport.Build(w, piece, new Vec3(140f, 26f, 100f));
                post.PlayerBuilt = false;
                Assert.AreEqual(0.15f, GroundFit.Of(w, db, post).RiseX, 0.01f, $"the {piece} of an evacuation post is put up on the ground like any other");
            }
            TestSupport.Build(w, "foundation", new Vec3(80f, 17.2f, 80f));
            float top = 17.2f + db.Building("foundation").SizeY;
            Structure inside = TestSupport.Build(w, "bed", new Vec3(80f, top, 80f));
            Assert.IsTrue(GroundFit.Of(w, db, inside).IsPlumb, "on a platform it stands level");
            Assert.IsFalse(GroundFit.StandsOnGround(w, db, inside));
            Structure wall = TestSupport.Build(w, "wall", new Vec3(60f, 14f, 60f));
            Assert.IsFalse(GroundFit.StandsOnGround(w, db, wall), "a wall belongs to its platform");
        }

        [Test]
        public void ASack_LiesAsTheGroundDoes_ButLevelOnAFloor()
        {
            WorldState w = Hillside(0.3f);
            Assert.AreEqual(0.3f, GroundFit.OfSack(w.Layout, new Vec3(100f, 20f, 100f)).RiseX, 0.01f);
            Assert.IsTrue(GroundFit.OfSack(w.Layout, new Vec3(100f, 20.5f, 100f)).IsPlumb);
            Assert.IsTrue(GroundFit.OfSack(null, new Vec3(100f, 20f, 100f)).IsPlumb);
        }

        [TestCase(1.2f, 0.8f, 0.3f, 0.1f, 3)]
        [TestCase(2.4f, 1.4f, -0.25f, 0.2f, 77)]
        [TestCase(0.3f, 0.3f, 0.1f, -0.4f, 1234567)]
        public void TheEarthUnderACrate_ReachesFromItsFootIntoTheGround(float width, float depth, float east, float north, int seed)
        {
            Func<float, float, float> ground = (x, z) => x * east + z * north;
            GroundPose pose = GroundFit.Fit(GroundStance.Level, width, depth, new Vec3(0f, 0f, 0f), 0f, ground);
            Assert.IsTrue(EarthPad.Needed(GroundStance.Level, pose));
            var pad = new EarthPad();
            pad.Shape(pose, width, depth, seed, ground);
            Assert.AreEqual(pad.Points.Count, pad.Shade.Count);
            Assert.AreEqual(0, pad.Triangles.Count % 3);
            int around = (pad.Points.Count - 1) / 4;
            for (int i = 0; i < around; i++)
            {
                var rim = pad.Points[1 + i * 4];
                var foot = pad.Points[4 + i * 4];
                Assert.Less(rim.Y, pose.Lift, "nothing of it stands up into the piece");
                Assert.Greater(rim.Y, pose.Lift - 0.03f, "and it closes the space under it");
                float outX = Math.Abs(rim.X) - width * 0.5f, outZ = Math.Abs(rim.Z) - depth * 0.5f;
                Assert.Less(Math.Max(outX, outZ), EarthPad.RimMost + 0.01f, "the rim is a hand's breadth wide");
                Assert.LessOrEqual(foot.Y, ground(foot.X, foot.Z) - EarthPad.Into + 0.001f, "the bank ends in the ground");
            }
            // Its front is up and outward everywhere: no triangle is seen from behind.
            for (int i = 0; i < pad.Triangles.Count; i += 3)
            {
                var a = pad.Points[pad.Triangles[i]];
                var b = pad.Points[pad.Triangles[i + 1]];
                var c = pad.Points[pad.Triangles[i + 2]];
                float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
                float up = uz * vx - ux * vz, outward = (uy * vz - uz * vy) * (a.X + b.X + c.X) / width + (ux * vy - uy * vx) * (a.Z + b.Z + c.Z) / depth;
                Assert.Greater(up + outward, 0f, "triangle " + i / 3);
            }
        }
    }
}
