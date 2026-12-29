using System;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// How far the light of a blast goes with a ceiling over it. A light that throws no shadows shines through walls and floors into
    /// every room round it and onto the street, so it may reach hardly farther than its own walls. One that throws them is stopped
    /// by the walls and falls through doorways and windows alone.
    /// </summary>
    public static class BlastLight
    {
        /// <summary>Ways it is looked along, and how many metres.</summary>
        public const int Ways = 16;

        public const float Looks = 25f;

        /// <summary>Metres to the walls beyond which it is a hall, whose light is not worth the shadows.</summary>
        public const float Room = 8f;

        /// <summary>Metres it keeps from the ceiling: past that it would stand in the storey above.</summary>
        public const float UnderCeiling = 0.75f;

        private const float Least = 2.6f, Lowest = 0.4f, Farthest = 14f;

        /// <summary>Metres from a place to what stands round it, the mean of all ways; <see cref="Looks"/> where nothing does.</summary>
        public static float Walls(Vec3 at, ISmokeSpace space)
        {
            float sum = 0f;
            for (int i = 0; i < Ways; i++)
            {
                double a = i * Math.PI * 2.0 / Ways;
                sum += Looks * space.Way(at, at + new Vec3((float)Math.Cos(a) * Looks, 0f, (float)Math.Sin(a) * Looks));
            }
            return sum / Ways;
        }

        /// <summary>Its height over the ground under a ceiling that is <paramref name="overhead"/> metres over it.</summary>
        public static float Height(float high, float overhead) => Math.Min(high, Math.Max(overhead - UnderCeiling, Lowest));

        /// <summary>Metres it reaches without shadows, where it would reach <paramref name="open"/> metres under the sky.</summary>
        public static float Held(float walls, float open) => Math.Min(open, Math.Max(walls * 1.3f, Least));

        /// <summary>Metres it reaches when it throws shadows; 0 where it is to throw none.</summary>
        public static float Shadowed(float walls, float open) => walls > Room ? 0f : Math.Min(open, Math.Min(walls * 2f + 5f, Farthest));
    }
}
