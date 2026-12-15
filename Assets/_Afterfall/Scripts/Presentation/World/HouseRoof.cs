using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The same roof outline on a furnished home, its street shell and its skyline.</summary>
    internal static class HouseRoof
    {
        public static void Build(MeshBuilder tiles, MeshBuilder masonry, float width, float depth, float eave,
            bool hipped, int tint, bool detailed)
        {
            float x = width * 0.5f + 0.22f, z = depth * 0.5f + 0.22f;
            float rise = Mathf.Min(3.8f, z * (0.46f + (tint % 3) * 0.055f));
            float ridge = hipped ? x - Mathf.Min(x * 0.72f, z * 0.8f) : x;
            var left = new Vector3(-ridge, eave + rise, 0f);
            var right = new Vector3(ridge, eave + rise, 0f);
            var a = new Vector3(-x, eave, -z);
            var b = new Vector3(x, eave, -z);
            var c = new Vector3(x, eave, z);
            var d = new Vector3(-x, eave, z);
            Color endColor = masonry.Color;
            float shade = 0.74f + tint * 0.032f;
            tiles.Color = detailed ? new Color(shade, shade, shade) :
                (hipped ? new Color(0.35f, 0.19f, 0.12f) : new Color(0.17f, 0.19f, 0.21f));
            tiles.Quad(a, left, right, b);
            tiles.Quad(d, c, right, left);
            MeshBuilder ends = hipped ? tiles : masonry;
            if (!hipped) ends.Color = endColor;
            ends.Tri(a, d, left);
            ends.Tri(b, right, c);
            // Forward-facing gables break up suburban streets without changing any occupied room.
            // Their rear edges end inside the main roof. Use the same silhouette in the skyline mesh.
            if (hipped && (tint & 3) != 0)
            {
                float offset = width * 0.235f;
                float centre = (tint & 1) == 0 ? offset : -offset;
                Color roofColour = tiles.Color;
                CrossGable(tiles, masonry, centre, z, eave, rise, roofColour, endColor, detailed);
                if ((tint & 3) == 3)
                    CrossGable(tiles, masonry, -centre, z, eave, rise, roofColour, endColor, detailed);
            }
            if (!detailed) return;
            masonry.Color = new Color(0.63f, 0.46f, 0.37f);
            int stacks = Mathf.Max(1, Mathf.RoundToInt(width / 9f));
            for (int i = 0; i < stacks; i++)
            {
                float cx = Mathf.Lerp(-ridge, ridge, (i + 0.5f) / stacks);
                var stack = new Vector3(cx, eave + rise + 0.12f, -0.48f);
                masonry.Box(stack, new Vector3(0.85f, 1.2f, 0.56f));
                masonry.Box(stack + Vector3.up * 0.62f, new Vector3(0.97f, 0.12f, 0.68f));
                for (int pot = -1; pot <= 1; pot += 2)
                {
                    Vector3 foot = stack + new Vector3(pot * 0.23f, 0.68f, 0f);
                    masonry.Cylinder(foot, foot + Vector3.up * 0.35f, 0.13f, 0.11f, 6);
                }
            }
        }

        private static void CrossGable(MeshBuilder tiles, MeshBuilder masonry, float centre, float z,
            float eave, float rise, Color roofColour, Color endColour, bool detailed)
        {
            const float halfWidth = 1.78f;
            float peak = rise * 0.73f;
            var left = new Vector3(centre - halfWidth, eave, z + 0.18f);
            var right = new Vector3(centre + halfWidth, eave, z + 0.18f);
            var tip = new Vector3(centre, eave + peak, z + 0.18f);
            var back = Vector3.back * (z * 0.82f + 0.18f);
            tiles.Color = roofColour;
            tiles.Quad(left, tip, tip + back, left + back);
            tiles.Quad(tip, right, right + back, tip + back);
            masonry.Color = endColour;
            masonry.Tri(left, right, tip);
            if (!detailed) return;
            var vent = new Vector3(centre, eave + peak * 0.39f, z + 0.20f);
            masonry.Color = new Color(0.25f, 0.22f, 0.19f);
            masonry.Box(vent, new Vector3(0.58f, 0.45f, 0.06f));
            masonry.Color = new Color(0.73f, 0.68f, 0.59f);
            for (int i = -1; i <= 1; i++)
                masonry.Box(vent + new Vector3(0f, i * 0.12f, 0.045f), new Vector3(0.51f, 0.04f, 0.045f));
        }
    }
}
