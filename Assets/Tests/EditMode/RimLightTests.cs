using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The edge of bare skin in the shade against the skin beside it: URP's light of the surroundings with what AfterfallCharacter.shader takes from it.</summary>
    public sealed class RimLightTests
    {
        private static readonly string Shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", "AfterfallCharacter.shader"));

        private static float[] Numbers(string pattern)
        {
            Match m = Regex.Match(Shader, pattern);
            Assert.IsTrue(m.Success, pattern);
            var all = new float[m.Groups.Count - 1];
            for (int i = 0; i < all.Length; i++) all[i] = float.Parse(m.Groups[i + 1].Value, CultureInfo.InvariantCulture);
            return all;
        }

        private static float Step(float from, float to, float x)
        {
            float t = Math.Max(0f, Math.Min(1f, (x - from) / (to - from)));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Skin under a sky as bright as white paper, seen <paramref name="facing"/> (cosine) while its mirrored ray climbs by
        /// <paramref name="up"/>. repaired: without the sky that is not there.
        /// </summary>
        private static float Skin(float albedo, float smoothness, float facing, float up, bool repaired)
        {
            facing = Math.Max(facing, Numbers(@"max\(0\.0h, ([\d.]+)h - dot\(outwards, towardsEye\)\)")[0]);
            float rough = (1f - smoothness) * (1f - smoothness), grazing = (float)Math.Pow(1f - facing, 4);
            float mirrors = (0.04f + (Math.Min(1f, smoothness + 0.04f) - 0.04f) * grazing) / (rough * rough + 1f), lit = albedo * 0.96f + mirrors;
            if (!repaired) return lit;
            float[] level = Numbers(@"smoothstep\(([\d.]+)h, ([\d.]+)h, grazing\) \* smoothstep\(([\d.]+)h, ([\d.]+)h, ray\.y\)");
            float left = Numbers(@"sky - inputData\.bakedGI \* ([\d.]+)h")[0];
            return lit - (1f - left) * mirrors * Step(level[0], level[1], grazing) * Step(level[2], level[3], up);
        }

        // Fair, dark, and the grey, smoother skin of the infected.
        [TestCase(0.45f, 0.32f)]
        [TestCase(0.12f, 0.32f)]
        [TestCase(0.3f, 0.42f)]
        public void NoWhiteLineRunsAlongTheEdgeOfSkinInTheShade(float albedo, float smoothness)
        {
            float beside = Skin(albedo, smoothness, 0.6f, 0f, true), edge = Skin(albedo, smoothness, 0f, 0f, true), before = Skin(albedo, smoothness, 0f, 0f, false);
            Assert.Less(edge - beside, 0.05f, "brighter than the skin beside it, as a share of the sky");
            Assert.Less(edge - beside, (before - beside) * 0.35f, "against the whole sky");
            Assert.GreaterOrEqual(edge, albedo * 0.96f, "nor is a dark line drawn there");
        }

        [Test]
        public void TheSkinDarkensNowhereAtOnce()
        {
            float last = Skin(0.45f, 0.42f, 1f, 0f, true);
            for (float facing = 0.99f; facing >= 0f; facing -= 0.01f)
            {
                float now = Skin(0.45f, 0.42f, facing, 0f, true);
                Assert.Less(Math.Abs(now - last), 0.01f, $"at {facing:0.00}");
                last = now;
            }
        }

        [Test]
        public void AShoulderUnderTheOpenSkyKeepsItsLight()
        {
            Assert.AreEqual(Skin(0.45f, 0.32f, 0.2f, 0.6f, false), Skin(0.45f, 0.32f, 0.2f, 0.6f, true), 1e-4f);
        }
    }
}
