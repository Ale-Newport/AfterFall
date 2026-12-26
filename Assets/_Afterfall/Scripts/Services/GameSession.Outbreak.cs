using System;
using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // The fall of Kessel Coast: the timeline, the living streets that react to it, and the creative tools that move it.
    public sealed partial class GameSession
    {
        private OutbreakSystem _outbreak;
        private StreetHost _streetHost;
        private StreetMap _streets;

        /// <summary>When each district falls; null in a game without an outbreak.</summary>
        public OutbreakTimeline Outbreak { get; private set; }

        /// <summary>Doors and walls of the loaded streets.</summary>
        internal StreetMap Streets => _streets ??= new StreetMap(World.Layout);

        /// <summary>What the fall leaves in the streets; null in a game without an outbreak.</summary>
        public StreetDecor StreetDecor { get; private set; }

        /// <summary>Set by the presentation: whether the player can see a spot now (nothing appears or goes there). Unset, nothing is seen.</summary>
        public Func<Vec3, bool> PlaceInView { get; set; }

        /// <summary>The survivor carries a radio that is on and picks up the emergency broadcast, sits in a car with the radio on, or their own television is on nearby.</summary>
        public bool HearsBroadcast() => Player != null && !Player.Vitals.IsDead &&
            (RadioRules.Listening(Player.Inventory, Content.Items) || CarRadioPlays() || (_outbreak != null && _outbreak.SetPlaysNear(Player.Position)));

        /// <summary>
        /// Such a set is on and County Emergency still sends: what the authorities say reaches the survivor. Weeks later there
        /// is only static, or somebody else with a ham radio.
        /// </summary>
        public bool HearsNews() => HearsBroadcast() && RadioStations.OnAir(RadioStations.Emergency, RadioNow(), out _);

        partial void CreateOutbreak()
        {
            MindTheStreets();
            if (World.Settings.Outbreak != OutbreakMode.Off && OutbreakTimeline.Supports(World)) OpenOutbreak();
            else Traffic.KeepHours();
        }

        /// <summary>The people of a living city mind the infected whatever the story: with an outbreak, or in a game without one.</summary>
        private void MindTheStreets()
        {
            if (Traffic.Districts.Count == 0) return;
            _streetHost = new StreetHost(this);
            Traffic.MindInfected(World.Outbreak, Streets, Zombies.Noise, _streetHost);
            Zombies.Crowd = Traffic;
            Zombies.Strangers = Colony.InTheOpen;
            Colony.Streets = Traffic;
            Scheduler.Register(new StreetPanicSystem(Traffic, _streetHost), 4);
        }

        private void OpenOutbreak()
        {
            bool fresh = !World.Outbreak.Started;
            double hour = World.Clock.SecondsPerGameHour;
            float pace = World.Settings.OutbreakPace > 0f ? World.Settings.OutbreakPace : 1f;
            if (fresh)
            {
                World.Outbreak.Begin(World.Settings.Outbreak == OutbreakMode.WeeksLater ? Now - OutbreakTimeline.WeeksLaterHours / pace * hour : Now);
                World.Outbreak.Settled = false;
            }
            Outbreak = new OutbreakTimeline(World);
            _outbreak = new OutbreakSystem(this, _streetHost ?? new StreetHost(this));
            _outbreak.Settle();
            // Where the survivor wakes up is no news to them.
            OutbreakTimeline.Place here = fresh ? _outbreak.Here() : null;
            if (here != null) World.Outbreak.Known[here.Id] = Outbreak.StageOf(here, Now);
            Scheduler.Register(_outbreak, 1);
            Traffic.BeginOutbreak(Outbreak);
            StreetDecor = new StreetDecor(World, Outbreak, Traffic.Districts);
            Colony.Outbreak = Outbreak;
        }

        /// <summary>
        /// When the last service between two stops leaves (or left): the last round departure before the line stops. Infinite
        /// while there is no end in sight.
        /// </summary>
        public double LastDeparture(TransitStop from, TransitStop to)
        {
            double end = Outbreak?.LineEndsAt(from.Position, to.Position) ?? double.PositiveInfinity;
            if (double.IsInfinity(end)) return end;
            double minute = World.Clock.SecondsPerGameHour / 60, midnight = World.Clock.StartTimeOfDay * 1440;
            return (Math.Floor((midnight + end / minute) / from.Interval + 1e-6) * from.Interval - midnight) * minute;
        }

        private OpResult CheckService(TransitStop from, TransitStop to, double wait)
        {
            if (Outbreak == null) return OpResult.Success();
            double last = LastDeparture(from, to);
            if (Now + wait * World.Clock.SecondsPerGameHour / 60 <= last + .5) return OpResult.Success();
            string service = from.Mode == "Rail" ? "train" : from.Mode == "Ferry" ? "ferry" : from.Mode == "Air" ? "flight" : "bus";
            string when = Outbreak.When(last);
            return OpResult.Fail("ended", $"The last {service} left {(when.StartsWith("day", StringComparison.Ordinal) ? "on " : "")}{when}.");
        }

        partial void OutbreakIntensity(Vec3 at, ref float intensity)
        {
            if (Outbreak != null) intensity = Outbreak.Intensity(Outbreak.PlaceAt(at.X, at.Z), Now);
        }

        /// <summary>The mains at a place now, 0 to 1, as the fall has left them: always 1 in a game without an outbreak.</summary>
        public float MainsAt(Vec3 at) => Outbreak?.MainsAt(at, Now) ?? 1f;

        /// <summary>
        /// Begins the outbreak in a game that has none (an old save of Kessel Coast, or one started without it). The choice
        /// is made once: it can be moved along afterwards, not taken back.
        /// </summary>
        public OpResult StartOutbreak(OutbreakMode mode, float pace = 1f)
        {
            if (mode == OutbreakMode.Off) return OpResult.Fail("off", "Choose First Days or Weeks Later.");
            if (!OutbreakTimeline.Supports(World)) return OpResult.Fail("world", "Only Kessel Coast has an outbreak.");
            if (Outbreak != null) return OpResult.Fail("running", "The outbreak has already begun.");
            World.Settings.Outbreak = mode;
            World.Settings.OutbreakPace = Math.Max(.25f, Math.Min(4f, pace));
            OpenOutbreak();
            CreateMains();
            CreateCityEvents();
            Journal.Refill();
            return OpResult.Success(mode == OutbreakMode.WeeksLater ? "Three weeks of the outbreak have passed." : "The outbreak has begun.");
        }

        /// <summary>Moves the whole timeline so that <paramref name="hours"/> of the outbreak have passed.</summary>
        internal void SetOutbreakHours(double hours)
        {
            float pace = World.Settings.OutbreakPace > 0f ? World.Settings.OutbreakPace : 1f;
            World.Outbreak.Begin(Now - hours / pace * World.Clock.SecondsPerGameHour);
            // The streets jump with it.
            World.Outbreak.Settled = false;
            _outbreak.Announce();
        }
    }
}
