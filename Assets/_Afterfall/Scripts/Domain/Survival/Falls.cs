using System;
using Afterfall.Core;

namespace Afterfall.Domain.Survival
{
    /// <summary>What a drop does to the survivor: a jump off a crate nothing, one storey a jolt, two a broken leg, three the end.</summary>
    public static class FallRules
    {
        /// <summary>Metres one lands from unhurt.</summary>
        public const float SafeMetres = 2.3f;

        /// <summary>From here on a leg may break, and from <see cref="SurelyBreaks"/> it does.</summary>
        public const float MayBreak = 3.6f, SurelyBreaks = 6.5f;

        /// <summary>A full load makes a fall this much deeper.</summary>
        public const float LoadedFactor = 0.2f;

        /// <summary>Health a fall of <paramref name="metres"/> costs; <paramref name="load"/> is how far over the comfortable weight the survivor carries (0..1).</summary>
        public static float Damage(float metres, float load = 0f)
        {
            float x = metres * (1f + LoadedFactor * Math.Max(0f, Math.Min(1f, load))) - SafeMetres;
            return x <= 0f ? 0f : 9f * x + 1.6f * x * x;
        }

        /// <summary>The chance that a leg breaks.</summary>
        public static float BreakChance(float metres) => Math.Max(0f, Math.Min(1f, (metres - MayBreak) / (SurelyBreaks - MayBreak)));

        /// <summary>The leg wound a fall leaves, if any.</summary>
        public static bool BreaksLeg(float metres, DeterministicRandom rng, out string leg)
        {
            leg = null;
            float chance = BreakChance(metres);
            if (chance <= 0f || !rng.Chance(chance)) return false;
            leg = rng.Chance(0.5f) ? "left leg" : "right leg";
            return true;
        }
    }
}
