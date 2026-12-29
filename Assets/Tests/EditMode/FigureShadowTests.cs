using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The shadows of people begin at their shoes: what the shadow map's bias leaves of a leg, reckoned from the settings and the shader.</summary>
    public sealed class FigureShadowTests
    {
        // Of the character models with their trousers, in metres.
        private const float Ankle = 0.048f, Calf = 0.06f;

        private static string Root => Path.Combine(TestSupport.ScriptsDirectory(), "..");

        private static float Number(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern);
            Assert.IsTrue(m.Success, pattern);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // Half the width that a camera of 60 degrees and 16:9 needs of the sun's first shadow map: the sphere round the first slice of its view.
        private static float FirstSphere(float far)
        {
            double up = Math.Tan(Math.PI / 6), side = up * 16 / 9, k = up * up + side * side, centre = Math.Min(far, far * 0.5 * (1 + k));
            return (float)Math.Max(centre, Math.Sqrt((far - centre) * (far - centre) + far * far * k));
        }

        [TestCase("PC_RPAsset")]
        [TestCase("Ultra_RPAsset")]
        [TestCase("Medium_RPAsset")]
        [TestCase("Mobile_RPAsset", TestName = "ALegKeepsMostOfItsShadow(Low)")]
        public void ALegKeepsMostOfItsShadow(string settings)
        {
            string asset = File.ReadAllText(Path.Combine(Root, "Settings", settings + ".asset")), shader = File.ReadAllText(Path.Combine(Root, "Shaders", "AfterfallCharacter.shader"));
            float distance = Number(asset, @"m_ShadowDistance: ([\d.]+)"), bias = Number(asset, @"m_ShadowNormalBias: ([\d.]+)");
            int cascades = (int)Number(asset, @"m_ShadowCascadeCount: (\d)");
            float split = cascades == 4 ? Number(asset, @"m_Cascade4Split: \{x: ([\d.]+)") : cascades == 3 ? Number(asset, @"m_Cascade3Split: \{x: ([\d.]+)") : cascades == 2 ? Number(asset, @"m_Cascade2Split: ([\d.]+)") : 1f;
            float map = Number(asset, @"m_MainLightShadowmapResolution: (\d+)") / (cascades > 1 ? 2f : 1f);
            // ShadowUtils.GetShadowBias: in texels, times the radius of the medium filter where shadows are soft.
            float full = bias * 2f * FirstSphere(distance * split) / map * (Number(asset, @"m_SoftShadowsSupported: (\d)") > 0f ? 2.5f : 1f);
            const string rule = @"float inset = max\(([\d.]+) \* _ShadowBias\.y, -([\d.]+)\)";
            float most = float.Parse(Regex.Match(shader, rule).Groups[2].Value, CultureInfo.InvariantCulture), inset = Math.Min(most, full * Number(shader, rule));
            Assert.Greater(full, inset * 3f, $"{settings}: URP's own shadow pass takes {full * 100f:0.0} cm");
            Assert.Greater(Ankle - inset, Ankle * 0.7f, $"{settings}: {inset * 100f:0.0} cm go from each side of an ankle");
            Assert.Greater(Calf - inset, Calf * 0.8f, settings);
            // Further off, where the texels of the next maps are larger, no more than that is taken.
            Assert.Greater(Ankle - most, Ankle * 0.7f, settings);
        }
    }
}
