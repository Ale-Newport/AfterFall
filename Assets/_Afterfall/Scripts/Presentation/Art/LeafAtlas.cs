using System;
using System.Threading.Tasks;
using static Afterfall.Presentation.Art.TextureSynth;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The sprays of leaves and needles that all crowns are built from, sixteen on one sheet: two with plain oval
    /// leaves and two with lobed ones, those of the forest (LeafAtlas.Forest.cs), and four that grow low (LeafAtlas.Low.cs). Red is the tone of a spot, green
    /// and blue its slope, alpha its cover, whose smaller mip levels keep as much of it as the first, so that crowns do
    /// not thin out with distance, and as much of the difference between their leaves. Plain C# (no UnityEngine), like the other surfaces.
    /// </summary>
    public static partial class LeafAtlas
    {
        public const int Cell = 512, Across = 4, Down = 4, Size = Cell * Across, High = Cell * Down, Sprays = Across * Down;
        /// <summary>Alpha below this is cut away.</summary>
        public const float Cutoff = 0.42f;

        /// <summary>The corner of a spray on the sheet (0..1), its stalk at the bottom; <see cref="Wide"/> and <see cref="Tall"/> are its size there.</summary>
        public static void Corner(int spray, out float u, out float v)
        {
            u = spray % Across * Wide;
            v = spray / Across * Tall;
        }

        public const float Wide = 1f / Across, Tall = 1f / Down;

        private sealed class Sheet
        {
            public readonly float[] Tone = new float[Size * High], Nx = new float[Size * High], Ny = new float[Size * High], Cover = new float[Size * High];
        }

        /// <summary>RGBA mip levels, largest first, linear.</summary>
        public static byte[][] Generate()
        {
            var sheet = new Sheet();
            Parallel.For(0, Sprays, n =>
            {
                if (n < 4) Spray(sheet, n);
                else if (n < Fern) ForestSpray(sheet, n);
                else LowSpray(sheet, n);
            });
            float[][] level = { sheet.Tone, sheet.Nx, sheet.Ny, sheet.Cover };
            var full = new float[Sprays];
            var spread = new float[Sprays];
            for (int n = 0; n < Sprays; n++)
            {
                full[n] = Share(level[3], Size, n, 1f);
                Tones(level, Size, n, out _, out spread[n]);
            }
            var bytes = new byte[Levels][];
            for (int k = 0, side = Size, high = High; k < Levels; k++, side /= 2, high /= 2)
            {
                // Strengthen the averaged cover of every spray until the same share of it passes the cut.
                var b = new byte[side * high * 4];
                for (int n = 0; n < Sprays; n++)
                {
                    float scale = 1f;
                    if (k > 0 && side / Across > 1)
                    {
                        float lo = 0.5f, hi = 8f;
                        for (int i = 0; i < 12; i++)
                        {
                            scale = (lo + hi) * 0.5f;
                            if (Share(level[3], side, n, scale) < full[n]) lo = scale;
                            else hi = scale;
                        }
                    }
                    int cell = side / Across, x0 = n % Across * cell, y0 = n / Across * cell;
                    // Averaging takes the difference between light and dark leaves away too, and leaves smears: give it back.
                    float mean = 0f, gain = 1f;
                    if (k > 0 && cell > 4)
                    {
                        Tones(level, side, n, out mean, out float left);
                        gain = Math.Clamp(spread[n] * 0.85f / MathF.Max(1e-3f, left), 1f, 2.4f);
                    }
                    for (int y = y0; y < y0 + cell; y++)
                        for (int x = x0; x < x0 + cell; x++)
                        {
                            int i = y * side + x;
                            b[i * 4] = Byte(mean + (level[0][i] - mean) * gain);
                            b[i * 4 + 1] = Byte(Math.Clamp(level[1][i] * gain, -0.9f, 0.9f) * 0.5f + 0.5f);
                            b[i * 4 + 2] = Byte(Math.Clamp(level[2][i] * gain, -0.9f, 0.9f) * 0.5f + 0.5f);
                            b[i * 4 + 3] = Byte(level[3][i] * scale);
                        }
                }
                bytes[k] = b;
                if (k < Levels - 1) level = Half(level, side, high);
            }
            return bytes;
        }

        /// <summary>Mip levels of the sheet: down to one texel a spray.</summary>
        public const int Levels = 10;

        private static byte Byte(float v) => (byte)(Clamp01(v) * 255f + 0.5f);

        private static float Share(float[] cover, int side, int spray, float scale)
        {
            int n = 0, cell = side / Across, x0 = spray % Across * cell, y0 = spray / Across * cell;
            for (int y = y0; y < y0 + cell; y++)
                for (int x = x0; x < x0 + cell; x++)
                    if (cover[y * side + x] * scale >= Cutoff) n++;
            return (float)n / (cell * cell);
        }

        /// <summary>The mean tone of a spray where it covers, and how far its tones lie from it.</summary>
        private static void Tones(float[][] level, int side, int spray, out float mean, out float spread)
        {
            int cell = side / Across, x0 = spray % Across * cell, y0 = spray / Across * cell;
            double all = 1e-6, sum = 0, squares = 0;
            for (int y = y0; y < y0 + cell; y++)
                for (int x = x0; x < x0 + cell; x++)
                {
                    float w = level[3][y * side + x], t = level[0][y * side + x];
                    all += w;
                    sum += w * t;
                    squares += w * t * t;
                }
            mean = (float)(sum / all);
            spread = (float)Math.Sqrt(Math.Max(0, squares / all - sum / all * (sum / all)));
        }

        // The colour of a cut-away spot must not bleed into the leaves, so tone and slope are weighted by cover.
        private static float[][] Half(float[][] from, int side, int high)
        {
            int half = side / 2, count = half * (high / 2);
            var to = new[] { new float[count], new float[count], new float[count], new float[count] };
            for (int y = 0; y < high / 2; y++)
                for (int x = 0; x < half; x++)
                {
                    int i = y * 2 * side + x * 2, o = y * half + x;
                    float sum = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        int j = i + (k & 1) + (k >> 1) * side;
                        float w = from[3][j] + 0.002f;
                        sum += w;
                        for (int c = 0; c < 3; c++) to[c][o] += from[c][j] * w;
                        to[3][o] += from[3][j] * 0.25f;
                    }
                    for (int c = 0; c < 3; c++) to[c][o] /= sum;
                }
            return to;
        }

        private static float Roll(int n, int k) => Hash01(n * 61 + k, 9311);

        private static void Spray(Sheet s, int n)
        {
            int ox = n % Across * Cell, oy = n / Across * Cell;
            bool lobed = n >= 2;
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++) s.Tone[(oy + y) * Size + ox + x] = 0.5f;

            // A stalk with side shoots, each ending in leaves; the lower ones are painted first and lie underneath.
            int seed = 1000 * (n + 1);
            const int shoots = 9;
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < shoots; i++)
                {
                    int k = seed + layer * 100 + i;
                    float t = (i + 0.5f) / shoots, side = (i & 1) == 0 ? 1f : -1f;
                    float bx = 0.5f + MathF.Sin(t * 3f + n) * 0.03f, by = 0.05f + t * 0.5f;
                    float lean = side * (1.25f - t * 0.95f) * (0.75f + 0.5f * Roll(k, 1));
                    float reach = (0.27f - t * 0.08f) * (0.75f + 0.45f * Roll(k, 2)) * (layer == 0 ? 1.12f : 0.8f);
                    float ex = bx + MathF.Sin(lean) * reach, ey = by + MathF.Cos(lean) * reach;
                    if (layer == 0) Twig(s, ox, oy, bx, by, ex, ey);
                    int leaves = lobed ? 3 : 4;
                    for (int j = 0; j < leaves; j++)
                    {
                        int q = k * 7 + j;
                        float at = (j + 1f) / leaves, wing = j == leaves - 1 ? 0f : (j & 1) == 0 ? 0.95f : -0.95f;
                        float turn = lean + wing * (0.7f + 0.5f * Roll(q, 3)) + (Roll(q, 4) - 0.5f) * 0.5f;
                        float length = (lobed ? 0.18f : 0.15f) * (0.75f + 0.45f * Roll(q, 5));
                        Leaf(s, ox, oy, Lerp(bx, ex, at), Lerp(by, ey, at), turn, length, lobed, q, layer);
                    }
                }
            Twig(s, ox, oy, 0.5f, 0f, 0.5f + MathF.Sin(1.9f + n) * 0.03f, 0.56f);
        }

        private static void Twig(Sheet s, int ox, int oy, float ax, float ay, float bx, float by)
        {
            int steps = (int)(MathF.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) * Cell);
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / Math.Max(1, steps), r = Lerp(2.6f, 1.2f, t);
                float cx = Lerp(ax, bx, t) * Cell, cy = Lerp(ay, by, t) * Cell;
                for (int y = (int)(cy - r); y <= (int)(cy + r + 1f); y++)
                    for (int x = (int)(cx - r); x <= (int)(cx + r + 1f); x++)
                    {
                        if (x < 2 || y < 0 || x >= Cell - 2 || y >= Cell - 2) continue;
                        float a = Clamp01(r + 0.5f - MathF.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy)));
                        int k = (oy + y) * Size + ox + x;
                        if (a <= s.Cover[k]) continue;
                        s.Cover[k] = a;
                        s.Tone[k] = 0.3f;
                    }
            }
        }

        /// <summary>One leaf from its stalk at (px, py), pointing <paramref name="turn"/> from straight up.</summary>
        private static void Leaf(Sheet s, int ox, int oy, float px, float py, float turn, float length, bool lobed, int seed, int layer)
        {
            float dx = MathF.Sin(turn), dy = MathF.Cos(turn), tone = (layer == 0 ? 0.52f : 0.74f) + (Roll(seed, 11) - 0.5f) * 0.26f;
            float tiltX = (Roll(seed, 12) - 0.5f) * 0.9f, tiltY = (Roll(seed, 13) - 0.5f) * 0.9f, fold = 0.25f + 0.3f * Roll(seed, 14), arch = (Roll(seed, 15) - 0.5f) * 0.5f;
            float cx = (px + dx * length * 0.5f) * Cell, cy = (py + dy * length * 0.5f) * Cell, reach = length * Cell * 0.72f;
            float metre = 1f / (length * Cell), soft = 1.4f * metre;
            for (int y = Math.Max(2, (int)(cy - reach)); y <= Math.Min(Cell - 3, (int)(cy + reach)); y++)
                for (int x = Math.Max(2, (int)(cx - reach)); x <= Math.Min(Cell - 3, (int)(cx + reach)); x++)
                {
                    float rx = (x + 0.5f - px * Cell) * metre, ry = (y + 0.5f - py * Cell) * metre;
                    // Along the leaf 0..1 from its stalk, and across it.
                    float along = rx * dx + ry * dy, across = rx * dy - ry * dx + arch * along * (1f - along) * 0.6f;
                    float inside, vein;
                    if (lobed)
                    {
                        // Five pointed lobes around a point a third of the way up.
                        float qx = across, qy = along - 0.36f, r = MathF.Sqrt(qx * qx + qy * qy), a = MathF.Abs(MathF.Atan2(qx, qy)) / 0.96f;
                        int lobe = Math.Min(2, (int)(a + 0.5f));
                        float off = MathF.Abs(a - lobe), point = Math.Max(0f, 1f - 2f * off);
                        float rim = (0.2f + 0.36f * MathF.Pow(point, 1.15f) + 0.08f * MathF.Abs(Frac(point * 2.5f) - 0.5f)) * (lobe == 0 ? 1.06f : lobe == 1 ? 0.98f : 0.68f);
                        inside = rim - r;
                        float spoke = MathF.Sin(Math.Min(1.5f, off * 0.96f)) * r;
                        vein = Clamp01(1f - MathF.Min(spoke, 0.2f) / 0.022f) * SmoothStep(0.62f, 0.05f, r);
                        if (along < 0.2f && MathF.Abs(across) < 0.012f && along > 0f) inside = 0.02f; // stalk
                    }
                    else
                    {
                        float w = along <= 0f || along >= 1f ? -1f : 0.31f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(along, 0.8f)), 0.85f);
                        w -= MathF.Abs(MathF.Sin(along * 44f)) * 0.008f;
                        inside = w - MathF.Abs(across);
                        float ribs = MathF.Abs(Frac(along * 7f - MathF.Abs(across) * 2.6f) - 0.5f);
                        vein = MathF.Max(Clamp01(1f - MathF.Abs(across) / 0.016f), Clamp01(1f - (0.5f - ribs) / 0.09f) * 0.45f);
                    }
                    int k = (oy + y) * Size + ox + x;
                    // Shade just outside the rim falls on whatever lies underneath.
                    if (inside < 0f)
                    {
                        if (inside > -0.09f && s.Cover[k] > 0f) s.Tone[k] *= 1f - 0.3f * (1f + inside / 0.09f) * (1f + inside / 0.09f);
                        if (inside < -soft) continue;
                    }
                    float cover = Clamp01(0.5f + inside / (2f * soft));
                    if (cover <= 0f) continue;
                    float shade = tone * (0.82f + 0.24f * Clamp01(along)) * (1f + vein * 0.22f) * (1f + (Hash01(k, 9321) - 0.5f) * 0.08f);
                    // Edges yellow and brown a little here and there.
                    if (inside < 0.035f && Roll(seed, 16) > 0.55f) shade *= 0.88f;
                    float bow = across > 0f ? fold : -fold;
                    float nx = tiltX + bow * dy + arch * 0.4f * dx, ny = tiltY - bow * dx + arch * 0.4f * dy;
                    s.Tone[k] = Lerp(s.Tone[k], shade, cover);
                    s.Nx[k] = Lerp(s.Nx[k], Math.Max(-0.9f, Math.Min(0.9f, nx)), cover);
                    s.Ny[k] = Lerp(s.Ny[k], Math.Max(-0.9f, Math.Min(0.9f, ny)), cover);
                    s.Cover[k] = MathF.Max(s.Cover[k], cover);
                }
        }
    }
}
