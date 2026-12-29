using System;

namespace Afterfall.Persistence
{
    /// <summary>
    /// Names that were spelled otherwise when a game was saved. A key fits its lock by the name both carry, and a building is made
    /// again floor by floor under the name it has now, so the names of an older save are read as they are spelled today.
    /// </summary>
    public static class SavedNames
    {
        /// <summary>The name as it is spelled now.</summary>
        public static string Now(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            if (name == "Grey sedan · EG-7730") return Domain.World.BuildingPlans.EastgateCarLock;
            if (name.StartsWith("St ", StringComparison.Ordinal)) name = "St. " + name.Substring(3);
            // The churches of Bishop's, King's and Queen's had it twice.
            return name.Replace("Harbour", "Harbor").Replace(" · Flat ", " · Apt. ").Replace("'s's ", "'s ");
        }
    }
}
