using System;
using Afterfall.Domain.Survival;

namespace Afterfall.Domain.Items
{
    /// <summary>What is written about an item beside its name: its kind, and what it is.</summary>
    public static class ItemWords
    {
        /// <summary>"Vehicle part", "Food": the family it belongs to, or its category where it has none.</summary>
        public static string Kind(ItemDefinition d)
        {
            string family = d.Family;
            if (string.IsNullOrEmpty(family)) return Capital(Category(d.Category));
            return family == "fishing_hunting" ? "Fishing and hunting" : family == "light_fire" ? "Light and fire" : Capital(family.Replace('_', ' '));
        }

        /// <summary>A category in the middle of a sentence: "food and medicine", "processed goods".</summary>
        public static string Category(ItemCategory c)
        {
            switch (c)
            {
                case ItemCategory.FoodMedicine: return "food and medicine";
                case ItemCategory.Natural: return "natural materials";
                case ItemCategory.Salvaged: return "salvaged goods";
                case ItemCategory.Processed: return "processed goods";
                case ItemCategory.Tool: return "tools and weapons";
                case ItemCategory.Construction: return "building materials";
                case ItemCategory.Mechanical: return "mechanical parts";
                case ItemCategory.Electrical: return "electrical parts";
                default: return c.ToString().ToLowerInvariant();
            }
        }

        /// <summary>
        /// The description to stand under the item's name: without that name once more in front, and for a manual or a magazine
        /// with what it teaches instead of that it teaches something.
        /// </summary>
        public static string About(ItemDefinition d)
        {
            string skill = Manuals.SkillFor(d), tech = d.Readable?.Teaches ?? "";
            if (skill.Length > 0 || tech.Length > 0)
            {
                string practice = skill.Length == 0 ? "" : $"gives {(Manuals.IsManual(d) ? "" : "a little ")}practice in {SkillRules.Info(skill).Name}";
                string teaches = tech.Length == 0 ? "" : "teaches " + tech.Replace('_', ' ') + (practice.Length > 0 ? " and " : "");
                return $"The first read {teaches}{practice}.";
            }
            string about = d.Description ?? "", name = d.Name + ".";
            if (about == name) return Kind(d) + ".";
            return about.StartsWith(name + " ", StringComparison.Ordinal) ? about.Substring(name.Length + 1) : about;
        }

        private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
