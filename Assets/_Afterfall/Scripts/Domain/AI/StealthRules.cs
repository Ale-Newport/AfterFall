using System;
using Afterfall.Core;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// Sneaking up on the infected: how near they sense somebody whatever way they look, how long they take to make out
    /// somebody crouched in their sight, and who can be taken down from behind.
    /// </summary>
    public static class StealthRules
    {
        /// <summary>What crouching and sprinting make of the distance at which an infected senses somebody without seeing them.</summary>
        public const float CrouchedSense = 0.45f, SprintingSense = 1.3f;

        /// <summary>Of a crouched survivor behind it (more than <see cref="BehindDegrees"/> off its facing) it senses less still.</summary>
        public const float BehindSense = 0.6f, BehindDegrees = 100f;

        /// <summary>Seconds a crouched survivor can be in view before an infected reacts: close by, and far off. One on their feet is noticed at once.</summary>
        public const float NoticeSeconds = 0.4f, NoticeSecondsFar = 1.2f;

        /// <summary>Seconds until one that had half made somebody out has forgotten it.</summary>
        public const float ForgetSeconds = 2.5f;

        /// <summary>A takedown: how near, and from how wide an arc behind the infected (degrees).</summary>
        public const float TakedownReach = 1.5f, TakedownArc = 120f;

        public const float TakedownStamina = 6f, TakedownCooldown = 1f, TakedownNoise = 2f, TakedownDamage = 3f;

        /// <summary>Metres within which moving crouched past an unaware infected teaches something.</summary>
        public const float PracticeRange = 25f, PracticePerSecond = 0.15f;

        /// <summary>The distance within which the infected senses a target whatever way it faces.</summary>
        public static float SenseRadius(ZombieState z, ZombieArchetype a, Vec3 target, bool crouching, bool sprinting)
        {
            float r = a.ProximitySense * (crouching ? CrouchedSense : sprinting ? SprintingSense : 1f);
            return crouching && Behind(z, target, 360f - 2f * BehindDegrees) ? r * BehindSense : r;
        }

        /// <summary>Whether <paramref name="point"/> lies in the arc of <paramref name="arc"/> degrees behind the infected.</summary>
        public static bool Behind(ZombieState z, Vec3 point, float arc) => !PerceptionRules.InViewCone(z.Position, z.Yaw, point, 360f - arc);

        /// <summary>Seconds in view before it reacts to somebody crouched <paramref name="distance"/> metres away.</summary>
        public static float SecondsToNotice(ZombieArchetype a, float distance)
        {
            float far = Math.Max(0f, Math.Min(1f, (distance - 3f) / Math.Max(1f, a.SightRange * 0.6f - 3f)));
            return NoticeSeconds + (NoticeSecondsFar - NoticeSeconds) * far;
        }

        /// <summary>It is after somebody else (a walker of the street, a colonist) and does not know of the survivor.</summary>
        public static bool HuntsAnother(ZombieState z) => z.Awareness < 1f && !z.IsDown && (z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack);

        /// <summary>It neither hunts nor has made anybody out: going about its business, or only looking for the source of a noise.</summary>
        public static bool Unaware(ZombieState z) =>
            !z.IsDead && !z.IsDown && z.Awareness < 1f && (z.Mode == ZombieMode.Idle || z.Mode == ZombieMode.Wander || z.Mode == ZombieMode.Investigate || z.Mode == ZombieMode.Search);

        /// <summary>Whether one that is after the survivor, on its feet or knocked down, is within <paramref name="range"/> of them on the same floor.</summary>
        public static bool Pressed(World.WorldState world, Vec3 survivor, float range)
        {
            foreach (ZombieState z in world.Zombies.Values)
            {
                if (z.IsDead || Vec3.DistanceXZ(z.Position, survivor) > range || Math.Abs(z.Position.Y - survivor.Y) > 2.5f) continue;
                if (z.IsDown || (!HuntsAnother(z) && (z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack))) return true;
            }
            return false;
        }
    }
}
