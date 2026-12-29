using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Afterfall.Tests.EditMode;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// What a shop window seen along its wall finds of the street in the picture of the frame before: AfterfallSeenHit of
    /// AfterfallSeen.hlsl, reckoned here with its numbers for a wall, a sidewalk and a car parked before it.
    /// </summary>
    public sealed class MirrorSearchTests
    {
        // Half the size of the screen, as AirLight.cs keeps it. The eye looks along the street; the wall stands on its left.
        private const int Width = 800, Height = 450;
        private const float Eye = 1.85f, Wall = -4.18f, Up = 0.52f, Side = Up * Width / Height;

        private static readonly string Shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", "AfterfallSeen.hlsl"));
        private static readonly int Steps = (int)Number(@"i < (\d+); i\+\+\)\s*\{\s*float3 at"), Between = (int)Number(@"n < (\d+) && found"), Halvings = (int)Number(@"k < (\d+); k\+\+");
        private static readonly float First = Number(@"float t = ([\d.]+), before"), Wider = Number(@"t \*= ([\d.]+);"), Thick = Number(@"behind < ([\d.]+) \+ \(t - before\)"), Slack = Number(@"min\(([\d.]+) \* away \* away");

        private static float Number(string pattern)
        {
            Match m = Regex.Match(Shader, pattern);
            Assert.IsTrue(m.Success, pattern);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // How far a ray gets to the ground or the car: 0.6 m from the curb, 1.7 m wide, 4.5 m long.
        private static float Cast(float x, float y, float z, float dx, float dy, float dz, out bool car)
        {
            float ground = dy < -1e-6f ? -y / dy : float.MaxValue, near = 0f, far = float.MaxValue;
            void Between(float from, float way, float low, float high)
            {
                float a = (low - from) / way, b = (high - from) / way;
                near = Math.Max(near, Math.Min(a, b));
                far = Math.Min(far, Math.Max(a, b));
            }
            Between(x, dx == 0f ? 1e-9f : dx, -0.6f, 1.1f);
            Between(y, dy == 0f ? 1e-9f : dy, 0f, 1.4f);
            Between(z, dz == 0f ? 1e-9f : dz, 6f, 10.5f);
            car = near <= far && near < ground;
            return car ? near : ground;
        }

        // The picture's distance along the view where a point of the street would be drawn; below zero outside it.
        private static float Drawn(float x, float y, float z)
        {
            float u = x / z / Side * 0.5f + 0.5f, v = (y - Eye) / z / Up * 0.5f + 0.5f;
            if (z < 0.05f || u <= 0f || v <= 0f || u >= 1f || v >= 1f) return -1f;
            float across = (((int)(u * Width) + 0.5f) / Width * 2f - 1f) * Side, upwards = (((int)(v * Height) + 0.5f) / Height * 2f - 1f) * Up;
            float far = Cast(0f, Eye, 0f, across, upwards, 1f, out _);
            return across * far < Wall ? Wall / across : Math.Min(far, 60000f);
        }

        private static float Behind(float x, float y, float z, out bool outside)
        {
            float drawn = Drawn(x, y, z);
            outside = drawn < 0f;
            return z - Math.Min(Slack * z * z, 2f) - drawn;
        }

        private static float Found(float y, float z, float dx, float dy, float dz, int between)
        {
            float t = First, before = 0f, found = 0f;
            bool open = true;
            for (int i = 0; i < Steps; i++)
            {
                float behind = Behind(Wall + dx * t, y + dy * t, z + dz * t, out bool outside);
                if (outside) break;
                if (behind > 0f && behind < Thick + (t - before) * 1.4f)
                {
                    found = t;
                    break;
                }
                if (behind > 0f && open)
                {
                    float front = before, back = t;
                    for (int n = 0; n < between && found <= 0f; n++)
                    {
                        float middle = 0.5f * (front + back), past = Behind(Wall + dx * middle, y + dy * middle, z + dz * middle, out _);
                        if (past <= 0f) front = middle;
                        else if (past < Thick + (middle - front) * 1.4f) found = middle;
                        else back = middle;
                    }
                    if (found > 0f)
                    {
                        before = front;
                        break;
                    }
                }
                open = behind <= 0f;
                before = t;
                t *= Wider;
            }
            for (int k = 0; k < Halvings && found > 0f; k++)
            {
                float middle = 0.5f * (before + found);
                if (Behind(Wall + dx * middle, y + dy * middle, z + dz * middle, out _) > 0f) found = middle;
                else before = middle;
            }
            return found;
        }

        // How high up the pane, metres over the street, the sidewalk is mirrored without a gap, z metres along the wall.
        private static float Edge(float z, int between)
        {
            float top = 0.5f;
            for (float y = 0.5f; y < 1.4f; y += 0.005f)
            {
                float length = (float)Math.Sqrt(Wall * Wall + (y - Eye) * (y - Eye) + z * z), dx = -Wall / length, dy = (y - Eye) / length, dz = z / length;
                float t = Cast(Wall, y, z, dx, dy, dz, out bool car), found = Found(y, z, dx, dy, dz, between);
                if (car || Math.Abs(found - t) > 0.2f * t) break;
                top = y;
            }
            return top;
        }

        // The largest jump of that edge from one hand's breadth of the wall to the next, and how much it climbs again farther along.
        private static (float Jump, float Climb) Ragged(int between)
        {
            float jump = 0f, climb = 0f, last = Edge(6f, between), least = last;
            for (float z = 6.05f; z < 16f; z += 0.05f)
            {
                float now = Edge(z, between);
                jump = Math.Max(jump, Math.Abs(now - last));
                climb = Math.Max(climb, now - least);
                least = Math.Min(least, now);
                last = now;
            }
            return (jump, climb);
        }

        [Test]
        public void TheMirroredSidewalkEndsInAnEvenLineBesideAParkedCar()
        {
            (float jump, float climb) = Ragged(Between);
            (float jumpBefore, float climbBefore) = Ragged(0);
            TestContext.WriteLine($"Jumps of {jump * 100f:0.0} cm, climbs again by {climb * 100f:0.0}; without the look between two steps {jumpBefore * 100f:0.0} and {climbBefore * 100f:0.0}");
            Assert.Greater(jumpBefore, 0.06f, "the steps this is about");
            // One row of the picture is 3 cm of the pane; the panes blend over more than that.
            Assert.Less(jump, 0.035f);
            Assert.Less(climb, 0.035f);
        }

        [Test]
        public void OnPaintALitSignIsNoHeapOfBlocks()
        {
            // The mean of thirteen places: one more of them on a letter of a sign must not be a step one sees. As CarMirror calls it.
            string car = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", "AfterfallCarLight.hlsl"));
            Match m = Regex.Match(car, @"AfterfallSeenSoftly\(positionWS \+ normalWS \* 0\.04, ray, 1\.0, lerp\(([\d.]+)h, ([\d.]+)h, \(half\)_AfterfallCity\.x\), true\);");
            Assert.IsTrue(m.Success);
            float Step(float most)
            {
                // Paint at night, and the share of its mirror at a flat angle.
                const float share = 0.3f * 0.7f;
                float more = Math.Min(3f, most) / 13f * share;
                return PictureModel.Shown(0.045 + more, 0.035 + more, 0.015 + more, PictureModel.Street).X - PictureModel.Shown(0.045, 0.035, 0.015, PictureModel.Street).X;
            }
            float day = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), night = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            TestContext.WriteLine($"One place more: {Step(day):0.0} levels of 255 as by day, {Step(night):0.0} at night");
            Assert.Greater(Step(day), 25f, "the blocks this is about");
            Assert.Less(Step(night), 12f);
            Assert.Greater(night, 0.4f, "a lit window still shows as it is");
        }

        [Test]
        public void PanesReadThePictureSoftly()
        {
            string wet = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", "AfterfallWet.hlsl"));
            StringAssert.Contains("half4 seen = half4(0.0h, 0.0h, 0.0h, 0.0h);", wet);
            StringAssert.Contains("if (seeks > 0.0h) seen = AfterfallSeenSoftly(positionWS + normalWS * 0.04, ray, 0.5);", wet);
            string pane = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Resources", "HousePane.shader"));
            StringAssert.Contains("AfterfallPolishedBy(painted || input.color.g > 0.5h ? 1.0h : 0.0h", pane);
        }
    }
}
