using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>The plain pieces of a vehicle: boxes with soft edges, tubes, turned parts, plates, letters, and the outlines panels are cut by.</summary>
    internal static class CarWork
    {
        private const float Deg = MathF.PI / 180f;

        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        public static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>A turn about x, then y, then z, and a place: how a loose piece is set.</summary>
        public static Matrix4x4 Set(Vector3 at, float pitch = 0f, float yaw = 0f, float roll = 0f) =>
            Matrix4x4.CreateRotationZ(roll * Deg) * Matrix4x4.CreateRotationX(pitch * Deg) * Matrix4x4.CreateRotationY(yaw * Deg) * Matrix4x4.CreateTranslation(at);

        /// <summary>A box whose edges are cut softly, so that they catch the light.</summary>
        public static CarSheet Box(Vector3 middle, Vector3 size, float soft, Matrix4x4? pose = null)
        {
            var s = new CarSheet();
            Vector3 h = size * 0.5f;
            soft = MathF.Min(soft, MathF.Min(h.X, MathF.Min(h.Y, h.Z)) * 0.98f);
            // Corner k (bits x, y, z) as it lies on the face across each axis.
            var at = new int[8, 3];
            for (int k = 0; k < 8; k++)
                for (int axis = 0; axis < 3; axis++)
                {
                    var sign = new Vector3((k & 1) != 0 ? 1f : -1f, (k & 2) != 0 ? 1f : -1f, (k & 4) != 0 ? 1f : -1f);
                    Vector3 p = sign * (h - new Vector3(soft)), n = axis == 0 ? new Vector3(sign.X, 0f, 0f) : axis == 1 ? new Vector3(0f, sign.Y, 0f) : new Vector3(0f, 0f, sign.Z);
                    p += n * soft;
                    at[k, axis] = s.Add(p + middle, n);
                }
            for (int axis = 0; axis < 3; axis++)
                for (int side = 0; side < 2; side++)
                {
                    int u = 1 << (axis + 1) % 3, v = 1 << (axis + 2) % 3, b = side << axis;
                    Outward(s, middle, at[b, axis], at[b | u, axis], at[b | u | v, axis], at[b | v, axis]);
                }
            if (soft > 0f)
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    for (int c = 0; c < 4; c++)
                    {
                        int k = ((c & 1) << u) | ((c >> 1) << v), l = k | (1 << axis);
                        Outward(s, middle, at[k, u], at[l, u], at[l, v], at[k, v]);
                    }
                }
                for (int k = 0; k < 8; k++) Outward(s, middle, at[k, 0], at[k, 1], at[k, 2], -1);
            }
            return pose.HasValue ? s.Moved(pose.Value) : s;
        }

        private static void Outward(CarSheet s, Vector3 middle, int a, int b, int c, int d)
        {
            Vector3 pa = s.Vertices[a].P, pb = s.Vertices[b].P, pc = s.Vertices[c].P;
            bool right = Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), pa + pb + pc - middle * 3f) > 0f;
            if (right) s.Face(a, b, c);
            else s.Face(a, c, b);
            if (d < 0) return;
            if (right) s.Face(a, c, d);
            else s.Face(a, d, c);
        }

        /// <summary>A box that narrows towards its top; for seats, engine parts and lamps. The pose moves it together with its foot.</summary>
        public static CarSheet Taper(Vector3 foot, Vector2 bottom, Vector2 top, float height, float soft, Vector3 lean = default, Matrix4x4? pose = null)
        {
            CarSheet s = Cushion(bottom, top, height, soft, 0f);
            s.Each(v =>
            {
                float t = v.P.Y / height;
                v.P += lean * t;
                return v;
            });
            s.Smooth(50f);
            return s.Moved(Matrix4x4.CreateTranslation(foot) * (pose ?? Matrix4x4.Identity));
        }

        /// <summary>
        /// An upholstered or moulded body: a rounded footprint that rises to another one, its edges rolled over with the given
        /// radius and its top swelling a little.
        /// </summary>
        public static CarSheet Cushion(Vector2 bottom, Vector2 top, float height, float soft, float swell, int around = 4, int up = 2)
        {
            int side = around * 4;
            var rows = new List<(float Y, float In)> { (0f, soft) };
            for (int i = 1; i <= up; i++) rows.Add((soft * (1f - MathF.Cos(i * 90f / up * Deg)), soft * (1f - MathF.Sin(i * 90f / up * Deg))));
            for (int i = 0; i <= up; i++) rows.Add((height - soft * (1f - MathF.Sin(i * 90f / up * Deg)), soft * (1f - MathF.Cos(i * 90f / up * Deg))));
            Vector3 At(int u, int v)
            {
                bool cap = v == 0 || v == rows.Count + 1;
                (float y, float inside) = rows[Math.Clamp(v - 1, 0, rows.Count - 1)];
                float t = y / height;
                Vector2 half = Vector2.Lerp(bottom, top, t) * 0.5f - new Vector2(inside);
                half = Vector2.Max(half, new Vector2(0.001f));
                float r = MathF.Min(MathF.Min(half.X, half.Y) * 0.98f, soft * 1.4f);
                if (cap) return new Vector3(0f, y + (v > 0 ? swell : 0f), 0f);
                int quarter = u / around % 4, k = u % around;
                float a = (quarter + k / (float)(around - 1)) * 90f * Deg;
                float cx = quarter == 0 || quarter == 3 ? 1f : -1f, cz = quarter < 2 ? 1f : -1f;
                return new Vector3(cx * (half.X - r) + MathF.Cos(a) * r, y, cz * (half.Y - r) + MathF.Sin(a) * r);
            }
            return CarSheet.Grid(side + 1, rows.Count + 2, (u, v) => At(u % side, v), null, false).Smooth(50f);
        }

        /// <summary>A round bar or hose along a path.</summary>
        public static CarSheet Tube(IReadOnlyList<Vector3> path, float radius, int sides = 8, bool caps = true, Func<float, float> swell = null)
        {
            var s = new CarSheet();
            int n = path.Count;
            Vector3 along = Vector3.Normalize(path[1] - path[0]);
            Vector3 u = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
            for (int i = 0; i < n; i++)
            {
                Vector3 t = Vector3.Normalize(path[Math.Min(n - 1, i + 1)] - path[Math.Max(0, i - 1)]);
                u = Vector3.Normalize(u - t * Vector3.Dot(u, t));
                Vector3 v = Vector3.Cross(t, u);
                float r = radius * (swell != null ? swell(i / (float)(n - 1)) : 1f);
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * 2f * MathF.PI / sides;
                    Vector3 d = u * MathF.Cos(a) + v * MathF.Sin(a);
                    s.Add(path[i] + d * r, d, new Vector2(k, i));
                }
            }
            for (int i = 0; i + 1 < n; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * (sides + 1) + k, b = a + sides + 1;
                    s.Face(a, a + 1, b + 1);
                    s.Face(a, b + 1, b);
                }
            if (!caps) return s;
            for (int end = 0; end < 2; end++)
            {
                int row = end == 0 ? 0 : n - 1;
                Vector3 d = Vector3.Normalize(end == 0 ? path[0] - path[1] : path[n - 1] - path[n - 2]);
                int c = s.Add(path[row], d);
                int first = s.Vertices.Count;
                for (int k = 0; k <= sides; k++) s.Add(s.Vertices[row * (sides + 1) + k].P, d);
                for (int k = 0; k < sides; k++)
                    if (end == 0) s.Face(c, first + k + 1, first + k);
                    else s.Face(c, first + k, first + k + 1);
            }
            return s;
        }

        public static CarSheet Rod(Vector3 a, Vector3 b, float radius, int sides = 8, bool caps = true) => Tube(new[] { a, b }, radius, sides, caps);

        /// <summary>A path through points with its corners rounded.</summary>
        public static List<Vector3> Bent(float radius, int steps, params Vector3[] points)
        {
            var path = new List<Vector3> { points[0] };
            for (int i = 1; i + 1 < points.Length; i++)
            {
                Vector3 a = points[i - 1] - points[i], b = points[i + 1] - points[i];
                float r = MathF.Min(radius, MathF.Min(a.Length(), b.Length()) * 0.49f);
                Vector3 p = points[i] + Vector3.Normalize(a) * r, q = points[i] + Vector3.Normalize(b) * r;
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    path.Add(Vector3.Lerp(Vector3.Lerp(p, points[i], t), Vector3.Lerp(points[i], q, t), t));
                }
            }
            path.Add(points[points.Length - 1]);
            return path;
        }

        /// <summary>
        /// A part turned on a lathe about the x axis: the profile gives distance from the axis and place along it. Seen from +x
        /// the profile runs from the middle outwards and then back.
        /// </summary>
        public static CarSheet Lathe(Vector2[] profile, int sides, float crease = 35f)
        {
            int n = profile.Length;
            CarSheet s = CarSheet.Grid(sides + 1, n, (u, v) =>
            {
                float a = (u % sides) * 2f * MathF.PI / sides;
                return new Vector3(profile[v].Y, MathF.Cos(a) * profile[v].X, MathF.Sin(a) * profile[v].X);
            }, (u, v) => new Vector2(u / (float)sides, v));
            return s.Smooth(crease);
        }

        /// <summary>A flat shape with some thickness; the outline lies in x and y (either way round) and its face looks along -z.</summary>
        public static CarSheet Plate(Vector2[] outline, float depth, bool back = false)
        {
            var s = new CarSheet();
            Vector2[] o = Wound(outline);
            int n = o.Length;
            List<int> ears = Ears(o);
            for (int i = 0; i < n; i++) s.Add(new Vector3(o[i], 0f), -Vector3.UnitZ, o[i]);
            for (int i = 0; i < ears.Count; i += 3) s.Face(ears[i], ears[i + 1], ears[i + 2]);
            for (int i = 0; i < n && depth > 0f; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % n], d = Vector2.Normalize(b - a);
                var m = new Vector3(-d.Y, d.X, 0f);
                int k = s.Add(new Vector3(a, 0f), m, a);
                s.Add(new Vector3(b, 0f), m, b);
                s.Add(new Vector3(b, depth), m, b);
                s.Add(new Vector3(a, depth), m, a);
                s.Face(k, k + 2, k + 1);
                s.Face(k, k + 3, k + 2);
            }
            if (back)
            {
                int first = s.Vertices.Count;
                for (int i = 0; i < n; i++) s.Add(new Vector3(o[i], depth), Vector3.UnitZ, o[i]);
                for (int i = 0; i < ears.Count; i += 3) s.Face(first + ears[i], first + ears[i + 2], first + ears[i + 1]);
            }
            return s;
        }

        /// <summary>The outline clockwise, as a face that looks along -z has its corners.</summary>
        private static Vector2[] Wound(Vector2[] o)
        {
            float area = 0f;
            for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) area += o[j].X * o[i].Y - o[i].X * o[j].Y;
            var r = (Vector2[])o.Clone();
            if (area > 0f) Array.Reverse(r);
            return r;
        }

        private static List<int> Ears(Vector2[] o)
        {
            var left = new List<int>();
            for (int i = 0; i < o.Length; i++) left.Add(i);
            var t = new List<int>();
            int guard = o.Length * o.Length;
            while (left.Count > 3 && guard-- > 0)
            {
                bool cut = false;
                for (int i = 0; i < left.Count && !cut; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    float turn = Cross(o[b] - o[a], o[c] - o[b]);
                    if (turn > -1e-9f)
                    {
                        if (turn < 1e-9f)
                        {
                            left.RemoveAt(i);
                            cut = true;
                        }
                        continue;
                    }
                    bool clear = true;
                    foreach (int k in left)
                    {
                        if (k == a || k == b || k == c) continue;
                        if (Cross(o[b] - o[a], o[k] - o[a]) <= 0f && Cross(o[c] - o[b], o[k] - o[b]) <= 0f && Cross(o[a] - o[c], o[k] - o[c]) <= 0f)
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (!clear) continue;
                    t.Add(a);
                    t.Add(b);
                    t.Add(c);
                    left.RemoveAt(i);
                    cut = true;
                }
                if (!cut) break;
            }
            if (left.Count == 3) t.AddRange(left);
            return t;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        /// <summary>Raised flat letters, their line centred on the origin, facing -z.</summary>
        public static CarSheet Letters(string text, float height, float width = 100f, bool bold = false)
        {
            float h = SignLetters.Fit(text, width, height, bold), at = -SignLetters.Width(text, bold) * 0.5f;
            var s = new CarSheet();
            for (int i = 0; i < text.Length; i++)
            {
                SignLetters.Glyph g = SignLetters.Of(text[i], bold);
                if (g != null)
                {
                    int first = s.Vertices.Count;
                    for (int k = 0; k < g.Points.Length; k += 2) s.Add(new Vector3((at + g.Points[k]) * h, (g.Points[k + 1] - 0.5f) * h, 0f), -Vector3.UnitZ);
                    for (int k = 0; k < g.Triangles.Length; k += 3) s.Face(first + g.Triangles[k], first + g.Triangles[k + 1], first + g.Triangles[k + 2]);
                }
                at += SignLetters.Advance(text, i, bold);
            }
            return s;
        }

        // ---------------------------------------------------------------- outlines

        /// <summary>An outline with its corners rounded: each point carries the radius of its corner in z.</summary>
        public static Vector2[] Round(int steps, params Vector3[] corners)
        {
            var o = new List<Vector2>();
            int n = corners.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 c = new Vector2(corners[i].X, corners[i].Y), a = new Vector2(corners[(i + n - 1) % n].X, corners[(i + n - 1) % n].Y) - c, b = new Vector2(corners[(i + 1) % n].X, corners[(i + 1) % n].Y) - c;
                float r = corners[i].Z, la = a.Length(), lb = b.Length();
                if (r <= 0f)
                {
                    o.Add(c);
                    continue;
                }
                a /= la;
                b /= lb;
                float half = MathF.Acos(Math.Clamp(Vector2.Dot(a, b), -1f, 1f)) * 0.5f;
                float d = MathF.Min(r / MathF.Max(0.05f, MathF.Tan(half)), MathF.Min(la, lb) * 0.48f);
                Vector2 p = c + a * d, q = c + b * d;
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    // Close to a circle for the angles panels have.
                    float w = MathF.Sin(half), u0 = (1f - t) * (1f - t), u1 = 2f * t * (1f - t) * w, u2 = t * t;
                    o.Add((p * u0 + c * u1 + q * u2) / (u0 + u1 + u2));
                }
            }
            return Thin(o);
        }

        private static Vector2[] Thin(List<Vector2> o)
        {
            var r = new List<Vector2>();
            foreach (Vector2 p in o)
                if (r.Count == 0 || (r[r.Count - 1] - p).LengthSquared() > 1e-8f) r.Add(p);
            if (r.Count > 1 && (r[0] - r[r.Count - 1]).LengthSquared() < 1e-8f) r.RemoveAt(r.Count - 1);
            return r.ToArray();
        }

        /// <summary>An outline that is the same on both sides of the middle, from its left half (front to back).</summary>
        public static Vector2[] Both(params Vector2[] left)
        {
            var o = new List<Vector2>(left);
            for (int i = left.Length - 1; i >= 0; i--)
                if (left[i].X < -1e-4f) o.Add(new Vector2(-left[i].X, left[i].Y));
            return o.ToArray();
        }

        /// <summary>A box with rounded corners.</summary>
        public static Vector2[] Pane(float x0, float y0, float x1, float y1, float r, int steps = 4) =>
            Round(steps, new Vector3(x0, y0, r), new Vector3(x0, y1, r), new Vector3(x1, y1, r), new Vector3(x1, y0, r));

        public static Vector2[] Disc(Vector2 middle, float rx, float ry, int sides = 24)
        {
            var o = new Vector2[sides];
            for (int i = 0; i < sides; i++) o[i] = middle + new Vector2(MathF.Cos(i * 2f * MathF.PI / sides) * rx, MathF.Sin(i * 2f * MathF.PI / sides) * ry);
            return o;
        }

        /// <summary>The outline drawn in (or, with less than nothing, out) by a distance.</summary>
        public static Vector2[] Shrunk(Vector2[] region, float by)
        {
            Vector2[] o = Wound(region);
            int n = o.Length;
            var r = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Vector2.Normalize(o[i] - o[(i + n - 1) % n]), b = Vector2.Normalize(o[(i + 1) % n] - o[i]);
                Vector2 na = new Vector2(a.Y, -a.X), nb = new Vector2(b.Y, -b.X), m = na + nb;
                m = m.LengthSquared() > 1e-6f ? Vector2.Normalize(m) : na;
                r[i] = o[i] + m * (by / MathF.Max(0.35f, Vector2.Dot(m, na)));
            }
            return r;
        }
    }
}
