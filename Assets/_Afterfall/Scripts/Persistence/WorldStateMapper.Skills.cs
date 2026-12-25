using System;
using System.Collections.Generic;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public static partial class WorldStateMapper
    {
        static partial void PlayerSkillsToDto(PlayerState p, PlayerDto dto)
        {
            CharacterState c = p.Character;
            if (c.IsBlank) return;
            dto.Character = new CharacterDto
            {
                Name = c.Name.Length > 0 ? c.Name : null,
                Occupation = c.Occupation.Length > 0 ? c.Occupation : null,
                Traits = c.Traits.Count > 0 ? new List<string>(c.Traits) : null,
                Skills = c.Skills.IsEmpty ? null : c.Skills.ToSorted()
            };
            if (c.HalfRead.Count == 0) return;
            dto.Character.HalfRead = new List<ReadingState>();
            foreach (ReadingState r in c.HalfRead) dto.Character.HalfRead.Add(new ReadingState { ItemId = r.ItemId, Minutes = r.Minutes });
        }

        static partial void PlayerSkillsFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings)
        {
            if (dto.Character == null) return;
            CharacterState c = p.Character;
            c.Name = CharacterRules.CleanName(dto.Character.Name);
            // An occupation or trait this version no longer has is left out: it could not do anything.
            string occupation = dto.Character.Occupation ?? "";
            if (occupation.Length == 0 || content.Occupation(occupation) != null) c.Occupation = occupation;
            else warnings?.Add($"The survivor's occupation '{occupation}' is unknown.");
            foreach (string id in dto.Character.Traits ?? new List<string>())
            {
                if (id == null || c.Traits.Contains(id)) continue;
                if (content.Traits.ContainsKey(id)) c.Traits.Add(id);
                else warnings?.Add($"Dropped the unknown trait '{id}'.");
            }
            if (dto.Character.Skills != null)
                foreach (KeyValuePair<string, float> kv in dto.Character.Skills) c.Skills.Set(kv.Key, kv.Value);
            foreach (ReadingState r in dto.Character.HalfRead ?? new List<ReadingState>())
                if (r?.ItemId != null && content.Items.Contains(r.ItemId) && c.HalfRead.Count < CharacterState.MaxHalfRead)
                    c.HalfRead.Add(new ReadingState { ItemId = r.ItemId, Minutes = Math.Max(0f, r.Minutes) });
        }
    }
}
