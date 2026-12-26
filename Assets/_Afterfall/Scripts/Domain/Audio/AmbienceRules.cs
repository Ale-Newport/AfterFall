using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>What the place and the hour are like, as far as the ear is concerned. Shares are 0..1.</summary>
    public struct AmbienceScene
    {
        public float Forest, Meadow, Marsh, Mountain, Dry, City, Coast;

        /// <summary>1 at noon, 0 at night.</summary>
        public float Daylight;

        public float Rain, Storm;
        public float Temperature;

        /// <summary>People live in this town now (1), or it is empty (0).</summary>
        public float Life;

        /// <summary>0 in the open, 1 inside a building; inside a car <see cref="Cabin"/>.</summary>
        public float Indoors, Cabin;

        /// <summary>Seconds since a shot, a blast or many infected close by; animals keep quiet for a while.</summary>
        public float Undisturbed;

        /// <summary>Shares of the district's fall: people still fight and call for help.</summary>
        public bool Falling;
    }

    /// <summary>A bed and how loud it should be.</summary>
    public struct BedLevel
    {
        public string Clip;
        public float Volume;
    }

    /// <summary>
    /// Which beds of sound lie under a place: at most three, the strongest. Birds fall silent after a shot, crickets sing on mild
    /// nights only, rain is heard on what is overhead, and a city hums only while somebody lives in it.
    /// </summary>
    public static class AmbienceRules
    {
        public const int Beds = 3;

        /// <summary>How long birds and crickets keep quiet after a disturbance (s), and what counts as one: this many infected this close.</summary>
        public const float SilentSeconds = 20f, InfectedReach = 40f;

        public const int InfectedCount = 5;

        /// <summary>Seconds a bed takes to come or go.</summary>
        public const float FadeSeconds = 3f;

        /// <summary>Outside sounds through walls and closed windows.</summary>
        public const float ThroughWalls = 0.3f, ThroughGlass = 0.4f;

        /// <summary>Fills <paramref name="into"/> (length <see cref="Beds"/>) and returns how many are used, the loudest first.</summary>
        public static int Choose(in AmbienceScene s, BedLevel[] into)
        {
            int count = 0;
            bool quiet = s.Undisturbed < SilentSeconds;
            float day = Clamp(s.Daylight * 1.6f), wet = Clamp(s.Rain * 1.4f);
            // Animals sit out the rain.
            bool birds = !quiet && day > 0.35f && wet < 0.4f && s.Temperature > -4f, crickets = !quiet && day <= 0.35f && wet < 0.25f && s.Temperature > 9f;
            float inside = Math.Max(s.Indoors, s.Cabin), through = 1f - s.Indoors * (1f - ThroughWalls);
            through *= 1f - s.Cabin * (1f - ThroughGlass);
            if (s.Rain > 0.04f)
            {
                float v = 0.35f + 0.65f * Clamp(s.Rain);
                if (s.Cabin > 0.5f) Offer(into, ref count, "loop_rain_car", v);
                else if (s.Indoors > 0.5f) Offer(into, ref count, "loop_rain_roof", v * 0.8f);
                else Offer(into, ref count, "loop_rain", v);
            }
            if (s.Storm > 0.25f) Offer(into, ref count, "loop_storm", Clamp(s.Storm) * through);
            float calm = (1f - 0.6f * Clamp(s.Storm)) * through;
            Offer(into, ref count, birds ? "bed_forest_day" : crickets ? "bed_night" : "loop_wind", s.Forest * calm);
            Offer(into, ref count, birds ? "bed_meadow" : crickets ? "bed_night" : "loop_wind", s.Meadow * calm * 0.95f);
            Offer(into, ref count, !quiet && s.Temperature > 3f ? "bed_marsh" : "loop_wind", s.Marsh * calm);
            Offer(into, ref count, "bed_mountain", s.Mountain * calm);
            Offer(into, ref count, "bed_dry", s.Dry * calm * 0.9f);
            Offer(into, ref count, "bed_surf", s.Coast * calm * 1.1f);
            // A town is as loud as it is alive; the night is quieter there as well.
            Offer(into, ref count, "bed_city_live", s.City * Clamp(s.Life) * (0.6f + 0.4f * day) * calm);
            Offer(into, ref count, "bed_city_dead", s.City * (1f - Clamp(s.Life)) * 0.85f * calm);
            if (inside > 0.5f && s.Cabin <= 0.5f) Offer(into, ref count, "bed_room", 0.6f);
            return count;
        }

        // Keeps the strongest three; the same bed wanted twice is only louder.
        private static void Offer(BedLevel[] into, ref int count, string clip, float volume)
        {
            if (volume < 0.05f) return;
            int at = -1;
            for (int i = 0; i < count; i++)
                if (into[i].Clip == clip) at = i;
            if (at >= 0) into[at].Volume = Math.Min(1f, (float)Math.Sqrt(into[at].Volume * into[at].Volume + volume * volume));
            else if (count < Beds)
            {
                at = count++;
                into[at] = new BedLevel { Clip = clip, Volume = Math.Min(1f, volume) };
            }
            else if (into[count - 1].Volume < volume)
            {
                at = count - 1;
                into[at] = new BedLevel { Clip = clip, Volume = Math.Min(1f, volume) };
            }
            else return;
            for (int i = at; i > 0 && into[i].Volume > into[i - 1].Volume; i--) (into[i], into[i - 1]) = (into[i - 1], into[i]);
        }

        // ------------------------------------------------------------------ single sounds from far away

        /// <summary>Seconds between two distant sounds: (shortest, longest).</summary>
        public static (float Min, float Max) DistantPause(in AmbienceScene s) => s.City > 0.5f && s.Life > 0.5f ? (14f, 40f) : (28f, 95f);

        /// <summary>
        /// A single sound from far off that belongs to the place and the hour, or null. None of them sounds like the infected,
        /// and shots and sirens are only heard while there is somebody to fire and to drive.
        /// </summary>
        public static string Distant(in AmbienceScene s, float chance)
        {
            if (s.Indoors > 0.5f && chance < 0.5f) return null;
            bool quiet = s.Undisturbed < SilentSeconds;
            float k = chance * 7.13f % 1f;
            if (s.City > 0.4f)
            {
                if (s.Falling) return k < 0.45f ? "far_shot" : k < 0.85f ? "far_siren" : "far_dog";
                if (s.Life > 0.5f) return k < 0.35f ? "far_siren" : k < 0.8f ? "far_dog" : "far_metal";
                return quiet ? "far_metal" : k < 0.5f ? "far_metal" : k < 0.8f && s.Daylight > 0.3f ? "far_crow" : "far_dog";
            }
            if (quiet) return null;
            if (s.Coast > 0.4f && s.Daylight > 0.2f) return "far_gull";
            if (s.Daylight < 0.15f) return s.Forest > 0.25f && s.Rain < 0.3f ? "far_owl" : k < 0.4f ? "far_dog" : null;
            return s.Rain > 0.5f ? null : k < 0.75f ? "far_crow" : "far_dog";
        }

        private static float Clamp(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    }

    /// <summary>What presses on the survivor at a moment, from what they can know.</summary>
    public struct Danger
    {
        /// <summary>Infected that chase or attack, and how near the nearest of them is (m).</summary>
        public int Chasing;

        public float Nearest;

        /// <summary>Infected that search for the survivor (they heard or saw something).</summary>
        public int Searching;

        /// <summary>One of them beats at a door or a window near the survivor, or climbs in.</summary>
        public bool Breach;

        /// <summary>A group is on its way, and the survivor has been warned of it.</summary>
        public bool Warned;

        /// <summary>Health, 0..1.</summary>
        public float Health;
    }

    /// <summary>
    /// How tense the music is. It follows what has noticed the survivor and never what has not: the music must not betray an
    /// infected that stands quietly behind a door.
    /// </summary>
    public sealed class TensionRules
    {
        /// <summary>Seconds from nothing to everything, and back.</summary>
        public const float RiseSeconds = 2f, FallSeconds = 12f;

        /// <summary>The tension from which each layer is heard, lowest first (drone, pulse, percussion, strings).</summary>
        public static readonly float[] LayerFrom = { 0.08f, 0.38f, 0.58f, 0.78f };

        public const float LayerWidth = 0.18f;

        public float Tension { get; private set; }

        /// <summary>Seconds without any danger.</summary>
        public float CalmFor { get; private set; }

        public static float Target(in Danger d)
        {
            float t = 0f;
            if (d.Searching > 0) t = 0.22f + 0.04f * Math.Min(4, d.Searching);
            if (d.Warned) t = Math.Max(t, 0.3f);
            if (d.Breach) t = Math.Max(t, 0.62f);
            if (d.Chasing > 0)
            {
                float near = 1f - Math.Min(1f, Math.Max(0f, (d.Nearest - 3f) / 35f));
                t = Math.Max(t, 0.45f + 0.18f * near + 0.3f * Math.Min(1f, (d.Chasing - 1) / 7f));
                if (d.Health < 0.35f) t += 0.12f;
            }
            return Math.Min(1f, t);
        }

        public void Tick(in Danger d, float dt)
        {
            float target = Target(d);
            Tension = target > Tension ? Math.Min(target, Tension + dt / RiseSeconds) : Math.Max(target, Tension - dt / FallSeconds);
            CalmFor = target > 0f ? 0f : CalmFor + dt;
        }

        /// <summary>Counts time as spent without danger already.</summary>
        public void Rest(float seconds)
        {
            Tension = 0f;
            CalmFor = Math.Max(CalmFor, seconds);
        }

        /// <summary>The volume of a layer, 0..1.</summary>
        public static float Layer(int layer, float tension) => SynthVoice.Smooth((tension - LayerFrom[layer]) / LayerWidth);

        /// <summary>Quiet music comes after this long without danger, and not again before this pause (s).</summary>
        public const float CalmAfter = 150f, CalmPauseMin = 420f, CalmPauseMax = 780f;
    }
}
