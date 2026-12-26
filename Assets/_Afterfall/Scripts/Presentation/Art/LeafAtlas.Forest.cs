using System;
using static Afterfall.Presentation.Art.TextureSynth;

namespace Afterfall.Presentation.Art
{
    // The sprays of the forest: needles stroke by stroke, the hanging twigs of a birch, oak leaves and bare twigs.
    public static partial class LeafAtlas
    {
        /// <summary>
        /// What is on the sheet after the leaves of the streets: a twig of spruce, a whole bough of it, a tuft of pine,
        /// a birch's hanging twig, a spray of oak and a whole mass of its leaves, bare twigs, and a bush's arching shoot.
        /// </summary>
        public const int SpruceTwig = 4, SpruceBough = 5, PineTuft = 6, BirchTwig = 7, OakSpray = 8, OakBough = 9, BareTwig = 10, Shoot = 11;

        private static void ForestSpray(Sheet s, int n)
        {
            int ox = n % Across * Cell, oy = n / Across * Cell;
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++) s.Tone[(oy + y) * Size + ox + x] = 0.45f;
            switch (n)
            {
                case SpruceTwig: PaintSpruceTwig(s, ox, oy); break;
                case SpruceBough: PaintSpruceBough(s, ox, oy); break;
                case PineTuft: PaintPineTuft(s, ox, oy); break;
                case BirchTwig: PaintBirchTwig(s, ox, oy); break;
                case OakSpray: PaintOakSpray(s, ox, oy, 5000); break;
                case OakBough: PaintOakBough(s, ox, oy); break;
                case BareTwig: PaintBareTwig(s, ox, oy); break;
                default: PaintShoot(s, ox, oy); break;
            }
        }

        /// <summary>
        /// A tapering stroke in cell units, rounded like a needle or a twig: its slope leans to both sides of its middle.
        /// What it covers lies under it, a little darker along its rim.
        /// </summary>
        private static void Stroke(Sheet s, int ox, int oy, float ax, float ay, float bx, float by, float r0, float r1, float tone, float round, float tiltX, float tiltY)
        {
            ax *= Cell;
            ay *= Cell;
            bx *= Cell;
            by *= Cell;
            float dx = bx - ax, dy = by - ay, length2 = dx * dx + dy * dy;
            if (length2 < 1e-4f) return;
            float length = MathF.Sqrt(length2), sx = dy / length, sy = -dx / length, reach = MathF.Max(r0, r1) + 1.6f;
            int x0 = Math.Max(2, (int)(MathF.Min(ax, bx) - reach)), x1 = Math.Min(Cell - 3, (int)(MathF.Max(ax, bx) + reach));
            int y0 = Math.Max(0, (int)(MathF.Min(ay, by) - reach)), y1 = Math.Min(Cell - 3, (int)(MathF.Max(ay, by) + reach));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f - ax, py = y + 0.5f - ay, t = Clamp01((px * dx + py * dy) / length2);
                    float ex = px - dx * t, ey = py - dy * t, off = MathF.Sqrt(ex * ex + ey * ey), r = Lerp(r0, r1, t);
                    int k = (oy + y) * Size + ox + x;
                    if (off > r + 0.5f)
                    {
                        if (off < r + 1.6f && s.Cover[k] > 0f) s.Tone[k] *= 0.93f;
                        continue;
                    }
                    float cover = Clamp01(r + 0.5f - off);
                    // Thinner than a texel it covers only part of one.
                    if (r < 0.5f) cover = MathF.Min(cover, 0.35f + r);
                    float across = (ex * sx + ey * sy) / MathF.Max(0.6f, r);
                    s.Tone[k] = Lerp(s.Tone[k], tone * (1f - 0.12f * MathF.Abs(across)), cover);
                    s.Nx[k] = Lerp(s.Nx[k], Math.Clamp(sx * across * round + tiltX, -0.9f, 0.9f), cover);
                    s.Ny[k] = Lerp(s.Ny[k], Math.Clamp(sy * across * round + tiltY, -0.9f, 0.9f), cover);
                    s.Cover[k] = MathF.Max(s.Cover[k], cover);
                }
        }

        /// <summary>
        /// A shoot of a conifer from a to b with needles on both sides and some over it, slanting forward. <paramref name="needle"/>
        /// and <paramref name="gap"/> are their length and distance in cell units.
        /// </summary>
        private static void NeedleShoot(Sheet s, int ox, int oy, float ax, float ay, float bx, float by, float needle, float gap, float thick, float forward, int seed, float tone, bool bare)
        {
            float dx = bx - ax, dy = by - ay, length = MathF.Sqrt(dx * dx + dy * dy);
            if (length < 1e-4f) return;
            dx /= length;
            dy /= length;
            int count = Math.Max(3, (int)(length / gap));
            for (int layer = 0; layer < 2; layer++)
            {
                if (layer == 1) Stroke(s, ox, oy, ax, ay, bx, by, thick * 1.5f, thick * 0.8f, 0.3f, 0.5f, 0f, 0f);
                for (int i = 0; i < count; i++)
                {
                    int k = seed * 977 + i * 5 + layer * 100003;
                    float t = (i + Roll(k, 21)) / count;
                    if (bare && t < 0.12f) continue;
                    float side = (i & 1) == 0 ? 1f : -1f;
                    // The lower layer spreads flat to the sides; the upper one lies over the shoot.
                    float open = (layer == 0 ? Lerp(1.05f, 0.75f, t) : 0.45f) * forward * (0.75f + 0.5f * Roll(k, 22)) * side;
                    float grown = needle * (0.72f + 0.45f * Roll(k, 23)) * Lerp(0.85f, 1f, MathF.Min(1f, t * 4f)) * Lerp(1f, 0.62f, SmoothStep(0.8f, 1f, t));
                    float ca = MathF.Cos(open), sa = MathF.Sin(open), nx = dx * ca + dy * sa, ny = dy * ca - dx * sa;
                    float px = ax + dx * length * t, py = ay + dy * length * t;
                    float shade = tone * (layer == 0 ? 0.74f : 1.02f) * (0.78f + 0.44f * Roll(k, 24)) * Lerp(0.88f, 1.16f, t);
                    Stroke(s, ox, oy, px, py, px + nx * grown, py + ny * grown, thick, thick * 0.35f, shade, 0.5f, nx * 0.18f, ny * 0.18f);
                }
            }
        }

        /// <summary>
        /// A flat spray of spruce: side shoots like a feather, each with twiglets of its own to both sides, all of them thin
        /// rounds of short needles. Lengths in shares of the spray, which is how far away it is meant to be seen from.
        /// </summary>
        private static void Combed(Sheet s, int ox, int oy, int seed, int pairs, float wide, float spacing, float twiglet, float needle, float gap, float thick)
        {
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < pairs; i++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int k = seed + i * 2 + (side > 0 ? 1 : 0) + layer * 400;
                        // A few shoots lie over the others, shorter and lighter.
                        if (layer == 1 && Roll(k, 30) > 0.4f) continue;
                        float t = (i + 0.3f + 0.5f * Roll(k, 31)) / pairs, at = 0.03f + t * 0.88f;
                        float lean = side * (1.04f - 0.34f * t + 0.3f * (Roll(k, 32) - 0.5f));
                        float reach = wide * MathF.Pow(1f - t, 0.6f) * SmoothStep(-0.3f, 0.26f, t) * (0.7f + 0.5f * Roll(k, 33)) * (layer == 0 ? 1f : 0.62f);
                        float crook = lean - side * (0.12f + 0.2f * Roll(k, 34)), light = layer == 0 ? 0.52f : 0.68f;
                        float mx = 0.5f + MathF.Sin(lean) * reach * 0.5f, my = at + MathF.Cos(lean) * reach * 0.5f, ex = mx + MathF.Sin(crook) * reach * 0.5f, ey = my + MathF.Cos(crook) * reach * 0.5f;
                        int twigs = Math.Max(1, (int)(reach / spacing));
                        for (int j = 0; j < twigs; j++)
                            for (int wing = -1; wing <= 1; wing += 2)
                            {
                                int q = k * 13 + j * 2 + (wing > 0 ? 1 : 0);
                                if (Roll(q, 38) < 0.12f) continue;
                                float f = (j + 0.45f + 0.45f * Roll(q, 35)) / twigs, way = Lerp(lean, crook, f) + wing * (0.7f + 0.34f * (Roll(q, 36) - 0.5f)), l = twiglet * (1f - 0.5f * f) * (0.6f + 0.75f * Roll(q, 37));
                                float fx = f < 0.5f ? Lerp(0.5f, mx, f * 2f) : Lerp(mx, ex, f * 2f - 1f), fy = f < 0.5f ? Lerp(at, my, f * 2f) : Lerp(my, ey, f * 2f - 1f);
                                NeedleShoot(s, ox, oy, fx, fy, fx + MathF.Sin(way) * l, fy + MathF.Cos(way) * l, needle, gap, thick, 0.95f, q, light + 0.16f * f + 0.08f * (Roll(q, 39) - 0.5f), false);
                            }
                        NeedleShoot(s, ox, oy, 0.5f, at, mx, my, needle, gap, thick, 0.92f, k, light, true);
                        NeedleShoot(s, ox, oy, mx, my, ex, ey, needle, gap, thick, 0.9f, k + 50, light + 0.14f, false);
                    }
            NeedleShoot(s, ox, oy, 0.5f, 0f, 0.5f, 0.95f, needle * 1.05f, gap, thick * 1.05f, 0.88f, seed - 9, 0.64f, false);
        }

        // As close as a hand: a metre of twig, needles of two centimetres.
        private static void PaintSpruceTwig(Sheet s, int ox, int oy) => Combed(s, ox, oy, 4100, 13, 0.44f, 0.062f, 0.105f, 0.0235f, 0.0046f, 0.92f);

        // A whole bough seen from above, for a tree across a clearing.
        private static void PaintSpruceBough(Sheet s, int ox, int oy) => Combed(s, ox, oy, 4300, 20, 0.47f, 0.04f, 0.066f, 0.0155f, 0.0048f, 0.8f);

        // Long needles that stand off their shoots like bottle brushes, most of them near the ends.
        private static void PaintPineTuft(Sheet s, int ox, int oy)
        {
            const int shoots = 17;
            for (int i = 0; i < shoots; i++)
            {
                int k = 4500 + i;
                float t = i / (float)shoots, at = 0.05f + 0.5f * t, side = (i & 1) == 0 ? 1f : -1f;
                float lean = side * Lerp(1.3f, 0.3f, Frac(i * 0.38197f + 0.1f)) * (0.85f + 0.3f * Roll(k, 41)), reach = (0.43f - 0.1f * t) * (0.62f + 0.5f * Roll(k, 42));
                if (i == shoots - 1)
                {
                    lean = 0.06f;
                    reach = 0.4f;
                }
                float ex = 0.5f + MathF.Sin(lean) * reach, ey = at + MathF.Cos(lean) * reach;
                Stroke(s, ox, oy, 0.5f, at, ex, ey, 1.9f, 1.1f, 0.34f, 0.5f, 0f, 0f);
                PineBrush(s, ox, oy, Lerp(0.5f, ex, 0.24f), Lerp(at, ey, 0.24f), ex, ey, k, 0.5f + 0.28f * Roll(k, 46));
            }
            Stroke(s, ox, oy, 0.5f, 0f, 0.5f, 0.52f, 2.6f, 1.6f, 0.34f, 0.5f, 0f, 0f);
        }

        private static void PineBrush(Sheet s, int ox, int oy, float ax, float ay, float bx, float by, int seed, float tone)
        {
            float dx = bx - ax, dy = by - ay, length = MathF.Sqrt(dx * dx + dy * dy);
            dx /= length;
            dy /= length;
            const int needles = 150;
            for (int i = 0; i < needles; i++)
            {
                int k = seed * 7919 + i;
                float t = MathF.Pow(i / (float)needles, 0.7f), side = (i & 1) == 0 ? 1f : -1f, over = Roll(k, 43);
                float open = side * (0.25f + 0.85f * over) * Lerp(1.05f, 0.55f, t), l = 0.076f * (0.7f + 0.5f * Roll(k, 44)) * (0.72f + 0.28f * over);
                float ca = MathF.Cos(open), sa = MathF.Sin(open), nx = dx * ca + dy * sa, ny = dy * ca - dx * sa;
                float px = ax + dx * length * t, py = ay + dy * length * t;
                // Needles bow a little.
                float mx = px + nx * l * 0.55f, my = py + ny * l * 0.55f, ex = px + nx * l + dx * l * 0.1f, ey = py + ny * l + dy * l * 0.1f;
                float shade = tone * Lerp(0.72f, 1.18f, Roll(k, 45)) * Lerp(0.8f, 1.12f, i / (float)needles);
                Stroke(s, ox, oy, px, py, mx, my, 0.95f, 0.85f, shade * 0.92f, 0.5f, nx * 0.2f, ny * 0.2f);
                Stroke(s, ox, oy, mx, my, ex, ey, 0.85f, 0.3f, shade * 1.08f, 0.5f, nx * 0.2f, ny * 0.2f);
            }
        }

        // Thin strings with small toothed leaves; on the tree the card hangs, so its tip points down.
        private static void PaintBirchTwig(Sheet s, int ox, int oy)
        {
            const int strings = 6;
            for (int i = 0; i < strings; i++)
            {
                int k = 4700 + i;
                float spread = (i - (strings - 1) * 0.5f) / strings, at = 0.02f + 0.16f * Roll(k, 51);
                float px = 0.5f + spread * 0.16f, py = at, way = spread * 1.25f + (Roll(k, 52) - 0.5f) * 0.3f, step = 0.043f;
                int steps = (int)((0.62f + 0.32f * Roll(k, 53) - MathF.Abs(spread) * 0.25f) / step);
                for (int j = 0; j < steps; j++)
                {
                    int q = k * 31 + j;
                    // Gravity turns every string downwards.
                    way = Lerp(way, spread * 0.22f, 0.2f) + (Roll(q, 54) - 0.5f) * 0.14f;
                    float nx = px + MathF.Sin(way) * step, ny = py + MathF.Cos(way) * step;
                    if (ny > 0.97f || nx < 0.03f || nx > 0.97f) break;
                    Stroke(s, ox, oy, px, py, nx, ny, Lerp(1.6f, 0.8f, (float)j / steps), Lerp(1.5f, 0.7f, (float)j / steps), 0.3f, 0.4f, 0f, 0f);
                    for (int l = 0; l < 2; l++)
                    {
                        if (j < 2 && Roll(q, 55 + l) < 0.5f) continue;
                        float side = ((j + l) & 1) == 0 ? 1f : -1f, turn = way + side * (0.55f + 0.65f * Roll(q, 57 + l));
                        SmallLeaf(s, ox, oy, nx, ny, turn, 0.066f * (0.72f + 0.5f * Roll(q, 59 + l)), q * 2 + l, 0.5f + 0.24f * Roll(q, 61 + l));
                    }
                    px = nx;
                    py = ny;
                }
            }
        }

        /// <summary>A pointed, toothed leaf, widest near its stalk, as a birch or a hazel has it.</summary>
        private static void SmallLeaf(Sheet s, int ox, int oy, float px, float py, float turn, float length, int seed, float tone)
        {
            float dx = MathF.Sin(turn), dy = MathF.Cos(turn), stalk = length * 0.22f, l = length * Cell;
            Stroke(s, ox, oy, px, py, px + dx * stalk, py + dy * stalk, 0.7f, 0.7f, 0.42f, 0.2f, 0f, 0f);
            float ax = (px + dx * stalk) * Cell, ay = (py + dy * stalk) * Cell;
            float tiltX = (Roll(seed, 63) - 0.5f) * 1.1f, tiltY = (Roll(seed, 64) - 0.5f) * 1.1f, fold = 0.2f + 0.3f * Roll(seed, 65);
            int reach = (int)(l * 1.05f) + 2;
            for (int y = Math.Max(2, (int)ay - reach); y <= Math.Min(Cell - 3, (int)ay + reach); y++)
                for (int x = Math.Max(2, (int)ax - reach); x <= Math.Min(Cell - 3, (int)ax + reach); x++)
                {
                    float rx = (x + 0.5f - ax) / l, ry = (y + 0.5f - ay) / l, along = rx * dx + ry * dy, across = rx * dy - ry * dx;
                    if (along < -0.05f || along > 1.05f) continue;
                    float t = Clamp01(along), wide = 0.36f * MathF.Pow(MathF.Max(0f, MathF.Sin(MathF.PI * MathF.Pow(t, 0.62f))), 0.9f) * (1f - 0.25f * t) - 0.02f * MathF.Abs(Frac(t * 7f) - 0.5f);
                    float inside = (wide - MathF.Abs(across)) * l, cover = Clamp01(0.5f + inside);
                    int k = (oy + y) * Size + ox + x;
                    if (cover <= 0f)
                    {
                        if (inside > -2.5f && s.Cover[k] > 0f) s.Tone[k] *= 0.92f;
                        continue;
                    }
                    float vein = Clamp01(1f - MathF.Abs(across) * l / 1.1f) * 0.16f, rib = MathF.Max(0f, 1f - MathF.Abs(Frac(along * 6f - MathF.Abs(across) * 3f) - 0.5f) * 5f) * 0.07f;
                    float bow = across > 0f ? fold : -fold;
                    s.Tone[k] = Lerp(s.Tone[k], tone * (0.9f + 0.18f * along + vein - rib), cover);
                    s.Nx[k] = Lerp(s.Nx[k], Math.Clamp(tiltX + bow * dy, -0.9f, 0.9f), cover);
                    s.Ny[k] = Lerp(s.Ny[k], Math.Clamp(tiltY - bow * dx, -0.9f, 0.9f), cover);
                    s.Cover[k] = MathF.Max(s.Cover[k], cover);
                }
        }

        // Knotty twigs with their leaves in rosettes at the ends.
        private static void PaintOakSpray(Sheet s, int ox, int oy, int seed)
        {
            const int shoots = 11;
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < shoots; i++)
                {
                    int k = seed + layer * 100 + i;
                    float t = (i + 0.4f) / shoots, side = (i & 1) == 0 ? 1f : -1f, at = 0.13f + t * 0.46f, bx = 0.5f + MathF.Sin(t * 5f + seed) * 0.03f;
                    float lean = side * (1.3f - t * 1.15f) * (0.75f + 0.5f * Roll(k, 71)), reach = (0.3f - t * 0.06f) * (0.7f + 0.5f * Roll(k, 72)) * (layer == 0 ? 1.15f : 0.75f);
                    float kink = lean + side * 0.35f, mx = bx + MathF.Sin(lean) * reach * 0.55f, my = at + MathF.Cos(lean) * reach * 0.55f;
                    float ex = mx + MathF.Sin(kink) * reach * 0.45f, ey = my + MathF.Cos(kink) * reach * 0.45f;
                    if (layer == 0)
                    {
                        Stroke(s, ox, oy, bx, at, mx, my, 2.4f, 1.8f, 0.3f, 0.5f, 0f, 0f);
                        Stroke(s, ox, oy, mx, my, ex, ey, 1.8f, 1.2f, 0.3f, 0.5f, 0f, 0f);
                    }
                    const int leaves = 7;
                    for (int j = 0; j < leaves; j++)
                    {
                        int q = k * 11 + j;
                        float turn = kink + (j - (leaves - 1) * 0.5f) * 0.6f + (Roll(q, 73) - 0.5f) * 0.4f, back = reach * 0.55f * Roll(q, 74) * Roll(q, 77);
                        OakLeaf(s, ox, oy, ex - MathF.Sin(kink) * back, ey - MathF.Cos(kink) * back, turn, 0.118f * (0.7f + 0.45f * Roll(q, 75)), q, (layer == 0 ? 0.5f : 0.7f) + 0.2f * (Roll(q, 76) - 0.5f));
                    }
                }
            Stroke(s, ox, oy, 0.5f, 0f, 0.5f + MathF.Sin(seed) * 0.03f, 0.56f, 3f, 1.6f, 0.3f, 0.5f, 0f, 0f);
        }

        // A mass of leaves two metres wide, for a tree across a clearing: many small ones in clumps, sky between them.
        private static void PaintOakBough(Sheet s, int ox, int oy)
        {
            const int clumps = 38;
            for (int i = 0; i < clumps; i++)
            {
                int k = 6000 + i;
                // Those at the back first, the lightest in front.
                int place = i * 13 % clumps;
                float t = (i + 0.5f) / clumps, a = place * 2.39996f + 0.5f * Roll(k, 71), r = 0.4f * MathF.Sqrt((place + 0.5f) / clumps) * (0.86f + 0.24f * Roll(k, 72));
                float cx = 0.5f + MathF.Sin(a) * r, cy = 0.51f + MathF.Cos(a) * r * 1.05f, tone = Lerp(0.42f, 0.76f, t) * (0.88f + 0.24f * Roll(k, 73));
                if (i % 3 == 0) Stroke(s, ox, oy, 0.5f, 0.02f + 0.3f * Roll(k, 78), cx, cy, 1.8f, 0.9f, 0.28f, 0.5f, 0f, 0f);
                const int leaves = 11;
                for (int j = 0; j < leaves; j++)
                {
                    int q = k * 13 + j;
                    float turn = j * 2.39996f + Roll(q, 74), off = 0.035f * MathF.Sqrt(j / (float)leaves);
                    OakLeaf(s, ox, oy, cx + MathF.Sin(turn) * off, cy + MathF.Cos(turn) * off, turn, 0.062f * (0.7f + 0.5f * Roll(q, 75)), q, tone * (0.84f + 0.32f * Roll(q, 76)));
                }
            }
        }

        /// <summary>An oak leaf: rounded lobes to both sides, widest past its middle, narrow at the stalk.</summary>
        private static void OakLeaf(Sheet s, int ox, int oy, float px, float py, float turn, float length, int seed, float tone)
        {
            float dx = MathF.Sin(turn), dy = MathF.Cos(turn), l = length * Cell, ax = px * Cell, ay = py * Cell;
            float tiltX = (Roll(seed, 81) - 0.5f) * 1f, tiltY = (Roll(seed, 82) - 0.5f) * 1f, fold = 0.18f + 0.28f * Roll(seed, 83), arch = (Roll(seed, 84) - 0.5f) * 0.4f, phase = Roll(seed, 85) * 0.3f;
            int reach = (int)(l * 1.08f) + 2;
            for (int y = Math.Max(2, (int)ay - reach); y <= Math.Min(Cell - 3, (int)ay + reach); y++)
                for (int x = Math.Max(2, (int)ax - reach); x <= Math.Min(Cell - 3, (int)ax + reach); x++)
                {
                    float rx = (x + 0.5f - ax) / l, ry = (y + 0.5f - ay) / l, along = rx * dx + ry * dy;
                    if (along < -0.03f || along > 1.04f) continue;
                    float across = rx * dy - ry * dx + arch * along * (1f - along), t = Clamp01(along);
                    float body = 0.31f * MathF.Pow(MathF.Max(0f, MathF.Sin(MathF.PI * MathF.Pow(t, 1.35f))), 0.75f) * SmoothStep(-0.02f, 0.25f, t) + 0.012f;
                    // Lobes slant forward: they are cut in along the veins.
                    float cut = 0.5f + 0.5f * MathF.Cos((t - MathF.Abs(across) * 0.55f + phase) * 6.2831853f * 4.2f);
                    float wide = body * Lerp(1f, 0.48f, cut * cut * SmoothStep(0.05f, 0.2f, t) * SmoothStep(1f, 0.86f, t));
                    float inside = (wide - MathF.Abs(across)) * l, cover = Clamp01(0.5f + inside);
                    int k = (oy + y) * Size + ox + x;
                    if (cover <= 0f)
                    {
                        if (inside > -4f && s.Cover[k] > 0f) s.Tone[k] *= 0.94f;
                        continue;
                    }
                    float vein = Clamp01(1f - MathF.Abs(across) * l / 1.4f) * 0.2f, rib = Clamp01(1f - (1f - cut) * 7f) * -0.06f + Clamp01(1f - cut * 9f) * 0.1f;
                    float bow = across > 0f ? fold : -fold;
                    s.Tone[k] = Lerp(s.Tone[k], tone * (0.88f + 0.16f * along + vein + rib) * (1f + (Hash01(k, 9331) - 0.5f) * 0.08f), cover);
                    s.Nx[k] = Lerp(s.Nx[k], Math.Clamp(tiltX + bow * dy, -0.9f, 0.9f), cover);
                    s.Ny[k] = Lerp(s.Ny[k], Math.Clamp(tiltY - bow * dx, -0.9f, 0.9f), cover);
                    s.Cover[k] = MathF.Max(s.Cover[k], cover);
                }
        }

        // Dead wood: twigs that fork and fork again.
        private static void PaintBareTwig(Sheet s, int ox, int oy)
        {
            void Fork(float x, float y, float way, float length, float thick, int depth, int seed)
            {
                // Dead wood bends in many small ways, never in a few straight pieces.
                const int parts = 9;
                for (int i = 0; i < parts; i++)
                {
                    int k = seed * 11 + i;
                    way += (Roll(k, 91) - 0.5f) * 0.44f;
                    float l = length / parts, ex = x + MathF.Sin(way) * l, ey = y + MathF.Cos(way) * l, end = thick * 0.925f;
                    if (ex < 0.02f || ex > 0.98f || ey > 0.98f) return;
                    Stroke(s, ox, oy, x, y, ex, ey, thick, end, 0.5f + 0.16f * Roll(k, 92), 0.6f, 0f, 0f);
                    if (depth > 0 && i % 3 == 2 - (seed & 1))
                    {
                        float side = ((i / 3 + seed) & 1) == 0 ? 1f : -1f;
                        Fork(ex, ey, way + side * (0.55f + 0.4f * Roll(k, 93)), length * (0.5f + 0.25f * Roll(k, 94)), end * 0.66f, depth - 1, k + 7);
                    }
                    x = ex;
                    y = ey;
                    thick = end;
                }
            }
            Fork(0.5f, 0f, 0f, 0.92f, 3f, 4, 77);
            Fork(0.5f, 0.12f, 0.75f, 0.62f, 2f, 3, 78);
            Fork(0.5f, 0.2f, -0.8f, 0.62f, 2f, 3, 79);
        }

        // An arching shoot of hazel or bramble: oval, toothed leaves in pairs along it.
        private static void PaintShoot(Sheet s, int ox, int oy)
        {
            for (int i = 0; i < 5; i++)
            {
                int k = 4900 + i;
                float side = (i & 1) == 0 ? 1f : -1f, at = i == 4 ? 0f : 0.05f + 0.12f * i, way = i == 4 ? 0.02f : side * (0.85f - 0.12f * i), px = 0.5f, py = at, step = 0.075f;
                int steps = i == 4 ? 11 : 6 - i / 2;
                for (int j = 0; j < steps; j++)
                {
                    int q = k * 17 + j;
                    way += (Roll(q, 95) - 0.5f) * 0.2f - way * 0.08f;
                    float nx = px + MathF.Sin(way) * step, ny = py + MathF.Cos(way) * step;
                    if (nx < 0.06f || nx > 0.94f || ny > 0.93f) break;
                    Stroke(s, ox, oy, px, py, nx, ny, 2.2f - 0.13f * j, 2f - 0.13f * j, 0.32f, 0.5f, 0f, 0f);
                    for (int l = -1; l <= 1; l += 2)
                        SmallLeaf(s, ox, oy, nx, ny, way + l * (0.95f + 0.4f * Roll(q, 96 + l)), 0.135f * (0.7f + 0.45f * Roll(q, 98 + l)), q * 2 + l, 0.48f + 0.26f * Roll(q, 101 + l));
                    px = nx;
                    py = ny;
                }
                SmallLeaf(s, ox, oy, px, py, way, 0.13f, k + 9000, 0.74f);
            }
        }
    }
}
