using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>What the strategic view says of the colony while there is nobody in it.</summary>
    public static class ColonyWords
    {
        /// <summary>A place further than this from where the game began is not near the start.</summary>
        private const float NearStart = 1500f;

        /// <summary>Where the first people to ask are, in the worlds that have places for them near the start; else that there are some.</summary>
        public static string NobodyYet(WorldState world)
        {
            WorldLayout layout = world.Layout;
            var places = new List<string>();
            foreach (ColonistState c in world.Colonists.Values)
            {
                if (c.Recruited || places.Count == 2 || Vec3.DistanceXZ(c.Position, layout.PlayerSpawn) > NearStart) continue;
                // Those with a story of their own; the others are met on the way.
                if (c.SeedKey.Length > 0 || !(layout.PoiAt(c.Position.X, c.Position.Z) is PoiInfo place) || places.Contains(place.Name)) continue;
                places.Add(place.Name);
            }
            string where = places.Count == 0 ? "Other survivors are out there, in houses and in the streets"
                : $"Survivors are hiding at {string.Join(" and ", places)}{(layout.Version >= 2 ? ", and more around the world" : "")}";
            return $"No colonists yet. {where} — talk to them once you have a spare bedroll{(layout.Version >= 2 ? "; some ask for something first" : "")}.";
        }
    }
}
