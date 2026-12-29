using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>Water purification tablets (<see cref="ItemDefinition.Purifier"/>): how many tablets, and how much water one treats.</summary>
    public sealed class PurifierStats
    {
        public int Uses { get; set; } = 10;
        public int Ml { get; set; } = 1000;
    }

    /// <summary>
    /// Treating water without a fire: tablets dropped into a vessel of untreated water make it safe, a tablet a litre (a
    /// bigger vessel takes more). They treat what boiling treats (the fluid's <see cref="FluidDefinition.BoilsTo"/>).
    /// </summary>
    public static class PurifyRules
    {
        /// <summary>Tablets left in the tube.</summary>
        public static int UsesLeft(ItemStack st, ItemDefinition def) =>
            def?.Purifier == null ? 0 : Math.Max(0, (int)Math.Round(def.Purifier.Uses * (1f - (st.State?.Spent ?? 0f))));

        /// <summary>The first vessel in <paramref name="inv"/> holding something tablets treat, or -1.</summary>
        public static int VesselToTreat(Inventory inv, ItemCatalog items, Dictionary<string, FluidDefinition> fluids)
        {
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack st = inv.GetSlot(i);
                string f = FluidRules.FluidOf(st);
                if (f == null || FluidRules.Contents(st) <= 0 || !fluids.TryGetValue(f, out FluidDefinition fd) || string.IsNullOrEmpty(fd.BoilsTo)) continue;
                if (items.TryGet(st.ItemId, out ItemDefinition d) && d.Fluid != null) return i;
            }
            return -1;
        }

        /// <summary>Drops tablets from the tube in <paramref name="slot"/> into the first vessel of untreated water carried.</summary>
        public static OpResult Purify(Inventory inv, int slot, ItemCatalog items, Dictionary<string, FluidDefinition> fluids)
        {
            ItemStack tabs = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (tabs.IsEmpty || !items.TryGet(tabs.ItemId, out ItemDefinition def) || def.Purifier == null) return OpResult.Fail("not_purifier", "Those do not treat water.");
            int vessel = VesselToTreat(inv, items, fluids);
            if (vessel < 0) return OpResult.Fail("no_water", "Nothing you carry holds untreated water: fill a bottle at the water first.");
            ItemStack v = inv.GetSlot(vessel);
            ItemDefinition vd = items.Get(v.ItemId);
            FluidDefinition f = fluids[FluidRules.FluidOf(v)];
            int ml = FluidRules.Contents(v);
            int need = Math.Max(1, (ml + def.Purifier.Ml - 1) / def.Purifier.Ml);
            int left = UsesLeft(tabs, def);
            if (left < need)
                return OpResult.Fail("too_few", $"{ml} ml of water takes {need} tablets; the {Names.Common(def.Name)} has {left} left.");
            inv.SetSlotRaw(vessel, v.WithState(v.State.WithFluid(f.BoilsTo, ml)));
            float spent = (tabs.State?.Spent ?? 0f) + (float)need / def.Purifier.Uses;
            if (spent >= 0.999f) inv.TakeFromSlot(slot, 1);
            else inv.SetSlotRaw(slot, tabs.WithState((tabs.State ?? ItemState.Default).WithSpent(spent)));
            return OpResult.Success($"Dropped {need} tablet{(need == 1 ? "" : "s")} into the {Names.Common(vd.Name)}: the water is safe to drink" +
                                    (left - need > 0 ? $" ({left - need} left)." : ", and that was the last of them."));
        }
    }
}
