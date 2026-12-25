using System.Collections.Generic;

namespace Afterfall.Domain.Crafting
{
    /// <summary>The headings the crafting list sorts recipe categories under.</summary>
    public static class RecipeGroups
    {
        public const string Other = "Other";

        /// <summary>The headings, in display order.</summary>
        public static readonly string[] All = { "Tools", "Food", "Clothes", "Medicine", "Home", "Metal", "Outdoors", "Unpack" };

        private static readonly Dictionary<string, string> ByCategory = Map(
            "Tools: Basics, General, Tools, Weapons, Stonework, Bone and feather",
            "Food: Cooking, Kitchen prep, Baking, Butchering, Serving, Milling, Water",
            "Clothes: Tailoring, Textiles, Leather, Tanning, Jewellery",
            "Medicine: Medicine, Medical",
            "Home: Furniture, Household, Ceramics, Glass, Carpentry, Construction",
            "Metal: Metalworking, Forging, Smelting, Casting, Machining",
            "Outdoors: Garden, Farming, Fishing, Trapping, Camping",
            "Unpack: Unpacking, Salvage");

        /// <summary>The heading of a recipe's category.</summary>
        public static string Of(string category) => category != null && ByCategory.TryGetValue(category, out string group) ? group : Other;

        private static Dictionary<string, string> Map(params string[] lines)
        {
            var map = new Dictionary<string, string>();
            foreach (string line in lines)
            {
                int colon = line.IndexOf(':');
                foreach (string category in line.Substring(colon + 1).Split(',')) map[category.Trim()] = line.Substring(0, colon);
            }
            return map;
        }
    }
}
