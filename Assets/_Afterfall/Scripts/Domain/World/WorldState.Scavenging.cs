using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>The house a new coast game begins from: supplied, unlocked and marked on the map.</summary>
    public sealed class StartingHome
    {
        /// <summary>Its building plan's id.</summary>
        public string Plan { get; set; } = "";

        /// <summary>Its address as the survivor knows it ("178 Elm Avenue").</summary>
        public string Name { get; set; } = "";

        /// <summary>Just outside its front door.</summary>
        public Vec3 Door { get; set; }

        /// <summary>The survivor has been back to it.</summary>
        public bool Reached { get; set; }
    }

    // First hours: the starting house, what has been taken apart, the alarms that ring and the objectives met.
    public sealed partial class WorldState
    {
        /// <summary>The starting house, or null in worlds that begin at a camp.</summary>
        public StartingHome Home { get; set; }

        /// <summary>
        /// Keys of generated fittings that are gone for good (taken apart, or broken down). A floor or chunk that is made
        /// again leaves them out.
        /// </summary>
        public HashSet<string> RemovedFittings { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Building alarms ringing now, oldest first.</summary>
        public List<BuildingAlarm> Alarms { get; } = new List<BuildingAlarm>();

        /// <summary>Keys of alarms that have rung out or been silenced: they never ring again.</summary>
        public HashSet<string> SpentAlarms { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Objectives met so far, by id, and the simulation time each was met (-1: before the journal was kept).</summary>
        public Dictionary<string, double> ObjectivesMet { get; } = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>The journal has looked at this game once (so a save from before it starts with what was done already ticked).</summary>
        public bool JournalStarted { get; set; }

        /// <summary>How often the survivor has done the things the journal counts (<see cref="Progress.Deeds"/>).</summary>
        public Dictionary<string, int> Deeds { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>The key of a piece of furniture that is part of a building: its plan, its place in the plan's list and its kind.</summary>
        public static string FittingKey(string plan, int ordinal, string kind) => plan + ":fitting:" + ordinal + ":" + kind;

        /// <summary>The plan and place a fitting's key names; false for any other key.</summary>
        public static bool TryFitting(string key, out string plan, out int ordinal)
        {
            plan = "";
            ordinal = -1;
            const string tag = ":fitting:";
            int at = key == null ? -1 : key.IndexOf(tag, StringComparison.Ordinal);
            int end = at < 0 ? -1 : key.IndexOf(':', at + tag.Length);
            if (end < 0 || !int.TryParse(key.Substring(at + tag.Length, end - at - tag.Length), out ordinal)) return false;
            plan = key.Substring(0, at);
            return true;
        }

        /// <summary>Which pieces of a building's furniture have been taken apart, by their place in its plan; null when none.</summary>
        public HashSet<int> RemovedIn(string plan)
        {
            HashSet<int> gone = null;
            foreach (string key in RemovedFittings)
                if (key.StartsWith(plan, StringComparison.Ordinal) && TryFitting(key, out string p, out int ordinal) && p == plan)
                    (gone ?? (gone = new HashSet<int>())).Add(ordinal);
            return gone;
        }

        /// <summary>A fitted cupboard is gone with the furniture it was part of (its contents are moved out first).</summary>
        public void RemoveFittedStore(string key)
        {
            if (!_fittedByKey.TryGetValue(key, out FittedStore store)) return;
            UnregisterInventory(store.Contents);
            _fittedByKey.Remove(key);
            FittedStores.Remove(store.Id);
            MarkChanged();
        }
    }
}
