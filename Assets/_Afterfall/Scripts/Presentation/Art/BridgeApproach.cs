using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The slab over which the road goes on to a bridge. The banks are cut away along the river and a road crosses it at an angle,
    /// so a corner of the deck's end can hang over open air, and the road can lie some centimeters lower or higher than the deck. The
    /// slab begins at the deck, or on it where the ground stands above it, and ends sunk into the road.
    /// </summary>
    public static class BridgeApproach
    {
        /// <summary>How far beyond the deck the slab ends (m).</summary>
        public const float Beyond = 3f;

        /// <summary>How far the slab stands over what it lies on, and how far its beveled end is sunk.</summary>
        public const float Over = 0.012f, Sunk = 0.05f;

        /// <summary>The bevel at its end.</summary>
        public const float Bevel = 0.3f;

        /// <summary>The kerbs at both sides of the deck.</summary>
        public const float Kerb = 0.7f;

        /// <summary>How steeply it climbs from the deck to ground that stands above it.</summary>
        private const float Climb = 0.14f;

        /// <summary>How far in over the deck ground is looked for, and how closely.</summary>
        private const float Search = 6f, Every = 0.25f;

        /// <summary>A step on a road: its place, outward from the end of the deck, and its height over the deck.</summary>
        public readonly struct Point
        {
            public readonly float Z, Y;

            public Point(float z, float y)
            {
                Z = z;
                Y = y;
            }
        }

        /// <summary>
        /// The top of the slab from the deck outward. <paramref name="ground"/> gives the height of the ground over the plane of the deck
        /// at a place across the bridge and outward from its end.
        /// </summary>
        public static List<Point> Profile(float width, Func<float, float, float> ground)
        {
            float half = width * 0.5f - Kerb, inner = 0f, stands = 0f;
            for (float z = 0.5f; z >= -Search; z -= Every)
            {
                float high = Highest(half, z, ground);
                if (high <= 0.03f) continue;
                inner = Math.Min(inner, z);
                stands = Math.Max(stands, high);
            }
            var top = new List<Point>();
            if (stands > 0f) top.Add(new Point(inner - Math.Max(0.5f, stands / Climb), Over));
            top.Add(new Point(inner, stands + Over));
            top.Add(new Point(Beyond - Bevel, Middle(half, Beyond - Bevel, ground) + Over));
            top.Add(new Point(Beyond, Middle(half, Beyond, ground) - Sunk));
            return top;
        }

        /// <summary>The height of the slab at a place outward from the deck's end; the deck itself before it and nothing beyond.</summary>
        public static float TopAt(List<Point> top, float z)
        {
            if (z <= top[0].Z) return 0f;
            for (int i = 1; i < top.Count; i++)
                if (z <= top[i].Z) return top[i - 1].Y + (top[i].Y - top[i - 1].Y) * (z - top[i - 1].Z) / (top[i].Z - top[i - 1].Z);
            return float.MinValue;
        }

        private static float Highest(float half, float z, Func<float, float, float> ground)
        {
            float high = float.MinValue;
            for (int i = 0; i <= 6; i++) high = Math.Max(high, ground(half * (i / 3f - 1f), z));
            return high;
        }

        /// <summary>The height in the middle of all across the road: a hole or a heap at its side does not count.</summary>
        private static float Middle(float half, float z, Func<float, float, float> ground)
        {
            var heights = new float[7];
            for (int i = 0; i < heights.Length; i++) heights[i] = ground(half * (i / 3f - 1f), z);
            Array.Sort(heights);
            return heights[3];
        }
    }
}
