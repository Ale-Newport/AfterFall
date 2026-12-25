using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// A bag on the survivor's back. It spreads the load, so more can be carried (<see cref="WearableStats.Carry"/>), and it
    /// keeps its own contents (<see cref="BagRules"/>): what is inside is felt less its <see cref="ContainerStats.WeightReduction"/>.
    /// </summary>
    public static class WornBags
    {
        /// <summary>The slot of the worn inventory that holds a bag, or -1.</summary>
        public static int Index(Inventory worn, ItemCatalog catalog)
        {
            for (int i = 0; worn != null && i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (!st.IsEmpty && catalog.TryGet(st.ItemId, out ItemDefinition d) && d.Container != null) return i;
            }
            return -1;
        }

        /// <summary>Kilograms more the wearer can carry, both with ease and at most. Asked every frame, so it makes no garbage.</summary>
        public static float Carry(Inventory worn, ItemCatalog catalog)
        {
            float kg = 0f;
            for (int i = 0; worn != null && i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (!st.IsEmpty && catalog.TryGet(st.ItemId, out ItemDefinition d) && d.Wear != null) kg += d.Wear.Carry;
            }
            return kg;
        }

        /// <summary>Kilograms felt of what worn bags hold (what is worn weighs nothing itself). Asked every frame.</summary>
        public static float Load(Inventory worn, ItemCatalog catalog)
        {
            float kg = 0f;
            for (int i = 0; worn != null && i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (st.IsEmpty || st.State == null || !st.State.HasContents) continue;
                IReadOnlyList<ItemStack> inside = st.State.Contents;
                float held = 0f;
                for (int k = 0; k < inside.Count; k++) held += Inventory.StackWeight(catalog, inside[k]);
                kg += held * Felt(catalog, st);
            }
            return kg;
        }

        /// <summary>The share of its contents' weight a bag lets the wearer feel, 0..1.</summary>
        public static float Felt(ItemCatalog catalog, ItemStack bag) =>
            catalog.TryGet(bag.ItemId, out ItemDefinition d) && d.Container != null ? 1f - Math.Max(0f, Math.Min(1f, d.Container.WeightReduction)) : 1f;
    }
}
