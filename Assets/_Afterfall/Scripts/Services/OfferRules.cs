using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// What a key still does something at, and what only has a name left: the stump of a felled tree, a pile that is used up, a dry
    /// pump, a marked grave, a body on fire, a dead member of the settlement, sandbags the army has left, a wall of one's own that
    /// could only be taken down. Those are named while the survivor looks at them.
    /// Found because they are near, their name would stand in the middle of the screen beside something else, and in the place of
    /// what can be used.
    /// </summary>
    public static class OfferRules
    {
        public static bool Node(GameSession s, EntityId id) =>
            s.World.ResourceNodes.TryGetValue(id, out ResourceNodeState n) && (n.DefId == FuelRules.PumpNode ? FuelRules.PumpProblem(s.Fuel.Pump(id)).Length == 0 : !n.Depleted);

        public static bool Body(WorldState w, EntityId id) => w.Corpses.TryGetValue(id, out CorpseState c) && !c.Burning;

        public static bool Colonist(WorldState w, EntityId id) => w.Colonists.TryGetValue(id, out ColonistState c) && c.Activity != ColonistActivity.Down;

        /// <summary>
        /// The survivor's own walls can be mended, the world's cannot, and a wall does nothing else. Whatever is only taken down or
        /// packed up again has to be looked at for that: it would be gone by a key held a moment too long.
        /// </summary>
        public static bool Structure(GameSession s, EntityId id)
        {
            if (!s.World.Structures.TryGetValue(id, out Structure it)) return false;
            if (!it.IsComplete || it.Storage != null) return true;
            BuildingDefinition def = s.Content.Building(it.DefId);
            if (def == null || def.IsDoor) return true;
            return it.PlayerBuilt ? it.Health < def.MaxHealth - 0.5f || IsUsed(s, it, def) : !def.IsDefensive;
        }

        /// <summary>Whether it is for something: slept in, sown, lit, worked at, switched on.</summary>
        private static bool IsUsed(GameSession s, Structure it, BuildingDefinition def) =>
            def.IsBed || def.Farm != null || def.Machine != null || def.Generator != null || def.Battery != null || def.Heater != null || def.Light != null || def.Cooker != null ||
            !string.IsNullOrEmpty(def.CraftingStation) || def.Id == LivestockRules.WaterDish || s.PlacedUse(it) != null;

        /// <summary>A mound still wants its marker.</summary>
        public static bool Grave(GraveKind kind) => kind == GraveKind.Mound;
    }
}
