using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Furniture that holds things (<c>FurnitureRules.Storage</c>): chests of drawers and a dresser with its mirror,
    /// cabinets, a tool chest, a small chest and an army footlocker, a filing cabinet, lockers, shelves, a standing safe, a
    /// stack of shopping baskets and a supply crate; a first-aid box, a wall cabinet and wall shelves hang on a wall. Real
    /// sizes in metres, standing on y = 0, centred, the front towards +Z; a wall piece has its back at z = -d/2.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterStorage()
        {
            const string g = "furniture";
            Add(g, "dresser", ItemPose.Upright, Dresser);
            Add(g, "tall_cabinet", ItemPose.Upright, TallCabinet);
            Add(g, "tool_chest", ItemPose.Upright, ToolChest);
            Add(g, "small_chest", ItemPose.Upright, SmallChest);
            Add(g, "file_cabinet", ItemPose.Upright, FileCabinet);
            Add(g, "first_aid_box", ItemPose.Upright, FirstAidBox);
            Add(g, "locker", ItemPose.Upright, Locker);
            Add(g, "wall_cabinet", ItemPose.Upright, WallCabinet);
            Add(g, "shelf_unit", ItemPose.Upright, ShelfUnit);
            Add(g, "wall_shelf", ItemPose.Upright, WallShelf);
            Add(g, "standing_safe", ItemPose.Upright, StandingSafe);
            Add(g, "basket_stack", ItemPose.Upright, BasketStack);
            Add(g, "supply_crate", ItemPose.Upright, SupplyCrate);
        }

        // ------------------------------------------------------------------------------------------- drawers

        /// <summary>A drawer front on a carcass whose face is at <paramref name="z"/>: a panel and a knob or a pull.</summary>
        private static void DrawerFace(ItemMesh m, float x, float y, float z, float w, float h, Rgba c, Rgba pull, bool bar)
        {
            ItemSurface s = m.Surface;
            Prim.Box(m, Xf.Move(x, y, z + 0.009f), w, h, 0.018f, c);
            m.Surface = ItemSurface.Metal;
            if (bar)
            {
                float half = Math.Min(0.07f, w * 0.22f);
                Prim.Rod(m, Xf.Identity, new P3(x - half, y, z + 0.04f), new P3(x + half, y, z + 0.04f), 0.007f, 8, pull);
                foreach (float sx in Sides) Prim.Rod(m, Xf.Identity, new P3(x + sx * half, y, z + 0.018f), new P3(x + sx * half, y, z + 0.04f), 0.006f, 6, pull);
            }
            else if (w > 0.6f)
                foreach (float sx in Sides) Prim.Sphere(m, Xf.Move(x + sx * w * 0.28f, y, z + 0.032f), 0.016f, pull, 10);
            else Prim.Sphere(m, Xf.Move(x, y, z + 0.032f), 0.016f, pull, 10);
            m.Surface = s;
        }

        /// <summary>
        /// A chest of drawers, P w, d, h. P kind: 0 plain birch, four drawers on plinth feet; 1 the same with a framed mirror
        /// standing at the back of its top (h to the mirror's top); 2 dark and carved, bun feet, two small drawers over
        /// three; 3 a tallboy, six drawers; 4 painted, on turned legs with a shaped apron.
        /// </summary>
        private static void Dresser(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.48f), h = a.P("h", 0.85f);
            int kind = (int)a.P("kind", 0f);
            Rgba wood = a.C(0, "#C8A878"), pull = a.C(1, "#B8A070");
            float body = kind == 1 ? 0.85f : h;
            float foot = kind == 4 ? 0.16f : kind == 2 ? 0.08f : 0.05f;
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, foot + (body - foot - 0.03f) * 0.5f, 0f), w - 0.02f, body - foot - 0.03f, d - 0.02f, wood.Darker(0.08f));
            Prim.Box(m, Xf.Move(0f, body - 0.015f, 0.005f), w, 0.03f, d, wood.Darker(0.02f));
            if (kind == 2) Prim.Box(m, Xf.Move(0f, body - 0.045f, d * 0.5f - 0.005f), w - 0.01f, 0.03f, 0.02f, wood.Darker(0.15f));
            // Feet: plinth blocks, buns or turned legs.
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                {
                    float x = sx * (w * 0.5f - 0.06f), z = sz * (d * 0.5f - 0.06f);
                    if (kind == 2) Prim.Ellipsoid(m, Xf.Move(x, foot * 0.5f, z), 0.045f, foot * 0.5f, 0.045f, wood.Darker(0.2f), 10);
                    else if (kind == 4) Prim.Lathe(m, Xf.Move(x, 0f, z), new[] { 0.018f, 0.026f, 0.02f, 0.03f, 0.03f }, new[] { 0f, 0.05f, 0.1f, 0.13f, foot }, 10, wood);
                    else Prim.Box(m, Xf.Move(x, foot * 0.5f, z), 0.08f, foot, 0.08f, wood.Darker(0.25f));
                }
            if (kind == 4) Prim.Box(m, Xf.Move(0f, foot + 0.03f, d * 0.5f - 0.02f), w - 0.16f, 0.06f, 0.03f, wood.Darker(0.05f));
            // The drawers, top to bottom; a carved chest has two small ones side by side over three.
            float face = d * 0.5f - 0.01f;
            float top = body - 0.06f, bottom = foot + (kind == 4 ? 0.07f : 0.03f);
            int rows = kind == 3 ? 6 : kind == 2 ? 4 : kind == 4 ? 3 : 4;
            float gap = 0.012f, rowH = (top - bottom - gap * (rows - 1)) / rows;
            bool bars = kind == 0 || kind == 3;
            for (int r = 0; r < rows; r++)
            {
                float y = top - rowH * 0.5f - r * (rowH + gap);
                Rgba c = wood.Lighter(kind == 4 ? 0.04f : 0.02f);
                if (kind == 2 && r == 0)
                {
                    foreach (float sx in Sides) DrawerFace(m, sx * (w - 0.06f) * 0.25f, y, face, (w - 0.06f) * 0.5f - 0.006f, rowH, c, pull, false);
                    continue;
                }
                DrawerFace(m, 0f, y, face, w - 0.06f, rowH, c, pull, bars);
            }
            if (kind != 1) return;
            // The mirror stands on the top at the back in a frame between two uprights.
            float mw = w * 0.72f, mh = h - body - 0.06f, my = body + 0.04f + mh * 0.5f, mz = -d * 0.5f + 0.06f;
            foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (mw * 0.5f + 0.03f), body + (h - body) * 0.5f, mz), 0.04f, h - body, 0.04f, wood.Darker(0.05f));
            Prim.Box(m, Xf.Move(0f, my, mz), mw + 0.02f, mh + 0.04f, 0.03f, wood.Darker(0.1f));
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(0f, my, mz + 0.017f), mw - 0.05f, mh - 0.03f, 0.004f, Hx("#B8C8D0"));
            m.Surface = ItemSurface.Wood;
        }

        // ------------------------------------------------------------------------------------------- cabinets

        /// <summary>
        /// A tall cabinet, P w, d, h. P kind: 0 a steel medicine cabinet with glass doors over shelves of bottles and a
        /// drawer below; 1 a small pine cabinet with two panelled doors and a shelf of a top.
        /// </summary>
        private static void TallCabinet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.8f), d = a.P("d", 0.4f), h = a.P("h", 1.8f);
            int kind = (int)a.P("kind", 0f);
            Rgba c = a.C(0, "#E8E8E2"), trim = a.C(1, "#9AA0A6");
            float face = d * 0.5f;
            if (kind == 1)
            {
                m.Surface = ItemSurface.Wood;
                Prim.Box(m, Xf.Move(0f, 0.04f, 0f), w - 0.04f, 0.08f, d - 0.04f, c.Darker(0.2f));
                Prim.Box(m, Xf.Move(0f, 0.08f + (h - 0.11f) * 0.5f, 0f), w - 0.02f, h - 0.11f, d - 0.02f, c.Darker(0.06f));
                Prim.Box(m, Xf.Move(0f, h - 0.015f, 0.01f), w + 0.02f, 0.03f, d + 0.02f, c);
                foreach (float sx in Sides)
                {
                    float x = sx * (w - 0.04f) * 0.25f, dw = (w - 0.04f) * 0.5f - 0.008f, dh = h - 0.2f, y = 0.1f + dh * 0.5f;
                    Prim.Box(m, Xf.Move(x, y, face), dw, dh, 0.02f, c);
                    Prim.Box(m, Xf.Move(x, y, face + 0.012f), dw - 0.08f, dh - 0.1f, 0.006f, c.Darker(0.1f));
                    m.Surface = ItemSurface.Metal;
                    Prim.Sphere(m, Xf.Move(x - sx * (dw * 0.5f - 0.04f), y, face + 0.03f), 0.015f, trim, 10);
                    m.Surface = ItemSurface.Wood;
                }
                return;
            }
            m.Surface = ItemSurface.Painted;
            float glassBottom = 0.42f, glassTop = h - 0.08f;
            // A hollow carcass above the drawer, so the shelves show through the glazed doors.
            Prim.Box(m, Xf.Move(0f, 0.02f + (glassBottom - 0.02f) * 0.5f, 0f), w, glassBottom - 0.02f, d, c);
            Prim.Box(m, Xf.Move(0f, (glassTop + h) * 0.5f, 0f), w, h - glassTop, d, c);
            foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.01f), (glassBottom + glassTop) * 0.5f, 0f), 0.02f, glassTop - glassBottom, d, c);
            Prim.Box(m, Xf.Move(0f, (glassBottom + glassTop) * 0.5f, -d * 0.5f + 0.01f), w - 0.04f, glassTop - glassBottom, 0.02f, c.Darker(0.3f));
            foreach (float sx in Sides)
                foreach (float sz in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.04f), 0.01f, sz * (d * 0.5f - 0.04f)), 0.04f, 0.02f, 0.04f, trim.Darker(0.3f));
            // Shelves of bottles behind the glass, a drawer below.
            int shelves = 4;
            for (int i = 0; i < shelves; i++)
            {
                float y = glassBottom + 0.02f + i * (glassTop - glassBottom) / shelves;
                Prim.Box(m, Xf.Move(0f, y, 0f), w - 0.04f, 0.012f, d - 0.04f, c.Darker(0.1f));
                for (int b = 0; b < 6; b++)
                {
                    float x = -w * 0.5f + 0.09f + b * (w - 0.18f) / 5f;
                    float bh = 0.07f + 0.08f * IconCanvas.Hash01(a.Seed + i * 7 + b, 5, 2);
                    Rgba bottle = Hx(b % 3 == 0 ? "#8A5A2E" : b % 3 == 1 ? "#E8E4DA" : "#4A7AA0");
                    Prim.Cylinder(m, Xf.Move(x, y + 0.006f, 0.02f), 0.022f, bh, 10, bottle);
                }
            }
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides)
            {
                float x = sx * w * 0.25f, dw = w * 0.5f - 0.03f;
                // The door frames around the glass.
                Prim.Box(m, Xf.Move(x, glassTop - 0.015f, face + 0.01f), dw, 0.03f, 0.02f, c.Darker(0.05f));
                Prim.Box(m, Xf.Move(x, glassBottom + 0.015f, face + 0.01f), dw, 0.03f, 0.02f, c.Darker(0.05f));
                Prim.Box(m, Xf.Move(x - dw * 0.5f + 0.015f, (glassBottom + glassTop) * 0.5f, face + 0.01f), 0.03f, glassTop - glassBottom, 0.02f, c.Darker(0.05f));
                Prim.Box(m, Xf.Move(x + dw * 0.5f - 0.015f, (glassBottom + glassTop) * 0.5f, face + 0.01f), 0.03f, glassTop - glassBottom, 0.02f, c.Darker(0.05f));
                Prim.Rod(m, Xf.Identity, new P3(x - sx * (dw * 0.5f - 0.05f), 0.95f, face + 0.03f), new P3(x - sx * (dw * 0.5f - 0.05f), 1.1f, face + 0.03f), 0.007f, 8, trim);
            }
            // The glass itself is only a streak of light across each pane, so what is inside shows.
            m.Surface = ItemSurface.Glass;
            foreach (float sx in Sides)
            {
                float x = sx * w * 0.25f, mid = (glassBottom + glassTop) * 0.5f;
                Prim.Box(m, Xf.Move(x, mid + 0.15f, face + 0.012f) * Xf.RotZ(35f), 0.03f, 0.3f, 0.002f, Hx("#E8F2F6"));
                Prim.Box(m, Xf.Move(x + 0.04f, mid + 0.1f, face + 0.012f) * Xf.RotZ(35f), 0.012f, 0.24f, 0.002f, Hx("#E8F2F6"));
            }
            m.Surface = ItemSurface.Painted;
            DrawerFace(m, 0f, 0.22f, face, w - 0.06f, 0.3f, c.Darker(0.03f), trim, true);
        }

        /// <summary>A mechanic's tool chest: a cabinet of shallow drawers on castors under a top box with a lid.</summary>
        private static void ToolChest(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.7f), d = a.P("d", 0.45f), h = a.P("h", 1.0f);
            Rgba c = a.C(0, "#B8302A"), pull = a.C(1, "#C8CCD0");
            m.Surface = ItemSurface.Rubber;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.06f) - 0.02f, 0.04f, sz * (d * 0.5f - 0.06f)) * Xf.RotZ(90f), 0.04f, 0.04f, 12, Hx("#2A2A2C"));
            m.Surface = ItemSurface.Painted;
            float lower = h * 0.62f, face = d * 0.5f;
            Prim.Box(m, Xf.Move(0f, 0.08f + (lower - 0.08f) * 0.5f, 0f), w, lower - 0.08f, d, c);
            Prim.Box(m, Xf.Move(0f, lower + (h - lower) * 0.5f, -0.01f), w - 0.02f, h - lower - 0.005f, d - 0.04f, c.Lighter(0.04f));
            Prim.Box(m, Xf.Move(0f, h - 0.02f, -0.01f), w, 0.04f, d - 0.02f, c.Darker(0.08f));
            int lowerRows = 5, upperRows = 3;
            for (int r = 0; r < lowerRows; r++)
            {
                float rh = (lower - 0.12f) / lowerRows, y = lower - 0.03f - rh * 0.5f - r * rh;
                DrawerFace(m, 0f, y, face, w - 0.05f, rh - 0.01f, c.Darker(0.05f), pull, false);
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0f, y + rh * 0.25f, face + 0.024f), w - 0.12f, 0.012f, 0.012f, pull);
                m.Surface = ItemSurface.Painted;
            }
            for (int r = 0; r < upperRows; r++)
            {
                float rh = (h - lower - 0.07f) / upperRows, y = h - 0.05f - rh * 0.5f - r * rh;
                Prim.Box(m, Xf.Move(0f, y, face - 0.02f), w - 0.06f, rh - 0.01f, 0.016f, c.Darker(0.05f));
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0f, y + rh * 0.25f, face - 0.004f), w - 0.14f, 0.01f, 0.012f, pull);
                m.Surface = ItemSurface.Painted;
            }
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f + 0.012f), lower * 0.6f, 0f), 0.02f, 0.03f, d * 0.6f, pull);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A chest with a lid, P w, d, h. P kind: 0 a small wooden chest with iron straps and a hasp; 1 an olive army
        /// footlocker with brass corners and a hasp.
        /// </summary>
        private static void SmallChest(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.7f), d = a.P("d", 0.4f), h = a.P("h", 0.45f);
            int kind = (int)a.P("kind", 0f);
            Rgba c = a.C(0, "#8A5E3A"), metal = a.C(1, "#3A3A3C");
            m.Surface = kind == 1 ? ItemSurface.Painted : ItemSurface.Wood;
            float lid = h * 0.28f, box = h - lid;
            Prim.Box(m, Xf.Move(0f, box * 0.5f, 0f), w, box, d, c);
            if (kind == 0)
            {
                // A low barrel lid over the box, its curve across the width.
                float[] xy = new float[18];
                for (int i = 0; i < 9; i++)
                {
                    float t = (float)Math.PI * i / 8f;
                    xy[i * 2] = -(float)Math.Cos(t) * d * 0.5f;
                    xy[i * 2 + 1] = box + (float)Math.Sin(t) * lid;
                }
                Prim.Extrude(m, Xf.RotY(90f), xy, w, c.Lighter(0.04f), c.Darker(0.05f));
                for (int p = 0; p < 4; p++)
                    Prim.Box(m, Xf.Move(0f, box * (0.15f + p * 0.24f), d * 0.5f + 0.002f), w - 0.02f, 0.004f, 0.002f, c.Darker(0.25f));
            }
            else Prim.Box(m, Xf.Move(0f, box + lid * 0.5f + 0.004f, 0f), w + 0.01f, lid, d + 0.01f, c.Lighter(0.05f));
            m.Surface = ItemSurface.Metal;
            if (kind == 0)
                foreach (float sx in new[] { -0.32f, 0.32f })
                {
                    Prim.Box(m, Xf.Move(sx * w, box * 0.5f, d * 0.5f + 0.004f), 0.04f, box, 0.006f, metal);
                    Prim.Box(m, Xf.Move(sx * w, box * 0.5f, -d * 0.5f - 0.004f), 0.04f, box, 0.006f, metal);
                }
            else
                foreach (float sx in Sides)
                    foreach (float sz in Sides)
                        foreach (float y in new[] { 0.03f, h - 0.03f })
                            Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.025f), y, sz * (d * 0.5f - 0.025f)), 0.06f, 0.06f, 0.06f, metal);
            // A hasp at the front and a handle at each end.
            Prim.Box(m, Xf.Move(0f, box - 0.02f, d * 0.5f + 0.008f), 0.05f, 0.08f, 0.012f, metal);
            foreach (float sx in Sides)
                Prim.Torus(m, Xf.Move(sx * (w * 0.5f + 0.012f), box * 0.7f, 0f) * Xf.RotZ(90f), 0.04f, 0.006f, 12, 6, metal, 180f);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A steel filing cabinet, P w, d, h, of four drawers with label holders and pulls.</summary>
        private static void FileCabinet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.47f), d = a.P("d", 0.62f), h = a.P("h", 1.32f);
            Rgba c = a.C(0, "#E4E2DA"), metal = a.C(1, "#A8ACB0");
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d - 0.02f, c.Darker(0.05f));
            float face = d * 0.5f - 0.01f, rh = (h - 0.08f) / 4f;
            for (int r = 0; r < 4; r++)
            {
                float y = h - 0.03f - rh * 0.5f - r * rh;
                Prim.Box(m, Xf.Move(0f, y, face + 0.01f), w - 0.03f, rh - 0.012f, 0.02f, c);
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0f, y + rh * 0.22f, face + 0.023f), 0.09f, 0.04f, 0.006f, metal);
                m.Surface = ItemSurface.Matte;
                Prim.Box(m, Xf.Move(0f, y + rh * 0.22f, face + 0.0265f), 0.075f, 0.028f, 0.001f, Hx("#F2EEE2"));
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0f, y, face + 0.035f), 0.13f, 0.025f, 0.03f, metal);
                m.Surface = ItemSurface.Painted;
            }
        }

        /// <summary>A first-aid box hung on a wall, P w, d, h: a white steel box, a red cross on its door, a catch.</summary>
        private static void FirstAidBox(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.4f), d = a.P("d", 0.15f), h = a.P("h", 0.5f);
            Rgba c = a.C(0, "#F2F2EE"), cross = a.C(1, "#C8302A");
            float z = -d * 0.5f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, z + (d - 0.015f) * 0.5f), w, h, d - 0.015f, c.Darker(0.04f));
            Prim.Box(m, Xf.Move(0f, h * 0.5f, z + d - 0.0075f), w - 0.012f, h - 0.012f, 0.015f, c);
            Prim.Box(m, Xf.Move(0f, h * 0.55f, d * 0.5f + 0.0005f), w * 0.42f, w * 0.13f, 0.001f, cross);
            Prim.Box(m, Xf.Move(0f, h * 0.55f, d * 0.5f + 0.0006f), w * 0.13f, w * 0.42f, 0.001f, cross);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(w * 0.5f - 0.04f, h * 0.5f, d * 0.5f + 0.006f), 0.02f, 0.05f, 0.012f, Hx("#9AA0A6"));
            m.Surface = ItemSurface.Plain;
        }

        // ------------------------------------------------------------------------------------------- lockers

        /// <summary>
        /// A steel locker, P w, d, h: one tall door with louvres at the top and the bottom and a lift handle. P kind 1 is a
        /// wider army locker of two doors on a plinth.
        /// </summary>
        private static void Locker(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.4f), d = a.P("d", 0.5f), h = a.P("h", 1.8f);
            int kind = (int)a.P("kind", 0f);
            Rgba c = a.C(0, "#6A7A8A"), handle = a.C(1, "#B8BCC0");
            float plinth = kind == 1 ? 0.08f : 0.03f, face = d * 0.5f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, plinth * 0.5f, -0.01f), w - 0.02f, plinth, d - 0.04f, c.Darker(0.35f));
            Prim.Box(m, Xf.Move(0f, plinth + (h - plinth) * 0.5f, 0f), w, h - plinth, d - 0.01f, c.Darker(0.06f));
            int doors = kind == 1 ? 2 : 1;
            float dw = (w - 0.03f) / doors;
            for (int i = 0; i < doors; i++)
            {
                float x = -w * 0.5f + 0.015f + dw * (i + 0.5f), dh = h - plinth - 0.04f, y = plinth + 0.02f + dh * 0.5f;
                Prim.Box(m, Xf.Move(x, y, face), dw - 0.008f, dh, 0.012f, c);
                // Louvres: short dark slots near the top and the bottom of the door.
                foreach (float band in new[] { y + dh * 0.5f - 0.12f, y - dh * 0.5f + 0.12f })
                    for (int s = 0; s < 5; s++)
                        Prim.Box(m, Xf.Move(x, band - 0.04f + s * 0.02f, face + 0.0065f), dw * 0.55f, 0.007f, 0.002f, c.Darker(0.55f));
                m.Surface = ItemSurface.Metal;
                float hx = x + (i == 0 && doors == 2 ? dw * 0.5f - 0.05f : -dw * 0.5f + 0.06f);
                Prim.Box(m, Xf.Move(hx, y + 0.05f, face + 0.012f), 0.03f, 0.11f, 0.014f, handle);
                Prim.Cylinder(m, Xf.Move(hx, y - 0.04f, face + 0.006f) * Xf.RotX(90f), 0.012f, 0.012f, 10, handle.Darker(0.2f));
                m.Surface = ItemSurface.Painted;
            }
        }

        /// <summary>A steel wall cabinet, P w, d, h, of two doors with a turn handle, hung on a wall.</summary>
        private static void WallCabinet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.25f), h = a.P("h", 0.6f);
            Rgba c = a.C(0, "#3E6AA8"), handle = a.C(1, "#B8BCC0");
            float z = -d * 0.5f, face = d * 0.5f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, z + (d - 0.012f) * 0.5f), w, h, d - 0.012f, c.Darker(0.08f));
            foreach (float sx in Sides)
            {
                Prim.Box(m, Xf.Move(sx * (w * 0.25f - 0.002f), h * 0.5f, face - 0.006f), w * 0.5f - 0.012f, h - 0.02f, 0.012f, c);
                Prim.Box(m, Xf.Move(sx * (w * 0.25f - 0.002f), h * 0.5f, face + 0.0004f), w * 0.5f - 0.08f, h - 0.1f, 0.001f, c.Darker(0.05f));
            }
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0.03f, h * 0.5f, face) * Xf.RotX(90f), 0.016f, 0.015f, 12, handle);
            Prim.Box(m, Xf.Move(0.03f, h * 0.5f, face + 0.018f), 0.012f, 0.05f, 0.008f, handle);
            m.Surface = ItemSurface.Plain;
        }

        // ------------------------------------------------------------------------------------------- shelves

        /// <summary>
        /// Shelves, P w, d, h. P kind: 0 an open oak bookcase with a few boxes and books; 1 a shop rack of sloped shelves
        /// showing magazines face out; 2 a shop gondola of stepped shelves on trapezoid ends, wider at the foot.
        /// </summary>
        private static void ShelfUnit(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.35f), h = a.P("h", 1.8f);
            int kind = (int)a.P("kind", 0f);
            Rgba c = a.C(0, "#A87A48"), trim = a.C(1, "#3A3A3C");
            if (kind == 2)
            {
                // Trapezoid ends, a back panel and shelves that step in towards the top.
                m.Surface = ItemSurface.Painted;
                float[] end = { -d * 0.5f, 0f, d * 0.5f, 0f, d * 0.5f - 0.05f, 0.12f, -d * 0.5f + d * 0.6f, h, -d * 0.5f, h };
                foreach (float sx in Sides) Prim.Extrude(m, Xf.Move(sx * (w * 0.5f - 0.015f), 0f, 0f) * Xf.RotY(-90f), end, 0.03f, c, c.Darker(0.1f));
                Prim.Box(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + 0.01f), w - 0.06f, h, 0.02f, c.Darker(0.15f));
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.12f + i * (h - 0.2f) / 3.5f, depth = d * (1f - 0.12f * i) - 0.06f;
                    Prim.Box(m, Xf.Move(0f, y, -d * 0.5f + 0.02f + depth * 0.5f), w - 0.06f, 0.02f, depth, c.Lighter(0.05f));
                    m.Surface = ItemSurface.Metal;
                    Prim.Box(m, Xf.Move(0f, y + 0.015f, -d * 0.5f + 0.02f + depth), w - 0.06f, 0.03f, 0.006f, trim);
                    m.Surface = ItemSurface.Painted;
                }
                return;
            }
            m.Surface = kind == 1 ? ItemSurface.Painted : ItemSurface.Wood;
            foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.012f), h * 0.5f, 0f), 0.024f, h, d, c.Darker(0.06f));
            Prim.Box(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + 0.006f), w - 0.04f, h, 0.012f, c.Darker(0.18f));
            Prim.Box(m, Xf.Move(0f, h - 0.012f, 0f), w, 0.024f, d, c.Darker(0.04f));
            Prim.Box(m, Xf.Move(0f, 0.04f, 0.01f), w - 0.04f, 0.08f, d - 0.02f, c.Darker(0.12f));
            int shelves = kind == 1 ? 5 : 4;
            for (int i = 0; i < shelves; i++)
            {
                float y = 0.08f + i * (h - 0.1f) / shelves;
                if (kind == 1)
                {
                    // A sloped shelf with a lip, magazines leaning on it face out.
                    float sy = y + 0.12f;
                    Prim.Box(m, Xf.Move(0f, sy, 0f) * Xf.RotX(-20f), w - 0.05f, 0.012f, d - 0.06f, c.Darker(0.05f));
                    Prim.Box(m, Xf.Move(0f, sy - 0.04f, d * 0.5f - 0.04f), w - 0.05f, 0.04f, 0.01f, trim);
                    if (i == shelves - 1) continue;
                    for (int b = 0; b < 4; b++)
                    {
                        float x = -w * 0.5f + 0.13f + b * (w - 0.26f) / 3f;
                        float u = IconCanvas.Hash01(a.Seed + i * 5 + b, 1, 9);
                        Rgba cover = Hx(u < 0.25f ? "#C83A2E" : u < 0.5f ? "#2E5AA8" : u < 0.75f ? "#E8C040" : "#3A8A4A");
                        m.Surface = ItemSurface.Matte;
                        Prim.Box(m, Xf.Move(x, sy + 0.12f, -0.01f) * Xf.RotX(-20f), 0.17f, 0.25f, 0.006f, cover);
                        Prim.Box(m, Xf.Move(x, sy + 0.17f, -0.004f) * Xf.RotX(-20f), 0.13f, 0.05f, 0.001f, cover.Lighter(0.6f));
                        m.Surface = ItemSurface.Painted;
                    }
                    continue;
                }
                if (i > 0) Prim.Box(m, Xf.Move(0f, y, 0.005f), w - 0.04f, 0.022f, d - 0.02f, c.Lighter(0.03f));
                // A few books on the middle shelves, leaning, and a box at the end.
                if (i == 0 || i == shelves - 1) continue;
                float bx = -w * 0.5f + 0.05f;
                for (int b = 0; b < 7; b++)
                {
                    float u = IconCanvas.Hash01(a.Seed + i * 11 + b, 4, 4), bw = 0.025f + 0.02f * u, bh = 0.18f + 0.07f * u;
                    Rgba spine = Hx(b % 4 == 0 ? "#6A2A24" : b % 4 == 1 ? "#2E4A6A" : b % 4 == 2 ? "#3A5A3A" : "#C8B890");
                    m.Surface = ItemSurface.Matte;
                    Prim.Box(m, Xf.Move(bx + bw * 0.5f, y + 0.011f + bh * 0.5f, 0.01f), bw, bh, d * 0.7f, spine);
                    bx += bw + 0.003f;
                }
                Prim.Box(m, Xf.Move(w * 0.5f - 0.15f, y + 0.011f + 0.09f, 0.01f), 0.22f, 0.18f, d * 0.75f, Hx("#C8A070"));
                m.Surface = ItemSurface.Wood;
            }
        }

        /// <summary>Steel wall shelves, P w, d, h: two shelves with a lip on brackets screwed to a pair of uprights.</summary>
        private static void WallShelf(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.25f), h = a.P("h", 0.6f);
            Rgba c = a.C(0, "#8A9098");
            float z = -d * 0.5f;
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.1f), h * 0.5f, z + 0.008f), 0.025f, h, 0.016f, c.Darker(0.2f));
            foreach (float y in new[] { 0.06f, h - 0.03f })
            {
                Prim.Box(m, Xf.Move(0f, y, z + d * 0.5f), w, 0.015f, d - 0.002f, c);
                Prim.Box(m, Xf.Move(0f, y + 0.02f, z + d - 0.004f), w, 0.04f, 0.008f, c.Darker(0.08f));
                foreach (float sx in Sides)
                {
                    float[] tri = { 0f, 0f, d - 0.02f, 0f, 0f, -0.12f };
                    Prim.Extrude(m, Xf.Move(sx * (w * 0.5f - 0.1f), y - 0.008f, z + 0.016f) * Xf.RotY(-90f), tri, 0.012f, c.Darker(0.15f), c.Darker(0.2f));
                }
            }
            m.Surface = ItemSurface.Plain;
        }

        // ------------------------------------------------------------------------------------------- safes, baskets and crates

        /// <summary>A standing steel safe, P w, d, h: a heavy door with a dial, a three-spoke handle and hinges, on feet.</summary>
        private static void StandingSafe(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.6f), h = a.P("h", 1.2f);
            Rgba c = a.C(0, "#3A4A3E"), brass = a.C(1, "#C8A048");
            float face = d * 0.5f;
            m.Surface = ItemSurface.Painted;
            foreach (float sx in Sides)
                foreach (float sz in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.05f), 0.025f, sz * (d * 0.5f - 0.05f)), 0.07f, 0.05f, 0.07f, Hx("#1E1E20"));
            Prim.RoundBox(m, Xf.Move(0f, 0.05f + (h - 0.05f) * 0.5f, 0f), w, h - 0.05f, d - 0.02f, 0.03f, c, 6);
            Prim.Box(m, Xf.Move(0f, 0.05f + (h - 0.05f) * 0.5f, face - 0.005f), w - 0.1f, h - 0.15f, 0.02f, c.Lighter(0.06f));
            m.Surface = ItemSurface.Metal;
            float cy = h * 0.6f;
            Prim.Cylinder(m, Xf.Move(0f, cy, face + 0.005f) * Xf.RotX(90f), 0.06f, 0.02f, 24, Hx("#C8CCD0"));
            Prim.Cylinder(m, Xf.Move(0f, cy, face + 0.025f) * Xf.RotX(90f), 0.02f, 0.015f, 12, Hx("#2A2A2C"));
            for (int s = 0; s < 3; s++)
            {
                float t = s * 120f * (float)Math.PI / 180f;
                P3 hub = new P3(0f, cy - 0.2f, face + 0.03f);
                Prim.Rod(m, Xf.Identity, hub, hub + new P3((float)Math.Sin(t) * 0.09f, (float)Math.Cos(t) * 0.09f, 0f), 0.008f, 8, brass);
                Prim.Sphere(m, Xf.Move(hub.X + (float)Math.Sin(t) * 0.09f, hub.Y + (float)Math.Cos(t) * 0.09f, hub.Z), 0.015f, brass, 8);
            }
            Prim.Cylinder(m, Xf.Move(0f, cy - 0.2f, face + 0.005f) * Xf.RotX(90f), 0.025f, 0.03f, 12, brass);
            foreach (float y in new[] { h * 0.25f, h * 0.8f })
                Prim.Cylinder(m, Xf.Move(-w * 0.5f + 0.06f, y - 0.05f, face + 0.012f), 0.015f, 0.1f, 10, Hx("#2A2A2C"));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A stack of plastic shopping baskets, P n of them nested, each an open slatted box with folded handles.</summary>
        private static void BasketStack(ItemMesh m, ShapeArgs a)
        {
            Rgba c = a.C(0, "#C8302A"), handle = a.C(1, "#3A3A3C");
            int n = Math.Max(1, (int)a.P("n", 5f));
            float w = 0.44f, d = 0.32f, bh = 0.22f, step = 0.06f;
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < n; i++)
            {
                float y0 = i * step, inset = 0.01f;
                Prim.Box(m, Xf.Move(0f, y0 + 0.006f, 0f), w - 0.04f, 0.012f, d - 0.04f, c.Darker(0.1f));
                foreach (float s in Sides)
                {
                    Prim.Box(m, Xf.Move(0f, y0 + bh * 0.5f, s * (d * 0.5f - inset)), w, bh, 0.008f, c);
                    Prim.Box(m, Xf.Move(s * (w * 0.5f - inset), y0 + bh * 0.5f, 0f), 0.008f, bh, d, c);
                    // Slots in the long sides, darker where the next basket shows through.
                    for (int k = 0; k < 6; k++)
                        Prim.Box(m, Xf.Move(-w * 0.35f + k * w * 0.14f, y0 + bh * 0.55f, s * (d * 0.5f - inset + 0.0045f)), 0.04f, bh * 0.5f, 0.001f, c.Darker(0.35f));
                }
                // Each basket's rolled rim shows as a band, so the stack reads as nested baskets.
                foreach (float s in Sides)
                {
                    Prim.Box(m, Xf.Move(0f, y0 + bh - 0.008f, s * (d * 0.5f - inset + 0.006f)), w + 0.012f, 0.016f, 0.008f, c.Darker(0.25f));
                    Prim.Box(m, Xf.Move(s * (w * 0.5f - inset + 0.006f), y0 + bh - 0.008f, 0f), 0.008f, 0.016f, d + 0.012f, c.Darker(0.25f));
                }
                if (i == n - 1)
                    foreach (float s in Sides)
                        Prim.Torus(m, Xf.Move(0f, y0 + bh, s * (d * 0.5f - 0.02f)) * Xf.RotX(-90f), 0.12f, 0.006f, 16, 6, handle, 180f);
            }
        }

        /// <summary>An army supply crate, P w, d, h: olive planks with battens, rope handles and a stencilled band.</summary>
        private static void SupplyCrate(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.55f), h = a.P("h", 0.5f);
            Rgba c = a.C(0, "#4E5A3A"), band = a.C(1, "#E8DCA0");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w, h - 0.01f, d, c);
            Prim.Box(m, Xf.Move(0f, h - 0.01f, 0f), w + 0.01f, 0.03f, d + 0.01f, c.Lighter(0.04f));
            foreach (float sx in new[] { -0.4f, 0f, 0.4f })
                foreach (float sz in Sides)
                    Prim.Box(m, Xf.Move(sx * w, h * 0.5f, sz * (d * 0.5f + 0.008f)), 0.05f, h - 0.02f, 0.016f, c.Darker(0.12f));
            for (int p = 1; p < 4; p++)
                Prim.Box(m, Xf.Move(0f, h * p / 4f, d * 0.5f + 0.0015f), w - 0.01f, 0.004f, 0.002f, c.Darker(0.3f));
            m.Surface = ItemSurface.Matte;
            foreach (float sx in new[] { -0.2f, 0.2f })
                Prim.Box(m, Xf.Move(sx * w, h * 0.62f, d * 0.5f + 0.0012f), w * 0.22f, 0.05f, 0.001f, band);
            m.Surface = ItemSurface.Fabric;
            foreach (float sx in Sides)
                Prim.Torus(m, Xf.Move(sx * (w * 0.5f + 0.01f), h * 0.62f, 0f) * Xf.RotZ(90f), 0.05f, 0.01f, 12, 6, Hx("#B8A070"), 180f);
            m.Surface = ItemSurface.Plain;
        }
    }
}
