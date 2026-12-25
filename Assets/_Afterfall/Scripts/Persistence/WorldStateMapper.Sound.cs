using System.Collections.Generic;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public sealed partial class PlayerDto
    {
        /// <summary>The station of the carried radio, from 1; absent while it is on the emergency broadcast.</summary>
        public int? RadioStation { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void PlayerSoundToDto(PlayerState p, PlayerDto dto)
        {
            dto.RadioStation = p.RadioStation > 1 ? p.RadioStation : (int?)null;
        }

        static partial void PlayerSoundFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings)
        {
            p.RadioStation = dto.RadioStation ?? 1;
        }
    }
}
