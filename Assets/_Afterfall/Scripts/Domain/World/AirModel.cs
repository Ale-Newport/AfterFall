using System;

namespace Afterfall.Domain.World
{
    /// <summary>What hangs in the air at one moment: everything per metre is the share of the light lost over that metre.</summary>
    public struct AirLook
    {
        /// <summary>Mist on the lowest ground, and how deep it lies (metres until a third is left).</summary>
        public float Mist, MistDepth;

        /// <summary>Haze over the land, which pales what is far away.</summary>
        public float Haze;

        /// <summary>Dust and droplets that show the sun's beams, in the open and in a room.</summary>
        public float Dust, RoomDust;
    }

    /// <summary>
    /// The air by hour and weather: mist at dawn, at dusk and after rain, haze that is thickest in the morning and in
    /// bad weather, and dust in the sunlight. Only the picture uses it; nothing in the simulation sees less for it.
    /// </summary>
    public static class AirModel
    {
        /// <summary>
        /// <paramref name="hour"/> 0–24; daylight, rain, storm and the film of water on the ground 0–1.
        /// </summary>
        public static AirLook At(float hour, float daylight, float rain, float storm, float film)
        {
            float dawn = Rise(4.2f, 6f, hour) * Rise(9.6f, 7f, hour), dusk = Rise(18.6f, 20.4f, hour) * Rise(24f, 21.5f, hour);
            bool night = hour > 21f || hour < 5f;
            // Wind and rain break up what settles on a still night; wet ground steams once the rain is over.
            float still = 1f - 0.75f * Math.Max(rain, storm);
            float steam = rain < 0.1f ? film * daylight : 0f;
            float low = Math.Max(Rise(5f, 6.5f, hour) * Rise(11f, 8f, hour), Rise(15.5f, 18f, hour) * Rise(21f, 19.5f, hour)); // a low sun
            return new AirLook
            {
                Mist = 0.0026f * dawn * still + 0.0011f * dusk * still + (night ? 0.0007f * still : 0f) + 0.0011f * steam + 0.0009f * rain,
                MistDepth = 12f + 22f * Math.Max(rain, steam * 0.4f),
                Haze = 0.00026f * (1f + 0.6f * dawn + 0.35f * dusk + 1.1f * rain + 0.5f * storm),
                Dust = 0.0009f + 0.0012f * low * still + 0.0006f * steam,
                RoomDust = 0.03f
            };
        }

        /// <summary>0 at <paramref name="from"/>, 1 at <paramref name="to"/> (either may be the larger), and between them in proportion.</summary>
        private static float Rise(float from, float to, float x) => Math.Min(1f, Math.Max(0f, (x - from) / (to - from)));
    }
}
