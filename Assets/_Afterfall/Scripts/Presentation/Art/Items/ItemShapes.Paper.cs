using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Paper goods, mostly lying flat: books, magazines, newspapers, notebooks, maps, envelopes, photos,
    /// cards, posters, sheets, money, notes, clipboards, calendars, cardboard, seed packets and playing cards.
    /// Colour 0 is the cover or paper, 1 the secondary print (title block, picture, band), 2 the detail
    /// (page edge on books, ink, marks). Print is blocks and lines only: nothing readable.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterPaper()
        {
            const string g = "paper";
            Add(g, "book", ItemPose.Flat, PaperBook);
            Add(g, "book_open", ItemPose.Flat, PaperBookOpen);
            Add(g, "paperback", ItemPose.Flat, PaperPaperback);
            Add(g, "periodical", ItemPose.Flat, PaperMagazine); // "magazine" is the weapons family's gun magazine
            Add(g, "newspaper", ItemPose.Flat, PaperNewspaper);
            Add(g, "comic", ItemPose.Flat, PaperComic);
            Add(g, "notebook", ItemPose.Flat, PaperNotebook);
            Add(g, "map", ItemPose.Flat, PaperMap);
            Add(g, "envelope", ItemPose.Flat, PaperEnvelope);
            Add(g, "photo", ItemPose.Flat, PaperPhoto);
            Add(g, "card", ItemPose.Flat, PaperCard);
            Add(g, "poster", ItemPose.Flat, PaperPoster);
            Add(g, "sheet", ItemPose.Flat, PaperSheetShape);
            Add(g, "money", ItemPose.Flat, PaperMoney);
            Add(g, "sticky_notes", ItemPose.Flat, PaperStickyNotes);
            Add(g, "clipboard", ItemPose.Flat, PaperClipboard);
            Add(g, "calendar", ItemPose.Flat, PaperCalendar);
            Add(g, "cardboard", ItemPose.Flat, PaperCardboard);
            Add(g, "seed_packet", ItemPose.Flat, PaperSeedPacket);
            Add(g, "playing_cards", ItemPose.Flat, PaperPlayingCards);
        }

        // ---------------------------------------------------------------- helpers (also used by the medical and electronics files)

        /// <summary>Colour <paramref name="index"/> when the art names one, else a colour derived from another.</summary>
        internal static Rgba PaperColorOr(ShapeArgs a, int index, Rgba derived) =>
            a.Art.Color(index, null) != null ? a.C(index, "#808080") : derived;

        /// <summary>A flat decal quad facing up at height <paramref name="y"/>, from (x0, z0) to (x1, z1).</summary>
        internal static void PaperDecal(ItemMesh m, Xf xf, float x0, float z0, float x1, float z1, float y, Rgba c) =>
            Prim.Quad(m, xf, new P3(x0, y, z0), new P3(x1, y, z0), new P3(x1, y, z1), new P3(x0, y, z1), P3.Up, c);

        /// <summary>A decal quad facing +Z at depth <paramref name="z"/>, from (x0, y0) to (x1, y1): panels on the fronts of upright items.</summary>
        internal static void PaperFrontDecal(ItemMesh m, Xf xf, float x0, float y0, float x1, float y1, float z, Rgba c) =>
            Prim.Quad(m, xf, new P3(x0, y0, z), new P3(x1, y0, z), new P3(x1, y1, z), new P3(x0, y1, z), P3.Forward, c);

        /// <summary>A rounded rectangle outline (x, y pairs) for <see cref="Prim.Extrude"/>.</summary>
        internal static float[] PaperRoundRect(float w, float h, float r, int seg = 3)
        {
            r = Math.Max(0f, Math.Min(r, Math.Min(w, h) * 0.5f - 1e-4f));
            if (r < 1e-4f) seg = 0;
            float hx = w * 0.5f - r, hy = h * 0.5f - r;
            float[] cx = { hx, -hx, -hx, hx }, cy = { hy, hy, -hy, -hy };
            var pts = new List<float>();
            for (int k = 0; k < 4; k++)
                for (int i = 0; i <= seg; i++)
                {
                    float ang = (k * 90f + (seg > 0 ? 90f * i / seg : 45f)) * MathF.PI / 180f;
                    pts.Add(cx[k] + (seg > 0 ? r * MathF.Cos(ang) : 0f));
                    pts.Add(cy[k] + (seg > 0 ? r * MathF.Sin(ang) : 0f));
                }
            return pts.ToArray();
        }

        /// <summary>An outline (x, z pairs seen from above) extruded upwards from <paramref name="y"/> by <paramref name="depth"/>.</summary>
        internal static void PaperPlate(ItemMesh m, Xf xf, float[] xz, float y, float depth, Rgba face, Rgba side) =>
            Prim.Extrude(m, xf * Xf.Move(0f, y + depth * 0.5f, 0f) * Xf.RotX(90f), xz, depth, face, side);

        /// <summary>A block of pages from <paramref name="y0"/> to <paramref name="y1"/>, its edges striped in two tones.</summary>
        internal static void PaperPages(ItemMesh m, Xf xf, float w, float d, float y0, float y1, Rgba c, int layers = 4)
        {
            layers = Math.Max(1, layers);
            float h = Math.Max(1e-4f, (y1 - y0) / layers);
            for (int i = 0; i < layers; i++)
                Prim.Box(m, xf * Xf.Move(0f, y0 + h * (i + 0.5f), 0f), w, h, d, i % 2 == 0 ? c : c.Darker(0.08f));
        }

        /// <summary>
        /// A flat strip (ribbon, strap, splint, clip) along a path: <paramref name="across"/> is the direction of its
        /// width (perpendicular to the path); its top faces <c>across × tangent</c>. <paramref name="topAt"/> colours
        /// the top per path point (straps, bands); null uses <paramref name="top"/>.
        /// </summary>
        internal static void PaperStrip(ItemMesh m, Xf xf, P3[] path, P3 across, float width, float thick, Rgba top, Rgba under, Rgba edge,
            bool closed = false, Func<int, Rgba> topAt = null)
        {
            int n = path.Length;
            if (n < 2) return;
            var nrm = new P3[n];
            var tan = new P3[n];
            for (int i = 0; i < n; i++)
            {
                P3 prev = closed ? path[(i - 1 + n) % n] : path[Math.Max(0, i - 1)];
                P3 next = closed ? path[(i + 1) % n] : path[Math.Min(n - 1, i + 1)];
                tan[i] = (next - prev).Normalized(P3.Right);
                nrm[i] = P3.Cross(across, tan[i]).Normalized(P3.Up);
            }
            P3 w = across * (width * 0.5f);
            int segs = closed ? n : n - 1;
            for (int f = 0; f < 4; f++)
            {
                int first = m.VertexCount;
                for (int i = 0; i < n; i++)
                {
                    P3 o = nrm[i] * (thick * 0.5f);
                    P3 p0, p1, fn;
                    Rgba c;
                    switch (f)
                    {
                        case 0: p0 = path[i] + o - w; p1 = path[i] + o + w; fn = nrm[i]; c = topAt != null ? topAt(i) : top; break;
                        case 1: p0 = path[i] - o - w; p1 = path[i] - o + w; fn = -nrm[i]; c = under; break;
                        case 2: p0 = path[i] + w - o; p1 = path[i] + w + o; fn = across; c = edge; break;
                        default: p0 = path[i] - w - o; p1 = path[i] - w + o; fn = -across; c = edge; break;
                    }
                    P3 wn = xf.Normal(fn);
                    m.Vertex(xf.Point(p0), wn, c);
                    m.Vertex(xf.Point(p1), wn, c);
                }
                for (int i = 0; i < segs; i++)
                {
                    int j = (i + 1) % n;
                    m.Quad(first + 2 * i, first + 2 * i + 1, first + 2 * j + 1, first + 2 * j);
                }
            }
            if (closed) return;
            for (int k = 0; k < 2; k++)
            {
                int i = k == 0 ? 0 : n - 1;
                P3 o = nrm[i] * (thick * 0.5f), en = k == 0 ? -tan[i] : tan[i];
                Prim.Quad(m, xf, path[i] - o - w, path[i] - o + w, path[i] + o + w, path[i] + o - w, en, edge);
            }
        }

        /// <summary>
        /// A sheet of paper <paramref name="w"/> × <paramref name="d"/> centred on the origin, lifted by
        /// <paramref name="lift"/>(u, v) (curls, folds), its top painted per cell by <paramref name="paint"/>(u, v)
        /// (u along X, v along Z, 0..1), its underside plain (<paramref name="backCells"/> 0 uses the top's grid).
        /// <paramref name="smooth"/> paints the grid's corners instead, blending colours across cells (photos).
        /// </summary>
        internal static void PaperSheet(ItemMesh m, Xf xf, float w, float d, int nx, int nz, Func<float, float, float> lift,
            Func<float, float, Rgba> paint, Rgba back, float thick = 0.0005f, int backCells = 0, bool smooth = false)
        {
            nx = Math.Max(1, nx);
            nz = Math.Max(1, nz);
            P3 Pos(float u, float v) => new P3((u - 0.5f) * w, lift != null ? lift(u, v) : 0f, (v - 0.5f) * d);
            P3 Nor(float u, float v)
            {
                const float e = 0.01f;
                P3 du = Pos(u + e, v) - Pos(u - e, v), dv = Pos(u, v + e) - Pos(u, v - e);
                return P3.Cross(dv, du).Normalized(P3.Up);
            }
            int Corner(float u, float v, Rgba c)
            {
                P3 n = Nor(u, v);
                return m.Vertex(xf.Point(Pos(u, v) + n * thick), xf.Normal(n), c);
            }
            if (smooth)
            {
                int top = m.VertexCount;
                for (int j = 0; j <= nz; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float u = (float)i / nx, v = (float)j / nz;
                        Corner(u, v, paint != null ? paint(u, v) : back);
                    }
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int q = top + j * (nx + 1) + i;
                        m.Quad(q, q + 1, q + nx + 2, q + nx + 1);
                    }
            }
            else
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float u0 = (float)i / nx, u1 = (float)(i + 1) / nx, v0 = (float)j / nz, v1 = (float)(j + 1) / nz;
                        Rgba c = paint != null ? paint((u0 + u1) * 0.5f, (v0 + v1) * 0.5f) : back;
                        m.Quad(Corner(u0, v0, c), Corner(u1, v0, c), Corner(u1, v1, c), Corner(u0, v1, c));
                    }
            int bx = backCells > 0 ? backCells : nx, bz = backCells > 0 ? backCells : nz;
            int first = m.VertexCount;
            for (int j = 0; j <= bz; j++)
                for (int i = 0; i <= bx; i++)
                {
                    float u = (float)i / bx, v = (float)j / bz;
                    m.Vertex(xf.Point(Pos(u, v)), xf.Normal(-Nor(u, v)), back);
                }
            for (int j = 0; j < bz; j++)
                for (int i = 0; i < bx; i++)
                {
                    int q = first + j * (bx + 1) + i;
                    m.Quad(q, q + 1, q + bx + 2, q + bx + 1);
                }
        }

        /// <summary>A ring of spiral-binding coils along X at height <paramref name="y"/> and depth <paramref name="z"/>.</summary>
        internal static void PaperSpiral(ItemMesh m, Xf xf, float x0, float x1, float y, float z, float radius, Rgba wire, int count = 0)
        {
            if (count <= 0) count = Math.Max(2, Math.Min(40, (int)((x1 - x0) / 0.009f)));
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < count; i++)
            {
                float x = x0 + (x1 - x0) * (i + 0.5f) / count;
                Prim.Torus(m, xf * Xf.Move(x, y, z) * Xf.RotZ(90f), radius, Math.Max(0.0007f, radius * 0.15f), 10, 4, wire);
            }
        }

        // ---------------------------------------------------------------- books and periodicals

        /// <summary>
        /// A hardcover book lying flat, spine to −X: P w (0.16 m), h (length, 0.235 m), thick (0.03 m, 0.006..0.2).
        /// Colours: cover, spine bands and title block, page edge. Has a ribbon bookmark.
        /// </summary>
        private static void PaperBook(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.16f), 0.05f, 0.6f), d = Math.Clamp(a.P("h", 0.235f), 0.06f, 0.8f), t = Math.Clamp(a.P("thick", 0.03f), 0.006f, 0.2f);
            Rgba cover = a.C(0, "#7B2D26"), band = a.C(1, "#D4AF37"), page = a.C(2, "#EFE8D6");
            float board = Math.Clamp(t * 0.1f, 0.0015f, 0.004f), over = Math.Min(0.004f, w * 0.025f), spineR = t * 0.5f;
            float sx = -w * 0.5f + spineR * 0.8f;
            m.Surface = ItemSurface.Matte;
            float px0 = sx, px1 = w * 0.5f - over;
            PaperPages(m, Xf.Move((px0 + px1) * 0.5f, 0f, 0f), px1 - px0, d - over * 2f, board, t - board, page, 4);
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, board * 0.5f, 0f), w, board, d, cover);
            Prim.Box(m, Xf.Move(0f, t - board * 0.5f, 0f), w, board, d, cover);
            Prim.Tube(m, Xf.Identity, new[] { new P3(sx, t * 0.5f, -d * 0.5f), new P3(sx, t * 0.5f, d * 0.5f) }, new[] { spineR }, 12, cover);
            foreach (float zb in new[] { -0.4f, -0.33f, 0.33f, 0.4f })
                Prim.Rod(m, Xf.Identity, new P3(sx, t * 0.5f, d * zb - 0.003f), new P3(sx, t * 0.5f, d * zb + 0.003f), spineR * 1.04f, 12, band);
            float y = t + 0.0004f;
            PaperDecal(m, Xf.Identity, -w * 0.18f, -d * 0.3f, w * 0.32f, -d * 0.13f, y, band);
            PaperDecal(m, Xf.Identity, -w * 0.08f, -d * 0.08f, w * 0.22f, -d * 0.05f, y, band);
            PaperDecal(m, Xf.Identity, -w * 0.38f, -d * 0.5f + 0.004f, -w * 0.34f, d * 0.5f - 0.004f, y, band);
            m.Surface = ItemSurface.Fabric;
            PaperStrip(m, Xf.Identity, new[] { new P3(w * 0.15f, t * 0.5f, d * 0.5f - 0.01f), new P3(w * 0.15f, t * 0.45f, d * 0.5f + 0.004f),
                new P3(w * 0.16f, t * 0.15f, d * 0.5f + 0.014f), new P3(w * 0.18f, 0.0005f, d * 0.5f + 0.03f) }, -P3.Right, 0.007f, 0.0006f, band, band.Darker(0.2f), band.Darker(0.2f));
        }

        /// <summary>
        /// Any book, magazine or manual lying open in the reader's hands: P w, h of a page (0.13 × 0.2 m). Colours: cover, band, page.
        /// </summary>
        private static void PaperBookOpen(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.14f), 0.1f, 0.17f), d = Math.Clamp(a.P("h", 0.21f), 0.15f, 0.25f);
            Rgba cover = a.C(0, "#7B2D26"), page = Rgba.Hex("#EFE8D6", White), ink = page.Darker(0.45f);
            const float board = 0.0025f, thick = 0.011f;
            foreach (float s in new[] { -1f, 1f })
            {
                // Each half rises a little to its outer edge; the leaves arch out of the fold.
                Xf half = Xf.RotZ(s * 7f);
                m.Surface = ItemSurface.Painted;
                Prim.Box(m, half * Xf.Move(s * w * 0.5f, board * 0.5f, 0f), w, board, d, cover);
                m.Surface = ItemSurface.Matte;
                Prim.Box(m, half * Xf.Move(s * (w * 0.5f - 0.002f), board + thick * 0.5f, 0f), w - 0.006f, thick, d - 0.008f, page);
                float y = board + thick + 0.0005f, x0 = s > 0f ? 0.018f : -w + 0.02f, x1 = x0 + w - 0.038f;
                for (int i = 0; i < 11; i++)
                {
                    float z = d * 0.4f - i * d * 0.075f;
                    PaperDecal(m, half, x0, z - 0.003f, i % 5 == 4 ? (x0 + x1) * 0.5f : x1, z, y, ink);
                }
            }
        }

        /// <summary>
        /// A paperback lying flat: P w (0.11 m), h (0.178 m), thick (0.022 m). Colours: cover, cover picture,
        /// page edge. Soft square spine and a glossy cover with a picture and title bars.
        /// </summary>
        private static void PaperPaperback(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.11f), 0.05f, 0.4f), d = Math.Clamp(a.P("h", 0.178f), 0.06f, 0.5f), t = Math.Clamp(a.P("thick", 0.022f), 0.004f, 0.12f);
            Rgba cover = a.C(0, "#2E6DB4"), art = a.C(1, "#F2C14E"), page = a.C(2, "#EDE3C8");
            const float c = 0.0008f;
            m.Surface = ItemSurface.Matte;
            PaperPages(m, Xf.Move(0.0005f, 0f, 0f), w - 0.002f, d - 0.002f, c, t - c, page, 4);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, c * 0.5f, 0f), w, c, d, cover);
            Prim.Box(m, Xf.Move(0f, t - c * 0.5f, 0f), w, c, d, cover);
            Prim.Box(m, Xf.Move(-w * 0.5f + c * 0.5f, t * 0.5f, 0f), c, t, d, cover);
            float y = t + 0.0003f;
            Rgba light = cover.Lighter(0.75f);
            PaperDecal(m, Xf.Identity, -w * 0.42f, -d * 0.08f, w * 0.42f, d * 0.42f, y, art);
            Prim.Disc(m, Xf.Identity, w * 0.15f, y + 0.0002f, 16, P3.Up, art.Lighter(0.5f));
            Prim.Extrude(m, Xf.Move(0f, y + 0.0003f, 0f) * Xf.RotX(90f), new[] { -w * 0.42f, d * 0.42f, -w * 0.1f, d * 0.12f, w * 0.12f, d * 0.3f, w * 0.26f, d * 0.2f, w * 0.42f, d * 0.34f, w * 0.42f, d * 0.42f }, 0.0003f, art.Darker(0.35f), art.Darker(0.35f));
            PaperDecal(m, Xf.Identity, -w * 0.36f, -d * 0.42f, w * 0.36f, -d * 0.3f, y, light);
            PaperDecal(m, Xf.Identity, -w * 0.24f, -d * 0.24f, w * 0.24f, -d * 0.19f, y, light);
        }

        /// <summary>
        /// A magazine lying flat: P w (0.21 m), h (0.275 m), thick (0.005 m). Colours: cover, cover photo, masthead.
        /// </summary>
        private static void PaperMagazine(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.21f), 0.08f, 0.5f), d = Math.Clamp(a.P("h", 0.275f), 0.1f, 0.6f), t = Math.Clamp(a.P("thick", 0.005f), 0.001f, 0.03f);
            Rgba cover = a.C(0, "#F4F1EA"), photo = a.C(1, "#4F8FBF"), mast = a.C(2, "#D63031");
            Xf at = Xf.RotY(-6f);
            m.Surface = ItemSurface.Matte;
            PaperPages(m, at, w - 0.0015f, d - 0.0015f, 0f, t - 0.0004f, new Rgba(0.96f, 0.95f, 0.93f), 3);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, at * Xf.Move(0f, t - 0.0002f, 0f), w, 0.0004f, d, cover);
            float y = t + 0.0002f;
            PaperDecal(m, at, -w * 0.46f, -d * 0.3f, w * 0.46f, d * 0.47f, y, photo);
            Prim.Disc(m, at * Xf.Move(w * 0.1f, 0f, d * 0.02f), w * 0.13f, y + 0.0002f, 18, P3.Up, photo.Darker(0.4f));
            Prim.Disc(m, at * Xf.Move(w * 0.1f, 0f, d * 0.36f) * Xf.Scale(1f, 1f, 0.5f), w * 0.26f, y + 0.0002f, 20, P3.Up, photo.Darker(0.4f));
            PaperDecal(m, at, -w * 0.46f, -d * 0.47f, w * 0.46f, -d * 0.33f, y, mast);
            for (int i = 0; i < 3; i++)
                PaperDecal(m, at, -w * 0.42f, d * (0.04f + 0.07f * i), -w * (0.2f - 0.04f * (i % 2)), d * (0.07f + 0.07f * i), y + 0.0004f, cover);
        }

        /// <summary>
        /// A newspaper folded in half, fold to −Z: P w (0.3 m), h (folded length, 0.2 m), thick (0.008 m).
        /// Colours: newsprint, photo, ink (headline and columns).
        /// </summary>
        private static void PaperNewspaper(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.3f), 0.1f, 0.6f), d = Math.Clamp(a.P("h", 0.2f), 0.08f, 0.5f), t = Math.Clamp(a.P("thick", 0.008f), 0.002f, 0.04f);
            Rgba paper = a.C(0, "#E6E2D6"), photo = a.C(1, "#8C8C88"), ink = a.C(2, "#2A2A2A");
            Xf at = Xf.RotY(5f);
            m.Surface = ItemSurface.Matte;
            PaperPages(m, at * Xf.Move(0f, 0f, t * 0.25f), w, d - t * 0.5f, 0f, t, paper, 3);
            Prim.Tube(m, at, new[] { new P3(-w * 0.5f, t * 0.5f, -d * 0.5f + t * 0.25f), new P3(w * 0.5f, t * 0.5f, -d * 0.5f + t * 0.25f) }, new[] { t * 0.5f }, 10, paper);
            float y = t + 0.0003f;
            Rgba text = Mix(paper, ink, 0.45f);
            PaperDecal(m, at, -w * 0.45f, -d * 0.4f, w * 0.3f, -d * 0.29f, y, ink);
            PaperDecal(m, at, -w * 0.45f, -d * 0.25f, w * 0.08f, -d * 0.19f, y, ink);
            PaperDecal(m, at, w * 0.02f, -d * 0.12f, w * 0.45f, d * 0.28f, y, photo);
            for (int col = 0; col < 2; col++)
            {
                float x0 = -w * 0.45f + col * w * 0.235f, x1 = x0 + w * 0.2f;
                for (int i = 0; i < 11; i++)
                {
                    float z = -d * 0.12f + i * d * 0.05f;
                    PaperDecal(m, at, x0, z, i == 10 ? x0 + w * 0.12f : x1, z + d * 0.022f, y, text);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                float z = d * 0.33f + i * d * 0.05f;
                PaperDecal(m, at, w * 0.02f, z, w * (i == 2 ? 0.3f : 0.45f), z + d * 0.022f, y, text);
            }
        }

        /// <summary>
        /// A comic book lying flat: P w (0.17 m), h (0.26 m), thick (0.003 m). Colours: cover, title banner, burst.
        /// </summary>
        private static void PaperComic(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.17f), 0.06f, 0.4f), d = Math.Clamp(a.P("h", 0.26f), 0.08f, 0.5f), t = Math.Clamp(a.P("thick", 0.003f), 0.001f, 0.02f);
            Rgba cover = a.C(0, "#F7D046"), banner = a.C(1, "#E03A3A"), burst = a.C(2, "#2D7FD3");
            Xf at = Xf.RotY(8f);
            m.Surface = ItemSurface.Matte;
            PaperPages(m, at, w - 0.001f, d - 0.001f, 0f, t - 0.0003f, new Rgba(0.93f, 0.91f, 0.85f), 2);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, at * Xf.Move(0f, t - 0.00015f, 0f), w, 0.0003f, d, cover);
            float y = t + 0.0002f;
            Rgba ink = new Rgba(0.12f, 0.12f, 0.14f);
            PaperDecal(m, at, -w * 0.5f, -d * 0.5f, w * 0.5f, -d * 0.29f, y, banner);
            PaperDecal(m, at, -w * 0.44f, -d * 0.46f, -w * 0.26f, -d * 0.33f, y + 0.0002f, White);
            PaperDecal(m, at, -w * 0.2f, -d * 0.44f, w * 0.42f, -d * 0.36f, y + 0.0002f, banner.Lighter(0.6f));
            Prim.Disc(m, at * Xf.Move(-w * 0.05f, 0f, d * 0.06f), w * 0.34f, y, 24, P3.Up, burst);
            Prim.Disc(m, at * Xf.Move(-w * 0.05f, 0f, d * 0.02f), w * 0.11f, y + 0.0002f, 16, P3.Up, burst.Darker(0.45f));
            Prim.Disc(m, at * Xf.Move(-w * 0.05f, 0f, d * 0.2f) * Xf.Scale(1f, 1f, 0.45f), w * 0.22f, y + 0.0002f, 16, P3.Up, burst.Darker(0.45f));
            var star = new List<float>();
            for (int i = 0; i < 20; i++)
            {
                float ang = i * MathF.PI * 2f / 20f, r = (i % 2 == 0 ? 0.15f : 0.09f) * w;
                star.Add(w * 0.25f + r * MathF.Cos(ang));
                star.Add(d * 0.32f + r * MathF.Sin(ang));
            }
            PaperPlate(m, at, star.ToArray(), y, 0.0004f, White, White);
            PaperDecal(m, at, -w * 0.5f, d * 0.46f, w * 0.5f, d * 0.5f, y + 0.0001f, ink);
        }

        /// <summary>
        /// A spiral notebook lying flat, coils along the top (−Z) edge: P w (0.15 m), h (0.21 m), thick (0.012 m).
        /// Colours: cover, label patch, spiral wire.
        /// </summary>
        private static void PaperNotebook(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.15f), 0.06f, 0.4f), d = Math.Clamp(a.P("h", 0.21f), 0.08f, 0.5f), t = Math.Clamp(a.P("thick", 0.012f), 0.003f, 0.05f);
            Rgba cover = a.C(0, "#2E86C1"), label = a.C(1, "#F4F1E4"), wire = a.C(2, "#B8BCC2");
            const float c = 0.0012f;
            m.Surface = ItemSurface.Matte;
            PaperPages(m, Xf.Identity, w - 0.003f, d - 0.003f, c, t - c, new Rgba(0.96f, 0.96f, 0.93f), 4);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, c * 0.5f, 0f), w, c, d, cover);
            Prim.Box(m, Xf.Move(0f, t - c * 0.5f, 0f), w, c, d, cover);
            float y = t + 0.0003f;
            m.Surface = ItemSurface.Matte;
            PaperDecal(m, Xf.Identity, -w * 0.3f, -d * 0.12f, w * 0.3f, d * 0.08f, y, label);
            Rgba line = Mix(label, cover, 0.6f);
            PaperDecal(m, Xf.Identity, -w * 0.24f, -d * 0.05f, w * 0.24f, -d * 0.04f, y + 0.0002f, line);
            PaperDecal(m, Xf.Identity, -w * 0.24f, d * 0.01f, w * 0.24f, d * 0.02f, y + 0.0002f, line);
            PaperDecal(m, Xf.Identity, -w * 0.5f, d * 0.36f, w * 0.5f, d * 0.4f, y, cover.Darker(0.25f));
            float zc = -d * 0.5f + 0.0015f, rc = t * 0.5f + 0.0045f, zh = zc + MathF.Sqrt(Math.Max(0f, rc * rc - t * t * 0.25f));
            for (int i = 0; i < 16; i++)
                Prim.Disc(m, Xf.Move(-w * 0.47f + w * 0.94f * (i + 0.5f) / 16f, 0f, zh), 0.0018f, t + 0.0003f, 8, P3.Up, new Rgba(0.1f, 0.1f, 0.12f));
            PaperSpiral(m, Xf.Identity, -w * 0.47f, w * 0.47f, t * 0.5f, zc, rc, wire, 16);
        }

        /// <summary>
        /// A road map opened out in accordion folds: P w (0.32 m), h (0.22 m), folds (panels, 4, 2..8).
        /// Colours: land, woods, water. Roads, a town and folds are drawn on top.
        /// </summary>
        private static void PaperMap(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.32f), 0.1f, 1f), d = Math.Clamp(a.P("h", 0.22f), 0.08f, 0.8f);
            int panels = (int)Math.Clamp(a.P("folds", 4f), 2f, 8f);
            Rgba land = a.C(0, "#EFE7CF"), woods = a.C(1, "#9CC48A"), water = a.C(2, "#6FA8DC");
            Rgba road = new Rgba(0.78f, 0.25f, 0.2f), lane = new Rgba(0.9f, 0.72f, 0.25f), town = new Rgba(0.72f, 0.68f, 0.64f);
            Rgba Paint(float u, float v)
            {
                if (MathF.Abs(v - (0.62f + 0.12f * MathF.Sin(u * 9f + 0.6f))) < 0.04f) return water;
                float lx = (u - 0.8f) / 0.11f, lz = (v - 0.24f) / 0.15f;
                if (lx * lx + lz * lz < 1f) return water;
                if (MathF.Abs(v - (0.12f + 0.8f * u)) < 0.034f) return road;
                if (MathF.Abs(u - (0.3f + 0.05f * MathF.Sin(v * 7f))) < 0.018f) return lane;
                if (u > 0.5f && u < 0.64f && v > 0.36f && v < 0.52f) return town;
                float f = MathF.Sin(u * 11f + 1.3f) * MathF.Sin(v * 9f + 0.4f) + 0.4f * MathF.Sin(u * 23f + v * 17f);
                return f > 0.5f ? woods : land;
            }
            float pw = w / panels, amp = Math.Min(0.02f, pw * 0.22f);
            int cellsX = Math.Max(2, 32 / panels);
            m.Surface = ItemSurface.Matte;
            for (int k = 0; k < panels; k++)
            {
                int kk = k;
                bool rising = k % 2 == 0;
                PaperSheet(m, Xf.Move(-w * 0.5f + pw * (k + 0.5f), 0.0005f, 0f), pw, d, cellsX, 22,
                    (u, v) => amp * (rising ? u : 1f - u),
                    (u, v) => Paint((kk + u) / panels, v), land.Darker(0.1f), 0.0005f, 1);
            }
        }

        /// <summary>
        /// An envelope, back up with its flaps: P w (0.22 m), h (0.11 m). Colours: paper, flap shading
        /// (default: the paper a shade darker), seal.
        /// </summary>
        private static void PaperEnvelope(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.22f), 0.06f, 0.5f), d = Math.Clamp(a.P("h", 0.11f), 0.04f, 0.4f);
            Rgba paper = a.C(0, "#F2EBDC"), flap = PaperColorOr(a, 1, paper.Darker(0.09f)), seal = a.C(2, "#A93226");
            const float t = 0.003f;
            Xf at = Xf.RotY(-7f);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, at * Xf.Move(0f, t * 0.5f, 0f), w, t, d, paper);
            PaperPlate(m, at, new[] { -w * 0.5f, d * 0.5f, w * 0.5f, d * 0.5f, w * 0.07f, -d * 0.02f, -w * 0.07f, -d * 0.02f }, t, 0.0005f, flap, flap.Darker(0.1f));
            PaperPlate(m, at, new[] { -w * 0.5f, -d * 0.5f, w * 0.5f, -d * 0.5f, 0f, d * 0.16f }, t + 0.0005f, 0.0005f, paper.Lighter(0.25f), flap.Darker(0.15f));
            m.Surface = ItemSurface.Painted;
            Prim.Lathe(m, at * Xf.Move(0f, t + 0.001f, d * 0.08f), new[] { d * 0.13f, d * 0.12f, d * 0.08f }, new[] { 0f, 0.0018f, 0.0024f }, 16, seal);
        }

        /// <summary>
        /// An instant photo print with a white border and a landscape: P w (0.088 m). Colours: border, sky, land.
        /// </summary>
        private static void PaperPhoto(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.088f), 0.03f, 0.4f), d = w * 1.22f;
            Rgba border = a.C(0, "#F6F4EE"), sky = a.C(1, "#8DBBE0"), land = a.C(2, "#5F8F4A");
            const float t = 0.0008f;
            Xf at = Xf.RotY(-12f);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, at * Xf.Move(0f, t * 0.5f, 0f), w, t, d, border);
            float pw = w * 0.86f, zc = -d * 0.5f + w * 0.07f + pw * 0.5f;
            Rgba sun = new Rgba(0.97f, 0.85f, 0.4f);
            m.Surface = ItemSurface.Plain;
            PaperSheet(m, at * Xf.Move(0f, t, zc), pw, pw, 18, 18, null, (u, v) =>
            {
                float h = 0.55f + 0.08f * MathF.Sin(u * 6f + 1f) + 0.05f * MathF.Sin(u * 15f);
                float sx = (u - 0.7f) / 0.1f, sz = (v - 0.25f) / 0.1f;
                if (sx * sx + sz * sz < 1f) return sun;
                if (v < h) return Mix(sky, sky.Lighter(0.5f), v / h);
                return Mix(land.Lighter(0.15f), land.Darker(0.25f), (v - h) / Math.Max(0.05f, 1f - h));
            }, border, 0.0002f, 1, true);
        }

        /// <summary>
        /// A plastic card with rounded corners: P w (0.0856 m), style (0 = chip and stripe, 1 = ID with photo).
        /// Colours: card, band or photo, chip or header band.
        /// </summary>
        private static void PaperCard(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.0856f), 0.03f, 0.3f), d = w * 0.63f;
            bool id = a.P("style", 0f) > 0.5f;
            Rgba body = a.C(0, id ? "#E8EEF2" : "#2E86C1"), band = a.C(1, id ? "#8FA3B5" : "#1B4F72"), chip = a.C(2, id ? "#2E6DB4" : "#D4AF37");
            const float t = 0.0009f;
            Xf at = Xf.RotY(-10f);
            m.Surface = ItemSurface.Plain;
            PaperPlate(m, at, PaperRoundRect(w, d, w * 0.04f), 0f, t, body, body.Darker(0.2f));
            float y = t + 0.0002f;
            if (id)
            {
                PaperPlate(m, at * Xf.Move(0f, 0f, -d * 0.37f), PaperRoundRect(w * 0.96f, d * 0.2f, w * 0.03f), t, 0.0002f, chip, chip);
                PaperDecal(m, at * Xf.Move(0f, 0f, d * 0.08f), -w * 0.44f, -d * 0.24f, -w * 0.12f, d * 0.36f, y, band);
                Prim.Disc(m, at * Xf.Move(-w * 0.28f, 0f, d * 0.08f), w * 0.07f, y + 0.0002f, 14, P3.Up, band.Darker(0.35f));
                Rgba ink = new Rgba(0.35f, 0.38f, 0.42f);
                for (int i = 0; i < 4; i++)
                    PaperDecal(m, at, -w * 0.06f, -d * 0.12f + i * d * 0.13f, w * (0.4f - 0.08f * (i % 2)), -d * 0.06f + i * d * 0.13f, y, ink);
            }
            else
            {
                PaperDecal(m, at, -w * 0.5f + 0.002f, d * 0.12f, w * 0.5f - 0.002f, d * 0.3f, y, band);
                m.Surface = ItemSurface.Metal;
                PaperPlate(m, at * Xf.Move(-w * 0.3f, 0f, -d * 0.1f), PaperRoundRect(w * 0.15f, w * 0.12f, w * 0.02f), t, 0.0003f, chip, chip.Darker(0.2f));
                Rgba line = chip.Darker(0.35f);
                PaperDecal(m, at, -w * 0.3f - w * 0.075f, -d * 0.1f - 0.0003f, -w * 0.3f + w * 0.075f, -d * 0.1f + 0.0003f, t + 0.0004f, line);
                PaperDecal(m, at, -w * 0.3f - 0.0003f, -d * 0.1f - w * 0.06f, -w * 0.3f + 0.0003f, -d * 0.1f + w * 0.06f, t + 0.0004f, line);
                m.Surface = ItemSurface.Plain;
                for (int i = 0; i < 4; i++)
                    PaperDecal(m, at, -w * 0.4f + i * w * 0.2f, d * 0.36f, -w * 0.25f + i * w * 0.2f, d * 0.41f, y, body.Lighter(0.55f));
            }
        }

        /// <summary>
        /// A poster lying half unrolled, its top still rolled up: P l (width, 0.42 m), r (roll radius, 0.028 m),
        /// open (laid-out length / width, 0.75; 0 = a closed roll held by two bands). Colours: paper back
        /// (outside of the roll, border), accent (sun disc and bands), print (picture).
        /// </summary>
        private static void PaperPoster(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.42f), 0.15f, 1.5f), r = Math.Clamp(a.P("r", 0.028f), 0.01f, 0.1f), open = Math.Clamp(a.P("open", 0.75f), 0f, 2f);
            Rgba back = a.C(0, "#EFEAE0"), accent = a.C(1, "#F2C14E"), print = a.C(2, "#2E86C1");
            float spread = open < 0.05f ? 0f : l * open;
            Xf at = Xf.RotY(open < 0.05f ? -30f : -10f);
            // The roll stands on Y in its own frame; RotZ(−90) lays it along +X.
            Xf roll = at * Xf.Move(-l * 0.5f, r, -spread * 0.5f) * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Matte;
            float core = r * 0.3f;
            var p = new Profile();
            const int rings = 5;
            for (int i = 0; i <= rings; i++)
            {
                float rr = core + (r - core) * i / rings;
                Rgba c = i % 2 == 0 ? back : print;
                if (i > 0) p.Crease(c);
                p.At(rr, 0f, c);
            }
            p.Crease(back).At(r, l, back).Crease(print);
            for (int i = rings - 1; i >= 0; i--)
            {
                float rr = core + (r - core) * i / rings;
                Rgba c = i % 2 == 0 ? print : back;
                p.At(rr, l, c).Crease(i % 2 == 0 ? back : print);
            }
            p.At(core, l, print.Darker(0.3f)).Crease(print.Darker(0.3f)).At(core, 0f, print.Darker(0.3f));
            p.Lathe(m, roll, 18, false, false);
            if (spread <= 0f)
            {
                m.Surface = ItemSurface.Rubber;
                foreach (float s in new[] { 0.22f, 0.78f })
                    Prim.Torus(m, roll * Xf.Move(0f, l * s, 0f), r * 1.02f, Math.Max(0.0015f, r * 0.09f), 18, 5, accent);
                return;
            }
            // The laid-out part runs from under the roll towards +Z, picture up, its end curling a little.
            Rgba hills = print.Darker(0.35f);
            PaperSheet(m, at, l * 0.995f, spread, 26, 18, (u, v) =>
            {
                float k = Math.Max(0f, (v - 0.86f) / 0.14f);
                return 0.0004f + 0.03f * spread * k * k;
            }, (u, v) =>
            {
                if (u < 0.05f || u > 0.95f || v > 0.93f) return back;
                if (v > 0.76f && v < 0.86f && u > 0.18f && u < 0.82f) return back;
                if (v > 0.76f) return print.Darker(0.15f);
                float dx = (u - 0.64f) * l, dz = (v - 0.32f) * spread;
                if (dx * dx + dz * dz < l * l * 0.02f) return accent;
                if (v > 0.56f + 0.1f * MathF.Sin(u * 9f + 1f)) return hills;
                return Mix(print, print.Lighter(0.35f), v);
            }, back.Darker(0.05f), 0.0004f, 4);
        }

        /// <summary>
        /// A sheet of printed paper with a curled corner: P w (0.21 m), h (0.297 m), curl (0..1, 0.5).
        /// Colours: paper, text lines, heading.
        /// </summary>
        private static void PaperSheetShape(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.21f), 0.05f, 1f), d = Math.Clamp(a.P("h", 0.297f), 0.05f, 1.2f), curl = Math.Clamp(a.P("curl", 0.5f), 0f, 1f);
            Rgba paper = a.C(0, "#F7F6F1"), text = a.C(1, "#9AA0A6"), head = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Matte;
            const int nx = 12, nz = 18;
            PaperSheet(m, Xf.RotY(-8f), w, d, nx, nz, (u, v) =>
            {
                float s = Math.Max(0f, (u + v - 1.35f) / 0.65f);
                return 0.0006f + 0.002f * MathF.Sin(u * MathF.PI) + curl * 0.09f * w * s * s;
            }, (u, v) =>
            {
                int i = (int)(u * nx), j = (int)(v * nz);
                if (j == 2 && i >= 1 && i <= 7) return head;
                if (j >= 4 && j <= 16 && j % 2 == 0 && i >= 1 && i <= 10 - ((j * 7) % 4)) return text;
                return paper;
            }, paper.Darker(0.06f));
        }

        /// <summary>
        /// A banded bundle of banknotes with a loose note under it: P w (note length, 0.156 m), thick (0.01 m).
        /// Colours: note, paper band, print.
        /// </summary>
        private static void PaperMoney(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.156f), 0.06f, 0.3f), d = w * 0.42f, t = Math.Clamp(a.P("thick", 0.01f), 0.001f, 0.06f);
            Rgba note = a.C(0, "#86A873"), band = a.C(1, "#E9DFBE"), print = a.C(2, "#4C6B3C");
            Xf at = Xf.RotY(-8f);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.RotY(16f) * Xf.Move(w * 0.12f, 0.0002f, d * 0.22f), w, 0.0004f, d, note.Darker(0.05f));
            PaperDecal(m, Xf.RotY(16f) * Xf.Move(w * 0.12f, 0f, d * 0.22f), w * 0.2f, -d * 0.3f, w * 0.42f, d * 0.3f, 0.00045f, print.Lighter(0.3f));
            PaperPages(m, at, w, d, 0.0004f, 0.0004f + t, note, 4);
            float y = 0.0004f + t + 0.0002f;
            PaperDecal(m, at, -w * 0.46f, -d * 0.4f, w * 0.46f, d * 0.4f, y, note.Lighter(0.2f));
            PaperDecal(m, at, -w * 0.42f, -d * 0.3f, w * 0.42f, d * 0.3f, y + 0.0001f, note);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Disc(m, at * Xf.Move(s * w * 0.29f, 0f, 0f) * Xf.Scale(0.8f, 1f, 1f), d * 0.24f, y + 0.0002f, 16, P3.Up, print.Lighter(0.35f));
                Prim.Disc(m, at * Xf.Move(s * w * 0.29f, 0f, 0f) * Xf.Scale(0.8f, 1f, 1f), d * 0.15f, y + 0.0003f, 14, P3.Up, print);
                PaperDecal(m, at, s * w * 0.44f - w * 0.03f, -d * 0.38f, s * w * 0.44f + w * 0.03f, -d * 0.26f, y + 0.0002f, print);
                PaperDecal(m, at, s * w * 0.44f - w * 0.03f, d * 0.26f, s * w * 0.44f + w * 0.03f, d * 0.38f, y + 0.0002f, print);
            }
            float bandTop = 0.0004f + t + 0.0008f;
            Prim.Box(m, at * Xf.Move(0f, bandTop * 0.5f, 0f), w * 0.22f, bandTop, d + 0.0012f, band);
            PaperDecal(m, at, -w * 0.06f, -d * 0.2f, w * 0.06f, d * 0.2f, bandTop + 0.0002f, band.Darker(0.18f));
        }

        /// <summary>
        /// A pad of sticky notes, the top note curling, with scribbles: P w (0.076 m), thick (0.012 m).
        /// Colours: note, adhesive strip (default: a shade darker), ink.
        /// </summary>
        private static void PaperStickyNotes(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("w", 0.076f), 0.03f, 0.2f), t = Math.Clamp(a.P("thick", 0.012f), 0.002f, 0.05f);
            Rgba pad = a.C(0, "#F7DC6F"), strip = PaperColorOr(a, 1, pad.Darker(0.1f)), ink = a.C(2, "#2C5AA0");
            Xf at = Xf.RotY(-10f);
            m.Surface = ItemSurface.Matte;
            PaperPages(m, at, s, s, 0f, t - 0.0005f, pad, 5);
            const int n = 12;
            PaperSheet(m, at * Xf.Move(0f, t - 0.0005f, 0f), s, s, n, n, (u, v) =>
            {
                float k = Math.Max(0f, (u + v - 1.3f) / 0.7f);
                return 0.0002f + 0.35f * s * k * k;
            }, (u, v) =>
            {
                int i = (int)(u * n), j = (int)(v * n);
                if (j <= 1) return strip;
                if ((j == 4 && i >= 2 && i <= 9) || (j == 6 && i >= 2 && i <= 7) || (j == 8 && i >= 2 && i <= 8)) return ink;
                return pad.Lighter(0.08f);
            }, pad.Darker(0.06f));
        }

        /// <summary>
        /// A clipboard with a sheet under its metal clip: P w (0.23 m), h (0.32 m). Colours: board, paper, clip.
        /// </summary>
        private static void PaperClipboard(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.23f), 0.1f, 0.5f), d = Math.Clamp(a.P("h", 0.32f), 0.12f, 0.6f);
            Rgba board = a.C(0, "#9A6A3A"), paper = a.C(1, "#F6F5F0"), clip = a.C(2, "#B8BCC2");
            const float t = 0.004f;
            m.Surface = ItemSurface.Wood;
            PaperPlate(m, Xf.Identity, PaperRoundRect(w, d, w * 0.05f), 0f, t, board, board.Darker(0.18f));
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, t + 0.0004f, d * 0.035f), w * 0.88f, 0.0008f, d * 0.86f, paper);
            float y = t + 0.001f;
            Rgba line = Mix(paper, new Rgba(0.3f, 0.32f, 0.36f), 0.45f);
            PaperDecal(m, Xf.Identity, -w * 0.36f, -d * 0.24f, w * 0.1f, -d * 0.2f, y, line.Darker(0.35f));
            for (int i = 0; i < 12; i++)
            {
                float z = -d * 0.14f + i * d * 0.048f;
                PaperDecal(m, Xf.Identity, -w * 0.36f, z, w * (0.36f - 0.1f * ((i * 5) % 3)), z + d * 0.012f, y, line);
            }
            m.Surface = ItemSurface.Metal;
            float zc = -d * 0.5f + 0.03f;
            Prim.Box(m, Xf.Move(0f, t + 0.0015f, zc), w * 0.46f, 0.003f, 0.034f, clip);
            PaperStrip(m, Xf.Identity, new[] { new P3(0f, t + 0.006f, zc - 0.012f), new P3(0f, t + 0.011f, zc + 0.002f), new P3(0f, t + 0.008f, zc + 0.02f), new P3(0f, t + 0.0022f, zc + 0.032f) },
                -P3.Right, w * 0.4f, 0.0014f, clip.Lighter(0.1f), clip.Darker(0.2f), clip.Darker(0.1f));
            Prim.Tube(m, Xf.Identity, new[] { new P3(-w * 0.21f, t + 0.006f, zc - 0.012f), new P3(w * 0.21f, t + 0.006f, zc - 0.012f) }, new[] { 0.0045f }, 10, clip.Darker(0.1f));
            foreach (float s in new[] { -1f, 1f })
                Prim.Cylinder(m, Xf.Move(s * w * 0.17f, t + 0.003f, zc + 0.008f), 0.0025f, 0.0012f, 8, clip.Lighter(0.2f));
        }

        /// <summary>
        /// A wall calendar lying open: picture page above, month grid below, spiral between: P w (0.3 m),
        /// h (page height, 0.2 m). Colours: page, picture, marks (header band and a marked day), spiral wire.
        /// </summary>
        private static void PaperCalendar(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.3f), 0.1f, 0.6f), dp = Math.Clamp(a.P("h", 0.2f), 0.06f, 0.5f);
            Rgba page = a.C(0, "#F7F6F1"), pic = a.C(1, "#5B8DB8"), mark = a.C(2, "#C0392B");
            const float t = 0.0012f, gap = 0.005f;
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, t * 0.5f, -gap - dp * 0.5f), w, t, dp, page);
            PaperPages(m, Xf.Move(0f, 0f, gap + dp * 0.5f), w, dp, 0f, t * 3f, page, 3);
            float yu = t + 0.0003f, yl = t * 3f + 0.0003f;
            float z0 = -gap - dp + dp * 0.08f, z1 = -gap - dp * 0.06f;
            m.Surface = ItemSurface.Plain;
            PaperDecal(m, Xf.Identity, -w * 0.45f, z0, w * 0.45f, z1, yu, pic);
            Rgba hill = pic.Darker(0.45f);
            PaperPlate(m, Xf.Identity, new[] { -w * 0.45f, z1, -w * 0.2f, z0 + (z1 - z0) * 0.35f, -w * 0.02f, z0 + (z1 - z0) * 0.62f, w * 0.18f, z0 + (z1 - z0) * 0.3f, w * 0.45f, z0 + (z1 - z0) * 0.7f, w * 0.45f, z1 },
                yu, 0.0003f, hill, hill);
            Prim.Disc(m, Xf.Move(w * 0.28f, 0f, z0 + (z1 - z0) * 0.25f), dp * 0.07f, yu + 0.0002f, 14, P3.Up, new Rgba(0.98f, 0.9f, 0.6f));
            Prim.Disc(m, Xf.Move(0f, 0f, -gap - dp + dp * 0.035f), 0.0035f, yu + 0.0001f, 10, P3.Up, new Rgba(0.2f, 0.2f, 0.22f));
            m.Surface = ItemSurface.Matte;
            float lz0 = gap + dp * 0.06f;
            PaperDecal(m, Xf.Identity, -w * 0.45f, lz0, w * 0.45f, lz0 + dp * 0.12f, yl, mark);
            Rgba cell = new Rgba(0.84f, 0.85f, 0.86f);
            float cw = w * 0.9f / 7f, ch = dp * 0.74f / 5f;
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 7; c++)
                {
                    float x0 = -w * 0.45f + c * cw, zz = lz0 + dp * 0.16f + r * ch;
                    bool marked = r == 2 && c == 4;
                    PaperDecal(m, Xf.Identity, x0 + cw * 0.08f, zz + ch * 0.1f, x0 + cw * 0.92f, zz + ch * 0.9f, yl, marked ? mark.Lighter(0.35f) : cell);
                }
            PaperSpiral(m, Xf.Identity, -w * 0.46f, w * 0.46f, 0.0062f, 0f, 0.0055f, a.C(3, "#9AA0A6"), 18);
        }

        /// <summary>
        /// A torn piece of corrugated cardboard: P w (0.38 m), h (0.28 m). Colours: liner, flutes (the edge),
        /// print (arrows and a block); a fold crease.
        /// </summary>
        private static void PaperCardboard(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.38f), 0.08f, 1.2f), d = Math.Clamp(a.P("h", 0.28f), 0.06f, 1.2f);
            Rgba liner = a.C(0, "#B88E5C"), flute = a.C(1, "#8A6239"), print = a.C(2, "#3A3A3A");
            var outline = new List<float> { -w * 0.5f, -d * 0.5f, w * 0.46f, -d * 0.5f };
            for (int k = 1; k < 6; k++)
            {
                outline.Add(w * 0.5f - 0.006f - 0.028f * a.Rand(k) - (k % 2) * 0.012f);
                outline.Add(-d * 0.5f + d * k / 6f);
            }
            outline.Add(w * 0.47f);
            outline.Add(d * 0.5f);
            outline.Add(-w * 0.5f);
            outline.Add(d * 0.5f);
            float[] xz = outline.ToArray();
            Xf at = Xf.RotY(6f);
            m.Surface = ItemSurface.Matte;
            PaperPlate(m, at, xz, 0f, 0.0008f, liner.Darker(0.08f), liner.Darker(0.12f));
            PaperPlate(m, at, xz, 0.0008f, 0.0034f, flute, flute);
            PaperPlate(m, at, xz, 0.0042f, 0.0008f, liner, liner.Darker(0.05f));
            float y = 0.005f + 0.0002f;
            PaperDecal(m, at, -w * 0.5f, -d * 0.16f, w * 0.44f, -d * 0.14f, y, liner.Darker(0.22f));
            foreach (float x in new[] { -w * 0.32f, -w * 0.2f })
            {
                float z = d * 0.2f, s = d * 0.09f;
                PaperPlate(m, at, new[] { x, z - s, x + s * 0.6f, z - s * 0.3f, x + s * 0.22f, z - s * 0.3f, x + s * 0.22f, z + s * 0.6f,
                    x - s * 0.22f, z + s * 0.6f, x - s * 0.22f, z - s * 0.3f, x - s * 0.6f, z - s * 0.3f }, 0.005f, 0.0003f, print, print);
            }
            PaperPlate(m, at * Xf.Move(w * 0.14f, 0f, d * 0.24f), PaperRoundRect(w * 0.22f, d * 0.1f, 0.004f), 0.005f, 0.0002f, print, print);
        }

        /// <summary>
        /// A seed packet with a picture of its crop: P w (0.09 m). Colours: packet paper, leaves, fruit.
        /// </summary>
        private static void PaperSeedPacket(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.09f), 0.04f, 0.25f), d = w * 1.45f, t = w * 0.1f;
            Rgba paper = a.C(0, "#F2E6C2"), leaf = a.C(1, "#5E9E3A"), fruit = a.C(2, "#D9442B");
            Xf at = Xf.RotY(-8f);
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, at * Xf.Move(0f, t * 0.5f, d * 0.04f), w * 0.5f, t * 0.5f, d * 0.46f, 0.2f, 0.12f, 20, paper);
            Prim.Box(m, at * Xf.Move(0f, t * 0.42f, -d * 0.44f), w, t * 0.84f, d * 0.12f, paper.Darker(0.12f));
            float y = t + 0.0003f;
            PaperDecal(m, at, -w * 0.38f, -d * 0.26f, w * 0.38f, d * 0.3f, y, paper.Lighter(0.65f));
            PaperDecal(m, at, -w * 0.38f, d * 0.34f, w * 0.38f, d * 0.42f, y, leaf.Darker(0.35f));
            m.Surface = ItemSurface.Plain;
            Prim.Ellipsoid(m, at * Xf.Move(0f, y, d * 0.06f), w * 0.24f, 0.0025f, w * 0.24f, fruit, 16);
            Prim.Ellipsoid(m, at * Xf.Move(-w * 0.07f, y + 0.0012f, d * 0.02f), w * 0.07f, 0.0016f, w * 0.05f, fruit.Lighter(0.45f), 10);
            foreach (float s in new[] { -1f, 1f })
                Prim.Ellipsoid(m, at * Xf.Move(s * w * 0.1f, y + 0.0015f, -d * 0.12f) * Xf.RotY(s * 35f), w * 0.13f, 0.0015f, w * 0.055f, leaf, 12);
            Prim.Ellipsoid(m, at * Xf.Move(w * 0.24f, y, -d * 0.18f) * Xf.RotY(-50f), w * 0.1f, 0.0015f, w * 0.045f, leaf.Lighter(0.15f), 10);
        }

        /// <summary>
        /// A deck of playing cards, back up, with three cards fanned face up beside it: P w (card width, 0.063 m).
        /// Colours: card back, card face, red pips (black pips stay black).
        /// </summary>
        private static void PaperPlayingCards(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.063f), 0.03f, 0.15f), d = w * 1.4f;
            Rgba back = a.C(0, "#B03A2E"), face = a.C(1, "#F7F6F1"), red = a.C(2, "#C0392B");
            Rgba black = new Rgba(0.12f, 0.12f, 0.14f);
            const float t = 0.0005f;
            float[] card = PaperRoundRect(w, d, w * 0.07f);
            m.Surface = ItemSurface.Matte;
            Xf deck = Xf.Move(-w * 0.62f, 0f, -d * 0.08f) * Xf.RotY(8f);
            PaperPages(m, deck, w * 0.99f, d * 0.99f, 0f, 0.012f, face.Darker(0.04f), 4);
            PaperPlate(m, deck, card, 0.012f, t, face, face.Darker(0.1f));
            PaperPlate(m, deck, PaperRoundRect(w * 0.84f, d * 0.88f, w * 0.05f), 0.012f + t, 0.0002f, back, back);
            for (int i = 0; i < 4; i++)
                PaperDecal(m, deck, -w * 0.42f, -d * 0.44f + i * d * 0.29f, w * 0.42f, -d * 0.44f + i * d * 0.29f + d * 0.012f, 0.012f + t + 0.0003f, back.Lighter(0.3f));
            float[][] pips = { PipDiamond(), PipSpade(), PipHeart() };
            Rgba[] pipColor = { red, black, red };
            for (int k = 0; k < 3; k++)
            {
                float ang = -20f + 20f * k;
                Xf at = Xf.Move(w * 0.78f, 0.0005f + k * 0.0007f, d * 0.4f) * Xf.RotY(-ang) * Xf.Move(0f, 0f, -d * 0.42f);
                PaperPlate(m, at, card, 0f, t, face, face.Darker(0.12f));
                float[] pip = pips[k];
                PaperPlate(m, at * Xf.Scale(w * 0.44f), pip, (t + 0.0001f) / (w * 0.44f), 0.0002f / (w * 0.44f), pipColor[k], pipColor[k]);
                PaperPlate(m, at * Xf.Move(-w * 0.36f, 0f, -d * 0.38f) * Xf.Scale(w * 0.1f), pip, (t + 0.0001f) / (w * 0.1f), 0.0002f / (w * 0.1f), pipColor[k], pipColor[k]);
                PaperPlate(m, at * Xf.Move(w * 0.36f, 0f, d * 0.38f) * Xf.Scale(w * 0.1f), pip, (t + 0.0001f) / (w * 0.1f), 0.0002f / (w * 0.1f), pipColor[k], pipColor[k]);
            }
        }

        /// <summary>A diamond pip outline, unit size (x, z).</summary>
        private static float[] PipDiamond() => new[] { 0f, -0.5f, 0.36f, 0f, 0f, 0.5f, -0.36f, 0f };

        /// <summary>A heart pip outline, unit size, point towards +Z.</summary>
        private static float[] PipHeart()
        {
            var pts = new List<float>();
            for (int i = 0; i < 24; i++)
            {
                float t = i * MathF.PI * 2f / 24f, s = MathF.Sin(t);
                float x = 16f * s * s * s, y = 13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t);
                pts.Add(x / 34f);
                pts.Add(-y / 34f);
            }
            return pts.ToArray();
        }

        /// <summary>A spade pip outline, unit size: an upturned heart on a stem.</summary>
        private static float[] PipSpade()
        {
            var pts = new List<float>();
            for (int i = 0; i < 24; i++)
            {
                float t = i * MathF.PI * 2f / 24f, s = MathF.Sin(t);
                float x = 16f * s * s * s, y = 13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t);
                if (i == 0)
                {
                    // The dip between the lobes (now at the bottom) becomes the stem.
                    pts.Add(-0.05f);
                    pts.Add(0.2f);
                    pts.Add(-0.17f);
                    pts.Add(0.5f);
                    pts.Add(0.17f);
                    pts.Add(0.5f);
                    pts.Add(0.05f);
                    pts.Add(0.2f);
                    continue;
                }
                pts.Add(x / 34f);
                pts.Add(y / 34f - 0.08f);
            }
            return pts.ToArray();
        }
    }
}
