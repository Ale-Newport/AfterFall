using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>What happens in the city by itself, in a save: the event going on, the fires, and what has been decided.</summary>
    public sealed class CityEventsDto
    {
        public CityEvent Active { get; set; }
        public List<CityFire> Fires { get; set; }
        public long Window { get; set; } = -1;
        public bool SweepTold { get; set; }
        public bool SweepDone { get; set; }
        public double LastBlast { get; set; } = -1000;
    }

    public sealed partial class WorldDto
    {
        /// <summary>Null in games without an outbreak, and in every save from before the city had events.</summary>
        public CityEventsDto CityEvents { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void CityEventsToDto(WorldState w, WorldDto dto)
        {
            EvacuationToDto(w, dto);
            CityEventsState from = w.CityEvents;
            if (!from.Marked) return;
            dto.CityEvents = new CityEventsDto
            {
                Active = Copy(from.Active), Window = from.Window, SweepTold = from.SweepTold, SweepDone = from.SweepDone, LastBlast = from.LastBlast
            };
            if (from.Fires.Count == 0) return;
            dto.CityEvents.Fires = new List<CityFire>();
            foreach (CityFire f in from.Fires) dto.CityEvents.Fires.Add(Copy(f));
        }

        static partial void CityEventsFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            EvacuationFromDto(dto, w);
            CityEventsDto from = dto.CityEvents;
            if (from == null) return;
            CityEventsState to = w.CityEvents;
            CityEvent e = from.Active;
            if (e != null && Enum.IsDefined(typeof(CityEventKind), e.Kind) && Sound(e.At) && !double.IsNaN(e.Until) && Drivable(e)) to.Active = Copy(e);
            foreach (CityFire f in from.Fires ?? new List<CityFire>())
                if (f != null && Sound(f.At) && Sound(f.Size) && to.Fires.Count < CityEventRules.MostFires) to.Fires.Add(Copy(f));
            to.Window = from.Window;
            to.SweepTold = from.SweepTold;
            to.SweepDone = from.SweepDone;
            to.LastBlast = from.LastBlast;
        }

        private static bool Drivable(CityEvent e)
        {
            if (e.Kind != CityEventKind.Sirens) return true;
            if (e.Road == null || e.Cars == null) return false;
            foreach (Vec3 p in e.Road)
                if (!Sound(p)) return false;
            return true;
        }

        private static CityEvent Copy(CityEvent e) => e == null ? null : new CityEvent
        {
            Kind = e.Kind, At = e.At, Height = e.Height, Start = e.Start, Until = e.Until, Next = e.Next, Left = e.Left, Salt = e.Salt,
            Road = e.Road == null ? null : new List<Vec3>(e.Road), Cars = e.Cars == null ? null : new List<double>(e.Cars)
        };

        private static CityFire Copy(CityFire f) => new CityFire { At = f.At, Yaw = f.Yaw, Size = f.Size, Start = f.Start, Until = f.Until };
    }
}
