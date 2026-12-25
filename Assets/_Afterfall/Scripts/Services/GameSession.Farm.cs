using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Farming;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    /// <summary>
    /// Farming from the inventory: planting a seed, or putting fertiliser or a spray on the nearest plot in reach. The
    /// rules live in <see cref="FarmingSystem"/>; these find the plot.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>
        /// The nearest finished planter bed or tilled plot within reach of <paramref name="p"/> that
        /// <paramref name="itemId"/> can go on (a seed: an empty plot; fertiliser: one not yet fertilised and not ripe;
        /// a spray: a growing crop not yet sprayed); null when there is none.
        /// </summary>
        public Structure PlotFor(string itemId, Vec3 p)
        {
            if (!Content.Items.TryGet(itemId ?? "", out ItemDefinition def)) return null;
            Structure best = null;
            float bestD = float.MaxValue;
            foreach (Structure s in World.StructuresNear(p, InteractRange + 4f))
            {
                if (s.Crop == null || !s.IsComplete) continue;
                FarmSpec spec = Content.Building(s.DefId)?.Farm;
                if (spec == null || !Suits(s.Crop, spec, def)) continue;
                float d = Vec3.DistanceXZ(s.Position, p) - FootprintRadius(s);
                if (d <= InteractRange && d < bestD)
                {
                    best = s;
                    bestD = d;
                }
            }
            return best;
        }

        private bool Suits(CropState c, FarmSpec spec, ItemDefinition def)
        {
            if (def.Garden == null) return !c.Planted && Farming.CanPlant(def.Id, spec);
            if (c.Ready) return false;
            return def.Garden.Effect == GardenStats.Protect ? c.Planted && !c.Protected : def.Garden.Effect == GardenStats.Mulch ? !c.Mulched : !c.Fertilized;
        }

        /// <summary>Plants the seed in <paramref name="slot"/>, or puts the fertiliser, mulch or spray there on the nearest plot it suits.</summary>
        public OpResult UseOnPlot(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (slot < 0 || slot >= Player.Inventory.SlotCount || Player.Inventory.GetSlot(slot).IsEmpty) return OpResult.Fail("empty", "Nothing selected.");
            string id = Player.Inventory.GetSlot(slot).ItemId;
            Structure plot = PlotFor(id, Player.Position);
            if (plot == null)
            {
                bool garden = Content.Items.Get(id)?.Garden != null;
                return OpResult.Fail("no_plot", garden ? "Stand at a planter bed or a tilled plot where it can go." : "Stand at an empty planter bed or tilled plot to plant it.");
            }
            return Content.Items.Get(id).Garden != null ? Farmed(Farming.Treat(plot, Player.Inventory, id), 1f) : Farmed(Farming.Plant(plot, Player.Inventory, id), 2f);
        }
    }
}
