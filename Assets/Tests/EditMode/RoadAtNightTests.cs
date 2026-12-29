using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>
    /// A dry road after dark in the headlights of a waiting car, reckoned with the road's own texture, the pipeline's formula for
    /// light and the numbers of AfterfallTerrain.hlsl: a road with dark cracks, and no crumpled leather with bright ones.
    /// </summary>
    public sealed class RoadAtNightTests
    {
        private static readonly string Shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", "AfterfallTerrain.hlsl"));
        private static TerrainMaps _road;

        private static TerrainMaps Road()
        {
            if (_road != null) return _road;
            TerrainMaps m = TerrainSurfaces.Layers[TerrainSurfaces.Asphalt].Generate(TerrainSurfaces.Resolution);
            m.LevelOut(0.8f);
            return _road = m;
        }

        private static float Number(string name)
        {
            Match m = Regex.Match(Shader, @"#define " + name + @" ([\d.]+)");
            Assert.IsTrue(m.Success, name);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        /// <summary>What comes from a point to the eye, plain and as shine, for a light of strength 1 there (BRDF.hlsl, Lighting.hlsl).</summary>
        private static (double Plain, double Shine) Lit(Vector3 normal, Vector3 toLamp, Vector3 toEye, double albedo, double smoothness)
        {
            Vector3 half = Vector3.Normalize(toLamp + toEye);
            double nl = Math.Max(0.0, Vector3.Dot(normal, toLamp)), nh = Math.Max(0.0, Vector3.Dot(normal, half)), lh = Math.Max(0.0, Vector3.Dot(toLamp, half));
            double rough = Math.Max((1.0 - smoothness) * (1.0 - smoothness), 0.0078125), rough2 = rough * rough, d = nh * nh * (rough2 - 1.0) + 1.00001;
            return (albedo * 0.96 * nl, 0.04 * nl * rough2 / (d * d * Math.Max(0.1, lh * lh) * (rough * 4.0 + 2.0)));
        }

        private struct Look
        {
            /// <summary>Means of the plain light and the shine.</summary>
            public double Plain, Shine;

            /// <summary>How much the light, and the colour alone, differ from place to place (share of the mean).</summary>
            public double Contrast, Colour;

            /// <summary>The mean light of the darkest hundredth (the cracks) and of the smoothest one (oil), as a share of the mean.</summary>
            public double Cracks, Oil;
        }

        /// <summary>
        /// Six metres of road between an eye and a lamp a metre up, so many metres before the patch (or behind the eye, where it is negative).
        /// A pixel sees four texels, as the road lies flat before the eye.
        /// </summary>
        private static Look See(float lamp, float lampUp, float eye, bool night)
        {
            TerrainMaps m = Road();
            const int run = 4;
            int size = m.Size, n = 0;
            float strength = TerrainSurfaces.Layers[TerrainSurfaces.Asphalt].NormalScale, level = night ? Number("GROUND_NIGHT_LEVEL") : 0f, gloss = night ? Number("GROUND_NIGHT_GLOSS") : 1f;
            Vector3 toLamp = Vector3.Normalize(new Vector3(0f, lampUp, lamp)), toEye = Vector3.Normalize(new Vector3(0f, 1.7f, -eye));
            var pixels = new (double Light, double Colour, double Smooth)[size * size / run];
            var look = new Look();
            for (int y = 0; y < size; y += run)
                for (int x = 0; x < size; x++)
                {
                    double nx = 0, ny = 0, colour = 0, smooth = 0;
                    for (int k = 0; k < run; k++)
                    {
                        int o = ((y + k) * size + x) * 4;
                        nx += m.Normal[o] / run;
                        ny += m.Normal[o + 1] / run;
                        colour += (m.Color[o] * 0.2126 + m.Color[o + 1] * 0.7152 + m.Color[o + 2] * 0.0722) / run;
                        smooth += m.Color[o + 3] / run;
                    }
                    Vector3 normal = Vector3.Normalize(Vector3.Lerp(Vector3.Normalize(new Vector3((float)nx * strength, 1f, (float)ny * strength)), Vector3.UnitY, level));
                    (double plain, double shine) = Lit(normal, toLamp, toEye, colour, Math.Min(smooth, gloss));
                    look.Plain += plain / pixels.Length;
                    look.Shine += shine / pixels.Length;
                    pixels[n++] = (plain + shine, colour, smooth);
                }
            double mean = look.Plain + look.Shine, tone = pixels.Average(p => p.Colour);
            look.Contrast = Math.Sqrt(pixels.Average(p => (p.Light / mean - 1.0) * (p.Light / mean - 1.0)));
            look.Colour = Math.Sqrt(pixels.Average(p => (p.Colour / tone - 1.0) * (p.Colour / tone - 1.0)));
            look.Cracks = pixels.OrderBy(p => p.Colour).Take(n / 100).Average(p => p.Light) / mean;
            look.Oil = pixels.OrderByDescending(p => p.Smooth).Take(n / 100).Average(p => p.Light) / mean;
            TestContext.WriteLine($"lamp {lampUp} m up {lamp} m on, eye {eye} m off, night {night}: plain {look.Plain:0.0000}, shine {look.Shine:0.0000}, contrast {look.Contrast:0.00} (colour {look.Colour:0.00}), cracks {look.Cracks:0.00}, oil {look.Oil:0.00}");
            return look;
        }

        [TestCase(6f, 8f)]
        [TestCase(12f, 6f)]
        [TestCase(20f, 5f)]
        public void InOncomingHeadlights_ItIsARoadAndNoCrumpledLeather(float lamp, float eye)
        {
            Look bare = See(lamp, 1f, eye, false), road = See(lamp, 1f, eye, true);
            Assert.Greater(bare.Contrast, bare.Colour * 2.0, "with all its relief the grain stands out");
            Assert.Less(road.Contrast, road.Colour * 1.8, "no more than its colours by day");
            Assert.Less(road.Contrast, bare.Contrast * 0.45);
            Assert.Less(road.Cracks, 0.95, "cracks are dark");
            Assert.Less(road.Oil, 1.15, "and a spot of oil is no lamp");
            Assert.Greater(road.Shine, road.Plain * 0.7, "yet the light still lies before the car as a patch for whoever faces it");
        }

        [Test]
        public void InTheSurvivorsOwnLights_AndUnderAStreetLamp_ItLooksAsBefore()
        {
            foreach ((float lamp, float up) in new[] { (-6f, 1f), (-14f, 1f), (3f, 7f), (12f, 7f) })
            {
                Look before = See(lamp, up, 6f, false), now = See(lamp, up, 6f, true);
                Assert.AreEqual(1.0, (now.Plain + now.Shine) / (before.Plain + before.Shine), 0.12, $"as bright, {lamp} m on");
                Assert.Less(now.Cracks, 0.95, "with the same dark cracks");
            }
        }

        [Test]
        public void AWetRoad_StaysAsItWas()
        {
            // By day (no lamp of the city burns) and from a quarter wet on nothing is taken away.
            StringAssert.Contains("saturate(_AfterfallCity.x * 2.0) * saturate(1.0 - _AfterfallWet * 4.0)", Shader);
            string pass = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", "AfterfallTerrain.shader"));
            Assert.Greater(pass.IndexOf("AfterfallNightRoad(facing, road", StringComparison.Ordinal), pass.IndexOf("AfterfallWetGround(input", StringComparison.Ordinal));
        }
    }
}
