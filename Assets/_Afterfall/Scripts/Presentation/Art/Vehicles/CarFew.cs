using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Draws a mesh again with few faces. Edges are drawn together one after another, always the one whose loss moves the skin least;
    /// the outlines of what has another colour (glass, lamps, stripes, the plate) weigh as much as the outline of the whole, so a
    /// vehicle far off keeps its windows and its lights where they are.
    /// </summary>
    internal sealed class CarFew
    {
        /// <summary>Corners closer than this are one (m): lamps sit a hair behind the skin they are cut from.</summary>
        private const float Weld = 0.004f;

        /// <summary>How much an outline counts beside the area it bounds, how little what lies under the car does, and how much its lamps and plates do.</summary>
        private const double Outline = 5.0, Hidden = 0.08, Bright = 6.0;

        /// <summary>The cosine between two faces whose edge is an outline of both.</summary>
        private const float Sharp = 0.3f;

        private struct Face
        {
            public int A, B, C, Coat;
            public bool Gone;

            public bool Has(int v) => A == v || B == v || C == v;
        }

        /// <summary>The squared distance to a set of planes, as the ten figures of a symmetric matrix.</summary>
        private struct Planes
        {
            private double _xx, _xy, _xz, _xw, _yy, _yz, _yw, _zz, _zw, _ww;

            public void Add(Vector3 n, float d, double w)
            {
                _xx += w * n.X * n.X;
                _xy += w * n.X * n.Y;
                _xz += w * n.X * n.Z;
                _xw += w * n.X * d;
                _yy += w * n.Y * n.Y;
                _yz += w * n.Y * n.Z;
                _yw += w * n.Y * d;
                _zz += w * n.Z * n.Z;
                _zw += w * n.Z * d;
                _ww += w * d * d;
            }

            public void Add(in Planes o)
            {
                _xx += o._xx;
                _xy += o._xy;
                _xz += o._xz;
                _xw += o._xw;
                _yy += o._yy;
                _yz += o._yz;
                _yw += o._yw;
                _zz += o._zz;
                _zw += o._zw;
                _ww += o._ww;
            }

            public double At(Vector3 p) =>
                p.X * (_xx * p.X + 2.0 * (_xy * p.Y + _xz * p.Z + _xw)) + p.Y * (_yy * p.Y + 2.0 * (_yz * p.Z + _yw)) + p.Z * (_zz * p.Z + 2.0 * _zw) + _ww;
        }

        private readonly List<Vector3> _at = new List<Vector3>();
        private readonly List<List<int>> _round = new List<List<int>>();
        private readonly List<Face> _faces = new List<Face>();
        private readonly List<CarVertex> _coats = new List<CarVertex>();
        private Planes[] _planes;
        private int[] _age;

        /// <summary>The solid part of a mesh with about <paramref name="count"/> faces.</summary>
        public static CarMesh Of(CarMesh mesh, int count)
        {
            var few = new CarFew();
            few.Take(mesh);
            few.Thin(count);
            return few.Give();
        }

        private void Take(CarMesh mesh)
        {
            var cells = new Dictionary<(int, int, int), List<int>>();
            var number = new int[mesh.Vertices.Count];
            for (int i = 0; i < number.Length; i++) number[i] = Number(cells, mesh.Vertices[i].P);
            var known = new Dictionary<(int, int, int, int), int>();
            for (int t = 0; t < mesh.Solid.Count; t += 3)
            {
                var f = new Face { A = number[mesh.Solid[t]], B = number[mesh.Solid[t + 1]], C = number[mesh.Solid[t + 2]] };
                if (f.A == f.B || f.B == f.C || f.C == f.A) continue;
                CarVertex v = mesh.Vertices[mesh.Solid[t]];
                var key = ((int)(v.C.X * 255f) << 8 | (int)(v.C.Y * 255f), (int)(v.C.Z * 255f), (int)v.K.X << 8 | (int)v.K.Y, (int)(v.K.W * 255f));
                if (!known.TryGetValue(key, out f.Coat))
                {
                    known[key] = f.Coat = _coats.Count;
                    _coats.Add(v);
                }
                foreach (int corner in new[] { f.A, f.B, f.C }) _round[corner].Add(_faces.Count);
                _faces.Add(f);
            }
        }

        private int Number(Dictionary<(int, int, int), List<int>> cells, Vector3 p)
        {
            const float cell = Weld * 2f;
            int x = (int)MathF.Floor(p.X / cell - 0.5f), y = (int)MathF.Floor(p.Y / cell - 0.5f), z = (int)MathF.Floor(p.Z / cell - 0.5f);
            for (int i = 0; i < 8; i++)
                if (cells.TryGetValue((x + (i & 1), y + (i >> 1 & 1), z + (i >> 2)), out List<int> near))
                    foreach (int k in near)
                        if (Vector3.DistanceSquared(_at[k], p) < Weld * Weld) return k;
            var home = ((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell), (int)MathF.Floor(p.Z / cell));
            if (!cells.TryGetValue(home, out List<int> list)) cells[home] = list = new List<int>();
            list.Add(_at.Count);
            _at.Add(p);
            _round.Add(new List<int>());
            return _at.Count - 1;
        }

        private Vector3 Area(in Face f) => Vector3.Cross(_at[f.B] - _at[f.A], _at[f.C] - _at[f.A]);

        // ---------------------------------------------------------------- drawing edges together

        private void Weigh()
        {
            _planes = new Planes[_at.Count];
            _age = new int[_at.Count];
            for (int i = 0; i < _faces.Count; i++)
            {
                Face f = _faces[i];
                Vector3 n = Area(f);
                float twice = n.Length();
                if (twice < 1e-9f) continue;
                n /= twice;
                var stuff = (CarStuff)(int)_coats[f.Coat].K.X;
                double w = stuff == CarStuff.Under ? Hidden : stuff == CarStuff.Lens || stuff == CarStuff.Enamel ? Bright : 1.0;
                float d = -Vector3.Dot(n, _at[f.A]);
                foreach ((int a, int b) in new[] { (f.A, f.B), (f.B, f.C), (f.C, f.A) })
                {
                    _planes[a].Add(n, d, twice * 0.5 * w);
                    if (Within(a, b, f.Coat, n)) continue;
                    // A wall along the outline: the corners on it may slide along, but not off it.
                    Vector3 way = _at[b] - _at[a], across = Vector3.Cross(way, n);
                    if (across.LengthSquared() < 1e-12f) continue;
                    across = Vector3.Normalize(across);
                    double much = way.LengthSquared() * Outline * w;
                    float off = -Vector3.Dot(across, _at[a]);
                    _planes[a].Add(across, off, much);
                    _planes[b].Add(across, off, much);
                }
            }
        }

        /// <summary>Whether an edge lies inside a stretch of one coat that runs on over it; the edges of a thin board bound its two sides.</summary>
        private bool Within(int a, int b, int coat, Vector3 n)
        {
            int all = 0;
            foreach (int i in _round[a])
            {
                Face f = _faces[i];
                if (f.Gone || !f.Has(b)) continue;
                if (f.Coat != coat) return false;
                Vector3 m = Area(f);
                if (Vector3.Dot(m, n) < Sharp * m.Length()) return false;
                all++;
            }
            return all == 2;
        }

        private void Thin(int count)
        {
            Weigh();
            var open = new SortedSet<(double Cost, int A, int B, int Age)>();
            void Offer(int a, int b)
            {
                if (a > b) (a, b) = (b, a);
                open.Add((Best(a, b, out _), a, b, _age[a] + _age[b]));
            }
            var seen = new HashSet<(int, int)>();
            foreach (Face f in _faces)
                foreach ((int a, int b) in new[] { (f.A, f.B), (f.B, f.C), (f.C, f.A) })
                    if (seen.Add(a < b ? (a, b) : (b, a))) Offer(a, b);
            int left = _faces.Count;
            var beside = new HashSet<int>();
            while (left > count && open.Count > 0)
            {
                (double cost, int a, int b, int age) = open.Min;
                open.Remove(open.Min);
                if (_round[a] == null || _round[b] == null || age != _age[a] + _age[b]) continue;
                Best(a, b, out Vector3 to);
                if (!Free(a, b, to)) continue;
                _at[a] = to;
                _planes[a].Add(_planes[b]);
                foreach (int i in _round[b])
                {
                    Face f = _faces[i];
                    if (f.Gone) continue;
                    if (f.Has(a))
                    {
                        f.Gone = true;
                        left--;
                    }
                    else
                    {
                        if (f.A == b) f.A = a;
                        else if (f.B == b) f.B = a;
                        else f.C = a;
                        _round[a].Add(i);
                    }
                    _faces[i] = f;
                }
                _round[b] = null;
                _round[a].RemoveAll(i => _faces[i].Gone);
                _age[a]++;
                beside.Clear();
                foreach (int i in _round[a])
                {
                    Face f = _faces[i];
                    beside.Add(f.A);
                    beside.Add(f.B);
                    beside.Add(f.C);
                }
                beside.Remove(a);
                foreach (int n in beside) Offer(a, n);
            }
        }

        /// <summary>What it costs to draw two corners together, and where they meet.</summary>
        private double Best(int a, int b, out Vector3 to)
        {
            Planes both = _planes[a];
            both.Add(_planes[b]);
            Vector3 p = _at[a], q = _at[b];
            to = p;
            double least = both.At(p);
            foreach (Vector3 m in new[] { q, (p + q) * 0.5f })
            {
                double cost = both.At(m);
                if (cost >= least) continue;
                least = cost;
                to = m;
            }
            // Of two that cost nothing the shorter goes first.
            return Math.Max(0.0, least) + (p - q).LengthSquared() * 2e-6;
        }

        /// <summary>Whether no face turns over or is squeezed to a splinter, and no fold comes about.</summary>
        private bool Free(int a, int b, Vector3 to)
        {
            int shared = 0, common = 0;
            var round = new HashSet<int>();
            foreach (int i in _round[a])
            {
                Face f = _faces[i];
                if (f.Gone) continue;
                if (f.Has(b)) shared++;
                round.Add(f.A);
                round.Add(f.B);
                round.Add(f.C);
            }
            round.Remove(a);
            round.Remove(b);
            var met = new HashSet<int>();
            foreach (int i in _round[b])
            {
                Face f = _faces[i];
                if (f.Gone) continue;
                foreach (int v in new[] { f.A, f.B, f.C })
                    if (round.Contains(v) && met.Add(v)) common++;
            }
            if (common > shared) return false;
            foreach (int v in new[] { a, b })
                foreach (int i in _round[v])
                {
                    Face f = _faces[i];
                    if (f.Gone || f.Has(a) && f.Has(b)) continue;
                    Vector3 before = Area(f), p = f.A == v ? to : _at[f.A], q = f.B == v ? to : _at[f.B], r = f.C == v ? to : _at[f.C], after = Vector3.Cross(q - p, r - p);
                    float now = after.Length(), was = before.Length();
                    if (was > 1e-7f && Vector3.Dot(before, after) < 0.3f * was * now) return false;
                    float longest = MathF.Max((q - p).LengthSquared(), MathF.Max((r - q).LengthSquared(), (p - r).LengthSquared()));
                    if (now < 0.06f * longest && now / longest < was / MathF.Max(1e-9f, Longest(f))) return false;
                }
            return true;
        }

        private float Longest(in Face f) => MathF.Max((_at[f.B] - _at[f.A]).LengthSquared(), MathF.Max((_at[f.C] - _at[f.B]).LengthSquared(), (_at[f.A] - _at[f.C]).LengthSquared()));

        // ---------------------------------------------------------------- the mesh again

        private CarMesh Give()
        {
            var all = new CarMesh();
            var sheet = new CarSheet();
            var at = new Dictionary<int, int>();
            // One sheet for all coats, so that the light runs on over their borders; then each corner gets the coat of its face.
            foreach (Face f in _faces)
            {
                if (f.Gone) continue;
                int Corner(int v)
                {
                    if (!at.TryGetValue(v, out int k)) at[v] = k = sheet.Add(_at[v], Vector3.UnitY);
                    return k;
                }
                sheet.Face(Corner(f.A), Corner(f.B), Corner(f.C));
            }
            sheet.Smooth(48f);
            var given = new Dictionary<(int, int), int>();
            int n = 0;
            foreach (Face f in _faces)
            {
                if (f.Gone) continue;
                for (int k = 0; k < 3; k++, n++)
                {
                    int v = sheet.Triangles[n];
                    if (!given.TryGetValue((v, f.Coat), out int i))
                    {
                        CarVertex corner = sheet.Vertices[v], coat = _coats[f.Coat];
                        corner.C = new Vector4(coat.C.X, coat.C.Y, coat.C.Z, 1f);
                        corner.K = coat.K;
                        given[(v, f.Coat)] = i = all.Vertices.Count;
                        all.Vertices.Add(corner);
                    }
                    all.Solid.Add(i);
                }
            }
            return all;
        }
    }
}
