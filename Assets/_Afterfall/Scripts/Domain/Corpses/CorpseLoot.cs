using System;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Corpses
{
    /// <summary>
    /// What somebody had on them: a few things out of everybody's pockets, a little of what belongs to the place they died in,
    /// more for somebody who was only just caught with their belongings on them, and the gear of those who wore some. Rolled
    /// once for each body, from the world's seed and its id, so it is never worth reloading for. The tables are "body…" in
    /// loot_tables.json.
    /// </summary>
    public static class CorpseLoot
    {
        /// <summary>The most different things on one body.</summary>
        public const int Slots = 8;

        /// <summary>Puts what is on <paramref name="c"/> into its empty pockets.</summary>
        public static void Fill(ContentDatabase content, Inventory pockets, CorpseState c, int seed, float abundance)
        {
            // What it wears first: that is plain to see, and must find room.
            Roll(content, pockets, content.Archetypes.TryGetValue(c.Kind, out AI.ZombieArchetype kind) ? kind.Gear : "", c, seed, abundance);
            if (c.Look.Length > 0) Roll(content, pockets, "body_person", c, seed, abundance);
            Roll(content, pockets, "body_" + c.Place, c, seed, abundance);
            Roll(content, pockets, "body", c, seed, abundance);
        }

        private static void Roll(ContentDatabase content, Inventory pockets, string table, CorpseState c, int seed, float abundance)
        {
            if (string.IsNullOrEmpty(table) || !content.LootTables.TryGetValue(table, out LootTable t)) return;
            // A stream of its own for each table: one that gets a new entry leaves the others as they were.
            var rng = DeterministicRandom.Derive(seed, "corpse:" + c.Id.Value + ":" + table);
            foreach (ItemAmount a in t.Roll(rng, Math.Max(0f, abundance)))
                if (content.Items.TryGet(a.ItemId, out ItemDefinition def)) pockets.AddUpTo(a.ItemId, a.Quantity, -1, Worn(def, NewItems.StateOf(def)));
        }

        /// <summary>Clothes off a body are as filthy as it is.</summary>
        private static ItemState Worn(ItemDefinition def, ItemState fresh) => def.Wear == null ? fresh : (fresh ?? ItemState.Default).WithDirt(1f);
    }
}
