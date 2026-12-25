using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Survival
{
    /// <summary>What a medicine does besides the little health it gives.</summary>
    public sealed class Remedy
    {
        /// <summary>Game hours it works for.</summary>
        public float Hours { get; set; }

        /// <summary>For the item's details and once it is taken.</summary>
        public string Does { get; set; } = "";

        public string Felt { get; set; } = "";
        internal Func<ConditionState, float> Left;
        internal Action<ConditionState, float> Set;
    }

    /// <summary>
    /// What eases the survivor's condition, by item and fluid: medicines that work for some hours, and the small comforts
    /// (a drink, a smoke, a card game).
    /// </summary>
    public static class Remedies
    {
        private static readonly Dictionary<string, Remedy> Medicines = new Dictionary<string, Remedy>(StringComparer.Ordinal)
        {
            ["painkillers"] = new Remedy
            {
                Hours = 5f, Does = "dulls pain for 5 hours", Felt = "The pain eases.",
                Left = c => c.PainkillerHours, Set = (c, h) => c.PainkillerHours = h
            },
            ["sleeping_painkillers"] = new Remedy
            {
                Hours = 8f, Does = "dulls pain and brings deep sleep for 8 hours", Felt = "The pain eases, and your eyelids are heavy.",
                Left = c => c.SleepAidHours, Set = (c, h) =>
                {
                    c.SleepAidHours = h;
                    c.PainkillerHours = Math.Max(c.PainkillerHours, h);
                }
            },
            ["beta_blockers"] = new Remedy
            {
                Hours = 5f, Does = "steadies panic for 5 hours", Felt = "Your heartbeat slows.",
                Left = c => c.CalmHours, Set = (c, h) => c.CalmHours = h
            },
            ["antidepressants"] = new Remedy
            {
                Hours = 24f, Does = "keeps stress down for a day", Felt = "It will take the edge off the day.",
                Left = c => c.MoodHours, Set = (c, h) => c.MoodHours = h
            }
        };

        /// <summary>The medicine an item is, or null.</summary>
        public static Remedy Of(string itemId) => itemId != null && Medicines.TryGetValue(itemId, out Remedy r) ? r : null;

        /// <summary>Why taking one now would be a waste, or "".</summary>
        public static string Problem(string itemId, ConditionState c)
        {
            Remedy r = Of(itemId);
            return r != null && c != null && r.Left(c) > r.Hours * 0.5f ? "The last dose is still working." : "";
        }

        /// <summary>Takes one (<see cref="Problem"/> was ""); returns what the survivor feels, or "" when the item is no medicine.</summary>
        public static string Take(string itemId, ConditionState c)
        {
            Remedy r = Of(itemId);
            if (r == null) return "";
            r.Set(c, r.Hours);
            return r.Felt;
        }

        /// <summary>Hours a cup of coffee keeps the survivor awake.</summary>
        public const float CoffeeHours = 4f;

        /// <summary>Stress a litre of a fluid takes away (spirits the most, and tea a little).</summary>
        public static float FluidEase(string fluid)
        {
            switch (fluid)
            {
                case "spirits": return 40f;
                case "wine": return 28f;
                case "beer": return 18f;
                case "tea": return 14f;
                case "broth": return 10f;
                default: return 0f;
            }
        }

        /// <summary>Tobacco that is smoked as it is, and the stress one takes away.</summary>
        public static bool IsSmoke(string itemId) => itemId == "cigarette" || itemId == "cigarette_rolled" || itemId == "cigarillo" || itemId == "cigar";

        public const float SmokeEase = 12f;

        /// <summary>The comfort kind (<see cref="Items.ComfortStats"/>) of things one can pass the time with alone.</summary>
        public const string GamesComfort = "games";
    }
}
