using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The slab over which the road goes on to a bridge. The banks are cut away along the river and a road crosses it at an angle,
    /// so a corner of the deck's end can hang over open air, and the road can lie lower or higher than the deck. The slab begins at the
    /// deck, or on it where the ground stands above it, goes on until the road is whole across its width and within reach of a gentle
    /// ramp, and ends sunk into the road, sloping sideways as the road does there.
    /// </summary>
    public static class BridgeApproach
    {
        /// <summary>How far beyond the deck the slab ends at the least and at the most (m).</summary>
        public const float Beyond = 3f, Farthest = 24f;

        /// <summary>How far the slab stands over what it lies on, and how far its beveled end is sunk.</summary>
        public const float Over = 0.012f, Sunk = 0.05f;

        /// <summary>The bevel at its end.</summary>
        public const float Bevel = 0.3f;

        /// <summary>The kerbs at both sides of the deck.</summary>
        public const float Kerb = 0.7f;

        /// <summary>How much wider than its road a bridge is, on each side.</summary>
        public const float Verge = 1f;

        /// <summary>How steeply it climbs from the deck to ground that stands above it, and at the most falls to a road below.</summary>
        private const float Climb = 0.14f, Fall = 0.2f;

        /// <summary>How far in over the deck ground is looked for, and how closely.</summary>
        private const float Search = 6f, Every = 0.25f;

        /// <summary>A dip in the road from which on it counts as broken off, and how far apart the slab's steps are.</summary>
        private const float Broken = 0.08f, Length = 3f;

        /// <summary>The places across the road at which the ground is measured.</summary>
        private const int Across = 7;

        /// <summary>
        /// A place on the slab: outward from the end of the deck, its height over the deck in the middle, and how much that rises per
        /// meter to the right.
        /// </summary>
        public readonly struct Point
        {
            public readonly float Z, Y, Tilt;

            public Point(float z, float y, float tilt = 0f)
            {
                Z = z;
                Y = y;
                Tilt = tilt;
            }

            public float At(float x) => Y + Tilt * x;
        }

        /// <summary>
        /// The top of the slab from the deck outward. <paramref name="ground"/> gives the height of the ground over the plane of the deck
        /// at a place across the bridge and outward from its end.
        /// </summary>
        public static List<Point> Profile(float width, Func<float, float, float> ground)
        {
            float half = width * 0.5f - Verge, inner = 0f, stands = 0f;
            for (float z = 0.5f; z >= -Search; z -= Every)
            {
                float high = Highest(half, z, ground);
                if (high <= 0.03f) continue;
                inner = Math.Min(inner, z);
                stands = Math.Max(stands, high);
            }
            var top = new List<Point>();
            if (stands > 0f) top.Add(new Point(inner - Math.Max(0.5f, stands / Climb), Over));
            var start = new Point(inner, stands + Over);
            top.Add(start);

            float end = Beyond;
            while (end < Farthest && !(Road(half, end, ground, out Point there) && there.Y >= start.Y - Fall * (end - start.Z))) end += Every;
            // Nowhere near: a road that falls away faster is met where it begins.
            if (end >= Farthest) end = Beyond;
            Road(half, end - Bevel, ground, out Point last);
            last = new Point(end - Bevel, last.Y + Over, last.Tilt);
            int parts = Math.Max(1, (int)Math.Ceiling((last.Z - Math.Max(0f, start.Z)) / Length));
            for (int i = 1; i < parts; i++)
            {
                // Straight from the deck to its end over whatever is missing below; where the road stands higher, along the road.
                float z = last.Z * i / parts, part = (z - start.Z) / (last.Z - start.Z), y = start.Y + (last.Y - start.Y) * part;
                if (Road(half, z, ground, out Point here)) y = Math.Max(y, here.Y + Over);
                top.Add(new Point(z, y, last.Tilt * part));
            }
            top.Add(last);
            Road(half, end, ground, out Point foot);
            top.Add(new Point(end, foot.Y - Sunk, foot.Tilt));
            return top;
        }

        /// <summary>The slab at a distance from the deck's end; its first or last place before and beyond it.</summary>
        public static Point PointAt(List<Point> top, float z)
        {
            if (z <= top[0].Z) return top[0];
            for (int i = 1; i < top.Count; i++)
                if (z <= top[i].Z)
                {
                    Point a = top[i - 1], b = top[i];
                    float part = (z - a.Z) / (b.Z - a.Z);
                    return new Point(z, a.Y + (b.Y - a.Y) * part, a.Tilt + (b.Tilt - a.Tilt) * part);
                }
            return top[top.Count - 1];
        }

        /// <summary>The height of the slab at a place across it and outward from the deck's end; the deck itself before it and nothing beyond.</summary>
        public static float TopAt(List<Point> top, float x, float z) =>
            z <= top[0].Z ? 0f : z > top[top.Count - 1].Z ? float.MinValue : PointAt(top, z).At(x);

        private static float Highest(float half, float z, Func<float, float, float> ground)
        {
            float high = float.MinValue;
            for (int i = 0; i < Across; i++) high = Math.Max(high, ground(Place(half, i), z));
            return high;
        }

        private static float Place(float half, int i) => half * (2f * i / (Across - 1) - 1f);

        /// <summary>
        /// The road at a distance from the deck: its height and its slope to the side as most of its width has them, so that a hole at its
        /// edge does not count. Returns whether there is no such hole.
        /// </summary>
        private static bool Road(float half, float z, Func<float, float, float> ground, out Point road)
        {
            var heights = new float[Across];
            var sorted = new float[Across - 1];
            for (int i = 0; i < Across; i++) heights[i] = ground(Place(half, i), z);
            float apart = 2f * half / (Across - 1);
            for (int i = 0; i + 1 < Across; i++) sorted[i] = (heights[i + 1] - heights[i]) / apart;
            Array.Sort(sorted);
            float tilt = (sorted[Across / 2 - 1] + sorted[Across / 2]) * 0.5f;
            for (int i = 0; i < Across; i++) heights[i] -= tilt * Place(half, i);
            Array.Sort(heights);
            road = new Point(z, heights[Across / 2], tilt);
            return heights[0] >= road.Y - Broken;
        }
    }
}
