using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// What lies in a vehicle when it first comes into the world: the load of its trade and a few small things in the glovebox,
    /// from the loot tables, each vehicle out of a stream of its own (its key), so that no other place's loot moves.
    /// </summary>
    public static class VehicleLoot
    {
        private const string Glovebox = "vehicle_glovebox";

        /// <summary>Loads a new vehicle from <paramref name="table"/> ("" leaves it as it is).</summary>
        public static void Load(WorldState world, ContentDatabase content, VehicleState v, string table)
        {
            if (string.IsNullOrEmpty(table) || v.Storage == null || !content.LootTables.TryGetValue(table, out LootTable load)) return;
            string key = "vehicle load:" + v.SeedKey;
            float abundance = world.Settings.LootAbundance;
            Put(content, v.Storage, load, DeterministicRandom.Derive(world.Seed, key), abundance);
            string more = More(table);
            if (more.Length > 0) CatalogLoot.Fill(content, v.Storage, more, world.Seed, key, abundance);
            if (v.Glovebox != null && content.LootTables.TryGetValue(Glovebox, out LootTable small))
                Put(content, v.Glovebox, small, DeterministicRandom.Derive(world.Seed, key + ":glovebox"), abundance);
        }

        private static void Put(ContentDatabase content, Inventory into, LootTable table, DeterministicRandom rng, float abundance)
        {
            foreach (ItemAmount a in table.Roll(rng, abundance))
                if (content.Items.Contains(a.ItemId)) into.AddUpTo(a.ItemId, a.Quantity);
        }

        /// <summary>The place whose catalogue finds a load is filled up from.</summary>
        private static string More(string table) =>
            table == "vehicle_ambulance" ? "medical" : table == "vehicle_tools" ? "toolbox" : table == "vehicle_goods" ? "store" : table == "vehicle_farm" ? "barn" : "";

        /// <summary>
        /// Whether the vehicle of a building may appear in a world that has been lived in: not on top of something that was built,
        /// not into another vehicle or a burnt-out one, and not nearer to the survivor than <paramref name="clear"/>. The others stand where they always
        /// did and are not asked.
        /// </summary>
        public static bool SpotIsFree(WorldState world, VehicleSeed seed, float clear = FleetRules.ClearOfSurvivor)
        {
            if (!seed.Key.StartsWith(BasinWorld.ServicePrefix, StringComparison.Ordinal)) return true;
            float wide = FleetRules.HalfWidth(seed.DefId), half = FleetRules.HalfLength(seed.DefId);
            if (world.Player != null && Vec3.DistanceXZ(world.Player.Position, seed.Position) < half + clear) return false;
            foreach (VehicleState o in world.Vehicles.Values)
                if (Vec3.DistanceXZ(o.Position, seed.Position) < 8f &&
                    FleetRules.Touch(seed.Position, seed.Yaw, wide + 0.3f, half + 0.3f, o.Position, o.Yaw, FleetRules.HalfWidth(o.DefId), FleetRules.HalfLength(o.DefId))) return false;
            foreach (Structure s in world.StructuresNear(seed.Position, half + 2.5f))
                if (s.PlayerBuilt && Vec3.DistanceXZ(s.Position, seed.Position) < half + 2.5f) return false;
            // The burnt-out cars of a fallen street kept clear of the vehicles that were there then, not of those that came later.
            var near = new List<EntityId>();
            world.NodeGrid.Query(seed.Position, half + 3f, near);
            foreach (EntityId id in near)
                if (world.ResourceNodes.TryGetValue(id, out ResourceNodeState n) && OutbreakState.IsWreck(n.SeedKey) &&
                    FleetRules.Touch(seed.Position, seed.Yaw, wide + 0.3f, half + 0.3f, n.Position, n.Yaw, 0.95f, 2.3f)) return false;
            return true;
        }
    }
}
