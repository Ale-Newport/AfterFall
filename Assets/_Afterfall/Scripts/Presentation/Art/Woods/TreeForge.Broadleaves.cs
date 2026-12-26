using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    // Birches with hanging twigs, broad oaks, and trunks that died standing.
    public static partial class TreeForge
    {
        private static void Birch(TreeModel t, int v, int level)
        {
            int seed = 5900 + v * 113;
            float height = v == 0 ? 10.4f : v == 1 ? 12.2f : 8.4f, low = v == 0 ? 2.9f : v == 1 ? 4.6f : 1.9f, reach = v == 0 ? 2.15f : v == 1 ? 1.95f : 1.7f;
            Vector3 tone = v == 0 ? new Vector3(0.098f, 0.142f, 0.042f) : v == 1 ? new Vector3(0.112f, 0.146f, 0.038f) : new Vector3(0.102f, 0.152f, 0.048f);
            float bend = v == 0 ? 0.32f : v == 1 ? -0.22f : 0.14f;
            Vector3 Axis(float y)
            {
                float k = y / height;
                return new Vector3(bend * k * k * 1.6f + 0.07f * MathF.Sin(k * 8f + v), 0f, 0.12f * MathF.Sin(k * 5f + v * 2f)) * Smooth(0f, 0.15f, k) + Up * y;
            }
            float girth = height * 0.0118f + 0.03f;
            float Girth(float y) => girth * MathF.Pow(MathF.Max(0.02f, 1f - y / (height + 0.2f)), 0.85f) + 0.008f;
            Trunk(t.Bark, Axis, Girth, height - 0.4f, level, level == 0 ? 11 : level == 1 ? 6 : 4, seed, BirchBark, y =>
            {
                // White from knee height up; the thin top turns brown.
                float twig = Smooth(height * 0.62f, height * 0.92f, y);
                return new Vector4(Mix(1f, 0.42f, twig), Mix(1f, 0.33f, twig), Mix(1f, 0.28f, twig), Mix(1f, 0.6f, Smooth(low, low + 1.6f, y)));
            }, height);

            float middle = Mix(low, height, 0.45f), half = (height - low) * 0.56f;
            Vector3 heart = Axis(middle);
            float Open(Vector3 p)
            {
                var d = new Vector3((p.X - heart.X) / reach, (p.Y - heart.Y) / half, (p.Z - heart.Z) / reach);
                return Clamp01(0.26f + 0.42f * MathF.Min(1.3f, d.LengthSquared()) + 0.26f * Clamp01((p.Y - low + 1f) / (height - low)));
            }
            Vector3 Outward(Vector3 p) => Unit(new Vector3((p.X - heart.X) / reach, (p.Y - heart.Y) / half * 0.8f + 0.25f, (p.Z - heart.Z) / reach), Up);

            const int limbs = 27;
            int twigs = 0;
            for (int i = 0; i <= limbs; i++)
            {
                bool leader = i == limbs;
                float k = leader ? 1f : (i + 0.5f * Roll(seed, i, 11)) / limbs, y = leader ? height - 1.5f : Mix(low - 0.5f, height - 1.7f, k), a = i * 2.39996f + (Roll(seed, i, 12) - 0.5f) * 0.8f;
                float outline = MathF.Sqrt(MathF.Max(0.05f, 1f - MathF.Pow((k - 0.3f) / (k < 0.3f ? 0.5f : 0.8f), 2f)));
                float l = leader ? 1.5f : reach * outline * Roll(seed, i, 13, 0.62f, 1.08f), rise = Mix(0.85f, 1.45f, k) * Roll(seed, i, 14, 0.8f, 1.2f), phase = Roll(seed, i, 15) * 6.283f, swing = 0.06f * l;
                Vector3 way = leader ? Unit(Flat(a) * 0.12f + Up, Up) : Flat(a), aside = Unit(Vector3.Cross(way, Up), Vector3.UnitX), root = Axis(y);
                float crook = (Roll(seed, i, 16) - 0.5f) * 0.4f;
                // Limbs climb steeply, then their ends bow under the leaves.
                Vector3 At(float s) => root + way * (l * s) + Up * (leader ? 0f : l * rise * (s - 0.42f * s * s * s)) + aside * (crook * l * MathF.Sin(s * 3f));
                float thick = MathF.Min(Girth(y) * 0.5f, 0.01f + 0.012f * l);
                Vector4 Skin(float dark) => new Vector4(Mix(1f, 0.26f, dark), Mix(1f, 0.19f, dark), Mix(1f, 0.15f, dark), 0.6f);
                void Branch(Func<float, Vector3> at, float from, float to, float w0, float w1, int rows, int sides, float s0, float s1, float dark0)
                {
                    var path = new Vector3[rows];
                    var width = new float[rows];
                    for (int r = 0; r < rows; r++)
                    {
                        path[r] = at(Mix(from, to, r / (rows - 1f)));
                        width[r] = Mix(w0, w1, r / (rows - 1f));
                    }
                    Stem(t.Bark, path, width, sides, BirchBark, (r, p, n) => Skin(Clamp01(dark0 + r / (rows - 1f))), r => new Vector2(Mix(s0, s1, r / (rows - 1f)), phase), 1f, false);
                }
                if (level < 2) Branch(At, 0f, 1f, thick, 0.004f, level == 0 ? 6 : 3, level == 0 ? 4 : 3, 0f, swing, 0.3f);

                // Side branches share the twigs with the end of the limb.
                int arms = leader || level == 2 ? 0 : l > 1.3f ? 3 : 2;
                for (int b = 0; b <= arms; b++)
                {
                    float at = 0.32f + 0.2f * b, side = (b & 1) == 0 ? 1f : -1f, m = l * (0.52f - 0.1f * b) * Roll(seed, i * 7 + b, 17, 0.8f, 1.25f);
                    bool main = b == arms;
                    Vector3 from = At(at), d = Unit(way * 0.65f + aside * side + Up * Roll(seed, i * 7 + b, 18, 0.1f, 0.75f), way);
                    Func<float, Vector3> along = main ? (Func<float, Vector3>)(s => At(Mix(leader ? 0f : 0.45f, 1f, s))) : s => from + d * (m * s) - Up * (0.3f * m * s * s);
                    if (!main && level == 0) Branch(along, 0f, 1f, thick * 0.45f, 0.003f, 4, 3, swing * at, swing, 0.7f);
                    int many = level == 0 ? (leader ? 14 : main ? 5 + (int)(l * 3f) : 3 + (int)(m * 5f)) : level == 1 ? (main ? 3 : 2) : 2 + (int)(l * 0.7f);
                    for (int j = 0; j < many; j++, twigs++)
                    {
                        int q = seed + twigs * 11 + level * 5003;
                        float s = MathF.Pow((j + 0.2f + 0.8f * Roll(q, 1)) / many, 0.75f);
                        Vector3 off = Flat(Roll(q, 2) * 6.283f), on = along(s);
                        // Most twigs hang from the ends like strings, a few stand up between them.
                        float hang = Mix(0.35f, 1f, s) * Roll(q, 3, 0, 0.45f, 1.25f);
                        Vector3 grow = Unit(way * 0.35f + off * 0.6f + Up * Mix(0.85f, -1.7f, Clamp01(hang)), way);
                        float size = (level == 0 ? 0.7f : level == 1 ? 1.12f : 1.7f) * Roll(q, 4, 0, 0.72f, 1.26f), shade = Roll(q, 5, 0, 0.82f, 1.18f);
                        Vector3 flank = Unit(Vector3.Cross(grow, Flat(Roll(q, 6) * 6.283f) + Up * 0.25f), Vector3.UnitX) * (size * 0.47f);
                        Vector3 c = on - grow * (size * (level == 0 ? 0.06f : 0.35f)) + off * (0.1f * Roll(q, 7));
                        Card(t.Crown, LeafAtlas.BirchTwig, c, grow * size, flank, level == 0 ? 0.25f : 0f, 0.12f * hang, 1,
                            (p, n) => Unit(Outward(p) * 0.85f + n * 0.5f, Up), (p, w) => LeafShade(tone, Open(p), shade), swing * s, swing * s + 0.06f * size, phase + j, Roll(q, 8) > 0.5f);
                    }
                }
            }
        }

        private static Vector4 LeafShade(Vector3 tone, float open, float shade)
        {
            float k = Mix(0.56f, 1.16f, open) * shade;
            return new Vector4(tone.X * k * Mix(0.9f, 1.12f, open), tone.Y * k, tone.Z * k * Mix(1.08f, 0.86f, open), open);
        }

        private static void Oak(TreeModel t, int v, int level)
        {
            int seed = 6700 + v * 127;
            float height = v == 0 ? 11.5f : v == 1 ? 13.5f : 9f, fork = v == 0 ? 2.7f : v == 1 ? 4.6f : 2.1f, reach = v == 0 ? 4.7f : v == 1 ? 3.7f : 3.4f;
            Vector3 tone = v == 0 ? new Vector3(0.082f, 0.118f, 0.036f) : v == 1 ? new Vector3(0.076f, 0.114f, 0.038f) : new Vector3(0.09f, 0.124f, 0.036f);
            float girth = v == 0 ? 0.4f : v == 1 ? 0.36f : 0.27f;
            Vector3 Axis(float y)
            {
                float k = y / height;
                return new Vector3(0.24f * MathF.Sin(k * 4f + v * 2f), 0f, 0.2f * MathF.Sin(k * 5f + 1f + v)) * Smooth(0f, 0.2f, k) + Up * y;
            }
            float Girth(float y) => girth * Mix(1f, 0.12f, Smooth(fork * 0.5f, height * 0.9f, y));
            Trunk(t.Bark, Axis, Girth, height * 0.8f, level, level == 0 ? 13 : level == 1 ? 7 : 5, seed, OakBark, y => new Vector4(1f, 1f, 1f, Mix(1f, 0.5f, Smooth(fork, fork + 2f, y))), height);

            float low = fork + 0.2f, middle = Mix(low, height, 0.42f), half = (height - low) * 0.58f;
            Vector3 heart = Axis(middle);
            float Open(Vector3 p)
            {
                var d = new Vector3((p.X - heart.X) / reach, (p.Y - heart.Y) / half, (p.Z - heart.Z) / reach);
                return Clamp01(0.12f + 0.55f * MathF.Min(1.25f, d.LengthSquared()) + 0.26f * Clamp01((p.Y - low) / (height - low)));
            }
            Vector3 Outward(Vector3 p) => Unit(new Vector3((p.X - heart.X) / reach, (p.Y - heart.Y) / half * 0.8f + 0.3f, (p.Z - heart.Z) / reach), Up);

            // Clouds of leaves in a dome, big and low ones first; crooked limbs reach for them from the fork upwards.
            const int clouds = 25;
            for (int i = 0; i < clouds; i++)
            {
                int q = seed + 700 + i * 17;
                float k = (i + 0.5f) / clouds, a = i * 2.39996f + (Roll(q, 1) - 0.5f) * 0.6f, r = reach * Mix(0.36f, 0.27f, k) * Roll(q, 2, 0, 0.84f, 1.2f), phase = Roll(q, 3) * 6.283f;
                // The widest part lies in the lower half; every fifth cloud fills the inside.
                float outline = MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow((k - 0.3f) / (k < 0.3f ? 0.62f : 0.72f), 2f))), out1 = (i % 5 == 4 ? 0.35f : 1f) * MathF.Max(0f, reach * outline - r * 0.75f) * Roll(q, 4, 0, 0.8f, 1.12f);
                float y = Mix(low + r * 0.55f, height - r * 0.62f, k);
                Vector3 c = Axis(y) + Flat(a) * out1;
                float swing = 0.018f * out1;
                if (out1 > 0.6f && (level == 0 || level == 1 && i % 2 == 0))
                {
                    float foot = Math.Clamp(y - out1 * Roll(q, 5, 0, 0.55f, 0.95f), fork * 0.92f, height * 0.72f), crook = (Roll(q, 6) - 0.5f) * 0.7f;
                    Vector3 root = Axis(foot), way = c - root, aside = Unit(Vector3.Cross(way, Up), Vector3.UnitX);
                    Limb(t, s => root + way * s + aside * (out1 * crook * 0.5f * MathF.Sin(s * 4.6f)) - Up * (out1 * 0.12f * MathF.Sin(s * 3.1416f)), 0f, 1.02f, MathF.Min(Girth(foot) * 0.6f, 0.02f + 0.027f * out1), 0.012f, level, OakBark, swing, phase);
                    if (level == 0)
                        for (int b = 0; b < 2; b++)
                        {
                            Vector3 from = root + way * (0.62f + 0.16f * b), to = c + Unit(aside * (b == 0 ? 1f : -1f) + Up * 0.4f, Up) * (r * 0.75f);
                            Limb(t, s => Vector3.Lerp(from, to, s) - Up * (0.1f * MathF.Sin(s * 3.1416f)), 0f, 1f, 0.026f, 0.007f, 1, OakBark, swing, phase);
                        }
                }
                LeafCloud(t.Crown, c, r, level == 0 ? LeafAtlas.OakSpray : LeafAtlas.OakBough, tone, Open, Outward, low - 0.8f, level, q, swing, phase);
            }
        }

        private static void Limb(TreeModel t, Func<float, Vector3> at, float from, float to, float thick, float thin, int level, int bark, float swing, float phase)
        {
            int rows = level == 0 ? 6 : 3;
            var path = new Vector3[rows];
            var width = new float[rows];
            for (int r = 0; r < rows; r++)
            {
                float s = Mix(from, to, r / (rows - 1f));
                path[r] = at(s);
                width[r] = Mix(thick, thin, MathF.Pow(r / (rows - 1f), 0.8f));
            }
            Stem(t.Bark, path, width, level == 0 ? 6 : 3, bark, (r, p, n) => new Vector4(0.9f, 0.88f, 0.86f, 0.55f), r => new Vector2(swing * r / (rows - 1f), phase), 0f, false);
        }

        /// <summary>A mass of sprays around <paramref name="c"/>, each turned up and outwards; the lesser levels keep fewer and larger ones.</summary>
        private static void LeafCloud(TreeMesh m, Vector3 c, float r, int spray, Vector3 tone, Func<Vector3, float> open, Func<Vector3, Vector3> outward, float floor, int level, int seed, float swing, float phase)
        {
            int many = level == 0 ? 44 : level == 1 ? 16 : 6;
            float size = r * (level == 0 ? 0.68f : level == 1 ? 1.08f : 1.6f);
            for (int i = 0; i < many; i++)
            {
                float h = 1f - 2f * ((i + 0.5f) / many), flat = MathF.Sqrt(1f - h * h), a = i * 2.39996f + Roll(seed, i, 1) * 1.4f;
                var d = new Vector3(MathF.Cos(a) * flat, h, MathF.Sin(a) * flat);
                Vector3 p = c + new Vector3(d.X, d.Y * 0.72f, d.Z) * (r * Roll(seed, i, 2, 0.35f, 0.92f));
                var loose = new Vector3(Roll(seed, i, 3) - 0.5f, Roll(seed, i, 4) - 0.5f, Roll(seed, i, 5) - 0.5f);
                Vector3 grow = Unit(d * 0.8f + loose * 1.5f - Up * 0.1f, d), face = outward(p) * 0.7f + Up * 0.6f + new Vector3(loose.Z, loose.X, loose.Y) * 1.4f;
                Vector3 side = Unit(Vector3.Cross(grow, face), Vector3.UnitX);
                float s = size * Roll(seed, i, 6, 0.8f, 1.2f), shade = Roll(seed, i, 7, 0.84f, 1.18f);
                if (p.Y - s * 0.3f < floor) p.Y = floor + s * 0.3f;
                Card(m, spray, p - grow * (s * 0.42f), grow * s, side * (s * 0.5f), level == 0 ? 0.3f : 0f, level == 0 ? 0.1f : 0f, 1,
                    (q, n) => Unit(outward(q) * 0.85f + n * 0.5f, Up), (q, w) => LeafShade(tone, open(q), shade), swing, swing + 0.04f * s, phase + i, Roll(seed, i, 9) > 0.5f);
            }
        }

        // Bark long gone, the top broken off, a few limbs left.
        private static void Dead(TreeModel t, int v, int level)
        {
            int seed = 7900 + v * 139;
            float height = v == 0 ? 7.4f : 10.2f, girth = v == 0 ? 0.24f : 0.2f;
            Vector3 Axis(float y)
            {
                float k = y / height;
                return new Vector3(0.3f * k * k, 0f, 0.1f * MathF.Sin(k * 5f)) * (v == 0 ? 1f : -1.3f) + Up * y;
            }
            float Girth(float y) => girth * Mix(1f, v == 0 ? 0.5f : 0.16f, y / height);
            Trunk(t.Bark, Axis, Girth, height, level, level == 0 ? 11 : level == 1 ? 6 : 4, seed, DeadBark, y => new Vector4(1f, 1f, 1f, 1f), height);
            // Splinters where the trunk snapped.
            Vector3 top = Axis(height);
            int splinters = level == 2 ? 3 : 7;
            for (int i = 0; i < splinters; i++)
            {
                float a = i * 6.283f / splinters + Roll(seed, i, 1), r = Girth(height), l = r * Roll(seed, i, 2, 1.4f, 5f);
                Vector3 foot = top + Flat(a) * (r * 0.62f) - Up * 0.1f;
                Stem(t.Bark, new[] { foot, foot + Up * l * 0.6f, foot + Up * l + Flat(a) * 0.02f }, new[] { r * 0.42f, r * 0.26f, 0.004f }, 4, DeadBark, (k, p, n) => new Vector4(1.15f, 0.98f, 0.78f, 1f), k => Vector2.Zero, 1f, false);
            }
            int limbs = v == 0 ? 15 : 30;
            for (int i = 0; i < limbs; i++)
            {
                float k = (i + Roll(seed, i, 11)) / limbs, y = Mix(height * 0.26f, height * 0.95f, k), a = i * 2.39996f + Roll(seed, i, 12), phase = Roll(seed, i, 13) * 6.283f;
                bool snapped = Roll(seed, i, 14) < 0.42f;
                float l = (snapped ? 0.4f : i % 5 == 1 ? 2.7f : 1.6f) * Mix(1.15f, 0.55f, k) * Roll(seed, i, 15, 0.7f, 1.3f), drop = Roll(seed, i, 16, -0.45f, 0.4f);
                Vector3 way = Flat(a), root = Axis(y);
                Vector3 At(float s) => root + way * (l * s) + Up * (l * (drop * s + 0.12f * MathF.Sin(s * 5f + i)));
                float thick = MathF.Min(Girth(y) * 0.55f, 0.022f + 0.03f * l);
                Limb(t, At, 0f, 1f, snapped ? thick * 1.2f : thick, snapped ? thick * 0.7f : 0.006f, level, DeadBark, 0.012f * l, phase);
                if (snapped) continue;
                // The big limbs fork.
                if (l > 1.5f && level < 2)
                    for (int j = 0; j < 2; j++)
                    {
                        float s0 = 0.38f + 0.27f * j, out1 = l * Roll(seed, i * 3 + j, 19, 0.32f, 0.5f);
                        Vector3 from = At(s0), d = Unit(way + Vector3.Cross(way, Up) * (j == 0 ? 0.9f : -0.9f) + Up * Roll(seed, i * 3 + j, 20, -0.1f, 0.7f), way);
                        Limb(t, s => from + d * (out1 * s) + Up * (0.1f * out1 * MathF.Sin(s * 4f + j)), 0f, 1f, thick * 0.6f, 0.005f, level, DeadBark, 0.014f * l, phase);
                    }
                int twigs = level == 0 ? 4 : level == 1 ? 2 : 1;
                for (int j = 0; j < twigs; j++)
                {
                    float s = Mix(0.4f, 0.95f, (j + 0.5f) / twigs), size = l * (level == 2 ? 1.1f : 0.66f) * Roll(seed, i * 5 + j, 17, 0.7f, 1.2f);
                    Vector3 d = Unit(way + Vector3.Cross(way, Up) * ((j & 1) == 0 ? 0.8f : -0.8f) + Up * (Roll(seed, i * 5 + j, 18) - 0.4f), way);
                    Vector3 side = Unit(Vector3.Cross(d, Unit(Up + Flat(j * 2f) * 0.8f, Up)), Vector3.UnitX);
                    Card(t.Crown, LeafAtlas.BareTwig, At(s), d * size, side * (size * 0.5f), 0.4f, 0.05f, 1, (p, n) => Unit(n + Up * 0.5f, Up), (p, w) => new Vector4(0.15f, 0.132f, 0.112f, 1f), 0.012f * l, 0.05f * l, phase);
                }
            }
        }
    }
}
