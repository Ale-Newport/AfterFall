using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Colony
{
    public sealed partial class ColonySystem
    {
        // What was last looked through for each area. Not saved: looking again finds the same nodes.
        private readonly Dictionary<EntityId, (Vec3 Centre, float Radius, GatherKinds Kinds)> _enlisted = new Dictionary<EntityId, (Vec3, float, GatherKinds)>();

        /// <summary>The woodland inside a gathering area can be worked like the nodes the world began with, once its ground is there.</summary>
        private void EnlistWoodland(WorkZone zone)
        {
            var now = (zone.Center, zone.Radius, zone.Gather);
            if (_enlisted.TryGetValue(zone.Id, out var seen) && seen.Equals(now)) return;
            WorldLayout l = _world.Layout;
            if (l == null) return;
            if (l.IsChunked)
                for (int x = WorldLayout.ChunkOf(zone.Center.X - zone.Radius); x <= WorldLayout.ChunkOf(zone.Center.X + zone.Radius); x++)
                    for (int z = WorldLayout.ChunkOf(zone.Center.Z - zone.Radius); z <= WorldLayout.ChunkOf(zone.Center.Z + zone.Radius); z++)
                        if (l.IsInsideMap(x * WorldLayout.ChunkSize + 1f, z * WorldLayout.ChunkSize + 1f) && !l.HasChunk(x, z)) return;
            WoodlandRules.Enlist(_world, _content, zone);
            _enlisted[zone.Id] = now;
        }
    }
}
