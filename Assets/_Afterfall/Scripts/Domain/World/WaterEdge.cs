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
        public const float Deep = 0.1f;

        /// <summary>How far before the feet that is when the survivor stands at the edge, or in the water (m).</summary>
        public const float ArmsLength = 0.47f;

        /// <summary>How far the survivor walks to the water at most (m): over a beach that hardly slopes the edge lies a few steps on.</summary>
        public const float Farthest = 6f;

        /// <summary>How high over the water the survivor may stand and still put a hand well into it, and how near they step to it on a steep bank (m).</summary>
        private const float Stoop = 0.15f, Closest = 0.22f;

        private const int Ways = 32;
        private const float Step = 0.12f;

        /// <summary>What turning right round for water costs against walking to it (m).</summary>
        private const float TurnRound = 0.9f;

        /// <summary>Whether there is water over the ground at a point, at least <paramref name="deep"/> of it; <paramref name="level"/> is its surface.</summary>
        public static bool Under(WorldLayout layout, float x, float z, float deep, out float level) =>
            layout.WaterAt(x, z, out level) && layout.HeightAt(x, z) <= level - deep;

        // Straight ahead first, then farther to either side.
        private static double Direction(float view, int i, out float aside)
        {
            aside = ((i + 1) / 2) * 360f / Ways;
            return (view + (i % 2 == 0 ? aside : -aside)) * Math.PI / 180.0;
        }

        /// <summary>A fishing cast lands out on open water. Shorten it on a narrow stream and favor the way the angler faces.</summary>
        public static bool Cast(WorldLayout layout, Vec3 from, float view, out Vec3 water)
        {
            water = from;
            if (layout == null) return false;
            for (float r = Farthest; r >= 1f; r -= 0.5f)
                for (int i = 0; i < Ways; i++)
                {
                    double a = Direction(view, i, out _);
                    float x = from.X + (float)Math.Sin(a) * r, z = from.Z + (float)Math.Cos(a) * r;
                    if (!Under(layout, x, z, Deep, out float level)) continue;
                    water = new Vec3(x, level, z);
                    return true;
                }
            return Nearest(layout, from, view, out water);
        }

        /// <summary>
        /// How far from <paramref name="water"/> somebody stands who comes to it from <paramref name="from"/>: at arm's length, and
        /// closer down a bank so steep that they would be too high over it there.
        /// </summary>
        public static float StandOff(WorldLayout layout, Vec3 from, Vec3 water)
        {
            float way = Vec3.DistanceXZ(from, water);
            if (layout == null || way < 1e-3f) return ArmsLength;
            float x = (from.X - water.X) / way, z = (from.Z - water.Z) / way, off = ArmsLength;
            while (off > Closest && layout.HeightAt(water.X + x * off, water.Z + z * off) - water.Y > Stoop) off -= 0.04f;
            return Math.Max(off, Closest);
        }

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
                double a = Direction(view, i, out float aside);
                float cost = aside / 180f * TurnRound;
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
