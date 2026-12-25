using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Content;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>One square of land whose infected differ from what it holds by itself (the names are short: there can be thousands).</summary>
    public sealed class InfectedCellDto
    {
        public int X { get; set; }
        public int Z { get; set; }

        /// <summary>More (or fewer) than the land holds.</summary>
        public int D { get; set; }

        /// <summary>Game hour of the survivor's last visit.</summary>
        public float H { get; set; }
    }

    public sealed class InfectedGroupDto
    {
        public int Id { get; set; }
        public InfectedGroupKind Kind { get; set; }
        public Vec3 Position { get; set; }
        public Vec3 Goal { get; set; }
        public int Count { get; set; }
        public int Size { get; set; }
        public bool Warned { get; set; }
        public double MovesAt { get; set; }
        public double EndsAt { get; set; }
        public float Speed { get; set; }
    }

    public sealed class PopulationDto
    {
        public ulong RngState { get; set; }
        public int NextGroupId { get; set; } = 1;
        public int DriftedHours { get; set; } = -1;
        public double MovedAt { get; set; } = -1;
        public double NextHordeAt { get; set; } = -1;
        public double DrawnUntil { get; set; } = -1;
        public Vec3 DrawnFrom { get; set; }
        public float DrawnRadius { get; set; }
        public double WarnedUntil { get; set; } = -1;
        public int QuietNightDay { get; set; }
        public List<InfectedCellDto> Cells { get; set; }
        public List<InfectedGroupDto> Groups { get; set; }
    }

    public sealed partial class WorldDto
    {
        /// <summary>The infected as numbers. Absent in older saves: the bodies in them then come out of the squares they stand in.</summary>
        public PopulationDto Population { get; set; }
    }

    public sealed partial class ZombieDto
    {
        public float? Lag { get; set; }
        public float? Stall { get; set; }
        public float? GoalDistance { get; set; }
        public long? Breaches { get; set; }
        public double? MoansAt { get; set; }
        public int? Group { get; set; }

        /// <summary>Where its group is going (x, y, z), when it belongs to one.</summary>
        public float[] March { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void PopulationToDto(WorldState w, WorldDto dto)
        {
            PopulationState p = w.Population;
            // Nothing has happened yet (a game that has not ticked): the next session starts as this one would.
            if (!p.Adopted) return;
            var to = new PopulationDto
            {
                RngState = p.Rng.State, NextGroupId = p.NextGroupId, DriftedHours = p.DriftedHours, MovedAt = p.MovedAt, NextHordeAt = p.NextHordeAt,
                DrawnUntil = p.DrawnUntil, DrawnFrom = p.DrawnFrom, DrawnRadius = p.DrawnRadius, WarnedUntil = p.WarnedUntil, QuietNightDay = p.QuietNightDay
            };
            if (p.Cells.Count > 0)
            {
                var keys = new List<long>(p.Cells.Keys);
                keys.Sort();
                to.Cells = new List<InfectedCellDto>(keys.Count);
                foreach (long key in keys)
                {
                    InfectedLand.FromKey(key, out int x, out int z);
                    to.Cells.Add(new InfectedCellDto { X = x, Z = z, D = p.Cells[key].Change, H = p.Cells[key].SeenHour });
                }
            }
            if (p.Groups.Count > 0)
            {
                to.Groups = new List<InfectedGroupDto>(p.Groups.Count);
                foreach (InfectedGroup g in p.Groups)
                    to.Groups.Add(new InfectedGroupDto
                    {
                        Id = g.Id, Kind = g.Kind, Position = g.Position, Goal = g.Goal, Count = g.Count, Size = g.Size, Warned = g.Warned,
                        MovesAt = g.MovesAt, EndsAt = g.EndsAt, Speed = g.Speed
                    });
            }
            dto.Population = to;
        }

        static partial void PopulationFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            PopulationDto from = dto.Population;
            if (from == null) return;
            PopulationState p = w.Population;
            p.Adopted = true;
            if (from.RngState != 0) p.Rng.State = from.RngState;
            p.DriftedHours = from.DriftedHours;
            p.MovedAt = from.MovedAt;
            p.NextHordeAt = from.NextHordeAt;
            p.DrawnUntil = from.DrawnUntil;
            p.DrawnFrom = from.DrawnFrom;
            p.DrawnRadius = from.DrawnRadius;
            p.WarnedUntil = from.WarnedUntil;
            p.QuietNightDay = from.QuietNightDay;
            if (from.Cells != null)
                foreach (InfectedCellDto c in from.Cells)
                    if (c != null && c.D != 0) p.Cells[InfectedLand.Key(c.X, c.Z)] = new InfectedCell { Change = c.D, SeenHour = c.H };
            p.NextGroupId = Math.Max(1, from.NextGroupId);
            if (from.Groups == null) return;
            foreach (InfectedGroupDto g in from.Groups)
            {
                if (g == null || g.Id <= 0) continue;
                p.Groups.Add(new InfectedGroup
                {
                    Id = g.Id, Kind = g.Kind, Position = g.Position, Goal = g.Goal, Count = Math.Max(0, g.Count), Size = g.Size, Warned = g.Warned,
                    MovesAt = g.MovesAt, EndsAt = g.EndsAt, Speed = g.Speed > 0f ? g.Speed : 1.2f
                });
                p.NextGroupId = Math.Max(p.NextGroupId, g.Id + 1);
            }
        }

        /// <summary>What an infected has under way besides its state: absent when there is nothing to say.</summary>
        private static void PopulationToDto(ZombieState z, ZombieDto dto)
        {
            if (z.Lag != 0f) dto.Lag = z.Lag;
            if (z.StallTime != 0f) dto.Stall = z.StallTime;
            if (z.LastGoalDistance != -1f) dto.GoalDistance = z.LastGoalDistance;
            if (z.BreachTarget.IsValid) dto.Breaches = z.BreachTarget.Value;
            if (z.MoansAt != 0) dto.MoansAt = z.MoansAt;
            if (z.Group == 0) return;
            dto.Group = z.Group;
            dto.March = new[] { z.March.X, z.March.Y, z.March.Z };
        }

        private static void PopulationFromDto(ZombieDto dto, ZombieState z, bool oldSave)
        {
            z.Lag = dto.Lag ?? (oldSave ? ZombieSystem.FirstLag(z.Id) : 0f);
            z.StallTime = dto.Stall ?? 0f;
            z.LastGoalDistance = dto.GoalDistance ?? -1f;
            z.BreachTarget = dto.Breaches.HasValue ? new EntityId(dto.Breaches.Value) : EntityId.None;
            z.MoansAt = dto.MoansAt ?? 0;
            z.Group = dto.Group ?? 0;
            z.March = dto.March != null && dto.March.Length == 3 ? new Vec3(dto.March[0], dto.March[1], dto.March[2]) : Vec3.Zero;
        }
    }
}
