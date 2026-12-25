using System;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Taking wooden furniture apart for planks and nails with a hammer, a crowbar or an axe. What a piece gives depends on
    /// its size and is fixed by its key, so trying again after a reload gives the same.
    /// </summary>
    public static class DismantleRules
    {
        /// <summary>Any of these tools will do.</summary>
        public const string Tools = "pry|chop|hammer";

        public const string PlankItem = "planks", NailItem = "nails";

        /// <summary>How far the work is heard, in metres.</summary>
        public const float Noise = 12f;

        /// <summary>Stamina a second of the work takes.</summary>
        public const float StaminaPerSecond = 2f;

        /// <summary>The most planks and nails a kind of furniture gives; false when it does not come apart.</summary>
        public static bool TryYield(string kind, out int planks, out int nails)
        {
            switch (kind)
            {
                case "nightstand":
                case "coffee_table":
                case "bench": planks = 1; nails = 3; return true;
                case "tv":
                case "table":
                case "desk":
                case "display":
                case "prep":
                case "kitchen":
                case "loot_desk":
                case "loot_drawers":
                case "loot_cabinet": planks = 2; nails = 5; return true;
                case "pallet":
                case "loot_crate": planks = 2; nails = 8; return true;
                case "dining":
                case "sideboard":
                case "pew":
                case "loot_wardrobe":
                case "loot_bookshelf":
                case "reception":
                case "loot_counter": planks = 3; nails = 6; return true;
                default: planks = nails = 0; return false;
            }
        }

        public static bool ComesApart(string kind) => TryYield(kind, out _, out _);

        /// <summary>
        /// Seconds of work: a crowbar opens joints fastest, an axe splits them, a hammer knocks them out. Big pieces take longer.
        /// </summary>
        public static float Seconds(string kind, ItemDefinition tool)
        {
            TryYield(kind, out int planks, out _);
            float perPiece = tool?.Tool == null ? 1.4f : tool.Tool.Can("pry") ? 0.8f : tool.Tool.Can("chop") ? 1f : 1.3f;
            return 1.2f + planks * perPiece;
        }

        /// <summary>What the piece with this key gives.</summary>
        public static void Roll(int seed, string key, string kind, out int planks, out int nails)
        {
            if (!TryYield(kind, out planks, out nails)) return;
            var rng = DeterministicRandom.Derive(seed, "dismantle:" + key);
            planks = rng.Range(Math.Max(1, planks - 1), planks + 1);
            nails = rng.Range(Math.Max(1, nails / 2), nails + 1);
        }
    }
}
