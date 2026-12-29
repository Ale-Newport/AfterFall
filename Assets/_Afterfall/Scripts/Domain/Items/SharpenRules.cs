using System;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Sharpening: an edged tool or weapon (tagged "edged") is brought back with a whetstone or a file carried in the
    /// backpack, or at a bench grinder with power (<see cref="FurnitureRules.GrinderStation"/>), which needs neither. Each
    /// sharpening restores <see cref="Restore"/> of the blade's full durability and wears the sharpener (a grinder does not
    /// wear); a blade that is nearly as sharp as new is left alone.
    /// </summary>
    public static class SharpenRules
    {
        public const float Restore = 0.35f;
        public const float SharpEnough = 0.95f;

        public static bool IsEdged(ItemDefinition def) => def != null && def.Tool != null && def.HasDurability && def.HasTag("edged");

        public static bool IsSharpener(ItemDefinition def) => def?.Tool != null && (def.Tool.Can("sharpen") || def.Tool.Can("file"));

        /// <summary>The slot of a sharpener in <paramref name="inv"/> other than <paramref name="except"/>, or -1.</summary>
        public static int SharpenerSlot(Inventory inv, int except = -1)
        {
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                if (i == except) continue;
                ItemStack st = inv.GetSlot(i);
                if (!st.IsEmpty && inv.Catalog.TryGet(st.ItemId, out ItemDefinition d) && IsSharpener(d)) return i;
            }
            return -1;
        }

        /// <summary>
        /// Whether the blade in <paramref name="slot"/> can be sharpened now, and why not; <paramref name="grinder"/> while a
        /// bench grinder with power is at hand.
        /// </summary>
        public static OpResult Can(Inventory inv, int slot, bool grinder = false)
        {
            if (slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty) return OpResult.Fail("empty", "Nothing selected.");
            ItemStack st = inv.GetSlot(slot);
            if (!inv.Catalog.TryGet(st.ItemId, out ItemDefinition def) || !IsEdged(def))
                return OpResult.Fail("not_edged", $"The {inv.Catalog.NameOf(st.ItemId)} has no edge to sharpen.");
            if (st.Durability >= def.MaxDurability * SharpEnough) return OpResult.Fail("sharp", $"The {def.Name} is already sharp.");
            if (!grinder && SharpenerSlot(inv, slot) < 0)
                return OpResult.Fail("no_sharpener", $"Sharpening the {def.Name} needs a whetstone, a file or a bench grinder with power.");
            return OpResult.Success();
        }

        /// <summary>
        /// Sharpens the blade in <paramref name="slot"/> at the bench grinder when <paramref name="grinder"/>, otherwise with
        /// the first sharpener carried.
        /// </summary>
        public static OpResult Sharpen(Inventory inv, int slot, bool grinder = false)
        {
            OpResult can = Can(inv, slot, grinder);
            if (!can.Ok) return can;
            ItemStack st = inv.GetSlot(slot);
            ItemDefinition def = inv.Catalog.Get(st.ItemId);
            string pct(int d) => $"{Math.Round(100.0 * d / def.MaxDurability)}%";
            if (grinder)
            {
                int was = st.Durability, now = Math.Min(def.MaxDurability, was + (int)Math.Ceiling(def.MaxDurability * Restore));
                inv.Mend(slot, now - was);
                return OpResult.Success($"Sharpened the {def.Name} on the bench grinder ({pct(was)} → {pct(now)}).");
            }
            int with = SharpenerSlot(inv, slot);
            string sharpener = inv.Catalog.NameOf(inv.GetSlot(with).ItemId);
            int before = st.Durability;
            int after = Math.Min(def.MaxDurability, before + (int)Math.Ceiling(def.MaxDurability * Restore));
            inv.Mend(slot, after - before);
            bool broke = ToolActions.Wear(new ToolRef { Inventory = inv, Slot = with });
            return OpResult.Success($"Sharpened the {def.Name} with the {sharpener} ({pct(before)} → {pct(after)})" + (broke ? $"; the {sharpener} is worn out." : "."));
        }
    }
}
