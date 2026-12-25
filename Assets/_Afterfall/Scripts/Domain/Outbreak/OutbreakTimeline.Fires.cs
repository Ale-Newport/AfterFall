using System;

namespace Afterfall.Domain.Outbreak
{
    // What burns in a place that falls.
    public sealed partial class OutbreakTimeline
    {
        /// <summary>How long after its fall a place burns as fiercely as ever, and until when most of it has gone out (hours at normal pace).</summary>
        private const double BurnsFor = 24, BurntOutAfter = 14 * 24;

        /// <summary>The smoke that still hangs over a place weeks later.</summary>
        private const float Smoulder = .3f;

        /// <summary>How much smoke stands over a place, 0 to 1: none before it falls, most on the day after, a little for good.</summary>
        public float SmokeOver(Place place, double now)
        {
            if (place == null || place.HoldsOut) return 0f;
            double since = Hours(now) - place.FallsAt;
            if (since <= 0) return 0f;
            if (since < FallingHours) return (float)(since / FallingHours);
            double old = Math.Min(1, Math.Max(0, since - FallingHours - BurnsFor) / BurntOutAfter);
            return (float)(1 - old * (1 - Smoulder));
        }
    }
}
