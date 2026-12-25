using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Threats
{
    /// <summary>
    /// Decides what a noisy settlement brings on itself: the "heat" of its machines, lights and gunfire, the dusk warning and
    /// announced raids. How many infected there are and where they step out is <see cref="InfectedPopulation"/>'s; the rules
    /// of what is fair (out of sight, away from the survivor and from any base) are kept here for both.
    /// </summary>
    public sealed partial class ThreatDirector : ISimulationSystem
    {
        public const float MinSpawnDistance = 50f;
        public const float MaxSpawnDistance = 150f;
        public const float BaseExclusionRadius = 30f;
        public const float RaidHeatThreshold = 35f;
        public const double RaidWarningLead = 30.0;
        public const double RaidRerouteLead = 15.0;
        public const double RaidCooldown = 900.0;

        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly EventBus _bus;
        private readonly ZombieSystem _zombies;
        private readonly DeterministicRandom _rng;

        public ThreatDirector(WorldState world, ContentDatabase content, EventBus bus, ZombieSystem zombies)
        {
            _world = world;
            _content = content;
            _bus = bus;
            _zombies = zombies;
            _rng = world.ThreatRng;
            _zombies.Noise.Emitted += OnNoise;
        }

        public string Name => "Threat director";

        /// <summary>Set false to disable spawning (tests, tutorials).</summary>
        public bool SpawningEnabled { get; set; } = true;

        /// <summary>How many infected ought to be about near the survivor now (diagnostics).</summary>
        public int TargetPopulation { get; internal set; }

        public void Tick(double dt)
        {
            ThreatState t = _world.Threat;
            double now = _world.Clock.ElapsedSeconds;
            UpdateHeat(t, dt);
            IssueDuskWarning(t);
            if (_world.Player == null || _world.Layout == null || !SpawningEnabled) return;

            bool night = _world.Clock.IsNight;
            HandleRaids(t, now, night);
        }

        private void UpdateHeat(ThreatState t, double dt)
        {
            float gain = 0f;
            double now = _world.Clock.ElapsedSeconds;
            bool dark = _world.Clock.Daylight01 < 0.55f;
            foreach (Structure s in _world.Structures.Values)
            {
                if (!s.PlayerBuilt || !s.IsComplete) continue;
                if (s.Generator != null && s.Generator.Running)
                {
                    gain += 0.08f;
                    _zombies.Noise.Emit(s.Position, GeneratorNoise, now, "generator");
                }
                if (s.Machine != null && s.Machine.Status == MachineStatus.Working)
                {
                    gain += 0.04f;
                    _zombies.Noise.Emit(s.Position, MachineNoise, now, "machine");
                }
                if (dark && s.Power != null && s.Power.Powered && _content.Building(s.DefId)?.Light != null) gain += 0.02f;
            }
            t.Heat = (float)(t.Heat * Math.Exp(-dt / 260.0) + gain * dt);
            t.Heat = Math.Max(0f, Math.Min(100f, t.Heat));
        }

        private void IssueDuskWarning(ThreatState t)
        {
            double h = _world.Clock.Hours24;
            int day = _world.Clock.Day;
            if (h >= 19.0 && h < 20.0 && t.LastNightWarnedDay != day)
            {
                t.LastNightWarnedDay = day;
                const string msg = "Dusk is falling. The infected grow restless at night — find shelter or light.";
                _bus?.Publish(new ThreatWarningIssued(msg));
                _bus?.Publish(new Notification(msg, Severity.Warning));
            }
        }

        /// <summary>Runners are rare by day and common at night.</summary>
        public string PickArchetype(bool night) => PickArchetype(RunnerShare(night), _rng);

        public static float RunnerShare(bool night) => night ? 0.25f : 0.08f;

        internal string PickArchetype(float runners, DeterministicRandom rng)
        {
            if (!_content.Archetypes.ContainsKey("runner")) return "wanderer";
            return rng.Chance(runners) ? "runner" : "wanderer";
        }

        /// <summary>True if a position is a fair spawn: away from the player and outside any base.</summary>
        public bool IsValidSpawn(Vec3 p, float minPlayerDistance)
        {
            float dp = Vec3.Distance(p, _world.Player.Position);
            if (dp < minPlayerDistance || dp > MaxSpawnDistance) return false;
            if (_world.Layout.IsWater(p.X, p.Z)) return false;
            return !NearBase(p, BaseExclusionRadius);
        }

        public static string Compass(Vec3 dir)
        {
            double angle = Math.Atan2(dir.X, dir.Z) * 180.0 / Math.PI;
            if (angle < 0) angle += 360;
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            return names[(int)Math.Round(angle / 45.0) % 8];
        }
    }
}
