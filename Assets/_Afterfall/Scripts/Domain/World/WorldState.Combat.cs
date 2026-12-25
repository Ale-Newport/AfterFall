using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        private DeterministicRandom _combatRng;

        /// <summary>Fights: knockdowns, critical blows, the spread of shots. A stream of its own, so fighting moves no other system's luck.</summary>
        public DeterministicRandom CombatRng => _combatRng ?? (_combatRng = DeterministicRandom.Derive(Seed, "combat:blows"));
    }
}
