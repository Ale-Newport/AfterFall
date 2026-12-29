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

            // Look by look: where it will be, and how far to the right of its plan that is.
            internal readonly BusPose[] Track = new BusPose[Sees];
            internal readonly float[] Swings = new float[Sees];

            internal Bus(TransitLine line)
            {
                Line = line;
                Vehicle = line.CreateVehicle();
            }
        }

        public sealed partial class Car
        {
            /// <summary>Where it makes room for a bus: metres to the right of its lane, or NaN while no bus is in its way.</summary>
            internal float BusSide = float.NaN;
        }

        /// <summary>How far ahead everybody looks for a bus: so many looks, half a second apart.</summary>
        private const int Looks = 21;

        /// <summary>As many looks as a whole turn takes: nobody waits where the end of it comes by.</summary>
        private const int Sees = 36;
        private const double LookSeconds = .5;

        /// <summary>From how far a bus is minded, and how far a driver looks for one (m).</summary>
        private const float BusSeen = 420f, BusMinded = 125f;

        /// <summary>How far the bus leaves its lane at most: to the left around what stands at the kerb, and to the right.</summary>
        internal const float SwingLeft = 1.9f, SwingRight = .6f;

        /// <summary>How far it swings out for a car that has pulled over for it, and how far a driver swings around a standing bus.</summary>
        private const float SwingForCar = 1f, PassBus = 1.6f;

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

        private void StepBuses(Vec3 eye, double now)
        {
            _horns.Clear();
            BusComing = float.PositiveInfinity;
            foreach (Bus bus in _buses)
            {
                double at = ServiceTime(bus.Line, now);
                BusPose plan = bus.Line.Pose(at);
                bus.Near = Math.Abs(plan.At.X - eye.X) < BusSeen && Math.Abs(plan.At.Z - eye.Z) < BusSeen;
                if (!bus.Near) continue;
                bus.Ended = at < now;
                LookBeside(plan.At);
                for (int k = 0; k < Sees; k++)
                    bus.Track[k] = k == 0 || !bus.Ended ? Swung(bus.Line, at + k * LookSeconds, out bus.Swings[k]) : bus.Track[0];
                bus.Pose = bus.Track[0];
                bus.Nose = bus.Line.Stand(bus.Pose, bus.Vehicle);
                if (Math.Abs(bus.Pose.Speed) < .3f) continue;
                bool inWay = WarnSurvivor(bus, eye);
                inWay |= Startle(bus);
                if (inWay && now - bus.HornAt >= BusHornPause)
                {
                    bus.HornAt = now;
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
            car.Side > .1f && Math.Abs(car.Vehicle.Position.X - middle.X) < reach && Math.Abs(car.Vehicle.Position.Z - middle.Z) < reach;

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

        /// <summary>
        /// Where a bus is at a time, with the room it makes for what stands in the road then. It follows from the time and from
        /// where things stand, so it is the same after a save.
        /// </summary>
        private BusPose Swung(TransitLine line, double at, out float swing)
        {
            BusPose pose = line.Pose(at);
            swing = Swing(line, pose, at);
            const double soon = .4;
            BusPose next = line.Pose(at + soon);
            float then = Swing(line, next, at + soon);
            if (swing == 0f && then == 0f) return pose;
            Vec3 ahead = pose.Ahead;
            pose.At += new Vec3(ahead.Z, 0f, -ahead.X) * swing;
            // The nose leads the way out and back.
            float way = Vec3.DistanceXZ(next.At, pose.At);
            if (way > .5f) pose.Yaw += Math.Clamp((float)(Math.Atan2(then - swing, way) * 180 / Math.PI), -10f, 10f);
            return pose;
        }

        /// <summary>Metres to the right of its lane (left: below 0) that keep a bus clear of what stands on either side of it.</summary>
        private float Swing(TransitLine line, in BusPose pose, double at)
        {
            if (pose.Free <= 0f) return 0f;
            Vec3 ahead = pose.Ahead;
            float left = 0f, right = 0f;
            foreach (Standing s in _beside)
            {
                if (Math.Abs(s.At.X - pose.At.X) > 22f || Math.Abs(s.At.Z - pose.At.Z) > 22f) continue;
                Room(pose.At, ahead, s.At, s.Yaw, s.HalfWidth, s.HalfLength, 1f, SwingLeft, ref left, ref right);
            }
            foreach (Bus other in _buses)
            {
                if (other.Line == line || !other.Near) continue;
                double then = ServiceTime(other.Line, at);
                BusRun run = other.Line.Run;
                if (Vec3.DistanceXZ(run.A.Stand, pose.At) > 24f && Vec3.DistanceXZ(run.B.Stand, pose.At) > 24f) continue;
                BusPose b = other.Line.Pose(then);
                if (b.AtStop) Room(pose.At, ahead, b.At, b.Yaw, BusRun.HalfWidth, BusRun.HalfLength, 1f, SwingLeft, ref left, ref right);
            }
            foreach (Car car in _besideCars) RoomForCar(pose.At, ahead, car, ref left, ref right);
            return Math.Clamp(right - left, -SwingLeft, SwingRight) * pose.Free;
        }

        // A driver who has pulled over gets some room, and more who can go no further.
        private static void RoomForCar(Vec3 at, Vec3 ahead, Car car, ref float left, ref float right)
        {
            Vec3 p = car.Vehicle.Position;
            if (Math.Abs(p.X - at.X) > 22f || Math.Abs(p.Z - at.Z) > 22f || car.Forward.X * ahead.X + car.Forward.Z * ahead.Z < .7f) return;
            Room(at, ahead, p, car.Vehicle.Yaw, car.HalfWidth, car.HalfLength, Math.Min(1f, (car.Side - .1f) / .4f), SwingForCar + (SwingLeft - SwingForCar) * Math.Clamp((car.Side - 1.6f) / .8f, 0f, 1f), ref left, ref right);
        }

        private static void Room(Vec3 at, Vec3 ahead, Vec3 thing, float yaw, float halfWidth, float halfLength, float share, float most, ref float left, ref float right)
        {
            float x = thing.X - at.X, z = thing.Z - at.Z, along = x * ahead.X + z * ahead.Z, aside = x * ahead.Z - z * ahead.X;
            Vec3 way = BusRun.Along(yaw);
            float cos = Math.Abs(way.X * ahead.X + way.Z * ahead.Z), sin = Math.Abs(way.X * ahead.Z - way.Z * ahead.X);
            float wide = cos * halfWidth + sin * halfLength, deep = cos * halfLength + sin * halfWidth;
            float gap = Math.Abs(along) - BusRun.HalfLength - deep;
            if (gap > 11f) return;
            // On which side it stands decides on which side it is passed.
            bool onRight = aside > -.35f;
            float need = BusRun.HalfWidth + wide + .3f - Math.Abs(aside) * (onRight == aside >= 0f ? 1f : -1f);
            if (need <= 0f) return;
            float near = Math.Clamp((11f - gap) / 10f, 0f, 1f);
            need = Math.Min(need, most) * near * near * (3f - 2f * near) * share;
            if (onRight) left = Math.Max(left, need);
            else right = Math.Max(right, need);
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

            // Held up by something else it stays about where it is, and whoever comes reaches it there. If nobody does, or it
            // rolls, what counts is where it will be.
            bool held = car.Hold > .05 || car.Speed < 3f;
            int mine = -1, its = -1;
            float right = 0f, left = 0f, over = 0f;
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
                        if (Crosses(p, cos)) continue;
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
                if (over > 0f && its <= 10) Aside(car, Math.Min(over, 2.2f));
            }
            else if (ahead > 0f)
            {
                // Behind it. Round a corner the way to it is longer than it looks.
                float room = (along && before > 0f ? before : _laneMetres[mine] + ahead) - both;
                bool stands = bus.Pose.AtStop && (bus.Ended || bus.Track[14].AtStop);
                if (!stands || left > PassBus || !RoomToPass(car, bus) || (car.Side > -.8f && RedBefore(car, before + both + 1f, now))) car.Brake(room - 1.2f);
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
                if (car.Side < -.3f || (car.Side < .3f && left < right && left < PassBus && RoomToPass(car, bus)))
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
            Aside(car, Math.Min(right, KerbSide));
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
                for (int k = Math.Max(0, j - 3); k <= Math.Min(Looks - 1, j + 3) && meets < 0; k++)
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

        // No place is out of its way until it is through. That is no reason to drive into its side: they stop there, and go on as
        // soon as it has moved off.
        private void StopShort(Car car, Bus bus)
        {
            Aside(car, car.Side);
            for (int j = 1; j < 8; j++)
            {
                if (!Meets(car, _laneAt[j], _laneWay[j], car.Side, bus.Track[j], .1f)) continue;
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
            if (Math.Abs(car.Side) > .8f) return true;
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
