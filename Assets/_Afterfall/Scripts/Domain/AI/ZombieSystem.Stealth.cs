using System;
using Afterfall.Domain.World;

namespace Afterfall.Domain.AI
{
    public sealed partial class ZombieSystem
    {
        /// <summary>Multiplies the distance at which a crouched survivor is seen (skill); 1 when unset.</summary>
        public Func<float> SneakSight { get; set; }

        /// <summary>
        /// Seeing a crouched survivor is not yet noticing them: one that was not hunting takes a moment to make out what it sees,
        /// longer further off. Within arm's reach (<see cref="StealthRules.SenseRadius"/>), or on their feet, there is no such moment.
        /// </summary>
        private static bool Notices(ZombieState z, ZombieArchetype a, bool sees, float distance, PlayerState player, float dt)
        {
            bool hunting = z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack;
            if (!sees)
            {
                if (!hunting && z.Awareness > 0f) z.Awareness = Math.Max(0f, z.Awareness - dt / StealthRules.ForgetSeconds);
                return false;
            }
            if (hunting || !player.Activity.Crouching || distance <= StealthRules.SenseRadius(z, a, player.Position, true, false))
            {
                MadeOut(z);
                return true;
            }
            z.Awareness = Math.Min(1f, z.Awareness + dt / StealthRules.SecondsToNotice(a, distance) + Instant);
            return z.Awareness >= 1f;
        }

        /// <summary>It knows of the survivor. One that was after somebody else begins its hunt for the survivor now.</summary>
        private static void MadeOut(ZombieState z)
        {
            if (z.Awareness < 1f && Hunts(z)) z.ModeTime = 0f;
            z.Awareness = 1f;
        }
    }
}
