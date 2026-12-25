using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>
    /// What the fall leaves behind that the seed and the clock cannot give back: when it began, what the survivor has
    /// seen or heard of it, and who it has taken. Empty (and not saved) in games without an outbreak.
    /// </summary>
    public sealed partial class OutbreakState
    {
        /// <summary>
        /// In the key of every burnt-out car the fall leaves. No layout remembers these, so they are saved where they stand,
        /// whether or not anybody has touched them.
        /// </summary>
        public const string WreckMark = ":fall";

        public static bool IsWreck(string seedKey) => seedKey != null && seedKey.IndexOf(WreckMark, StringComparison.Ordinal) > 0;

        public bool Started { get; private set; }

        /// <summary>Simulation time of the first fever. Weeks Later puts it far before the survivor woke up.</summary>
        public double StartedAt { get; private set; }

        /// <summary>The stage last announced for each place (by id), so a stage is announced once and survives a reload.</summary>
        public SortedDictionary<string, DistrictStage> Announced { get; } = new SortedDictionary<string, DistrictStage>(StringComparer.Ordinal);

        /// <summary>What the survivor knows of each place: what they last saw there or heard about it.</summary>
        public SortedDictionary<string, DistrictStage> Known { get; } = new SortedDictionary<string, DistrictStage>(StringComparer.Ordinal);

        /// <summary>The first infected near the survivor's start have come.</summary>
        public bool IncidentDone { get; set; }

        public void Begin(double startedAt)
        {
            Started = true;
            StartedAt = startedAt;
        }
    }
}

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        /// <summary>The fall of Kessel Coast (see <see cref="Afterfall.Domain.Outbreak.OutbreakTimeline"/>).</summary>
        public Afterfall.Domain.Outbreak.OutbreakState Outbreak { get; } = new Afterfall.Domain.Outbreak.OutbreakState();
    }
}
