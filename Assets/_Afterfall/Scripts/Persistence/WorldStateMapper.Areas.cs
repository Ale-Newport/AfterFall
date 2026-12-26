using System.Collections.Generic;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>
    /// Where each gameplay area maps its own state: implement the pair in <c>WorldStateMapper.&lt;Area&gt;.cs</c>, with the
    /// DTO properties in a partial of <see cref="WorldDto"/> or <see cref="PlayerDto"/>. New fields are nullable and absent when
    /// empty, so older saves load unchanged.
    /// </summary>
    public static partial class WorldStateMapper
    {
        static partial void OutbreakToDto(WorldState w, WorldDto dto);
        static partial void OutbreakFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void PopulationToDto(WorldState w, WorldDto dto);
        static partial void PopulationFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void CombatToDto(WorldState w, WorldDto dto);
        static partial void CombatFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void ConditionToDto(WorldState w, WorldDto dto);
        static partial void ConditionFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void ScavengingToDto(WorldState w, WorldDto dto);
        static partial void ScavengingFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void CorpsesToDto(WorldState w, WorldDto dto);
        static partial void CorpsesFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void MainsToDto(WorldState w, WorldDto dto);
        static partial void MainsFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void CityEventsToDto(WorldState w, WorldDto dto);
        static partial void CityEventsFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void RunsToDto(WorldState w, WorldDto dto);
        static partial void RunsFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void WindowsToDto(WorldState w, WorldDto dto);
        static partial void WindowsFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);
        static partial void WoodlandToDto(WorldState w, WorldDto dto);
        static partial void WoodlandFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings);

        static partial void PlayerCombatToDto(PlayerState p, PlayerDto dto);
        static partial void PlayerCombatFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings);
        static partial void PlayerSkillsToDto(PlayerState p, PlayerDto dto);
        static partial void PlayerSkillsFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings);
        static partial void PlayerConditionToDto(PlayerState p, PlayerDto dto);
        static partial void PlayerConditionFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings);
        static partial void PlayerScavengingToDto(PlayerState p, PlayerDto dto);
        static partial void PlayerScavengingFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings);
        static partial void PlayerSoundToDto(PlayerState p, PlayerDto dto);
        static partial void PlayerSoundFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings);

        private static void AreasToDto(WorldState w, WorldDto dto)
        {
            OutbreakToDto(w, dto);
            PopulationToDto(w, dto);
            CombatToDto(w, dto);
            ConditionToDto(w, dto);
            ScavengingToDto(w, dto);
            CorpsesToDto(w, dto);
            MainsToDto(w, dto);
            CityEventsToDto(w, dto);
            RunsToDto(w, dto);
            WindowsToDto(w, dto);
            WoodlandToDto(w, dto);
        }

        private static void AreasFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            OutbreakFromDto(dto, w, content, warnings);
            PopulationFromDto(dto, w, content, warnings);
            CombatFromDto(dto, w, content, warnings);
            ConditionFromDto(dto, w, content, warnings);
            ScavengingFromDto(dto, w, content, warnings);
            CorpsesFromDto(dto, w, content, warnings);
            MainsFromDto(dto, w, content, warnings);
            CityEventsFromDto(dto, w, content, warnings);
            RunsFromDto(dto, w, content, warnings);
            WindowsFromDto(dto, w, content, warnings);
            WoodlandFromDto(dto, w, content, warnings);
        }

        private static void PlayerAreasToDto(PlayerState p, PlayerDto dto)
        {
            PlayerCombatToDto(p, dto);
            PlayerSkillsToDto(p, dto);
            PlayerConditionToDto(p, dto);
            PlayerScavengingToDto(p, dto);
            PlayerSoundToDto(p, dto);
        }

        private static void PlayerAreasFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings)
        {
            PlayerCombatFromDto(dto, p, content, warnings);
            PlayerSkillsFromDto(dto, p, content, warnings);
            PlayerConditionFromDto(dto, p, content, warnings);
            PlayerScavengingFromDto(dto, p, content, warnings);
            PlayerSoundFromDto(dto, p, content, warnings);
        }
    }
}
