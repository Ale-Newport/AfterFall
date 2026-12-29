using System;
using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Brows and lashes. Their hairs are thinner than a pixel from a step away on, so nothing is cut out: that left hard black bars
    /// and dots. Their pictures say how much hair there is in a place, and the skin shows through the rest.
    /// </summary>
    public static partial class CharacterModels
    {
        /// <summary>The mean colors of the hair textures; the brows that go with them are drawn without one of their own.</summary>
        private static readonly Dictionary<string, Color32> HairColors = new Dictionary<string, Color32>(StringComparer.Ordinal)
        {
            { "short01", new Color32(27, 27, 27, 255) }, { "short02", new Color32(75, 60, 50, 255) }, { "short03", new Color32(79, 51, 42, 255) },
            { "short04", new Color32(36, 36, 36, 255) }, { "bob01", new Color32(38, 31, 33, 255) }, { "bob02", new Color32(159, 151, 136, 255) },
            { "long01", new Color32(49, 29, 21, 255) }, { "braid01", new Color32(24, 19, 16, 255) }, { "ponytail01", new Color32(86, 58, 41, 255) },
            { "afro", new Color32(15, 8, 7, 255) }
        };

        private static readonly Color Lash = new Color(0.075f, 0.055f, 0.045f), PlainBrow = new Color(0.16f, 0.12f, 0.1f);

        /// <summary>Brows are darker than the hair of the head, and what is thin loses some of its strength at a distance.</summary>
        private const float BrowShade = 0.62f, FineStrength = 1.25f;

        /// <summary>After the skin, the hair and the sky, and before any glass.</summary>
        private const int FineQueue = 2600;

        private static void MatchBrows(Manifest m)
        {
            string hair = "";
            foreach (Part p in m.parts)
                if (p.kind == "hair")
                    foreach (string name in HairColors.Keys)
                        if (p.albedo.IndexOf(name, StringComparison.Ordinal) >= 0) hair = name;
            foreach (Part p in m.parts)
                if (p.kind == "lashes" && p.albedo.IndexOf("eyebrow", StringComparison.Ordinal) >= 0) p.hair = hair;
        }

        private static Material Fine(Part part, bool infected, string key)
        {
            bool brow = part.albedo.IndexOf("eyebrow", StringComparison.Ordinal) >= 0;
            Color color = !brow ? Lash : HairColors.TryGetValue(part.hair, out Color32 hair) ? (Color)hair * BrowShade : PlainBrow;
            if (infected && brow) color = Color.Lerp(color, new Color(0.2f, 0.19f, 0.17f), 0.35f);
            color.a = FineStrength;
            var m = new Material(Base(ref _cutout, "AfterfallCharacterCutout")) { name = "Character " + key, enableInstancing = true, renderQueue = FineQueue };
            var hairs = Resources.Load<Texture2D>(Folder + part.albedo);
            if (hairs != null) m.SetTexture("_BaseMap", hairs);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.15f);
            m.SetFloat("_Cutoff", 0.02f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            // The skin under them is what the ambient shade and everything else that reads the depth should find.
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            return m;
        }
    }
}
