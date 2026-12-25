using System.Collections.Generic;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public sealed partial class WorldDto
    {
        /// <summary>The run this save belongs to; null in saves made before runs existed.</summary>
        public string RunId { get; set; }

        public string RunName { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void RunsToDto(WorldState w, WorldDto dto)
        {
            dto.RunId = string.IsNullOrEmpty(w.RunId) ? null : w.RunId;
            dto.RunName = string.IsNullOrEmpty(w.RunName) ? null : w.RunName;
        }

        static partial void RunsFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            w.RunId = dto.RunId ?? "";
            w.RunName = dto.RunName ?? "";
        }
    }
}
