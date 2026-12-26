using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Construction
{
    /// <summary>
    /// Fibrous plants give way to what is built on them: they are walked over, so they never keep anybody from placing a
    /// foundation, and would grow up through its boards. Where nothing covers the ground any more a world made of chunks grows
    /// them again the next time the place comes into range.
    /// </summary>
    public static class GroundPlants
    {
        // How far a tuft leans over the edge of what stands beside it, how thick a thing has to be to bury one, and how far
        // above or below a plant its floor may be.
        private const float Lean = 0.3f, Narrowest = 0.5f, Storey = 1.2f;

        private const string Visual = "fiber";

        public static bool Grows(ResourceNodeDefinition def) => def != null && def.Visual == Visual;

        /// <summary>Whether a finished piece of the survivor's covers a place on the ground: floors, tents and machines, not walls or snares.</summary>
        public static bool Covers(Structure s, BuildingDefinition def, Vec3 at)
        {
            if (def == null || !s.PlayerBuilt || !s.IsComplete || def.Mount == BuildingDefinition.WallMount || Math.Min(def.SizeX, def.SizeZ) <= Narrowest) return false;
            if (Math.Abs(s.Position.Y - at.Y) > Storey) return false;
            Vec3 local = WorldGenerator.Rotate(at - s.Position, -s.Yaw);
            return Math.Abs(local.X) < def.SizeX * 0.5f + Lean && Math.Abs(local.Z) < def.SizeZ * 0.5f + Lean;
        }

        /// <summary>Whether anything the survivor built covers a place.</summary>
        public static bool Covered(WorldState world, ContentDatabase content, Vec3 at)
        {
            foreach (Structure s in world.StructuresNear(at, 4f))
                if (Covers(s, content.Building(s.DefId), at)) return true;
            return false;
        }

        /// <summary>Takes away the plants under a structure.</summary>
        public static int Clear(WorldState world, ContentDatabase content, Structure s)
        {
            BuildingDefinition def = content.Building(s.DefId);
            if (def == null || !s.PlayerBuilt) return 0;
            var near = new List<EntityId>();
            world.NodeGrid.Query(s.Position, (def.SizeX + def.SizeZ) * 0.5f + Lean, near);
            int gone = 0;
            foreach (EntityId id in near)
            {
                if (!world.ResourceNodes.TryGetValue(id, out ResourceNodeState n) || !Grows(content.Node(n.DefId)) || !Covers(s, def, n.Position)) continue;
                world.RemoveNode(id);
                gone++;
            }
            return gone;
        }

        /// <summary>The same for all that stands, in games saved while plants still grew through the floors.</summary>
        public static int ClearAll(WorldState world, ContentDatabase content)
        {
            int gone = 0;
            foreach (Structure s in world.Structures.Values) gone += Clear(world, content, s);
            return gone;
        }
    }
}
