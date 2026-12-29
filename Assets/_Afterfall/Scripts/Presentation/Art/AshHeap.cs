using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The shape of the ash a pyre leaves: a low lumpy heap, half a metre to each side and a metre to each end of its middle, with a
    /// ragged edge that goes down into the ground. Heights are metres over the soot round it.
    /// </summary>
    public static class AshHeap
    {
        /// <summary>Metres over the ground of the sheet of soot, and of the heap on it: the ash lies on the soot, not under it.</summary>
        public const float Soot = 0.015f, Lies = 0.016f;

        public const float HalfWidth = 0.5f;

        /// <summary>How high it lies at a place: some 7 cm in the middle, and below nought beyond its edge.</summary>
        public static float Height(float x, float z)
        {
            float away = (float)Math.Sqrt(x * x / (HalfWidth * HalfWidth) + z * z), side = away > 1e-4f ? 1f / away : 0f;
            float edge = 0.62f + 0.42f * SolidNoise.At(x / HalfWidth * side * 2.3f, 0f, z * side * 4.1f, 351) + 0.16f * (SolidNoise.At(x * 9f, 0f, z * 9f, 352) - 0.5f);
            // Never so far out that the mesh would end before the heap does.
            if (edge > 0.76f) edge = 0.76f + (edge - 0.76f) * 0.4f;
            float r = away / edge, heap = r < 1f ? (float)Math.Pow(1f - r * r, 1.3) : 0f;
            float lumps = SolidNoise.At(x * 7f, 0f, z * 7f, 355), grain = SolidNoise.At(x * 21f, 0f, z * 21f, 356);
            return heap * (0.052f + 0.045f * lumps) + (grain - 0.5f) * 0.012f * Clamp((1.1f - r) * 4f) - 0.05f * Clamp((r - 0.92f) * 9f);
        }

        /// <summary>
        /// How pale it is where it lies so high, 0 to 1 as the eye counts: gray where it is deep, with the soot showing through where
        /// it is thin. Its rim is pale again, or the heap would end in a black line.
        /// </summary>
        public static float Shade(float high, float x, float z)
        {
            float mottled = SolidNoise.At(x * 13f, 0f, z * 13f, 353), fine = SolidNoise.At(x * 37f, 0f, z * 37f, 354);
            float shade = 0.2f + 0.2f * Clamp(high / 0.085f + (mottled - 0.5f) * 0.8f + (fine - 0.5f) * 0.45f - 0.04f);
            return shade + (0.36f - shade) * Clamp(-high / 0.012f);
        }

        private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
