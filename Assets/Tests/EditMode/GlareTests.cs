using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>People in the beam of a lamp by night: the curve of AfterfallGlare.hlsl with the exposure and the tones of the picture.</summary>
    public sealed class GlareTests
    {
        private static readonly string Shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", "AfterfallGlare.hlsl"));

        // DayNightCycle.GlareByNight, and the exposure of a clear night.
        private const float ByNight = 1.2f, Exposure = 2.14f;

        private static float Number(string pattern)
        {
            Match m = Regex.Match(Shader, pattern);
            Assert.IsTrue(m.Success, pattern);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static float Eased(float light, float bears = ByNight)
        {
            float soft = bears * Number(@"half soft = bears \* ([\d.]+)h"), knee = bears * Number(@"light - bears \* ([\d.]+)h"), most = bears * Number(@"over / soft\), bears \* ([\d.]+)h\)");
            light = Math.Min(light, 1000f);
            float over = Math.Max(0f, light - knee);
            return light - over + Math.Min(soft * (float)Math.Log(1f + over / soft), most);
        }

        /// <summary>The light on a spot that is turned from the lamp by an angle (degrees).</summary>
        private static float Body(float lamp, float turned)
        {
            float facing = (float)Math.Cos(turned * Math.PI / 180.0), light = Math.Min(lamp * facing, 1000f), held = Eased(light);
            return held * (1f - Number(@"held \*= 1\.0h - ([\d.]+)h \* lost \* \(1\.0h - AfterfallStraight\(inputData\)\)") * (1f - held / light) * (1f - facing));
        }

        /// <summary>How light grey of an albedo is on the screen (0 to 1).</summary>
        private static float Shown(float light, float albedo)
        {
            // Grey through the fit of ACES that the pipeline's tone mapping uses.
            float v = light * albedo * Exposure, c = Math.Max(0f, Math.Min(1f, (v * (v + 0.0245786f) - 0.000090537f) / (v * (0.983729f * v + 0.4329510f) + 0.238081f)));
            return 1.055f * (float)Math.Pow(c, 1.0 / 2.4) - 0.055f;
        }

        [Test]
        public void MoreLightIsAlwaysLighter_AndWeakLightIsLeftAlone()
        {
            Assert.AreEqual(0.5f, Eased(0.5f), 1e-5f, "a room by candlelight");
            float last = 0f;
            for (float light = 0.1f; light < 45f; light *= 1.15f)
            {
                float now = Eased(light);
                Assert.Greater(now, last * 1.005f, $"at {light:0.0}");
                last = now;
            }
            Assert.GreaterOrEqual(Eased(900f), last);
        }

        // The survivor's torch (245 cd) at three and six metres, and headlights a car's length away.
        [TestCase(27f)]
        [TestCase(6.8f)]
        [TestCase(12f)]
        public void ABodyKeepsItsShape_InTheBeam(float lamp)
        {
            foreach (float albedo in new[] { 0.12f, 0.25f, 0.45f })
            {
                float brow = Shown(Body(lamp, 0f), albedo), cheek = Shown(Body(lamp, 45f), albedo), rim = Shown(Body(lamp, 70f), albedo);
                TestContext.WriteLine($"{lamp} on {albedo}: {brow:0.00} {cheek:0.00} {rim:0.00}");
                Assert.Greater(brow - cheek, 0.035f, $"albedo {albedo}: what is turned away by half a right angle is darker");
                Assert.Greater(cheek - rim, 0.055f, $"albedo {albedo}: and the rim darker still");
                Assert.Greater(rim, 0.2f, $"albedo {albedo}: without a black line round the body");
            }
        }

        // A fire beside somebody, a lamp behind their shoulder: what counts is how a spot is turned to the lamp, wherever one looks from.
        [TestCase(5f)]
        [TestCase(12f)]
        [TestCase(27f)]
        [TestCase(100f)]
        public void WhatFacesALampIsLighterThanWhatItGrazes(float lamp)
        {
            float last = Shown(Body(lamp, 75f), 0.25f);
            for (float turned = 60f; turned >= 0f; turned -= 15f)
            {
                float now = Shown(Body(lamp, turned), 0.25f);
                Assert.Greater(now, last, $"turned away by {turned} degrees");
                last = now;
            }
        }

        [Test]
        public void WhoeverComesNearerToALamp_IsNotDarkerForIt()
        {
            foreach (float turned in new[] { 0f, 30f, 60f, 75f })
            {
                float most = 0f;
                for (float lamp = 2f; lamp < 300f; lamp *= 1.3f)
                {
                    float now = Shown(Body(lamp, turned), 0.25f);
                    Assert.Greater(now, most - 0.02f, $"{lamp:0.0}, turned away by {turned} degrees");
                    most = Math.Max(most, now);
                }
            }
        }

        [Test]
        public void NobodyIsBurntOut_HoweverNearTheLamp()
        {
            foreach (float lamp in new[] { 27f, 60f, 245f, 2000f })
                Assert.Less(Shown(Body(lamp, 0f), 0.4f), 0.92f, $"light skin at {lamp}");
        }

        /// <summary>What the curve does to the light on a paint of this color (linear), channel by channel as in the shader.</summary>
        private static float[] Painted(float lamp, float red, float green, float blue)
        {
            StringAssert.Contains("half3 own = max(0.02h, albedo * max(1.0h, 0.04h / max(0.001h, max(max(albedo.r, albedo.g), albedo.b))));", Shader);
            float raised = Math.Max(1f, 0.04f / Math.Max(0.001f, Math.Max(red, Math.Max(green, blue))));
            // The light a color takes back is its own share of the lamp's: strong light held back alike leaves the paint its color.
            float Lit(float paint) => Eased(Math.Min(paint * lamp / Math.Max(0.02f, paint * raised), 1000f)) * Math.Max(0.02f, paint * raised);
            return new[] { Lit(red), Lit(green), Lit(blue) };
        }

        [Test]
        public void DarkPaintKeepsItsColorUnderALamp()
        {
            foreach (float lamp in new[] { 5f, 12f, 30f, 100f })
            {
                // The green post of a street lamp, and dark blue cloth.
                float[] post = Painted(lamp, 0.022f, 0.047f, 0.033f), cloth = Painted(lamp, 0.02f, 0.03f, 0.075f);
                TestContext.WriteLine($"{lamp}: the post {post[0]:0.000} {post[1]:0.000} {post[2]:0.000}, the cloth {cloth[0]:0.000} {cloth[1]:0.000} {cloth[2]:0.000}");
                Assert.Greater(post[1] / post[0], 1.6f, $"at {lamp}: a green post is green, not grey");
                Assert.Greater(cloth[2] / cloth[0], 2f, $"at {lamp}: blue cloth is blue");
            }
        }

        [Test]
        public void TheSunIsNoGlare()
        {
            for (float sun = 0.2f; sun <= 2f; sun += 0.1f) Assert.AreEqual(sun, Eased(sun, ByNight + 3f * sun), 1e-5f, $"a sun of {sun:0.0}");
        }
    }
}
