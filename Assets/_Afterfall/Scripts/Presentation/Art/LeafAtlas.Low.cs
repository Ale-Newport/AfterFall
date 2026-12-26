using System;
using static Afterfall.Presentation.Art.TextureSynth;

namespace Afterfall.Presentation.Art
{
    // What stands low: the frond of a fern, a sheaf of grain, bilberries and grass.
    public static partial class LeafAtlas
    {
        /// <summary>A fern's frond, a handful of stalks with their ears, a low bush of small leaves, a tuft of grass.</summary>
        public const int Fern = 12, Sheaf = 13, Heath = 14, Tuft = 15;

        private static void LowSpray(Sheet s, int n)
        {
            int ox = n % Across * Cell, oy = n / Across * Cell;
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++) s.Tone[(oy + y) * Size + ox + x] = 0.45f;
            switch (n)
            {
                case Fern: PaintFern(s, ox, oy); break;
                case Sheaf: PaintSheaf(s, ox, oy); break;
                case Heath: PaintHeath(s, ox, oy); break;
                default: PaintTuft(s, ox, oy); break;
            }
        }

        // A feather of feathers: every side leaf has its own row of small ones, shorter towards its tip.
        private static void PaintFern(Sheet s, int ox, int oy)
        {
            const int pairs = 25;
            for (int i = 0; i < pairs; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int k = 7100 + i * 2 + (side > 0 ? 1 : 0);
                    float t = (i + 0.5f + 0.25f * side) / pairs, at = 0.1f + 0.87f * t;
                    float reach = 0.46f * SmoothStep(-0.25f, 0.28f, t) * MathF.Pow(1f - t, 0.8f) * (0.88f + 0.2f * Roll(k, 60)) + 0.012f;
                    float lean = side * (1.36f - 0.4f * t + 0.12f * (Roll(k, 61) - 0.5f)), tone = 0.48f + 0.2f * t + 0.14f * (Roll(k, 62) - 0.5f), tiltY = 0.35f * (Roll(k, 63) - 0.5f);
                    int leaflets = Math.Max(3, (int)(reach / 0.0135f));
                    float px = 0.5f, py = at;
                    for (int j = 0; j < leaflets; j++)
                    {
                        float f = (j + 0.5f) / leaflets, way = lean + side * 0.16f * f, step = reach / leaflets;
                        float nx = px + MathF.Sin(way) * step, ny = py + MathF.Cos(way) * step;
                        Stroke(s, ox, oy, px, py, nx, ny, 1.2f, 1f, tone * 0.78f, 0.4f, 0f, 0f);
                        float l = (0.012f + 0.052f * reach) * MathF.Pow(1f - f, 0.55f) * SmoothStep(-0.35f, 0.12f, f) + 0.004f;
                        for (int wing = -1; wing <= 1; wing += 2)
                        {
                            float turn = way + wing * 1.12f;
                            Stroke(s, ox, oy, nx, ny, nx + MathF.Sin(turn) * l, ny + MathF.Cos(turn) * l, 2.9f, 1.5f, tone * (wing * side > 0 ? 0.92f : 1.1f) * (0.92f + 0.16f * Roll(k * 41 + j, 64)), 0.45f, wing * 0.12f, tiltY);
                        }
                        px = nx;
                        py = ny;
                    }
                }
            Stroke(s, ox, oy, 0.5f, 0f, 0.5f, 0.5f, 3f, 1.9f, 0.36f, 0.5f, 0f, 0f);
            Stroke(s, ox, oy, 0.5f, 0.5f, 0.5f, 0.985f, 1.9f, 0.7f, 0.42f, 0.5f, 0f, 0f);
        }

        /// <summary>A line that bends from one direction into another, in pieces: a stalk or a blade. Gives back where it ends and points.</summary>
        private static void Bent(Sheet s, int ox, int oy, ref float x, ref float y, ref float way, float bend, float length, float r0, float r1, float tone0, float tone1, int pieces, float tiltX)
        {
            for (int i = 0; i < pieces; i++)
            {
                float a = i / (float)pieces, b = (i + 1f) / pieces, nx = x + MathF.Sin(way) * length / pieces, ny = y + MathF.Cos(way) * length / pieces;
                Stroke(s, ox, oy, x, y, nx, ny, Lerp(r0, r1, a), Lerp(r0, r1, b), Lerp(tone0, tone1, b), 0.45f, tiltX, 0f);
                x = nx;
                y = ny;
                way += bend / pieces;
            }
        }

        // Stalks close together, leaves hanging from them, and full ears with their beards bowed over at the top.
        private static void PaintSheaf(Sheet s, int ox, int oy)
        {
            const int stalks = 15;
            for (int i = 0; i < stalks; i++)
            {
                int k = 7400 + i * 17, place = i * 7 % stalks;
                float across = (place + 0.5f) / stalks * 2f - 1f, front = i / (float)stalks, tone = Lerp(0.4f, 0.62f, front);
                float x = 0.5f + across * 0.33f + 0.03f * (Roll(k, 1) - 0.5f), y = 0f, way = across * 0.1f + 0.1f * (Roll(k, 2) - 0.5f), tall = Lerp(0.62f, 0.76f, Roll(k, 3)) * (1f - 0.1f * across * across), nod = (across >= 0f ? 1f : -1f) * (0.35f + 0.75f * Roll(k, 4));
                float lx = x, ly = y, lway = way;
                Bent(s, ox, oy, ref x, ref y, ref way, 0.08f * nod, tall, 2f, 1.5f, tone * 0.8f, tone * 1.05f, 6, 0f);
                for (int j = 0; j < 3; j++)
                {
                    float f = 0.16f + 0.24f * j + 0.12f * Roll(k, 5 + j), bx = lx + MathF.Sin(lway) * tall * f, by = ly + MathF.Cos(lway) * tall * f, side = ((i + j) & 1) == 0 ? 1f : -1f, bway = lway + side * (0.35f + 0.3f * Roll(k, 8 + j));
                    Bent(s, ox, oy, ref bx, ref by, ref bway, side * (1.1f + 1.3f * Roll(k, 11 + j)), 0.14f + 0.09f * Roll(k, 14 + j), 2.7f, 0.5f, tone * 0.82f, tone * 1.02f, 6, side * 0.3f);
                }
                // The ear: two rows of grains that lie over each other like tiles, and a beard.
                const int grains = 9;
                float ear = 0.125f + 0.035f * Roll(k, 17), light = tone * 1.42f;
                for (int g = 0; g < grains; g++)
                {
                    float step = ear / grains, side = (g & 1) == 0 ? 1f : -1f, turn = way + side * 0.42f;
                    x += MathF.Sin(way) * step;
                    y += MathF.Cos(way) * step;
                    way += 0.42f * nod / grains;
                    float fat = 3.9f * MathF.Sin(MathF.PI * (0.16f + 0.72f * (g + 0.5f) / grains));
                    Stroke(s, ox, oy, x, y, x + MathF.Sin(turn) * 0.115f, y + MathF.Cos(turn) * 0.115f, 0.62f, 0.3f, light * 0.84f, 0.2f, 0f, 0f);
                    Stroke(s, ox, oy, x, y, x + MathF.Sin(turn) * 0.021f, y + MathF.Cos(turn) * 0.021f, fat, fat * 0.45f, light * (0.88f + 0.2f * Roll(k * 5 + g, 18)), 0.75f, side * 0.25f, 0.15f);
                }
            }
        }

        // Many thin stems that fork, set with small leaves up to the top.
        private static void PaintHeath(Sheet s, int ox, int oy)
        {
            const int stems = 17;
            for (int i = 0; i < stems; i++)
            {
                int k = 7700 + i * 23, place = i * 5 % stems;
                float across = (place + 0.5f) / stems * 2f - 1f, front = i / (float)stems, tone = Lerp(0.27f, 0.74f, front);
                float x = 0.5f + across * 0.27f, y = 0f, way = across * 0.4f + 0.24f * (Roll(k, 1) - 0.5f), tall = (0.62f + 0.32f * Roll(k, 2)) * (1f - 0.35f * across * across);
                const int steps = 9;
                for (int j = 0; j < steps; j++)
                {
                    int q = k * 29 + j;
                    float l = tall / steps, nx = x + MathF.Sin(way) * l, ny = y + MathF.Cos(way) * l;
                    if (nx < 0.05f || nx > 0.95f || ny > 0.95f) break;
                    Stroke(s, ox, oy, x, y, nx, ny, 1.7f - 0.1f * j, 1.6f - 0.1f * j, 0.32f, 0.4f, 0f, 0f);
                    for (int leaf = 0; leaf < 3 && j > 0; leaf++)
                    {
                        float side = ((j + leaf) & 1) == 0 ? 1f : -1f, turn = way + side * (0.35f + 0.9f * Roll(q, 3 + leaf)), back = l * Roll(q, 6 + leaf);
                        SmallLeaf(s, ox, oy, nx - MathF.Sin(way) * back, ny - MathF.Cos(way) * back, turn, 0.056f * (0.65f + 0.6f * Roll(q, 9 + leaf)), q * 3 + leaf, tone * (0.74f + 0.52f * Roll(q, 12 + leaf)));
                    }
                    x = nx;
                    y = ny;
                    way += 0.35f * (Roll(q, 15) - 0.5f) - 0.035f * across;
                }
            }
        }

        // Blades from one root, the long ones bowed over.
        private static void PaintTuft(Sheet s, int ox, int oy)
        {
            const int blades = 58;
            for (int i = 0; i < blades; i++)
            {
                int k = 7900 + i * 13, place = i * 23 % blades;
                float across = (place + 0.5f) / blades * 2f - 1f, front = i / (float)blades, tone = Lerp(0.36f, 0.74f, front) * (0.88f + 0.24f * Roll(k, 1));
                float x = 0.5f + across * 0.13f, y = 0f, way = across * 0.52f + 0.26f * (Roll(k, 2) - 0.5f), length = (0.52f + 0.42f * Roll(k, 3)) * (1f - 0.42f * MathF.Abs(across));
                Bent(s, ox, oy, ref x, ref y, ref way, way * (0.4f + 1.5f * Roll(k, 4)), length, 2.7f, 0.45f, tone * 0.72f, tone * 1.1f, 9, across * 0.35f);
            }
        }
    }
}
