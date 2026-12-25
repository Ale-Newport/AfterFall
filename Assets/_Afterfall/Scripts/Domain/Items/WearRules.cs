using System;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Wearing clothing, armour and accessories (<see cref="WearableStats"/>). Worn items live in the survivor's
    /// worn inventory, one per <see cref="EquipSlot"/>; putting on something for an occupied slot takes the other
    /// off into the backpack. What is worn keeps the survivor warmer (insulation, and wind and rain kept out) and
    /// takes part of the harm of an attack (scratch and bite protection over the body it covers).
    /// </summary>
    public static class WearRules
    {
        /// <summary>Most degrees all clothing together can add to the felt temperature.</summary>
        public const float MaxInsulationC = 22f;

        /// <summary>Most of an attack's harm clothing can take, however much is worn.</summary>
        public const float MaxProtection = 0.85f;

        /// <summary>Body parts a whole outfit covers (a garment's share is its <see cref="WearableStats.Covers"/> over this).</summary>
        public const int BodyParts = 8;

        /// <summary>The slot of the worn inventory holding something for <paramref name="slot"/>, or -1.</summary>
        public static int WornIndex(Inventory worn, ItemCatalog catalog, EquipSlot slot)
        {
            if (worn == null) return -1;
            for (int i = 0; i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (st.IsEmpty || !catalog.TryGet(st.ItemId, out ItemDefinition d) || d.Wear == null) continue;
                if (d.Wear.Slot == slot) return i;
            }
            return -1;
        }

        /// <summary>Puts on the item in a backpack slot, taking off whatever was worn in its place.</summary>
        public static OpResult Wear(Inventory backpack, int slot, Inventory worn, ItemCatalog catalog)
        {
            ItemStack st = backpack.GetSlot(slot);
            if (st.IsEmpty) return OpResult.Fail("empty", "Nothing there.");
            if (!catalog.TryGet(st.ItemId, out ItemDefinition def)) return OpResult.Fail("unknown", "Unknown item.");
            if (def.Wear == null || def.Wear.Slot == EquipSlot.None) return OpResult.Fail("not_wearable", $"{def.Name} cannot be worn.");
            if (worn == null) return OpResult.Fail("no_worn", "Nowhere to wear it.");

            ItemStack taken = backpack.TakeFromSlot(slot, 1);
            if (taken.IsEmpty) return OpResult.Fail("reserved", "Item is reserved.");
            string swapped = null;
            int old = WornIndex(worn, catalog, def.Wear.Slot);
            if (old >= 0)
            {
                ItemStack off = worn.TakeFromSlot(old, 1);
                if (!backpack.TryAddStack(off))
                {
                    worn.TryAddStack(off);
                    backpack.TryAddStack(taken);
                    return OpResult.Fail("inventory_full", $"No room in the backpack for the {catalog.NameOf(off.ItemId)} you would take off.");
                }
                swapped = catalog.NameOf(off.ItemId);
            }
            if (!worn.TryAddStack(taken))
            {
                backpack.TryAddStack(taken);
                return OpResult.Fail("worn_full", "You cannot wear any more.");
            }
            return OpResult.Success(swapped == null ? $"Wearing {def.Name}." : $"Wearing {def.Name} instead of {swapped}.");
        }

        /// <summary>Takes off a worn item into the backpack.</summary>
        public static OpResult TakeOff(Inventory worn, int wornSlot, Inventory backpack, ItemCatalog catalog)
        {
            if (worn == null) return OpResult.Fail("empty", "Nothing worn.");
            ItemStack st = worn.GetSlot(wornSlot);
            if (st.IsEmpty) return OpResult.Fail("empty", "Nothing worn there.");
            ItemStack off = worn.TakeFromSlot(wornSlot, 1);
            if (off.IsEmpty) return OpResult.Fail("reserved", "Item is reserved.");
            if (!backpack.TryAddStack(off))
            {
                worn.TryAddStack(off);
                return OpResult.Fail("inventory_full", "No room in the backpack.");
            }
            return OpResult.Success($"Took off {catalog.NameOf(off.ItemId)}.");
        }

        /// <summary>The share of its warmth a garment loses soaked through.</summary>
        public const float WetChill = 0.65f;

        /// <summary>Degrees Celsius everything worn adds, less of it when wet (capped at <see cref="MaxInsulationC"/>).</summary>
        public static float Insulation(Inventory worn, ItemCatalog catalog)
        {
            float sum = 0f;
            for (int i = 0; worn != null && i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (st.IsEmpty || !catalog.TryGet(st.ItemId, out ItemDefinition d) || d.Wear == null) continue;
                sum += d.Wear.Insulation * (1f - WetChill * (st.State?.Wet ?? 0f));
            }
            return Math.Max(0f, Math.Min(MaxInsulationC, sum));
        }

        /// <summary>How wet what is worn is on the whole, 0..1.</summary>
        public static float Wetness(Inventory worn)
        {
            float sum = 0f;
            int n = 0;
            for (int i = 0; worn != null && i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (st.IsEmpty) continue;
                sum += st.State?.Wet ?? 0f;
                n++;
            }
            return n == 0 ? 0f : sum / n;
        }

        /// <summary>
        /// The temperature the wearer feels: the climate's reading plus insulation, plus the share of the rain and
        /// storm chill that the best waterproof and windproof layers keep out when outdoors (the climate takes
        /// 2.5 °C per unit of rain and 2 °C per unit of storm off the outdoor temperature).
        /// </summary>
        public static float FeltTemperature(float climateC, Inventory worn, ItemCatalog catalog, float rain, float storm, bool sheltered, bool umbrella = false)
        {
            if (worn == null) return climateC;
            float water = 0f, wind = 0f;
            ForEach(worn, catalog, w =>
            {
                water = Math.Max(water, w.Water);
                wind = Math.Max(wind, w.Wind);
            });
            // An umbrella held in the hand keeps the rain off like a waterproof coat, until a storm's wind turns it.
            if (umbrella && UmbrellaRules.Works(storm)) water = 1f;
            float kept = sheltered ? 0f : water * 2.5f * rain + wind * 2f * storm;
            return climateC + Insulation(worn, catalog) + kept;
        }

        /// <summary>
        /// The share of an attack's harm that clothing takes: each item protects the part of the body it covers by
        /// the average of its scratch and bite protection, layers combining with diminishing returns.
        /// </summary>
        public static float Protection(Inventory worn, ItemCatalog catalog)
        {
            float through = 1f;
            ForEach(worn, catalog, w =>
            {
                float p = Math.Max(0f, Math.Min(0.95f, (w.Scratch + w.Bite) / 200f));
                float cover = Math.Min(1f, (w.Covers?.Length ?? 0) / (float)BodyParts);
                through *= 1f - p * cover;
            });
            return Math.Min(MaxProtection, 1f - through);
        }

        /// <summary>
        /// The share of a scratch and of a bite (0..0.95) that what is worn over one part of the body stops, layers combining
        /// with diminishing returns. "arms" covers the upper arms too.
        /// </summary>
        public static void Cover(Inventory worn, ItemCatalog catalog, string part, out float scratch, out float bite)
        {
            float s = 1f, b = 1f;
            ForEach(worn, catalog, w =>
            {
                if (w.Covers == null) return;
                foreach (string c in w.Covers)
                {
                    if (c != part && !(c == "arms" && part == "upper_arms")) continue;
                    s *= 1f - Math.Max(0f, Math.Min(0.95f, w.Scratch / 100f));
                    b *= 1f - Math.Max(0f, Math.Min(0.95f, w.Bite / 100f));
                    return;
                }
            });
            scratch = Math.Min(0.95f, 1f - s);
            bite = Math.Min(0.95f, 1f - b);
        }

        /// <summary>A full suit of armour slows this much and no more.</summary>
        public const float MinMobility = 0.72f;

        /// <summary>Movement multiplier of everything worn (heavy armour slows). Asked every frame, so it makes no garbage.</summary>
        public static float Mobility(Inventory worn, ItemCatalog catalog)
        {
            float m = 1f;
            for (int i = 0; worn != null && i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (st.IsEmpty || !catalog.TryGet(st.ItemId, out ItemDefinition d) || d.Wear == null) continue;
                m *= Math.Max(0.3f, Math.Min(1.2f, d.Wear.Mobility));
            }
            return Math.Max(MinMobility, m);
        }

        private static void ForEach(Inventory worn, ItemCatalog catalog, Action<WearableStats> f)
        {
            if (worn == null) return;
            for (int i = 0; i < worn.SlotCount; i++)
            {
                ItemStack st = worn.GetSlot(i);
                if (!st.IsEmpty && catalog.TryGet(st.ItemId, out ItemDefinition d) && d.Wear != null) f(d.Wear);
            }
        }
    }
}
