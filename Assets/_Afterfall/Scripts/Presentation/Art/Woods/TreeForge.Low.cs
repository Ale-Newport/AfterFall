using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    // What covers the floor of a wood in patches of two or three metres: ferns, bilberries, long grass and small stones.
    public static partial class TreeForge
    {
        private const float PatchReach = 1.3f;

        /// <summary>A place in a patch, evenly spread from its middle to its rim.</summary>
        private static Vector3 InPatch(int seed, int i, int many, float reach)
        {
            float a = i * 2.39996f + Roll(seed, i, 101) * 0.9f;
            return Flat(a) * (reach * MathF.Sqrt((i + 0.35f + 0.5f * Roll(seed, i, 102)) / many));
        }

        // Crowns of arching fronds, the outer ones almost on the ground.
        private static void Ferns(TreeModel t, int seed, int v, int level)
        {
            int crowns = v == 0 ? 6 : v == 1 ? 4 : 8, fronds = level == 0 ? 11 : 6;
            float size = v == 0 ? 0.86f : v == 1 ? 1.1f : 0.68f;
            for (int c = 0; c < crowns; c++)
            {
                Vector3 foot = InPatch(seed, c, crowns, PatchReach - 0.25f);
                float grown = size * Roll(seed, c, 103, 0.75f, 1.2f), spin = Roll(seed, c, 104) * 6.283f, dry = Roll(seed, c, 105);
                Vector3 tone = Vector3.Lerp(new Vector3(0.082f, 0.142f, 0.036f), new Vector3(0.12f, 0.15f, 0.044f), dry * 0.7f);
                for (int i = 0; i < fronds; i++)
                {
                    int q = c * 17 + i;
                    float a = spin + i * 6.2831853f / fronds + (Roll(seed, q, 106) - 0.5f) * 0.6f, upright = i % 3 == 0 ? 2.6f : Roll(seed, q, 107, 0.85f, 1.7f), l = grown * Roll(seed, q, 108, 0.82f, 1.15f), phase = Roll(seed, q, 109) * 6.283f;
                    Vector3 way = Unit(Flat(a) + Up * upright, Up), side = Unit(Vector3.Cross(way, Up), Vector3.UnitX) * (l * (level == 0 ? 0.23f : 0.29f));
                    float shade = Roll(seed, q, 110, 0.84f, 1.16f);
                    Vector3 root = foot - Up * 0.03f;
                    Card(t.Crown, LeafAtlas.Fern, root, way * l, side, 0.3f, 0.34f + 0.1f * upright, level == 0 ? 3 : 2, (p, n) => Unit(Flat(a) * 0.25f + Up * 0.55f + n * 0.7f, Up),
                        (p, w) => LeafShade(tone, Clamp01(0.16f + 0.75f * w + 0.3f * p.Y), shade), 0f, 0.035f * l, phase, (i & 1) == 0);
                }
            }
        }

        // Bilberries: a knee-high thicket of small leaves on thin green twigs.
        private static void Heath(TreeModel t, int seed, int v, int level)
        {
            int sprigs = level == 0 ? 56 : 24;
            float tall = v == 0 ? 0.36f : v == 1 ? 0.3f : 0.42f, reach = v == 1 ? PatchReach + 0.15f : PatchReach - 0.1f;
            for (int i = 0; i < sprigs; i++)
            {
                Vector3 at = InPatch(seed, i, sprigs, reach);
                // Thick in the middle, low and thin at the rim.
                at *= Mix(0.72f, 1f, at.Length() / reach);
                float rim = at.Length() / reach, high = tall * Mix(1.12f, 0.5f, rim * rim) * Roll(seed, i, 111, 0.78f, 1.2f) * (level == 0 ? 1f : 1.18f), a = Roll(seed, i, 112) * 6.283f, phase = Roll(seed, i, 113) * 6.283f;
                Vector3 way = Unit(Up + Flat(a) * 0.32f + at * (0.35f / reach), Up), side = Unit(Vector3.Cross(way, Flat(a + 0.7f)), Vector3.UnitX) * (high * (level == 0 ? 0.78f : 1.1f));
                float shade = Roll(seed, i, 114, 0.8f, 1.2f), red = Roll(seed, i, 115) < 0.12f ? 1f : 0f;
                var tone = Vector3.Lerp(new Vector3(0.066f, 0.112f, 0.034f), new Vector3(0.125f, 0.1f, 0.036f), red * 0.7f);
                Card(t.Crown, LeafAtlas.Heath, at - Up * 0.04f, way * (high + 0.04f), side, 0f, 0f, 1, (p, n) => Unit(Up * 0.85f + at * (0.4f / reach) + n * 0.4f, Up),
                    (p, w) => LeafShade(tone, Mix(0.24f, 1f, w), shade), 0f, 0.02f, phase, (i & 1) == 0);
            }
        }

        // Long, soft grass where some light falls in: a few clumps of tufts that have run together, tall in their middle and
        // bowed over at the rim.
        private static void Grasses(TreeModel t, int seed, int v, int level)
        {
            int tufts = v == 0 ? 13 : v == 1 ? 9 : 18, clumps = v == 1 ? 2 : v == 0 ? 3 : 4, blades = level == 0 ? 3 : 2, bowed = level == 0 ? 3 : 0;
            float size = v == 0 ? 0.52f : v == 1 ? 0.7f : 0.42f;
            for (int c = 0; c < tufts; c++)
            {
                int clump = c % clumps;
                float off = c < clumps ? 0f : MathF.Sqrt(Roll(seed, c, 127)), wide = Roll(seed, clump, 128, 0.32f, 0.62f);
                Vector3 foot = InPatch(seed, clump, clumps, PatchReach - 0.3f) + Flat(c * 2.39996f + Roll(seed, clump, 129) * 6.283f) * (off * wide);
                float grown = size * Mix(1.25f, 0.6f, off) * Roll(seed, c, 121, 0.78f, 1.18f) * (0.6f + wide), spin = Roll(seed, c, 122) * 6.283f, dry = Mix(Roll(seed, clump, 123), Roll(seed, c, 123), 0.4f), shade = Roll(seed, c, 124, 0.86f, 1.14f), phase = Roll(seed, clump, 125) * 6.283f;
                Vector3 tone = Vector3.Lerp(new Vector3(0.122f, 0.165f, 0.046f), new Vector3(0.265f, 0.222f, 0.1f), dry * dry * 0.8f);
                Vector4 Tone(Vector3 p, float w) => LeafShade(tone, Mix(0.42f, 1f, w), shade);
                for (int i = 0; i < blades; i++)
                {
                    float a = spin + i * 3.14159f / blades;
                    Vector3 lean = Flat(a + 1.5708f) * (Roll(seed, c * 7 + i, 126) - 0.5f) * 0.7f, way = Unit(Up + lean, Up);
                    Card(t.Crown, LeafAtlas.Tuft, foot - Up * 0.04f + lean * 0.1f, way * (grown * Roll(seed, c * 7 + i, 120, 0.85f, 1.12f) + 0.04f), Flat(a) * (grown * 0.52f), 0f, 0f, 1, (p, n) => Unit(Up * 0.9f + n * 0.3f, Up), Tone, 0f, 0.05f * grown, phase + i * 0.3f, (i & 1) == 0);
                }
                for (int i = 0; i < bowed; i++)
                {
                    float a = spin + 0.5f + (i + 0.6f * Roll(seed, c * 7 + i, 119)) * 6.2831853f / bowed;
                    Vector3 way = Unit(Up + Flat(a) * Roll(seed, c * 7 + i, 118, 0.55f, 1.1f), Up);
                    Card(t.Crown, LeafAtlas.Tuft, foot - Up * 0.04f, way * (grown * 0.92f), Flat(a + 1.5708f) * (grown * 0.42f), 0.2f, 0.3f, 2, (p, n) => Unit(Up * 0.9f + n * 0.3f, Up), Tone, 0f, 0.05f * grown, phase + i * 0.3f, (i & 1) == 0);
                }
            }
        }

        // A few stones the frost has lifted, half sunk in.
        private static void Stones(TreeModel t, int seed, int v, int level)
        {
            int many = level == 0 ? v == 0 ? 8 : v == 1 ? 5 : 11 : 4;
            for (int i = 0; i < many; i++)
            {
                float r = (v == 1 ? 0.2f : 0.13f) * (i == 0 ? 1.5f : Roll(seed, i, 131, 0.45f, 1.1f));
                Pebble(t.Bark, InPatch(seed, i, many, 0.95f), r, seed + i * 5, level, Roll(seed, i, 132) * 0.8f);
            }
        }

        /// <summary>A small stone, half sunk in: worn, no two alike, <paramref name="moss"/> on its back.</summary>
        private static void Pebble(TreeMesh m, Vector3 at, float radius, int seed, int level, float moss)
        {
            int around = level == 0 ? 9 : 6, up = level == 0 ? 4 : 3, first = m.Points.Count;
            float turn = Roll(seed, 1, 133) * 6.283f, flat = Roll(seed, 2, 133, 0.5f, 0.85f), wide = Roll(seed, 3, 133, 0.7f, 1f), tone = Roll(seed, 4, 133, 0.62f, 1f), warm = Roll(seed, 5, 133, 0.94f, 1.08f);
            Vector3 ahead = Flat(turn), aside = Flat(turn + 1.5708f);
            Vector3 At(float a, float e)
            {
                var d = new Vector3(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e));
                float r = radius;
                for (int k = 0; k < 6; k++)
                {
                    // Broken faces, their corners worn off.
                    var n = Unit(new Vector3(Roll(seed, k, 134) - 0.5f, Roll(seed, k, 135) * 0.8f - 0.2f, Roll(seed, k, 136) - 0.5f), Up);
                    float over = Vector3.Dot(d, n) - Roll(seed, k, 137, 0.62f, 0.86f);
                    if (over > 0f) r *= 1f - over * 0.85f;
                }
                return at + (ahead * d.X + aside * (d.Z * wide)) * r + Up * (d.Y * r * flat);
            }
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i % around * 6.2831853f / around, e = Mix(-0.35f, 1.5708f, j / (float)up);
                    Vector3 p = At(a, e), n = Unit(Vector3.Cross(At(a, MathF.Min(1.55f, e + 0.12f)) - At(a, e - 0.12f), At(a + 0.12f, MathF.Min(1.5f, e)) - At(a - 0.12f, MathF.Min(1.5f, e))), Up);
                    if (n.Y < 0f && j == up) n = Up;
                    float green = moss * Smooth(0.35f, 0.95f, n.Y + 0.5f * (Roll(seed, i * 7 + j, 138) - 0.5f));
                    m.Add(p, n, new Vector4(tone * warm * Mix(1f, 0.52f, green), tone * Mix(1f, 0.62f, green), tone / warm * Mix(1f, 0.26f, green), Mix(0.35f, 1f, Smooth(-0.1f, 0.8f, (p.Y - at.Y) / (radius * flat)))), new Vector3(i * 2f / around, j * radius * 0.6f + Roll(seed, 6, 133), StoneBark), Vector2.Zero);
                }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = first + j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    Vector3 o = m.Normals[a] + m.Normals[d];
                    m.Face(a, c, b, o);
                    if (j < up - 1) m.Face(b, c, d, o);
                }
        }
    }
}
