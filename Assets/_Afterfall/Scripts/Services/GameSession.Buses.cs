using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // A service bus does not brake for anybody. It is heard and announced in time, and whoever stays in its way is struck.
    public sealed partial class GameSession
    {
        /// <summary>The most harm a bus does to the survivor: enough to regret it, not enough to kill somebody in good health.</summary>
        public const float BusHarmMost = 65f;

        /// <summary>Somebody whom a bus has struck: thrown the way it went.</summary>
        public readonly struct BusBlow
        {
            public readonly EntityId Who;
            public readonly bool Person;
            /// <summary>How fast the bus came at them, and which way (m/s).</summary>
            public readonly Vec3 Way;

            public BusBlow(EntityId who, bool person, Vec3 way)
            {
                Who = who;
                Person = person;
                Way = way;
            }
        }

        private readonly List<BusBlow> _busBlows = new List<BusBlow>();

        /// <summary>Everybody a bus has struck in the last step, for the bodies.</summary>
        public IReadOnlyList<BusBlow> BusBlows => _busBlows;

        private double _busTold = double.NegativeInfinity, _busStruck = double.NegativeInfinity, _busDue = double.PositiveInfinity;
        private readonly Dictionary<EntityId, double> _byBus = new Dictionary<EntityId, double>();
        private readonly List<EntityId> _underBus = new List<EntityId>();

        private void HeedBuses()
        {
            _busBlows.Clear();
            foreach (StreetTraffic.Bus bus in Traffic.Horns)
            {
                EmitNoise(bus.Vehicle.Position, StreetTraffic.HornNoise, "car horn");
                Events.Publish(new StreetSound(StreetSound.Horn, bus.Vehicle.Position));
            }
            bool due = Player != null && !Player.Vitals.IsDead && Traffic.BusComing <= StreetTraffic.BusWarns;
            if (!due) _busDue = double.PositiveInfinity;
            else if (double.IsPositiveInfinity(_busDue)) _busDue = Now;
            if (due && Now - _busTold > 10)
            {
                _busTold = Now;
                Events.Publish(new Notification("A bus is coming and will not stop: get out of its way.", Severity.Danger));
            }
            foreach (StreetTraffic.Bus bus in Traffic.Buses)
                if (bus.Near && Math.Abs(bus.Pose.Speed) >= ImpactRules.ShoveFrom) RunInto(bus);
        }

        // The infected do not know what a bus is.
        private void RunInto(StreetTraffic.Bus bus)
        {
            _underBus.Clear();
            Vec3 at = bus.Vehicle.Position;
            foreach (ZombieState z in World.Zombies.Values)
                if (!z.IsDead && !z.IsDown && Math.Abs(z.Position.X - at.X) < 6f && Math.Abs(z.Position.Z - at.Z) < 6f) _underBus.Add(z.Id);
            foreach (EntityId id in _underBus)
            {
                Vec3 body = World.Zombies[id].Position;
                if (!Traffic.BusAgainst(body, .3f, out StreetTraffic.Bus by, out _, out float closing) || by != bus || !AgainAfter(id)) continue;
                if (closing < ImpactRules.KnockFrom)
                    Zombies.Push(id, at, new HitImpact { Kind = HitKind.Shove, Force = ImpactRules.ShoveMetres });
                else
                {
                    Zombies.Damage(id, ImpactRules.Harm(closing), at, new HitImpact { Kind = HitKind.Blunt, Force = 1.6f, KnockdownChance = 1f, RunOver = true });
                    _busBlows.Add(new BusBlow(id, false, WayOf(bus)));
                }
            }
            _underBus.Clear();
            foreach (ColonistState c in World.Colonists.Values)
                if (c.Activity != ColonistActivity.Down && Math.Abs(c.Position.X - at.X) < 6f && Math.Abs(c.Position.Z - at.Z) < 6f) _underBus.Add(c.Id);
            foreach (EntityId id in _underBus)
                if (Traffic.BusAgainst(World.Colonists[id].Position, .2f, out StreetTraffic.Bus by, out _, out float closing) && by == bus &&
                    closing >= ImpactRules.KnockFrom && AgainAfter(id))
                {
                    Colony.DamageColonist(id, ImpactRules.Harm(closing) * .5f, "a bus");
                    _busBlows.Add(new BusBlow(id, true, WayOf(bus)));
                }
        }

        private static Vec3 WayOf(StreetTraffic.Bus bus) => bus.Pose.Ahead * bus.Pose.Speed;

        private bool AgainAfter(EntityId id)
        {
            if (_byBus.TryGetValue(id, out double last) && Now - last < 2 * ImpactRules.AgainSeconds) return false;
            if (_byBus.Count > 64) _byBus.Clear();
            _byBus[id] = Now;
            return true;
        }

        /// <summary>The bus has reached the survivor on foot. Whether it was a blow, and not only the flank or a crawling bumper.</summary>
        public bool StruckByBus(StreetTraffic.Bus bus, float closing)
        {
            if (Player == null || Player.Vitals.IsDead || closing < ImpactRules.KnockFrom || Now - _busStruck < 1.5) return false;
            _busStruck = Now;
            // Whoever steps right in front of it has had no warning: that is a fright and bruises, not the end.
            float warned = Now - _busDue >= 1.2 ? 1f : .3f;
            DamagePlayer(Math.Min(BusHarmMost, ImpactRules.Harm(closing) * .7f) * warned, "a bus", bus.Vehicle.Position);
            return true;
        }
    }
}
