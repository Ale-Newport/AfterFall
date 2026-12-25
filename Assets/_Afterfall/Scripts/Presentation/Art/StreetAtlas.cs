using System;
using System.Threading.Tasks;
using Afterfall.Domain.World;
using static Afterfall.Presentation.Art.TextureSynth;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The one texture sheet of the street surface: kerb stones, road paint, repairs, iron covers, stains, leaves and
    /// litter. Strips fill a whole row and repeat along it; everything else has a tile. Sizes are multiples of 32
    /// texels, so the first five mip levels never mix two neighbours. Plain C#, so tools/dotnet can preview it.
    /// </summary>
    public static class StreetAtlas
    {
        public const int Width = 2048, Height = 1024, Mips = 6;

        /// <summary>One picture on the sheet, in texels, and whether it repeats along the whole row.</summary>
        public readonly struct Tile
        {
            public readonly int X, Y, W, H;
            /// <summary>Metres one repeat of a strip covers (0 for a plain tile).</summary>
            public readonly float Repeat;

            public Tile(int x, int y, int w, int h, float repeat = 0f)
            {
                X = x;
                Y = y;
                W = w;
                H = h;
                Repeat = repeat;
            }

            public float U0 => (X + 0.5f) / Width;
            public float U1 => (X + W - 0.5f) / Width;
            public float V0 => (Y + 0.5f) / Height;
            public float V1 => (Y + H - 0.5f) / Height;
        }

        /// <summary>The kerb unrolled from the road to the pavement: channel, face, top and the slope behind.</summary>
        public static readonly Tile Kerb = new Tile(0, 0, Width, 192, 5.4f);

        /// <summary>Where the parts of the kerb meet, as shares of its row.</summary>
        public const float KerbFace = 0.32f, KerbTop = 0.42f, KerbBack = 0.62f;

        private static readonly Tile[] Tiles = BuildTiles();

        private static Tile[] BuildTiles()
        {
            var t = new Tile[(int)StreetArt.Bag + 1];
            t[(int)StreetArt.Line] = new Tile(0, 192, Width, 64, 4f);
            t[(int)StreetArt.Band] = new Tile(0, 256, Width, 128, 6f);
            t[(int)StreetArt.Drift] = new Tile(0, 384, Width, 128, 6f);
            t[(int)StreetArt.Seal] = new Tile(0, 512, Width, 64, 6f);
            t[(int)StreetArt.Skid] = new Tile(0, 576, Width, 64);
            StreetArt[] large = { StreetArt.PatchA, StreetArt.PatchB, StreetArt.CrackA, StreetArt.CrackB, StreetArt.Oil, StreetArt.Leaves, StreetArt.TreePit, StreetArt.Manhole };
            for (int i = 0; i < large.Length; i++) t[(int)large[i]] = new Tile(i * 256, 640, 256, 256);
            t[(int)StreetArt.ArrowAhead] = new Tile(0, 896, 384, 128);
            t[(int)StreetArt.ArrowTurn] = new Tile(384, 896, 384, 128);
            t[(int)StreetArt.ArrowBoth] = new Tile(768, 896, 384, 128);
            t[(int)StreetArt.Drain] = new Tile(1152, 896, 192, 128);
            t[(int)StreetArt.Cover] = new Tile(1344, 896, 128, 128);
            t[(int)StreetArt.Pothole] = new Tile(1472, 896, 192, 128);
            t[(int)StreetArt.Paper] = new Tile(1664, 896, 128, 128);
            t[(int)StreetArt.Can] = new Tile(1792, 896, 128, 128);
            t[(int)StreetArt.Bag] = new Tile(1920, 896, 128, 128);
            return t;
        }

        public static Tile Of(StreetArt art) => Tiles[(int)art];

        /// <summary>The finished sheet: every mip level, largest first.</summary>
        public sealed class Sheet
        {
            /// <summary>sRGB colour; alpha is cover, or for road paint how long a spot outlasts the wear.</summary>
            public byte[][] Color;
            /// <summary>Half the size of the colour: normal x and y, smoothness, occlusion.</summary>
            public byte[][] Detail;
        }

        private sealed class Layers
        {
            public readonly float[] R = new float[Width * Height], G = new float[Width * Height], B = new float[Width * Height], A = new float[Width * Height];
            /// <summary>Metres above the ground, smoothness and occlusion.</summary>
            public readonly float[] H = new float[Width * Height], S = new float[Width * Height], O = new float[Width * Height];

            public void Set(int i, float r, float g, float b, float a, float h = 0f, float smooth = 0.12f, float occlusion = 1f)
            {
                R[i] = r;
                G[i] = g;
                B[i] = b;
                A[i] = a;
                H[i] = h;
                S[i] = smooth;
                O[i] = occlusion;
            }

            /// <summary>Paints over what is there.</summary>
            public void Over(int i, float r, float g, float b, float a, float h, float smooth)
            {
                if (a <= 0f) return;
                float under = A[i] * (1f - a), sum = a + under;
                R[i] = (r * a + R[i] * under) / sum;
                G[i] = (g * a + G[i] * under) / sum;
                B[i] = (b * a + B[i] * under) / sum;
                H[i] = Lerp(H[i], h, a);
                S[i] = (smooth * a + S[i] * under) / sum;
                A[i] = sum;
            }
        }

        private delegate void Paint(Layers l, int i, float u, float v);

        public static Sheet Generate()
        {
            var l = new Layers();
            Parallel.Invoke(
                () => Fill(l, Kerb, KerbStones, true),
                () => Fill(l, Of(StreetArt.Line), (c, i, u, v) => RoadPaint(c, i, u, v, 40, 1, 0.1f, 5201), true),
                () => Fill(l, Of(StreetArt.Band), (c, i, u, v) => RoadPaint(c, i, u, v, 64, 4, 0.06f, 5211), true),
                () => Gutter(l),
                () => Fill(l, Of(StreetArt.Seal), TarSeal, true),
                () => Fill(l, Of(StreetArt.Skid), Tyre, false),
                () => Fill(l, Of(StreetArt.PatchA), (c, i, u, v) => Patch(c, i, u, v, 54f, 1.01f, 5301), false),
                () => Fill(l, Of(StreetArt.PatchB), (c, i, u, v) => Patch(c, i, u, v, 92f, 1.03f, 5311), false),
                () => Fill(l, Of(StreetArt.CrackA), Crazing, false),
                () => Fill(l, Of(StreetArt.CrackB), LongCrack, false),
                () => Fill(l, Of(StreetArt.Oil), OilStain, false),
                () => LeafPile(l),
                () => TreeSquare(l),
                () => Fill(l, Of(StreetArt.Manhole), ManholeCover, false),
                () => Fill(l, Of(StreetArt.ArrowAhead), (c, i, u, v) => Arrow(c, i, u, v, true, false), false),
                () => Fill(l, Of(StreetArt.ArrowTurn), (c, i, u, v) => Arrow(c, i, u, v, false, true), false),
                () => Fill(l, Of(StreetArt.ArrowBoth), (c, i, u, v) => Arrow(c, i, u, v, true, true), false),
                () => Fill(l, Of(StreetArt.Drain), DrainGrate, false),
                () => Fill(l, Of(StreetArt.Cover), UtilityCover, false),
                () => Fill(l, Of(StreetArt.Pothole), Hole, false),
                () => Fill(l, Of(StreetArt.Paper), NewsSheet, false),
                () => Fill(l, Of(StreetArt.Can), TinCan, false),
                () => Fill(l, Of(StreetArt.Bag), PlasticBag, false));
            return Finish(l);
        }

        private static void Fill(Layers l, Tile t, Paint paint, bool repeats)
        {
            for (int y = 0; y < t.H; y++)
                for (int x = 0; x < t.W; x++)
                {
                    int i = (t.Y + y) * Width + t.X + x;
                    paint(l, i, (x + 0.5f) / t.W, (y + 0.5f) / t.H);
                    // A clear rim keeps filtering from drawing the neighbour's edge.
                    if (!repeats && (x < 2 || y < 2 || x >= t.W - 2 || y >= t.H - 2)) l.A[i] = 0f;
                }
        }

        private static float Speck(int i, int seed) => Hash01(i, seed) - 0.5f;

        // ---------------------------------------------------------------- strips

        private static void KerbStones(Layers l, int i, float u, float v)
        {
            float metres = u * Kerb.Repeat, broad = Fbm(u, v, 9, 1, 4, 5101), fine = Fbm(u, v, 160, 6, 2, 5102), speck = Speck(i, 5103);
            if (v < KerbFace)
            {
                // A channel of cast slabs, black with what the rain brings towards the kerb.
                float slab = metres / 0.9f, joint = MathF.Min(Frac(slab), 1f - Frac(slab)) * 0.9f, across = v / KerbFace;
                float dirt = Clamp01(SmoothStep(0.25f, 1f, across + broad * 0.35f) * 0.9f + (joint < 0.012f ? 0.5f : 0f) + SmoothStep(0.1f, 0f, across) * 0.35f);
                float tone = 118f + broad * 16f + fine * 10f + speck * 22f + (Hash01((int)slab, 5104) - 0.5f) * 14f;
                l.Set(i, Lerp(tone, 47f, dirt), Lerp(tone * 0.985f, 44f, dirt), Lerp(tone * 0.94f, 38f, dirt), 1f, joint < 0.012f ? -0.004f : fine * 0.0006f, 0.16f - dirt * 0.04f, 1f - SmoothStep(0.72f, 1f, across) * 0.45f);
                return;
            }
            float stone = metres / 0.9f + 0.37f, gap = MathF.Min(Frac(stone), 1f - Frac(stone)) * 0.9f;
            float chip = Fbm(u, v, 70, 3, 3, 5105);
            bool open = gap < 0.006f + MathF.Max(0f, chip) * 0.008f;
            if (v < KerbBack)
            {
                float grey = 146f + (Hash01((int)stone, 5106) - 0.5f) * 26f + broad * 12f + speck * 46f + fine * 12f;
                float r = grey, g = grey * 0.985f, b = grey * 0.95f, h = fine * 0.0008f, smooth = 0.2f;
                bool face = v < KerbTop;
                // Tyres black the face and grind the edge pale.
                float scuff = face ? SmoothStep(-0.1f, 0.35f, broad + chip * 0.4f) * 0.55f + 0.18f : SmoothStep(0.15f, 0.6f, broad) * 0.2f;
                float edge = 1f - SmoothStep(0f, 0.035f, MathF.Abs(v - KerbTop));
                scuff *= 1f - edge * 0.6f;
                r = Lerp(r, 58f, scuff);
                g = Lerp(g, 56f, scuff);
                b = Lerp(b, 53f, scuff);
                if (open)
                {
                    r = g = b = 46f;
                    h = -0.006f;
                }
                else if (chip > 0.42f && edge > 0.3f) h = -0.004f;
                l.Set(i, r, g, b, 1f, h, smooth, open ? 0.6f : face ? 0.8f + 0.2f * (v - KerbFace) / (KerbTop - KerbFace) : 1f);
                return;
            }
            // Behind the stones: mortar and grit settling to the level of the paving, with moss in the joint.
            float back = (v - KerbBack) / (1f - KerbBack), seam = SmoothStep(0.08f, 0.02f, back), moss = Clamp01(seam * SmoothStep(-0.1f, 0.3f, Fbm(u, v, 40, 2, 3, 5107)));
            float ground = 150f + broad * 15f + fine * 12f + speck * 20f, stain = SmoothStep(0.05f, 0.5f, Fbm(u, v, 18, 2, 3, 5108)) * 0.35f + seam * 0.45f;
            float slabJoint = MathF.Abs(back - 0.98f) < 0.02f ? 0.3f : 0f;
            stain = Clamp01(stain + slabJoint);
            l.Set(i, Lerp(Lerp(ground, 88f, stain), 74f, moss), Lerp(Lerp(ground * 0.975f, 84f, stain), 86f, moss), Lerp(Lerp(ground * 0.91f, 74f, stain), 46f, moss), 1f, fine * 0.0008f - seam * 0.003f, 0.14f, 1f - seam * 0.25f);
        }

        // Alpha says how long a spot of paint lasts: the thick middle longest, spots over loose stone least.
        private static void RoadPaint(Layers l, int i, float u, float v, int cells, int rows, float margin, int seed)
        {
            float edge = MathF.Min(v, 1f - v) + Fbm(u, v, cells * 3, 2, 2, seed) * margin * 0.5f;
            float wear = 0.62f + Fbm(u, v, cells / 2, rows, 4, seed + 1) * 0.42f + Fbm(u, v, cells * 6, rows * 6, 2, seed + 2) * 0.3f;
            float stone = Hash01(i, seed + 3);
            if (stone > 0.86f) wear -= (stone - 0.86f) * 3.2f;
            float crack = Ridged(u, v, cells, Math.Max(1, rows * 2), 2, seed + 4);
            if (crack > 0.955f) wear -= 0.55f;
            float grime = Clamp01(0.35f + Fbm(u, v, cells / 3, rows, 3, seed + 5) * 0.8f), tone = 206f - grime * 42f + (stone - 0.5f) * 14f;
            l.Set(i, tone, tone * 0.985f, tone * 0.93f, Clamp01(wear) * SmoothStep(margin * 0.35f, margin, edge), 0.0012f, 0.24f);
        }

        private static void TarSeal(Layers l, int i, float u, float v)
        {
            float middle = 0.5f + Fbm(u, 0.5f, 18, 1, 3, 5401) * 0.3f, half = 0.17f + Fbm(u, 0.2f, 60, 1, 2, 5402) * 0.09f;
            float d = MathF.Abs(v - middle);
            float a = SmoothStep(half, half - 0.07f, d), speck = Speck(i, 5403);
            float worn = Clamp01(1f - MathF.Max(0f, Fbm(u, v, 50, 2, 2, 5404)) * 0.8f), tone = 33f + speck * 12f;
            l.Set(i, tone, tone, tone * 1.02f, a * worn, 0.004f * a, 0.38f);
        }

        private static void Tyre(Layers l, int i, float u, float v)
        {
            float ends = SmoothStep(0f, 0.2f, u) * SmoothStep(1f, 0.93f, u), side = SmoothStep(0.03f, 0.16f, MathF.Min(v, 1f - v));
            float streak = 0.62f + Fbm(u, v, 6, 9, 3, 5501) * 0.5f + Fbm(u, v, 180, 12, 2, 5502) * 0.3f;
            float tread = MathF.Abs(v - 0.5f) < 0.07f || MathF.Abs(MathF.Abs(v - 0.5f) - 0.25f) < 0.035f ? 0.55f : 1f;
            l.Set(i, 26f, 26f, 27f, Clamp01(streak) * ends * side * tread * 0.72f, 0f, 0.26f);
        }

        // Dirt and leaves against the kerb (v = 1), thinning out towards the road.
        private static void Gutter(Layers l)
        {
            Tile t = Of(StreetArt.Drift);
            Fill(l, t, (c, i, u, v) =>
            {
                float n = Fbm(u, v, 24, 2, 4, 5601), fine = Fbm(u, v, 200, 12, 2, 5602), speck = Speck(i, 5603);
                float a = SmoothStep(0.25f, 0.95f, v + n * 0.42f) * 0.92f * Clamp01(0.85f + fine * 0.5f);
                float tone = 1f + n * 0.25f + speck * 0.4f;
                c.Set(i, 67f * tone, 57f * tone, 42f * tone, Clamp01(a), 0.004f * a + fine * 0.001f, 0.08f);
            }, true);
            for (int n = 0; n < 520; n++)
            {
                float near = 1f - Hash01(n, 5611) * Hash01(n, 5612);
                Leaf(l, t, Hash01(n, 5610) * t.W, near * (t.H - 8f) + 2f, 5f + Hash01(n, 5613) * 5f, 5614 + n, true);
            }
        }

        /// <summary>One fallen leaf, at most <paramref name="size"/> texels from its middle.</summary>
        private static void Leaf(Layers l, Tile t, float cx, float cy, float size, int seed, bool wraps)
        {
            float turn = Hash01(seed, 1) * 6.2831853f, cos = MathF.Cos(turn), sin = MathF.Sin(turn), slim = 0.42f + Hash01(seed, 2) * 0.25f, kind = Hash01(seed, 3);
            float r = Lerp(96f, 158f, Hash01(seed, 4)), g = r * (kind < 0.5f ? 0.68f : 0.86f), b = r * 0.36f;
            if (kind > 0.88f)
            {
                r = 88f;
                g = 96f;
                b = 46f;
            }
            int reach = (int)MathF.Ceiling(size) + 1;
            for (int y = -reach; y <= reach; y++)
                for (int x = -reach; x <= reach; x++)
                {
                    float px = MathF.Floor(cx) + x, py = MathF.Floor(cy) + y;
                    if (py < 0f || py >= t.H || !wraps && (px < 2f || px >= t.W - 2f || py < 2f || py >= t.H - 2f)) continue;
                    float dx = px + 0.5f - cx, dy = py + 0.5f - cy, a = (dx * cos + dy * sin) / size, c = (dy * cos - dx * sin) / size;
                    float width = slim * (1f - a * a) * (0.85f + 0.15f * a);
                    if (MathF.Abs(a) >= 1f || MathF.Abs(c) > width) continue;
                    float vein = MathF.Abs(c) < 0.05f ? 0.78f : 1f, light = 0.8f + 0.3f * Hash01((int)px, (int)py, seed) + (c > 0f ? 0.08f : -0.06f);
                    int i = (t.Y + (int)py) * Width + t.X + ((int)px % t.W + t.W) % t.W;
                    l.Over(i, r * vein * light, g * vein * light, b * vein * light, Clamp01((width - MathF.Abs(c)) * size * 0.9f), 0.009f * (1f - MathF.Abs(c)), 0.18f);
                }
        }

        // ---------------------------------------------------------------- repairs and cracks

        private static void Patch(Layers l, int i, float u, float v, float tone, float warm, int seed)
        {
            float rag = Fbm(u, v, 7, 3, seed) * 0.035f, edge = MathF.Min(MathF.Min(u, 1f - u), MathF.Min(v, 1f - v)) - 0.045f + rag;
            float a = SmoothStep(0f, 0.012f, edge), seam = SmoothStep(0.045f, 0.012f, edge) * SmoothStep(-0.45f, 0.1f, Fbm(u, v, 5, 2, seed + 1));
            float broad = Fbm(u, v, 3, 3, seed + 2), speck = Speck(i, seed + 3), fine = Fbm(u, v, 60, 2, seed + 4);
            float crack = Ridged(u, v, 3, 3, 3, seed + 5) > 0.94f && broad > 0f ? 1f : 0f;
            float k = tone * (1f + broad * 0.14f + fine * 0.08f) + speck * 26f;
            k = Lerp(k, 30f, Clamp01(seam * 0.85f + crack * 0.75f));
            l.Set(i, k * warm, k, k * (2f - warm) * 0.985f, a, 0.007f * a + fine * 0.0009f - crack * 0.004f, Lerp(0.12f, 0.34f, seam));
        }

        private static float Within(float u, float v) => MathF.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;

        private static void Crazing(Layers l, int i, float u, float v)
        {
            float wu = u + Fbm(u, v, 6, 2, 5701) * 0.03f, wv = v + Fbm(u, v, 6, 2, 5702) * 0.03f;
            Voronoi(Frac(wu), Frac(wv), 11, 5703, out float f1, out float f2, out int id);
            float here = SmoothStep(0.98f, 0.45f, Within(u, v) + Fbm(u, v, 4, 3, 5704) * 0.45f);
            float line = SmoothStep(0.11f, 0.03f, f2 - f1) * here;
            // Plates sink and gather dirt where the net is densest.
            float plate = here * here * (0.12f + 0.3f * Hash01(id, 5705));
            float a = Clamp01(MathF.Max(line * 0.92f, plate));
            float tone = line > plate ? 29f : 58f;
            l.Set(i, tone * 1.03f, tone, tone * 0.93f, a, -0.006f * line, 0.08f, 1f - line * 0.4f);
        }

        private static void LongCrack(Layers l, int i, float u, float v)
        {
            float main = 0.5f + Fbm(u, 0.3f, 4, 1, 4, 5711) * 0.3f, d = MathF.Abs(v - main), ends = SmoothStep(0.02f, 0.14f, MathF.Min(u, 1f - u));
            float wide = 0.007f + MathF.Max(0f, Fbm(u, 0.7f, 9, 1, 2, 5712)) * 0.013f;
            float a = SmoothStep(wide, wide * 0.4f, d) * ends;
            float branch = 0.5f + (u - 0.45f) * 1.1f + Fbm(u, 0.9f, 7, 1, 3, 5713) * 0.16f;
            if (u > 0.45f) a = MathF.Max(a, SmoothStep(0.008f, 0.003f, MathF.Abs(v - branch)) * SmoothStep(0.94f, 0.75f, u));
            float other = 0.5f - (0.36f - u) * 0.9f + Fbm(u, 0.1f, 8, 1, 3, 5714) * 0.14f;
            if (u < 0.36f) a = MathF.Max(a, SmoothStep(0.007f, 0.003f, MathF.Abs(v - other)) * SmoothStep(0.08f, 0.2f, u) * 0.9f);
            float crumbs = SmoothStep(0.05f, 0f, d) * ends * MathF.Max(0f, Fbm(u, v, 40, 2, 5715)) * 0.5f, weed = SmoothStep(0.2f, 0.5f, Fbm(u, v, 9, 2, 5716)) * a;
            l.Set(i, Lerp(30f, 62f, weed), Lerp(29f, 76f, weed), Lerp(27f, 38f, weed), Clamp01(MathF.Max(a * 0.95f, crumbs)), -0.007f * a, 0.06f, 1f - a * 0.4f);
        }

        private static void OilStain(Layers l, int i, float u, float v)
        {
            float r = Within(u, v), n = Fbm(u, v, 4, 4, 5721), body = SmoothStep(0.95f, 0.25f, r + n * 0.5f);
            Voronoi(u, v, 13, 5722, out float f1, out _, out int id);
            float drop = Hash01(id, 5723) > 0.62f && r < 0.86f ? SmoothStep(0.3f, 0.16f, f1) * 0.7f : 0f;
            float a = MathF.Max(body * (0.72f + n * 0.35f), drop);
            l.Set(i, 27f, 26f, 25f, Clamp01(a) * 0.8f, 0f, 0.3f + body * 0.22f);
        }

        private static void Hole(Layers l, int i, float u, float v)
        {
            float r = Within(u, v) + Fbm(u, v, 5, 3, 5731) * 0.3f, a = SmoothStep(0.93f, 0.84f, r), depth = SmoothStep(0.82f, 0.5f, r), grit = Hash01(i, 5732), pebble;
            Voronoi(u, v, 26, 18, 5733, out float f1, out _, out int id);
            pebble = SmoothStep(0.42f, 0.25f, f1) * (Hash01(id, 5734) > 0.45f ? 1f : 0f) * depth;
            float tone = Lerp(70f, 44f, depth) + (grit - 0.5f) * 26f;
            tone = Lerp(tone, 62f + 40f * Hash01(id, 5735), pebble);
            l.Set(i, tone * 1.02f, tone, tone * 0.95f, a, -0.035f * depth + pebble * 0.008f, 0.08f, 1f - 0.45f * depth + pebble * 0.2f);
        }

        // ---------------------------------------------------------------- iron

        private static void Iron(float tone, float rust, int i, out float r, out float g, out float b)
        {
            float speck = Speck(i, 5741) * 14f;
            r = Lerp(tone, 88f, rust) + speck;
            g = Lerp(tone * 0.98f, 64f, rust) + speck * 0.9f;
            b = Lerp(tone * 0.96f, 48f, rust) + speck * 0.8f;
        }

        private static void ManholeCover(Layers l, int i, float u, float v)
        {
            float r = Within(u, v), x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f, rust = Clamp01(0.12f + Fbm(u, v, 5, 3, 5751) * 0.6f);
            float collar = SmoothStep(0.985f, 0.95f, r + Fbm(u, v, 9, 2, 5752) * 0.03f);
            if (r > 0.86f)
            {
                float tone = 66f + Fbm(u, v, 40, 2, 5753) * 16f + Speck(i, 5754) * 24f;
                l.Set(i, tone, tone * 0.98f, tone * 0.94f, collar, r > 0.9f ? 0f : -0.004f, 0.12f, SmoothStep(0.84f, 0.92f, r) * 0.4f + 0.6f);
                return;
            }
            // A rim, then a raised diamond pattern with two lifting slots.
            float a = (x + y) * 6.2f, b = (x - y) * 6.2f, lozenge = MathF.Min(MathF.Abs(Frac(a) - 0.5f), MathF.Abs(Frac(b) - 0.5f));
            bool rim = r > 0.77f, raised = rim || r < 0.72f && lozenge < 0.29f && lozenge > 0.05f, slot = MathF.Abs(MathF.Abs(x) - 0.6f) < 0.045f && MathF.Abs(y) < 0.11f;
            Iron(raised ? 78f : 46f, rust * (raised ? 0.3f : 0.7f), i, out float cr, out float cg, out float cb);
            if (slot) cr = cg = cb = 14f;
            l.Set(i, cr, cg, cb, 1f, slot ? -0.02f : raised ? 0.004f : 0f, raised ? 0.42f : 0.14f, raised ? 1f : 0.75f);
        }

        private static void UtilityCover(Layers l, int i, float u, float v)
        {
            float edge = MathF.Min(MathF.Min(u, 1f - u), MathF.Min(v, 1f - v)), rust = Clamp01(0.2f + Fbm(u, v, 4, 3, 5761) * 0.6f);
            bool frame = edge < 0.11f, gap = edge >= 0.11f && edge < 0.135f, bar = Frac(u * 9f) < 0.42f ^ Frac(v * 9f) < 0.42f;
            Iron(frame ? 76f : bar ? 78f : 52f, rust * 0.6f, i, out float r, out float g, out float b);
            if (gap) r = g = b = 22f;
            l.Set(i, r, g, b, SmoothStep(0.012f, 0.03f, edge), gap ? -0.008f : frame ? 0.002f : bar ? 0.004f : 0f, gap ? 0.1f : 0.32f);
        }

        private static void DrainGrate(Layers l, int i, float u, float v)
        {
            float edge = MathF.Min(MathF.Min(u, 1f - u) * 1.5f, MathF.Min(v, 1f - v)), rust = Clamp01(0.25f + Fbm(u, v, 4, 3, 5771) * 0.6f);
            bool frame = edge < 0.1f, slot = !frame && Frac(u * 9.5f) > 0.42f && MathF.Abs(v - 0.5f) > 0.035f;
            Iron(frame ? 68f : 74f, rust * 0.7f, i, out float r, out float g, out float b);
            float litter = slot ? SmoothStep(0.15f, 0.5f, Fbm(u, v, 5, 3, 5772)) : 0f;
            if (slot)
            {
                r = Lerp(9f, 74f, litter);
                g = Lerp(9f, 62f, litter);
                b = Lerp(8f, 40f, litter);
            }
            l.Set(i, r, g, b, SmoothStep(0.012f, 0.03f, edge), slot ? -0.025f : 0.002f, slot ? 0.05f : 0.35f, slot ? 0.55f + litter * 0.4f : 1f);
        }

        // ---------------------------------------------------------------- arrows

        // Along u in the direction of travel, 4 m long and 1.24 m wide; the turn is towards v = 1, the right.
        private static void Arrow(Layers l, int i, float u, float v, bool ahead, bool turn)
        {
            float x = (u - 0.5f) * 4f, y = (v - 0.5f) * 1.24f, d = 9f;
            float shaftEnd = ahead ? 0.7f : 0.45f, offset = ahead && turn ? -0.14f : turn ? -0.22f : 0f;
            d = MathF.Min(d, Box(x - (shaftEnd - 1.9f) * 0.5f, y - offset, (shaftEnd + 1.9f) * 0.5f, 0.075f));
            if (ahead) d = MathF.Min(d, Head(x - 0.7f, y - offset, 1.2f, 0.3f));
            if (turn)
            {
                float bend = ahead ? -0.35f : 0.38f;
                d = MathF.Min(d, Box(x - bend, y - offset - 0.16f, 0.12f, 0.17f));
                d = MathF.Min(d, Head(y - offset - 0.3f, x - bend, 0.42f, 0.5f));
            }
            float wear = 0.64f + Fbm(u, v, 12, 4, 4, 5781) * 0.42f + Fbm(u, v, 90, 30, 2, 5782) * 0.3f, stone = Hash01(i, 5783);
            if (stone > 0.86f) wear -= (stone - 0.86f) * 3f;
            float tone = 190f + Fbm(u, v, 8, 3, 3, 5784) * 26f + (stone - 0.5f) * 14f;
            l.Set(i, tone, tone * 0.985f, tone * 0.93f, Clamp01(wear) * SmoothStep(0.012f, -0.008f, d), 0.0012f, 0.24f);
        }

        private static float Box(float x, float y, float hx, float hy) => MathF.Max(MathF.Abs(x) - hx, MathF.Abs(y) - hy);

        /// <summary>A triangle from its base at 0 to its point at <paramref name="length"/>.</summary>
        private static float Head(float x, float y, float length, float half) => MathF.Max(-x, MathF.Abs(y) - half * (1f - x / length));

        // ---------------------------------------------------------------- leaves and litter

        private static void LeafPile(Layers l)
        {
            Tile t = Of(StreetArt.Leaves);
            Fill(l, t, (c, i, u, v) =>
            {
                float a = SmoothStep(0.75f, 0.1f, Within(u, v) + Fbm(u, v, 4, 3, 5791) * 0.5f) * 0.4f, tone = 1f + Speck(i, 5792) * 0.4f;
                c.Set(i, 58f * tone, 47f * tone, 32f * tone, a, 0f, 0.08f);
            }, false);
            for (int n = 0; n < 130; n++)
            {
                float turn = Hash01(n, 5793) * 6.2831853f, far = MathF.Pow(Hash01(n, 5794), 0.75f) * 112f;
                Leaf(l, t, 128f + MathF.Cos(turn) * far, 128f + MathF.Sin(turn) * far, 8f + Hash01(n, 5795) * 6f, 5800 + n, false);
            }
        }

        private static void TreeSquare(Layers l)
        {
            Tile t = Of(StreetArt.TreePit);
            Fill(l, t, (c, i, u, v) =>
            {
                float edge = MathF.Min(MathF.Min(u, 1f - u), MathF.Min(v, 1f - v)), n = Fbm(u, v, 5, 4, 6001), fine = Fbm(u, v, 50, 2, 6002), speck = Speck(i, 6003);
                if (edge < 0.075f)
                {
                    // Granite setts frame it.
                    float along = (u < 0.075f || u > 0.925f ? v : u) * 8f, joint = MathF.Min(Frac(along), 1f - Frac(along));
                    float tone = 126f + (Hash01((int)along, (int)(u * 2f) * 2 + (int)(v * 2f), 6004) - 0.5f) * 34f + speck * 26f + fine * 14f;
                    if (joint < 0.05f || edge > 0.068f) tone = 52f;
                    c.Set(i, tone, tone * 0.98f, tone * 0.94f, SmoothStep(0.006f, 0.014f, edge), joint < 0.05f ? -0.004f : 0.006f, 0.16f);
                    return;
                }
                float soil = 1f + n * 0.25f + speck * 0.45f + fine * 0.2f, moss = SmoothStep(0.05f, 0.4f, Fbm(u, v, 7, 3, 6005)) * 0.7f, root = SmoothStep(0.92f, 0.98f, Ridged(u, v, 3, 3, 2, 6006)) * SmoothStep(0.8f, 0.3f, Within(u, v));
                c.Set(i, Lerp(70f * soil, 66f, moss) + root * 18f, Lerp(56f * soil, 78f, moss) + root * 12f, Lerp(39f * soil, 36f, moss) + root * 6f, 1f, fine * 0.003f + n * 0.006f - 0.012f, 0.07f, 0.75f + 0.25f * SmoothStep(0.07f, 0.2f, edge));
            }, false);
            for (int n = 0; n < 46; n++)
                Leaf(l, t, 26f + Hash01(n, 6010) * 204f, 26f + Hash01(n, 6011) * 204f, 7f + Hash01(n, 6012) * 5f, 6020 + n, false);
        }

        private static void NewsSheet(Layers l, int i, float u, float v)
        {
            float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f, cx = x * 0.97f + y * 0.24f, cy = y * 0.97f - x * 0.24f;
            float edge = MathF.Min(0.6f - MathF.Abs(cx), 0.78f - MathF.Abs(cy)) + Fbm(u, v, 5, 2, 6101) * 0.05f;
            float fold = Fbm(u, v, 3, 2, 6102), crease = Ridged(u, v, 3, 3, 2, 6103), dirt = SmoothStep(-0.1f, 0.6f, Fbm(u, v, 3, 3, 6104)) * 0.45f;
            float tone = 196f + fold * 26f - crease * crease * 26f;
            // Rows of print, broken by a picture.
            bool text = MathF.Abs(cx) < 0.48f && cy < 0.42f && Frac(cy * 11f) < 0.45f && Hash01((int)((cx + 1f) * 26f), (int)((cy + 1f) * 11f), 6105) > 0.24f, picture = MathF.Abs(cx) < 0.46f && cy > 0.47f && cy < 0.68f;
            if (text) tone *= 0.66f;
            if (picture) tone *= 0.55f;
            l.Set(i, Lerp(tone, 98f, dirt), Lerp(tone * 0.98f, 88f, dirt), Lerp(tone * 0.91f, 68f, dirt), SmoothStep(0f, 0.03f, edge), 0.012f * fold, 0.16f);
        }

        private static void TinCan(Layers l, int i, float u, float v)
        {
            float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f, dent = Fbm(u, v, 3, 2, 6111) * 0.07f, half = 0.42f - SmoothStep(0.1f, 0f, MathF.Abs(x + 0.1f)) * 0.08f + dent;
            float edge = MathF.Min(0.82f - MathF.Abs(x), half - MathF.Abs(y)), across = Clamp01(MathF.Abs(y) / MathF.Max(0.1f, half));
            float light = MathF.Sqrt(1f - across * across), shine = SmoothStep(0.16f, 0.02f, MathF.Abs(y / half - 0.35f));
            bool end = MathF.Abs(x) > 0.7f;
            float r = end ? 150f : 142f, g = end ? 150f : 38f, b = end ? 148f : 30f;
            if (!end && MathF.Abs(x - 0.05f) < 0.22f && MathF.Abs(y) < 0.2f) r = g = b = 188f;
            float rust = SmoothStep(0.1f, 0.5f, Fbm(u, v, 5, 3, 6112)) * 0.7f, k = 0.45f + light * 0.6f;
            l.Set(i, Lerp(r, 98f, rust) * k + shine * 45f, Lerp(g, 58f, rust) * k + shine * 45f, Lerp(b, 34f, rust) * k + shine * 45f, SmoothStep(0f, 0.04f, edge), 0.055f * light, 0.5f - rust * 0.35f);
        }

        private static void PlasticBag(Layers l, int i, float u, float v)
        {
            float r = Within(u, v) + Fbm(u, v, 3, 3, 6121) * 0.42f, crease = Ridged(u, v, 3, 3, 3, 6122), fold = Fbm(u, v, 4, 3, 6123), dirt = SmoothStep(0f, 0.6f, Fbm(u, v, 3, 3, 6124)) * 0.5f;
            float tone = 158f + fold * 40f + crease * crease * 34f - 20f;
            l.Set(i, Lerp(tone, 90f, dirt), Lerp(tone * 1.01f, 84f, dirt), Lerp(tone * 1.01f, 68f, dirt), SmoothStep(0.86f, 0.78f, r) * 0.94f, 0.03f * (1f - Clamp01(r)) + crease * 0.012f, 0.46f);
        }

        // ---------------------------------------------------------------- finishing

        private static Sheet Finish(Layers l)
        {
            Bleed(l);
            var sheet = new Sheet { Color = new byte[Mips][], Detail = new byte[Mips - 1][] };
            // Normals from the heights in metres. Texels cover different sizes, so slopes use a common 3 mm.
            const float texel = 0.0042f;
            int hw = Width / 2, hh = Height / 2;
            var detail = new float[hw * hh * 4];
            Parallel.For(0, hh, y =>
            {
                for (int x = 0; x < hw; x++)
                {
                    float nx = 0f, ny = 0f, smooth = 0f, occlusion = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        int px = x * 2 + (k & 1), py = y * 2 + (k >> 1), i = py * Width + px;
                        int left = py * Width + (px + Width - 1) % Width, right = py * Width + (px + 1) % Width;
                        int down = Math.Max(0, py - 1) * Width + px, up = Math.Min(Height - 1, py + 1) * Width + px;
                        nx -= (l.H[right] - l.H[left]) / (2f * texel);
                        ny -= (l.H[up] - l.H[down]) / (2f * texel);
                        smooth += l.S[i];
                        occlusion += l.O[i];
                    }
                    nx = Math.Clamp(nx * 0.25f, -1.4f, 1.4f);
                    ny = Math.Clamp(ny * 0.25f, -1.4f, 1.4f);
                    float inv = 1f / MathF.Sqrt(nx * nx + ny * ny + 1f);
                    int o = (y * hw + x) * 4;
                    detail[o] = nx * inv * 0.5f + 0.5f;
                    detail[o + 1] = ny * inv * 0.5f + 0.5f;
                    detail[o + 2] = smooth * 0.25f;
                    detail[o + 3] = occlusion * 0.25f;
                }
            });
            var color = new float[Width * Height * 4];
            for (int i = 0; i < Width * Height; i++)
            {
                color[i * 4] = l.R[i] / 255f;
                color[i * 4 + 1] = l.G[i] / 255f;
                color[i * 4 + 2] = l.B[i] / 255f;
                color[i * 4 + 3] = l.A[i];
            }
            int w = Width, h = Height;
            for (int m = 0; m < Mips; m++, w /= 2, h /= 2)
            {
                sheet.Color[m] = Bytes(color);
                if (m < Mips - 1) color = Halve(color, w, h, true);
            }
            w = hw;
            h = hh;
            for (int m = 0; m < Mips - 1; m++, w /= 2, h /= 2)
            {
                sheet.Detail[m] = Bytes(detail);
                if (m < Mips - 2) detail = Halve(detail, w, h, false);
            }
            return sheet;
        }

        private static byte[] Bytes(float[] v)
        {
            var b = new byte[v.Length];
            for (int i = 0; i < b.Length; i++) b[i] = (byte)Math.Clamp((int)(v[i] * 255f + 0.5f), 0, 255);
            return b;
        }

        /// <summary>The next mip level; colours count by their cover, so clear texels never darken an edge.</summary>
        private static float[] Halve(float[] v, int w, int h, bool covered)
        {
            int hw = w / 2, hh = h / 2;
            var r = new float[hw * hh * 4];
            Parallel.For(0, hh, y =>
            {
                for (int x = 0; x < hw; x++)
                {
                    float a = 0f, b = 0f, c = 0f, d = 0f, sum = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        int i = ((y * 2 + (k >> 1)) * w + x * 2 + (k & 1)) * 4;
                        float weight = covered ? v[i + 3] + 0.002f : 1f;
                        a += v[i] * weight;
                        b += v[i + 1] * weight;
                        c += v[i + 2] * weight;
                        d += v[i + 3];
                        sum += weight;
                    }
                    int o = (y * hw + x) * 4;
                    r[o] = a / sum;
                    r[o + 1] = b / sum;
                    r[o + 2] = c / sum;
                    r[o + 3] = d * 0.25f;
                }
            });
            return r;
        }

        /// <summary>Spreads colour a few texels into the clear parts, so filtered edges keep their colour.</summary>
        private static void Bleed(Layers l)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                var add = new System.Collections.Generic.List<(int To, int From)>();
                for (int y = 193; y < Height - 1; y++)
                    for (int x = 1; x < Width - 1; x++)
                    {
                        int i = y * Width + x;
                        if (l.A[i] > 0.02f) continue;
                        int from = l.A[i - 1] > 0.02f ? i - 1 : l.A[i + 1] > 0.02f ? i + 1 : l.A[i - Width] > 0.02f ? i - Width : l.A[i + Width] > 0.02f ? i + Width : -1;
                        if (from >= 0) add.Add((i, from));
                    }
                foreach ((int to, int from) in add)
                {
                    l.R[to] = l.R[from];
                    l.G[to] = l.G[from];
                    l.B[to] = l.B[from];
                    l.A[to] = MathF.Max(l.A[to], 0.021f);
                }
            }
            for (int i = 193 * Width; i < l.A.Length; i++)
                if (l.A[i] <= 0.0211f) l.A[i] = 0f;
        }
    }
}
