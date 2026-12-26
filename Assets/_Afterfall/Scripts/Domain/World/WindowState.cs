using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>What has been done to one window of a generated building. Saved; a window without one is as the plan drew it.</summary>
    public sealed class WindowState
    {
        /// <summary>The panes are knocked out.</summary>
        public bool Broken { get; set; }

        /// <summary>The splinters have been knocked out of the frame of a broken window.</summary>
        public bool Cleared { get; set; }

        /// <summary>Its casements stand open.</summary>
        public bool Open { get; set; }

        /// <summary>Its curtains or blind are drawn.</summary>
        public bool Drawn { get; set; }

        /// <summary>Whether it is latched from inside; null while nobody has touched its latch (<see cref="WindowRules.Latched"/>).</summary>
        public bool? Latch { get; set; }

        /// <summary>What blows have left of the panes.</summary>
        public float GlassHealth { get; set; } = WindowRules.GlassHealth;

        /// <summary>What is left of the planks across it, as on a door (<see cref="Construction.PlankRules"/>).</summary>
        public float PlankHealth { get; set; }

        /// <summary>
        /// As the fall left it: its people nailed it up, or somebody broke it, and nothing has been done to it since. Known again
        /// from the street whenever the building stands, so it goes with the building (<see cref="WorldState.StandingFronts"/>).
        /// </summary>
        public bool Found { get; set; }

        public WindowState Copy() => (WindowState)MemberwiseClone();
    }

    public sealed partial class WorldState
    {
        /// <summary>Windows somebody has changed, by key (<see cref="PlanWindow.Key"/>). Every other window is as its plan drew it.</summary>
        public Dictionary<string, WindowState> Windows { get; } = new Dictionary<string, WindowState>(StringComparer.Ordinal);

        /// <summary>
        /// The city buildings (plan ids) that stand for real around the survivor: what the fall did to the windows of their fronts has
        /// become their state. Whatever happens to the district, nobody boards them up meanwhile.
        /// </summary>
        public HashSet<string> StandingFronts { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Whether a building is the survivor's own: the house they began with, or the one they call home. The fall leaves its windows alone.</summary>
        public bool IsOwnHouse(string plan) => plan != null && (Home?.Plan == plan || Safehouse?.Plan == plan);

        /// <summary>Counts the rolls made at windows, so each is drawn from a seed of its own and a loaded game rolls the same.</summary>
        public int WindowRolls { get; set; }

        /// <summary>The building the survivor calls home (for the map and the journal only), or null.</summary>
        public Safehouse Safehouse { get; set; }

        /// <summary>What has been done to a window, or null when nothing has.</summary>
        public WindowState WindowAt(string key) => key != null && Windows.TryGetValue(key, out WindowState s) ? s : null;

        /// <summary>The windows of one building that have been changed, as they are now (copies, for a worker thread); null when none have.</summary>
        public Dictionary<string, WindowState> WindowsIn(string plan)
        {
            Dictionary<string, WindowState> found = null;
            foreach (KeyValuePair<string, WindowState> kv in Windows)
                if (kv.Key.Length > plan.Length && kv.Key[plan.Length] == ':' && kv.Key.StartsWith(plan, StringComparison.Ordinal))
                    (found ?? (found = new Dictionary<string, WindowState>(StringComparer.Ordinal)))[kv.Key] = kv.Value.Copy();
            return found;
        }
    }
}
