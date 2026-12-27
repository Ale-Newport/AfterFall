using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// A found device (<see cref="ItemDefinition.Device"/>): what it does when it goes off and what sets it off. AFTERFALL
    /// keeps its workings abstract: devices are found, never made.
    /// </summary>
    public sealed class DeviceStats
    {
        /// <summary>blast (hurts everything in <see cref="Radius"/> once), fire (burns there for <see cref="Seconds"/>),
        /// smoke (hides the survivor from the infected's sight there) or noise (a lure heard <see cref="Radius"/> away).</summary>
        public string Effect { get; set; } = DeviceRules.Blast;

        /// <summary>timer (thrown, goes off <see cref="Fuse"/> seconds after it lands), sensor (set down, goes off when one
        /// of the infected comes close), remote (set down, goes off on a radio trigger) or clock (an alarm clock: set down,
        /// rings <see cref="Fuse"/> seconds later, then stops and waits to be picked up).</summary>
        public string Trigger { get; set; } = DeviceRules.Timer;

        public float Radius { get; set; } = 5f;

        /// <summary>How long fire, smoke and noise last; a blast is over at once.</summary>
        public float Seconds { get; set; }

        /// <summary>A thrown device's seconds from landing to going off (0: on landing, like a fire bottle); a clock's from being set down to ringing.</summary>
        public float Fuse { get; set; } = 3f;
    }

    /// <summary>The numbers and words of devices; <see cref="DeviceSystem"/> sets them off.</summary>
    public static class DeviceRules
    {
        public const string Blast = "blast", Fire = "fire", Smoke = "smoke", Noise = "noise";
        public const string Timer = "timer", Sensor = "sensor", Remote = "remote", Clock = "clock";

        /// <summary>The building a device is set down as, and the item that sets off remote ones.</summary>
        public const string PlacedDevice = "placed_device", RadioTrigger = "remote_crafted";

        /// <summary>A sensor device arms this long after it is set down, then goes off when one of the infected is this close.</summary>
        public const float ArmSeconds = 4f, SensorRange = 2.2f;

        /// <summary>A radio trigger reaches devices this far away.</summary>
        public const float RemoteRange = 60f;

        /// <summary>A blast's damage to the infected at its centre (a third of it at the edge) and to the survivor.</summary>
        public const float BlastDamage = 150f, BlastPlayerDamage = 80f;

        /// <summary>Fire's damage a second to the infected and to the survivor standing in it.</summary>
        public const float FireDps = 14f, FirePlayerDps = 8f;

        /// <summary>How far a blast is heard.</summary>
        public const float BlastHeard = 90f;

        /// <summary>Metres round a smoke bomb that are full of smoke at once; in about three seconds it fills all of its radius.</summary>
        public const float SmokeAtOnce = 1.3f, SmokeSpreads = 0.95f;

        /// <summary>Seconds before its end in which the smoke thins out; at its end one can see through it again.</summary>
        public const float SmokeThins = 6f;

        /// <summary>How far the smoke of a device has spread <paramref name="age"/> seconds after it went off.</summary>
        public static float SmokeReach(float radius, float age) =>
            age < 0f ? 0f : radius - Math.Max(0f, radius - SmokeAtOnce) * (float)Math.Exp(-age / SmokeSpreads);

        /// <summary>
        /// How thick it is, 1 at first. As it thins one sees farther into it (<see cref="SmokeField.Hides"/>): what is left at its end
        /// hides nothing any more and is gone a few seconds later.
        /// </summary>
        public static float SmokeThickness(float seconds, float age)
        {
            float late = (age - (seconds - SmokeThins)) / SmokeThins;
            return late <= 0f ? 1f : (float)Math.Exp(-2.3 * Math.Pow(late, 1.5));
        }

        /// <summary>Thinner than this it no longer chokes anybody.</summary>
        public const float SmokeChokes = 0.25f;

        /// <summary>How high it stands over the floor in the open.</summary>
        public static float SmokeHeight(float radius) => Math.Min(3.4f, Math.Max(1.9f, radius * 0.55f));

        public static readonly string[] Effects = { Blast, Fire, Smoke, Noise };
        public static readonly string[] Triggers = { Timer, Sensor, Remote, Clock };

        public static bool IsThrown(DeviceStats d) => d != null && d.Trigger == Timer;

        /// <summary>A blast's damage at <paramref name="distance"/> from its centre: full there, a third at the edge, none beyond.</summary>
        public static float BlastAt(float distance, float radius, float full) =>
            distance >= radius ? 0f : full * (1f - 0.67f * Math.Max(0f, distance) / Math.Max(0.1f, radius));

        public static string Describe(DeviceStats d)
        {
            string what;
            switch (d.Effect)
            {
                case Fire: what = $"bursts into flames {d.Radius:0.#} m across that burn for {d.Seconds:0} s"; break;
                case Smoke: what = $"pours out smoke {d.Radius:0.#} m around that the infected cannot see through for {d.Seconds:0} s"; break;
                case Noise: what = $"makes a racket heard {d.Radius:0} m away for {d.Seconds:0} s, a lure for the infected"; break;
                default: what = $"blasts the infected within {d.Radius:0.#} m, and you if you are that close, heard {BlastHeard:0} m away"; break;
            }
            switch (d.Trigger)
            {
                case Sensor: return $"Set it down: it arms after {ArmSeconds:0} s; when one of the infected comes within {SensorRange:0.#} m, it {what}.";
                case Remote: return $"Set it down: when a radio trigger within {RemoteRange:0} m sets it off, it {what}.";
                case Clock: return $"Set it down: {d.Fuse:0} s later it rings and {what}; then it stops, to be picked up and set again.";
                default: return d.Fuse <= 0f ? $"Throw it: it breaks where it lands and {what}." : $"Throw it: {d.Fuse:0} s after it lands it {what}.";
            }
        }

        /// <summary>The device stats of what <paramref name="s"/> was set down from, or null.</summary>
        public static DeviceStats StatsOf(ContentDatabase content, Structure s) =>
            s == null || string.IsNullOrEmpty(s.SourceItem) || !content.Items.TryGet(s.SourceItem, out ItemDefinition d) ? null : d.Device;

        /// <summary>Whether it is too late to pick a device up again: its fuse is lit, it is going off, or it is spent. An alarm clock may be picked up at any time, which stops it.</summary>
        public static bool TooLate(ContentDatabase content, Structure s) =>
            s != null && (s.FuseAt >= 0.0 || s.EndsAt >= 0.0) && StatsOf(content, s)?.Trigger != Clock;
    }

    /// <summary>A device went off at <see cref="Position"/> (the view's flash, flames or smoke).</summary>
    public sealed class DeviceWentOff : IGameEvent
    {
        public DeviceWentOff(EntityId structureId, string itemId, string effect, Vec3 position, float radius)
        {
            StructureId = structureId;
            ItemId = itemId;
            Effect = effect;
            Position = position;
            Radius = radius;
        }

        public EntityId StructureId { get; }
        public string ItemId { get; }
        public string Effect { get; }
        public Vec3 Position { get; }
        public float Radius { get; }
    }

    /// <summary>
    /// Devices in the world: a lit fuse counts down, a sensor waits for the infected, and one that goes off blasts, burns,
    /// smokes or makes noise, then is gone. Each device is a structure set down from its item (<see cref="Structure.FuseAt"/>,
    /// <see cref="Structure.ArmedAt"/> and <see cref="Structure.EndsAt"/> are saved with it).
    /// </summary>
    public sealed class DeviceSystem : ISimulationSystem
    {
        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly ZombieSystem _zombies;
        private readonly EventBus _bus;
        private readonly HashSet<EntityId> _ids = new HashSet<EntityId>();
        private readonly List<Structure> _live = new List<Structure>();
        private readonly List<EntityId> _gone = new List<EntityId>();

        /// <summary>Hurts the survivor (amount, source, where it came from).</summary>
        public Action<float, string, Vec3> DamagePlayer { get; set; }

        /// <summary>A noise the infected hear (position, radius, source).</summary>
        public Action<Vec3, float, string> EmitNoise { get; set; }

        /// <summary>The survivor's position, or null when there is none.</summary>
        public Func<Vec3?> PlayerPosition { get; set; }

        public DeviceSystem(WorldState world, ContentDatabase content, ZombieSystem zombies, EventBus bus)
        {
            _world = world;
            _content = content;
            _zombies = zombies;
            _bus = bus;
            foreach (Structure s in world.Structures.Values)
                if (DeviceRules.StatsOf(content, s) != null) _ids.Add(s.Id);
            bus?.Subscribe<BuildingPlaced>(e =>
            {
                if (e.DefId == DeviceRules.PlacedDevice && _world.Structures.TryGetValue(e.StructureId, out Structure s)) Track(s);
            });
        }

        public string Name => "Devices";

        private double Now => _world.Clock.ElapsedSeconds;

        /// <summary>
        /// Starts watching a device set down or thrown; a sensor arms <see cref="DeviceRules.ArmSeconds"/> later, and an alarm
        /// clock is set to ring <see cref="DeviceStats.Fuse"/> seconds from now.
        /// </summary>
        public void Track(Structure s)
        {
            DeviceStats d = DeviceRules.StatsOf(_content, s);
            if (d == null) return;
            if (s.ArmedAt <= 0.0) s.ArmedAt = Now + (d.Trigger == DeviceRules.Sensor ? DeviceRules.ArmSeconds : 0.0);
            if (_ids.Add(s.Id) && d.Trigger == DeviceRules.Clock && s.FuseAt < 0.0 && s.EndsAt < 0.0) s.FuseAt = Now + d.Fuse;
        }

        /// <summary>Sets off every remote device within <see cref="DeviceRules.RemoteRange"/> of <paramref name="from"/>.</summary>
        public int SetOffRemote(Vec3 from)
        {
            int n = 0;
            foreach (Structure s in Live())
            {
                DeviceStats d = DeviceRules.StatsOf(_content, s);
                if (d.Trigger != DeviceRules.Remote || s.FuseAt >= 0.0 || Vec3.Distance(s.Position, from) > DeviceRules.RemoteRange) continue;
                s.FuseAt = Now;
                n++;
            }
            return n;
        }

        /// <summary>Seconds between two looks whether the walls round a device stand by now.</summary>
        private const double LookEvery = 0.5;

        private ISmokeSpace _space;

        /// <summary>The walls and ceilings that hold smoke in; null (no presentation) for level open ground.</summary>
        public ISmokeSpace Space
        {
            get => _space;
            set
            {
                _space = value;
                // What was worked out without walls, or with others, is worked out again.
                foreach (Structure s in _world.Structures.Values)
                    if (s.Smoke != null && !s.Smoke.Settled) s.Smoke = null;
            }
        }

        /// <summary>Seconds since a device went off, or less than 0 for one that has not.</summary>
        public float AgeOf(Structure s, DeviceStats d) => s.EndsAt < 0.0 ? -1f : (float)Math.Max(0.0, Now - (s.EndsAt - Math.Max(0.5, d.Seconds)));

        /// <summary>
        /// Where the smoke of a device gets to, worked out as it goes off and kept with it (<see cref="Structure.Smoke"/>); null for
        /// one that does not smoke now. In a building far from the survivor the walls are not there yet: once they stand it is
        /// worked out again, for good.
        /// </summary>
        public SmokeField SmokeOf(Structure s)
        {
            DeviceStats d = DeviceRules.StatsOf(_content, s);
            if (d == null || d.Effect != DeviceRules.Smoke || s.EndsAt < 0.0 || Now >= s.EndsAt) return null;
            if (s.Smoke != null && !s.Smoke.Settled && _space != null && Now >= s.Smoke.NextLook)
            {
                s.Smoke.NextLook = Now + LookEvery;
                if (_space.Stands(s.Position)) s.Smoke = null;
            }
            return s.Smoke ??= new SmokeField(s.Position, d.Radius, DeviceRules.SmokeHeight(d.Radius), _space);
        }

        /// <summary>Height over the feet at which a body is lost in smoke or breathes it.</summary>
        private static readonly Vec3 Chest = new Vec3(0f, 1.2f, 0f);

        /// <summary>
        /// True when <paramref name="a"/> and <paramref name="b"/> (where two stand) cannot see each other for the smoke of devices
        /// between them or around either: the thin rims of two clouds hide as much together as the thick of one.
        /// </summary>
        public bool Obscures(Vec3 a, Vec3 b)
        {
            if (_ids.Count == 0) return false;
            float smoke = 0f;
            foreach (Structure s in Live())
            {
                if (s.EndsAt < 0.0) continue;
                DeviceStats d = DeviceRules.StatsOf(_content, s);
                if (d.Effect != DeviceRules.Smoke || DistanceToSegmentXZ(s.Position, a, b) >= d.Radius + SmokeField.Rim) continue;
                SmokeField f = SmokeOf(s);
                if (f == null) continue;
                float age = AgeOf(s, d);
                smoke += f.Metres(a + Chest, b + Chest, DeviceRules.SmokeReach(f.Radius, age), DeviceRules.SmokeThickness(d.Seconds, age), SmokeField.HidesAfter - smoke);
                if (smoke >= SmokeField.HidesAfter - 1e-3f) return true;
            }
            return false;
        }

        /// <summary>True when somebody who stands at <paramref name="p"/> breathes the smoke of a device.</summary>
        public bool SmokeAt(Vec3 p)
        {
            if (_ids.Count == 0) return false;
            foreach (Structure s in Live())
            {
                if (s.EndsAt < 0.0) continue;
                DeviceStats d = DeviceRules.StatsOf(_content, s);
                if (d.Effect != DeviceRules.Smoke || Vec3.DistanceXZ(s.Position, p) >= d.Radius) continue;
                SmokeField f = SmokeOf(s);
                if (f == null) continue;
                float age = AgeOf(s, d);
                if (DeviceRules.SmokeThickness(d.Seconds, age) >= DeviceRules.SmokeChokes && f.Holds(p + Chest, DeviceRules.SmokeReach(f.Radius, age))) return true;
            }
            return false;
        }

        /// <summary>Fire devices burning in the strip a fire extinguisher's burst covers (<see cref="ExtinguisherRules.InSpray"/>).</summary>
        public int FiresInSpray(Vec3 from, float yawDeg, float range) => Fires(from, yawDeg, range, false);

        /// <summary>Puts out the fire devices burning in the strip a burst covers: they are spent at once.</summary>
        public int PutOutFires(Vec3 from, float yawDeg, float range) => Fires(from, yawDeg, range, true);

        private int Fires(Vec3 from, float yawDeg, float range, bool putOut)
        {
            if (_ids.Count == 0) return 0;
            double now = Now;
            int n = 0;
            foreach (Structure s in Live())
            {
                if (s.EndsAt < 0.0 || now >= s.EndsAt) continue;
                DeviceStats d = DeviceRules.StatsOf(_content, s);
                if (d.Effect != DeviceRules.Fire || !ExtinguisherRules.InSpray(from, yawDeg, range, s.Position, Math.Min(d.Radius, 2f))) continue;
                if (putOut) s.EndsAt = now;
                n++;
            }
            if (putOut && n > 0) _world.MarkChanged();
            return n;
        }

        public void Tick(double dt)
        {
            if (_ids.Count == 0) return;
            double now = Now;
            _gone.Clear();
            foreach (Structure s in Live())
            {
                DeviceStats d = DeviceRules.StatsOf(_content, s);
                if (s.EndsAt < 0.0)
                {
                    if (s.FuseAt < 0.0 && d.Trigger == DeviceRules.Sensor && now >= s.ArmedAt && InfectedWithin(s.Position, DeviceRules.SensorRange)) s.FuseAt = now;
                    if (s.FuseAt >= 0.0 && now >= s.FuseAt) GoOff(s, d, now);
                    continue;
                }
                if (now >= s.EndsAt)
                {
                    if (d.Trigger == DeviceRules.Clock) StopRinging(s);
                    else _gone.Add(s.Id);
                    continue;
                }
                Burn(s, d, (float)dt, now);
            }
            foreach (EntityId id in _gone)
            {
                _ids.Remove(id);
                if (!_world.Structures.TryGetValue(id, out Structure s)) continue;
                _world.RemoveStructure(id);
                _bus?.Publish(new BuildingRemoved(id, s.DefId, "spent"));
            }
        }

        private List<Structure> Live()
        {
            _live.Clear();
            List<EntityId> stale = null;
            foreach (EntityId id in _ids)
            {
                if (_world.Structures.TryGetValue(id, out Structure s) && DeviceRules.StatsOf(_content, s) != null) _live.Add(s);
                else (stale ??= new List<EntityId>()).Add(id);
            }
            if (stale != null) foreach (EntityId id in stale) _ids.Remove(id);
            return _live;
        }

        private void GoOff(Structure s, DeviceStats d, double now)
        {
            s.EndsAt = now + Math.Max(0.5, d.Seconds);
            string name = Names.Common(_content.Items.NameOf(s.SourceItem));
            Vec3? player = PlayerPosition?.Invoke();
            float toPlayer = player.HasValue ? Vec3.Distance(player.Value, s.Position) : float.MaxValue;
            if (d.Effect == DeviceRules.Blast)
            {
                foreach (ZombieState z in new List<ZombieState>(_world.Zombies.Values))
                {
                    if (z.IsDead) continue;
                    float hurt = DeviceRules.BlastAt(Vec3.Distance(z.Position, s.Position), d.Radius, DeviceRules.BlastDamage);
                    if (hurt > 0f) _zombies.Damage(z.Id, hurt, s.Position, new HitImpact { Kind = HitKind.Blast, Force = 1.6f, KnockdownChance = 1f, Heavy = true });
                }
                float mine = DeviceRules.BlastAt(toPlayer, d.Radius, DeviceRules.BlastPlayerDamage);
                if (mine > 0f) DamagePlayer?.Invoke(mine, "the blast of a " + name, s.Position);
                EmitNoise?.Invoke(s.Position, DeviceRules.BlastHeard, "device");
            }
            else if (d.Effect == DeviceRules.Noise || d.Effect == DeviceRules.Fire)
            {
                EmitNoise?.Invoke(s.Position, d.Effect == DeviceRules.Noise ? d.Radius : 12f, "device");
            }
            _world.MarkChanged();
            _bus?.Publish(new DeviceWentOff(s.Id, s.SourceItem, d.Effect, s.Position, d.Radius));
            _bus?.Publish(new Notification(d.Effect == DeviceRules.Blast ? $"The {name} goes off." :
                d.Effect == DeviceRules.Fire ? $"The {name} bursts into flames." :
                d.Effect == DeviceRules.Smoke ? $"The {name} pours out smoke." : d.Trigger == DeviceRules.Clock ? $"The {name} rings." : $"The {name} starts its racket.",
                Severity.Info));
        }

        /// <summary>An alarm clock that has rung stops, and waits to be picked up and set again.</summary>
        private void StopRinging(Structure s)
        {
            s.EndsAt = -1.0;
            s.FuseAt = -1.0;
            _world.MarkChanged();
            _bus?.Publish(new Notification($"The {Names.Common(_content.Items.NameOf(s.SourceItem))} stops ringing.", Severity.Info));
        }

        private void Burn(Structure s, DeviceStats d, float dt, double now)
        {
            if (d.Effect == DeviceRules.Fire)
            {
                foreach (ZombieState z in new List<ZombieState>(_world.Zombies.Values))
                    if (!z.IsDead && Vec3.DistanceXZ(z.Position, s.Position) < d.Radius) _zombies.Damage(z.Id, DeviceRules.FireDps * dt, s.Position, new HitImpact { FromNobody = true });
                Vec3? player = PlayerPosition?.Invoke();
                if (player.HasValue && Vec3.DistanceXZ(player.Value, s.Position) < d.Radius)
                    DamagePlayer?.Invoke(DeviceRules.FirePlayerDps * dt, "the flames of a " + Names.Common(_content.Items.NameOf(s.SourceItem)), s.Position);
            }
            // A racket goes on, heard again each second it lasts.
            if (d.Effect == DeviceRules.Noise && Math.Floor(now) != Math.Floor(now - dt)) EmitNoise?.Invoke(s.Position, d.Radius, "device");
        }

        private bool InfectedWithin(Vec3 p, float range)
        {
            foreach (ZombieState z in _world.Zombies.Values)
                if (!z.IsDead && Vec3.DistanceXZ(z.Position, p) < range) return true;
            return false;
        }

        private static float DistanceToSegmentXZ(Vec3 p, Vec3 a, Vec3 b)
        {
            float abx = b.X - a.X, abz = b.Z - a.Z;
            float len2 = abx * abx + abz * abz;
            float t = len2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((p.X - a.X) * abx + (p.Z - a.Z) * abz) / len2));
            float dx = a.X + abx * t - p.X, dz = a.Z + abz * t - p.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
