using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Afterfall.Presentation.Art
{
    /// <summary>One corner of a vehicle as the graphics card gets it: 28 bytes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CarCorner
    {
        public Vector3 P;

        /// <summary>The normal, and how readily the spot rusts; below nought where a roof or a pane keeps the rain off.</summary>
        public short Nx, Ny, Nz, Rust;

        /// <summary>The square root of the linear colour, which keeps the dark ones apart; how open the spot lies.</summary>
        public byte R, G, B, Open;

        /// <summary><see cref="CarStuff"/>, <see cref="CarLight"/>, the figure of the stuff, and how bare a blow has left it.</summary>
        public byte Stuff, Light, Figure, Bare;

        public Vector3 N => new Vector3(Nx, Ny, Nz) / short.MaxValue;
    }

    /// <summary>A part of a vehicle, packed: first what hides what is behind it, then the panes one looks through.</summary>
    public sealed class CarBlock
    {
        public string Name;
        public CarCorner[] Corners;
        public int[] Indices;

        /// <summary>How many of the indices belong to the solid part, and how many at the end to the wheels of a whole vehicle.</summary>
        public int Solid, Wheels;
        public Vector3 Low, High;

        /// <summary>The cells in which the corners of a vehicle far off are gathered.</summary>
        public static readonly Vector3 FarCell = new Vector3(0.26f, 0.18f, 0.34f);

        public bool Empty => Indices.Length == 0;

        public static CarBlock Of(string name, CarMesh mesh)
        {
            var b = new CarBlock { Name = name, Corners = new CarCorner[mesh.Vertices.Count], Indices = new int[mesh.Solid.Count + mesh.Glass.Count], Solid = mesh.Solid.Count };
            for (int i = 0; i < b.Corners.Length; i++)
            {
                CarVertex v = mesh.Vertices[i];
                b.Corners[i] = new CarCorner
                {
                    P = v.P, Nx = Signed(v.N.X), Ny = Signed(v.N.Y), Nz = Signed(v.N.Z), Rust = Signed(v.K.Z),
                    R = Root(v.C.X), G = Root(v.C.Y), B = Root(v.C.Z), Open = Share(v.C.W),
                    Stuff = (byte)v.K.X, Light = (byte)v.K.Y, Figure = Share(v.K.W)
                };
            }
            mesh.Solid.CopyTo(b.Indices, 0);
            mesh.Glass.CopyTo(b.Indices, b.Solid);
            b.Measure();
            return b;
        }

        /// <summary>Several parts in one: all that is solid first, then all panes, then <paramref name="wheels"/>.</summary>
        public static CarBlock Join(string name, IReadOnlyList<CarBlock> parts, CarBlock wheels = null)
        {
            int corners = wheels?.Corners.Length ?? 0, solid = 0, panes = 0;
            foreach (CarBlock p in parts)
            {
                corners += p.Corners.Length;
                solid += p.Solid;
                panes += p.Indices.Length - p.Solid;
            }
            var all = new CarBlock { Name = name, Corners = new CarCorner[corners], Solid = solid, Wheels = wheels?.Indices.Length ?? 0 };
            all.Indices = new int[solid + panes + all.Wheels];
            int first = 0, s = 0, g = solid;
            void Take(CarBlock p, ref int to, int from, int count)
            {
                for (int i = 0; i < count; i++) all.Indices[to++] = p.Indices[from + i] + first;
            }
            foreach (CarBlock p in parts)
            {
                p.Corners.CopyTo(all.Corners, first);
                Take(p, ref s, 0, p.Solid);
                Take(p, ref g, p.Solid, p.Indices.Length - p.Solid);
                first += p.Corners.Length;
            }
            if (wheels != null)
            {
                wheels.Corners.CopyTo(all.Corners, first);
                Take(wheels, ref g, 0, wheels.Indices.Length);
            }
            all.Measure();
            return all;
        }

        /// <summary>
        /// The same shape with far fewer faces, for a vehicle that is a few pixels high: all corners within a cell of
        /// <paramref name="cell"/> metres become one. A solid block only.
        /// </summary>
        public CarBlock Sparse(string name, Vector3 cell)
        {
            var places = new Dictionary<(int, int, int), (Vector3 Sum, int Count)>();
            var spots = new Dictionary<(int, int, int, int), int>();
            var first = new List<CarCorner>();
            var sums = new List<(Vector3 N, Vector4 C, int Count, (int, int, int) At)>();
            var of = new int[Corners.Length];
            for (int i = 0; i < Corners.Length; i++)
            {
                CarCorner c = Corners[i];
                var at = ((int)MathF.Floor(c.P.X / cell.X + 0.5f), (int)MathF.Floor(c.P.Y / cell.Y), (int)MathF.Floor(c.P.Z / cell.Z));
                places.TryGetValue(at, out var place);
                places[at] = (place.Sum + c.P, place.Count + 1);
                var key = (at.Item1, at.Item2, at.Item3, c.Stuff << 8 | c.Light);
                if (!spots.TryGetValue(key, out int k))
                {
                    spots[key] = k = first.Count;
                    first.Add(c);
                    sums.Add((Vector3.Zero, Vector4.Zero, 0, at));
                }
                var sum = sums[k];
                sums[k] = (sum.N + c.N, sum.C + new Vector4(c.R, c.G, c.B, c.Open), sum.Count + 1, at);
                of[i] = k;
            }
            var sparse = new CarBlock { Name = name, Corners = new CarCorner[first.Count] };
            for (int k = 0; k < first.Count; k++)
            {
                CarCorner c = first[k];
                var (n, colour, count, at) = sums[k];
                var (total, many) = places[at];
                c.P = total / many;
                n = n.LengthSquared() > 1e-6f ? Vector3.Normalize(n) : c.N;
                c.Nx = Signed(n.X);
                c.Ny = Signed(n.Y);
                c.Nz = Signed(n.Z);
                colour /= count;
                c.R = (byte)colour.X;
                c.G = (byte)colour.Y;
                c.B = (byte)colour.Z;
                c.Open = (byte)colour.W;
                sparse.Corners[k] = c;
            }
            var faces = new List<int>();
            var seen = new HashSet<((int, int, int), (int, int, int), (int, int, int))>();
            for (int i = 0; i < Solid; i += 3)
            {
                int a = of[Indices[i]], b = of[Indices[i + 1]], c = of[Indices[i + 2]];
                var pa = sums[a].At;
                var pb = sums[b].At;
                var pc = sums[c].At;
                if (pa == pb || pb == pc || pc == pa) continue;
                // The same face twice, whichever corner comes first.
                while (pb.CompareTo(pa) < 0 || pc.CompareTo(pa) < 0)
                {
                    (a, b, c) = (b, c, a);
                    (pa, pb, pc) = (pb, pc, pa);
                }
                if (!seen.Add((pa, pb, pc))) continue;
                faces.Add(a);
                faces.Add(b);
                faces.Add(c);
            }
            sparse.Indices = faces.ToArray();
            sparse.Solid = faces.Count;
            sparse.Measure();
            return sparse;
        }

        internal void Measure()
        {
            Low = new Vector3(float.MaxValue);
            High = new Vector3(float.MinValue);
            foreach (CarCorner c in Corners)
            {
                Low = Vector3.Min(Low, c.P);
                High = Vector3.Max(High, c.P);
            }
        }

        internal static short Signed(float x) => (short)MathF.Round(Math.Clamp(x, -1f, 1f) * short.MaxValue);
        private static byte Share(float x) => (byte)MathF.Round(Math.Clamp(x, 0f, 1f) * 255f);
        private static byte Root(float x) => Share(MathF.Sqrt(MathF.Max(0f, x)));
    }

    /// <summary>One mark a blow left, in the frame of the vehicle: where, which way it went in, how deep and how wide.</summary>
    public struct CarMark
    {
        public Vector3 At, Way;
        public float Depth, Radius;
    }

    /// <summary>Bends the panels of a vehicle where it was hit.</summary>
    public static class CarDents
    {
        /// <summary>Metres behind a mark that are still pushed: the skin with what is fixed to it, not the far side of the car.</summary>
        private const float Skin = 0.12f, Through = 0.45f;

        /// <summary>The longest edge a bent panel keeps near a mark, and how often its edges are halved at most.</summary>
        private const float Edge = 0.09f;
        private const int Cuts = 3;

        /// <summary>How far the marks push a point, and how much of the paint is off there. All through the skin alike, so what lies behind a panel goes in with it.</summary>
        public static Vector3 Push(CarMark[] marks, Vector3 p, out float bare)
        {
            Vector3 push = Vector3.Zero;
            bare = 0f;
            foreach (CarMark m in marks)
            {
                float k = Reach(m, p);
                if (k <= 0f) continue;
                k *= k;
                // Metal does not give evenly: it folds.
                float across = p.X * m.Way.Z - p.Z * m.Way.X;
                float give = 0.62f + 0.76f * Noise(across * 6.5f + m.At.X * 17f, p.Y * 6.5f + m.At.Z * 13f, p.X * 1.5f + p.Z * 1.5f);
                push += m.Way * (m.Depth * k * give);
                bare = MathF.Max(bare, k * Math.Clamp(m.Depth * 4f, 0f, 1f));
            }
            return push;
        }

        /// <summary>1 in the middle of a mark, 0 where it ends.</summary>
        private static float Reach(in CarMark m, Vector3 p)
        {
            Vector3 d = p - m.At;
            float deep = Vector3.Dot(d, m.Way);
            if (deep >= Through) return 0f;
            float k = 1f - (d.LengthSquared() - deep * deep) / (m.Radius * m.Radius);
            return deep > Skin ? k * (1f - (deep - Skin) / (Through - Skin)) : k;
        }

        /// <summary>
        /// A copy of a part with the marks pushed in, or null when none reaches it. <paramref name="offset"/> is added to its points
        /// to bring them into the vehicle's frame.
        /// </summary>
        public static CarBlock Bend(CarBlock whole, Vector3 offset, CarMark[] marks)
        {
            Vector3 low = whole.Low + offset, high = whole.High + offset;
            bool near = false;
            foreach (CarMark m in marks) near |= Vector3.DistanceSquared(Vector3.Clamp(m.At, low, high), m.At) < m.Radius * m.Radius;
            if (!near) return null;
            var corners = new List<CarCorner>(whole.Corners);
            var solid = new List<int>(whole.Solid + 512);
            var glass = new List<int>(whole.Indices.Length - whole.Solid + 64);
            for (int i = 0; i < whole.Indices.Length; i++) (i < whole.Solid ? solid : glass).Add(whole.Indices[i]);
            for (int cut = 0; cut < Cuts; cut++)
            {
                bool more = Refine(corners, ref solid, offset, marks);
                more |= Refine(corners, ref glass, offset, marks);
                if (!more) break;
            }
            bool any = false;
            for (int i = 0; i < corners.Count; i++)
            {
                CarCorner c = corners[i];
                Vector3 p = c.P + offset, push = Push(marks, p, out float bare);
                if (push.LengthSquared() < 1e-7f) continue;
                any = true;
                // The light turns with the metal: two short steps along the sheet are carried along and span the new one.
                Vector3 n = Vector3.Normalize(c.N), u = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)), w = Vector3.Cross(n, u);
                const float step = 0.02f;
                Vector3 a = u * step + Push(marks, p + u * step, out _) - push, b = w * step + Push(marks, p + w * step, out _) - push, turned = Vector3.Cross(a, b);
                turned = turned.LengthSquared() < 1e-14f ? n : Vector3.Normalize(Vector3.Dot(turned, n) < 0f ? -turned : turned);
                c.P += push;
                c.Nx = CarBlock.Signed(turned.X);
                c.Ny = CarBlock.Signed(turned.Y);
                c.Nz = CarBlock.Signed(turned.Z);
                c.Bare = (byte)MathF.Max(c.Bare, MathF.Round(bare * 255f));
                corners[i] = c;
            }
            if (!any) return null;
            var bent = new CarBlock { Name = whole.Name + " dented", Corners = corners.ToArray(), Solid = solid.Count, Indices = new int[solid.Count + glass.Count] };
            solid.CopyTo(bent.Indices, 0);
            glass.CopyTo(bent.Indices, bent.Solid);
            bent.Measure();
            return bent;
        }

        /// <summary>
        /// Halves the long edges near the marks. Whether an edge is halved depends on its two ends alone, so the faces on both sides
        /// of it agree and no gap opens. False when there was nothing to halve.
        /// </summary>
        private static bool Refine(List<CarCorner> at, ref List<int> faces, Vector3 offset, CarMark[] marks)
        {
            var halves = new Dictionary<long, int>();
            int Half(int a, int b)
            {
                Vector3 p = at[a].P + offset, q = at[b].P + offset;
                if ((p - q).LengthSquared() <= Edge * Edge) return -1;
                long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                if (halves.TryGetValue(key, out int half)) return half;
                half = -1;
                foreach (CarMark m in marks)
                {
                    // The nearest point of the edge to the line the mark was pushed along.
                    Vector3 along = q - p, to = m.At - p;
                    along -= m.Way * Vector3.Dot(along, m.Way);
                    to -= m.Way * Vector3.Dot(to, m.Way);
                    float t = along.LengthSquared() > 1e-8f ? Math.Clamp(Vector3.Dot(to, along) / along.LengthSquared(), 0f, 1f) : 0.5f;
                    if (Reach(m, Vector3.Lerp(p, q, t)) <= 0f) continue;
                    half = at.Count;
                    at.Add(Between(at[a], at[b]));
                    break;
                }
                return halves[key] = half;
            }
            var next = new List<int>(faces.Count + 1024);
            void Face(int a, int b, int c)
            {
                next.Add(a);
                next.Add(b);
                next.Add(c);
            }
            bool cut = false;
            for (int i = 0; i < faces.Count; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Half(a, b), bc = Half(b, c), ca = Half(c, a);
                int count = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                cut |= count > 0;
                if (count == 0) Face(a, b, c);
                else if (count == 3)
                {
                    Face(a, ab, ca);
                    Face(ab, b, bc);
                    Face(ca, bc, c);
                    Face(ab, bc, ca);
                }
                else
                {
                    // Turned so that the first edge is halved, and with two of them the third is not.
                    while (ab < 0 || (count == 2 && ca >= 0))
                    {
                        (a, b, c) = (b, c, a);
                        (ab, bc, ca) = (bc, ca, ab);
                    }
                    if (count == 1)
                    {
                        Face(a, ab, c);
                        Face(ab, b, c);
                    }
                    else
                    {
                        Face(ab, b, bc);
                        Face(a, ab, bc);
                        Face(a, bc, c);
                    }
                }
            }
            faces = next;
            return cut;
        }

        private static CarCorner Between(CarCorner a, CarCorner b)
        {
            Vector3 n = Vector3.Normalize(a.N + b.N);
            CarCorner c = a;
            c.P = (a.P + b.P) * 0.5f;
            c.Nx = CarBlock.Signed(n.X);
            c.Ny = CarBlock.Signed(n.Y);
            c.Nz = CarBlock.Signed(n.Z);
            c.Rust = (short)((a.Rust + b.Rust) / 2);
            c.R = (byte)((a.R + b.R) / 2);
            c.G = (byte)((a.G + b.G) / 2);
            c.B = (byte)((a.B + b.B) / 2);
            c.Open = (byte)((a.Open + b.Open) / 2);
            c.Figure = (byte)((a.Figure + b.Figure) / 2);
            c.Bare = (byte)((a.Bare + b.Bare) / 2);
            return c;
        }

        /// <summary>Smooth noise between 0 and 1.</summary>
        internal static float Noise(float x, float y, float z)
        {
            int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y), iz = (int)MathF.Floor(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            float At(int a, int b, int c) => Hash(ix + a, iy + b, iz + c);
            float Mix(float a, float b, float t) => a + (b - a) * t;
            return Mix(Mix(Mix(At(0, 0, 0), At(1, 0, 0), fx), Mix(At(0, 1, 0), At(1, 1, 0), fx), fy), Mix(Mix(At(0, 0, 1), At(1, 0, 1), fx), Mix(At(0, 1, 1), At(1, 1, 1), fx), fy), fz);
        }

        internal static float Hash(int x, int y, int z)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
            h = (h ^ h >> 13) * 1274126177u;
            return ((h ^ h >> 16) & 0xffffff) / 16777216f;
        }
    }
}
