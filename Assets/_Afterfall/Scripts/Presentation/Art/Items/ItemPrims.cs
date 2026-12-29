using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Primitive solids for item models, each placed by a transform: boxes, rounded blobs (superellipsoids),
    /// lathed profiles, extruded outlines, tori and tubes along paths. Sizes are in metres; colours are sRGB
    /// (<see cref="ItemMesh"/>). Lathes and blobs stand on the Y axis; extrusions lie in the XY plane, thick in Z.
    /// </summary>
    public static class Prim
    {
        /// <summary>An axis-aligned box centred on the origin, flat shaded.</summary>
        public static void Box(ItemMesh m, Xf xf, float sx, float sy, float sz, Rgba c)
        {
            float x = sx * 0.5f, y = sy * 0.5f, z = sz * 0.5f;
            Face(m, xf, new P3(x, 0, 0) * 1f, new P3(1, 0, 0), new P3(x, -y, -z), new P3(x, y, -z), new P3(x, y, z), new P3(x, -y, z), c);
            Face(m, xf, P3.Zero, new P3(-1, 0, 0), new P3(-x, -y, z), new P3(-x, y, z), new P3(-x, y, -z), new P3(-x, -y, -z), c);
            Face(m, xf, P3.Zero, new P3(0, 1, 0), new P3(-x, y, -z), new P3(-x, y, z), new P3(x, y, z), new P3(x, y, -z), c);
            Face(m, xf, P3.Zero, new P3(0, -1, 0), new P3(-x, -y, z), new P3(-x, -y, -z), new P3(x, -y, -z), new P3(x, -y, z), c);
            Face(m, xf, P3.Zero, new P3(0, 0, 1), new P3(-x, -y, z), new P3(x, -y, z), new P3(x, y, z), new P3(-x, y, z), c);
            Face(m, xf, P3.Zero, new P3(0, 0, -1), new P3(x, -y, -z), new P3(-x, -y, -z), new P3(-x, y, -z), new P3(x, y, -z), c);
        }

        /// <summary>A box whose six faces each get their own colour (+X, −X, +Y, −Y, +Z, −Z): packaging with a label front.</summary>
        public static void Box6(ItemMesh m, Xf xf, float sx, float sy, float sz, Rgba px, Rgba nx, Rgba py, Rgba ny, Rgba pz, Rgba nz)
        {
            float x = sx * 0.5f, y = sy * 0.5f, z = sz * 0.5f;
            Face(m, xf, P3.Zero, new P3(1, 0, 0), new P3(x, -y, -z), new P3(x, y, -z), new P3(x, y, z), new P3(x, -y, z), px);
            Face(m, xf, P3.Zero, new P3(-1, 0, 0), new P3(-x, -y, z), new P3(-x, y, z), new P3(-x, y, -z), new P3(-x, -y, -z), nx);
            Face(m, xf, P3.Zero, new P3(0, 1, 0), new P3(-x, y, -z), new P3(-x, y, z), new P3(x, y, z), new P3(x, y, -z), py);
            Face(m, xf, P3.Zero, new P3(0, -1, 0), new P3(-x, -y, z), new P3(-x, -y, -z), new P3(x, -y, -z), new P3(x, -y, z), ny);
            Face(m, xf, P3.Zero, new P3(0, 0, 1), new P3(-x, -y, z), new P3(x, -y, z), new P3(x, y, z), new P3(-x, y, z), pz);
            Face(m, xf, P3.Zero, new P3(0, 0, -1), new P3(x, -y, -z), new P3(-x, -y, -z), new P3(-x, y, -z), new P3(x, y, -z), nz);
        }

        private static void Face(ItemMesh m, Xf xf, P3 unused, P3 n, P3 a, P3 b, P3 c, P3 d, Rgba col)
        {
            P3 wn = xf.Normal(n);
            int ia = m.Vertex(xf.Point(a), wn, col), ib = m.Vertex(xf.Point(b), wn, col), ic = m.Vertex(xf.Point(c), wn, col), id = m.Vertex(xf.Point(d), wn, col);
            m.Quad(ia, ib, ic, id);
        }

        /// <summary>A flat quad (a label, a decal) facing <paramref name="n"/>, given its four corners.</summary>
        public static void Quad(ItemMesh m, Xf xf, P3 a, P3 b, P3 c, P3 d, P3 n, Rgba col) => Face(m, xf, P3.Zero, n, a, b, c, d, col);

        /// <summary>
        /// A superellipsoid centred on the origin: <paramref name="squareV"/> and <paramref name="squareU"/> run
        /// from 1 (round, a sphere when the radii match) towards 0.1 (boxy), so it gives spheres, eggs, pillows,
        /// rounded boxes and lozenges. <paramref name="paint"/> colours each vertex from its unit-shape position.
        /// </summary>
        public static void Blob(ItemMesh m, Xf xf, float rx, float ry, float rz, float squareV, float squareU, int segs, Rgba c,
            Func<P3, Rgba> paint = null)
        {
            int nu = Math.Max(6, segs), nv = Math.Max(4, segs / 2);
            int start = m.VertexCount;
            for (int j = 0; j <= nv; j++)
            {
                float v = -MathF.PI / 2f + MathF.PI * j / nv;
                for (int i = 0; i <= nu; i++)
                {
                    float u = -MathF.PI + 2f * MathF.PI * i / nu;
                    float cv = SPow(MathF.Cos(v), squareV), sv = SPow(MathF.Sin(v), squareV);
                    float cu = SPow(MathF.Cos(u), squareU), su = SPow(MathF.Sin(u), squareU);
                    var unit = new P3(cv * cu, sv, cv * su);
                    var p = new P3(rx * unit.X, ry * unit.Y, rz * unit.Z);
                    float ncv = SPow(MathF.Cos(v), 2f - squareV), nsv = SPow(MathF.Sin(v), 2f - squareV);
                    float ncu = SPow(MathF.Cos(u), 2f - squareU), nsu = SPow(MathF.Sin(u), 2f - squareU);
                    var n = new P3(ncv * ncu / rx, nsv / ry, ncv * nsu / rz).Normalized(new P3(0, j < nv / 2 ? -1f : 1f, 0));
                    if (j == 0) n = new P3(0, -1, 0);
                    if (j == nv) n = new P3(0, 1, 0);
                    m.Vertex(xf.Point(p), xf.Normal(n), paint != null ? paint(unit) : c);
                }
            }
            int row = nu + 1;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = start + j * row + i;
                    if (j > 0) m.Tri(a, a + 1, a + row + 1);
                    if (j < nv - 1) m.Tri(a, a + row + 1, a + row);
                }
        }

        public static void Ellipsoid(ItemMesh m, Xf xf, float rx, float ry, float rz, Rgba c, int segs = 14, Func<P3, Rgba> paint = null) =>
            Blob(m, xf, rx, ry, rz, 1f, 1f, segs, c, paint);

        public static void Sphere(ItemMesh m, Xf xf, float r, Rgba c, int segs = 14) => Blob(m, xf, r, r, r, 1f, 1f, segs, c);

        /// <summary>A box with rounded edges and corners (<paramref name="round"/> 0..1 of the smallest half size).</summary>
        public static void RoundBox(ItemMesh m, Xf xf, float sx, float sy, float sz, float round, Rgba c, int segs = 16, Func<P3, Rgba> paint = null)
        {
            float e = Squareness(round);
            Blob(m, xf, sx * 0.5f, sy * 0.5f, sz * 0.5f, e, e, segs, c, paint);
        }

        /// <summary>
        /// A cord sewn all the way round a <see cref="RoundBox"/> of the same measures, along ring <paramref name="ring"/> of its
        /// segments / 2 from the bottom to the top: half of it lies in the cloth, at the rounded corners too.
        /// </summary>
        public static void Piping(ItemMesh m, Xf xf, float sx, float sy, float sz, float round, int ring, float r, Rgba c, int segs = 16)
        {
            float e = Squareness(round), v = -MathF.PI / 2f + MathF.PI * ring / (segs / 2), wide = SPow(MathF.Cos(v), e), y = sy * 0.5f * SPow(MathF.Sin(v), e);
            var path = new P3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float u = -MathF.PI + 2f * MathF.PI * (i % segs) / segs;
                path[i] = new P3(sx * 0.5f * wide * SPow(MathF.Cos(u), e), y, sz * 0.5f * wide * SPow(MathF.Sin(u), e));
            }
            Tube(m, xf, path, new[] { r }, 5, c, false);
        }

        private static float Squareness(float round) => Clamp(0.12f + 0.88f * round, 0.12f, 1f) * 0.45f + 0.05f;

        /// <summary>
        /// A solid of revolution around Y through the profile points (radius, height), from bottom to top.
        /// A repeated point makes a sharp crease. Ends with a non-zero radius are closed by flat caps.
        /// <paramref name="ringColors"/> colours each profile point (labels, bands, lids); null uses <paramref name="c"/>.
        /// </summary>
        public static void Lathe(ItemMesh m, Xf xf, float[] r, float[] y, int segs, Rgba c, Rgba[] ringColors = null,
            bool capBottom = true, bool capTop = true)
        {
            int n = r.Length;
            if (n < 2 || y.Length != n) throw new ArgumentException("lathe profile needs matching radius and height arrays of 2+ points");
            segs = Math.Max(3, segs);
            // A crease (repeated point) splits the profile into runs with their own normals.
            var runStart = new List<int> { 0 };
            for (int i = 1; i < n; i++)
                if (MathF.Abs(r[i] - r[i - 1]) < 1e-6f && MathF.Abs(y[i] - y[i - 1]) < 1e-6f) runStart.Add(i);
            runStart.Add(n);
            for (int k = 0; k + 1 < runStart.Count; k++)
            {
                int s = runStart[k], e = runStart[k + 1];
                if (e - s < 2) continue;
                int first = m.VertexCount;
                for (int i = s; i < e; i++)
                {
                    int a = Math.Max(s, i - 1), b = Math.Min(e - 1, i + 1);
                    float dr = r[b] - r[a], dy = y[b] - y[a];
                    var n2 = new P3(dy, -dr, 0f).Normalized(new P3(1f, 0f, 0f)); // outward in the (radius, height) plane
                    Rgba col = ringColors != null && i < ringColors.Length ? ringColors[i] : c;
                    for (int j = 0; j <= segs; j++)
                    {
                        float ang = 2f * MathF.PI * j / segs, ca = MathF.Cos(ang), sa = MathF.Sin(ang);
                        var p = new P3(r[i] * ca, y[i], r[i] * sa);
                        var nn = new P3(n2.X * ca, n2.Y, n2.X * sa);
                        m.Vertex(xf.Point(p), xf.Normal(nn), col);
                    }
                }
                int row = segs + 1;
                for (int i = 0; i < e - s - 1; i++)
                    for (int j = 0; j < segs; j++)
                    {
                        int a = first + i * row + j;
                        m.Quad(a, a + 1, a + row + 1, a + row);
                    }
            }
            if (capBottom && r[0] > 1e-5f) Disc(m, xf, r[0], y[0], segs, new P3(0, -1, 0), ringColors != null ? ringColors[0] : c);
            if (capTop && r[n - 1] > 1e-5f) Disc(m, xf, r[n - 1], y[n - 1], segs, new P3(0, 1, 0), ringColors != null && ringColors.Length >= n ? ringColors[n - 1] : c);
        }

        /// <summary>
        /// An open vessel: a lathe from its foot up to its rim, and from there its inside, <paramref name="wall"/> thick, down to
        /// a floor. Walls are drawn from outside alone, so that one looks right through a single one. Without
        /// <paramref name="floor"/> it is open below as well.
        /// </summary>
        public static void Vessel(ItemMesh m, Xf xf, float[] r, float[] y, float wall, int segs, Rgba c, Rgba[] ringColors = null, bool floor = true)
        {
            int n = r.Length;
            Lathe(m, xf, r, y, segs, c, ringColors, floor, false);
            var ir = new float[n];
            var iy = new float[n];
            var ic = new Rgba[n];
            for (int i = 0; i < n; i++)
            {
                int k = n - 1 - i;
                ir[i] = Math.Max(0f, r[k] - wall);
                iy[i] = k == 0 && floor ? y[0] + Math.Min(wall, (y[n - 1] - y[0]) * 0.5f) : y[k];
                ic[i] = ringColors != null && k < ringColors.Length ? ringColors[k] : c;
            }
            Lathe(m, xf, new[] { r[n - 1], ir[0] }, new[] { y[n - 1], y[n - 1] }, segs, ic[0], null, false, false);
            Lathe(m, xf, ir, iy, segs, c, ic, false, floor);
        }

        /// <summary>A flat disc of radius <paramref name="r"/> at height <paramref name="y"/>, facing <paramref name="n"/> (up or down).</summary>
        public static void Disc(ItemMesh m, Xf xf, float r, float y, int segs, P3 n, Rgba c)
        {
            P3 wn = xf.Normal(n);
            int centre = m.Vertex(xf.Point(new P3(0, y, 0)), wn, c);
            int first = m.VertexCount;
            for (int j = 0; j <= segs; j++)
            {
                float ang = 2f * MathF.PI * j / segs;
                m.Vertex(xf.Point(new P3(r * MathF.Cos(ang), y, r * MathF.Sin(ang))), wn, c);
            }
            for (int j = 0; j < segs; j++) m.Tri(centre, first + j, first + j + 1);
        }

        /// <summary>A cylinder standing on y = 0, with sharp flat caps.</summary>
        public static void Cylinder(ItemMesh m, Xf xf, float r, float h, int segs, Rgba side, Rgba? caps = null) =>
            Lathe(m, xf, new[] { r, r }, new[] { 0f, h }, segs, side, null, true, true, caps ?? side);

        private static void Lathe(ItemMesh m, Xf xf, float[] r, float[] y, int segs, Rgba c, Rgba[] rings, bool capBottom, bool capTop, Rgba capColor)
        {
            Lathe(m, xf, r, y, segs, c, rings, false, false);
            if (capBottom) Disc(m, xf, r[0], y[0], segs, new P3(0, -1, 0), capColor);
            if (capTop) Disc(m, xf, r[r.Length - 1], y[y.Length - 1], segs, new P3(0, 1, 0), capColor);
        }

        /// <summary>A cone or truncated cone standing on y = 0.</summary>
        public static void Cone(ItemMesh m, Xf xf, float r0, float r1, float h, int segs, Rgba c) =>
            Lathe(m, xf, new[] { r0, r1 }, new[] { 0f, h }, segs, c);

        /// <summary>
        /// An outline (x, y pairs, any winding, may be concave) extruded <paramref name="depth"/> along Z, centred.
        /// Caps take <paramref name="face"/>, the rim <paramref name="side"/>.
        /// </summary>
        public static void Extrude(ItemMesh m, Xf xf, float[] xy, float depth, Rgba face, Rgba side)
        {
            int n = xy.Length / 2;
            if (n < 3) throw new ArgumentException("an outline needs 3+ points");
            var pts = new List<(float x, float y)>(n);
            for (int i = 0; i < n; i++) pts.Add((xy[2 * i], xy[2 * i + 1]));
            if (SignedArea(pts) < 0f) pts.Reverse();
            float z = depth * 0.5f;
            List<int> tris = EarClip(pts);
            foreach (float sgn in new[] { 1f, -1f })
            {
                P3 wn = xf.Normal(new P3(0, 0, sgn));
                int first = m.VertexCount;
                foreach (var p in pts) m.Vertex(xf.Point(new P3(p.x, p.y, z * sgn)), wn, face);
                for (int t = 0; t < tris.Count; t += 3) m.Tri(first + tris[t], first + tris[t + 1], first + tris[t + 2]);
            }
            for (int i = 0; i < n; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % n];
                P3 en = new P3(b.y - a.y, -(b.x - a.x), 0f).Normalized(new P3(1, 0, 0)); // outward for counter-clockwise outlines
                Face(m, xf, P3.Zero, en, new P3(a.x, a.y, -z), new P3(b.x, b.y, -z), new P3(b.x, b.y, z), new P3(a.x, a.y, z), side);
            }
        }

        /// <summary>A torus around Y (major radius <paramref name="R"/>, tube radius <paramref name="r"/>); <paramref name="arcDeg"/> &lt; 360 opens it.</summary>
        public static void Torus(ItemMesh m, Xf xf, float R, float r, int segU, int segV, Rgba c, float arcDeg = 360f)
        {
            segU = Math.Max(3, segU);
            segV = Math.Max(3, segV);
            int start = m.VertexCount;
            float arc = arcDeg * MathF.PI / 180f;
            for (int i = 0; i <= segU; i++)
            {
                float u = arc * i / segU, cu = MathF.Cos(u), su = MathF.Sin(u);
                for (int j = 0; j <= segV; j++)
                {
                    float v = 2f * MathF.PI * j / segV, cv = MathF.Cos(v), sv = MathF.Sin(v);
                    var n = new P3(cv * cu, sv, cv * su);
                    var p = new P3((R + r * cv) * cu, r * sv, (R + r * cv) * su);
                    m.Vertex(xf.Point(p), xf.Normal(n), c);
                }
            }
            int row = segV + 1;
            for (int i = 0; i < segU; i++)
                for (int j = 0; j < segV; j++)
                {
                    int a = start + i * row + j;
                    m.Quad(a, a + row, a + row + 1, a + 1);
                }
        }

        /// <summary>A tube along a path, radius per point (one value for all), with flat end caps.</summary>
        public static void Tube(ItemMesh m, Xf xf, P3[] path, float[] radius, int segs, Rgba c, bool caps = true, Func<int, Rgba> pointColor = null)
        {
            int n = path.Length;
            if (n < 2) return;
            segs = Math.Max(3, segs);
            // Parallel-transported frames keep the tube from twisting.
            P3 t0 = (path[1] - path[0]).Normalized(P3.Up);
            P3 refAxis = MathF.Abs(t0.Y) > 0.9f ? P3.Right : P3.Up;
            P3 nrm = P3.Cross(refAxis, t0).Normalized(P3.Forward);
            int start = m.VertexCount;
            var ends = new (P3 centre, P3 dir)[2];
            for (int i = 0; i < n; i++)
            {
                P3 t = (path[Math.Min(n - 1, i + 1)] - path[Math.Max(0, i - 1)]).Normalized(t0);
                nrm = (nrm - t * P3.Dot(nrm, t)).Normalized(P3.Cross(refAxis, t).Normalized(P3.Forward));
                P3 bin = P3.Cross(t, nrm);
                float rad = radius.Length == 1 ? radius[0] : radius[Math.Min(i, radius.Length - 1)];
                Rgba col = pointColor != null ? pointColor(i) : c;
                for (int j = 0; j <= segs; j++)
                {
                    float a = 2f * MathF.PI * j / segs;
                    P3 dir = nrm * MathF.Cos(a) + bin * MathF.Sin(a);
                    m.Vertex(xf.Point(path[i] + dir * rad), xf.Normal(dir), col);
                }
                if (i == 0) ends[0] = (path[0], -t);
                if (i == n - 1) ends[1] = (path[n - 1], t);
            }
            int row = segs + 1;
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = start + i * row + j;
                    m.Quad(a, a + 1, a + row + 1, a + row);
                }
            if (!caps) return;
            for (int k = 0; k < 2; k++)
            {
                int ring = k == 0 ? start : start + (n - 1) * row;
                P3 wn = xf.Normal(ends[k].dir);
                Rgba col = pointColor != null ? pointColor(k == 0 ? 0 : n - 1) : c;
                int centre = m.Vertex(xf.Point(ends[k].centre), wn, col);
                int first = m.VertexCount;
                for (int j = 0; j <= segs; j++) m.Vertex(m.Positions[ring + j], wn, col);
                for (int j = 0; j < segs; j++) m.Tri(centre, first + j, first + j + 1);
            }
        }

        /// <summary>A straight rod from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static void Rod(ItemMesh m, Xf xf, P3 a, P3 b, float r, int segs, Rgba c, bool caps = true) =>
            Tube(m, xf, new[] { a, b }, new[] { r }, segs, c, caps);

        // ---------------------------------------------------------------- helpers

        private static float SPow(float v, float e) => MathF.Sign(v) * MathF.Pow(MathF.Abs(v), e);

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        private static float SignedArea(List<(float x, float y)> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[(i + 1) % p.Count];
                a += p[i].x * q.y - q.x * p[i].y;
            }
            return a * 0.5f;
        }

        /// <summary>Triangulates a simple counter-clockwise polygon by ear clipping.</summary>
        public static List<int> EarClip(List<(float x, float y)> p)
        {
            var idx = new List<int>();
            for (int i = 0; i < p.Count; i++) idx.Add(i);
            var tris = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    var a = p[ia];
                    var b = p[ib];
                    var c = p[ic];
                    float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (cross <= 1e-12f) continue; // reflex or degenerate
                    bool inside = false;
                    foreach (int k in idx)
                    {
                        if (k == ia || k == ib || k == ic) continue;
                        if (InTriangle(p[k], a, b, c))
                        {
                            inside = true;
                            break;
                        }
                    }
                    if (inside) continue;
                    tris.Add(ia);
                    tris.Add(ib);
                    tris.Add(ic);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    // Self-touching outline: fall back to a fan so something is drawn.
                    for (int i = 1; i + 1 < idx.Count; i++)
                    {
                        tris.Add(idx[0]);
                        tris.Add(idx[i]);
                        tris.Add(idx[i + 1]);
                    }
                    return tris;
                }
            }
            if (idx.Count == 3)
            {
                tris.Add(idx[0]);
                tris.Add(idx[1]);
                tris.Add(idx[2]);
            }
            return tris;
        }

        private static bool InTriangle((float x, float y) p, (float x, float y) a, (float x, float y) b, (float x, float y) c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
    }
}
