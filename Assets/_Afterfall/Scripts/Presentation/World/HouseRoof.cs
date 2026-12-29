using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The same roof outline on a furnished home, its street shell and its skyline.</summary>
    internal static class HouseRoof
    {
        // How far the underside of the eaves lies below the edge of the tiles.
        private const float Under = 0.01f;

        // The boards along the eaves and up the gables: how high, and how far in front of the tiles' edge their middle and their face are.
        private const float Board = 0.2f, BoardOut = 0.012f, BoardFace = BoardOut + 0.015f;

        /// <summary>Tiles, the chimneys' masonry, the gables in the colour their mesh has now, and the painted timber under the eaves (<paramref name="joinery"/>); without
        /// <paramref name="detailed"/> only the outline and a closed underside.</summary>
        public static void Build(MeshBuilder tiles, MeshBuilder masonry, MeshBuilder gables, MeshBuilder joinery, float width, float depth, float eave,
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
            Color endColor = gables.Color;
            Eaves(joinery, a, b, c, d, left, right, hipped, detailed);
            gables.Color = endColor; // the skyline draws everything with one builder
            float shade = 0.74f + tint * 0.032f;
            tiles.Color = detailed ? new Color(shade, shade, shade) :
                (hipped ? new Color(0.35f, 0.19f, 0.12f) : new Color(0.17f, 0.19f, 0.21f));
            tiles.Quad(a, left, right, b);
            tiles.Quad(d, c, right, left);
            MeshBuilder ends = hipped ? tiles : gables;
            if (!hipped) ends.Color = endColor;
            ends.Tri(a, d, left);
            ends.Tri(b, right, c);
            if (!hipped && detailed)
            {
                // Down to the underside of the eaves: the sky would show through the slit under the gable.
                Vector3 down = Vector3.down * Under;
                ends.Quad(a + down, d + down, d, a);
                ends.Quad(c + down, b + down, b, c);
            }
            // Forward-facing gables break up suburban streets without changing any occupied room.
            // Their rear edges end inside the main roof. Use the same silhouette in the skyline mesh.
            if (hipped && (tint & 3) != 0)
            {
                float offset = width * 0.235f;
                float centre = (tint & 1) == 0 ? offset : -offset;
                Color roofColour = tiles.Color;
                CrossGable(tiles, gables, centre, z, eave, rise, roofColour, endColor, detailed);
                if ((tint & 3) == 3)
                    CrossGable(tiles, gables, -centre, z, eave, rise, roofColour, endColor, detailed);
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

        /// <summary>The boxed underside of the overhang, with a board along each eave and up each gable.</summary>
        private static void Eaves(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 left, Vector3 right, bool hipped, bool detailed)
        {
            m.Color = detailed ? new Color(0.62f, 0.6f, 0.55f, 0.55f) : new Color(0.3f, 0.29f, 0.27f);
            Vector3 down = Vector3.down * Under;
            m.Quad(a + down, b + down, c + down, d + down);
            if (!detailed) return;
            // Weathered paint: a brighter white was a row of bright dashes under every roof from the next street on, where a board is less than a pixel high.
            m.Color = new Color(0.4f, 0.385f, 0.34f);
            float x = b.x, z = c.z, y = a.y - Board * 0.5f + 0.02f;
            m.Box(new Vector3(0f, y, z + BoardOut), new Vector3(2f * x + 0.03f, Board, 0.03f));
            m.Box(new Vector3(0f, y, -z - BoardOut), new Vector3(2f * x + 0.03f, Board, 0.03f));
            if (hipped)
            {
                m.Box(new Vector3(x + BoardOut, y, 0f), new Vector3(0.03f, Board, 2f * z));
                m.Box(new Vector3(-x - BoardOut, y, 0f), new Vector3(0.03f, Board, 2f * z));
                return;
            }
            foreach (float end in new[] { -1f, 1f })
                foreach (Vector3 foot in new[] { new Vector3(end * x, a.y, -z), new Vector3(end * x, a.y, z) })
                {
                    Vector3 slope = (end < 0f ? left : right) - foot;
                    m.Box(foot + slope * 0.5f + new Vector3(end * BoardOut, -Board * 0.4f, 0f), new Vector3(0.03f, Board, slope.magnitude), Quaternion.LookRotation(slope));
                }
        }

        private static void CrossGable(MeshBuilder tiles, MeshBuilder gables, float centre, float z,
            float eave, float rise, Color roofColour, Color endColour, bool detailed)
        {
            // It stands on the board of the eaves, flush with its face. A hand's breadth farther out it hung in the air, open from below.
            const float halfWidth = 1.78f;
            float peak = rise * 0.73f, face = detailed ? z + BoardFace + 0.003f : z;
            var left = new Vector3(centre - halfWidth, eave, face);
            var right = new Vector3(centre + halfWidth, eave, face);
            var tip = new Vector3(centre, eave + peak, face);
            Vector3 back = Vector3.back * (face - z * 0.18f);
            tiles.Color = roofColour;
            tiles.Quad(left, tip, tip + back, left + back);
            tiles.Quad(tip, right, right + back, tip + back);
            gables.Color = endColour;
            gables.Tri(left, right, tip);
            if (!detailed) return;
            var vent = new Vector3(centre, eave + peak * 0.39f, face + 0.02f);
            gables.Color = new Color(0.25f, 0.22f, 0.19f);
            gables.Box(vent, new Vector3(0.58f, 0.45f, 0.06f));
            gables.Color = new Color(0.73f, 0.68f, 0.59f);
            for (int i = -1; i <= 1; i++)
                gables.Box(vent + new Vector3(0f, i * 0.12f, 0.045f), new Vector3(0.51f, 0.04f, 0.045f));
        }
    }
}
