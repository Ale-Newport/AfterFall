using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>What a piece of a vehicle is dressed in: its stuff, its colour (linear), and how readily it rusts.</summary>
    internal struct Coat
    {
        public CarStuff Stuff;
        public CarLight Light;
        public Vector3 Colour;
        public float Rust, Figure;

        public Coat(CarStuff stuff, float r, float g, float b, float rust = 0f, CarLight light = CarLight.None, float figure = 0f)
        {
            Stuff = stuff;
            Light = light;
            Colour = new Vector3(r, g, b);
            Rust = rust;
            Figure = figure;
        }

        public Coat Tinted(float k)
        {
            Coat c = this;
            c.Colour *= k;
            return c;
        }

        public Coat With(CarLight light)
        {
            Coat c = this;
            c.Light = light;
            return c;
        }

        public Coat Marked(float figure)
        {
            Coat c = this;
            c.Figure = figure;
            return c;
        }
    }

    /// <summary>One edge of a border: from a to b with the sheet beside it.</summary>
    internal struct RimEdge
    {
        public int A, B;
    }

    /// <summary>The place of a border: where it is, which way leads off the sheet along its surface, and which way is up from it.</summary>
    internal struct RimFrame
    {
        public Vector3 P, Out, Up;

        /// <summary>How much further a corner lies than its sides.</summary>
        public float Reach;
    }

    /// <summary>The border of a sheet or a part of it: its edges and the frame at every corner.</summary>
    internal sealed class CarRim
    {
        public readonly List<RimEdge> Edges = new List<RimEdge>();
        public readonly Dictionary<int, RimFrame> Frames = new Dictionary<int, RimFrame>();
        public readonly Dictionary<int, Vector2> Along = new Dictionary<int, Vector2>();

        /// <summary>Where it breaks off, other than in the middle of the vehicle.</summary>
        public List<Vector3> Ends()
        {
            var edges = new Dictionary<int, int>();
            foreach (RimEdge e in Edges)
            {
                edges[e.A] = edges.TryGetValue(e.A, out int a) ? a + 1 : 1;
                edges[e.B] = edges.TryGetValue(e.B, out int b) ? b + 1 : 1;
            }
            var ends = new List<Vector3>();
            foreach (KeyValuePair<int, int> end in edges)
                if (end.Value == 1 && Frames.TryGetValue(end.Key, out RimFrame f) && MathF.Abs(f.P.X) > 0.01f) ends.Add(f.P);
            return ends;
        }

        /// <summary>Whether it runs past a point this closely.</summary>
        public bool Near(Vector3 p, float within)
        {
            foreach (RimEdge e in Edges)
            {
                if (!Frames.TryGetValue(e.A, out RimFrame a) || !Frames.TryGetValue(e.B, out RimFrame b)) continue;
                Vector3 along = b.P - a.P;
                float t = Math.Clamp(Vector3.Dot(p - a.P, along) / MathF.Max(1e-10f, along.LengthSquared()), 0f, 1f);
                if (Vector3.DistanceSquared(p, a.P + along * t) < within * within) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// A curved sheet of a vehicle while it is being made. It is smoothed whole and cut afterwards, so that a door, its frame
    /// and the wing beside it stay one surface to the light although they are three pieces.
    /// </summary>
    internal sealed class CarSheet
    {
        public readonly List<CarVertex> Vertices = new List<CarVertex>();
        public readonly List<int> Triangles = new List<int>();

        public bool Empty => Triangles.Count == 0;

        public int Add(Vector3 p, Vector3 n, Vector2 a = default)
        {
            Vertices.Add(new CarVertex { P = p, N = n, A = a, C = Vector4.One });
            return Vertices.Count - 1;
        }

        public void Face(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>A net of points: u to the right and v upwards as seen from the side that shows.</summary>
        public static CarSheet Grid(int nu, int nv, Func<int, int, Vector3> at, Func<int, int, Vector2> on = null, bool flip = false)
        {
            var s = new CarSheet();
            for (int v = 0; v < nv; v++)
                for (int u = 0; u < nu; u++) s.Add(at(u, v), Vector3.UnitY, on != null ? on(u, v) : new Vector2(u, v));
            for (int v = 0; v + 1 < nv; v++)
                for (int u = 0; u + 1 < nu; u++)
                {
                    int a = v * nu + u, b = a + nu, c = b + 1, d = a + 1;
                    // The shorter diagonal keeps thin cells from folding.
                    bool other = Vector3.DistanceSquared(s.Vertices[a].P, s.Vertices[c].P) > Vector3.DistanceSquared(s.Vertices[b].P, s.Vertices[d].P);
                    if (other)
                    {
                        s.Tri(a, b, d, flip);
                        s.Tri(b, c, d, flip);
                    }
                    else
                    {
                        s.Tri(a, b, c, flip);
                        s.Tri(a, c, d, flip);
                    }
                }
            return s;
        }

        private void Tri(int a, int b, int c, bool flip)
        {
            Vector3 pa = Vertices[a].P, pb = Vertices[b].P, pc = Vertices[c].P;
            if (Vector3.Cross(pb - pa, pc - pa).LengthSquared() < 1e-14f) return;
            if (flip) Face(a, c, b);
            else Face(a, b, c);
        }

        public void Append(CarSheet other)
        {
            if (other == null) return;
            int first = Vertices.Count;
            Vertices.AddRange(other.Vertices);
            foreach (int i in other.Triangles) Triangles.Add(first + i);
        }

        /// <summary>Forgets the corners no triangle uses.</summary>
        public CarSheet Tidy()
        {
            var at = new int[Vertices.Count];
            var kept = new List<CarVertex>();
            for (int i = 0; i < Triangles.Count; i++)
            {
                int v = Triangles[i];
                if (at[v] == 0)
                {
                    kept.Add(Vertices[v]);
                    at[v] = kept.Count;
                }
                Triangles[i] = at[v] - 1;
            }
            Vertices.Clear();
            Vertices.AddRange(kept);
            return this;
        }

        public CarSheet Copy()
        {
            var s = new CarSheet();
            s.Append(this);
            return s;
        }

        // ---------------------------------------------------------------- light

        private static (int, int, int) Spot(Vector3 p) => ((int)MathF.Round(p.X * 5000f), (int)MathF.Round(p.Y * 5000f), (int)MathF.Round(p.Z * 5000f));

        /// <summary>True normals over the whole sheet; an edge sharper than the given angle stays an edge.</summary>
        public CarSheet Smooth(float crease = 40f)
        {
            float least = MathF.Cos(crease * MathF.PI / 180f);
            int faces = Triangles.Count / 3;
            var normals = new Vector3[faces];
            var flat = new Vector3[faces];
            var at = new Dictionary<(int, int, int), List<int>>(Vertices.Count);
            for (int f = 0; f < faces; f++)
            {
                Vector3 a = Vertices[Triangles[f * 3]].P, b = Vertices[Triangles[f * 3 + 1]].P, c = Vertices[Triangles[f * 3 + 2]].P;
                normals[f] = Vector3.Cross(b - a, c - a);
                float l = normals[f].Length();
                flat[f] = l > 1e-12f ? normals[f] / l : Vector3.UnitY;
                for (int k = 0; k < 3; k++)
                {
                    var key = Spot(Vertices[Triangles[f * 3 + k]].P);
                    if (!at.TryGetValue(key, out List<int> list)) at[key] = list = new List<int>(6);
                    list.Add(f * 3 + k);
                }
            }
            var made = new Dictionary<(int, int, int, int), int>(Vertices.Count);
            var vertices = new List<CarVertex>(Vertices.Count);
            var triangles = new int[Triangles.Count];
            for (int i = 0; i < Triangles.Count; i++)
            {
                int f = i / 3;
                CarVertex v = Vertices[Triangles[i]];
                Vector3 sum = Vector3.Zero;
                foreach (int o in at[Spot(v.P)])
                {
                    int g = o / 3;
                    if (Vector3.Dot(flat[f], flat[g]) < least) continue;
                    Vector3 p = Vertices[Triangles[o]].P, q = Vertices[Triangles[g * 3 + (o + 1) % 3]].P, r = Vertices[Triangles[g * 3 + (o + 2) % 3]].P;
                    Vector3 e1 = q - p, e2 = r - p;
                    float angle = MathF.Acos(Math.Clamp(Vector3.Dot(e1, e2) / MathF.Max(1e-12f, e1.Length() * e2.Length()), -1f, 1f));
                    sum += flat[g] * angle;
                }
                v.N = sum.LengthSquared() > 1e-12f ? Vector3.Normalize(sum) : flat[f];
                var key = (Triangles[i], (int)MathF.Round(v.N.X * 200f), (int)MathF.Round(v.N.Y * 200f), (int)MathF.Round(v.N.Z * 200f));
                if (!made.TryGetValue(key, out int index))
                {
                    index = vertices.Count;
                    vertices.Add(v);
                    made[key] = index;
                }
                triangles[i] = index;
            }
            Vertices.Clear();
            Vertices.AddRange(vertices);
            Triangles.Clear();
            Triangles.AddRange(triangles);
            return this;
        }

        // ---------------------------------------------------------------- cutting

        /// <summary>
        /// Cuts a region out along its exact outline and returns it; this sheet keeps the rest. The region is drawn in the given
        /// view of the sheet (from the side, from above, or on the sheet itself).
        /// </summary>
        public CarSheet Cut(Func<CarVertex, Vector2> view, Vector2[] region, Func<CarVertex, bool> only = null)
        {
            var inside = new CarSheet();
            Vector2 low = new Vector2(float.MaxValue), high = new Vector2(float.MinValue);
            foreach (Vector2 p in region)
            {
                low = Vector2.Min(low, p);
                high = Vector2.Max(high, p);
            }
            var seen = new List<Vector2>(Vertices.Count);
            foreach (CarVertex v in Vertices) seen.Add(view(v));
            var cuts = new Dictionary<(int, int, int), int>();
            var pieces = new List<List<int>>();
            var next = new List<List<int>>();
            var parted = new List<(int Triangle, List<int> Piece)>();
            // Corners made on an edge that two triangles share belong to both, cut or not.
            var shared = new Dictionary<(int, int), List<int>>();
            var whole = new bool[Triangles.Count / 3];
            int uncut = Vertices.Count;
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                int a = Triangles[t], b = Triangles[t + 1], c = Triangles[t + 2];
                Vector2 lo = Vector2.Min(seen[a], Vector2.Min(seen[b], seen[c])), hi = Vector2.Max(seen[a], Vector2.Max(seen[b], seen[c]));
                if (hi.X < low.X || hi.Y < low.Y || lo.X > high.X || lo.Y > high.Y || (only != null && !only(Middle(a, b, c))))
                {
                    whole[t / 3] = true;
                    continue;
                }
                pieces.Clear();
                pieces.Add(new List<int> { a, b, c });
                for (int e = 0; e < region.Length; e++)
                {
                    Vector2 p = region[e], q = region[(e + 1) % region.Length];
                    if (MathF.Max(p.X, q.X) < lo.X || MathF.Min(p.X, q.X) > hi.X || MathF.Max(p.Y, q.Y) < lo.Y || MathF.Min(p.Y, q.Y) > hi.Y) continue;
                    next.Clear();
                    foreach (List<int> piece in pieces) Split(piece, p, q, e, uncut, seen, cuts, next);
                    (pieces, next) = (next, pieces);
                }
                foreach (List<int> piece in pieces)
                {
                    parted.Add((t, piece));
                    foreach (int v in piece)
                        if (v != a && v != b && v != c)
                            for (int k = 0; k < 3; k++)
                            {
                                int x = Triangles[t + k], y = Triangles[t + (k + 1) % 3];
                                if (!Between(x, y, v)) continue;
                                var key = (Math.Min(x, y), Math.Max(x, y));
                                if (!shared.TryGetValue(key, out List<int> list)) shared[key] = list = new List<int>(2);
                                if (!list.Contains(v)) list.Add(v);
                            }
                }
            }
            var keep = new List<int>(Triangles.Count);
            var given = new Dictionary<int, int>();
            var loose = new List<int>();
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                if (!whole[t / 3]) continue;
                loose.Clear();
                Gather(shared, t, loose);
                if (loose.Count == 0)
                {
                    keep.Add(Triangles[t]);
                    keep.Add(Triangles[t + 1]);
                    keep.Add(Triangles[t + 2]);
                }
                else Fill(Laced(new List<int> { Triangles[t], Triangles[t + 1], Triangles[t + 2] }, loose), keep);
            }
            var made = new List<int>();
            for (int i = 0; i < parted.Count;)
            {
                int t = parted[i].Triangle, end = i;
                loose.Clear();
                Gather(shared, t, loose);
                for (; end < parted.Count && parted[end].Triangle == t; end++)
                    foreach (int v in parted[end].Piece)
                        if (!loose.Contains(v)) loose.Add(v);
                for (; i < end; i++)
                {
                    List<int> piece = parted[i].Piece;
                    Vector2 m = Vector2.Zero;
                    foreach (int v in piece) m += seen[v];
                    bool within = Contains(region, m / piece.Count);
                    if (!within)
                    {
                        Fill(Laced(piece, loose), keep);
                        continue;
                    }
                    made.Clear();
                    Fill(Laced(piece, loose), made);
                    foreach (int v in made) inside.Triangles.Add(Give(inside, given, v));
                }
            }
            Triangles.Clear();
            Triangles.AddRange(keep);
            return inside;
        }

        private void Gather(Dictionary<(int, int), List<int>> shared, int t, List<int> to)
        {
            for (int k = 0; k < 3; k++)
            {
                int x = Triangles[t + k], y = Triangles[t + (k + 1) % 3];
                if (shared.TryGetValue((Math.Min(x, y), Math.Max(x, y)), out List<int> list)) to.AddRange(list);
            }
        }

        /// <summary>Whether a corner lies on the straight between two others.</summary>
        private bool Between(int a, int b, int v)
        {
            if (v == a || v == b) return false;
            Vector3 p = Vertices[a].P, d = Vertices[b].P - p, q = Vertices[v].P - p;
            float l = d.LengthSquared(), t = Vector3.Dot(q, d);
            return t > 0f && t < l && (q - d * (t / l)).LengthSquared() < 1e-11f;
        }

        /// <summary>The outline of a piece with every loose corner that lies on it taken in.</summary>
        private List<int> Laced(List<int> piece, List<int> loose)
        {
            var o = new List<int>(piece.Count + 2);
            for (int i = 0; i < piece.Count; i++)
            {
                int a = piece[i], b = piece[(i + 1) % piece.Count], first = o.Count + 1;
                o.Add(a);
                foreach (int v in loose)
                {
                    if (piece.Contains(v) || o.Contains(v) || !Between(a, b, v)) continue;
                    int at = first;
                    float far = Vector3.DistanceSquared(Vertices[v].P, Vertices[a].P);
                    while (at < o.Count && Vector3.DistanceSquared(Vertices[o[at]].P, Vertices[a].P) < far) at++;
                    o.Insert(at, v);
                }
            }
            return o;
        }

        /// <summary>Triangles over a convex outline, the best shaped first; corners in the middle of a side get their share.</summary>
        private void Fill(List<int> o, List<int> to)
        {
            while (o.Count > 3)
            {
                int best = -1;
                float most = 0f;
                for (int i = 0; i < o.Count; i++)
                {
                    Vector3 a = Vertices[o[(i + o.Count - 1) % o.Count]].P, b = Vertices[o[i]].P, c = Vertices[o[(i + 1) % o.Count]].P;
                    float area = Vector3.Cross(b - a, c - a).Length(), longest = MathF.Max((b - a).LengthSquared(), MathF.Max((c - b).LengthSquared(), (c - a).LengthSquared()));
                    float good = longest > 0f ? area / longest : 0f;
                    if (good <= most) continue;
                    most = good;
                    best = i;
                }
                if (best < 0) return;
                to.Add(o[(best + o.Count - 1) % o.Count]);
                to.Add(o[best]);
                to.Add(o[(best + 1) % o.Count]);
                o.RemoveAt(best);
            }
            if (o.Count < 3) return;
            to.AddRange(o);
        }

        private int Give(CarSheet to, Dictionary<int, int> given, int v)
        {
            if (given.TryGetValue(v, out int n)) return n;
            to.Vertices.Add(Vertices[v]);
            given[v] = to.Vertices.Count - 1;
            return to.Vertices.Count - 1;
        }

        private CarVertex Middle(int a, int b, int c)
        {
            CarVertex v = Vertices[a];
            v.P = (Vertices[a].P + Vertices[b].P + Vertices[c].P) / 3f;
            v.N = Vertices[a].N + Vertices[b].N + Vertices[c].N;
            v.A = (Vertices[a].A + Vertices[b].A + Vertices[c].A) / 3f;
            return v;
        }

        private void Split(List<int> piece, Vector2 p, Vector2 q, int line, int uncut, List<Vector2> seen, Dictionary<(int, int, int), int> cuts, List<List<int>> to)
        {
            Vector2 d = q - p;
            float l = d.Length();
            if (l < 1e-7f)
            {
                to.Add(piece);
                return;
            }
            d /= l;
            int n = piece.Count;
            Span<float> side = stackalloc float[n];
            bool left = false, right = false;
            float first = float.MaxValue, last = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                Vector2 r = seen[piece[i]] - p;
                side[i] = d.X * r.Y - d.Y * r.X;
                if (MathF.Abs(side[i]) < 2e-5f) side[i] = 0f;
                left |= side[i] > 0f;
                right |= side[i] < 0f;
            }
            if (!left || !right)
            {
                to.Add(piece);
                return;
            }
            // Only where the stretch itself, not the line it lies on, runs through the piece.
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (side[i] == 0f || (side[i] > 0f) != (side[j] > 0f))
                {
                    float t = side[i] == 0f ? 0f : side[i] / (side[i] - side[j]);
                    float along = Vector2.Dot(Vector2.Lerp(seen[piece[i]], seen[piece[j]], t) - p, d);
                    first = MathF.Min(first, along);
                    last = MathF.Max(last, along);
                }
            }
            if (last < 1e-5f || first > l - 1e-5f)
            {
                to.Add(piece);
                return;
            }
            var over = new List<int>(n + 2);
            var under = new List<int>(n + 2);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n, a = piece[i], b = piece[j];
                if (side[i] >= 0f && !over.Contains(a)) over.Add(a);
                if (side[i] <= 0f && !under.Contains(a)) under.Add(a);
                if (side[i] * side[j] >= 0f) continue;
                int x = Math.Min(a, b), y = Math.Max(a, b);
                if (!cuts.TryGetValue((x, y, line), out int m))
                {
                    float sx = a == x ? side[i] : side[j], sy = a == x ? side[j] : side[i], t = sx / (sx - sy);
                    m = Corner(CarVertex.Mix(Vertices[x], Vertices[y], t), Vector2.Lerp(seen[x], seen[y], t), uncut, seen);
                    cuts[(x, y, line)] = m;
                }
                if (!over.Contains(m)) over.Add(m);
                if (!under.Contains(m)) under.Add(m);
            }
            if (over.Count > 2) to.Add(over);
            if (under.Count > 2) to.Add(under);
        }

        /// <summary>A corner where two lines of an outline meet is one corner, whichever edge it was found on.</summary>
        private int Corner(CarVertex v, Vector2 at, int from, List<Vector2> seen)
        {
            for (int i = from; i < Vertices.Count; i++)
                if (Vector3.DistanceSquared(Vertices[i].P, v.P) < 2.5e-9f && Vector3.Dot(Vertices[i].N, v.N) > 0.995f && Vertices[i].K == v.K && Vertices[i].C == v.C) return i;
            Vertices.Add(v);
            seen.Add(at);
            return Vertices.Count - 1;
        }

        public static bool Contains(Vector2[] region, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = region.Length - 1; i < region.Length; j = i++)
            {
                Vector2 a = region[i], b = region[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }

        // ---------------------------------------------------------------- borders

        /// <summary>The border of the sheet, or only the stretch of it that lies on the outline of a region.</summary>
        public CarRim Rim(Func<CarVertex, Vector2> view = null, Vector2[] region = null, Func<CarVertex, bool> only = null, bool middle = false)
        {
            var count = new Dictionary<((int, int, int), (int, int, int)), int>();
            for (int t = 0; t < Triangles.Count; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    var a = Spot(Vertices[Triangles[t + k]].P);
                    var b = Spot(Vertices[Triangles[t + (k + 1) % 3]].P);
                    count[(a, b)] = count.TryGetValue((a, b), out int n) ? n + 1 : 1;
                }
            var rim = new CarRim();
            var first = new Dictionary<(int, int, int), int>();
            var outs = new Dictionary<int, List<Vector3>>();
            var ups = new Dictionary<int, Vector3>();
            for (int t = 0; t < Triangles.Count; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int ia = Triangles[t + k], ib = Triangles[t + (k + 1) % 3];
                    CarVertex va = Vertices[ia], vb = Vertices[ib];
                    var a = Spot(va.P);
                    var b = Spot(vb.P);
                    if (a.Equals(b) || count.ContainsKey((b, a))) continue;
                    // Where the two halves of a body meet is no border, unless two doors do.
                    if (!middle && MathF.Abs(va.P.X) < 1e-4f && MathF.Abs(vb.P.X) < 1e-4f) continue;
                    if (only != null && !(only(va) && only(vb))) continue;
                    if (region != null && !(On(region, view(va)) && On(region, view(vb)) && On(region, (view(va) + view(vb)) * 0.5f))) continue;
                    if (!first.TryGetValue(a, out int ra)) first[a] = ra = ia;
                    if (!first.TryGetValue(b, out int rb)) first[b] = rb = ib;
                    // By the light on it, not by the triangle: that may be a splinter.
                    Vector3 o = Vector3.Normalize(Vector3.Cross(Vector3.Normalize(vb.P - va.P), va.N + vb.N));
                    rim.Edges.Add(new RimEdge { A = ra, B = rb });
                    Note(outs, ups, ra, o, va.N);
                    Note(outs, ups, rb, o, vb.N);
                }
            foreach (KeyValuePair<int, List<Vector3>> pair in outs)
            {
                Vector3 sum = Vector3.Zero;
                foreach (Vector3 o in pair.Value) sum += o;
                Vector3 up = Vector3.Normalize(ups[pair.Key]);
                sum -= up * Vector3.Dot(sum, up);
                Vector3 dir = sum.LengthSquared() > 1e-8f ? Vector3.Normalize(sum) : pair.Value[0];
                float reach = 1f;
                foreach (Vector3 o in pair.Value) reach = MathF.Max(reach, 1f / MathF.Max(0.4f, Vector3.Dot(o, dir)));
                rim.Frames[pair.Key] = new RimFrame { P = Vertices[pair.Key].P, Out = dir, Up = up, Reach = reach };
                rim.Along[pair.Key] = Vertices[pair.Key].A;
            }
            return rim;
        }

        private static void Note(Dictionary<int, List<Vector3>> outs, Dictionary<int, Vector3> ups, int v, Vector3 o, Vector3 n)
        {
            if (!outs.TryGetValue(v, out List<Vector3> list)) outs[v] = list = new List<Vector3>(2);
            list.Add(o);
            ups[v] = ups.TryGetValue(v, out Vector3 u) ? u + n : n;
        }

        private static bool On(Vector2[] region, Vector2 p)
        {
            for (int i = 0; i < region.Length; i++)
            {
                Vector2 a = region[i], d = region[(i + 1) % region.Length] - a;
                float l = d.LengthSquared(), t = l > 0f ? Math.Clamp(Vector2.Dot(p - a, d) / l, 0f, 1f) : 0f;
                if ((a + d * t - p).LengthSquared() < 4e-8f) return true;
            }
            return false;
        }

        /// <summary>Draws the sheet back from a border of its own, which leaves a gap to what was beside it.</summary>
        public void DrawBack(CarRim rim, float gap)
        {
            var moved = new Dictionary<(int, int, int), Vector3>();
            var sides = new List<(Vector3 A, Vector3 B, Vector3 In)>();
            foreach (RimEdge e in rim.Edges)
                if (rim.Frames.TryGetValue(e.A, out RimFrame a) && rim.Frames.TryGetValue(e.B, out RimFrame b)) sides.Add((a.P, b.P, (a.Out + b.Out) * (-0.5f * gap)));
            foreach (int k in new List<int>(rim.Frames.Keys))
            {
                RimFrame f = rim.Frames[k];
                Vector3 by = f.Out * (-gap * f.Reach);
                moved[Spot(f.P)] = by;
                f.P += by;
                rim.Frames[k] = f;
            }
            for (int i = 0; i < Vertices.Count; i++)
            {
                if (!moved.TryGetValue(Spot(Vertices[i].P), out Vector3 by)) by = Yield(Vertices[i].P, sides, gap * 3f);
                CarVertex v = Vertices[i];
                v.P += by;
                Vertices[i] = v;
            }
        }

        /// <summary>What lies close behind a border gives way with it, less the further in it lies: overtaken, a face would turn over.</summary>
        private static Vector3 Yield(Vector3 p, List<(Vector3 A, Vector3 B, Vector3 In)> sides, float reach)
        {
            float nearest = reach * reach;
            Vector3 by = default;
            foreach ((Vector3 a, Vector3 b, Vector3 way) in sides)
            {
                if (MathF.Min(a.Z, b.Z) - reach > p.Z || MathF.Max(a.Z, b.Z) + reach < p.Z) continue;
                Vector3 along = b - a;
                float t = Math.Clamp(Vector3.Dot(p - a, along) / MathF.Max(1e-10f, along.LengthSquared()), 0f, 1f), d = Vector3.DistanceSquared(p, a + along * t);
                if (d >= nearest) continue;
                nearest = d;
                by = way * (1f - MathF.Sqrt(d) / reach);
            }
            return by;
        }

        /// <summary>
        /// A strip with the given profile along a border: x leads off the sheet, y up from it, and the profile runs from the
        /// sheet outwards. With <paramref name="crisp"/> its own corners stay edges.
        /// </summary>
        public static CarSheet Band(CarRim rim, Vector2[] profile, bool crisp = false, Func<Vector3, float> scale = null)
        {
            var s = new CarSheet();
            int n = profile.Length;
            var at = new Dictionary<int, int>();
            foreach (KeyValuePair<int, RimFrame> pair in rim.Frames)
            {
                at[pair.Key] = s.Vertices.Count;
                RimFrame f = pair.Value;
                float k = scale != null ? scale(f.P) : 1f;
                for (int i = 0; i < n; i++)
                {
                    Vector2 t = profile[Math.Min(n - 1, i + 1)] - profile[Math.Max(0, i - 1)];
                    Vector3 p = f.P + f.Out * (profile[i].X * f.Reach * k) + f.Up * (profile[i].Y * k);
                    if (!crisp)
                    {
                        s.Add(p, Across(f, t), new Vector2(0f, i));
                        continue;
                    }
                    s.Add(p, Across(f, profile[i] - profile[Math.Max(0, i - 1)]), new Vector2(0f, i));
                    s.Add(p, Across(f, profile[Math.Min(n - 1, i + 1)] - profile[i]), new Vector2(0f, i));
                }
            }
            foreach (RimEdge e in rim.Edges)
            {
                int a = at[e.A], b = at[e.B];
                for (int i = 0; i + 1 < n; i++)
                {
                    int i0 = crisp ? i * 2 + 1 : i, i1 = crisp ? i * 2 + 2 : i + 1;
                    s.Tri(a + i0, a + i1, b + i1, false);
                    s.Tri(a + i0, b + i1, b + i0, false);
                }
            }
            return s;
        }

        private static Vector3 Across(RimFrame f, Vector2 t)
        {
            Vector3 n = f.Up * t.X - f.Out * t.Y;
            return n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : f.Up;
        }

        // ---------------------------------------------------------------- changes

        public CarSheet Dress(Coat coat, Func<CarVertex, float> shade = null)
        {
            for (int i = 0; i < Vertices.Count; i++)
            {
                CarVertex v = Vertices[i];
                v.C = new Vector4(coat.Colour * (shade != null ? shade(v) : 1f), v.C.W);
                v.K = new Vector4((float)coat.Stuff, (float)coat.Light, coat.Rust, coat.Figure);
                Vertices[i] = v;
            }
            return this;
        }

        public CarSheet Each(Func<CarVertex, CarVertex> change)
        {
            for (int i = 0; i < Vertices.Count; i++) Vertices[i] = change(Vertices[i]);
            return this;
        }

        /// <summary>The sheet laid this much higher along its own normals.</summary>
        public CarSheet Raised(float by)
        {
            CarSheet s = Copy();
            return s.Each(v =>
            {
                v.P += v.N * by;
                return v;
            });
        }

        /// <summary>The same sheet seen from its other side.</summary>
        public CarSheet Turned()
        {
            var s = new CarSheet();
            foreach (CarVertex v in Vertices)
            {
                CarVertex w = v;
                w.N = -v.N;
                s.Vertices.Add(w);
            }
            for (int t = 0; t < Triangles.Count; t += 3) s.Face(Triangles[t], Triangles[t + 2], Triangles[t + 1]);
            return s;
        }

        /// <summary>The same sheet on the other side of the vehicle.</summary>
        public CarSheet Mirrored()
        {
            var s = new CarSheet();
            foreach (CarVertex v in Vertices)
            {
                CarVertex w = v;
                w.P.X = -v.P.X;
                w.N.X = -v.N.X;
                w.A.X = -v.A.X;
                s.Vertices.Add(w);
            }
            for (int t = 0; t < Triangles.Count; t += 3) s.Face(Triangles[t], Triangles[t + 2], Triangles[t + 1]);
            return s;
        }

        public CarSheet Moved(Matrix4x4 by)
        {
            CarSheet s = Copy();
            return s.Each(v =>
            {
                v.P = Vector3.Transform(v.P, by);
                v.N = Vector3.Normalize(Vector3.TransformNormal(v.N, by));
                return v;
            });
        }
    }
}
