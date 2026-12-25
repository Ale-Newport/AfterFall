using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public sealed partial class PlayerDto
    {
        /// <summary>Fatigue, nerves and the infection; absent in games that keep none of them, and in older saves.</summary>
        public ConditionState Condition { get; set; }
    }

    /// <summary>An infected that was the survivor, and what it carries.</summary>
    public sealed class TurnedDto
    {
        public long Zombie { get; set; }
        public Vec3 Position { get; set; }
        public InventoryDto Belongings { get; set; }
    }

    public sealed partial class WorldDto
    {
        public List<TurnedDto> Turned { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void PlayerConditionToDto(PlayerState p, PlayerDto dto) => dto.Condition = p.Condition;

        static partial void PlayerConditionFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings) => p.Condition = dto.Condition;

        static partial void ConditionToDto(WorldState w, WorldDto dto)
        {
            if (w.Turned.Count == 0) return;
            dto.Turned = new List<TurnedDto>(w.Turned.Count);
            foreach (TurnedSurvivor t in w.Turned)
                dto.Turned.Add(new TurnedDto { Zombie = t.ZombieId.Value, Position = t.Position, Belongings = ToDto(t.Belongings) });
        }

        static partial void ConditionFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            if (dto.Turned == null) return;
            foreach (TurnedDto t in dto.Turned)
            {
                Inventory held = FromDto(t.Belongings, content, null, warnings);
                if (held == null) continue;
                var id = new EntityId(t.Zombie);
                w.RegisterInventory(held, id);
                w.Turned.Add(new TurnedSurvivor { ZombieId = id, Position = t.Position, Belongings = held });
            }
        }
    }
}
