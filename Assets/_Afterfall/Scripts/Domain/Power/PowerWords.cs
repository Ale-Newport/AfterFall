using System;
using System.Globalization;

namespace Afterfall.Domain.Power
{
    /// <summary>What the panels say about a grid and a machine on it. A number and its unit never part at the end of a line.</summary>
    public static class PowerWords
    {
        private const char Kept = '\u00A0';

        /// <summary>"500 W", "1.6 kW".</summary>
        public static string Watts(float w) => w >= 1000f ? (w / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + Kept + "kW" : $"{w:0}{Kept}W";

        /// <summary>
        /// Two loads side by side, as "1.5 kW" and "1.6 kW"; to the watt where they would read the same and are not: a grid
        /// that gives 1.5 kW of 1.5 kW lacks nothing that anybody could see.
        /// </summary>
        public static (string Given, string Asked) Both(float given, float asked)
        {
            string a = Watts(given), b = Watts(asked);
            return a == b && Math.Abs(given - asked) >= 1f ? ($"{given:0}{Kept}W", $"{asked:0}{Kept}W") : (a, b);
        }

        /// <summary>"grid 1".</summary>
        public static string Grid(int id) => $"grid{Kept}{id}";

        /// <summary>
        /// A grid in one line: what the generators and the batteries can give together, which is what the loads are shed by, and
        /// what is asked of them. Where the generators alone could not carry what runs, it says so.
        /// </summary>
        public static string Supply(PowerNetworkInfo n)
        {
            string from = n.AvailableWatts <= n.CapacityWatts + 0.5f || n.SuppliedWatts <= n.CapacityWatts + 0.5f ? ""
                : n.CapacityWatts < 0.5f ? " from the battery" : " with the battery";
            string stored = n.StorageCapacityJoules > 0 ? $", battery {n.StoredJoules / n.StorageCapacityJoules * 100:0}%" : "";
            (string given, string asked) = Both(n.AvailableWatts, n.DemandWatts);
            return $"supply up to {given}{from} / demand {asked}{stored}";
        }

        /// <summary>How a structure is served, below a line that may have <paramref name="said"/> why it is not.</summary>
        public static string Standing(PowerState node, string said)
        {
            string grid = node.NetworkId > 0 ? Grid(node.NetworkId) : "";
            string word = node.Powered ? "Power: connected and powered" : node.Reason == PowerState.NotRequested ? "Needs no power now" : node.Reason ?? "";
            if (word.Length == 0 || (!node.Powered && said != null && said.Contains(word))) return grid.Length > 0 ? "On " + grid : "";
            return grid.Length > 0 ? $"{word} ({grid})" : word;
        }
    }
}
