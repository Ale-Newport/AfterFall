using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    // The service buses among the traffic. A bus keeps its timetable whatever happens, so everybody else minds it: drivers see
    // where it will be in the next seconds and wait, follow it or move aside, walkers let it pass, and it swings a little out of
    // its lane around what stands at the kerb. It sounds its horn at whoever is in its way.
    public sealed partial class StreetTraffic
    {
        /// <summary>A service bus on its way.</summary>
        public sealed class Bus
        {
            public TransitLine Line { get; }

            /// <summary>Where it stands, for whoever looks at vehicles. It belongs to no save.</summary>
            public VehicleState Vehicle { get; }

            /// <summary>Whether it is near enough to the survivor to be minded, and drawn where <see cref="Pose"/> says.</summary>
            public bool Near { get; internal set; }

            /// <summary>Where it is now, with what it makes room for.</summary>
            public BusPose Pose { get; internal set; }

            /// <summary>The way it points now, with the slope of the road.</summary>
            public Vec3 Nose { get; internal set; }

            /// <summary>Whether its line has ended: it stands at a stop for good.</summary>
            public bool Ended { get; internal set; }

            /// <summary>When it last sounded its horn.</summary>
            public double HornAt { get; internal set; } = double.NegativeInfinity;

            /// <summary>How far to the right of its plan it is now (left: below 0), and how fast that grows (m, m/s).</summary>
            public float Swing { get; internal set; }
            internal float Sway;

            // When it was last stepped, and what of it a save keeps.
            internal double SeenAt = double.NegativeInfinity;
            internal readonly string SwingKey, SwayKey, HornKey;

            // Look by look: where the plan has it, in metres of the way too; how far to the left and to the right it should be there,
            // and may be to the left at most; where it will be, and how far aside that is.
            internal readonly BusPose[] Plan = new BusPose[Sees + SwingLooks], Track = new BusPose[Sees];
            internal readonly float[] Metres = new float[Sees + SwingLooks], Left = new float[Sees + SwingLooks], Right = new float[Sees + SwingLooks], Most = new float[Sees + SwingLooks];
            internal readonly float[] Swings = new float[Sees];

            internal Bus(TransitLine line)
            {
                Line = line;
                Vehicle = line.CreateVehicle();
                SwingKey = SavedAs + "swing:" + line.Key;
                SwayKey = SavedAs + "sway:" + line.Key;
                HornKey = SavedAs + "horn:" + line.Key;
            }
        }

        /// <summary>How the keys begin under which a save keeps what a bus is doing (<see cref="WorldState.TrafficDelays"/>).</summary>
        public const string SavedAs = "bus:";

        public sealed partial class Car
        {
            /// <summary>Where it makes room for a bus: metres to the right of its lane, or NaN while no bus is in its way.</summary>
            internal float BusSide = float.NaN;

            /// <summary>
            /// Metres it has pulled over: further to the right than its own half of the road, which it keeps to anyway. Whoever makes
            /// room for a bus counts from the round, for there the bus gives its share as well, also where the own half is room enough.
            /// </summary>
            internal float PulledOver => BusSide > 0f ? Side : Side - Right;
        }

        /// <summary>How far ahead everybody looks for a bus: so many looks, half a second apart.</summary>
        private const int Looks = 21;

        /// <summary>As many looks as a whole turn takes: nobody waits where the end of it comes by.</summary>
        private const int Sees = 36;
        private const double LookSeconds = .5;

        /// <summary>From how far a bus is minded, and how far a driver looks for one (m).</summary>
        private const float BusSeen = 420f, BusMinded = 125f;

        /// <summary>From how far before the end of its line drivers know that a bus is going to turn there (m).</summary>
        private const float TurnSeen = 40f;

        /// <summary>How far the bus leaves its lane at most: to the left around what stands at the kerb, and to the right.</summary>
        public const float SwingLeft = 1.9f, SwingRight = .6f;

        /// <summary>
        /// It moves aside at most this share of the way it goes ahead, this fast (m/s), and with so much of a push for its speed (1/s)
        /// and at all (m/s²). It looks so many looks ahead for it.
        /// </summary>
        private const float SwingShare = .25f, SwingPace = 2f, SwingEase = .6f, SwingPush = 3f;
        private const int SwingLooks = 3;

        /// <summary>How far it swings out for a car that has pulled over for it, and how far a driver swings around a standing bus.</summary>
        private const float SwingForCar = 1f, PassBus = 1.9f;

        /// <summary>Half the width and length of a bus (m).</summary>
        public const float BusHalfWidth = BusRun.HalfWidth, BusHalfLength = BusRun.HalfLength;

        /// <summary>Seconds before a bus is there that it sounds its horn at whoever stands in its way, and between two of them.</summary>
        public const float BusWarns = 4.5f, BusHornPause = 2.6f;

        private readonly List<Bus> _buses = new List<Bus>();
        private OutbreakTimeline _service;
        private readonly Vec3[] _laneAt = new Vec3[Looks], _laneWay = new Vec3[Looks];
        private readonly float[] _laneMetres = new float[Looks];

        /// <summary>The buses of the coast, near and far.</summary>
        public IReadOnlyList<Bus> Buses => _buses;

        /// <summary>Seconds until a bus reaches the place where the survivor stands; infinite while none is coming.</summary>
        public float BusComing { get; private set; } = float.PositiveInfinity;

        /// <summary>Buses that sounded their horns in the last step.</summary>
        public IReadOnlyList<Bus> Horns => _horns;
        private readonly List<Bus> _horns = new List<Bus>();

        // What stands near the bus that is looked at just now.
        private readonly List<Standing> _beside = new List<Standing>();
        private readonly List<Car> _besideCars = new List<Car>();

        /// <summary>The time a bus is shown at: now, until its line has ended.</summary>
        private double ServiceTime(TransitLine line, double now) =>
            _service == null ? now : line.Until(_service.LineEndsAt(line.From.Position, line.To.Position), now);

        // What a save has kept of a bus that somebody saw.
        private void RestoreBuses()
        {
            foreach (Bus bus in _buses)
            {
                bus.SeenAt = _world.Clock.ElapsedSeconds;
                if (_world.TrafficDelays.TryGetValue(bus.HornKey, out double horn)) bus.HornAt = horn;
                if (_world.TrafficDelays.TryGetValue(bus.SwingKey, out double swing)) bus.Swing = Math.Clamp((float)swing, -SwingLeft, SwingRight);
                if (_world.TrafficDelays.TryGetValue(bus.SwayKey, out double sway)) bus.Sway = Math.Clamp((float)sway, -SwingPace, SwingPace);
            }
        }

        private void KeepBus(Bus bus, double now)
        {
            if (bus.Swing != 0f || bus.Sway != 0f)
            {
                _world.TrafficDelays[bus.SwingKey] = bus.Swing;
                _world.TrafficDelays[bus.SwayKey] = bus.Sway;
            }
            else if (_world.TrafficDelays.Remove(bus.SwingKey)) _world.TrafficDelays.Remove(bus.SwayKey);
            if (double.IsNegativeInfinity(bus.HornAt) || now - bus.HornAt < BusHornPause) return;
            bus.HornAt = double.NegativeInfinity;
            _world.TrafficDelays.Remove(bus.HornKey);
        }

        private void StepBuses(Vec3 eye, double now)
        {
            _horns.Clear();
            BusComing = float.PositiveInfinity;
            foreach (Bus bus in _buses)
            {
                double at = ServiceTime(bus.Line, now);
                BusPose plan = bus.Line.Pose(at);
                bus.Near = Math.Abs(plan.At.X - eye.X) < BusSeen && Math.Abs(plan.At.Z - eye.Z) < BusSeen;
                if (!bus.Near)
                {
                    bus.Swing = bus.Sway = 0f;
                    KeepBus(bus, now);
                    bus.SeenAt = double.NegativeInfinity;
                    continue;
                }
                bus.Ended = at < now;
                for (int k = 0; k < bus.Plan.Length; k++) bus.Plan[k] = k == 0 || bus.Ended ? plan : bus.Line.Pose(at + k * LookSeconds);
            }
            foreach (Bus bus in _buses)
            {
                if (!bus.Near) continue;
                LookBeside(bus.Plan[0].At);
                FindRoom(bus);
                // Seen for the first time, or after a jump in time, it is where it should be.
                double since = now - bus.SeenAt;
                if (since < 0 || since > 2)
                {
                    bus.Swing = Wanted(bus, 0);
                    bus.Sway = 0f;
                }
                else
                {
                    float swing = bus.Swing, sway = bus.Sway;
                    Sway(ref swing, ref sway, Wanted(bus, 0), bus.Plan[0], (float)since);
                    bus.Swing = swing;
                    bus.Sway = sway;
                }
                bus.SeenAt = now;
                float side = bus.Swing, pace = bus.Sway;
                for (int k = 0; k < Sees; k++)
                {
                    if (k > 0) Sway(ref side, ref pace, Wanted(bus, k - 1), bus.Plan[k], (float)LookSeconds);
                    bus.Swings[k] = side;
                    bus.Track[k] = Aside(bus.Plan[k], side, pace);
                }
                bus.Pose = bus.Track[0];
                bus.Nose = bus.Line.Stand(bus.Pose, bus.Vehicle);
                KeepBus(bus, now);
                if (Math.Abs(bus.Pose.Speed) < .3f) continue;
                bool inWay = WarnSurvivor(bus, eye);
                inWay |= Startle(bus);
                if (inWay && now - bus.HornAt >= BusHornPause)
                {
                    bus.HornAt = _world.TrafficDelays[bus.HornKey] = now;
                    _horns.Add(bus);
                }
                Vec3 ahead = bus.Pose.Ahead * (bus.Pose.Speed < 0f ? -1f : 1f);
                if (Math.Abs(bus.Pose.Speed) >= ImpactRules.KnockFrom &&
                    TryInPath(bus.Vehicle.Position, ahead, BusRun.HalfWidth + .1f, BusRun.HalfLength + .1f, 0f, out int key, out _))
                    RunOver(key, bus.Vehicle.Position, ahead * Math.Abs(bus.Pose.Speed));
            }
        }

        /// <summary>
        /// Whoever is on foot where the bus will be hears the horn and jumps aside. Its way is known: nobody jumps who stands beside
        /// a turning bus, or before one that is about to stop at its light. Returns whether there was anybody.
        /// </summary>
        private bool Startle(Bus bus)
        {
            if (_fall == null) return false;
            const float clear = BusRun.HalfWidth + .7f;
            bool any = false;
            foreach (District area in _near)
            {
                if (!area.OnStreet) continue;
                int look = Reaches(bus, area.Position);
                if (look < 0) continue;
                any = true;
                BusPose there = bus.Track[look];
                if (look > 0) Leap(Alarm(area, Ground(area.Position), there.At, 0f), there.At, there.Ahead, clear);
            }
            foreach (StreetPerson p in _fall.People)
            {
                int look = p.Alive ? Reaches(bus, p.At) : -1;
                if (look < 0) continue;
                any = true;
                if (look == 0 || p.Mood == StreetMood.Flee) continue;
                BusPose there = bus.Track[look];
                p.Threat = there.At;
                Leap(p, there.At, there.Ahead, clear);
            }
            return any;
        }

        // In how many looks somebody on foot is under the bus, or -1.
        private static int Reaches(Bus bus, Vec3 at)
        {
            for (int k = 0; k * LookSeconds <= BusWarns; k++)
            {
                BusPose p = bus.Track[k];
                if (Math.Abs(p.At.X - at.X) < 8f && Math.Abs(p.At.Z - at.Z) < 8f &&
                    FleetRules.Touch(at, 0f, .3f, .3f, p.At, p.Yaw, BusRun.HalfWidth + .2f, BusRun.HalfLength + 1f)) return k;
            }
            return -1;
        }

        private void LookBeside(Vec3 middle)
        {
            const float reach = 112f;
            _beside.Clear();
            _besideCars.Clear();
            foreach (Standing s in _parked)
                if (Math.Abs(s.At.X - middle.X) < reach && Math.Abs(s.At.Z - middle.Z) < reach) _beside.Add(s);
            foreach (Car car in _running) if (PulledOver(car, middle, reach)) _besideCars.Add(car);
            foreach (Car car in _cars) if (PulledOver(car, middle, reach)) _besideCars.Add(car);
        }

        private static bool PulledOver(Car car, Vec3 middle, float reach) =>
            car.PulledOver > .1f && Math.Abs(car.Vehicle.Position.X - middle.X) < reach && Math.Abs(car.Vehicle.Position.Z - middle.Z) < reach;

        /// <summary>Whether the survivor is where the bus will be within seconds, on foot or in a vehicle.</summary>
        private bool WarnSurvivor(Bus bus, Vec3 eye)
        {
            if (Math.Abs(eye.Y - bus.Vehicle.Position.Y) > 3f) return false;
            // On foot as wide as they are: at the edge of the kerb the flank only passes them.
            float half = .35f, length = .35f, yaw = 0f, pace = _going.Magnitude;
            bool drives = _world.Player.InVehicle;
            if (drives)
            {
                if (!_world.Vehicles.TryGetValue(_world.Player.VehicleId, out VehicleState v)) return false;
                half = FleetRules.HalfWidth(v.DefId);
                length = FleetRules.HalfLength(v.DefId);
                yaw = v.Yaw;
            }
            // Whoever drives will not be here any more, but further on: with the traffic nobody is in the way. That is a guess round every
            // bend, so not far ahead. On foot both places count.
            bool rolls = drives && pace > 2f;
            for (int k = 0; k * LookSeconds <= (rolls ? 3 : BusWarns); k++)
            {
                BusPose p = bus.Track[k];
                Vec3 then = eye + _going * (float)Math.Min(k * LookSeconds, rolls ? 3 : 2.5);
                if (!InWay(then) && (rolls || !InWay(eye))) continue;
                bool InWay(Vec3 at) => Vec3.DistanceXZ(p.At, at) < 8f && FleetRules.Touch(at, yaw, half, length, p.At, p.Yaw, BusRun.HalfWidth, BusRun.HalfLength + 1.6f);
                BusComing = Math.Min(BusComing, (float)(k * LookSeconds));
                return true;
            }
            return false;
        }

        /// <summary>A place of the plan with the bus so far to the right of it. The nose leads the way out and back.</summary>
        private static BusPose Aside(BusPose pose, float swing, float sway)
        {
            if (swing == 0f && sway == 0f) return pose;
            Vec3 ahead = pose.Ahead;
            pose.At += new Vec3(ahead.Z, 0f, -ahead.X) * swing;
            pose.Yaw += (float)(Math.Atan2(sway, Math.Max(2f, Math.Abs(pose.Speed))) * 180 / Math.PI);
            return pose;
        }

        /// <summary>How far aside a bus has to be from a look on: the furthest of that look and the next ones, with room for whoever comes the other way.</summary>
        private static float Wanted(Bus bus, int look)
        {
            float wanted = 0f, most = SwingLeft;
            for (int k = look; k <= look + SwingLooks; k++)
            {
                most = Math.Min(most, bus.Most[k]);
                float here = Math.Clamp(bus.Right[k] - bus.Left[k], -SwingLeft, SwingRight) * bus.Plan[k].Free;
                if (k < look + SwingLooks && Math.Abs(here) > Math.Abs(wanted)) wanted = here;
            }
            return Math.Max(wanted, -most);
        }

        /// <summary>
        /// Steers aside for so many seconds. What stands beside the road may come and go at once, the bus may not: it moves aside
        /// only as it moves ahead, and stands still where it stands.
        /// </summary>
        private static void Sway(ref float swing, ref float sway, float wanted, in BusPose pose, float dt)
        {
            float pace = Math.Min(SwingPace, SwingShare * Math.Abs(pose.Speed)), off = wanted - swing;
            if (wanted == 0f && Math.Abs(off) < .01f && Math.Abs(sway) < .05f)
            {
                swing = sway = 0f;
                return;
            }
            // As fast as it can still be braked in time.
            float push = Math.Min(SwingPush, SwingEase * Math.Abs(pose.Speed)), to = Math.Min(pace, (float)Math.Sqrt(1.4f * push * Math.Abs(off))) * Math.Sign(off);
            if (dt > 0f && Math.Abs(to) * dt > Math.Abs(off)) to = off / dt;
            sway = Math.Clamp(sway + Math.Clamp(to - sway, -push * dt, push * dt), -pace, pace);
            // Straight again where it stops and where it turns.
            swing = Math.Clamp(swing + sway * dt, -SwingLeft * pose.Free, SwingRight * pose.Free);
        }

        /// <summary>
        /// Metres to the left and to the right of its lane that keep a bus clear of what stands beside it, look by look. What counts is
        /// where it comes by: round a corner a car at the kerb seems to stand on the other side of the road.
        /// </summary>
        private void FindRoom(Bus bus)
        {
            for (int k = 0; k < bus.Plan.Length; k++)
            {
                bus.Metres[k] = k == 0 ? 0f : bus.Metres[k - 1] + Vec3.DistanceXZ(bus.Plan[k - 1].At, bus.Plan[k].At);
                bus.Left[k] = bus.Right[k] = 0f;
                bus.Most[k] = SwingLeft;
            }
            if (bus.Ended) return;
            foreach (Standing s in _beside) Room(bus, s.At, s.Yaw, s.HalfWidth, s.HalfLength, 1f, SwingLeft);
            // A driver who has pulled over gets some room, and more who can go no further.
            foreach (Car car in _besideCars)
                Room(bus, car.Vehicle.Position, car.Vehicle.Yaw, car.HalfWidth, car.HalfLength, Math.Min(1f, (car.PulledOver - .1f) / .4f),
                    SwingForCar + (SwingLeft - SwingForCar) * Math.Clamp((car.Side - 1.6f) / .8f, 0f, 1f), car);
            foreach (Bus other in _buses)
            {
                if (other == bus || !other.Near || Vec3.DistanceXZ(other.Plan[0].At, bus.Plan[0].At) > 2f * BusMinded) continue;
                int stands = other.Plan[0].AtStop ? 0 : other.Plan[bus.Plan.Length - 1].AtStop ? bus.Plan.Length - 1 : -1;
                if (stands >= 0) Room(bus, other.Plan[stands].At, other.Plan[stands].Yaw, BusRun.HalfWidth, BusRun.HalfLength, 1f, SwingLeft);
                for (int k = 0; k < bus.Plan.Length; k++)
                {
                    // Not into one that comes the other way.
                    BusPose pose = bus.Plan[k], b = other.Plan[k];
                    float x = b.At.X - pose.At.X, z = b.At.Z - pose.At.Z;
                    if (b.AtStop || Math.Abs(x) > 22f || Math.Abs(z) > 22f) continue;
                    Vec3 ahead = pose.Ahead, on = b.Ahead;
                    float aside = z * ahead.X - x * ahead.Z + other.Swing;
                    if (on.X * ahead.X + on.Z * ahead.Z < -.5f && aside > 0f) bus.Most[k] = Math.Min(bus.Most[k], Math.Max(0f, aside - 2f * BusRun.HalfWidth - .25f));
                }
            }
        }

        private static void Room(Bus bus, Vec3 thing, float yaw, float halfWidth, float halfLength, float share, float most, Car car = null)
        {
            int at = -1;
            float least = 11f * 11f;
            for (int k = 0; k < bus.Plan.Length; k++)
            {
                float dx = thing.X - bus.Plan[k].At.X, dz = thing.Z - bus.Plan[k].At.Z, d = dx * dx + dz * dz;
                if (d >= least) continue;
                least = d;
                at = k;
            }
            if (at < 0) return;
            Vec3 ahead = bus.Plan[at].Ahead, way = BusRun.Along(yaw);
            if (car != null && car.Forward.X * ahead.X + car.Forward.Z * ahead.Z < .7f) return;
            float x = thing.X - bus.Plan[at].At.X, z = thing.Z - bus.Plan[at].At.Z, along = x * ahead.X + z * ahead.Z, aside = x * ahead.Z - z * ahead.X;
            float cos = Math.Abs(way.X * ahead.X + way.Z * ahead.Z), sin = Math.Abs(way.X * ahead.Z - way.Z * ahead.X);
            float wide = cos * halfWidth + sin * halfLength, deep = cos * halfLength + sin * halfWidth;
            // On which side it stands decides on which side it is passed.
            bool onRight = aside > -.35f;
            float need = BusRun.HalfWidth + wide + .3f - Math.Abs(aside) * (onRight == aside >= 0f ? 1f : -1f);
            if (need <= 0f) return;
            need = Math.Min(need, most) * share;
            float[] side = onRight ? bus.Left : bus.Right;
            for (int k = 0; k < bus.Plan.Length; k++)
            {
                float gap = Math.Abs(bus.Metres[at] + along - bus.Metres[k]) - BusRun.HalfLength - deep;
                if (gap >= 11f) continue;
                float near = Math.Clamp((11f - gap) / 10f, 0f, 1f);
                side[k] = Math.Max(side[k], need * near * near * (3f - 2f * near));
            }
        }

        /// <summary>
        /// Whether a bus that moves is against somebody who takes so much room at a place. <paramref name="aside"/> is the shortest
        /// way out from under it, all of it, and <paramref name="closing"/> how fast it comes at them: 0 along its flank.
        /// </summary>
        public bool BusAgainst(Vec3 at, float radius, out Bus bus, out Vec3 aside, out float closing)
        {
            aside = default;
            closing = 0f;
            foreach (Bus b in _buses)
            {
                bus = b;
                if (!b.Near || Math.Abs(b.Pose.Speed) < .05f) continue;
                Vec3 middle = b.Vehicle.Position, ahead = b.Pose.Ahead * (b.Pose.Speed < 0f ? -1f : 1f), side = new Vec3(ahead.Z, 0f, -ahead.X);
                float x = at.X - middle.X, z = at.Z - middle.Z, along = x * ahead.X + z * ahead.Z, right = x * side.X + z * side.Z;
                float wide = BusRun.HalfWidth + radius - Math.Abs(right), deep = BusRun.HalfLength + radius - along;
                if (wide <= 0f || deep <= 0f || along <= -BusRun.HalfLength - radius || Math.Abs(at.Y - middle.Y) > 2.6f) continue;
                // Before the end that leads they are struck; beside it they are only brushed.
                bool struck = deep < 1f + radius && deep < wide + .4f;
                aside = struck ? ahead * (deep + .02f) : side * ((right >= 0f ? 1f : -1f) * (wide + .02f));
                closing = struck ? Math.Abs(b.Pose.Speed) : 0f;
                return true;
            }
            bus = null;
            return false;
        }

        // ------------------------------------------------------------------ those who mind it

        /// <summary>Whether a bus comes over a crossing before somebody who sets off now is across.</summary>
        private bool BusBound(District area)
        {
            foreach (Bus bus in _buses)
            {
                if (!bus.Near || Vec3.DistanceXZ(bus.Pose.At, area.A) > 110f) continue;
                for (int k = 0; k < Looks - 2; k++)
                    if (area.BlockedBy(bus.Track[k].At, BusRun.HalfLength - FleetRules.PlainHalf)) return true;
            }
            return false;
        }

        /// <summary>Whether a place at the kerb is where a bus stands or turns round.</summary>
        private bool AtBusStop(Vec3 spot)
        {
            foreach (Bus bus in _buses)
            {
                if (!bus.Near) continue;
                BusRun run = bus.Line.Run;
                if (Vec3.DistanceXZ(run.A.Stand, spot) < 16f || Vec3.DistanceXZ(run.B.Stand, spot) < 16f) return true;
            }
            return false;
        }

        /// <summary>What a driver does about the buses around: nothing, follow, pass, wait, or make room (<see cref="Car.BusSide"/>).</summary>
        private void MindBuses(Car car, double now, double dt)
        {
            car.BusSide = float.NaN;
            Vec3 at = car.Vehicle.Position;
            bool looked = false;
            foreach (Bus bus in _buses)
            {
                if (!bus.Near || Vec3.DistanceXZ(bus.Pose.At, at) > BusMinded) continue;
                if (!looked) LookAhead(car, now);
                looked = true;
                MindBus(car, bus, now, dt);
            }
        }

        // Where the car would be, look by look, if nothing held it.
        private void LookAhead(Car car, double now)
        {
            double t = car.Slot < Capacity ? now + car.Phase - car.Delay : car.Cursor;
            float gone = 0f, before = car.Metres;
            for (int j = 0; j < Looks; j++)
            {
                Vec3 p = car.Route.Sample(t + j * LookSeconds, out _laneWay[j], out float metres);
                gone += (metres - before + car.Route.Length) % car.Route.Length;
                before = metres;
                _laneMetres[j] = j == 0 ? 0f : gone;
                _laneAt[j] = p;
            }
        }

        // The box of a car on its lane at one look, so far to the right of it, against the bus at another. Between two looks both go on.
        private bool Meets(Car car, int j, float side, in BusPose bus) => Meets(car, _laneAt[j], _laneWay[j], side, bus, 1f);

        private static bool Meets(Car car, Vec3 at, Vec3 way, float side, in BusPose bus, float more)
        {
            float x = at.X + way.Z * side, z = at.Z - way.X * side;
            if (Math.Abs(x - bus.At.X) > 9.5f || Math.Abs(z - bus.At.Z) > 9.5f) return false;
            return FleetRules.Touch(new Vec3(x, 0f, z), BusRun.YawOf(way), car.HalfWidth + .1f, car.HalfLength + more, bus.At, bus.Yaw, BusRun.HalfWidth + .1f, BusRun.HalfLength + more);
        }

        private void MindBus(Car car, Bus bus, double now, double dt)
        {
            Vec3 to = bus.Pose.At - car.Vehicle.Position;
            float before = to.X * car.Forward.X + to.Z * car.Forward.Z, beside = to.X * car.Forward.Z - to.Z * car.Forward.X;
            float both = BusRun.HalfLength + car.HalfLength;
            if (Math.Abs(before) < both + .6f && Math.Abs(beside) > 1.2f && Math.Abs(beside) < 5f && !bus.Pose.Turning && Cosine(car.Forward, bus.Pose) > .6f)
            {
                SideBySide(car, bus, before, beside, dt);
                return;
            }

            // Nobody drives into its circle while it turns round. Whoever is there already, or cannot stop before it, sees how to get out of its way.
            if (bus.Pose.Turning || bus.Track[6].Turning)
            {
                const float seen = 60f;
                float place = OffTheTurn(car, bus, seen, out bool inside);
                if (!inside && place < seen && place + 1f >= car.Speed * car.Speed / 16f)
                {
                    car.Brake(place);
                    // One that is only about to turn is still before them, or beside them.
                    if (bus.Pose.Turning && place < 12f) return;
                }
            }

            // Held up by something else it stays about where it is, and whoever comes reaches it there. If nobody does, or it
            // rolls, what counts is where it will be.
            bool held = car.Hold > .05 || car.Speed < 3f;
            int mine = -1, its = -1;
            float right = 0f, left = 0f, over = 0f;
            bool cuts = false;
            for (int look = held ? 0 : 1; look < 2 && mine < 0; look++)
                for (int j = 0; j < (look == 0 ? 1 : Looks); j++)
                    for (int k = look == 0 ? 0 : Math.Max(0, j - 1); k < (look == 0 ? Looks : Math.Min(Looks, j + 3)); k++)
                    {
                        BusPose p = bus.Track[k];
                        // On its lane or where it is now: once aside, it stays there until the bus has passed.
                        if (!Meets(car, j, 0f, p) && (car.Side == 0f || !Meets(car, j, car.Side, p))) continue;
                        if (mine < 0) (mine, its) = (j, k);
                        Vec3 way = _laneWay[j], delta = p.At - _laneAt[j];
                        float cos = Cosine(way, p);
                        if (Crosses(p, cos))
                        {
                            cuts = true;
                            continue;
                        }
                        // Metres from the car's lane to the middle of the bus, to the right.
                        float lane = delta.X * way.Z - delta.Z * way.X, clear = Room(car, cos);
                        if (cos < 0f) over = Math.Max(over, lane + clear + .2f);
                        else
                        {
                            // Whoever is overtaken does not count on the metre the bus gives way: that is for one who has pulled over.
                            right = Math.Max(right, lane - bus.Swings[k] + clear - SwingForCar);
                            left = Math.Max(left, clear - lane + bus.Swings[k]);
                        }
                    }
            if (mine < 0) return;

            BusPose there = bus.Track[its];
            Vec3 on = _laneWay[mine], off = there.At - _laneAt[mine];
            float same = Cosine(on, there), ahead = off.X * on.X + off.Z * on.Z;
            bool along = Cosine(car.Forward, bus.Pose) > .75f;
            if (Crosses(there, same))
            {
                if (WaitFor(car, bus)) return;
                // Before a corner with the bus close behind there is no place left but the kerb.
                if (along && before < 0f) MakeRoom(car, beside + car.Side - bus.Swings[0] + Room(car, 1f) - SwingForCar, its, dt);
                else StopShort(car, bus);
            }
            else if (same < 0f)
            {
                if (over > 0f && its <= 10) Aside(car, Math.Max(car.Right, Math.Min(over, 2.2f)));
                // Room for it here is no leave to turn off right before it further on, nor into its flank.
                if ((cuts || held) && !WaitFor(car, bus)) StopShort(car, bus);
            }
            else if (ahead > 0f)
            {
                // Behind it. Round a corner the way to it is longer than it looks.
                float room = (along && before > 0f ? before : _laneMetres[mine] + ahead) - both;
                bool stands = bus.Pose.AtStop && (bus.Ended || bus.Track[14].AtStop);
                if (!stands || left > PassBus || !RoomToPass(car, bus) || (car.Side > -.8f && RedBefore(car, before + both + 1f, now))) car.Brake(OffTheTurn(car, bus, room - 1.2f, out _));
                else
                {
                    // Out first, then past it.
                    Aside(car, -left);
                    if (car.Side > .25f - left) car.Brake(room - .8f);
                }
            }
            // It comes from behind, or soon will: nobody makes room for one that stands at its stop for minutes yet. One that is only
            // setting off beside us lets us go first.
            else if (right > 0f && !(bus.Pose.AtStop && bus.Track[6].AtStop) && (bus.Pose.Speed >= 3f || !bus.Track[1].AtStop || held))
            {
                // To the kerb, or out of the way of one that pulls in there itself.
                // One whose lane it leaves nearly free stays there: over at the kerb they would be right before it.
                if (car.Side < -.3f || (left < .8f && right > KerbSide) || (car.Side < .3f && left < right && left < PassBus && RoomToPass(car, bus)))
                {
                    Aside(car, -Math.Min(left, PassBus));
                    if (its <= 7 && car.Side < .35f - left && (its <= 4 || car.CanPullOver())) Halt(car, dt);
                }
                else MakeRoom(car, right, its, dt);
            }
        }

        // Over to the kerb for a bus that is there in so many looks, and still until it has passed.
        private static void MakeRoom(Car car, float right, int looks, double dt)
        {
            if (right <= 0f) return;
            Aside(car, Math.Max(car.Right, Math.Min(right, KerbSide)));
            if (looks <= 7 && car.Side > right - .35f && (looks <= 4 || car.CanPullOver())) Halt(car, dt);
        }

        /// <summary>A bus beside a car that goes the same way: it passes, or it is passed at its stop. Both keep their side until it is over.</summary>
        private void SideBySide(Car car, Bus bus, float before, float beside, double dt)
        {
            float clear = Room(car, Cosine(car.Forward, bus.Pose)), lane = car.Side + beside;
            if (beside < 0f)
            {
                Aside(car, Math.Max(car.Side, Math.Min(KerbSide, lane - bus.Swings[0] + clear - SwingForCar)));
                // At the kerb until its tail is by, and not past it on the inside while it waits at a light.
                if ((bus.Pose.Speed > 1f || !bus.Pose.AtStop) && car.Side > .5f && car.CanPullOver()) Halt(car, dt);
                return;
            }
            Aside(car, Math.Min(car.Side, lane - clear));
            // It sets off: whoever has not passed the middle of it stays behind.
            if (bus.Pose.Speed > .5f && before > 0f) Halt(car, dt);
        }

        /// <summary>Whether a bus comes across the way of a car, and not along it. One that stands does neither: it is passed.</summary>
        private static bool Crosses(in BusPose bus, float cos) => bus.Turning || Math.Abs(cos) < (bus.AtStop ? .4f : .75f);

        /// <summary>Metres between the middle of a car and that of a bus beside it, at an angle to each other.</summary>
        private static float Room(Car car, float cos) =>
            Math.Abs(cos) * BusRun.HalfWidth + (float)Math.Sqrt(Math.Max(0f, 1f - cos * cos)) * BusRun.HalfLength * .8f + car.HalfWidth + .3f;

        private static float Cosine(Vec3 way, in BusPose bus)
        {
            Vec3 ahead = bus.Ahead;
            return way.X * ahead.X + way.Z * ahead.Z;
        }

        private static void Aside(Car car, float side)
        {
            if (float.IsNaN(car.BusSide) || Math.Abs(side) > Math.Abs(car.BusSide)) car.BusSide = side;
        }

        /// <summary>
        /// Lets a bus through that turns or crosses, if they would meet: the driver stops at the last place where the bus does not
        /// come by any more. Whoever has no such place left drives on: false.
        /// </summary>
        private bool WaitFor(Car car, Bus bus)
        {
            int meets = -1;
            for (int j = 0; j < Looks && meets < 0; j++)
                for (int k = Math.Max(0, j - 3); k <= Math.Min(Looks - 1, j + 5) && meets < 0; k++)
                    if (Meets(car, j, car.Side, bus.Track[k])) meets = j;
            if (meets < 0) return true;
            float stops = car.Speed * car.Speed / 16f;
            for (int j = meets; j >= 0; j--)
            {
                if (!Free(car, bus, j, 0f)) continue;
                // A little further, as far as it goes before the next look.
                float share = 0f;
                if (j < meets)
                    for (float step = .5f; step > .1f; step *= .5f)
                        if (Free(car, bus, j, share + step)) share += step;
                float place = _laneMetres[j] + (j + 1 < Looks ? share * (_laneMetres[j + 1] - _laneMetres[j]) : 0f);
                if (place + 1f < stops) return false;
                car.Brake(place);
                return true;
            }
            return false;
        }

        /// <summary>
        /// How far a driver behind a bus goes on, so many metres at most: where it turns round at the end of its line, everybody
        /// stays out of its circle from the beginning. Nobody backs away once it is on its way round.
        /// </summary>
        private float OffTheTurn(Car car, Bus bus, float most, out bool inside)
        {
            inside = false;
            BusRun run = bus.Line.Run;
            if (bus.Ended || !run.TurnsWithin(TurnSeen, bus.Line.Clock(bus.SeenAt), out int turn)) return most;
            for (int j = 0; j < Looks; j++)
            {
                if (j > 0 && _laneMetres[j - 1] > most) return most;
                if (!run.Sweeps(turn, Beside(_laneAt[j], _laneWay[j], car.Side), BusRun.YawOf(_laneWay[j]), car.HalfWidth + .1f, car.HalfLength + .4f)) continue;
                if (j == 0)
                {
                    inside = true;
                    return most;
                }
                float share = 0f;
                for (float step = .5f; step > .1f; step *= .5f)
                {
                    Vec3 way = Vec3.Lerp(_laneWay[j - 1], _laneWay[j], share + step).Normalized;
                    if (!run.Sweeps(turn, Beside(Vec3.Lerp(_laneAt[j - 1], _laneAt[j], share + step), way, car.Side), BusRun.YawOf(way), car.HalfWidth + .1f, car.HalfLength + .4f)) share += step;
                }
                return Math.Min(most, _laneMetres[j - 1] + share * (_laneMetres[j] - _laneMetres[j - 1]));
            }
            return most;
        }

        private static Vec3 Beside(Vec3 at, Vec3 way, float side) => at + new Vec3(way.Z, 0f, -way.X) * side;

        // No place is out of its way until it is through. That is no reason to drive into its side: they stop there, and go on as
        // soon as it has moved off.
        private void StopShort(Car car, Bus bus)
        {
            Aside(car, car.Side);
            for (int j = 1; j < 8; j++)
            {
                BusPose there = bus.Track[j];
                if (!Meets(car, _laneAt[j], _laneWay[j], car.Side, there, .1f)) continue;
                // Right before its nose it is no use to stop: they get out of the way.
                Vec3 ahead = there.Ahead;
                if (!there.Turning && (_laneAt[j].X - there.At.X) * ahead.X + (_laneAt[j].Z - there.At.Z) * ahead.Z > BusRun.HalfLength - .6f) return;
                car.Brake(_laneMetres[j - 1]);
                return;
            }
        }

        /// <summary>Whether a car may stand at a place of its lane, so far from one look to the next, until the bus is through.</summary>
        private bool Free(Car car, Bus bus, int j, float share)
        {
            Vec3 at = _laneAt[j], way = _laneWay[j];
            if (share > 0f)
            {
                at = Vec3.Lerp(at, _laneAt[j + 1], share);
                way = Vec3.Lerp(way, _laneWay[j + 1], share).Normalized;
            }
            for (int k = Math.Max(0, j - 1); k < Sees; k++)
                if (Meets(car, at, way, car.Side, bus.Track[k], .25f)) return false;
            return true;
        }

        /// <summary>Whether a driver gets past a bus at its stop: nobody comes the other way, and nobody stands right behind it in the lane.</summary>
        private bool RoomToPass(Car car, Bus bus)
        {
            // Out already, or away from the kerb.
            if (car.Side < -.8f || car.Side - car.Right > .8f) return true;
            foreach (Car other in _running)
                if (Oncoming(car, other) || Jams(car, bus, other)) return false;
            foreach (Car other in _cars)
                if (Oncoming(car, other) || Jams(car, bus, other)) return false;
            foreach (Bus other in _buses)
                if (other != bus && other.Near && !other.Pose.AtStop && Vec3.DistanceXZ(other.Pose.At, bus.Pose.At) < 60f &&
                    other.Pose.Ahead.X * car.Forward.X + other.Pose.Ahead.Z * car.Forward.Z < -.5f) return false;
            return true;
        }

        /// <summary>
        /// Whether a light within so many metres is not green, or will not be when the driver gets there: they would wait for it right
        /// beside the bus, and be in its way when it sets off or turns round.
        /// </summary>
        private bool RedBefore(Car car, float metres, double now)
        {
            const double soon = 4;
            foreach (Stop mark in car.Stops)
            {
                District area = _districts[mark.Head.Group];
                float distance = (mark.Metres - car.Metres + car.Route.Length) % car.Route.Length;
                if (distance < metres && area.Lit && !SignalsOut(area) &&
                    (area.Light(mark.Head, now) != NorthbridgeJunction.Light.Green || area.Light(mark.Head, now + soon) != NorthbridgeJunction.Light.Green)) return true;
            }
            int arm = car.Route.Arm;
            return arm >= 0 && car.ToStop < metres && !MiddleOut &&
                (NorthbridgeJunction.Signal(arm, now) != NorthbridgeJunction.Light.Green || NorthbridgeJunction.Signal(arm, now + soon) != NorthbridgeJunction.Light.Green);
        }

        // A queue beside the bus or just beyond it: whoever joins it would stand in its way when it sets off.
        private static bool Jams(Car car, Bus bus, Car other)
        {
            if (other == car || other.Speed > 2f || Vec3.DistanceXZ(other.Vehicle.Position, bus.Pose.At) > BusRun.HalfLength + 13f) return false;
            Vec3 delta = other.Vehicle.Position - car.Vehicle.Position;
            float ahead = delta.X * car.Forward.X + delta.Z * car.Forward.Z, lane = delta.X * car.Forward.Z - delta.Z * car.Forward.X;
            return ahead > 0f && Math.Abs(lane) < 2.4f && other.Forward.X * car.Forward.X + other.Forward.Z * car.Forward.Z > .5f;
        }

        private static bool Oncoming(Car car, Car other)
        {
            Vec3 delta = other.Vehicle.Position - car.Vehicle.Position;
            float ahead = delta.X * car.Forward.X + delta.Z * car.Forward.Z, lane = delta.X * car.Forward.Z - delta.Z * car.Forward.X;
            return ahead > 0f && ahead < 45f && lane < -.5f && lane > -4.2f && other.Forward.X * car.Forward.X + other.Forward.Z * car.Forward.Z < -.5f;
        }
    }
}
