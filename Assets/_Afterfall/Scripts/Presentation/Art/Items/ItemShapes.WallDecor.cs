using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Pieces hung on a wall (<c>FurnitureRules.Wall</c>): paintings, posters, mirrors, curtains, clocks, mounted skulls,
    /// cork boards, maps, diplomas, pegboards, signs and flags. Real sizes in metres, centred, the bottom on y = 0, the
    /// back flat at z = −depth/2 and the face towards +Z. Pictures are painted as grids of vertex-coloured cells by a
    /// subject function of (u, v) in [0, 1], v up; every subject is AFTERFALL's own.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterWallDecor()
        {
            const string g = "furniture";
            Add(g, "painting", ItemPose.Upright, Painting);
            Add(g, "wall_poster", ItemPose.Upright, Poster);
            Add(g, "wall_mirror", ItemPose.Upright, Mirror);
            Add(g, "curtains", ItemPose.Upright, Curtains);
            Add(g, "wall_clock", ItemPose.Upright, WallClock);
            Add(g, "mounted_skull", ItemPose.Upright, MountedSkull);
            Add(g, "cork_board", ItemPose.Upright, CorkBoard);
            Add(g, "wall_map", ItemPose.Upright, WallMap);
            Add(g, "diploma", ItemPose.Upright, Diploma);
            Add(g, "pegboard", ItemPose.Upright, Pegboard);
            Add(g, "wall_sign", ItemPose.Upright, WallSign);
            Add(g, "wall_flag", ItemPose.Upright, WallFlag);
        }

        // ------------------------------------------------------------------------------------------- helpers

        private static float WdSat(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        private static Rgba WdMix(Rgba a, Rgba b, float t) => Rgba.Lerp(a, b, WdSat(t));

        private static float WdFrac(float x) => x - MathF.Floor(x);

        /// <summary>A triangle wave in [0, 1]: 0 at whole numbers, 1 half way.</summary>
        private static float WdTri(float x) => 1f - MathF.Abs(2f * WdFrac(x) - 1f);

        private static bool WdIn(float u, float v, float cu, float cv, float ru, float rv)
        {
            float a = (u - cu) / ru, b = (v - cv) / rv;
            return a * a + b * b <= 1f;
        }

        private static bool WdBox(float u, float v, float u0, float u1, float v0, float v1) => u >= u0 && u <= u1 && v >= v0 && v <= v1;

        private static Rgba Hx(string hex) => Rgba.Hex(hex, new Rgba(0.5f, 0.5f, 0.5f));

        /// <summary>How many cells a painted face <paramref name="size"/> metres across gets, at <paramref name="perMetre"/>.</summary>
        private static int WdCells(float size, float perMetre) => Math.Max(6, Math.Min(64, (int)MathF.Round(size * perMetre)));

        /// <summary>
        /// A flat face of nx × ny cells facing +Z at depth <paramref name="z"/>, its lower-left corner at (x0, y0), each cell
        /// coloured by <paramref name="paint"/> at its centre (u, v in [0, 1], v up).
        /// </summary>
        private static void WallFace(ItemMesh m, float x0, float y0, float w, float h, float z, int nx, int ny, Func<float, float, Rgba> paint)
        {
            P3 n = P3.Forward;
            float cw = w / nx, ch = h / ny;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    Rgba c = paint((i + 0.5f) / nx, (j + 0.5f) / ny);
                    float x = x0 + i * cw, y = y0 + j * ch;
                    Prim.Quad(m, Xf.Identity, new P3(x, y, z), new P3(x + cw, y, z), new P3(x + cw, y + ch, z), new P3(x, y + ch, z), n, c);
                }
        }

        /// <summary>
        /// A moulded frame <paramref name="w"/> × <paramref name="h"/> outside, centred on x = <paramref name="cx"/>, standing
        /// on y = <paramref name="y0"/>, <paramref name="d"/> deep about z = 0: four rails and a lighter bead round the opening.
        /// </summary>
        private static void PictureFrame(ItemMesh m, float cx, float y0, float w, float h, float d, float rail, Rgba c)
        {
            Prim.Box(m, Xf.Move(cx, y0 + h - rail * 0.5f, 0f), w, rail, d, c);
            Prim.Box(m, Xf.Move(cx, y0 + rail * 0.5f, 0f), w, rail, d, c);
            foreach (float s in Sides) Prim.Box(m, Xf.Move(cx + s * (w - rail) * 0.5f, y0 + h * 0.5f, 0f), rail, h - 2f * rail, d, c);
            Rgba bead = c.Lighter(0.25f);
            float b = rail * 0.3f, bz = d * 0.5f, bd = Math.Min(0.012f, d * 0.5f);
            Prim.Box(m, Xf.Move(cx, y0 + h - rail - b * 0.5f, bz - bd * 0.5f), w - 2f * rail, b, bd, bead);
            Prim.Box(m, Xf.Move(cx, y0 + rail + b * 0.5f, bz - bd * 0.5f), w - 2f * rail, b, bd, bead);
            foreach (float s in Sides)
                Prim.Box(m, Xf.Move(cx + s * (w * 0.5f - rail - b * 0.5f), y0 + h * 0.5f, bz - bd * 0.5f), b, h - 2f * rail - 2f * b, bd, bead);
        }

        /// <summary>A thin board closing the back of a frame, flush with the wall.</summary>
        private static void BackBoard(ItemMesh m, float cx, float y0, float w, float h, float d, Rgba c) =>
            Prim.Box(m, Xf.Move(cx, y0 + h * 0.5f, -d * 0.5f + 0.004f), w - 0.01f, h - 0.01f, 0.008f, c);

        /// <summary>A flat plate of outline <paramref name="xy"/> (centred), its back on the wall, its face at the returned depth.</summary>
        private static float SignPlate(ItemMesh m, float cy, float[] xy, float d, float thick, Rgba face, Rgba edge)
        {
            Prim.Extrude(m, Xf.Move(0f, cy, -d * 0.5f + thick * 0.5f), xy, thick, face, edge);
            return -d * 0.5f + thick;
        }

        private static float[] RectOutline(float w, float h) => new[] { -w * 0.5f, -h * 0.5f, w * 0.5f, -h * 0.5f, w * 0.5f, h * 0.5f, -w * 0.5f, h * 0.5f };

        /// <summary>A regular polygon of <paramref name="n"/> corners, radius <paramref name="r"/>, rotated <paramref name="deg"/>.</summary>
        private static float[] Polygon(int n, float r, float deg)
        {
            var xy = new float[n * 2];
            for (int i = 0; i < n; i++)
            {
                float a = (deg + 360f * i / n) * MathF.PI / 180f;
                xy[2 * i] = r * MathF.Cos(a);
                xy[2 * i + 1] = r * MathF.Sin(a);
            }
            return xy;
        }

        private static float[] StarOutline(float r, float inner)
        {
            var xy = new float[20];
            for (int i = 0; i < 10; i++)
            {
                float a = (90f + 36f * i) * MathF.PI / 180f, rr = i % 2 == 0 ? r : r * inner;
                xy[2 * i] = rr * MathF.Cos(a);
                xy[2 * i + 1] = rr * MathF.Sin(a);
            }
            return xy;
        }

        /// <summary>A shield for a trophy: a flat top with chamfered corners, straight sides, a rounded point below.</summary>
        private static float[] ShieldOutline(float w, float h)
        {
            float x = w * 0.5f, y = h * 0.5f, c = w * 0.12f;
            var pts = new System.Collections.Generic.List<float> { -x + c, y, x - c, y, x, y - c, x, -y * 0.2f };
            for (int i = 1; i < 8; i++)
            {
                float t = i / 8f, a = t * MathF.PI * 0.5f;
                pts.Add(x * MathF.Cos(a));
                pts.Add(-y * 0.2f - (y * 0.8f) * MathF.Sin(a));
            }
            pts.AddRange(new[] { 0f, -y });
            for (int i = 7; i >= 1; i--)
            {
                float t = i / 8f, a = t * MathF.PI * 0.5f;
                pts.Add(-x * MathF.Cos(a));
                pts.Add(-y * 0.2f - (y * 0.8f) * MathF.Sin(a));
            }
            pts.AddRange(new[] { -x, -y * 0.2f, -x, y - c });
            return pts.ToArray();
        }

        /// <summary>A bar of "lettering" (a run of short dashes): text without words.</summary>
        private static bool WdText(float u, float v, float u0, float u1, float v0, float v1, float seed)
        {
            if (!WdBox(u, v, u0, u1, v0, v1)) return false;
            float word = WdFrac((u - u0) * 9f / Math.Max(0.05f, u1 - u0) + seed);
            return word < 0.82f;
        }

        // ------------------------------------------------------------------------------------------- paintings

        /// <summary>
        /// A painting in a moulded frame. P subject: 0 hills and a lake, 1 the sea with a sail, 2 snow-capped peaks, 3 a vase
        /// of flowers on a table, 4 a woman's portrait, 5 a man's portrait, 6 a statesman's portrait in an oval, 7 colour
        /// blocks, 8 stars over a ridge, 9 shelves of books, 10 a pair of small botanical prints. P w, h, d. Colour 0 the frame.
        /// </summary>
        private static void Painting(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), h = a.P("h", 0.7f), d = a.P("d", 0.05f);
            int subject = (int)a.P("subject", 0f);
            Rgba frame = a.C(0, "#8A6A3A");
            if (subject == 10)
            {
                float pw = w * 0.5f - 0.01f;
                foreach (float s in Sides)
                {
                    float cx = s * (pw * 0.5f + 0.01f), rail = 0.025f;
                    m.Surface = ItemSurface.Wood;
                    PictureFrame(m, cx, 0f, pw, h, d, rail, frame);
                    BackBoard(m, cx, 0f, pw, h, d, frame.Darker(0.5f));
                    m.Surface = ItemSurface.Matte;
                    WallFace(m, cx - pw * 0.5f + rail, rail, pw - 2f * rail, h - 2f * rail, -d * 0.1f, WdCells(pw, 60f), WdCells(h, 60f),
                        Botanical(s > 0f ? 1 : 0));
                }
                m.Surface = ItemSurface.Plain;
                return;
            }
            float r = Math.Min(w, h) * 0.08f;
            m.Surface = ItemSurface.Wood;
            PictureFrame(m, 0f, 0f, w, h, d, r, frame);
            BackBoard(m, 0f, 0f, w, h, d, frame.Darker(0.5f));
            m.Surface = ItemSurface.Matte;
            float cw = w - 2f * r, chh = h - 2f * r;
            WallFace(m, -cw * 0.5f, r, cw, chh, -d * 0.1f, WdCells(cw, 44f), WdCells(chh, 44f), Subject(subject, cw / chh, a));
            m.Surface = ItemSurface.Plain;
        }

        private static Func<float, float, Rgba> Subject(int subject, float k, ShapeArgs a)
        {
            Rgba skyTop = Hx("#7FA8D0"), skyLow = Hx("#E6E0CC");
            switch (subject)
            {
                case 1:
                {
                    Rgba seaDeep = Hx("#235A7E"), seaFar = Hx("#5A8EAE"), foam = Hx("#D8E8EE"), sail = Hx("#F2EEE4"), hull = Hx("#5A3A2A");
                    Rgba sand = Hx("#D8C08A"), wet = Hx("#A89060");
                    return (u, v) =>
                    {
                        if (v > 0.5f && u > 0.6f && u < 0.72f && v < 0.5f + 0.26f * (1f - (u - 0.6f) / 0.12f)) return sail;
                        if (v > 0.47f && v <= 0.5f && u > 0.57f && u < 0.75f) return hull;
                        if (v > 0.55f) return WdMix(skyLow, Hx("#9CC0DC"), (v - 0.55f) / 0.45f);
                        if (v > 0.2f)
                        {
                            float crest = WdFrac(v * 14f + 0.3f * MathF.Sin(u * 9f + v * 4f));
                            return crest < 0.13f ? foam : WdMix(seaDeep, seaFar, (v - 0.2f) / 0.35f);
                        }
                        return WdMix(wet, sand, v / 0.2f);
                    };
                }
                case 2:
                {
                    Rgba rock = Hx("#7A8494"), rockDark = Hx("#4E5664"), snow = Hx("#F0F2F4"), forest = Hx("#2E4A30"), mist = Hx("#B8C4CC");
                    return (u, v) =>
                    {
                        float ridge = 0.5f + 0.34f * WdTri(u * 2.2f + 0.1f) * (0.78f + 0.22f * MathF.Sin(u * 7f));
                        float near = 0.3f + 0.12f * WdTri(u * 1.6f + 0.35f);
                        if (v > ridge) return WdMix(Hx("#DDE6EE"), Hx("#8FB4D8"), (v - ridge) / (1f - ridge));
                        if (v > near)
                        {
                            if (v > ridge - 0.08f && v > 0.58f) return snow;
                            Rgba c = WdMix(rockDark, rock, (v - near) / Math.Max(0.05f, ridge - near));
                            return v < near + 0.05f ? WdMix(mist, c, (v - near) / 0.05f) : c;
                        }
                        return MathF.Sin(u * 61f) * MathF.Sin(v * 47f) > 0.2f ? forest.Darker(0.25f) : forest;
                    };
                }
                case 3:
                {
                    Rgba back = Hx("#3A2E28"), table = Hx("#6E4A2E"), edge = Hx("#8A6240"), vase = Hx("#4A6A8A"), stem = Hx("#3E6A34");
                    Rgba[] petals = { Hx("#C83A3A"), Hx("#E8C040"), Hx("#F0EEE6"), Hx("#D86A9A"), Hx("#E88A3A") };
                    float[] fu = { 0.42f, 0.5f, 0.58f, 0.45f, 0.56f }, fv = { 0.7f, 0.77f, 0.69f, 0.6f, 0.59f };
                    return (u, v) =>
                    {
                        for (int i = 0; i < 5; i++)
                            if (WdIn(u * k, v, fu[i] * k, fv[i], 0.055f, 0.055f)) return WdIn(u * k, v, fu[i] * k, fv[i], 0.018f, 0.018f) ? Hx("#3A2A1A") : petals[i];
                        float vh = (v - 0.42f) / 0.14f;
                        if (v > 0.28f && v < 0.54f && MathF.Abs(u - 0.5f) < 0.085f * (1f - 0.55f * vh * vh)) return MathF.Abs(u - 0.47f) < 0.012f ? vase.Lighter(0.3f) : vase;
                        if (v >= 0.54f && v < 0.62f && MathF.Abs(MathF.Abs(u - 0.5f) - 0.03f) < 0.008f) return stem;
                        if (v < 0.26f) return table.Darker(0.15f * (1f - v / 0.26f));
                        if (v < 0.29f) return edge;
                        return WdMix(back, back.Lighter(0.18f), 1f - 2f * MathF.Abs(u - 0.5f));
                    };
                }
                case 4:
                case 5:
                case 6:
                {
                    bool woman = subject == 4, oval = subject == 6;
                    Rgba back = woman ? Hx("#5A4634") : Hx("#3E3A34"), skin = Hx("#D8B090"), shade = Hx("#B08A6E");
                    Rgba hair = woman ? Hx("#3A2418") : Hx("#8A8680"), coat = a.C(1, woman ? "#5A2A3A" : "#1E2026"), collar = Hx("#EEEAE0");
                    Rgba mat = Hx("#C8A866");
                    float s = oval ? 0.8f : 1f;
                    return (u, v) =>
                    {
                        if (oval && !WdIn(u, v, 0.5f, 0.5f, 0.4f, 0.45f)) return mat;
                        float x = (u - 0.5f) * k / s, y = (v - 0.5f) / s + 0.5f;
                        if (woman && WdIn(x, y, 0f, 0.62f, 0.21f, 0.27f) && !WdIn(x, y, 0f, 0.6f, 0.15f, 0.2f) && y > 0.42f) return hair;
                        if (WdIn(x, y, 0f, 0.62f, 0.15f, 0.2f))
                        {
                            if (!woman && y > 0.74f) return hair;
                            if (WdIn(x, y, -0.06f, 0.64f, 0.022f, 0.014f) || WdIn(x, y, 0.06f, 0.64f, 0.022f, 0.014f)) return Hx("#2A2420");
                            if (WdIn(x, y, 0f, 0.52f, 0.04f, 0.012f)) return woman ? Hx("#A84A4A") : shade;
                            return x > 0.06f ? shade : skin;
                        }
                        if (y < 0.44f && WdIn(x, y, 0f, 0.05f, 0.48f, 0.4f))
                        {
                            if (!woman && y > 0.3f && MathF.Abs(x) < 0.1f * (y - 0.3f) / 0.14f + 0.02f) return collar;
                            if (y > 0.4f && MathF.Abs(x) < 0.06f) return skin;
                            return coat;
                        }
                        return WdMix(back.Darker(0.35f), back, 1f - 1.6f * MathF.Abs(u - 0.5f));
                    };
                }
                case 7:
                {
                    Rgba cream = Hx("#E8E0CC"), red = Hx("#C8402E"), blue = Hx("#2E5AA8"), yellow = Hx("#E8C02E"), black = Hx("#1E1E20"), green = Hx("#4A8A5A");
                    return (u, v) =>
                    {
                        if (MathF.Abs(v - (1.05f - u)) < 0.04f) return black;
                        if (WdIn(u * k, v, 0.64f * k, 0.68f, 0.16f, 0.16f)) return yellow;
                        if (u < 0.42f && v > 0.52f) return red;
                        if (u > 0.58f && v < 0.36f) return blue;
                        if (u < 0.3f && v < 0.24f) return green;
                        return cream;
                    };
                }
                case 8:
                {
                    Rgba top = Hx("#0E1430"), low = Hx("#2A3A6A"), star = Hx("#F0F0E0"), moon = Hx("#F0E8C8"), hill = Hx("#0A0E14"), window = Hx("#E8B04A");
                    int seed = a.Seed;
                    return (u, v) =>
                    {
                        float ridge = 0.2f + 0.06f * MathF.Sin(u * 9f) + 0.03f * MathF.Sin(u * 23f);
                        if (v < ridge) return WdBox(u, v, 0.3f, 0.33f, ridge - 0.07f, ridge - 0.04f) ? window : hill;
                        if (WdIn(u * k, v, 0.75f * k, 0.76f, 0.08f, 0.08f)) return WdIn(u * k, v, 0.72f * k, 0.78f, 0.03f, 0.03f) ? moon.Darker(0.1f) : moon;
                        if (IconCanvas.Hash01(seed, (int)(u * 60f), (int)(v * 40f)) > 0.94f) return star;
                        return WdMix(low, top, (v - ridge) / (1f - ridge));
                    };
                }
                case 9:
                {
                    Rgba shelf = Hx("#4A2E1E"), dark = Hx("#1E1612"), glow = Hx("#E8C07A");
                    Rgba[] spines = { Hx("#7A2A24"), Hx("#2E4A6A"), Hx("#3A5A34"), Hx("#8A6A2E"), Hx("#4A2E4A"), Hx("#C8B08A") };
                    int seed = a.Seed;
                    return (u, v) =>
                    {
                        if (WdIn(u * k, v, 0.82f * k, 0.88f, 0.1f, 0.08f)) return WdMix(glow, dark, ((u - 0.82f) * (u - 0.82f) * k * k + (v - 0.88f) * (v - 0.88f)) / 0.01f);
                        float row = v * 4f;
                        if (WdFrac(row) < 0.08f || u < 0.05f || u > 0.95f) return shelf;
                        int band = (int)row, col = (int)(u * 26f);
                        float tall = 0.55f + 0.4f * IconCanvas.Hash01(seed, col, band + 50);
                        if (WdFrac(row) > 0.08f + 0.92f * tall) return dark;
                        return spines[(int)(IconCanvas.Hash01(seed, col, band) * spines.Length) % spines.Length];
                    };
                }
                default:
                {
                    Rgba hillFar = Hx("#7E98A0"), hillNear = Hx("#5E7E5A"), water = Hx("#4E7EA0"), glint = Hx("#A8C8DC");
                    Rgba grass = Hx("#6E8E3E"), grassDark = Hx("#46642C"), tree = Hx("#2E4A2A"), trunk = Hx("#4A3424");
                    return (u, v) =>
                    {
                        if (WdIn(u * k, v, 0.78f * k, 0.4f, 0.08f, 0.12f)) return tree;
                        if (MathF.Abs(u - 0.78f) * k < 0.012f && v > 0.2f && v < 0.3f) return trunk;
                        float far = 0.56f + 0.07f * MathF.Sin(u * 6.5f + 1f) + 0.03f * MathF.Sin(u * 15f);
                        float near = 0.46f + 0.05f * MathF.Sin(u * 4f + 2.5f);
                        if (v > far) return WdMix(skyLow, skyTop, (v - far) / (1f - far));
                        if (v > near) return WdMix(hillNear, hillFar, (v - near) / Math.Max(0.02f, far - near));
                        if (v > 0.3f) return MathF.Sin(u * 45f + v * 9f) > 0.85f ? glint : water;
                        return MathF.Sin(u * 23f) * MathF.Sin(v * 37f) > 0.3f ? grassDark : WdMix(grassDark, grass, v / 0.3f + 0.3f);
                    };
                }
            }
        }

        /// <summary>A botanical print: a stem with leaves (0) or a flower head (1) drawn on cream paper.</summary>
        private static Func<float, float, Rgba> Botanical(int kind)
        {
            Rgba paper = Hx("#EEE6D0"), ink = Hx("#4E6A3A"), petal = Hx("#B85A6A"), edge = Hx("#C8BCA0");
            return (u, v) =>
            {
                if (u < 0.06f || u > 0.94f || v < 0.05f || v > 0.95f) return edge;
                if (MathF.Abs(u - 0.5f - 0.05f * MathF.Sin(v * 6f)) < 0.025f && v > 0.12f && v < (kind == 1 ? 0.62f : 0.85f)) return ink;
                for (int i = 0; i < 4; i++)
                {
                    float lv = 0.25f + i * 0.14f, side = i % 2 == 0 ? 1f : -1f;
                    if (kind == 1 && lv > 0.55f) break;
                    if (WdIn(u, v, 0.5f + side * 0.13f, lv, 0.12f, 0.045f)) return ink.Lighter(0.2f);
                }
                if (kind == 1 && WdIn(u, v, 0.5f, 0.72f, 0.2f, 0.12f)) return WdIn(u, v, 0.5f, 0.72f, 0.06f, 0.04f) ? Hx("#E8C040") : petal;
                return paper;
            };
        }

        // ------------------------------------------------------------------------------------------- posters

        /// <summary>
        /// A paper poster taped to the wall. P graphic: 0 a robot, 1 a table of the elements, 2 a concert bill of bold rings,
        /// 3 an anatomy chart, 4 a paw print, 5 a slice of pie. P w, h, d.
        /// </summary>
        private static void Poster(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), h = a.P("h", 0.9f), d = a.P("d", 0.01f);
            int graphic = (int)a.P("graphic", 0f);
            m.Surface = ItemSurface.Matte;
            float paper = 0.006f, z = -d * 0.5f + paper;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + paper * 0.5f), w, h, paper, Hx("#E8E4DA"));
            WallFace(m, -w * 0.5f, 0f, w, h, z + 0.0004f, WdCells(w, 72f), WdCells(h, 72f), PosterArt(graphic, w / h, a));
            Rgba tape = Hx("#E8DCB0");
            foreach (float sx in Sides)
                foreach (float sy in Sides)
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.02f), h * 0.5f + sy * (h * 0.5f - 0.02f), z + 0.0012f) * Xf.RotZ(sx * sy * 45f), 0.07f, 0.022f, 0.0008f, tape);
            m.Surface = ItemSurface.Plain;
        }

        private static Func<float, float, Rgba> PosterArt(int graphic, float k, ShapeArgs a)
        {
            switch (graphic)
            {
                case 1:
                {
                    Rgba paper = Hx("#EEEDE6"), title = Hx("#2E3440"), sBlock = Hx("#E89A8A"), dBlock = Hx("#8AB0D8"), pBlock = Hx("#E8D88A"), noble = Hx("#B8A0D8"), fBlock = Hx("#A8D8A0");
                    return (u, v) =>
                    {
                        if (WdText(u, v, 0.15f, 0.85f, 0.9f, 0.95f, 0.3f)) return title;
                        if (u < 0.05f || u > 0.95f) return paper;
                        float cu = (u - 0.05f) / 0.9f * 18f;
                        int col = (int)cu;
                        bool gap = WdFrac(cu) < 0.14f;
                        if (v > 0.32f && v < 0.85f)
                        {
                            float cr = (0.85f - v) / 0.53f * 7f;
                            int row = (int)cr;
                            if (gap || WdFrac(cr) < 0.14f) return paper;
                            bool present = col == 0 || col == 17 || (row >= 1 && (col == 1 || col >= 12)) || row >= 3;
                            if (!present) return paper;
                            return col <= 1 ? sBlock : col == 17 ? noble : col >= 12 ? pBlock : dBlock;
                        }
                        if (v > 0.12f && v < 0.26f && col >= 2 && col <= 15)
                        {
                            float cr = (0.26f - v) / 0.14f * 2f;
                            return gap || WdFrac(cr) < 0.14f ? paper : fBlock;
                        }
                        return WdText(u, v, 0.1f, 0.6f, 0.04f, 0.07f, 0.6f) ? title.Lighter(0.4f) : paper;
                    };
                }
                case 2:
                {
                    Rgba black = Hx("#141414"), orange = Hx("#E86A2E"), white = Hx("#EEEAE0"), teal = Hx("#2E9A9A");
                    return (u, v) =>
                    {
                        if (MathF.Abs(v - 0.28f - u * 0.6f) < 0.04f) return white;
                        float x = (u - 0.5f) * k, y = v - 0.6f, r = MathF.Sqrt(x * x + y * y);
                        if (r < 0.3f * k) return r > 0.19f * k && r < 0.22f * k ? black : r < 0.1f * k ? teal : orange;
                        if (WdText(u, v, 0.12f, 0.88f, 0.1f, 0.16f, 0.2f)) return white;
                        if (WdText(u, v, 0.25f, 0.75f, 0.05f, 0.075f, 0.5f)) return orange;
                        return black;
                    };
                }
                case 3:
                {
                    Rgba paper = Hx("#EEE6D0"), body = Hx("#E8B8A8"), red = Hx("#B83A3A"), blue = Hx("#3A5A9A"), ink = Hx("#4A3A34"), bone = Hx("#F4EEE0");
                    return (u, v) =>
                    {
                        if (WdText(u, v, 0.2f, 0.8f, 0.9f, 0.95f, 0.1f)) return red.Darker(0.3f);
                        float x = (u - 0.5f) * k;
                        if (WdIn(x, v, 0f, 0.78f, 0.06f, 0.06f)) return body;
                        if (WdIn(x, v, 0.015f, 0.6f, 0.025f, 0.03f)) return red;
                        if (WdIn(x, v, 0f, 0.56f, 0.11f, 0.17f))
                        {
                            if (MathF.Abs(x) < 0.01f) return bone;
                            if (v > 0.55f && WdFrac(v * 30f) < 0.3f && MathF.Abs(x) < 0.09f) return bone;
                            return MathF.Abs(x) > 0.07f && v < 0.52f ? blue.Lighter(0.4f) : body;
                        }
                        if (v > 0.14f && v < 0.4f && MathF.Abs(MathF.Abs(x) - 0.05f) < 0.03f) return body;
                        if (v > 0.45f && v < 0.7f && MathF.Abs(MathF.Abs(x) - 0.15f) < 0.02f) return body;
                        if (WdText(u, v, 0.05f, 0.25f, 0.62f, 0.64f, 0.1f) || WdText(u, v, 0.75f, 0.95f, 0.5f, 0.52f, 0.4f) || WdText(u, v, 0.05f, 0.25f, 0.35f, 0.37f, 0.7f)) return ink;
                        return paper;
                    };
                }
                case 4:
                {
                    Rgba back = Hx("#A8D0C8"), pad = Hx("#3A3A3E"), white = Hx("#F4F2EC");
                    return (u, v) =>
                    {
                        float x = u * k;
                        if (WdIn(x, v, 0.5f * k, 0.42f, 0.17f, 0.12f)) return pad;
                        if (WdIn(x, v, 0.33f * k, 0.6f, 0.06f, 0.05f) || WdIn(x, v, 0.44f * k, 0.67f, 0.06f, 0.05f) ||
                            WdIn(x, v, 0.56f * k, 0.67f, 0.06f, 0.05f) || WdIn(x, v, 0.67f * k, 0.6f, 0.06f, 0.05f)) return pad;
                        if (WdText(u, v, 0.2f, 0.8f, 0.12f, 0.17f, 0.4f)) return white;
                        return back;
                    };
                }
                case 5:
                {
                    Rgba red = Hx("#B8302E"), white = Hx("#F2EEE6"), crust = Hx("#D8A04A"), lattice = Hx("#A8702A"), filling = Hx("#A8283A"), band = Hx("#2A1E1A"), gold = Hx("#E8C04A");
                    return (u, v) =>
                    {
                        if (v > 0.84f) return WdText(u, v, 0.15f, 0.85f, 0.88f, 0.95f, 0.2f) ? gold : band;
                        float x = (u - 0.5f) * k, y = v - 0.48f, r = MathF.Sqrt(x * x + y * y);
                        float ang = MathF.Atan2(y, x) * 180f / MathF.PI;
                        if (r < 0.26f * k)
                        {
                            if (ang > -20f && ang < 25f) return r < 0.24f * k ? filling : crust;
                            return WdFrac((x + y) * 18f) < 0.18f || WdFrac((x - y) * 18f) < 0.18f ? lattice : crust;
                        }
                        if (r < 0.32f * k) return white;
                        return ((int)(u * 8f) + (int)(v * 12f)) % 2 == 0 ? red : white;
                    };
                }
                default:
                {
                    Rgba navy = Hx("#1E2A4A"), steel = Hx("#B8C0C8"), eye = Hx("#6AD8E8"), red = Hx("#C83A2E"), yellow = Hx("#E8C02E"), star = Hx("#D8D8E8");
                    int seed = a.Seed;
                    return (u, v) =>
                    {
                        if (WdText(u, v, 0.15f, 0.85f, 0.86f, 0.93f, 0.1f)) return yellow;
                        if (WdIn(u * k, v, 0.45f * k, 0.67f, 0.025f, 0.02f) || WdIn(u * k, v, 0.55f * k, 0.67f, 0.025f, 0.02f)) return eye;
                        if (WdBox(u, v, 0.38f, 0.62f, 0.6f, 0.74f)) return steel;
                        if (WdBox(u, v, 0.49f, 0.51f, 0.74f, 0.8f) || WdIn(u * k, v, 0.5f * k, 0.81f, 0.02f, 0.015f)) return red;
                        if (WdBox(u, v, 0.43f, 0.57f, 0.4f, 0.5f)) return red;
                        if (WdBox(u, v, 0.33f, 0.67f, 0.3f, 0.58f) || WdBox(u, v, 0.26f, 0.31f, 0.38f, 0.56f) || WdBox(u, v, 0.69f, 0.74f, 0.38f, 0.56f)) return steel.Darker(0.1f);
                        if (WdBox(u, v, 0.38f, 0.46f, 0.18f, 0.3f) || WdBox(u, v, 0.54f, 0.62f, 0.18f, 0.3f)) return steel.Darker(0.25f);
                        if (WdText(u, v, 0.25f, 0.75f, 0.06f, 0.09f, 0.6f)) return yellow.Darker(0.2f);
                        return IconCanvas.Hash01(seed, (int)(u * 40f), (int)(v * 60f)) > 0.96f ? star : navy;
                    };
                }
            }
        }

        // ------------------------------------------------------------------------------------------- mirrors

        /// <summary>
        /// A mirror. P kind: 0 a wide one in a plain frame, 1 a small oval, 2 a tall one in a thin black frame, 3 a wood frame
        /// with a carved crest. P w, h, d. Colour 0 the frame.
        /// </summary>
        private static void Mirror(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.8f), h = a.P("h", 0.7f), d = a.P("d", 0.04f);
            int kind = (int)a.P("kind", 0f);
            Rgba frame = a.C(0, "#B8BCC2"), glass = Hx("#C8D4DA"), dim = Hx("#9AAAB4"), shine = Hx("#EEF4F6");
            Func<float, float, Rgba> look = (u, v) =>
            {
                float streak = MathF.Abs(u - v * 0.6f - 0.2f);
                if (streak < 0.05f) return shine;
                return WdMix(glass, dim, MathF.Max(MathF.Abs(u - 0.5f), MathF.Abs(v - 0.5f)) * 1.6f - 0.3f);
            };
            if (kind == 1)
            {
                float rx = w * 0.5f - 0.02f, ry = h * 0.5f - 0.02f;
                var ring = new P3[33];
                for (int i = 0; i <= 32; i++)
                {
                    float t = i * MathF.PI * 2f / 32f;
                    ring[i] = new P3(rx * MathF.Cos(t), h * 0.5f + ry * MathF.Sin(t), 0f);
                }
                m.Surface = ItemSurface.Metal;
                Prim.Tube(m, Xf.Identity, ring, new[] { Math.Min(0.02f, d * 0.5f) }, 8, frame, false);
                Prim.Disc(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + 0.004f) * Xf.Scale(rx, ry, 1f) * Xf.RotX(90f), 1f, 0f, 32, P3.Up, frame.Darker(0.4f));
                Prim.Disc(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + 0.004f) * Xf.Scale(rx, ry, 1f) * Xf.RotX(-90f), 1f, 0f, 32, P3.Up, frame.Darker(0.4f));
                m.Surface = ItemSurface.Glass;
                Prim.Disc(m, Xf.Move(0f, h * 0.5f, 0f) * Xf.Scale(rx - 0.01f, ry - 0.01f, 1f) * Xf.RotX(90f), 1f, 0f, 32, P3.Up, glass);
                Prim.Disc(m, Xf.Move(-rx * 0.25f, h * 0.5f + ry * 0.2f, 0.001f) * Xf.Scale(rx * 0.12f, ry * 0.35f, 1f) * Xf.RotX(90f), 1f, 0f, 16, P3.Up, shine);
                m.Surface = ItemSurface.Plain;
                return;
            }
            float rail = kind == 2 ? 0.025f : kind == 3 ? 0.07f : 0.05f, crest = kind == 3 ? 0.12f : 0f;
            float fh = h - crest;
            m.Surface = kind == 3 ? ItemSurface.Wood : kind == 2 ? ItemSurface.Painted : ItemSurface.Metal;
            PictureFrame(m, 0f, 0f, w, fh, d, rail, frame);
            BackBoard(m, 0f, 0f, w, fh, d, frame.Darker(0.4f));
            if (crest > 0f)
            {
                var arch = new System.Collections.Generic.List<float> { -(w * 0.5f - rail), 0f, w * 0.5f - rail, 0f };
                for (int i = 0; i <= 12; i++)
                {
                    float t = i / 12f, x = (w * 0.5f - rail) * (1f - 2f * t);
                    arch.Add(x);
                    arch.Add(crest * (0.35f + 0.65f * MathF.Sin(t * MathF.PI)));
                }
                Prim.Extrude(m, Xf.Move(0f, fh - 0.005f, -d * 0.1f), arch.ToArray(), d * 0.8f, frame, frame.Darker(0.2f));
            }
            m.Surface = ItemSurface.Glass;
            WallFace(m, -w * 0.5f + rail, rail, w - 2f * rail, fh - 2f * rail, -d * 0.15f, 10, 12, look);
            m.Surface = ItemSurface.Plain;
        }

        // ------------------------------------------------------------------------------------------- curtains

        /// <summary>
        /// Curtains on a rod with brackets and finials. P kind: 0 a pair of pleated drapes drawn to the sides, 2 a short pair
        /// under a gathered valance, 3 strings of beads. P w, h, d. Colours: fabric (beads), rod, second fabric or bead.
        /// </summary>
        private static void Curtains(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.4f), h = a.P("h", 1.6f), d = a.P("d", 0.12f);
            int kind = (int)a.P("kind", 0f);
            Rgba cloth = a.C(0, "#7A2A34"), rod = a.C(1, "#6E5A44"), second = a.C(2, "#E8E0CC"), third = a.C(3, "#B8A0C8");
            float rodY = h - 0.035f, rodZ = -d * 0.5f + Math.Min(0.06f, d * 0.55f);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.5f + 0.03f, rodY, rodZ), new P3(w * 0.5f - 0.03f, rodY, rodZ), 0.011f, 10, rod);
            foreach (float s in Sides)
            {
                Prim.Sphere(m, Xf.Move(s * (w * 0.5f - 0.028f), rodY, rodZ), 0.026f, rod, 10);
                float bx = s * (w * 0.5f - 0.12f);
                Prim.Box(m, Xf.Move(bx, rodY + 0.012f, (rodZ - d * 0.5f) * 0.5f), 0.016f, 0.02f, rodZ + d * 0.5f, rod.Darker(0.2f));
                Prim.Box(m, Xf.Move(bx, rodY + 0.012f, -d * 0.5f + 0.003f), 0.04f, 0.07f, 0.006f, rod.Darker(0.2f));
            }
            if (kind == 3)
            {
                m.Surface = ItemSurface.Plain;
                int strands = Math.Max(8, (int)((w - 0.12f) / 0.028f));
                float span = w - 0.12f, len = rodY - 0.03f;
                int beads = Math.Max(6, (int)(len / 0.048f));
                for (int i = 0; i < strands; i++)
                {
                    float x = -span * 0.5f + span * i / (strands - 1);
                    for (int j = 0; j < beads; j++)
                    {
                        float y = rodY - 0.03f - j * len / beads;
                        Prim.Box(m, Xf.Move(x, y, rodZ), 0.022f, 0.04f, 0.016f, (i + j) % 3 == 0 ? second : (i + 2 * j) % 5 == 0 ? third : cloth);
                    }
                }
                return;
            }
            m.Surface = ItemSurface.Fabric;
            float top = rodY - 0.015f, bottom = 0f, panel = w * (kind == 2 ? 0.42f : 0.34f);
            int folds = Math.Max(5, (int)(panel / 0.07f));
            foreach (float s in Sides)
            {
                float x0 = s * (w * 0.5f - 0.05f), fw = panel / folds;
                for (int i = 0; i < folds; i++)
                {
                    float x = x0 - s * (i + 0.5f) * fw, zig = (i % 2 == 0 ? 1f : -1f);
                    float gather = kind == 2 ? 1f : 0.7f + 0.3f * i / folds;
                    Rgba c = i % 2 == 0 ? cloth : cloth.Darker(0.18f);
                    Prim.Box(m, Xf.Move(x, (top + bottom) * 0.5f, rodZ + zig * 0.012f) * Xf.RotY(zig * 32f), fw * 1.18f * gather, top - bottom, 0.006f, c);
                }
            }
            if (kind == 2)
            {
                int n = Math.Max(8, (int)(w / 0.06f));
                for (int i = 0; i < n; i++)
                {
                    float x = -w * 0.5f + 0.05f + (w - 0.1f) * (i + 0.5f) / n, zig = (i % 2 == 0 ? 1f : -1f);
                    Prim.Box(m, Xf.Move(x, top - 0.08f, rodZ + 0.02f + zig * 0.01f) * Xf.RotY(zig * 30f), (w - 0.1f) / n * 1.2f, 0.16f, 0.006f,
                        i % 2 == 0 ? second : second.Darker(0.15f));
                }
            }
            m.Surface = ItemSurface.Plain;
        }

        // ------------------------------------------------------------------------------------------- clocks

        /// <summary>A wall clock, round or (P square) square: a case, a white face, twelve marks, two hands. P w, d. Colour 0 the case.</summary>
        private static void WallClock(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.34f), d = a.P("d", 0.06f), r = w * 0.5f;
            bool square = a.Flag("square");
            Rgba body = a.C(0, "#2E2E30"), face = Hx("#F2F0EA"), ink = Hx("#1E1E20"), hand = a.C(1, "#1E1E20");
            float zf = d * 0.5f - 0.008f;
            if (square)
            {
                m.Surface = ItemSurface.Wood;
                Prim.Box(m, Xf.Move(0f, r, 0f), w, w, d, body);
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, Xf.Move(0f, r, zf), w * 0.84f, w * 0.84f, 0.018f, face);
            }
            else
            {
                m.Surface = ItemSurface.Plain;
                Prim.Cylinder(m, Xf.Move(0f, r, -d * 0.5f) * Xf.RotX(90f), r, d, 36, body);
                Prim.Disc(m, Xf.Move(0f, r, d * 0.5f + 0.001f) * Xf.RotX(90f), r * 0.86f, 0f, 36, P3.Up, face);
            }
            float zm = d * 0.5f + 0.003f;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * 30f, rad = ang * MathF.PI / 180f, len = i % 3 == 0 ? r * 0.16f : r * 0.08f;
                float at = r * 0.72f - len * 0.5f + r * 0.04f;
                Prim.Box(m, Xf.Move(MathF.Sin(rad) * at, r + MathF.Cos(rad) * at, zm) * Xf.RotZ(-ang), r * 0.04f, len, 0.003f, ink);
            }
            // Ten past ten.
            foreach ((float deg, float len, float thick, float dz) in new[] { (-55f, r * 0.42f, r * 0.07f, 0.006f), (60f, r * 0.66f, r * 0.045f, 0.009f) })
            {
                float rad = deg * MathF.PI / 180f;
                Prim.Box(m, Xf.Move(MathF.Sin(rad) * len * 0.4f, r + MathF.Cos(rad) * len * 0.4f, zm + dz) * Xf.RotZ(-deg), thick, len, 0.003f, hand);
            }
            Prim.Cylinder(m, Xf.Move(0f, r, zm) * Xf.RotX(90f), r * 0.06f, 0.014f, 10, hand);
        }

        // ------------------------------------------------------------------------------------------- trophies

        /// <summary>
        /// A skull mounted on a wooden shield, hung nose down. P kind: 0 cow, 1 bull, 2 ram, 3 pig, 4 stag with antlers, 5 doe,
        /// 6 a pair of antlers on a round plaque. Colours: bone, plaque, horn or antler.
        /// </summary>
        private static void MountedSkull(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)a.P("kind", 0f);
            float d = a.P("d", 0.2f);
            Rgba bone = a.C(0, "#E6DCC4"), wood = a.C(1, "#6E4A2E"), horn = a.C(2, "#8A7A5A"), dark = Hx("#2A2420");
            float zb = -d * 0.5f, zs = zb + 0.025f;
            m.Surface = ItemSurface.Wood;
            if (kind == 6)
            {
                Prim.Cylinder(m, Xf.Move(0f, 0.2f, zb) * Xf.RotX(90f), 0.085f, 0.03f, 24, wood);
                Prim.Ellipsoid(m, Xf.Move(0f, 0.21f, zs + 0.02f), 0.05f, 0.04f, 0.03f, bone, 12);
                m.Surface = ItemSurface.Matte;
                Antlers(m, 0.03f, 0.23f, zs + 0.03f, 1f, horn);
                m.Surface = ItemSurface.Plain;
                return;
            }
            // Shield, cranium (cx, cy, radii), muzzle and horns per animal.
            float pw, ph, py, cy, crx, cry, crz, my, mrx, mry, mrz;
            switch (kind)
            {
                case 1: pw = 0.28f; ph = 0.42f; py = 0.31f; cy = 0.45f; crx = 0.11f; cry = 0.09f; crz = 0.075f; my = 0.24f; mrx = 0.07f; mry = 0.19f; mrz = 0.055f; break;
                case 2: pw = 0.22f; ph = 0.34f; py = 0.23f; cy = 0.3f; crx = 0.075f; cry = 0.07f; crz = 0.065f; my = 0.17f; mrx = 0.045f; mry = 0.13f; mrz = 0.045f; break;
                case 3: pw = 0.2f; ph = 0.3f; py = 0.2f; cy = 0.27f; crx = 0.07f; cry = 0.07f; crz = 0.065f; my = 0.14f; mrx = 0.05f; mry = 0.1f; mrz = 0.05f; break;
                case 4: pw = 0.2f; ph = 0.34f; py = 0.25f; cy = 0.34f; crx = 0.06f; cry = 0.06f; crz = 0.055f; my = 0.19f; mrx = 0.038f; mry = 0.15f; mrz = 0.04f; break;
                case 5: pw = 0.18f; ph = 0.3f; py = 0.23f; cy = 0.32f; crx = 0.055f; cry = 0.055f; crz = 0.05f; my = 0.18f; mrx = 0.035f; mry = 0.14f; mrz = 0.038f; break;
                default: pw = 0.24f; ph = 0.4f; py = 0.32f; cy = 0.44f; crx = 0.09f; cry = 0.08f; crz = 0.07f; my = 0.24f; mrx = 0.06f; mry = 0.18f; mrz = 0.05f; break;
            }
            Prim.Extrude(m, Xf.Move(0f, py, zb + 0.0125f), ShieldOutline(pw, ph), 0.025f, wood, wood.Darker(0.25f));
            m.Surface = ItemSurface.Matte;
            float zc = zs + crz;
            // The braincase, broad and shallow, and the face tapering from the eyes down to the nose: a lathe flattened front to back.
            Prim.Ellipsoid(m, Xf.Move(0f, cy, zc), crx, cry * 0.9f, crz * 0.85f, bone, 16);
            float nose = my - mry, eyes = cy - cry * 0.35f;
            Rgba shade = bone.Darker(0.12f);
            Prim.Lathe(m, Xf.Move(0f, nose, zc - crz * 0.1f) * Xf.Scale(1f, 1f, mrz / mrx),
                new[] { mrx * (kind == 3 ? 0.85f : 0.55f), mrx * 0.8f, mrx, crx * 0.8f, crx * 0.55f },
                new[] { 0f, (eyes - nose) * 0.3f, (eyes - nose) * 0.65f, eyes - nose, eyes - nose + cry * 0.5f }, 16, bone,
                new[] { shade, bone, bone, bone, bone });
            if (kind == 3) Prim.Disc(m, Xf.Move(0f, nose, zc - crz * 0.1f) * Xf.Scale(1f, 1f, mrz / mrx), mrx * 0.85f, 0f, 16, new P3(0f, -1f, 0f), shade);
            float eyeR = crx * (kind >= 4 ? 0.32f : 0.26f);
            foreach (float s in Sides)
            {
                // The eye sockets sit at the sides of the face under a rim of bone, deep and dark.
                Xf orbit = Xf.Move(s * crx * 0.78f, eyes, zc + crz * 0.35f) * Xf.RotY(s * 40f);
                Prim.Torus(m, orbit * Xf.RotX(90f), eyeR, eyeR * 0.3f, 16, 6, bone);
                Prim.Disc(m, orbit * Xf.Move(0f, 0f, -eyeR * 0.15f) * Xf.RotX(90f), eyeR, 0f, 14, P3.Up, dark);
                // Nostrils at the end of the face, and a seam of the nasal bones up its middle.
                Prim.Ellipsoid(m, Xf.Move(s * mrx * 0.28f, nose + (eyes - nose) * 0.08f, zc - crz * 0.1f + mrz * 0.72f), mrx * 0.17f, mrx * 0.3f, mrz * 0.1f, dark, 8);
                switch (kind)
                {
                    case 0:
                        Prim.Tube(m, Xf.Identity, new[] { new P3(s * 0.07f, cy + 0.03f, zc), new P3(s * 0.15f, cy + 0.06f, zc + 0.02f), new P3(s * 0.21f, cy + 0.12f, zc + 0.03f), new P3(s * 0.23f, cy + 0.18f, zc + 0.02f) },
                            new[] { 0.024f, 0.018f, 0.011f, 0.004f }, 10, horn);
                        break;
                    case 1:
                        Prim.Tube(m, Xf.Identity, new[] { new P3(s * 0.09f, cy + 0.02f, zc), new P3(s * 0.24f, cy + 0.03f, zc + 0.03f), new P3(s * 0.36f, cy + 0.07f, zc + 0.04f), new P3(s * 0.43f, cy + 0.14f, zc + 0.02f) },
                            new[] { 0.034f, 0.026f, 0.016f, 0.005f }, 10, horn);
                        break;
                    case 2:
                    {
                        var path = new P3[14];
                        var radius = new float[14];
                        for (int i = 0; i < 14; i++)
                        {
                            float t = i / 13f, phi = (150f - t * 330f) * MathF.PI / 180f, rr = 0.085f - 0.05f * t;
                            path[i] = new P3(s * (0.115f + rr * MathF.Cos(phi)), cy + 0.01f + rr * MathF.Sin(phi), zc + 0.01f + 0.04f * t);
                            radius[i] = 0.03f - 0.022f * t;
                        }
                        Prim.Tube(m, Xf.Identity, path, radius, 10, horn);
                        break;
                    }
                    case 3:
                        Prim.Tube(m, Xf.Identity, new[] { new P3(s * mrx * 0.8f, nose + 0.04f, zc), new P3(s * mrx * 1.3f, nose + 0.07f, zc + 0.02f) }, new[] { 0.008f, 0.003f }, 6, bone.Lighter(0.1f));
                        break;
                }
            }
            Prim.Box(m, Xf.Move(0f, (eyes + nose) * 0.5f + (eyes - nose) * 0.12f, zc - crz * 0.1f + mrz * 0.95f), 0.004f, (eyes - nose) * 0.55f, 0.003f, shade);
            if (kind == 4) Antlers(m, 0.04f, cy + cry * 0.6f, zc, 1f, horn);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A pair of branching antlers rising from (±x0, y0), <paramref name="k"/> their scale.</summary>
        private static void Antlers(ItemMesh m, float x0, float y0, float z, float k, Rgba c)
        {
            foreach (float s in Sides)
            {
                P3 p0 = new P3(s * x0, y0, z), p1 = new P3(s * (x0 + 0.08f * k), y0 + 0.07f * k, z + 0.02f), p2 = new P3(s * (x0 + 0.16f * k), y0 + 0.16f * k, z + 0.03f);
                P3 p3 = new P3(s * (x0 + 0.2f * k), y0 + 0.28f * k, z + 0.02f), p4 = new P3(s * (x0 + 0.18f * k), y0 + 0.36f * k, z);
                Prim.Tube(m, Xf.Identity, new[] { p0, p1, p2, p3, p4 }, new[] { 0.016f * k, 0.014f * k, 0.011f * k, 0.008f * k, 0.004f * k }, 8, c);
                Prim.Tube(m, Xf.Identity, new[] { p1, new P3(p1.X - s * 0.02f * k, p1.Y + 0.1f * k, z + 0.03f) }, new[] { 0.01f * k, 0.004f * k }, 6, c);
                Prim.Tube(m, Xf.Identity, new[] { p2, new P3(p2.X - s * 0.02f * k, p2.Y + 0.11f * k, z + 0.03f) }, new[] { 0.009f * k, 0.003f * k }, 6, c);
                Prim.Tube(m, Xf.Identity, new[] { p3, new P3(p3.X + s * 0.05f * k, p3.Y + 0.07f * k, z + 0.02f) }, new[] { 0.007f * k, 0.003f * k }, 6, c);
            }
        }

        // ------------------------------------------------------------------------------------------- boards, maps and papers

        /// <summary>A cork board in a wooden frame, notes pinned to it. P w, h, d.</summary>
        private static void CorkBoard(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), h = a.P("h", 0.6f), d = a.P("d", 0.03f), rail = 0.03f;
            Rgba frame = a.C(0, "#A88458"), cork = Hx("#B88A5A");
            int seed = a.Seed;
            m.Surface = ItemSurface.Wood;
            PictureFrame(m, 0f, 0f, w, h, d, rail, frame);
            BackBoard(m, 0f, 0f, w, h, d, frame.Darker(0.4f));
            m.Surface = ItemSurface.Matte;
            float zc = d * 0.2f;
            WallFace(m, -w * 0.5f + rail, rail, w - 2f * rail, h - 2f * rail, zc, 24, 16,
                (u, v) => IconCanvas.Hash01(seed, (int)(u * 24f), (int)(v * 16f)) > 0.6f ? cork.Darker(0.12f) : cork);
            Rgba[] notes = { Hx("#F2F0E8"), Hx("#F0E07A"), Hx("#F0A8C0"), Hx("#A8D0F0"), Hx("#F2F0E8") };
            Rgba[] pins = { Hx("#C83A2E"), Hx("#2E5AA8"), Hx("#3A8A3A"), Hx("#E8C02E"), Hx("#C83A2E") };
            for (int i = 0; i < 5; i++)
            {
                float nx = -w * 0.32f + w * 0.16f * i + (a.Rand(i) - 0.5f) * 0.05f, ny = h * (i % 2 == 0 ? 0.62f : 0.38f) + (a.Rand(i + 9) - 0.5f) * 0.06f;
                float nw = 0.1f + 0.04f * a.Rand(i + 20), nh = 0.13f + 0.04f * a.Rand(i + 30), rot = (a.Rand(i + 40) - 0.5f) * 14f;
                Prim.Box(m, Xf.Move(nx, ny, zc + 0.002f) * Xf.RotZ(rot), nw, nh, 0.002f, notes[i]);
                for (int l = 0; l < 3; l++)
                    Prim.Box(m, Xf.Move(nx, ny, zc + 0.0035f) * Xf.RotZ(rot) * Xf.Move(0f, nh * (0.15f - l * 0.17f), 0f), nw * 0.7f, 0.006f, 0.0006f, Hx("#6A6A72"));
                m.Surface = ItemSurface.Plain;
                Prim.Sphere(m, Xf.Move(nx, ny + nh * 0.4f, zc + 0.01f), 0.008f, pins[i], 8);
                m.Surface = ItemSurface.Matte;
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A framed map of an invented country: coloured regions, a capital, a compass star, a legend. P w, h, d.</summary>
        private static void WallMap(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.2f), h = a.P("h", 0.8f), d = a.P("d", 0.02f), rail = 0.025f;
            Rgba frame = a.C(0, "#1E1E20"), sea = Hx("#A8C8E0"), border = Hx("#5A5048"), capital = Hx("#C83A2E"), grid = Hx("#8AB0CC");
            Rgba[] regions = { Hx("#E8D8A0"), Hx("#C8E0A8"), Hx("#F0C0A0"), Hx("#D8C0E0"), Hx("#E8E0B8"), Hx("#B8D8C8") };
            float k = (w - 2f * rail) / (h - 2f * rail);
            m.Surface = ItemSurface.Painted;
            PictureFrame(m, 0f, 0f, w, h, d, rail, frame);
            BackBoard(m, 0f, 0f, w, h, d, frame);
            m.Surface = ItemSurface.Matte;
            WallFace(m, -w * 0.5f + rail, rail, w - 2f * rail, h - 2f * rail, 0f, WdCells(w, 56f), WdCells(h, 56f), (u, v) =>
            {
                float x = (u - 0.5f) * k, y = v - 0.52f, r = MathF.Sqrt(x * x + y * y), t = MathF.Atan2(y, x);
                float coast = 0.34f + 0.05f * MathF.Sin(3f * t + 0.5f) + 0.03f * MathF.Sin(7f * t + 2f) + 0.015f * MathF.Sin(13f * t);
                if (WdIn(x, y, 0.08f, 0.06f, 0.02f, 0.02f)) return capital;
                if (WdBox(u, v, 0.03f, 0.2f, 0.04f, 0.18f)) return WdText(u, v, 0.05f, 0.18f, 0.08f, 0.1f, 0.2f) || WdText(u, v, 0.05f, 0.15f, 0.12f, 0.14f, 0.6f) ? border : Hx("#F2EEE4");
                if (WdIn(u * k, v, 0.92f * k, 0.86f, 0.05f, 0.05f) && (MathF.Abs(x - 0.42f * k) < 0.006f || MathF.Abs(v - 0.86f) < 0.006f)) return border;
                if (r < coast)
                {
                    if (coast - r < 0.008f) return border;
                    float sector = (t + MathF.PI) / (2f * MathF.PI) * 6f + 0.4f * MathF.Sin(r * 14f);
                    if (WdFrac(sector) < 0.035f && r > 0.04f) return border;
                    return regions[((int)sector % 6 + 6) % 6];
                }
                return WdFrac(u * 8f) < 0.03f || WdFrac(v * 6f) < 0.03f ? grid : sea;
            });
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A framed diploma: a cream mat, a printed certificate with a red seal. P w, h, d.</summary>
        private static void Diploma(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.32f), h = a.P("h", 0.42f), d = a.P("d", 0.03f), rail = 0.02f;
            Rgba frame = a.C(0, "#1E1E20"), mat = Hx("#E8DCC0"), paper = Hx("#F6F2E8"), ink = Hx("#3A3A42"), seal = Hx("#B8302E");
            m.Surface = ItemSurface.Wood;
            PictureFrame(m, 0f, 0f, w, h, d, rail, frame);
            BackBoard(m, 0f, 0f, w, h, d, frame);
            m.Surface = ItemSurface.Matte;
            WallFace(m, -w * 0.5f + rail, rail, w - 2f * rail, h - 2f * rail, 0f, 28, 36, (u, v) =>
            {
                if (u < 0.12f || u > 0.88f || v < 0.1f || v > 0.9f) return mat;
                if (WdText(u, v, 0.25f, 0.75f, 0.74f, 0.79f, 0.1f)) return ink;
                for (int l = 0; l < 4; l++)
                    if (WdText(u, v, 0.2f, 0.8f, 0.6f - l * 0.07f, 0.615f - l * 0.07f, l * 0.37f)) return ink.Lighter(0.35f);
                if (WdBox(u, v, 0.2f, 0.45f, 0.18f, 0.19f)) return ink;
                return paper;
            });
            m.Surface = ItemSurface.Plain;
            Prim.Disc(m, Xf.Move(w * 0.18f, h * 0.24f, 0.002f) * Xf.RotX(90f), w * 0.08f, 0f, 16, P3.Up, seal);
        }

        /// <summary>A pegboard on two battens, hooks in its holes, a coil of cord and a mallet hung on them. P w, h, d.</summary>
        private static void Pegboard(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.0f), h = a.P("h", 0.6f), d = a.P("d", 0.04f);
            Rgba board = a.C(0, "#C8A878"), hole = Hx("#4A3A2A"), steel = Hx("#9AA0A6");
            m.Surface = ItemSurface.Wood;
            foreach (float s in new[] { 0.15f, 0.85f })
                Prim.Box(m, Xf.Move(0f, h * s, -d * 0.5f + 0.01f), w * 0.9f, 0.04f, 0.02f, board.Darker(0.3f));
            Prim.Box(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + 0.025f), w, h, 0.01f, board);
            float zf = -d * 0.5f + 0.0302f;
            const float pitch = 0.05f;
            for (float x = -w * 0.5f + pitch; x < w * 0.5f - pitch * 0.5f; x += pitch)
                for (float y = pitch; y < h - pitch * 0.5f; y += pitch)
                    Prim.Quad(m, Xf.Identity, new P3(x - 0.005f, y - 0.005f, zf), new P3(x + 0.005f, y - 0.005f, zf), new P3(x + 0.005f, y + 0.005f, zf),
                        new P3(x - 0.005f, y + 0.005f, zf), P3.Forward, hole);
            m.Surface = ItemSurface.Metal;
            float[] hx = { -0.3f, -0.05f, 0.22f };
            foreach (float x in hx)
            {
                float y = h * 0.7f;
                Prim.Tube(m, Xf.Identity, new[] { new P3(x * w, y, zf), new P3(x * w, y, zf + 0.04f), new P3(x * w, y + 0.025f, zf + 0.05f) }, new[] { 0.004f }, 6, steel);
            }
            m.Surface = ItemSurface.Fabric;
            Prim.Torus(m, Xf.Move(hx[0] * w, h * 0.5f, zf + 0.02f) * Xf.RotX(90f), 0.08f, 0.015f, 20, 8, Hx("#C8B080"));
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(hx[2] * w, h * 0.5f, zf + 0.035f), 0.025f, 0.24f, 0.02f, Hx("#A07A4E"));
            Prim.Box(m, Xf.Move(hx[2] * w, h * 0.34f, zf + 0.035f), 0.1f, 0.05f, 0.05f, Hx("#7A5634"));
            m.Surface = ItemSurface.Plain;
        }

        // ------------------------------------------------------------------------------------------- signs and flags

        /// <summary>
        /// A sign for a wall. P kind: 0 a warning diamond, 1 a restricted-area notice, 2 a military notice with a star, 3 an
        /// out-of-fuel sign, 4 a for-sale sign, 5 a painted fruit-stand board, 6 a stop octagon, 7 a neon sign. P w, h, d.
        /// </summary>
        private static void WallSign(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), h = a.P("h", 0.45f), d = a.P("d", 0.02f);
            int kind = (int)a.P("kind", 0f);
            float cy = h * 0.5f, t = Math.Min(0.012f, d * 0.6f);
            Rgba white = Hx("#F2F0EA"), black = Hx("#1E1E20"), red = Hx("#C8302E");
            m.Surface = ItemSurface.Painted;
            switch (kind)
            {
                case 0:
                {
                    float z = SignPlate(m, cy, Polygon(4, h * 0.5f, 90f), d, t * 0.6f, black, black);
                    z = SignPlate(m, cy, Polygon(4, h * 0.44f, 90f), d, t, Hx("#E8C02E"), black);
                    Prim.Box(m, Xf.Move(0f, cy + h * 0.06f, z + 0.001f), w * 0.06f, h * 0.3f, 0.002f, black);
                    Prim.Box(m, Xf.Move(0f, cy - h * 0.18f, z + 0.001f), w * 0.07f, w * 0.07f, 0.002f, black);
                    break;
                }
                case 6:
                {
                    SignPlate(m, cy, Polygon(8, h * 0.5f, 22.5f), d, t * 0.6f, white, white);
                    float z = SignPlate(m, cy, Polygon(8, h * 0.46f, 22.5f), d, t, red, white);
                    for (int i = 0; i < 4; i++)
                        Prim.Box(m, Xf.Move(-w * 0.27f + i * w * 0.18f, cy, z + 0.001f), w * 0.13f, h * 0.22f, 0.002f, white);
                    break;
                }
                case 5:
                {
                    m.Surface = ItemSurface.Wood;
                    for (int i = 0; i < 3; i++)
                        Prim.Box(m, Xf.Move(0f, h * (i + 0.5f) / 3f, -d * 0.5f + t * 0.5f), w, h / 3f - 0.006f, t, Hx(i == 1 ? "#B08A5A" : "#A07A4E"));
                    float z = -d * 0.5f + t + 0.001f;
                    m.Surface = ItemSurface.Painted;
                    Prim.Disc(m, Xf.Move(-w * 0.3f, h * 0.45f, z) * Xf.RotX(90f), h * 0.2f, 0f, 20, P3.Up, Hx("#E88A2E"));
                    Prim.Disc(m, Xf.Move(-w * 0.12f, h * 0.38f, z + 0.001f) * Xf.RotX(90f), h * 0.15f, 0f, 20, P3.Up, Hx("#E8D040"));
                    Prim.Box(m, Xf.Move(-w * 0.27f, h * 0.68f, z + 0.002f) * Xf.RotZ(30f), h * 0.12f, h * 0.05f, 0.002f, Hx("#3E7A34"));
                    for (int i = 0; i < 2; i++)
                        Prim.Box(m, Xf.Move(w * 0.22f, h * (0.62f - i * 0.25f), z), w * 0.36f, h * 0.12f, 0.002f, white);
                    break;
                }
                case 7:
                {
                    m.Surface = ItemSurface.Painted;
                    Prim.Box(m, Xf.Move(0f, cy, -d * 0.5f + 0.01f), w, h, 0.02f, Hx("#141416"));
                    m.Surface = ItemSurface.Plain;
                    float z = -d * 0.5f + Math.Min(d * 0.7f, 0.05f);
                    Rgba pink = Hx("#FF4AA8"), cyan = Hx("#4AE8FF");
                    var star = new P3[11];
                    for (int i = 0; i <= 10; i++)
                    {
                        float ang = (90f + 36f * i) * MathF.PI / 180f, rr = i % 2 == 0 ? h * 0.32f : h * 0.14f;
                        star[i] = new P3(-w * 0.28f + rr * MathF.Cos(ang), cy + rr * MathF.Sin(ang), z);
                    }
                    Prim.Tube(m, Xf.Identity, star, new[] { 0.007f }, 6, pink, false);
                    var wave = new P3[16];
                    for (int i = 0; i < 16; i++)
                    {
                        float u = i / 15f;
                        wave[i] = new P3(-w * 0.02f + u * w * 0.44f, cy + h * 0.12f * MathF.Sin(u * MathF.PI * 3f), z);
                    }
                    Prim.Tube(m, Xf.Identity, wave, new[] { 0.007f }, 6, cyan);
                    var rim = new[] { new P3(-w * 0.46f, h * 0.08f, z), new P3(w * 0.46f, h * 0.08f, z), new P3(w * 0.46f, h * 0.92f, z), new P3(-w * 0.46f, h * 0.92f, z), new P3(-w * 0.46f, h * 0.08f, z) };
                    Prim.Tube(m, Xf.Identity, rim, new[] { 0.006f }, 6, cyan, false);
                    foreach (float s in Sides) Prim.Box(m, Xf.Move(s * w * 0.3f, cy, (z - d * 0.5f) * 0.5f + 0.01f), 0.012f, 0.012f, z + d * 0.5f - 0.02f, Hx("#5A5A60"));
                    break;
                }
                default:
                {
                    Rgba face, band, ink;
                    switch (kind)
                    {
                        case 1: face = white; band = red; ink = black; break;
                        case 2: face = Hx("#4E5A3A"); band = Hx("#3A4430"); ink = Hx("#E8E4D4"); break;
                        case 3: face = white; band = red; ink = black; break;
                        default: face = red; band = Hx("#8A2420"); ink = white; break;
                    }
                    float z = SignPlate(m, cy, RectOutline(w, h), d, t, face, face.Darker(0.2f));
                    float zz = z + 0.001f;
                    if (kind == 1 || kind == 2) Prim.Box(m, Xf.Move(0f, h * 0.82f, zz), w * 0.94f, h * 0.24f, 0.002f, band);
                    if (kind == 1)
                        for (int i = 0; i < 3; i++) Prim.Box(m, Xf.Move(-w * 0.28f + i * w * 0.28f, h * 0.82f, zz + 0.001f), w * 0.2f, h * 0.1f, 0.001f, white);
                    if (kind == 2)
                    {
                        Prim.Extrude(m, Xf.Move(0f, h * 0.45f, zz), StarOutline(h * 0.16f, 0.42f), 0.002f, ink, ink);
                        Prim.Box(m, Xf.Move(0f, h * 0.15f, zz), w * 0.6f, h * 0.06f, 0.002f, ink);
                    }
                    if (kind == 3)
                    {
                        foreach (float s in Sides)
                        {
                            Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.015f), cy, zz), 0.02f, h - 0.01f, 0.002f, band);
                            Prim.Box(m, Xf.Move(0f, cy + s * (h * 0.5f - 0.015f), zz), w - 0.01f, 0.02f, 0.002f, band);
                        }
                        Prim.Box(m, Xf.Move(-w * 0.2f, h * 0.45f, zz), w * 0.16f, h * 0.4f, 0.002f, ink);
                        Prim.Box(m, Xf.Move(-w * 0.1f, h * 0.58f, zz), w * 0.04f, h * 0.18f, 0.002f, ink);
                        Prim.Box(m, Xf.Move(-w * 0.2f, h * 0.45f, zz + 0.001f) * Xf.RotZ(40f), w * 0.04f, h * 0.7f, 0.002f, band);
                        for (int i = 0; i < 2; i++) Prim.Box(m, Xf.Move(w * 0.2f, h * (0.6f - i * 0.2f), zz), w * 0.36f, h * 0.08f, 0.002f, ink);
                    }
                    if (kind == 4)
                    {
                        Prim.Box(m, Xf.Move(0f, h * 0.36f, zz), w * 0.84f, h * 0.36f, 0.002f, white);
                        for (int i = 0; i < 3; i++) Prim.Box(m, Xf.Move(-w * 0.28f + i * w * 0.28f, h * 0.72f, zz), w * 0.22f, h * 0.16f, 0.002f, white);
                        Prim.Box(m, Xf.Move(0f, h * 0.36f, zz + 0.001f), w * 0.6f, h * 0.08f, 0.001f, band);
                    }
                    break;
                }
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A flag hung from a rod by its top edge. P kind: 0 stripes and a starred canton, 1 a blue office flag with a ring emblem. P w, h, d.</summary>
        private static void WallFlag(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.5f), h = a.P("h", 0.9f), d = a.P("d", 0.02f);
            int kind = (int)a.P("kind", 0f);
            float rodR = Math.Min(0.012f, d * 0.5f), clothH = h - rodR * 2f;
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.5f, h - rodR, 0f), new P3(w * 0.5f, h - rodR, 0f), rodR, 8, Hx("#7A5634"));
            m.Surface = ItemSurface.Fabric;
            Rgba red = Hx("#B8302E"), white = Hx("#F2F0EA"), blue = Hx("#2A3A6E"), gold = Hx("#D8B040");
            float k = w / clothH;
            Func<float, float, Rgba> paint;
            if (kind == 1)
                paint = (u, v) =>
                {
                    float x = (u - 0.5f) * k, y = v - 0.5f, r = MathF.Sqrt(x * x + y * y);
                    if (r > 0.22f && r < 0.27f) return gold;
                    if (r < 0.16f) return MathF.Abs(x) < 0.03f || MathF.Abs(y) < 0.03f ? gold : white;
                    return u < 0.03f || u > 0.97f ? gold : blue;
                };
            else
                paint = (u, v) =>
                {
                    if (u < 0.4f && v > 0.46f)
                    {
                        float su = u / 0.4f * 6f, sv = (v - 0.46f) / 0.54f * 5f;
                        bool star = MathF.Abs(WdFrac(su) - 0.5f) < 0.2f && MathF.Abs(WdFrac(sv) - 0.5f) < 0.2f;
                        return star ? white : blue;
                    }
                    return ((int)(v * 13f)) % 2 == 0 ? red : white;
                };
            WallFace(m, -w * 0.5f, 0f, w, clothH, -d * 0.5f + 0.004f, WdCells(w, 40f), WdCells(clothH, 40f), paint);
            Prim.Box(m, Xf.Move(0f, clothH * 0.5f, -d * 0.5f + 0.002f), w, clothH, 0.003f, kind == 1 ? blue : red.Darker(0.2f));
            m.Surface = ItemSurface.Plain;
        }
    }
}
