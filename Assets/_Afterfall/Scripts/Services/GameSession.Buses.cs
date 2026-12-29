using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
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

        /// <summary>Where a bus has run into the vehicle the survivor sits in during the last step, and how fast it came at it (m/s, 0: nowhere).</summary>
        public Vec3 BusRamAt { get; private set; }
        public float BusRam { get; private set; }

        private double _busRammed = double.NegativeInfinity;
        private double _busTold = double.NegativeInfinity, _busStruck = double.NegativeInfinity, _busDue = double.PositiveInfinity;
        private readonly Dictionary<EntityId, double> _byBus = new Dictionary<EntityId, double>();
        private readonly List<EntityId> _underBus = new List<EntityId>();

        private void HeedBuses()
        {
            _busBlows.Clear();
            BusRam = 0f;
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
                if (bus.Near && Math.Abs(bus.Pose.Speed) >= ImpactRules.ShoveFrom)
                {
                    RunInto(bus);
                    Ram(bus);
                }
        }

        // The scene pushes the survivor's vehicle out of its way, and sees no more of the blow than what that vehicle brings itself:
        // the bus has a place for every moment, and no momentum.
        private void Ram(StreetTraffic.Bus bus)
        {
            VehicleState v = Vehicles.Current;
            if (v == null || Now - _busRammed < 1.5 || Math.Abs(v.Position.Y - bus.Vehicle.Position.Y) > 2.6f) return;
            Vec3 way = bus.Pose.Ahead * (bus.Pose.Speed < 0f ? -1f : 1f), to = v.Position - bus.Vehicle.Position;
            float halfWidth = FleetRules.HalfWidth(v.DefId), halfLength = FleetRules.HalfLength(v.DefId), along = to.X * way.X + to.Z * way.Z, aside = to.X * way.Z - to.Z * way.X;
            const float reach = .15f;
            if (along <= 0f || Math.Abs(along) > 12f || !FleetRules.Touch(v.Position, v.Yaw, halfWidth + reach, halfLength + reach, bus.Vehicle.Position, bus.Vehicle.Yaw, StreetTraffic.BusHalfWidth, StreetTraffic.BusHalfLength)) return;
            // Its nose, not its flank: the corner of the vehicle that is nearest to it is before the bus.
            double yaw = v.Yaw * Math.PI / 180;
            var ahead = new Vec3((float)Math.Sin(yaw), 0f, (float)Math.Cos(yaw));
            float cos = ahead.X * way.X + ahead.Z * way.Z, sin = ahead.X * way.Z - ahead.Z * way.X;
            float deep = StreetTraffic.BusHalfLength + Math.Abs(cos) * halfLength + Math.Abs(sin) * halfWidth - along;
            float wide = StreetTraffic.BusHalfWidth + Math.Abs(sin) * halfLength + Math.Abs(cos) * halfWidth - Math.Abs(aside);
            float comes = Math.Abs(bus.Pose.Speed) - Math.Max(0f, Vehicles.CurrentSpeed * cos);
            if (deep > wide + .4f || comes < 4f) return;
            _busRammed = Now;
            // Where the two meet, in the frame of the vehicle.
            Vec3 nose = bus.Vehicle.Position + way * StreetTraffic.BusHalfLength + new Vec3(way.Z, 0f, -way.X) * Math.Clamp(aside, -StreetTraffic.BusHalfWidth, StreetTraffic.BusHalfWidth) - v.Position;
            var mark = new Vec3(Math.Clamp(nose.X * ahead.Z - nose.Z * ahead.X, -halfWidth, halfWidth), .7f, Math.Clamp(nose.X * ahead.X + nose.Z * ahead.Z, -halfLength, halfLength));
            Vehicles.ReportCrash(v.Id, comes, mark);
            BusRam = comes;
            BusRamAt = v.Position + new Vec3(ahead.Z, 0f, -ahead.X) * mark.X + ahead * mark.Z + new Vec3(0f, mark.Y, 0f);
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
                    // One that is thrown flies on its own (the body in the scene): it is not pushed besides.
                    Zombies.Damage(id, ImpactRules.Harm(closing), at, new HitImpact
                    {
                        Kind = HitKind.Blunt, Force = ImpactRules.BlowAt(closing) == BodyBlow.Throw ? 0f : 1.6f, KnockdownChance = 1f, RunOver = true
                    });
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
                    if (World.Colonists.TryGetValue(id, out ColonistState c) && c.Activity == ColonistActivity.Down)
                    {
                        c.Fall = ImpactRules.FallAt(closing);
                        c.FellForward = CorpseRules.FallsOnFace(c.Yaw, c.Position - at);
                    }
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
