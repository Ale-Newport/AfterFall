using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Where a hand goes into open water. <see cref="WorldLayout.WaterAt"/> counts the damp shore as water too, a hand's breadth
    /// above the surface: here the ground has to lie under it, or the survivor would kneel down on dry gravel.
    /// </summary>
    public static class WaterEdge
    {
        /// <summary>How deep the water is where a bottle goes in (m).</summary>
        public const float Deep = 0.06f;

        /// <summary>How far before the feet that is when the survivor stands at the edge, or in the water (m).</summary>
        public const float ArmsLength = 0.47f;

        /// <summary>How far the survivor walks to the water at most (m): over a beach that hardly slopes the edge lies a few steps on.</summary>
        public const float Farthest = 6f;

        private const int Ways = 32;
        private const float Step = 0.12f;

        /// <summary>What turning right round for water costs against walking to it (m).</summary>
        private const float TurnRound = 0.9f;

        /// <summary>Whether there is water over the ground at a point, at least <paramref name="deep"/> of it; <paramref name="level"/> is its surface.</summary>
        public static bool Under(WorldLayout layout, float x, float z, float deep, out float level) =>
            layout.WaterAt(x, z, out level) && layout.HeightAt(x, z) <= level - deep;

        /// <summary>
        /// The nearest water a hand can be put into, on its surface; of two as near the one toward which the survivor looks
        /// (<paramref name="view"/>, degrees, 0 north). False when there is none within <see cref="Farthest"/>.
        /// </summary>
        public static bool Nearest(WorldLayout layout, Vec3 from, float view, out Vec3 water)
        {
            water = from;
            if (layout == null) return false;
            float best = float.MaxValue;
            for (int i = 0; i < Ways; i++)
            {
                // Straight ahead first, then further and further to both sides.
                float aside = ((i + 1) / 2) * 360f / Ways, cost = aside / 180f * TurnRound;
                double a = (view + (i % 2 == 0 ? aside : -aside)) * Math.PI / 180.0;
                float east = (float)Math.Sin(a), north = (float)Math.Cos(a);
                for (float r = ArmsLength; r <= Farthest && r + cost < best; r += Step)
                {
                    if (!Under(layout, from.X + east * r, from.Z + north * r, Deep, out float level)) continue;
                    best = r + cost;
                    water = new Vec3(from.X + east * r, level, from.Z + north * r);
                    break;
                }
            }
            return best < float.MaxValue;
        }
    }
}
