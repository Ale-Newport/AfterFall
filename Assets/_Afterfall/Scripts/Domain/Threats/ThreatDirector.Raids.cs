using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Threats
{
    /// <summary>Raids on the survivor's base, what makes them likelier, and what counts as fair for anyone who appears.</summary>
    public sealed partial class ThreatDirector
    {
        /// <summary>How far a running generator and a working machine are heard in the open (m).</summary>
        public const float GeneratorNoise = 18f, MachineNoise = 10f;

        /// <summary>Heat of one shot of ordinary loudness (60 m), and of an explosion.</summary>
        public const float ShotHeat = 1.5f, BlastHeat = 10f;

        /// <summary>Structures within this distance of each other are one base.</summary>
        public const float BaseSpread = 60f;

        private const float ShotLoudness = 60f;

        /// <summary>Where infected come from (set by the session).</summary>
        public InfectedPopulation Population { get; set; }

        /// <summary>
        /// Whether a point of the ground is in the player's sight. The game answers for the camera; without one it is whatever
        /// lies in front of the survivor (<see cref="InFrontOfSurvivor"/>).
        /// </summary>
        public Func<Vec3, bool> InView { get; set; }

        public bool IsInView(Vec3 p) => InView?.Invoke(p) ?? InFrontOfSurvivor(p);

        /// <summary>A 120 degree cone in front of the survivor, as far as bodies are drawn.</summary>
        public bool InFrontOfSurvivor(Vec3 p)
        {
            PlayerState player = _world.Player;
            return Vec3.DistanceXZ(p, player.Position) <= InfectedPopulation.DrawnDistance && PerceptionRules.InViewCone(player.Position, player.Yaw, p, 120f);
        }

        /// <summary>Whether a finished structure of the survivor's stands within a distance of a point.</summary>
        public bool NearBase(Vec3 p, float distance)
        {
            foreach (Structure s in _world.StructuresNear(p, distance))
                if (s.PlayerBuilt && s.IsComplete && Vec3.DistanceXZ(s.Position, p) < distance) return true;
            return false;
        }

        private void OnNoise(NoiseEvent e)
        {
            float heat = e.Source == "gunshot" ? ShotHeat * e.Radius / ShotLoudness : e.Source == "device" && e.Radius >= DeviceRules.BlastHeard ? BlastHeat : 0f;
            if (heat > 0f) _world.Threat.Heat = Math.Min(100f, _world.Threat.Heat + heat);
        }

        private void HandleRaids(ThreatState t, double now, bool night)
        {
            if (Population == null) return;
            int size = Math.Min(16, (int)Math.Round((4f + t.Heat / 10f) * _world.Settings.EnemyDensity));
            if (t.PendingRaidAt >= 0)
            {
                if (now < t.PendingRaidAt) return;
                if (!IsValidSpawn(t.PendingRaidOrigin, MinSpawnDistance))
                {
                    RerouteRaid(t, now);
                    return;
                }
                Vec3 target = BaseCenter(out bool hasBase);
                if (hasBase) Population.SendRaid(t.PendingRaidOrigin, target, size, now);
                else Population.CallOffRaid();
                t.PendingRaidAt = -1;
                t.LastRaidAt = now;
                return;
            }

            if (!night || size <= 0 || t.Heat < RaidHeatThreshold || now - t.LastRaidAt < RaidCooldown) return;
            Vec3 baseCenter = BaseCenter(out bool any);
            if (!any) return;
            if (!TryPickRaidOrigin(baseCenter, out Vec3 origin)) return;
            if (Population.GatherRaid(origin, baseCenter, size) == 0)
            {
                // Everyone within reach has been killed: the night stays quiet.
                t.LastRaidAt = now;
                if (_world.Population.QuietNightDay == _world.Clock.Day) return;
                _world.Population.QuietNightDay = _world.Clock.Day;
                _bus?.Publish(new Notification("Your base is loud tonight, but nothing out there answers. The streets around it are clear.", Severity.Info));
                return;
            }
            t.PendingRaidAt = now + RaidWarningLead;
            t.PendingRaidOrigin = origin;
            string msg = $"The noise from your base is drawing the infected. A group approaches from the {Compass(origin - baseCenter)}.";
            _bus?.Publish(new ThreatWarningIssued(msg));
            _bus?.Publish(new Notification(msg, Severity.Danger));
        }

        /// <summary>
        /// The announced origin stopped being fair before the group arrived (the player walked up to
        /// it or built next to it): the group comes from another valid point after a fresh warning,
        /// or the raid is called off when there is none.
        /// </summary>
        private void RerouteRaid(ThreatState t, double now)
        {
            Vec3 baseCenter = BaseCenter(out bool any);
            if (!any || !TryPickRaidOrigin(baseCenter, out Vec3 origin))
            {
                Population.CallOffRaid();
                t.PendingRaidAt = -1;
                t.LastRaidAt = now;
                return;
            }
            t.PendingRaidAt = now + RaidRerouteLead;
            t.PendingRaidOrigin = origin;
            string msg = $"The approaching group has changed course. It now comes from the {Compass(origin - baseCenter)}.";
            _bus?.Publish(new ThreatWarningIssued(msg));
            _bus?.Publish(new Notification(msg, Severity.Danger));
        }

        /// <summary>
        /// A fair point 70 to 140 m from the base to come from: the nearest of the places the generator marked, or open ground
        /// all around. Out of sight if there is such a point.
        /// </summary>
        private bool TryPickRaidOrigin(Vec3 center, out Vec3 point)
        {
            Vec3 nearest = default;
            float best = float.MaxValue;
            bool found = false;
            void Consider(Vec3 p)
            {
                float d = Vec3.DistanceXZ(p, center);
                if (d < 70f || d > MaxSpawnDistance || d >= best || !IsValidSpawn(p, MinSpawnDistance)) return;
                if (IsInView(p)) d += MaxSpawnDistance;
                if (d >= best) return;
                best = d;
                nearest = p;
                found = true;
            }
            foreach (Vec3 p in _world.Layout.ZombieSpawnPoints) Consider(p);
            DeterministicRandom rng = _world.Population.Rng;
            for (int i = 0; i < 24 && (!found || best > MaxSpawnDistance); i++)
            {
                double angle = rng.Range(0f, (float)(Math.PI * 2));
                float r = rng.Range(72f, 140f);
                float x = center.X + (float)Math.Sin(angle) * r, z = center.Z + (float)Math.Cos(angle) * r;
                WorldLayout l = _world.Layout;
                if (!l.IsInsideMap(x, z, 4f) || (l.IsChunked && !l.HasChunk(WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z)))) continue;
                Vec3 p = l.Ground(x, z);
                if (Population.IsOpen(p)) Consider(p);
            }
            point = nearest;
            return found;
        }

        private readonly List<Structure> _own = new List<Structure>();

        /// <summary>
        /// The middle of the base that makes the most noise and light. A crate left far away, or a second quiet camp, does not
        /// drag it off to empty ground.
        /// </summary>
        public Vec3 BaseCenter(out bool any)
        {
            _own.Clear();
            foreach (EntityId id in _world.SortedStructureIds())
                if (_world.Structures.TryGetValue(id, out Structure s) && s.PlayerBuilt && s.IsComplete) _own.Add(s);
            any = _own.Count > 0;
            if (!any) return Vec3.Zero;
            Structure loudest = null;
            float most = 0f;
            foreach (Structure s in _own)
            {
                float weight = 0f;
                foreach (Structure o in _own)
                    if (Vec3.DistanceXZ(o.Position, s.Position) <= BaseSpread) weight += Weight(o);
                if (weight <= most) continue;
                most = weight;
                loudest = s;
            }
            Vec3 sum = Vec3.Zero;
            int n = 0;
            foreach (Structure o in _own)
            {
                if (Vec3.DistanceXZ(o.Position, loudest.Position) > BaseSpread) continue;
                sum += o.Position;
                n++;
            }
            _own.Clear();
            return sum * (1f / n);
        }

        private static float Weight(Structure s)
        {
            if (s.Generator != null && s.Generator.Running) return 4f;
            if (s.Machine != null && s.Machine.Status == MachineStatus.Working) return 2f;
            return 0.05f;
        }
    }
}
