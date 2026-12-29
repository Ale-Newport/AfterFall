using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    /// <summary>Commuters on the eight one-way circuits derived from Northbridge's avenues.
    /// The clock drives the timetable. Only time lost to obstructions must survive a save.</summary>
    public sealed partial class StreetTraffic
    {
        public const int Capacity = 48;

        public sealed class Circuit
        {
            private readonly Vec3[] _points;
            private readonly float[] _distance, _seconds;
            public float Period => _seconds[_seconds.Length - 1];
            public float Length => _distance[_distance.Length - 1];

            public int Arm { get; }
            public float StopMetres { get; private set; }

            internal Circuit(int[] coords, int arm)
            {
                Arm = arm;
                int n = coords.Length / 2;
                _points = new Vec3[n + 1];
                _distance = new float[n + 1];
                _seconds = new float[n + 1];
                for (int i = 0; i < n; i++)
                {
                    _points[i] = new Vec3(coords[2 * i] * .01f, 0, coords[2 * i + 1] * .01f);
                    _minX = Math.Min(_minX, _points[i].X);
                    _maxX = Math.Max(_maxX, _points[i].X);
                    _minZ = Math.Min(_minZ, _points[i].Z);
                    _maxZ = Math.Max(_maxZ, _points[i].Z);
                }
                _points[n] = _points[0];
                // Brake on the approach to a corner. Blend the speed over the length of a car.
                var speeds = new float[n + 1];
                for (int i = 0; i < n; i++)
                {
                    Vec3 incoming = (_points[i] - _points[(i + n - 1) % n]).Normalized;
                    Vec3 outgoing = (_points[i + 1] - _points[i]).Normalized;
                    float turn = (outgoing - incoming).Magnitude;
                    speeds[i] = Math.Max(3.4f, 8.8f - 24 * turn);
                }
                speeds[n] = speeds[0];
                for (int i = 1; i <= n; i++)
                {
                    float segment = Vec3.DistanceXZ(_points[i - 1], _points[i]);
                    _distance[i] = _distance[i - 1] + segment;
                    _seconds[i] = _seconds[i - 1] + 2 * segment / (speeds[i - 1] + speeds[i]);
                }
                if (arm < 0) return;
                // Find the incoming stop line once, in arc length, including the loop seam.
                var mark = NorthbridgeJunction.Point(arm, NorthbridgeJunction.Stop, -2.42f);
                float best = float.MaxValue;
                for (int i = 1; i <= n; i++)
                {
                    float d = WorldLayout.DistanceToSegmentXZ(mark.X, mark.Z, _points[i - 1], _points[i], out var t);
                    if (d >= best) continue;
                    StopMetres = _distance[i - 1] + t * (_distance[i] - _distance[i - 1]);
                    best = d;
                }
            }

            internal bool Near(Vec3 eye, float radius) =>
                eye.X >= _minX - radius && eye.X <= _maxX + radius && eye.Z >= _minZ - radius && eye.Z <= _maxZ + radius;

            /// <summary>Metres from a point to the nearest part of the lane.</summary>
            internal float Clearance(Vec3 p)
            {
                float best = float.MaxValue;
                for (int i = 1; i < _points.Length; i++)
                    best = Math.Min(best, WorldLayout.DistanceToSegmentXZ(p.X, p.Z, _points[i - 1], _points[i], out _));
                return best;
            }

            private readonly float _minX = float.MaxValue, _minZ = float.MaxValue, _maxX, _maxZ;

            internal double TimeAt(float distance)
            {
                distance = (distance + Length) % Length;
                int i = Array.BinarySearch(_distance, distance);
                if (i >= 0) return _seconds[i];
                i = ~i;
                return _seconds[i - 1] + (_seconds[i] - _seconds[i - 1]) *
                    ((distance - _distance[i - 1]) / (_distance[i] - _distance[i - 1]));
            }

            private Vec3 Point(float distance)
            {
                if (distance < 0) distance += Length;
                if (distance >= Length) distance -= Length;
                int i = Array.BinarySearch(_distance, distance);
                if (i >= 0) return _points[i];
                i = ~i;
                return Vec3.Lerp(_points[i - 1], _points[i],
                    (distance - _distance[i - 1]) / (_distance[i] - _distance[i - 1]));
            }

            public Vec3 Sample(double elapsed, out Vec3 direction, out float distance)
            {
                float s = (float)(elapsed % Period);
                if (s < 0) s += Period;
                int i = Array.BinarySearch(_seconds, s);
                if (i < 0) i = ~i;
                distance = i == 0 ? 0 : _distance[i - 1] + (_distance[i] - _distance[i - 1]) *
                    ((s - _seconds[i - 1]) / (_seconds[i] - _seconds[i - 1]));
                direction = (Point(distance + 1.8f) - Point(distance - 1.8f)).Normalized;
                return Point(distance);
            }
        }

        public sealed partial class Car
        {
            public VehicleState Vehicle { get; }
            public Circuit Route { get; }
            public double Phase { get; }
            public double Delay { get; internal set; }
            public float Metres { get; private set; }
            public float Slope { get; private set; }
            public Vec3 Forward { get; private set; }

            /// <summary>Where it is on its round, however far aside the driver steers.</summary>
            internal Vec3 Round { get; private set; }
            public float Speed { get; internal set; }
            public int Slot { get; }
            public bool OnDuty { get; internal set; } = true;
            public double HailedUntil { get; private set; }
            private const float Deceleration = 8f;
            private double _hailSpeed;

            public void HoldForDriver(double now)
            {
                if (now >= HailedUntil) _hailSpeed = Math.Min(8.8f, Speed);
                HailedUntil = now + 12;
            }

            internal void BrakeForDriver(double now, double dt)
            {
                if (now >= HailedUntil || InJunction) return;
                // Do not feed tiny rounding errors from the sampled route back into the next
                // speed limit. Other traffic and red lights may still slow us down faster.
                _hailSpeed = Math.Max(0, Math.Min(_hailSpeed, Speed) - Deceleration * dt);
                Hold = Math.Max(Hold, 1 - _hailSpeed / 8.8);
            }

            public float ToStop => (Route.StopMetres - Metres + Route.Length) % Route.Length;
            internal Car Leader;
            internal int CircuitId;
            internal double Cursor;
            public Stop[] Stops { get; internal set; } = Array.Empty<Stop>();
            public bool InJunction => NearJunction(0);

            // Include the other signals along an avenue. A driver must not promise a stop
            // that would carry the car through a second crossing before the main lights.
            public bool CanPullOver(float reactionSeconds = 0)
            {
                float v = Math.Min(8.8f, Speed);
                return !NearJunction(v * (reactionSeconds + v / (2 * Deceleration)));
            }

            private bool NearJunction(float ahead)
            {
                if (Vec3.DistanceXZ(Vehicle.Position, NorthbridgeJunction.Centre) < 14 + ahead) return true;
                foreach (var mark in Stops)
                {
                    float since = (Metres - mark.Metres + Route.Length) % Route.Length;
                    if (since < 14f + Overhang || (ahead > 0 && Route.Length - since <= ahead)) return true;
                }
                return false;
            }

            internal double Hold;
            public bool Braking => Hold > .07;

            internal Car(int circuit, int index, int count, Circuit route, int slot)
            {
                Slot = slot;
                CircuitId = circuit;
                Speed = 8.8f;
                Route = route;
                Phase = (index + .18 + circuit * .23) * route.Period / count;
                Vehicle = new VehicleState
                {
                    SeedKey = $"commuter:{circuit}:{index}", Paint = index * 3 + circuit, EngineOn = true, Locked = true
                };
                Become(FleetRules.Sedan);
            }

            internal void Place(BasinWorld basin, double now)
            {
                var p = Route.Sample(now + Phase - Delay, out var axis, out float distance);
                Metres = distance;
                Forward = axis;
                Round = p;
                if (Side != 0) p += new Vec3(axis.Z, 0, -axis.X) * Side;
                Vec3 front = p + axis * 1.4f, back = p - axis * 1.4f;
                float a = basin.CoarseHeight(front.X, front.Z), b = basin.CoarseHeight(back.X, back.Z);
                p.Y = (a + b) * .5f + .045f;
                Slope = (a - b) / 2.8f;
                Vehicle.Position = p;
                Vehicle.Yaw = (float)(Math.Atan2(axis.X, axis.Z) * 180 / Math.PI) + Lean + Drifting;
            }

            // Approach a fixed target with a decreasing speed. A stopped car stays behind the line.
            internal void Brake(float available)
            {
                if (available < 12f)
                    Hold = Math.Max(Hold, available <= .08f ? 1 : 1 - Math.Min(available / 2.25, Math.Sqrt(available / 12d)));
            }

            // Relative position in the moving lane. Allow extra room for a stopped vehicle.
            internal void YieldTo(Vec3 obstacle, float lateral, float stop)
            {
                Vec3 delta = obstacle - Vehicle.Position;
                if (Math.Abs(delta.Y) > 3 || Math.Abs(delta.X * Forward.Z - delta.Z * Forward.X) > lateral) return;
                float ahead = delta.X * Forward.X + delta.Z * Forward.Z;
                if (ahead > 0 && ahead < stop + 7) Hold = Math.Max(Hold, Math.Min(1, 1 - (ahead - stop) / 7));
            }
        }

        // Ward parking is parallel to the lane, at least twelve metres from a corner.
        internal static bool Reserved(Vec3 bay)
        {
            foreach (var coords in NorthbridgeLanes.Circuits)
            {
                var a = new Vec3(coords[coords.Length - 2] * .01f, 0, coords[coords.Length - 1] * .01f);
                for (int i = 0; i < coords.Length; i += 2)
                {
                    var b = new Vec3(coords[i] * .01f, 0, coords[i + 1] * .01f);
                    if (WorldLayout.DistanceToSegmentXZ(bay.X, bay.Z, a, b, out _) < 2.7f) return true;
                    a = b;
                }
            }
            return false;
        }

        /// <summary>Whether moving traffic passes close to a kerbside place (safe on any thread).</summary>
        public static bool OnRoute(Vec3 bay) => Reserved(bay);

        private double _lastTick;
        private readonly WorldState _world;
        private readonly BasinWorld _basin;
        private readonly List<Car> _cars = new List<Car>();
        public IReadOnlyList<Car> Cars => _cars;

        public StreetTraffic(WorldState world)
        {
            _world = world;
            _lastTick = world.Clock.ElapsedSeconds;
            _basin = world.Layout.Chunks as BasinWorld;
            if (_basin == null) return;
            foreach (TransitLine line in _basin.Lines)
                if (line.IsBus) _buses.Add(new Bus(line));
            // Planned while the world loads, not in its first frame.
            foreach (Bus bus in _buses) bus.Line.Pose(0);
            RestoreBuses();
            if (!_basin.HasHillside) return;
            var transferred = new HashSet<string>(StringComparer.Ordinal);
            foreach (var vehicle in world.Vehicles.Values) transferred.Add(vehicle.SeedKey);
            int slot = 0;
            for (int i = 0; i < NorthbridgeLanes.Circuits.Length; i++)
            {
                var route = new Circuit(NorthbridgeLanes.Circuits[i], i < 4 ? i : -1);
                int count = i < 4 ? 8 : 4;
                int first = _cars.Count;
                for (int j = 0; j < count; j++)
                {
                    var car = new Car(i, j, count, route, slot++);
                    if (transferred.Contains(car.Vehicle.SeedKey)) continue;
                    if (world.TrafficDelays.TryGetValue(car.Vehicle.SeedKey, out double delay)) car.Delay = delay;
                    car.Place(_basin, world.Clock.ElapsedSeconds);
                    _cars.Add(car);
                }
                for (int j = first; j < _cars.Count; j++)
                    _cars[j].Leader = _cars[j + 1 < _cars.Count ? j + 1 : first];
            }
            LoadDistricts(transferred);
            Mix();
            if (_districts.Count > 0 && _world.Player != null) RefreshWindow(_world.Player.Position);
        }

        public bool CrossingClear(int arm)
        {
            foreach (var car in _cars)
                if (NorthbridgeJunction.Obstructs(car.Vehicle.Position, arm, car.Overhang)) return false;
            foreach (var parked in _world.Vehicles.Values)
                if (NorthbridgeJunction.Obstructs(parked.Position, arm, FleetRules.Overhang(parked.DefId))) return false;
            return true;
        }

        public bool Active(Car car) => car != null && (_cars.Contains(car) || _locals.Contains(car));

        // Only a successful transfer to the world's keyed vehicle collection retires a timetable slot.
        public void Retire(Car car, VehicleState vehicle)
        {
            if (vehicle.SeedKey != car.Vehicle.SeedKey || !_world.Vehicles.ContainsKey(vehicle.Id) || !(_cars.Remove(car) || _locals.Remove(car))) return;
            car.OnDuty = false;
            _running.Remove(car);
            foreach (var follower in _cars)
                if (follower.Leader == car) follower.Leader = car.Leader;
            _world.TrafficDelays.Remove(vehicle.SeedKey);
        }

        public void Step(double dt)
        {
            if (_world.Player == null || (_districts.Count == 0 && _buses.Count == 0)) return;
            var eye = _world.Player.Position;
            double now = _world.Clock.ElapsedSeconds;
            GatherObstacles(eye);
            StepBuses(eye, now);
            if (_districts.Count == 0) return;
            LocalStep(eye, now);
            // A distant car must still respect red. Otherwise streaming the crossing in the
            // walk phase can put an unsimulated car on top of a pedestrian. Keep the distant
            // timetable at four updates a second, without scanning local obstacles.
            bool distant = eye.X > 2700 || eye.Z < 5700 || eye.Z > 8400;
            double elapsed = now - _lastTick;
            if (elapsed <= 0 || (distant && elapsed < .25)) return;
            if (elapsed > .5 && elapsed > dt)
            {
                // A direct change of the clock skips the intervening traffic steps. Keep the queue where it was.
                // Otherwise sampling the new hour can place a commuter inside the car just taken out of its circuit.
                double skipped = elapsed - dt;
                foreach (Car car in _cars)
                {
                    car.Delay = (car.Delay + skipped) % car.Route.Period;
                    _world.TrafficDelays[car.Vehicle.SeedKey] = car.Delay;
                }
                _lastTick = now - dt;
            }
            while (_lastTick + .25 < now)
            {
                _lastTick += .25;
                Advance(_lastTick, .25, eye, distant);
            }
            Advance(now, now - _lastTick, eye, distant);
            _lastTick = now;
        }

        private void Advance(double now, double dt, Vec3 eye, bool distant)
        {
            FollowMains(now);
            foreach (var car in _cars)
            {
                car.Hold = 0;
                var leader = car.Leader;
                if (leader != car)
                {
                    float gap = (leader.Metres - car.Metres + car.Route.Length) % car.Route.Length;
                    // Curving queues need more arc length to keep the bumpers apart.
                    float room = leader.HalfLength + car.HalfLength + ((leader.Forward - car.Forward).SqrMagnitude > .32f ? 5.5f : 2.9f);
                    car.Brake(gap - room);
                }
                ObserveStops(car, now);
                int arm = car.Route.Arm;
                if (arm >= 0 && car.ToStop < 14)
                {
                    bool stop = !MiddleLets(arm, car.ToStop - car.Overhang, now);
                    if (!stop && !distant)
                        foreach (var person in _world.Colonists.Values)
                        {
                            int crossing = NorthbridgeJunction.Crossing(person.SeedKey);
                            if (crossing != arm && crossing != (arm + 3) % 4) continue;
                            if (Vec3.DistanceXZ(person.Position, NorthbridgeJunction.Pavement(crossing, false)) > .65f &&
                                Vec3.DistanceXZ(person.Position, NorthbridgeJunction.Pavement(crossing, true)) > .65f &&
                                NorthbridgeJunction.Obstructs(person.Position, crossing)) { stop = true; break; }
                        }
                    if (stop) car.Brake(car.ToStop - car.Overhang);
                }
                if (!distant) LocalObstacles(car, eye, now, dt);
            }
            // Commit together so a queue reacts the same way on either side of the loop seam.
            foreach (var car in _cars)
            {
                if (car.Hold > 0)
                {
                    car.Delay = (car.Delay + car.Hold * dt) % car.Route.Period;
                    _world.TrafficDelays[car.Vehicle.SeedKey] = car.Delay;
                }
                else if (car.Haste > 1) Hurry(car, dt);
                float previous = car.Metres;
                car.Place(_basin, now);
                float travelled = car.Metres - previous;
                if (travelled < -car.Route.Length * .5f) travelled += car.Route.Length;
                else if (travelled < 0) travelled = 0;
                car.Speed = dt > 0 ? (float)(travelled / dt) : 0;
            }
        }
    }
}
