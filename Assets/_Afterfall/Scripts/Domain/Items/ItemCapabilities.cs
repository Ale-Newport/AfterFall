using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Food that can be eaten. Values are per unit of the stack. Perishable food (<see cref="FreshHours"/> &gt; 0)
    /// carries a creation time in its <see cref="ItemState"/> and goes stale, then rotten (<see cref="FoodRules"/>).
    /// </summary>
    public sealed class FoodStats
    {
        /// <summary>Kilocalories per unit (informational; hunger restored follows from it unless <see cref="Hunger"/> is set).</summary>
        public float Calories { get; set; }

        /// <summary>Hunger restored per unit; 0 = derived from <see cref="Calories"/> (1 point per 8 kcal).</summary>
        public float Hunger { get; set; }

        /// <summary>Thirst change per unit (positive quenches, negative makes thirsty: salty food).</summary>
        public float Thirst { get; set; }

        public float Health { get; set; }
        public float Stamina { get; set; }
        public float Warmth { get; set; }

        /// <summary>Game hours the food stays fresh; 0 = does not spoil.</summary>
        public float FreshHours { get; set; }

        /// <summary>Game hours until it is rotten (from creation); 0 = 2 × <see cref="FreshHours"/>.</summary>
        public float RottenHours { get; set; }

        /// <summary>The food can be cooked (at a lit campfire or stove).</summary>
        public bool Cookable { get; set; }

        /// <summary>Eating it uncooked risks food poisoning (raw meat, fish, eggs, flour, dried beans).</summary>
        public bool UnsafeRaw { get; set; }

        /// <summary>Game minutes to cook one unit at a fire.</summary>
        public float CookMinutes { get; set; } = 20f;

        /// <summary>Item returned after eating (a can, a wrapper), "" for none.</summary>
        public string Returns { get; set; } = "";

        /// <summary>Recognisable food group used by cooking and the UI ("fruit", "meat", "canned", ...).</summary>
        public string Group { get; set; } = "";

        public float EffectiveHunger => Hunger > 0f ? Hunger : Calories / 8f;
        public float EffectiveRottenHours => RottenHours > 0f ? RottenHours : FreshHours * 2f;
        public bool Perishable => FreshHours > 0f;
    }

    /// <summary>A vessel that holds a fluid (millilitres in its <see cref="ItemState"/>; never stacks).</summary>
    public sealed class FluidContainerStats
    {
        public int CapacityMl { get; set; } = 500;

        /// <summary>Fluid groups it may hold ("water", "drink", "fuel", "oil", "paint", "any"). Empty = any drinkable.</summary>
        public string[] Accepts { get; set; } = Array.Empty<string>();

        /// <summary>Millilitres taken by one drink.</summary>
        public int SipMl { get; set; } = 250;

        /// <summary>The vessel can go on a fire (metal pots, kettles, canteens): boiling makes untreated water safe.</summary>
        public bool Heatproof { get; set; }

        /// <summary>Fluid it holds when found or made ("" = empty) and how much (0 = full).</summary>
        public string StartsWith { get; set; } = "";
        public int StartsMl { get; set; }

        public bool AcceptsGroup(string group)
        {
            if (Accepts == null || Accepts.Length == 0) return group == "water" || group == "drink";
            foreach (string a in Accepts)
                if (a == "any" || string.Equals(a, group, StringComparison.Ordinal)) return true;
            return false;
        }
    }

    /// <summary>Where a worn item goes. One item per slot; <see cref="Back"/> is the carried backpack.</summary>
    public enum EquipSlot
    {
        None,
        Head,
        Face,
        Eyes,
        Neck,
        TorsoInner,
        TorsoOuter,
        Hands,
        Legs,
        Feet,
        Back,
        Belt,
        Wrist,
        Body,

        // Added with the catalogue (serialized by name, so appending keeps saves and content stable).
        TorsoMid,
        Underwear,
        Ears,
        Finger,
        Vest,
        ArmGuard,
        LegGuard
    }

    /// <summary>Clothing, armour and accessories. Protection values are percentages of an attack's harm stopped.</summary>
    public sealed class WearableStats
    {
        public EquipSlot Slot { get; set; }

        /// <summary>Degrees Celsius the garment adds to the temperature the wearer feels when dry.</summary>
        public float Insulation { get; set; }

        /// <summary>0..1: how much wind chill it blocks.</summary>
        public float Wind { get; set; }

        /// <summary>0..1: how much rain it keeps out (a raincoat 0.9, a T-shirt 0.05).</summary>
        public float Water { get; set; }

        /// <summary>Percent of scratch damage stopped where it covers.</summary>
        public float Scratch { get; set; }

        /// <summary>Percent of bite damage stopped where it covers.</summary>
        public float Bite { get; set; }

        /// <summary>Movement speed multiplier while worn (1 = none; heavy armour 0.9).</summary>
        public float Mobility { get; set; } = 1f;

        /// <summary>Body parts it covers ("head", "torso", "arms", "hands", "legs", "feet", "neck", "face").</summary>
        public string[] Covers { get; set; } = Array.Empty<string>();

        /// <summary>Main colour and optional pattern drawn on the character.</summary>
        public string Pattern { get; set; } = "";
    }

    /// <summary>A bag, case or box that carries its own items (kept in its <see cref="ItemState.Contents"/>).</summary>
    public sealed class ContainerStats
    {
        public int Slots { get; set; } = 6;
        public float MaxWeight { get; set; } = 8f;

        /// <summary>0..1: share of the contents' weight that is not felt while carried (a frame pack 0.4).</summary>
        public float WeightReduction { get; set; }

        /// <summary>Where it is carried when equipped (<see cref="EquipSlot.Back"/>, <see cref="EquipSlot.Belt"/>), None = carried in a hand or stored.</summary>
        public EquipSlot Slot { get; set; }

        /// <summary>Item categories or tags it may hold (empty = anything that is not a container with contents).</summary>
        public string[] Accepts { get; set; } = Array.Empty<string>();
    }

    /// <summary>Something to read: a book, manual, magazine or newspaper.</summary>
    public sealed class ReadableStats
    {
        public string Subject { get; set; } = "";

        /// <summary>Game minutes of reading to finish it.</summary>
        public float Minutes { get; set; } = 60f;

        /// <summary>Volume within a series (1 = first); 0 = not part of a series.</summary>
        public int Volume { get; set; }

        /// <summary>Technology counted toward (<c>ReadItem</c> conditions) when finished.</summary>
        public string Teaches { get; set; } = "";

        /// <summary>Recipes it teaches when finished (each is then known even without its technology).</summary>
        public string[] Recipes { get; set; } = Array.Empty<string>();

        /// <summary>Stamina restored over the read (light reading relaxes).</summary>
        public float Relax { get; set; }
    }

    /// <summary>
    /// How an item looks: a shape archetype of the item model kit and its parameters. The same description gives
    /// the 3D model (world, hand, preview) and the inventory icon rendered from it (docs/items/ITEM_SYSTEM.md).
    /// </summary>
    public sealed class ItemArt
    {
        /// <summary>Shape archetype in the item model kit ("bottle", "axe", "shirt", ...).</summary>
        public string Shape { get; set; } = "";

        /// <summary>Colours (sRGB hex), meaning set by the shape (body, label, cap, ...).</summary>
        public string[] Colors { get; set; } = Array.Empty<string>();

        /// <summary>Numeric shape parameters (sizes in metres, proportions, counts).</summary>
        public Dictionary<string, float> P { get; set; } = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>Optional text or mark on a label (a letter, a cross, a number).</summary>
        public string Mark { get; set; } = "";

        public float Get(string key, float fallback) => P != null && P.TryGetValue(key, out float v) ? v : fallback;
        public string Color(int index, string fallback) => Colors != null && index < Colors.Length && !string.IsNullOrEmpty(Colors[index]) ? Colors[index] : fallback;
    }

    /// <summary>Where an item turns up in the world: a loot context, its weight in that context's pool and the amount.</summary>
    public sealed class ItemLoot
    {
        /// <summary>A loot context ("kitchen", "fridge", "garage", ...; see <c>LootContexts</c>).</summary>
        public string In { get; set; } = "";
        public float Weight { get; set; } = 1f;
        public int Min { get; set; } = 1;
        public int Max { get; set; } = 1;
    }
}
