using System;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// What a film of water on the street shows of a shop, as in the shader (AfterfallWetStreaks). A lamp is a point and draws a narrow
    /// streak. The windows and the sign of a shop are surfaces: the film is a rough mirror and shows as much of them as they fill of all
    /// it mirrors at that place. Spread over the height of the front like this, the wet pavement never outshines the shop.
    /// </summary>
    public static class WetStreak
    {
        /// <summary>
        /// What lit shop windows shine with (linear light, the brightest of the three colours), as a mirror far off sees them: the lamps
        /// behind the glass more than the dim shelves.
        /// </summary>
        public const float WindowLight = 0.4f;

        /// <summary>
        /// The same for the letters of a sign, over the whole strip they stand on. They glare like lamps, but what they add to the light of
        /// the windows below must leave the street darker than those.
        /// </summary>
        public const float SignLight = 4f;

        /// <summary>Half the length and half the height of what shines, and how high its middle is (m). The windows of two bays share one lamp.</summary>
        public const float WindowHalf = 3.1f, WindowTall = 1.1f, WindowMiddle = 1.75f, SignHalf = 1.4f, SignTall = 0.18f;

        /// <summary>The same half length where a narrow shop or the end of a long one leaves a bay with a lamp of its own.</summary>
        public const float BayHalf = BuildingPlans.DisplayWidth * 0.5f;

        /// <summary>The roughness of a soaked street (squared, as the shader has it).</summary>
        public const float Soaked = 0.1f;

        /// <summary>How much of what a rough mirror shows from one end to the other falls on a strip: its middle so far off, half its width, and how far the mirror scatters there.</summary>
        public static float Filled(float off, float wide, float scatter) => 0.5f * (End((wide - off) / scatter) + End((wide + off) / scatter));

        private static float End(float v) => v / (float)Math.Sqrt(1f + v * v);

        /// <summary>
        /// The share of a front's own light that a level, wet place shows of it, 0 to 1. The front is so far from there, its middle so far
        /// beside the way one looks; the eye is on the other side, so far away and so high.
        /// </summary>
        public static float Shown(float front, float beside, float half, float middle, float tall, float eye, float up, float rough = Soaked)
        {
            float climb = up / eye, slant = 1f - up / (float)Math.Sqrt(up * up + eye * eye);
            float past = Math.Max(Math.Abs(beside) - half, 0f), scatter = 1.7f * rough * (float)Math.Sqrt(front * front + past * past + middle * middle);
            float glossy = 0.03f + 0.97f * slant * slant * slant * slant * slant, aside = past * past / ((front * front + past * past) * MirrorSides.Aside + 0.007f);
            if (aside >= 1f) return 0f;
            return (1f - aside) * (1f - aside) * glossy * Filled(climb * front - middle, tall, scatter) * Filled(beside, half, 0.5f * scatter + 0.3f);
        }
    }
}
