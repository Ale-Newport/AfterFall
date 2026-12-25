using System;
using Afterfall.Domain.AI;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Making room with bare arms: a shove hurts nobody but throws the infected back and may fell them, and a boot
    /// finishes one that lies on the ground.
    /// </summary>
    public static class ShoveRules
    {
        public const float Stamina = 7f, Cooldown = 0.75f, Noise = 4f, Reach = 1.4f, Arc = 110f;
        public const int Targets = 3;

        /// <summary>How far a shove throws them, and how long they reel from it at least.</summary>
        public const float Force = 1f, Stagger = 0.8f;

        /// <summary>The chance one goes down, and what makes it likelier: from behind, light on its feet, already reeling.</summary>
        public const float Knockdown = 0.25f, FromBehind = 0.25f, LightFeet = 0.2f, OffBalance = 0.2f;

        /// <summary>Infected with less poise than this are the light, quick ones.</summary>
        public const float LightPoise = 0.8f;

        public const float StompDamage = 20f, StompStamina = 8f, StompCooldown = 0.85f, StompNoise = 6f, StompReach = 1.2f, StompCrit = 0.1f;

        /// <summary>The chance to knock one down; half as good out of breath.</summary>
        public static float KnockdownChance(bool behind, bool light, bool reeling, bool tired)
        {
            float chance = Knockdown + (behind ? FromBehind : 0f) + (light ? LightFeet : 0f) + (reeling ? OffBalance : 0f);
            return Math.Min(1f, tired ? chance * 0.5f : chance);
        }

        public static HitImpact Impact(bool behind, bool light, bool reeling, bool tired) => new HitImpact
        {
            Kind = HitKind.Shove, Force = tired ? Force * 0.5f : Force, MinStagger = tired ? Stagger * 0.5f : Stagger,
            KnockdownChance = KnockdownChance(behind, light, reeling, tired), ByPlayer = true
        };
    }
}
