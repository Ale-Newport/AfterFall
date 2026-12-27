using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Breaking an item down into the materials it is made of (<see cref="ItemDefinition.Salvage"/>): a shirt into
    /// rags, a radio into wire, a board and scrap. One item at a time, in the same inventory, all or nothing.
    /// </summary>
    public static class SalvageRules
    {
        public static OpResult BreakDown(Inventory inv, int slot, ItemCatalog catalog, List<ItemAmount> gained = null)
        {
            ItemStack st = inv.GetSlot(slot);
            if (st.IsEmpty) return OpResult.Fail("empty", "Nothing there.");
            if (!catalog.TryGet(st.ItemId, out ItemDefinition def)) return OpResult.Fail("unknown", "Unknown item.");
            if (!def.IsSalvageable) return OpResult.Fail("not_salvageable", $"{def.Name} cannot be broken down.");
            if (st.State != null && (st.State.HasContents || st.State.HasFluid)) return OpResult.Fail("not_empty", $"Empty the {def.Name} first.");
            ItemStack taken = inv.TakeFromSlot(slot, 1);
            if (taken.IsEmpty) return OpResult.Fail("reserved", "Item is reserved.");
            if (!inv.TryAddAll(def.Salvage))
            {
                inv.TryAddStack(taken);
                return OpResult.Fail("inventory_full", "No room for what it breaks into.");
            }
            gained?.AddRange(def.Salvage);
            var parts = new List<string>();
            foreach (ItemAmount a in def.Salvage) parts.Add(Names.Counted(a.Quantity, catalog.NameOf(a.ItemId)));
            return OpResult.Success($"Broke down {def.Name}: {string.Join(", ", parts)}.");
        }
    }
}
