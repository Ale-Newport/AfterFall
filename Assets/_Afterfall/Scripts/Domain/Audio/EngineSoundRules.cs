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

    /// <summary>The sound of an engine from its speed and load, and what the car's own speed adds: tyres, air, crashes.</summary>
    public static class EngineSoundRules
    {
        public const float IdleRpm = 850f, RedlineRpm = 5600f;

        /// <summary>The recorded engine a vehicle sounds like (<see cref="SoundCatalogue.EngineKinds"/>): its definition names it.</summary>
        public static string KindOf(VehicleDefinition def) => Array.IndexOf(SoundCatalogue.EngineKinds, def.EngineSound) >= 0 ? def.EngineSound : SoundCatalogue.EngineKinds[0];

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
