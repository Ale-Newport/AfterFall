using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>A changed window; everything that is as it was is left out.</summary>
    public sealed class WindowDto
    {
        public bool? Broken { get; set; }
        public bool? Cleared { get; set; }
        public bool? Open { get; set; }
        public bool? Drawn { get; set; }
        public bool? Latch { get; set; }
        public float? Glass { get; set; }
        public float? Planks { get; set; }

        /// <summary>True for one that is as the fall left it.</summary>
        public bool? Found { get; set; }
    }

    public sealed class SafehouseDto
    {
        public string Plan { get; set; } = "";
        public string Name { get; set; } = "";
        public Vec3 Position { get; set; }

        /// <summary>One household of a pair or a row; null for a whole building.</summary>
        public string Household { get; set; }

        public double? SeenAt { get; set; }

        /// <summary>Street doors: how many, boarded up, locked, open; ground floor windows: how many, boarded up, broken, open, drawn.</summary>
        public int[] Seen { get; set; }
    }

    /// <summary>The window an infected breaks down or climbs through.</summary>
    public sealed class AtWindowDto
    {
        public string Window { get; set; } = "";
        public float? Climb { get; set; }
        public Vec3? From { get; set; }
        public Vec3? Over { get; set; }
        public Vec3? To { get; set; }
    }

    public sealed partial class ZombieDto
    {
        /// <summary>Null for one that is at no window.</summary>
        public AtWindowDto AtWindow { get; set; }
    }

    public sealed partial class WorldDto
    {
        /// <summary>Changed windows by key; null when there are none, and in saves from before them.</summary>
        public SortedDictionary<string, WindowDto> Windows { get; set; }

        /// <summary>The buildings whose fronts stand as they are, in order; null when there are none, and in saves from before them.</summary>
        public List<string> StandingFronts { get; set; }

        public int? WindowRolls { get; set; }
        public SafehouseDto Safehouse { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void WindowsToDto(WorldState w, WorldDto dto)
        {
            if (w.Windows.Count > 0)
            {
                dto.Windows = new SortedDictionary<string, WindowDto>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, WindowState> kv in w.Windows)
                {
                    WindowState s = kv.Value;
                    dto.Windows[kv.Key] = new WindowDto
                    {
                        Broken = True(s.Broken), Cleared = True(s.Cleared), Open = True(s.Open), Drawn = True(s.Drawn), Latch = s.Latch,
                        Glass = s.GlassHealth < WindowRules.GlassHealth ? s.GlassHealth : (float?)null, Planks = s.PlankHealth > 0f ? s.PlankHealth : (float?)null, Found = True(s.Found)
                    };
                }
            }
            if (w.StandingFronts.Count > 0)
            {
                dto.StandingFronts = new List<string>(w.StandingFronts);
                dto.StandingFronts.Sort(StringComparer.Ordinal);
            }
            if (w.WindowRolls != 0) dto.WindowRolls = w.WindowRolls;
            if (w.Safehouse == null) return;
            HomeReading r = w.Safehouse.Reading;
            dto.Safehouse = new SafehouseDto
            {
                Plan = w.Safehouse.Plan, Name = w.Safehouse.Name, Position = w.Safehouse.Position, Household = w.Safehouse.Household.Length > 0 ? w.Safehouse.Household : null,
                SeenAt = w.Safehouse.SeenAt, Seen = new[] { r.Doors, r.DoorsBoarded, r.DoorsLocked, r.DoorsOpen, r.Windows, r.Boarded, r.Broken, r.Open, r.Drawn }
            };
        }

        static partial void WindowsFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            if (dto.Windows != null)
                foreach (KeyValuePair<string, WindowDto> kv in dto.Windows)
                {
                    WindowDto s = kv.Value;
                    if (s == null || !PlanWindows.TryKey(kv.Key, out _, out _)) continue;
                    w.Windows[kv.Key] = new WindowState
                    {
                        Broken = s.Broken == true, Cleared = s.Cleared == true, Open = s.Open == true, Drawn = s.Drawn == true, Latch = s.Latch,
                        GlassHealth = s.Glass ?? WindowRules.GlassHealth, PlankHealth = s.Planks ?? 0f, Found = s.Found == true
                    };
                }
            if (dto.StandingFronts != null)
                foreach (string plan in dto.StandingFronts)
                    if (!string.IsNullOrEmpty(plan)) w.StandingFronts.Add(plan);
            w.WindowRolls = dto.WindowRolls ?? 0;
            if (dto.Safehouse == null) return;
            w.Safehouse = new Safehouse
            {
                Plan = dto.Safehouse.Plan ?? "", Name = SavedNames.Now(dto.Safehouse.Name) ?? "", Position = dto.Safehouse.Position, Household = dto.Safehouse.Household ?? "", SeenAt = dto.Safehouse.SeenAt ?? 0.0
            };
            int[] n = dto.Safehouse.Seen;
            if (n != null && n.Length == 9)
                w.Safehouse.Reading = new HomeReading { Doors = n[0], DoorsBoarded = n[1], DoorsLocked = n[2], DoorsOpen = n[3], Windows = n[4], Boarded = n[5], Broken = n[6], Open = n[7], Drawn = n[8] };
        }

        private static AtWindowDto AtWindowToDto(ZombieState z)
        {
            if (string.IsNullOrEmpty(z.AtWindow)) return null;
            bool climbs = z.Climb > 0f;
            return new AtWindowDto
            {
                Window = z.AtWindow, Climb = climbs ? z.Climb : (float?)null,
                From = climbs ? z.ClimbFrom : (Vec3?)null, Over = climbs ? z.ClimbOver : (Vec3?)null, To = climbs ? z.ClimbTo : (Vec3?)null
            };
        }

        private static void AtWindowFromDto(AtWindowDto dto, ZombieState z)
        {
            if (dto == null) return;
            z.AtWindow = dto.Window ?? "";
            z.Climb = dto.Climb ?? 0f;
            z.ClimbFrom = dto.From ?? Vec3.Zero;
            z.ClimbOver = dto.Over ?? Vec3.Zero;
            z.ClimbTo = dto.To ?? Vec3.Zero;
        }

        private static bool? True(bool value) => value ? true : (bool?)null;
    }
}
