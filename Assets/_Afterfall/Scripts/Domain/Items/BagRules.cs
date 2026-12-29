using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Bags, cases and boxes that carry items of their own (<see cref="ContainerStats"/>). What a bag holds lives in
    /// its <see cref="ItemState.Contents"/>, so it travels, saves and drops with the bag; carried, the contents weigh
    /// less by the bag's <see cref="ContainerStats.WeightReduction"/> (<see cref="Inventory.StackWeight"/>). A bag
    /// holds at most its slots and weight, never a bag that is not empty, and only what it accepts.
    /// </summary>
    public static class BagRules
    {
        public static bool IsBag(ItemCatalog catalog, ItemStack st) =>
            !st.IsEmpty && catalog.TryGet(st.ItemId, out ItemDefinition d) && d.Container != null;

        /// <summary>Stacks inside a bag (none for an empty bag or anything else).</summary>
        public static IReadOnlyList<ItemStack> Contents(ItemStack bag) =>
            bag.State != null && bag.State.HasContents ? bag.State.Contents : Array.Empty<ItemStack>();

        /// <summary>Weight of what a bag holds, before its weight reduction.</summary>
        public static float ContentsWeight(ItemCatalog catalog, ItemStack bag)
        {
            float w = 0f;
            foreach (ItemStack c in Contents(bag)) w += Inventory.StackWeight(catalog, c);
            return w;
        }

        /// <summary>
        /// Puts up to <paramref name="quantity"/> of the stack in <paramref name="from"/>'s slot into the bag in
        /// <paramref name="bagInv"/>'s slot: as many as fit by slots and weight. Fails, saying why, when none fit.
        /// </summary>
        public static OpResult PutIn(Inventory bagInv, int bagSlot, Inventory from, int fromSlot, int quantity, ItemCatalog catalog)
        {
            ItemStack bag = bagInv.GetSlot(bagSlot);
            ItemStack item = fromSlot >= 0 && fromSlot < from.SlotCount ? from.GetSlot(fromSlot) : ItemStack.Empty;
            if (bag.IsEmpty || !catalog.TryGet(bag.ItemId, out ItemDefinition bagDef) || bagDef.Container == null)
                return OpResult.Fail("not_bag", "That is not something to put things in.");
            if (item.IsEmpty) return OpResult.Fail("empty", "Nothing to put in.");
            if (bagInv == from && bagSlot == fromSlot) return OpResult.Fail("same", $"The {bagDef.Name} cannot go inside itself.");
            if (!catalog.TryGet(item.ItemId, out ItemDefinition def)) return OpResult.Fail("unknown", "Unknown item.");
            if (item.State != null && item.State.HasContents) return OpResult.Fail("not_empty", $"Empty the {def.Name} before putting it in a bag.");
            if (!Accepts(bagDef.Container, def)) return OpResult.Fail("refused", $"The {bagDef.Name} is not made to hold {def.Name}.");
            if (bagInv.ReservedOutgoing(bag.ItemId) > 0) return OpResult.Fail("reserved", $"The {bagDef.Name} is reserved.");

            Inventory inside = Unpack(bag, bagDef, catalog);
            int fits = Math.Min(Math.Min(quantity, item.Quantity), inside.SpaceFor(item.ItemId, item.State));
            if (fits <= 0)
            {
                bool heavy = inside.SpaceFor(item.ItemId, item.State) == 0 && inside.FirstEmptySlot() >= 0;
                return OpResult.Fail(heavy ? "too_heavy" : "full",
                    heavy ? $"Too heavy for the {bagDef.Name} ({ContentsWeight(catalog, bag):0.#}/{bagDef.Container.MaxWeight:0.#} kg)." : $"The {bagDef.Name} is full.");
            }
            ItemStack taken = from.TakeFromSlot(fromSlot, fits);
            if (taken.IsEmpty) return OpResult.Fail("reserved", "Item is reserved.");
            if (!inside.TryAddStack(taken))
            {
                from.TryAddStack(taken);
                return OpResult.Fail("full", $"The {bagDef.Name} is full.");
            }
            Repack(bagInv, bagSlot, inside);
            return OpResult.Success($"Put {Names.Counted(taken.Quantity, def.Name)} in the {bagDef.Name}.");
        }

        /// <summary>Takes up to <paramref name="quantity"/> of the bag's stack at <paramref name="index"/> out into <paramref name="to"/>.</summary>
        public static OpResult TakeOut(Inventory bagInv, int bagSlot, int index, int quantity, Inventory to, ItemCatalog catalog)
        {
            ItemStack bag = bagInv.GetSlot(bagSlot);
            if (bag.IsEmpty || !catalog.TryGet(bag.ItemId, out ItemDefinition bagDef) || bagDef.Container == null)
                return OpResult.Fail("not_bag", "That is not a bag.");
            IReadOnlyList<ItemStack> contents = Contents(bag);
            if (index < 0 || index >= contents.Count || contents[index].IsEmpty) return OpResult.Fail("empty", "Nothing there.");
            if (bagInv.ReservedOutgoing(bag.ItemId) > 0) return OpResult.Fail("reserved", $"The {bagDef.Name} is reserved.");

            Inventory inside = Unpack(bag, bagDef, catalog);
            ItemStack st = inside.GetSlot(index);
            // The bag's own weight already counts what it holds, so only the slots are checked here.
            int fits = Math.Min(Math.Min(quantity, st.Quantity), SlotSpace(to, st));
            if (fits <= 0) return OpResult.Fail("inventory_full", "No room to take it out.");
            ItemStack taken = inside.TakeFromSlot(index, fits);
            if (!to.TryAddStack(taken))
            {
                inside.TryAddStack(taken);
                return OpResult.Fail("inventory_full", "No room to take it out.");
            }
            Repack(bagInv, bagSlot, inside);
            return OpResult.Success($"Took {Names.Counted(taken.Quantity, catalog.NameOf(taken.ItemId))} out of the {bagDef.Name}.");
        }

        /// <summary>Takes out everything that fits; the rest stays in the bag.</summary>
        public static OpResult Empty(Inventory bagInv, int bagSlot, Inventory to, ItemCatalog catalog)
        {
            int moved = 0;
            for (int guard = 0; guard < 64 && Contents(bagInv.GetSlot(bagSlot)).Count > 0; guard++)
            {
                OpResult r = TakeOut(bagInv, bagSlot, 0, int.MaxValue, to, catalog);
                if (!r.Ok) return moved > 0 ? OpResult.Success("Took out what fits; the rest stays in the bag.") : r;
                moved++;
            }
            return OpResult.Success(moved > 0 ? $"Emptied the {catalog.NameOf(bagInv.GetSlot(bagSlot).ItemId)}." : "It is already empty.");
        }

        /// <summary>Puts a stack back into a bag whole, or not at all.</summary>
        internal static bool Return(Inventory bagInv, int bagSlot, ItemStack stack, ItemCatalog catalog)
        {
            ItemStack bag = bagInv.GetSlot(bagSlot);
            if (!catalog.TryGet(bag.ItemId, out ItemDefinition bagDef) || !catalog.TryGet(stack.ItemId, out ItemDefinition def) || !Accepts(bagDef.Container, def)) return false;
            Inventory inside = Unpack(bag, bagDef, catalog);
            if (!inside.TryAddStack(stack)) return false;
            Repack(bagInv, bagSlot, inside);
            return true;
        }

        private static bool Accepts(ContainerStats c, ItemDefinition def)
        {
            if (c.Accepts == null || c.Accepts.Length == 0) return true;
            foreach (string a in c.Accepts)
            {
                if (string.Equals(a, def.Category.ToString(), StringComparison.OrdinalIgnoreCase) || string.Equals(a, def.Family, StringComparison.Ordinal)) return true;
                if (def.Tags != null && Array.IndexOf(def.Tags, a) >= 0) return true;
            }
            return false;
        }

        /// <summary>The bag's contents as a scratch inventory with the bag's slots and weight limit.</summary>
        private static Inventory Unpack(ItemStack bag, ItemDefinition bagDef, ItemCatalog catalog)
        {
            IReadOnlyList<ItemStack> contents = Contents(bag);
            var inside = new Inventory(EntityId.None, catalog, Math.Max(bagDef.Container.Slots, contents.Count), bagDef.Container.MaxWeight, null, bagDef.Name);
            for (int i = 0; i < contents.Count; i++) inside.SetSlotRaw(i, contents[i]);
            return inside;
        }

        private static void Repack(Inventory bagInv, int bagSlot, Inventory inside)
        {
            var list = new List<ItemStack>();
            for (int i = 0; i < inside.SlotCount; i++) if (!inside.GetSlot(i).IsEmpty) list.Add(inside.GetSlot(i));
            ItemStack bag = bagInv.GetSlot(bagSlot);
            bagInv.SetSlotRaw(bagSlot, bag.WithState((bag.State ?? ItemState.Default).WithContents(list)));
        }

        /// <summary>Units of a stack that fit in an inventory's slots, ignoring its weight limit.</summary>
        private static int SlotSpace(Inventory to, ItemStack st)
        {
            float limit = to.MaxWeight;
            if (limit <= 0f) return to.SpaceFor(st.ItemId, st.State);
            // Count the slots only: the item's weight is already carried inside the bag.
            int space = 0;
            for (int i = 0; i < to.SlotCount && space < st.Quantity; i++)
            {
                ItemStack s = to.GetSlot(i);
                if (s.IsEmpty) return st.Quantity;
                if (!s.IsTagged && !st.IsTagged && s.ItemId == st.ItemId && ItemState.StackKey(s.State) == ItemState.StackKey(st.State) && to.Catalog.TryGet(st.ItemId, out ItemDefinition d) && d.IsStackable)
                    space += Math.Max(0, d.MaxStack - s.Quantity);
            }
            return space;
        }
    }
}
