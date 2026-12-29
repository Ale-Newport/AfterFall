using System;
using System.Globalization;

namespace Afterfall.Services
{
    /// <summary>How long fuel lasts, in words: at a machine in seconds that pass while one watches, at a fire in hours of the game's day.</summary>
    public static class FuelWords
    {
        /// <summary>
        /// What burns in a furnace: the piece in the fire, and with it what lies in the slot beside it. "Burns 44 s more, about 3 min 44 s
        /// with what is loaded".
        /// </summary>
        public static string Furnace(float burning, float loaded)
        {
            if (burning <= 0f) return loaded > 0f ? $"Not lit; what is loaded would burn for {Lasts(loaded)}" : "Nothing to burn";
            return loaded > 0f ? $"Burns {Lasts(burning)} more, about {Lasts(burning + loaded)} with what is loaded" : $"Burns {Lasts(burning)} more; no more fuel is loaded";
        }

        /// <summary>"44 s", "3 min 44 s", "12 min".</summary>
        public static string Lasts(float seconds)
        {
            int s = Math.Max(1, (int)Math.Round(seconds));
            return s < 60 ? $"{s} s" : s >= 600 || s % 60 == 0 ? $"{(s + 30) / 60} min" : $"{s / 60} min {s % 60} s";
        }

        /// <summary>"2.5 game hours": a day of the game is much shorter than one of ours.</summary>
        public static string GameHours(double hours) => $"{hours.ToString("0.#", CultureInfo.InvariantCulture)} game {(Math.Round(hours, 1) == 1.0 ? "hour" : "hours")}";
    }
}
