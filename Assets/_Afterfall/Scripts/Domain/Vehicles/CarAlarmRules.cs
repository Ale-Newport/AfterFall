using System;
using Afterfall.Core;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>What a vehicle is heard by: its horn, its engine, a crash, and the alarm some locked cars still have.</summary>
    public static class CarAlarmRules
    {
        /// <summary>The share of locked cars with an alarm, and the battery it needs to be set and to go on.</summary>
        public const float Share = 0.25f, SetBattery = 20f, FlatBattery = 5f;

        /// <summary>Seconds an alarm rings, and metres it is heard: a street away and more, so somebody comes.</summary>
        public const float RingSeconds = 40f, Loudness = 60f;

        /// <summary>Metres the horn is heard, and seconds between two such noises while it is held.</summary>
        public const float HornLoudness = 45f, HornEvery = 0.5f;

        /// <summary>Metres a second another car must be hit with to set its alarm off.</summary>
        public const float KnockFrom = 5f;

        public const string AlarmNoise = "car alarm", HornNoise = "car horn", CrashNoise = "crash";

        /// <summary>
        /// A driven engine stays below what calls whole streets out (<c>InfectedPopulation.LoudNoise</c>): those who hear it pass
        /// turn after it, and that is all.
        /// </summary>
        private const float EngineMost = 38f;

        /// <summary>Whether the car the world placed was sold with an alarm: the same for a car in every game of a seed.</summary>
        public static bool Has(int seed, VehicleState v, VehicleDefinition def) =>
            def != null && def.Doors > 0 && v.SeedKey.Length > 0 && DeterministicRandom.Derive(seed, "caralarm:" + v.SeedKey).NextFloat() < Share;

        /// <summary>The alarm would go off now: locked, or broken into and not started since.</summary>
        public static bool Armed(int seed, VehicleState v, VehicleDefinition def) =>
            (v.Locked || v.WindowBroken) && !v.KeyInIgnition && !v.Hotwired && !v.EngineOn && v.Battery > SetBattery && Has(seed, v, def);

        /// <summary>It rings now. Its key, a running engine and a flat battery all silence it.</summary>
        public static bool Ringing(VehicleState v, double now) =>
            v.AlarmUntil > now && !v.EngineOn && !v.Hotwired && v.Battery > FlatBattery && (v.Locked || v.WindowBroken);

        /// <summary>Metres a crash at <paramref name="speed"/> m/s is heard.</summary>
        public static float CrashLoudness(float speed) => Math.Min(70f, 15f + 2f * speed);

        /// <summary>Metres an engine is heard: less than its figure when it idles, more when it is driven hard.</summary>
        public static float EngineLoudness(float plain, float revs)
        {
            float loud = plain * (0.7f + 0.8f * Math.Max(0f, Math.Min(1f, revs)));
            return Math.Max(Math.Min(loud, EngineMost), Math.Min(loud, plain));
        }
    }
}
