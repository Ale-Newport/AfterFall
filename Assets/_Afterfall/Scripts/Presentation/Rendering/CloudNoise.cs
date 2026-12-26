using System;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The noise all fire and smoke is made of: a cube of <see cref="Size"/>³ texels that repeats on every side. Red: soft
    /// billows; green: the small ones that bite into their edges; blue and alpha: two smooth clouds for flames and for drift.
    /// Pure arithmetic, so it can be made away from the main thread (<see cref="FireMaterials"/> uploads it).
    /// </summary>
    internal static class CloudNoise
    {
        public const int Size = 64;

        public static byte[] Build()
        {
            var texels = new byte[Size * Size * Size * 4];
            int at = 0;
            for (int z = 0; z < Size; z++)
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size, w = (z + 0.5f) / Size;
                        float soft = Smooth(u, v, w, 4, 3, 11), other = Smooth(u, v, w, 4, 4, 47);
                        float cells = 1f - Cells(u, v, w, 4, 5);
                        float small = (1f - Cells(u, v, w, 8, 17)) * 0.62f + (1f - Cells(u, v, w, 16, 29)) * 0.38f;
                        texels[at++] = Byte(Wide(soft * 0.55f + cells * 0.45f, 0.3f, 0.74f));
                        texels[at++] = Byte(Wide(small, 0.25f, 0.85f));
                        texels[at++] = Byte(Wide(Smooth(u, v, w, 4, 4, 83), 0.24f, 0.76f));
                        texels[at++] = Byte(Wide(other, 0.24f, 0.76f));
                    }
            return texels;
        }

        /// <summary>Stretches the part of the range the noise really uses over the whole of it.</summary>
        private static float Wide(float v, float low, float high) => (v - low) / (high - low);

        private static byte Byte(float v) => (byte)Math.Max(0, Math.Min(255, (int)(v * 255f + 0.5f)));

        /// <summary>Gradient noise in octaves, each twice as fine and half as strong, 0 to 1 around a half.</summary>
        private static float Smooth(float u, float v, float w, int cells, int octaves, int seed)
        {
            float sum = 0f, weight = 0.5f, all = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Gradient(u * cells, v * cells, w * cells, cells, seed + i * 131) * weight;
                all += weight;
                weight *= 0.5f;
                cells *= 2;
            }
            return 0.5f + sum / all * 0.72f;
        }

        private static float Gradient(float x, float y, float z, int period, int seed)
        {
            int xi = (int)x, yi = (int)y, zi = (int)z;
            float fx = x - xi, fy = y - yi, fz = z - zi, sum = 0f;
            float wx = Fade(fx), wy = Fade(fy), wz = Fade(fz);
            for (int k = 0; k < 8; k++)
            {
                int a = k & 1, b = k >> 1 & 1, c = k >> 2;
                uint h = Hash((xi + a) % period, (yi + b) % period, (zi + c) % period, seed);
                float dx = fx - a, dy = fy - b, dz = fz - c;
                // One of the twelve directions to the middles of a cube's edges.
                float s = (h & 1) == 0 ? 1f : -1f, t = (h & 2) == 0 ? 1f : -1f, dot;
                switch ((h >> 2) % 3)
                {
                    case 0: dot = s * dx + t * dy; break;
                    case 1: dot = s * dy + t * dz; break;
                    default: dot = s * dx + t * dz; break;
                }
                sum += dot * (a == 1 ? wx : 1f - wx) * (b == 1 ? wy : 1f - wy) * (c == 1 ? wz : 1f - wz);
            }
            return sum;
        }

        /// <summary>Distance to the nearest of the points strewn one to a cell, in cells.</summary>
        private static float Cells(float u, float v, float w, int cells, int seed)
        {
            float x = u * cells, y = v * cells, z = w * cells, best = 4f;
            int xi = (int)x, yi = (int)y, zi = (int)z;
            for (int c = -1; c <= 1; c++)
                for (int b = -1; b <= 1; b++)
                    for (int a = -1; a <= 1; a++)
                    {
                        uint h = Hash((xi + a + cells) % cells, (yi + b + cells) % cells, (zi + c + cells) % cells, seed);
                        float dx = xi + a + (h & 1023) / 1023f - x, dy = yi + b + (h >> 10 & 1023) / 1023f - y, dz = zi + c + (h >> 20 & 1023) / 1023f - z;
                        best = Math.Min(best, dx * dx + dy * dy + dz * dz);
                    }
            return Math.Min(1f, (float)Math.Sqrt(best));
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static uint Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(seed * 2654435761u);
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                h *= 3266489917u;
                return h ^ h >> 16;
            }
        }
    }
}
