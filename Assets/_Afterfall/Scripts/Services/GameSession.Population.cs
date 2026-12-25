using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Threats;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>How many infected the world holds, where they are, and what walls do to the noises they hear.</summary>
    public sealed partial class GameSession
    {
        private const long UnderOwnRoof = long.MaxValue;
        private readonly System.Collections.Generic.List<EntityId> _roofs = new System.Collections.Generic.List<EntityId>();

        /// <summary>The infected of the whole world: numbers in the land, bodies near the survivor, groups on the move.</summary>
        public InfectedPopulation Population { get; private set; }

        /// <summary>Which building a point is in.</summary>
        public BuildingFootprints Buildings { get; } = new BuildingFootprints();

        partial void CreatePopulation()
        {
            Population = new InfectedPopulation(World, Events, Zombies, Threats, Buildings) { Intensity = InfectedIntensity };
            Threats.Population = Population;
            Zombies.Noise.Shell = ClosedSpaceAt;
            Scheduler.Register(Population, 2);
        }

        /// <summary>The building (or the survivor's own roofs) a point is under, as a number; 0 in the open.</summary>
        private long ClosedSpaceAt(Vec3 p)
        {
            long building = Buildings.At(World.Layout, p);
            if (building != BuildingFootprints.Outside) return building;
            // A list of its own: noises are made while other systems go through World.StructuresNear.
            World.StructureGrid.Query(p, 8f, _roofs);
            foreach (EntityId id in _roofs)
            {
                if (!World.Structures.TryGetValue(id, out Structure s) || !s.PlayerBuilt || !s.IsComplete) continue;
                BuildingDefinition def = Content.Building(s.DefId);
                if (def == null || def.Snap != SnapMode.Roof || s.Position.Y < p.Y + 0.8f || s.Position.Y > p.Y + 5.5f) continue;
                if (Climate.Inside(p, s.Position, s.Yaw, def.SizeX * 0.5f + 0.2f, def.SizeZ * 0.5f + 0.2f)) return UnderOwnRoof;
            }
            return BuildingFootprints.Outside;
        }
    }
}
