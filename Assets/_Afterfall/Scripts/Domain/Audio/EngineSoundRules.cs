using System;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.Audio
{
    /// <summary>Two loops of an engine that lie on either side of its speed, and how much of each is heard.</summary>
    public struct EngineMix
    {
        /// <summary>Index into <see cref="SoundCatalogue.EngineSpeeds"/> for the two pairs of sources. The even speeds always play in the first pair, so while the engine revs up only a silent pair changes its loop.</summary>
        public int First, Second;

        public float FirstPitch, SecondPitch, FirstVolume, SecondVolume;

        /// <summary>Share of the loops recorded under load; the rest is the engine being pushed by the car.</summary>
        public float Load;
    }

    /// <summary>The sound of an engine from its speed and load, and those from the car's speed where nothing better is known.</summary>
    public static class EngineSoundRules
    {
        public const float IdleRpm = 850f, RedlineRpm = 5600f;

        /// <summary>The kind of engine a class of vehicle has.</summary>
        public static string KindOf(VehicleCategory category) => category == VehicleCategory.Atv ? "single" : category == VehicleCategory.Pickup ? "six" : "four";

        public static EngineMix Mix(float rpm, float load)
        {
            int[] at = SoundCatalogue.EngineSpeeds;
            rpm = Math.Max(at[0] * 0.55f, Math.Min(at[at.Length - 1] * 1.35f, rpm));
            int low = 0;
            while (low < at.Length - 2 && rpm >= at[low + 1]) low++;
            float k = Math.Max(0f, Math.Min(1f, (rpm - at[low]) / (at[low + 1] - at[low])));
            float a = (float)Math.Cos(k * Math.PI * 0.5), b = (float)Math.Sin(k * Math.PI * 0.5);
            bool evenLow = low % 2 == 0;
            int first = evenLow ? low : low + 1, second = evenLow ? low + 1 : low;
            return new EngineMix
            {
                First = first, Second = second, FirstPitch = rpm / at[first], SecondPitch = rpm / at[second], FirstVolume = evenLow ? a : b, SecondVolume = evenLow ? b : a,
                Load = Math.Max(0f, Math.Min(1f, load))
            };
        }

        /// <summary>How loud an engine is: idling quietly, louder with speed and with the foot down.</summary>
        public static float Volume(float rpm, float load)
        {
            float k = Math.Max(0f, Math.Min(1f, (rpm - IdleRpm) / (RedlineRpm - IdleRpm)));
            return 0.38f + 0.34f * k + 0.28f * Math.Max(0f, Math.Min(1f, load));
        }

        // ------------------------------------------------------------------ an engine guessed from the speed

        /// <summary>The speed each gear reaches at its top, as a share of the car's top speed.</summary>
        private static readonly float[] GearTops = { 0.2f, 0.38f, 0.6f, 0.82f, 1.05f };

        public static int Gears => GearTops.Length;

        /// <summary>Changes up at the top of a gear and down well below it, so it does not hunt between two.</summary>
        public static int Gear(int gear, float speedShare, float throttle)
        {
            gear = Math.Max(0, Math.Min(GearTops.Length - 1, gear));
            float up = 0.62f + 0.33f * Math.Max(0f, Math.Min(1f, throttle));
            if (gear < GearTops.Length - 1 && speedShare > GearTops[gear] * up) return gear + 1;
            if (gear > 0 && speedShare < GearTops[gear - 1] * (up - 0.27f)) return gear - 1;
            return gear;
        }

        /// <summary>Engine speed in a gear; standing still the clutch slips and the engine may rev.</summary>
        public static float Rpm(int gear, float speedShare, float throttle)
        {
            float k = Math.Max(0f, speedShare) / GearTops[Math.Max(0, Math.Min(GearTops.Length - 1, gear))];
            float driven = IdleRpm + (RedlineRpm - IdleRpm) * Math.Min(1.05f, k), launch = gear == 0 ? IdleRpm + 1500f * Math.Max(0f, throttle) * Math.Max(0f, 1f - k * 1.6f) : 0f;
            return Math.Max(driven, launch);
        }

        // ------------------------------------------------------------------ tyres

        /// <summary>From how much slip on a tyre squeals (hard ground) or digs (loose ground), and where it is loudest.</summary>
        public const float SlipFrom = 0.32f, SlipFull = 0.95f;

        /// <summary>How loud a sliding tyre is: it takes some speed to squeal.</summary>
        public static float Skid(float slip, float speed) =>
            SynthVoice.Smooth((Math.Abs(slip) - SlipFrom) / (SlipFull - SlipFrom)) * SynthVoice.Smooth((Math.Abs(speed) - 1.2f) / 4f);

        /// <summary>Rolling noise and wind grow with the speed (m/s).</summary>
        public static float Roll(float speed) => (float)Math.Pow(Math.Min(1f, Math.Abs(speed) / 32f), 0.8);

        public static float Air(float speed)
        {
            float k = Math.Min(1f, Math.Max(0f, (Math.Abs(speed) - 9f) / 26f));
            return k * k;
        }

        // ------------------------------------------------------------------ crashes

        /// <summary>What a collision sounds like from the change of speed in it (m/s); null = nothing worth hearing.</summary>
        public static string CrashClip(float change) => change < 1.2f ? null : change < 3.2f ? "suspension" : change < 8f ? "car_crash_light" : "car_crash_heavy";

        public static float CrashVolume(float change) => Math.Min(1f, 0.35f + 0.65f * Math.Max(0f, change - 1.2f) / 9f);
    }
}
