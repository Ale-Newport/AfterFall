using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Clothing, footwear, headwear and accessories. Garments are puffed cloth shells laid out facing +Z as on a shop
    /// dummy, standing on y = 0; pairs (shoes, socks, gloves, pads, earrings) stand side by side. Colour 0 is the main
    /// material, 1 the secondary (trim, cuffs, sole, straps, lining), 2 the detail (buttons, print, zipper, buckle).
    /// Shared parameters: <c>sleeve</c> (0 none, 0.5 short, 1 long), <c>length</c> (0..1), <c>pattern</c> (0 plain,
    /// 1 stripes, 2 checks, 3 camouflage, 4 dots; painted in colours 0 and 1), flags <c>hood</c> and <c>leather</c>.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterClothing()
        {
            const string g = "clothing";
            Add(g, "tshirt", ItemPose.Garment, ClothTShirt);
            Add(g, "shirt", ItemPose.Garment, ClothShirt);
            Add(g, "sweater", ItemPose.Garment, ClothSweater);
            Add(g, "hoodie", ItemPose.Garment, ClothHoodie);
            Add(g, "jacket", ItemPose.Garment, ClothJacket);
            Add(g, "coat", ItemPose.Garment, ClothCoat);
            Add(g, "vest", ItemPose.Garment, ClothVest);
            Add(g, "tank_top", ItemPose.Garment, ClothTankTop);
            Add(g, "dress", ItemPose.Garment, ClothDress);
            Add(g, "skirt", ItemPose.Garment, ClothSkirt);
            Add(g, "pants", ItemPose.Garment, ClothPants);
            Add(g, "shorts", ItemPose.Garment, ClothShorts);
            Add(g, "overalls", ItemPose.Garment, ClothOveralls);
            Add(g, "jumpsuit", ItemPose.Garment, ClothJumpsuit);
            Add(g, "apron", ItemPose.Garment, ClothApron);
            Add(g, "underwear", ItemPose.Garment, ClothUnderwear);
            Add(g, "socks", ItemPose.Garment, ClothSocks);
            Add(g, "shoes", ItemPose.Garment, ClothShoes);
            Add(g, "boots", ItemPose.Garment, ClothBoots);
            Add(g, "sandals", ItemPose.Garment, ClothSandals);
            Add(g, "gloves", ItemPose.Garment, ClothGloves);
            Add(g, "cap", ItemPose.Garment, ClothCap);
            Add(g, "hat", ItemPose.Garment, ClothHat);
            Add(g, "beanie", ItemPose.Garment, ClothBeanie);
            Add(g, "helmet", ItemPose.Garment, ClothHelmet);
            Add(g, "face_mask", ItemPose.Garment, ClothFaceMask);
            Add(g, "glasses", ItemPose.Garment, ClothGlasses);
            Add(g, "goggles", ItemPose.Garment, ClothGoggles);
            Add(g, "scarf", ItemPose.Garment, ClothScarf);
            Add(g, "tie", ItemPose.Garment, ClothTie);
            Add(g, "belt", ItemPose.Garment, ClothBelt);
            Add(g, "bandana", ItemPose.Garment, ClothBandana);
            Add(g, "gas_mask", ItemPose.Garment, ClothGasMask);
            Add(g, "watch", ItemPose.Garment, ClothWatch);
            Add(g, "ring", ItemPose.Garment, ClothRing);
            Add(g, "necklace", ItemPose.Garment, ClothNecklace);
            Add(g, "bracelet", ItemPose.Garment, ClothBracelet);
            Add(g, "earrings", ItemPose.Garment, ClothEarrings);
            Add(g, "armor_vest", ItemPose.Garment, ClothArmorVest);
            Add(g, "pads", ItemPose.Garment, ClothPads);
            Add(g, "poncho", ItemPose.Garment, ClothPoncho);
            Add(g, "robe", ItemPose.Garment, ClothRobe);
        }

        // ---------------------------------------------------------------- garment kit: lofted cloth shells

        /// <summary>A cross-section of a <see cref="WearLoft"/>: centre (X, Y), half width W, front and back puff.</summary>
        internal struct WearSec
        {
            public float X, Y, W, Df, Db;

            public WearSec(float x, float y, float w, float df, float db)
            {
                X = x;
                Y = y;
                W = w;
                Df = df;
                Db = db;
            }
        }

        /// <summary>Where a quad of a <see cref="WearLoft"/> lies, for its paint.</summary>
        internal struct WearSpot
        {
            /// <summary>World position of the quad's centre.</summary>
            public P3 P;

            /// <summary>Across the section (−1 left .. 1 right) and along the loft (0..1).</summary>
            public float U, S;

            public int Row, Col, Rows;
            public bool Front;
        }

        /// <summary>A height offset of a loft point (shoulder slope, a scooped neckline, a pointed hem).</summary>
        internal delegate float WearDip(float s, float u, bool front);

        internal static float WearClamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        internal static float WearLerp(float a, float b, float t) => a + (b - a) * t;

        internal static float WearSmooth(float e0, float e1, float x)
        {
            float t = WearClamp((x - e0) / Math.Max(1e-5f, e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>A parameter clamped to a range (catalogue values are never trusted).</summary>
        internal static float WearP(ShapeArgs a, string key, float fallback, float lo, float hi)
        {
            float v = a.P(key, fallback);
            return float.IsNaN(v) ? fallback : WearClamp(v, lo, hi);
        }

        /// <summary>A point on a loft's shell: across <paramref name="u"/> (−1..1) on the front or back of section s.</summary>
        internal static P3 WearPoint(Func<float, WearSec> sec, WearDip dip, float flat, float s, float u, bool front)
        {
            s = WearClamp(s, 0f, 1f);
            WearSec c = sec(s);
            float b = MathF.Pow(Math.Max(0f, 1f - u * u), flat);
            float y = c.Y + (dip != null ? dip(s, u, front) : 0f);
            return new P3(c.X + c.W * u, y, front ? c.Df * b : -c.Db * b);
        }

        /// <summary>
        /// A puffed cloth shell lofted along local Y through cross-sections <paramref name="sec"/>(s), s = 0..1 (Y must
        /// rise with s). Each section is a lens W wide either side of its centre, bulging Df to the front (+Z) and Db to
        /// the back, so a section without puff is a closed seam (the shoulders of a shirt, the tip of a tie). Every quad
        /// takes one colour from <paramref name="paint"/>, which keeps stripes and checks crisp. <paramref name="dip"/>
        /// shifts points in Y. Open ends are capped in <paramref name="capStart"/> / <paramref name="capEnd"/>;
        /// <paramref name="neck"/> fills the gap between a front edge dipped below the back edge at the top (the inside
        /// of a neckline). Cost: rows × (cols × 1.5) × 2 triangles.
        /// </summary>
        internal static void WearLoft(ItemMesh m, Xf xf, int rows, int cols, Func<float, WearSec> sec, Func<WearSpot, Rgba> paint,
            float flat = 0.45f, WearDip dip = null, Rgba? capStart = null, Rgba? capEnd = null, Rgba? neck = null)
        {
            rows = Math.Max(1, Math.Min(48, rows));
            int nf = Math.Max(2, Math.Min(32, cols)), nb = Math.Max(2, nf / 2), ring = nf + nb;
            var us = new float[ring];
            for (int j = 0; j < ring; j++) us[j] = j <= nf ? -1f + 2f * j / nf : 1f - 2f * (j - nf) / nb;
            var p = new P3[rows + 1, ring];
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j < ring; j++)
                    p[i, j] = WearPoint(sec, dip, flat, (float)i / rows, us[j], j <= nf);
            float dir = sec(1f).Y >= sec(0f).Y ? 1f : -1f;
            var n = new P3[rows + 1, ring];
            for (int i = 0; i <= rows; i++)
            {
                P3 centre = P3.Zero;
                for (int j = 0; j < ring; j++) centre = centre + p[i, j];
                centre = centre * (1f / ring);
                for (int j = 0; j < ring; j++)
                {
                    P3 dT = p[i, (j + 1) % ring] - p[i, (j + ring - 1) % ring];
                    P3 dS = p[Math.Min(rows, i + 1), j] - p[Math.Max(0, i - 1), j];
                    P3 fallback = (p[i, j] - centre).Normalized(new P3(0f, i == 0 ? -dir : dir, 0f));
                    n[i, j] = (P3.Cross(dT, dS) * dir).Normalized(fallback);
                }
            }
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < ring; j++)
                {
                    int j1 = (j + 1) % ring;
                    P3 a = p[i, j], b = p[i, j1], c = p[i + 1, j1], d = p[i + 1, j];
                    var spot = new WearSpot
                    {
                        P = xf.Point((a + b + c + d) * 0.25f),
                        U = (us[j] + us[j1]) * 0.5f,
                        S = (i + 0.5f) / rows,
                        Row = i,
                        Rows = rows,
                        Col = j < nf ? j : j - nf,
                        Front = j < nf
                    };
                    Rgba col = paint(spot);
                    int ia = m.Vertex(xf.Point(a), xf.Normal(n[i, j]), col);
                    int ib = m.Vertex(xf.Point(b), xf.Normal(n[i, j1]), col);
                    int ic = m.Vertex(xf.Point(c), xf.Normal(n[i + 1, j1]), col);
                    int id = m.Vertex(xf.Point(d), xf.Normal(n[i + 1, j]), col);
                    m.Quad(ia, ib, ic, id);
                }
            for (int k = 0; k < 2; k++)
            {
                Rgba? cap = k == 0 ? capStart : capEnd;
                if (!cap.HasValue) continue;
                int i = k == 0 ? 0 : rows;
                P3 centre = P3.Zero;
                for (int j = 0; j < ring; j++) centre = centre + p[i, j];
                centre = centre * (1f / ring);
                P3 other = P3.Zero;
                int i2 = k == 0 ? 1 : rows - 1;
                for (int j = 0; j < ring; j++) other = other + p[i2, j];
                other = other * (1f / ring);
                P3 cn = xf.Normal((centre - other).Normalized(new P3(0f, k == 0 ? -dir : dir, 0f)));
                int ci = m.Vertex(xf.Point(centre), cn, cap.Value);
                int first = m.VertexCount;
                for (int j = 0; j < ring; j++) m.Vertex(xf.Point(p[i, j]), cn, cap.Value);
                for (int j = 0; j < ring; j++) m.Tri(ci, first + j, first + (j + 1) % ring);
            }
            if (neck.HasValue)
            {
                P3 fn = xf.Normal(P3.Forward);
                int first = m.VertexCount;
                for (int j = 0; j <= nf; j++)
                {
                    m.Vertex(xf.Point(WearPoint(sec, dip, flat, 1f, us[j], true)), fn, neck.Value);
                    m.Vertex(xf.Point(WearPoint(sec, dip, flat, 1f, us[j], false)), fn, neck.Value);
                }
                for (int j = 0; j < nf; j++) m.Quad(first + 2 * j, first + 2 * j + 2, first + 2 * j + 3, first + 2 * j + 1);
            }
        }

        /// <summary>
        /// A thin panel lying on a loft's shell (pocket, placket, zip, print, plate) between across u0..u1 and along
        /// s0..s1, lifted <paramref name="lift"/> off it. Single-sided: it is only ever seen from outside.
        /// </summary>
        internal static void WearPatch(ItemMesh m, Xf xf, Func<float, WearSec> sec, WearDip dip, float flat,
            float u0, float u1, float s0, float s1, float lift, Rgba c, int nu = 3, int ns = 3, bool back = false)
        {
            nu = Math.Max(1, nu);
            ns = Math.Max(1, ns);
            int first = m.VertexCount;
            for (int i = 0; i <= ns; i++)
                for (int j = 0; j <= nu; j++)
                {
                    float s = WearLerp(s0, s1, (float)i / ns), u = WearLerp(u0, u1, (float)j / nu);
                    WearSurface(sec, dip, flat, s, u, !back, out P3 pt, out P3 nn);
                    m.Vertex(xf.Point(pt + nn * lift), xf.Normal(nn), c);
                }
            int row = nu + 1;
            for (int i = 0; i < ns; i++)
                for (int j = 0; j < nu; j++)
                {
                    int a = first + i * row + j;
                    m.Quad(a, a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>A point of a loft's shell and its outward normal (by differences).</summary>
        internal static void WearSurface(Func<float, WearSec> sec, WearDip dip, float flat, float s, float u, bool front, out P3 p, out P3 n)
        {
            p = WearPoint(sec, dip, flat, s, u, front);
            P3 du = WearPoint(sec, dip, flat, s, WearClamp(u + 0.02f, -1f, 1f), front) - WearPoint(sec, dip, flat, s, WearClamp(u - 0.02f, -1f, 1f), front);
            P3 ds = WearPoint(sec, dip, flat, s + 0.02f, u, front) - WearPoint(sec, dip, flat, s - 0.02f, u, front);
            n = P3.Cross(du, ds).Normalized(front ? P3.Forward : -P3.Forward);
            if ((n.Z < 0f) == front) n = -n;
        }

        /// <summary>
        /// The cloth of a quad in pattern <paramref name="pattern"/>: 0 plain, 1 stripes, 2 checks (a blended tone where
        /// the bands cross), 3 camouflage blotches (three tones from world-space noise), 4 dots. Colours 0 and 1.
        /// </summary>
        internal static Rgba WearPattern(int pattern, Rgba c0, Rgba c1, WearSpot q)
        {
            switch (pattern)
            {
                case 1:
                    return (q.Row & 1) == 0 ? c0 : c1;
                case 2:
                {
                    bool a = ((q.Row >> 1) & 1) == 0, b = ((q.Col >> 1) & 1) == 0;
                    return a && b ? c1 : a || b ? Mix(c0, c1, 0.45f) : c0;
                }
                case 3:
                {
                    float v = WearNoise(q.P * 7f) * 0.7f + WearNoise(q.P * 19f + new P3(3.1f, 1.7f, 5.3f)) * 0.3f;
                    return v < 0.42f ? c1 : v > 0.6f ? Mix(c0, c1, 0.4f).Darker(0.5f) : c0;
                }
                case 4:
                    return q.Row % 3 == 1 && (q.Col + (q.Row / 3 % 2) * 2) % 4 == 1 ? c1 : c0;
                default:
                    return c0;
            }
        }

        /// <summary>The pattern parameter of an item, clamped to 0..4.</summary>
        internal static int WearPatternOf(ShapeArgs a) => (int)WearP(a, "pattern", 0f, 0f, 4f);

        private static float WearNoise(P3 p)
        {
            int x0 = (int)MathF.Floor(p.X), y0 = (int)MathF.Floor(p.Y), z0 = (int)MathF.Floor(p.Z);
            float fx = p.X - x0, fy = p.Y - y0, fz = p.Z - z0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            float v = 0f;
            for (int k = 0; k < 8; k++)
            {
                int dx = k & 1, dy = (k >> 1) & 1, dz = (k >> 2) & 1;
                float w = (dx == 1 ? fx : 1f - fx) * (dy == 1 ? fy : 1f - fy) * (dz == 1 ? fz : 1f - fz);
                v += w * WearHash(x0 + dx, y0 + dy, z0 + dz);
            }
            return v;
        }

        private static float WearHash(int x, int y, int z)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
            }
        }

        /// <summary>
        /// A flat strap along a path: <paramref name="width"/> across (towards <paramref name="across"/>), <paramref name="thick"/>
        /// deep, with sharp edges. Straps, belts, laces, bands. Cost: 8 triangles a segment.
        /// </summary>
        internal static void WearRibbon(ItemMesh m, Xf xf, P3[] path, P3 across, float width, float thick, Rgba c, bool caps = true)
        {
            int n = path.Length;
            if (n < 2) return;
            var wa = new P3[n];
            var wb = new P3[n];
            for (int i = 0; i < n; i++)
            {
                P3 t = (path[Math.Min(n - 1, i + 1)] - path[Math.Max(0, i - 1)]).Normalized(P3.Up);
                P3 w = (across - t * P3.Dot(across, t)).Normalized(P3.Cross(t, P3.Forward).Normalized(P3.Right));
                wa[i] = w * (width * 0.5f);
                wb[i] = P3.Cross(t, w).Normalized(P3.Forward) * (thick * 0.5f);
            }
            for (int f = 0; f < 4; f++)
            {
                int first = m.VertexCount;
                for (int i = 0; i < n; i++)
                {
                    // Faces in turn: +thickness, −thickness, +width, −width; each spans the other axis.
                    P3 nrm = f == 0 ? wb[i] : f == 1 ? -wb[i] : f == 2 ? wa[i] : -wa[i];
                    P3 span = f < 2 ? wa[i] : wb[i];
                    P3 e1 = nrm + span, e2 = nrm - span;
                    P3 wn = xf.Normal(nrm.Normalized(P3.Up));
                    m.Vertex(xf.Point(path[i] + e1), wn, c);
                    m.Vertex(xf.Point(path[i] + e2), wn, c);
                }
                for (int i = 0; i < n - 1; i++)
                {
                    int a = first + 2 * i;
                    m.Quad(a, a + 1, a + 3, a + 2);
                }
            }
            if (!caps) return;
            for (int k = 0; k < 2; k++)
            {
                int i = k == 0 ? 0 : n - 1;
                P3 t = (path[k == 0 ? 0 : n - 1] - path[k == 0 ? 1 : n - 2]).Normalized(P3.Up);
                P3 wn = xf.Normal(t);
                int a = m.Vertex(xf.Point(path[i] + wa[i] + wb[i]), wn, c);
                int b = m.Vertex(xf.Point(path[i] - wa[i] + wb[i]), wn, c);
                int cc = m.Vertex(xf.Point(path[i] - wa[i] - wb[i]), wn, c);
                int d = m.Vertex(xf.Point(path[i] + wa[i] - wb[i]), wn, c);
                m.Quad(a, b, cc, d);
            }
        }

        /// <summary>A small button (a flat disc) at <paramref name="p"/> facing <paramref name="n"/>.</summary>
        internal static void WearButton(ItemMesh m, P3 p, P3 n, float r, Rgba c)
        {
            P3 d = n.Normalized(P3.Forward);
            // Turn the cylinder's Y axis onto the facing direction.
            float yaw = MathF.Atan2(d.X, d.Z) * 180f / MathF.PI, pitch = MathF.Asin(WearClamp(d.Y, -1f, 1f)) * 180f / MathF.PI;
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(p) * Xf.RotY(yaw) * Xf.RotX(90f - pitch), r, r * 0.45f, 8, c);
        }

        /// <summary>The cut of a top (shirt, sweater, coat, dress): measurements in metres, its cloth and what is painted on it.</summary>
        private sealed class WearCut
        {
            public float Y0, H = 0.66f, Hem = 0.25f, Waist = 0.235f, Chest = 0.25f, Shoulder = 0.215f, D = 0.065f;
            public float WaistAt = 0.35f, ChestAt = 0.68f, Drop = 0.05f, HemPuff;
            public float NeckW = 0.07f, NeckDip = 0.06f;
            public bool VNeck, RibNeck = true, RibHem, RibCuff;
            public float Sleeve = 0.5f, SleeveR = 0.068f, CuffR = 0.054f, SleeveLong = 0.56f;
            public int Pattern;
            public Rgba Body, Trim, Detail, Inside;
            public ItemSurface Surface = ItemSurface.Fabric;

            /// <summary>Pockets, panels and prints: a colour for the quad, or null for the cloth.</summary>
            public Func<WearSpot, Rgba?> Over;

            /// <summary>The torso's sections and dips, filled in by <see cref="WearTop"/> for the details.</summary>
            public Func<float, WearSec> Sec;
            public WearDip Dip;
            public float Flat = 0.45f;
            public int Rows = 20;

            /// <summary>Height of a row of quads (coarser keeps big garments in budget; patterns follow rows).</summary>
            public float RowSize = 0.032f;

            /// <summary>Where the sleeves start (x of the right one) and their height.</summary>
            public float ArmX, ArmY;
        }

        /// <summary>The common colours and parameters of a top: colours 0..2, <c>pattern</c>, <c>sleeve</c>, <c>leather</c>.</summary>
        private static WearCut WearCutOf(ShapeArgs a, string body, string trim, string detail, float sleeve)
        {
            var cut = new WearCut
            {
                Body = a.C(0, body),
                Trim = a.C(1, trim),
                Detail = a.C(2, detail),
                Pattern = WearPatternOf(a),
                Sleeve = WearP(a, "sleeve", sleeve, 0f, 1f)
            };
            cut.Inside = cut.Body.Darker(0.5f);
            if (a.Flag("leather")) cut.Surface = ItemSurface.Leather;
            return cut;
        }

        /// <summary>The section of a top's torso at s (hem 0 .. shoulders 1).</summary>
        private static WearSec WearTorsoSec(WearCut c, float s)
        {
            s = WearClamp(s, 0f, 1f);
            float w;
            if (s < c.WaistAt) w = WearLerp(c.Hem, c.Waist, WearSmooth(0f, c.WaistAt, s));
            else if (s < c.ChestAt) w = WearLerp(c.Waist, c.Chest, WearSmooth(c.WaistAt, c.ChestAt, s));
            else w = WearLerp(c.Chest, c.Shoulder, WearSmooth(c.ChestAt, 1f, s));
            float shoulder = 1f - 0.26f * 8f / Math.Max(8f, c.H * 12f);
            float top = s < shoulder ? 1f : MathF.Pow(Math.Max(0f, MathF.Cos((s - shoulder) / (1f - shoulder) * MathF.PI * 0.5f)), 0.6f);
            float df = c.D * (0.72f + 0.28f * WearSmooth(0f, 0.5f, s)) * top * (1f + c.HemPuff * (1f - WearSmooth(0f, c.WaistAt, s)));
            return new WearSec(0f, c.Y0 + s * c.H, w, df, df * 0.8f);
        }

        /// <summary>
        /// The body of a top: the puffed torso (sloped shoulders, a scooped or V neckline showing the inside, ribbed
        /// hem), a rib around the neck and the sleeves (none, short or long, by <c>Sleeve</c>).
        /// </summary>
        private static void WearTop(ItemMesh m, WearCut c)
        {
            c.Sec = s => WearTorsoSec(c, s);
            float topW = WearTorsoSec(c, 1f).W;
            c.Dip = (s, u, front) =>
            {
                float y = -c.Drop * u * u * WearSmooth(0.55f, 1f, s);
                if (front && c.NeckDip > 0f && c.NeckW > 0f)
                {
                    float k = Math.Abs(u * topW) / c.NeckW;
                    if (k < 1f)
                    {
                        float shape = c.VNeck ? 1f - k : MathF.Sqrt(1f - k * k);
                        float reach = WearClamp(1f - (1f - s) * c.H / (1.7f * c.NeckDip), 0f, 1f);
                        y -= c.NeckDip * shape * reach;
                    }
                }
                return y;
            };
            c.Rows = (int)WearClamp(MathF.Round(c.H / Math.Max(c.RowSize, c.H / 26f)), 6f, 26f);
            m.Surface = c.Surface;
            WearLoft(m, Xf.Identity, c.Rows, 14, c.Sec, q =>
            {
                Rgba? o = c.Over != null ? c.Over(q) : null;
                if (o.HasValue) return o.Value;
                if (c.RibHem && q.Row < 2) return c.Trim;
                return WearPattern(c.Pattern, c.Body, c.Trim, q);
            }, c.Flat, c.Dip, c.Inside, null, c.NeckDip > 0f ? c.Inside : (Rgba?)null);
            if (c.RibNeck && c.NeckDip > 0f)
            {
                var path = new List<P3>();
                float uw = Math.Min(1f, c.NeckW / topW);
                for (int i = 0; i <= 10; i++) path.Add(WearPoint(c.Sec, c.Dip, c.Flat, 1f, -uw + 2f * uw * i / 10f, true) + new P3(0f, 0f, 0.004f));
                for (int i = 1; i < 10; i++) path.Add(WearPoint(c.Sec, c.Dip, c.Flat, 1f, uw - 2f * uw * i / 10f, false) + new P3(0f, 0.004f, -0.002f));
                path.Add(path[0]);
                m.Surface = c.Surface == ItemSurface.Leather ? ItemSurface.Leather : ItemSurface.Knit;
                Prim.Tube(m, Xf.Identity, path.ToArray(), new[] { 0.009f }, 6, c.Trim, false);
            }
            c.ArmX = topW - 0.012f;
            c.ArmY = c.Y0 + c.H - c.Drop - c.SleeveR * 0.75f;
            if (c.Sleeve <= 0.02f) return;
            float t = WearClamp((c.Sleeve - 0.5f) * 2f, 0f, 1f);
            float len = c.Sleeve < 0.5f ? WearLerp(0.06f, 0.18f, c.Sleeve * 2f) : WearLerp(0.18f, c.SleeveLong, t);
            float alpha = WearLerp(56f, 21f, t);
            float r0 = c.SleeveR, r1 = c.Sleeve < 0.5f ? r0 * 0.95f : WearLerp(r0 * 0.9f, c.CuffR, t);
            int rows = (int)WearClamp(MathF.Round(len / (c.RowSize * 1.03f)), 3f, 18f);
            foreach (float side in new[] { -1f, 1f })
            {
                Xf xf = Xf.Move(side * c.ArmX, c.ArmY, 0f) * Xf.RotZ(180f + side * alpha);
                float start = -r0 * 0.5f;
                m.Surface = c.Surface;
                WearLoft(m, xf, rows, 8, s => new WearSec(0f, start + s * (len - start), WearLerp(r0, r1, s), WearLerp(r0, r1, s) * 0.85f, WearLerp(r0, r1, s) * 0.85f),
                    q => c.RibCuff && q.Row >= q.Rows - 1 ? c.Trim : WearPattern(c.Pattern, c.Body, c.Trim, q), 0.5f, null, null, c.Inside);
            }
        }

        /// <summary>A point on the front of a top (for buttons, zips and plackets), lifted off the cloth.</summary>
        private static P3 WearFront(WearCut c, float s, float u, float lift = 0.003f)
        {
            WearSurface(c.Sec, c.Dip, c.Flat, s, u, true, out P3 p, out P3 n);
            return p + n * lift;
        }

        /// <summary>A line of points down the front of a top at across u, from s0 to s1.</summary>
        private static P3[] WearFrontLine(WearCut c, float u, float s0, float s1, int n, float lift = 0.003f)
        {
            var pts = new P3[n + 1];
            for (int i = 0; i <= n; i++) pts[i] = WearFront(c, WearLerp(s0, s1, (float)i / n), u, lift);
            return pts;
        }

        /// <summary>The s where the front of a top's neckline is lowest.</summary>
        private static float WearNeckS(WearCut c) => WearClamp(1f - c.NeckDip / c.H, 0f, 1f);

        /// <summary>A hood lying down behind the neck: the hood's back and its lining seen from the front.</summary>
        private static void WearHood(ItemMesh m, WearCut c)
        {
            float y = c.Y0 + c.H;
            m.Surface = c.Surface;
            Prim.Blob(m, Xf.Move(0f, y + 0.035f, -0.05f) * Xf.RotX(-18f), 0.145f, 0.12f, 0.075f, 0.8f, 0.8f, 14, c.Body);
            Prim.Blob(m, Xf.Move(0f, y + 0.03f, -0.012f) * Xf.RotX(-18f), 0.105f, 0.085f, 0.035f, 0.9f, 0.9f, 12, c.Inside);
        }

        /// <summary>
        /// A crew-neck T-shirt: P sleeve (0.5), pattern, print (1 = a plain block on the chest). Colours: cloth,
        /// rib (and pattern), print.
        /// </summary>
        private static void ClothTShirt(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#8E9AA6", "#6E7A86", "#E8E4DA", 0.5f);
            if (a.Flag("print")) c.Over = q => q.Front && Math.Abs(q.U) < 0.34f && q.S > 0.5f && q.S < 0.74f ? c.Detail : (Rgba?)null;
            WearTop(m, c);
        }

        /// <summary>
        /// A button-up shirt with a pointed collar, placket and chest pocket: P sleeve (1), pattern. Colours: cloth,
        /// collar and pocket (and pattern), buttons.
        /// </summary>
        private static void ClothShirt(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#C9D3DE", "#A9B6C4", "#F2F0EA", 1f);
            c.VNeck = true;
            c.NeckW = 0.06f;
            c.NeckDip = 0.09f;
            c.RibNeck = false;
            c.Inside = Mix(c.Body, Black, 0.45f);
            c.Over = q => q.Front && q.U > 0.26f && q.U < 0.6f && q.S > 0.6f && q.S < 0.76f ? Mix(c.Body, c.Trim, 0.55f) : (Rgba?)null;
            WearTop(m, c);
            float sn = WearNeckS(c);
            m.Surface = ItemSurface.Fabric;
            WearRibbon(m, Xf.Identity, WearFrontLine(c, 0f, 0.0f, sn, 10), P3.Right, 0.032f, 0.004f, Mix(c.Body, White, 0.12f));
            for (int i = 0; i < 6; i++)
            {
                float s = WearLerp(0.1f, sn - 0.03f, i / 5f);
                WearButton(m, WearFront(c, s, 0f, 0.006f), P3.Forward, 0.0065f, c.Detail);
            }
            WearCollar(m, c, Mix(c.Body, White, 0.1f), 0.075f);
        }

        /// <summary>Two collar points folded down over a V neckline, and the collar's stand behind the neck.</summary>
        private static void WearCollar(ItemMesh m, WearCut c, Rgba col, float size)
        {
            float y = c.Y0 + c.H, nw = c.NeckW;
            m.Surface = c.Surface;
            foreach (float side in new[] { -1f, 1f })
            {
                float[] outline =
                {
                    side * (nw + 0.022f), 0.012f, side * 0.004f, -c.NeckDip * 0.92f, side * (nw * 0.75f + size * 0.35f), -c.NeckDip * 0.5f - size * 0.55f,
                    side * (nw + 0.04f), -0.01f
                };
                Prim.Extrude(m, Xf.Move(0f, y, 0.012f) * Xf.RotX(-14f), outline, 0.007f, col, col.Darker(0.15f));
            }
            WearRibbon(m, Xf.Identity, WearArc(nw + 0.012f, 0.03f, y + 0.008f, 0f, 180f, 8, true), P3.Up, 0.03f, 0.005f, col.Darker(0.08f));
        }


        /// <summary>An arc of points in the XZ plane from degree a0 to a1 (0 = +X, 90 = −Z when <paramref name="back"/>).</summary>
        private static P3[] WearArc(float rx, float rz, float y, float a0, float a1, int n, bool back)
        {
            var pts = new P3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = (a0 + (a1 - a0) * i / n) * MathF.PI / 180f;
                pts[i] = new P3(rx * MathF.Cos(t), y, (back ? -rz : rz) * MathF.Sin(t));
            }
            return pts;
        }

        /// <summary>
        /// A knitted crew-neck sweater with ribbed neck, cuffs and hem: P sleeve (1), pattern, cable (1 = cable
        /// columns). Colours: yarn, rib (and pattern).
        /// </summary>
        private static void ClothSweater(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#5E6E58", "#4C5A47", "#D8D2C4", 1f);
            c.Surface = ItemSurface.Knit;
            c.RibHem = true;
            c.RibCuff = true;
            c.D = 0.072f;
            c.SleeveR = 0.074f;
            c.CuffR = 0.05f;
            bool cable = a.Flag("cable");
            Rgba shade = c.Body.Darker(0.1f);
            c.Over = q => c.Pattern == 0 && q.Front && (cable ? q.Col % 4 == 1 : (q.Col & 1) == 1) ? shade : (Rgba?)null;
            WearTop(m, c);
        }

        /// <summary>
        /// A hooded sweatshirt with a kangaroo pocket and drawstrings: P sleeve (1), pattern, zip (1 = zipped front).
        /// Colours: cloth, rib and pocket (and pattern), drawstrings and zip.
        /// </summary>
        private static void ClothHoodie(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#6F7378", "#5C6065", "#E6E1D6", 1f);
            c.RibHem = true;
            c.RibCuff = true;
            c.RibNeck = false;
            c.NeckW = 0.075f;
            c.NeckDip = 0.05f;
            c.D = 0.075f;
            c.SleeveR = 0.075f;
            bool zip = a.Flag("zip");
            Rgba pocket = c.Body.Darker(0.12f);
            c.Over = q =>
            {
                if (!q.Front || q.S < 0.1f || q.S > 0.38f) return null;
                float half = 0.5f - (q.S - 0.1f) * 0.55f;
                if (zip && Math.Abs(q.U) < 0.07f) return null;
                return Math.Abs(q.U) < half ? pocket : (Rgba?)null;
            };
            WearTop(m, c);
            WearHood(m, c);
            float y = c.Y0 + c.H - c.NeckDip;
            if (zip)
            {
                m.Surface = ItemSurface.Metal;
                WearRibbon(m, Xf.Identity, WearFrontLine(c, 0f, 0.02f, WearNeckS(c), 10), P3.Right, 0.012f, 0.004f, c.Detail);
            }
            m.Surface = ItemSurface.Fabric;
            foreach (float side in new[] { -1f, 1f })
            {
                P3 top = new P3(side * 0.04f, y + 0.005f, 0.04f);
                Prim.Tube(m, Xf.Identity, new[] { top, top + new P3(side * 0.006f, -0.08f, 0.012f), top + new P3(side * 0.004f, -0.16f, 0.01f) }, new[] { 0.0045f }, 5, c.Detail);
                Prim.Cylinder(m, Xf.Move(top + new P3(side * 0.004f, -0.185f, 0.01f)), 0.006f, 0.025f, 6, c.Detail.Darker(0.25f));
            }
        }

        /// <summary>
        /// A zipped jacket with a stand-up collar, slanted pockets and banded cuffs and hem: P sleeve (1), pattern,
        /// flags hood, leather. Colours: shell, bands and collar (and pattern), zip.
        /// </summary>
        private static void ClothJacket(ItemMesh m, ShapeArgs a)
        {
            bool leather = a.Flag("leather");
            WearCut c = WearCutOf(a, leather ? "#3B2A20" : "#4B5A44", leather ? "#2A1E17" : "#3B4836", leather ? "#C8CCD0" : "#B9BDC2", 1f);
            c.D = 0.08f;
            c.Shoulder = 0.225f;
            c.Chest = 0.26f;
            c.Hem = 0.25f;
            c.H = 0.68f;
            c.NeckW = 0.065f;
            c.NeckDip = 0.04f;
            c.RibNeck = false;
            c.RibHem = true;
            c.RibCuff = true;
            c.SleeveR = 0.078f;
            c.CuffR = 0.058f;
            Rgba pocket = c.Body.Darker(0.25f);
            c.Over = q =>
            {
                if (!q.Front) return null;
                float au = Math.Abs(q.U);
                float edge = 0.3f + (q.S - 0.18f) * 1.2f;
                return q.S > 0.18f && q.S < 0.42f && au > edge && au < edge + 0.1f ? pocket : (Rgba?)null;
            };
            WearTop(m, c);
            m.Surface = ItemSurface.Metal;
            WearRibbon(m, Xf.Identity, WearFrontLine(c, 0f, 0.0f, WearNeckS(c), 12, 0.004f), P3.Right, 0.012f, 0.004f, c.Detail);
            m.Surface = c.Surface;
            float y = c.Y0 + c.H;
            WearRibbon(m, Xf.Identity, WearArc(c.NeckW + 0.016f, 0.05f, y + 0.012f, -12f, 192f, 12, true), P3.Up, 0.045f, 0.008f, c.Trim);
            if (a.Flag("hood")) WearHood(m, c);
        }

        /// <summary>
        /// A long coat with lapels and a double row of buttons: P length (0.6: hip .. ankle), sleeve (1), pattern,
        /// flags hood, belt, leather. Colours: cloth, lapels and lining (and pattern), buttons and buckle.
        /// </summary>
        private static void ClothCoat(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#8A7458", "#6E5C46", "#2B2622", 1f);
            float length = WearP(a, "length", 0.6f, 0f, 1f);
            c.H = WearLerp(0.74f, 1.2f, length);
            c.RowSize = WearLerp(0.036f, 0.05f, length);
            c.WaistAt = 1f - 0.4f / c.H;
            c.ChestAt = 1f - 0.2f / c.H;
            c.Hem = 0.27f + 0.04f * length;
            c.Waist = 0.24f;
            c.Chest = 0.26f;
            c.Shoulder = 0.225f;
            c.D = 0.075f;
            c.VNeck = true;
            c.NeckW = 0.09f;
            c.NeckDip = 0.22f;
            c.RibNeck = false;
            c.SleeveR = 0.076f;
            c.CuffR = 0.06f;
            c.SleeveLong = 0.6f;
            c.Inside = Mix(c.Trim, Black, 0.35f);
            WearTop(m, c);
            float y = c.Y0 + c.H;
            m.Surface = c.Surface;
            Rgba lapel = c.Body.Darker(0.12f);
            foreach (float side in new[] { -1f, 1f })
            {
                float[] outline =
                {
                    side * (c.NeckW + 0.012f), 0.012f, side * 0.004f, -c.NeckDip, side * 0.05f, -c.NeckDip * 0.72f, side * (c.NeckW + 0.07f), -c.NeckDip * 0.42f,
                    side * (c.NeckW + 0.045f), -0.02f
                };
                Prim.Extrude(m, Xf.Move(0f, y, WearTorsoSec(c, 0.9f).Df * 0.55f) * Xf.RotX(-6f), outline, 0.008f, lapel, lapel.Darker(0.2f));
            }
            WearRibbon(m, Xf.Identity, WearArc(c.NeckW + 0.016f, 0.05f, y + 0.014f, -15f, 195f, 12, true), P3.Up, 0.05f, 0.008f, lapel);
            float sn = WearNeckS(c);
            float topW = WearTorsoSec(c, 0.5f).W;
            for (int i = 0; i < 3; i++)
            {
                float s = WearLerp(c.WaistAt - 0.06f, sn + 0.03f, i / 2f);
                foreach (float side in new[] { -1f, 1f }) WearButton(m, WearFront(c, s, side * 0.065f / topW, 0.004f), P3.Forward, 0.0095f, c.Detail);
            }
            if (a.Flag("belt"))
            {
                float s = c.WaistAt;
                var path = new P3[15];
                for (int i = 0; i <= 14; i++) path[i] = WearFront(c, s, -1f + 2f * i / 14f, 0.004f);
                m.Surface = c.Surface;
                WearRibbon(m, Xf.Identity, path, P3.Up, 0.045f, 0.006f, c.Body.Darker(0.08f));
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(WearFront(c, s, 0f, 0.008f)), 0.05f, 0.055f, 0.006f, c.Detail);
            }
            if (a.Flag("hood")) WearHood(m, c);
        }


        /// <summary>
        /// A sleeveless vest: P style (0 quilted puffer with zip, 1 hi-visibility safety vest, 2 buttoned waistcoat),
        /// pattern. Colours: cloth, quilting / reflective bands / back (and pattern), zip or buttons.
        /// </summary>
        private static void ClothVest(ItemMesh m, ShapeArgs a)
        {
            int style = (int)WearP(a, "style", 0f, 0f, 2f);
            WearCut c = style == 1 ? WearCutOf(a, "#E8742A", "#D9DCD8", "#5A5E62", 0f)
                : style == 2 ? WearCutOf(a, "#4A4A52", "#2E2E33", "#B8A26A", 0f) : WearCutOf(a, "#2F4A6B", "#263D58", "#C9CDD2", 0f);
            c.Sleeve = 0f;
            c.Shoulder = style == 2 ? 0.13f : 0.15f;
            c.Chest = 0.235f;
            c.ChestAt = 0.6f;
            c.H = style == 2 ? 0.56f : 0.6f;
            c.D = style == 0 ? 0.085f : 0.06f;
            c.VNeck = style != 0;
            c.NeckW = style == 0 ? 0.07f : 0.08f;
            c.NeckDip = style == 0 ? 0.045f : 0.2f;
            c.RibNeck = false;
            c.Inside = Mix(c.Body, Black, 0.6f);
            if (style == 0) c.Over = q => q.Row % 3 == 2 ? c.Trim : (Rgba?)null;
            if (style == 1) c.Over = q => (q.S > 0.26f && q.S < 0.36f) || (q.S > 0.48f && q.S < 0.58f) || (q.S > 0.58f && Math.Abs(Math.Abs(q.U) - 0.42f) < 0.1f) ? c.Trim : (Rgba?)null;
            WearTop(m, c);
            float sn = WearNeckS(c);
            if (style == 0)
            {
                m.Surface = ItemSurface.Metal;
                WearRibbon(m, Xf.Identity, WearFrontLine(c, 0f, 0f, sn, 12, 0.004f), P3.Right, 0.011f, 0.004f, c.Detail);
                m.Surface = c.Surface;
                WearRibbon(m, Xf.Identity, WearArc(c.NeckW + 0.016f, 0.05f, c.Y0 + c.H + 0.01f, -12f, 192f, 12, true), P3.Up, 0.04f, 0.01f, c.Body);
            }
            else if (style == 1)
            {
                m.Surface = ItemSurface.Plain;
                WearRibbon(m, Xf.Identity, WearFrontLine(c, 0f, 0f, sn, 8, 0.004f), P3.Right, 0.014f, 0.004f, c.Detail);
            }
            else
            {
                for (int i = 0; i < 5; i++) WearButton(m, WearFront(c, WearLerp(0.08f, sn - 0.02f, i / 4f), 0f, 0.004f), P3.Forward, 0.0075f, c.Detail);
                m.Surface = c.Surface;
                foreach (float side in new[] { -1f, 1f }) WearPatch(m, Xf.Identity, c.Sec, c.Dip, c.Flat, side * 0.35f, side * 0.72f, 0.3f, 0.36f, 0.003f, c.Trim);
            }
        }

        /// <summary>A sleeveless tank top with a scooped neck and narrow straps: P pattern. Colours: cloth, rib (and pattern).</summary>
        private static void ClothTankTop(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#E9E6DF", "#CFCAC0", "#8E9AA6", 0f);
            c.Sleeve = 0f;
            c.H = 0.62f;
            c.Shoulder = 0.12f;
            c.Chest = 0.225f;
            c.ChestAt = 0.6f;
            c.Hem = 0.235f;
            c.Waist = 0.215f;
            c.Drop = 0.015f;
            c.NeckW = 0.075f;
            c.NeckDip = 0.13f;
            c.D = 0.06f;
            WearTop(m, c);
        }

        /// <summary>
        /// A dress with a fitted waist and a flared skirt: P length (0.5: above the knee .. the ankle), sleeve (0.5),
        /// pattern, sash (1 = a sash at the waist). Colours: cloth, rib and sash (and pattern), detail.
        /// </summary>
        private static void ClothDress(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#8E4A5A", "#6E3A47", "#E8DCC8", 0.5f);
            float length = WearP(a, "length", 0.5f, 0f, 1f);
            c.H = WearLerp(0.82f, 1.3f, length);
            c.WaistAt = 1f - 0.37f / c.H;
            c.ChestAt = 1f - 0.2f / c.H;
            c.Hem = 0.27f + 0.08f * length;
            c.Waist = 0.15f;
            c.Chest = 0.19f;
            c.Shoulder = 0.17f;
            c.D = 0.06f;
            c.HemPuff = 0.6f;
            c.NeckW = 0.075f;
            c.NeckDip = 0.075f;
            c.SleeveR = 0.058f;
            WearTop(m, c);
            if (a.Flag("sash"))
            {
                var path = new P3[13];
                for (int i = 0; i <= 12; i++) path[i] = WearFront(c, c.WaistAt, -1f + 2f * i / 12f, 0.004f);
                m.Surface = ItemSurface.Fabric;
                WearRibbon(m, Xf.Identity, path, P3.Up, 0.04f, 0.006f, c.Trim);
            }
        }

        /// <summary>
        /// A bathrobe or kimono: long, wrapped, with a shawl collar, wide sleeves and a tied sash: P length (0.85),
        /// sleeve (1), pattern. Colours: cloth, collar band and sash (and pattern), detail.
        /// </summary>
        private static void ClothRobe(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#A3B1BC", "#7F8F9C", "#E0DCD2", 1f);
            float length = WearP(a, "length", 0.85f, 0f, 1f);
            c.H = WearLerp(0.85f, 1.3f, length);
            c.WaistAt = 1f - 0.42f / c.H;
            c.ChestAt = 1f - 0.2f / c.H;
            c.Hem = 0.27f;
            c.Waist = 0.24f;
            c.Chest = 0.26f;
            c.Shoulder = 0.23f;
            c.D = 0.08f;
            c.VNeck = true;
            c.NeckW = 0.08f;
            c.NeckDip = 0.3f;
            c.RibNeck = false;
            c.SleeveR = 0.08f;
            c.CuffR = 0.1f;
            c.RibCuff = true;
            c.Inside = Mix(c.Trim, Black, 0.3f);
            float topW = c.Shoulder;
            WearTop(m, c);
            // The wrapped front: a band down the overlap from the neck to the hem.
            float sn = WearNeckS(c);
            m.Surface = c.Surface;
            var band = new List<P3>();
            for (int i = 0; i <= 14; i++)
            {
                float s = WearLerp(1f, 0f, i / 14f);
                float u = s > sn ? WearLerp(0f, -c.NeckW / topW - 0.05f, (s - sn) / (1f - sn)) : WearLerp(0.1f, 0f, (sn - s) / sn);
                band.Add(WearFront(c, s, u, 0.004f));
            }
            WearRibbon(m, Xf.Identity, band.ToArray(), P3.Right, 0.05f, 0.006f, c.Trim);
            var other = new List<P3>();
            for (int i = 0; i <= 6; i++)
            {
                float s = WearLerp(1f, sn, i / 6f);
                other.Add(WearFront(c, s, WearLerp(c.NeckW / topW + 0.05f, 0.02f, i / 6f), 0.004f));
            }
            WearRibbon(m, Xf.Identity, other.ToArray(), P3.Right, 0.05f, 0.006f, c.Trim);
            var sash = new P3[13];
            for (int i = 0; i <= 12; i++) sash[i] = WearFront(c, c.WaistAt, -1f + 2f * i / 12f, 0.008f);
            WearRibbon(m, Xf.Identity, sash, P3.Up, 0.05f, 0.008f, c.Trim);
            P3 knot = WearFront(c, c.WaistAt, 0.35f, 0.02f);
            Prim.Blob(m, Xf.Move(knot), 0.026f, 0.024f, 0.016f, 0.7f, 0.7f, 10, c.Trim);
            WearRibbon(m, Xf.Identity, new[] { knot, knot + new P3(0.02f, -0.12f, 0.01f), knot + new P3(0.035f, -0.24f, 0.006f) }, P3.Right, 0.045f, 0.006f, c.Trim);
            WearRibbon(m, Xf.Identity, new[] { knot, knot + new P3(-0.01f, -0.13f, 0.012f), knot + new P3(-0.004f, -0.27f, 0.008f) }, P3.Right, 0.045f, 0.006f, c.Trim);
        }

        /// <summary>
        /// A poncho: a broad cape falling from the shoulders to a pointed hem, with a neck opening and an optional hood
        /// lying back: P pattern, hood (1; 0 = a corded neck opening), flag plastic (rain poncho). Colours: cloth, hem band and lining (and pattern), detail.
        /// </summary>
        private static void ClothPoncho(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#5B6B45", "#46553A", "#C9C3B0", 0f);
            if (a.Flag("plastic")) c.Surface = ItemSurface.Plain;
            float h = 0.7f;
            Func<float, WearSec> sec = s =>
            {
                float w = 0.1f + 0.4f * MathF.Sqrt(Math.Max(0f, 1f - MathF.Pow(s, 2.6f)));
                float d = 0.1f * MathF.Sqrt(Math.Max(0f, 1f - MathF.Pow(s, 4f))) + 0.002f;
                return new WearSec(0f, s * h, w, d, d * 0.7f);
            };
            WearDip dip = (s, u, front) =>
            {
                float y = -0.24f * (1f - Math.Abs(u)) * (1f - s) * (1f - s);
                float k = Math.Abs(u) * 0.1f / 0.075f;
                if (front && k < 1f) y -= 0.06f * MathF.Sqrt(1f - k * k) * WearClamp(1f - (1f - s) * h / 0.1f, 0f, 1f);
                return y;
            };
            m.Surface = c.Surface;
            WearLoft(m, Xf.Identity, 22, 16, sec, q => q.Row < 1 ? c.Trim : WearPattern(c.Pattern, c.Body, c.Trim, q), 0.4f, dip, c.Inside, null, c.Inside);
            if (a.P("hood", 1f) > 0.5f)
            {
                m.Surface = c.Surface;
                // The hood is up, peaked, with the dark face opening in front.
                Prim.Blob(m, Xf.Move(0f, h + 0.1f, -0.015f) * Xf.RotX(-8f), 0.12f, 0.155f, 0.12f, 0.85f, 0.9f, 16, c.Body,
                    u => u.Y < -0.6f ? c.Body.Darker(0.08f) : c.Body);
                Prim.Blob(m, Xf.Move(0f, h + 0.085f, 0.08f) * Xf.RotX(-8f), 0.078f, 0.1f, 0.035f, 0.9f, 0.9f, 14, Mix(c.Body, Black, 0.75f));
            }
            else
            {
                var ring = new List<P3>();
                for (int i = 0; i <= 10; i++) ring.Add(WearPoint(sec, dip, 0.4f, 1f, -0.7f + 1.4f * i / 10f, true) + new P3(0f, 0.004f, 0.006f));
                m.Surface = ItemSurface.Fabric;
                Prim.Tube(m, Xf.Identity, ring.ToArray(), new[] { 0.008f }, 6, c.Trim);
            }
        }

        /// <summary>
        /// A bib apron with a neck strap, waist ties and a front pocket: P pattern. Colours: cloth, straps and
        /// binding (and pattern), pocket.
        /// </summary>
        private static void ClothApron(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#D9D2C3"), trim = a.C(1, "#7A5C40"), pocket = a.C(2, "#C9C0AE");
            int pattern = WearPatternOf(a);
            float h = 0.86f, waist = 0.5f;
            Func<float, WearSec> sec = s =>
            {
                float w = s < waist ? WearLerp(0.27f, 0.26f, s / waist) : WearLerp(0.26f, 0.14f, WearSmooth(waist, waist + 0.18f, s));
                float d = 0.018f * (s > 0.97f ? (1f - s) / 0.03f : 1f) + 0.004f;
                return new WearSec(0f, s * h, w, d, 0.004f);
            };
            m.Surface = ItemSurface.Fabric;
            WearLoft(m, Xf.Identity, 22, 14, sec, q =>
            {
                if (q.Front && q.S > 0.18f && q.S < 0.36f && Math.Abs(q.U) < 0.5f) return pocket;
                if (q.Row == q.Rows - 1 || q.Row == 0) return trim;
                return WearPattern(pattern, body, trim, q);
            }, 0.25f);
            // Neck strap looping up and back, waist ties hanging from the sides.
            WearRibbon(m, Xf.Identity, new[]
            {
                new P3(-0.12f, h - 0.01f, 0.004f), new P3(-0.1f, h + 0.1f, -0.02f), new P3(-0.04f, h + 0.17f, -0.06f), new P3(0.04f, h + 0.17f, -0.06f),
                new P3(0.1f, h + 0.1f, -0.02f), new P3(0.12f, h - 0.01f, 0.004f)
            }, P3.Forward, 0.022f, 0.004f, trim);
            foreach (float side in new[] { -1f, 1f })
                WearRibbon(m, Xf.Identity, new[]
                {
                    new P3(side * 0.25f, h * waist, 0.005f), new P3(side * 0.31f, h * waist - 0.02f, 0.01f), new P3(side * 0.34f, h * waist - 0.12f, 0.012f),
                    new P3(side * 0.33f, h * waist - 0.24f, 0.012f)
                }, P3.Forward, 0.024f, 0.004f, trim);
        }

        /// <summary>
        /// A plate-carrier body armour vest with front plate, webbing rows and magazine pouches: P pouches (3, 0..4),
        /// pattern. Colours: shell, webbing and straps (and pattern), buckles.
        /// </summary>
        private static void ClothArmorVest(ItemMesh m, ShapeArgs a)
        {
            WearCut c = WearCutOf(a, "#4A5138", "#363C29", "#1E1E1E", 0f);
            c.Sleeve = 0f;
            c.H = 0.52f;
            c.Hem = 0.215f;
            c.Waist = 0.215f;
            c.Chest = 0.225f;
            c.ChestAt = 0.62f;
            c.Shoulder = 0.15f;
            c.D = 0.1f;
            c.Flat = 0.22f;
            c.NeckW = 0.085f;
            c.NeckDip = 0.08f;
            c.RibNeck = false;
            c.Drop = 0.02f;
            c.Inside = Mix(c.Body, Black, 0.6f);
            c.Over = q => !q.Front && q.Row % 3 == 1 ? c.Trim : (Rgba?)null;
            WearTop(m, c);
            m.Surface = ItemSurface.Fabric;
            // Webbing rows across the front plate.
            for (int i = 0; i < 3; i++)
            {
                float s = 0.14f + 0.09f * i;
                WearPatch(m, Xf.Identity, c.Sec, c.Dip, c.Flat, -0.86f, 0.86f, s, s + 0.035f, 0.004f, c.Trim, 6, 1);
            }
            int pouches = (int)WearP(a, "pouches", 3f, 0f, 4f);
            for (int i = 0; i < pouches; i++)
            {
                float u = pouches == 1 ? 0f : WearLerp(-0.55f, 0.55f, i / (float)(pouches - 1));
                P3 p = WearFront(c, 0.3f, u, 0.03f);
                Prim.RoundBox(m, Xf.Move(p), 0.075f, 0.13f, 0.045f, 0.25f, WearPattern(c.Pattern, c.Body, c.Trim, new WearSpot { P = p, Row = i, Col = i }).Darker(0.05f), 10);
                Prim.Box(m, Xf.Move(p + new P3(0f, 0.045f, 0.024f)), 0.078f, 0.04f, 0.006f, c.Body.Darker(0.12f));
            }
            // Shoulder straps and a buckle at each side.
            foreach (float side in new[] { -1f, 1f })
            {
                WearPatch(m, Xf.Identity, c.Sec, c.Dip, c.Flat, side * 0.62f, side * 0.86f, 0.62f, 1f, 0.005f, c.Trim, 2, 4);
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, Xf.Move(WearFront(c, 0.45f, side * 0.93f, 0.01f)), 0.03f, 0.04f, 0.012f, c.Detail);
                m.Surface = ItemSurface.Fabric;
            }
        }

        /// <summary>Trousers as built by <see cref="WearTrousers"/>: the hip block's sections and where the waist is.</summary>
        private sealed class WearLegs
        {
            public Func<float, WearSec> Hip;
            public float WaistY, CrotchY, Flat = 0.45f;
            public Rgba Body, Trim, Detail, Inside;
            public int Pattern;
        }

        /// <summary>
        /// Trousers standing on their hems: two leg tubes (open hems) and a hip block whose top is the waist opening,
        /// with a band of <paramref name="band"/> rows in the trim colour.
        /// </summary>
        private static WearLegs WearTrousers(ItemMesh m, ShapeArgs a, string body, string trim, string detail, float legLen, float hipH,
            float thigh, float hem, int band, ItemSurface surface, float rowSize = 0.032f)
        {
            var w = new WearLegs
            {
                Body = a.C(0, body),
                Trim = a.C(1, trim),
                Detail = a.C(2, detail),
                Pattern = WearPatternOf(a),
                CrotchY = legLen,
                WaistY = legLen + hipH
            };
            w.Inside = w.Body.Darker(0.5f);
            float y0 = legLen - 0.05f, hh = w.WaistY - y0;
            w.Hip = s =>
            {
                s = WearClamp(s, 0f, 1f);
                float d = WearLerp(0.035f, 0.072f, WearSmooth(0f, 0.35f, s)) - 0.012f * WearSmooth(0.6f, 1f, s);
                return new WearSec(0f, y0 + s * hh, WearLerp(0.205f, 0.19f, s), d, d);
            };
            m.Surface = surface;
            int hipRows = (int)WearClamp(MathF.Round(hh / (rowSize * 0.94f)), 4f, 14f);
            WearLoft(m, Xf.Identity, hipRows, 14, w.Hip, q => q.Row >= q.Rows - band ? w.Trim : WearPattern(w.Pattern, w.Body, w.Trim, q), w.Flat, null, null, w.Inside);
            int legRows = (int)WearClamp(MathF.Round((legLen + 0.07f) / (rowSize * 1.06f)), 3f, 24f);
            foreach (float side in new[] { -1f, 1f })
            {
                Func<float, WearSec> leg = s =>
                {
                    float r = WearLerp(hem, thigh, MathF.Pow(WearClamp(s, 0f, 1f), 0.8f));
                    return new WearSec(side * WearLerp(0.1f + Math.Max(0f, hem - 0.09f) * 0.6f, 0.205f - thigh, s), s * (legLen + 0.07f), r, r * 0.75f, r * 0.75f);
                };
                WearLoft(m, Xf.Identity, legRows, 8, leg, q => WearPattern(w.Pattern, w.Body, w.Trim, q), 0.5f, null, w.Inside);
            }
            return w;
        }

        /// <summary>The fly, waist button, belt loops and front pocket openings of trousers.</summary>
        private static void WearTrouserDetails(ItemMesh m, WearLegs w, bool fly, bool loops)
        {
            Rgba seam = w.Trim.Darker(0.3f);
            m.Surface = ItemSurface.Fabric;
            float sw = WearClamp(1f - 0.03f / (w.WaistY - w.CrotchY + 0.05f), 0f, 1f);
            if (fly)
            {
                var line = new List<P3>();
                for (int i = 0; i <= 6; i++)
                {
                    float s = WearLerp(sw - 0.02f, 0.28f, i / 6f);
                    float u = i < 5 ? 0.12f : WearLerp(0.12f, 0.02f, (i - 4) / 2f);
                    WearSurface(w.Hip, null, w.Flat, s, u, true, out P3 p, out P3 n);
                    line.Add(p + n * 0.003f);
                }
                WearRibbon(m, Xf.Identity, line.ToArray(), P3.Right, 0.006f, 0.003f, seam);
                WearSurface(w.Hip, null, w.Flat, (sw + 1f) * 0.5f, 0f, true, out P3 bp, out P3 bn);
                m.Surface = ItemSurface.Metal;
                WearButton(m, bp + bn * 0.004f, bn, 0.009f, w.Detail);
            }
            m.Surface = ItemSurface.Fabric;
            foreach (float side in new[] { -1f, 1f })
            {
                var pocket = new List<P3>();
                for (int i = 0; i <= 5; i++)
                {
                    float t = i / 5f;
                    WearSurface(w.Hip, null, w.Flat, WearLerp(sw, 0.45f, MathF.Sqrt(t)), side * WearLerp(0.45f, 0.93f, t), true, out P3 p, out P3 n);
                    pocket.Add(p + n * 0.003f);
                }
                WearRibbon(m, Xf.Identity, pocket.ToArray(), P3.Up, 0.006f, 0.003f, seam);
                if (!loops) continue;
                foreach (float u in new[] { 0.42f, 0.86f })
                {
                    WearSurface(w.Hip, null, w.Flat, (sw + 1f) * 0.5f, side * u, true, out P3 p, out P3 n);
                    Prim.Box(m, Xf.Move(p + n * 0.004f), 0.011f, 0.04f, 0.005f, w.Trim.Darker(0.1f));
                }
            }
        }

        /// <summary>
        /// Long trousers (jeans, slacks, cargo): P length (1: capri .. full), pattern, flags cargo (thigh pockets), leather.
        /// Colours: cloth, waistband (and pattern), button.
        /// </summary>
        private static void ClothPants(ItemMesh m, ShapeArgs a)
        {
            float length = WearP(a, "length", 1f, 0f, 1f);
            WearLegs w = WearTrousers(m, a, "#3F5A7A", "#34495F", "#C2A15A", WearLerp(0.32f, 0.76f, length), 0.27f, 0.115f, 0.088f, 2,
                a.Flag("leather") ? ItemSurface.Leather : ItemSurface.Fabric);
            WearTrouserDetails(m, w, true, true);
            if (!a.Flag("cargo")) return;
            m.Surface = ItemSurface.Fabric;
            foreach (float side in new[] { -1f, 1f })
            {
                float y = w.CrotchY * 0.62f;
                Rgba pc = WearPattern(w.Pattern, w.Body, w.Trim, new WearSpot { P = new P3(side, y, 0f), Row = 0, Col = side > 0 ? 0 : 2 });
                Prim.RoundBox(m, Xf.Move(side * 0.19f, y, 0.0f) * Xf.RotY(side * 70f), 0.13f, 0.15f, 0.03f, 0.2f, pc.Darker(0.06f), 10);
                Prim.Box(m, Xf.Move(side * 0.2f, y + 0.07f, 0f) * Xf.RotY(side * 70f), 0.135f, 0.04f, 0.036f, pc.Darker(0.15f));
            }
        }

        /// <summary>Shorts: P length (0.5: short .. knee), pattern. Colours: cloth, waistband (and pattern), button.</summary>
        private static void ClothShorts(ItemMesh m, ShapeArgs a)
        {
            float length = WearP(a, "length", 0.5f, 0f, 1f);
            WearLegs w = WearTrousers(m, a, "#B8A47E", "#9C8A66", "#C2A15A", WearLerp(0.1f, 0.3f, length), 0.27f, 0.125f, 0.122f, 2, ItemSurface.Fabric);
            WearTrouserDetails(m, w, true, true);
        }

        /// <summary>Boxer briefs with a wide elastic waistband: P pattern. Colours: cloth, waistband (and pattern), detail.</summary>
        private static void ClothUnderwear(ItemMesh m, ShapeArgs a)
        {
            WearLegs w = WearTrousers(m, a, "#3B4A5C", "#D8D8D8", "#3B4A5C", 0.08f, 0.2f, 0.112f, 0.105f, 3, ItemSurface.Knit);
            m.Surface = ItemSurface.Knit;
            var seam = new List<P3>();
            for (int i = 0; i <= 5; i++)
            {
                WearSurface(w.Hip, null, w.Flat, WearLerp(0.7f, 0.18f, i / 5f), WearLerp(0.0f, 0.06f, i / 5f), true, out P3 p, out P3 n);
                seam.Add(p + n * 0.003f);
            }
            WearRibbon(m, Xf.Identity, seam.ToArray(), P3.Right, 0.005f, 0.003f, w.Body.Darker(0.3f));
        }

        /// <summary>
        /// A skirt: P length (0.45: mini .. ankle), pattern, pleats (1 = pleated). Colours: cloth, waistband (and
        /// pattern), button.
        /// </summary>
        private static void ClothSkirt(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#4A4F6A"), trim = a.C(1, "#383C52"), detail = a.C(2, "#C2A15A");
            int pattern = WearPatternOf(a);
            float length = WearP(a, "length", 0.45f, 0f, 1f), h = WearLerp(0.34f, 0.95f, length);
            bool pleats = a.Flag("pleats");
            Func<float, WearSec> sec = s =>
            {
                float t = WearSmooth(0f, 1f, s);
                float d = WearLerp(0.085f + 0.03f * length, 0.05f, t);
                return new WearSec(0f, s * h, WearLerp(0.27f + 0.06f * length, 0.17f, MathF.Pow(s, 0.9f)), d, d);
            };
            m.Surface = ItemSurface.Fabric;
            int rows = (int)WearClamp(MathF.Round(h / 0.032f), 8f, 26f);
            WearLoft(m, Xf.Identity, rows, 16, sec, q =>
            {
                if (q.Row >= q.Rows - 2) return trim;
                Rgba c = WearPattern(pattern, body, trim, q);
                return pleats && (q.Col & 1) == 1 ? c.Darker(0.14f) : c;
            }, 0.5f, null, body.Darker(0.5f), body.Darker(0.5f));
            WearSurface(sec, null, 0.5f, 1f - 1f / rows, 0.15f, true, out P3 p, out P3 n);
            WearButton(m, p + n * 0.004f, n, 0.009f, detail);
        }

        /// <summary>
        /// Bib overalls: trousers with a bib, a bib pocket and shoulder straps buckled at the bib: P length (1), pattern.
        /// Colours: denim, straps and pocket (and pattern), buckles.
        /// </summary>
        private static void ClothOveralls(ItemMesh m, ShapeArgs a)
        {
            float length = WearP(a, "length", 1f, 0f, 1f);
            WearLegs w = WearTrousers(m, a, "#41597A", "#33475F", "#C2A15A", WearLerp(0.32f, 0.76f, length), 0.24f, 0.12f, 0.095f, 1, ItemSurface.Fabric);
            WearTrouserDetails(m, w, false, false);
            float y0 = w.WaistY - 0.04f, bh = 0.27f;
            Func<float, WearSec> bib = s =>
            {
                float d = WearLerp(0.06f, 0.035f, s) * (s > 0.9f ? MathF.Sqrt(Math.Max(0f, (1f - s) / 0.1f)) : 1f);
                return new WearSec(0f, y0 + s * bh, WearLerp(0.16f, 0.14f, s), d, 0.01f);
            };
            m.Surface = ItemSurface.Fabric;
            WearLoft(m, Xf.Identity, 8, 10, bib, q => q.Front && q.S > 0.45f && q.S < 0.8f && Math.Abs(q.U) < 0.55f ? w.Trim : WearPattern(w.Pattern, w.Body, w.Trim, q), 0.3f);
            float top = y0 + bh;
            foreach (float side in new[] { -1f, 1f })
            {
                WearRibbon(m, Xf.Identity, new[]
                {
                    new P3(side * 0.11f, top - 0.03f, 0.03f), new P3(side * 0.12f, top + 0.08f, 0.02f), new P3(side * 0.13f, top + 0.15f, -0.03f),
                    new P3(side * 0.12f, top + 0.12f, -0.08f), new P3(side * 0.08f, top - 0.02f, -0.07f), new P3(side * 0.02f, w.WaistY - 0.02f, -0.06f)
                }, P3.Right, 0.04f, 0.005f, w.Trim);
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(side * 0.11f, top - 0.02f, 0.034f), 0.05f, 0.04f, 0.008f, w.Detail);
                WearButton(m, new P3(side * 0.15f, w.WaistY - 0.06f, 0.06f), P3.Forward, 0.01f, w.Detail);
                m.Surface = ItemSurface.Fabric;
            }
        }

        /// <summary>
        /// A one-piece coverall with long sleeves, a collar, a full zip and a belt: P sleeve (1), pattern. Colours:
        /// cloth, collar and belt (and pattern), zip.
        /// </summary>
        private static void ClothJumpsuit(ItemMesh m, ShapeArgs a)
        {
            WearLegs w = WearTrousers(m, a, "#4A5D73", "#3B4B5E", "#C9CDD2", 0.74f, 0.24f, 0.118f, 0.09f, 0, ItemSurface.Fabric, 0.056f);
            WearCut c = WearCutOf(a, "#4A5D73", "#3B4B5E", "#C9CDD2", 1f);
            c.RowSize = 0.046f;
            c.Y0 = w.WaistY - 0.12f;
            c.H = 0.6f;
            c.Hem = 0.21f;
            c.Waist = 0.22f;
            c.WaistAt = 0.2f;
            c.NeckW = 0.065f;
            c.NeckDip = 0.07f;
            c.VNeck = true;
            c.RibNeck = false;
            c.D = 0.07f;
            WearTop(m, c);
            m.Surface = ItemSurface.Metal;
            var zip = new List<P3>();
            zip.AddRange(WearFrontLine(c, 0f, WearNeckS(c), 0.25f, 6, 0.004f));
            for (int i = 0; i <= 4; i++)
            {
                WearSurface(w.Hip, null, w.Flat, WearLerp(0.9f, 0.4f, i / 4f), 0f, true, out P3 p, out P3 n);
                zip.Add(p + n * 0.004f);
            }
            WearRibbon(m, Xf.Identity, zip.ToArray(), P3.Right, 0.011f, 0.004f, c.Detail);
            m.Surface = ItemSurface.Fabric;
            var belt = new P3[13];
            for (int i = 0; i <= 12; i++)
            {
                WearSurface(w.Hip, null, w.Flat, 0.86f, -1f + 2f * i / 12f, true, out P3 p, out P3 n);
                belt[i] = p + n * 0.006f;
            }
            WearRibbon(m, Xf.Identity, belt, P3.Up, 0.04f, 0.006f, c.Trim);
            WearCollar(m, c, c.Trim, 0.06f);
        }

        /// <summary>A footprint outline (x, z pairs; heel at −x, toe at +x) of length <paramref name="l"/> and width <paramref name="w"/>.</summary>
        private static float[] WearFootprint(float l, float w, int n = 12)
        {
            var xy = new float[n * 4];
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                float hw = w * 0.5f * MathF.Pow(MathF.Sin(MathF.PI * t), 0.38f) * (0.8f + 0.2f * WearSmooth(0.15f, 0.65f, t));
                float x = -l * 0.5f + l * t;
                xy[2 * i] = x;
                xy[2 * i + 1] = hw;
                xy[4 * n - 2 - 2 * i] = x;
                xy[4 * n - 1 - 2 * i] = -hw * 0.94f;
            }
            return xy;
        }

        /// <summary>A sole lying on y = 0 under the footprint, <paramref name="t"/> thick.</summary>
        private static void WearSole(ItemMesh m, Xf xf, float l, float w, float t, Rgba top, Rgba side)
        {
            m.Surface = ItemSurface.Rubber;
            Prim.Extrude(m, xf * Xf.Move(0f, t * 0.5f, 0f) * Xf.RotX(90f), WearFootprint(l, w), t, top, side);
        }

        /// <summary>
        /// One shoe or boot, toe towards +X: sole, upper, heel counter, tongue, laces and the dark opening;
        /// <paramref name="shaft"/> &gt; 0 adds a boot shaft that high.
        /// </summary>
        private static void WearShoe(ItemMesh m, Xf xf, float shaft, Rgba upper, Rgba sole, Rgba lace, ItemSurface surface, bool toeCap)
        {
            float l = 0.28f, w = 0.1f, st = shaft > 0f ? 0.03f : 0.024f;
            WearSole(m, xf, l, w, st, sole.Darker(0.1f), sole);
            if (shaft > 0f)
            {
                m.Surface = ItemSurface.Rubber;
                Prim.Box(m, xf * Xf.Move(-0.095f, -0.004f + 0.012f, 0f), 0.075f, 0.024f, 0.082f, sole.Darker(0.15f));
            }
            m.Surface = surface;
            Rgba cap = toeCap ? sole : upper;
            Prim.Blob(m, xf * Xf.Move(0.005f, st + 0.028f, 0f), 0.132f, 0.048f, 0.046f, 0.75f, 0.7f, 18, upper,
                u => u.X > 0.66f && u.Y < 0.2f ? cap : u.Y < -0.55f ? Mix(upper, sole, 0.5f) : upper);
            Prim.Blob(m, xf * Xf.Move(-0.082f, st + 0.058f, 0f), 0.058f, 0.05f, 0.046f, 0.8f, 0.8f, 14, upper);
            Prim.Blob(m, xf * Xf.Move(-0.01f, st + 0.06f, 0f) * Xf.RotZ(14f), 0.07f, 0.035f, 0.034f, 0.8f, 0.8f, 12, upper.Darker(0.06f));
            float topY = st + 0.1f;
            if (shaft > 0f)
            {
                Func<float, WearSec> sec = s => new WearSec(0f, st + 0.04f + s * shaft, WearLerp(0.056f, 0.052f, s), 0.05f, 0.05f);
                WearLoft(m, xf * Xf.Move(-0.06f, 0f, 0f), (int)WearClamp(shaft / 0.03f, 3f, 10f), 10, sec,
                    q => q.Row >= q.Rows - 1 ? upper.Darker(0.25f) : upper, 0.55f, null, null, Black);
                topY = st + 0.04f + shaft;
                m.Surface = ItemSurface.Fabric;
                int n = (int)WearClamp(shaft / 0.03f, 2f, 8f);
                for (int i = 0; i < n; i++)
                {
                    float y = st + 0.075f + (topY - st - 0.1f) * i / Math.Max(1, n - 1);
                    Prim.Box(m, xf * Xf.Move(-0.006f, y, 0f) * Xf.RotX(i % 2 == 0 ? 20f : -20f), 0.006f, 0.005f, 0.05f, lace);
                }
            }
            else
            {
                m.Surface = ItemSurface.Plain;
                Prim.Blob(m, xf * Xf.Move(-0.075f, st + 0.102f, 0f) * Xf.RotZ(-8f), 0.045f, 0.006f, 0.034f, 0.8f, 0.8f, 12, Black);
            }
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                Prim.Box(m, xf * Xf.Move(WearLerp(0.045f, -0.025f, t), st + WearLerp(0.065f, 0.092f, t), 0f) * Xf.RotZ(20f), 0.007f, 0.005f, 0.056f, lace);
            }
        }

        /// <summary>Places a pair side by side: the right one in front, the left behind, both toes towards +X.</summary>
        private static Xf WearPairAt(int i, float dz, float dx) => i == 0 ? Xf.Move(0f, 0f, dz) : Xf.Move(dx, 0f, -dz);

        /// <summary>A pair of trainers: flag leather (leather shoes, no toe cap). Colours: upper, sole and toe cap, laces.</summary>
        private static void ClothShoes(ItemMesh m, ShapeArgs a)
        {
            Rgba upper = a.C(0, "#3E4C5E"), sole = a.C(1, "#ECEAE4"), lace = a.C(2, "#F2F0EA");
            bool leather = a.Flag("leather");
            for (int i = 0; i < 2; i++) WearShoe(m, WearPairAt(i, 0.065f, 0.07f), 0f, upper, sole, lace, leather ? ItemSurface.Leather : ItemSurface.Fabric, !leather);
        }

        /// <summary>A pair of laced boots: P h (shaft height, 0.15; 0.05..0.35), flag rubber (wellingtons). Colours: leather, sole, laces.</summary>
        private static void ClothBoots(ItemMesh m, ShapeArgs a)
        {
            Rgba upper = a.C(0, "#5A4130"), sole = a.C(1, "#1F1B18"), lace = a.C(2, "#2B2118");
            float h = WearP(a, "h", 0.15f, 0.05f, 0.35f);
            for (int i = 0; i < 2; i++) WearShoe(m, WearPairAt(i, 0.06f, 0.05f), h, upper, sole, lace, a.Flag("rubber") ? ItemSurface.Rubber : ItemSurface.Leather, false);
        }

        /// <summary>A pair of strap sandals: P (none). Colours: straps, sole, buckle.</summary>
        private static void ClothSandals(ItemMesh m, ShapeArgs a)
        {
            Rgba strap = a.C(0, "#6B4A2E"), sole = a.C(1, "#3A2E24"), buckle = a.C(2, "#B8A26A");
            for (int i = 0; i < 2; i++)
            {
                Xf xf = WearPairAt(i, 0.06f, 0.05f);
                WearSole(m, xf, 0.27f, 0.1f, 0.022f, Mix(strap, White, 0.3f), sole);
                m.Surface = ItemSurface.Leather;
                foreach (float x in new[] { 0.06f, -0.005f })
                {
                    var arc = new P3[9];
                    for (int k = 0; k <= 8; k++)
                    {
                        float t = MathF.PI * k / 8f;
                        arc[k] = new P3(x, 0.022f + 0.04f * MathF.Sin(t), 0.047f * MathF.Cos(t));
                    }
                    WearRibbon(m, xf, arc, P3.Right, 0.022f, 0.004f, strap);
                }
                var ankle = new P3[11];
                for (int k = 0; k <= 10; k++)
                {
                    float t = MathF.PI * (0.5f + k / 10f);
                    ankle[k] = new P3(-0.075f + 0.05f * MathF.Cos(t), 0.075f, 0.045f * MathF.Sin(t));
                }
                WearRibbon(m, xf, ankle, P3.Up, 0.016f, 0.004f, strap);
                WearRibbon(m, xf, new[] { new P3(-0.075f, 0.022f, 0.044f), new P3(-0.075f, 0.075f, 0.046f) }, P3.Right, 0.014f, 0.004f, strap);
                WearRibbon(m, xf, new[] { new P3(-0.075f, 0.022f, -0.044f), new P3(-0.075f, 0.075f, -0.046f) }, P3.Right, 0.014f, 0.004f, strap);
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, xf * Xf.Move(-0.075f, 0.075f, 0.049f), 0.02f, 0.02f, 0.004f, buckle);
            }
        }

        /// <summary>
        /// A pair of socks lying side by side, toes to the right: P h (leg height, 0.24; 0.08..0.5), pattern. Colours:
        /// knit, cuff stripes, heel and toe (and pattern), detail.
        /// </summary>
        private static void ClothSocks(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#D8D2C4"), trim = a.C(1, "#9A3B3B");
            int pattern = WearPatternOf(a);
            float h = WearP(a, "h", 0.24f, 0.08f, 0.5f);
            for (int i = 0; i < 2; i++)
            {
                Xf xf = i == 0 ? Xf.Move(-0.02f, 0f, 0.012f) : Xf.Move(0.03f, 0.03f, -0.012f);
                m.Surface = ItemSurface.Knit;
                int rows = (int)WearClamp(h / 0.022f, 4f, 22f);
                WearLoft(m, xf, rows, 8, s => new WearSec(0f, 0.035f + s * h, 0.044f, 0.012f, 0.012f), q =>
                {
                    int top = q.Rows - 1 - q.Row;
                    if (top == 0 || top == 2) return trim;
                    if (top < 4) return body;
                    return WearPattern(pattern, body, trim, q);
                }, 0.4f, null, null, body.Darker(0.45f));
                Prim.Blob(m, xf * Xf.Move(0.07f, 0.038f, 0f), 0.112f, 0.039f, 0.013f, 0.7f, 0.6f, 18, body,
                    u => u.X > 0.66f || (u.X < -0.55f && u.Y < 0.2f) ? trim : pattern == 1 && ((int)MathF.Floor((u.X + 1f) * 4f) & 1) == 1 ? trim : body);
            }
        }

        /// <summary>A pair of work gloves seen from the back, fingers up: P leather (1; 0 = cloth). Colours: glove, cuff, strap.</summary>
        private static void ClothGloves(ItemMesh m, ShapeArgs a)
        {
            bool leather = a.P("leather", 1f) > 0.5f;
            Rgba body = a.C(0, "#B08A5A"), cuff = a.C(1, "#6B5236"), strap = a.C(2, "#4A3A28");
            ItemSurface surface = leather ? ItemSurface.Leather : ItemSurface.Fabric;
            for (int i = 0; i < 2; i++)
            {
                Xf xf = i == 0 ? Xf.Move(0.08f, 0f, 0f) : Xf.Move(-0.08f, 0f, 0f) * Xf.Scale(-1f, 1f, 1f);
                m.Surface = ItemSurface.Fabric;
                WearLoft(m, xf, 4, 8, s => new WearSec(0f, s * 0.07f, WearLerp(0.052f, 0.046f, s), 0.024f, 0.024f), q => cuff, 0.5f, null, cuff.Darker(0.5f));
                m.Surface = surface;
                Prim.RoundBox(m, xf * Xf.Move(0f, 0.115f, 0f), 0.088f, 0.1f, 0.03f, 0.55f, body, 14);
                float[] fx = { 0.031f, 0.011f, -0.01f, -0.03f };
                float[] fl = { 0.072f, 0.082f, 0.077f, 0.06f };
                for (int k = 0; k < 4; k++)
                {
                    P3 root = new P3(fx[k], 0.155f, 0f);
                    float tilt = (k - 1.5f) * 0.012f;
                    Prim.Tube(m, xf, new[] { root, root + new P3(-tilt * fl[k], fl[k] * 0.5f, 0f), root + new P3(-tilt * 2f * fl[k], fl[k] * 0.92f, 0f), root + new P3(-tilt * 2f * fl[k], fl[k], 0f) },
                        new[] { 0.0115f, 0.011f, 0.0105f, 0.006f }, 7, body);
                }
                P3 t0 = new P3(-0.035f, 0.09f, 0.004f);
                Prim.Tube(m, xf, new[] { t0, t0 + new P3(-0.03f, 0.03f, 0.004f), t0 + new P3(-0.046f, 0.062f, 0.004f), t0 + new P3(-0.048f, 0.068f, 0.004f) },
                    new[] { 0.0135f, 0.0125f, 0.011f, 0.006f }, 7, body);
                m.Surface = ItemSurface.Fabric;
                WearRibbon(m, xf, new[] { new P3(-0.05f, 0.075f, 0.018f), new P3(0.05f, 0.075f, 0.018f) }, P3.Up, 0.022f, 0.006f, strap);
            }
        }

        /// <summary>A pair of knee pads: hard caps on padded bases with two straps each: P (none). Colours: cap, pad and straps, buckles.</summary>
        private static void ClothPads(ItemMesh m, ShapeArgs a)
        {
            Rgba cap = a.C(0, "#3A3F44"), pad = a.C(1, "#1D1F21"), buckle = a.C(2, "#8A8F96");
            for (int i = 0; i < 2; i++)
            {
                Xf xf = Xf.Move(i == 0 ? 0.075f : -0.075f, 0.11f, 0f);
                m.Surface = ItemSurface.Fabric;
                Prim.RoundBox(m, xf, 0.11f, 0.18f, 0.035f, 0.6f, pad, 14);
                m.Surface = ItemSurface.Plain;
                Prim.Blob(m, xf * Xf.Move(0f, 0.01f, 0.012f), 0.045f, 0.065f, 0.035f, 0.8f, 0.8f, 16, cap,
                    u => Math.Abs(u.Y) < 0.08f && u.Z > 0.3f ? cap.Darker(0.2f) : cap);
                m.Surface = ItemSurface.Fabric;
                foreach (float y in new[] { 0.06f, -0.06f })
                {
                    var loop = new List<P3>();
                    for (int k = 0; k <= 12; k++)
                    {
                        float t = MathF.PI * (k / 12f);
                        loop.Add(new P3(0.055f * MathF.Cos(t), y, -0.05f * MathF.Sin(t) - 0.0f));
                    }
                    WearRibbon(m, xf, loop.ToArray(), P3.Up, 0.025f, 0.004f, pad.Lighter(0.08f));
                    m.Surface = ItemSurface.Plain;
                    Prim.Box(m, xf * Xf.Move(0.052f, y, 0.008f), 0.016f, 0.03f, 0.012f, buckle);
                    m.Surface = ItemSurface.Fabric;
                }
            }
        }

        /// <summary>
        /// A baseball cap, brim to the front right: P (none). Colours: crown, brim (defaults to the crown), button.
        /// </summary>
        private static void ClothCap(ItemMesh m, ShapeArgs a)
        {
            Rgba crown = a.C(0, "#2F4A6B"), brim = a.C(1, a.Art.Color(0, "#2F4A6B")), button = a.C(2, a.Art.Color(0, "#2F4A6B"));
            Xf root = Xf.RotY(-38f);
            Xf dome = root * Xf.Scale(1.06f, 1f, 0.95f);
            m.Surface = ItemSurface.Fabric;
            new Profile().At(0.095f, 0f, Black).Crease(crown).At(0.094f, 0.03f, crown).At(0.083f, 0.066f, crown).At(0.055f, 0.092f, crown).At(0.0001f, 0.103f, crown)
                .Lathe(m, dome, 24);
            Rgba seam = crown.Darker(0.25f);
            foreach (float ang in new[] { 0f, 60f, 120f }) WearRibbon(m, dome, WearCapSeam(ang), P3.Up, 0.003f, 0.003f, seam, false);
            Prim.Ellipsoid(m, dome * Xf.Move(0f, 0.102f, 0f), 0.01f, 0.006f, 0.01f, button, 8);
            float[] outline = new float[2 * 14];
            for (int i = 0; i < 14; i++)
            {
                float t = MathF.PI * i / 13f;
                outline[2 * i] = 0.075f + 0.075f * MathF.Sin(t);
                outline[2 * i + 1] = 0.09f * MathF.Cos(t);
            }
            Prim.Extrude(m, root * Xf.Move(0.012f, 0.012f, 0f) * Xf.RotZ(-10f) * Xf.RotX(90f), outline, 0.006f, brim, brim.Darker(0.2f));
        }

        /// <summary>A seam over a cap's dome along the vertical plane at <paramref name="deg"/> (unit dome of radius 0.095, height 0.1).</summary>
        private static P3[] WearCapSeam(float deg)
        {
            float r = deg * MathF.PI / 180f;
            var path = new P3[11];
            for (int i = 0; i <= 10; i++)
            {
                float t = MathF.PI * i / 10f;
                float x = MathF.Cos(t), h = MathF.Sin(t);
                path[i] = new P3(0.0955f * x * MathF.Cos(r), 0.003f + 0.1015f * h, 0.0955f * x * MathF.Sin(r));
            }
            return path;
        }

        /// <summary>A wide-brimmed hat with a band: P brim (brim radius, 0.18; 0.1..0.3). Colours: felt, band, detail.</summary>
        private static void ClothHat(ItemMesh m, ShapeArgs a)
        {
            Rgba felt = a.C(0, "#8A7556"), band = a.C(1, "#3A2E22");
            float b = WearP(a, "brim", 0.18f, 0.1f, 0.3f);
            m.Surface = ItemSurface.Fabric;
            new Profile().At(0.092f, 0f, felt).At(b * 0.8f, 0.006f, felt).At(b, 0.02f, felt).At(b * 1.01f, 0.026f, felt).At(b * 0.8f, 0.014f, felt).At(0.096f, 0.01f, felt)
                .Crease(band).At(0.094f, 0.036f, band).Crease(felt).At(0.09f, 0.095f, felt).At(0.074f, 0.12f, felt).At(0.03f, 0.112f, felt).At(0.0001f, 0.106f, felt)
                .Lathe(m, Xf.Scale(1f, 1f, 1.08f), 28);
        }

        /// <summary>A knitted beanie with a folded cuff: P pompom (flag), pattern. Colours: yarn, cuff (and pattern), pompom.</summary>
        private static void ClothBeanie(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#7A2E2E"), cuff = a.C(1, "#5E2323"), pom = a.C(2, "#E8E2D6");
            int pattern = WearPatternOf(a);
            Func<float, WearSec> sec = s =>
            {
                float w = s < 0.3f ? 0.1f + (s > 0.04f && s < 0.27f ? 0.004f : 0f) : 0.1f * MathF.Pow(Math.Max(0f, 1f - MathF.Pow((s - 0.3f) / 0.7f, 2.2f)), 0.5f);
                return new WearSec(0f, s * 0.2f, Math.Max(0.002f, w), Math.Max(0.002f, w), Math.Max(0.002f, w));
            };
            m.Surface = ItemSurface.Knit;
            WearLoft(m, Xf.Identity, 14, 14, sec, q =>
            {
                Rgba c = q.S < 0.29f ? cuff : WearPattern(pattern, body, cuff, q);
                return (q.Col & 1) == 1 ? c.Darker(0.12f) : c;
            }, 0.5f, null, body.Darker(0.5f));
            if (a.Flag("pompom")) Prim.Blob(m, Xf.Move(0f, 0.215f, 0f), 0.04f, 0.036f, 0.04f, 1f, 1f, 12, pom);
        }

        /// <summary>
        /// A helmet: P style (0 combat helmet with a cover band and chin strap, 1 hard hat with a peak and ridge,
        /// 2 full-face motorcycle helmet with a visor). Colours: shell, band / ridge / visor, strap or mount.
        /// </summary>
        private static void ClothHelmet(ItemMesh m, ShapeArgs a)
        {
            int style = (int)WearP(a, "style", 0f, 0f, 2f);
            if (style == 1)
            {
                Rgba shell = a.C(0, "#E8B923"), ridge = a.C(1, "#D4A514"), inner = a.C(2, "#2B2B2B");
                m.Surface = ItemSurface.Plain;
                new Profile().At(0.118f, 0.035f, inner).Crease(shell).At(0.118f, 0.04f, shell).At(0.112f, 0.1f, shell).At(0.085f, 0.15f, shell).At(0.045f, 0.172f, shell).At(0.0001f, 0.178f, shell)
                    .Lathe(m, Xf.Scale(1f, 1f, 1.15f), 24);
                Prim.Lathe(m, Xf.Move(0f, 0f, 0.022f) * Xf.Scale(1f, 1f, 1.2f), new[] { 0.112f, 0.15f, 0.152f, 0.114f }, new[] { 0.042f, 0.028f, 0.034f, 0.05f }, 24, shell, null, false, false);
                WearRibbon(m, Xf.Scale(1f, 1f, 1.15f), WearCapSeamScaled(0.122f, 0.183f), P3.Right, 0.025f, 0.012f, ridge, true);
                return;
            }
            if (style == 2)
            {
                Rgba shell = a.C(0, "#E2E2DE"), visor = a.C(1, "#26313A"), trim = a.C(2, "#B03A2E");
                m.Surface = ItemSurface.Plain;
                Prim.Blob(m, Xf.Move(0f, 0.15f, 0f), 0.13f, 0.15f, 0.15f, 0.9f, 0.9f, 22, shell,
                    u => u.Y < -0.88f ? Black : u.Z > 0.32f && u.Y > -0.25f && u.Y < 0.38f && Math.Abs(u.X) < 0.78f ? visor : Math.Abs(u.Y + 0.3f) < 0.05f ? trim : shell);
                return;
            }
            Rgba cover = a.C(0, "#5B6448"), bandC = a.C(1, "#3C4230"), strap = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Fabric;
            new Profile().At(0.137f, 0f, cover.Darker(0.2f)).At(0.13f, 0.012f, cover).At(0.131f, 0.05f, cover).Crease(bandC).At(0.131f, 0.065f, bandC).At(0.128f, 0.085f, bandC)
                .Crease(cover).At(0.115f, 0.125f, cover).At(0.075f, 0.165f, cover).At(0.0001f, 0.182f, cover)
                .Lathe(m, Xf.Scale(1f, 1f, 1.12f), 24);
            foreach (float side in new[] { -1f, 1f })
                WearRibbon(m, Xf.Identity, new[]
                {
                    new P3(side * 0.128f, 0.02f, 0.0f), new P3(side * 0.12f, -0.05f, 0.03f), new P3(side * 0.08f, -0.11f, 0.07f), new P3(0f, -0.13f, 0.085f)
                }, P3.Forward, 0.018f, 0.004f, strap);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, 0.11f, 0.141f) * Xf.RotX(-35f), 0.045f, 0.035f, 0.012f, strap);
        }

        /// <summary>A ridge over a dome from front to back (radius r, height h).</summary>
        private static P3[] WearCapSeamScaled(float r, float h)
        {
            var path = new P3[11];
            for (int i = 0; i <= 10; i++)
            {
                float t = MathF.PI * (0.12f + 0.76f * i / 10f);
                path[i] = new P3(0f, 0.04f + (h - 0.04f) * MathF.Sin(t), r * MathF.Cos(t) * 0.95f);
            }
            return path;
        }

        /// <summary>A pleated face mask with ear loops and a nose wire: P pattern. Colours: cloth, ear loops (and pattern), nose wire.</summary>
        private static void ClothFaceMask(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#A9C8D8"), loops = a.C(1, "#F0F0F0"), wire = a.C(2, "#D6DADE");
            int pattern = WearPatternOf(a);
            float h = 0.1f;
            Func<float, WearSec> sec = s => new WearSec(0f, 0.012f + s * h, 0.09f - 0.008f * Math.Abs(2f * s - 1f), 0.008f + 0.03f * MathF.Pow(Math.Max(0f, MathF.Sin(MathF.PI * s)), 0.6f), 0.004f);
            m.Surface = ItemSurface.Fabric;
            WearLoft(m, Xf.Identity, 9, 14, sec, q =>
            {
                Rgba c = WearPattern(pattern, body, loops, q);
                return q.Row % 3 == 2 ? c.Darker(0.14f) : c;
            }, 0.35f);
            WearSurface(sec, null, 0.35f, 0.96f, -0.5f, true, out P3 p0, out P3 n0);
            WearSurface(sec, null, 0.35f, 0.96f, 0.5f, true, out P3 p1, out P3 n1);
            WearSurface(sec, null, 0.35f, 0.98f, 0f, true, out P3 pc, out P3 nc);
            m.Surface = ItemSurface.Metal;
            WearRibbon(m, Xf.Identity, new[] { p0 + n0 * 0.002f, pc + nc * 0.002f, p1 + n1 * 0.002f }, P3.Up, 0.006f, 0.002f, wire);
            m.Surface = ItemSurface.Fabric;
            foreach (float side in new[] { -1f, 1f })
                Prim.Tube(m, Xf.Identity, new[]
                {
                    new P3(side * 0.088f, 0.1f, 0f), new P3(side * 0.105f, 0.112f, -0.035f), new P3(side * 0.112f, 0.065f, -0.06f), new P3(side * 0.105f, 0.018f, -0.035f),
                    new P3(side * 0.088f, 0.024f, 0f)
                }, new[] { 0.0022f }, 5, loops);
        }

        /// <summary>A closed superellipse outline (x, y pairs) of half sizes rx, ry centred on (cx, cy).</summary>
        private static float[] WearSuperOutline(float cx, float cy, float rx, float ry, float e, int n)
        {
            var xy = new float[2 * n];
            for (int i = 0; i < n; i++)
            {
                float t = 2f * MathF.PI * i / n, c = MathF.Cos(t), s = MathF.Sin(t);
                xy[2 * i] = cx + rx * MathF.Sign(c) * MathF.Pow(MathF.Abs(c), e);
                xy[2 * i + 1] = cy + ry * MathF.Sign(s) * MathF.Pow(MathF.Abs(s), e);
            }
            return xy;
        }

        /// <summary>The same outline as points in the XY plane at depth z, closed.</summary>
        private static P3[] WearOutlinePath(float[] xy, float z)
        {
            int n = xy.Length / 2;
            var pts = new P3[n + 1];
            for (int i = 0; i <= n; i++) pts[i] = new P3(xy[2 * (i % n)], xy[2 * (i % n) + 1], z);
            return pts;
        }

        /// <summary>Spectacles: P sun (flag: dark lenses), round (0..1, lens roundness 0.35). Colours: frame, lenses.</summary>
        private static void ClothGlasses(ItemMesh m, ShapeArgs a)
        {
            bool sun = a.Flag("sun");
            Rgba frame = a.C(0, "#1E1E1E"), lens = a.C(1, sun ? "#2E3A40" : "#CFE3EA");
            float e = WearLerp(0.45f, 1f, WearP(a, "round", 0.35f, 0f, 1f));
            float y = 0.03f;
            foreach (float side in new[] { -1f, 1f })
            {
                float[] o = WearSuperOutline(side * 0.034f, y, 0.027f, 0.021f, e, 24);
                m.Surface = sun ? ItemSurface.Plain : ItemSurface.Glass;
                Prim.Extrude(m, Xf.Identity, o, 0.002f, lens, lens);
                m.Surface = ItemSurface.Plain;
                WearRibbon(m, Xf.Identity, WearOutlinePath(o, 0f), P3.Forward, 0.006f, 0.0035f, frame, false);
                P3 hinge = new P3(side * 0.063f, y + 0.012f, -0.002f);
                Prim.Box(m, Xf.Move(hinge), 0.006f, 0.008f, 0.008f, frame);
                Prim.Tube(m, Xf.Identity, new[] { hinge, hinge + new P3(side * 0.006f, 0f, -0.1f), hinge + new P3(side * 0.006f, -0.008f, -0.13f), hinge + new P3(side * 0.004f, -0.03f, -0.145f) },
                    new[] { 0.0022f }, 5, frame);
            }
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.008f, y + 0.012f, 0f), new P3(0f, y + 0.017f, 0.001f), new P3(0.008f, y + 0.012f, 0f) }, new[] { 0.0022f }, 5, frame);
        }

        /// <summary>Wraparound goggles with a wide lens and a head strap: P (none). Colours: frame, strap, lens.</summary>
        private static void ClothGoggles(ItemMesh m, ShapeArgs a)
        {
            Rgba frame = a.C(0, "#2B2B2B"), strap = a.C(1, "#3E5A73"), lens = a.C(2, "#8FB8C8");
            float y = 0.06f;
            float[] o = WearSuperOutline(0f, y, 0.088f, 0.042f, 0.55f, 32);
            m.Surface = ItemSurface.Rubber;
            WearRibbon(m, Xf.Identity, WearOutlinePath(o, -0.004f), P3.Forward, 0.03f, 0.011f, frame, false);
            m.Surface = ItemSurface.Glass;
            Prim.Blob(m, Xf.Move(0f, y, 0.008f), 0.084f, 0.038f, 0.018f, 0.55f, 0.6f, 20, lens);
            m.Surface = ItemSurface.Fabric;
            var loop = new List<P3>();
            for (int i = 0; i <= 16; i++)
            {
                float t = MathF.PI * i / 16f;
                loop.Add(new P3(0.095f * MathF.Cos(t), y, -0.09f * MathF.Sin(t) - 0.004f));
            }
            WearRibbon(m, Xf.Identity, loop.ToArray(), P3.Up, 0.034f, 0.004f, strap);
        }

        /// <summary>A full-face gas mask with two eyepieces, a front filter and head straps: P (none). Colours: rubber, filter, lens rims.</summary>
        private static void ClothGasMask(ItemMesh m, ShapeArgs a)
        {
            Rgba rubber = a.C(0, "#2E3230"), filter = a.C(1, "#5B6448"), rim = a.C(2, "#9AA0A6");
            m.Surface = ItemSurface.Rubber;
            Prim.Blob(m, Xf.Move(0f, 0.12f, 0f), 0.08f, 0.11f, 0.075f, 0.9f, 0.85f, 20, rubber);
            foreach (float side in new[] { -1f, 1f })
            {
                Xf at = Xf.Move(side * 0.037f, 0.15f, 0.058f) * Xf.RotY(side * 18f) * Xf.RotX(90f);
                m.Surface = ItemSurface.Metal;
                Prim.Torus(m, at, 0.025f, 0.0045f, 18, 6, rim);
                m.Surface = ItemSurface.Glass;
                Prim.Disc(m, at, 0.025f, 0.001f, 18, P3.Up, new Rgba(0.55f, 0.66f, 0.7f));
                m.Surface = ItemSurface.Rubber;
                WearRibbon(m, Xf.Identity, new[]
                {
                    new P3(side * 0.07f, 0.17f, 0.0f), new P3(side * 0.085f, 0.19f, -0.05f), new P3(side * 0.06f, 0.21f, -0.1f), new P3(0f, 0.215f, -0.115f)
                }, P3.Up, 0.02f, 0.004f, rubber.Darker(0.2f));
                WearRibbon(m, Xf.Identity, new[]
                {
                    new P3(side * 0.075f, 0.08f, 0.0f), new P3(side * 0.088f, 0.08f, -0.05f), new P3(side * 0.06f, 0.09f, -0.1f), new P3(0f, 0.095f, -0.115f)
                }, P3.Up, 0.02f, 0.004f, rubber.Darker(0.2f));
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Cylinder(m, Xf.Move(0f, 0.06f, 0.05f) * Xf.RotX(65f), 0.026f, 0.035f, 14, rubber.Lighter(0.06f));
            m.Surface = ItemSurface.Painted;
            Prim.Cylinder(m, Xf.Move(0f, 0.045f, 0.075f) * Xf.RotX(65f), 0.042f, 0.05f, 18, filter, filter.Darker(0.2f));
        }

        /// <summary>
        /// A knitted scarf looped round the neck with two hanging tails and fringes: P pattern (stripes look good).
        /// Colours: yarn, stripes and fringe, detail.
        /// </summary>
        private static void ClothScarf(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#8E3B3B"), trim = a.C(1, "#D8CFC0");
            int pattern = WearPatternOf(a);
            m.Surface = ItemSurface.Knit;
            var loop = new List<P3>();
            for (int i = 0; i <= 18; i++)
            {
                float t = 2f * MathF.PI * i / 18f;
                loop.Add(new P3(0.095f * MathF.Cos(t), 0.52f + 0.02f * MathF.Sin(t), 0.08f * MathF.Sin(t)));
            }
            Prim.Tube(m, Xf.Scale(1f, 0.8f, 1f) * Xf.Move(0f, 0.13f, 0f), loop.ToArray(), new[] { 0.032f }, 10, body, false);
            float[] x0 = { -0.03f, 0.04f }, y0 = { 0.08f, 0.17f }, lean = { -0.03f, 0.025f };
            for (int k = 0; k < 2; k++)
            {
                float yb = y0[k], top = 0.54f, xb = x0[k], dx = lean[k];
                Func<float, WearSec> sec = s => new WearSec(xb + dx * (1f - s), yb + s * (top - yb), 0.068f, 0.015f, 0.01f);
                WearLoft(m, Xf.Move(0f, 0f, 0.07f + 0.012f * k), (int)((top - yb) / 0.03f), 6, sec, q => WearPattern(pattern, body, trim, q), 0.45f, null, body.Darker(0.1f));
                m.Surface = ItemSurface.Fabric;
                for (int f = 0; f < 6; f++)
                {
                    float fx = xb + dx - 0.058f + 0.0232f * f;
                    Prim.Rod(m, Xf.Move(0f, 0f, 0.07f + 0.012f * k), new P3(fx, yb + 0.004f, 0f), new P3(fx + 0.002f, yb - 0.045f, 0.002f), 0.0035f, 4, trim);
                }
                m.Surface = ItemSurface.Knit;
            }
        }

        /// <summary>A necktie with its knot and the loop that goes round the collar: P pattern (1 = diagonal stripes). Colours: silk, stripes, detail.</summary>
        private static void ClothTie(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#2F3F5F"), stripe = a.C(1, "#8A2E2E");
            int pattern = WearPatternOf(a);
            float h = 0.5f;
            Func<float, WearSec> sec = s => new WearSec(0f, 0.035f + s * h, WearLerp(0.044f, 0.019f, MathF.Pow(s, 0.75f)), 0.008f, 0.004f);
            WearDip dip = (s, u, front) => -0.035f * (1f - Math.Abs(u)) * MathF.Pow(1f - s, 5f);
            m.Surface = ItemSurface.Fabric;
            WearLoft(m, Xf.Identity, 18, 10, sec, q =>
            {
                if (pattern == 1) return ((int)MathF.Floor((q.P.Y + q.P.X * 1.3f) / 0.024f) & 1) == 0 ? body : stripe;
                return WearPattern(pattern, body, stripe, q);
            }, 0.3f, dip);
            float ky = 0.035f + h;
            Prim.Extrude(m, Xf.Move(0f, ky, 0.004f), new[] { -0.015f, -0.006f, 0.015f, -0.006f, 0.024f, 0.04f, -0.024f, 0.04f }, 0.02f,
                pattern == 0 ? body : Mix(body, stripe, 0.3f), body.Darker(0.15f));
            WearRibbon(m, Xf.Identity, new[]
            {
                new P3(-0.022f, ky + 0.036f, 0f), new P3(-0.06f, ky + 0.09f, -0.03f), new P3(-0.055f, ky + 0.14f, -0.07f), new P3(0f, ky + 0.155f, -0.09f),
                new P3(0.055f, ky + 0.14f, -0.07f), new P3(0.06f, ky + 0.09f, -0.03f), new P3(0.022f, ky + 0.036f, 0f)
            }, P3.Forward, 0.02f, 0.004f, body.Darker(0.1f));
        }

        /// <summary>A buckled belt, closed as if worn and tilted to show the loop: P (none). Colours: leather, keeper, buckle.</summary>
        private static void ClothBelt(ItemMesh m, ShapeArgs a)
        {
            Rgba leather = a.C(0, "#5A3B26"), keeper = a.C(1, "#3E2819"), buckle = a.C(2, "#C2A15A");
            Xf xf = Xf.Move(0f, 0.09f, 0f) * Xf.RotX(38f);
            float rx = 0.15f, rz = 0.11f;
            m.Surface = ItemSurface.Leather;
            var loop = new List<P3>();
            for (int i = 0; i <= 30; i++)
            {
                float t = MathF.PI * 0.5f + 2f * MathF.PI * i / 30f - 0.25f;
                loop.Add(new P3(rx * MathF.Cos(t), 0f, rz * MathF.Sin(t)));
            }
            WearRibbon(m, xf, loop.ToArray(), P3.Up, 0.036f, 0.005f, leather);
            var tail = new List<P3>();
            for (int i = 0; i <= 5; i++)
            {
                float t = MathF.PI * 0.5f - 0.05f - 0.6f * i / 5f;
                tail.Add(new P3((rx + 0.006f) * MathF.Cos(t), 0f, (rz + 0.006f) * MathF.Sin(t)));
            }
            WearRibbon(m, xf, tail.ToArray(), P3.Up, 0.034f, 0.005f, leather.Darker(0.06f));
            P3 front = new P3(0f, 0f, rz + 0.008f);
            m.Surface = ItemSurface.Metal;
            Xf bx = xf * Xf.Move(front);
            Prim.Box(m, bx * Xf.Move(-0.024f, 0f, 0f), 0.006f, 0.05f, 0.006f, buckle);
            Prim.Box(m, bx * Xf.Move(0.024f, 0f, 0f), 0.006f, 0.05f, 0.006f, buckle);
            Prim.Box(m, bx * Xf.Move(0f, 0.022f, 0f), 0.054f, 0.006f, 0.006f, buckle);
            Prim.Box(m, bx * Xf.Move(0f, -0.022f, 0f), 0.054f, 0.006f, 0.006f, buckle);
            Prim.Box(m, bx * Xf.Move(0.002f, 0f, 0.004f), 0.03f, 0.0035f, 0.0035f, buckle.Darker(0.15f));
            m.Surface = ItemSurface.Leather;
            float kt = MathF.PI * 0.5f - 0.38f;
            Prim.Box(m, xf * Xf.Move((rx + 0.01f) * MathF.Cos(kt), 0f, (rz + 0.01f) * MathF.Sin(kt)) * Xf.RotY(-(kt * 180f / MathF.PI) + 90f), 0.012f, 0.042f, 0.008f, keeper);
        }

        /// <summary>A bandana folded into a triangle: P pattern (default 4, dots). Colours: cloth, border and pattern, detail.</summary>
        private static void ClothBandana(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#A83232"), trim = a.C(1, "#F0EBE0");
            int pattern = (int)WearP(a, "pattern", 4f, 0f, 4f);
            Func<float, WearSec> sec = s => new WearSec(0f, s * 0.3f, 0.005f + 0.33f * s, 0.008f, 0.004f);
            m.Surface = ItemSurface.Fabric;
            WearLoft(m, Xf.Identity, 14, 18, sec, q =>
            {
                if (q.Row >= q.Rows - 1 || Math.Abs(q.U) > 0.86f) return trim;
                return WearPattern(pattern, body, trim, q);
            }, 0.3f);
        }

        /// <summary>A wristwatch on a closed strap: P (none). Colours: strap, dial, case and buckle.</summary>
        private static void ClothWatch(ItemMesh m, ShapeArgs a)
        {
            Rgba strap = a.C(0, "#3A2A1E"), dial = a.C(1, "#F0EDE4"), metal = a.C(2, "#C7CBD0");
            Xf root = Xf.Move(0f, 0.04f, 0f) * Xf.RotY(28f);
            m.Surface = ItemSurface.Leather;
            var loop = new List<P3>();
            for (int i = 0; i <= 24; i++)
            {
                float t = 2f * MathF.PI * i / 24f;
                loop.Add(new P3(0f, 0.032f * MathF.Sin(t), -0.028f + 0.034f * MathF.Cos(t)));
            }
            WearRibbon(m, root, loop.ToArray(), P3.Right, 0.02f, 0.003f, strap);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, root * Xf.Move(0f, 0f, -0.063f), 0.024f, 0.018f, 0.004f, metal);
            Xf face = root * Xf.Move(0f, 0f, 0.004f) * Xf.RotX(90f);
            Prim.Cylinder(m, face, 0.021f, 0.009f, 22, metal);
            Prim.Torus(m, face * Xf.Move(0f, 0.009f, 0f), 0.019f, 0.0022f, 22, 5, metal);
            Prim.Cylinder(m, root * Xf.Move(0.022f, 0f, 0.0085f) * Xf.RotZ(-90f), 0.003f, 0.005f, 8, metal);
            m.Surface = ItemSurface.Plain;
            Prim.Disc(m, face, 0.0175f, 0.0092f, 22, P3.Up, dial);
            Rgba ink = Mix(dial, Black, 0.85f);
            for (int i = 0; i < 4; i++)
                Prim.Box(m, face * Xf.Move(0f, 0.0096f, 0f) * Xf.RotY(90f * i) * Xf.Move(0.0145f, 0f, 0f), 0.004f, 0.0008f, 0.0016f, ink);
            Prim.Box(m, face * Xf.Move(0f, 0.0098f, 0f) * Xf.RotY(-60f) * Xf.Move(0.005f, 0f, 0f), 0.01f, 0.0008f, 0.0018f, ink);
            Prim.Box(m, face * Xf.Move(0f, 0.01f, 0f) * Xf.RotY(200f) * Xf.Move(0.0065f, 0f, 0f), 0.014f, 0.0008f, 0.0012f, ink);
        }

        /// <summary>A ring with a set stone: P stone (1; 0 = plain band). Colours: band, stone, detail.</summary>
        private static void ClothRing(ItemMesh m, ShapeArgs a)
        {
            Rgba band = a.C(0, "#C9A44C"), stone = a.C(1, "#3A7CA5");
            float R = 0.0095f, r = 0.0019f;
            Xf root = Xf.Move(0f, R + r, 0f) * Xf.RotY(25f);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, root * Xf.RotX(90f), R, r, 26, 8, band);
            if (WearP(a, "stone", 1f, 0f, 1f) < 0.5f) return;
            Prim.Cylinder(m, root * Xf.Move(0f, R, 0f), 0.0035f, 0.0035f, 10, band);
            m.Surface = ItemSurface.Glass;
            Prim.Lathe(m, root * Xf.Move(0f, R + 0.003f, 0f), new[] { 0.0008f, 0.0045f, 0.0045f, 0.0025f }, new[] { 0f, 0.0025f, 0.0032f, 0.0048f }, 8, stone);
        }

        /// <summary>A necklace: a chain or a string of beads hanging in a loop with a pendant: P beads (flag), pendant (1). Colours: chain, pendant, detail.</summary>
        private static void ClothNecklace(ItemMesh m, ShapeArgs a)
        {
            Rgba chain = a.C(0, "#C9A44C"), pendant = a.C(1, "#3A7CA5");
            bool beads = a.Flag("beads");
            int n = 32;
            var path = new P3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = 2f * MathF.PI * i / n;
                path[i] = new P3(0.08f * MathF.Sin(t), 0.27f - 0.105f * (1f - MathF.Cos(t)), -0.06f * MathF.Cos(t));
            }
            m.Surface = ItemSurface.Metal;
            if (beads)
            {
                m.Surface = ItemSurface.Plain;
                for (int i = 0; i < n; i++) Prim.Sphere(m, Xf.Move(path[i]), 0.0065f, i % 2 == 0 ? chain : Mix(chain, pendant, 0.5f), 6);
            }
            else Prim.Tube(m, Xf.Identity, path, new[] { 0.0036f }, 5, chain, false);
            if (WearP(a, "pendant", 1f, 0f, 1f) < 0.5f) return;
            P3 bottom = path[n / 2];
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(bottom + new P3(0f, -0.008f, 0f)) * Xf.RotZ(90f), 0.006f, 0.0018f, 10, 5, chain);
            m.Surface = ItemSurface.Glass;
            Prim.Lathe(m, Xf.Move(bottom + new P3(0f, -0.048f, 0f)), new[] { 0.0001f, 0.012f, 0.014f, 0.008f, 0.0001f }, new[] { 0f, 0.01f, 0.02f, 0.03f, 0.036f }, 10, pendant);
        }

        /// <summary>A bracelet: a bangle, or a string of beads (flag beads): P (none). Colours: band or beads, accent beads, detail.</summary>
        private static void ClothBracelet(ItemMesh m, ShapeArgs a)
        {
            Rgba band = a.C(0, "#B8BCC2"), accent = a.C(1, "#3A7CA5");
            float R = 0.034f;
            Xf root = Xf.Move(0f, R + 0.01f, 0f) * Xf.RotY(58f) * Xf.RotX(90f);
            if (a.Flag("beads"))
            {
                m.Surface = ItemSurface.Plain;
                for (int i = 0; i < 18; i++)
                {
                    float t = 2f * MathF.PI * i / 18f;
                    Prim.Sphere(m, root * Xf.Move(R * MathF.Cos(t), 0f, R * MathF.Sin(t)), 0.0062f, i % 3 == 0 ? accent : band, 8);
                }
                return;
            }
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, root * Xf.Scale(1f, 2.6f, 1f), R, 0.0042f, 30, 8, band);
            Prim.Sphere(m, root * Xf.Move(-R - 0.003f, 0f, 0f), 0.0065f, accent, 8);
        }

        /// <summary>A pair of hoop earrings with a small drop: P (none). Colours: metal, drop, detail.</summary>
        private static void ClothEarrings(ItemMesh m, ShapeArgs a)
        {
            Rgba metal = a.C(0, "#C9A44C"), drop = a.C(1, "#B03A48");
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? 0.022f : -0.022f;
                Xf root = Xf.Move(x, 0.019f, i == 0 ? 0.003f : -0.003f) * Xf.RotY(i == 0 ? 20f : -20f);
                m.Surface = ItemSurface.Metal;
                Prim.Torus(m, root * Xf.RotX(90f), 0.014f, 0.0016f, 22, 6, metal);
                Prim.Torus(m, root * Xf.Move(0f, 0.017f, 0f) * Xf.RotX(90f), 0.003f, 0.0009f, 10, 4, metal, 220f);
                m.Surface = ItemSurface.Plain;
                Prim.Sphere(m, root * Xf.Move(0f, -0.0105f, 0f), 0.0042f, drop, 8);
            }
        }
    }
}
