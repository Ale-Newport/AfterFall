using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.World
{
    /// <summary>An infected that was the survivor: it carries what they had, and drops it where it falls.</summary>
    public sealed class TurnedSurvivor
    {
        public EntityId ZombieId { get; set; }

        /// <summary>Where it last was, should it vanish: the belongings are left there.</summary>
        public Vec3 Position { get; set; }

        public Inventory Belongings { get; set; }
    }

    public sealed partial class WorldState
    {
        /// <summary>The infected the survivor became, oldest first (<see cref="Survival.InfectionRules"/>).</summary>
        public List<TurnedSurvivor> Turned { get; } = new List<TurnedSurvivor>();

        /// <summary>Whether an infected carries the survivor's belongings: it is never taken out of the world for being far away.</summary>
        public bool CarriesBelongings(EntityId zombie)
        {
            for (int i = 0; i < Turned.Count; i++)
                if (Turned[i].ZombieId == zombie) return true;
            return false;
        }
    }
}
