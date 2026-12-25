using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Technology;

namespace Afterfall.Domain.Survival
{
    /// <summary>What the survivor did before (<c>occupations.json</c>): the skills and things they start with.</summary>
    public sealed class OccupationDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>Trait points it leaves (positive) or costs (negative).</summary>
        public int Points { get; set; }

        /// <summary>Starting level by skill id. These skills are also learnt a quarter faster.</summary>
        public Dictionary<string, int> Skills { get; set; } = new Dictionary<string, int>();

        /// <summary>What is in the backpack at the start.</summary>
        public List<ItemAmount> Items { get; set; } = new List<ItemAmount>();

        /// <summary>Technologies known from the trade, in the order they build on each other.</summary>
        public List<string> Techs { get; set; } = new List<string>();
    }

    /// <summary>A strength or a weakness (<c>traits.json</c>) that changes the numbers for as long as the survivor lives.</summary>
    public sealed class TraitDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>Points it costs; a weakness has a negative cost and gives points back.</summary>
        public int Cost { get; set; }

        /// <summary>Factors (or added chances) by <see cref="Mod"/> name.</summary>
        public Dictionary<string, float> Effects { get; set; } = new Dictionary<string, float>();

        /// <summary>Multiplier on everything the survivor learns.</summary>
        public float Learning { get; set; } = 1f;

        /// <summary>Traits it cannot be combined with.</summary>
        public List<string> Excludes { get; set; } = new List<string>();

        public bool IsWeakness => Cost < 0;
    }

    /// <summary>Who the player chose to be at the start of a game.</summary>
    public sealed class SurvivorChoice
    {
        public string Name = "";
        public string Occupation = "";
        public List<string> Traits = new List<string>();

        public SurvivorChoice Copy() => new SurvivorChoice { Name = Name, Occupation = Occupation, Traits = new List<string>(Traits) };
    }

    /// <summary>Who the survivor is: name, occupation, traits, practice in each skill and the books they are part way through.</summary>
    public sealed class CharacterState
    {
        /// <summary>Part-read books that are remembered; past this the one read longest ago is forgotten.</summary>
        public const int MaxHalfRead = 16;

        /// <summary>"" in saves from before the survivor had a name.</summary>
        public string Name { get; set; } = "";

        /// <summary>Occupation id; "" when none was chosen.</summary>
        public string Occupation { get; set; } = "";

        public List<string> Traits { get; } = new List<string>();
        public SkillBook Skills { get; } = new SkillBook();

        /// <summary>Books put down before the end, the latest last (<see cref="ReadingRules"/> picks them up again).</summary>
        public List<ReadingState> HalfRead { get; } = new List<ReadingState>();

        /// <summary>Nothing chosen, practised or read: what old saves and bare test worlds hold.</summary>
        public bool IsBlank => Name.Length == 0 && Occupation.Length == 0 && Traits.Count == 0 && Skills.IsEmpty && HalfRead.Count == 0;
    }

    /// <summary>The rules for putting a survivor together: the points budget, and traits that rule each other out.</summary>
    public static class CharacterRules
    {
        public const int MaxNameLength = 24;

        /// <summary>How much faster the skills of one's own trade are learnt.</summary>
        public const float TradeLearning = 1.25f;

        /// <summary>The occupation of a survivor who starts with nothing special; it may leave its points unspent.</summary>
        public const string NoOccupation = "unemployed";

        /// <summary>Points left: what the occupation gives, less the traits. A survivor needs at least 0.</summary>
        public static int PointsLeft(OccupationDefinition occupation, IEnumerable<TraitDefinition> traits)
        {
            int points = occupation?.Points ?? 0;
            foreach (TraitDefinition t in traits) points -= t?.Cost ?? 0;
            return points;
        }

        public static bool Excludes(TraitDefinition a, TraitDefinition b) =>
            a != null && b != null && a.Id != b.Id && (a.Excludes.Contains(b.Id) || b.Excludes.Contains(a.Id));

        /// <summary>Why the choice cannot be played, or "".</summary>
        public static string Problem(SurvivorChoice choice, IReadOnlyDictionary<string, OccupationDefinition> occupations, IReadOnlyDictionary<string, TraitDefinition> traits)
        {
            if (choice == null) return "";
            OccupationDefinition job = null;
            if (!string.IsNullOrEmpty(choice.Occupation) && !occupations.TryGetValue(choice.Occupation, out job)) return "Choose an occupation.";
            var chosen = new List<TraitDefinition>();
            foreach (string id in choice.Traits)
            {
                if (!traits.TryGetValue(id, out TraitDefinition t)) return $"There is no trait '{id}'.";
                foreach (TraitDefinition other in chosen)
                {
                    if (other.Id == t.Id) return $"{t.Name} is chosen twice.";
                    if (Excludes(other, t)) return $"{other.Name} and {t.Name} do not go together.";
                }
                chosen.Add(t);
            }
            int left = PointsLeft(job, chosen);
            return left >= 0 ? "" : $"You are {-left} {(left == -1 ? "point" : "points")} over: drop a strength or take a weakness.";
        }

        /// <summary>Survivors ready to play, by what they are called on the New Game screen; the points of each one add up.</summary>
        public static readonly IReadOnlyList<(string Label, SurvivorChoice Choice)> Presets = new[]
        {
            ("Handy builder", new SurvivorChoice { Occupation = "builder", Traits = { "handy", "fast_reader", "slow_healer", "hearty_appetite" } }),
            ("Quiet burglar", new SurvivorChoice { Occupation = "burglar", Traits = { "light_footed", "frail", "hearty_appetite", "always_thirsty" } }),
            ("Road medic", new SurvivorChoice { Occupation = "nurse", Traits = { "athletic", "sleepyhead", "nervous" } })
        };

        /// <summary>A random occupation with a few weaknesses and what strengths they pay for; always one that can be played.</summary>
        public static SurvivorChoice AnySurvivor(DeterministicRandom rng, IReadOnlyDictionary<string, OccupationDefinition> occupations, IReadOnlyDictionary<string, TraitDefinition> traits)
        {
            var choice = new SurvivorChoice();
            if (occupations.Count == 0) return choice;
            var jobs = new List<OccupationDefinition>(occupations.Values);
            OccupationDefinition job = jobs[rng.Range(0, jobs.Count)];
            choice.Occupation = job.Id;
            var taken = new List<TraitDefinition>();
            // Weaknesses until the trade is paid for and there is something to spend, then strengths while they are affordable.
            int weaknesses = 1 + rng.Range(0, 2), strengths = 1 + rng.Range(0, 3);
            foreach (TraitDefinition t in Shuffled(traits.Values, rng, true))
                if (Fits(t) && (weaknesses-- > 0 || PointsLeft(job, taken) < 3)) taken.Add(t);
            foreach (TraitDefinition t in Shuffled(traits.Values, rng, false))
                if (strengths > 0 && Fits(t) && t.Cost <= PointsLeft(job, taken))
                {
                    taken.Add(t);
                    strengths--;
                }
            foreach (TraitDefinition t in taken) choice.Traits.Add(t.Id);
            return choice;

            bool Fits(TraitDefinition t)
            {
                foreach (TraitDefinition o in taken)
                    if (Excludes(o, t)) return false;
                return true;
            }
        }

        private static List<TraitDefinition> Shuffled(IEnumerable<TraitDefinition> traits, DeterministicRandom rng, bool weaknesses)
        {
            var list = new List<TraitDefinition>();
            foreach (TraitDefinition t in traits)
                if (t.IsWeakness == weaknesses) list.Add(t);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                TraitDefinition swap = list[i];
                list[i] = list[j];
                list[j] = swap;
            }
            return list;
        }

        /// <summary>A name as it is kept: trimmed, without control characters, at most <see cref="MaxNameLength"/> long.</summary>
        public static string CleanName(string name)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in name ?? "")
                if (!char.IsControl(c) && c != '<' && c != '>') sb.Append(c);
            string clean = sb.ToString().Trim();
            return clean.Length <= MaxNameLength ? clean : clean.Substring(0, MaxNameLength).Trim();
        }

        /// <summary>The product (or, for chances, the sum) of the traits' effects by name; empty without traits.</summary>
        public static Dictionary<string, float> Combine(IEnumerable<TraitDefinition> traits)
        {
            var d = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (TraitDefinition t in traits)
                foreach (KeyValuePair<string, float> kv in t.Effects)
                    d[kv.Key] = ModText.IsBonus(kv.Key)
                        ? (d.TryGetValue(kv.Key, out float sum) ? sum : 0f) + kv.Value
                        : (d.TryGetValue(kv.Key, out float product) ? product : 1f) * kv.Value;
            return d;
        }

        /// <summary>What a trait does, one line per effect, straight from its numbers.</summary>
        public static List<string> Describe(TraitDefinition t)
        {
            var lines = new List<string>();
            foreach (KeyValuePair<string, float> kv in t.Effects)
            {
                string line = ModText.Describe(kv.Key, kv.Value);
                if (line.Length > 0) lines.Add(line);
            }
            if (Math.Abs(t.Learning - 1f) > 0.001f) lines.Add(ModText.Describe("", t.Learning, "Everything you learn"));
            return lines;
        }

        /// <summary>Data errors: unknown skills, items, effects or traits, one-sided exclusions, and an occupation no one can afford.</summary>
        public static void Validate(IReadOnlyDictionary<string, OccupationDefinition> occupations, IReadOnlyDictionary<string, TraitDefinition> traits,
            Func<string, bool> itemExists, IReadOnlyDictionary<string, TechDefinition> techs, List<string> errors)
        {
            foreach (OccupationDefinition o in occupations.Values)
            {
                if (string.IsNullOrWhiteSpace(o.Name) || string.IsNullOrWhiteSpace(o.Description)) errors.Add($"Occupation {o.Id}: needs a name and a description.");
                foreach (KeyValuePair<string, int> kv in o.Skills)
                {
                    if (SkillRules.Info(kv.Key) == null) errors.Add($"Occupation {o.Id}: unknown skill '{kv.Key}'.");
                    if (kv.Value < 1 || kv.Value > SkillRules.MaxLevel) errors.Add($"Occupation {o.Id}: {kv.Key} level {kv.Value} is out of range.");
                }
                foreach (ItemAmount a in o.Items)
                    if (!itemExists(a.ItemId) || a.Quantity < 1) errors.Add($"Occupation {o.Id}: unknown item '{a.ItemId}'.");
                var known = new HashSet<string>(StringComparer.Ordinal) { "survival" };
                foreach (string id in o.Techs)
                {
                    if (!techs.TryGetValue(id, out TechDefinition t))
                    {
                        errors.Add($"Occupation {o.Id}: unknown technology '{id}'.");
                        continue;
                    }
                    foreach (string pre in t.Prerequisites ?? Array.Empty<string>())
                        if (!known.Contains(pre)) errors.Add($"Occupation {o.Id}: {id} needs {pre} before it.");
                    known.Add(id);
                }
            }
            if (occupations.Count > 0 && !occupations.ContainsKey(NoOccupation)) errors.Add($"Occupations: '{NoOccupation}' is missing.");
            foreach (TraitDefinition t in traits.Values)
            {
                if (string.IsNullOrWhiteSpace(t.Name) || string.IsNullOrWhiteSpace(t.Description)) errors.Add($"Trait {t.Id}: needs a name and a description.");
                if (t.Cost == 0) errors.Add($"Trait {t.Id}: a cost of 0 makes it neither a strength nor a weakness.");
                if (t.Effects.Count == 0 && Math.Abs(t.Learning - 1f) < 0.001f) errors.Add($"Trait {t.Id}: does nothing.");
                if (!(t.Learning > 0f)) errors.Add($"Trait {t.Id}: learning must be above 0.");
                foreach (KeyValuePair<string, float> kv in t.Effects)
                {
                    if (!ModText.Known(kv.Key)) errors.Add($"Trait {t.Id}: unknown effect '{kv.Key}'.");
                    else if (!ModText.IsBonus(kv.Key) && !(kv.Value > 0f)) errors.Add($"Trait {t.Id}: {kv.Key} must be a factor above 0.");
                    else if (ModText.Helps(kv.Key, kv.Value) == t.IsWeakness) errors.Add($"Trait {t.Id}: {kv.Key} works against its cost.");
                }
                foreach (string other in t.Excludes)
                {
                    if (!traits.TryGetValue(other, out TraitDefinition o)) errors.Add($"Trait {t.Id}: excludes unknown trait '{other}'.");
                    else if (!o.Excludes.Contains(t.Id)) errors.Add($"Trait {t.Id}: excludes {other}, but not the other way round.");
                }
            }
        }
    }
}
