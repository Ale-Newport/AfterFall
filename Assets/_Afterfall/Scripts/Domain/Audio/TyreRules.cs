using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>What tyres leave on the ground and throw up from it: rubber where it is hard and dry, ruts and dust where it is loose.</summary>
    public static class TyreRules
    {
        /// <summary>How dark the mark is, 0..1; 0 = none.</summary>
        public static float Mark(Ground under, float slip, float speed, float wet)
        {
            slip = Math.Abs(slip);
            speed = Math.Abs(speed);
            if (speed < 0.6f || under == Ground.Water) return 0f;
            if (!FootstepRules.Loose(under))
                // Wet asphalt takes no rubber.
                return 0.62f * EngineSoundRules.Skid(slip, speed) * (1f - 0.85f * Clamp(wet));
            float soft = Softness(under);
            // Where the ground is soft even a rolling tyre leaves its track; a sliding one digs.
            return Math.Min(0.6f, soft * (0.3f + 0.5f * SynthVoice.Smooth((slip - 0.25f) / 0.6f)));
        }

        /// <summary>The size of a puff of dust or smoke (m), 0 = none.</summary>
        public static float Dust(Ground under, float slip, float speed, float wet)
        {
            speed = Math.Abs(speed);
            float slide = EngineSoundRules.Skid(slip, speed);
            if (!FootstepRules.Loose(under)) return slide > 0.45f && wet < 0.3f ? 0.6f + 0.4f * slide : 0f; // the smoke of a skid
            if (wet > 0.35f || under == Ground.Snow || under == Ground.Mud || under == Ground.Water || under == Ground.Grass) return 0f;
            float k = Math.Max(slide, SynthVoice.Smooth((speed - 6f) / 14f));
            return k < 0.1f ? 0f : 0.65f + 0.75f * k;
        }

        /// <summary>Metres between two puffs of one wheel, and seconds where it spins on the spot: close enough to be one cloud.</summary>
        public const float DustEvery = 0.4f, DustPause = 0.09f;

        /// <summary>The size of a puff when it is thrown up, as a share of its full size (the shader lets it grow).</summary>
        public const float DustBorn = 0.42f;

        /// <summary>The colour of what flies up: dry dust is paler than the ground it comes from.</summary>
        public static (float R, float G, float B) DustColour(Ground under)
        {
            switch (under)
            {
                case Ground.Sand:
                    return (0.86f, 0.78f, 0.62f);
                case Ground.Gravel:
                    return (0.82f, 0.78f, 0.71f);
                case Ground.Dirt:
                case Ground.Leaves:
                    return (0.74f, 0.64f, 0.51f);
                default:
                    return (0.9f, 0.9f, 0.92f);
            }
        }

        /// <summary>How much of what lies behind a fresh puff it hides, 0..1. Several lie behind each other.</summary>
        public static float DustThickness(Ground under) => FootstepRules.Loose(under) ? 0.24f : 0.2f;

        /// <summary>
        /// How far a wheel slides, 1 = a full skid. The wheels of the physics let go of a hard road under the pull of the engine
        /// long before a real tyre would, so along the road only a braked wheel squeals and leaves rubber there; on loose ground
        /// a pulling one digs as well.
        /// </summary>
        /// <param name="along">Slip in the direction the wheel rolls.</param>
        /// <param name="across">Slip to the side.</param>
        /// <param name="braked">The pedal or the hand brake holds the wheel back.</param>
        public static float Slip(float along, float across, bool braked, Ground under)
        {
            float rolling = braked || FootstepRules.Loose(under) ? Math.Abs(along) / 0.8f : 0f;
            return Math.Min(1f, Math.Max(rolling, Math.Abs(across) / 0.4f));
        }

        private static float Softness(Ground under)
        {
            switch (under)
            {
                case Ground.Mud:
                case Ground.Snow:
                    return 0.9f;
                case Ground.Sand:
                case Ground.Dirt:
                    return 0.65f;
                case Ground.Grass:
                case Ground.Leaves:
                    return 0.45f;
                case Ground.Gravel:
                    return 0.35f;
                default:
                    return 0f;
            }
        }

        private static float Clamp(float x) => Math.Max(0f, Math.Min(1f, x));
    }
}
