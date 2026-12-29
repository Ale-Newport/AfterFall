using System;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>Which way a blast drives dust over the ground, and how far it gets before a wall stops it.</summary>
    public static class BlastDust
    {
        /// <summary>
        /// Metres over the ground at which it is looked for a wall: over a curb or a swell in a meadow dust goes on, and a whole
        /// sector of the ring that stopped at one would be a gap in it.
        /// </summary>
        public const float Looks = 0.6f;

        // Steeper than that it is no slope but the side of something.
        private const float Steep = 0.7f;

        /// <summary>The way at an angle round the middle (radians), along ground that faces <paramref name="up"/>.</summary>
        public static Vec3 Along(Vec3 up, float angle)
        {
            float x = (float)Math.Cos(angle), z = (float)Math.Sin(angle);
            return up.Y < Steep ? new Vec3(x, 0f, z) : new Vec3(x, -(x * up.X + z * up.Z) / up.Y, z).Normalized;
        }

        /// <summary>
        /// How hard the puff at a place in the ring is pushed, 0 to 1. Left to chance, neighbours are often all held back or all driven
        /// far, and the thin ring has a gap there and a clump beside it: in this order any few of them have the whole range.
        /// </summary>
        public static float Push(int place, float start) => (float)Math.Sqrt((start + place * 0.6180339887498949) % 1.0);

        /// <summary>How much of so many <paramref name="metres"/> that way is free of walls, 0 to 1.</summary>
        public static float Free(ISmokeSpace space, Vec3 from, Vec3 way, float metres)
        {
            Vec3 at = from + new Vec3(0f, Looks, 0f);
            float share = space.Way(at, at + way * metres);
            return share >= 1f ? 1f : Math.Max(0f, share - 0.3f / metres);
        }
    }
}
