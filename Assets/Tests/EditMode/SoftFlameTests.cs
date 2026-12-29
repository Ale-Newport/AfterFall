using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>How a tongue of flame ends where its card cuts a body, a log or the ground, reckoned with the numbers of Flames.shader.</summary>
    public sealed class SoftFlameTests
    {
        // A tongue is about five times as bright as white paper; below a twentieth of that nobody sees an edge.
        private const float Bright = 5f, Edge = 0.25f;

        private static float Hidden(float behind, float height)
        {
            string shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Resources", "Flames.shader"));
            Match m = Regex.Match(shader, @"float soft = clamp\(size\.y \* ([\d.]+), ([\d.]+), ([\d.]+)\);\s*hidden = smoothstep\(0\.0, soft, behind - input\.positionCS\.w\);");
            Assert.IsTrue(m.Success, "the fade of Flames.shader");
            float Number(int i) => float.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
            float t = Math.Max(0f, Math.Min(1f, behind / Math.Max(Number(2), Math.Min(Number(3), height * Number(1)))));
            return t * t * (3f - 2f * t);
        }

        [TestCase(0.05f)]
        [TestCase(0.3f)]
        [TestCase(1.2f)]
        public void AFlameEndsInNothingWhereItMeetsABody(float height)
        {
            Assert.AreEqual(0f, Hidden(0f, height));
            Assert.Less(Hidden(0.01f, height) * Bright, Edge, "a centimeter before it");
            float last = 0f;
            for (float behind = 0.005f; behind < 0.2f; behind += 0.005f)
            {
                float now = Hidden(behind, height);
                Assert.Less((now - last) * Bright, 0.4f, $"{behind * 100f:0.0} cm before it");
                last = now;
            }
        }

        [Test]
        public void ALowFireStillBurnsBeforeWhatStandsBehindIt()
        {
            // A dying tongue over the ground it stands on, seen from 30 degrees above; the flames of a hearth before its back.
            Assert.Greater(Hidden(0.06f / 0.5f, 0.12f), 0.95f);
            Assert.Greater(Hidden(0.15f, 0.62f), 0.95f);
        }
    }
}
