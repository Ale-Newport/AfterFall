using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>Something that happens in the city without the survivor's doing.</summary>
    public enum CityEventKind
    {
        /// <summary>A few bursts of shots some streets away.</summary>
        Gunfire,

        /// <summary>One scream, close enough to go and look.</summary>
        Scream,

        /// <summary>A church bell rings for a minute.</summary>
        Bell,

        /// <summary>Two emergency vehicles on their way through the district.</summary>
        Sirens,

        /// <summary>A house catches fire (<see cref="CityFire"/>).</summary>
        Fire,

        /// <summary>A transformer goes up as the power fails.</summary>
        Transformer,

        /// <summary>A helicopter circles over the streets for some minutes.</summary>
        Helicopter
    }

    /// <summary>What is happening now. There is never more than one.</summary>
    public sealed class CityEvent
    {
        public CityEventKind Kind { get; set; }

        /// <summary>Where it is: the shots, the bell, the middle of the helicopter's circles, or where the sirens come from.</summary>
        public Vec3 At { get; set; }

        /// <summary>The helicopter's height above the sea (m).</summary>
        public float Height { get; set; }

        public double Start { get; set; }

        /// <summary>When it is over at the latest.</summary>
        public double Until { get; set; }

        /// <summary>When it is heard next, and how often it still will be (shots).</summary>
        public double Next { get; set; }
        public int Left { get; set; }

        /// <summary>Tells one event of a kind from the next: how it flies, how the shots fall.</summary>
        public int Salt { get; set; }

        /// <summary>Sirens: the middle of the roads they take, and how far each vehicle is (seconds along its lane).</summary>
        public List<Vec3> Road { get; set; }
        public List<double> Cars { get; set; }
    }

    /// <summary>A house on fire. It burns for hours, whatever else happens.</summary>
    public sealed class CityFire
    {
        /// <summary>The building: the middle of its ground floor, how it is turned, and its size.</summary>
        public Vec3 At { get; set; }
        public float Yaw { get; set; }
        public Vec3 Size { get; set; }
        public double Start { get; set; }
        public double Until { get; set; }
    }

    /// <summary>What a save keeps of the events: the seed gives back the rest.</summary>
    public sealed class CityEventsState
    {
        public CityEvent Active { get; set; }
        public List<CityFire> Fires { get; } = new List<CityFire>();

        /// <summary>The last stretch of <see cref="CityEventRules.WindowHours"/> whose event was decided.</summary>
        public long Window { get; set; } = -1;

        /// <summary>The army's one search: announced on the radio, and over (or missed).</summary>
        public bool SweepTold { get; set; }
        public bool SweepDone { get; set; }

        /// <summary>Game hour of the last transformer.</summary>
        public double LastBlast { get; set; } = -1000;

        /// <summary>Whether there is anything to save.</summary>
        public bool Marked => Active != null || Fires.Count > 0 || Window >= 0 || SweepTold || SweepDone || LastBlast >= 0;
    }

    /// <summary>Something begins in the city, or is heard once more (a burst of shots, a stroke of the bell).</summary>
    public sealed class CityEventHeard : IGameEvent
    {
        public CityEventHeard(CityEventKind kind, Vec3 at, bool first)
        {
            Kind = kind;
            At = at;
            First = first;
        }

        public CityEventKind Kind { get; }
        public Vec3 At { get; }
        public bool First { get; }
        public override string ToString() => $"CityEventHeard {Kind} at {At}{(First ? " (first)" : "")}";
    }

    /// <summary>
    /// What happens when, and how loud it is. The day is cut into stretches of three hours; the seed decides for each whether
    /// something happens in it, at what moment, and in which order the kinds are tried. The stage of the district the survivor
    /// is in weighs the kinds.
    /// </summary>
    public static class CityEventRules
    {
        public const double WindowHours = 3;

        /// <summary>Nothing happens in the first twenty minutes of play.</summary>
        public const double QuietSeconds = 1200;

        /// <summary>The helicopter comes once, on the second to fourth day, and the radio says so this many hours before.</summary>
        public const double SweepFrom = 30, SweepTo = 78, SweepWarning = 2;

        public const double FireHours = 6;
        public const int MostFires = 3;

        /// <summary>Not every failure of the power takes a transformer with it, and never two within these hours.</summary>
        public const float BlastChance = .6f;
        public const double BlastPause = 3;

        /// <summary>What the infected and the people hear, as sources on the noise board.</summary>
        public const string ShotsSource = "distant shots", BellSource = "bell", SirenSource = "siren", FireSource = "fire", BlastSource = "transformer", RotorSource = "helicopter";

        /// <summary>
        /// What passes with its siren on: the police with an ambulance behind, an ambulance with the police behind, or two
        /// police cars. It follows from the event's own number, so a loaded game shows the same ones.
        /// </summary>
        public static string SirenKind(int salt, int place) =>
            salt % 3 == 2 || salt % 3 == place % 2 ? FleetRules.Police : FleetRules.Ambulance;

        /// <summary>How far each is heard by the infected (m).</summary>
        public static float Reach(CityEventKind kind)
        {
            switch (kind)
            {
                case CityEventKind.Gunfire:
                case CityEventKind.Bell: return 90f;
                case CityEventKind.Scream: return 45f;
                case CityEventKind.Sirens:
                case CityEventKind.Fire: return 60f;
                case CityEventKind.Transformer: return 80f;
                default: return 120f;
            }
        }

        /// <summary>Whether something happens in a stretch, and how far into it (0 to 1).</summary>
        public static bool Happens(int seed, long window, CityEventRate rate, DistrictStage stage, out double moment)
        {
            var rng = DeterministicRandom.Derive(seed, "cityevent:" + window);
            float roll = rng.NextFloat();
            moment = .1 + .75 * rng.NextFloat();
            float chance = rate == CityEventRate.Off ? 0f : rate == CityEventRate.Rare ? .2f : .55f;
            // An ordinary morning has little to tell.
            return roll < (stage == DistrictStage.Calm ? chance * .5f : chance);
        }

        // Shots, scream, bell, sirens, fire; by stage.
        private static readonly float[][] Weights =
        {
            new[] { 0f, 0f, .5f, .5f, 0f },
            new[] { .15f, .1f, .1f, .4f, .25f },
            new[] { .25f, .1f, .1f, .4f, .15f },
            new[] { .3f, .25f, .1f, .1f, .25f },
            new[] { .4f, .1f, .2f, 0f, .3f }
        };

        /// <summary>The kinds that fit a stage, in the order this stretch tries them: not every place has a church or a road.</summary>
        public static List<CityEventKind> Order(int seed, long window, DistrictStage stage)
        {
            var rng = DeterministicRandom.Derive(seed, "cityevent:kind:" + window);
            float[] weights = (float[])Weights[(int)stage].Clone();
            var order = new List<CityEventKind>();
            while (true)
            {
                float sum = 0f;
                foreach (float w in weights) sum += w;
                if (sum <= 0f) return order;
                float at = rng.NextFloat() * sum;
                int pick = -1;
                for (int i = 0; i < weights.Length; i++)
                {
                    if (weights[i] <= 0f) continue;
                    pick = i;
                    at -= weights[i];
                    if (at < 0f) break;
                }
                order.Add((CityEventKind)pick);
                weights[pick] = 0f;
            }
        }

        /// <summary>The hour of the outbreak (at normal pace) at which the helicopter comes. Weeks later, it is still searching.</summary>
        public static double SweepHour(int seed, bool weeksLater) =>
            DeterministicRandom.Derive(seed, "cityevent:sweep").Range((float)SweepFrom, (float)SweepTo) + (weeksLater ? OutbreakTimeline.WeeksLaterHours : 0);

        // ------------------------------------------------------------------ the helicopter

        public const float Circle = 130f, Clearance = 62f;
        private const double Coming = 36;

        /// <summary>
        /// How far the middle of its circles moves from where they began at the most (m). Any further and the infected would
        /// take it for another noise (<see cref="Afterfall.Domain.Threats.InfectedPopulation"/>) and come out all over again.
        /// </summary>
        public const float MostDrift = 40f;

        private const float Sway = 14f;

        /// <summary>
        /// The ground under the middle of the helicopter's circles. It drifts a few houses either way: whatever follows the
        /// noise gathers here.
        /// </summary>
        public static Vec3 Beneath(CityEvent e, double now)
        {
            double t = Math.Max(0, now - e.Start), turn = e.Salt % 360 * Math.PI / 180;
            return e.At + new Vec3((float)(Math.Sin(t * .021 + turn) - Math.Sin(turn)) * Sway, 0f, (float)(Math.Sin(t * .017 + turn * 2) - Math.Sin(turn * 2)) * Sway);
        }

        /// <summary>Where the helicopter is: in from far off, round and round, and away again.</summary>
        public static Vec3 Fly(CityEvent e, double now)
        {
            double t = Math.Max(0, now - e.Start), turn = e.Salt % 360 * Math.PI / 180, round = turn + t * .17;
            Vec3 at = Beneath(e, now) + new Vec3((float)Math.Sin(round) * Circle, 0f, (float)Math.Cos(round) * Circle);
            double coming = Math.Max(0, 1 - t / Coming), going = Math.Max(0, 1 - (e.Until - now) / Coming);
            // Both ways along the circle where it joins it, so it never turns on the spot.
            double far = coming * coming + going * going, away = coming > 0 ? turn - Math.PI / 2 : turn + (e.Until - e.Start - Coming) * .17 + Math.PI / 2;
            at += new Vec3((float)(Math.Sin(away) * far * 900), 0f, (float)(Math.Cos(away) * far * 900));
            at.Y = e.Height + (float)(Math.Sin(t * .4) * 1.5 + far * 60);
            return at;
        }
    }
}

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        /// <summary>What happens in the city by itself (see <see cref="Afterfall.Domain.Outbreak.CityEventRules"/>).</summary>
        public Afterfall.Domain.Outbreak.CityEventsState CityEvents { get; } = new Afterfall.Domain.Outbreak.CityEventsState();
    }
}
