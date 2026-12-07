using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Raw and building materials: timber, masonry, metal stock, fasteners, wire and rope, sheet goods, textiles,
    /// natural resources (rock, ore, clay, hide, fibre, bones, feathers) and scrap. Colour 0 is the main material,
    /// 1 the secondary (end grain, cut face, veins, inside), 2 a detail (knots, holes, ties). P count (1..8) is how
    /// many pieces a pile or bundle shows; l, w, h are sizes in metres. Irregular lumps vary with the item's seed.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterMaterials()
        {
            const string g = "materials";
            Add(g, "plank", ItemPose.Flat, MatGrounded(MatPlank));
            Add(g, "log", ItemPose.Upright, MatGrounded(MatLog));
            Add(g, "sticks", ItemPose.Flat, MatGrounded(MatSticks));
            Add(g, "brick", ItemPose.Upright, MatGrounded(MatBrick));
            Add(g, "block", ItemPose.Upright, MatGrounded(MatBlock));
            Add(g, "sheet_metal", ItemPose.Flat, MatGrounded(MatSheetMetal));
            Add(g, "bar", ItemPose.Flat, MatGrounded(MatBar));
            Add(g, "pipe", ItemPose.Flat, MatGrounded(MatPipe));
            Add(g, "rod", ItemPose.Flat, MatGrounded(MatRod));
            Add(g, "wire_coil", ItemPose.Flat, MatGrounded(MatWireCoil));
            Add(g, "rope_coil", ItemPose.Flat, MatGrounded(MatRopeCoil));
            Add(g, "tape_roll", ItemPose.Upright, MatGrounded(MatTapeRoll));
            Add(g, "nails", ItemPose.Flat, MatGrounded(MatNails));
            Add(g, "screws", ItemPose.Flat, MatGrounded(MatScrews));
            Add(g, "glass_pane", ItemPose.Upright, MatGrounded(MatGlassPane));
            Add(g, "rock", ItemPose.Upright, MatGrounded(MatRock));
            Add(g, "ore", ItemPose.Upright, MatGrounded(MatOre));
            Add(g, "scrap", ItemPose.Upright, MatGrounded(MatScrap));
            Add(g, "tarp", ItemPose.Flat, MatGrounded(MatTarp));
            Add(g, "cloth", ItemPose.Flat, MatGrounded(MatCloth));
            Add(g, "hide", ItemPose.Flat, MatGrounded(MatHide));
            Add(g, "fiber", ItemPose.Flat, MatGrounded(MatFiber));
            Add(g, "tile", ItemPose.Flat, MatGrounded(MatTile));
            Add(g, "shingles", ItemPose.Flat, MatGrounded(MatShingles));
            Add(g, "clay", ItemPose.Upright, MatGrounded(MatClay));
            Add(g, "charcoal", ItemPose.Upright, MatGrounded(MatCharcoal));
            Add(g, "gear", ItemPose.Flat, MatGrounded(MatGear));
            Add(g, "spring", ItemPose.Upright, MatGrounded(MatSpring));
            Add(g, "chain", ItemPose.Flat, MatGrounded(MatChain));
            Add(g, "hinge", ItemPose.Flat, MatGrounded(MatHinge));
            Add(g, "bolt", ItemPose.Flat, MatGrounded(MatBolt));
            Add(g, "nut", ItemPose.Flat, MatGrounded(MatNut));
            Add(g, "plywood", ItemPose.Flat, MatGrounded(MatPlywood));
            Add(g, "drywall", ItemPose.Flat, MatGrounded(MatDrywall));
            Add(g, "pole", ItemPose.Flat, MatGrounded(MatPole));
            Add(g, "beam", ItemPose.Flat, MatGrounded(MatBeam));
            Add(g, "ingot", ItemPose.Upright, MatGrounded(MatIngot));
            Add(g, "sandpaper", ItemPose.Flat, MatGrounded(MatSandpaper));
            Add(g, "insulation", ItemPose.Upright, MatGrounded(MatInsulation));
            Add(g, "foam", ItemPose.Upright, MatGrounded(MatFoam));
            Add(g, "bones", ItemPose.Flat, MatGrounded(MatBones));
            Add(g, "feathers", ItemPose.Flat, MatGrounded(MatFeathers));
            Add(g, "wax", ItemPose.Upright, MatGrounded(MatWax));
            Add(g, "mesh", ItemPose.Flat, MatGrounded(MatMesh));
        }

        // ---------------------------------------------------------------- helpers (shared with the misc family)

        /// <summary>Clamps <paramref name="v"/> to [lo, hi]; NaN becomes lo.</summary>
        private static float MatClamp(float v, float lo, float hi) => float.IsNaN(v) ? lo : v < lo ? lo : v > hi ? hi : v;

        /// <summary>Pieces in a pile or bundle: P count, clamped to 1..8.</summary>
        private static int MatCount(ShapeArgs a, int fallback) => (int)MatClamp(MathF.Round(a.P("count", fallback)), 1f, 8f);

        /// <summary>Parameter <paramref name="key"/> (default <paramref name="fallback"/>) clamped to a plausible range.</summary>
        private static float MatSize(ShapeArgs a, string key, float fallback, float lo, float hi) => MatClamp(a.P(key, fallback), lo, hi);

        /// <summary>A colour lightened (t &gt; 0) or darkened (t &lt; 0, t in −0.5..0.5) by up to <paramref name="k"/>.</summary>
        private static Rgba MatTone(Rgba c, float t, float k) => t >= 0f ? c.Lighter(t * 2f * k) : c.Darker(-t * 2f * k);

        /// <summary>
        /// Wraps a builder so its model rests on y = 0 for any parameters (piles, lumps and leaning things whose lowest
        /// point moves with their sizes). For lying and standing poses only: handled items hang from the grip.
        /// </summary>
        private static ShapeBuilder MatGrounded(ShapeBuilder build) => (m, a) =>
        {
            build(m, a);
            if (m.VertexCount == 0) return;
            m.Bounds(out P3 lo, out _);
            if (MathF.Abs(lo.Y) > 1e-5f) m.Transform(Xf.Move(0f, -lo.Y, 0f));
        };

        /// <summary>The turn that lays a long Flat piece (built along X) diagonally across the icon, low left to high right.</summary>
        private static Xf MatDiag => Xf.RotY(74f);

        /// <summary>A frame at <paramref name="at"/> whose Y axis points along <paramref name="up"/> (discs and stubs on a surface).</summary>
        private static Xf MatFrame(P3 at, P3 up)
        {
            P3 n = up.Normalized(P3.Up);
            P3 t = P3.Cross(MathF.Abs(n.Y) > 0.9f ? P3.Right : P3.Up, n).Normalized(P3.Forward);
            P3 b = P3.Cross(t, n);
            return new Xf { M00 = t.X, M10 = t.Y, M20 = t.Z, M01 = n.X, M11 = n.Y, M21 = n.Z, M02 = b.X, M12 = b.Y, M22 = b.Z, T = at };
        }

        /// <summary>Centres (across, up) of a low pyramid pile of n long pieces, bottom course first.</summary>
        private static List<(float x, float y)> MatPile(int n, float spacing, float height, bool round)
        {
            int[] courses;
            switch (n)
            {
                case 1: courses = new[] { 1 }; break;
                case 2: courses = new[] { 2 }; break;
                case 3: courses = new[] { 2, 1 }; break;
                case 4: courses = new[] { 3, 1 }; break;
                case 5: courses = new[] { 3, 2 }; break;
                case 6: courses = new[] { 3, 2, 1 }; break;
                case 7: courses = new[] { 4, 3 }; break;
                default: courses = new[] { 4, 3, 1 }; break;
            }
            var list = new List<(float x, float y)>();
            float y = height * 0.5f;
            foreach (int k in courses)
            {
                for (int i = 0; i < k; i++) list.Add(((i - (k - 1) * 0.5f) * spacing, y));
                y += round ? height * 0.866f : height;
            }
            return list;
        }

        /// <summary>Ground spots for n lumps around the first one (rocks, ore, charcoal).</summary>
        private static List<P3> MatScatter(int n, float r, ShapeArgs a, int salt)
        {
            var list = new List<P3> { P3.Zero };
            for (int i = 1; i < n; i++)
            {
                float ang = i * 2.4f + a.Rand(salt + i) * 0.8f, d = r * (1.05f + 0.3f * a.Rand(salt + 20 + i)) * (i < 6 ? 1f : 1.75f);
                list.Add(new P3(d * MathF.Cos(ang), 0f, d * MathF.Sin(ang)));
            }
            return list;
        }

        /// <summary>Where brick or block i of n sits in a stack of two per course, each course turned 90°.</summary>
        private static Xf MatBond(int i, int n, float w, float h)
        {
            int course = i / 2, slot = i % 2;
            bool single = course * 2 + 1 == n;
            float off = single ? 0f : (slot == 0 ? -1f : 1f) * (w * 0.5f + 0.003f);
            return (course % 2 == 0 ? Xf.Identity : Xf.RotY(90f)) * Xf.Move(0f, course * (h + 0.002f), off);
        }

        /// <summary>A star-shaped irregular outline (x, y pairs) of k points: scrap plates, flakes.</summary>
        private static float[] MatPoly(ShapeArgs a, int salt, int k, float r, float jag)
        {
            var xy = new float[k * 2];
            for (int i = 0; i < k; i++)
            {
                float ang = 2f * MathF.PI * (i + (a.Rand(salt + i) - 0.5f) * 0.5f) / k, rr = r * (1f - jag * a.Rand(salt + 40 + i));
                xy[2 * i] = rr * MathF.Cos(ang);
                xy[2 * i + 1] = rr * MathF.Sin(ang);
            }
            return xy;
        }

        /// <summary>Thin streaks along X on a top face at height y within half-width hw (wood grain).</summary>
        private static void MatGrain(ItemMesh m, Xf xf, float l, float hw, float y, Rgba c, ShapeArgs a, int salt, int count)
        {
            for (int k = 0; k < count; k++)
            {
                float z = (a.Rand(salt + k) - 0.5f) * hw * 1.6f, t = hw * 0.035f;
                float x0 = -l * (0.18f + 0.3f * a.Rand(salt + 10 + k)), x1 = l * (0.18f + 0.3f * a.Rand(salt + 20 + k));
                Prim.Quad(m, xf, new P3(x0, y, z - t), new P3(x1, y, z - t), new P3(x1, y, z + t), new P3(x0, y, z + t), P3.Up, c);
            }
        }

        /// <summary>
        /// A flat disc at height y made of concentric bands (end grain, coin faces, roll sides): radii from the rim
        /// inwards (the last near 0), one colour per band, facing up or down.
        /// </summary>
        private static void MatBands(ItemMesh m, Xf xf, float y, bool up, float[] radii, Rgba[] cols, int segs)
        {
            var r = new List<float>();
            var c = new List<Rgba>();
            int nb = Math.Min(cols.Length, radii.Length - 1);
            // The lathe's normal follows the walk: inwards faces up, outwards faces down.
            for (int k = 0; k < nb; k++)
            {
                int b = up ? k : nb - 1 - k;
                float outer = Math.Max(1e-4f, radii[b]), inner = Math.Max(1e-4f, radii[b + 1]);
                r.Add(up ? outer : inner);
                r.Add(up ? inner : outer);
                c.Add(cols[b]);
                c.Add(cols[b]);
            }
            var yy = new float[r.Count];
            for (int i = 0; i < yy.Length; i++) yy[i] = y;
            Prim.Lathe(m, xf, r.ToArray(), yy, segs, cols[0], c.ToArray(), false, false);
        }

        /// <summary>A flat ring (washer, hub, roll) on y = 0 around Y, with its bore coloured apart.</summary>
        private static void MatRing(ItemMesh m, Xf xf, float ri, float ro, float h, int segs, Rgba c, Rgba inner)
        {
            ri = MatClamp(ri, 1e-4f, ro * 0.98f);
            Prim.Lathe(m, xf, new[] { ri, ro, ro, ro, ro, ri, ri, ri }, new[] { 0f, 0f, 0f, h, h, h, h, 0f }, segs, c,
                new[] { c, c, c, c, c, c, inner, inner }, false, false);
        }

        /// <summary>A closed loop of cord around the X axis at <paramref name="x"/> (ties around bundles).</summary>
        private static void MatLoop(ItemMesh m, Xf xf, float x, float hz, float hy, float cy, float tube, Rgba c)
        {
            const int N = 16;
            var path = new P3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float t = 2f * MathF.PI * i / N;
                path[i] = new P3(x, cy + hy * MathF.Sin(t), hz * MathF.Cos(t));
            }
            Prim.Tube(m, xf, path, new[] { tube }, 5, c, false);
        }

        /// <summary>A single triangle facing <paramref name="n"/>.</summary>
        private static void MatTri(ItemMesh m, Xf xf, P3 a, P3 b, P3 c, P3 n, Rgba col)
        {
            P3 wn = xf.Normal(n);
            m.Tri(m.Vertex(xf.Point(a), wn, col), m.Vertex(xf.Point(b), wn, col), m.Vertex(xf.Point(c), wn, col));
        }

        /// <summary>A double-sided strip between two polylines (flaps, vanes), coloured per station.</summary>
        private static void MatRibbon(ItemMesh m, Xf xf, P3[] left, P3[] right, Func<int, Rgba> colorAt)
        {
            int n = Math.Min(left.Length, right.Length);
            if (n < 2) return;
            foreach (float side in new[] { 1f, -1f })
            {
                int first = m.VertexCount;
                for (int i = 0; i < n; i++)
                {
                    int i0 = Math.Max(0, i - 1), i1 = Math.Min(n - 1, i + 1);
                    P3 along = left[i1] + right[i1] - left[i0] - right[i0];
                    P3 across = right[i] - left[i];
                    if (across.Length < 1e-7f) across = right[i0] - left[i0];
                    P3 nrm = P3.Cross(along, across).Normalized(P3.Up) * side;
                    Rgba c = colorAt(i);
                    m.Vertex(xf.Point(left[i]), xf.Normal(nrm), c);
                    m.Vertex(xf.Point(right[i]), xf.Normal(nrm), c);
                }
                for (int i = 0; i < n - 1; i++) m.Quad(first + 2 * i, first + 2 * i + 1, first + 2 * i + 3, first + 2 * i + 2);
            }
        }

        /// <summary>A box tapering from a bottom rectangle (bx, bz) to a top one (tx, tz), height h, on y = 0, flat faces.</summary>
        private static void MatFrustum(ItemMesh m, Xf xf, float bx, float bz, float tx, float tz, float h, Rgba side, Rgba top)
        {
            var b = new[] { new P3(-bx / 2, 0, -bz / 2), new P3(bx / 2, 0, -bz / 2), new P3(bx / 2, 0, bz / 2), new P3(-bx / 2, 0, bz / 2) };
            var t = new[] { new P3(-tx / 2, h, -tz / 2), new P3(tx / 2, h, -tz / 2), new P3(tx / 2, h, tz / 2), new P3(-tx / 2, h, tz / 2) };
            Prim.Quad(m, xf, t[0], t[1], t[2], t[3], P3.Up, top);
            Prim.Quad(m, xf, b[0], b[1], b[2], b[3], new P3(0, -1, 0), side);
            var mid = new P3(0f, h * 0.5f, 0f);
            for (int k = 0; k < 4; k++)
            {
                P3 p = b[k], q = b[(k + 1) % 4], r = t[(k + 1) % 4], s = t[k];
                P3 n = P3.Cross(q - p, s - p).Normalized(P3.Up);
                if (P3.Dot(n, (p + q + r + s) * 0.25f - mid) < 0f) n = -n;
                Prim.Quad(m, xf, p, q, r, s, n, side);
            }
        }

        /// <summary>
        /// A hexagonal prism on y = 0 around Y (nut, bolt head): across flats <paramref name="af"/>, height h, a flat
        /// facing ±X; with <paramref name="hole"/> &gt; 0 a threaded bore through it, <paramref name="segs"/> around.
        /// </summary>
        private static void MatHex(ItemMesh m, Xf xf, float af, float h, float hole, Rgba c, Rgba inner, int segs = 24)
        {
            float ap = af * 0.5f, R = ap / MathF.Cos(MathF.PI / 6f);
            var corner = new P3[6];
            for (int k = 0; k < 6; k++)
            {
                float ang = MathF.PI / 6f + k * MathF.PI / 3f;
                corner[k] = new P3(R * MathF.Cos(ang), 0f, R * MathF.Sin(ang));
            }
            var up = new P3(0f, h, 0f);
            for (int k = 0; k < 6; k++)
            {
                P3 p = corner[k], q = corner[(k + 1) % 6];
                P3 n = new P3((p.X + q.X) * 0.5f, 0f, (p.Z + q.Z) * 0.5f).Normalized(P3.Right);
                Prim.Quad(m, xf, p, q, q + up, p + up, n, c);
            }
            if (hole <= 0f)
            {
                foreach (bool top in new[] { false, true })
                {
                    P3 wn = xf.Normal(top ? P3.Up : new P3(0f, -1f, 0f));
                    float y = top ? h : 0f;
                    int centre = m.Vertex(xf.Point(new P3(0f, y, 0f)), wn, c);
                    int first = m.VertexCount;
                    for (int k = 0; k <= 6; k++) m.Vertex(xf.Point(corner[k % 6] + new P3(0f, y, 0f)), wn, c);
                    for (int k = 0; k < 6; k++) m.Tri(centre, first + k, first + k + 1);
                }
                return;
            }
            hole = Math.Min(hole, ap * 0.85f);
            int N = Math.Max(6, segs);
            foreach (bool top in new[] { false, true })
            {
                P3 wn = xf.Normal(top ? P3.Up : new P3(0f, -1f, 0f));
                float y = top ? h : 0f;
                int first = m.VertexCount;
                for (int i = 0; i <= N; i++)
                {
                    float ang = 2f * MathF.PI * i / N;
                    float rel = ang - MathF.Round(ang / (MathF.PI / 3f)) * (MathF.PI / 3f);
                    float ro = ap / MathF.Cos(rel);
                    m.Vertex(xf.Point(new P3(ro * MathF.Cos(ang), y, ro * MathF.Sin(ang))), wn, c);
                    m.Vertex(xf.Point(new P3(hole * MathF.Cos(ang), y, hole * MathF.Sin(ang))), wn, c);
                }
                for (int i = 0; i < N; i++) m.Quad(first + 2 * i, first + 2 * i + 2, first + 2 * i + 3, first + 2 * i + 1);
            }
            int nr = N >= 24 ? 9 : 3;
            var rr = new float[nr];
            var yy = new float[nr];
            var cc = new Rgba[nr];
            for (int i = 0; i < nr; i++)
            {
                yy[i] = h * (1f - i / (nr - 1f));
                rr[i] = hole * (i % 2 == 0 ? 1f : 0.86f);
                cc[i] = i % 2 == 0 ? inner : inner.Darker(0.35f);
            }
            Prim.Lathe(m, xf, rr, yy, N, inner, cc, false, false);
        }

        /// <summary>
        /// An irregular lump resting on y = 0 (rock, ore, clay, charcoal): a sphere of radii rx, ry, rz whose radius is
        /// varied by a few random waves over the direction (so it has no seam), flattened underneath. Faceted lumps get
        /// one normal per triangle (broken stone); smooth ones share vertices. <paramref name="paint"/> colours a face or
        /// vertex from its unit direction and a random 0..1; a share of faces can become metal flecks.
        /// </summary>
        private static void MatLump(ItemMesh m, Xf xf, float rx, float ry, float rz, int seed, float rough, bool faceted,
            Func<P3, float, Rgba> paint, int nu = 10, int nv = 7, float fleckShare = 0f, Rgba fleck = default)
        {
            ItemSurface baseSurface = m.Surface;
            nu = Math.Max(5, nu);
            nv = Math.Max(3, nv);
            var dirs = new P3[4];
            var freq = new float[4];
            var phase = new float[4];
            for (int k = 0; k < 4; k++)
            {
                float th = IconCanvas.Hash01(seed, k, 1) * MathF.PI * 2f, z = IconCanvas.Hash01(seed, k, 2) * 2f - 1f, s = MathF.Sqrt(Math.Max(0f, 1f - z * z));
                dirs[k] = new P3(s * MathF.Cos(th), z, s * MathF.Sin(th));
                freq[k] = 1.1f + 1.4f * IconCanvas.Hash01(seed, k, 3) + k * 0.45f;
                phase[k] = IconCanvas.Hash01(seed, k, 4) * MathF.PI * 2f;
            }
            var pos = new List<P3>();
            var dir = new List<P3>();
            void Point(P3 d)
            {
                float v = 0f, wsum = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float wk = 1f / (1f + k);
                    v += wk * MathF.Sin(freq[k] * P3.Dot(dirs[k], d) * MathF.PI + phase[k]);
                    wsum += wk;
                }
                float s = 1f + rough * v / wsum;
                dir.Add(d);
                pos.Add(new P3(d.X * rx * s, d.Y * ry * s, d.Z * rz * s));
            }
            Point(new P3(0f, -1f, 0f));
            for (int j = 1; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    float ju = faceted ? (IconCanvas.Hash01(seed, i, j + 50) - 0.5f) * 0.5f : 0f;
                    float jv = faceted ? (IconCanvas.Hash01(seed, i, j + 90) - 0.5f) * 0.35f : 0f;
                    float v = -MathF.PI / 2f + MathF.PI * (j + jv) / nv, u = 2f * MathF.PI * (i + ju) / nu;
                    Point(new P3(MathF.Cos(v) * MathF.Cos(u), MathF.Sin(v), MathF.Cos(v) * MathF.Sin(u)));
                }
            Point(P3.Up);
            float floor = -ry * 0.55f, minY = float.MaxValue;
            for (int i = 0; i < pos.Count; i++)
            {
                P3 p = pos[i];
                if (p.Y < floor) p.Y = floor;
                pos[i] = p;
                minY = Math.Min(minY, p.Y);
            }
            for (int i = 0; i < pos.Count; i++) pos[i] = new P3(pos[i].X, pos[i].Y - minY, pos[i].Z);
            var centre = new P3(0f, -minY, 0f);
            int top = pos.Count - 1;
            int V(int i, int j) => 1 + (j - 1) * nu + ((i % nu) + nu) % nu;
            var tris = new List<int>();
            for (int i = 0; i < nu; i++)
            {
                tris.Add(0); tris.Add(V(i + 1, 1)); tris.Add(V(i, 1));
                for (int j = 1; j < nv - 1; j++)
                {
                    tris.Add(V(i, j)); tris.Add(V(i + 1, j)); tris.Add(V(i + 1, j + 1));
                    tris.Add(V(i, j)); tris.Add(V(i + 1, j + 1)); tris.Add(V(i, j + 1));
                }
                tris.Add(top); tris.Add(V(i, nv - 1)); tris.Add(V(i + 1, nv - 1));
            }
            if (faceted)
            {
                for (int t = 0; t < tris.Count; t += 3)
                {
                    P3 pa = pos[tris[t]], pb = pos[tris[t + 1]], pc = pos[tris[t + 2]];
                    P3 mid = (pa + pb + pc) * (1f / 3f);
                    P3 n = P3.Cross(pb - pa, pc - pa).Normalized(P3.Up);
                    if (P3.Dot(n, mid - centre) < 0f) n = -n;
                    bool isFleck = fleckShare > 0f && IconCanvas.Hash01(seed, t, 78) < fleckShare;
                    Rgba c = isFleck ? fleck : paint((mid - centre).Normalized(P3.Up), IconCanvas.Hash01(seed, t, 77));
                    m.Surface = isFleck ? ItemSurface.Metal : baseSurface;
                    P3 wn = xf.Normal(n);
                    m.Tri(m.Vertex(xf.Point(pa), wn, c), m.Vertex(xf.Point(pb), wn, c), m.Vertex(xf.Point(pc), wn, c));
                }
                m.Surface = baseSurface;
                return;
            }
            var acc = new P3[pos.Count];
            for (int t = 0; t < tris.Count; t += 3)
            {
                P3 pa = pos[tris[t]], pb = pos[tris[t + 1]], pc = pos[tris[t + 2]];
                P3 n = P3.Cross(pb - pa, pc - pa);
                if (P3.Dot(n, (pa + pb + pc) * (1f / 3f) - centre) < 0f) n = -n;
                acc[tris[t]] = acc[tris[t]] + n;
                acc[tris[t + 1]] = acc[tris[t + 1]] + n;
                acc[tris[t + 2]] = acc[tris[t + 2]] + n;
            }
            int start = m.VertexCount;
            for (int i = 0; i < pos.Count; i++)
                m.Vertex(xf.Point(pos[i]), xf.Normal(acc[i].Normalized(dir[i])), paint(dir[i], IconCanvas.Hash01(seed, i, 79)));
            for (int t = 0; t < tris.Count; t += 3) m.Tri(start + tris[t], start + tris[t + 1], start + tris[t + 2]);
        }

        // ---------------------------------------------------------------- timber

        /// <summary>
        /// Sawn planks in a small pile: P count (3, 1..8), l (1.0 m), w (0.14), h (0.025, thickness).
        /// Colours: wood, end grain, knots.
        /// </summary>
        private static void MatPlank(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float l = MatSize(a, "l", 1f, 0.1f, 6f), w = MatSize(a, "w", 0.14f, 0.02f, 0.6f), h = MatSize(a, "h", 0.025f, 0.004f, 0.3f);
            Rgba wood = a.C(0, "#C9A06B"), end = a.C(1, "#E4C793"), knot = a.C(2, "#6B4526");
            m.Surface = ItemSurface.Wood;
            List<(float x, float y)> pile = MatPile(n, w * 1.18f, h, false);
            for (int i = 0; i < pile.Count; i++)
            {
                Rgba c = MatTone(wood, a.Rand(20 + i) - 0.5f, 0.14f);
                float stagger = n == 1 ? 0f : ((i % 2) * 2f - 1f) * l * 0.08f + (a.Rand(10 + i) - 0.5f) * l * 0.06f;
                Xf at = MatDiag * Xf.Move(stagger, pile[i].y, pile[i].x) * Xf.RotY((a.Rand(30 + i) - 0.5f) * 7f);
                Prim.Box6(m, at, l, h, w, end, end, c, c, c, c);
                float top = h * 0.5f + 0.0004f;
                MatGrain(m, at, l, w * 0.5f, top, c.Darker(0.16f), a, 40 + i * 9, 3);
                for (int k = 0; k < 2; k++)
                {
                    float kx = (a.Rand(60 + i * 3 + k) - 0.5f) * l * 0.75f, kz = (a.Rand(80 + i * 3 + k) - 0.5f) * w * 0.5f;
                    Prim.Disc(m, at * Xf.Move(kx, top + 0.0002f, kz) * Xf.Scale(1.8f, 1f, 1f), w * 0.07f, 0f, 9, P3.Up, knot);
                }
            }
        }

        /// <summary>The cut end of a trunk or pole: a bark rim, then wood with growth rings around the pith.</summary>
        private static void MatEndGrain(ItemMesh m, Xf xf, float r, float y, bool up, Rgba bark, Rgba wood, Rgba ring, int segs)
        {
            if (segs < 10)
            {
                // Piles: fewer rings, so many pieces stay within the triangle budget.
                MatBands(m, xf, y, up, new[] { r, r * 0.88f, r * 0.42f, 0f }, new[] { bark, wood, ring }, segs);
                return;
            }
            MatBands(m, xf, y, up, new[] { r, r * 0.9f, r * 0.7f, r * 0.65f, r * 0.42f, r * 0.38f, r * 0.1f, 0f },
                new[] { bark, wood, ring, wood, ring, wood, ring }, segs);
        }

        /// <summary>One log along X centred on the origin, with bumpy bark, cut ends and maybe a branch stub.</summary>
        private static void MatLogPiece(ItemMesh m, Xf at, float l, float r, Rgba bark, Rgba wood, Rgba ring, ShapeArgs a, int salt, int segs, bool stub)
        {
            Xf ax = at * Xf.Move(-l * 0.5f, 0f, 0f) * Xf.RotZ(-90f);
            const int k = 7;
            var rr = new float[k];
            var yy = new float[k];
            var cc = new Rgba[k];
            for (int j = 0; j < k; j++)
            {
                yy[j] = l * j / (k - 1);
                rr[j] = r * (1f + (a.Rand(salt + j) - 0.5f) * 0.1f);
                cc[j] = MatTone(bark, a.Rand(salt + 20 + j) - 0.5f, 0.25f);
            }
            m.Surface = ItemSurface.Wood;
            Prim.Lathe(m, ax, rr, yy, segs, bark, cc, false, false);
            Rgba rim = bark.Darker(0.15f);
            MatEndGrain(m, ax, rr[0], 0f, false, rim, wood, ring, segs);
            MatEndGrain(m, ax, rr[k - 1], l, true, rim, wood, ring, segs);
            if (!stub) return;
            float t = 0.3f + 0.4f * a.Rand(salt + 40), ang = 1.2f + a.Rand(salt + 41) * 1.2f;
            var d = new P3(0f, MathF.Sin(ang), MathF.Cos(ang));
            Xf s = MatFrame(new P3(-l * 0.5f + l * t, 0f, 0f) + d * (r * 0.9f), d + new P3(0.3f, 0f, 0f));
            Prim.Cone(m, at * s, r * 0.2f, r * 0.15f, r * 0.35f, 8, bark);
            Prim.Disc(m, at * s, r * 0.15f, r * 0.35f, 8, P3.Up, wood);
        }

        /// <summary>
        /// A log (or a pile of logs) lying on its side: P count (1, 1..8), l (0.7 m), r (0.1). Colours: bark, end wood, growth rings.
        /// </summary>
        private static void MatLog(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float l = MatSize(a, "l", 0.7f, 0.1f, 6f), r = MatSize(a, "r", 0.1f, 0.01f, 0.8f);
            Rgba bark = a.C(0, "#6E4C32"), wood = a.C(1, "#DDB982"), ring = a.C(2, "#B98A56");
            int segs = n <= 2 ? 16 : n <= 4 ? 12 : n <= 6 ? 9 : 8;
            List<(float x, float y)> pile = MatPile(n, r * 2.05f, r * 2f, true);
            for (int i = 0; i < pile.Count; i++)
            {
                float ri = r * (n == 1 ? 1f : 0.9f + 0.18f * a.Rand(50 + i)), li = l * (n == 1 ? 1f : 0.88f + 0.2f * a.Rand(60 + i));
                Xf at = Xf.RotY(-22f) * Xf.Move((a.Rand(70 + i) - 0.5f) * l * 0.15f, pile[i].y * (ri / r), pile[i].x);
                MatLogPiece(m, at, li, ri, bark, wood, ring, a, 100 + i * 13, segs, n <= 2);
            }
        }

        /// <summary>
        /// A bundle of sticks or kindling: P count (5, 1..8), l (0.45 m), r (0.009), tied (1 = twine round 4+ sticks).
        /// Colours: bark, broken ends, twine.
        /// </summary>
        private static void MatSticks(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 5);
            float l = MatSize(a, "l", 0.45f, 0.05f, 3f), r = MatSize(a, "r", 0.009f, 0.002f, 0.08f);
            Rgba bark = a.C(0, "#7A583A"), inner = a.C(1, "#D8C08F"), twine = a.C(2, "#C9B47E");
            m.Surface = ItemSurface.Wood;
            List<(float x, float y)> pile = MatPile(n, r * 2.3f, r * 2f, true);
            float maxX = 0f, maxY = 0f;
            for (int i = 0; i < pile.Count; i++)
            {
                maxX = Math.Max(maxX, Math.Abs(pile[i].x));
                maxY = Math.Max(maxY, pile[i].y);
                float li = l * (0.82f + 0.3f * a.Rand(10 + i));
                Rgba c = MatTone(bark, a.Rand(20 + i) - 0.5f, 0.22f);
                Xf at = MatDiag * Xf.Move((a.Rand(30 + i) - 0.5f) * l * 0.12f, pile[i].y, pile[i].x) * Xf.RotY((a.Rand(40 + i) - 0.5f) * (n > 3 ? 6f : 16f));
                var path = new P3[6];
                var rad = new float[6];
                for (int k = 0; k < 6; k++)
                {
                    float t = k == 0 ? 0f : k == 5 ? 1f : k == 1 ? 0.02f : k == 4 ? 0.98f : (k - 1) / 3f;
                    float bend = k == 0 || k == 5 ? 0f : (a.Rand(50 + i * 7 + k) - 0.5f) * r * 2.2f;
                    path[k] = new P3(-li * 0.5f + li * t, 0f, bend);
                    rad[k] = r * (1.08f - 0.25f * t);
                }
                Prim.Tube(m, at, path, rad, 7, c, true, k => k == 0 || k == 5 ? inner : c);
                if (a.Rand(60 + i) > 0.35f)
                {
                    P3 from = path[2], dir = new P3(0.8f, 0f, a.Rand(70 + i) > 0.5f ? 0.6f : -0.6f);
                    Prim.Tube(m, at, new[] { from, from + dir * (li * 0.08f), from + dir * (li * 0.16f) }, new[] { r * 0.55f, r * 0.45f, r * 0.35f }, 5, c, true,
                        k => k == 2 ? inner : c);
                }
            }
            if (n >= 4 && a.P("tied", 1f) > 0f)
            {
                m.Surface = ItemSurface.Fabric;
                foreach (float x in new[] { -l * 0.18f, l * 0.18f })
                    MatLoop(m, MatDiag, x, maxX + r * 1.15f, (maxY + r) * 0.5f + r * 0.25f, (maxY + r) * 0.5f, r * 0.22f, twine);
            }
        }

        /// <summary>
        /// A stripped wooden pole with a sharpened end: P count (1, 1..8), l (1.4 m), r (0.035).
        /// Colours: wood, fresh cut (point and end), knots.
        /// </summary>
        private static void MatPole(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float l = MatSize(a, "l", 1.4f, 0.2f, 8f), r = MatSize(a, "r", 0.035f, 0.005f, 0.3f);
            Rgba wood = a.C(0, "#B48C5E"), fresh = a.C(1, "#E2C99A"), knot = a.C(2, "#5E4128");
            List<(float x, float y)> pile = MatPile(n, r * 2.1f, r * 2f, true);
            int segs = n <= 3 ? 14 : 9;
            m.Surface = ItemSurface.Wood;
            for (int i = 0; i < pile.Count; i++)
            {
                Rgba c = MatTone(wood, a.Rand(20 + i) - 0.5f, 0.12f);
                float li = l * (n == 1 ? 1f : 0.9f + 0.15f * a.Rand(30 + i)), tip = r * 3.2f;
                Xf at = MatDiag * Xf.Move((a.Rand(10 + i) - 0.5f) * l * 0.1f, pile[i].y, pile[i].x);
                Xf ax = at * Xf.Move(-li * 0.5f, 0f, 0f) * Xf.RotZ(-90f);
                var p = new Profile();
                for (int j = 0; j <= 6; j++)
                    p.At(r * (1.04f - 0.08f * j / 6f + (a.Rand(40 + i * 9 + j) - 0.5f) * 0.06f), (li - tip) * j / 6f, MatTone(c, a.Rand(50 + i * 9 + j) - 0.5f, 0.12f));
                p.Crease(fresh).At(r * 0.25f, li - tip * 0.15f, fresh).At(r * 0.1f, li, fresh);
                p.Lathe(m, ax, segs, false, true);
                MatEndGrain(m, ax, p.R[0], 0f, false, c.Darker(0.1f), fresh, fresh.Darker(0.18f), segs);
                for (int k = 0; k < 3; k++)
                {
                    float ang = a.Rand(60 + i * 5 + k) * 6.28f, y = (li - tip) * (0.15f + 0.7f * a.Rand(70 + i * 5 + k));
                    var d = new P3(MathF.Cos(ang), 0f, MathF.Sin(ang));
                    Prim.Disc(m, ax * MatFrame(new P3(0f, y, 0f) + d * (r * 1.01f), d) * Xf.Scale(0.7f, 1f, 1.2f), r * 0.28f, 0f, 8, P3.Up, knot);
                }
            }
        }

        /// <summary>
        /// A squared timber beam, or with steel = 1 an I-beam: P count (1, 1..8), l (1.0 m), w (0.12), h (0.12).
        /// Colours: wood or steel, end grain or cut face, checks (cracks) or rust.
        /// </summary>
        private static void MatBeam(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            bool steel = a.Flag("steel");
            float l = MatSize(a, "l", 1f, 0.2f, 8f), w = MatSize(a, "w", 0.12f, 0.02f, 0.6f), h = MatSize(a, "h", 0.12f, 0.02f, 0.6f);
            Rgba main = a.C(0, steel ? "#7E868E" : "#B8905E"), end = a.C(1, steel ? "#B9C0C7" : "#D9B987"), detail = a.C(2, steel ? "#8A5A3A" : "#5A3E26");
            List<(float x, float y)> pile = MatPile(n, w * 1.06f, h, false);
            for (int i = 0; i < pile.Count; i++)
            {
                Rgba c = MatTone(main, a.Rand(20 + i) - 0.5f, 0.1f);
                Xf at = MatDiag * Xf.Move((a.Rand(10 + i) - 0.5f) * l * 0.1f, pile[i].y, pile[i].x);
                if (steel)
                {
                    float tf = h * 0.1f, tw = w * 0.1f;
                    float[] xy =
                    {
                        -w / 2, -h / 2, w / 2, -h / 2, w / 2, -h / 2 + tf, tw / 2, -h / 2 + tf, tw / 2, h / 2 - tf, w / 2, h / 2 - tf,
                        w / 2, h / 2, -w / 2, h / 2, -w / 2, h / 2 - tf, -tw / 2, h / 2 - tf, -tw / 2, -h / 2 + tf, -w / 2, -h / 2 + tf
                    };
                    m.Surface = ItemSurface.Metal;
                    Prim.Extrude(m, at * Xf.RotY(90f), xy, l, end, c);
                    m.Surface = ItemSurface.Rust;
                    Prim.Box(m, at * Xf.Move(l * (a.Rand(30 + i) - 0.5f) * 0.6f, h * 0.5f + 0.0005f, 0f), l * 0.12f, 0.001f, w * 0.7f, detail);
                    continue;
                }
                m.Surface = ItemSurface.Wood;
                Prim.Box6(m, at, l, h, w, end, end, c, c, c, c);
                MatGrain(m, at, l, w * 0.5f, h * 0.5f + 0.0004f, c.Darker(0.15f), a, 40 + i * 9, 3);
                // drying checks along the top and the end faces' rings
                for (int k = 0; k < 2; k++)
                {
                    float z = (a.Rand(60 + i * 3 + k) - 0.5f) * w * 0.5f, x0 = -l * 0.35f * a.Rand(62 + k), x1 = x0 + l * (0.2f + 0.2f * a.Rand(64 + k));
                    Prim.Quad(m, at, new P3(x0, h * 0.5f + 0.0008f, z - 0.0012f), new P3(x1, h * 0.5f + 0.0008f, z - 0.0005f), new P3(x1, h * 0.5f + 0.0008f, z + 0.0005f),
                        new P3(x0, h * 0.5f + 0.0008f, z + 0.0012f), P3.Up, detail);
                }
                foreach (float s in new[] { -1f, 1f })
                    MatBands(m, at * Xf.Move(s * (l * 0.5f + 0.0006f), 0f, 0f) * Xf.RotZ(-90f * s), 0f, true,
                        new[] { Math.Min(w, h) * 0.42f, Math.Min(w, h) * 0.38f, Math.Min(w, h) * 0.2f, Math.Min(w, h) * 0.17f, 0f },
                        new[] { end.Darker(0.12f), end, end.Darker(0.12f), end }, 14);
            }
        }

        /// <summary>
        /// Plywood sheets with layered edges and oval face patches: P count (2, 1..8), l (0.6 m), w (0.45), h (0.018).
        /// Colours: face veneer, inner plies, patches.
        /// </summary>
        private static void MatPlywood(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 2);
            float l = MatSize(a, "l", 0.6f, 0.1f, 3f), w = MatSize(a, "w", 0.45f, 0.05f, 2f), h = MatSize(a, "h", 0.018f, 0.004f, 0.06f);
            Rgba face = a.C(0, "#DDBE8C"), ply = a.C(1, "#8E6A42"), patch = a.C(2, "#EDD7AA");
            m.Surface = ItemSurface.Wood;
            for (int i = 0; i < n; i++)
            {
                Xf at = Xf.RotY(-8f + i * 14f + (a.Rand(10 + i) - 0.5f) * 8f) * Xf.Move((a.Rand(20 + i) - 0.5f) * l * 0.08f, i * h, (a.Rand(30 + i) - 0.5f) * w * 0.08f);
                const int plies = 5;
                for (int k = 0; k < plies; k++)
                {
                    Rgba pc = k % 2 == 0 ? face : ply;
                    Prim.Box6(m, at * Xf.Move(0f, h * (k + 0.5f) / plies, 0f), l, h / plies, w, pc, pc, face, face, pc, pc);
                }
                MatGrain(m, at, l, w * 0.5f, h + 0.0004f, face.Darker(0.12f), a, 40 + i * 9, 5);
                for (int k = 0; k < 2; k++)
                {
                    float px = (a.Rand(60 + i * 3 + k) - 0.5f) * l * 0.6f, pz = (a.Rand(70 + i * 3 + k) - 0.5f) * w * 0.6f;
                    Prim.Disc(m, at * Xf.Move(px, h + 0.0007f, pz) * Xf.Scale(2.4f, 1f, 1f), w * 0.06f, 0f, 10, P3.Up, patch);
                }
            }
        }

        /// <summary>
        /// Drywall (plasterboard) sheets, the top one with a broken corner showing the gypsum core: P count (2, 1..8),
        /// l (0.6 m), w (0.4), h (0.0125). Colours: face paper, gypsum core, back paper.
        /// </summary>
        private static void MatDrywall(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 2);
            float l = MatSize(a, "l", 0.6f, 0.1f, 3f), w = MatSize(a, "w", 0.4f, 0.05f, 2f), h = MatSize(a, "h", 0.0125f, 0.005f, 0.04f);
            Rgba face = a.C(0, "#DCDBD6"), core = a.C(1, "#F6F4EE"), back = a.C(2, "#A39A8A");
            m.Surface = ItemSurface.Matte;
            float hl = l * 0.5f, hw = w * 0.5f, b = Math.Min(l, w) * 0.35f;
            for (int i = 0; i < n; i++)
            {
                bool top = i == n - 1;
                Xf at = Xf.RotY(-8f + i * 12f + (a.Rand(10 + i) - 0.5f) * 8f) * Xf.Move((a.Rand(20 + i) - 0.5f) * l * 0.06f, i * h, (a.Rand(30 + i) - 0.5f) * w * 0.06f);
                var xy = new List<float> { -hl, -hw, hl, -hw };
                if (top)
                {
                    // a jagged break across the corner
                    for (int k = 0; k <= 5; k++)
                    {
                        float t = k / 5f, jag = k == 0 || k == 5 ? 0f : (a.Rand(40 + k) - 0.5f) * b * 0.25f;
                        xy.Add(hl - b * t + jag);
                        xy.Add(hw - b * (1f - t) + jag);
                    }
                }
                else
                {
                    xy.Add(hl);
                    xy.Add(hw);
                }
                xy.Add(-hl);
                xy.Add(hw);
                Xf flat = at * Xf.Move(0f, h * 0.55f, 0f) * Xf.RotX(-90f);
                Prim.Extrude(m, flat, xy.ToArray(), h * 0.9f, face, core);
                Prim.Extrude(m, at * Xf.Move(0f, h * 0.05f, 0f) * Xf.RotX(-90f), xy.ToArray(), h * 0.1f, back, back);
                // taped seam along the long edges
                foreach (float s in new[] { -1f, 1f })
                    Prim.Quad(m, at, new P3(-hl, h + 0.0004f, s * hw * 0.92f), new P3(hl - (top && s < 0f ? b : 0f), h + 0.0004f, s * hw * 0.92f),
                        new P3(hl - (top && s < 0f ? b : 0f), h + 0.0004f, s * hw * 0.86f), new P3(-hl, h + 0.0004f, s * hw * 0.86f), P3.Up, face.Darker(0.07f));
            }
        }

        // ---------------------------------------------------------------- masonry and sheet goods

        /// <summary>
        /// A cored brick, or a crosswise stack: P count (1, 1..8), l (0.215 m), w (0.1025), h (0.065), mortar (1 = remnants on the side).
        /// Colours: brick, mortar, core holes.
        /// </summary>
        private static void MatBrick(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float l = MatSize(a, "l", 0.215f, 0.05f, 0.6f), w = MatSize(a, "w", 0.1025f, 0.03f, 0.3f), h = MatSize(a, "h", 0.065f, 0.02f, 0.2f);
            Rgba brick = a.C(0, "#A9533B"), mortar = a.C(1, "#CFC7B8"), holes = a.C(2, "#4A2219");
            bool remnants = a.P("mortar", 1f) > 0f;
            for (int i = 0; i < n; i++)
            {
                Xf at = MatBond(i, n, w, h) * Xf.RotY((a.Rand(10 + i) - 0.5f) * 4f);
                Rgba c = MatTone(brick, a.Rand(20 + i) - 0.5f, 0.12f);
                m.Surface = ItemSurface.Stone;
                Prim.RoundBox(m, at * Xf.Move(0f, h * 0.5f, 0f), l, h, w, 0.12f, c, 12);
                for (int k = -1; k <= 1; k++) Prim.Disc(m, at * Xf.Move(k * l * 0.3f, 0f, 0f), w * 0.17f, h + 0.0012f, 10, P3.Up, holes);
                if (remnants && i == n - 1)
                    for (int k = 0; k < 3; k++)
                        Prim.Ellipsoid(m, at * Xf.Move(-l * (0.38f - 0.12f * k), h * (0.3f + 0.2f * a.Rand(40 + k)), w * 0.5f), l * (0.08f + 0.05f * a.Rand(50 + k)), h * 0.22f, 0.004f, mortar, 8);
            }
        }

        /// <summary>
        /// A hollow concrete (cinder) block, solid = 1 for a dressed stone block: P count (1, 1..8), l (0.39 m), w (0.19), h (0.19).
        /// Colours: concrete, inside of the cores, chips.
        /// </summary>
        private static void MatBlock(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float l = MatSize(a, "l", 0.39f, 0.05f, 1.2f), w = MatSize(a, "w", 0.19f, 0.03f, 0.6f), h = MatSize(a, "h", 0.19f, 0.03f, 0.6f);
            Rgba conc = a.C(0, "#A19E98"), inside = a.C(1, "#6C6A66"), chip = a.C(2, "#C4C1BA");
            bool solid = a.Flag("solid");
            m.Surface = ItemSurface.Stone;
            for (int i = 0; i < n; i++)
            {
                Xf at = MatBond(i, n, w, h) * Xf.RotY((a.Rand(10 + i) - 0.5f) * 3f);
                Rgba c = MatTone(conc, a.Rand(20 + i) - 0.5f, 0.08f);
                if (solid)
                {
                    Prim.RoundBox(m, at * Xf.Move(0f, h * 0.5f, 0f), l, h, w, 0.1f, c, 12);
                    continue;
                }
                float t = w * 0.17f, zIn = w * 0.5f - t * 0.5f, iz = w - 2f * t;
                Prim.Box6(m, at * Xf.Move(0f, h * 0.5f, zIn), l, h, t, c, c, c, c, c, inside);
                Prim.Box6(m, at * Xf.Move(0f, h * 0.5f, -zIn), l, h, t, c, c, c, c, inside, c);
                Prim.Box6(m, at * Xf.Move(-l * 0.5f + t * 0.5f, h * 0.5f, 0f), t, h, iz, inside, c, c, c, c, c);
                Prim.Box6(m, at * Xf.Move(l * 0.5f - t * 0.5f, h * 0.5f, 0f), t, h, iz, c, inside, c, c, c, c);
                Prim.Box6(m, at * Xf.Move(0f, h * 0.5f, 0f), t * 0.9f, h, iz, inside, inside, c, c, c, c);
                // a chipped corner
                Prim.Box(m, at * Xf.Move(l * 0.5f - t * 0.3f, h - t * 0.25f, w * 0.5f - t * 0.3f) * Xf.RotY(45f), t * 0.6f, t * 0.5f, 0.002f, chip);
            }
        }

        /// <summary>A corrugated sheet l long (X) and w wide (Z), waves across Z, resting on y = 0.</summary>
        private static void MatWaveSheet(ItemMesh m, Xf xf, float l, float w, float amp, int waves, float t, Rgba c)
        {
            int S = waves * 8;
            var ys = new float[S + 1];
            var zs = new float[S + 1];
            var ns = new P3[S + 1];
            for (int j = 0; j <= S; j++)
            {
                float ph = 2f * MathF.PI * waves * j / S;
                zs[j] = -w * 0.5f + w * j / S;
                ys[j] = amp * (1f + MathF.Sin(ph));
                ns[j] = new P3(0f, 1f, -amp * MathF.Cos(ph) * 2f * MathF.PI * waves / w).Normalized(P3.Up);
            }
            foreach (float side in new[] { 1f, -1f })
            {
                int first = m.VertexCount;
                float dy = side > 0f ? t : 0f;
                for (int j = 0; j <= S; j++)
                {
                    m.Vertex(xf.Point(new P3(-l * 0.5f, ys[j] + dy, zs[j])), xf.Normal(ns[j] * side), c);
                    m.Vertex(xf.Point(new P3(l * 0.5f, ys[j] + dy, zs[j])), xf.Normal(ns[j] * side), c);
                }
                for (int j = 0; j < S; j++) m.Quad(first + 2 * j, first + 2 * j + 1, first + 2 * j + 3, first + 2 * j + 2);
            }
            Rgba edge = c.Darker(0.15f);
            foreach (float sx in new[] { -1f, 1f })
                for (int j = 0; j < S; j++)
                    Prim.Quad(m, xf, new P3(sx * l * 0.5f, ys[j], zs[j]), new P3(sx * l * 0.5f, ys[j] + t, zs[j]), new P3(sx * l * 0.5f, ys[j + 1] + t, zs[j + 1]),
                        new P3(sx * l * 0.5f, ys[j + 1], zs[j + 1]), new P3(sx, 0f, 0f), edge);
        }

        /// <summary>
        /// Sheets of metal, flat or corrugated (corrugated = 1): P count (2, 1..8), l (0.6 m), w (0.42), h (0.003).
        /// Colours: metal, edges, bolt holes.
        /// </summary>
        private static void MatSheetMetal(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 2);
            float l = MatSize(a, "l", 0.6f, 0.05f, 3f), w = MatSize(a, "w", 0.42f, 0.05f, 2f), h = MatSize(a, "h", 0.003f, 0.001f, 0.02f);
            Rgba metal = a.C(0, "#AEB5BC"), edge = a.C(1, "#7D858D"), holes = a.C(2, "#2E3134");
            bool wave = a.Flag("corrugated");
            float amp = Math.Min(w, l) * 0.03f;
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < n; i++)
            {
                Rgba c = MatTone(metal, a.Rand(20 + i) - 0.5f, 0.1f);
                float y = wave ? i * (amp * 0.5f + h) : i * h * 1.6f;
                Xf at = Xf.RotY(-10f + (a.Rand(10 + i) - 0.5f) * 14f) * Xf.Move((a.Rand(30 + i) - 0.5f) * l * 0.08f, y, (a.Rand(40 + i) - 0.5f) * w * 0.08f);
                if (wave)
                {
                    MatWaveSheet(m, at, l, w, amp, Math.Max(3, (int)(w / 0.07f)), h, c);
                    continue;
                }
                Prim.Box6(m, at * Xf.Move(0f, h * 0.5f, 0f), l, h, w, edge, edge, c, c, edge, edge);
                // a dent line and bolt holes along the edges
                for (int k = 0; k < 4; k++)
                {
                    float hx = (k % 2 == 0 ? -1f : 1f) * l * 0.44f, hz = (k < 2 ? -1f : 1f) * w * 0.42f;
                    Prim.Disc(m, at * Xf.Move(hx, h + 0.0004f, hz), Math.Min(l, w) * 0.018f, 0f, 8, P3.Up, holes);
                }
                Prim.Quad(m, at, new P3(-l * 0.3f, h + 0.0003f, -w * 0.05f), new P3(l * 0.25f, h + 0.0003f, w * 0.12f), new P3(l * 0.25f, h + 0.0003f, w * 0.135f),
                    new P3(-l * 0.3f, h + 0.0003f, -w * 0.035f), P3.Up, c.Lighter(0.35f));
            }
        }

        /// <summary>
        /// Glazed ceramic tiles in a small stack: P count (3, 1..8), w (0.2 m square), h (0.009). Colours: glaze, fired body, inlay pattern.
        /// </summary>
        private static void MatTile(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float s = MatSize(a, "w", 0.2f, 0.03f, 0.8f), h = MatSize(a, "h", 0.009f, 0.003f, 0.05f);
            Rgba glaze = a.C(0, "#E8E3D8"), body = a.C(1, "#C6A584"), inlay = a.C(2, "#3E6FA8");
            for (int i = 0; i < n; i++)
            {
                Xf at = Xf.RotY(-12f + (a.Rand(10 + i) - 0.5f) * 24f) * Xf.Move((a.Rand(20 + i) - 0.5f) * s * 0.18f, i * h * 1.02f, (a.Rand(30 + i) - 0.5f) * s * 0.18f);
                m.Surface = ItemSurface.Plain;
                Prim.Box6(m, at * Xf.Move(0f, h * 0.5f, 0f), s, h, s, body, body, glaze, body, body, body);
                float y = h + 0.0005f, d = s * 0.3f, bw = s * 0.03f, bo = s * 0.43f;
                Prim.Quad(m, at, new P3(-d, y, 0f), new P3(0f, y, -d), new P3(d, y, 0f), new P3(0f, y, d), P3.Up, inlay);
                for (int k = 0; k < 4; k++)
                {
                    Xf r = at * Xf.RotY(90f * k);
                    Prim.Quad(m, r, new P3(-bo, y, bo), new P3(bo, y, bo), new P3(bo - bw, y, bo - bw), new P3(-bo + bw, y, bo - bw), P3.Up, inlay);
                }
            }
        }

        /// <summary>
        /// Three-tab asphalt roof shingles in a stack: P count (3, 1..8), l (0.6 m), w (0.25), h (0.004). Colours: granules, back, tab slots.
        /// </summary>
        private static void MatShingles(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float l = MatSize(a, "l", 0.6f, 0.1f, 2f), w = MatSize(a, "w", 0.25f, 0.05f, 1f), h = MatSize(a, "h", 0.004f, 0.001f, 0.03f);
            Rgba gran = a.C(0, "#55565A"), back = a.C(1, "#3A3A3D"), slot = a.C(2, "#2A2A2C");
            float hl = l * 0.5f, sw = l * 0.02f, sd = w * 0.45f, x1 = l / 6f;
            float[] xy =
            {
                -hl, 0f, -x1 - sw, 0f, -x1 - sw, sd, -x1 + sw, sd, -x1 + sw, 0f, x1 - sw, 0f, x1 - sw, sd, x1 + sw, sd, x1 + sw, 0f,
                hl, 0f, hl, w, -hl, w
            };
            m.Surface = ItemSurface.Stone;
            for (int i = 0; i < n; i++)
            {
                Rgba c = MatTone(gran, a.Rand(20 + i) - 0.5f, 0.12f);
                Xf at = Xf.RotY(-6f + (a.Rand(10 + i) - 0.5f) * 8f) * Xf.Move((a.Rand(30 + i) - 0.5f) * l * 0.1f, h * (i + 0.5f), w * 0.5f + (i - (n - 1) * 0.5f) * w * 0.4f)
                    * Xf.RotX(-90f);
                Prim.Extrude(m, at, xy, h, c, back);
                // the self-seal strip across the upper half
                Prim.Box(m, at * Xf.Move(0f, w * 0.62f, h * 0.5f + 0.0003f), l * 0.96f, w * 0.05f, 0.0004f, slot);
            }
        }

        /// <summary>
        /// Panes of glass standing on edge, leaning slightly: P count (1, 1..8), l (0.5 m wide), h (0.4), t (0.005).
        /// Colours: glass tint, edge (green), reflections.
        /// </summary>
        private static void MatGlassPane(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float l = MatSize(a, "l", 0.5f, 0.05f, 2.5f), h = MatSize(a, "h", 0.4f, 0.05f, 2.5f), t = MatSize(a, "t", 0.005f, 0.002f, 0.03f);
            Rgba glass = a.C(0, "#CFE6EA"), edge = a.C(1, "#6FAE98"), shine = a.C(2, "#FFFFFF");
            for (int i = 0; i < n; i++)
            {
                Xf at = Xf.RotY(26f) * Xf.Move(i * l * 0.04f, 0f, -i * t * 6f) * Xf.RotX(-7f);
                m.Surface = ItemSurface.Glass;
                Prim.Box(m, at * Xf.Move(0f, h * 0.5f, 0f), l, h, t, glass);
                if (i == n - 1)
                    foreach (float o in new[] { -0.18f, 0.02f })
                    {
                        float z = t * 0.5f + 0.0008f, bw = l * (o < 0f ? 0.07f : 0.035f);
                        Prim.Quad(m, at, new P3(l * o, h * 0.15f, z), new P3(l * o + bw, h * 0.15f, z), new P3(l * (o + 0.25f) + bw, h * 0.85f, z),
                            new P3(l * (o + 0.25f), h * 0.85f, z), P3.Forward, shine);
                    }
                m.Surface = ItemSurface.Plain;
                float e = Math.Max(0.003f, t * 0.7f), et = t * 1.15f;
                Prim.Box(m, at * Xf.Move(0f, h - e * 0.5f, 0f), l, e, et, edge);
                Prim.Box(m, at * Xf.Move(0f, e * 0.5f, 0f), l, e, et, edge);
                Prim.Box(m, at * Xf.Move(-l * 0.5f + e * 0.5f, h * 0.5f, 0f), e, h, et, edge);
                Prim.Box(m, at * Xf.Move(l * 0.5f - e * 0.5f, h * 0.5f, 0f), e, h, et, edge);
            }
        }

        /// <summary>
        /// Sheets of sandpaper, the top one with a corner folded over: P count (3, 1..8), l (0.23 m), w (0.14).
        /// Colours: grit, paper back, back print stripe.
        /// </summary>
        private static void MatSandpaper(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float l = MatSize(a, "l", 0.23f, 0.03f, 1f), w = MatSize(a, "w", 0.14f, 0.02f, 1f), t = 0.0012f;
            Rgba grit = a.C(0, "#8E5A3B"), paper = a.C(1, "#EAE0CB"), stripe = a.C(2, "#B5462F");
            float hl = l * 0.5f, hw = w * 0.5f, f = Math.Min(l, w) * 0.4f;
            for (int i = 0; i < n; i++)
            {
                bool top = i == n - 1;
                Rgba c = MatTone(grit, a.Rand(20 + i) - 0.5f, 0.1f);
                Xf at = Xf.RotY(-10f + (a.Rand(10 + i) - 0.5f) * 30f) * Xf.Move((a.Rand(30 + i) - 0.5f) * l * 0.12f, t * (i + 0.5f) * 1.3f, (a.Rand(40 + i) - 0.5f) * w * 0.12f)
                    * Xf.RotX(-90f);
                float[] xy = top
                    ? new[] { -hl, -hw, hl, -hw, hl, hw - f, hl - f, hw, -hl, hw }
                    : new[] { -hl, -hw, hl, -hw, hl, hw, -hl, hw };
                m.Surface = ItemSurface.Stone;
                Prim.Extrude(m, at, xy, t, c, paper);
                if (!top) continue;
                // the flap folded back over the grit, showing the paper side (outline y maps to −z)
                m.Surface = ItemSurface.Matte;
                float z = t * 0.5f + 0.0004f;
                var p0 = new P3(hl, hw - f, z);
                var p1 = new P3(hl - f, hw, z);
                var p2 = new P3(hl - f, hw - f, z);
                MatTri(m, at, p0, p1, p2, P3.Forward, paper);
                float bx = hl - f, by = hw - f;
                MatTri(m, at, new P3(bx + f * 0.12f, by + f * 0.12f, z + 0.0002f), new P3(bx + f * 0.5f, by + f * 0.12f, z + 0.0002f),
                    new P3(bx + f * 0.12f, by + f * 0.5f, z + 0.0002f), P3.Forward, stripe);
            }
        }

        // ---------------------------------------------------------------- metal stock, wire and rope

        /// <summary>
        /// Metal bar stock: square by default, round = 1 for round bar, ribbed = 1 for rebar. P count (3, 1..8), l (0.45 m), w (0.03).
        /// Colours: metal, cut ends, ribs.
        /// </summary>
        private static void MatBar(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float l = MatSize(a, "l", 0.45f, 0.05f, 6f), w = MatSize(a, "w", 0.03f, 0.004f, 0.2f);
            bool ribbed = a.Flag("ribbed"), round = ribbed || a.Flag("round");
            Rgba metal = a.C(0, ribbed ? "#6F5A4C" : "#8E959C"), end = a.C(1, "#C9CED4"), rib = a.C(2, ribbed ? "#5B4A3F" : "#6D747B");
            m.Surface = ribbed ? ItemSurface.Rust : ItemSurface.Metal;
            List<(float x, float y)> pile = MatPile(n, w * 1.12f, w, round);
            for (int i = 0; i < pile.Count; i++)
            {
                Rgba c = MatTone(metal, a.Rand(20 + i) - 0.5f, 0.1f);
                float li = l * (n == 1 ? 1f : 0.92f + 0.12f * a.Rand(30 + i));
                Xf at = MatDiag * Xf.Move((a.Rand(10 + i) - 0.5f) * l * 0.1f, pile[i].y, pile[i].x) * Xf.RotY((a.Rand(40 + i) - 0.5f) * 3f);
                if (!round)
                {
                    Prim.Box6(m, at, li, w, w, end, end, c, c, c, c);
                    continue;
                }
                Xf ax = at * Xf.Move(-li * 0.5f, 0f, 0f) * Xf.RotZ(-90f);
                float r = w * 0.5f;
                if (ribbed)
                {
                    int k = (int)MatClamp(li / (w * 1.3f), 4f, 18f);
                    var rr = new float[2 * k + 1];
                    var yy = new float[2 * k + 1];
                    var cc = new Rgba[2 * k + 1];
                    for (int j = 0; j <= 2 * k; j++)
                    {
                        yy[j] = li * j / (2f * k);
                        rr[j] = j % 2 == 1 ? r * 1.12f : r * 0.94f;
                        cc[j] = j % 2 == 1 ? c : rib;
                    }
                    Prim.Lathe(m, ax, rr, yy, 7, c, cc, false, false);
                }
                else Prim.Lathe(m, ax, new[] { r, r }, new[] { 0f, li }, 12, c, null, false, false);
                Prim.Disc(m, ax, r * 0.96f, 0f, 10, new P3(0f, -1f, 0f), end);
                Prim.Disc(m, ax, r * 0.96f, li, 10, P3.Up, end);
            }
        }

        /// <summary>
        /// A length of pipe with a threaded end and a coupling, plastic = 1 for PVC: P count (1, 1..8), l (0.6 m), r (0.022), wall.
        /// Colours: pipe, bore, coupling.
        /// </summary>
        private static void MatPipe(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            bool plastic = a.Flag("plastic");
            float l = MatSize(a, "l", 0.6f, 0.05f, 6f), r = MatSize(a, "r", 0.022f, 0.004f, 0.3f), wall = MatClamp(a.P("wall", r * 0.16f), r * 0.05f, r * 0.6f);
            Rgba pipe = a.C(0, plastic ? "#E4E4DE" : "#8B9299"), bore = a.C(1, "#34373B"), fitting = a.C(2, plastic ? "#D9D9D2" : "#6C737A");
            ItemSurface surf = plastic ? ItemSurface.Plain : ItemSurface.Metal;
            List<(float x, float y)> pile = MatPile(n, r * 2.5f, r * 2.4f, true);
            int segs = n <= 2 ? 18 : n <= 4 ? 12 : 9, bands = n <= 2 ? 6 : 2;
            for (int i = 0; i < pile.Count; i++)
            {
                m.Surface = surf;
                Rgba c = MatTone(pipe, a.Rand(20 + i) - 0.5f, 0.1f), thread = c.Darker(0.25f), endC = c.Lighter(0.2f);
                float li = l * (n == 1 ? 1f : 0.85f + 0.15f * a.Rand(30 + i)), ri = r - wall;
                Xf at = MatDiag * Xf.Move((a.Rand(10 + i) - 0.5f) * l * 0.1f, pile[i].y, pile[i].x) * Xf.RotY((a.Rand(40 + i) - 0.5f) * 4f);
                Xf ax = at * Xf.Move(-li * 0.5f, 0f, 0f) * Xf.RotZ(-90f);
                var p = new Profile().At(ri, 0f, endC).At(r, 0f, endC);
                bool dark = true;
                float step = Math.Min(r * 0.3f, li * 0.02f);
                for (int k = 0; k < bands; k++)
                {
                    p.Crease(dark ? thread : c).At(r, step * (k + 1), dark ? thread : c);
                    dark = !dark;
                }
                p.Crease(c).At(r, li, c).Crease(endC).At(ri, li, endC).Crease(bore).At(ri, 0f, bore);
                p.Lathe(m, ax, segs, false, false);
                MatRing(m, ax * Xf.Move(0f, li - r * 1.4f, 0f), r * 0.99f, r * 1.24f, r * 2f, segs, fitting, bore);
                if (n > 4) continue;
                // the coupling's raised bands
                MatRing(m, ax * Xf.Move(0f, li - r * 1.4f, 0f), r * 1.2f, r * 1.3f, r * 0.35f, segs, fitting, fitting);
                MatRing(m, ax * Xf.Move(0f, li + r * 0.25f, 0f), r * 1.2f, r * 1.3f, r * 0.35f, segs, fitting, fitting);
            }
        }

        /// <summary>
        /// A bundle of thin metal rods tied with wire: P count (4, 1..8), l (0.5 m), r (0.006). Colours: metal, cut ends, tie wire.
        /// </summary>
        private static void MatRod(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 4);
            float l = MatSize(a, "l", 0.5f, 0.05f, 6f), r = MatSize(a, "r", 0.006f, 0.001f, 0.05f);
            Rgba metal = a.C(0, "#9BA2A9"), end = a.C(1, "#D2D6DA"), tie = a.C(2, "#5D646B");
            m.Surface = ItemSurface.Metal;
            List<(float x, float y)> pile = MatPile(n, r * 2.15f, r * 2f, true);
            float maxX = 0f, maxY = 0f;
            for (int i = 0; i < pile.Count; i++)
            {
                maxX = Math.Max(maxX, Math.Abs(pile[i].x));
                maxY = Math.Max(maxY, pile[i].y);
                Rgba c = MatTone(metal, a.Rand(20 + i) - 0.5f, 0.12f);
                float li = l * (n == 1 ? 1f : 0.9f + 0.12f * a.Rand(30 + i)), sx = (a.Rand(10 + i) - 0.5f) * l * 0.08f;
                var path = new[] { new P3(-li * 0.5f, 0f, 0f), new P3(-li * 0.5f + r * 0.6f, 0f, 0f), new P3(li * 0.5f - r * 0.6f, 0f, 0f), new P3(li * 0.5f, 0f, 0f) };
                Prim.Tube(m, MatDiag * Xf.Move(sx, pile[i].y, pile[i].x), path, new[] { r }, 8, c, true, k => k == 0 || k == 3 ? end : c);
            }
            if (n < 2) return;
            foreach (float x in new[] { -l * 0.25f, l * 0.25f })
                MatLoop(m, MatDiag, x, maxX + r * 1.1f, (maxY + r) * 0.5f + r * 0.3f, (maxY + r) * 0.5f, r * 0.3f, tie);
        }

        /// <summary>
        /// Metal ingots (trapezoid bars) in a pyramid: P count (1, 1..8), l (0.2 m), w (0.07), h (0.045).
        /// Colours: metal, top face, stamped mark.
        /// </summary>
        private static void MatIngot(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float l = MatSize(a, "l", 0.2f, 0.03f, 1f), w = MatSize(a, "w", 0.07f, 0.01f, 0.4f), h = MatSize(a, "h", 0.045f, 0.008f, 0.3f);
            Rgba metal = a.C(0, "#AEB4BA"), top = a.C(1, a.Art.Color(0, "#C3C8CD")), mark = a.C(2, "#7C838A");
            m.Surface = ItemSurface.Metal;
            List<(float x, float y)> pile = MatPile(n, w * 1.04f, h, false);
            for (int i = 0; i < pile.Count; i++)
            {
                Xf at = Xf.RotY(-8f) * Xf.Move((a.Rand(10 + i) - 0.5f) * l * 0.06f, pile[i].y - h * 0.5f, pile[i].x);
                MatFrustum(m, at, l, w, l * 0.84f, w * 0.7f, h, metal, top);
                Prim.Quad(m, at, new P3(-l * 0.2f, h + 0.0004f, -w * 0.12f), new P3(l * 0.2f, h + 0.0004f, -w * 0.12f), new P3(l * 0.2f, h + 0.0004f, w * 0.12f),
                    new P3(-l * 0.2f, h + 0.0004f, w * 0.12f), P3.Up, mark);
            }
        }

        /// <summary>
        /// A coil of wire lying flat, bound with ties: P r (0.07 m coil radius), gauge (0.0022 wire radius), loops (6, 3..10).
        /// Colours: wire (copper by default), bright cut end, ties.
        /// </summary>
        private static void MatWireCoil(ItemMesh m, ShapeArgs a)
        {
            float R = MatSize(a, "r", 0.07f, 0.01f, 0.6f), g = MatSize(a, "gauge", 0.0022f, 0.0004f, 0.02f);
            int loops = (int)MatClamp(MathF.Round(a.P("loops", 6f)), 3f, 10f);
            Rgba wire = a.C(0, "#C46E3E"), cut = a.C(1, "#F0B070"), tie = a.C(2, "#2E2E30");
            m.Surface = ItemSurface.Metal;
            for (int k = 0; k < loops; k++)
            {
                float rk = R * (1f + ((k % 3) - 1f) * 0.05f + (a.Rand(10 + k) - 0.5f) * 0.03f), y = g + (k / 3) * g * 1.6f + (k % 2) * g * 0.4f;
                Xf at = Xf.Move((a.Rand(20 + k) - 0.5f) * R * 0.04f, y, (a.Rand(30 + k) - 0.5f) * R * 0.04f) * Xf.RotX((a.Rand(40 + k) - 0.5f) * 5f) * Xf.RotZ((a.Rand(50 + k) - 0.5f) * 5f);
                Prim.Torus(m, at, rk, g, 30, 5, MatTone(wire, a.Rand(60 + k) - 0.5f, 0.12f));
            }
            float bundleY = g + (loops - 1) / 3 * g * 0.8f + g * 0.5f;
            m.Surface = ItemSurface.Plain;
            for (int k = 0; k < 3; k++)
            {
                float ang = (k * 120f + 30f) * MathF.PI / 180f;
                var pos = new P3(R * MathF.Cos(ang), bundleY, R * MathF.Sin(ang));
                Prim.Torus(m, MatFrame(pos, new P3(-MathF.Sin(ang), 0f, MathF.Cos(ang))), R * 0.09f + g, g * 0.9f, 12, 4, tie);
            }
            m.Surface = ItemSurface.Metal;
            float a0 = -0.9f;
            var tail = new P3[6];
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f, ang = a0 - t * 0.5f, rad = R * (1f + t * 0.45f);
                tail[i] = new P3(rad * MathF.Cos(ang), g + t * g * 2f, rad * MathF.Sin(ang));
            }
            Prim.Tube(m, Xf.Identity, tail, new[] { g }, 5, wire, true, i => i == 5 ? cut : wire);
        }

        /// <summary>
        /// A coil of rope lying flat, bound in two places, with a loose end: P r (0.11 m), thick (0.008 rope radius), loops (4, 2..6).
        /// Colours: rope, strand shade, frayed end.
        /// </summary>
        private static void MatRopeCoil(ItemMesh m, ShapeArgs a)
        {
            float R = MatSize(a, "r", 0.11f, 0.03f, 0.6f), rr = MatSize(a, "thick", 0.008f, 0.002f, 0.04f);
            int loops = (int)MatClamp(MathF.Round(a.P("loops", 4f)), 2f, 6f);
            Rgba rope = a.C(0, "#C8A56A"), strand = a.C(1, "#9C7C48"), end = a.C(2, "#E6D2A4");
            m.Surface = ItemSurface.Fabric;
            const int N = 36;
            for (int k = 0; k < loops; k++)
            {
                float rk = R * (1f + (k - (loops - 1) * 0.5f) * 0.09f), yk = rr + (k % 2) * rr * 0.7f, ph = a.Rand(20 + k) * 6.28f;
                var path = new P3[N + 1];
                for (int i = 0; i <= N; i++)
                {
                    float t = 2f * MathF.PI * i / N, wob = 1f + 0.035f * MathF.Sin(t * 2f + ph);
                    path[i] = new P3(rk * wob * MathF.Cos(t), yk + rr * 0.35f * MathF.Sin(t * 3f + ph), rk * wob * MathF.Sin(t) * 0.9f);
                }
                Prim.Tube(m, Xf.Identity, path, new[] { rr }, 6, rope, false, i => (i + k) % 2 == 0 ? rope : strand);
            }
            float half = R * 0.09f * (loops - 1) * 0.5f + rr * 1.2f;
            foreach (float ang in new[] { 0.6f, 0.6f + MathF.PI })
            {
                var pos = new P3(R * MathF.Cos(ang), rr * 1.3f, R * MathF.Sin(ang) * 0.9f);
                Prim.Torus(m, MatFrame(pos, new P3(-MathF.Sin(ang), 0f, MathF.Cos(ang) * 0.9f)) * Xf.Scale(1f, 1f, 0.75f), half, rr * 0.75f, 14, 5, strand);
            }
            var tail = new P3[7];
            float rOut = R * (1f + (loops - 1) * 0.5f * 0.09f);
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f, ang = 2.2f + t * 0.9f;
                tail[i] = new P3(rOut * (1f + t * 0.55f) * MathF.Cos(ang), rr, rOut * (1f + t * 0.55f) * MathF.Sin(ang) * 0.9f + t * R * 0.2f);
            }
            Prim.Tube(m, Xf.Identity, tail, new[] { rr }, 6, rope, true, i => i == 6 ? end : i % 2 == 0 ? rope : strand);
            Prim.Cone(m, MatFrame(tail[6], tail[6] - tail[5]), rr * 1.1f, rr * 1.5f, rr * 1.6f, 6, end);
        }

        /// <summary>
        /// A roll of tape standing on edge: P r (0.05 m), core (0.038), w (0.048 width). Colours: tape (duct grey), cardboard core, loose end.
        /// </summary>
        private static void MatTapeRoll(ItemMesh m, ShapeArgs a)
        {
            float R = MatSize(a, "r", 0.05f, 0.01f, 0.3f), w = MatSize(a, "w", 0.048f, 0.005f, 0.3f);
            float co = MatClamp(a.P("core", R * 0.76f), R * 0.3f, R * 0.95f), ci = co * 0.9f;
            Rgba tape = a.C(0, "#A7ABB0"), core = a.C(1, "#B48A57"), flap = a.C(2, a.Art.Color(0, "#A7ABB0"));
            Rgba side = tape.Darker(0.12f), band = tape.Darker(0.22f);
            float rm = (co + R) * 0.5f;
            Xf at = Xf.Move(0f, R, 0f) * Xf.RotY(18f) * Xf.RotX(90f) * Xf.Move(0f, -w * 0.5f, 0f);
            m.Surface = ItemSurface.Plain;
            new Profile().At(ci, 0f, core).At(co, 0f, core).Crease(side).At(rm, 0f, side).Crease(band).At(rm * 1.03f, 0f, band).Crease(side).At(R, 0f, side)
                .Crease(tape).At(R, w, tape).Crease(side).At(rm * 1.03f, w, side).Crease(band).At(rm, w, band).Crease(side).At(co, w, side)
                .Crease(core).At(ci, w, core).Crease(core.Darker(0.25f)).At(ci, 0f, core.Darker(0.25f))
                .Lathe(m, at, 30, false, false);
            // the free end lifting off the roll
            var left = new P3[5];
            var right = new P3[5];
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f, ang = 1.2f + t * 0.55f, rad = R * (1.002f + t * t * 0.35f);
                left[i] = new P3(rad * MathF.Cos(ang), 0.0005f, rad * MathF.Sin(ang));
                right[i] = new P3(rad * MathF.Cos(ang), w - 0.0005f, rad * MathF.Sin(ang));
            }
            MatRibbon(m, at, left, right, i => flap);
        }

        /// <summary>
        /// A piece of welded wire mesh, its far end rolled up: P l (0.36 m), w (0.3), cell (0.04), gauge (0.0018).
        /// Colours: wire, rolled part, edge wire.
        /// </summary>
        private static void MatMesh(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.36f, 0.05f, 3f), w = MatSize(a, "w", 0.3f, 0.05f, 3f), cell = MatSize(a, "cell", 0.04f, 0.008f, 0.3f);
            float g = MatSize(a, "gauge", 0.0018f, 0.0004f, 0.01f);
            Rgba wire = a.C(0, "#A9B0B7"), roll = a.C(1, "#8E959C"), edge = a.C(2, "#7A8188");
            m.Surface = ItemSurface.Metal;
            float R = Math.Max(cell * 0.9f, l * 0.09f), flat = l * 0.72f;
            int nl = Math.Max(2, Math.Min(24, (int)(l / cell) + 1)), nw = Math.Max(2, Math.Min(16, (int)(w / cell) + 1));
            // position along the sheet: flat, then rolled up and over
            P3 Along(float v)
            {
                if (v <= flat) return new P3(v - l * 0.5f, g, 0f);
                float phi = (v - flat) / R;
                return new P3(flat - l * 0.5f + R * MathF.Sin(phi), g + R - R * MathF.Cos(phi), 0f);
            }
            Xf at = Xf.RotY(-14f);
            const int S = 14;
            for (int k = 0; k < nw; k++)
            {
                float z = -w * 0.5f + w * k / (nw - 1);
                var path = new P3[S + 2];
                path[0] = Along(0f) + new P3(0f, 0f, z);
                for (int i = 0; i <= S; i++) path[i + 1] = Along(flat + (l - flat) * i / S) + new P3(0f, 0f, z);
                Prim.Tube(m, at, path, new[] { k == 0 || k == nw - 1 ? g * 1.4f : g }, 4, k == 0 || k == nw - 1 ? edge : wire, true,
                    i => i > 1 ? roll : k == 0 || k == nw - 1 ? edge : wire);
            }
            for (int j = 0; j < nl; j++)
            {
                float v = l * j / (nl - 1);
                P3 c = Along(v);
                Prim.Rod(m, at, c + new P3(0f, 0f, -w * 0.5f), c + new P3(0f, 0f, w * 0.5f), g, 4, v > flat ? roll : wire);
            }
        }

        // ---------------------------------------------------------------- fasteners and hardware

        /// <summary>Spots, turns and heights for n small loose pieces lying in a heap (nails, screws, bolts).</summary>
        private static Xf MatLoose(int i, int n, float l, ShapeArgs a, int salt)
        {
            float ang = (i * 137.5f + a.Rand(salt + i) * 40f) * MathF.PI / 180f, d = n == 1 ? 0f : l * 0.22f * MathF.Sqrt((i + 0.5f) / n);
            float yaw = n == 1 ? 0f : -50f + 100f * a.Rand(salt + 20 + i);
            return Xf.Move(d * MathF.Cos(ang), 0f, d * MathF.Sin(ang)) * Xf.RotY(yaw);
        }

        /// <summary>
        /// Loose nails: P count (6, 1..8), l (0.07 m), r (0.0017 shank radius). Colours: steel, heads, rust spots.
        /// </summary>
        private static void MatNails(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 6);
            float r = MatSize(a, "r", 0.0017f, 0.0004f, 0.01f), l = Math.Max(r * 8f, MatSize(a, "l", 0.07f, 0.01f, 0.3f));
            Rgba steel = a.C(0, "#9EA4AA"), head = a.C(1, "#B7BCC1"), rust = a.C(2, "#8A5434");
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < n; i++)
            {
                float hr = r * 2.6f;
                Xf at = MatDiag * MatLoose(i, n, l, a, 10) * Xf.Move(-l * 0.5f, hr + (i >= 5 ? hr * 1.6f : 0f), 0f) * Xf.RotZ(-2f);
                Rgba c = MatTone(steel, a.Rand(40 + i) - 0.5f, 0.12f);
                Xf ax = at * Xf.RotZ(-90f);
                Prim.Cylinder(m, ax, hr, r * 0.8f, 10, head);
                Prim.Rod(m, at, new P3(r * 0.8f, 0f, 0f), new P3(l - r * 3f, 0f, 0f), r, 6, c, false);
                Prim.Cone(m, ax * Xf.Move(0f, l - r * 3f, 0f), r, 0.0001f, r * 3f, 6, c);
                if (a.Rand(60 + i) > 0.6f) Prim.Disc(m, at * Xf.Move(l * 0.5f, r * 1.02f, 0f) * Xf.Scale(2.5f, 1f, 1f), r * 0.8f, 0f, 6, P3.Up, rust);
            }
        }

        /// <summary>
        /// Loose wood screws with countersunk cross heads: P count (4, 1..8), l (0.05 m), r (0.0025). Colours: zinc, thread shade, slot.
        /// </summary>
        private static void MatScrews(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 4);
            float r = MatSize(a, "r", 0.0025f, 0.0005f, 0.015f), l = Math.Max(r * 8f, MatSize(a, "l", 0.05f, 0.01f, 0.3f));
            Rgba zinc = a.C(0, "#B9BEC3"), shade = a.C(1, "#7F868D"), slot = a.C(2, "#2E3134");
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < n; i++)
            {
                float hr = r * 2.1f, hh = r * 1.3f;
                Xf at = MatDiag * MatLoose(i, n, l, a, 10) * Xf.Move(-l * 0.5f, hr, 0f);
                Xf ax = at * Xf.RotZ(-90f);
                var p = new Profile().At(0.0001f, 0f, zinc).At(hr, 0f, zinc).Crease(zinc).At(hr, hh * 0.2f, zinc).At(r * 0.95f, hh, zinc);
                int k = (int)MatClamp((l - hh - r * 2f) / (r * 1.1f), 3f, n <= 4 ? 16f : 8f);
                for (int j = 0; j < k; j++)
                {
                    float y0 = hh + (l - hh - r * 3f) * j / k;
                    p.At(r, y0 + r * 0.25f, zinc).At(r * 0.7f, y0 + r * 0.55f, shade);
                }
                p.At(r * 0.7f, l - r * 2.5f, shade).At(0.0001f, l, zinc);
                p.Lathe(m, ax, n <= 4 ? 8 : 6, false, false);
                foreach (float rot in new[] { 0f, 90f })
                    Prim.Box(m, ax * Xf.RotY(rot) * Xf.Move(0f, -0.0002f, 0f), hr * 1.3f, 0.0006f, r * 0.45f, slot);
            }
        }

        /// <summary>
        /// A hex bolt lying on its side, with a nut on it (nut = 0 for none): P count (1, 1..8), l (0.08 m shank), r (0.005).
        /// Colours: steel, nut, thread shade.
        /// </summary>
        private static void MatBolt(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float r = MatSize(a, "r", 0.005f, 0.001f, 0.04f), l = Math.Max(r * 6f, MatSize(a, "l", 0.08f, 0.01f, 0.5f));
            bool withNut = a.P("nut", 1f) > 0f;
            Rgba steel = a.C(0, "#A3AAB1"), nutC = a.C(1, a.Art.Color(0, "#A3AAB1")), shade = a.C(2, "#6E757C");
            float af = r * 3.2f, hh = r * 1.3f, yA = af * 0.5f;
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < n; i++)
            {
                Xf at = MatDiag * MatLoose(i, n, l * 1.2f, a, 10) * Xf.Move(-l * 0.45f, 0f, 0f);
                MatHex(m, at * Xf.Move(-hh, yA, 0f) * Xf.RotZ(-90f), af, hh, 0f, steel, steel);
                Xf ax = at * Xf.Move(0f, yA, 0f) * Xf.RotZ(-90f);
                var p = new Profile().At(r, 0f, steel).At(r, l * 0.4f, steel);
                int k = (int)MatClamp(l * 0.57f / (r * 0.55f), 4f, n <= 2 ? 24f : n <= 4 ? 10f : 7f);
                for (int j = 1; j <= k; j++) p.At(j % 2 == 1 ? r * 0.86f : r, l * 0.4f + l * 0.57f * j / k, j % 2 == 1 ? shade : steel);
                p.At(r * 0.75f, l, steel);
                p.Lathe(m, ax, n <= 2 ? 10 : n <= 4 ? 8 : 6, false, true);
                if (withNut) MatHex(m, at * Xf.Move(l * 0.55f, yA, 0f) * Xf.RotZ(-90f), af, r * 1.6f, r * 0.98f, nutC, shade, n <= 2 ? 24 : 10);
            }
        }

        /// <summary>
        /// Hex nuts lying flat: P count (1, 1..8), r (0.0045 m bore radius; across flats 3.8 × r). Colours: steel, thread, washer face.
        /// </summary>
        private static void MatNut(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float r = MatSize(a, "r", 0.0045f, 0.001f, 0.04f), af = r * 3.8f, h = r * 1.8f;
            Rgba steel = a.C(0, "#A7AEB5"), thread = a.C(1, "#6A7178"), face = a.C(2, "#C4C9CE");
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < n; i++)
            {
                float d = n == 1 ? 0f : af * 0.75f * MathF.Sqrt(i + 0.3f), ang = i * 2.4f;
                Xf at = Xf.Move(d * MathF.Cos(ang), 0f, d * MathF.Sin(ang)) * Xf.RotY(a.Rand(10 + i) * 60f + 8f);
                Rgba c = MatTone(steel, a.Rand(20 + i) - 0.5f, 0.1f);
                int segs = n <= 3 ? 24 : 12;
                MatHex(m, at, af, h, r, c, thread, segs);
                MatRing(m, at * Xf.Move(0f, h, 0f), r * 1.05f, af * 0.47f, 0.0003f, segs, face, thread);
            }
        }

        /// <summary>
        /// A spur gear lying flat, spoked by default (spokes = 0 for a solid web): P r (0.06 m), h (0.012 thick), teeth (14, 6..40).
        /// Colours: steel, hub, bore.
        /// </summary>
        private static void MatGear(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.06f, 0.008f, 1f), t = MatSize(a, "h", r * 0.2f, 0.001f, 0.3f);
            int teeth = (int)MatClamp(MathF.Round(a.P("teeth", 14f)), 6f, 40f);
            Rgba steel = a.C(0, "#A2A9B0"), hub = a.C(1, "#7E858C"), bore = a.C(2, "#3B3F44");
            m.Surface = ItemSurface.Metal;
            float root = r * 0.86f, tooth = r - root, hubR = r * 0.3f, hole = r * 0.12f, rimIn = root * 0.74f;
            if (a.P("spokes", 1f) > 0f)
            {
                MatRing(m, Xf.Identity, rimIn, root, t, 36, steel, steel.Darker(0.2f));
                for (int s = 0; s < 4; s++)
                    Prim.Box(m, Xf.RotY(45f + 90f * s) * Xf.Move((hubR + rimIn) * 0.5f, t * 0.4f, 0f), rimIn - hubR + r * 0.02f, t * 0.8f, r * 0.14f, steel);
            }
            else MatRing(m, Xf.Identity, hole, root, t, 36, steel, bore);
            MatRing(m, Xf.Identity, hole, hubR, t * 1.25f, 24, hub, bore);
            float pitch = 2f * MathF.PI * root / teeth, bw = pitch * 0.55f, tw = bw * 0.5f;
            float[] xy = { 0f, -bw * 0.5f, tooth * 1.03f, -tw * 0.5f, tooth * 1.03f, tw * 0.5f, 0f, bw * 0.5f };
            for (int k = 0; k < teeth; k++)
                Prim.Extrude(m, Xf.RotY(360f * k / teeth) * Xf.Move(root - tooth * 0.03f, t * 0.5f, 0f) * Xf.RotX(90f), xy, t, steel, steel.Darker(0.08f));
        }

        /// <summary>
        /// A coil (compression) spring standing up: P l (0.07 m), r (0.014 coil radius), gauge (0.0018), turns (8, 3..20).
        /// Colours: spring steel, ground ends, unused.
        /// </summary>
        private static void MatSpring(ItemMesh m, ShapeArgs a)
        {
            float h = MatSize(a, "l", 0.07f, 0.01f, 1f), R = MatSize(a, "r", 0.014f, 0.002f, 0.3f), g = MatSize(a, "gauge", 0.0018f, 0.0003f, 0.04f);
            float turns = MatClamp(MathF.Round(a.P("turns", 8f)), 3f, 20f);
            Rgba steel = a.C(0, "#8F979F"), ends = a.C(1, "#C0C6CC");
            m.Surface = ItemSurface.Metal;
            float pe = g * 2.2f, pm = Math.Max(g * 2.4f, (h - 2f * g - 2f * pe) / (turns - 2f));
            int N = (int)Math.Min(180, turns * 14);
            var path = new P3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float u = turns * i / N, ang = u * 2f * MathF.PI;
                float y = g + pe * Math.Min(u, 1f) + pm * MatClamp(u - 1f, 0f, turns - 2f) + pe * Math.Max(0f, u - (turns - 1f));
                path[i] = new P3(R * MathF.Cos(ang), y, R * MathF.Sin(ang));
            }
            Prim.Tube(m, Xf.Identity, path, new[] { g }, 6, steel, true, i => i < 5 || i > N - 5 ? ends : steel);
        }

        /// <summary>
        /// A length of chain lying in an S curve: P links (8, 2..20), r (0.011 m link radius), gauge (0.0028).
        /// Colours: steel, alternate links, unused.
        /// </summary>
        private static void MatChain(ItemMesh m, ShapeArgs a)
        {
            int links = (int)MatClamp(MathF.Round(a.P("links", 8f)), 2f, 20f);
            float R = MatSize(a, "r", 0.011f, 0.002f, 0.1f), g = MatClamp(a.P("gauge", R * 0.25f), R * 0.1f, R * 0.45f);
            Rgba steel = a.C(0, "#8E969E"), alt = a.C(1, a.Art.Color(0, "#7F878F"));
            const float stretch = 1.55f;
            float pitch = 2f * (stretch * R - g), L = pitch * links, amp = L * 0.1f;
            float yEdge = R + g, yFlat = 3f * g + g * 0.3f;
            m.Surface = ItemSurface.Metal;
            int segU = links > 12 ? 12 : 16;
            for (int i = 0; i < links; i++)
            {
                float s = (i + 0.5f) * pitch;
                var pos = new P3(s - L * 0.5f, i % 2 == 0 ? yFlat : yEdge, amp * MathF.Sin(2f * MathF.PI * s / L));
                float dz = amp * 2f * MathF.PI / L * MathF.Cos(2f * MathF.PI * s / L), yaw = MathF.Atan2(-dz, 1f) * 180f / MathF.PI;
                Xf at = Xf.RotY(-18f) * Xf.Move(pos) * Xf.RotY(yaw) * (i % 2 == 0 ? Xf.Identity : Xf.RotX(90f)) * Xf.Scale(stretch, 1f, 1f);
                Prim.Torus(m, at, R, g, segU, 6, i % 2 == 0 ? steel : alt);
            }
        }

        /// <summary>
        /// A butt hinge, its leaves slightly open: P l (0.08 m), w (0.035 leaf width), r (0.0045 knuckle radius).
        /// Colours: metal (brass), pin caps, screw holes.
        /// </summary>
        private static void MatHinge(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.08f, 0.01f, 0.5f), w = MatSize(a, "w", 0.035f, 0.005f, 0.3f), br = MatSize(a, "r", 0.0045f, 0.001f, 0.04f);
            Rgba metal = a.C(0, "#BC9D5A"), cap = a.C(1, "#D4B977"), holes = a.C(2, "#3C3224");
            float t = br * 0.45f;
            m.Surface = ItemSurface.Metal;
            Xf root = Xf.RotY(-12f);
            const int knuckles = 5;
            float seg = l / knuckles;
            for (int k = 0; k < knuckles; k++)
                Prim.Cylinder(m, root * Xf.Move(-l * 0.5f + seg * k + 0.0004f, br, 0f) * Xf.RotZ(-90f), br, seg - 0.0008f, 12, metal);
            foreach (float s in new[] { -1f, 1f })
                Prim.Cylinder(m, root * Xf.Move(s * l * 0.5f, br, 0f) * Xf.RotZ(-90f * s), br * 0.75f, br * 0.4f, 10, cap);
            foreach (float s in new[] { -1f, 1f })
            {
                Xf leaf = root * Xf.Move(0f, br, 0f) * Xf.RotX(-14f * s) * Xf.Move(0f, -br + t * 0.5f, s * (br * 0.7f + w * 0.5f));
                Prim.Box(m, leaf, l, t, w, metal);
                for (int k = -1; k <= 1; k++)
                {
                    float hz = s * (k == 0 ? w * 0.12f : -w * 0.1f);
                    Prim.Disc(m, leaf * Xf.Move(k * l * 0.32f, 0f, hz), Math.Min(l, w) * 0.11f, t * 0.5f + 0.0003f, 10, P3.Up, holes);
                    Prim.Disc(m, leaf * Xf.Move(k * l * 0.32f, 0f, hz), Math.Min(l, w) * 0.06f, t * 0.5f + 0.0005f, 8, P3.Up, holes.Darker(0.4f));
                }
            }
        }

        // ---------------------------------------------------------------- natural resources and scrap

        /// <summary>
        /// A broken rock, or a few: P count (1, 1..8), r (0.12 m). Colours: stone, lichen patches, pale streaks.
        /// </summary>
        private static void MatRock(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float r = MatSize(a, "r", 0.12f, 0.01f, 2f);
            Rgba stone = a.C(0, "#8F8B83"), lichen = a.C(1, "#7D8A5A"), streak = a.C(2, "#B7B2A8");
            m.Surface = ItemSurface.Stone;
            List<P3> spots = MatScatter(n, r * 0.9f, a, 300);
            for (int i = 0; i < n; i++)
            {
                float s = n == 1 ? 1f : (i == 0 ? 0.75f : 0.45f + 0.25f * a.Rand(310 + i));
                MatLump(m, Xf.Move(spots[i]) * Xf.RotY(a.Rand(320 + i) * 360f), r * s * 1.1f, r * s * 0.78f, r * s * 0.92f, a.Seed + i * 31, 0.2f, true,
                    (d, k) => d.Y > 0.45f && k < 0.16f ? lichen : k > 0.9f ? streak : MatTone(stone, k - 0.5f, 0.14f), n > 3 ? 8 : 10, n > 3 ? 6 : 7);
            }
        }

        /// <summary>
        /// A chunk of ore: rock with metallic flecks and crystals: P count (1, 1..8), r (0.1 m), flecks (0.25 share of faces).
        /// Colours: host rock, ore (metallic), crystal tips.
        /// </summary>
        private static void MatOre(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float r = MatSize(a, "r", 0.1f, 0.01f, 2f), share = MatClamp(a.P("flecks", 0.25f), 0f, 0.9f);
            Rgba rock = a.C(0, "#6A625B"), ore = a.C(1, "#C98A45"), tip = a.C(2, a.Art.Color(1, "#E0AA66"));
            m.Surface = ItemSurface.Stone;
            List<P3> spots = MatScatter(n, r * 0.9f, a, 300);
            for (int i = 0; i < n; i++)
            {
                float s = n == 1 ? 1f : (i == 0 ? 0.75f : 0.45f + 0.25f * a.Rand(310 + i));
                float rx = r * s * 1.05f, ry = r * s * 0.8f, rz = r * s * 0.9f;
                Xf at = Xf.Move(spots[i]) * Xf.RotY(a.Rand(320 + i) * 360f);
                MatLump(m, at, rx, ry, rz, a.Seed + i * 31, 0.2f, true, (d, k) => MatTone(rock, k - 0.5f, 0.16f), n > 3 ? 8 : 10, n > 3 ? 6 : 7, share, ore);
                int crystals = n > 3 ? 1 : 4;
                for (int c = 0; c < crystals; c++)
                {
                    float az = a.Rand(400 + i * 9 + c) * 6.28f, el = 0.35f + 0.6f * a.Rand(410 + i * 9 + c);
                    var d = new P3(MathF.Cos(el) * MathF.Cos(az), MathF.Sin(el), MathF.Cos(el) * MathF.Sin(az));
                    var p = new P3(d.X * rx * 0.78f, ry * 0.55f + d.Y * ry * 0.78f, d.Z * rz * 0.78f);
                    m.Surface = ItemSurface.Metal;
                    float cs = r * s * (0.16f + 0.1f * a.Rand(420 + i * 9 + c));
                    MatLump(m, at * MatFrame(p, d) * Xf.Move(0f, -cs * 0.3f, 0f), cs * 0.8f, cs * 1.3f, cs * 0.7f, a.Seed + 777 + c * 13 + i, 0.15f, true,
                        (dd, k) => dd.Y > 0.5f ? tip : MatTone(ore, k - 0.5f, 0.15f), 5, 4);
                    m.Surface = ItemSurface.Stone;
                }
            }
        }

        /// <summary>
        /// A small heap of metal scrap: a bent rusty sheet, a painted plate, a pipe stub, an angle bracket and a nut.
        /// P r (0.12 m heap radius). Colours: rust, bare metal, old paint.
        /// </summary>
        private static void MatScrap(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "r", 0.12f, 0.02f, 1.5f);
            Rgba rust = a.C(0, "#8C5637"), bare = a.C(1, "#9AA1A8"), paint = a.C(2, "#4F7194");
            float spin = a.Rand(500) * 40f - 20f;
            Xf root = Xf.RotY(spin);
            m.Surface = ItemSurface.Painted;
            Prim.Extrude(m, root * Xf.Move(s * 0.15f, 0.003f, s * 0.15f) * Xf.RotY(-30f) * Xf.RotX(-90f), MatPoly(a, 420, 7, s * 0.6f, 0.3f), 0.005f, paint, rust);
            m.Surface = ItemSurface.Rust;
            // the bent sheet leans on the plate: two panels meeting at a fold
            float[] panel = MatPoly(a, 400, 6, s * 0.42f, 0.25f);
            Xf fold = root * Xf.Move(-s * 0.25f, s * 0.05f, -s * 0.12f) * Xf.RotY(25f);
            Prim.Extrude(m, fold * Xf.RotX(-62f) * Xf.Move(0f, s * 0.3f, 0f), panel, 0.004f, rust, rust.Darker(0.25f));
            Prim.Extrude(m, fold * Xf.RotX(-100f) * Xf.Move(0f, -s * 0.22f, 0f), MatPoly(a, 440, 5, s * 0.3f, 0.25f), 0.004f, MatTone(rust, 0.3f, 0.2f), rust.Darker(0.25f));
            // angle bracket
            Xf br = root * Xf.Move(s * 0.4f, 0f, -s * 0.25f) * Xf.RotY(60f);
            Prim.Box(m, br * Xf.Move(0f, 0.003f, 0f), s * 0.55f, 0.006f, s * 0.12f, rust.Darker(0.1f));
            Prim.Box(m, br * Xf.Move(0f, s * 0.06f, -s * 0.06f), s * 0.55f, s * 0.12f, 0.006f, rust);
            m.Surface = ItemSurface.Metal;
            MatRing(m, root * Xf.Move(s * 0.05f, s * 0.11f, -s * 0.48f) * Xf.RotY(15f) * Xf.RotZ(-90f) * Xf.Move(0f, -s * 0.22f, 0f), s * 0.09f, s * 0.11f, s * 0.44f, 14, bare, bare.Darker(0.55f));
            MatHex(m, root * Xf.Move(-s * 0.05f, 0f, s * 0.5f) * Xf.RotY(20f), s * 0.16f, s * 0.08f, s * 0.04f, bare, bare.Darker(0.5f));
        }

        /// <summary>
        /// A lump of raw clay, smooth and soft: P count (1, 1..8), r (0.08 m). Colours: clay, wet sheen patches, darker smears.
        /// </summary>
        private static void MatClay(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 1);
            float r = MatSize(a, "r", 0.08f, 0.01f, 1f);
            Rgba clay = a.C(0, "#A86E4A"), wet = a.C(1, "#BE8560"), smear = a.C(2, "#8A5536");
            m.Surface = ItemSurface.Matte;
            List<P3> spots = MatScatter(n, r * 0.9f, a, 300);
            for (int i = 0; i < n; i++)
            {
                float s = n == 1 ? 1f : (i == 0 ? 0.8f : 0.5f + 0.25f * a.Rand(310 + i));
                MatLump(m, Xf.Move(spots[i]) * Xf.RotY(a.Rand(320 + i) * 360f), r * s * 1.15f, r * s * 0.8f, r * s, a.Seed + i * 31, 0.14f, false,
                    (d, k) => d.Y > 0.5f && d.X > 0f ? Mix(clay, wet, 0.6f) : d.Y < -0.1f ? smear : MatTone(clay, k - 0.5f, 0.05f), n > 3 ? 12 : 18, n > 3 ? 8 : 12);
            }
        }

        /// <summary>
        /// Lumps of charcoal: P count (5, 1..8), r (0.035 m). Colours: char black, ash grey, unused.
        /// </summary>
        private static void MatCharcoal(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 5);
            float r = MatSize(a, "r", 0.035f, 0.005f, 0.4f);
            Rgba black = a.C(0, "#2B2927"), ash = a.C(1, "#77726D");
            m.Surface = ItemSurface.Stone;
            List<P3> spots = MatScatter(n, r * 1.2f, a, 300);
            for (int i = 0; i < n; i++)
            {
                float s = 0.75f + 0.4f * a.Rand(310 + i);
                Xf at = Xf.Move(spots[i] + new P3(0f, i == n - 1 && n > 3 ? r * 0.6f : 0f, 0f)) * Xf.RotY(a.Rand(320 + i) * 360f) * Xf.RotZ(i == n - 1 && n > 3 ? 12f : 0f);
                MatLump(m, at, r * s * 1.5f, r * s * 0.75f, r * s * 0.85f, a.Seed + i * 31, 0.22f, true,
                    (d, k) => k > 0.86f ? ash : MatTone(black, k - 0.5f, 0.35f), 8, 5);
            }
        }

        /// <summary>
        /// A folded tarpaulin with grommets: P l (0.36 m), w (0.26), layers (4, 2..6). Colours: tarp, hem, grommets.
        /// </summary>
        private static void MatTarp(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.36f, 0.05f, 2f), w = MatSize(a, "w", 0.26f, 0.05f, 2f);
            int layers = (int)MatClamp(MathF.Round(a.P("layers", 4f)), 2f, 6f);
            Rgba tarp = a.C(0, "#2F68B2"), hem = a.C(1, "#5585C4"), grom = a.C(2, "#C9CDD2");
            float t = Math.Min(l, w) * 0.045f;
            Xf root = Xf.RotY(-10f);
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < layers; i++)
            {
                float k = 1f - 0.025f * i;
                Prim.Blob(m, root * Xf.Move((a.Rand(10 + i) - 0.5f) * l * 0.04f, t * (i + 0.5f), (a.Rand(20 + i) - 0.5f) * w * 0.04f), l * 0.5f * k, t * 0.55f, w * 0.5f * k, 0.45f, 0.12f, 18,
                    MatTone(tarp, (i % 2) * 0.3f - 0.15f, 0.12f));
            }
            Xf top = root * Xf.Move(0f, t * layers + 0.0004f, 0f);
            float hl = l * 0.5f * (1f - 0.025f * (layers - 1)), hw = w * 0.5f * (1f - 0.025f * (layers - 1));
            foreach (float s in new[] { -1f, 1f })
                Prim.Quad(m, top, new P3(-hl * 0.92f, 0f, s * hw * 0.86f), new P3(hl * 0.92f, 0f, s * hw * 0.86f), new P3(hl * 0.92f, 0f, s * hw * 0.74f),
                    new P3(-hl * 0.92f, 0f, s * hw * 0.74f), P3.Up, hem);
            m.Surface = ItemSurface.Metal;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Prim.Torus(m, top * Xf.Move(sx * hl * 0.8f, 0.001f, sz * hw * 0.8f), Math.Min(l, w) * 0.028f, Math.Min(l, w) * 0.008f, 12, 5, grom);
        }

        /// <summary>
        /// Folded cloth with a corner turned back: P l (0.3 m), w (0.22), layers (3, 1..6), stripes (0 plain, 1 two stripes).
        /// Colours: cloth, reverse side and stripes, hem stitching.
        /// </summary>
        private static void MatCloth(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.3f, 0.05f, 2f), w = MatSize(a, "w", 0.22f, 0.05f, 2f);
            int layers = (int)MatClamp(MathF.Round(a.P("layers", 3f)), 1f, 6f);
            Rgba cloth = a.C(0, "#B9A37F"), back = a.C(1, "#9E8865"), stitch = a.C(2, "#E8DDC6");
            float t = Math.Min(l, w) * 0.05f;
            Xf root = Xf.RotY(-14f);
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < layers; i++)
            {
                float k = 1f - 0.03f * i;
                Prim.Blob(m, root * Xf.Move((a.Rand(10 + i) - 0.5f) * l * 0.08f, t * (i + 0.5f), (a.Rand(20 + i) - 0.5f) * w * 0.08f), l * 0.5f * k, t * 0.6f, w * 0.5f * k, 0.6f, 0.22f, 18,
                    i % 2 == 0 ? cloth : Mix(cloth, back, 0.5f));
            }
            float y = t * layers + 0.0005f, hl = l * 0.5f * (1f - 0.03f * (layers - 1)) * 0.9f, hw = w * 0.5f * (1f - 0.03f * (layers - 1)) * 0.9f, f = Math.Min(hl, hw) * 0.7f;
            if (a.P("stripes", 0f) > 0f)
                foreach (float x in new[] { -hl * 0.55f, -hl * 0.35f })
                    Prim.Quad(m, root, new P3(x, y, -hw), new P3(x + l * 0.04f, y, -hw), new P3(x + l * 0.04f, y, hw), new P3(x, y, hw), P3.Up, back);
            // the corner folded back over the top, showing the reverse
            MatTri(m, root, new P3(hl, y + 0.0006f, hw - f), new P3(hl - f, y + 0.0006f, hw), new P3(hl - f, y + 0.0006f, hw - f), P3.Up, back);
            for (int k = 0; k < 5; k++)
            {
                float x0 = -hl + (2f * hl * 0.7f) * k / 5f + 0.004f;
                Prim.Quad(m, root, new P3(x0, y, -hw * 0.9f), new P3(x0 + hl * 0.12f, y, -hw * 0.9f), new P3(x0 + hl * 0.12f, y, -hw * 0.88f), new P3(x0, y, -hw * 0.88f), P3.Up, stitch);
            }
        }

        /// <summary>
        /// A tanned animal hide (pelt outline with legs) lying flat: P l (0.9 m), w (0.62). Colours: hair side, edge and flesh side, markings.
        /// </summary>
        private static void MatHide(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.9f, 0.1f, 3f), w = MatSize(a, "w", 0.62f, 0.05f, 2.5f), t = 0.008f;
            Rgba hair = a.C(0, "#8A5C3A"), edge = a.C(1, "#D2B28C"), mark = a.C(2, "#5E3B24");
            float[] half =
            {
                0.05f, 0.50f, 0.08f, 0.40f, 0.16f, 0.35f, 0.29f, 0.43f, 0.34f, 0.39f, 0.23f, 0.26f, 0.24f, 0.08f, 0.22f, -0.12f,
                0.26f, -0.24f, 0.36f, -0.35f, 0.33f, -0.42f, 0.18f, -0.34f, 0.10f, -0.41f, 0.03f, -0.56f
            };
            int k = half.Length / 2;
            var xy = new float[k * 4];
            float sx = w / 0.72f, sy = l / 1.06f;
            for (int i = 0; i < k; i++)
            {
                float jx = (a.Rand(10 + i) - 0.5f) * 0.025f, jy = (a.Rand(40 + i) - 0.5f) * 0.025f;
                xy[2 * i] = (half[2 * i] + jx) * sx;
                xy[2 * i + 1] = (half[2 * i + 1] + jy) * sy;
                int j = 2 * k - 1 - i;
                float kx = (a.Rand(70 + i) - 0.5f) * 0.025f;
                xy[2 * j] = -(half[2 * i] + kx) * sx;
                xy[2 * j + 1] = (half[2 * i + 1] + jy) * sy;
            }
            Xf at = Xf.RotY(-20f) * Xf.Move(0f, t * 0.5f, 0f) * Xf.RotX(-90f);
            m.Surface = ItemSurface.Leather;
            Prim.Extrude(m, at, xy, t, hair, edge);
            for (int i = 0; i < 4; i++)
            {
                float px = (a.Rand(100 + i) - 0.5f) * 0.25f * sx, py = (a.Rand(110 + i) - 0.5f) * 0.5f * sy;
                Prim.Disc(m, at * Xf.Move(px, py, t * 0.5f + 0.0005f) * Xf.RotX(90f) * Xf.Scale(1f + a.Rand(120 + i), 1f, 1f), 0.035f * sx, 0f, 9, P3.Up, mark);
            }
            Prim.Quad(m, at, new P3(-0.012f * sx, 0.42f * sy, t * 0.5f + 0.0004f), new P3(0.012f * sx, 0.42f * sy, t * 0.5f + 0.0004f),
                new P3(0.012f * sx, -0.46f * sy, t * 0.5f + 0.0004f), new P3(-0.012f * sx, -0.46f * sy, t * 0.5f + 0.0004f), P3.Forward, mark);
        }

        /// <summary>
        /// A hank of plant fibre tied in the middle, spread at the ends: P l (0.3 m), r (0.012 bundle radius), strands (18, 6..30).
        /// Colours: fibre, second tint, tie.
        /// </summary>
        private static void MatFiber(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.3f, 0.03f, 2f), rb = MatSize(a, "r", 0.012f, 0.002f, 0.1f);
            int strands = (int)MatClamp(MathF.Round(a.P("strands", 18f)), 6f, 30f);
            Rgba fib = a.C(0, "#CDBB86"), fib2 = a.C(1, "#9FA466"), tie = a.C(2, "#7A5638");
            float sr = rb * 0.14f;
            m.Surface = ItemSurface.Fabric;
            for (int s = 0; s < strands; s++)
            {
                float ang = a.Rand(10 + s) * 6.28f, rad = MathF.Sqrt(a.Rand(40 + s)) * rb * 0.9f, cz = rad * MathF.Cos(ang), cy = rad * MathF.Sin(ang);
                float spreadL = 2.2f + a.Rand(70 + s) * 1.5f, spreadR = 2.2f + a.Rand(100 + s) * 1.5f, len = l * (0.9f + 0.12f * a.Rand(130 + s));
                var path = new P3[5];
                for (int k = 0; k < 5; k++)
                {
                    float u = k / 4f * 2f - 1f, sp = 1f + (u < 0f ? spreadL : spreadR) * u * u;
                    float y = Math.Max(sr, rb + cy * (1f - 0.7f * u * u) - u * u * rb * 0.6f);
                    path[k] = new P3(u * len * 0.5f, y, cz * sp + (a.Rand(160 + s * 5 + k) - 0.5f) * rb * 0.4f);
                }
                Prim.Tube(m, MatDiag, path, new[] { sr }, 4, Mix(fib, fib2, a.Rand(200 + s) * 0.8f));
            }
            MatLoop(m, MatDiag, 0f, rb * 1.12f, rb * 1.08f, rb, rb * 0.16f, tie);
            MatLoop(m, MatDiag, rb * 0.5f, rb * 1.12f, rb * 1.08f, rb, rb * 0.16f, tie);
        }

        /// <summary>
        /// A roll of fibreglass insulation lying on its side: P l (0.38 m), r (0.14). Colours: fibre (pink), paper facing, spiral line.
        /// </summary>
        private static void MatInsulation(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.38f, 0.05f, 2f), R = MatSize(a, "r", 0.14f, 0.02f, 1f);
            Rgba fibre = a.C(0, "#E89BAA"), facing = a.C(1, "#C29A64"), spiral = a.C(2, "#B86A7E");
            m.Surface = ItemSurface.Fabric;
            Xf ax = Xf.RotY(-28f) * Xf.Move(-l * 0.5f, R, 0f) * Xf.RotZ(-90f);
            const int k = 9;
            var rr = new float[k];
            var yy = new float[k];
            var cc = new Rgba[k];
            for (int j = 0; j < k; j++)
            {
                yy[j] = l * j / (k - 1);
                rr[j] = R * (j == 0 || j == k - 1 ? 0.97f : 1f + (a.Rand(10 + j) - 0.5f) * 0.05f);
                cc[j] = MatTone(fibre, a.Rand(20 + j) - 0.5f, 0.1f);
            }
            Prim.Lathe(m, ax, rr, yy, 22, fibre, cc, false, false);
            Rgba face = fibre.Lighter(0.12f);
            MatBands(m, ax, 0f, false, new[] { rr[0], rr[0] * 0.95f, 0f }, new[] { facing, face }, 22);
            MatBands(m, ax, l, true, new[] { rr[k - 1], rr[k - 1] * 0.95f, 0f }, new[] { facing, face }, 22);
            const int turns = 4, per = 16;
            var path = new P3[turns * per + 1];
            for (int i = 0; i < path.Length; i++)
            {
                float u = (float)i / (path.Length - 1), ang = u * turns * 2f * MathF.PI, rad = R * (0.12f + 0.8f * u);
                path[i] = new P3(rad * MathF.Cos(ang), l + 0.0015f, rad * MathF.Sin(ang));
            }
            Prim.Tube(m, ax, path, new[] { R * 0.014f }, 4, spiral, false);
        }

        /// <summary>
        /// A slab of foam, egg-crate (convoluted) on top unless convoluted = 0: P l (0.3 m), w (0.3), h (0.05). Colours: foam, cut sides, unused.
        /// </summary>
        private static void MatFoam(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.3f, 0.03f, 2f), w = MatSize(a, "w", 0.3f, 0.03f, 2f), h = MatSize(a, "h", 0.05f, 0.005f, 0.5f);
            Rgba foam = a.C(0, "#E6CF7C"), cut = a.C(1, "#D8BE68");
            bool wave = a.P("convoluted", 1f) > 0f;
            m.Surface = ItemSurface.Matte;
            Xf at = Xf.RotY(-12f);
            if (!wave)
            {
                Prim.RoundBox(m, at * Xf.Move(0f, h * 0.5f, 0f), l, h, w, 0.25f, foam, 14);
                return;
            }
            const int N = 14;
            float amp = h * 0.32f, cells = 3.5f;
            float H(int i, int j) => h * 0.68f + amp * 0.5f * (1f + MathF.Sin(2f * MathF.PI * cells * i / N) * MathF.Sin(2f * MathF.PI * cells * j / N));
            P3 Pt(int i, int j) => new P3(-l * 0.5f + l * i / N, H(i, j), -w * 0.5f + w * j / N);
            int first = m.VertexCount;
            for (int j = 0; j <= N; j++)
                for (int i = 0; i <= N; i++)
                {
                    P3 dx = Pt(Math.Min(N, i + 1), j) - Pt(Math.Max(0, i - 1), j), dz = Pt(i, Math.Min(N, j + 1)) - Pt(i, Math.Max(0, j - 1));
                    P3 n = P3.Cross(dz, dx).Normalized(P3.Up);
                    if (n.Y < 0f) n = -n;
                    float tone = (H(i, j) - h * 0.68f) / amp;
                    m.Vertex(at.Point(Pt(i, j)), at.Normal(n), Mix(foam.Darker(0.12f), foam, tone));
                }
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int v = first + j * (N + 1) + i;
                    m.Quad(v, v + 1, v + N + 2, v + N + 1);
                }
            // side walls follow the wave; bottom closes it
            for (int e = 0; e < 4; e++)
                for (int k = 0; k < N; k++)
                {
                    int i0, j0, i1, j1;
                    P3 n;
                    switch (e)
                    {
                        case 0: i0 = k; j0 = 0; i1 = k + 1; j1 = 0; n = new P3(0, 0, -1); break;
                        case 1: i0 = k; j0 = N; i1 = k + 1; j1 = N; n = new P3(0, 0, 1); break;
                        case 2: i0 = 0; j0 = k; i1 = 0; j1 = k + 1; n = new P3(-1, 0, 0); break;
                        default: i0 = N; j0 = k; i1 = N; j1 = k + 1; n = new P3(1, 0, 0); break;
                    }
                    P3 p0 = Pt(i0, j0), p1 = Pt(i1, j1);
                    Prim.Quad(m, at, new P3(p0.X, 0f, p0.Z), new P3(p1.X, 0f, p1.Z), p1, p0, n, cut);
                }
            Prim.Quad(m, at, new P3(-l / 2, 0f, -w / 2), new P3(l / 2, 0f, -w / 2), new P3(l / 2, 0f, w / 2), new P3(-l / 2, 0f, w / 2), new P3(0, -1, 0), cut);
        }

        /// <summary>
        /// Animal bones (long bones with knobbed ends): P count (3, 1..8), l (0.2 m), r (0.009 shaft radius). Colours: bone, ends shade, stains.
        /// </summary>
        private static void MatBones(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float l = MatSize(a, "l", 0.2f, 0.02f, 1.5f), r = MatSize(a, "r", 0.009f, 0.002f, 0.08f);
            Rgba bone = a.C(0, "#EAE1CA"), shade = a.C(1, "#D2C4A2"), stain = a.C(2, "#A8946C");
            m.Surface = ItemSurface.Plain;
            int segs = n > 4 ? 8 : 10;
            for (int i = 0; i < n; i++)
            {
                float li = l * (i == 0 ? 1f : 0.7f + 0.25f * a.Rand(10 + i)), kr = r * 1.7f, ang = n == 1 ? 0f : -40f + 80f * i / (n - 1) + (a.Rand(20 + i) - 0.5f) * 20f;
                float d = n == 1 ? 0f : l * 0.12f * (i - (n - 1) * 0.5f);
                Xf at = MatDiag * Xf.Move(d * 0.3f, kr + (i > 2 ? kr * 1.2f : 0f), d) * Xf.RotY(ang);
                float e = li * 0.5f - kr * 0.8f;
                Prim.Tube(m, at, new[] { new P3(-e, 0f, 0f), new P3(-e * 0.4f, 0f, r * 0.25f), new P3(e * 0.4f, 0f, r * 0.25f), new P3(e, 0f, 0f) },
                    new[] { r * 1.15f, r * 0.9f, r * 0.9f, r * 1.15f }, 8, bone, false, k => k == 1 && a.Rand(30 + i) > 0.5f ? stain : bone);
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        Prim.Ellipsoid(m, at * Xf.Move(sx * e, 0f, sz * r * 0.85f), kr, kr * 0.95f, kr, sz > 0f ? bone : shade, segs);
            }
        }

        /// <summary>One feather along +X from the quill base at the origin, vane spread in Z, lying flat.</summary>
        private static void MatFeather(ItemMesh m, Xf at, float l, float w, Rgba vane, Rgba tip, Rgba quill, float curve)
        {
            const int K = 14;
            float t0 = 0.2f;
            P3 Spine(float t) => new P3(t * l, w * 0.12f * MathF.Sin(MathF.PI * t), curve * l * t * t);
            foreach (float side in new[] { 1f, -1f })
            {
                var inner = new P3[K + 1];
                var outer = new P3[K + 1];
                for (int i = 0; i <= K; i++)
                {
                    float t = t0 + (1f - t0) * i / K, u = (t - t0) / (1f - t0);
                    float width = w * (side > 0f ? 1f : 0.7f) * MathF.Sqrt(Math.Max(0f, MathF.Sin(MathF.PI * MathF.Min(1f, u * 0.92f + 0.08f))));
                    P3 s = Spine(t);
                    inner[i] = s;
                    outer[i] = s + new P3(-width * 0.25f, -w * 0.1f, side * width);
                }
                MatRibbon(m, at, inner, outer, i => (float)i / K > 0.78f ? tip : (float)i / K < 0.2f ? vane.Lighter(0.25f) : vane);
            }
            var q = new P3[6];
            for (int i = 0; i < 6; i++) q[i] = Spine(i / 5f) + new P3(0f, 0.0008f, 0f);
            Prim.Tube(m, at, q, new[] { l * 0.008f, l * 0.006f, l * 0.005f, l * 0.004f, l * 0.003f, l * 0.002f }, 5, quill);
        }

        /// <summary>
        /// A few feathers: P count (3, 1..8), l (0.2 m), w (0.025 vane half-width). Colours: vane, dark tip band, quill.
        /// </summary>
        private static void MatFeathers(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float l = MatSize(a, "l", 0.2f, 0.02f, 1f), w = MatSize(a, "w", 0.025f, 0.003f, 0.2f);
            Rgba vane = a.C(0, "#E6E0D4"), tip = a.C(1, "#3B3632"), quill = a.C(2, "#F3EFE6");
            m.Surface = ItemSurface.Matte;
            for (int i = 0; i < n; i++)
            {
                float li = l * (i == 0 ? 1f : 0.75f + 0.2f * a.Rand(10 + i)), ang = n == 1 ? 0f : -25f + 50f * i / (n - 1) + (a.Rand(20 + i) - 0.5f) * 10f;
                Xf at = MatDiag * Xf.Move(-l * 0.45f, w * 0.12f + i * 0.002f, (i - (n - 1) * 0.5f) * w * 0.3f) * Xf.RotY(ang);
                MatFeather(m, at, li, w * (0.85f + 0.3f * a.Rand(30 + i)), MatTone(vane, a.Rand(40 + i) - 0.5f, 0.1f), tip, quill, (a.Rand(50 + i) - 0.5f) * 0.12f);
            }
        }

        /// <summary>
        /// A cake of beeswax with a honeycomb imprint, or a plain block (block = 1): P r (0.06 m), h (0.035). Colours: wax, comb cells, unused.
        /// </summary>
        private static void MatWax(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.06f, 0.01f, 0.5f), h = MatSize(a, "h", 0.035f, 0.005f, 0.3f);
            Rgba wax = a.C(0, "#E6B64A"), comb = a.C(1, "#CF9A2E");
            m.Surface = ItemSurface.Plain;
            if (a.Flag("block"))
            {
                Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), r * 2f, h, r * 1.3f, 0.3f, wax, 14);
                return;
            }
            new Profile().At(r * 0.9f, 0f, wax).At(r, h * 0.12f, wax).At(r * 0.96f, h * 0.85f, wax).At(r * 0.88f, h, wax).At(0.0001f, h, wax).Lathe(m, Xf.Identity, 24, true, false);
            float hr = r * 0.21f;
            var hex = new float[12];
            for (int k = 0; k < 6; k++)
            {
                hex[2 * k] = hr * 0.88f * MathF.Cos(k * MathF.PI / 3f);
                hex[2 * k + 1] = hr * 0.88f * MathF.Sin(k * MathF.PI / 3f);
            }
            var centres = new List<(float x, float z)> { (0f, 0f) };
            for (int k = 0; k < 6; k++) centres.Add((hr * 1.75f * MathF.Cos(k * MathF.PI / 3f + MathF.PI / 6f), hr * 1.75f * MathF.Sin(k * MathF.PI / 3f + MathF.PI / 6f)));
            foreach ((float x, float z) c in centres)
                Prim.Extrude(m, Xf.Move(c.x, h + 0.0012f, c.z) * Xf.RotX(-90f), hex, 0.0024f, comb, comb.Darker(0.1f));
        }
    }
}
