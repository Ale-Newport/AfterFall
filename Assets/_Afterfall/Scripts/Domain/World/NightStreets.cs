using System;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// How a night in the city looks, as plain rules: which lamps burn at an hour, how the eye settles between a lit street and a dark
    /// one, how far lamps bleed into thick air, and the colour that lamplight gives back. Only the picture uses them: how dark it is for
    /// the infected and the survivor is the clock's and the torch's business.
    /// </summary>
    public static class NightStreets
    {
        /// <summary>Evening signs and shops shut at these hours (the shaders and CityLights know them too).</summary>
        public const float EveningEnds = 22.6f, ShopsShut = 20.2f;

        /// <summary>The eye closes this many stops under the brightest lamps, and opens at most this far in an alley between them.</summary>
        public const float Closes = 0.42f, Opens = 0.22f;

        /// <summary>What is left of that opening under a closed cloud, without the moon: there is hardly anything to be seen by.</summary>
        private const float Moonless = 0.2f;

        /// <summary>The light in a street (<see cref="StreetLightMap.At"/>) that neither closes nor opens the eye.</summary>
        private const float Even = 0.09f;

        /// <summary>How brightly a kind of lamp burns at an hour, 0 to 1, a few minutes going on and off so that no street jumps.</summary>
        public static float Burning(LampHours lamps, float hour)
        {
            switch (lamps)
            {
                case LampHours.Evening: return Open(hour, EveningEnds) * 0.9f;
                case LampHours.ShopHours: return Open(hour, ShopsShut) * 0.9f;
                case LampHours.AllNight: return 0.85f;
                default: return 0.9f;
            }
        }

        private static float Open(float hour, float shuts) => hour <= 12f ? 0f : Clamp((shuts - hour) / 0.05f);

        /// <summary>
        /// How many stops the eye opens (above 0) or closes for the light around it out of doors at night. <paramref name="city"/> is how
        /// much light there is about (<see cref="About"/>), 0 to 1: away from the city nothing changes, however dark it is.
        /// <paramref name="cloud"/> hides the moon, by which one makes out the shapes in an alley. When it stands high the eye needs
        /// to open less (<paramref name="high"/>: <see cref="HighMoon"/>).
        /// </summary>
        public static float Eye(float light, float city, float night, float cloud = 0f, float high = 0f)
        {
            float about = Clamp(city) * Clamp(night);
            if (about <= 0f) return 0f;
            double stops = Math.Log(Math.Max(light, 0.004f) / Even, 2);
            return about * (float)(stops > 0 ? -Closes * Math.Min(1, stops / 2.6) : Opens * (1f - (1f - Moonless) * Clamp(cloud)) * (1f - 0.7f * Clamp(high)) * Math.Min(1, -stops / 3.2));
        }

        /// <summary>
        /// How much light there is about, for <see cref="Eye"/>: that of the lamps in the streets around (0 to 1), and that of a burning
        /// house, which counts wherever it stands.
        /// </summary>
        public static float About(float lamps, float fire) => Math.Max(Clamp(lamps), Clamp(fire * 6f));

        /// <summary>Stops the eye moves by in a while: closing takes a second, opening several.</summary>
        public static float Settle(float now, float wanted, float seconds) =>
            now + (wanted - now) * (1f - (float)Math.Exp(-seconds * (wanted > now ? 0.4f : 1.5f)));

        /// <summary>How much of its colour the night's grey grade gives back under lamps, 0 to 1.</summary>
        public static float Colour(float light, float night) => Clamp(light / 0.22f) * Clamp(night);

        /// <summary>
        /// What is left of the moon and of the depth of its shadows among lamps that shine as brightly as <see cref="Colour"/> has it. The
        /// lamps fill the shadows: a hard edge of moonlight across a lit wall would look like a cut in their light. Where it shines and
        /// where it does not a street stays as bright together as it was.
        /// </summary>
        public static (float Moon, float Shadow) MoonAmong(float lamps) => (1f - 0.18f * Clamp(lamps), 1f - 0.52f * Clamp(lamps));

        /// <summary>
        /// How much the moon, standing so high (the sine of its height), would drown the lamps of a lit city: not at all through the
        /// evening and before dawn, when it only grazes the ground, and wholly around midnight, when it falls straight into the streets.
        /// </summary>
        public static float HighMoon(float up)
        {
            float t = Clamp((up - 0.3f) / 0.3f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// What is left of the moon and of the light of the sky in a lit city under a <see cref="HighMoon"/>. An eye used to lamps does
        /// not see by the moon: with all of it a street at one in the morning would look like a dull day, and no lamp would make a pool
        /// of light. Out in the country, after the fall and without power the night keeps both.
        /// </summary>
        public static (float Moon, float Sky) Late(float high) => (1f - 0.78f * Clamp(high), 1f - 0.28f * Clamp(high));

        /// <summary>
        /// How much the air scatters of a lamp's light, 0 on a dry clear night to 1 in fog or a downpour. <paramref name="mist"/>: the
        /// share of the light lost per metre (<see cref="AirLook.Mist"/>).
        /// </summary>
        public static float Air(float mist, float rain, float storm) => Clamp(0.1f + Math.Min(0.6f, mist * 190f) + 0.55f * Clamp(rain) + 0.15f * Clamp(storm));

        private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
