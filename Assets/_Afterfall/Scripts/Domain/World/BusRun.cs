using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    /// <summary>Where a service bus is at a moment, and what its driver is doing there.</summary>
    public struct BusPose
    {
        /// <summary>The middle of the bus on the plan.</summary>
        public Vec3 At;

        /// <summary>The way it points (degrees).</summary>
        public float Yaw;

        /// <summary>How fast it goes that way (m/s): below 0 while it backs.</summary>
        public float Speed;

        /// <summary>The driver's foot is on the brake.</summary>
        public bool Braking;

        /// <summary>It stands at its stop.</summary>
        public bool AtStop;

        /// <summary>It is turning round at the end of its line, across the whole road.</summary>
        public bool Turning;

        /// <summary>From 0 to 1, how far it may leave its lane for something in the way: not at all where it stands or turns round.</summary>
        internal float Free;

        public Vec3 Ahead
        {
            get
            {
                double yaw = Yaw * Math.PI / 180;
                return new Vec3((float)Math.Sin(yaw), 0f, (float)Math.Cos(yaw));
            }
        }
    }

    /// <summary>
    /// The round of a service bus from one end of its line to the other and back, planned once: in the right-hand lane, up to
    /// the kerb at the stops, turned round in three moves at each end, and held at the lights that will be red. The lights and
    /// the round share one clock, so every round is the same, and where the bus is follows from the time alone.
    /// </summary>
    internal sealed class BusRun
    {
        /// <summary>Half the width and length of the bus, and how far its axles stand from its middle (m).</summary>
        internal const float HalfWidth = 1.13f, HalfLength = 3.65f, Axle = 2.37f;

        /// <summary>How far before its middle the door is, on its right (m).</summary>
        internal const float Door = 1.25f;

        /// <summary>Its speed on an open road, and while it turns round (m/s).</summary>
        internal const float Cruise = 8.3f, TurnPace = 2.2f;

        /// <summary>Seconds it stands at its stop at least.</summary>
        internal const int Layover = 8;

        /// <summary>Seconds between its arrival and the time it is due, at least.</summary>
        private const float LeastRest = 4f;

        private const float SpeedsUp = 1.1f, SlowsDown = 1.4f, StopsHard = 2.6f, CornerPull = 1.7f, SlowestCorner = .7f, TurnsAtMost = 1f;
        private const double Tick = .25;
        private const int Ticks = 4, Step = 5 * NorthbridgeJunction.Cycle;

        /// <summary>
        /// An end of a line. The bus arrives at the kerb on its right and turns round from there. Where the stop is on that side
        /// it stands first; otherwise it comes back and stands on the other side.
        /// </summary>
        internal struct End
        {
            public bool TurnsFirst;
            public Shape Turn;

            /// <summary>Where the turn begins, where it ends, and where the bus stands: the place, and the way it points.</summary>
            public Vec3 Begin, Exit, Stand;
            public float BeginYaw, ExitYaw, StandYaw;

            /// <summary>Metres along the road, as the bus arrives on it, of the three.</summary>
            public float BeginAt, ExitAt, StandAt;
        }

        /// <summary>A light the bus has to mind: metres of the round where it waits, and when that light is green.</summary>
        internal struct Gate
        {
            public float At;
            public int Phase, Offset;
        }

        // ------------------------------------------------------------------ the turn

        /// <summary>
        /// Turning round in three moves: ahead to the left, back to the right, ahead to the left. The back axle runs on arcs,
        /// the rest of the bus follows. Seen from where the middle of the bus begins: X to its right, Z ahead.
        /// </summary>
        internal sealed class Shape
        {
            internal readonly List<Vec3> At = new List<Vec3>();
            /// <summary>Degrees to the left.</summary>
            internal readonly List<float> Left = new List<float>();
            /// <summary>The places in the list where the bus stops to change direction.</summary>
            internal readonly int FirstStop, SecondStop;
            /// <summary>The farthest any corner gets to the left and to the right.</summary>
            internal readonly float LeftMost, RightMost;
            internal Vec3 Last => At[At.Count - 1];

            private Shape(float across, float radius, float first, float second)
            {
                float x = 0f, z = -Axle, from = 0f;
                void Arc(float to, float side)
                {
                    // Around a point beside the back axle: on its left for the moves ahead, on its right for the one back.
                    float cx = x - side * radius * Cos(from), cz = z - side * radius * Sin(from);
                    int steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(to - from) / 4f));
                    for (int i = At.Count == 0 ? 0 : 1; i <= steps; i++)
                    {
                        float a = from + (to - from) * i / steps;
                        x = cx + side * radius * Cos(a);
                        z = cz + side * radius * Sin(a);
                        At.Add(new Vec3(x - Axle * Sin(a), 0f, z + Axle * Cos(a)));
                        Left.Add(a);
                    }
                    from = to;
                }
                Arc(first, 1f);
                FirstStop = At.Count - 1;
                Arc(second, -1f);
                SecondStop = At.Count - 1;
                Arc(180f, 1f);
                for (int i = 0; i < At.Count; i++)
                {
                    float wide = Math.Abs(Sin(Left[i])) * HalfLength + Math.Abs(Cos(Left[i])) * HalfWidth;
                    LeftMost = Math.Max(LeftMost, wide - At[i].X);
                    RightMost = Math.Max(RightMost, wide + At[i].X);
                }
            }

            private static float Cos(float degrees) => (float)Math.Cos(degrees * Math.PI / 180);
            private static float Sin(float degrees) => (float)Math.Sin(degrees * Math.PI / 180);

            /// <summary>
            /// The turn that brings the bus <paramref name="across"/> metres to the left and stays best between a kerb
            /// <paramref name="right"/> metres to its right and one <paramref name="left"/> metres to its left.
            /// </summary>
            internal static Shape Best(float across, float right, float left)
            {
                Shape best = null;
                float least = float.MaxValue;
                for (float radius = 4.2f; radius < 5.5f; radius += .6f)
                    for (float first = 35f; first <= 80f; first += 5f)
                    {
                        double c = Cos(first) - 1 + across / (2 * radius);
                        if (c <= -.7 || c >= Cos(first) - .02) continue;
                        var shape = new Shape(across, radius, first, (float)(Math.Acos(c) * 180 / Math.PI));
                        float over = Math.Max(shape.LeftMost - left, shape.RightMost - right) + (5.4f - radius) * .1f;
                        if (over >= least) continue;
                        least = over;
                        best = shape;
                    }
                return best;
            }
        }

        // ------------------------------------------------------------------ the road

        /// <summary>The middle of a road on the plan, with its width: the way of a line, and a little further where the road goes on.</summary>
        internal sealed class Road
        {
            internal readonly Vec3[] Points;
            private readonly float[] _metres, _half;
            internal float Length => _metres[_metres.Length - 1];

            /// <summary>Metres along it of the first and the last place that belong to the line.</summary>
            internal readonly float First, Last;

            internal Road(IReadOnlyList<Vec3> points, IReadOnlyList<float> halves, int first, int last)
            {
                Points = new Vec3[points.Count];
                _metres = new float[points.Count];
                _half = new float[halves.Count];
                for (int i = 0; i < _half.Length; i++) _half[i] = halves[i];
                for (int i = 0; i < Points.Length; i++)
                {
                    Points[i] = new Vec3(points[i].X, 0f, points[i].Z);
                    if (i > 0) _metres[i] = _metres[i - 1] + Vec3.DistanceXZ(Points[i - 1], Points[i]);
                }
                First = _metres[first];
                Last = _metres[last];
            }

            private Road(Road other)
            {
                int n = other.Points.Length;
                Points = new Vec3[n];
                _metres = new float[n];
                _half = new float[n - 1];
                for (int i = 0; i < n; i++)
                {
                    Points[i] = other.Points[n - 1 - i];
                    _metres[i] = other.Length - other._metres[n - 1 - i];
                    if (i < n - 1) _half[i] = other._half[n - 2 - i];
                }
                First = other.Length - other.Last;
                Last = other.Length - other.First;
            }

            internal Road Back() => new Road(this);

            private int Piece(float metres)
            {
                int i = Array.BinarySearch(_metres, metres);
                if (i < 0) i = ~i;
                return Math.Clamp(i, 1, Points.Length - 1);
            }

            internal float Half(float metres) => _half[Piece(metres) - 1];

            internal Vec3 At(float metres)
            {
                int i = Piece(metres);
                float t = Math.Clamp((metres - _metres[i - 1]) / Math.Max(.01f, _metres[i] - _metres[i - 1]), 0f, 1f);
                return Vec3.Lerp(Points[i - 1], Points[i], t);
            }

            /// <summary>
            /// Whether a place beside the middle lies in the inside of a corner, where the lane of one street has already crossed
            /// that of the next: nobody drives there.
            /// </summary>
            internal bool Cut(float metres, float right)
            {
                int here = Piece(metres);
                for (int i = Math.Max(1, here - 3); i <= Math.Min(Points.Length - 2, here + 3); i++)
                {
                    float away = Math.Abs(metres - _metres[i]);
                    if (away > 9f) continue;
                    float turn = Bend(YawOf(Points[i] - Points[i - 1]), YawOf(Points[i + 1] - Points[i]));
                    if (turn > 1f && away < right * Math.Tan(Math.Min(140f, turn) * Math.PI / 360)) return true;
                }
                return false;
            }

            /// <summary>The way it runs there, over some metres of it.</summary>
            internal Vec3 Way(float metres, float over = 4f) => (At(metres + over) - At(metres - over)).Normalized;

            /// <summary>A place so far to the right of its middle.</summary>
            internal Vec3 Beside(float metres, float right)
            {
                int i = Piece(metres);
                Vec3 way = (Points[i] - Points[i - 1]).Normalized;
                return At(metres) + new Vec3(way.Z, 0f, -way.X) * right;
            }
        }

        /// <summary>How far to the right of the middle a bus drives on a road of that half width, and how far it stands there at the kerb.</summary>
        internal static float LaneOf(float half) => Math.Max(.4f, Math.Min(1.6f, half - HalfWidth - .3f));
        internal static float KerbOf(float half) => Math.Max(.5f, half - HalfWidth - .22f);

        internal static Vec3 Along(float yaw) => new Vec3((float)Math.Sin(yaw * Math.PI / 180), 0f, (float)Math.Cos(yaw * Math.PI / 180));
        internal static float YawOf(Vec3 way) => (float)(Math.Atan2(way.X, way.Z) * 180 / Math.PI);
        internal static float Bend(float from, float to) => (to - from + 540f) % 360f - 180f;

        // ------------------------------------------------------------------ the round

        // Every metre or so of the round: where the middle of the bus is, which way it points, how fast it may go.
        private readonly List<Vec3> _at = new List<Vec3>();
        private readonly List<float> _yaw = new List<float>(), _metres = new List<float>(), _cap = new List<float>();

        // Where it backs, and where it turns round, in metres of the round.
        private readonly List<(float From, float To)> _backs = new List<(float, float)>(), _turns = new List<(float, float)>();
        private readonly List<float> _halts = new List<float>();
        private readonly List<Gate> _gates = new List<Gate>();
        private readonly float[] _stand = new float[3];
        private float[] _s, _v;
        private byte[] _does;
        private const byte Brakes = 1, Stands = 2;

        /// <summary>Seconds from one departure to the next at the other end.</summary>
        internal int Half { get; private set; }

        /// <summary>Seconds each way takes without the wait at the end.</summary>
        internal readonly float[] Takes = new float[2];

        /// <summary>Where it stands at the beginning and at the turn of the round.</summary>
        internal readonly End A, B;

        internal BusRun(Road road, End a, End b, int period, int phase, IReadOnlyList<StreetTraffic.District> crossings)
        {
            A = a;
            B = b;
            Road back = road.Back();
            // Out: from the first end to the second. The ends were chosen as the bus arrives there, so the first is seen in reverse.
            Add(a.Stand, a.StandYaw, TurnPace);
            Leg(road, a, b, crossings);
            Finish(1, back, b);
            Leg(back, b, a, crossings);
            Finish(2, road, a);
            for (int i = _cap.Count - 2; i >= 0; i--)
                _cap[i] = Math.Min(_cap[i], (float)Math.Sqrt(_cap[i + 1] * _cap[i + 1] + 2f * SlowsDown * (_metres[i + 1] - _metres[i])));
            Drive(phase, period);
        }

        // From where the bus stands at one end to the kerb at the other.
        private void Leg(Road road, End from, End to, IReadOnlyList<StreetTraffic.District> crossings)
        {
            if (from.TurnsFirst)
            {
                AddLane(road, from.Stand, from.StandYaw, road.Length - from.StandAt, true, to.Begin, to.BeginYaw, to.BeginAt, crossings);
                return;
            }
            AddTurn(from);
            AddLane(road, from.Exit, from.ExitYaw, road.Length - from.ExitAt, false, to.Begin, to.BeginYaw, to.BeginAt, crossings);
        }

        // Up to where it stands there: at once, or round and back to the other side on the road as it leaves.
        private void Finish(int stand, Road leaves, End end)
        {
            if (end.TurnsFirst)
            {
                AddTurn(end);
                AddLane(leaves, end.Exit, end.ExitYaw, leaves.Length - end.ExitAt, false, end.Stand, end.StandYaw, leaves.Length - end.StandAt, null);
            }
            _stand[stand] = _metres[_metres.Count - 1];
            _halts.Add(_stand[stand]);
        }

        private void Add(Vec3 at, float yaw, float cap)
        {
            if (_at.Count > 0)
            {
                float step = Vec3.DistanceXZ(at, _at[_at.Count - 1]);
                if (step < .01f) return;
                _metres.Add(_metres[_metres.Count - 1] + step);
            }
            else _metres.Add(0f);
            _at.Add(new Vec3(at.X, 0f, at.Z));
            _yaw.Add(yaw);
            _cap.Add(cap);
        }

        private void AddTurn(End end)
        {
            float start = _metres[_metres.Count - 1], back = 0f;
            Vec3 ahead = Along(end.BeginYaw), right = new Vec3(ahead.Z, 0f, -ahead.X);
            for (int i = 0; i < end.Turn.At.Count; i++)
            {
                Vec3 p = end.Turn.At[i];
                Add(end.Begin + right * p.X + ahead * p.Z, end.BeginYaw - end.Turn.Left[i], TurnPace);
                if (i != end.Turn.FirstStop && i != end.Turn.SecondStop) continue;
                float here = _metres[_metres.Count - 1];
                _halts.Add(here);
                if (i == end.Turn.FirstStop) back = here;
                else _backs.Add((back, here));
            }
            _turns.Add((start, _metres[_metres.Count - 1]));
        }

        /// <summary>
        /// The lane from one place on a road to another: beside the middle of the road, its corners rounded, up to the kerb at the
        /// far end and, where the bus has stood, away from it at the near one.
        /// </summary>
        private void AddLane(Road road, Vec3 from, float fromYaw, float leaves, bool atKerb, Vec3 to, float toYaw, float arrives, IReadOnlyList<StreetTraffic.District> crossings)
        {
            const float join = 7f, pull = 14f;
            const int lead = 3;
            var raw = new List<Vec3>();
            Vec3 ahead = Along(fromYaw);
            for (int i = -lead; i <= lead; i++) raw.Add(from + ahead * i);
            float Offset(float m)
            {
                float half = road.Half(m), lane = LaneOf(half);
                float near = Math.Clamp(Math.Max(atKerb ? 1f - (m - leaves) / pull : 0f, 1f - (arrives - m) / pull), 0f, 1f);
                return lane + (KerbOf(half) - lane) * near * near * (3f - 2f * near);
            }
            void Bridge(Vec3 next)
            {
                Vec3 last = raw[raw.Count - 1];
                int steps = Math.Max(1, (int)Math.Round(Vec3.DistanceXZ(last, next)));
                for (int k = 1; k <= steps; k++) raw.Add(Vec3.Lerp(last, next, k / (float)steps));
            }
            for (float m = leaves + join; m <= arrives - join; m += 1f)
            {
                float beside = Offset(m);
                if (!road.Cut(m, beside)) Bridge(road.Beside(m, beside));
            }
            ahead = Along(toYaw);
            Bridge(to - ahead * lead);
            for (int i = 1 - lead; i <= lead; i++) raw.Add(to + ahead * i);

            // Averaging along the way makes arcs of the corners. Nothing moves where the bus stands or turns.
            Vec3[] smooth = Smooth(Smooth(raw.ToArray(), lead, 4), lead, 3);
            var metres = new float[smooth.Length];
            for (int i = 1; i < metres.Length; i++) metres[i] = metres[i - 1] + Vec3.DistanceXZ(smooth[i - 1], smooth[i]);
            Vec3 On(float s)
            {
                int i = Array.BinarySearch(metres, s);
                if (i < 0) i = ~i;
                i = Math.Clamp(i, 1, metres.Length - 1);
                return Vec3.Lerp(smooth[i - 1], smooth[i], (s - metres[i - 1]) / Math.Max(.001f, metres[i] - metres[i - 1]));
            }

            float start = metres[lead], stop = metres[metres.Length - 1 - lead], base0 = _metres[_metres.Count - 1];
            int first = _at.Count;
            int count = Math.Max(2, (int)Math.Ceiling(stop - start));
            for (int i = 1; i <= count; i++)
            {
                float s = start + (stop - start) * i / count;
                Vec3 front = On(s + Axle), rear = On(s - Axle);
                Add(Vec3.Lerp(front, rear, .5f), YawOf(front - rear), Cruise);
            }
            for (int i = first; i < _at.Count; i++)
            {
                int k = Math.Max(first, i - 1), n = Math.Min(_at.Count - 1, i + 1);
                float bend = Math.Max(1e-4f, Math.Abs(Bend(_yaw[k], _yaw[n])) * (float)Math.PI / 180f / Math.Max(.5f, _metres[n] - _metres[k]));
                _cap[i] = Math.Clamp(Math.Min((float)Math.Sqrt(CornerPull / bend), TurnsAtMost / bend), SlowestCorner, Cruise);
            }
            if (crossings != null) AddGates(first, base0, crossings);
        }

        private static Vec3[] Smooth(Vec3[] p, int fixedEnds, int reach)
        {
            int n = p.Length;
            var sum = new Vec3[n + 1];
            // Sums about the first point: nothing is lost to rounding far from the origin.
            for (int i = 0; i < n; i++) sum[i + 1] = sum[i] + (p[i] - p[0]);
            var to = new Vec3[n];
            for (int i = 0; i < n; i++)
            {
                int w = Math.Min(reach, (int)(.67f * Math.Min(i - fixedEnds, n - 1 - fixedEnds - i)));
                to[i] = w <= 0 ? p[i] : p[0] + (sum[i + w + 1] - sum[i - w]) * (1f / (2 * w + 1));
            }
            return to;
        }

        /// <summary>The lights on the way: where the nose of the bus waits before each line.</summary>
        private void AddGates(int first, float start, IReadOnlyList<StreetTraffic.District> crossings)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = first; i < _at.Count; i++)
            {
                minX = Math.Min(minX, _at[i].X);
                maxX = Math.Max(maxX, _at[i].X);
                minZ = Math.Min(minZ, _at[i].Z);
                maxZ = Math.Max(maxZ, _at[i].Z);
            }
            int before = _gates.Count;
            foreach (StreetTraffic.District area in crossings)
            {
                Vec3 node = area.Nodes[0];
                if (!area.Lit || node.X < minX - 40 || node.X > maxX + 40 || node.Z < minZ - 40 || node.Z > maxZ + 40) continue;
                bool passes = false;
                for (int i = first; i < _at.Count && !passes; i += 12) passes = Math.Abs(_at[i].X - node.X) < 50f && Math.Abs(_at[i].Z - node.Z) < 50f;
                if (!passes) continue;
                foreach (StreetTraffic.Signal way in area.Approaches)
                {
                    Vec3 comes = Along(way.Heading) * -1f;
                    float best = way.Width * .5f + 1f;
                    int at = -1;
                    for (int i = first; i < _at.Count; i++)
                    {
                        float dx = _at[i].X - way.Bar.X, dz = _at[i].Z - way.Bar.Z;
                        if (Math.Abs(dx) >= best || Math.Abs(dz) >= best) continue;
                        float d = (float)Math.Sqrt(dx * dx + dz * dz);
                        Vec3 ahead = Along(_yaw[i]);
                        if (d >= best || ahead.X * comes.X + ahead.Z * comes.Z < .8f) continue;
                        best = d;
                        at = i;
                    }
                    if (at < 0) continue;
                    float stop = _metres[at] - HalfLength - .4f;
                    if (stop > start + 1f) _gates.Add(new Gate { At = stop, Phase = way.Phase, Offset = area.Offset });
                }
            }
            _gates.Sort(before, _gates.Count - before, Comparer<Gate>.Create((x, y) => x.At.CompareTo(y.At)));
        }

        // ------------------------------------------------------------------ the timetable

        /// <summary>
        /// Drives the round once at the wheel, looking ahead as a driver does, and writes down where the bus was every quarter second.
        /// The way back begins half a round later: the lights are the same after any whole number of their cycles.
        /// </summary>
        private void Drive(int phase, int period)
        {
            var s = new[] { new List<float>(), new List<float>() };
            var v = new[] { new List<float>(), new List<float>() };
            var does = new[] { new List<byte>(), new List<byte>() };
            int halt = 0, gate = 0, pose = 0;
            for (int way = 0; way < 2; way++)
            {
                float at = _stand[way], speed = 0f, goal = _stand[way + 1];
                int rest = 0, waits = -1;
                while (at < goal && s[way].Count < 7200 * Ticks)
                {
                    double now = Layover + s[way].Count * Tick - phase + 100 * NorthbridgeJunction.Cycle;
                    while (halt < _halts.Count && _halts[halt] <= at) halt++;
                    float next = halt < _halts.Count ? _halts[halt] : goal, left = next - at;
                    while (pose + 1 < _metres.Count && _metres[pose + 1] <= at) pose++;
                    float limit = pose + 1 < _cap.Count
                        ? _cap[pose] + (_cap[pose + 1] - _cap[pose]) * (at - _metres[pose]) / (_metres[pose + 1] - _metres[pose]) : _cap[pose];
                    limit = Math.Min(limit, (float)Math.Sqrt(2f * SlowsDown * left));
                    while (gate < _gates.Count && _gates[gate].At < at - .05f) gate++;
                    bool red = false;
                    // The next light, and one close behind it that shows something else.
                    for (int g = gate; g < _gates.Count && !red && _gates[g].At - at < 40f; g++)
                    {
                        if (NorthbridgeJunction.Signal(_gates[g].Phase, now + _gates[g].Offset) == NorthbridgeJunction.Light.Green) continue;
                        float line = Math.Max(0f, _gates[g].At - at), needs = speed * speed / (2f * Math.Max(.05f, line));
                        // Too near to stop for a light that has only just changed: through, as anybody would. Once it brakes it stays.
                        red = needs < StopsHard || waits == g;
                        if (!red) continue;
                        waits = g;
                        limit = Math.Min(limit, line < .1f ? 0f : (float)Math.Sqrt(2f * Math.Clamp(needs, SlowsDown, StopsHard) * line));
                    }
                    s[way].Add(at);
                    v[way].Add(speed);
                    does[way].Add(limit < speed - .02f || (red && speed < .3f) || rest > 0 ? Brakes : (byte)0);
                    if (rest > 0)
                    {
                        rest--;
                        continue;
                    }
                    float then = Math.Min(speed + SpeedsUp * (float)Tick, limit);
                    if (!red && then < .2f) then = .2f;
                    float move = (speed + then) * .5f * (float)Tick;
                    if (red) move = Math.Min(move, Math.Max(0f, _gates[waits].At - at));
                    speed = then;
                    at += move;
                    if (next - at > .02f) continue;
                    at = next;
                    speed = 0f;
                    // A moment to change gear between two moves of the turn.
                    rest = 3;
                }
                Takes[way] = s[way].Count * (float)Tick;
            }
            // The timetable it was meant for, or more time where the way and its lights take that long. All rounds together repeat
            // after some of the longest.
            Half = Math.Max(Step, period);
            while (Math.Max(Takes[0], Takes[1]) + Layover + LeastRest > Half) Half += Step;
            int n = Half * Ticks;
            _s = new float[2 * n + 1];
            _v = new float[2 * n + 1];
            _does = new byte[2 * n + 1];
            for (int way = 0; way < 2; way++) Write(way, s[way], v[way], does[way]);
        }

        // The wait at the stop, the drive, and the rest of the time at the next stop.
        private void Write(int way, List<float> s, List<float> v, List<byte> does)
        {
            int n = Half * Ticks, at = way * n, waits = Layover * Ticks;
            for (int i = 0; i < n; i++)
            {
                int j = i - waits, k = at + i;
                if (j < 0 || j >= s.Count)
                {
                    _s[k] = _stand[j < 0 ? way : way + 1];
                    // Its foot stays on the brake while the doors are open, not through a long wait.
                    _does[k] = (byte)(j < s.Count + 12 * Ticks ? Stands | Brakes : Stands);
                    continue;
                }
                _s[k] = s[j];
                _v[k] = v[j];
                _does[k] = does[j];
            }
            _s[at + n] = _stand[way + 1];
            _does[at + n] = Stands | Brakes;
        }

        // Metres of the round at a time of it.
        private float Metres(double clock, out int i, out float f)
        {
            double tick = clock / Tick;
            i = Math.Clamp((int)tick, 0, _s.Length - 2);
            f = (float)(tick - i);
            float g = f * f, h = g * f, t = (float)Tick;
            return _s[i] == _s[i + 1] ? _s[i]
                : (2 * h - 3 * g + 1) * _s[i] + (h - 2 * g + f) * t * _v[i] + (3 * g - 2 * h) * _s[i + 1] + (h - g) * t * _v[i + 1];
        }

        /// <summary>Whether the bus is turning round at that time, or begins to within so many metres; and which of its turns that is.</summary>
        internal bool TurnsWithin(float ahead, double clock, out int turn)
        {
            float s = Metres(clock, out _, out _), round = _metres[_metres.Count - 1];
            for (turn = 0; turn < _turns.Count; turn++)
            {
                if (s < _turns[turn].To && s >= _turns[turn].From - ahead) return true;
                // The end of the round is its beginning.
                if (s - round >= _turns[turn].From - ahead) return true;
            }
            return false;
        }

        /// <summary>Whether something that stands so is in the way of a turn, or of the first metres after it.</summary>
        internal bool Sweeps(int turn, Vec3 at, float yaw, float halfWidth, float halfLength)
        {
            const float after = 9f;
            var (from, to) = _turns[turn];
            int i = _metres.BinarySearch(from);
            for (i = i < 0 ? ~i : i; i < _metres.Count && _metres[i] <= to + after; i++)
                if (Math.Abs(_at[i].X - at.X) < 9.5f && Math.Abs(_at[i].Z - at.Z) < 9.5f &&
                    FleetRules.Touch(at, yaw, halfWidth, halfLength, _at[i], _yaw[i], HalfWidth, HalfLength)) return true;
            return false;
        }

        /// <summary>The bus at a time of its round (seconds from the moment it is due at the first stop).</summary>
        internal BusPose At(double clock)
        {
            float s = Metres(clock, out int i, out float f);
            int k = _metres.BinarySearch(s);
            if (k < 0) k = ~k;
            k = Math.Clamp(k, 1, _metres.Count - 1);
            float share = Math.Clamp((s - _metres[k - 1]) / (_metres[k] - _metres[k - 1]), 0f, 1f);
            byte does = _does[i];
            var pose = new BusPose
            {
                At = Vec3.Lerp(_at[k - 1], _at[k], share),
                Yaw = _yaw[k - 1] + Bend(_yaw[k - 1], _yaw[k]) * share,
                Speed = _v[i] + (_v[i + 1] - _v[i]) * f,
                Braking = (does & Brakes) != 0,
                AtStop = (does & Stands) != 0
            };
            foreach (var (from, to) in _backs)
                if (s > from && s < to) pose.Speed = -pose.Speed;
            float free = 10f;
            foreach (float stand in _stand) free = Math.Min(free, Math.Abs(s - stand));
            foreach (var (from, to) in _turns)
            {
                if (s > from && s < to) pose.Turning = true;
                free = Math.Min(free, Math.Max(0f, Math.Max(from - s, s - to)));
            }
            pose.Free = free / 10f;
            return pose;
        }

    }
}
