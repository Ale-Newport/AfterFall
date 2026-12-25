using System;
using Afterfall.Core;
using Afterfall.Domain.Content;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// What lies in the furniture that is part of a building (sideboards, desks, shop displays, mailboxes). Each piece rolls
    /// once, when it is first opened, from its own key; there are many of them, so each holds much less than a cupboard that
    /// stands in the world on its own.
    /// </summary>
    public static class FittedLoot
    {
        /// <summary>Part of a normal container's roll: in a home, and in a shop, a ward or a store room.</summary>
        public const float HomeShare = 0.4f, ShopShare = 0.7f;

        /// <summary>Dining and side tables were mostly cleared.</summary>
        public const float BareTableChance = 0.75f;

        /// <summary>The loot table a kind of furniture draws from and how full it is; "" when it never holds anything.</summary>
        public static string TableFor(string kind, DeterministicRandom rng, out float share)
        {
            share = HomeShare;
            switch (kind)
            {
                case "kitchen":
                case "prep": return "kitchen";
                case "table":
                case "dining": return rng.Chance(BareTableChance) ? "" : "kitchen";
                case "nightstand": return rng.Chance(0.5f) ? "bathroom" : "living";
                case "desk": return "office";
                case "tv":
                case "coffee_table":
                case "sideboard": return "living";
                case "mailboxes": share = 1f; return "mail";
                case "display":
                case "shop_rack": share = ShopShare; return "store";
                case "pallet": share = ShopShare; return rng.Chance(0.5f) ? "general" : "workshop";
                case "trolley": share = ShopShare; return "medical";
                case "reception": share = ShopShare; return "office";
                case "luggage": share = ShopShare; return "wardrobe";
                default: return "";
            }
        }

        /// <summary>Puts the piece's loot into its empty storage.</summary>
        public static void Fill(ContentDatabase content, Inventory storage, string kind, string key, int seed, float abundance)
        {
            var rng = DeterministicRandom.Derive(seed, "fitting:" + key);
            string context = TableFor(kind, rng, out float share);
            if (context.Length == 0) return;
            abundance = Math.Max(0f, abundance) * share;
            if (content.LootTables.TryGetValue(context, out LootTable table))
                foreach (ItemAmount a in table.Roll(rng, abundance))
                    if (content.Items.Contains(a.ItemId)) storage.AddUpTo(a.ItemId, a.Quantity);
            // The books, games and papers of a study turn up in a living room too.
            CatalogLoot.Fill(content, storage, context == "living" ? "study" : context, seed, "fitting:" + key, abundance);
        }
    }
}
