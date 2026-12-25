using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// What lets a street full of infected think at once: those far from the survivor think less often (in longer steps, so
    /// nothing runs slower), one calls the others when it finds prey, and only a few batter the same door.
    /// </summary>
    public sealed partial class ZombieSystem
    {
        /// <summary>Within this distance of the survivor an infected thinks at every tick; up to <see cref="MidRange"/> five times a second, beyond it twice.</summary>
        public const float NearRange = 30f;

        public const float MidRange = 70f;
        private const float MidPeriod = 0.2f, FarPeriod = 0.5f;

        /// <summary>How far the moan of one that has found prey is heard (m), and the seconds before the same one calls again.</summary>
        public const float MoanRadius = 16f;

        public const double MoanPause = 20.0;

        /// <summary>Most infected battering the same structure at once: there is no more room at a door.</summary>
        public const int MostBatterers = 4;

        private readonly List<EntityId> _ids = new List<EntityId>();
        private readonly List<EntityId> _gone = new List<EntityId>();
        private readonly Dictionary<EntityId, int> _batterers = new Dictionary<EntityId, int>();
        private long _noisesHeard;

        /// <summary>Thoughts since the session began (diagnostics and tests).</summary>
        public long Thoughts { get; private set; }

        private void SortIds()
        {
            _ids.Clear();
            foreach (EntityId id in _world.Zombies.Keys) _ids.Add(id);
            _ids.Sort();
        }

        /// <summary>Spreads infected made at the same moment over different ticks.</summary>
        public static float FirstLag(EntityId id) => id.Value % 5 * 0.1f;

        /// <summary>After someone it has seen.</summary>
        private static bool Hunts(ZombieState z) => z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack;

        private bool ThinksNow(ZombieState z, PlayerState player, bool newNoise, float hearingFactor)
        {
            float period = 0f;
            if (player != null && !Hunts(z) && !z.BreachTarget.IsValid && z.AtWindow.Length == 0)
            {
                float d = Vec3.Distance(z.Position, player.Position);
                period = d <= NearRange ? 0f : d <= MidRange ? MidPeriod : FarPeriod;
            }
            // Ticks are not exact fractions of a second: half a millisecond short is on time.
            bool now = z.Lag >= period - 0.0005f || (newNoise && Noise.TryHear(z.Position, _content.Archetype(z.Archetype).HearingMultiplier * hearingFactor, out _));
            if (now) Thoughts++;
            return now;
        }

        /// <summary>
        /// Finding prey, it calls whoever is near. They come to look; hearing a call never makes anyone call in turn, only seeing
        /// the prey for themselves does.
        /// </summary>
        private void Moan(ZombieState z, double now)
        {
            if (now < z.MoansAt) return;
            z.MoansAt = now + MoanPause;
            Noise.Emit(z.Position, MoanRadius, now, "moan");
            _bus?.Publish(new InfectedMoaned(z.Id, z.Position));
        }

        private void CountBatterers()
        {
            _batterers.Clear();
            foreach (ZombieState z in _world.Zombies.Values)
            {
                if (z.IsDead || !z.BreachTarget.IsValid) continue;
                _batterers.TryGetValue(z.BreachTarget, out int n);
                _batterers[z.BreachTarget] = n + 1;
            }
        }

        private bool JoinBatterers(EntityId structure)
        {
            _batterers.TryGetValue(structure, out int n);
            if (n >= MostBatterers) return false;
            _batterers[structure] = n + 1;
            return true;
        }
    }
}
