using System;
using System.Collections.Generic;
using System.Globalization;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Turns the plants of the <see cref="Woodland"/> into resource nodes when somebody works on them. A tree nobody has
    /// touched costs the world nothing and is not saved; one that has been cut is a node like any other, with its key.
    /// </summary>
    public static class WoodlandRules
    {
        /// <summary>The key of the node a plant becomes: its chunk and its slot ("c3_7:w1042").</summary>
        public static string KeyOf(int tx, int tz, int slot) =>
            string.Concat("c", tx.ToString(CultureInfo.InvariantCulture), "_", tz.ToString(CultureInfo.InvariantCulture)) + ":w" + slot.ToString(CultureInfo.InvariantCulture);

        /// <summary>Whether a node was a plant of the woodland before somebody worked on it.</summary>
        public static bool IsGrowth(ResourceNodeState n)
        {
            int at = n.SeedKey != null ? n.SeedKey.IndexOf(":w", StringComparison.Ordinal) : -1;
            return at > 0 && at + 2 < n.SeedKey.Length && char.IsDigit(n.SeedKey[at + 2]);
        }

        /// <summary>The plants of the tile a place lies on; null where there is no ground yet.</summary>
        public static Woodland.Tile TileAt(WorldState w, float x, float z)
        {
            WorldLayout l = w.Layout;
            if (l == null || !l.IsInsideMap(x, z)) return null;
            int tx = WorldLayout.ChunkOf(x), tz = WorldLayout.ChunkOf(z);
            return l.Woods.Plants(l, w.Seed, l.IsChunked ? l.GetChunk(tx, tz) : null, tx, tz);
        }

        /// <summary>The plant in a slot of the tile at a place that could be worked on.</summary>
        public static bool TryFind(WorldState w, float x, float z, int slot, out Woodland.Tile tile, out Plant plant)
        {
            plant = default;
            tile = TileAt(w, x, z);
            if (tile == null) return false;
            foreach (Plant p in tile.Plants)
            {
                if (p.Slot != slot) continue;
                plant = p;
                return p.NodeId != null;
            }
            return false;
        }

        /// <summary>The node of a plant, made now if it does not exist yet. Null if the plant cannot be worked.</summary>
        public static ResourceNodeState NodeFor(WorldState w, ContentDatabase content, Woodland.Tile tile, in Plant plant)
        {
            string key = KeyOf(tile.X, tile.Z, plant.Slot);
            if (w.TryGetNodeByKey(key, out ResourceNodeState node)) return node;
            ResourceNodeDefinition def = content.Node(plant.NodeId);
            if (def == null) return null;
            node = new ResourceNodeState
            {
                Id = w.Ids.Allocate(), DefId = def.Id, Position = plant.Position, Yaw = plant.Yaw, Scale = plant.Scale, RemainingHarvests = def.Harvests, SeedKey = key
            };
            w.AddNode(node);
            return node;
        }

        /// <summary>
        /// Makes nodes of what grows in a gathering area and may be taken there, so that colonists work the whole wood and
        /// not only the trees the world began with. They belong to the area from now on: they are saved. What a building
        /// stands on is left out and noted in <paramref name="covered"/>, to be taken in once the building is gone.
        /// </summary>
        public static int Enlist(WorldState w, ContentDatabase content, WorkZone zone, List<Vec3> covered = null)
        {
            covered?.Clear();
            int made = 0;
            var near = new List<int>();
            // An area is smaller than a tile, so its corners name all the tiles it reaches.
            for (int corner = 0; corner < 4; corner++)
            {
                float x = zone.Center.X + ((corner & 1) == 0 ? -zone.Radius : zone.Radius), z = zone.Center.Z + (corner < 2 ? -zone.Radius : zone.Radius);
                bool again = false;
                for (int other = 0; other < corner; other++)
                    again |= WorldLayout.ChunkOf(zone.Center.X + ((other & 1) == 0 ? -zone.Radius : zone.Radius)) == WorldLayout.ChunkOf(x) &&
                        WorldLayout.ChunkOf(zone.Center.Z + (other < 2 ? -zone.Radius : zone.Radius)) == WorldLayout.ChunkOf(z);
                if (again) continue;
                Woodland.Tile tile = TileAt(w, x, z);
                if (tile == null) continue;
                tile.Near(zone.Center.X, zone.Center.Z, zone.Radius, near);
                foreach (int i in near)
                {
                    ResourceNodeDefinition def = content.Node(tile.Plants[i].NodeId);
                    if (def == null || (GatherRules.KindsOf(def, content.Items) & zone.Gather) == 0) continue;
                    if (UnderBuilding(w, tile.Plants[i].Position))
                    {
                        covered?.Add(tile.Plants[i].Position);
                        continue;
                    }
                    int before = w.ResourceNodes.Count;
                    ResourceNodeState node = NodeFor(w, content, tile, tile.Plants[i]);
                    node.Touched = true;
                    if (w.ResourceNodes.Count > before) made++;
                }
            }
            return made;
        }

        /// <summary>Whether something a survivor built stands on a place.</summary>
        public static bool UnderBuilding(WorldState w, Vec3 at)
        {
            foreach (Structure s in w.StructuresNear(at, 6f))
                if (s.PlayerBuilt && Vec3.DistanceXZ(s.Position, at) < 2.6f) return true;
            return false;
        }

        /// <summary>
        /// The ground a world made before there was woodland has to keep open: round everything its survivor has built, left
        /// standing or put down, and round everybody in it.
        /// </summary>
        public static List<WoodlandClearing> ClearingsOf(WorldState w)
        {
            var cells = new SortedDictionary<long, WoodlandClearing>();
            void Open(Vec3 p, float radius)
            {
                // One for each square of 4 m is enough; it is wide enough to cover the square.
                long key = ChunkContent.ChunkKey((int)Math.Floor(p.X / 4f), (int)Math.Floor(p.Z / 4f));
                if (cells.TryGetValue(key, out WoodlandClearing had) && had.Radius >= radius) return;
                cells[key] = new WoodlandClearing { X = (float)(Math.Floor(p.X / 4f) * 4.0 + 2.0), Z = (float)(Math.Floor(p.Z / 4f) * 4.0 + 2.0), Radius = radius };
            }
            foreach (Structure s in w.Structures.Values)
                if (s.PlayerBuilt) Open(s.Position, 11f);
            foreach (Vehicles.VehicleState v in w.Vehicles.Values) Open(v.Position, 7f);
            foreach (WorldDrop d in w.Drops.Values) Open(d.Position, 5f);
            foreach (ColonistState c in w.Colonists.Values) Open(c.Position, 5f);
            if (w.Player != null) Open(w.Player.Position, 8f);
            return new List<WoodlandClearing>(cells.Values);
        }
    }
}
