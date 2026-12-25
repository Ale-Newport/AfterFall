using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using static Afterfall.Presentation.Art.TextureSynth;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The shapes of spilt blood, sixteen on one sheet: splashes thrown one way, sprays of drops, runs down a wall, pools
    /// and single drops. A texel holds the slope of the surface (red, green), how thick the blood stands (blue) and how far
    /// inside the shape it lies (alpha: the edge is at one half, so a pool spreads by lowering that limit). Plain C#, so
    /// tools/dotnet can preview it.
    /// </summary>
    public static class BloodAtlas
    {
        public const int Columns = 4, Cell = 256, Size = Columns * Cell;

        /// <summary>The first cell of each kind and how many follow.</summary>
        public const int Splash = 0, Splashes = 4, Spray = 4, Sprays = 2, Run = 6, Runs = 2, Pool = 8, Pools = 4, Drip = 12, Drips = 4;

        /// <summary>A round part of a shape: its middle, half its length and width (cell units, -1..1) and how far it is turned.</summary>
        private struct Part
        {
            public float X, Y, Length, Width, Cos, Sin;
        }

        /// <summary>The finished sheet, four bytes a texel.</summary>
        public static byte[] Generate()
        {
            var sheet = new byte[Size * Size * 4];
            Parallel.For(0, Columns * Columns, i => Paint(sheet, i));
            return sheet;
        }

        private static void Paint(byte[] sheet, int cell)
        {
            var rng = new DeterministicRandom((ulong)(7300 + cell * 17));
            var parts = new List<Part>();
            float grain = 0.014f, broad = 0.05f;
            if (cell < Spray) Thrown(parts, rng);
            else if (cell < Run) Sprayed(parts, rng);
            else if (cell < Pool) Running(parts, rng);
            else if (cell < Drip)
            {
                Pooled(parts, rng);
                grain = 0.035f;
                broad = 0.2f;
            }
            else Dripped(parts, rng);

            var field = new float[Cell * Cell];
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float u = (x + 0.5f) / Cell * 2f - 1f, v = (y + 0.5f) / Cell * 2f - 1f;
                    // The rim wavers: broad lobes, and the grain of what it lies on.
                    float wu = u + (Fbm(u * 0.5f + 0.5f, v * 0.5f + 0.5f, 5, 3, 7400 + cell) - 0.5f) * broad + (Fbm(u * 0.5f + 0.5f, v * 0.5f + 0.5f, 24, 2, 7500 + cell) - 0.5f) * grain;
                    float wv = v + (Fbm(u * 0.5f + 0.5f, v * 0.5f + 0.5f, 5, 3, 7600 + cell) - 0.5f) * broad + (Fbm(u * 0.5f + 0.5f, v * 0.5f + 0.5f, 24, 2, 7700 + cell) - 0.5f) * grain;
                    float f = Inside(parts, wu, wv);
                    // Nothing reaches the edge of its cell.
                    float border = Math.Max(Math.Abs(u), Math.Abs(v));
                    field[y * Cell + x] = f * (1f - SmoothStep(0.9f, 0.98f, border));
                }

            int left = cell % Columns * Cell, bottom = cell / Columns * Cell;
            float Height(int x, int y)
            {
                x = Math.Max(0, Math.Min(Cell - 1, x));
                y = Math.Max(0, Math.Min(Cell - 1, y));
                // It stands with a rounded lip, almost level further in.
                float f = field[y * Cell + x];
                return SmoothStep(0.44f, 0.68f, f) * 0.8f + SmoothStep(0.6f, 1f, f) * 0.2f;
            }
            for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float dx = (Height(x + 1, y) - Height(x - 1, y)) * 2.2f, dy = (Height(x, y + 1) - Height(x, y - 1)) * 2.2f;
                    float n = 1f / (float)Math.Sqrt(dx * dx + dy * dy + 1f);
                    int i = ((bottom + y) * Size + left + x) * 4;
                    sheet[i] = Byte(0.5f - dx * n * 0.5f);
                    sheet[i + 1] = Byte(0.5f - dy * n * 0.5f);
                    sheet[i + 2] = Byte(Height(x, y));
                    sheet[i + 3] = Byte(field[y * Cell + x]);
                }
        }

        private static byte Byte(float v) => (byte)(Clamp01(v) * 255f + 0.5f);

        /// <summary>1 in the middle of the shape, one half on its rim, 0 well outside. Parts that touch flow together.</summary>
        private static float Inside(List<Part> parts, float x, float y)
        {
            float sum = 0f, best = 0f;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                float dx = x - p.X, dy = y - p.Y;
                float a = (dx * p.Cos + dy * p.Sin) / p.Length, b = (dy * p.Cos - dx * p.Sin) / p.Width;
                float d = a * a + b * b;
                if (d >= 4f) continue;
                float f = 1f - 0.5f * (float)Math.Sqrt(d);
                if (f > best) best = f;
                sum += f * f * f * f;
            }
            return Math.Min(1f, Math.Max(best, (float)Math.Sqrt(Math.Sqrt(sum))));
        }

        private static void Blob(List<Part> parts, float x, float y, float length, float width, float turn = 0f)
        {
            parts.Add(new Part { X = x, Y = y, Length = length, Width = width, Cos = (float)Math.Cos(turn), Sin = (float)Math.Sin(turn) });
        }

        /// <summary>Blood thrown along +x: a body, tongues that run ahead of it, and drops thrown further still, longer the further.</summary>
        private static void Thrown(List<Part> parts, DeterministicRandom rng)
        {
            float x0 = -0.42f;
            for (int i = 0; i < 5; i++) Blob(parts, x0 + rng.Range(-0.12f, 0.22f), rng.Range(-0.15f, 0.15f), rng.Range(0.1f, 0.2f), rng.Range(0.08f, 0.15f), rng.Range(-0.4f, 0.4f));
            int tongues = 5 + rng.Range(0, 4);
            for (int i = 0; i < tongues; i++)
            {
                float a = rng.Range(-0.7f, 0.7f), reach = rng.Range(0.25f, 0.75f) * (1f - Math.Abs(a) * 0.5f), w = rng.Range(0.025f, 0.05f);
                float cx = x0 + 0.08f, cy = rng.Range(-0.08f, 0.08f);
                const int steps = 6;
                for (int k = 1; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    Blob(parts, cx + (float)Math.Cos(a) * reach * t, cy + (float)Math.Sin(a) * reach * t, reach / steps, w * (1.15f - 0.75f * t), a);
                }
                // The end gathers into a drop, or has let go of one.
                float end = reach * rng.Range(1.02f, 1.2f);
                Blob(parts, cx + (float)Math.Cos(a) * end, cy + (float)Math.Sin(a) * end, w * 1.5f, w * 0.95f, a);
            }
            for (int i = 0; i < 34; i++)
            {
                float a = rng.Range(-0.85f, 0.85f), far = rng.Range(0.3f, 1.25f), r = 0.006f + 0.026f * rng.Range(0f, 1f) * rng.Range(0f, 1f);
                float x = x0 + (float)Math.Cos(a) * far, y = (float)Math.Sin(a) * far;
                if (Math.Abs(x) < 0.86f && Math.Abs(y) < 0.86f) Blob(parts, x, y, r * (1f + far * 1.3f), r, a);
            }
        }

        /// <summary>No body, only drops in a widening fan.</summary>
        private static void Sprayed(List<Part> parts, DeterministicRandom rng)
        {
            for (int i = 0; i < 70; i++)
            {
                float a = rng.Range(-0.5f, 0.5f), far = 1.7f * (float)Math.Sqrt(rng.Range(0.01f, 1f)), big = rng.Range(0f, 1f);
                float r = 0.007f + 0.045f * big * big * big, x = -0.85f + (float)Math.Cos(a) * far, y = (float)Math.Sin(a) * far;
                if (Math.Abs(x) < 0.84f && Math.Abs(y) < 0.84f) Blob(parts, x, y, r * (1.1f + far), r, a);
            }
        }

        /// <summary>A splash on something upright: +x is down, and it runs.</summary>
        private static void Running(List<Part> parts, DeterministicRandom rng)
        {
            for (int i = 0; i < 6; i++) Blob(parts, -0.5f + rng.Range(-0.12f, 0.12f), rng.Range(-0.26f, 0.26f), rng.Range(0.08f, 0.16f), rng.Range(0.08f, 0.16f));
            for (int i = 0; i < 26; i++)
            {
                float a = rng.Range(0f, 6.283f), far = rng.Range(0.2f, 0.7f), r = 0.008f + 0.028f * rng.Range(0f, 1f) * rng.Range(0f, 1f);
                float x = -0.5f + (float)Math.Cos(a) * far * 0.6f, y = (float)Math.Sin(a) * far;
                if (Math.Abs(x) < 0.86f && Math.Abs(y) < 0.86f) Blob(parts, x, y, r, r);
            }
            for (int i = 0; i < 6; i++)
            {
                float y = -0.3f + 0.12f * i + rng.Range(-0.04f, 0.04f), end = rng.Range(-0.15f, 0.78f), w = rng.Range(0.014f, 0.024f);
                for (float x = -0.5f; x < end; x += 0.045f) Blob(parts, x, y + (float)Math.Sin(x * 9f + i) * 0.008f, 0.05f, w * (1f - 0.3f * (x + 0.5f)));
                Blob(parts, end, y + (float)Math.Sin(end * 9f + i) * 0.008f, w * 2.1f, w * 1.35f);
            }
        }

        /// <summary>
        /// A pool: a few broad lobes about the middle. They rise far above the rim, so there is something of the shape at every
        /// limit from its first patch to its full spread.
        /// </summary>
        private static void Pooled(List<Part> parts, DeterministicRandom rng)
        {
            Blob(parts, 0f, 0f, 0.5f, 0.44f, rng.Range(0f, 3f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f + rng.Range(-0.35f, 0.35f), far = rng.Range(0.24f, 0.48f), r = rng.Range(0.2f, 0.34f);
                Blob(parts, (float)Math.Cos(a) * far, (float)Math.Sin(a) * far, r * rng.Range(1f, 1.4f), r, a);
            }
        }

        /// <summary>One drop that fell: round with a scalloped rim and a few specks thrown from it.</summary>
        private static void Dripped(List<Part> parts, DeterministicRandom rng)
        {
            float r = rng.Range(0.3f, 0.42f);
            Blob(parts, 0f, 0f, r, r * rng.Range(0.8f, 1f), rng.Range(0f, 3f));
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.698f + rng.Range(-0.2f, 0.2f);
                Blob(parts, (float)Math.Cos(a) * r * 0.95f, (float)Math.Sin(a) * r * 0.95f, r * rng.Range(0.12f, 0.28f), r * 0.1f, a);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = rng.Range(0f, 6.283f), far = rng.Range(1.25f, 2f) * r, s = rng.Range(0.02f, 0.05f);
                Blob(parts, (float)Math.Cos(a) * far, (float)Math.Sin(a) * far, s * 1.4f, s, a);
            }
        }
    }
}
