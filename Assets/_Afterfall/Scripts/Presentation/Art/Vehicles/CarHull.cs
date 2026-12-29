using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>The run of a body round its plan, from the middle of the front to the middle of the back, on the left side.</summary>
    internal sealed class CarLoop
    {
        /// <summary>Where the front and the back lie in the middle and at the sides, and half the width at the front, the middle and the back.</summary>
        public float Front, FrontSide, Back, BackSide, HalfFront, HalfMiddle, HalfBack;

        /// <summary>How round the corners are.</summary>
        public float RoundFront, RoundBack;

        /// <summary>A half width along z instead of the three figures.</summary>
        public CarCurve Half;

        public float HalfAt(float z)
        {
            if (Half != null) return Half.At(z);
            float middle = (FrontSide + BackSide) * 0.5f, t = Math.Clamp((z - middle) / MathF.Max(0.01f, (FrontSide - BackSide) * 0.5f), -1.2f, 1.2f);
            return HalfMiddle + ((t > 0f ? HalfFront : HalfBack) - HalfMiddle) * t * t;
        }

        /// <summary>
        /// Points of the five stretches (front, corner, side, corner, back), and for each how far round it lies: 0 to 1 along the
        /// front, 1 to 2 round the corner, and so on to 5 in the middle of the back.
        /// </summary>
        public Vector2[] Points(int front, int corner, int side, int back, out float[] at)
        {
            var points = new List<Vector2>();
            var on = new List<float>();
            float hf = HalfAt(FrontSide), hb = HalfAt(BackSide);
            Vector2 F(float u) => new Vector2(-u * hf, Front + (FrontSide - Front) * u * u);
            Vector2 B(float u) => new Vector2(-u * hb, Back + (BackSide - Back) * u * u);
            Vector2 S(float t)
            {
                float z = FrontSide + (BackSide - FrontSide) * t;
                return new Vector2(-HalfAt(z), z);
            }
            float length = FrontSide - BackSide, uf = 1f - RoundFront / hf, ub = 1f - RoundBack / hb, sf = RoundFront / length, sb = 1f - RoundBack / length;
            for (int i = 0; i < front; i++)
            {
                points.Add(F(uf * i / front));
                on.Add(i / (float)front);
            }
            Corner(points, on, F(uf), F(1f), S(sf), corner, 1f);
            for (int i = 0; i < side; i++)
            {
                points.Add(S(sf + (sb - sf) * i / side));
                on.Add(2f + i / (float)side);
            }
            Corner(points, on, S(sb), B(1f), B(ub), corner, 3f);
            for (int i = 0; i <= back; i++)
            {
                points.Add(B(ub * (1f - i / (float)back)));
                on.Add(4f + i / (float)back);
            }
            at = on.ToArray();
            return points.ToArray();
        }

        private static void Corner(List<Vector2> points, List<float> on, Vector2 a, Vector2 c, Vector2 b, int steps, float first)
        {
            for (int k = 0; k < steps; k++)
            {
                float t = k / (float)steps, w = 0.75f, u0 = (1f - t) * (1f - t), u1 = 2f * t * (1f - t) * w, u2 = t * t;
                points.Add((a * u0 + c * u1 + b * u2) / (u0 + u1 + u2));
                on.Add(first + t);
            }
        }

        /// <summary>The way out of the plan at each point.</summary>
        public static Vector2[] Outs(Vector2[] p)
        {
            var n = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++)
            {
                // The other side mirrors this one, so the ends look straight ahead and back.
                Vector2 a = i > 0 ? p[i - 1] : new Vector2(-p[1].X, p[1].Y), b = i + 1 < p.Length ? p[i + 1] : new Vector2(-p[i - 1].X, p[i - 1].Y), d = b - a;
                n[i] = Vector2.Normalize(new Vector2(d.Y, -d.X));
                if (Vector2.Dot(n[i], p[i] - new Vector2(0f, (p[0].Y + p[p.Length - 1].Y) * 0.5f)) < 0f && i > 0 && i + 1 < p.Length) n[i] = -n[i];
            }
            n[0] = Vector2.UnitY;
            n[p.Length - 1] = -Vector2.UnitY;
            return n;
        }
    }

    /// <summary>A closed wall round a plan with a crowned lid on it: the lower body of a car, its cabin, or a box.</summary>
    internal sealed class CarShell
    {
        /// <summary>The plan at the foot, and at the top if that is another one.</summary>
        public CarLoop Foot, Top;

        /// <summary>The height of the foot by the place of the foot (x, z).</summary>
        public Func<float, float, float> FootAt;

        /// <summary>The height of the lid.</summary>
        public Func<float, float, float> LidAt;

        /// <summary>How far the wall stands in from the plan at a height, at the sides, in front and at the back.</summary>
        public CarCurve SideIn = 0f, FrontIn = 0f, BackIn = 0f;

        /// <summary>How far the wall swells between foot and top.</summary>
        public float SideOut, FrontOut, BackOut;

        /// <summary>How round the edge between wall and lid is.</summary>
        public float SideEdge = 0.05f, FrontEdge = 0.04f, BackEdge = 0.04f;

        /// <summary>Steps of the net: along the front, a corner, the side and the back, up the wall, round the edge, and half across the lid.</summary>
        public int Front = 8, Corner = 6, Side = 40, Back = 8, Rows = 12, Edge = 3, Across = 8;

        public bool Lid = true;

        /// <summary>Heights at which the wall has a crease, on which a row of the net must lie.</summary>
        public float[] Creases = Array.Empty<float>();

        /// <summary>The same shell drawn with fewer steps; its measures stay. Too few rows cannot follow its creases, unless it is told to keep them.</summary>
        public CarShell Coarser(float share, bool creased = false)
        {
            var s = (CarShell)MemberwiseClone();
            int Less(int n, int least) => Math.Max(least, (int)MathF.Round(n * share));
            s.Front = Less(Front, 3);
            s.Corner = Less(Corner, 2);
            s.Side = Less(Side, 5);
            s.Back = Less(Back, 3);
            s.Rows = Less(Rows, 3);
            s.Edge = Less(Edge, 1);
            s.Across = Less(Across, 3);
            if (creased && Creases.Length > 0) s.Rows = Math.Max(s.Rows, 6);
            if (s.Rows < 6) s.Creases = Array.Empty<float>();
            return s;
        }

        /// <summary>Whether the sheet is measured in metres along the plan instead of in its five stretches.</summary>
        public bool Metres;

        /// <summary>Metres from the middle of the front round to the middle of the back.</summary>
        public float Length;

        /// <summary>
        /// The left half as a smoothed sheet. On it, x runs from 0 in the middle of the front to -5 in the middle of the back (or in
        /// metres), and y from 0 at the foot to 1 at the edge, to 2 where the lid begins, and is 3 on the lid.
        /// </summary>
        public CarSheet Left()
        {
            CarLoop top = Top ?? Foot;
            Vector2[] foot = Foot.Points(Front, Corner, Side, Back, out float[] on), head = top.Points(Front, Corner, Side, Back, out _);
            Vector2[] outs = CarLoop.Outs(foot);
            int n = foot.Length;
            if (Metres)
                for (int i = 0; i < n; i++) on[i] = i == 0 ? 0f : on[i - 1] + Vector2.Distance(foot[i], foot[i - 1]);
            Length = on[n - 1];
            var corners = new Vector3[n];
            var wall = new Vector3[Rows + 1 + Edge, n];
            // Which row follows which crease is settled once, halfway along the side.
            var row = new int[Creases.Length];
            int mid = Front + Corner + Side / 2;
            float midLow = FootAt(foot[mid].X, foot[mid].Y), midHigh = LidAt(head[mid].X, head[mid].Y);
            for (int c = 0; c < row.Length; c++) row[c] = Math.Clamp((int)MathF.Round((Creases[c] - midLow) / (midHigh - midLow) * Rows / 0.94f), c > 0 ? row[c - 1] + 1 : 1, Rows - row.Length + c);
            for (int i = 0; i < n; i++)
            {
                Vector2 o = outs[i];
                float edge = Blend(o, SideEdge, FrontEdge, BackEdge), swell = Blend(o, SideOut, FrontOut, BackOut);
                float low = FootAt(foot[i].X, foot[i].Y);
                Vector2 h = head[i];
                float y = LidAt(h.X, h.Y);
                for (int k = 0; k < 3; k++)
                {
                    h = head[i] - o * In(o, y);
                    y = LidAt(h.X, h.Y);
                }
                corners[i] = new Vector3(h.X, y, h.Y);
                Vector3 On(float t)
                {
                    float up = low + (y - low) * t;
                    Vector2 p = Vector2.Lerp(foot[i], head[i], t) + o * (swell * 4f * t * (1f - t) - In(o, up));
                    return new Vector3(p.X, up, p.Y);
                }
                Vector3 last = On(0.9f);
                float length = (corners[i] - last).Length() * 10f, full = MathF.Max(0.5f, 1f - edge / length);
                int from = 0;
                float t0 = 0f;
                for (int c = 0; c <= row.Length; c++)
                {
                    int to = c < row.Length ? row[c] : Rows;
                    float t1 = c < row.Length ? MathF.Min(full * (0.99f - 0.02f * (row.Length - c)), MathF.Max((Creases[c] - low) / (y - low), t0 + 0.01f)) : full;
                    if (to <= from) continue;
                    for (int r = from; r <= to; r++) wall[r, i] = On(t0 + (t1 - t0) * (r - from) / (to - from));
                    from = to;
                    t0 = t1;
                }
                // Inwards from the edge the lid takes over.
                Vector2 q = h - o * edge;
                if (q.X > 0f || (i == 0 || i == n - 1)) q.X = 0f;
                var end = new Vector3(q.X, LidAt(q.X, q.Y), q.Y);
                for (int k = 1; k <= Edge; k++)
                {
                    float t = k / (float)Edge, w = 0.8f, u0 = (1f - t) * (1f - t), u1 = 2f * t * (1f - t) * w, u2 = t * t;
                    wall[Rows + k, i] = (wall[Rows, i] * u0 + corners[i] * u1 + end * u2) / (u0 + u1 + u2);
                }
            }
            CarSheet s = CarSheet.Grid(n, Rows + 1 + Edge, (u, v) => wall[v, u], (u, v) => new Vector2(-on[u], v <= Rows ? v / (float)Rows : 1f + (v - Rows) / (float)Edge));
            if (Lid)
                s.Append(CarSheet.Grid(Across + 1, n, (u, v) =>
                {
                    Vector3 e = wall[Rows + Edge, n - 1 - v];
                    if (u == 0) return e;
                    float x = e.X * (1f - u / (float)Across);
                    return new Vector3(x, LidAt(x, e.Z), e.Z);
                }, (u, v) => new Vector2(-on[n - 1 - v], 3f)));
            // Light runs on over the middle: smooth both halves, keep one.
            CarSheet whole = s.Copy();
            whole.Append(s.Mirrored());
            whole.Smooth(38f);
            var left = new CarSheet();
            left.Vertices.AddRange(whole.Vertices);
            for (int t = 0; t < whole.Triangles.Count; t += 3)
            {
                float x = whole.Vertices[whole.Triangles[t]].P.X + whole.Vertices[whole.Triangles[t + 1]].P.X + whole.Vertices[whole.Triangles[t + 2]].P.X;
                if (x < 0f) left.Face(whole.Triangles[t], whole.Triangles[t + 1], whole.Triangles[t + 2]);
            }
            return left.Tidy();
        }

        public float In(Vector2 o, float y) => Blend(o, SideIn.At(y), FrontIn.At(y), BackIn.At(y));

        private static float Blend(Vector2 o, float side, float front, float back)
        {
            float f = o.Y > 0f ? o.Y * o.Y : 0f, b = o.Y < 0f ? o.Y * o.Y : 0f;
            return side * (1f - f - b) + front * f + back * b;
        }

        /// <summary>The plan of the wall at a height, as an outline seen from above (x, z), drawn in by a distance.</summary>
        public Vector2[] Plan(float t, float by)
        {
            CarLoop top = Top ?? Foot;
            Vector2[] foot = Foot.Points(Front, Corner, Side, Back, out _), head = top.Points(Front, Corner, Side, Back, out _), outs = CarLoop.Outs(foot);
            var o = new List<Vector2>();
            for (int i = 0; i < foot.Length; i++) o.Add(Vector2.Lerp(foot[i], head[i], t) - outs[i] * by);
            for (int i = foot.Length - 2; i > 0; i--) o.Add(new Vector2(-o[i].X, o[i].Y));
            return o.ToArray();
        }
    }
}
