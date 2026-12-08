using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Salvaged windows, broken glass and a raised plant bed: a window lifted out whole in its frame (a wooden sash window, a
    /// frosted bathroom window with tiles on its sill, an aluminium casement, a sliding window), a scatter of glass shards, and
    /// a waist-high plank bed on legs, empty: set down, the bed's soil and crop are drawn by the placed building
    /// (<c>planter_soil</c>). Real sizes in metres, standing on y = 0, centred, the front towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterGlazing()
        {
            Add("materials", "salvaged_window", ItemPose.Upright, SalvagedWindow);
            Add("materials", "glass_shards", ItemPose.Flat, MatGrounded(GlassShards));
            Add("furniture", "raised_plant_bed", ItemPose.Upright, RaisedPlantBed);
        }

        /// <summary>
        /// A window in its frame, by <c>kind</c>: 0 a wooden sash window, two panes over two, the paint flaking to bare wood
        /// (colour 2); 1 a small frosted bathroom window with a row of glazed tiles (colour 2) on its sill; 2 an aluminium
        /// casement with its handle (colour 2); 3 a wide sliding window, two panes on an aluminium track (colour 2).
        /// </summary>
        private static void SalvagedWindow(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)a.P("kind", 0f);
            Rgba frame = a.C(0, "#E8E4DA"), glass = a.C(1, "#9FC4C8"), detail = a.C(2, "#7A5634");
            float w, h, d, f;
            switch (kind)
            {
                case 1: w = 0.55f; h = 0.65f; d = 0.1f; f = 0.05f; break;
                case 2: w = 0.75f; h = 1.0f; d = 0.07f; f = 0.04f; break;
                case 3: w = 1.4f; h = 0.95f; d = 0.08f; f = 0.045f; break;
                default: w = 0.9f; h = 1.25f; d = 0.12f; f = 0.07f; break;
            }
            ItemSurface body = kind >= 2 ? ItemSurface.Metal : ItemSurface.Painted;
            m.Surface = body;
            // The outer frame: head, sill rail and two jambs.
            Prim.Box(m, Xf.Move(0f, h - f * 0.5f, 0f), w, f, d, frame);
            Prim.Box(m, Xf.Move(0f, f * 0.5f, 0f), w, f, d, frame.Darker(0.04f));
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (w - f) * 0.5f, h * 0.5f, 0f), f, h - 2f * f, d, frame);
            float iw = w - 2f * f;

            void Pane(float cx, float cy, float pw, float ph, float z, bool frosted)
            {
                m.Surface = frosted ? ItemSurface.Matte : ItemSurface.Glass;
                Prim.Box(m, Xf.Move(cx, cy, z), pw, ph, 0.006f, frosted ? glass.Lighter(0.25f) : glass);
                m.Surface = body;
            }

            // A sash or a sliding leaf: its own frame of rails and stiles round a pane, split by glazing bars.
            void Leaf(float x0, float x1, float y0, float y1, float z, float sf, float sd, int bars, Rgba c)
            {
                float lw = x1 - x0, lh = y1 - y0, cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
                Prim.Box(m, Xf.Move(cx, y1 - sf * 0.5f, z), lw, sf, sd, c);
                Prim.Box(m, Xf.Move(cx, y0 + sf * 0.5f, z), lw, sf, sd, c);
                Prim.Box(m, Xf.Move(x0 + sf * 0.5f, cy, z), sf, lh - 2f * sf, sd, c);
                Prim.Box(m, Xf.Move(x1 - sf * 0.5f, cy, z), sf, lh - 2f * sf, sd, c);
                for (int b = 1; b < bars; b++)
                    Prim.Box(m, Xf.Move(x0 + sf + b * (lw - 2f * sf) / bars, cy, z), 0.02f, lh - 2f * sf, sd * 0.7f, c);
                Pane(cx, cy, lw - 2f * sf + 0.01f, lh - 2f * sf + 0.01f, z, false);
            }

            switch (kind)
            {
                case 1:
                {
                    // One frosted pane behind a slim sash, a lever handle, and glazed tiles laid along the sill.
                    float sf = 0.035f;
                    Prim.Box(m, Xf.Move(0f, h - f - sf * 0.5f, 0.01f), iw, sf, 0.04f, frame);
                    Prim.Box(m, Xf.Move(0f, f + sf * 0.5f, 0.01f), iw, sf, 0.04f, frame);
                    foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (iw - sf) * 0.5f, h * 0.5f, 0.01f), sf, h - 2f * f - 2f * sf, 0.04f, frame);
                    Pane(0f, h * 0.5f, iw - 2f * sf + 0.01f, h - 2f * f - 2f * sf + 0.01f, 0.01f, true);
                    Prim.Box(m, Xf.Move(iw * 0.5f - sf * 0.5f, h * 0.5f, 0.035f), 0.014f, 0.07f, 0.02f, frame.Darker(0.35f));
                    Prim.Box(m, Xf.Move(0f, 0.015f, d * 0.5f + 0.02f), w, 0.03f, 0.04f, frame.Darker(0.06f));
                    int tiles = 5;
                    float tw = w / tiles;
                    m.Surface = ItemSurface.Glass;
                    for (int i = 0; i < tiles; i++)
                        Prim.Box(m, Xf.Move(-w * 0.5f + (i + 0.5f) * tw, 0.033f, d * 0.5f + 0.01f), tw - 0.006f, 0.008f, 0.06f, MatTone(detail, a.Rand(i) - 0.5f, 0.15f));
                    m.Surface = body;
                    break;
                }
                case 2:
                {
                    // An aluminium sash with a dark rubber seal round the pane, and its lever handle.
                    Leaf(-iw * 0.5f, iw * 0.5f, f, h - f, 0.006f, 0.035f, 0.045f, 1, frame.Darker(0.05f));
                    float pw = iw - 0.07f, ph = h - 2f * f - 0.07f;
                    m.Surface = ItemSurface.Rubber;
                    foreach (float s in Sides)
                    {
                        Prim.Box(m, Xf.Move(0f, h * 0.5f + s * (ph * 0.5f + 0.003f), 0.02f), pw, 0.008f, 0.012f, detail);
                        Prim.Box(m, Xf.Move(s * (pw * 0.5f + 0.003f), h * 0.5f, 0.02f), 0.008f, ph, 0.012f, detail);
                    }
                    m.Surface = ItemSurface.Metal;
                    Prim.Box(m, Xf.Move(iw * 0.5f - 0.0175f, h * 0.5f, 0.032f), 0.03f, 0.05f, 0.012f, detail.Lighter(0.2f));
                    Prim.Box(m, Xf.Move(iw * 0.5f - 0.0175f, h * 0.5f - 0.05f, 0.048f), 0.016f, 0.11f, 0.016f, detail.Lighter(0.2f));
                    m.Surface = body;
                    break;
                }
                case 3:
                {
                    // Two leaves in two tracks, overlapping at the middle, each with a finger pull; the track below.
                    float half = iw * 0.5f, lap = 0.03f;
                    Leaf(-half, lap, f, h - f, -0.015f, 0.035f, 0.025f, 1, frame);
                    Leaf(-lap, half, f, h - f, 0.015f, 0.035f, 0.025f, 1, frame.Lighter(0.04f));
                    Prim.Box(m, Xf.Move(0f, f + 0.006f, 0f), iw, 0.012f, d * 0.9f, detail);
                    foreach (float x in new[] { lap - 0.0175f - 0.02f, -lap + 0.0175f + 0.02f })
                        Prim.Box(m, Xf.Move(x, h * 0.5f, x > 0f ? 0.03f : -0.03f), 0.012f, 0.09f, 0.012f, detail);
                    break;
                }
                default:
                {
                    // Two sashes, two panes over two: the upper behind, the lower before it, overlapping at the meeting rail.
                    float mid = h * 0.5f;
                    Leaf(-iw * 0.5f, iw * 0.5f, mid - 0.02f, h - f, -0.022f, 0.045f, 0.04f, 2, frame);
                    Leaf(-iw * 0.5f, iw * 0.5f, f, mid + 0.02f, 0.022f, 0.045f, 0.04f, 2, frame.Lighter(0.03f));
                    Prim.Box(m, Xf.Move(0f, 0.015f, d * 0.5f + 0.03f), w, 0.03f, 0.06f, frame.Darker(0.08f));
                    // The paint flaking: patches of bare wood on the jambs, the head and the sill.
                    m.Surface = ItemSurface.Wood;
                    for (int i = 0; i < 7; i++)
                    {
                        float u = a.Rand(i * 3), v = a.Rand(i * 3 + 1), pw = 0.02f + a.Rand(i * 3 + 2) * 0.04f;
                        Rgba bare = MatTone(detail, v - 0.5f, 0.2f);
                        if (i < 4)
                        {
                            float s = i % 2 == 0 ? -1f : 1f;
                            Prim.Box(m, Xf.Move(s * (w - f) * 0.5f + (u - 0.5f) * f * 0.5f, f + v * (h - 2f * f), d * 0.5f + 0.001f), f * 0.45f, pw * 1.6f, 0.002f, bare);
                        }
                        else if (i < 6)
                            Prim.Box(m, Xf.Move((u - 0.5f) * (w - 0.2f), h - f * 0.5f, d * 0.5f + 0.001f), pw * 1.6f, f * 0.45f, 0.002f, bare);
                        else
                            Prim.Box(m, Xf.Move((u - 0.5f) * (w - 0.2f), 0.0305f, d * 0.5f + 0.03f), pw * 2f, 0.002f, 0.04f, bare);
                    }
                    m.Surface = body;
                    break;
                }
            }
        }

        /// <summary>A small scatter of glass shards lying flat, each a thin irregular sliver with a greener edge (colour 1).</summary>
        private static void GlassShards(ItemMesh m, ShapeArgs a)
        {
            Rgba glass = a.C(0, "#B8D4D0"), edge = a.C(1, "#7FA8A4");
            m.Surface = ItemSurface.Glass;
            for (int i = 0; i < 8; i++)
            {
                float r = 0.03f + a.Rand(i * 7) * 0.05f, turn = a.Rand(i * 7 + 1) * 360f;
                float ring = i == 0 ? 0f : 0.03f + a.Rand(i * 7 + 2) * 0.06f, at = i * 2.4f;
                int corners = a.Rand(i * 7 + 3) > 0.6f ? 4 : 3;
                var xy = new float[corners * 2];
                for (int c = 0; c < corners; c++)
                {
                    float ang = (c / (float)corners + (a.Rand(i * 7 + 4 + c) - 0.5f) * 0.18f) * 2f * (float)Math.PI;
                    float rr = r * (0.45f + a.Rand(i * 11 + c) * 0.55f) * (c == 0 ? 1.4f : 1f);
                    xy[2 * c] = (float)Math.Cos(ang) * rr;
                    xy[2 * c + 1] = (float)Math.Sin(ang) * rr;
                }
                Xf lie = Xf.Move((float)Math.Cos(at) * ring, 0.003f + i * 0.0012f, (float)Math.Sin(at) * ring) * Xf.RotY(turn)
                         * Xf.RotX(90f + (a.Rand(i * 7 + 6) - 0.5f) * 8f);
                Prim.Extrude(m, lie, xy, 0.004f, MatTone(glass, a.Rand(i * 5) - 0.5f, 0.1f), edge);
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A raised plant bed: a plank trough lined with dark sheeting (colour 1), on four square legs braced low, a capping
        /// rail round its rim. Empty: set down, the soil and the crop are the placed bed's own (<c>planter_soil</c>).
        /// </summary>
        private static void RaisedPlantBed(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.5f), d = a.P("d", 0.75f), h = a.P("h", 0.7f);
            Rgba wood = a.C(0, "#8A6A44"), liner = a.C(1, "#5E4630");
            const float board = 0.025f, leg = 0.07f, trough = 0.3f;
            float floor = h - trough;
            m.Surface = ItemSurface.Wood;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f - leg * 0.5f), floor * 0.5f, sz * (d * 0.5f - leg * 0.5f)), leg, floor, leg, wood.Darker(0.12f));
            // Braces low between the legs.
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(0f, 0.14f, s * (d * 0.5f - leg * 0.5f)), w - 2f * leg, 0.035f, 0.025f, wood.Darker(0.08f));
                Prim.Box(m, Xf.Move(s * (w * 0.5f - leg * 0.5f), 0.14f, 0f), 0.025f, 0.035f, d - 2f * leg, wood.Darker(0.08f));
            }
            // The trough: a floor of boards and three boards a side, each a little different.
            Prim.Box(m, Xf.Move(0f, floor + board * 0.5f, 0f), w, board, d, wood.Darker(0.05f));
            for (int i = 0; i < 3; i++)
            {
                float y = floor + board + i * 0.09f + 0.045f;
                foreach (float s in Sides)
                {
                    Rgba b = MatTone(wood, a.Rand(i * 4 + (s > 0f ? 1 : 0)) - 0.5f, 0.14f);
                    Prim.Box(m, Xf.Move(0f, y, s * (d * 0.5f - board * 0.5f)), w, 0.088f, board, b);
                    Prim.Box(m, Xf.Move(s * (w * 0.5f - board * 0.5f), y, 0f), board, 0.088f, d - 2f * board, b.Darker(0.04f));
                }
            }
            // The capping rail round the rim.
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(0f, h - 0.01f, s * (d * 0.5f - 0.03f)), w, 0.02f, 0.06f, wood.Lighter(0.06f));
                Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.03f), h - 0.01f, 0f), 0.06f, 0.02f, d - 0.12f, wood.Lighter(0.06f));
            }
            // The liner inside, up the walls and over the floor.
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, Xf.Move(0f, floor + board + 0.003f, 0f), w - 2f * board - 0.004f, 0.006f, d - 2f * board - 0.004f, liner);
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(0f, floor + board + 0.12f, s * (d * 0.5f - board - 0.004f)), w - 2f * board - 0.004f, 0.23f, 0.004f, liner.Darker(0.05f));
                Prim.Box(m, Xf.Move(s * (w * 0.5f - board - 0.004f), floor + board + 0.12f, 0f), 0.004f, 0.23f, d - 2f * board - 0.012f, liner.Darker(0.05f));
            }
            m.Surface = ItemSurface.Plain;
        }
    }
}
