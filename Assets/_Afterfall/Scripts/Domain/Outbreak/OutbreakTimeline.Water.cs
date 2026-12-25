using System;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    // The taps outlast the lamps: tanks and towers empty in a day or three once the pumps stand still.
    public sealed partial class OutbreakTimeline
    {
        /// <summary>The taps of a district run this many hours (at normal pace) after its power has gone for good.</summary>
        public const double WaterLeast = 24, WaterMost = 72;

        /// <summary>How much later both fail when the player chose <see cref="MainsEnd.WeeksLater"/>.</summary>
        public const double MainsDelay = 14 * 24;

        public sealed partial class Place
        {
            /// <summary>The hour its taps run dry, counted like <see cref="FallsAt"/>; infinite for a place that holds out.</summary>
            public double DryAt { get; internal set; }
        }

        private static void PlanWater(int seed, Place place, MainsEnd end)
        {
            place.DryAt = place.DarkAt + DeterministicRandom.Derive(seed, "outbreak:water:" + place.Id).Range((float)WaterLeast, (float)WaterMost);
            if (place.HoldsOut) return;
            switch (end)
            {
                case MainsEnd.FromTheStart: place.DarkAt = place.DryAt = double.NegativeInfinity; break;
                case MainsEnd.Never: place.DarkAt = place.DryAt = double.PositiveInfinity; break;
                case MainsEnd.WeeksLater:
                    place.DarkAt += MainsDelay;
                    place.DryAt += MainsDelay;
                    break;
            }
        }

        /// <summary>Whether water comes out of the taps there. It keeps running through a power cut.</summary>
        public bool WaterRuns(Place place, double now) => Hours(now) < place.DryAt;

        public bool WaterRuns(Vec3 at, double now) => WaterRuns(PlaceAt(at.X, at.Z), now);

        /// <summary>The hour of the last and longest power cut of a place, before the one that never ends; infinite where nothing falls.</summary>
        public double LastCut(Place place) => place.Cuts.Length > 0 ? place.Cuts[place.Cuts.Length - 1].From : double.PositiveInfinity;

        /// <summary>The game hours for which a place had power between two simulation times.</summary>
        public double PoweredHours(Place place, double from, double to)
        {
            double a = Hours(from), b = Math.Min(Hours(to), place.DarkAt);
            if (!(b > a)) return 0;
            double on = b - a;
            foreach ((double off, double back) in place.Cuts) on -= Math.Max(0, Math.Min(b, back) - Math.Max(a, off));
            return on / Pace;
        }
    }
}
