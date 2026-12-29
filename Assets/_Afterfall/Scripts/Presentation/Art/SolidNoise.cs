using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>Chance that is always the same at the same place in space, for what is modelled by the game itself.</summary>
    public static class SolidNoise
    {
        /// <summary>0..1 for a seed and a place, told apart by millimetres.</summary>
        public static float Hash(int seed, float x, float y, float z)
        {
            unchecked
            {
                int h = seed * 73856093 ^ Whole(x * 1000f) * 19349663 ^ Whole(y * 1000f) * 83492791 ^ Whole(z * 1000f) * 2654435;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xffffff) / 16777216f;
            }
        }

        /// <summary>Smooth noise in 0..1 whose lumps are about a metre large.</summary>
        public static float At(float x, float y, float z, int seed)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y), z0 = (int)Math.Floor(z);
            float fx = Smooth(x - x0), fy = Smooth(y - y0), fz = Smooth(z - z0);
            float a = Mix(Mix(Hash(seed, x0, y0, z0), Hash(seed, x0 + 1, y0, z0), fx), Mix(Hash(seed, x0, y0 + 1, z0), Hash(seed, x0 + 1, y0 + 1, z0), fx), fy);
            float b = Mix(Mix(Hash(seed, x0, y0, z0 + 1), Hash(seed, x0 + 1, y0, z0 + 1), fx), Mix(Hash(seed, x0, y0 + 1, z0 + 1), Hash(seed, x0 + 1, y0 + 1, z0 + 1), fx), fy);
            return Mix(a, b, fz);
        }

        private static int Whole(float v) => (int)Math.Round(v);

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static float Mix(float a, float b, float t) => a + (b - a) * t;
    }
}
