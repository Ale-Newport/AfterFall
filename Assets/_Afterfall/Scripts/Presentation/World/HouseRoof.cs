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
            if (!detailed) return;
            masonry.Color = new Color(0.63f, 0.46f, 0.37f);
            int stacks = Mathf.Max(1, Mathf.RoundToInt(width / 9f));
            for (int i = 0; i < stacks; i++)
            {
                float cx = Mathf.Lerp(-ridge, ridge, (i + 0.5f) / stacks);
                var stack = new Vector3(cx, eave + rise + 0.12f, -0.48f);
                masonry.Box(stack, new Vector3(0.85f, 1.2f, 0.56f));
                masonry.Box(stack + Vector3.up * 0.62f, new Vector3(0.97f, 0.12f, 0.68f));
            }
        }
    }
}
