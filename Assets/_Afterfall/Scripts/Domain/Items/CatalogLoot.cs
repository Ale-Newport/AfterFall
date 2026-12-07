using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Afterfall.Core;
using Afterfall.Domain.Content;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Loot from the item catalogue: every item names the loot contexts it turns up in (<see cref="ItemLoot"/>),
    /// and a container whose loot table is one of those contexts draws a few extra items from that pool, weighted by
    /// the entry's weight and the item's rarity. It rolls on its own stream ("loot2:" + the container's key), after the
    /// container's own table, so the older loot of every container stays exactly as it was.
    /// </summary>
    public sealed class CatalogLoot
    {
        /// <summary>Contexts the catalogue never adds to (the start cache is balanced by hand).</summary>
        private static readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.Ordinal) { "start_cache" };

        /// <summary>Most catalogue picks per container at normal abundance.</summary>
        public const int MaxPicks = 2;

        private struct Entry
        {
            public string ItemId;
            public float Cumulative;
            public int Min;
            public int Max;
        }

        private sealed class Pool
        {
            public readonly List<Entry> Entries = new List<Entry>();
            public float Total;
        }

        private static readonly ConditionalWeakTable<ContentDatabase, CatalogLoot> Cache = new ConditionalWeakTable<ContentDatabase, CatalogLoot>();

        private readonly Dictionary<string, Pool> _pools = new Dictionary<string, Pool>(StringComparer.Ordinal);

        /// <summary>The pools of a content database (built once per database).</summary>
        public static CatalogLoot Of(ContentDatabase content) => Cache.GetValue(content, db => new CatalogLoot(db));

        private CatalogLoot(ContentDatabase content)
        {
            // Sorted by id so the pools, and every roll, are the same whatever order the packs loaded in.
            var items = new List<ItemDefinition>(content.Items.All);
            items.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (ItemDefinition def in items)
            {
                if (def.Loot == null) continue;
                float rarity = ItemFamilies.RarityWeight(def.Rarity);
                foreach (ItemLoot l in def.Loot)
                {
                    if (string.IsNullOrEmpty(l.In) || Excluded.Contains(l.In) || l.Weight <= 0f) continue;
                    if (!_pools.TryGetValue(l.In, out Pool pool)) _pools[l.In] = pool = new Pool();
                    pool.Total += l.Weight * rarity;
                    pool.Entries.Add(new Entry { ItemId = def.Id, Cumulative = pool.Total, Min = Math.Max(1, l.Min), Max = Math.Max(Math.Max(1, l.Min), l.Max) });
                }
            }
        }

        /// <summary>How many catalogue items can turn up in a context.</summary>
        public int PoolSize(string context) => _pools.TryGetValue(context ?? "", out Pool p) ? p.Entries.Count : 0;

        /// <summary>The items that can turn up in a context.</summary>
        public IEnumerable<string> ItemsIn(string context)
        {
            if (!_pools.TryGetValue(context ?? "", out Pool p)) yield break;
            foreach (Entry e in p.Entries) yield return e.ItemId;
        }

        /// <summary>Every context with a pool.</summary>
        public IEnumerable<string> Contexts => _pools.Keys;

        /// <summary>The catalogue items one container of a context gets.</summary>
        public List<ItemAmount> Roll(string context, DeterministicRandom rng, float abundance)
        {
            var result = new List<ItemAmount>();
            if (!_pools.TryGetValue(context ?? "", out Pool pool) || pool.Total <= 0f) return result;
            int picks = rng.Range(0, MaxPicks + 1);
            picks = (int)Math.Round(picks * Math.Max(0f, abundance));
            for (int i = 0; i < picks; i++)
            {
                float x = rng.NextFloat() * pool.Total;
                int lo = 0, hi = pool.Entries.Count - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (pool.Entries[mid].Cumulative > x) hi = mid;
                    else lo = mid + 1;
                }
                Entry e = pool.Entries[lo];
                result.Add(new ItemAmount(e.ItemId, rng.Range(e.Min, e.Max + 1)));
            }
            return result;
        }

        /// <summary>
        /// Rolls a container's catalogue loot into its storage, each item in the state it is found in (a bottle of
        /// water starts full). Adds what fits.
        /// </summary>
        public static void Fill(ContentDatabase content, Inventory storage, string context, int seed, string key, float abundance)
        {
            if (storage == null || string.IsNullOrEmpty(context)) return;
            CatalogLoot loot = Of(content);
            if (loot.PoolSize(context) == 0) return;
            var rng = DeterministicRandom.Derive(seed, "loot2:" + key);
            foreach (ItemAmount a in loot.Roll(context, rng, abundance))
            {
                if (!content.Items.TryGet(a.ItemId, out ItemDefinition def)) continue;
                storage.AddUpTo(a.ItemId, a.Quantity, -1, NewItems.StateOf(def));
            }
        }
    }
}
