using System;
using Afterfall.Core;
using Afterfall.Domain.AI;

namespace Afterfall.Domain.Items
{
    /// <summary>Which way one projectile leaves, in degrees off the line the weapon points along.</summary>
    public struct ShotOffset
    {
        public float Right, Up;

        public ShotOffset(float right, float up)
        {
            Right = right;
            Up = up;
        }
    }

    /// <summary>What one projectile met: an infected and where on its body.</summary>
    public struct ShotHit
    {
        public EntityId Id;
        public HitZone Zone;

        public ShotHit(EntityId id, HitZone zone)
        {
            Id = id;
            Zone = zone;
        }
    }

    /// <summary>
    /// The game rules of pointing a firearm: how far a shot strays with aim, movement and fast shooting, how shot spreads, and
    /// what a hit does by where it lands. Everything else about a weapon is in <see cref="FirearmRules"/>.
    /// </summary>
    public static class GunRules
    {
        /// <summary>Degrees a shot can stray from a weapon of no accuracy at all, aimed and standing still.</summary>
        public const float WorstSpread = 6f;

        public const float FromHip = 3f, Walking = 1.6f, Running = 2.5f, Crouched = 0.8f;

        /// <summary>Degrees every shot adds to the next ones, the most they add up to, and how much of it goes in a second.</summary>
        public const float BloomPerShot = 0.6f, BloomMax = 4f, BloomRecovery = 4f;

        /// <summary>A charge of shot covers a circle of this radius (metres) at the weapon's range.</summary>
        public const float PatternRadius = 0.55f;

        /// <summary>Damage by where it lands.</summary>
        public const float HeadDamage = 3.5f, LegDamage = 0.7f;

        /// <summary>Of a standing body's height: above this is the head, below that the legs.</summary>
        public const float HeadFrom = 1.5f / 1.8f, LegsBelow = 0.8f / 1.8f;

        /// <summary>Force of a shot for each point of damage, and the most one gives (metres the body is thrown).</summary>
        public const float ForcePerDamage = 0.012f, ForceMax = 1.1f;

        /// <summary>A hit in the legs trips: how long it staggers at least, and the chance to go down.</summary>
        public const float LegStagger = 0.6f, LegKnockdown = 0.25f;

        /// <summary>A whole charge of shot within this many metres fells a body with this chance.</summary>
        public const float FellingRange = 8f, FellingDamage = 55f, FellingChance = 0.5f;

        /// <summary>Degrees round the point of aim within which a single bullet lands.</summary>
        public static float SpreadDegrees(in ShotStats s, bool aiming, bool moving, bool running, bool crouched, float bloom, float arms)
        {
            float spread = (1f - s.Accuracy) * WorstSpread * (aiming ? 1f : FromHip);
            spread *= running ? Running : moving ? Walking : 1f;
            if (crouched) spread *= Crouched;
            return (spread + Math.Max(0f, bloom)) * Math.Max(1f, arms);
        }

        /// <summary>Degrees round the line of a shot within which its pellets fly (0 for a single bullet).</summary>
        public static float PatternDegrees(in ShotStats s) =>
            s.Pellets <= 1 ? 0f : (float)(Math.Atan2(PatternRadius, Math.Max(1f, s.Range)) * 180.0 / Math.PI);

        /// <summary>What is left of <paramref name="bloom"/> after <paramref name="seconds"/> without a shot.</summary>
        public static float BloomAfter(float bloom, double seconds) => Math.Max(0f, bloom - (float)Math.Max(0.0, seconds) * BloomRecovery);

        /// <summary>A direction within <paramref name="degrees"/> of the line; <paramref name="even"/> spreads them evenly over the circle, otherwise most stay near the middle.</summary>
        public static ShotOffset Stray(float degrees, bool even, DeterministicRandom rng)
        {
            double round = rng.NextFloat() * Math.PI * 2.0, share = rng.NextFloat();
            double r = degrees * (even ? Math.Sqrt(share) : share);
            return new ShotOffset((float)(Math.Cos(round) * r), (float)(Math.Sin(round) * r));
        }

        /// <summary>The part of a standing body at <paramref name="height"/> (0 at the feet, 1 at the crown).</summary>
        public static HitZone ZoneAt(float height) => height > HeadFrom ? HitZone.Head : height < LegsBelow ? HitZone.Legs : HitZone.Torso;

        public static float ZoneDamage(HitZone zone) => zone == HitZone.Head ? HeadDamage : zone == HitZone.Legs ? LegDamage : 1f;

        /// <summary>What a shot that did <paramref name="harm"/> does to the body besides.</summary>
        public static HitImpact Impact(in ShotStats s, HitZone zone, float harm, float distance)
        {
            var impact = new HitImpact { Kind = HitKind.Shot, Zone = zone, Force = Math.Min(ForceMax, harm * ForcePerDamage), Critical = zone == HitZone.Head, ByPlayer = true };
            if (zone == HitZone.Legs)
            {
                impact.MinStagger = LegStagger;
                impact.KnockdownChance = LegKnockdown;
            }
            if (s.Pellets > 1 && harm >= FellingDamage && distance <= FellingRange) impact.KnockdownChance = FellingChance;
            return impact;
        }
    }
}
