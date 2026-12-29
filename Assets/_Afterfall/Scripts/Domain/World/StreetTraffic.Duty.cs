using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// How full the streets are. By night most people are at home; as a district falls its cars and walkers leave the
    /// streets for good. Out of sight they are simply gone; near the survivor a walker goes to a door and a driver
    /// parks, so nobody ever vanishes in front of the player.
    /// </summary>
    public sealed partial class StreetTraffic
    {
        /// <summary>Nothing comes or goes nearer to the survivor than this without a visible reason.</summary>
        public const float OutOfSight = 230f;

        /// <summary>The part of a fallen district's cars that were left in the street, and how near their owners' haste shows.</summary>
        private const float LeftBehind = .25f, LeftWithKey = .35f, LeftWithin = 300f;

        /// <summary>Every group of cars and walkers is looked at once in this many quarter seconds.</summary>
        private const int Rounds = 8;

        private readonly List<Car> _fleet = new List<Car>();
        private readonly List<Car> _ring = new List<Car>();

        public sealed partial class Car
        {
            /// <summary>Off the road for now: the driver is at home, or left the city.</summary>
            public bool Resting { get; internal set; }

            /// <summary>Of the districts its round goes through, the one that falls first: nobody drives into a fallen street. Null without an outbreak.</summary>
            internal OutbreakTimeline.Place Home;

            /// <summary>Who leaves first: the higher, the sooner.</summary>
            internal float Order;

            /// <summary>Not one of those left at the kerb (looked up once; it follows from the seed).</summary>
            internal bool DroveOff;

            /// <summary>Has stood at the kerb since its district was cleared, however late it is found.</summary>
            public bool LongLeft { get; internal set; }
        }

        public sealed partial class District
        {
            internal OutbreakTimeline.Place Home;
            internal float Order;
        }

        private void RestoreDuty()
        {
            _fall.Off = Sized(_fall.Off, Capacity + _services.Length);
            // Once only: an outbreak can begin in the night of a game without one, when some of the cars are off the road.
            if (_fleet.Count == 0)
            {
                _fleet.AddRange(_cars);
                _fleet.AddRange(_locals);
            }
            foreach (Car car in _fleet)
            {
                car.Home = null;
                for (double t = 0; _timeline != null && t < car.Route.Period; t += 6)
                {
                    Vec3 at = car.Route.Sample(t, out _, out _);
                    OutbreakTimeline.Place place = _timeline.PlaceAt(at.X, at.Z);
                    if (car.Home == null || Falls(place) < Falls(car.Home)) car.Home = place;
                }
                car.Order = Leaves(car.Vehicle.DefId, OutbreakTimeline.Order(car.Vehicle.SeedKey));
                if (_fall.Off[car.Slot]) StandDown(car);
            }
            if (_timeline == null) return;
            foreach (District area in _districts)
            {
                area.Home = _timeline.PlaceAt(area.A.X, area.A.Z);
                area.Order = OutbreakTimeline.Order(area.SurvivorKey);
            }
        }

        private static double Falls(OutbreakTimeline.Place place) => place.HoldsOut ? double.PositiveInfinity : place.FallsAt;

        private void StandDown(Car car)
        {
            car.Resting = _fall.Off[car.Slot] = true;
            car.OnDuty = false;
            if (car.Nerve != null)
            {
                _fall.Drivers.Remove(car.Vehicle.SeedKey);
                car.Nerve = null;
            }
            car.Side = car.Lean = 0;
            car.Forget();
            if (car.Slot < Capacity)
            {
                _cars.Remove(car);
                Relink(car.CircuitId);
                return;
            }
            _locals.Remove(car);
            _running.Remove(car);
        }

        private void Rejoin(Car car)
        {
            car.Resting = _fall.Off[car.Slot] = false;
            car.OnDuty = true;
            car.Speed = 0;
            if (car.Slot < Capacity)
            {
                InOrder(_cars, car);
                Relink(car.CircuitId);
                return;
            }
            InOrder(_locals, car);
            if (_ready && car.Route.Near(_focus, 305)) InOrder(_running, car);
        }

        // The lists keep the order a loaded save would build them in.
        private static void InOrder(List<Car> cars, Car car)
        {
            int i = cars.Count;
            while (i > 0 && cars[i - 1].Slot > car.Slot) i--;
            cars.Insert(i, car);
        }

        /// <summary>Everyone on a circuit follows whoever is ahead of them now.</summary>
        private void Relink(int circuit)
        {
            _ring.Clear();
            foreach (Car car in _cars)
                if (car.CircuitId == circuit) _ring.Add(car);
            _ring.Sort((a, b) => a.Metres.CompareTo(b.Metres));
            for (int i = 0; i < _ring.Count; i++) _ring[i].Leader = _ring[(i + 1) % _ring.Count];
        }

        /// <summary>
        /// Brings the streets towards how full they should be now. Straight after the outbreak begins (or the clock is
        /// moved by hand) all at once; from then on only what the survivor cannot see changes by itself.
        /// </summary>
        private void Thin(Vec3 eye, double now)
        {
            bool all = !_fall.Settled;
            _fall.Settled = true;
            // Without an outbreak whose turn it is follows from the clock: by day there is nothing to save.
            int round = _fall.Round = _timeline != null ? (_fall.Round + 1) % Rounds : (int)((long)(now * 4) % Rounds);
            double hour = _world.Clock.Hours24;
            bool stirred = false;
            foreach (Car car in _fleet)
            {
                // By slot, not by place in the list: a loaded game no longer has the cars that were left behind.
                if ((!all && car.Slot % Rounds != round) || (!car.OnDuty && !car.Resting)) continue;
                DistrictStage stage = _timeline?.StageOf(car.Home, now) ?? DistrictStage.Calm;
                bool wanted = car.Order < OutbreakTimeline.CarFactor(stage, hour);
                if (car.OnDuty)
                {
                    float d = Vec3.DistanceXZ(car.Vehicle.Position, eye);
                    if (!wanted && (all || d > OutOfSight)) StandDown(car);
                    else if (!wanted && stage >= DistrictStage.Falling && !stirred) stirred = Park(car, now);
                    else if (stage == DistrictStage.Evacuation && d < 200 && !all && Roll(StreetPerson.DriverKey + car.Slot, "jam") < .02f)
                        _host.Cry(StreetSound.Horn, car.Vehicle.Position, HornNoise, "car horn");
                }
                else if (wanted)
                {
                    if (Room(car, eye, all)) Rejoin(car);
                }
                else if (stage >= DistrictStage.Falling && !all && !stirred) stirred = Strand(car, eye);
            }
            if (_timeline == null) return;
            for (int i = all ? 0 : round; i < _districts.Count; i += all ? 1 : Rounds)
            {
                District area = _districts[i];
                if (!area.HasPedestrian || area.Taken || area.Panic != null) continue;
                DistrictStage stage = _timeline.StageOf(area.Home, now);
                bool wanted = area.Order < OutbreakTimeline.WalkerFactor(stage, hour);
                // Once a district falls nobody comes back out.
                if (!all && area.Indoors && stage >= DistrictStage.Falling) wanted = false;
                if (wanted != area.Indoors) continue;
                if (all || Vec3.DistanceXZ(area.A, eye) > OutOfSight) SetIndoors(area, !wanted);
                else if (!stirred) stirred = wanted ? ComeOut(area) : GoHome(area, now);
            }
        }

        private bool Park(Car car, double now)
        {
            if (car.Nerve != null && car.Nerve.Mood != DriverMood.Calm || now < car.HailedUntil) return false;
            foreach (DriverNerve other in _fall.Drivers.Values)
                if (other.Mood == DriverMood.Park) return false;
            if (!CanPullUp(car)) return false;
            DriverNerve n = Unsettle(car);
            n.Mood = DriverMood.Park;
            n.Until = now + 12;
            return true;
        }

        /// <summary>One of the cars that never left: found standing at the kerb, some with the key still in.</summary>
        private bool Strand(Car car, Vec3 eye)
        {
            if (car.DroveOff) return false;
            Replace(car);
            float d = Vec3.DistanceXZ(car.Vehicle.Position, eye);
            if (d < OutOfSight || d > LeftWithin) return false;
            DeterministicRandom rng = DeterministicRandom.Derive(_world.Seed, "outbreak:left:" + car.Vehicle.SeedKey);
            if (!rng.Chance(LeftBehind))
            {
                car.DroveOff = true;
                return false;
            }
            car.Speed = 0;
            if (!CanPullUp(car) || _host.Seen(car.Vehicle.Position)) return false;
            Rejoin(car);
            car.Side = KerbSide;
            Replace(car);
            car.LongLeft = true;
            bool left = _host.LeaveCar(car, rng.Chance(LeftWithKey));
            if (left) _fall.Off[car.Slot] = false;
            else
            {
                car.LongLeft = false;
                StandDown(car);
            }
            return left;
        }

        /// <summary>Whether a car may turn into the street where its round has it now.</summary>
        private bool Room(Car car, Vec3 eye, bool all)
        {
            Replace(car);
            Vec3 at = car.Vehicle.Position;
            bool room = (all || Vec3.DistanceXZ(at, eye) > OutOfSight) && !car.InJunction;
            if (room)
                foreach (Car other in _cars)
                    if (Vec3.DistanceXZ(other.Vehicle.Position, at) < 16f) room = false;
            if (room)
                foreach (Car other in _locals)
                    if (Vec3.DistanceXZ(other.Vehicle.Position, at) < 16f) room = false;
            if (car.Slot < Capacity) return room;
            if (room)
                foreach (Passage gate in _passages[car.Slot - Capacity])
                {
                    Car other = _services[gate.Other];
                    float before = 12f + car.Overhang, into = (car.Metres - gate.Start + before + car.Route.Length) % car.Route.Length;
                    if (other != null && other.OnDuty && into < gate.Span + before + car.Overhang) room = false;
                }
            // Round the block out of sight, and try again.
            if (!room) car.Cursor = _world.TrafficDelays[car.Vehicle.SeedKey] = (car.Cursor + 4) % car.Route.Period;
            return room;
        }

        private bool GoHome(District area, double now)
        {
            if (area.Walking || now < area.TalkingUntil) return false;
            Vec3 at = Ground(area.Position);
            if (!NearestDoor(at, default, default, false, null, out StreetMap.Door door))
            {
                if (_host.Seen(at)) return false;
                SetIndoors(area, true);
                return true;
            }
            StreetPerson p = Walks(area, at, StreetMood.Leave);
            TakeDoor(p, door);
            return true;
        }

        private bool ComeOut(District area)
        {
            Vec3 post = Ground(area.Position);
            if (Frightens(post, out _)) return false;
            if (!NearestDoor(post, default, default, false, null, out StreetMap.Door door))
            {
                if (_host.Seen(post)) return false;
                SetIndoors(area, false);
                return true;
            }
            SetIndoors(area, false);
            StreetPerson p = Walks(area, Ground(door.Step), StreetMood.Return);
            p.Path.Add(door.Kerb);
            p.Path.Add(area.Position);
            p.Yaw = door.Yaw;
            p.Timer = OutSeconds;
            return true;
        }

        private StreetPerson Walks(District area, Vec3 at, StreetMood mood)
        {
            var p = new StreetPerson { Key = area.Index, Look = area.Look, Mood = mood, At = at, Threat = at };
            area.Panic = p;
            _fall.People.Add(p);
            return p;
        }

        /// <summary>Everybody leaves at once: stop and go all the way out of the city.</summary>
        private void Crawl(Car car, double now)
        {
            if (_timeline == null || car.InJunction || (car.Nerve != null && car.Nerve.Mood != DriverMood.Calm) ||
                _timeline.StageOf(car.Home, now) != DistrictStage.Evacuation) return;
            car.Hold = Math.Max(car.Hold, .45 + .45 * Math.Sin(now * .45 + car.Slot * 1.7));
        }
    }
}

namespace Afterfall.Domain.Outbreak
{
    public sealed partial class OutbreakState
    {
        /// <summary>Cars off the road, by slot.</summary>
        public bool[] Off { get; set; } = System.Array.Empty<bool>();

        /// <summary>False until the streets have been brought in line with the stage once, all at the same time.</summary>
        public bool Settled { get; set; }

        /// <summary>Which part of the streets had its turn last.</summary>
        public int Round { get; set; }
    }
}
