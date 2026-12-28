using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    public sealed class StartingHomeDto
    {
        public string Plan { get; set; } = "";
        public string Name { get; set; } = "";
        public Vec3 Door { get; set; }
        public bool Reached { get; set; }
    }

    public sealed class BuildingAlarmDto
    {
        public string Key { get; set; } = "";
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public double Until { get; set; }
        public double NextRing { get; set; }
    }

    public sealed partial class WorldDto
    {
        // Scavenging (all absent when there is nothing to say, and in saves from before it).
        public StartingHomeDto Home { get; set; }
        public List<string> RemovedFittings { get; set; }
        public List<BuildingAlarmDto> Alarms { get; set; }
        public List<string> SpentAlarms { get; set; }

        /// <summary>Objectives met, by id, and when; null in saves from before the journal.</summary>
        public SortedDictionary<string, double> Objectives { get; set; }
        public SortedDictionary<string, int> Deeds { get; set; }
    }

    public sealed partial class PlayerDto
    {
        public List<string> FavouriteRecipes { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void ScavengingToDto(WorldState w, WorldDto dto)
        {
            if (w.Home != null) dto.Home = new StartingHomeDto { Plan = w.Home.Plan, Name = w.Home.Name, Door = w.Home.Door, Reached = w.Home.Reached };
            dto.RemovedFittings = Sorted(w.RemovedFittings);
            dto.SpentAlarms = Sorted(w.SpentAlarms);
            if (w.Alarms.Count > 0)
            {
                dto.Alarms = new List<BuildingAlarmDto>();
                foreach (BuildingAlarm a in w.Alarms)
                    dto.Alarms.Add(new BuildingAlarmDto { Key = a.Key, Position = a.Position, Yaw = a.Yaw, Until = a.Until, NextRing = a.NextRing });
            }
            if (w.JournalStarted) dto.Objectives = new SortedDictionary<string, double>(w.ObjectivesMet, StringComparer.Ordinal);
            if (w.Deeds.Count > 0) dto.Deeds = new SortedDictionary<string, int>(w.Deeds, StringComparer.Ordinal);
        }

        static partial void ScavengingFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            if (dto.Home != null) w.Home = new StartingHome { Plan = dto.Home.Plan ?? "", Name = SavedNames.Now(dto.Home.Name) ?? "", Door = dto.Home.Door, Reached = dto.Home.Reached };
            AddAll(dto.RemovedFittings, w.RemovedFittings);
            AddAll(dto.SpentAlarms, w.SpentAlarms);
            foreach (BuildingAlarmDto a in dto.Alarms ?? new List<BuildingAlarmDto>())
                if (a != null && !string.IsNullOrEmpty(a.Key))
                    w.Alarms.Add(new BuildingAlarm { Key = a.Key, Position = a.Position, Yaw = a.Yaw, Until = a.Until, NextRing = a.NextRing });
            if (dto.Deeds != null)
                foreach (KeyValuePair<string, int> kv in dto.Deeds) w.Deeds[kv.Key] = Math.Max(0, kv.Value);
            w.JournalStarted = dto.Objectives != null;
            if (dto.Objectives != null)
                foreach (KeyValuePair<string, double> kv in dto.Objectives) w.ObjectivesMet[kv.Key] = kv.Value;
        }

        static partial void PlayerScavengingToDto(PlayerState p, PlayerDto dto) => dto.FavouriteRecipes = Sorted(p.FavouriteRecipes);

        static partial void PlayerScavengingFromDto(PlayerDto dto, PlayerState p, ContentDatabase content, List<string> warnings)
        {
            foreach (string id in dto.FavouriteRecipes ?? new List<string>())
                if (id != null && content.Recipe(id) != null) p.FavouriteRecipes.Add(id);
        }

        /// <summary>A set in a fixed order, or null when it is empty (two saves of one state are the same file).</summary>
        private static List<string> Sorted(HashSet<string> set)
        {
            if (set.Count == 0) return null;
            var list = new List<string>(set);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static void AddAll(List<string> from, HashSet<string> to)
        {
            if (from == null) return;
            foreach (string s in from)
                if (!string.IsNullOrEmpty(s)) to.Add(s);
        }
    }
}
