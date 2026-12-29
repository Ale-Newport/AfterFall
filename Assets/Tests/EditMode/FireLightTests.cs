using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Where the light of a fire behind an opening and of a blast falls, and where the dust of a blast goes.</summary>
    public sealed class FireLightTests
    {
        // ------------------------------------------------------------------ hearth and furnace

        /// <summary>The masonry round a fire (MeshFactory.Fireplace, StructureVisuals.Furnace), in metres from the middle of the model.</summary>
        private sealed class Masonry
        {
            public Firebox Box;
            public float FireY, FireZ, Front, Lintel, Floor, Half, InnerBack, Back, Side;
        }

        private static readonly Masonry
            Hearth = new Masonry { Box = Firebox.Hearth, FireY = 0.12f, FireZ = 0f, Front = 0.45f, Lintel = 0.8f, Floor = 0.1f, Half = 0.37f, InnerBack = -0.19f, Back = -0.45f, Side = 0.8f },
            Furnace = new Masonry { Box = Firebox.Furnace, FireY = 0.36f, FireZ = 0.51f, Front = 0.7f, Lintel = 0.76f, Floor = 0.36f, Half = 0.25f, InnerBack = 0.37f, Back = -0.7f, Side = 0.7f };

        private static Masonry Of(string name) => name == "hearth" ? Hearth : Furnace;

        /// <summary>What a spot light gives a place, as URP reckons it, for one that faces it squarely.</summary>
        private static float Spot(Vec3 light, float candela, float reach, float down, float ahead, float cone, float core, Vec3 at)
        {
            Vec3 way = at - light;
            float far = way.Magnitude, away = far / reach;
            if (away >= 1f) return 0f;
            double tilt = down * Math.PI / 180.0;
            float along = (way.Y * -(float)Math.Sin(tilt) + way.Z * ahead * (float)Math.Cos(tilt)) / far;
            float outer = (float)Math.Cos(cone * Math.PI / 360.0), inner = (float)Math.Cos(core * Math.PI / 360.0), edge = Math.Max(0f, Math.Min(1f, (along - outer) / (inner - outer)));
            float ends = 1f - away * away * away * away;
            return candela * edge * edge * ends * ends / (far * far);
        }

        private static float Out(Masonry m, float x, float y, float z) =>
            Spot(new Vec3(0f, m.FireY + m.Box.At.Y, m.FireZ + m.Box.At.Z), m.Box.Candela, 8f, m.Box.Down, 1f, m.Box.Cone, m.Box.Core, new Vec3(x, y, z));

        private static float In(Masonry m, float x, float y, float z) =>
            Spot(new Vec3(0f, m.FireY + m.Box.Within.Y, m.FireZ + m.Box.Within.Z), m.Box.CandelaWithin, m.Box.ReachWithin, Firebox.DownWithin, -1f, 165f, 110f, new Vec3(x, y, z));

        /// <summary>
        /// What falls on the joints in the front round the opening. The bricks face away from a light that stands behind them, but
        /// the edges of the joints are turned by up to 45 degrees, and lit they are a net of orange lines.
        /// </summary>
        private static float Joint(Masonry m, float x, float y)
        {
            Vec3 way = new Vec3(0f, m.FireY + m.Box.At.Y, m.FireZ + m.Box.At.Z) - new Vec3(x, y, m.Front);
            double turned = Math.Acos(way.Z / way.Magnitude) - Math.PI / 4.0;
            return Out(m, x, y, m.Front) * Math.Max(0f, (float)Math.Cos(Math.Max(0.0, turned)));
        }

        [TestCase("hearth")]
        [TestCase("furnace")]
        public void NoLightOfAFirebox_GoesThroughItsMasonry(string name)
        {
            Masonry m = Of(name);
            for (float x = -1.5f; x <= 1.5f; x += 0.1f)
            {
                for (float y = m.Floor; y <= 2.5f; y += 0.1f)
                    Assert.AreEqual(0f, Out(m, x, y, m.Back) + In(m, x, y, m.Back), 1e-6f, $"behind it at {x:0.0}, {y:0.0}");
                for (float y = m.Floor; y <= 2f; y += 0.05f)
                    if (y >= m.Lintel + 0.05f || Math.Abs(x) > m.Half + 0.03f)
                        Assert.Less(Joint(m, x, y), y > m.Lintel ? 0.05f : 2.5f, $"a joint of the front at {x:0.0}, {y:0.00}");
            }
            for (float z = m.Back; z <= m.Front; z += 0.05f) Assert.AreEqual(0f, In(m, m.Side, m.Floor + 0.2f, z), 1e-6f, $"beside it at {z:0.00}");
        }

        [TestCase("hearth")]
        [TestCase("furnace")]
        public void AFireLightsTheBoxItBurnsIn_AndTheFloorBeforeIt(string name)
        {
            Masonry m = Of(name);
            float middle = (m.Floor + m.Lintel) * 0.5f, deep = (m.InnerBack + m.Front) * 0.5f;
            foreach ((string what, float light) in new[]
            {
                ("the back", Out(m, 0f, middle, m.InnerBack) + In(m, 0f, middle, m.InnerBack)), ("a side", Out(m, m.Half, middle, deep) + In(m, m.Half, middle, deep)),
                ("the floor", Out(m, 0f, m.Floor, m.Front - 0.1f) + In(m, 0f, m.Floor, m.Front - 0.1f))
            })
            {
                Assert.Greater(light, 4f, what + " is not black");
                Assert.Less(light, 60f, what + " is not white");
            }
            float before = Out(m, 0f, 0f, m.Front + 0.8f);
            Assert.Greater(before, 0.8f, "the ground before it");
            Assert.Greater(Out(m, 0f, 1f, m.Front + 3f), 0.1f, "a wall across the room");
        }

        // ------------------------------------------------------------------ the light of a blast

        /// <summary>A room of so many metres round the middle, or ground that rises to the east, with a wall there.</summary>
        private sealed class Around : ISmokeSpace
        {
            public float Half = 1e3f, Rises, Wall = 1e3f;

            /// <summary>Half the width of an opening in the middle of the wall to the north, and of one in the wall to the east.</summary>
            public float North, East;

            public float Way(Vec3 a, Vec3 b)
            {
                float Meets(float from, float to) => Math.Abs(to) > Half && Math.Abs(from) < Half ? (Half - from * Math.Sign(to)) / Math.Abs(to - from) : 1f;
                float x = Meets(a.X, b.X), z = Meets(a.Z, b.Z), share = Math.Min(x, z);
                float opening = x < z ? (b.X > a.X ? East : 0f) : b.Z > a.Z ? North : 0f, aside = x < z ? a.Z + (b.Z - a.Z) * x : a.X + (b.X - a.X) * z;
                if (Math.Abs(aside) < opening) share = 1f;
                if (b.X > Wall && a.X < Wall) share = Math.Min(share, (Wall - a.X) / (b.X - a.X));
                float over = a.Y - a.X * Rises, then = b.Y - b.X * Rises;
                return then < 0f ? Math.Min(share, over / (over - then)) : share;
            }

            public float Top(Vec3 from) => 0f;

            public bool Stands(Vec3 at) => true;

            public void Column(Vec3 at, float up, out float floor, out float ceiling)
            {
                floor = 0f;
                ceiling = at.Y + up;
            }
        }

        private static float Walls(float half) => BlastLight.Walls(new Vec3(0f, 1.6f, 0f), new Around { Half = half });

        [Test]
        public void TheLightOfABlast_StaysUnderTheCeiling()
        {
            foreach (float size in new[] { 0.35f, 0.5f, 1f, 2f })
            {
                float high = 1.6f * size, low = BlastLight.Height(high, 2.6f), top = BlastLight.Height(high * 2f, 2.6f);
                Assert.LessOrEqual(low, top);
                Assert.LessOrEqual(top, 2.6f - 0.7f, "the ball of fire climbs, but not into the next storey");
                Assert.Greater(low, 0.3f);
            }
            Assert.Greater(BlastLight.Height(1.6f, 0.6f), 0f, "under a table");
        }

        [Test]
        public void TheLightOfABlast_LeavesARoomByItsOpeningsOnly()
        {
            const float open = 30f;
            foreach (float half in new[] { 1.5f, 2.5f, 4f })
            {
                float walls = Walls(half), held = BlastLight.Held(walls, open), shadowed = BlastLight.Shadowed(walls, open);
                Assert.Greater(held, half, "it lights its own walls");
                Assert.Less(held, half * 1.42f + 1.2f, "without shadows it ends just behind the corners");
                Assert.Greater(shadowed, half * 1.42f + 2f, "with shadows it falls out of the door and the window");
                Assert.LessOrEqual(shadowed, 14f);
            }
            Assert.AreEqual(open, BlastLight.Held(Walls(1e3f), open), 0.01f, "under a canopy it shines as in the open");
            Assert.AreEqual(0f, BlastLight.Shadowed(Walls(1e3f), open), "and throws no shadows");
        }

        [Test]
        public void TheLightOfABlast_StaysInAHallToo()
        {
            const float open = 30f;
            float walls = Walls(12f);
            Assert.LessOrEqual(walls, BlastLight.Hall);
            Assert.That(BlastLight.Held(walls, open), Is.InRange(12f, 19f));
            Assert.GreaterOrEqual(BlastLight.Shadowed(walls, open), BlastLight.Held(walls, open), "with shadows it reaches the walls as well");
            Assert.AreEqual(0f, BlastLight.Shadowed(Walls(20f), open), "a yard under a roof shines as in the open");
        }

        /// <summary>Open doors and broken windows do not make a room larger: its light would shine through the walls beside them.</summary>
        [TestCase(0f, 0f)]
        [TestCase(1.75f, 1f)]
        [TestCase(2.9f, 0f)]
        public void OpeningsOfARoom_DoNotMakeItLarger(float x, float z)
        {
            const float half = 3.5f, open = 30f;
            var at = new Vec3(x, 1.6f, z);
            float shut = BlastLight.Walls(at, new Around { Half = half }), broken = BlastLight.Walls(at, new Around { Half = half, North = 1f, East = 0.5f });
            Assert.Less(BlastLight.Held(broken, open), half + 2.3f, "it ends behind the walls");
            Assert.That(broken, Is.InRange(shut, shut * 1.8f));
            Assert.Greater(BlastLight.Shadowed(broken, open), half * 1.42f + 2f, "and falls out where it is open");
        }

        [Test]
        public void SmokeOfABlast_HasNoPalePatchWhereItsOwnFireGlows()
        {
            string shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Resources", "SmokeCloud.shader"));
            Assert.IsTrue(shader.Contains("min(light.distanceAttenuation, most)"), "a lamp gives no more than so much however near it is");
            Match m = Regex.Match(shader, @"LightAt\(_WorldSpaceCameraPos \+ ray \* min\(near \+ blast\.size, far\),[^;]*_TexelSize\.xy, ([\d.]+), sky");
            Assert.IsTrue(m.Success, "the light of a blast's smoke");
            float most = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            // A second after a pipe bomb its glow has some five candela left (FireLights.Update); black smoke gives back a fifteenth.
            float glow = 52f * (float)Math.Exp(-1.1f / 0.45f);
            float Lit(float away) => glow * Math.Min(1f / (away * away), most) * 0.066f;
            Assert.Less(Lit(0.3f), 0.025f, "beside its fire the smoke is as dark as a street by night");
            Assert.Less(Lit(0.3f) / Lit(4f), 1.3f, "and hardly brighter than four metres from it");
        }

        // ------------------------------------------------------------------ the dust of a blast

        [TestCase(0f)]
        [TestCase(0.1f)]
        [TestCase(0.35f)]
        [TestCase(-0.35f)]
        public void TheRingOfDust_HasNoGapWhereTheGroundRises(float rises)
        {
            var land = new Around { Rises = rises };
            Vec3 up = new Vec3(-rises, 1f, 0f).Normalized;
            for (int i = 0; i < 40; i++)
            {
                Vec3 way = BlastDust.Along(up, i * 0.157f);
                Assert.AreEqual(1f, way.Magnitude, 1e-4f);
                Assert.AreEqual(way.X * rises, way.Y, 1e-4f, "along the ground");
                Assert.AreEqual(1f, BlastDust.Free(land, way * 0.5f, way, 6.5f), $"way {i}");
            }
        }

        [Test]
        public void TheRingOfDust_GoesOverASwell_AndStopsAtAWall()
        {
            // Level where the bomb lay, and a tenth steeper farther on.
            Vec3 east = BlastDust.Along(new Vec3(0f, 1f, 0f), 0f);
            Assert.AreEqual(1f, BlastDust.Free(new Around { Rises = 0.1f }, Vec3.Zero, east, 5f));
            Assert.AreEqual(0.54f, BlastDust.Free(new Around { Wall = 3f }, Vec3.Zero, east, 5f), 0.01f);
            Assert.AreEqual(0f, BlastDust.Along(new Vec3(1f, 0.05f, 0f).Normalized, 1f).Y, "the side of a wall is no slope");
        }

        [Test]
        public void NoSectorOfTheRingOfDust_IsHeldBack()
        {
            for (float start = 0f; start < 1f; start += 0.01f)
            {
                float all = 0f;
                for (int i = 0; i < 100; i++)
                {
                    float least = 1f, most = 0f, sum = 0f;
                    for (int k = i; k < i + 5; k++)
                    {
                        float push = BlastDust.Push(k, start);
                        Assert.That(push, Is.InRange(0f, 1f));
                        least = Math.Min(least, push);
                        most = Math.Max(most, push);
                        sum += push;
                    }
                    Assert.Less(least, 0.5f, $"five neighbours from {i} on, from {start:0.00}: one of them stays behind");
                    Assert.Greater(most, 0.85f, "and one goes far");
                    Assert.AreEqual(2f / 3f, sum / 5f, 0.15f, "none of them is a clump or a gap");
                    all += sum / 500f;
                }
                Assert.AreEqual(2f / 3f, all, 0.02f, "as far as before on the whole");
            }
        }

        // ------------------------------------------------------------------ what a pyre leaves

        [Test]
        public void AHeapOfAsh_LiesOnTheSoot_AndEndsInTheGround()
        {
            Assert.Greater(AshHeap.Lies, AshHeap.Soot, "the soot under it does not cover it");
            float middle = 0f;
            int thin = 0, seen = 0;
            for (int i = 0; i < 360; i++)
            {
                float a = i * (float)Math.PI / 180f;
                float High(float r) => AshHeap.Height((float)Math.Cos(a) * AshHeap.HalfWidth * r, (float)Math.Sin(a) * r);
                Assert.Less(High(1f) * 0.85f + AshHeap.Lies, -0.015f, $"at {i} degrees its rim is under the ground");
                for (float r = 0f; r < 1f; r += 0.02f)
                {
                    float high = High(r);
                    if (r < 0.2f) middle += high / 3600f;
                    if (high + AshHeap.Lies <= 0f) continue;
                    seen++;
                    if (high < 0.012f) thin++;
                }
            }
            Assert.AreEqual(0.07f, middle, 0.015f, "it is some seven centimetres deep");
            Assert.Less(thin / (float)seen, 0.25f, "it is a heap and not a sheet");
        }

        [Test]
        public void AHeapOfAsh_IsNowhereAsBlackAsTheSoot()
        {
            for (float x = -0.5f; x <= 0.5f; x += 0.05f)
                for (float z = -1f; z <= 1f; z += 0.05f)
                {
                    float high = AshHeap.Height(x, z), shade = AshHeap.Shade(high, x, z);
                    if (high + AshHeap.Lies > 0f) Assert.That(shade, Is.InRange(0.19f, 0.41f), $"{x:0.00}, {z:0.00}");
                }
        }
    }
}
