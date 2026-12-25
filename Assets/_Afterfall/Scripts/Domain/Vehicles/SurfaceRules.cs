using System;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>What a wheel stands on.</summary>
    public enum RoadSurface : byte
    {
        Asphalt,
        Gravel,
        Dirt,
        Grass,
        Sand,
        Snow,
        Rock
    }

    /// <summary>How the ground holds the tyres, dry and wet, and how it holds the vehicle back.</summary>
    public static class SurfaceRules
    {
        private static readonly float[]
            Dry = { 1f, 0.70f, 0.68f, 0.60f, 0.45f, 0.35f, 0.75f },
            // Wet sand is firmer than dry sand; everything else gets slippery, and mud the most.
            Wet = { 0.78f, 0.65f, 0.48f, 0.45f, 0.50f, 0.32f, 0.60f },
            Resistance = { 0.012f, 0.022f, 0.030f, 0.050f, 0.090f, 0.070f, 0.030f },
            // Sprung wheels chatter: millimetres the ground throws the body about at speed.
            Rough = { 0f, 0.35f, 0.45f, 0.6f, 0.3f, 0.2f, 1f };

        /// <summary>Share of the grip on dry asphalt, with <paramref name="wet"/> 0 dry .. 1 soaked.</summary>
        public static float Grip(RoadSurface surface, float wet)
        {
            float w = Math.Max(0f, Math.Min(1f, wet));
            return Dry[(int)surface] + (Wet[(int)surface] - Dry[(int)surface]) * w;
        }

        /// <summary>The share of that grip a vehicle's drive gets to the ground: loose ground asks for four driven wheels.</summary>
        public static float Traction(RoadSurface surface, bool fourWheelDrive) =>
            surface == RoadSurface.Asphalt ? 1f : fourWheelDrive ? 1.25f : 0.85f;

        /// <summary>Rolling resistance as a share of the weight.</summary>
        public static float Rolling(RoadSurface surface) => Resistance[(int)surface];

        /// <summary>0 smooth .. 1 rough.</summary>
        public static float Roughness(RoadSurface surface) => Rough[(int)surface];

        /// <summary>Whether tyres throw dust off it when it is dry.</summary>
        public static bool Dusty(RoadSurface surface) => surface == RoadSurface.Gravel || surface == RoadSurface.Dirt || surface == RoadSurface.Sand;
    }
}
