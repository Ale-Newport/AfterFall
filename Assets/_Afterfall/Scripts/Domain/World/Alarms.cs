using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    /// <summary>A building's burglar alarm, ringing.</summary>
    public sealed class BuildingAlarm
    {
        /// <summary>The building (its plan id) or the flat (its door's key) it guards.</summary>
        public string Key { get; set; } = "";

        /// <summary>The bell and its panel, on the wall inside by the forced door, and the way it faces.</summary>
        public Vec3 Position { get; set; }

        public float Yaw { get; set; }

        /// <summary>Simulation time it rings out by itself.</summary>
        public double Until { get; set; }

        /// <summary>Simulation time of the next ring the infected hear.</summary>
        public double NextRing { get; set; }
    }

    /// <summary>
    /// Burglar alarms: some shops and a few homes have one that still works. Breaking in sets it off; it rings for a minute
    /// and a half, heard far away, unless someone takes a screwdriver to its panel (or something heavier, which is quicker
    /// and loud). Their batteries are flat ten days after the power went.
    /// </summary>
    public static class AlarmRules
    {
        public const float HomeChance = 0.06f, ShopChance = 0.25f;
        public const double RingSeconds = 90.0, RingInterval = 3.0;

        /// <summary>How far a ring carries.</summary>
        public const float Loudness = 120f;

        /// <summary>The last day an alarm's battery still rings it.</summary>
        public const int LastDay = 10;

        /// <summary>Whether every alarm's battery has run down: late in the game, or from the start where three weeks have gone by.</summary>
        public static bool BatteriesFlat(WorldState w) =>
            w.Clock.Day > LastDay || (w.Outbreak.Started && w.Settings.Outbreak == OutbreakMode.WeeksLater);

        public const string ScrewAction = "screw", SmashActions = "hammer|chop|pry";
        public const float ScrewSeconds = 4f, SmashSeconds = 1.6f, SmashNoise = 16f;

        /// <summary>The part of a fixture key that names its building ("" for a door the player built).</summary>
        public static string BuildingOf(string seedKey)
        {
            if (string.IsNullOrEmpty(seedKey)) return "";
            int colon = seedKey.IndexOf(':');
            return colon > 0 ? seedKey.Substring(0, colon) : "";
        }

        /// <summary>What a door's alarm goes by: the whole building for a street door, the flat or room behind it for an inner one.</summary>
        public static string KeyFor(string seedKey, bool entrance) => entrance ? BuildingOf(seedKey) : BuildingOf(seedKey).Length > 0 ? seedKey : "";

        /// <summary>Whether the building or flat has an alarm that still works (fixed by its key).</summary>
        public static bool Armed(int seed, string key, bool shop) =>
            key.Length > 0 && DeterministicRandom.Derive(seed, "alarm:" + key).Chance(shop ? ShopChance : HomeChance);

        /// <summary>A shop or a public building, going by the id of its plan; anything else is a home.</summary>
        public static bool IsShop(BuildingPlan plan, bool entrance)
        {
            if (plan == null) return false;
            if (plan.Use != Programme.Standard && plan.Use != Programme.Flats && plan.Use != Programme.Hostel) return true;
            string id = plan.Id;
            if (id.Contains("|city_semi|") || id.Contains("|city_terrace|") || id.Contains("|city_church|")) return false;
            return entrance && id.StartsWith(BuildingPlans.CityBlockKind + "|", StringComparison.Ordinal);
        }
    }

    /// <summary>Rings the alarms that are going, for the infected to hear, and ends them.</summary>
    public sealed class AlarmSystem : ISimulationSystem
    {
        private readonly WorldState _world;
        private readonly NoiseBoard _noise;

        public AlarmSystem(WorldState world, NoiseBoard noise)
        {
            _world = world;
            _noise = noise;
        }

        public string Name => "Alarms";

        public void Tick(double dt)
        {
            List<BuildingAlarm> alarms = _world.Alarms;
            double now = _world.Clock.ElapsedSeconds;
            for (int i = alarms.Count - 1; i >= 0; i--)
            {
                BuildingAlarm a = alarms[i];
                if (now >= a.Until)
                {
                    alarms.RemoveAt(i);
                    continue;
                }
                if (now < a.NextRing) continue;
                _noise.Emit(a.Position, AlarmRules.Loudness, now, "alarm");
                a.NextRing += AlarmRules.RingInterval;
            }
        }
    }
}
