using System;
using System.Collections.Generic;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Technology;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Skill manuals and trade magazines: which skill a <see cref="ReadableStats.Subject"/> is about, what the first read
    /// teaches, and how much faster the skill is learnt afterwards. That a book was read is already remembered
    /// (<see cref="UnlockTrigger.ReadItem"/>), so books read in older saves count.
    /// </summary>
    public static class Manuals
    {
        /// <summary>Practice the first read of a manual gives, and of a magazine or schematic.</summary>
        public const float ManualPractice = 60f, MagazinePractice = 15f;

        /// <summary>How much faster a skill is learnt once its manual, or its complete set, has been read.</summary>
        public const float ManualLearning = 1.5f, SetLearning = 2f;

        /// <summary>Shorter reads than this (game minutes) are magazines: a little practice, no lasting help.</summary>
        private const float ManualMinutes = 200f;

        /// <summary>The skill a subject belongs to, or "" when it teaches none.</summary>
        public static string SkillFor(string subject)
        {
            switch (subject)
            {
                case "aiming": case "reloading": return SkillIds.Firearms;
                case "blade_long": return SkillIds.Blades;
                case "melee_weapon": return SkillIds.Blunt;
                case "carpentry": case "masonry": return SkillIds.Building;
                case "tailoring":
                case "pottery":
                case "carving":
                case "glassmaking":
                case "flint_knapping":
                case "welding_metal":
                case "blacksmith":
                case "metalwork":
                case "knitting":
                case "bs_tools":
                case "armor":
                    return SkillIds.Crafting;
                case "cooking": case "cookware": return SkillIds.Cooking;
                case "butchering": case "trapping": case "tracking": case "foraging": case "hunting": case "herbalist": return SkillIds.Foraging;
                case "fishing": return SkillIds.Fishing;
                case "farming": case "husbandry": case "hemp": return SkillIds.Farming;
                case "first_aid": return SkillIds.FirstAid;
                case "mechanic": case "mechanics": case "maintenance": case "electrician": case "electronics": case "engineerazine": return SkillIds.Mechanics;
                case "key": return SkillIds.Locks;
                default: return "";
            }
        }

        public static string SkillFor(ItemDefinition d) => d?.Readable == null ? "" : SkillFor(d.Readable.Subject);

        public static bool IsManual(ItemDefinition d) => SkillFor(d).Length > 0 && d.Readable.Minutes >= ManualMinutes;

        /// <summary>Whether a manual is a complete set (several volumes): it helps more than a single book.</summary>
        public static bool IsSet(ItemDefinition d) =>
            IsManual(d) && (d.Id.EndsWith("_set", StringComparison.Ordinal) || d.Id.IndexOf("_set_", StringComparison.Ordinal) >= 0);

        /// <summary>Practice in its skill the first read of <paramref name="d"/> gives.</summary>
        public static float Practice(ItemDefinition d) => SkillFor(d).Length == 0 ? 0f : IsManual(d) ? ManualPractice : MagazinePractice;

        /// <summary>How much faster its skill is learnt after reading <paramref name="d"/> (1: no lasting help).</summary>
        public static float Learning(ItemDefinition d) => IsSet(d) ? SetLearning : IsManual(d) ? ManualLearning : 1f;

        /// <summary>Learning factor by skill from every manual read so far (the best one counts); skills without one are absent.</summary>
        public static Dictionary<string, float> LearningFrom(ItemCatalog items, TechnologyState tech)
        {
            var d = new Dictionary<string, float>(StringComparer.Ordinal);
            string prefix = TechnologyState.Key(UnlockTrigger.ReadItem, "");
            foreach (KeyValuePair<string, int> kv in tech.Progress)
            {
                if (kv.Value <= 0 || !kv.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (!items.TryGet(kv.Key.Substring(prefix.Length), out ItemDefinition def)) continue;
                float learning = Learning(def);
                if (learning <= 1f) continue;
                string skill = SkillFor(def);
                if (!d.TryGetValue(skill, out float best) || learning > best) d[skill] = learning;
            }
            return d;
        }

        /// <summary>"Building manual: +60 practice, then Building is learnt ×1.5 faster"; "" for other reads.</summary>
        public static string Describe(ItemDefinition d)
        {
            string skill = SkillFor(d);
            if (skill.Length == 0) return "";
            string name = SkillRules.Info(skill).Name;
            string practice = $"first read: +{Practice(d):0} practice in {name}";
            return IsManual(d)
                ? $"Skill manual ({name}) · {practice}, and {name} is learnt ×{Learning(d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} faster from then on"
                : $"About {name} · {practice}";
        }
    }
}
