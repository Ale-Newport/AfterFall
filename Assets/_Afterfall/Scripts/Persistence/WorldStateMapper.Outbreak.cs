using System;
using System.Collections.Generic;
using Afterfall.Domain.Content;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>The fall of the coast in a save: only what the seed and the clock cannot give back.</summary>
    public sealed class OutbreakDto
    {
        public double StartedAt { get; set; }

        /// <summary>Stage last announced and last known to the survivor, by place id (0 calm to 4 fallen), in order of id.</summary>
        public SortedDictionary<string, int> Announced { get; set; }
        public SortedDictionary<string, int> Known { get; set; }
        public bool Incident { get; set; }
    }

    public sealed partial class WorldDto
    {
        /// <summary>Null in games without an outbreak and in every save from before there was one.</summary>
        public OutbreakDto Outbreak { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void OutbreakToDto(WorldState w, WorldDto dto)
        {
            OutbreakState o = w.Outbreak;
            if (!o.Started) return;
            dto.Outbreak = new OutbreakDto
            {
                StartedAt = o.StartedAt,
                Announced = Stages(o.Announced),
                Known = Stages(o.Known),
                Incident = o.IncidentDone
            };
        }

        static partial void OutbreakFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            OutbreakDto from = dto.Outbreak;
            if (from == null || w.Settings.Outbreak == OutbreakMode.Off) return;
            if (double.IsNaN(from.StartedAt) || double.IsInfinity(from.StartedAt))
            {
                warnings?.Add("The outbreak had no beginning; it starts over from now.");
                return;
            }
            OutbreakState o = w.Outbreak;
            o.Begin(from.StartedAt);
            Stages(from.Announced, o.Announced);
            Stages(from.Known, o.Known);
            o.IncidentDone = from.Incident;
        }

        private static SortedDictionary<string, int> Stages(SortedDictionary<string, DistrictStage> from)
        {
            if (from.Count == 0) return null;
            var to = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, DistrictStage> kv in from) to[kv.Key] = (int)kv.Value;
            return to;
        }

        private static void Stages(SortedDictionary<string, int> from, SortedDictionary<string, DistrictStage> to)
        {
            if (from == null) return;
            foreach (KeyValuePair<string, int> kv in from)
                if (kv.Key.Length > 0 && kv.Value >= 0 && kv.Value <= (int)DistrictStage.Fallen) to[kv.Key] = (DistrictStage)kv.Value;
        }
    }
}
