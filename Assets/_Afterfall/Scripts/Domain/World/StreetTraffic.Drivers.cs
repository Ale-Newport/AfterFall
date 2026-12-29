using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Drivers among the infected: they steer around what they can, brake and lean on the horn for the rest, put their
    /// foot down, freeze, or pull up on the kerb and run, leaving a real car behind.
    /// </summary>
    public sealed partial class StreetTraffic
    {
        /// <summary>
        /// Drivers mind the infected on the hunt this near, the others only when they are almost at the car, and what happens
        /// around the survivor this far off.
        /// </summary>
        public const float DriverNotice = 25f, DriverNoticeIdle = 14f, DriverRange = 150f;

        /// <summary>Seconds between two horns in the streets around the survivor: more would be one long note.</summary>
        public const double HornPause = 4;

        /// <summary>How far a car steers aside within its road, and how far onto the kerb it pulls up.</summary>
        public const float SwerveRoom = 1.75f, KerbSide = 2.6f;

        /// <summary>Cars left standing at most: in the streets around one of them, and in the whole city.</summary>
        public const int LeftNearby = 12, LeftInAll = 60;

        public const float HornNoise = 30f;

        private const float RushFactor = 1.4f;

        private readonly List<string> _composed = new List<string>();
        private readonly List<float> _lanes = new List<float>();

        public sealed partial class Car
        {
            /// <summary>Degrees the nose points off the lane while it moves aside.</summary>
            internal float Lean;

            /// <summary>What the driver is going through; null while calm.</summary>
            public DriverNerve Nerve { get; internal set; }

            internal bool Sliding;

            /// <summary>How much faster than the timetable the car runs, with nothing in front of it.</summary>
            internal float Haste => Nerve != null && Nerve.Mood == DriverMood.Rush && Hold <= 0 ? RushFactor : 1f;
        }

        private DriverNerve Unsettle(Car car)
        {
            if (car.Nerve != null) return car.Nerve;
            // From here on the driver steers by hand, beginning where the car is.
            var nerve = new DriverNerve { Car = car, Side = car.Side, Lean = car.Lean + car.Drifting };
            car.Nerve = nerve;
            car.Side = nerve.Side;
            car.Lean = nerve.Lean;
            _fall.Drivers[car.Vehicle.SeedKey] = car.Nerve;
            return car.Nerve;
        }

        private void RestoreDrivers()
        {
            _composed.Clear();
            foreach (KeyValuePair<string, DriverNerve> kv in _fall.Drivers)
            {
                Car car = Find(kv.Key);
                if (car == null)
                {
                    _composed.Add(kv.Key);
                    continue;
                }
                kv.Value.Car = car;
                car.Nerve = kv.Value;
                car.Side = kv.Value.Side;
                car.Lean = kv.Value.Lean;
                car.Speed = kv.Value.Speed;
                Replace(car);
            }
            foreach (string key in _composed) _fall.Drivers.Remove(key);
        }

        private Car Find(string key)
        {
            foreach (Car car in _cars) if (car.Vehicle.SeedKey == key) return car;
            foreach (Car car in _locals) if (car.Vehicle.SeedKey == key) return car;
            return null;
        }

        // Puts the body where the timetable and the driver have it now.
        private void Replace(Car car) =>
            car.Place(_basin, car.Slot < Capacity ? _world.Clock.ElapsedSeconds : car.Cursor - car.Phase);

        // ------------------------------------------------------------------ four times a second

        private void NerveDrivers(Vec3 eye, double now)
        {
            _composed.Clear();
            foreach (KeyValuePair<string, DriverNerve> kv in _fall.Drivers)
            {
                DriverNerve n = kv.Value;
                Car car = n.Car;
                if (car == null || !car.OnDuty || Vec3.DistanceXZ(car.Vehicle.Position, eye) > 250)
                {
                    _composed.Add(kv.Key);
                    continue;
                }
                switch (n.Mood)
                {
                    case DriverMood.Freeze:
                        if (now - n.HornAt > 2.2 + 2 * Roll(StreetPerson.DriverKey + car.Slot, "horn")) Honk(car, now);
                        if (now >= n.Until) Compose(n, now);
                        break;
                    case DriverMood.Rush:
                        if (now >= n.Until) Compose(n, now);
                        break;
                    case DriverMood.Calm:
                        if (now >= n.Until && Math.Abs(n.Side - car.Right) < .01f && Math.Abs(n.Lean - car.Slant) < .1f) _composed.Add(kv.Key);
                        break;
                }
            }
            foreach (string key in _composed)
            {
                if (_fall.Drivers[key].Car is Car car)
                {
                    car.Nerve = null;
                    car.Side = car.Lean = 0;
                    if (car.Slot >= Capacity) Replace(car);
                }
                _fall.Drivers.Remove(key);
            }

            // A car that has come to rest on the kerb is left there. One at a time: each becomes a vehicle of the world.
            foreach (KeyValuePair<string, DriverNerve> kv in _fall.Drivers)
            {
                DriverNerve n = kv.Value;
                if (n.Mood != DriverMood.Bail && n.Mood != DriverMood.Park) continue;
                if (n.Car.Speed <= .12f && n.Side >= KerbSide - .1f)
                {
                    LeaveCar(n, now);
                    break;
                }
                // Boxed in and never got out of the lane: left there it would close the street, so they drive on.
                if (now < n.Until) continue;
                n.Mood = DriverMood.Rush;
                n.Until = now + 8;
            }

            if (_infected.Count == 0 && _bangs.Count == 0) return;
            foreach (Car car in _cars) NerveDriver(car, eye, now);
            foreach (Car car in _running) NerveDriver(car, eye, now);
        }

        private static void Compose(DriverNerve n, double now)
        {
            n.Mood = DriverMood.Calm;
            n.Until = now + 10;
        }

        private void NerveDriver(Car car, Vec3 eye, double now)
        {
            if (car.Nerve != null && (car.Nerve.Mood != DriverMood.Calm || now < car.Nerve.Until)) return;
            Vec3 at = car.Vehicle.Position;
            if (now < car.HailedUntil || Vec3.DistanceXZ(at, eye) > DriverRange) return;
            float near = float.MaxValue;
            bool afraid = Heard(at);
            foreach (Hazard z in _infected)
            {
                float d = Vec3.DistanceXZ(z.At, at);
                if (d < near) near = d;
                afraid |= d < (z.Hunting ? DriverNotice : DriverNoticeIdle);
            }
            if (!afraid) return;
            float roll = Roll(StreetPerson.DriverKey + car.Slot, "nerve");
            DriverNerve n = Unsettle(car);
            if (roll < .15f && CanPullUp(car))
            {
                n.Mood = DriverMood.Bail;
                n.Until = now + 12;
            }
            else if (roll < .4f && car.CanPullOver(.2f))
            {
                n.Mood = DriverMood.Freeze;
                n.Until = now + 3 + 4 * Roll(StreetPerson.DriverKey + car.Slot, "freeze");
                Honk(car, now);
            }
            else
            {
                n.Mood = DriverMood.Rush;
                n.Until = now + 6 + 4 * Roll(StreetPerson.DriverKey + car.Slot, "rush");
                if (near < 14f || roll > .7f) Honk(car, now);
            }
        }

        private void Honk(Car car, double now)
        {
            foreach (DriverNerve other in _fall.Drivers.Values)
                if (now - other.HornAt < HornPause) return;
            car.Nerve.HornAt = now;
            _host.Cry(StreetSound.Horn, car.Vehicle.Position, HornNoise, "car horn");
        }

        /// <summary>Whether a driver may stop here for good: clear of crossings, corners, doors, posts and other parked cars.</summary>
        public bool CanPullUp(Car car)
        {
            if (!car.CanPullOver(.2f) || !Straight(car)) return false;
            Vec3 f = car.Forward;
            // Roughly where it comes to rest from here.
            float stretch = Math.Min(8.8f, car.Speed) * Math.Min(8.8f, car.Speed) / 14f;
            Vec3 spot = car.Vehicle.Position + f * stretch + new Vec3(f.Z, 0, -f.X) * (KerbSide - car.Side);
            foreach (District area in _near)
                if (area.BlockedBy(spot, car.Overhang)) return false;
            if (AtBusStop(spot)) return false;
            // Both ends of it, too: a long one reaches round a corner of the house.
            Vec3 end = f * (car.HalfLength - car.HalfWidth);
            float wide = car.HalfWidth + .4f;
            if (_map.Inside(spot, wide) || _map.Inside(spot + end, wide) || _map.Inside(spot - end, wide)) return false;
            // Nobody else's way either: traffic passes a car on the kerb without steering round it.
            float clear = 2.5f + car.Overwidth;
            foreach (Car other in _cars)
                if (other.Route != car.Route && other.Route.Near(spot, 3) && other.Route.Clearance(spot) < clear) return false;
            foreach (Car other in _running)
                if (other.Route != car.Route && other.Route.Near(spot, 3) && other.Route.Clearance(spot) < clear) return false;
            _doors.Clear();
            _map.DoorsNear(spot, 4.5f - StreetMap.Door.Out + car.Overhang, _doors);
            if (_doors.Count > 0 || PostAtKerb(car)) return false;
            int near = 0, all = 0;
            foreach (VehicleState v in _world.Vehicles.Values)
            {
                float d = Vec3.DistanceXZ(v.Position, spot);
                if (d < 6.5f + car.Overhang + FleetRules.Overhang(v.DefId)) return false;
                if (!v.SeedKey.StartsWith("commuter:", StringComparison.Ordinal)) continue;
                all++;
                if (d < 256f) near++;
            }
            return near < LeftNearby && all < LeftInAll;
        }

        /// <summary>Whether anything stands on the strip of kerb the car would climb: from where it is now to the farthest it can come to rest.</summary>
        private bool PostAtKerb(Car car)
        {
            Vec3 f = car.Forward;
            // It brakes once it is nearly half over (Dodge, Halt).
            float v = Math.Min(8.8f, car.Speed), over = KerbSide * .45f / Math.Min(1.8f, .3f + .35f * v);
            Vec3 from = car.Vehicle.Position + new Vec3(f.Z, 0, -f.X) * (KerbSide - car.Side);
            float back = 2.8f + car.Overhang, aside = 1.2f + car.Overwidth;
            float ahead = v * over + v * v / 16f + 3.3f + car.Overhang;
            foreach (District area in _near)
                foreach (Vec3 post in area.Posts)
                    if (StreetMap.InStrip(post, from, f, back, ahead, aside)) return true;
            return _map.PostIn(from, f, back, ahead, aside);
        }

        // No bend for two seconds either way: on one, the car on the kerb would lie across the lane of those behind it.
        private bool Straight(Car car)
        {
            double t = car.Slot < Capacity ? _world.Clock.ElapsedSeconds + car.Phase - car.Delay : car.Cursor;
            for (int i = -2; i <= 3; i++)
            {
                car.Route.Sample(t + i, out Vec3 axis, out _);
                if (axis.X * car.Forward.X + axis.Z * car.Forward.Z < .997f) return false;
            }
            return true;
        }

        private void LeaveCar(DriverNerve n, double now)
        {
            Car car = n.Car;
            bool panic = n.Mood == DriverMood.Bail;
            Vec3 at = car.Vehicle.Position, f = car.Forward;
            if (!_host.LeaveCar(car, panic))
            {
                n.Mood = DriverMood.Rush;
                n.Until = now + 8;
                return;
            }
            car.Nerve = null;
            _fall.Drivers.Remove(car.Vehicle.SeedKey);
            // Out by the driver's door, on the side of the road.
            Vec3 door = Ground(at - new Vec3(f.Z, 0, -f.X) * (1.6f + car.Overwidth));
            var p = new StreetPerson
            {
                Key = StreetPerson.DriverKey + car.Slot, Look = $"driver:{car.Vehicle.Paint}:{car.Slot}{StreetPerson.OutfitMark}{PersonLook.Driver(car.Slot)}", At = door, Yaw = car.Vehicle.Yaw - 90f,
                Threat = at + f * 6f
            };
            _fall.People.Add(p);
            if (Frightens(door, out Vec3 from)) p.Threat = from;
            if (panic) Bolt(p);
            else GoBack(p);
        }

        // ------------------------------------------------------------------ with the traffic

        private void StepOutbreak(Vec3 eye, float dt)
        {
            GatherInfected(eye);
            MovePeople(dt);
        }

        private void Hurry(Car car, double dt)
        {
            car.Delay = (car.Delay - (RushFactor - 1) * dt + car.Route.Period) % car.Route.Period;
            _world.TrafficDelays[car.Vehicle.SeedKey] = car.Delay;
        }

        /// <summary>Steers one car for this step: aside from what is in its lane, up on the kerb, or to a stop.</summary>
        private void Dodge(Car car, double now, double dt)
        {
            DriverNerve n = car.Nerve;
            DriverMood mood = n?.Mood ?? DriverMood.Calm;
            bool leaving = mood == DriverMood.Bail || mood == DriverMood.Park;
            float aside = car.Right;
            if (leaving) aside = KerbSide;
            else if (_infected.Count > 0 || _fall.People.Count > 0) aside = Around(car);
            if (_sirens.Count > 0 && !leaving) aside = GiveWay(car, aside, dt);
            bool forBus = !leaving && !float.IsNaN(car.BusSide);
            if (forBus) aside = car.BusSide;
            if (mood == DriverMood.Freeze || (leaving && car.Side > KerbSide * .45f)) Halt(car, dt);
            foreach (Hazard z in _infected) car.YieldTo(z.At, 1.45f, 3.7f + car.Overhang);
            foreach (StreetPerson p in _fall.People)
                if (p.InStreet) car.YieldTo(p.At, p.Alive ? 1.55f : 1.45f, 4.2f + car.Overhang);

            Crawl(car, now);
            car.Sliding = false;
            if (n == null && aside == car.Side) return;
            n = Unsettle(car);
            n.Speed = car.Speed;
            // Quick while it rolls. A stopped car can still straighten up, or two that met nose to nose would never part.
            float step = (float)dt * Math.Min(1.8f, (forBus ? .8f : .3f) + (leaving ? .35f : .2f) * car.Speed);
            float move = Math.Max(-step, Math.Min(step, aside - car.Side));
            float turn = dt > 0 ? (float)(Math.Atan2(move / dt, Math.Max(3.5f, car.Speed)) * 180 / Math.PI) : 0;
            car.Sliding = move != 0 || car.Lean != 0;
            car.Side += move;
            car.Lean += (Math.Max(-18f, Math.Min(18f, turn)) - car.Lean) * Math.Min(1f, (float)dt * 6f);
            if (move == 0 && Math.Abs(car.Lean) < .05f) car.Lean = 0;
            n.Side = car.Side;
            n.Lean = car.Lean;
        }

        private static void Halt(Car car, double dt)
        {
            double speed = Math.Max(0, Math.Min(8.8, car.Speed) - 8 * dt);
            car.Hold = Math.Max(car.Hold, 1 - speed / 8.8);
        }

        /// <summary>How far aside of its round the car can pass what stands in its lane ahead, moving as little as it must; on its own half when the lane is clear or nothing helps.</summary>
        private float Around(Car car)
        {
            _lanes.Clear();
            foreach (Hazard z in _infected) InLane(car, z.At);
            foreach (StreetPerson p in _fall.People)
                if (p.InStreet) InLane(car, p.At);
            float own = car.Right;
            if (_lanes.Count == 0) return own;
            float best = own, cost = float.MaxValue;
            for (int i = -1; i < _lanes.Count * 2; i++)
            {
                float side = i < 0 ? own : _lanes[i / 2] + ((i & 1) == 0 ? -SwerveRoom : SwerveRoom);
                float c = Math.Abs(side - own) + .4f * Math.Abs(side - car.Side);
                if (Math.Abs(side) > SwerveRoom || c >= cost) continue;
                bool clear = true;
                foreach (float lane in _lanes)
                    if (Math.Abs(lane - side) < SwerveRoom - .05f) clear = false;
                if (!clear) continue;
                cost = c;
                best = side;
            }
            return best;
        }

        private void InLane(Car car, Vec3 at)
        {
            Vec3 delta = at - car.Vehicle.Position, f = car.Forward;
            if (Math.Abs(delta.Y) > 3) return;
            float ahead = delta.X * f.X + delta.Z * f.Z, lane = delta.X * f.Z - delta.Z * f.X + car.Side;
            if (ahead > -2.8f - car.Overhang && ahead < 18f && Math.Abs(lane) < SwerveRoom * 2) _lanes.Add(lane);
        }
    }
}
