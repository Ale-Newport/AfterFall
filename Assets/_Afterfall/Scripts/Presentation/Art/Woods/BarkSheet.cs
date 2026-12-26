using System;
using System.Numerics;
using System.Threading.Tasks;
using static Afterfall.Presentation.Art.TextureSynth;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The barks of the forest, one slice each in the order of <see cref="TreeForge.SpruceBark"/> and the rest: plates,
    /// scales, furrows and splits as slopes (red, green), how light a spot is between the crevices and the ridges
    /// (blue) and where the kind's second colour lies (alpha), and the stone of boulders. A slice wraps in both directions and covers
    /// <see cref="Wide"/> by <see cref="Tall"/> metres of a trunk.
    /// </summary>
    public sealed class BarkSheet
    {
        public const int Slices = 6, Width = 512, Height = 1024;
        public const float Wide = 0.85f, Tall = 1.7f;

        /// <summary>Linear colours of a bark: down in its cracks, on its ridges, and of its second growth (lichen, scars).</summary>
        public static readonly Vector3[] Deep =
        {
            new Vector3(0.066f, 0.047f, 0.034f), new Vector3(0.045f, 0.028f, 0.019f), new Vector3(0.05f, 0.043f, 0.037f), new Vector3(0.036f, 0.029f, 0.022f), new Vector3(0.06f, 0.05f, 0.041f), new Vector3(0.075f, 0.071f, 0.063f)
        };
        public static readonly Vector3[] Ridge =
        {
            new Vector3(0.235f, 0.18f, 0.135f), new Vector3(0.25f, 0.165f, 0.112f), new Vector3(0.62f, 0.595f, 0.535f), new Vector3(0.225f, 0.19f, 0.148f), new Vector3(0.285f, 0.262f, 0.228f), new Vector3(0.215f, 0.207f, 0.19f)
        };
        public static readonly Vector3[] Second =
        {
            new Vector3(0.2f, 0.205f, 0.16f), new Vector3(0.3f, 0.215f, 0.155f), new Vector3(0.033f, 0.029f, 0.026f), new Vector3(0.21f, 0.215f, 0.165f), new Vector3(0.12f, 0.08f, 0.052f), new Vector3(0.3f, 0.3f, 0.245f)
        };

        /// <summary>The slices with their mip levels (RGBA): Levels[slice][level].</summary>
        public readonly byte[][][] Levels = new byte[Slices][][];

        public static BarkSheet Paint()
        {
            var sheet = new BarkSheet();
            Parallel.For(0, Slices, s => sheet.Levels[s] = PaintSlice(s));
            return sheet;
        }

        private static byte[][] PaintSlice(int slice)
        {
            var height = new float[Width * Height];
            var tone = new float[Width * Height];
            var second = new float[Width * Height];
            Parallel.For(0, Height, y =>
            {
                float v = (y + 0.5f) / Height;
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    float u = (x + 0.5f) / Width;
                    switch (slice)
                    {
                        case TreeForge.SpruceBark: Spruce(u, v, out height[i], out tone[i], out second[i]); break;
                        case TreeForge.PineBark: Pine(u, v, out height[i], out tone[i], out second[i]); break;
                        case TreeForge.BirchBark: Birch(u, v, out height[i], out tone[i], out second[i]); break;
                        case TreeForge.OakBark: Oak(u, v, out height[i], out tone[i], out second[i]); break;
                        case TreeForge.DeadBark: Bare(u, v, out height[i], out tone[i], out second[i]); break;
                        default: Stone(u, v, out height[i], out tone[i], out second[i]); break;
                    }
                }
            });
            // Heights are in centimetres; a texel is a sixth of one.
            const float texel = Wide * 100f / Width;
            var first = new Vector4[Width * Height];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float At(int dx, int dy) => height[((y + dy + Height) % Height) * Width + (x + dx + Width) % Width];
                    float sx = (At(1, 0) - At(-1, 0)) * 0.5f / texel, sy = (At(0, 1) - At(0, -1)) * 0.5f / texel, inv = 1f / MathF.Sqrt(1f + sx * sx + sy * sy);
                    // Hollows lie in their own shade.
                    float around = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 0.7854f;
                        around += MathF.Max(0f, At((int)(MathF.Cos(a) * 7f), (int)(MathF.Sin(a) * 7f)) - At(0, 0));
                    }
                    int i = y * Width + x;
                    first[i] = new Vector4(-sx * inv, -sy * inv, Clamp01(tone[i]) * Clamp01(1.08f - around * 0.1f), Clamp01(second[i]));
                }
            int levels = 1;
            for (int s = Width; s > 4; s /= 2) levels++;
            var bytes = new byte[levels][];
            Vector4[] level = first;
            for (int k = 0, w = Width, h = Height; k < levels; k++, w /= 2, h /= 2)
            {
                var b = new byte[w * h * 4];
                for (int i = 0; i < w * h; i++)
                {
                    b[i * 4] = Byte(level[i].X * 0.5f + 0.5f);
                    b[i * 4 + 1] = Byte(level[i].Y * 0.5f + 0.5f);
                    b[i * 4 + 2] = Byte(level[i].Z);
                    b[i * 4 + 3] = Byte(level[i].W);
                }
                bytes[k] = b;
                if (k == levels - 1) break;
                var half = new Vector4[w / 2 * (h / 2)];
                for (int y = 0; y < h / 2; y++)
                    for (int x = 0; x < w / 2; x++)
                        half[y * (w / 2) + x] = (level[2 * y * w + 2 * x] + level[2 * y * w + 2 * x + 1] + level[(2 * y + 1) * w + 2 * x] + level[(2 * y + 1) * w + 2 * x + 1]) * 0.25f;
                level = half;
            }
            return bytes;
        }

        private static byte Byte(float x) => (byte)(Clamp01(x) * 255f + 0.5f);

        /// <summary>The colour and slope at a place on a trunk, for drawing without a graphics card; <paramref name="pixels"/> are screen pixels to a metre.</summary>
        public void Sample(int slice, float u, float along, float pixels, out Vector3 albedo, out Vector2 slope)
        {
            int level = Math.Clamp((int)MathF.Round(MathF.Log(MathF.Max(1f, Width / Wide / MathF.Max(1f, pixels)), 2f)), 0, Levels[slice].Length - 1);
            int w = Width >> level, h = Height >> level, x = Math.Clamp((int)(Frac(u) * w), 0, w - 1), y = Math.Clamp((int)(Frac(along / Tall) * h), 0, h - 1), i = (y * w + x) * 4;
            byte[] b = Levels[slice][level];
            slope = new Vector2(b[i] / 127.5f - 1f, b[i + 1] / 127.5f - 1f) * 1.3f;
            albedo = Vector3.Lerp(Vector3.Lerp(Deep[slice], Ridge[slice], b[i + 2] / 255f), Second[slice], b[i + 3] / 255f);
        }

        // ---------------------------------------------------------------- recipes (height in cm)

        // Thin scales that lift at their lower edges, grown over with a skin of lichen.
        private static void Spruce(float u, float v, out float height, out float tone, out float second)
        {
            float wu = u + Fbm(u, v, 7, 13, 3, 611) * 0.045f, wv = v + Fbm(u, v, 7, 13, 3, 617) * 0.024f;
            Voronoi(wu, wv, 19, 27, 621, out float f1, out float f2, out int id);
            float gap = f2 - f1 + Fbm(u, v, 44, 70, 2, 627) * 0.13f, rough = Fbm(u, v, 24, 40, 4, 631), broad = Fbm(u, v, 4, 6, 3, 653);
            // Only some of the joints between the scales are open.
            float open = SmoothStep(-0.25f, 0.35f, Fbm(u, v, 9, 13, 2, 637)), rim = Lerp(1f, SmoothStep(0f, 0.24f, gap), 0.35f + 0.65f * open);
            float lift = Hash01(id, 641), chip = SmoothStep(0.05f, 0.2f, Fbm(wu, wv, 26, 44, 3, 647));
            height = rim * (0.25f + 0.4f * lift) + rough * 0.24f + chip * 0.1f + broad * 0.4f;
            tone = (0.3f + 0.32f * rim) * (0.78f + 0.4f * lift) + rough * 0.3f + chip * 0.1f + broad * 0.16f - 0.06f;
            float skin = Fbm(u, v, 3, 6, 5, 661, 0.6f);
            second = SmoothStep(0.02f, 0.42f, skin + rough * 0.25f) * (0.4f + 0.6f * rim) * 0.62f;
        }

        // Long plates that flake in layers, parted by dark, crooked furrows.
        private static void Pine(float u, float v, out float height, out float tone, out float second)
        {
            float wu = u + Fbm(u, v, 5, 4, 4, 711) * 0.085f, wv = v + Fbm(u, v, 6, 5, 4, 717) * 0.06f;
            Voronoi(wu, wv, 9, 7, 721, out float f1, out float f2, out int id, 0.95f);
            float ragged = Fbm(u, v, 26, 34, 3, 727), gap = f2 - f1 + ragged * 0.13f, plate = SmoothStep(0f, 0.17f, gap);
            // Joints that close up let two plates run into one.
            plate = Lerp(1f, plate, 0.45f + 0.55f * SmoothStep(-0.3f, 0.1f, Fbm(u, v, 6, 7, 2, 729)));
            float flakes = 0f, grain = Fbm(u, v, 38, 84, 3, 741), broad = Fbm(u, v, 3, 4, 3, 747);
            for (int layer = 0; layer < 3; layer++)
                flakes += SmoothStep(-0.02f, 0.05f, Fbm(wu, wv, 11 + 4 * layer, 13 + 5 * layer, 3, 731 + layer * 5) - 0.12f * (layer - 1)) * (0.42f - 0.1f * layer);
            height = plate * (0.7f + 0.55f * flakes) + grain * 0.07f + (1f - plate) * ragged * 0.2f;
            tone = plate * (0.34f + 0.3f * flakes + 0.18f * (Hash01(id, 751) - 0.5f)) + grain * 0.24f + broad * 0.16f + 0.1f;
            second = plate * SmoothStep(0.55f, 0.95f, flakes) * 0.6f;
        }

        // Smooth and white, with dark slits lying across it and black, cracked scars.
        private static void Birch(float u, float v, out float height, out float tone, out float second)
        {
            float slits = 0f;
            for (int layer = 0; layer < 2; layer++)
            {
                int across = layer == 0 ? 7 : 13, up = layer == 0 ? 62 : 120;
                float row = v * up + Fbm(u, v, 5, 8, 2, 811 + layer) * 0.7f;
                int r = (int)MathF.Floor(row), wrapped = (r % up + up) % up;
                float cell = u * across + Hash01(wrapped, 821 + layer) * across;
                int c = (int)MathF.Floor(cell), cw = (c % across + across) % across;
                if (Hash01(cw, wrapped, 823 + layer) > (layer == 0 ? 0.36f : 0.22f)) continue;
                float half = 0.14f + 0.33f * Hash01(cw, wrapped, 827 + layer), dx = MathF.Abs(cell - c - 0.5f) / half, dy = MathF.Abs(row - r - 0.5f) / (0.2f + 0.14f * Hash01(cw, wrapped, 829));
                slits = MathF.Max(slits, SmoothStep(1f, 0.55f, MathF.Sqrt(dx * dx + dy * dy * (1f + dx))) * (layer == 0 ? 1f : 0.7f));
            }
            // Scars where branches were: dark lozenges that split the bark.
            float scar = 0f, crack = 0f;
            for (int k = 0; k < 7; k++)
            {
                float cu = Hash01(k, 841), cv = (k + 0.6f * Hash01(k, 843)) / 7f, w = 0.05f + 0.1f * Hash01(k, 845), h = 0.018f + 0.034f * Hash01(k, 847);
                float dx = MathF.Abs(Frac(u - cu + 0.5f) - 0.5f) / w, dy = MathF.Abs(Frac(v - cv + 0.5f) - 0.5f) / h, d = dx + dy + Fbm(u, v, 22, 40, 3, 851) * 0.55f;
                scar = MathF.Max(scar, SmoothStep(1.05f, 0.8f, d));
                crack = MathF.Max(crack, SmoothStep(1.7f, 0.95f, d) * SmoothStep(0.62f, 0.85f, Ridged(u, v, 14, 20, 2, 853)));
            }
            float cloud = Fbm(u, v, 5, 14, 4, 861), bands = Fbm(u, v, 2, 36, 2, 863), peel = SmoothStep(0.36f, 0.44f, Fbm(u, v, 4, 11, 3, 867));
            float grain = Fbm(u, v, 30, 150, 2, 871), rough = Ridged(u, v, 18, 22, 3, 873);
            height = 0.1f * peel - slits * 0.12f + bands * 0.05f + grain * 0.02f - scar * (0.5f - rough * 0.8f) - crack * 0.35f;
            tone = 0.86f + cloud * 0.2f + bands * 0.13f - peel * 0.13f + grain * 0.07f;
            second = Clamp01(MathF.Max(slits * 0.85f, MathF.Max(scar * (1.1f - 0.55f * rough), crack)));
        }

        // Deep furrows between long ridges that run into each other, broken across by short cracks.
        private static void Oak(float u, float v, out float height, out float tone, out float second)
        {
            float wu = u + Fbm(u, v, 4, 6, 3, 911) * 0.05f;
            float weave = Fbm(wu, v, 13, 5, 2, 921, 0.35f), ridge = SmoothStep(0.03f, 0.3f, MathF.Abs(weave) + Fbm(u, v, 30, 22, 2, 923) * 0.05f);
            float cracks = SmoothStep(0.86f, 0.97f, Ridged(u, v + Fbm(u, v, 12, 12, 2, 927) * 0.02f, 7, 34, 2, 931)), grain = Fbm(u, v, 44, 60, 3, 941);
            float crown = SmoothStep(0.05f, 0.75f, MathF.Abs(weave));
            height = ridge * 1.35f + crown * 0.5f - cracks * ridge * 0.5f + grain * 0.13f;
            tone = ridge * (0.42f + 0.34f * crown) - cracks * 0.22f * ridge + grain * 0.24f + 0.05f;
            second = SmoothStep(0.12f, 0.42f, Fbm(u, v, 5, 6, 4, 951)) * ridge * 0.7f;
        }

        // Grey wood without bark: long grain, drying cracks, a last few strips of bark.
        private static void Bare(float u, float v, out float height, out float tone, out float second)
        {
            float twist = v + 0f, wu = u + Fbm(u, twist, 3, 4, 3, 1011) * 0.035f;
            float grain = Fbm(wu, v, 48, 5, 4, 1021, 0.6f), fine = Fbm(wu, v, 120, 8, 2, 1023);
            // Drying cracks run up the trunk, each for a while.
            float split = 0f;
            for (int k = 0; k < 9; k++)
            {
                float line = (k + 0.7f * Hash01(k, 1031)) / 9f + 0.016f * MathF.Sin((v + Hash01(k, 1033)) * 6.2831853f) + 0.006f * MathF.Sin((v * 3f + Hash01(k, 1035)) * 6.2831853f);
                float off = MathF.Abs(Frac(wu - line + 0.5f) - 0.5f), run = MathF.Abs(Frac(v - Hash01(k, 1037) + 0.5f) - 0.5f) / (0.12f + 0.26f * Hash01(k, 1039));
                split = MathF.Max(split, SmoothStep(1f, 0.6f, run) * SmoothStep(0.0075f, 0.002f, off));
            }
            float strip = SmoothStep(0.3f, 0.36f, Fbm(u, v, 5, 4, 4, 1041)), rough = Fbm(u, v, 26, 26, 3, 1043);
            height = grain * 0.12f + fine * 0.04f - split * 0.9f + strip * (0.45f + rough * 0.3f);
            tone = 0.68f + grain * 0.42f + fine * 0.16f + Fbm(u, v, 4, 5, 3, 1051) * 0.2f - split * 0.8f;
            second = strip * (0.8f + rough * 0.3f);
        }

        // Weathered stone: pits and grain, a few cracks through it, round spots of lichen.
        private static void Stone(float u, float v, out float height, out float tone, out float second)
        {
            float broad = Fbm(u, v, 3, 6, 4, 1111), rough = Fbm(u, v, 14, 28, 4, 1117), grain = Fbm(u, v, 70, 140, 2, 1121);
            float crack = SmoothStep(0.9f, 0.985f, Ridged(u + 0.03f * rough, v, 3, 5, 3, 1123)), pits = SmoothStep(0.22f, 0.5f, Fbm(u, v, 34, 68, 2, 1129));
            Voronoi(u + 0.01f * rough, v + 0.005f * rough, 9, 18, 1133, out float f1, out _, out int id);
            float spot = Hash01(id, 1139), lichen = SmoothStep(0.34f * spot, 0.34f * spot - 0.1f, f1) * SmoothStep(0.45f, 0.6f, spot);
            height = broad * 0.7f + rough * 0.5f + grain * 0.08f - crack * 0.8f - pits * 0.2f;
            tone = 0.55f + broad * 0.35f + rough * 0.4f + grain * 0.22f - crack * 0.5f - pits * 0.22f;
            second = lichen * (0.7f + 0.3f * grain);
        }
    }
}
