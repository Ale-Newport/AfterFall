using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// A mask worn on the face that filters smoke (<see cref="ItemDefinition.Mask"/>): the filters it takes and how long one
    /// lasts. Its <see cref="ItemState.Spent"/> is how much of the fitted filter is used: 0 fresh, 1 clogged or none.
    /// </summary>
    public sealed class MaskStats
    {
        /// <summary>The filter items it takes; fitting one uses the first of them carried (<see cref="MaskRules.FitFilter"/>).</summary>
        public List<string> Filters { get; set; } = new List<string>();

        /// <summary>Seconds of smoke a fresh filter lasts.</summary>
        public float Seconds { get; set; } = 300f;
    }

    /// <summary>
    /// Breathing smoke. A survivor standing in a smoke cloud chokes: stamina drains, a cough every few seconds is a noise the
    /// infected hear, and after a few seconds health falls. A mask worn on the face with a filter that is not clogged keeps
    /// all of that off, and its filter clogs as it is used; a new filter is fitted from the backpack.
    /// </summary>
    public static class MaskRules
    {
        /// <summary>Stamina a survivor loses each second in smoke without a working mask (and none comes back while there).</summary>
        public const float StaminaPerSecond = 6f;

        /// <summary>Health lost each second in smoke without a working mask, once <see cref="GraceSeconds"/> have passed.</summary>
        public const float HealthPerSecond = 0.5f;

        /// <summary>Seconds in smoke before it starts to hurt.</summary>
        public const float GraceSeconds = 4f;

        /// <summary>Seconds between coughs, and how far one is heard (m).</summary>
        public const float CoughEvery = 3f, CoughNoise = 12f;

        public static bool IsMask(ItemDefinition def) => def?.Mask != null && def.Mask.Filters.Count > 0;

        /// <summary>Share of the fitted filter still to use (0 when clogged or there is none).</summary>
        public static float FilterLeft(ItemStack st) => st.IsEmpty ? 0f : Math.Max(0f, 1f - (st.State?.Spent ?? 0f));

        /// <summary>The slot of the mask worn in <paramref name="worn"/> (-1 if none), and whether its filter still works.</summary>
        public static int WornMask(Inventory worn, ItemCatalog items, out bool working)
        {
            working = false;
            if (worn == null) return -1;
            for (int i = 0; i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def) || !IsMask(def)) continue;
                working = FilterLeft(st) > 0f;
                return i;
            }
            return -1;
        }

        /// <summary>
        /// Uses <paramref name="seconds"/> of smoke from the filter of the mask in <paramref name="slot"/>; true when the filter
        /// has just clogged.
        /// </summary>
        public static bool Breathe(Inventory worn, int slot, ItemDefinition def, float seconds)
        {
            ItemStack st = worn.GetSlot(slot);
            ItemState state = st.State ?? ItemState.Default;
            if (state.Spent >= 1f) return false;
            float spent = Math.Min(1f, state.Spent + seconds / Math.Max(1f, def.Mask.Seconds));
            worn.SetSlotRaw(slot, st.WithState(state.WithSpent(spent)));
            return spent >= 1f;
        }

        /// <summary>The first filter <paramref name="def"/> takes that <paramref name="from"/> holds, else "".</summary>
        public static string FilterCarried(ItemDefinition def, Inventory from)
        {
            if (!IsMask(def) || from == null) return "";
            foreach (string f in def.Mask.Filters)
                if (from.Available(f) > 0) return f;
            return "";
        }

        /// <summary>
        /// Fits a new filter from <paramref name="from"/> into the mask in <paramref name="slot"/> of <paramref name="inv"/>:
        /// one filter is used up and the mask breathes clean again. Refused while its filter is fresh.
        /// </summary>
        public static OpResult FitFilter(Inventory inv, int slot, Inventory from, ItemCatalog items)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def) || !IsMask(def)) return OpResult.Fail("not_mask", "That takes no filter.");
            ItemState state = st.State ?? ItemState.Default;
            if (state.Spent <= 0f) return OpResult.Fail("full", $"The {def.Name} has a fresh filter in it.");
            string filter = FilterCarried(def, from);
            if (filter.Length == 0) return OpResult.Fail("no_refill", $"You need {Takes(def, items)} for the {def.Name}.");
            if (!from.TryRemove(filter, 1)) return OpResult.Fail("reserved", "That is set aside.");
            inv.SetSlotRaw(slot, inv.GetSlot(slot).WithState(state.WithSpent(0f)));
            return OpResult.Success($"Fitted a {items.NameOf(filter)} in the {def.Name}.");
        }

        /// <summary>"a Gas Mask Filter or a Crafted Gas Mask Filter".</summary>
        public static string Takes(ItemDefinition def, ItemCatalog items)
        {
            var names = new List<string>();
            foreach (string f in def.Mask.Filters) names.Add("a " + items.NameOf(f));
            return names.Count <= 1 ? (names.Count == 1 ? names[0] : "") : string.Join(", ", names.GetRange(0, names.Count - 1)) + " or " + names[names.Count - 1];
        }

        /// <summary>The mask's line for the item window.</summary>
        public static string Describe(ItemDefinition def, ItemStack st, ItemCatalog items)
        {
            float left = FilterLeft(st);
            string filter = left <= 0f ? "clogged or none fitted" : $"{left * 100f:0} % left";
            return $"Smoke mask: filter {filter} ({def.Mask.Seconds / 60f:0.#} min of smoke a filter); takes {Takes(def, items)}";
        }
    }
}
