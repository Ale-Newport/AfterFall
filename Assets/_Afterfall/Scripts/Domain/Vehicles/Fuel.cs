using System;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>
    /// Portable fuel and the gas stations' pumps. A jerrycan holds any amount up to its capacity:
    /// the fill is kept in the stack's durability field in decilitres (an empty can is the separate
    /// item <see cref="JerrycanEmpty"/>, so a filled can never reads as "no durability"). Fuel moves
    /// in whole decilitres, taken from one place and put in another, so it is never made or lost.
    /// </summary>
    public static class FuelRules
    {
        public const string Jerrycan = "jerrycan";
        public const string JerrycanEmpty = "jerrycan_empty";
        public const string PumpNode = "fuel_pump";

        /// <summary>Decilitres per litre: the unit fuel moves in.</summary>
        public const int Dl = 10;

        public static bool IsJerrycan(string itemId) => itemId == Jerrycan || itemId == JerrycanEmpty;

        /// <summary>Litres in a slot's jerrycan (0 for an empty can or anything else).</summary>
        public static float CanLitres(ItemStack s) => !s.IsEmpty && s.ItemId == Jerrycan ? s.Durability / (float)Dl : 0f;

        /// <summary>Capacity of a jerrycan in decilitres (its item's maximum durability).</summary>
        public static int CanCapacityDl(ItemCatalog items) => items.TryGet(Jerrycan, out ItemDefinition d) ? d.MaxDurability : 200;

        /// <summary>
        /// Changes the fuel in the jerrycan in <paramref name="slot"/> by <paramref name="dl"/> decilitres
        /// (negative pours out), swapping between the empty and filled items. Returns the decilitres actually
        /// moved (clamped to what is there and what fits); 0 if the slot holds no jerrycan.
        /// </summary>
        public static int ChangeCan(Inventory inv, int slot, int dl)
        {
            if (inv == null || slot < 0 || slot >= inv.SlotsAtHand || dl == 0) return 0;
            ItemStack s = inv.GetSlot(slot);
            if (s.IsEmpty || !IsJerrycan(s.ItemId) || s.Quantity != 1) return 0;
            int cap = CanCapacityDl(inv.Catalog);
            int now = s.ItemId == Jerrycan ? Math.Max(0, Math.Min(cap, s.Durability)) : 0;
            int next = Math.Max(0, Math.Min(cap, now + dl));
            if (next == now) return 0;
            inv.SetSlotRaw(slot, next > 0 ? new ItemStack(Jerrycan, 1, next) : new ItemStack(JerrycanEmpty, 1));
            return next - now;
        }

        /// <summary>The first jerrycan in the inventory that still has room (-1 if none).</summary>
        public static int CanWithRoom(Inventory inv)
        {
            if (inv == null) return -1;
            int cap = CanCapacityDl(inv.Catalog);
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack s = inv.GetSlot(i);
                if (!s.IsEmpty && IsJerrycan(s.ItemId) && (s.ItemId == JerrycanEmpty || s.Durability < cap)) return i;
            }
            return -1;
        }

        /// <summary>The fullest jerrycan with fuel in it (-1 if none).</summary>
        public static int CanWithFuel(Inventory inv)
        {
            if (inv == null) return -1;
            int best = -1, bestDl = 0;
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack s = inv.GetSlot(i);
                if (!s.IsEmpty && s.ItemId == Jerrycan && s.Durability > bestDl)
                {
                    best = i;
                    bestDl = s.Durability;
                }
            }
            return best;
        }

        /// <summary>"12.4 / 20 L" for item tooltips and slots.</summary>
        public static string CanLabel(ItemStack s, ItemCatalog items) => $"{CanLitres(s):0.0} / {CanCapacityDl(items) / (float)Dl:0} L";

        // ------------------------------------------------------------ pumps

        /// <summary>Gives a pump the fuel in its station tank the first time it is looked at (from the seed: the same every game).</summary>
        public static void EnsurePump(ResourceNodeState pump, int worldSeed)
        {
            if (pump.FuelLitres >= 0f) return;
            var rng = DeterministicRandom.Derive(worldSeed, "pump:" + PumpKey(pump));
            // Keyed pumps (the basin's stations) are sometimes dry; the valley's always hold some.
            bool keyed = !string.IsNullOrEmpty(pump.SeedKey);
            float litres = keyed && rng.NextFloat() < 0.2f ? 0f : rng.Range(160f, 700f);
            // A pump siphoned in a save from before pumps were real keeps what was left.
            if (pump.Depleted) litres = 0f;
            else if (pump.RemainingHarvests > 0 && pump.RemainingHarvests < 3) litres *= pump.RemainingHarvests / 3f;
            pump.FuelLitres = (float)Math.Round(litres, 1);
        }

        private static string PumpKey(ResourceNodeState pump) =>
            !string.IsNullOrEmpty(pump.SeedKey) ? pump.SeedKey : $"{Math.Round(pump.Position.X)}:{Math.Round(pump.Position.Z)}";

        /// <summary>Why the pump cannot give fuel ("" if it can).</summary>
        public static string PumpProblem(ResourceNodeState pump)
        {
            if (pump.FuelLitres < 0.1f) return "The station's underground tank is dry.";
            return "";
        }
    }
}
