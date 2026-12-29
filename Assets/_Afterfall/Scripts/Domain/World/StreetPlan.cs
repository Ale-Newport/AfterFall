using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>What a flat street mark shows. The first four repeat along their length; later ones are drawn over earlier ones.</summary>
    public enum StreetArt : byte
    {
        Line, Band, Seal, Drift,
        ArrowAhead, ArrowTurn, ArrowBoth,
        Skid, Oil, CrackA, CrackB, PatchA, PatchB, Pothole, TreePit, Manhole, Cover, Drain, Leaves, Paper, Can, Bag
    }

    /// <summary>A flat rectangle on the ground: road paint, a repair, a manhole or a leaf.</summary>
    public struct StreetMark
    {
        public float X, Z;
        /// <summary>Unit direction of the mark's length.</summary>
        public float Dx, Dz;
        public float HalfLength, HalfWidth;
        public StreetArt Art;
        /// <summary>1 fresh, 0 worn away.</summary>
        public float Strength;
        /// <summary>Where along its repeat a strip starts (0..1).</summary>
        public float Shift;
        public bool Mirrored;
    }

    /// <summary>One point of a kerb line.</summary>
    public struct KerbPoint
    {
        public float X, Z;
        /// <summary>Unit direction away from the carriageway.</summary>
        public float Nx, Nz;
        /// <summary>1 where the kerb stands, falling to 0 where it is dropped for a crossing, a path or a drive; −1 where there is none.</summary>
        public float Height;
        /// <summary>Metres from the start of the run.</summary>
        public float Along;
    }

    /// <summary>Dirt and leaves gathered along part of a kerb.</summary>
    public struct KerbDrift
    {
        public int Run, First, Count;
        public float Width, Strength, Shift;
    }

    /// <summary>
    /// The street surface of one chunk, worked out from the roads alone: where the kerbs run, where they are dropped,
    /// the painted lines, crossings, stop lines and bays, and the repairs, covers, stains and litter of a street nobody
    /// has swept for years. Pure geometry in world metres; the same roads always give the same street, and a road that
    /// crosses into the next chunk continues there without a gap. Presentation only: nothing in the simulation reads it.
    /// </summary>
    public sealed partial class StreetPlan
    {
        /// <summary>How far beyond a chunk its streets still matter to it.</summary>
        public const float Margin = 48f;

        private const float Size = WorldLayout.ChunkSize;

        public readonly List<StreetMark> Marks = new List<StreetMark>();
        public readonly List<List<KerbPoint>> Kerbs = new List<List<KerbPoint>>();
        public readonly List<KerbDrift> Drifts = new List<KerbDrift>();

        private readonly float _minX, _minZ;
        private readonly StreetSegment[] _segments;
        private readonly Dictionary<long, List<Arm>> _nodes = new Dictionary<long, List<Arm>>();
        private readonly List<Zebra> _zebras = new List<Zebra>();
        private readonly List<Bar> _bars = new List<Bar>();
        private readonly HashSet<long> _signals = new HashSet<long>();
        private readonly Func<Vec3, bool> _reserved;

        private struct Arm
        {
            public int Segment;
            public bool Start;
            public float Dx, Dz; // away from the node
        }

        // A crossing on foot: its middle, the direction people walk and half its size along that and along the road.
        private struct Zebra
        {
            public float X, Z, Dx, Dz, HalfWalk, HalfRoad;
        }

        // A signal's stop line: its middle, the direction of travel and half its width.
        private struct Bar
        {
            public float X, Z, Dx, Dz, Half;
        }

        /// <summary>Everything a plan is made from, collected where the layout may be read.</summary>
        public sealed class Source
        {
            public readonly int ChunkX, ChunkZ;
            public readonly List<StreetSegment> Segments = new List<StreetSegment>();
            /// <summary>Trees standing in the pavement.</summary>
            public readonly List<Vec3> Trees = new List<Vec3>();
            public readonly List<StreetTraffic.District> Districts = new List<StreetTraffic.District>();
            /// <summary>The central junction of Northbridge has its own signals.</summary>
            public bool Central;
            /// <summary>Whether moving traffic uses a place, so that no bay is painted there.</summary>
            public Func<Vec3, bool> Reserved;

            public Source(int chunkX, int chunkZ)
            {
                ChunkX = chunkX;
                ChunkZ = chunkZ;
            }

            public float MinX => ChunkX * Size;
            public float MinZ => ChunkZ * Size;

            /// <summary>Adds the stretches of a road that reach this chunk.</summary>
            public void Add(RoadPath road)
            {
                if (road.Rail) return;
                float m = Margin + road.Width * 0.5f;
                List<Vec3> points = road.Surface;
                for (int i = 1; i < points.Count; i++)
                {
                    Vec3 a = points[i - 1], b = points[i];
                    if (Math.Max(a.X, b.X) < MinX - m || Math.Min(a.X, b.X) > MinX + Size + m ||
                        Math.Max(a.Z, b.Z) < MinZ - m || Math.Min(a.Z, b.Z) > MinZ + Size + m) continue;
                    var s = new StreetSegment(road, a, b);
                    if (s.Length > 0.05f) Segments.Add(s);
                }
            }

            public void Add(StreetTraffic.District district)
            {
                if (district.A.X > MinX - 80f && district.A.X < MinX + Size + 80f && district.A.Z > MinZ - 80f && district.A.Z < MinZ + Size + 80f)
                    Districts.Add(district);
            }
        }

        private StreetPlan(Source source)
        {
            _minX = source.MinX;
            _minZ = source.MinZ;
            _reserved = source.Reserved;
            _segments = source.Segments.ToArray();
            // Neighbouring chunks list the same streets in another order; the corners must come out the same.
            Array.Sort(_segments, (p, q) =>
            {
                int c = p.Ax.CompareTo(q.Ax);
                if (c == 0) c = p.Az.CompareTo(q.Az);
                if (c == 0) c = p.Bx.CompareTo(q.Bx);
                return c != 0 ? c : p.Bz.CompareTo(q.Bz);
            });
        }

        public static StreetPlan Build(Source source)
        {
            var plan = new StreetPlan(source);
            if (plan._segments.Length == 0) return plan;
            plan.IndexSegments();
            plan.IndexNodes();
            plan.PlaceSignals(source);
            var trims = new float[plan._segments.Length * 2];
            plan.Junctions(trims);
            for (int i = 0; i < plan._segments.Length; i++)
            {
                plan.Lines(i, trims[i * 2], trims[i * 2 + 1]);
                plan.Wear(i, trims[i * 2], trims[i * 2 + 1]);
            }
            foreach (Zebra z in plan._zebras) plan.Stripes(z);
            foreach (Vec3 tree in source.Trees) plan.Pit(tree);
            plan.TraceKerbs();
            plan.Gutters();
            plan.Marks.Sort((p, q) => p.Art.CompareTo(q.Art));
            return plan;
        }

        // ------------------------------------------------------------------ the road graph

        private static long Key(float x, float z) => ((long)(int)Math.Floor(x * 2f + 0.5f) << 32) ^ (uint)(int)Math.Floor(z * 2f + 0.5f);

        private void IndexNodes()
        {
            for (int i = 0; i < _segments.Length; i++)
            {
                StreetSegment s = _segments[i];
                if (s.Use == StreetUse.Foot || !s.Road.Paved || s.Half < 2f) continue;
                Join(Key(s.Ax, s.Az), new Arm { Segment = i, Start = true, Dx = s.Dx, Dz = s.Dz });
                Join(Key(s.Bx, s.Bz), new Arm { Segment = i, Start = false, Dx = -s.Dx, Dz = -s.Dz });
            }
        }

        private void Join(long key, Arm arm)
        {
            if (!_nodes.TryGetValue(key, out List<Arm> arms)) _nodes[key] = arms = new List<Arm>(4);
            arms.Add(arm);
        }

        /// <summary>Metres to the kerb at a point, negative on a kerbed carriageway.</summary>
        public float EdgeAt(float x, float z)
        {
            StreetEdge edge = StreetEdge.Far;
            foreach (int i in Near(x, z))
                if (_segments[i].Use == StreetUse.Kerbed) edge.Add(_segments[i], x, z);
            return edge.Value;
        }

        /// <summary>
        /// How the stones of these runs stand beside a place, as <see cref="KerbPoint.Height"/> says it: 1 as a rule, near 0 where they
        /// are dropped, and -1 where none lies within a metre.
        /// </summary>
        public static float Standing(List<List<KerbPoint>> kerbs, float x, float z)
        {
            // Two points of a run are less than four metres apart.
            const float beside = 5f;
            float nearest = 1f, stands = -1f;
            foreach (List<KerbPoint> run in kerbs)
                for (int i = 1; i < run.Count; i++)
                {
                    KerbPoint a = run[i - 1], b = run[i];
                    if (Math.Abs(a.X - x) > beside || Math.Abs(a.Z - z) > beside) continue;
                    float d = WorldLayout.DistanceToSegmentXZ(x, z, new Vec3(a.X, 0f, a.Z), new Vec3(b.X, 0f, b.Z), out float t);
                    if (d >= nearest) continue;
                    nearest = d;
                    stands = a.Height < 0f || b.Height < 0f ? -1f : a.Height + (b.Height - a.Height) * t;
                }
            return stands;
        }

        private const float Bin = 16f;
        private const int Bins = (int)((Size + Margin * 2f) / Bin) + 1;
        private readonly int[][] _bins = new int[Bins * Bins][];

        /// <summary>The streets close enough to a point to matter there.</summary>
        private int[] Near(float x, float z)
        {
            int bx = (int)((x - _minX + Margin) / Bin), bz = (int)((z - _minZ + Margin) / Bin);
            return _bins[Math.Max(0, Math.Min(Bins - 1, bz)) * Bins + Math.Max(0, Math.Min(Bins - 1, bx))];
        }

        private void IndexSegments()
        {
            var lists = new List<int>[_bins.Length];
            const float across = Bin * 0.70710678f;
            for (int i = 0; i < _segments.Length; i++)
            {
                StreetSegment s = _segments[i];
                float reach = s.Half + StreetEdge.CornerReach + 1.5f, ox = _minX - Margin, oz = _minZ - Margin;
                int x0 = Math.Max(0, (int)Math.Floor((Math.Min(s.Ax, s.Bx) - reach - ox) / Bin)), x1 = Math.Min(Bins - 1, (int)Math.Floor((Math.Max(s.Ax, s.Bx) + reach - ox) / Bin));
                int z0 = Math.Max(0, (int)Math.Floor((Math.Min(s.Az, s.Bz) - reach - oz) / Bin)), z1 = Math.Min(Bins - 1, (int)Math.Floor((Math.Max(s.Az, s.Bz) + reach - oz) / Bin));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        if (s.Edge(ox + (x + 0.5f) * Bin, oz + (z + 0.5f) * Bin) < StreetEdge.CornerReach + 1.5f + across)
                            (lists[z * Bins + x] ??= new List<int>(4)).Add(i);
            }
            for (int i = 0; i < lists.Length; i++) _bins[i] = lists[i]?.ToArray() ?? Array.Empty<int>();
        }

        private bool Mine(float x, float z) => x >= _minX && z >= _minZ && x < _minX + Size && z < _minZ + Size;

        private void Mark(StreetArt art, float x, float z, float dx, float dz, float halfLength, float halfWidth, float strength, float shift = 0f, bool mirrored = false)
        {
            if (strength < 0.05f || !Mine(x, z)) return;
            Marks.Add(new StreetMark
            {
                Art = art, X = x, Z = z, Dx = dx, Dz = dz, HalfLength = halfLength, HalfWidth = halfWidth,
                Strength = Math.Min(1f, strength), Shift = shift, Mirrored = mirrored
            });
        }

        /// <summary>Whether another street passes over a point of this one (its own bends do not count).</summary>
        private bool Crossed(int self, float x, float z, float margin)
        {
            StreetSegment own = _segments[self];
            // A trunk road that runs on beside or under a town's streets gives way to their kerbs and pavements.
            if (own.Use == StreetUse.Lane && EdgeAt(x, z) < 2.4f) return true;
            foreach (int i in Near(x, z))
            {
                if (i == self) continue;
                StreetSegment s = _segments[i];
                if (s.Use == StreetUse.Foot || Math.Abs(s.Dx * own.Dx + s.Dz * own.Dz) > 0.82f) continue;
                if (s.Edge(x, z) < margin) return true;
            }
            return false;
        }

        private bool OnCrossing(float x, float z, float margin)
        {
            foreach (Zebra c in _zebras)
            {
                float px = x - c.X, pz = z - c.Z;
                if (Math.Abs(px * c.Dx + pz * c.Dz) < c.HalfWalk + 0.5f && Math.Abs(px * c.Dz - pz * c.Dx) < c.HalfRoad + margin) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ junctions

        private void PlaceSignals(Source source)
        {
            foreach (StreetTraffic.District d in source.Districts)
            {
                foreach (Vec3 node in d.Nodes) _signals.Add(Key(node.X, node.Z));
                AddZebra(d.A, d.B, 1.3f);
                foreach (StreetTraffic.Signal head in d.Approaches)
                {
                    if (!head.Lined) continue;
                    // The head faces the traffic it stops. Cars stop with their middle on the bar, so the line lies
                    // half a car nearer the junction, across the incoming half of the street.
                    double yaw = head.Heading * Math.PI / 180.0;
                    float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw), lane = head.Width * 0.23f;
                    _bars.Add(new Bar
                    {
                        X = head.Bar.X - fx * 2.35f - fz * lane, Z = head.Bar.Z - fz * 2.35f + fx * lane, Dx = -fx, Dz = -fz, Half = head.Width * 0.21f
                    });
                }
            }
            if (source.Central)
            {
                _signals.Add(Key(NorthbridgeJunction.Centre.X, NorthbridgeJunction.Centre.Z));
                for (int arm = 0; arm < 4; arm++)
                {
                    AddZebra(NorthbridgeJunction.Point(arm, 10.2f, -4.9f), NorthbridgeJunction.Point(arm, 10.2f, 4.9f), 1.35f);
                    Vec3 at = NorthbridgeJunction.Point(arm, 12.35f, -2.42f);
                    Vec3 toward = (NorthbridgeJunction.Centre - NorthbridgeJunction.Point(arm, 10f, 0f)).Normalized;
                    _bars.Add(new Bar { X = at.X, Z = at.Z, Dx = toward.X, Dz = toward.Z, Half = 2.16f });
                }
            }
            foreach (Bar b in _bars) Mark(StreetArt.Band, b.X, b.Z, b.Dz, -b.Dx, b.Half, 0.2f, 0.82f, Roll(b.X, b.Z).Next());
        }

        private void AddZebra(Vec3 a, Vec3 b, float halfRoad)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z, length = (float)Math.Sqrt(dx * dx + dz * dz);
            if (length < 1f) return;
            _zebras.Add(new Zebra
            {
                X = (a.X + b.X) * 0.5f, Z = (a.Z + b.Z) * 0.5f, Dx = dx / length, Dz = dz / length, HalfWalk = length * 0.5f, HalfRoad = halfRoad
            });
        }

        /// <summary>
        /// How far from a junction a street comes into its own: the first place where both its kerbs run free of the
        /// other arms. −1 when it never does.
        /// </summary>
        private float Mouth(in Arm arm)
        {
            StreetSegment s = _segments[arm.Segment];
            float ox = arm.Start ? s.Ax : s.Bx, oz = arm.Start ? s.Az : s.Bz;
            float reach = Math.Min(s.Length, 30f), dx = arm.Dx, dz = arm.Dz;
            int self = arm.Segment;
            for (float t = s.Half * 0.5f; t <= reach; t += 0.5f)
            {
                if (Free(t) && Free(Math.Min(reach, t + 1f))) return t;
            }
            return -1f;

            bool Free(float t)
            {
                float x = ox + dx * t, z = oz + dz * t, side = s.Half + 0.2f;
                return Clear(self, x - dz * side, z + dx * side) && Clear(self, x + dz * side, z - dx * side);
            }
        }

        private bool Clear(int self, float x, float z)
        {
            if (EdgeAt(x, z) < 0.05f) return false;
            foreach (int i in Near(x, z))
                if (i != self && _segments[i].Use == StreetUse.Lane && _segments[i].Road.Paved && _segments[i].Edge(x, z) < 0f) return false;
            return true;
        }

        private void Junctions(float[] trims)
        {
            foreach (KeyValuePair<long, List<Arm>> node in _nodes)
            {
                List<Arm> arms = node.Value;
                if (arms.Count == 1)
                {
                    trims[Slot(arms[0])] = 1f;
                    continue;
                }
                if (arms.Count == 2) continue; // a bend, or one street in two pieces
                bool signals = _signals.Contains(node.Key);
                float widest = 0f;
                foreach (Arm a in arms) widest = Math.Max(widest, _segments[a.Segment].Half);
                foreach (Arm a in arms)
                {
                    StreetSegment s = _segments[a.Segment];
                    if (s.Length < 3f)
                    {
                        trims[Slot(a)] = s.Length;
                        continue;
                    }
                    float mouth = Mouth(a);
                    if (mouth < 0f)
                    {
                        trims[Slot(a)] = s.Length;
                        continue;
                    }
                    float ox = a.Start ? s.Ax : s.Bx, oz = a.Start ? s.Az : s.Bz;
                    if (signals)
                    {
                        trims[Slot(a)] = Math.Min(s.Length, Math.Max(mouth + 0.5f, SignalLine(a, ox, oz) + 0.6f));
                        if (SignalLine(a, ox, oz) > 0f) Arrow(a, ox, oz, trims[Slot(a)], arms);
                        continue;
                    }
                    bool ahead = false;
                    foreach (Arm b in arms) ahead |= b.Segment != a.Segment && a.Dx * b.Dx + a.Dz * b.Dz < -0.85f;
                    bool yields = s.Half < widest - 0.4f || !ahead;
                    Chance dice = Roll(ox + a.Dx * 5f, oz + a.Dz * 5f);
                    bool zebra = s.Use == StreetUse.Kerbed && s.Half >= 2.9f && s.Length > mouth + 12f && dice.Next() < (s.Half >= 4.9f ? 0.75f : 0.32f);
                    float line = mouth + 0.35f;
                    if (zebra)
                    {
                        float at = mouth + 2f;
                        float x = ox + a.Dx * at, z = oz + a.Dz * at;
                        AddZebra(new Vec3(x - a.Dz * s.Half, 0f, z + a.Dx * s.Half), new Vec3(x + a.Dz * s.Half, 0f, z - a.Dx * s.Half), 1.3f);
                        line = mouth + 4.1f;
                    }
                    if (zebra || yields && s.Half >= 2.4f)
                    {
                        // Traffic keeps right: the incoming half lies left of the outward direction.
                        float lane = s.Road.OneWay ? 0f : s.Half * 0.5f, half = s.Road.OneWay ? s.Half - 0.3f : s.Half * 0.5f - 0.22f;
                        float x = ox + a.Dx * line - a.Dz * lane, z = oz + a.Dz * line + a.Dx * lane;
                        float strength = 0.55f + 0.35f * dice.Next();
                        if (yields && s.Half >= 3.4f || zebra) Mark(StreetArt.Band, x, z, a.Dz, -a.Dx, half, 0.19f, strength, dice.Next());
                        else
                            for (float u = -half + 0.25f; u <= half - 0.2f; u += 0.75f)
                                Mark(StreetArt.Band, x + a.Dz * u, z - a.Dx * u, a.Dz, -a.Dx, 0.25f, 0.13f, strength * 0.9f, dice.Next());
                    }
                    trims[Slot(a)] = Math.Min(s.Length, line + 0.5f);
                    if (yields && s.Half >= 3.4f) Arrow(a, ox, oz, trims[Slot(a)], arms);
                }
            }
        }

        private static int Slot(in Arm a) => a.Segment * 2 + (a.Start ? 0 : 1);

        private float SignalLine(in Arm a, float ox, float oz)
        {
            StreetSegment s = _segments[a.Segment];
            float best = -1f;
            foreach (Bar b in _bars)
            {
                float px = b.X - ox, pz = b.Z - oz, along = px * a.Dx + pz * a.Dz;
                if (along <= 0f || along > s.Length || Math.Abs(px * a.Dz - pz * a.Dx) > s.Half + 0.5f || b.Dx * a.Dx + b.Dz * a.Dz > -0.8f) continue;
                best = Math.Max(best, along);
            }
            return best;
        }

        /// <summary>A lane arrow before a stop line, showing only turns the junction has.</summary>
        private void Arrow(in Arm a, float ox, float oz, float line, List<Arm> arms)
        {
            StreetSegment s = _segments[a.Segment];
            if (s.Road.OneWay || s.Length < line + 14f) return;
            bool ahead = false, left = false, right = false;
            foreach (Arm b in arms)
            {
                StreetSegment way = _segments[b.Segment];
                if (b.Segment == a.Segment || way.Half < 2.4f) continue;
                if (way.Road.OneWay && !b.Start) continue; // everybody there comes towards one
                float dot = -(a.Dx * b.Dx + a.Dz * b.Dz), side = -a.Dx * b.Dz + a.Dz * b.Dx; // relative to travelling towards the node
                if (dot < -0.7f) continue; // back the way one came, down the other roadway
                if (dot > 0.7f) ahead = true;
                else if (side > 0f) left = true;
                else right = true;
            }
            if (left && right) return; // every way is open, or both turns and nothing ahead: nobody needs telling
            StreetArt art;
            bool mirrored = false;
            if (ahead && right) art = StreetArt.ArrowBoth;
            else if (ahead && left)
            {
                art = StreetArt.ArrowBoth;
                mirrored = true;
            }
            else if (ahead) art = StreetArt.ArrowAhead;
            else if (left || right)
            {
                art = StreetArt.ArrowTurn;
                mirrored = left;
            }
            else return;
            float at = line + 7f, lane = s.Half * 0.5f;
            float x = ox + a.Dx * at - a.Dz * lane, z = oz + a.Dz * at + a.Dx * lane;
            if (Crossed(a.Segment, x, z, 2f) || OnCrossing(x, z, 2.5f)) return;
            Mark(art, x, z, -a.Dx, -a.Dz, 2f, 0.62f, 0.55f + 0.35f * Roll(x, z).Next(), 0f, mirrored);
        }

        private void Stripes(in Zebra c)
        {
            Chance dice = Roll(c.X, c.Z);
            float wear = 0.62f + 0.3f * dice.Next();
            int n = (int)Math.Floor((c.HalfWalk * 2f - 0.3f) / 1f);
            for (int i = 0; i < n; i++)
            {
                float u = (i - (n - 1) * 0.5f) * 1f;
                float x = c.X + c.Dx * u, z = c.Z + c.Dz * u;
                if (EdgeAt(x, z) > -0.4f) continue;
                Mark(StreetArt.Band, x, z, c.Dz, -c.Dx, c.HalfRoad, 0.25f, wear * (0.75f + 0.25f * dice.Next()), dice.Next());
            }
        }

        // ------------------------------------------------------------------ lines and bays

        private void Lines(int index, float from, float to)
        {
            StreetSegment s = _segments[index];
            if (s.Use == StreetUse.Foot || !s.Road.Paved || s.Road.Airside) return;
            if (s.Road.StreetClass == "parking" || s.Road.StreetClass == "loading")
            {
                Lot(index);
                return;
            }
            float end = s.Length - to;
            if (end - from < 2f || s.Half < 2.9f) return;
            Chance dice = Roll(s.Ax + s.Bx, s.Az + s.Bz);
            bool wide = s.Half >= 4.4f;
            bool centre = s.Half >= 3.4f || StreetRoll(s).Next() < 0.45f;
            if (centre && !s.Road.OneWay)
            {
                float period = wide ? 9f : 6f, dash = wide ? 3f : 2f;
                int n = Math.Max(1, (int)Math.Round((end - from) / period));
                float pitch = (end - from) / n, half = Math.Min(dash, pitch * dash / period) * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float at = from + (i + 0.5f) * pitch, x = s.Ax + s.Dx * at, z = s.Az + s.Dz * at;
                    float strength = Fade(x, z) * (wide ? 0.95f : s.Half >= 3.4f ? 0.85f : 0.6f);
                    float shift = dice.Next();
                    if (Crossed(index, x, z, 0.4f) || OnCrossing(x, z, half + 0.7f)) continue;
                    Mark(StreetArt.Line, x, z, s.Dx, s.Dz, half, 0.075f, strength, shift);
                }
            }
            int bays = Bays(index, from, end);
            if (wide)
                for (int side = -1; side <= 1; side += 2)
                    if (side != bays) Stripe(index, from, end, side * (s.Half - 0.48f), 0.9f);
        }

        // A continuous line in short pieces, so it bends with the ground and breaks at side streets.
        private void Stripe(int index, float from, float to, float across, float strength)
        {
            StreetSegment s = _segments[index];
            int n = Math.Max(1, (int)Math.Ceiling((to - from) / 4f));
            float piece = (to - from) / n;
            for (int i = 0; i < n; i++)
            {
                float at = from + (i + 0.5f) * piece;
                float x = s.Ax + s.Dx * at + s.Dz * across, z = s.Az + s.Dz * at - s.Dx * across;
                if (Crossed(index, x, z, 1.4f) || OnCrossing(x, z, 2.4f)) continue;
                Mark(StreetArt.Line, x, z, s.Dx, s.Dz, piece * 0.5f, 0.06f, Fade(x, z) * strength, at / 4f % 1f);
            }
        }

        /// <summary>Kerbside bays where the street has room for them and no traffic runs. Returns the side used, 0 for none.</summary>
        private int Bays(int index, float from, float to)
        {
            StreetSegment s = _segments[index];
            if (s.Use != StreetUse.Kerbed || s.Half < 3.9f || to - from < 26f) return 0;
            Chance street = StreetRoll(s);
            if (street.Next() > 0.7f) return 0;
            int side = street.Next() < 0.5f ? 1 : -1;
            const float bay = 5.8f;
            int n = (int)((to - from - 12f) / bay);
            float start = (from + to - n * bay) * 0.5f, inner = s.Half - 2.15f;
            bool last = false, any = false;
            for (int i = 0; i <= n; i++)
            {
                float at = start + (i + 0.5f) * bay;
                float mid = s.Half - 1.05f;
                float cx = s.Ax + s.Dx * at + s.Dz * mid * side, cz = s.Az + s.Dz * at - s.Dx * mid * side;
                bool open = i < n && !Crossed(index, cx, cz, 3.4f) && !OnCrossing(cx, cz, 5f) && (_reserved == null || !_reserved(new Vec3(cx, 0f, cz)));
                if (open || last)
                {
                    float x = s.Ax + s.Dx * (start + i * bay) + s.Dz * (inner + 0.95f) * side, z = s.Az + s.Dz * (start + i * bay) - s.Dx * (inner + 0.95f) * side;
                    Mark(StreetArt.Line, x, z, s.Dz, -s.Dx, 0.95f, 0.055f, Fade(x, z) * 0.85f, Roll(x, z).Next());
                }
                if (open)
                {
                    any = true;
                    float x = s.Ax + s.Dx * at + s.Dz * inner * side, z = s.Az + s.Dz * at - s.Dx * inner * side;
                    Mark(StreetArt.Line, x, z, s.Dx, s.Dz, bay * 0.5f, 0.055f, Fade(x, z) * 0.8f, Roll(z, x).Next());
                }
                last = open;
            }
            return any ? side : 0;
        }

        /// <summary>Car park aisles with bays on both sides, and hatched loading yards.</summary>
        private void Lot(int index)
        {
            StreetSegment s = _segments[index];
            bool loading = s.Road.StreetClass == "loading";
            float pitch = loading ? 4f : 3f, outer = s.Half - 0.65f, inner = loading ? 0.3f : s.Half * 0.35f;
            int n = (int)((s.Length - 10f) / pitch);
            if (n < 1 || outer - inner < 0.8f) return;
            float start = (s.Length - n * pitch) * 0.5f, reach = (outer - inner) * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= n; i++)
                {
                    float at = start + i * pitch, across = side * (inner + reach);
                    float x = s.Ax + s.Dx * at + s.Dz * across, z = s.Az + s.Dz * at - s.Dx * across;
                    if (Crossed(index, x, z, 0.3f)) continue;
                    float dx = s.Dz, dz = -s.Dx, half = reach;
                    if (loading)
                    {
                        // Slanted towards the way in.
                        dx = (s.Dz * side + s.Dx) * 0.70710678f;
                        dz = (-s.Dx * side + s.Dz) * 0.70710678f;
                        half = Math.Min(reach * 1.41f, 2.6f);
                    }
                    Mark(StreetArt.Line, x, z, dx, dz, half, 0.055f, Fade(x, z) * 0.9f, Roll(x, z).Next());
                }
                Stripe(index, start, start + n * pitch, side * outer, 0.85f);
            }
        }

        /// <summary>How well paint has lasted here: broad stretches are bright, others nearly gone.</summary>
        private static float Fade(float x, float z)
        {
            float broad = Noise.Value(9107, x * 0.031f, z * 0.031f) * 0.5f + 0.5f, fine = Noise.Value(9109, x * 0.23f, z * 0.23f) * 0.5f + 0.5f;
            return Math.Max(0.16f, Math.Min(0.95f, 0.18f + broad * 0.75f + (fine - 0.5f) * 0.3f));
        }

        // ------------------------------------------------------------------ chance

        private static Chance Roll(float x, float z)
        {
            uint n = unchecked((uint)(int)Math.Floor(x * 4f + 0.5f) * 1597334677u ^ (uint)(int)Math.Floor(z * 4f + 0.5f) * 3812015801u);
            n = unchecked((n ^ (n >> 15)) * 2246822519u);
            return new Chance(n ^ (n >> 13));
        }

        private static Chance StreetRoll(in StreetSegment s)
        {
            List<Vec3> points = s.Road.Points;
            Vec3 a = points[0], b = points[points.Count - 1];
            return Roll(a.X + b.X * 3f, a.Z + b.Z * 3f);
        }

        // Chance for things that are only looked at: seeded by the place, so a street that crosses into the next
        // chunk is dressed the same from both sides, and no stream of the world's own generation moves.
        private struct Chance
        {
            private uint _state;

            public Chance(uint seed) => _state = seed | 1u;

            public float Next()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state & 0xffffffu) * (1f / 16777216f);
            }

            public float Next(float lo, float hi) => lo + (hi - lo) * Next();
        }
    }
}
