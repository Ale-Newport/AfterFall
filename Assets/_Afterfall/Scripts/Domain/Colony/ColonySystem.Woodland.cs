using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Colony
{
    public sealed partial class ColonySystem
    {
        private sealed class Enlisted
        {
            public Vec3 Centre;
            public float Radius;
            public GatherKinds Kinds;

            /// <summary>The plants of the area a building stands on.</summary>
            public readonly List<Vec3> Covered = new List<Vec3>();
        }

        // What was last looked through for each area. Not saved: looking again finds the same nodes, now as well as after loading.
        private readonly Dictionary<EntityId, Enlisted> _enlisted = new Dictionary<EntityId, Enlisted>();

        /// <summary>The woodland inside a gathering area can be worked like the nodes the world began with, once its ground is there.</summary>
        private void EnlistWoodland(WorkZone zone)
        {
            if (_enlisted.TryGetValue(zone.Id, out Enlisted seen) && seen.Centre.Equals(zone.Center) && seen.Radius == zone.Radius && seen.Kinds == zone.Gather && StillCovered(seen)) return;
            WorldLayout l = _world.Layout;
            if (l == null) return;
            if (l.IsChunked)
                for (int x = WorldLayout.ChunkOf(zone.Center.X - zone.Radius); x <= WorldLayout.ChunkOf(zone.Center.X + zone.Radius); x++)
                    for (int z = WorldLayout.ChunkOf(zone.Center.Z - zone.Radius); z <= WorldLayout.ChunkOf(zone.Center.Z + zone.Radius); z++)
                        if (l.IsInsideMap(x * WorldLayout.ChunkSize + 1f, z * WorldLayout.ChunkSize + 1f) && !l.HasChunk(x, z)) return;
            if (seen == null) _enlisted[zone.Id] = seen = new Enlisted();
            seen.Centre = zone.Center;
            seen.Radius = zone.Radius;
            seen.Kinds = zone.Gather;
            WoodlandRules.Enlist(_world, _content, zone, seen.Covered);
        }

        // A tree whose building was taken down belongs to the area at once, not only after the game has been loaded.
        private bool StillCovered(Enlisted area)
        {
            foreach (Vec3 at in area.Covered)
                if (!WoodlandRules.UnderBuilding(_world, at)) return false;
            return true;
        }
    }
}
