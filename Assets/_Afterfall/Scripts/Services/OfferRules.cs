using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// What a key still does something at, and what only has a name left: the stump of a felled tree, a pile that is used up, a dry
    /// pump, a marked grave, a body on fire, a dead member of the settlement. Those are named while the survivor looks at them.
    /// Found because they are near, their name would stand in the middle of the screen beside something else, and in the place of
    /// what can be used.
    /// </summary>
    public static class OfferRules
    {
        public static bool Node(GameSession s, EntityId id) =>
            s.World.ResourceNodes.TryGetValue(id, out ResourceNodeState n) && (n.DefId == FuelRules.PumpNode ? FuelRules.PumpProblem(s.Fuel.Pump(id)).Length == 0 : !n.Depleted);

        public static bool Body(WorldState w, EntityId id) => w.Corpses.TryGetValue(id, out CorpseState c) && !c.Burning;

        public static bool Colonist(WorldState w, EntityId id) => w.Colonists.TryGetValue(id, out ColonistState c) && c.Activity != ColonistActivity.Down;

        /// <summary>A mound still wants its marker.</summary>
        public static bool Grave(GraveKind kind) => kind == GraveKind.Mound;
    }
}
