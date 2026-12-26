using System;

namespace Afterfall.Domain.Survival
{
    /// <summary>Where the survivor lies down (or leans back) to sleep.</summary>
    public enum SleepPlace
    {
        Bed,
        Tent,
        Bedroll,
        Sofa,
        CarSeat,
        Floor
    }

    /// <summary>How well one sleeps where, how long until rested, and the thresholds that keep a survivor awake or wake them.</summary>
    public static class SleepRules
    {
        /// <summary>Less tired than this, nobody falls asleep.</summary>
        public const float NotTired = 20f;

        /// <summary>The longest sleep that can be chosen, and the shortest (game hours).</summary>
        public const double MaxHours = 12.0, MinHours = 1.0;

        /// <summary>An infected on the hunt this close keeps the survivor awake, or wakes them (m).</summary>
        public const float HuntedRange = 30f;

        /// <summary>Any infected this close with nothing in between does too (m).</summary>
        public const float NearRange = 11f;

        /// <summary>A door or wall being battered this close wakes the survivor (m).</summary>
        public const float BatteringRange = 25f;

        /// <summary>Pain and panic nobody sleeps through.</summary>
        public const float TooMuchPain = 65f, TooMuchPanic = 35f;

        /// <summary>Health lost in the sleep that wakes the survivor.</summary>
        public const float HealthWake = 12f;

        /// <summary>What one hour gives back: a proper bed all of it, the bare floor not half.</summary>
        public static float Comfort(SleepPlace place)
        {
            switch (place)
            {
                case SleepPlace.Bed: return 1f;
                case SleepPlace.Tent: return 0.85f;
                case SleepPlace.Bedroll: return 0.85f;
                case SleepPlace.Sofa: return 0.75f;
                case SleepPlace.CarSeat: return 0.55f;
                default: return 0.4f;
            }
        }

        public static string Name(SleepPlace place)
        {
            switch (place)
            {
                case SleepPlace.Bed: return "bed";
                case SleepPlace.Tent: return "tent";
                case SleepPlace.Bedroll: return "simple bed";
                case SleepPlace.Sofa: return "sofa";
                case SleepPlace.CarSeat: return "car seat";
                default: return "floor";
            }
        }

        /// <summary>
        /// How well the survivor sleeps, about 0.2 to 1.15: the place and the bedding's own comfort (0 to 3), less under the
        /// open sky, in the cold, in wet clothes, in pain, under stress or full of coffee; more after a sleeping pill.
        /// </summary>
        public static float Quality(SleepPlace place, float bedding, bool sheltered, float feltC, float wet, float pain, float stress, bool coffee, bool pill)
        {
            float q = Comfort(place) + 0.05f * Math.Max(0f, Math.Min(3f, bedding));
            if (!sheltered && place != SleepPlace.CarSeat) q *= 0.85f;
            if (feltC < 10f) q *= feltC < 4f ? 0.7f : 0.85f;
            if (wet > 0.4f) q *= 0.85f;
            if (coffee) q *= 0.75f;
            if (pill) q *= 1.15f;
            else
            {
                if (pain >= ConditionRules.PainSteps[1]) q *= 0.85f;
                if (stress >= ConditionRules.StressSteps[1]) q *= 0.88f;
            }
            return Math.Max(0.2f, Math.Min(1.15f, q));
        }

        /// <summary>In words, for the sleep window.</summary>
        public static string Describe(float quality) =>
            quality >= 0.95f ? "You will sleep well." : quality >= 0.75f ? "You will sleep fairly well." : quality >= 0.5f ? "You will sleep badly." : "You will hardly rest at all.";

        /// <summary>Game hours until fully rested, no more than <see cref="MaxHours"/>.</summary>
        public static double HoursToRest(float fatigue, float quality) =>
            Math.Max(MinHours, Math.Min(MaxHours, fatigue / Math.Max(0.01f, ConditionRules.SleepRecoveryPerHour * quality)));

        /// <summary>"6 h 40 min".</summary>
        public static string FormatHours(double hours)
        {
            int minutes = (int)Math.Round(hours * 60.0 / 5.0) * 5;
            int h = minutes / 60, m = minutes % 60;
            return h == 0 ? $"{m} min" : m == 0 ? $"{h} h" : $"{h} h {m:00} min";
        }
    }
}
