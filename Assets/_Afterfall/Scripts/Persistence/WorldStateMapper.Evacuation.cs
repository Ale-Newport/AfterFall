using System;
using System.Collections.Generic;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>The evacuation in a save: the survivor's name on the list, and what has been told and put up of each post.</summary>
    public sealed class EvacuationDto
    {
        public string Registered { get; set; }
        public SortedDictionary<string, PostNews> Told { get; set; }
        public SortedDictionary<string, PostStage> Built { get; set; }
        public List<string> Overrun { get; set; }
    }

    public sealed partial class WorldDto
    {
        /// <summary>Null until the first post is heard of, and in every save from before there were any.</summary>
        public EvacuationDto Evacuation { get; set; }
    }

    public static partial class WorldStateMapper
    {
        private static void EvacuationToDto(WorldState w, WorldDto dto)
        {
            EvacuationState from = w.Evacuation;
            if (!from.Marked) return;
            dto.Evacuation = new EvacuationDto
            {
                Registered = from.Registered,
                Told = new SortedDictionary<string, PostNews>(from.Told, StringComparer.Ordinal),
                Built = new SortedDictionary<string, PostStage>(from.Built, StringComparer.Ordinal),
                Overrun = from.Overrun.Count > 0 ? new List<string>(from.Overrun) : null
            };
        }

        private static void EvacuationFromDto(WorldDto dto, WorldState w)
        {
            EvacuationDto from = dto.Evacuation;
            if (from == null) return;
            EvacuationState to = w.Evacuation;
            to.Registered = from.Registered ?? "";
            if (from.Told != null)
                foreach (KeyValuePair<string, PostNews> kv in from.Told) to.Told[kv.Key] = kv.Value;
            if (from.Built != null)
                foreach (KeyValuePair<string, PostStage> kv in from.Built) to.Built[kv.Key] = kv.Value;
            foreach (string name in from.Overrun ?? new List<string>())
                if (name != null) to.Overrun.Add(name);
        }
    }
}
