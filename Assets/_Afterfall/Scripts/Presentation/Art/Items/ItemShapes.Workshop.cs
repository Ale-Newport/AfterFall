using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Garage, workshop and household leftovers: vehicle parts (tyre, door, windscreen, fuel tank, brake disc,
    /// silencer, seat, boot lid, light bar, foot pump, glove box), smithing gear (anvil, bellows, blade blanks, tool
    /// heads, moulds, crucible, saw blade, gas bottle), animal parts (heads, skulls, teeth, sinew) and household and
    /// camping objects. Colour 0 is the main material, 1 the secondary part, 2 the detail.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterWorkshop()
        {
            const string g = "workshop";
            Add(g, "tire", ItemPose.Upright, WsTire);
            Add(g, "car_door", ItemPose.Flat, WsCarDoor);
            Add(g, "windshield", ItemPose.Flat, WsWindshield);
            Add(g, "gas_tank", ItemPose.Upright, WsGasTank);
            Add(g, "brake_disc", ItemPose.Flat, WsBrakeDisc);
            Add(g, "muffler", ItemPose.Flat, WsMuffler);
            Add(g, "car_seat", ItemPose.Upright, WsCarSeat);
            Add(g, "trunk_lid", ItemPose.Flat, WsTrunkLid);
            Add(g, "light_bar", ItemPose.Upright, WsLightBar);
            Add(g, "tire_pump", ItemPose.Upright, WsTirePump);
            Add(g, "glove_box", ItemPose.Upright, WsGloveBox);
            Add(g, "hood_ornament", ItemPose.Upright, WsHoodOrnament);
            Add(g, "anvil", ItemPose.Upright, WsAnvil);
            Add(g, "bellows", ItemPose.Flat, WsBellows);
            Add(g, "blade_blank", ItemPose.Flat, WsBladeBlank, 0f, 30f);
            Add(g, "tool_head", ItemPose.Flat, WsToolHead);
            Add(g, "mould", ItemPose.Flat, WsMould);
            Add(g, "crucible", ItemPose.Upright, WsCrucible);
            Add(g, "sawblade", ItemPose.Flat, WsSawblade);
            Add(g, "gas_bottle", ItemPose.Upright, WsGasBottle);
            Add(g, "animal_head", ItemPose.Upright, WsAnimalHead);
            Add(g, "skull", ItemPose.Flat, WsSkull);
            Add(g, "teeth", ItemPose.Flat, WsTeeth);
            Add(g, "spray_bottle", ItemPose.Upright, WsSprayBottle);
            Add(g, "cosmetic_jar", ItemPose.Upright, WsCosmeticJar);
            Add(g, "gem", ItemPose.Upright, WsGem);
            Add(g, "ornament", ItemPose.Upright, WsOrnament);
            Add(g, "pillow", ItemPose.Flat, WsPillow);
            Add(g, "medal", ItemPose.Flat, WsMedal);
            Add(g, "spool", ItemPose.Upright, WsSpool);
            Add(g, "oven_mitt", ItemPose.Flat, WsOvenMitt);
            Add(g, "chopsticks", ItemPose.Flat, WsChopsticks, 0f, 30f);
            Add(g, "skewers", ItemPose.Flat, WsSkewers, 0f, 30f);
            Add(g, "utensil", ItemPose.Handled, WsUtensil, -55f);
            Add(g, "appliance", ItemPose.Upright, WsAppliance);
            Add(g, "generator", ItemPose.Upright, WsGenerator);
            Add(g, "tongue_depressor", ItemPose.Flat, WsTongueDepressor, 0f, 30f);
            Add(g, "nameplate", ItemPose.Upright, WsNameplate);
            Add(g, "bowling_pin", ItemPose.Upright, WsBowlingPin);
            Add(g, "dumbbell", ItemPose.Flat, WsDumbbell);
            Add(g, "plunger", ItemPose.Handled, WsPlunger);
            Add(g, "animal_sinew", ItemPose.Flat, WsAnimalSinew);
        }

        // ---------------------------------------------------------------- helpers

        private static readonly Rgba WsHole = new Rgba(0.07f, 0.07f, 0.08f);

        private static int WsKind(ShapeArgs a, string key, int max) => (int)Math.Clamp(MathF.Round(a.P(key, 0f)), 0f, max);

        private static float WsLerp(float a, float b, float t) => a + (b - a) * t;

        private static float WsSPow(float v, float e) => MathF.Sign(v) * MathF.Pow(MathF.Abs(v), e);

        /// <summary>"#RRGGBB" of a colour, for colour defaults derived from another colour.</summary>
        private static string WsHex(Rgba c)
        {
            int r = (int)(Math.Clamp(c.R, 0f, 1f) * 255f + 0.5f), g = (int)(Math.Clamp(c.G, 0f, 1f) * 255f + 0.5f), b = (int)(Math.Clamp(c.B, 0f, 1f) * 255f + 0.5f);
            return "#" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
        }

        private static float WsArea(List<(float x, float y)> p)
        {
            float area = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[(i + 1) % p.Count];
                area += p[i].x * q.y - q.x * p[i].y;
            }
            return area * 0.5f;
        }

        /// <summary>A rounded rectangle outline (x, y pairs) centred on the origin.</summary>
        private static float[] WsRoundRect(float w, float h, float r, int seg = 4)
        {
            r = Math.Clamp(r, 0.0001f, Math.Min(w, h) * 0.499f);
            var xy = new List<float>();
            float cx = w * 0.5f - r, cy = h * 0.5f - r;
            for (int k = 0; k < 4; k++)
            {
                float sx = k == 0 || k == 3 ? 1f : -1f, sy = k < 2 ? 1f : -1f;
                for (int i = 0; i <= seg; i++)
                {
                    float ang = (k * 90f + 90f * i / seg) * MathF.PI / 180f;
                    xy.Add(sx * cx + r * MathF.Cos(ang));
                    xy.Add(sy * cy + r * MathF.Sin(ang));
                }
            }
            return xy.ToArray();
        }

        /// <summary>An outline (x, z pairs) lying flat, extruded from <paramref name="y0"/> up by <paramref name="t"/>.</summary>
        private static void WsFlatExtrude(ItemMesh m, Xf xf, float[] xz, float y0, float t, Rgba face, Rgba side) =>
            Prim.Extrude(m, xf * Xf.Move(0f, y0 + t * 0.5f, 0f) * Xf.RotX(90f), xz, t, face, side);

        /// <summary>A flat quad facing up at height y.</summary>
        private static void WsDecalUp(ItemMesh m, Xf xf, float x0, float z0, float x1, float z1, float y, Rgba c) =>
            Prim.Quad(m, xf, new P3(x0, y, z0), new P3(x1, y, z0), new P3(x1, y, z1), new P3(x0, y, z1), P3.Up, c);

        /// <summary>A flat quad facing +Z at depth z.</summary>
        private static void WsDecalFront(ItemMesh m, Xf xf, float x0, float y0, float x1, float y1, float z, Rgba c) =>
            Prim.Quad(m, xf, new P3(x0, y0, z), new P3(x1, y0, z), new P3(x1, y1, z), new P3(x0, y1, z), P3.Forward, c);

        /// <summary>An oval disc facing up (a hole, a spot) centred at (x, y, z).</summary>
        private static void WsOvalUp(ItemMesh m, Xf xf, float x, float y, float z, float rx, float rz, Rgba c, int segs = 12) =>
            Prim.Disc(m, xf * Xf.Move(x, y, z) * Xf.Scale(rx, 1f, rz), 1f, 0f, segs, P3.Up, c);

        /// <summary>A curved strip on a cylinder of radius r around Y, between angles a0 and a1 (degrees, 90 = +Z).</summary>
        private static void WsBand(ItemMesh m, Xf xf, float r, float a0, float a1, float y0, float y1, int segs, Rgba c)
        {
            int first = m.VertexCount;
            for (int i = 0; i <= segs; i++)
            {
                float ang = (a0 + (a1 - a0) * i / segs) * MathF.PI / 180f, ca = MathF.Cos(ang), sa = MathF.Sin(ang);
                P3 n = xf.Normal(new P3(ca, 0f, sa));
                m.Vertex(xf.Point(new P3(r * ca, y0, r * sa)), n, c);
                m.Vertex(xf.Point(new P3(r * ca, y1, r * sa)), n, c);
            }
            for (int i = 0; i < segs; i++)
            {
                int k = first + i * 2;
                m.Quad(k, k + 2, k + 3, k + 1);
            }
        }

        /// <summary>An Xf whose +Y axis points along <paramref name="dir"/> (a rotation).</summary>
        private static Xf WsAlignY(P3 dir)
        {
            P3 y = dir.Normalized(P3.Up);
            P3 refAxis = MathF.Abs(y.Y) > 0.9f ? P3.Right : P3.Up;
            P3 x = P3.Cross(y, refAxis).Normalized(P3.Right);
            P3 z = P3.Cross(x, y);
            return new Xf { M00 = x.X, M10 = x.Y, M20 = x.Z, M01 = y.X, M11 = y.Y, M21 = y.Z, M02 = z.X, M12 = z.Y, M22 = z.Z };
        }

        /// <summary>A Catmull-Rom curve through the control points, <paramref name="per"/> points per span.</summary>
        private static P3[] WsSmooth(P3[] ctrl, int per)
        {
            if (ctrl.Length < 3 || per < 2) return ctrl;
            var list = new List<P3>();
            for (int i = 0; i < ctrl.Length - 1; i++)
            {
                P3 p0 = ctrl[Math.Max(0, i - 1)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Math.Min(ctrl.Length - 1, i + 2)];
                for (int k = 0; k < per; k++)
                {
                    float t = k / (float)per, t2 = t * t, t3 = t2 * t;
                    list.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                }
            }
            list.Add(ctrl[ctrl.Length - 1]);
            return list.ToArray();
        }

        /// <summary>A tube through smoothed control points, its radius interpolated from one value per control point (or one for all).</summary>
        private static void WsTube(ItemMesh m, Xf xf, P3[] ctrl, float[] radii, int per, int segs, Rgba c, bool caps = true)
        {
            P3[] path = WsSmooth(ctrl, per);
            var r = new float[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                float f = path.Length > 1 ? (float)i / (path.Length - 1) * (radii.Length - 1) : 0f;
                int k = Math.Min(radii.Length - 1, (int)f), k1 = Math.Min(radii.Length - 1, k + 1);
                r[i] = radii[k] + (radii[k1] - radii[k]) * (f - k);
            }
            Prim.Tube(m, xf, path, r, segs, c, caps);
        }

        /// <summary>The point at share t (0..1) of the length of a polyline.</summary>
        private static P3 WsAlong(P3[] pts, float t)
        {
            float total = 0f;
            for (int i = 1; i < pts.Length; i++) total += (pts[i] - pts[i - 1]).Length;
            float want = Math.Clamp(t, 0f, 1f) * total;
            for (int i = 1; i < pts.Length; i++)
            {
                float l = (pts[i] - pts[i - 1]).Length;
                if (want <= l || i == pts.Length - 1) return P3.Lerp(pts[i - 1], pts[i], l > 1e-6f ? Math.Min(1f, want / l) : 0f);
                want -= l;
            }
            return pts[pts.Length - 1];
        }

        /// <summary>
        /// A lathe through (r, y) points (y rising) with colour bands: <paramref name="bandY"/> holds (y0, y1) pairs,
        /// each painted with the matching <paramref name="bandC"/>; band edges are sharp.
        /// </summary>
        private static void WsBandedLathe(ItemMesh m, Xf xf, float[] r, float[] y, int segs, Rgba c, float[] bandY, Rgba[] bandC, bool capBottom = true, bool capTop = true)
        {
            var ys = new List<float>(y);
            foreach (float b in bandY)
                if (b > y[0] && b < y[y.Length - 1]) ys.Add(b);
            ys.Sort();
            float R(float v)
            {
                for (int i = 1; i < y.Length; i++)
                    if (v <= y[i]) return y[i] - y[i - 1] > 1e-7f ? WsLerp(r[i - 1], r[i], (v - y[i - 1]) / (y[i] - y[i - 1])) : r[i];
                return r[r.Length - 1];
            }
            Rgba Col(float v)
            {
                for (int i = 0; i + 1 < bandY.Length; i += 2)
                    if (v > bandY[i] && v < bandY[i + 1]) return bandC[Math.Min(i / 2, bandC.Length - 1)];
                return c;
            }
            var p = new Profile();
            for (int k = 0; k < ys.Count; k++)
            {
                if (k > 0 && ys[k] - ys[k - 1] < 1e-6f) continue;
                Rgba before = k == 0 ? Col((ys[0] + ys[Math.Min(1, ys.Count - 1)]) * 0.5f) : Col((ys[k - 1] + ys[k]) * 0.5f);
                p.At(R(ys[k]), ys[k], before);
                if (k > 0 && k + 1 < ys.Count)
                {
                    Rgba after = Col((ys[k] + ys[k + 1]) * 0.5f);
                    if (!after.Equals(before)) p.Crease(after);
                }
            }
            p.Lathe(m, xf, segs, capBottom, capTop);
        }

        /// <summary>
        /// A soft solid lofted through rings of an outline (x, z pairs) scaled by (sx, sz) at heights ys, with smooth
        /// normals and optional flat caps: pillows, mitts, folds, squeezed tubes.
        /// </summary>
        private static void WsLoft(ItemMesh m, Xf xf, float[] xz, float[] sx, float[] sz, float[] ys, Rgba[] cols, bool capBottom, bool capTop)
        {
            int n = xz.Length / 2, levels = ys.Length;
            var ring = new P3[levels][];
            for (int i = 0; i < levels; i++)
            {
                ring[i] = new P3[n];
                for (int j = 0; j < n; j++) ring[i][j] = new P3(xz[2 * j] * sx[i], ys[i], xz[2 * j + 1] * sz[i]);
            }
            float area = 0f;
            for (int j = 0; j < n; j++)
            {
                int k = (j + 1) % n;
                area += xz[2 * j] * xz[2 * k + 1] - xz[2 * k] * xz[2 * j + 1];
            }
            float orient = area >= 0f ? 1f : -1f;
            int start = m.VertexCount;
            for (int i = 0; i < levels; i++)
                for (int j = 0; j < n; j++)
                {
                    P3 t = ring[i][(j + 1) % n] - ring[i][(j + n - 1) % n];
                    P3 v = ring[Math.Min(levels - 1, i + 1)][j] - ring[Math.Max(0, i - 1)][j];
                    P3 outward = new P3(t.Z, 0f, -t.X) * orient;
                    P3 nrm = P3.Cross(t, v).Normalized(outward.Normalized(P3.Up));
                    if (P3.Dot(nrm, outward) < 0f) nrm = -nrm;
                    m.Vertex(xf.Point(ring[i][j]), xf.Normal(nrm), cols[Math.Min(i, cols.Length - 1)]);
                }
            for (int i = 0; i + 1 < levels; i++)
                for (int j = 0; j < n; j++)
                {
                    int a0 = start + i * n + j, a1 = start + i * n + (j + 1) % n;
                    m.Quad(a0, a1, a1 + n, a0 + n);
                }
            if (capBottom) WsCap(m, xf, ring[0], -1f, cols[0]);
            if (capTop) WsCap(m, xf, ring[levels - 1], 1f, cols[Math.Min(levels - 1, cols.Length - 1)]);
        }

        /// <summary>A flat cap over a ring of points at one height, facing up (sign 1) or down (−1).</summary>
        private static void WsCap(ItemMesh m, Xf xf, P3[] ring, float sign, Rgba c)
        {
            var pts = new List<(float x, float y)>(ring.Length);
            foreach (P3 p in ring) pts.Add((p.X, p.Z));
            bool flip = WsArea(pts) < 0f;
            if (flip) pts.Reverse();
            List<int> tris = Prim.EarClip(pts);
            P3 wn = xf.Normal(new P3(0f, sign, 0f));
            int first = m.VertexCount, n = ring.Length;
            for (int i = 0; i < n; i++) m.Vertex(xf.Point(ring[flip ? n - 1 - i : i]), wn, c);
            for (int t = 0; t < tris.Count; t += 3) m.Tri(first + tris[t], first + tris[t + 1], first + tris[t + 2]);
        }

        /// <summary>An outline (x, z pairs) standing on y = 0 whose top follows top(x, z): forged heads thinning to an edge.</summary>
        private static void WsTaperPlate(ItemMesh m, Xf xf, float[] xz, Func<float, float, float> top, Rgba face, Rgba side)
        {
            var pts = new List<(float x, float y)>();
            for (int i = 0; i + 1 < xz.Length; i += 2) pts.Add((xz[i], xz[i + 1]));
            if (WsArea(pts) < 0f) pts.Reverse();
            List<int> tris = Prim.EarClip(pts);
            int n = pts.Count;
            const float e = 0.001f;
            int topStart = m.VertexCount;
            foreach (var p in pts)
            {
                float dx = (top(p.x + e, p.y) - top(p.x - e, p.y)) / (2f * e), dz = (top(p.x, p.y + e) - top(p.x, p.y - e)) / (2f * e);
                m.Vertex(xf.Point(new P3(p.x, top(p.x, p.y), p.y)), xf.Normal(new P3(-dx, 1f, -dz).Normalized(P3.Up)), face);
            }
            for (int t = 0; t < tris.Count; t += 3) m.Tri(topStart + tris[t], topStart + tris[t + 1], topStart + tris[t + 2]);
            int botStart = m.VertexCount;
            foreach (var p in pts) m.Vertex(xf.Point(new P3(p.x, 0f, p.y)), xf.Normal(new P3(0f, -1f, 0f)), side);
            for (int t = 0; t < tris.Count; t += 3) m.Tri(botStart + tris[t], botStart + tris[t + 1], botStart + tris[t + 2]);
            for (int i = 0; i < n; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % n];
                P3 wn = xf.Normal(new P3(b.y - a.y, 0f, -(b.x - a.x)).Normalized(P3.Right));
                int i0 = m.Vertex(xf.Point(new P3(a.x, 0f, a.y)), wn, side), i1 = m.Vertex(xf.Point(new P3(b.x, 0f, b.y)), wn, side);
                int i2 = m.Vertex(xf.Point(new P3(b.x, top(b.x, b.y), b.y)), wn, side), i3 = m.Vertex(xf.Point(new P3(a.x, top(a.x, a.y), a.y)), wn, side);
                m.Quad(i0, i1, i2, i3);
            }
        }

        /// <summary>
        /// A flat-shaded convex solid through rings of equal point count, bottom to top, capped at both ends: gems,
        /// prisms, frustums. Rings offset by half a step give triangular facets.
        /// </summary>
        private static void WsFacets(ItemMesh m, Xf xf, List<P3[]> rings, Rgba c)
        {
            var centre = P3.Zero;
            int count = 0;
            foreach (P3[] r in rings)
                foreach (P3 p in r)
                {
                    centre = centre + p;
                    count++;
                }
            centre = centre * (1f / Math.Max(1, count));
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                P3[] a = rings[k], b = rings[k + 1];
                int n = a.Length;
                for (int j = 0; j < n; j++)
                {
                    int jn = (j + 1) % n;
                    WsFacet(m, xf, a[j], b[j], a[jn], centre, c);
                    WsFacet(m, xf, b[j], b[jn], a[jn], centre, c);
                }
            }
            foreach (int k in new[] { 0, rings.Count - 1 })
            {
                P3[] r = rings[k];
                var mid = P3.Zero;
                foreach (P3 p in r) mid = mid + p;
                mid = mid * (1f / r.Length);
                for (int j = 0; j < r.Length; j++) WsFacet(m, xf, mid, r[j], r[(j + 1) % r.Length], centre, c);
            }
        }

        private static void WsFacet(ItemMesh m, Xf xf, P3 a, P3 b, P3 c, P3 inside, Rgba col)
        {
            P3 n = P3.Cross(b - a, c - a);
            if (n.Length < 1e-12f) return;
            n = n.Normalized(P3.Up);
            if (P3.Dot(n, (a + b + c) * (1f / 3f) - inside) < 0f) n = -n;
            P3 wn = xf.Normal(n);
            m.Tri(m.Vertex(xf.Point(a), wn, col), m.Vertex(xf.Point(b), wn, col), m.Vertex(xf.Point(c), wn, col));
        }

        /// <summary>A ring of n points of radius r at height y, the first at <paramref name="offsetDeg"/> (0 = +X).</summary>
        private static P3[] WsPolyRing(int n, float rx, float rz, float y, float offsetDeg)
        {
            var ring = new P3[n];
            for (int i = 0; i < n; i++)
            {
                float ang = (offsetDeg + 360f * i / n) * MathF.PI / 180f;
                ring[i] = new P3(rx * MathF.Cos(ang), y, rz * MathF.Sin(ang));
            }
            return ring;
        }

        /// <summary>A quad whose normal faces the point <paramref name="towards"/>.</summary>
        private static void WsQuadToward(ItemMesh m, Xf xf, P3 a, P3 b, P3 c, P3 d, P3 towards, Rgba col)
        {
            P3 n = P3.Cross(b - a, d - a).Normalized(P3.Up);
            if (P3.Dot(n, towards - (a + b + c + d) * 0.25f) < 0f) n = -n;
            Prim.Quad(m, xf, a, b, c, d, n, col);
        }

        /// <summary>
        /// A block (w × h × d) standing on y = 0 with open cavities in its top: each hole is (x0, z0, x1, z1) at the
        /// top, narrowing by <paramref name="taper"/> at depth <paramref name="deep"/>.
        /// </summary>
        private static void WsCavityBlock(ItemMesh m, Xf xf, float w, float h, float d, float[][] holes, float deep, float taper, Rgba c, Rgba inside)
        {
            float hx = w * 0.5f, hz = d * 0.5f;
            Rgba side = c.Darker(0.08f);
            Prim.Quad(m, xf, new P3(hx, 0f, -hz), new P3(hx, 0f, hz), new P3(hx, h, hz), new P3(hx, h, -hz), P3.Right, side);
            Prim.Quad(m, xf, new P3(-hx, 0f, hz), new P3(-hx, 0f, -hz), new P3(-hx, h, -hz), new P3(-hx, h, hz), new P3(-1f, 0f, 0f), side);
            Prim.Quad(m, xf, new P3(-hx, 0f, hz), new P3(hx, 0f, hz), new P3(hx, h, hz), new P3(-hx, h, hz), P3.Forward, side);
            Prim.Quad(m, xf, new P3(hx, 0f, -hz), new P3(-hx, 0f, -hz), new P3(-hx, h, -hz), new P3(hx, h, -hz), new P3(0f, 0f, -1f), side);
            Prim.Quad(m, xf, new P3(-hx, 0f, -hz), new P3(hx, 0f, -hz), new P3(hx, 0f, hz), new P3(-hx, 0f, hz), new P3(0f, -1f, 0f), side);
            var xs = new List<float> { -hx, hx };
            var zs = new List<float> { -hz, hz };
            foreach (float[] hole in holes)
            {
                xs.Add(hole[0]);
                xs.Add(hole[2]);
                zs.Add(hole[1]);
                zs.Add(hole[3]);
            }
            xs.Sort();
            zs.Sort();
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < zs.Count; j++)
                {
                    if (xs[i + 1] - xs[i] < 1e-6f || zs[j + 1] - zs[j] < 1e-6f) continue;
                    float cx = (xs[i] + xs[i + 1]) * 0.5f, cz = (zs[j] + zs[j + 1]) * 0.5f;
                    bool open = false;
                    foreach (float[] hole in holes) open |= cx > hole[0] && cx < hole[2] && cz > hole[1] && cz < hole[3];
                    if (!open) WsDecalUp(m, xf, xs[i], zs[j], xs[i + 1], zs[j + 1], h, c);
                }
            foreach (float[] hole in holes)
            {
                float tp = Math.Min(taper, Math.Min(hole[2] - hole[0], hole[3] - hole[1]) * 0.45f), yb = h - deep;
                P3 t0 = new P3(hole[0], h, hole[1]), t1 = new P3(hole[2], h, hole[1]), t2 = new P3(hole[2], h, hole[3]), t3 = new P3(hole[0], h, hole[3]);
                P3 b0 = new P3(hole[0] + tp, yb, hole[1] + tp), b1 = new P3(hole[2] - tp, yb, hole[1] + tp), b2 = new P3(hole[2] - tp, yb, hole[3] - tp), b3 = new P3(hole[0] + tp, yb, hole[3] - tp);
                P3 mid = new P3((hole[0] + hole[2]) * 0.5f, h - deep * 0.5f, (hole[1] + hole[3]) * 0.5f);
                WsQuadToward(m, xf, t0, t1, b1, b0, mid, inside.Lighter(0.06f));
                WsQuadToward(m, xf, t1, t2, b2, b1, mid, inside);
                WsQuadToward(m, xf, t2, t3, b3, b2, mid, inside.Lighter(0.1f));
                WsQuadToward(m, xf, t3, t0, b0, b3, mid, inside.Lighter(0.03f));
                Prim.Quad(m, xf, b0, b1, b2, b3, P3.Up, inside.Darker(0.15f));
            }
        }

        /// <summary>
        /// A thin curved sheet over a parametric surface at(u, v) (u, v in 0..1, grid lines at <paramref name="us"/> and
        /// <paramref name="vs"/>): top and bottom skins <paramref name="thick"/> apart and edge strips. Each cell takes
        /// its colour and surface from its centre, so features line up with the grid lines.
        /// </summary>
        private static void WsSheet(ItemMesh m, Xf xf, float[] us, float[] vs, Func<float, float, P3> at, float thick,
            Func<float, float, Rgba> paint, Func<float, float, ItemSurface> surface, Rgba edge, ItemSurface edgeSurface, P3 outHint)
        {
            int nu = us.Length, nv = vs.Length;
            var p = new P3[nu, nv];
            var n = new P3[nu, nv];
            const float e = 0.002f;
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    float u = us[i], v = vs[j];
                    p[i, j] = at(u, v);
                    P3 du = at(Math.Min(1f, u + e), v) - at(Math.Max(0f, u - e), v);
                    P3 dv = at(u, Math.Min(1f, v + e)) - at(u, Math.Max(0f, v - e));
                    P3 nn = P3.Cross(du, dv).Normalized(outHint);
                    n[i, j] = P3.Dot(nn, outHint) < 0f ? -nn : nn;
                }
            for (int i = 0; i + 1 < nu; i++)
                for (int j = 0; j + 1 < nv; j++)
                {
                    float uc = (us[i] + us[i + 1]) * 0.5f, vc = (vs[j] + vs[j + 1]) * 0.5f;
                    Rgba c = paint(uc, vc);
                    m.Surface = surface(uc, vc);
                    foreach (float sgn in new[] { 1f, -1f })
                    {
                        int k0 = WsSheetVertex(m, xf, p[i, j], n[i, j], sgn, thick, c), k1 = WsSheetVertex(m, xf, p[i + 1, j], n[i + 1, j], sgn, thick, c);
                        int k2 = WsSheetVertex(m, xf, p[i + 1, j + 1], n[i + 1, j + 1], sgn, thick, c), k3 = WsSheetVertex(m, xf, p[i, j + 1], n[i, j + 1], sgn, thick, c);
                        m.Quad(k0, k1, k2, k3);
                    }
                }
            m.Surface = edgeSurface;
            for (int i = 0; i + 1 < nu; i++)
            {
                WsSheetEdge(m, xf, p[i, 0], p[i + 1, 0], n[i, 0], n[i + 1, 0], (p[i, 0] - p[i, 1]).Normalized(P3.Up), thick, edge);
                WsSheetEdge(m, xf, p[i, nv - 1], p[i + 1, nv - 1], n[i, nv - 1], n[i + 1, nv - 1], (p[i, nv - 1] - p[i, nv - 2]).Normalized(P3.Up), thick, edge);
            }
            for (int j = 0; j + 1 < nv; j++)
            {
                WsSheetEdge(m, xf, p[0, j], p[0, j + 1], n[0, j], n[0, j + 1], (p[0, j] - p[1, j]).Normalized(P3.Up), thick, edge);
                WsSheetEdge(m, xf, p[nu - 1, j], p[nu - 1, j + 1], n[nu - 1, j], n[nu - 1, j + 1], (p[nu - 1, j] - p[nu - 2, j]).Normalized(P3.Up), thick, edge);
            }
        }

        private static int WsSheetVertex(ItemMesh m, Xf xf, P3 p, P3 n, float sgn, float thick, Rgba c) =>
            m.Vertex(xf.Point(sgn > 0f ? p : p - n * thick), xf.Normal(n * sgn), c);

        private static void WsSheetEdge(ItemMesh m, Xf xf, P3 a, P3 b, P3 na, P3 nb, P3 outward, float thick, Rgba c)
        {
            P3 wn = xf.Normal(outward);
            int i0 = m.Vertex(xf.Point(a), wn, c), i1 = m.Vertex(xf.Point(b), wn, c);
            int i2 = m.Vertex(xf.Point(b - nb * thick), wn, c), i3 = m.Vertex(xf.Point(a - na * thick), wn, c);
            m.Quad(i0, i1, i2, i3);
        }

        // ---------------------------------------------------------------- vehicle parts

        /// <summary>
        /// A car tyre on a steel wheel, standing on its tread with the wheel face towards +Z: P r (outer radius,
        /// 0.33 m, 0.1–0.7), w (tread width, 0.2 m, 0.04–0.45). Colours: rim, rubber.
        /// </summary>
        private static void WsTire(ItemMesh m, ShapeArgs a)
        {
            float R = Math.Clamp(a.P("r", 0.33f), 0.1f, 0.7f), w = Math.Clamp(a.P("w", 0.2f), 0.04f, 0.45f);
            w = Math.Min(w, R * 1.2f);
            Rgba rim = a.C(0, "#9AA0A6"), rubber = a.C(1, "#232325");
            float rr = R * 0.6f, lug = Math.Min(0.012f, R * 0.035f);
            Xf at = Xf.Move(0f, R + lug, 0f) * Xf.RotX(90f);
            Rgba side = rubber, tread = rubber.Lighter(0.05f), groove = rubber.Darker(0.5f);
            m.Surface = ItemSurface.Rubber;
            new Profile()
                .At(rr, -w * 0.4f, side).At(rr * 1.1f, -w * 0.47f, side).At(R * 0.8f, -w * 0.5f, side).At(R * 0.93f, -w * 0.47f, side)
                .At(R * 0.99f, -w * 0.4f, side).At(R, -w * 0.3f, tread).At(R, -w * 0.06f, tread).Crease(groove)
                .At(R * 0.975f, -w * 0.05f, groove).At(R * 0.975f, w * 0.05f, groove).At(R, w * 0.06f, groove).Crease(tread)
                .At(R, w * 0.3f, tread).At(R * 0.99f, w * 0.4f, side).At(R * 0.93f, w * 0.47f, side).At(R * 0.8f, w * 0.5f, side)
                .At(rr * 1.1f, w * 0.47f, side).At(rr, w * 0.4f, side)
                .Lathe(m, at, 28, false, false);
            const int lugs = 20;
            float lugLen = 2f * MathF.PI * R / lugs * 0.5f;
            for (int i = 0; i < lugs; i++)
                foreach (float s in new[] { -1f, 1f })
                {
                    float ang = (i + (s > 0f ? 0.5f : 0f)) * 360f / lugs, rad = ang * MathF.PI / 180f, rl = R + lug * 0.5f - 0.001f;
                    Prim.Box(m, at * Xf.Move(MathF.Cos(rad) * rl, s * w * 0.18f, MathF.Sin(rad) * rl) * Xf.RotY(-ang), lug, w * 0.2f, lugLen, tread);
                }
            m.Surface = ItemSurface.Metal;
            Rgba rimDark = rim.Darker(0.3f);
            new Profile().At(rr * 1.08f, w * 0.38f, rim).At(rr * 1.08f, w * 0.44f, rim).At(rr * 1.02f, w * 0.46f, rim)
                .At(rr * 0.97f, w * 0.42f, rimDark).At(rr * 0.96f, w * 0.1f, rimDark)
                .Lathe(m, at, 28, false, false);
            new Profile().At(rr * 0.96f, w * 0.1f, rim).At(rr * 0.88f, w * 0.12f, rim).At(rr * 0.84f, w * 0.14f, rim).At(rr * 0.58f, w * 0.14f, rim)
                .At(rr * 0.54f, w * 0.22f, rim).At(rr * 0.46f, w * 0.24f, rim).At(rr * 0.27f, w * 0.24f, rim)
                .Lathe(m, at, 28, false, false);
            Prim.Lathe(m, at, new[] { rr * 0.27f, rr * 0.22f, rr * 0.12f, 0.0001f }, new[] { w * 0.24f, w * 0.3f, w * 0.33f, w * 0.34f }, 18, rim.Lighter(0.15f), null, false, false);
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f + 30f, rad = ang * MathF.PI / 180f;
                Prim.Disc(m, at * Xf.Move(MathF.Cos(rad) * rr * 0.71f, w * 0.14f + 0.001f, MathF.Sin(rad) * rr * 0.71f) * Xf.RotY(-ang) * Xf.Scale(rr * 0.085f, 1f, rr * 0.12f),
                    1f, 0f, 12, P3.Up, WsHole);
            }
            for (int i = 0; i < 5; i++)
            {
                float rad = (i * 72f + 90f) * MathF.PI / 180f;
                Prim.Cylinder(m, at * Xf.Move(MathF.Cos(rad) * rr * 0.37f, w * 0.24f, MathF.Sin(rad) * rr * 0.37f), rr * 0.055f, w * 0.06f, 6, rim.Lighter(0.25f));
            }
            Prim.Disc(m, at, rr * 0.97f, -w * 0.3f, 28, new P3(0f, -1f, 0f), rimDark);
            m.Surface = ItemSurface.Rubber;
            Prim.Rod(m, at, new P3(rr * 0.9f, w * 0.14f, 0f), new P3(rr * 0.9f, w * 0.24f, 0f), 0.004f, 6, rubber);
        }

        /// <summary>
        /// A loose front car door lying on its inner side, outer skin up, window frame towards −Z: P l (length,
        /// 1.1 m, 0.6–1.6). Colours: paint, trim and seals, glass.
        /// </summary>
        private static void WsCarDoor(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 1.1f), 0.6f, 1.6f), k = l / 1.1f;
            Rgba paint = a.C(0, "#8A8F96"), trim = a.C(1, "#1E1E20"), glass = a.C(2, "#8FB0BC");
            float hp = 0.62f * k, hw = 0.44f * k, t = 0.075f * k, skin = 0.012f;
            float zc = (hp + hw) * 0.5f;
            // Door coordinates (x along the car, v up the door) to the floor: z = zc − v.
            float[] F(float[] xv)
            {
                var r = new float[xv.Length];
                for (int i = 0; i + 1 < xv.Length; i += 2)
                {
                    r[i] = xv[i];
                    r[i + 1] = zc - xv[i + 1];
                }
                return r;
            }
            float[] lower = F(new[] { -0.5f * l, 0.1f * k, -0.47f * l, 0f, 0.44f * l, 0f, 0.5f * l, 0.06f * k, 0.5f * l, hp, -0.5f * l, hp });
            m.Surface = ItemSurface.Painted;
            WsFlatExtrude(m, Xf.Identity, lower, 0f, t - skin, trim, paint.Darker(0.18f));
            WsFlatExtrude(m, Xf.Identity, lower, t - skin, skin, paint, paint.Darker(0.08f));
            // Window frame: A-pillar, roof rail and rear post around the opening o0..o3.
            float tf = 0.03f * k, yf = t - tf;
            float o0x = -0.44f * l, o1x = 0.4f * l, o2x = 0.1f * l, o3x = -0.42f * l, vTop = hp + 0.9f * hw;
            float[][] bars =
            {
                new[] { o1x, hp, 0.47f * l, hp, 0.12f * l, hp + hw, o2x, vTop },
                new[] { o2x, vTop, 0.12f * l, hp + hw, -0.47f * l, hp + hw, o3x, vTop },
                new[] { o3x, vTop, -0.47f * l, hp + hw, -0.49f * l, hp, o0x, hp }
            };
            foreach (float[] bar in bars) WsFlatExtrude(m, Xf.Identity, F(bar), yf, tf, paint, paint.Darker(0.12f));
            m.Surface = ItemSurface.Glass;
            WsFlatExtrude(m, Xf.Identity, F(new[] { o0x - 0.01f, hp, o1x + 0.01f, hp, o2x + 0.008f, vTop + 0.01f, o3x - 0.008f, vTop + 0.01f }), yf + tf * 0.3f, 0.005f, glass, glass);
            m.Surface = ItemSurface.Rubber;
            float ys = t - 0.008f;
            P3 Q(float x, float v) => new P3(x, ys, zc - v);
            Prim.Tube(m, Xf.Identity, new[] { Q(o0x, hp), Q(o3x, vTop), Q(o2x, vTop), Q(o1x, hp) }, new[] { 0.009f * k }, 6, trim);
            Prim.Box(m, Xf.Move(-0.015f * l, t + 0.002f, zc - (hp - 0.012f * k)), 0.95f * l, 0.006f, 0.022f * k, trim);
            m.Surface = ItemSurface.Painted;
            WsDecalUp(m, Xf.Identity, -0.49f * l, zc - 0.38f * k - 0.005f, 0.49f * l, zc - 0.38f * k + 0.005f, t + 0.0004f, paint.Lighter(0.28f));
            WsDecalUp(m, Xf.Identity, -0.385f * l, zc - hp + 0.075f * k, -0.215f * l, zc - hp + 0.125f * k, t + 0.0004f, paint.Darker(0.45f));
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(-0.3f * l, t + 0.008f, zc - (hp - 0.1f * k)), 0.15f * k, 0.016f, 0.032f * k, 0.6f, Steel.Lighter(0.15f), 10);
            // Wing mirror at the front of the window.
            m.Surface = ItemSurface.Painted;
            Xf mirror = Xf.Move(0.38f * l, t + 0.04f, zc - (hp + 0.07f * k));
            Prim.RoundBox(m, mirror, 0.14f * k, 0.075f, 0.09f * k, 0.55f, paint, 12);
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, mirror * Xf.Move(-0.068f * k, 0f, 0f), 0.004f, 0.055f, 0.07f * k, glass.Lighter(0.4f));
        }

        /// <summary>
        /// A windscreen or rear window lying convex side up: curved glass with a black frit border, a mirror patch and
        /// a rubber seal: P w (bottom width, 1.45 m, 0.5–2). Colours: seal and frit, glass tint.
        /// </summary>
        private static void WsWindshield(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 1.45f), 0.5f, 2f), k = w / 1.45f, H = 0.85f * k, bulge = 0.07f * k;
            Rgba seal = a.C(0, "#1C1C1E"), tint = a.C(1, "#9CB8C4");
            P3 At(float u, float v)
            {
                float s = u * 2f - 1f, hw = w * 0.5f * (1f - 0.17f * v), q = 2f * v - 1f;
                return new P3(s * hw, 0.012f * k + bulge * (1f - s * s) + 0.02f * k * (1f - q * q), H * (0.5f - v) - 0.03f * k * (1f - s * s) * v);
            }
            bool Frit(float u, float v) => u < 0.035f || u > 0.965f || v < 0.06f || v > 0.88f || (v > 0.76f && Math.Abs(u - 0.5f) < 0.03f);
            float[] us = { 0f, 0.035f, 0.1f, 0.2f, 0.3f, 0.4f, 0.47f, 0.53f, 0.6f, 0.7f, 0.8f, 0.9f, 0.965f, 1f };
            float[] vs = { 0f, 0.06f, 0.2f, 0.35f, 0.5f, 0.65f, 0.76f, 0.88f, 1f };
            WsSheet(m, Xf.Identity, us, vs, At, 0.006f * k, (u, v) => Frit(u, v) ? seal : tint, (u, v) => Frit(u, v) ? ItemSurface.Plain : ItemSurface.Glass,
                seal, ItemSurface.Rubber, P3.Up);
            var loop = new List<P3>();
            for (int i = 0; i <= 12; i++) loop.Add(At(i / 12f, 0f));
            for (int i = 1; i <= 8; i++) loop.Add(At(1f, i / 8f));
            for (int i = 11; i >= 0; i--) loop.Add(At(i / 12f, 1f));
            for (int i = 7; i >= 0; i--) loop.Add(At(0f, i / 8f));
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Move(0f, -0.003f * k, 0f), loop.ToArray(), new[] { 0.009f * k }, 6, seal);
        }

        /// <summary>
        /// A stamped steel fuel tank with its seam flange, straps, sender plate and an angled filler neck: P s (scale,
        /// 1 = 0.7 m long, 0.4–1.6). Colours: steel, fittings, filler cap.
        /// </summary>
        private static void WsGasTank(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.4f, 1.6f), W = 0.7f * s, H = 0.24f * s, D = 0.44f * s;
            Rgba steel = a.C(0, "#7D8288"), fit = a.C(1, "#2B2B2B"), cap = a.C(2, "#1E1E1E");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, H * 0.5f, 0f), W, H, D, 0.3f, steel, 18);
            WsFlatExtrude(m, Xf.Identity, WsRoundRect(W + 0.03f * s, D + 0.03f * s, 0.07f * s, 3), H * 0.47f, 0.012f * s, steel.Darker(0.12f), steel.Darker(0.25f));
            foreach (float z in new[] { -0.22f, 0.22f })
                Prim.RoundBox(m, Xf.Move(-0.05f * W, H * 0.985f, z * D), W * 0.62f, 0.016f * s, D * 0.14f, 0.5f, steel.Lighter(0.08f), 10);
            Rgba strap = steel.Darker(0.4f);
            foreach (float x in new[] { -0.3f, 0.3f })
            {
                Prim.Box(m, Xf.Move(x * W, H + 0.002f * s, 0f), 0.035f * s, 0.006f * s, D * 0.98f, strap);
                foreach (float z in new[] { -1f, 1f }) Prim.Box(m, Xf.Move(x * W, H * 0.72f, z * (D * 0.5f + 0.003f * s)), 0.035f * s, H * 0.56f, 0.006f * s, strap);
            }
            m.Surface = ItemSurface.Plain;
            Xf plate = Xf.Move(0.14f * W, H * 0.99f, -0.08f * D);
            Prim.Cylinder(m, plate, 0.065f * s, 0.016f * s, 18, fit);
            Prim.Box(m, plate * Xf.Move(0.025f * s, 0.024f * s, 0.02f * s), 0.025f * s, 0.018f * s, 0.02f * s, fit.Lighter(0.15f));
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, plate * Xf.Move(0f, 0.008f * s, 0f), 0.068f * s, 0.006f * s, 18, 5, steel.Darker(0.2f));
            Prim.Rod(m, plate, new P3(-0.02f * s, 0.024f * s, 0.01f * s), new P3(-0.08f * s, 0.024f * s, 0.01f * s), 0.006f * s, 8, steel.Lighter(0.1f));
            Prim.Rod(m, plate, new P3(0f, 0.024f * s, -0.02f * s), new P3(0f, 0.024f * s, -0.085f * s), 0.005f * s, 8, steel.Lighter(0.1f));
            WsTube(m, Xf.Identity, new[] { new P3(0.4f * W, H * 0.7f, -0.3f * D), new P3(0.54f * W, H * 0.95f, -0.3f * D), new P3(0.6f * W, H * 1.3f, -0.3f * D), new P3(0.6f * W, H * 1.5f, -0.3f * D) },
                new[] { 0.026f * s }, 4, 10, steel.Darker(0.1f));
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(0.6f * W, H * 1.48f, -0.3f * D), 0.034f * s, 0.03f * s, 14, cap);
            Prim.Box(m, Xf.Move(0.6f * W, H * 1.48f + 0.035f * s, -0.3f * D), 0.05f * s, 0.012f * s, 0.012f * s, cap);
            m.Surface = ItemSurface.Rubber;
            WsTube(m, Xf.Identity, new[] { new P3(0.58f * W, H * 1.3f, -0.24f * D), new P3(0.5f * W, H * 1.22f, -0.15f * D), new P3(0.4f * W, H * 1.03f, -0.1f * D) },
                new[] { 0.007f * s }, 4, 6, fit);
        }

        /// <summary>
        /// A vented brake disc lying hat up: P r (radius, 0.15 m, 0.08–0.25). Colours: hat (cast iron), friction
        /// faces.
        /// </summary>
        private static void WsBrakeDisc(ItemMesh m, ShapeArgs a)
        {
            float R = Math.Clamp(a.P("r", 0.15f), 0.08f, 0.25f), rIn = R * 0.6f, T = R * 0.19f, p = T * 0.34f;
            Rgba hat = a.C(0, "#55595F"), fr = a.C(1, "#A9AEB4"), edge = fr.Darker(0.3f), gap = WsHole;
            m.Surface = ItemSurface.Metal;
            new Profile().At(rIn, 0f, fr).At(R, 0f, fr).Crease(edge).At(R, p, edge).Crease(gap).At(R * 0.965f, p, gap).At(R * 0.965f, T - p, gap)
                .At(R, T - p, gap).Crease(edge).At(R, T, edge).Crease(fr).At(R * 0.9f, T, fr.Darker(0.07f)).At(R * 0.8f, T, fr).At(R * 0.7f, T, fr.Darker(0.06f))
                .At(rIn, T, fr).Crease(edge).At(rIn, 0f, edge)
                .Lathe(m, Xf.Identity, 32, false, false);
            const int vanes = 30;
            for (int i = 0; i < vanes; i++)
            {
                float ang = i * 360f / vanes, rad = ang * MathF.PI / 180f;
                Prim.Box(m, Xf.Move(MathF.Cos(rad) * R * 0.983f, T * 0.5f, MathF.Sin(rad) * R * 0.983f) * Xf.RotY(-ang), R * 0.034f, T - 2f * p, R * 0.03f, edge);
            }
            float yTop = T + R * 0.27f, bore = R * 0.23f;
            Rgba hatDark = hat.Darker(0.3f);
            new Profile().At(rIn * 0.97f, T * 0.5f, hat).At(rIn * 0.97f, yTop - R * 0.03f, hat).At(rIn * 0.94f, yTop, hat).Crease(hat)
                .At(bore * 1.2f, yTop, hat).Crease(hatDark).At(bore, yTop - R * 0.02f, hatDark).At(bore, T * 0.6f, gap)
                .Lathe(m, Xf.Identity, 32, false, false);
            Prim.Disc(m, Xf.Identity, bore, T * 0.6f, 20, P3.Up, gap);
            for (int i = 0; i < 5; i++)
            {
                float rad = (i * 72f + 90f) * MathF.PI / 180f;
                Prim.Disc(m, Xf.Move(MathF.Cos(rad) * rIn * 0.62f, 0f, MathF.Sin(rad) * rIn * 0.62f), R * 0.05f, yTop + 0.0006f, 12, P3.Up, gap);
            }
        }

        /// <summary>
        /// An oval exhaust silencer with rolled seams, inlet and outlet pipes, a chrome tip and a hanger: P l (body
        /// length, 0.5 m, 0.25–0.9). Colours: body, pipes (rusty), tip.
        /// </summary>
        private static void WsMuffler(ItemMesh m, ShapeArgs a)
        {
            float L = Math.Clamp(a.P("l", 0.5f), 0.25f, 0.9f), ry = 0.07f, rz = 0.13f, pr = 0.024f;
            Rgba body = a.C(0, "#5E6166"), pipe = a.C(1, "#6E5E52"), tip = a.C(2, "#D0D3D6");
            Rgba seam = body.Darker(0.25f), bead = body.Darker(0.12f);
            m.Surface = ItemSurface.Metal;
            Xf at = Xf.Move(-L * 0.5f, ry, 0f) * Xf.RotZ(-90f) * Xf.Scale(ry, L, rz);
            new Profile().At(0.84f, 0f, seam).At(1.04f, 0f, seam).At(1.04f, 0.035f, seam).Crease(body).At(1f, 0.05f, body).At(1f, 0.31f, body)
                .Crease(bead).At(1.025f, 0.33f, bead).At(1f, 0.35f, bead).Crease(body).At(1f, 0.65f, body).Crease(bead).At(1.025f, 0.67f, bead).At(1f, 0.69f, bead)
                .Crease(body).At(1f, 0.95f, body).Crease(seam).At(1.04f, 0.965f, seam).At(1.04f, 1f, seam).At(0.84f, 1f, seam)
                .Lathe(m, at, 24, true, true);
            m.Surface = ItemSurface.Rust;
            P3 inEnd = new P3(-L * 0.5f - 0.3f, ry * 0.9f, rz * 0.05f);
            WsTube(m, Xf.Identity, new[] { new P3(-L * 0.5f + 0.01f, ry, rz * 0.45f), new P3(-L * 0.5f - 0.1f, ry, rz * 0.45f), new P3(-L * 0.5f - 0.2f, ry * 0.95f, rz * 0.15f), inEnd },
                new[] { pr }, 4, 10, pipe);
            Prim.Rod(m, Xf.Identity, new P3(L * 0.5f - 0.01f, ry, -rz * 0.45f), new P3(L * 0.5f + 0.15f, ry, -rz * 0.45f), pr, 10, pipe);
            m.Surface = ItemSurface.Plain;
            Prim.Disc(m, Xf.Move(inEnd) * Xf.RotZ(90f), pr * 0.8f, 0.0015f, 12, P3.Up, WsHole);
            m.Surface = ItemSurface.Metal;
            Xf tipAt = Xf.Move(L * 0.5f + 0.13f, ry, -rz * 0.45f) * Xf.RotZ(-90f);
            Prim.Lathe(m, tipAt, new[] { pr * 1.15f, pr * 1.2f, pr * 1.45f, pr * 1.3f }, new[] { 0f, 0.05f, 0.1f, 0.1f }, 16, tip, null, false, false);
            Prim.Disc(m, tipAt, pr * 1.3f, 0.098f, 16, P3.Up, WsHole);
            Prim.Rod(m, Xf.Identity, new P3(L * 0.22f, ry * 2f - 0.006f, 0f), new P3(L * 0.22f, ry * 2f + 0.035f, 0f), 0.005f, 6, body.Lighter(0.2f));
            m.Surface = ItemSurface.Rubber;
            Prim.Torus(m, Xf.Move(L * 0.22f, ry * 2f + 0.048f, 0f) * Xf.RotX(90f), 0.014f, 0.006f, 12, 6, RubberBlack);
        }

        /// <summary>
        /// A bucket car seat on its rails, facing +Z, with pleated inserts, side bolsters and a headrest. Colours: cover,
        /// insert (a lighter cover by default), rails and posts.
        /// </summary>
        private static void WsCarSeat(ItemMesh m, ShapeArgs a)
        {
            Rgba cover = a.C(0, "#2B2B2D");
            Rgba insert = a.C(1, WsHex(cover.Lighter(0.18f))), metal = a.C(2, "#3A3C40");
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -0.17f, 0.17f }) Prim.Box(m, Xf.Move(x, 0.015f, 0.02f), 0.03f, 0.03f, 0.52f, metal);
            Prim.Box(m, Xf.Move(0f, 0.06f, 0f), 0.4f, 0.06f, 0.42f, metal.Darker(0.2f));
            m.Surface = ItemSurface.Leather;
            Prim.RoundBox(m, Xf.Move(0f, 0.115f, 0.01f), 0.46f, 0.07f, 0.5f, 0.4f, cover.Darker(0.1f), 12);
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < 3; i++) Prim.RoundBox(m, Xf.Move(0f, 0.155f, 0.17f - i * 0.15f), 0.34f, 0.08f, 0.15f, 0.55f, insert, 12);
            m.Surface = ItemSurface.Leather;
            foreach (float x in new[] { -1f, 1f }) Prim.RoundBox(m, Xf.Move(x * 0.21f, 0.165f, 0.02f), 0.09f, 0.14f, 0.5f, 0.6f, cover, 12);
            Prim.RoundBox(m, Xf.Move(0f, 0.14f, 0.24f), 0.42f, 0.09f, 0.06f, 0.6f, cover, 12);
            Xf back = Xf.Move(0f, 0.17f, -0.21f) * Xf.RotX(-14f);
            Prim.RoundBox(m, back * Xf.Move(0f, 0.31f, -0.04f), 0.48f, 0.64f, 0.08f, 0.5f, cover.Darker(0.1f), 12);
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < 4; i++) Prim.RoundBox(m, back * Xf.Move(0f, 0.08f + i * 0.13f, 0.02f), 0.32f, 0.13f, 0.07f, 0.55f, insert, 12);
            m.Surface = ItemSurface.Leather;
            foreach (float x in new[] { -1f, 1f }) Prim.RoundBox(m, back * Xf.Move(x * 0.2f, 0.3f, 0.03f) * Xf.RotY(-x * 12f), 0.09f, 0.6f, 0.13f, 0.6f, cover, 12);
            Prim.RoundBox(m, back * Xf.Move(0f, 0.6f, 0f), 0.44f, 0.09f, 0.12f, 0.7f, cover, 12);
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -0.07f, 0.07f }) Prim.Rod(m, back, new P3(x, 0.6f, 0f), new P3(x, 0.73f, 0f), 0.006f, 8, Steel);
            m.Surface = ItemSurface.Leather;
            Prim.RoundBox(m, back * Xf.Move(0f, 0.8f, 0.01f), 0.26f, 0.17f, 0.1f, 0.65f, cover, 12);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0.24f, 0.1f, -0.1f), 0.015f, 0.025f, 0.13f, metal.Darker(0.3f));
        }

        /// <summary>
        /// A boot lid lying outer skin up: the top panel rising to a bend and the rear face sloping down towards +Z with a
        /// plate recess, a chrome strip and tail lamps: P l (width, 1.2 m, 0.6–1.8). Colours: paint, trim (plate recess),
        /// lamps.
        /// </summary>
        private static void WsTrunkLid(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 1.2f), 0.6f, 1.8f), k = Math.Clamp(l / 1.2f, 0.7f, 1.3f);
            Rgba paint = a.C(0, "#8A8F96"), trim = a.C(1, "#2A2A2C"), lamp = a.C(2, "#B3262A");
            P3[] spine = WsSmooth(new[] { new P3(0f, 0.04f, -0.45f), new P3(0f, 0.1f, -0.15f), new P3(0f, 0.14f, 0.1f), new P3(0f, 0.15f, 0.17f), new P3(0f, 0.12f, 0.22f), new P3(0f, 0.01f, 0.28f) }, 6);
            P3 At(float u, float v)
            {
                P3 sp = WsAlong(spine, v);
                float s = u * 2f - 1f, hw = l * 0.5f * (0.86f + 0.14f * Math.Min(1f, v / 0.75f));
                float crown = 0.025f * (1f - s * s) * Math.Clamp(1f - (v - 0.75f) / 0.15f, 0f, 1f);
                float wrap = 0.05f * s * s * Math.Clamp((v - 0.6f) / 0.25f, 0f, 1f);
                return new P3(s * hw, (sp.Y + crown) * k, (sp.Z - wrap) * k);
            }
            int Region(float u, float v)
            {
                float s = Math.Abs(u * 2f - 1f);
                if (s > 0.72f && v > 0.66f && v < 0.9f) return 1;
                if (s < 0.24f && v > 0.86f && v < 0.97f) return 2;
                if (s < 0.5f && v > 0.82f && v < 0.845f) return 3;
                return 0;
            }
            float[] us = { 0f, 0.14f, 0.25f, 0.38f, 0.5f, 0.62f, 0.75f, 0.86f, 1f };
            float[] vs = { 0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.66f, 0.72f, 0.78f, 0.82f, 0.845f, 0.86f, 0.9f, 0.97f, 1f };
            Rgba[] cols = { paint, lamp, trim, Steel.Lighter(0.2f) };
            ItemSurface[] surfs = { ItemSurface.Painted, ItemSurface.Plain, ItemSurface.Plain, ItemSurface.Metal };
            WsSheet(m, Xf.Identity, us, vs, At, 0.012f * k, (u, v) => cols[Region(u, v)], (u, v) => surfs[Region(u, v)], paint.Darker(0.2f), ItemSurface.Painted,
                new P3(0f, 1f, 1f).Normalized(P3.Up));
        }

        /// <summary>
        /// A roof light bar: a dark base with feet and a row of lens modules, red on the left, clear in the middle and
        /// blue on the right: P l (length, 0.9 m, 0.4–1.6). Colours: housing, left lenses, right lenses.
        /// </summary>
        private static void WsLightBar(ItemMesh m, ShapeArgs a)
        {
            float L = Math.Clamp(a.P("l", 0.9f), 0.4f, 1.6f), D = 0.26f;
            Rgba body = a.C(0, "#26262A"), left = a.C(1, "#D8352A"), right = a.C(2, "#2E6FD8");
            m.Surface = ItemSurface.Plain;
            foreach (float x in new[] { -0.36f, 0.36f }) Prim.Box(m, Xf.Move(x * L, 0.012f, 0f), 0.05f, 0.024f, D * 0.9f, body.Darker(0.3f));
            Prim.RoundBox(m, Xf.Move(0f, 0.035f, 0f), L, 0.03f, D, 0.4f, body, 16);
            const int n = 7;
            float seg = (L - 0.06f) / n;
            for (int i = 0; i < n; i++)
            {
                float x = -L * 0.5f + 0.03f + seg * (i + 0.5f);
                Rgba c = i < 3 ? left : i > 3 ? right : White;
                m.Surface = ItemSurface.Plain;
                Prim.RoundBox(m, Xf.Move(x, 0.072f, 0f), seg * 0.84f, 0.05f, D * 0.7f, 0.3f, c.Lighter(0.3f), 10);
                m.Surface = ItemSurface.Glass;
                Prim.RoundBox(m, Xf.Move(x, 0.078f, 0f), seg * 0.96f, 0.075f, D * 0.86f, 0.55f, c, 12);
            }
            m.Surface = ItemSurface.Plain;
            foreach (float s in new[] { -1f, 1f }) Prim.RoundBox(m, Xf.Move(s * (L * 0.5f - 0.012f), 0.072f, 0f), 0.03f, 0.08f, D * 0.92f, 0.6f, body, 10);
        }

        /// <summary>
        /// A foot pump: a base plate, a hinged ribbed pedal over a chrome cylinder, a pressure gauge on the front and a
        /// hose with a brass chuck lying beside it. Colours: body, rubber (tread, hose), gauge face.
        /// </summary>
        private static void WsTirePump(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#C0392B"), rubber = a.C(1, "#1E1E20"), face = a.C(2, "#F2F0EA");
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(0f, 0.012f, 0f), 0.27f, 0.024f, 0.12f, 0.4f, body, 12);
            Xf pedal = Xf.Move(-0.12f, 0.035f, 0f) * Xf.RotZ(22f);
            Prim.RoundBox(m, pedal * Xf.Move(0.125f, 0.012f, 0f), 0.25f, 0.024f, 0.11f, 0.4f, body, 12);
            m.Surface = ItemSurface.Rubber;
            for (int i = 0; i < 6; i++) Prim.Box(m, pedal * Xf.Move(0.05f + i * 0.03f, 0.026f, 0f), 0.014f, 0.006f, 0.09f, rubber);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(-0.12f, 0.035f, -0.058f), new P3(-0.12f, 0.035f, 0.058f), 0.008f, 8, DarkSteel);
            Prim.Cylinder(m, Xf.Move(0.03f, 0.024f, 0f), 0.022f, 0.045f, 14, DarkSteel);
            Prim.Cylinder(m, Xf.Move(0.03f, 0.066f, 0f), 0.009f, 0.04f, 10, Steel);
            Xf gauge = Xf.Move(0.07f, 0.034f, 0.06f) * Xf.RotX(90f);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, gauge, new[] { 0.028f, 0.03f, 0.03f, 0.026f }, new[] { 0f, 0.004f, 0.014f, 0.016f }, 18, rubber.Lighter(0.12f), null, true, false);
            Prim.Disc(m, gauge, 0.025f, 0.0155f, 18, P3.Up, face);
            float y = 0.0158f;
            Prim.Quad(m, gauge, new P3(-0.0015f, y, -0.0015f), new P3(0.0015f, y, 0.0015f), new P3(0.0145f, y, -0.0125f), new P3(0.0125f, y, -0.0145f), P3.Up, new Rgba(0.75f, 0.12f, 0.1f));
            for (int i = 0; i < 7; i++)
            {
                float ang = (200f - i * 37f) * MathF.PI / 180f, c = MathF.Cos(ang), s = MathF.Sin(ang);
                Prim.Quad(m, gauge, new P3(c * 0.017f - s * 0.001f, y, -s * 0.017f - c * 0.001f), new P3(c * 0.017f + s * 0.001f, y, -s * 0.017f + c * 0.001f),
                    new P3(c * 0.022f + s * 0.001f, y, -s * 0.022f + c * 0.001f), new P3(c * 0.022f - s * 0.001f, y, -s * 0.022f - c * 0.001f), P3.Up, Black);
            }
            m.Surface = ItemSurface.Rubber;
            WsTube(m, Xf.Identity, new[] { new P3(-0.135f, 0.014f, 0.03f), new P3(-0.17f, 0.009f, 0.09f), new P3(-0.11f, 0.008f, 0.15f), new P3(0f, 0.008f, 0.16f), new P3(0.09f, 0.009f, 0.13f) },
                new[] { 0.007f }, 5, 8, rubber);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0.09f, 0.01f, 0.13f), new P3(0.128f, 0.01f, 0.114f), 0.01f, 10, Brass);
        }

        /// <summary>
        /// A chromed hood ornament: a swept comet rising from a small plinth with two backswept fins, about ten
        /// centimetres long, nose towards +Z (as it stands on a hood).
        /// </summary>
        private static void WsHoodOrnament(ItemMesh m, ShapeArgs a)
        {
            Rgba chrome = a.C(0, "#D8DCE0"), shade = a.C(1, "#8A8F96");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, 0.008f, -0.01f), 0.034f, 0.016f, 0.07f, 0.6f, shade, 12);
            Prim.RoundBox(m, Xf.Move(0f, 0.019f, -0.01f), 0.026f, 0.008f, 0.058f, 0.6f, chrome, 12);
            // The comet: thick at the root on the plinth, drawn forward and up to a fine point.
            WsTube(m, Xf.Identity, new[] { new P3(0f, 0.02f, -0.035f), new P3(0f, 0.04f, -0.012f), new P3(0f, 0.062f, 0.018f), new P3(0f, 0.074f, 0.05f), new P3(0f, 0.078f, 0.072f) },
                new[] { 0.011f, 0.012f, 0.009f, 0.005f, 0.0015f }, 5, 14, chrome);
            // Two fins swept back from the shoulders.
            foreach (float s in new[] { -1f, 1f })
            {
                Xf fin = Xf.Move(s * 0.01f, 0.05f, 0f) * Xf.RotY(s * 18f) * Xf.RotZ(s * -28f);
                Prim.RoundBox(m, fin * Xf.Move(s * 0.012f, 0f, -0.022f), 0.026f, 0.004f, 0.05f, 0.5f, chrome, 10);
            }
        }

        /// <summary>
        /// A glove compartment out of a dashboard: a box with its lid dropped open, papers inside, cup recesses on the
        /// lid and a latch. Colours: lid, box (a lighter lid by default), latch.
        /// </summary>
        private static void WsGloveBox(ItemMesh m, ShapeArgs a)
        {
            Rgba lid = a.C(0, "#26262A"), bin = a.C(1, WsHex(lid.Lighter(0.14f))), latch = a.C(2, "#B8BCC2");
            const float W = 0.36f, H = 0.17f, D = 0.2f, t = 0.008f;
            Rgba inside = bin.Darker(0.45f);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, t * 0.5f, 0f), W, t, D, inside);
            Prim.Box(m, Xf.Move(0f, H - t * 0.5f, 0f), W, t, D, bin);
            Prim.Box(m, Xf.Move(0f, H * 0.5f, -D * 0.5f + t * 0.5f), W, H, t, bin);
            foreach (float s in new[] { -1f, 1f }) Prim.Box(m, Xf.Move(s * (W * 0.5f - t * 0.5f), H * 0.5f, 0f), t, H, D, bin);
            WsDecalFront(m, Xf.Identity, -W * 0.5f + t, t, W * 0.5f - t, H - t, -D * 0.5f + t + 0.0005f, inside);
            Prim.Box(m, Xf.Move(0f, H - t * 0.5f, D * 0.5f - 0.004f), W + 0.01f, t + 0.004f, 0.012f, bin.Lighter(0.08f));
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(-0.03f, t + 0.006f, -0.01f) * Xf.RotY(8f), 0.2f, 0.012f, 0.13f, Paper);
            Prim.Box(m, Xf.Move(0.1f, t + 0.016f, 0.01f) * Xf.RotY(-20f), 0.1f, 0.01f, 0.065f, new Rgba(0.72f, 0.2f, 0.18f));
            Xf lidAt = Xf.Move(0f, 0.012f, D * 0.5f + 0.012f) * Xf.RotX(82f);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, lidAt * Xf.Move(0f, H * 0.5f, 0f), W + 0.02f, H + 0.01f, 0.024f, 0.35f, lid, 14);
            Prim.Box(m, lidAt * Xf.Move(0f, H * 0.5f, -0.0125f), W - 0.02f, H - 0.02f, 0.002f, bin);
            foreach (float x in new[] { -0.1f, 0.1f }) Prim.Disc(m, lidAt * Xf.Move(x, H * 0.45f, -0.0137f) * Xf.RotX(-90f), 0.032f, 0f, 16, P3.Up, inside);
            Prim.Box(m, lidAt * Xf.Move(0f, H * 0.82f, -0.0137f), 0.12f, 0.018f, 0.002f, inside);
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, lidAt * Xf.Move(0f, H + 0.004f, 0.004f), 0.09f, 0.012f, 0.02f, 0.5f, latch, 10);
        }

        // ---------------------------------------------------------------- smithing and workshop

        private static P3[] WsRect(float hx, float hz, float y) =>
            new[] { new P3(hx, y, hz), new P3(-hx, y, hz), new P3(-hx, y, -hz), new P3(hx, y, -hz) };

        /// <summary>
        /// A London-pattern anvil about 0.55 m long: footed base, waist, body with a polished face, hardy and pritchel
        /// holes over the heel, a step and a horn towards +X: P s (scale, 1, 0.4–1.5). Colours: iron, face.
        /// </summary>
        private static void WsAnvil(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.4f, 1.5f);
            Rgba iron = a.C(0, "#3D4045"), face = a.C(1, "#8E949B");
            m.Surface = ItemSurface.Metal;
            WsFacets(m, Xf.Identity, new List<P3[]>
            {
                WsRect(0.15f, 0.1f, 0f), WsRect(0.15f, 0.1f, 0.035f), WsRect(0.085f, 0.055f, 0.11f), WsRect(0.075f, 0.05f, 0.15f), WsRect(0.085f, 0.055f, 0.196f)
            }, iron);
            Prim.Extrude(m, Xf.Identity, new[] { -0.22f, 0.3f, 0.12f, 0.3f, 0.12f, 0.215f, 0.05f, 0.19f, -0.08f, 0.19f, -0.17f, 0.22f, -0.22f, 0.26f }, 0.11f, iron.Darker(0.08f), iron);
            Prim.Box(m, Xf.Move(0.1475f, 0.25f, 0f), 0.055f, 0.05f, 0.09f, iron);
            WsTube(m, Xf.Identity, new[] { new P3(0.165f, 0.237f, 0f), new P3(0.21f, 0.235f, 0f), new P3(0.25f, 0.23f, 0f), new P3(0.29f, 0.222f, 0f), new P3(0.33f, 0.214f, 0f) },
                new[] { 0.04f, 0.032f, 0.022f, 0.012f, 0.003f }, 3, 14, iron);
            Prim.Box(m, Xf.Move(-0.0475f, 0.3025f, 0f), 0.335f, 0.005f, 0.104f, face);
            WsDecalUp(m, Xf.Identity, -0.195f, -0.012f, -0.171f, 0.012f, 0.3052f, WsHole);
            Prim.Disc(m, Xf.Move(-0.145f, 0f, 0f), 0.0075f, 0.3052f, 10, P3.Up, WsHole);
            Rgba arch = iron.Darker(0.5f);
            foreach (float z in new[] { -1f, 1f })
                Prim.Quad(m, Xf.Identity, new P3(-0.09f, 0.0005f, z * 0.1005f), new P3(0.09f, 0.0005f, z * 0.1005f), new P3(0.06f, 0.028f, z * 0.1005f), new P3(-0.06f, 0.028f, z * 0.1005f), new P3(0f, 0f, z), arch);
            m.Transform(Xf.Scale(s));
        }

        /// <summary>
        /// Hand bellows lying flat: two pear-shaped wooden boards with handles, pleated leather between them, a metal
        /// nozzle towards +X and studs. Colours: wood, leather, metal.
        /// </summary>
        private static void WsBellows(ItemMesh m, ShapeArgs a)
        {
            Rgba wood = a.C(0, "#9C6B42"), leather = a.C(1, "#5A3A24"), metal = a.C(2, "#B8913E");
            const float cx = -0.07f, rb = 0.14f;
            var board = new List<float> { 0.2f, 0.035f };
            for (int i = 0; i <= 9; i++)
            {
                float ang = (62f + i * (166f - 62f) / 9f) * MathF.PI / 180f;
                board.Add(cx + rb * MathF.Cos(ang));
                board.Add(rb * MathF.Sin(ang));
            }
            board.AddRange(new[] { -0.33f, 0.024f, -0.35f, 0.012f, -0.35f, -0.012f, -0.33f, -0.024f });
            for (int i = 0; i <= 9; i++)
            {
                float ang = (194f + i * (298f - 194f) / 9f) * MathF.PI / 180f;
                board.Add(cx + rb * MathF.Cos(ang));
                board.Add(rb * MathF.Sin(ang));
            }
            board.Add(0.2f);
            board.Add(-0.035f);
            var body = new List<float> { 0.27f - 0.0f, -0.028f };
            for (int i = 0; i <= 16; i++)
            {
                float ang = (298f - i * (298f - 62f) / 16f) * MathF.PI / 180f;
                body.Add(rb * MathF.Cos(ang));
                body.Add(rb * MathF.Sin(ang));
            }
            body.Add(0.27f);
            body.Add(0.028f);
            float[] bo = board.ToArray();
            m.Surface = ItemSurface.Wood;
            WsFlatExtrude(m, Xf.Identity, bo, 0f, 0.018f, wood, wood.Darker(0.18f));
            WsFlatExtrude(m, Xf.Identity, bo, 0.1f, 0.018f, wood, wood.Darker(0.18f));
            m.Surface = ItemSurface.Leather;
            float[] ys = { 0.018f, 0.031f, 0.045f, 0.059f, 0.073f, 0.087f, 0.1f };
            float[] sc = { 0.9f, 0.97f, 0.84f, 0.97f, 0.84f, 0.97f, 0.9f };
            var cols = new Rgba[ys.Length];
            for (int i = 0; i < ys.Length; i++) cols[i] = sc[i] > 0.92f ? leather.Lighter(0.1f) : leather.Darker(0.25f);
            WsLoft(m, Xf.Move(cx, 0f, 0f), body.ToArray(), sc, sc, ys, cols, false, false);
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Move(0.17f, 0.059f, 0f) * Xf.RotZ(-90f), new[] { 0.034f, 0.034f, 0.02f, 0.011f, 0.008f }, new[] { 0f, 0.035f, 0.05f, 0.15f, 0.16f }, 14, metal);
            for (int i = 0; i < 11; i++)
            {
                float ang = (75f + i * (285f - 75f) / 10f) * MathF.PI / 180f;
                Prim.Sphere(m, Xf.Move(cx + rb * 0.86f * MathF.Cos(ang), 0.12f, rb * 0.86f * MathF.Sin(ang)), 0.0055f, metal, 6);
            }
            Prim.Cylinder(m, Xf.Move(cx, 0.118f, 0f), 0.028f, 0.004f, 16, metal);
        }

        /// <summary>
        /// A forged, unhandled blade lying flat: spine towards +Z, a bright ground bevel along the edge, a drop point and a
        /// darker tang: P l (blade length, 0.35 m, 0.1–0.9), curve (0 straight .. 1 strongly curved), tang (1, 0 = none).
        /// Colours: steel, edge bevel (lighter steel by default).
        /// </summary>
        private static void WsBladeBlank(ItemMesh m, ShapeArgs a)
        {
            float L = Math.Clamp(a.P("l", 0.35f), 0.1f, 0.9f), curve = Math.Clamp(a.P("curve", 0f), 0f, 1f);
            bool tang = a.P("tang", 1f) > 0.5f;
            Rgba steel = a.C(0, "#6B6F75"), edgeC = a.C(1, WsHex(steel.Lighter(0.42f))), scale = steel.Darker(0.32f);
            float w = 0.03f + 0.03f * L, t = 0.0035f + 0.0035f * L, tl = tang ? Math.Min(0.15f, 0.22f * L + 0.05f) : 0f;
            const int N = 18;
            var sec = new P3[N][];
            for (int i = 0; i < N; i++)
            {
                float f = i / (N - 1f), x = f * L, dz = curve * 0.22f * L * f * f;
                float g = f < 0.72f ? 0f : (f - 0.72f) / 0.28f;
                float zs = dz - w * 0.22f * g * g, width = Math.Max(0.0002f, w * (1f - 0.08f * f) * (1f - g * g));
                float ze = zs - width, zb = ze + width * 0.42f, th = t * (1f - 0.55f * f);
                sec[i] = new[] { new P3(x, th, zs), new P3(x, th, zb), new P3(x, th * 0.5f, ze), new P3(x, 0f, zb), new P3(x, 0f, zs) };
            }
            Rgba[] stripC = { steel, edgeC, edgeC, steel.Darker(0.1f), steel.Darker(0.12f) };
            m.Surface = ItemSurface.Metal;
            for (int k = 0; k < 5; k++)
            {
                int start = m.VertexCount;
                for (int i = 0; i < N; i++)
                {
                    P3 p0 = sec[i][k], p1 = sec[i][(k + 1) % 5];
                    P3 n;
                    switch (k)
                    {
                        case 0: n = P3.Up; break;
                        case 1: n = new P3(0f, Math.Abs(p0.Z - p1.Z), -(p0.Y - p1.Y)).Normalized(P3.Up); break;
                        case 2: n = new P3(0f, -Math.Abs(p0.Z - p1.Z), -(p0.Y - p1.Y)).Normalized(new P3(0f, -1f, 0f)); break;
                        case 3: n = new P3(0f, -1f, 0f); break;
                        default: n = P3.Forward; break;
                    }
                    m.Vertex(p0, n, stripC[k]);
                    m.Vertex(p1, n, stripC[k]);
                }
                for (int i = 0; i + 1 < N; i++)
                {
                    int q = start + i * 2;
                    m.Quad(q, q + 1, q + 3, q + 2);
                }
            }
            var baseRing = sec[0];
            int c0 = m.Vertex(new P3(0f, t * 0.5f, -w * 0.5f), new P3(-1f, 0f, 0f), scale);
            for (int k = 0; k < 5; k++)
            {
                int i0 = m.Vertex(baseRing[k], new P3(-1f, 0f, 0f), scale), i1 = m.Vertex(baseRing[(k + 1) % 5], new P3(-1f, 0f, 0f), scale);
                m.Tri(c0, i0, i1);
            }
            if (tang)
            {
                float zc = -w * 0.42f;
                WsFlatExtrude(m, Xf.Identity, new[] { 0.004f, zc + 0.21f * w, -tl * 0.85f, zc + 0.15f * w, -tl, zc + 0.1f * w, -tl, zc - 0.1f * w, -tl * 0.85f, zc - 0.15f * w, 0.004f, zc - 0.21f * w },
                    0f, t * 0.85f, scale, scale.Darker(0.1f));
                if (L < 0.4f)
                    foreach (float f in new[] { 0.3f, 0.65f }) Prim.Disc(m, Xf.Move(-tl * f, 0f, zc), 0.0028f, t * 0.85f + 0.0003f, 10, P3.Up, WsHole);
            }
            m.Transform(Xf.Move(-(L - tl) * 0.5f, 0f, w * 0.5f));
        }

        /// <summary>
        /// A forged tool head with an eye for its handle, lying flat: P kind (0 hammer, eye opening up; 1 axe on its
        /// cheek, edge towards +X; 2 pick; 3 hoe or spade blade with a socket towards +Z). Colours: metal, edge (lighter
        /// metal by default).
        /// </summary>
        private static void WsToolHead(ItemMesh m, ShapeArgs a)
        {
            int kind = WsKind(a, "kind", 3);
            Rgba metal = a.C(0, "#5E6166"), bright = a.C(1, WsHex(metal.Lighter(0.4f)));
            m.Surface = ItemSurface.Metal;
            switch (kind)
            {
                case 1:
                {
                    float[] body = { -0.035f, -0.026f, -0.03f, -0.031f, 0f, -0.032f, 0.03f, -0.028f, 0.06f, -0.034f, 0.09f, -0.05f, 0.11f, -0.066f,
                        0.11f, 0.058f, 0.09f, 0.044f, 0.06f, 0.03f, 0.03f, 0.026f, 0f, 0.032f, -0.03f, 0.031f, -0.035f, 0.026f };
                    float[] bit = { 0.11f, -0.066f, 0.125f, -0.078f, 0.133f, -0.045f, 0.137f, -0.015f, 0.137f, 0.015f, 0.133f, 0.045f, 0.125f, 0.07f, 0.11f, 0.058f };
                    WsTaperPlate(m, Xf.Identity, body, (x, z) => x <= 0f ? 0.03f : 0.03f - 0.018f * Math.Min(1f, x / 0.11f), metal, metal.Darker(0.15f));
                    WsTaperPlate(m, Xf.Identity, bit, (x, z) => 0.012f - 0.0095f * Math.Clamp((x - 0.11f) / 0.027f, 0f, 1f), bright, bright.Darker(0.2f));
                    WsDecalFront(m, Xf.Identity, -0.027f, 0.006f, -0.005f, 0.024f, 0.0325f, WsHole);
                    break;
                }
                case 2:
                {
                    var path = new P3[9];
                    var rad = new float[9];
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -0.24f + 0.06f * i, u = x / 0.24f;
                        rad[i] = i == 0 ? 0.002f : 0.005f + 0.011f * (1f - Math.Abs(u));
                        path[i] = new P3(x, Math.Max(rad[i], 0.005f), -0.05f * (1f - u * u));
                    }
                    rad[8] = 0.006f;
                    Prim.Tube(m, Xf.Identity, path, rad, 10, metal);
                    Prim.Box(m, Xf.Move(0.245f, 0.004f, 0f), 0.03f, 0.006f, 0.024f, bright);
                    Prim.RoundBox(m, Xf.Move(0f, 0.019f, -0.05f), 0.05f, 0.038f, 0.044f, 0.4f, metal, 12);
                    WsDecalFront(m, Xf.Identity, -0.011f, 0.009f, 0.011f, 0.029f, -0.0275f, WsHole);
                    break;
                }
                case 3:
                {
                    float[] blade = { -0.1f, 0.02f, 0.1f, 0.02f, 0.102f, -0.06f, 0.095f, -0.15f, 0.07f, -0.2f, 0.035f, -0.23f, 0f, -0.24f, -0.035f, -0.23f, -0.07f, -0.2f, -0.095f, -0.15f, -0.102f, -0.06f };
                    WsFlatExtrude(m, Xf.Identity, blade, 0f, 0.004f, metal, metal.Darker(0.15f));
                    WsFlatExtrude(m, Xf.Identity, new[] { -0.02f, 0.02f, 0.02f, 0.02f, 0.006f, -0.14f, -0.006f, -0.14f }, 0.004f, 0.005f, metal.Lighter(0.08f), metal);
                    foreach (float s in new[] { -1f, 1f }) Prim.Box(m, Xf.Move(s * 0.058f, 0.007f, 0.011f), 0.075f, 0.006f, 0.018f, bright);
                    WsDecalUp(m, Xf.Identity, -0.07f, -0.215f, 0.07f, -0.2f, 0.0042f, bright);
                    Xf sock = Xf.Move(0f, 0.021f, 0f) * Xf.RotX(90f);
                    Rgba dark = WsHole;
                    new Profile().At(0.012f, -0.02f, metal).At(0.021f, 0.03f, metal).At(0.02f, 0.15f, metal).Crease(metal.Darker(0.4f)).At(0.016f, 0.15f, metal.Darker(0.4f)).At(0.016f, 0.125f, dark)
                        .Lathe(m, sock, 14, false, false);
                    Prim.Disc(m, sock, 0.016f, 0.125f, 14, P3.Up, dark);
                    break;
                }
                default:
                {
                    Prim.RoundBox(m, Xf.Move(-0.005f, 0.015f, 0f), 0.075f, 0.03f, 0.03f, 0.3f, metal, 12);
                    Prim.RoundBox(m, Xf.Move(0f, 0.015f, 0f), 0.036f, 0.03f, 0.036f, 0.4f, metal, 12);
                    Xf face = Xf.Move(0.03f, 0.0165f, 0f) * Xf.RotZ(-90f);
                    Prim.Lathe(m, face, new[] { 0.015f, 0.0165f, 0.0165f, 0.014f }, new[] { 0f, 0.008f, 0.026f, 0.03f }, 16, metal);
                    Prim.Disc(m, face, 0.0139f, 0.0302f, 16, P3.Up, bright);
                    WsFlatExtrude(m, Xf.Identity, new[] { -0.04f, -0.015f, -0.066f, -0.004f, -0.066f, 0.004f, -0.04f, 0.015f }, 0.001f, 0.028f, metal, metal.Darker(0.1f));
                    WsOvalUp(m, Xf.Identity, 0f, 0.0302f, 0f, 0.011f, 0.007f, WsHole);
                    break;
                }
            }
        }

        /// <summary>
        /// An open casting or forming mould: P kind (0 ingot, 1 bar (two channels), 2 brick or tile frame, 3 sheet),
        /// wood (1 wooden, 0 fired clay; by default a frame for kind 2, else wood when colour 0 is a warm brown).
        /// Colours: clay or wood.
        /// </summary>
        private static void WsMould(ItemMesh m, ShapeArgs a)
        {
            int kind = WsKind(a, "kind", 3);
            Rgba c = a.C(0, "#B0623A");
            float woodP = a.P("wood", -1f);
            bool wood = woodP >= 0f ? woodP > 0.5f : kind == 2 || c.G / Math.Max(0.01f, c.R) > 0.64f;
            m.Surface = wood ? ItemSurface.Wood : ItemSurface.Stone;
            Rgba inside = wood ? c.Darker(0.3f) : c.Darker(0.55f);
            switch (kind)
            {
                case 1:
                    WsCavityBlock(m, Xf.Identity, 0.32f, 0.06f, 0.13f, new[] { new[] { -0.14f, -0.048f, 0.14f, -0.012f }, new[] { -0.14f, 0.012f, 0.14f, 0.048f } }, 0.035f, 0.006f, c, inside);
                    break;
                case 2:
                    foreach (float z in new[] { -0.075f, 0.075f })
                    {
                        Prim.Box(m, Xf.Move(0f, 0.035f, z), 0.48f, 0.07f, 0.02f, c);
                        foreach (float x in new[] { -0.28f, 0.28f }) Prim.Box(m, Xf.Move(x, 0.02f, z), 0.08f, 0.04f, 0.02f, c.Darker(0.05f));
                    }
                    foreach (float x in new[] { -0.23f, 0f, 0.23f }) Prim.Box(m, Xf.Move(x, 0.034f, 0f), 0.02f, 0.068f, 0.13f, c.Darker(0.1f));
                    m.Surface = ItemSurface.Metal;
                    foreach (float x in new[] { -0.23f, 0f, 0.23f })
                        foreach (float y in new[] { 0.018f, 0.05f })
                            Prim.Disc(m, Xf.Move(x, y, 0.0855f) * Xf.RotX(90f), 0.0032f, 0f, 8, P3.Up, DarkSteel);
                    break;
                case 3:
                    WsCavityBlock(m, Xf.Identity, 0.32f, 0.04f, 0.24f, new[] { new[] { -0.14f, -0.1f, 0.14f, 0.1f } }, 0.016f, 0.004f, c, inside);
                    break;
                default:
                    WsCavityBlock(m, Xf.Identity, 0.22f, 0.07f, 0.13f, new[] { new[] { -0.08f, -0.036f, 0.08f, 0.036f } }, 0.045f, 0.014f, c, inside);
                    break;
            }
        }

        /// <summary>
        /// A clay crucible, sooty at the foot, with a pouring lip and metal in it: P s (scale, 1 = 0.15 m tall, 0.3–2),
        /// fill (0.55, 0 = empty). Colours: clay, contents.
        /// </summary>
        private static void WsCrucible(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.3f, 2f), h = 0.15f * s, rt = 0.06f * s, rb = 0.042f * s, wall = 0.008f * s;
            float fill = Math.Clamp(a.P("fill", 0.55f), 0f, 0.9f);
            Rgba clay = a.C(0, "#B0623A"), metal = a.C(1, "#5E6166");
            Rgba soot = clay.Darker(0.6f), mid = clay.Darker(0.25f), inside = clay.Darker(0.4f);
            m.Surface = ItemSurface.Stone;
            new Profile().At(rb * 0.9f, 0f, soot).At(rb, h * 0.05f, soot).At(rb * 1.12f, h * 0.35f, mid).At(rt * 0.98f, h * 0.85f, clay).At(rt, h, clay)
                .At(rt - wall * 0.5f, h + wall * 0.35f, clay).At(rt - wall, h, inside).At(rb * 1.12f - wall, h * 0.35f, inside).At(rb * 0.8f, h * 0.12f, inside.Darker(0.2f))
                .At(0.0001f, h * 0.11f, inside.Darker(0.2f))
                .Lathe(m, Xf.Identity, 24, true, false);
            Prim.Extrude(m, Xf.Identity, new[] { rt - 0.012f * s, h - 0.012f * s, rt + 0.014f * s, h + 0.005f * s, rt - 0.008f * s, h + 0.003f * s }, 0.024f * s, clay, clay.Darker(0.1f));
            if (fill <= 0f) return;
            float y = h * Math.Max(0.2f, fill);
            float ri = y < h * 0.35f ? WsLerp(rb * 0.8f, rb * 1.12f - wall, (y - h * 0.12f) / (h * 0.23f)) : WsLerp(rb * 1.12f - wall, rt - wall, (y - h * 0.35f) / (h * 0.65f));
            m.Surface = ItemSurface.Metal;
            Prim.Disc(m, Xf.Identity, ri * 0.99f, y, 20, P3.Up, metal);
            for (int i = 0; i < 4; i++)
            {
                float ang = (i * 97f + 20f) * MathF.PI / 180f, d = ri * (0.25f + 0.12f * i);
                Prim.RoundBox(m, Xf.Move(MathF.Cos(ang) * d, y + ri * 0.08f, MathF.Sin(ang) * d) * Xf.RotY(i * 41f) * Xf.RotZ(i * 17f), ri * 0.45f, ri * 0.25f, ri * 0.3f, 0.3f, metal.Lighter(0.12f), 8);
            }
        }

        /// <summary>
        /// A circular saw blade lying flat, with hooked teeth and carbide tips, expansion slots and an arbor hole: P r
        /// (0.125 m, 0.05–0.3), teeth (24, 8–80). Colours: steel, tips, optional body paint.
        /// </summary>
        private static void WsSawblade(ItemMesh m, ShapeArgs a)
        {
            float R = Math.Clamp(a.P("r", 0.125f), 0.05f, 0.3f), t = 0.0025f;
            int teeth = (int)Math.Clamp(MathF.Round(a.P("teeth", 24f)), 8f, 80f);
            Rgba steel = a.C(0, "#8A8F96"), tips = a.C(1, "#C8CCD2");
            string paintHex = a.Art.Color(2, null);
            var xz = new List<float>();
            float step = 2f * MathF.PI / teeth;
            void Pt(float r, float ang)
            {
                xz.Add(r * MathF.Cos(ang));
                xz.Add(r * MathF.Sin(ang));
            }
            for (int i = 0; i < teeth; i++)
            {
                float a0 = i * step;
                Pt(R * 0.87f, a0);
                Pt(R * 0.95f, a0 + 0.45f * step);
                Pt(R, a0 + 0.8f * step);
                Pt(R * 0.9f, a0 + 0.86f * step);
            }
            m.Surface = ItemSurface.Metal;
            WsFlatExtrude(m, Xf.Identity, xz.ToArray(), 0f, t, steel, steel.Darker(0.25f));
            if (paintHex != null)
            {
                m.Surface = ItemSurface.Painted;
                Prim.Lathe(m, Xf.Identity, new[] { R * 0.78f, R * 0.36f }, new[] { t + 0.0003f, t + 0.0003f }, 32, a.C(2, paintHex), null, false, false);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { R * 0.32f, R * 0.14f }, new[] { t + 0.0002f, t + 0.0007f }, 24, steel.Lighter(0.25f), null, false, false);
            Prim.Disc(m, Xf.Identity, R * 0.13f, t + 0.0009f, 18, P3.Up, WsHole);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f + 20f, rad = ang * MathF.PI / 180f;
                Xf slot = Xf.Move(0f, t + 0.0005f, 0f) * Xf.RotY(-ang);
                WsDecalUp(m, slot, R * 0.74f, -0.0008f, R * 0.88f, 0.0008f, 0f, WsHole);
                Prim.Disc(m, slot * Xf.Move(R * 0.74f, 0f, 0f), 0.0022f, 0.0001f, 8, P3.Up, WsHole);
            }
            for (int i = 0; i < teeth; i++)
            {
                float ang = (i + 0.76f) * 360f / teeth, rad = ang * MathF.PI / 180f;
                Prim.Box(m, Xf.Move(MathF.Cos(rad) * R * 0.98f, t * 0.5f, MathF.Sin(rad) * R * 0.98f) * Xf.RotY(-ang), R * 0.05f, t * 1.7f, step * R * 0.32f, tips);
            }
        }

        /// <summary>
        /// A gas cylinder: a propane bottle with a foot ring and a valve guard collar when short, a tall seamless bottle
        /// otherwise, with a valve, outlet and hand wheel: P h (0.45 m, 0.2–1), r (radius, from h). Colours: body, collar and
        /// foot ring, valve.
        /// </summary>
        private static void WsGasBottle(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.45f), 0.2f, 1f);
            float r = Math.Clamp(a.P("r", h < 0.5f ? h * 0.33f : Math.Max(0.1f, 0.165f - (h - 0.5f) * 0.15f)), 0.04f, 0.2f);
            Rgba body = a.C(0, "#C0392B"), collar = a.C(1, "#5E6166"), valve = a.C(2, "#C9A227");
            bool squat = h < 0.6f;
            m.Surface = ItemSurface.Painted;
            WsBandedLathe(m, Xf.Identity, new[] { r * 0.55f, r * 0.85f, r * 0.98f, r, r, r * 0.95f, r * 0.78f, r * 0.5f, r * 0.2f },
                new[] { h * 0.05f, h * 0.07f, h * 0.12f, h * 0.16f, h * 0.76f, h * 0.82f, h * 0.88f, h * 0.92f, h * 0.935f }, 24, body,
                squat ? new[] { h * 0.485f, h * 0.495f } : new[] { h * 0.8f, h * 0.935f }, new[] { squat ? body.Darker(0.25f) : collar });
            m.Surface = ItemSurface.Metal;
            Rgba inner = collar.Darker(0.35f);
            new Profile().At(r * 0.86f, 0f, collar).At(r * 0.86f, h * 0.075f, collar).Crease(collar).At(r * 0.8f, h * 0.075f, collar).Crease(inner).At(r * 0.8f, 0f, inner)
                .Lathe(m, Xf.Identity, 24, false, false);
            if (squat)
            {
                float y0 = h * 0.885f, y1 = h * 1.08f, rc = r * 0.56f;
                new Profile().At(rc, y0, collar).At(rc, y1 - 0.004f, collar).At(rc - 0.004f, y1, collar).Crease(inner).At(rc - 0.008f, y1 - 0.004f, inner).At(rc - 0.008f, y0 + 0.01f, inner)
                    .Lathe(m, Xf.Identity, 24, false, false);
                m.Surface = ItemSurface.Plain;
                foreach (float ang in new[] { 90f, 270f }) WsBand(m, Xf.Identity, rc + 0.0008f, ang - 24f, ang + 24f, h * 0.985f, h * 1.045f, 5, Black);
            }
            m.Surface = ItemSurface.Metal;
            float yv = h * 0.93f, k = Math.Clamp(r / 0.15f, 0.6f, 1.2f);
            Prim.Cylinder(m, Xf.Move(0f, yv, 0f), 0.017f * k, 0.05f * k, 12, valve);
            Prim.Rod(m, Xf.Identity, new P3(0f, yv + 0.03f * k, 0f), new P3(0.036f * k, yv + 0.03f * k, 0f), 0.009f * k, 10, valve);
            Prim.Rod(m, Xf.Identity, new P3(0f, yv + 0.05f * k, 0f), new P3(0f, yv + 0.066f * k, 0f), 0.004f * k, 6, Steel);
            m.Surface = ItemSurface.Plain;
            Xf wheel = Xf.Move(0f, yv + 0.066f * k, 0f);
            Prim.Torus(m, wheel, 0.026f * k, 0.005f * k, 16, 6, collar);
            foreach (float ang in new[] { 0f, 60f, 120f }) Prim.Box(m, wheel * Xf.RotY(ang), 0.05f * k, 0.004f * k, 0.005f * k, collar);
        }

        // ---------------------------------------------------------------- animal parts

        /// <summary>
        /// Stands a head built snout +X, top +Y on its neck on y = 0, centred, with the face turned half to +Z: from there both
        /// eyes, ears and horns show, and one animal is told from another.
        /// </summary>
        private static void WsStandHead(ItemMesh m)
        {
            m.Transform(Xf.RotY(-20f));
            m.Bounds(out P3 mn, out P3 mx);
            m.Transform(Xf.Move(-(mn.X + mx.X) * 0.5f, -mn.Y, -(mn.Z + mx.Z) * 0.5f));
        }

        /// <summary>
        /// A stylised animal head standing on its neck, closed with smooth hide: P kind (0 cow or bull, 1 deer, 2 pig,
        /// 3 sheep, 4 rabbit, 5 chicken or other fowl, 6 raccoon), horns (1; 0 hides horns, antlers or tusks), size (a raccoon's,
        /// 1 = an adult), face (cattle: 0 as the hide, 1 a white blaze, 2 all white). Colours: hide, nose or beak, horn or antler.
        /// </summary>
        private static void WsAnimalHead(ItemMesh m, ShapeArgs a)
        {
            int kind = WsKind(a, "kind", 6);
            Rgba hide = a.C(0, kind == 6 ? "#7E7A74" : kind == 3 ? "#D9CFB8" : kind == 5 ? "#E8C08E" : kind == 2 ? "#E3B5A4" : "#8A6A4A");
            Rgba nose = a.C(1, kind == 5 ? "#E0A030" : kind == 2 ? "#D98C86" : "#3A2A24"), horn = a.C(2, kind == 1 ? "#B9A27E" : "#D9CBB0");
            bool horns = a.P("horns", 1f) > 0.5f;
            Rgba eye = new Rgba(0.05f, 0.04f, 0.04f), neck = hide.Darker(0.08f);
            void Eyes(float x, float y, float z, float r)
            {
                m.Surface = ItemSurface.Plain;
                foreach (float s in new[] { -1f, 1f }) Prim.Sphere(m, Xf.Move(x, y, s * z), r, eye, 10);
                m.Surface = ItemSurface.Matte;
            }
            m.Surface = ItemSurface.Matte;
            switch (kind)
            {
                case 1:
                    Prim.Ellipsoid(m, Xf.Move(0f, 0.02f, 0f), 0.09f, 0.08f, 0.07f, hide, 16);
                    Prim.Ellipsoid(m, Xf.Move(0.12f, -0.03f, 0f) * Xf.RotZ(-12f), 0.12f, 0.05f, 0.045f, hide, 16, u => u.X > 0.55f ? hide.Lighter(0.35f) : hide);
                    Prim.Ellipsoid(m, Xf.Move(-0.1f, -0.05f, 0f), 0.08f, 0.1f, 0.075f, neck, 14);
                    foreach (float s in new[] { -1f, 1f })
                        Prim.Ellipsoid(m, Xf.Move(-0.03f, 0.08f, s * 0.07f) * Xf.RotX(-s * 35f), 0.035f, 0.012f, 0.085f, hide.Darker(0.06f), 12);
                    m.Surface = ItemSurface.Leather;
                    Prim.Ellipsoid(m, Xf.Move(0.232f, -0.055f, 0f), 0.022f, 0.026f, 0.03f, nose, 12);
                    Eyes(0.045f, 0.03f, 0.058f, 0.014f);
                    if (horns)
                    {
                        m.Surface = ItemSurface.Plain;
                        foreach (float s in new[] { -1f, 1f })
                        {
                            WsTube(m, Xf.Identity, new[] { new P3(-0.04f, 0.075f, s * 0.03f), new P3(-0.06f, 0.16f, s * 0.07f), new P3(-0.06f, 0.25f, s * 0.1f), new P3(-0.02f, 0.33f, s * 0.11f), new P3(0.03f, 0.38f, s * 0.1f) },
                                new[] { 0.013f, 0.011f, 0.009f, 0.007f, 0.003f }, 3, 8, horn);
                            WsTube(m, Xf.Identity, new[] { new P3(-0.045f, 0.1f, s * 0.04f), new P3(0f, 0.12f, s * 0.05f), new P3(0.03f, 0.14f, s * 0.06f) }, new[] { 0.007f, 0.004f, 0.002f }, 2, 6, horn);
                            WsTube(m, Xf.Identity, new[] { new P3(-0.06f, 0.2f, s * 0.085f), new P3(-0.02f, 0.23f, s * 0.09f), new P3(0.02f, 0.27f, s * 0.1f) }, new[] { 0.007f, 0.004f, 0.002f }, 2, 6, horn);
                        }
                    }
                    break;
                case 2:
                {
                    Prim.Ellipsoid(m, Xf.Move(0f, 0.02f, 0f), 0.13f, 0.12f, 0.11f, hide, 16);
                    Prim.Ellipsoid(m, Xf.Move(-0.12f, -0.03f, 0f), 0.1f, 0.13f, 0.12f, neck, 14);
                    Xf snout = Xf.Move(0.08f, -0.03f, 0f) * Xf.RotZ(-90f);
                    Prim.Lathe(m, snout, new[] { 0.075f, 0.07f, 0.06f, 0.055f }, new[] { 0f, 0.08f, 0.15f, 0.17f }, 18, hide, null, false, false);
                    m.Surface = ItemSurface.Leather;
                    Prim.Lathe(m, snout * Xf.Move(0f, 0.165f, 0f), new[] { 0.056f, 0.057f }, new[] { 0f, 0.012f }, 18, nose, null, false, true);
                    foreach (float s in new[] { -1f, 1f }) Prim.Disc(m, snout * Xf.Move(0f, 0f, s * 0.02f) * Xf.Scale(0.014f, 1f, 0.009f), 1f, 0.1775f, 10, P3.Up, nose.Darker(0.6f));
                    m.Surface = ItemSurface.Matte;
                    foreach (float s in new[] { -1f, 1f })
                        Prim.Ellipsoid(m, Xf.Move(0f, 0.1f, s * 0.075f) * Xf.RotZ(-35f) * Xf.RotX(-s * 20f), 0.075f, 0.015f, 0.05f, hide.Darker(0.06f), 12);
                    Eyes(0.085f, 0.045f, 0.082f, 0.012f);
                    if (horns)
                    {
                        m.Surface = ItemSurface.Plain;
                        foreach (float s in new[] { -1f, 1f })
                            WsTube(m, Xf.Identity, new[] { new P3(0.2f, -0.07f, s * 0.05f), new P3(0.22f, -0.04f, s * 0.07f), new P3(0.215f, -0.01f, s * 0.075f) }, new[] { 0.008f, 0.005f, 0.0015f }, 3, 8, horn);
                    }
                    break;
                }
                case 3:
                {
                    Rgba face = hide.Darker(0.14f);
                    Prim.Ellipsoid(m, Xf.Move(0f, 0.01f, 0f), 0.1f, 0.09f, 0.08f, face, 16);
                    Prim.Ellipsoid(m, Xf.Move(0.11f, -0.045f, 0f) * Xf.RotZ(-18f), 0.1f, 0.06f, 0.05f, face, 16);
                    m.Surface = ItemSurface.Leather;
                    Prim.Ellipsoid(m, Xf.Move(0.19f, -0.075f, 0f), 0.02f, 0.025f, 0.035f, nose, 12);
                    m.Surface = ItemSurface.Knit;
                    Prim.Ellipsoid(m, Xf.Move(-0.04f, 0.06f, 0f), 0.1f, 0.07f, 0.09f, hide.Lighter(0.08f), 14);
                    Prim.Ellipsoid(m, Xf.Move(-0.12f, -0.04f, 0f), 0.1f, 0.12f, 0.1f, hide, 14);
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * 60f * MathF.PI / 180f;
                        Prim.Sphere(m, Xf.Move(-0.04f + 0.05f * MathF.Cos(ang), 0.1f, 0.05f * MathF.Sin(ang)), 0.03f, hide.Lighter(0.12f), 8);
                    }
                    m.Surface = ItemSurface.Matte;
                    foreach (float s in new[] { -1f, 1f }) Prim.Ellipsoid(m, Xf.Move(-0.01f, 0f, s * 0.1f) * Xf.RotX(s * 10f), 0.035f, 0.012f, 0.06f, face, 12);
                    Eyes(0.05f, 0.025f, 0.066f, 0.013f);
                    if (horns)
                    {
                        m.Surface = ItemSurface.Plain;
                        foreach (float s in new[] { -1f, 1f })
                        {
                            var pts = new P3[12];
                            for (int i = 0; i < 12; i++)
                            {
                                float t = i / 11f, th = (70f + 330f * t) * MathF.PI / 180f, rr = 0.08f - 0.045f * t;
                                pts[i] = new P3(-0.03f + rr * MathF.Cos(th), rr * MathF.Sin(th), s * (0.085f + 0.04f * t));
                            }
                            WsTube(m, Xf.Identity, pts, new[] { 0.026f, 0.009f }, 2, 8, horn);
                        }
                    }
                    break;
                }
                case 4:
                    Prim.Ellipsoid(m, Xf.Move(0f, 0.01f, 0f), 0.05f, 0.045f, 0.04f, hide, 16);
                    Prim.Ellipsoid(m, Xf.Move(0.045f, -0.012f, 0f), 0.035f, 0.03f, 0.032f, hide.Lighter(0.06f), 14);
                    Prim.Ellipsoid(m, Xf.Move(-0.045f, -0.02f, 0f), 0.04f, 0.045f, 0.04f, neck, 12);
                    // The ears stand up and apart, their hollows to the front: they are what makes it a rabbit.
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Xf ear = Xf.Move(-0.012f, 0.045f, s * 0.018f) * Xf.RotX(s * 17f) * Xf.RotZ(8f);
                        Prim.Ellipsoid(m, ear * Xf.Move(0f, 0.06f, 0f), 0.009f, 0.074f, 0.022f, hide, 14);
                        Prim.Ellipsoid(m, ear * Xf.Move(0.006f, 0.06f, 0f), 0.006f, 0.058f, 0.014f, Mix(hide, nose, 0.35f).Lighter(0.25f), 12);
                        // Pale cheeks under the eyes.
                        Prim.Ellipsoid(m, Xf.Move(0.052f, -0.022f, s * 0.013f), 0.026f, 0.017f, 0.017f, hide.Lighter(0.3f), 12);
                    }
                    m.Surface = ItemSurface.Leather;
                    Prim.Ellipsoid(m, Xf.Move(0.078f, -0.004f, 0f), 0.008f, 0.007f, 0.01f, nose, 10);
                    Eyes(0.012f, 0.02f, 0.034f, 0.009f);
                    break;
                case 5:
                {
                    Rgba comb = new Rgba(0.78f, 0.19f, 0.16f);
                    Prim.Ellipsoid(m, Xf.Identity, 0.035f, 0.032f, 0.027f, hide, 16);
                    Prim.Ellipsoid(m, Xf.Move(-0.03f, -0.03f, 0f), 0.035f, 0.045f, 0.03f, hide.Darker(0.05f), 14);
                    m.Surface = ItemSurface.Plain;
                    Prim.Lathe(m, Xf.Move(0.028f, -0.004f, 0f) * Xf.RotZ(-96f), new[] { 0.011f, 0.008f, 0.0005f }, new[] { 0f, 0.018f, 0.034f }, 12, nose);
                    m.Surface = ItemSurface.Leather;
                    for (int i = 0; i < 5; i++)
                        Prim.Ellipsoid(m, Xf.Move(0.02f - i * 0.011f, 0.03f + 0.006f * MathF.Sin(i * 0.9f + 0.5f), 0f), 0.009f, 0.012f - 0.001f * Math.Abs(i - 2), 0.004f, comb, 10);
                    foreach (float s in new[] { -1f, 1f }) Prim.Ellipsoid(m, Xf.Move(0.022f, -0.03f, s * 0.005f), 0.008f, 0.014f, 0.005f, comb, 10);
                    Eyes(0.01f, 0.008f, 0.024f, 0.0055f);
                    break;
                }
                case 6:
                {
                    // A raccoon: a grey head with a pointed, pale muzzle, the black mask across the eyes under white brows,
                    // round ears rimmed white.
                    Rgba white = new Rgba(0.88f, 0.86f, 0.82f), mask = new Rgba(0.08f, 0.07f, 0.07f);
                    Prim.Ellipsoid(m, Xf.Move(0f, 0.01f, 0f), 0.06f, 0.05f, 0.055f, hide, 16);
                    Prim.Ellipsoid(m, Xf.Move(0.065f, -0.015f, 0f) * Xf.RotZ(-10f), 0.05f, 0.026f, 0.027f, hide.Lighter(0.1f), 14, u => u.X > 0.45f ? white : hide.Lighter(0.1f));
                    Prim.Ellipsoid(m, Xf.Move(-0.05f, -0.02f, 0f), 0.045f, 0.05f, 0.05f, neck, 12);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Prim.Ellipsoid(m, Xf.Move(0.038f, 0.012f, s * 0.034f) * Xf.RotY(s * 25f), 0.028f, 0.014f, 0.02f, mask, 12);
                        Prim.Ellipsoid(m, Xf.Move(0.03f, 0.031f, s * 0.03f), 0.022f, 0.008f, 0.017f, white, 10);
                        Prim.Ellipsoid(m, Xf.Move(-0.025f, 0.055f, s * 0.035f) * Xf.RotX(-s * 20f), 0.018f, 0.022f, 0.008f, hide.Darker(0.15f), 10);
                        Prim.Ellipsoid(m, Xf.Move(-0.024f, 0.058f, s * 0.04f) * Xf.RotX(-s * 20f), 0.014f, 0.018f, 0.004f, white, 8);
                    }
                    m.Surface = ItemSurface.Leather;
                    Prim.Ellipsoid(m, Xf.Move(0.114f, -0.022f, 0f), 0.008f, 0.007f, 0.009f, nose, 10);
                    Eyes(0.045f, 0.016f, 0.05f, 0.0075f);
                    m.Transform(Xf.Scale(Math.Clamp(a.P("size", 1f), 0.4f, 1.4f)));
                    break;
                }
                default:
                {
                    int face = WsKind(a, "face", 2);
                    Rgba white = new Rgba(0.9f, 0.87f, 0.8f);
                    // The unit sphere's X points along the snout: a blaze runs down its top, a white face covers its front.
                    Func<P3, Rgba> brow = face == 0 ? null : u => u.X > 0.1f && (face == 2 ? u.X > 0.45f : Math.Abs(u.Z) < 0.3f) ? white : hide;
                    Func<P3, Rgba> bridge = face == 0 ? null : u => face == 2 || Math.Abs(u.Z) < 0.42f && u.Y > 0f ? white : hide;
                    Prim.Ellipsoid(m, Xf.Move(-0.02f, 0.02f, 0f), 0.17f, 0.15f, 0.125f, hide, face == 0 ? 16 : 32, brow);
                    Prim.Ellipsoid(m, Xf.Move(0.19f, -0.06f, 0f) * Xf.RotZ(-14f), 0.18f, 0.105f, 0.095f, hide, face == 0 ? 16 : 32, bridge);
                    Prim.Ellipsoid(m, Xf.Move(-0.17f, -0.07f, 0f), 0.12f, 0.16f, 0.13f, neck, 14);
                    foreach (float s in new[] { -1f, 1f }) Prim.Ellipsoid(m, Xf.Move(-0.05f, 0.07f, s * 0.16f) * Xf.RotX(s * 20f), 0.055f, 0.025f, 0.1f, hide.Darker(0.1f), 12);
                    m.Surface = ItemSurface.Leather;
                    Prim.Ellipsoid(m, Xf.Move(0.345f, -0.105f, 0f) * Xf.RotZ(-14f), 0.045f, 0.075f, 0.09f, nose, 14);
                    foreach (float s in new[] { -1f, 1f }) Prim.Ellipsoid(m, Xf.Move(0.385f, -0.105f, s * 0.04f), 0.012f, 0.02f, 0.013f, nose.Darker(0.6f), 8);
                    Eyes(0.07f, 0.05f, 0.1f, 0.022f);
                    if (horns)
                    {
                        m.Surface = ItemSurface.Plain;
                        foreach (float s in new[] { -1f, 1f })
                            WsTube(m, Xf.Identity, new[] { new P3(-0.09f, 0.13f, s * 0.08f), new P3(-0.08f, 0.15f, s * 0.19f), new P3(-0.03f, 0.21f, s * 0.25f), new P3(0.03f, 0.27f, s * 0.26f) },
                                new[] { 0.034f, 0.027f, 0.017f, 0.005f }, 4, 10, horn);
                    }
                    break;
                }
            }
            WsStandHead(m);
        }

        /// <summary>
        /// A bleached animal skull lying on its jaw, snout towards +Z, with dark eye sockets and nasal opening: P kind
        /// (0 cow or bull, 1 deer, 2 pig, 3 sheep, 4 rabbit, 5 bird, 6 small rodent), horns (1; 0 hides horns, antlers and
        /// tusks). Colours: bone, (unused), horn or antler.
        /// </summary>
        private static void WsSkull(ItemMesh m, ShapeArgs a)
        {
            int kind = WsKind(a, "kind", 6);
            Rgba bone = a.C(0, "#E3D9C1"), hornC = a.C(2, kind == 1 ? "#B9A27E" : kind == 3 ? "#C8B896" : "#8C7A62");
            Rgba hole = new Rgba(0.17f, 0.13f, 0.1f), toothC = bone.Lighter(0.3f);
            bool horns = a.P("horns", 1f) > 0.5f, bird = kind == 5;
            float[] Ls = { 0.5f, 0.28f, 0.32f, 0.25f, 0.08f, 0.055f, 0.05f }, Ws = { 0.22f, 0.11f, 0.15f, 0.12f, 0.04f, 0.034f, 0.026f };
            float[] Hs = { 0.15f, 0.09f, 0.12f, 0.1f, 0.034f, 0.03f, 0.02f }, tips = { 0.32f, 0.18f, 0.16f, 0.2f, 0.2f, 0.2f, 0.22f }, orbs = { 0.13f, 0.15f, 0.12f, 0.15f, 0.2f, 0.24f, 0.16f };
            float L = Ls[kind], W = Ws[kind], H = Hs[kind], tip = tips[kind], orb = orbs[kind];
            float cr = bird ? 0.42f : kind >= 4 ? 0.36f : 0.28f;
            m.Surface = ItemSurface.Matte;
            Prim.Ellipsoid(m, Xf.Move(0f, H * 0.5f, -L * (0.5f - cr)), W * 0.5f, H * 0.5f, L * cr, bone, 16);
            if (bird)
            {
                Prim.Lathe(m, Xf.Move(0f, H * 0.38f, L * 0.1f) * Xf.RotX(86f), new[] { W * 0.24f, W * 0.15f, 0.0005f }, new[] { 0f, L * 0.22f, L * 0.42f }, 12, bone.Darker(0.05f));
                Prim.Ellipsoid(m, Xf.Move(0f, H * 0.5f, L * 0.16f), W * 0.06f, H * 0.04f, L * 0.05f, hole, 8);
            }
            else
            {
                float z0 = -L * (0.5f - cr * 1.3f), z1 = L * 0.5f;
                const float sy = 0.75f;
                WsTube(m, Xf.Scale(1f, sy, 1f), new[] { new P3(0f, H * 0.5f / sy, z0), new P3(0f, H * 0.42f / sy, (z0 + z1) * 0.5f), new P3(0f, H * 0.33f / sy, z1) },
                    new[] { W * 0.36f, W * (0.36f + tip) * 0.5f, W * tip }, 3, 14, bone);
                Prim.Ellipsoid(m, Xf.Move(0f, H * 0.36f, z1), W * tip * 0.55f, H * 0.13f, L * 0.025f, hole, 10);
                foreach (float s in new[] { -1f, 1f })
                    WsTube(m, Xf.Identity, new[] { new P3(s * W * 0.38f, H * 0.42f, -L * (0.5f - cr * 1.75f)), new P3(s * W * 0.3f, H * 0.3f, -L * (0.5f - cr * 1.75f) + L * 0.15f) },
                        new[] { W * 0.05f, W * 0.035f }, 1, 8, bone.Darker(0.04f));
                if (kind <= 3)
                    foreach (float s in new[] { -1f, 1f })
                        for (int i = 0; i < 5; i++)
                            Prim.Box(m, Xf.Move(s * W * 0.2f, H * 0.07f, -L * 0.02f + i * L * 0.055f), W * 0.07f, H * 0.12f, L * 0.045f, toothC);
                else
                    foreach (float s in new[] { -1f, 1f })
                        Prim.Box(m, Xf.Move(s * W * 0.045f, H * 0.12f, z1 - W * 0.02f) * Xf.RotX(-15f), W * 0.075f, H * 0.32f, W * 0.06f, kind == 6 ? new Rgba(0.85f, 0.62f, 0.3f) : toothC);
            }
            float oz = bird ? -L * 0.04f : -L * (0.5f - cr * 1.75f), ox = W * (bird ? 0.3f : 0.42f), orR = W * orb;
            foreach (float s in new[] { -1f, 1f })
            {
                Xf o = Xf.Move(s * ox, H * 0.6f, oz) * WsAlignY(new P3(s * 0.8f, 0.45f, 0.45f));
                Prim.Torus(m, o, orR, orR * 0.28f, 14, 6, bone.Lighter(0.05f));
                Prim.Ellipsoid(m, o * Xf.Move(0f, -orR * 0.1f, 0f), orR * 0.95f, orR * 0.45f, orR * 0.95f, hole, 12);
            }
            m.Surface = ItemSurface.Plain;
            switch (horns ? kind : -1)
            {
                case 0:
                    foreach (float s in new[] { -1f, 1f })
                        WsTube(m, Xf.Identity, new[] { new P3(s * W * 0.4f, H * 0.75f, -L * 0.42f), new P3(s * W * 0.85f, H * 0.82f, -L * 0.4f), new P3(s * W * 1.2f, H * 1.1f, -L * 0.33f), new P3(s * W * 1.35f, H * 1.5f, -L * 0.22f) },
                            new[] { W * 0.14f, W * 0.12f, W * 0.08f, W * 0.025f }, 4, 10, hornC);
                    break;
                case 1:
                    foreach (float s in new[] { -1f, 1f })
                    {
                        WsTube(m, Xf.Identity, new[] { new P3(s * W * 0.25f, H * 0.85f, -L * 0.38f), new P3(s * W * 0.5f, H * 1.6f, -L * 0.5f), new P3(s * W * 0.8f, H * 2.5f, -L * 0.45f), new P3(s * W * 0.95f, H * 3.3f, -L * 0.3f) },
                            new[] { W * 0.11f, W * 0.09f, W * 0.07f, W * 0.03f }, 3, 8, hornC);
                        WsTube(m, Xf.Identity, new[] { new P3(s * W * 0.32f, H * 1.1f, -L * 0.42f), new P3(s * W * 0.4f, H * 1.4f, -L * 0.1f) }, new[] { W * 0.06f, W * 0.02f }, 1, 6, hornC);
                        WsTube(m, Xf.Identity, new[] { new P3(s * W * 0.62f, H * 2f, -L * 0.48f), new P3(s * W * 0.75f, H * 2.4f, -L * 0.2f) }, new[] { W * 0.05f, W * 0.015f }, 1, 6, hornC);
                    }
                    break;
                case 2:
                    foreach (float s in new[] { -1f, 1f })
                        WsTube(m, Xf.Identity, new[] { new P3(s * W * 0.2f, H * 0.22f, L * 0.3f), new P3(s * W * 0.38f, H * 0.4f, L * 0.32f), new P3(s * W * 0.42f, H * 0.62f, L * 0.25f) },
                            new[] { W * 0.06f, W * 0.04f, W * 0.01f }, 3, 8, toothC);
                    break;
                case 3:
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var pts = new P3[12];
                        for (int i = 0; i < 12; i++)
                        {
                            float t = i / 11f, th = 330f * t * MathF.PI / 180f, rr = W * 0.45f * (1f - 0.55f * t);
                            pts[i] = new P3(s * (W * 0.5f + W * 0.3f * t), H * 0.62f + rr * MathF.Cos(th), -L * 0.3f - rr * MathF.Sin(th));
                        }
                        WsTube(m, Xf.Identity, pts, new[] { W * 0.16f, W * 0.05f }, 2, 8, hornC);
                    }
                    break;
            }
            m.Bounds(out P3 mn, out P3 mx);
            m.Transform(Xf.Move(-(mn.X + mx.X) * 0.5f, -mn.Y, -(mn.Z + mx.Z) * 0.5f));
        }

        /// <summary>A molar lying on its side: crown with a ridged grinding face and two roots, built crown up then laid down.</summary>
        private static void WsMolar(ItemMesh m, Xf at, float s, Rgba c)
        {
            Xf xf = at * Xf.Move(0f, s * 0.5f, 0f) * Xf.RotZ(90f);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, xf * Xf.Move(0f, 0.4f * s, 0f), s, 0.75f * s, 0.85f * s, 0.4f, c, 10);
            foreach (float z in new[] { -0.2f, 0.2f }) Prim.Box(m, xf * Xf.Move(0f, 0.78f * s, z * s), 0.7f * s, 0.02f * s, 0.06f * s, c.Darker(0.35f));
            foreach (float x in new[] { -0.25f, 0.25f }) Prim.Cone(m, xf * Xf.Move(x * s, 0.1f * s, 0f) * Xf.RotX(180f), 0.2f * s, 0.05f * s, 0.75f * s, 8, c.Darker(0.15f));
        }

        /// <summary>
        /// Loose teeth lying flat: P kind (0 a curved tusk with three molars, 1 teeth only, 2 the tusk only). Colours: bone
        /// or ivory.
        /// </summary>
        private static void WsTeeth(ItemMesh m, ShapeArgs a)
        {
            int kind = WsKind(a, "kind", 2);
            Rgba bone = a.C(0, "#E3D9C1"), root = bone.Darker(0.25f);
            m.Surface = ItemSurface.Plain;
            if (kind != 1)
            {
                var path = new P3[8];
                var rad = new float[8];
                for (int i = 0; i < 8; i++)
                {
                    float f = i / 7f, ang = (-70f + 130f * f) * MathF.PI / 180f;
                    rad[i] = 0.012f * (1f - f) + 0.0012f;
                    path[i] = new P3(0.075f * MathF.Sin(ang), rad[i], -0.075f * (1f - MathF.Cos(ang)) + 0.02f);
                }
                Prim.Tube(m, Xf.Identity, path, rad, 12, bone, true, i => i == 0 ? root : i == 1 ? Mix(root, bone, 0.6f) : bone);
                Prim.Disc(m, Xf.Move(path[0]) * WsAlignY(path[0] - path[1]), rad[0] * 0.6f, 0.0003f, 10, P3.Up, root.Darker(0.4f));
            }
            if (kind == 2) return;
            float s = 0.02f;
            WsMolar(m, Xf.Move(-0.03f, 0f, 0.035f) * Xf.RotY(70f), s, bone);
            WsMolar(m, Xf.Move(0.012f, 0f, 0.045f) * Xf.RotY(20f), s, bone);
            WsMolar(m, Xf.Move(0.05f, 0f, 0.03f) * Xf.RotY(-35f), s * 0.9f, bone);
            if (kind == 1)
            {
                WsMolar(m, Xf.Move(-0.01f, 0f, 0.0f) * Xf.RotY(110f), s * 0.95f, bone);
                Prim.Tube(m, Xf.Identity, new[] { new P3(0.02f, 0.006f, -0.005f), new P3(0.035f, 0.006f, -0.01f), new P3(0.05f, 0.005f, -0.012f), new P3(0.065f, 0.003f, -0.008f) },
                    new[] { 0.004f, 0.006f, 0.005f, 0.0008f }, 8, bone, true, i => i == 0 ? root : bone);
            }
        }

        /// <summary>A coil of dried sinew lying flat: a few flattened loops, a tie and loose ends. Colours: sinew.</summary>
        private static void WsAnimalSinew(ItemMesh m, ShapeArgs a)
        {
            Rgba c = a.C(0, "#B8996B");
            m.Surface = ItemSurface.Leather;
            for (int i = 0; i < 4; i++)
                Prim.Torus(m, Xf.Move(0.003f * i, 0.0025f + (i % 2) * 0.002f, -0.002f * i) * Xf.Scale(1f, 0.55f, 1f), 0.042f + i * 0.005f, 0.0034f, 32, 6,
                    i % 2 == 0 ? c : c.Darker(0.12f));
            foreach (float z in new[] { -0.007f, 0f, 0.007f })
                Prim.Torus(m, Xf.Move(0.051f, 0.004f, z) * Xf.RotX(90f) * Xf.Scale(1f, 1f, 0.6f), 0.013f, 0.0016f, 12, 4, c.Darker(0.3f));
            WsTube(m, Xf.Identity, new[] { new P3(0.058f, 0.003f, 0.004f), new P3(0.08f, 0.0025f, 0.02f), new P3(0.1f, 0.0025f, 0.012f), new P3(0.118f, 0.0025f, 0.03f) }, new[] { 0.0025f, 0.0015f }, 3, 6, c.Lighter(0.06f));
            WsTube(m, Xf.Identity, new[] { new P3(0.058f, 0.003f, -0.004f), new P3(0.078f, 0.0025f, -0.018f), new P3(0.095f, 0.0025f, -0.03f) }, new[] { 0.0022f, 0.0012f }, 3, 6, c.Darker(0.06f));
        }

        // ---------------------------------------------------------------- household and camping

        /// <summary>
        /// A trigger spray bottle: a flattened bottle with a label band, a neck collar and a trigger head with the nozzle
        /// towards +X; 0.28 m tall, no P keys. Colours: bottle, trigger head, label.
        /// </summary>
        private static void WsSprayBottle(ItemMesh m, ShapeArgs a)
        {
            Rgba bottle = a.C(0, "#3E7B3A"), head = a.C(1, "#E8E6E0"), label = a.C(2, "#F4F1E8");
            m.Surface = ItemSurface.Plain;
            WsBandedLathe(m, Xf.Scale(1f, 1f, 0.72f), new[] { 0.037f, 0.041f, 0.042f, 0.042f, 0.039f, 0.027f, 0.016f, 0.015f },
                new[] { 0f, 0.006f, 0.02f, 0.15f, 0.172f, 0.195f, 0.205f, 0.212f }, 20, bottle, new[] { 0.06f, 0.125f }, new[] { label });
            Prim.Lathe(m, Xf.Identity, new[] { 0.0185f, 0.0185f, 0.0175f }, new[] { 0.205f, 0.222f, 0.228f }, 16, head.Darker(0.06f));
            Prim.Extrude(m, Xf.Identity, new[] { -0.024f, 0.226f, 0.02f, 0.226f, 0.05f, 0.243f, 0.064f, 0.244f, 0.064f, 0.262f, 0.035f, 0.271f, -0.006f, 0.277f, -0.021f, 0.272f, -0.026f, 0.252f },
                0.03f, head, head.Darker(0.1f));
            Prim.Extrude(m, Xf.Identity, new[] { 0.03f, 0.238f, 0.043f, 0.236f, 0.047f, 0.214f, 0.045f, 0.19f, 0.037f, 0.171f, 0.03f, 0.174f, 0.035f, 0.192f, 0.036f, 0.214f },
                0.018f, head.Darker(0.08f), head.Darker(0.18f));
            Prim.Rod(m, Xf.Identity, new P3(0.062f, 0.2535f, 0f), new P3(0.075f, 0.2535f, 0f), 0.0068f, 8, head.Darker(0.3f));
            Prim.Disc(m, Xf.Move(0.0752f, 0.2535f, 0f) * Xf.RotZ(-90f), 0.002f, 0f, 8, P3.Up, WsHole);
        }

        /// <summary>
        /// Cosmetics: P kind (0 a screw-top jar, 1 an open powder compact with a mirror in its lid, 2 a squeeze tube standing
        /// on its cap, 3 a nail polish bottle). Colours: product (jar lid, powder, tube cap and band, polish), container
        /// (jar, compact, tube; the polish cap, default black), gold trim.
        /// </summary>
        private static void WsCosmeticJar(ItemMesh m, ShapeArgs a)
        {
            int kind = WsKind(a, "kind", 3);
            Rgba prod = a.C(0, "#B03A2E"), box = a.C(1, kind == 3 ? "#1E1E22" : "#E8E6E0"), gold = a.C(2, "#C9A227");
            m.Surface = ItemSurface.Plain;
            switch (kind)
            {
                case 1:
                {
                    float r = 0.036f;
                    new Profile().At(r * 0.92f, 0f, box).At(r, 0.004f, box).At(r, 0.009f, box).At(r * 0.96f, 0.011f, box).Crease(gold).At(r * 0.86f, 0.011f, gold).At(r * 0.84f, 0.009f, gold)
                        .Lathe(m, Xf.Identity, 28, true, false);
                    m.Surface = ItemSurface.Matte;
                    Prim.Disc(m, Xf.Identity, r * 0.84f, 0.009f, 28, P3.Up, prod);
                    Prim.Disc(m, Xf.Move(-r * 0.2f, 0.0093f, r * 0.15f) * Xf.Scale(1f, 1f, 0.8f), r * 0.32f, 0f, 16, P3.Up, prod.Darker(0.12f));
                    m.Surface = ItemSurface.Plain;
                    Xf lid = Xf.Move(0f, 0.011f, -r) * Xf.RotX(-105f) * Xf.Move(0f, 0f, r);
                    new Profile().At(r, 0f, gold).At(r, 0.003f, gold).Crease(box).At(r * 0.95f, 0.007f, box).At(r * 0.6f, 0.0095f, box).At(0.0001f, 0.01f, box)
                        .Lathe(m, lid, 28, false, false);
                    Prim.Disc(m, lid, r, 0f, 28, new P3(0f, -1f, 0f), box.Darker(0.12f));
                    m.Surface = ItemSurface.Metal;
                    Prim.Disc(m, lid, r * 0.84f, -0.0004f, 28, new P3(0f, -1f, 0f), new Rgba(0.82f, 0.86f, 0.9f));
                    Prim.Rod(m, Xf.Identity, new P3(-0.008f, 0.011f, -r), new P3(0.008f, 0.011f, -r), 0.0022f, 8, gold);
                    break;
                }
                case 2:
                {
                    Prim.Lathe(m, Xf.Identity, new[] { 0.0155f, 0.0165f, 0.0165f, 0.016f }, new[] { 0f, 0.002f, 0.02f, 0.022f }, 18, prod);
                    m.Surface = ItemSurface.Metal;
                    Prim.Cylinder(m, Xf.Move(0f, 0.019f, 0f), 0.0167f, 0.003f, 18, gold);
                    m.Surface = ItemSurface.Plain;
                    var xz = new float[32];
                    for (int i = 0; i < 16; i++)
                    {
                        xz[2 * i] = MathF.Cos(i * MathF.PI / 8f);
                        xz[2 * i + 1] = MathF.Sin(i * MathF.PI / 8f);
                    }
                    WsLoft(m, Xf.Identity, xz, new[] { 0.0155f, 0.017f, 0.0185f, 0.0187f, 0.0215f, 0.0217f, 0.025f, 0.027f, 0.0275f },
                        new[] { 0.0155f, 0.017f, 0.0175f, 0.0174f, 0.0128f, 0.0126f, 0.008f, 0.003f, 0.002f },
                        new[] { 0.022f, 0.026f, 0.05f, 0.051f, 0.09f, 0.091f, 0.125f, 0.145f, 0.152f },
                        new[] { box, box, box, prod, prod, box, box, box, box }, false, true);
                    Prim.Box(m, Xf.Move(0f, 0.155f, 0f), 0.057f, 0.008f, 0.004f, box.Darker(0.08f));
                    break;
                }
                case 3:
                {
                    m.Surface = ItemSurface.Glass;
                    Prim.Lathe(m, Xf.Identity, new[] { 0.014f, 0.016f, 0.016f, 0.012f, 0.0065f, 0.0065f }, new[] { 0f, 0.003f, 0.03f, 0.036f, 0.038f, 0.042f }, 16, prod.Lighter(0.3f));
                    m.Surface = ItemSurface.Liquid;
                    Prim.Lathe(m, Xf.Identity, new[] { 0.0125f, 0.0145f, 0.0145f }, new[] { 0.002f, 0.004f, 0.028f }, 16, prod);
                    m.Surface = ItemSurface.Plain;
                    Prim.Lathe(m, Xf.Move(0f, 0.039f, 0f), new[] { 0.0075f, 0.0075f, 0.0068f }, new[] { 0f, 0.03f, 0.032f }, 14, box);
                    m.Surface = ItemSurface.Metal;
                    Prim.Cylinder(m, Xf.Move(0f, 0.038f, 0f), 0.0078f, 0.003f, 14, gold);
                    break;
                }
                default:
                {
                    float r = 0.034f;
                    new Profile().At(r * 0.9f, 0f, box).At(r, 0.004f, box).At(r, 0.03f, box).At(r * 0.95f, 0.032f, box).Lathe(m, Xf.Identity, 28, true, false);
                    new Profile().At(r * 1.02f, 0.031f, gold).At(r * 1.02f, 0.034f, gold).Crease(prod).At(r * 1.02f, 0.046f, prod).At(r * 0.95f, 0.05f, prod).At(r * 0.5f, 0.0515f, prod)
                        .At(r * 0.3f, 0.0518f, prod).Crease(gold).At(r * 0.28f, 0.0519f, gold).At(0.0001f, 0.052f, gold).Lathe(m, Xf.Identity, 28, true, false);
                    break;
                }
            }
        }

        /// <summary>
        /// A cut gemstone standing on its point, table up: P d (width, 0.02 m, 0.005–0.15), cut (0 round brilliant, 1 emerald
        /// step cut). A faceted core under a glassy skin. Colours: stone.
        /// </summary>
        private static void WsGem(ItemMesh m, ShapeArgs a)
        {
            float d = Math.Clamp(a.P("d", 0.02f), 0.005f, 0.15f);
            bool step = a.P("cut", 0f) > 0.5f;
            Rgba c = a.C(0, "#A11B2E");
            var rings = new List<P3[]>();
            if (step)
            {
                P3[] Oct(float sx, float sz, float y)
                {
                    float hx = 0.5f * d * sx, hz = 0.36f * d * sz, ch = 0.12f * d * Math.Min(sx, sz);
                    return new[]
                    {
                        new P3(hx, y, hz - ch), new P3(hx - ch, y, hz), new P3(-hx + ch, y, hz), new P3(-hx, y, hz - ch),
                        new P3(-hx, y, -hz + ch), new P3(-hx + ch, y, -hz), new P3(hx - ch, y, -hz), new P3(hx, y, -hz + ch)
                    };
                }
                rings.Add(Oct(0.5f, 0.06f, 0f));
                rings.Add(Oct(0.82f, 0.7f, 0.2f * d));
                rings.Add(Oct(1f, 1f, 0.34f * d));
                rings.Add(Oct(1f, 1f, 0.37f * d));
                rings.Add(Oct(0.9f, 0.86f, 0.44f * d));
                rings.Add(Oct(0.74f, 0.64f, 0.5f * d));
            }
            else
            {
                rings.Add(WsPolyRing(16, 0.0001f * d, 0.0001f * d, 0f, 0f));
                rings.Add(WsPolyRing(16, 0.5f * d, 0.5f * d, 0.43f * d, 0f));
                rings.Add(WsPolyRing(16, 0.5f * d, 0.5f * d, 0.46f * d, 0f));
                rings.Add(WsPolyRing(16, 0.4f * d, 0.4f * d, 0.55f * d, 11.25f));
                rings.Add(WsPolyRing(16, 0.28f * d, 0.28f * d, 0.62f * d, 0f));
            }
            float cy = 0.35f * d;
            m.Surface = ItemSurface.Plain;
            WsFacets(m, Xf.Move(0f, cy, 0f) * Xf.Scale(0.9f, 0.9f, 0.9f) * Xf.Move(0f, -cy, 0f), rings, c.Darker(0.18f));
            m.Surface = ItemSurface.Glass;
            WsFacets(m, Xf.Identity, rings, c.Lighter(0.35f));
        }

        /// <summary>
        /// A glass bauble with a glitter band and a crimped cap with a hanging loop: P r (0.04 m, 0.015–0.12). Colours:
        /// ball, band, cap and loop.
        /// </summary>
        private static void WsOrnament(ItemMesh m, ShapeArgs a)
        {
            float r = Math.Clamp(a.P("r", 0.04f), 0.015f, 0.12f);
            Rgba ball = a.C(0, "#B03A2E"), band = a.C(1, "#E8E6E0"), cap = a.C(2, "#C9A227");
            m.Surface = ItemSurface.Metal;
            Prim.Sphere(m, Xf.Move(0f, r, 0f), r, ball, 24);
            void Band(float lat0, float lat1, Rgba c)
            {
                var rr = new float[5];
                var yy = new float[5];
                for (int i = 0; i < 5; i++)
                {
                    float t = (lat0 + (lat1 - lat0) * i / 4f) * MathF.PI / 180f;
                    rr[i] = r * 1.012f * MathF.Cos(t);
                    yy[i] = r + r * 1.012f * MathF.Sin(t);
                }
                Prim.Lathe(m, Xf.Identity, rr, yy, 24, c, null, false, false);
            }
            m.Surface = ItemSurface.Matte;
            Band(-12f, 12f, band);
            m.Surface = ItemSurface.Metal;
            Band(-19f, -15f, cap);
            Band(15f, 19f, cap);
            new Profile().At(r * 0.26f, r * 1.9f, cap).At(r * 0.28f, r * 1.98f, cap).At(r * 0.28f, r * 2.08f, cap).At(r * 0.24f, r * 2.12f, cap).At(r * 0.26f, r * 2.16f, cap)
                .At(r * 0.2f, r * 2.2f, cap).At(0.0001f, r * 2.21f, cap).Lathe(m, Xf.Identity, 16, false, false);
            Prim.Torus(m, Xf.Move(0f, r * 2.32f, 0f) * Xf.RotX(90f), r * 0.12f, r * 0.022f, 14, 6, cap);
        }

        /// <summary>
        /// A stuffed pillow lying flat, pinched at the corners, with piping round the seam and an optional appliqué: P w
        /// (0.5 m, 0.2–0.9), motif (0 none, 1 heart, 2 star, 3 smiling face). Colours: cover, piping, appliqué.
        /// </summary>
        private static void WsPillow(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.5f), 0.2f, 0.9f), hw = w * 0.5f, hd = w * 0.34f, ht = w * 0.15f, hb = w * 0.1f;
            int motif = WsKind(a, "motif", 3);
            Rgba cover = a.C(0, "#E8E6E0"), piping = a.C(1, WsHex(cover.Darker(0.12f))), app = a.C(2, "#B03A2E");
            P3 At(float u, float v, float side)
            {
                float f = MathF.Pow(MathF.Sqrt(Math.Max(0f, 1f - u * u)) * MathF.Sqrt(Math.Max(0f, 1f - v * v)), 0.8f);
                return new P3(hw * u * (1f + 0.05f * (1f - v * v)), hb + side * (side > 0f ? ht : hb) * f, hd * v * (1f + 0.06f * (1f - u * u)));
            }
            P3 Normal(float u, float v, float side)
            {
                const float e = 0.004f;
                P3 du = At(Math.Min(1f, u + e), v, side) - At(Math.Max(-1f, u - e), v, side);
                P3 dv = At(u, Math.Min(1f, v + e), side) - At(u, Math.Max(-1f, v - e), side);
                return (P3.Cross(dv, du) * side).Normalized(new P3(0f, side, 0f));
            }
            const int nu = 18, nv = 14;
            m.Surface = ItemSurface.Fabric;
            foreach (float side in new[] { 1f, -1f })
            {
                int start = m.VertexCount;
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        float u = -MathF.Cos(MathF.PI * i / nu), v = -MathF.Cos(MathF.PI * j / nv);
                        float shade = side > 0f ? 0f : 0.1f;
                        m.Vertex(At(u, v, side), Normal(u, v, side), cover.Darker(shade));
                    }
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int k = start + j * (nu + 1) + i;
                        m.Quad(k, k + 1, k + nu + 2, k + nu + 1);
                    }
            }
            var seam = new List<P3>();
            for (int k = 0; k < 4; k++)
                for (int i = 0; i < 8; i++)
                {
                    float t = -1f + 2f * i / 8f;
                    seam.Add(k == 0 ? At(t, -1f, 1f) : k == 1 ? At(1f, t, 1f) : k == 2 ? At(-t, 1f, 1f) : At(-1f, -t, 1f));
                }
            seam.Add(seam[0]);
            m.Surface = ItemSurface.Fabric;
            Prim.Tube(m, Xf.Identity, seam.ToArray(), new[] { w * 0.014f }, 8, piping, false);
            if (motif == 0) return;
            float S = hd * 0.75f;
            void Patch(List<(float x, float y)> pts)
            {
                if (WsArea(pts) < 0f) pts.Reverse();
                List<int> tris = Prim.EarClip(pts);
                int first = m.VertexCount;
                foreach (var p in pts)
                {
                    float u = p.x / hw, v = p.y / hd;
                    m.Vertex(new P3(p.x, At(u, v, 1f).Y + w * 0.012f, p.y), Normal(u, v, 1f), app);
                }
                for (int t = 0; t < tris.Count; t += 3) m.Tri(first + tris[t], first + tris[t + 1], first + tris[t + 2]);
            }
            List<(float x, float y)> Circle(float cx, float cz, float r, int n)
            {
                var c = new List<(float x, float y)>();
                for (int i = 0; i < n; i++) c.Add((cx + r * MathF.Cos(i * 2f * MathF.PI / n), cz + r * MathF.Sin(i * 2f * MathF.PI / n)));
                return c;
            }
            m.Surface = ItemSurface.Fabric;
            if (motif == 1)
            {
                var heart = new List<(float x, float y)>();
                for (int i = 0; i < 28; i++)
                {
                    float t = i * 2f * MathF.PI / 28f, k = S / 34f;
                    float hx = 16f * MathF.Pow(MathF.Sin(t), 3f), hy = 13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t);
                    heart.Add((hx * k * 1.1f, -(hy + 2f) * k * 1.1f));
                }
                Patch(heart);
            }
            else if (motif == 2)
            {
                var star = new List<(float x, float y)>();
                for (int i = 0; i < 10; i++)
                {
                    float ang = (-90f + i * 36f) * MathF.PI / 180f, rr = i % 2 == 0 ? S * 0.55f : S * 0.23f;
                    star.Add((rr * MathF.Cos(ang), rr * MathF.Sin(ang)));
                }
                Patch(star);
            }
            else
            {
                Patch(Circle(-S * 0.2f, -S * 0.15f, S * 0.07f, 10));
                Patch(Circle(S * 0.2f, -S * 0.15f, S * 0.07f, 10));
                var mouth = new List<(float x, float y)>();
                for (int i = 0; i <= 10; i++)
                {
                    float ang = (25f + 130f * i / 10f) * MathF.PI / 180f;
                    mouth.Add((S * 0.36f * MathF.Cos(ang), S * 0.36f * MathF.Sin(ang) - S * 0.05f));
                }
                for (int i = 10; i >= 0; i--)
                {
                    float ang = (25f + 130f * i / 10f) * MathF.PI / 180f;
                    mouth.Add((S * 0.27f * MathF.Cos(ang), S * 0.27f * MathF.Sin(ang) - S * 0.05f));
                }
                Patch(mouth);
            }
        }

        /// <summary>
        /// A medal lying flat: a striped ribbon with a brooch bar, a suspension bar and ring and a disc with a raised rim and
        /// star; 0.1 m long, no P keys. Colours: ribbon, ribbon stripes, metal.
        /// </summary>
        private static void WsMedal(ItemMesh m, ShapeArgs a)
        {
            Rgba ribbon = a.C(0, "#B03A2E"), stripe = a.C(1, "#E8E6E0"), metal = a.C(2, "#C9A227");
            const float rw = 0.034f, z0 = -0.052f, z1 = 0f, t = 0.0014f, r = 0.021f;
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, Xf.Move(0f, t * 0.5f, (z0 + z1) * 0.5f), rw, t, z1 - z0, ribbon);
            foreach (float x in new[] { -0.0095f, 0.0095f }) WsDecalUp(m, Xf.Identity, x - 0.0026f, z0, x + 0.0026f, z1, t + 0.0002f, stripe);
            WsDecalUp(m, Xf.Identity, -0.0011f, z0, 0.0011f, z1, t + 0.0002f, stripe.Darker(0.1f));
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, 0.0025f, z0 + 0.003f), rw + 0.006f, 0.005f, 0.008f, 0.6f, metal, 12);
            Prim.Rod(m, Xf.Identity, new P3(-rw * 0.5f, 0.0024f, z1 - 0.002f), new P3(rw * 0.5f, 0.0024f, z1 - 0.002f), 0.002f, 8, metal);
            Prim.Torus(m, Xf.Move(0f, 0.0016f, z1 + 0.0038f), 0.004f, 0.0013f, 12, 6, metal);
            float cz = z1 + 0.0075f + r;
            new Profile().At(r, 0f, metal).At(r, 0.0028f, metal).At(r * 0.97f, 0.0036f, metal).At(r * 0.87f, 0.0036f, metal).At(r * 0.85f, 0.0024f, metal.Darker(0.08f))
                .At(0.0001f, 0.0024f, metal.Darker(0.08f)).Lathe(m, Xf.Move(0f, 0f, cz), 32, true, false);
            var star = new float[20];
            for (int i = 0; i < 10; i++)
            {
                float ang = (-90f + i * 36f) * MathF.PI / 180f, rr = i % 2 == 0 ? r * 0.66f : r * 0.28f;
                star[2 * i] = rr * MathF.Cos(ang);
                star[2 * i + 1] = rr * MathF.Sin(ang);
            }
            WsFlatExtrude(m, Xf.Move(0f, 0f, cz), star, 0.0024f, 0.0016f, metal.Lighter(0.18f), metal.Darker(0.2f));
        }

        /// <summary>
        /// A spool of line or thread: two flanges, a wound body and a loose end: P r (flange radius, 0.028 m, 0.01–0.08), h
        /// (height, 0.045 m, 0.01–0.15). Colours: thread, spool.
        /// </summary>
        private static void WsSpool(ItemMesh m, ShapeArgs a)
        {
            float r = Math.Clamp(a.P("r", 0.028f), 0.01f, 0.08f), h = Math.Clamp(a.P("h", 0.045f), 0.01f, 0.15f), f = Math.Min(h * 0.2f, Math.Max(0.0015f, r * 0.1f));
            Rgba thread = a.C(0, "#3E7B3A"), spool = a.C(1, "#E8E6E0");
            m.Surface = ItemSurface.Plain;
            foreach (float y0 in new[] { 0f, h - f })
                new Profile().At(r * 0.97f, y0, spool).At(r, y0 + f * 0.2f, spool).At(r, y0 + f * 0.8f, spool).At(r * 0.97f, y0 + f, spool).Lathe(m, Xf.Identity, 32);
            Prim.Disc(m, Xf.Identity, r * 0.3f, h + 0.0003f, 18, P3.Up, spool.Darker(0.15f));
            Prim.Disc(m, Xf.Identity, r * 0.18f, h + 0.0006f, 14, P3.Up, WsHole);
            float rt = r * 0.84f, y0b = f, y1b = h - f;
            const int n = 12;
            var rr = new float[n];
            var yy = new float[n];
            var cc = new Rgba[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                rr[i] = rt * (0.96f + 0.05f * MathF.Sin(t * MathF.PI));
                yy[i] = y0b + (y1b - y0b) * t;
                cc[i] = i % 2 == 0 ? thread : thread.Darker(0.12f);
            }
            Prim.Lathe(m, Xf.Identity, rr, yy, 32, thread, cc, false, false);
            float ang = 50f * MathF.PI / 180f, ym = h * 0.55f, ca = MathF.Cos(ang), sa = MathF.Sin(ang);
            float lr = Math.Max(0.0005f, r * 0.025f);
            WsTube(m, Xf.Identity, new[] { new P3(rt * ca, ym, rt * sa), new P3(r * 1.04f * MathF.Cos(ang + 0.2f), f * 0.5f + lr, r * 1.04f * MathF.Sin(ang + 0.2f)),
                new P3(r * 1.25f * MathF.Cos(ang + 0.35f), lr, r * 1.25f * MathF.Sin(ang + 0.35f)), new P3(r * 1.5f * MathF.Cos(ang + 0.2f), lr, r * 1.5f * MathF.Sin(ang + 0.2f)) },
                new[] { lr }, 4, 5, thread);
        }

        /// <summary>
        /// A quilted oven mitt lying flat, thumb out to the left, with a cuff band and a hanging loop; 0.3 m long, no P keys.
        /// Colours: fabric, cuff and loop.
        /// </summary>
        private static void WsOvenMitt(ItemMesh m, ShapeArgs a)
        {
            Rgba cloth = a.C(0, "#B03A2E"), cuff = a.C(1, "#2B2B2B");
            float[] xz =
            {
                -0.07f, 0.14f, 0.07f, 0.14f, 0.073f, 0.06f, 0.075f, -0.02f, 0.071f, -0.09f, 0.059f, -0.13f, 0.036f, -0.155f, 0f, -0.164f,
                -0.035f, -0.156f, -0.055f, -0.132f, -0.063f, -0.09f, -0.065f, -0.042f, -0.085f, -0.052f, -0.104f, -0.048f, -0.117f, -0.032f,
                -0.12f, -0.01f, -0.111f, 0.012f, -0.092f, 0.028f, -0.072f, 0.045f, -0.071f, 0.09f
            };
            m.Surface = ItemSurface.Fabric;
            var ys = new[] { 0f, 0.004f, 0.012f, 0.022f, 0.03f, 0.035f };
            var sc = new[] { 0.95f, 0.985f, 1f, 0.99f, 0.965f, 0.93f };
            WsLoft(m, Xf.Identity, xz, sc, sc, ys, new[] { cloth.Darker(0.12f), cloth.Darker(0.06f), cloth, cloth, cloth, cloth }, true, true);
            float top = 0.035f + 0.0004f;
            Rgba seam = cloth.Darker(0.18f);
            for (int i = -2; i <= 2; i++)
            {
                float o = i * 0.04f;
                WsDecalUp(m, Xf.Move(o * 0.5f, 0f, -0.02f) * Xf.RotY(45f), -0.035f, -0.0008f, 0.035f, 0.0008f, top, seam);
                WsDecalUp(m, Xf.Move(o * 0.5f, 0f, -0.02f) * Xf.RotY(-45f), -0.035f, -0.0008f, 0.035f, 0.0008f, top, seam);
            }
            Prim.RoundBox(m, Xf.Move(0f, 0.018f, 0.118f), 0.152f, 0.04f, 0.05f, 0.5f, cuff, 14);
            Prim.Torus(m, Xf.Move(0f, 0.006f, 0.156f), 0.014f, 0.0035f, 12, 6, cuff, 200f);
        }

        /// <summary>
        /// A pair of chopsticks lying side by side, tapering to the tips, with lacquered ends: P l (0.24 m, 0.12–0.4).
        /// Colours: wood, end band.
        /// </summary>
        private static void WsChopsticks(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.24f), 0.12f, 0.4f), r0 = l * 0.0175f, r1 = l * 0.0072f, x0 = -l * 0.5f, xb = x0 + l * 0.13f;
            Rgba wood = a.C(0, "#9C7048"), band = a.C(1, "#2B2B2B");
            foreach (float s in new[] { -1f, 1f })
            {
                Xf xf = Xf.Move(0f, 0f, s * l * 0.034f) * Xf.RotY(s * 2.4f);
                m.Surface = ItemSurface.Painted;
                Prim.Tube(m, xf, new[] { new P3(x0, r0, 0f), new P3(xb, r0, 0f) }, new[] { r0 }, 8, band);
                m.Surface = ItemSurface.Wood;
                var path = new P3[5];
                var rad = new float[5];
                for (int i = 0; i < 5; i++)
                {
                    float t = i / 4f, rr = WsLerp(r0 * 0.985f, r1, t);
                    path[i] = new P3(WsLerp(xb, -x0, t), rr, 0f);
                    rad[i] = rr;
                }
                Prim.Tube(m, xf, path, rad, 8, wood);
            }
        }

        /// <summary>
        /// A bundle of pointed wooden skewers held by a rubber band, lying flat: P n (8, 1–20), l (0.25 m, 0.1–0.4). Colours:
        /// wood, rubber band.
        /// </summary>
        private static void WsSkewers(ItemMesh m, ShapeArgs a)
        {
            int n = (int)Math.Clamp(MathF.Round(a.P("n", 8f)), 1f, 20f);
            float l = Math.Clamp(a.P("l", 0.25f), 0.1f, 0.4f), r = 0.0017f;
            Rgba wood = a.C(0, "#C8A878"), band = a.C(1, "#B03A2E");
            int bottom = (n + 1) / 2;
            m.Surface = ItemSurface.Wood;
            float halfW = 0f;
            for (int i = 0; i < n; i++)
            {
                bool upper = i >= bottom;
                int row = upper ? n - bottom : bottom, j = upper ? i - bottom : i;
                float z = (j - (row - 1) * 0.5f) * 2.05f * r, y = r + (upper ? 1.75f * r : 0f), dx = (a.Rand(i + 3) - 0.5f) * l * 0.05f;
                halfW = Math.Max(halfW, Math.Abs(z));
                float xa = -l * 0.5f + dx, xb = l * 0.5f + dx;
                Prim.Tube(m, Xf.Identity, new[] { new P3(xa, y, z), new P3(xb - l * 0.06f, y, z), new P3(xb, y, z) }, new[] { r, r, r * 0.15f }, 6, wood.Darker(0.08f * a.Rand(i + 40)));
            }
            float hy = n > 1 ? 1.75f * r * 0.5f + r + 0.0008f : r + 0.0008f, cy = n > 1 ? r + 1.75f * r * 0.5f : r, hz = halfW + r + 0.0008f;
            var loop = new P3[17];
            for (int i = 0; i <= 16; i++)
            {
                float ang = i * MathF.PI / 8f;
                loop[i] = new P3(-l * 0.22f, cy + hy * MathF.Sin(ang), hz * MathF.Cos(ang));
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Identity, loop, new[] { 0.0011f }, 6, band, false);
        }

        /// <summary>
        /// A slotted kitchen turner held by its handle, the blade angled down; 0.3 m, no P keys. Colours: blade and ferrule,
        /// handle.
        /// </summary>
        private static void WsUtensil(ItemMesh m, ShapeArgs a)
        {
            Rgba blade = a.C(0, "#C9CDD2"), grip = a.C(1, "#2B2B2B");
            Handle(m, -0.07f, 0.1f, 0.011f, grip, ItemSurface.Plain);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0.094f, 0f, 0f), new P3(0.112f, 0f, 0f), 0.0112f, 12, blade);
            foreach (float x in new[] { 0f, 0.055f })
                foreach (float s in new[] { -1f, 1f }) Prim.Disc(m, Xf.Move(x, 0f, s * 0.0109f) * Xf.RotX(s * 90f), 0.0032f, 0.0004f, 8, P3.Up, blade);
            Xf head = Xf.Move(0.105f, 0f, 0f) * Xf.RotZ(-12f);
            float[] xz =
            {
                0f, -0.006f, 0.055f, -0.007f, 0.072f, -0.036f, 0.158f, -0.04f, 0.168f, -0.034f, 0.171f, 0f, 0.168f, 0.034f, 0.158f, 0.04f, 0.072f, 0.036f, 0.055f, 0.007f, 0f, 0.006f
            };
            WsFlatExtrude(m, head, xz, -0.0008f, 0.0016f, blade, blade.Darker(0.2f));
            m.Surface = ItemSurface.Plain;
            foreach (float z in new[] { -0.024f, -0.008f, 0.008f, 0.024f })
            {
                WsDecalUp(m, head, 0.088f, z - 0.0022f, 0.15f, z + 0.0022f, 0.0011f, WsHole);
                Prim.Quad(m, head, new P3(0.088f, -0.0011f, z - 0.0022f), new P3(0.15f, -0.0011f, z - 0.0022f), new P3(0.15f, -0.0011f, z + 0.0022f), new P3(0.088f, -0.0011f, z + 0.0022f), new P3(0f, -1f, 0f), WsHole);
            }
        }

        /// <summary>A short power cord from <paramref name="from"/> lying on the ground towards <paramref name="to"/>, with a plug.</summary>
        private static void WsCord(ItemMesh m, P3 from, P3 to)
        {
            m.Surface = ItemSurface.Rubber;
            P3 mid = new P3((from.X + to.X) * 0.5f, 0.004f, (from.Z + to.Z) * 0.5f);
            WsTube(m, Xf.Identity, new[] { from, new P3(from.X, 0.004f, from.Z), mid, new P3(to.X, 0.004f, to.Z) }, new[] { 0.0035f }, 3, 6, Black);
            P3 dir = new P3(to.X - mid.X, 0f, to.Z - mid.Z).Normalized(P3.Right);
            Xf plug = Xf.Move(to.X, 0.009f, to.Z) * WsAlignY(dir);
            Prim.RoundBox(m, plug * Xf.Move(0f, 0.012f, 0f), 0.022f, 0.026f, 0.016f, 0.5f, Black, 10);
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -0.006f, 0.006f }) Prim.Box(m, plug * Xf.Move(x, 0.032f, 0f), 0.002f, 0.016f, 0.005f, Brass);
        }

        /// <summary>
        /// A small household appliance with its cord: P kind (0 toaster, 1 blender, 2 microwave, 3 hair dryer). Colours: body,
        /// controls and trim.
        /// </summary>
        private static void WsAppliance(ItemMesh m, ShapeArgs a)
        {
            int kind = WsKind(a, "kind", 3);
            Rgba body = a.C(0, "#E8E6E0"), acc = a.C(1, "#2B2B2B");
            m.Surface = ItemSurface.Painted;
            switch (kind)
            {
                case 1:
                    Prim.RoundBox(m, Xf.Move(0f, 0.05f, 0f), 0.15f, 0.1f, 0.15f, 0.4f, body, 16);
                    m.Surface = ItemSurface.Plain;
                    foreach (float x in new[] { -0.03f, 0f, 0.03f }) Prim.RoundBox(m, Xf.Move(x, 0.05f, 0.075f), 0.018f, 0.014f, 0.01f, 0.5f, acc, 8);
                    Prim.Lathe(m, Xf.Identity, new[] { 0.052f, 0.052f }, new[] { 0.1f, 0.125f }, 18, Black);
                    m.Surface = ItemSurface.Glass;
                    Prim.Lathe(m, Xf.Identity, new[] { 0.048f, 0.062f, 0.066f }, new[] { 0.125f, 0.28f, 0.3f }, 18, new Rgba(0.82f, 0.9f, 0.94f), null, true, false);
                    m.Surface = ItemSurface.Plain;
                    WsTube(m, Xf.Identity, new[] { new P3(0.055f, 0.28f, 0f), new P3(0.1f, 0.27f, 0f), new P3(0.095f, 0.16f, 0f), new P3(0.052f, 0.14f, 0f) }, new[] { 0.009f }, 3, 8, Black);
                    Prim.Cylinder(m, Xf.Move(0f, 0.3f, 0f), 0.068f, 0.016f, 18, Black);
                    Prim.Cylinder(m, Xf.Move(0f, 0.316f, 0f), 0.02f, 0.012f, 12, acc);
                    WsCord(m, new P3(-0.05f, 0.02f, -0.075f), new P3(-0.12f, 0f, -0.06f));
                    break;
                case 2:
                    Prim.Box(m, Xf.Move(0f, 0.145f, 0f), 0.46f, 0.27f, 0.34f, body);
                    m.Surface = ItemSurface.Plain;
                    Prim.Box(m, Xf.Move(-0.06f, 0.145f, 0.171f), 0.32f, 0.25f, 0.004f, body.Darker(0.05f));
                    WsDecalFront(m, Xf.Identity, -0.2f, 0.05f, 0.06f, 0.24f, 0.1735f, new Rgba(0.12f, 0.14f, 0.15f));
                    Prim.Box(m, Xf.Move(0.17f, 0.145f, 0.171f), 0.1f, 0.25f, 0.004f, acc);
                    WsDecalFront(m, Xf.Identity, 0.135f, 0.215f, 0.205f, 0.24f, 0.1735f, new Rgba(0.2f, 0.32f, 0.26f));
                    for (int i = 0; i < 9; i++) WsDecalFront(m, Xf.Identity, 0.137f + (i % 3) * 0.024f, 0.15f + (i / 3) * 0.018f, 0.153f + (i % 3) * 0.024f, 0.162f + (i / 3) * 0.018f, 0.1735f, acc.Lighter(0.4f));
                    Prim.Cylinder(m, Xf.Move(0.17f, 0.08f, 0.173f) * Xf.RotX(90f), 0.02f, 0.012f, 14, acc.Lighter(0.25f));
                    Prim.Rod(m, Xf.Identity, new P3(0.09f, 0.04f, 0.185f), new P3(0.09f, 0.25f, 0.185f), 0.007f, 8, acc);
                    foreach (float x in new[] { -0.2f, 0.2f })
                        foreach (float z in new[] { -0.14f, 0.14f }) Prim.Cylinder(m, Xf.Move(x, 0f, z), 0.012f, 0.01f, 8, Black);
                    break;
                case 3:
                {
                    Xf barrel = Xf.Move(-0.09f, 0.2f, 0f) * Xf.RotZ(-90f);
                    Prim.Lathe(m, barrel, new[] { 0.03f, 0.042f, 0.045f, 0.042f, 0.03f, 0.022f }, new[] { 0f, 0.01f, 0.06f, 0.13f, 0.17f, 0.2f }, 20, body);
                    Prim.Disc(m, barrel, 0.017f, 0.2005f, 12, P3.Up, WsHole);
                    Prim.RoundBox(m, Xf.Move(-0.015f, 0.1f, 0f) * Xf.RotZ(-12f), 0.045f, 0.19f, 0.036f, 0.6f, body, 14);
                    m.Surface = ItemSurface.Plain;
                    Prim.RoundBox(m, Xf.Move(-0.004f, 0.13f, 0.018f) * Xf.RotZ(-12f), 0.016f, 0.03f, 0.008f, 0.6f, acc, 8);
                    WsCord(m, new P3(-0.035f, 0.01f, 0f), new P3(-0.1f, 0f, 0.06f));
                    break;
                }
                default:
                {
                    const float w = 0.27f, h = 0.19f, d = 0.15f;
                    Prim.RoundBox(m, Xf.Move(0f, h * 0.5f + 0.008f, 0f), w, h, d, 0.45f, body, 20);
                    foreach (float z in new[] { -0.03f, 0.03f })
                    {
                        Prim.RoundBox(m, Xf.Move(0f, h + 0.008f, z), 0.21f, 0.008f, 0.034f, 0.6f, body.Darker(0.1f), 10);
                        WsDecalUp(m, Xf.Identity, -0.098f, z - 0.011f, 0.098f, z + 0.011f, h + 0.0125f, WsHole);
                    }
                    m.Surface = ItemSurface.Plain;
                    Prim.Quad(m, Xf.Identity, new P3(w * 0.5f + 0.0005f, 0.07f, -0.004f), new P3(w * 0.5f + 0.0005f, 0.17f, -0.004f), new P3(w * 0.5f + 0.0005f, 0.17f, 0.004f), new P3(w * 0.5f + 0.0005f, 0.07f, 0.004f), P3.Right, WsHole);
                    Prim.RoundBox(m, Xf.Move(w * 0.5f + 0.012f, 0.15f, 0f), 0.024f, 0.014f, 0.04f, 0.5f, acc, 8);
                    Prim.Cylinder(m, Xf.Move(w * 0.5f - 0.002f, 0.05f, 0.04f) * Xf.RotZ(-90f), 0.012f, 0.014f, 14, acc);
                    foreach (float x in new[] { -0.11f, 0.11f })
                        foreach (float z in new[] { -0.055f, 0.055f }) Prim.Cylinder(m, Xf.Move(x, 0f, z), 0.008f, 0.009f, 8, Black);
                    WsCord(m, new P3(-0.1f, 0.03f, -d * 0.5f), new P3(-0.18f, 0f, -0.05f));
                    break;
                }
            }
        }

        /// <summary>
        /// A portable open-frame generator: tube frame, fuel tank, engine with a recoil starter towards +X, alternator and a
        /// socket panel on the front; 0.6 m long, no P keys. Colours: frame, tank and shell, engine.
        /// </summary>
        private static void WsGenerator(ItemMesh m, ShapeArgs a)
        {
            Rgba frame = a.C(0, "#26262A"), shell = a.C(1, "#C9A227"), engine = a.C(2, "#5E6166");
            m.Surface = ItemSurface.Painted;
            foreach (float x in new[] { -0.29f, 0.29f })
                WsTube(m, Xf.Identity, new[] { new P3(x, 0.015f, -0.2f), new P3(x, 0.41f, -0.2f), new P3(x, 0.44f, -0.16f), new P3(x, 0.44f, 0.16f), new P3(x, 0.41f, 0.2f), new P3(x, 0.015f, 0.2f) },
                    new[] { 0.013f }, 2, 8, frame);
            foreach (float z in new[] { -0.2f, 0.2f }) Prim.Rod(m, Xf.Identity, new P3(-0.29f, 0.015f, z), new P3(0.29f, 0.015f, z), 0.013f, 8, frame);
            Prim.RoundBox(m, Xf.Move(0f, 0.37f, 0f), 0.4f, 0.1f, 0.3f, 0.45f, shell, 16);
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(-0.08f, 0.415f, 0.05f), 0.03f, 0.022f, 14, Black);
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0.1f, 0.17f, 0f), 0.2f, 0.22f, 0.22f, 0.3f, engine, 14);
            for (int i = 0; i < 4; i++) Prim.Box(m, Xf.Move(0.1f, 0.2f + i * 0.02f, 0f), 0.21f, 0.005f, 0.23f, engine.Darker(0.15f));
            m.Surface = ItemSurface.Painted;
            Prim.Cylinder(m, Xf.Move(0.2f, 0.16f, 0f) * Xf.RotZ(-90f), 0.08f, 0.04f, 18, shell);
            Prim.Rod(m, Xf.Identity, new P3(0.245f, 0.18f, 0f), new P3(0.262f, 0.18f, 0f), 0.006f, 6, Black);
            Prim.RoundBox(m, Xf.Move(0.268f, 0.18f, 0f), 0.014f, 0.016f, 0.05f, 0.6f, Black, 8);
            Prim.RoundBox(m, Xf.Move(0.08f, 0.22f, 0.13f), 0.1f, 0.09f, 0.06f, 0.4f, shell, 10);
            Prim.Cylinder(m, Xf.Move(-0.13f, 0.15f, 0f) * Xf.RotZ(-90f), 0.1f, 0.2f, 20, shell);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(-0.13f, 0.15f, 0.11f), 0.19f, 0.15f, 0.012f, frame.Lighter(0.1f));
            foreach (float x in new[] { -0.18f, -0.12f })
            {
                Prim.Disc(m, Xf.Move(x, 0.14f, 0.1165f) * Xf.RotX(90f), 0.02f, 0f, 14, P3.Up, new Rgba(0.75f, 0.74f, 0.7f));
                foreach (float dx in new[] { -0.006f, 0.006f }) WsDecalFront(m, Xf.Identity, x + dx - 0.0015f, 0.135f, x + dx + 0.0015f, 0.147f, 0.1172f, WsHole);
            }
            Prim.RoundBox(m, Xf.Move(-0.07f, 0.17f, 0.12f), 0.02f, 0.03f, 0.012f, 0.5f, new Rgba(0.75f, 0.18f, 0.14f), 8);
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0.08f, 0.1f, -0.15f), 0.18f, 0.09f, 0.07f, 0.5f, DarkSteel, 10);
            m.Surface = ItemSurface.Rubber;
            foreach (float x in new[] { -0.27f, 0.27f })
                foreach (float z in new[] { -0.2f, 0.2f }) Prim.Box(m, Xf.Move(x, 0.006f, z), 0.04f, 0.012f, 0.04f, Black);
        }

        /// <summary>
        /// Wooden tongue depressors lying flat, fanned out when there are several: P n (1, 1–6). Colours: wood.
        /// </summary>
        private static void WsTongueDepressor(ItemMesh m, ShapeArgs a)
        {
            int n = (int)Math.Clamp(MathF.Round(a.P("n", 1f)), 1f, 6f);
            Rgba wood = a.C(0, "#E3CFA4");
            const float l = 0.152f, w = 0.018f, t = 0.0018f;
            float[] xz = WsRoundRect(l, w, w * 0.5f, 6);
            m.Surface = ItemSurface.Wood;
            for (int i = 0; i < n; i++)
            {
                Xf xf = Xf.Move(-0.06f, 0f, 0f) * Xf.RotY((i - (n - 1) * 0.5f) * 9f) * Xf.Move(0.06f, 0f, 0f);
                float y0 = i * t * 1.02f;
                Rgba c = wood.Darker(0.04f * (i % 2));
                WsFlatExtrude(m, xf, xz, y0, t, c, c.Darker(0.15f));
                foreach (float z in new[] { -0.003f, 0.004f }) WsDecalUp(m, xf, -0.055f, z - 0.0003f, 0.05f, z + 0.0003f, y0 + t + 0.0002f, c.Darker(0.1f));
            }
        }

        /// <summary>
        /// A desk nameplate: a wooden wedge with a blank brass plate on its sloping front; 0.2 m wide, no P keys. Colours:
        /// wood, plate, plate border.
        /// </summary>
        private static void WsNameplate(ItemMesh m, ShapeArgs a)
        {
            Rgba wood = a.C(0, "#5A3A22"), plate = a.C(1, "#C9A227"), border = a.C(2, WsHex(plate.Darker(0.3f)));
            m.Surface = ItemSurface.Wood;
            Prim.Extrude(m, Xf.RotY(90f), new[] { 0.03f, 0f, -0.03f, 0f, -0.03f, 0.006f, 0.012f, 0.05f, 0.03f, 0.05f }, 0.2f, wood, wood.Darker(0.12f));
            float z0 = -0.03f, y0 = 0.006f, z1 = 0.012f, y1 = 0.05f;
            P3 nrm = new P3(0f, z1 - z0, y1 - y0).Normalized(P3.Up);
            Xf face = Xf.Move(0f, (y0 + y1) * 0.5f + nrm.Y * 0.001f, -(z0 + z1) * 0.5f + nrm.Z * 0.001f) * Xf.RotX(MathF.Atan2(nrm.Z, nrm.Y) * 180f / MathF.PI);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, face, 0.17f, 0.0016f, 0.05f, plate);
            Prim.Box(m, face * Xf.Move(0f, 0.0003f, 0f), 0.156f, 0.0016f, 0.038f, border);
            Prim.Box(m, face * Xf.Move(0f, 0.0006f, 0f), 0.15f, 0.0016f, 0.032f, plate.Lighter(0.1f));
            foreach (float x in new[] { -0.078f, 0.078f }) Prim.Sphere(m, face * Xf.Move(x, 0.001f, 0f), 0.0025f, plate.Darker(0.15f), 8);
        }

        /// <summary>
        /// A bowling pin with two neck stripes: P nails (0; 1 drives nails through the body, the improvised weapon). Colours:
        /// pin, stripes, nails.
        /// </summary>
        private static void WsBowlingPin(ItemMesh m, ShapeArgs a)
        {
            Rgba pin = a.C(0, "#F2F0EA"), stripe = a.C(1, "#B0282A"), nail = a.C(2, "#8A8F96");
            m.Surface = ItemSurface.Plain;
            WsBandedLathe(m, Xf.Identity,
                new[] { 0.026f, 0.04f, 0.055f, 0.0605f, 0.057f, 0.045f, 0.03f, 0.0228f, 0.024f, 0.03f, 0.032f, 0.03f, 0.022f, 0.01f, 0.0001f },
                new[] { 0f, 0.03f, 0.07f, 0.114f, 0.155f, 0.2f, 0.235f, 0.255f, 0.28f, 0.31f, 0.33f, 0.352f, 0.37f, 0.379f, 0.381f }, 24, pin,
                new[] { 0.26f, 0.268f, 0.278f, 0.286f }, new[] { stripe, stripe }, true, false);
            if (!a.Flag("nails")) return;
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 10; i++)
            {
                float ang = (i * 77f + 15f) * MathF.PI / 180f, y = 0.07f + 0.012f * i, r = 0.045f + 0.012f * MathF.Sin(i * 1.3f);
                P3 dir = new P3(MathF.Cos(ang), 0.15f, MathF.Sin(ang)).Normalized(P3.Right);
                P3 at = new P3(dir.X * r * 0.85f, y, dir.Z * r * 0.85f);
                Prim.Rod(m, Xf.Identity, at, at + dir * 0.05f, 0.0016f, 6, nail);
            }
        }

        /// <summary>
        /// A hexagonal dumbbell lying on a flat of its heads, with a knurled grip: P s (scale, 1 = 0.25 m long, 0.5–1.6).
        /// Colours: heads, end caps, grip.
        /// </summary>
        private static void WsDumbbell(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.5f, 1.6f), R = 0.055f * s, y0 = 0.065f * s, y1 = 0.125f * s, bev = 0.006f * s;
            Rgba heads = a.C(0, "#26262A"), cap = a.C(1, "#B8BCC2"), grip = a.C(2, "#B8BCC2");
            Xf xf = Xf.Move(0f, R * 0.866f, 0f) * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Rubber;
            foreach (float sg in new[] { -1f, 1f })
            {
                float a0 = sg > 0f ? y0 : -y1, a1 = sg > 0f ? y1 : -y0;
                WsFacets(m, xf, new List<P3[]> { WsPolyRing(6, R * 0.92f, R * 0.92f, a0, 30f), WsPolyRing(6, R, R, a0 + bev, 30f), WsPolyRing(6, R, R, a1 - bev, 30f), WsPolyRing(6, R * 0.92f, R * 0.92f, a1, 30f) }, heads);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Disc(m, xf, R * 0.45f, y1 + 0.0005f, 16, P3.Up, cap);
            Prim.Disc(m, xf, R * 0.45f, -y1 - 0.0005f, 16, new P3(0f, -1f, 0f), cap);
            WsBandedLathe(m, xf, new[] { 0.017f * s, 0.016f * s, 0.016f * s, 0.017f * s }, new[] { -y0, -y0 + 0.008f * s, y0 - 0.008f * s, y0 }, 16, grip,
                new[] { -0.048f * s, -0.006f * s, 0.006f * s, 0.048f * s }, new[] { grip.Darker(0.3f), grip.Darker(0.3f) }, false, false);
        }

        /// <summary>
        /// A sink plunger held by its wooden handle, the rubber cup towards +X: P wire (0; 1 wraps barbed wire round the cup end,
        /// the improvised weapon). Colours: cup, handle, wire.
        /// </summary>
        private static void WsPlunger(ItemMesh m, ShapeArgs a)
        {
            Rgba cup = a.C(0, "#8E2A22"), stick = a.C(1, "#9C7048"), wire = a.C(2, "#8A8F96");
            Handle(m, -0.08f, 0.4f, 0.012f, stick, ItemSurface.Wood);
            m.Surface = ItemSurface.Rubber;
            Xf c = Xf.Move(0.38f, 0f, 0f) * Xf.RotZ(-90f);
            new Profile().At(0.017f, 0f, cup).At(0.02f, 0.015f, cup).At(0.045f, 0.04f, cup).At(0.062f, 0.065f, cup).At(0.066f, 0.078f, cup).At(0.06f, 0.08f, cup).Crease(cup.Darker(0.35f))
                .At(0.05f, 0.072f, cup.Darker(0.35f)).At(0.02f, 0.045f, cup.Darker(0.45f)).At(0.0001f, 0.04f, cup.Darker(0.45f)).Lathe(m, c, 22, false, false);
            if (!a.Flag("wire")) return;
            m.Surface = ItemSurface.Metal;
            var helix = new P3[40];
            for (int i = 0; i < 40; i++)
            {
                float t = i / 39f, ang = t * 7f * 2f * MathF.PI;
                helix[i] = new P3(0.2f + 0.17f * t, 0.0155f * MathF.Sin(ang), 0.0155f * MathF.Cos(ang));
            }
            Prim.Tube(m, Xf.Identity, helix, new[] { 0.0012f }, 5, wire);
            for (int i = 2; i < 40; i += 5)
            {
                P3 p = helix[i];
                P3 o = new P3(0f, p.Y, p.Z).Normalized(P3.Up);
                Prim.Rod(m, Xf.Identity, p - o * 0.002f, p + o * 0.009f + new P3(0.004f, 0f, 0f), 0.0008f, 4, wire);
            }
        }
    }
}
