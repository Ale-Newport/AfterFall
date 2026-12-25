using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public static partial class WorldStateMapper
    {
        static partial void CombatToDto(WorldState w, WorldDto dto)
        {
            dto.CombatRngState = w.CombatRng.State;
        }

        static partial void CombatFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            if (dto.CombatRngState.HasValue && dto.CombatRngState.Value != 0) w.CombatRng.State = dto.CombatRngState.Value;
        }

        static partial void PlayerCombatToDto(PlayerState p, PlayerDto dto)
        {
            if (p.GunBloom <= 0f) return;
            dto.GunBloom = p.GunBloom;
            dto.GunBloomAt = p.GunBloomAt;
        }

        static partial void PlayerCombatFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings)
        {
            p.GunBloom = dto.GunBloom ?? 0f;
            p.GunBloomAt = dto.GunBloomAt ?? 0.0;
        }

        private static ZombieFightDto FightToDto(ZombieState z)
        {
            if (z.WindUp <= 0f && z.Stagger <= 0f && z.Down <= 0f && z.PushX == 0f && z.PushZ == 0f && z.Staggers == 0 && z.StaggerClock <= 0f && z.Awareness <= 0f) return null;
            return new ZombieFightDto
            {
                WindUp = z.WindUp, Target = z.WindUpTarget.Value, Prey = z.WindUpPrey, Stagger = z.Stagger, Down = z.Down,
                PushX = z.PushX, PushZ = z.PushZ, Staggers = z.Staggers, StaggerClock = z.StaggerClock, Awareness = z.Awareness
            };
        }

        private static ZombieState FightFromDto(ZombieFightDto f, ZombieState z)
        {
            if (f == null) return z;
            z.WindUp = f.WindUp;
            z.WindUpTarget = new EntityId(f.Target);
            z.WindUpPrey = f.Prey;
            z.Stagger = f.Stagger;
            z.Down = f.Down;
            z.PushX = f.PushX;
            z.PushZ = f.PushZ;
            z.Staggers = f.Staggers;
            z.StaggerClock = f.StaggerClock;
            z.Awareness = f.Awareness;
            return z;
        }
    }
}
