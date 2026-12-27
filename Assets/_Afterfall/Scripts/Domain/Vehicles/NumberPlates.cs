using Afterfall.Core;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>
    /// The number a vehicle wears. Where its lock has one ("Blue sedan · MB-2187", as written on its key) the plates show the same,
    /// so that a key can be matched to its car across a street; every other vehicle has a number of its own that never changes.
    /// </summary>
    public static class NumberPlates
    {
        /// <summary>The most signs a plate has room for.</summary>
        public const int Longest = 9;

        private const string Before = " · ";

        public static string Of(VehicleState v)
        {
            string named = Named(v.LockId);
            if (named != null) return named;
            string key = string.IsNullOrEmpty(v.SeedKey) ? v.Id.ToString() : v.SeedKey;
            return $"KC-{1000 + DeterministicRandom.Derive(0, "plate:" + key).Range(0, 9000)}";
        }

        /// <summary>The number in the name of a lock, or null when it has none.</summary>
        private static string Named(string lockId)
        {
            int at = string.IsNullOrEmpty(lockId) ? -1 : lockId.LastIndexOf(Before, System.StringComparison.Ordinal);
            if (at < 0) return null;
            string number = lockId.Substring(at + Before.Length);
            if (number.Length < 4 || number.Length > Longest) return null;
            bool digit = false;
            foreach (char c in number)
            {
                if (c >= '0' && c <= '9') digit = true;
                else if ((c < 'A' || c > 'Z') && c != '-') return null;
            }
            return digit ? number : null;
        }
    }
}
