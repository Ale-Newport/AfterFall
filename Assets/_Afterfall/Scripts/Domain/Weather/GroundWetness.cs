using System;

namespace Afterfall.Domain.Weather
{
    /// <summary>
    /// How wet the open ground looks. A film of water builds up while it rains and dries slowly afterwards, slowest
    /// at night; puddles collect once the film has soaked in and are the last to go. Worked out from the weather
    /// while playing and never saved: a loaded game starts from the rain that is falling then.
    /// </summary>
    public sealed class GroundWetness
    {
        /// <summary>Seconds a downpour needs to soak dry ground, and sunny weather to dry it again.</summary>
        public const float SoakSeconds = 90f, DrySeconds = 480f;

        private const float PuddleSeconds = 150f, DrainSeconds = 700f, Trace = 0.02f;

        /// <summary>0 dry, 1 soaked.</summary>
        public float Film { get; private set; }

        /// <summary>0 no standing water, 1 every hollow full.</summary>
        public float Puddles { get; private set; }

        /// <summary>The state this much rain leads to in the end.</summary>
        public void Settle(float rain)
        {
            Film = Soaked(rain);
            Puddles = Film < 0.6f ? 0f : Standing(rain);
        }

        /// <summary>Moves on by <paramref name="seconds"/> of simulated time (any length, so a slept night is one step).</summary>
        /// <param name="daylight">0.15 at night to 1 by day, as <see cref="Core.SimulationClock.Daylight01"/>.</param>
        public void Step(float seconds, float rain, float daylight)
        {
            if (!(seconds > 0f)) return;
            float drying = 0.3f + 0.7f * Math.Max(0f, Math.Min(1f, daylight));
            float film = Soaked(rain), standing = Standing(rain);
            if (Film < film) Film = Math.Min(film, Film + seconds * Math.Max(0.3f, rain) / SoakSeconds);
            else Film = Math.Max(film, Film - seconds * drying / DrySeconds);
            if (Puddles < standing)
            {
                if (Film >= 0.6f) Puddles = Math.Min(standing, Puddles + seconds * rain / PuddleSeconds);
            }
            else Puddles = Math.Max(standing, Puddles - seconds * drying / DrainSeconds);
            if (Film <= 0f) Puddles = 0f;
        }

        // Steady rain wets everything; only a downpour fills every hollow.
        private static float Soaked(float rain) => rain <= Trace ? 0f : Math.Min(1f, 0.3f + rain * 1.2f);

        private static float Standing(float rain) => rain <= Trace ? 0f : Math.Min(1f, rain);
    }
}
