using System;
using System.Collections.Generic;
using System.Globalization;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>
    /// When each district of Kessel Coast falls. Everything follows from the seed, the pace and the moment the
    /// outbreak began, so nothing here is saved, a jump of the clock gives the same answer as waiting, and any
    /// system may ask about any place at any time without loading it.
    /// </summary>
    public sealed partial class OutbreakTimeline
    {
        /// <summary>Hours (at normal pace) before and after a district's fall where its stages change.</summary>
        public const double UneasyLead = 14, EvacuationLead = 6, FallingHours = 8;

        /// <summary>Weeks Later starts this far along the same timeline.</summary>
        public const double WeeksLaterHours = 21 * 24;

        /// <summary>A place that holds out grows uneasy at this hour and never goes further.</summary>
        public const double HoldOutUneasy = 60;

        /// <summary>Lines stop this long before the first of their two ends falls.</summary>
        public const double LineLead = 2;

        /// <summary>The mains outlast a district by this many hours (at normal pace): nobody is left to mend what breaks.</summary>
        public const double MainsLeast = 8, MainsMost = 30;

        /// <summary>How often the mains fail while a district falls, and how long the lamps flicker as they go.</summary>
        private const int PowerCuts = 7;
        private const double Flicker = .02;

        /// <summary>One named district and the hour it falls.</summary>
        public sealed partial class Place
        {
            public string Id { get; internal set; }
            public string Name { get; internal set; }
            public Vec3 Center { get; internal set; }
            public int Index { get; internal set; }

            /// <summary>Hours after the outbreak began, at normal pace; infinite for a place that holds out.</summary>
            public double FallsAt { get; internal set; }

            /// <summary>The hour its mains go off for good, counted like <see cref="FallsAt"/>; infinite for a place that holds out.</summary>
            public double DarkAt { get; internal set; }

            /// <summary>The hours between which the mains fail during the fall, in order.</summary>
            internal (double From, double To)[] Cuts;

            public bool HoldsOut => double.IsPositiveInfinity(FallsAt);
        }

        private readonly OutbreakState _state;
        private readonly SimulationClock _clock;
        private readonly GameSettings _settings;
        private readonly List<Place> _places = new List<Place>();

        public IReadOnlyList<Place> Places => _places;

        /// <summary>Only the coast with its living streets has a fall to tell.</summary>
        public static bool Supports(WorldState world) => world?.Layout?.Chunks is BasinWorld basin && basin.HasHillside;

        public OutbreakTimeline(WorldState world)
        {
            _state = world.Outbreak;
            _clock = world.Clock;
            _settings = world.Settings;
            // One hill village holds out for certain, both of them in half the worlds.
            var luck = DeterministicRandom.Derive(world.Seed, "outbreak:holdouts");
            bool cragholm = luck.Chance(.5f), both = luck.Chance(.5f);
            foreach (PoiInfo poi in world.Layout.Pois)
            {
                if (poi.Kind != "city" && poi.Kind != "village") continue;
                bool holds = (poi.Id == "cragholm" && (cragholm || both)) || (poi.Id == "hightor" && (!cragholm || both));
                var place = new Place
                {
                    Id = poi.Id, Name = poi.Name, Center = poi.Center, Index = _places.Count,
                    FallsAt = holds ? double.PositiveInfinity : FallHour(world.Seed, poi.Id)
                };
                PlanMains(world.Seed, place);
                PlanWater(world.Seed, place, world.Settings.Mains);
                _places.Add(place);
            }
        }

        // The fever spreads out from the hospital in St Anne: the city first, then the port, then the villages.
        private static double FallHour(int seed, string id)
        {
            var rng = DeterministicRandom.Derive(seed, "outbreak:" + id);
            float jitter = rng.Range(.8f, 1.2f);
            switch (id)
            {
                case "stanne": return 14 * jitter;
                case "northbridge": return 20 * jitter;
                case "crownhill": return 24 * jitter;
                case "universityrow": return 26 * jitter;
                case "southgate": return 30 * jitter;
                case "westcommon": return 32 * jitter;
                case "freightend": return 36 * jitter;
                case "kesselmouth": return 36 * jitter;
                case "orchardheights": return 40 * jitter;
                case "saltcombe": return 52 * jitter;
                case "harrowgate": return 58 * jitter;
                case "ashford": return 62 * jitter;
                case "gullhaven": return 66 * jitter;
                case "greatermillbrook": return 72 * jitter;
                case "stonebridge": return 84 * jitter;
                default: return 96 + 34 * (jitter - .8f) / .4f;
            }
        }

        // The cuts grow longer as the fall goes on: seconds at first, half an hour at the end.
        private static void PlanMains(int seed, Place place)
        {
            var rng = DeterministicRandom.Derive(seed, "outbreak:mains:" + place.Id);
            place.DarkAt = place.FallsAt + FallingHours + rng.Range((float)MainsLeast, (float)MainsMost);
            place.Cuts = new (double, double)[place.HoldsOut ? 0 : PowerCuts];
            for (int i = 0; i < place.Cuts.Length; i++)
            {
                double from = place.FallsAt + (i + rng.Range(.05f, .4f)) * FallingHours / PowerCuts;
                place.Cuts[i] = (from, from + .07 * i + rng.Range(.04f, .1f));
            }
        }

        private double Pace => _settings.OutbreakPace > 0 ? _settings.OutbreakPace : 1;

        /// <summary>The simulation time the outbreak began, and the seconds of a game hour.</summary>
        internal double Began => _state.StartedAt;
        internal double GameHour => _clock.SecondsPerGameHour;

        /// <summary>Hours of the outbreak so far, at normal pace.</summary>
        public double Hours(double now) => (now - _state.StartedAt) / _clock.SecondsPerGameHour * Pace;

        /// <summary>The simulation time at which the outbreak is <paramref name="hours"/> old (infinite stays infinite).</summary>
        public double TimeOf(double hours) => _state.StartedAt + hours / Pace * _clock.SecondsPerGameHour;

        /// <summary>The district a point belongs to: the nearest named one, however far.</summary>
        public Place PlaceAt(float x, float z)
        {
            Place best = null;
            float nearest = float.MaxValue;
            foreach (Place p in _places)
            {
                float dx = p.Center.X - x, dz = p.Center.Z - z, d = dx * dx + dz * dz;
                if (d >= nearest) continue;
                nearest = d;
                best = p;
            }
            return best;
        }

        public Place Find(string id)
        {
            foreach (Place p in _places)
                if (p.Id == id) return p;
            return null;
        }

        public DistrictStage StageOf(Place place, double now) => StageAfter(place, Hours(now));

        public static DistrictStage StageAfter(Place place, double hours)
        {
            if (place.HoldsOut) return hours < HoldOutUneasy ? DistrictStage.Calm : DistrictStage.Uneasy;
            double t = hours - place.FallsAt;
            return t < -UneasyLead ? DistrictStage.Calm : t < -EvacuationLead ? DistrictStage.Uneasy :
                t < 0 ? DistrictStage.Evacuation : t < FallingHours ? DistrictStage.Falling : DistrictStage.Fallen;
        }

        public DistrictStage StageAt(Vec3 at, double now) => StageOf(PlaceAt(at.X, at.Z), now);

        /// <summary>The hour a stage begins there (at normal pace); negative infinity for Calm, infinite when it never comes.</summary>
        public static double HourOf(Place place, DistrictStage stage)
        {
            if (stage == DistrictStage.Calm) return double.NegativeInfinity;
            if (place.HoldsOut) return stage == DistrictStage.Uneasy ? HoldOutUneasy : double.PositiveInfinity;
            switch (stage)
            {
                case DistrictStage.Uneasy: return place.FallsAt - UneasyLead;
                case DistrictStage.Evacuation: return place.FallsAt - EvacuationLead;
                case DistrictStage.Falling: return place.FallsAt;
                default: return place.FallsAt + FallingHours;
            }
        }

        /// <summary>
        /// The part of a place's infected that are out: while it is calm, when the evacuation begins, and when it falls. A
        /// city ward holds some hundreds within 300 m of its middle (<see cref="Afterfall.Domain.Threats.InfectedLand"/>), so
        /// these are a stray at most, about ten, and a few dozen.
        /// </summary>
        public const float CalmShare = .001f, EvacuationShare = .02f, FallShare = .08f;

        /// <summary>The same for a place that holds out, before and after it grows uneasy: a village holds only some dozens.</summary>
        public const float HoldOutShare = .03f, HoldOutUneasyShare = .08f;

        /// <summary>
        /// How much of a place's infected are out (0..1). It climbs with the hours instead of jumping with the stage: next to
        /// nobody while it is calm, a few dozen in a ward by its fall, all of them eight hours later.
        /// </summary>
        public float Intensity(Place place, double now)
        {
            double h = Hours(now);
            if (place.HoldsOut) return h < HoldOutUneasy ? HoldOutShare : HoldOutUneasyShare;
            double t = h - place.FallsAt;
            double Ramp(double from, double to, double a, double b) => a + (b - a) * Math.Max(0, Math.Min(1, (t - from) / (to - from)));
            if (t < -EvacuationLead) return (float)Ramp(-UneasyLead, -EvacuationLead, CalmShare, EvacuationShare);
            if (t < 0) return (float)Ramp(-EvacuationLead, 0, EvacuationShare, FallShare);
            return (float)Ramp(0, FallingHours, FallShare, 1);
        }

        /// <summary>
        /// The mains in a place, 0 to 1: on while it stands, failing again and again while it falls, and off for good some
        /// hours after it has fallen. A place that holds out keeps them.
        /// </summary>
        public float MainsAt(Place place, double now)
        {
            double h = Hours(now);
            if (h >= place.DarkAt) return 0f;
            foreach ((double from, double to) in place.Cuts)
            {
                if (h < from) break;
                // They come up once more, half as bright, before they stay out.
                if (h < to) return (int)((h - from) / Flicker) == 1 ? .4f : 0f;
            }
            return 1f;
        }

        public float MainsAt(Vec3 at, double now) => MainsAt(PlaceAt(at.X, at.Z), now);

        /// <summary>The next district to fall after <paramref name="now"/>, or null when all that will have.</summary>
        public Place NextFall(double now)
        {
            double h = Hours(now);
            Place next = null;
            foreach (Place p in _places)
                if (p.FallsAt > h && !p.HoldsOut && (next == null || p.FallsAt < next.FallsAt)) next = p;
            return next;
        }

        /// <summary>When service between two stops ends: two hours before the first of its ends falls.</summary>
        public double LineEndsAt(Vec3 from, Vec3 to) =>
            TimeOf(Math.Min(PlaceAt(from.X, from.Z).FallsAt, PlaceAt(to.X, to.Z).FallsAt) - LineLead);

        // ------------------------------------------------------------------ how full the streets are

        /// <summary>The part of a district's cars on the road at an hour of the day.</summary>
        public static float CarFactor(DistrictStage stage, double hour)
        {
            float lively = stage == DistrictStage.Falling ? .25f : stage == DistrictStage.Fallen ? 0f : stage == DistrictStage.Uneasy ? .8f : 1f;
            // Leaving goes on all night: an evacuation does not sleep.
            return stage == DistrictStage.Evacuation ? lively : lively * ByHour(hour, .35f);
        }

        /// <summary>The part of a district's people out on the pavements at an hour of the day.</summary>
        public static float WalkerFactor(DistrictStage stage, double hour)
        {
            float lively = stage == DistrictStage.Calm ? 1f : stage == DistrictStage.Uneasy ? .7f : stage == DistrictStage.Evacuation ? .55f : stage == DistrictStage.Falling ? .15f : 0f;
            return lively * ByHour(hour, .15f);
        }

        private static float ByHour(double hour, float night)
        {
            if (hour >= 7 && hour <= 21) return 1f;
            if (hour >= 23 || hour <= 5) return night;
            double t = hour > 21 ? (23 - hour) / 2 : (hour - 5) / 2;
            return (float)(night + (1 - night) * t);
        }

        /// <summary>A person's or a car's own place in the order they leave the streets, 0..1, the same in every session.</summary>
        internal static float Order(string key) => DeterministicRandom.Derive(0, key).NextFloat();

        // ------------------------------------------------------------------ dates

        /// <summary>A moment as the survivor would say it: "day 2 at 18:00", or how long ago when it was before they woke up.</summary>
        public string When(double at)
        {
            double days = _clock.StartTimeOfDay + at / _clock.DayLengthSeconds;
            if (days < 0)
            {
                int ago = Math.Max(1, _clock.Day - ((int)Math.Floor(days) + 1));
                return ago >= 14 ? $"{ago / 7} weeks ago" : ago == 1 ? "yesterday" : $"{ago} days ago";
            }
            // To the nearest five minutes: a timetable, not a stopwatch.
            double minutes = Math.Floor(days * 24 * 12 + 1e-6) * 5;
            int day = (int)(minutes / 1440) + 1, left = (int)(minutes % 1440);
            return string.Format(CultureInfo.InvariantCulture, "day {0} at {1:00}:{2:00}", day, left / 60, left % 60);
        }

        /// <summary>The time of day alone: "18:00".</summary>
        public string Hour(double at)
        {
            double days = _clock.StartTimeOfDay + at / _clock.DayLengthSeconds;
            int left = (int)(Math.Floor((days - Math.Floor(days)) * 24 * 12 + 1e-6) * 5);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", left / 60, left % 60);
        }
    }
}
