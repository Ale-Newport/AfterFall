using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    /// <summary>Coast3 intersections. Very short links share one controller and one protected crossing.</summary>
    public sealed partial class StreetTraffic
    {
        public sealed class Signal
        {
            public Vec3 Bar { get; internal set; }
            public Vec3 Pole { get; internal set; }
            public float Heading { get; internal set; }
            /// <summary>The whole metres of the street it stops.</summary>
            public int Width { get; internal set; }

            /// <summary>Whether that street runs between kerbs and pavements.</summary>
            public bool Kerbed { get; internal set; }

            /// <summary>Whether a stop line is painted for it: not on the lanes and tracks, which are narrower than any street with pavements.</summary>
            public bool Lined => Width >= 5;
            public int Phase { get; internal set; }
            public int Group { get; internal set; }
        }

        public sealed partial class District
        {
            public Vec3[] Nodes { get; internal set; }
            public string SurvivorKey { get; internal set; }
            public bool HasPedestrian { get; internal set; }
            internal int Seed;
            public int Index { get; internal set; }
            private SurvivorSeed _identity;
            internal SurvivorSeed Identity
            {
                get
                {
                    if (_identity != null) return _identity;
                    _identity = SurvivorSeeds.Make(Seed, SurvivorKey, A, "", "on the coast");
                    _identity.Outfit = Outfit;
                    return _identity;
                }
            }

            /// <summary>What the walker looks like (<see cref="PersonLook"/>): as their name has it, and unlike those of the crossings around.</summary>
            public int Outfit { get; internal set; }

            /// <summary>Who the walker is, for as long as there is anything left of them.</summary>
            public string Look => SurvivorKey + StreetPerson.OutfitMark + Outfit;
            public string Name => Identity.Name;
            public string WantsItem => Identity.WantsItem;
            public int WantsCount => Identity.WantsCount;
            internal double TalkingUntil;
            public bool Talking(double now) => HasPedestrian && !Walking && now < TalkingUntil;

            /// <summary>Every way in, with a light or without: where the traffic stops and when it goes.</summary>
            public Signal[] Approaches { get; internal set; }

            /// <summary>
            /// The traffic lights that stand here. There are some where a street with pavements comes in, for it and for the main
            /// roads it meets; whoever comes out of a lane goes when they are red. Out in the country and where only lanes meet
            /// there are none, and the drivers take turns (<see cref="Lit"/>).
            /// </summary>
            public Signal[] Heads { get; private set; }

            /// <summary>Whether traffic lights stand here at all.</summary>
            public bool Lit => Heads.Length > 0;

            /// <summary>Whether the people who cross here have lights of their own: only over a street with pavements for them to wait on.</summary>
            public bool WalkPosted { get; private set; }

            internal void PlaceLights(BasinWorld basin)
            {
                foreach (Signal way in Approaches)
                {
                    double yaw = way.Heading * Math.PI / 180;
                    way.Kerbed = basin.KerbedAt(way.Bar, (float)Math.Sin(yaw), (float)Math.Cos(yaw), .9f);
                }
                Heads = Array.Exists(Approaches, way => way.Kerbed) ? Array.FindAll(Approaches, way => way.Lined) : Array.Empty<Signal>();
                Vec3 over = (B - A).Normalized;
                WalkPosted = Lit && basin.KerbedAt(Vec3.Lerp(A, B, .5f), over.Z, -over.X, .5f);
            }

            public Vec3 A { get; internal set; }
            public Vec3 B { get; internal set; }

            /// <summary>How far to the right of where people wait, as they face the crossing, their own light stands.</summary>
            public const float WalkPostAside = 1.47f;
            private Vec3[] _posts;

            /// <summary>Every post of the crossing, on the plan: the traffic lights, then the two lights for people on foot at A and at B.</summary>
            public Vec3[] Posts
            {
                get
                {
                    if (_posts != null) return _posts;
                    var posts = new List<Vec3>();
                    foreach (Signal head in Heads) posts.Add(head.Pole);
                    if (WalkPosted)
                    {
                        Vec3 over = (B - A).Normalized, right = new Vec3(over.Z, 0, -over.X) * WalkPostAside;
                        posts.Add(A + right);
                        posts.Add(B - right);
                    }
                    return _posts = posts.ToArray();
                }
            }

            public int Offset { get; internal set; }
            public string Key { get; internal set; }
            public float Progress { get; private set; }
            public bool Returning { get; private set; }
            public bool Walking { get; internal set; }
            public bool WalkLit { get; private set; }
            public Vec3 Position => Vec3.Lerp(A, B, Progress) + Beside;
            public NorthbridgeJunction.Light Light(Signal head, double now) => NorthbridgeJunction.Signal(head.Phase, now + Offset);
            internal bool BlockedBy(Vec3 p, float more = 0f)
            {
                float reach = 3.2f + more;
                if (Math.Abs(p.X - A.X) > Math.Abs(A.X - B.X) + reach ||
                    Math.Abs(p.Z - A.Z) > Math.Abs(A.Z - B.Z) + reach) return false;
                return WorldLayout.DistanceToSegmentXZ(p.X, p.Z, A, B, out _) < reach;
            }

            internal void Restore(double phase)
            {
                Returning = phase >= 1;
                Progress = (float)(Returning ? 2 - phase : phase);
                Walking = Progress > 0 && Progress < 1;
            }

            internal void Step(StreetTraffic system, double now, float dt)
            {
                WalkLit = NorthbridgeJunction.Walk(now + Offset) && system.Clear(this);
                if (!OnStreet || Halts(now) || (!Walking && (!WalkLit || now < TalkingUntil || system._world.Clock.IsNight))) return;
                float delta = dt * 1.76f / Vec3.DistanceXZ(A, B);
                Progress = Math.Clamp(Progress + (Returning ? -delta : delta), 0, 1);
                Walking = Progress > 0 && Progress < 1;
                if (!Walking) Returning = Progress >= 1;
                GiveBerth(system.OnTheWay(this));
                system._world.TrafficDelays[Key] = Returning ? 2d - Progress : Progress;
            }
        }

        public readonly struct Stop
        {
            public readonly float Metres;
            public readonly Signal Head;

            internal Stop(float metres, Signal head)
            {
                Metres = metres;
                Head = head;
            }
        }

        private readonly struct Passage
        {
            public readonly int Other;
            public readonly float Start, Span;

            public Passage(int other, float start, float span)
            {
                Other = other;
                Start = start;
                Span = span;
            }
        }

        private Car[] _services;
        private Passage[][] _passages;
        private readonly List<District> _districts = new List<District>(), _near = new List<District>();
        private readonly List<Car> _locals = new List<Car>(), _running = new List<Car>();
        public IReadOnlyList<District> Districts => _districts;
        public IReadOnlyList<District> Nearby => _near;
        public IReadOnlyList<Car> LocalCars => _locals;
        public IReadOnlyList<Car> NearbyCars => _running;
        private Vec3 _focus;
        private bool _ready;
        private double _localTime;

        private static string Coordinate(Vec3 p) => (int)Math.Round(p.X * 100) + ":" + (int)Math.Round(p.Z * 100);

        public bool CanMeet(District area) => area != null && area.OnStreet &&
            (uint)area.Index < (uint)_districts.Count && _districts[area.Index] == area;

        public OpResult Invite(District area, ColonySystem colony)
        {
            string afraid = AfraidLine(area);
            if (afraid != null) return OpResult.Fail("afraid", $"{area.Name}: \"{afraid}\"");
            if (!CanMeet(area)) return OpResult.Fail("missing", "There is nobody here.");
            if (_world.Player.InVehicle) return OpResult.Fail("driving", "Get out of the vehicle to talk.");
            Vec3 p = area.Position;
            Vec3 ground = _world.Layout.Ground(p.X, p.Z);
            if (Vec3.Distance(ground, _world.Player.Position) > 4f)
                return OpResult.Fail("too_far", "Move closer to talk.");
            // Reserve the identity before the colony publishes the joined event.
            area.HasPedestrian = false;
            OpResult result = colony.InviteWalker(area.Identity, ground);
            if (!result.Ok)
            {
                area.HasPedestrian = true;
                area.TalkingUntil = _world.Clock.ElapsedSeconds + 8;
                return result;
            }
            area.Walking = false;
            _world.TrafficDelays.Remove(area.Key);
            return result;
        }

        private readonly List<int> _around = new List<int>();

        /// <summary>The walker's look, unlike those at the crossings close by that are there already.</summary>
        private int LookFor(District area)
        {
            _around.Clear();
            foreach (District other in _districts)
                if (Math.Abs(other.A.X - area.A.X) < PersonLook.Together && Vec3.DistanceXZ(other.A, area.A) < PersonLook.Together) _around.Add(other.Outfit);
            return PersonLook.Choose(area.SurvivorKey, SurvivorSeeds.IsWoman(SurvivorSeeds.FirstNameOf(_world.Seed, area.SurvivorKey)), _around);
        }

        // Everything about the crossings that the survey fixes: no lights, walkers or cars yet.
        private static District[] ReadCrossings(BinaryReader reader, out Signal[] heads, out int circuits)
        {
            int Read() => reader.ReadInt32();
            Vec3 Point() => new Vec3(Read() * .01f, 0, Read() * .01f);
            var areas = new District[Read()];
            heads = new Signal[Read()];
            circuits = Read();
            int h = 0;
            for (int i = 0; i < areas.Length; i++)
            {
                var nodes = new Vec3[Read()];
                for (int j = 0; j < nodes.Length; j++) nodes[j] = Point();
                District area = areas[i] = new District
                {
                    Nodes = nodes,
                    Index = i,
                    A = Point(),
                    B = Point(),
                    Approaches = new Signal[Read()],
                    Offset = ((int)nodes[0].X * 5 + (int)nodes[0].Z * 7 + 11) % NorthbridgeJunction.Cycle
                };
                for (int j = 0; j < area.Approaches.Length; j++)
                    heads[h++] = area.Approaches[j] = new Signal
                    {
                        Bar = Point(), Pole = Point(), Heading = Read() * .01f, Width = Read(), Phase = Read(), Group = i
                    };
            }
            return areas;
        }

        private static BinaryReader OpenSurvey() => new BinaryReader(new DeflateStream(
            new MemoryStream(Convert.FromBase64String(string.Concat(CoastSignals.Data))), CompressionMode.Decompress));

        /// <summary>The crossings of the hillside coast with their lights, for whoever plans a drive ahead: nobody walks at these.</summary>
        internal static District[] Crossings(BasinWorld basin)
        {
            using BinaryReader reader = OpenSurvey();
            District[] areas = ReadCrossings(reader, out _, out _);
            foreach (District area in areas) area.PlaceLights(basin);
            // As in the streets, or a bus would plan for other lights than it meets.
            Agree(areas);
            return areas;
        }

        private void LoadDistricts(HashSet<string> transferred)
        {
            _localTime = _world.Clock.ElapsedSeconds;
            using BinaryReader reader = OpenSurvey();
            int Read() => reader.ReadInt32();
            Vec3 Point() => new Vec3(Read() * .01f, 0, Read() * .01f);
            var settled = new HashSet<string>();
            foreach (var person in _world.Colonists.Values) settled.Add(person.SeedKey);
            // Nor is anyone at their crossing who joined, left again and was lost to the infected.
            settled.UnionWith(_world.Outbreak.Gone);
            District[] areas = ReadCrossings(reader, out Signal[] heads, out int count);
            foreach (District area in areas)
            {
                area.Seed = _world.Seed;
                area.SurvivorKey = "survivor:street:" + Coordinate(area.Nodes[0]);
                area.HasPedestrian = !settled.Contains(area.SurvivorKey);
                area.Key = "commuter:walk:" + Coordinate(area.Nodes[0]);
                area.Outfit = LookFor(area);
                area.PlaceLights(_basin);
                if (area.HasPedestrian && _world.TrafficDelays.TryGetValue(area.Key, out double phase) && phase < 2) area.Restore(phase);
                _districts.Add(area);
            }
            Agree(_districts);
            _services = new Car[count];
            _passages = new Passage[count][];
            int old = NorthbridgeLanes.Circuits.Length;
            for (int i = 0; i < count + old; i++)
            {
                string key = null;
                float start = 0;
                int[] points = null;
                if (i >= old)
                {
                    key = "commuter:local:" + Coordinate(Point());
                    start = Read() * .01f;
                    var shared = _passages[i - old] = new Passage[Read()];
                    for (int j = 0; j < shared.Length; j++) shared[j] = new Passage(Read(), Read() * .01f, Read() * .01f);
                    points = new int[Read() * 2];
                    for (int j = 0; j < points.Length; j++) points[j] = Read();
                }
                var marks = new Stop[Read()];
                for (int j = 0; j < marks.Length; j++) marks[j] = new Stop(Read() * .01f, heads[Read()]);
                if (i < old)
                {
                    foreach (var existing in _cars)
                        if (existing.CircuitId == i) existing.Stops = marks;
                    continue;
                }
                if (transferred.Contains(key)) continue;
                var route = new Circuit(points, -1);
                var car = new Car(i, 0, 1, route, Capacity + i - old) { Stops = marks };
                _services[i - old] = car;
                car.Vehicle.SeedKey = key;
                car.Cursor = _world.TrafficDelays.TryGetValue(key, out double cursor)
                    ? cursor % route.Period : route.TimeAt(start);
                car.Place(_basin, car.Cursor - car.Phase);
                _locals.Add(car);
            }
        }

        // Local circuits are short. Freeze outside the simulation window. Persist their
        // clocks (including walkers part way across) alongside the eight continuous lines.
        private void RefreshWindow(Vec3 eye)
        {
            if (_ready && Vec3.DistanceXZ(_focus, eye) < 32) return;
            _ready = true;
            _focus = eye;
            // Nobody looks at a crossing that drops out, so it must not stay closed. Those still near are looked at again before a car moves.
            foreach (var area in _near) area.Held = false;
            _near.Clear();
            foreach (var car in _running)
                if (!car.Route.Near(eye, 305)) LeaveLane(car);
            _running.Clear();
            foreach (var area in _districts)
                if (Vec3.DistanceXZ(eye, area.A) < 365) _near.Add(area);
            foreach (var car in _locals)
                if (car.Route.Near(eye, 305)) _running.Add(car);
            SettleLanes(eye);
        }

        // Filter world collections once per step. A vehicle checks obstacles within
        // 250 m of the player plus its braking distance. Crossings extend to the edge
        // of the 365 m window, plus 32 m of travel and the full width of a road.
        private readonly List<Vec3> _people = new List<Vec3>();
        private readonly List<Standing> _parked = new List<Standing>();
        private void GatherObstacles(Vec3 eye)
        {
            _people.Clear();
            _parked.Clear();
            foreach (var c in _world.Colonists.Values)
                if (Math.Abs(c.Position.X - eye.X) < 270 && Math.Abs(c.Position.Z - eye.Z) < 270)
                    _people.Add(c.Position);
            foreach (var v in _world.Vehicles.Values)
                if (Math.Abs(v.Position.X - eye.X) < 430 && Math.Abs(v.Position.Z - eye.Z) < 430)
                    _parked.Add(new Standing(v));
            if (Guest != null) _parked.Add(new Standing(Guest, Outbreak.DepartureWay.HalfWidth, Outbreak.DepartureWay.HalfLength));
        }

        /// <summary>A bus on a way of its own, which the others treat as if it were parked where it is (<see cref="Outbreak.DepartureWay"/>), or null.</summary>
        public VehicleState Guest { get; set; }

        private bool Clear(District area)
        {
            foreach (var car in _running) if (area.BlockedBy(car.Vehicle.Position, car.Overhang)) return false;
            foreach (var car in _cars) if (area.BlockedBy(car.Vehicle.Position, car.Overhang)) return false;
            foreach (var parked in _parked) if (area.BlockedBy(parked.At, parked.Overhang)) return false;
            return !BusBound(area) && !GuestBound(area);
        }

        // Whoever has not set off yet lets it go by, though it has no light of its own; for those on the crossing it waits.
        private bool GuestBound(District area)
        {
            if (Guest == null) return false;
            double yaw = Guest.Yaw * Math.PI / 180;
            var along = new Vec3((float)Math.Sin(yaw), 0f, (float)Math.Cos(yaw));
            for (float on = 0f; on <= Outbreak.DepartureWay.SeenWay; on += 3f)
                if (area.BlockedBy(Guest.Position + along * on)) return true;
            return false;
        }

        private void ReservePassages(Car car)
        {
            int id = car.Slot - Capacity;
            foreach (var gate in _passages[id])
            {
                int mine = Into(car, gate, out float gap);
                if (gap > 12 || mine == Inside) continue;
                Car other = _services[gate.Other];
                if (other == null || !other.OnDuty) continue;
                foreach (var rival in _passages[gate.Other])
                {
                    if (rival.Other != id) continue;
                    // Whoever is further into the shared track has priority. Break simultaneous
                    // arrivals consistently, independent of list order or frame rate.
                    int theirs = Into(other, rival, out float left);
                    if (theirs > mine || (theirs == mine && left < 3 && gate.Other < id))
                        car.Brake(gap);
                }
            }
        }

        private const int Before = 0, NoseIn = 1, Inside = 2;

        /// <summary>
        /// How far a car is into a shared stretch, and how many metres its nose has left to it. The stretch was measured for the
        /// middle of a sedan: whoever is longer is in it sooner, and until its tail is out as well.
        /// </summary>
        private static int Into(Car car, Passage gate, out float gap)
        {
            float length = car.Route.Length, left = (gate.Start - car.Metres + length) % length;
            gap = left - car.Overhang;
            return left > length - gate.Span - car.Overhang ? Inside : gap < 0f ? NoseIn : Before;
        }

        private void ObserveStops(Car car, double now)
        {
            foreach (var mark in car.Stops)
            {
                float distance = mark.Metres - car.Metres;
                if (distance < 0) distance += car.Route.Length;
                // The line was set for the middle of a sedan: whoever is longer stops that much sooner.
                distance -= car.Overhang;
                if (distance >= 12) continue;
                District area = _districts[mark.Head.Group];
                if ((area.Walking && Vec3.DistanceXZ(_focus, area.A) < 365) || area.Held || !Lets(area, mark.Head, distance, now))
                    car.Brake(distance);
            }
        }

        private void LocalObstacles(Car car, Vec3 eye, double now, double dt)
        {
            car.BrakeForDriver(now, dt);
            if (Vec3.DistanceXZ(eye, car.Vehicle.Position) > 250) return;
            MindBuses(car, now, dt);
            if (_fall != null) Dodge(car, now, dt);
            float more = car.Overhang;
            car.YieldTo(eye, _world.Player.InVehicle ? 2.65f : 1.55f, more + (_world.Player.InVehicle ? 6.3f + Driven() : 4.2f));
            foreach (var person in _people) car.YieldTo(person, 1.55f, 4.2f + more);
            Vec3 driven = AtWheel;
            foreach (var parked in _parked)
                if (!car.Clears(parked.At, 2.35f)) car.YieldTo(parked.At.Equals(driven) ? driven : parked.At + car.FromRound, 2.35f, 5.8f + more + parked.Overhang);
            foreach (var area in _near)
            {
                if (!area.Walking) continue;
                // Crossings are planned without a height; whoever walks there is on the road the car is on.
                Vec3 walker = area.Position;
                walker.Y = car.Vehicle.Position.Y;
                car.YieldTo(walker, 1.65f, 4.4f + more);
            }
            if (car.Slot < Capacity)
                foreach (var other in _running) car.YieldTo(other.Vehicle.Position, 2.15f, 5.6f + more + other.Overhang);
            else
                foreach (var other in _cars) car.YieldTo(other.Vehicle.Position, 2.15f, 5.6f + more + other.Overhang);
        }

        private void LocalStep(Vec3 eye, double now)
        {
            float dt = (float)Math.Min(.25, now - _localTime);
            if (dt <= 0) return;
            _localTime = now;
            FollowMains(now);
            FollowSurvivor(eye, dt);
            RefreshWindow(eye);
            foreach (var area in _near) area.Step(this, now, dt);
            if (_fall != null) StepOutbreak(eye, dt);
            if (_sirens.Count > 0) StepSirens(eye, dt);
            foreach (var car in _running)
            {
                car.Hold = 0;
                ReservePassages(car);
                ObserveStops(car, now);
                LocalObstacles(car, eye, now, dt);
            }
            foreach (var car in _running)
            {
                car.Cursor = (car.Cursor + dt * (1 - car.Hold) * car.Haste) % car.Route.Period;
                _world.TrafficDelays[car.Vehicle.SeedKey] = car.Cursor;
                float old = car.Metres;
                if (car.Hold < 1 || car.Sliding) car.Place(_basin, car.Cursor - car.Phase);
                car.Speed = ((car.Metres - old + car.Route.Length) % car.Route.Length) / dt;
                KeepLane(car, eye, dt);
            }
        }
    }
}
