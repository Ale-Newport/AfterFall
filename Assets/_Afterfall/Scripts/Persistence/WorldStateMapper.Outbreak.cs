using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Content;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Persistence
{
    /// <summary>The fall of the coast in a save: only what the seed and the clock cannot give back.</summary>
    public sealed class OutbreakDto
    {
        public double StartedAt { get; set; }

        /// <summary>Stage last announced and last known to the survivor, by place id (0 calm to 4 fallen), in order of id.</summary>
        public SortedDictionary<string, int> Announced { get; set; }
        public SortedDictionary<string, int> Known { get; set; }
        public bool Incident { get; set; }

        /// <summary>By crossing, one bit each: the walker the infected took, and the walker who is at home.</summary>
        public string Taken { get; set; }
        public string Home { get; set; }

        /// <summary>By slot, one bit each: the cars that are off the road.</summary>
        public string Off { get; set; }
        public bool Settled { get; set; }
        public int Round { get; set; }

        public List<StreetPersonDto> People { get; set; }
        public SortedDictionary<string, DriverDto> Drivers { get; set; }

        /// <summary>Named people who are afraid, by id: until when; those of them behind a door; and those lying dead: when they get up.</summary>
        public SortedDictionary<long, double> Scared { get; set; }
        public List<long> Hidden { get; set; }
        public SortedDictionary<long, double> Lying { get; set; }

        /// <summary>Named people who keep to a doorway (ids), and those who left, died or turned (keys).</summary>
        public List<long> Inside { get; set; }
        public List<string> Gone { get; set; }

        /// <summary>Those of them who turned, and where.</summary>
        public SortedDictionary<string, Vec3> Restless { get; set; }

        /// <summary>By crossing: when its walker last stopped at the sight of a body (null: none did).</summary>
        public SortedDictionary<int, double> Looked { get; set; }

        /// <summary>The half hour of the last bulletin heard, and the log of the last ones.</summary>
        public long LastBulletin { get; set; } = -1;
        public List<HeardBulletin> Radio { get; set; }

        public double ScreamAt { get; set; } = -1000;
    }

    public sealed class StreetPersonDto
    {
        public int Key { get; set; }
        public string Look { get; set; }
        public StreetMood Mood { get; set; }
        public Vec3 At { get; set; }
        public float Yaw { get; set; }
        public float Timer { get; set; }
        public Vec3 Threat { get; set; }
        public List<Vec3> Path { get; set; }
        public bool ToDoor { get; set; }

        /// <summary>The doors they have found locked (null: none).</summary>
        public List<Vec3> Shut { get; set; }

        /// <summary>Knocked down by a car, not caught by the infected (null: no).</summary>
        public bool? Hurt { get; set; }

        /// <summary>The infected had them. Absent in saves from before it was kept: there it follows from the rest.</summary>
        public bool? Bitten { get; set; }
        public BodyFall? Fall { get; set; }
        public bool? OnFace { get; set; }
    }

    public sealed class DriverDto
    {
        public DriverMood Mood { get; set; }
        public double Until { get; set; }
        public double HornAt { get; set; }
        public float Side { get; set; }
        public float Lean { get; set; }
        public float Speed { get; set; }
    }

    public sealed partial class WorldDto
    {
        /// <summary>
        /// Null in every save from before there was an outbreak, and in games without one by day until the infected frighten
        /// somebody in a street; then, and by night when cars are off the road, it holds those people and cars and no beginning.
        /// </summary>
        public OutbreakDto Outbreak { get; set; }
    }

    public static partial class WorldStateMapper
    {
        static partial void OutbreakToDto(WorldState w, WorldDto dto)
        {
            OutbreakState o = w.Outbreak;
            // Without an outbreak the cars are off the road by night only: a save made by day needs none of it.
            bool night = o.Settled && (Array.IndexOf(o.Off, true) >= 0 || OutbreakTimeline.CarFactor(DistrictStage.Calm, w.Clock.Hours24) < 1f);
            if (!o.Started && !o.Marked && !night) return;
            dto.Outbreak = new OutbreakDto
            {
                StartedAt = o.StartedAt,
                Announced = Stages(o.Announced),
                Known = Stages(o.Known),
                Incident = o.IncidentDone,
                Taken = Bits(o.Taken),
                Home = Bits(o.Home),
                Off = Bits(o.Off),
                Settled = o.Settled,
                Round = o.Round,
                Scared = o.Scared.Count == 0 ? null : o.Scared,
                Hidden = o.Hidden.Count == 0 ? null : new List<long>(o.Hidden),
                Lying = o.Lying.Count == 0 ? null : o.Lying,
                Inside = o.Inside.Count == 0 ? null : new List<long>(o.Inside),
                Gone = o.Gone.Count == 0 ? null : new List<string>(o.Gone),
                Restless = o.Restless.Count == 0 ? null : o.Restless,
                Looked = o.Looked.Count == 0 ? null : o.Looked,
                LastBulletin = o.LastBulletin,
                Radio = o.Radio.Count == 0 ? null : new List<HeardBulletin>(o.Radio),
                ScreamAt = o.ScreamAt
            };
            if (o.People.Count > 0)
            {
                dto.Outbreak.People = new List<StreetPersonDto>();
                foreach (StreetPerson p in o.People)
                    dto.Outbreak.People.Add(new StreetPersonDto
                    {
                        Key = p.Key, Look = p.Look, Mood = p.Mood, At = p.At, Yaw = p.Yaw, Timer = p.Timer, Threat = p.Threat,
                        Path = p.Path.Count == 0 ? null : new List<Vec3>(p.Path), ToDoor = p.ToDoor, Shut = p.Shut.Count == 0 ? null : new List<Vec3>(p.Shut), Hurt = p.Hurt ? true : (bool?)null, Bitten = p.Bitten ? true : (bool?)null,
                        Fall = p.Fall != BodyFall.Toppled ? p.Fall : (BodyFall?)null, OnFace = p.OnFace ? true : (bool?)null
                    });
            }
            if (o.Drivers.Count > 0)
            {
                dto.Outbreak.Drivers = new SortedDictionary<string, DriverDto>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, DriverNerve> kv in o.Drivers)
                    dto.Outbreak.Drivers[kv.Key] = new DriverDto
                    {
                        Mood = kv.Value.Mood, Until = kv.Value.Until, HornAt = kv.Value.HornAt, Side = kv.Value.Side, Lean = kv.Value.Lean, Speed = kv.Value.Speed
                    };
            }
        }

        private static string Bits(bool[] bits) => Array.IndexOf(bits, true) < 0 ? null : PackBits(bits);

        private static bool[] Bits(string text, bool[] none)
        {
            if (string.IsNullOrEmpty(text)) return none;
            // Six bits to the letter; the streets cut it to the crossings there are.
            var bits = new bool[text.Length * 6];
            UnpackBits(text, bits);
            return bits;
        }

        private static bool Sound(Vec3 p) => !(float.IsNaN(p.X + p.Y + p.Z) || float.IsInfinity(p.X + p.Y + p.Z));

        static partial void OutbreakFromDto(WorldDto dto, WorldState w, ContentDatabase content, List<string> warnings)
        {
            OutbreakDto from = dto.Outbreak;
            if (from == null) return;
            OutbreakState o = w.Outbreak;
            // Without an outbreak only the people of the streets are in it.
            if (w.Settings.Outbreak != OutbreakMode.Off)
            {
                if (double.IsNaN(from.StartedAt) || double.IsInfinity(from.StartedAt))
                {
                    warnings?.Add("The outbreak had no beginning; it starts over from now.");
                    return;
                }
                o.Begin(from.StartedAt);
            }
            Stages(from.Announced, o.Announced);
            Stages(from.Known, o.Known);
            o.IncidentDone = from.Incident;
            o.Taken = Bits(from.Taken, o.Taken);
            o.Home = Bits(from.Home, o.Home);
            o.Off = Bits(from.Off, o.Off);
            o.Settled = from.Settled;
            o.Round = from.Round & 7;
            o.ScreamAt = from.ScreamAt;
            if (from.Scared != null)
                foreach (KeyValuePair<long, double> kv in from.Scared) o.Scared[kv.Key] = kv.Value;
            foreach (long id in from.Hidden ?? new List<long>()) o.Hidden.Add(id);
            if (from.Lying != null)
                foreach (KeyValuePair<long, double> kv in from.Lying) o.Lying[kv.Key] = kv.Value;
            foreach (long id in from.Inside ?? new List<long>()) o.Inside.Add(id);
            foreach (string key in from.Gone ?? new List<string>())
                if (key != null) o.Gone.Add(key);
            if (from.Restless != null)
                foreach (KeyValuePair<string, Vec3> kv in from.Restless)
                    if (Sound(kv.Value)) o.Restless[kv.Key] = kv.Value;
            if (from.Looked != null)
                foreach (KeyValuePair<int, double> kv in from.Looked)
                    if (!double.IsNaN(kv.Value) && !double.IsInfinity(kv.Value)) o.Looked[kv.Key] = kv.Value;
            o.LastBulletin = from.LastBulletin;
            foreach (HeardBulletin b in from.Radio ?? new List<HeardBulletin>())
                if (b?.Text != null && o.Radio.Count < OutbreakState.LogSize) o.Radio.Add(b);
            if (from.People != null)
            {
                var seen = new HashSet<int>();
                foreach (StreetPersonDto p in from.People)
                {
                    if (p == null || p.Key < 0 || !Sound(p.At) || !Sound(p.Threat) || !seen.Add(p.Key)) continue;
                    var person = new StreetPerson
                    {
                        Key = p.Key, Look = p.Look ?? "", Mood = p.Mood, At = p.At, Yaw = p.Yaw, Timer = Math.Min(p.Timer, 180f), Threat = p.Threat, ToDoor = p.ToDoor, Hurt = p.Hurt == true,
                        // Whom a car only knocked down is hurt; whom it killed is dead.
                        Bitten = p.Bitten ?? (p.Hurt != true && (p.Mood == StreetMood.Down || p.Mood == StreetMood.Rising)),
                        Fall = p.Fall ?? BodyFall.Toppled, OnFace = p.OnFace == true
                    };
                    if (p.Path != null)
                        foreach (Vec3 step in p.Path)
                            if (Sound(step)) person.Path.Add(step);
                    if (p.Shut != null)
                        foreach (Vec3 door in p.Shut)
                            if (Sound(door)) person.Shut.Add(door);
                    o.People.Add(person);
                }
            }
            if (from.Drivers != null)
                foreach (KeyValuePair<string, DriverDto> kv in from.Drivers)
                    if (kv.Value != null)
                        o.Drivers[kv.Key] = new DriverNerve
                        {
                            Mood = kv.Value.Mood, Until = kv.Value.Until, HornAt = kv.Value.HornAt, Speed = kv.Value.Speed, Lean = kv.Value.Lean,
                            Side = Math.Max(-3f, Math.Min(3f, kv.Value.Side))
                        };
        }

        private static SortedDictionary<string, int> Stages(SortedDictionary<string, DistrictStage> from)
        {
            if (from.Count == 0) return null;
            var to = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, DistrictStage> kv in from) to[kv.Key] = (int)kv.Value;
            return to;
        }

        private static void Stages(SortedDictionary<string, int> from, SortedDictionary<string, DistrictStage> to)
        {
            if (from == null) return;
            foreach (KeyValuePair<string, int> kv in from)
                if (kv.Key.Length > 0 && kv.Value >= 0 && kv.Value <= (int)DistrictStage.Fallen) to[kv.Key] = (DistrictStage)kv.Value;
        }
    }
}
