namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Fridges and freezers set down as the settlement's cold storage (<c>ColdStorage</c>): an upright fridge, a shop's
    /// glass-door display fridge, and chest freezers. Real sizes in metres (P w, d, h), standing on y = 0, centred, the
    /// doors towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterFridges()
        {
            const string g = "furniture";
            Add(g, "fridge", ItemPose.Upright, Fridge);
            Add(g, "display_fridge", ItemPose.Upright, DisplayFridge);
            Add(g, "chest_freezer", ItemPose.Upright, ChestFreezer);
        }

        /// <summary>
        /// An upright fridge. P kind: 0 a fridge with a freezer door above the main one and long handles; 1 one tall door
        /// with a short handle; 2 a small under-counter fridge with a recessed grip.
        /// </summary>
        private static void Fridge(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.7f), d = a.P("d", 0.7f), h = a.P("h", 1.8f);
            int kind = (int)a.P("kind", 0f);
            Rgba body = a.C(0, "#ECEBE6"), trim = a.C(1, "#A8ACB0");
            float face = d * 0.5f, foot = 0.04f;
            m.Surface = ItemSurface.Painted;
            // The cabinet on a dark plinth with a vent grille, its doors a finger's width proud of it.
            Prim.Box(m, Xf.Move(0f, foot * 0.5f, -0.04f), w - 0.04f, foot, d - 0.08f, Hx("#2A2A2C"));
            Prim.Box(m, Xf.Move(0f, foot + (h - foot) * 0.5f, -0.03f), w, h - foot, d - 0.06f, body.Darker(0.04f));
            for (int i = 0; i < 4; i++)
                Prim.Box(m, Xf.Move(0f, foot * 0.25f + i * 0.008f, face - 0.078f), w - 0.12f, 0.003f, 0.004f, Hx("#4A4A4C"));
            float split = kind == 0 ? h - (h - foot) * 0.3f : h;
            var doors = kind == 0 ? new[] { (foot + 0.01f, split - 0.006f), (split + 0.006f, h - 0.01f) } : new[] { (foot + 0.01f, h - 0.01f) };
            foreach ((float lo, float hi) in doors)
            {
                float y = (lo + hi) * 0.5f, dh = hi - lo;
                Prim.Box(m, Xf.Move(0f, y, face - 0.025f), w - 0.006f, dh, 0.05f, body);
                // A rubber seal round the door's edge, seen at the sides.
                m.Surface = ItemSurface.Rubber;
                foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.006f), y, face - 0.055f), 0.008f, dh - 0.01f, 0.008f, Hx("#8A8A86"));
                m.Surface = ItemSurface.Metal;
                if (kind == 2)
                {
                    // A grip pressed into the door's top edge.
                    Prim.Box(m, Xf.Move(0f, hi - 0.03f, face + 0.002f), w * 0.5f, 0.025f, 0.006f, trim.Darker(0.2f));
                }
                else
                {
                    // A long bar handle on stand-offs by the hinge's far side.
                    float len = kind == 0 ? dh * 0.55f : 0.32f, hx = w * 0.5f - 0.06f;
                    float hy = kind == 0 && lo > split ? lo + 0.04f + len * 0.5f : kind == 0 ? hi - 0.04f - len * 0.5f : foot + dh * 0.6f;
                    Prim.Box(m, Xf.Move(hx, hy, face + 0.035f), 0.022f, len, 0.022f, trim);
                    foreach (float e in Sides) Prim.Box(m, Xf.Move(hx, hy + e * (len * 0.5f - 0.02f), face + 0.012f), 0.014f, 0.014f, 0.03f, trim.Darker(0.15f));
                }
                m.Surface = ItemSurface.Painted;
            }
            // Hinge covers at the top and the foot of the door side.
            m.Surface = ItemSurface.Plain;
            foreach (float y in new[] { foot + 0.02f, h - 0.012f })
                Prim.Box(m, Xf.Move(-w * 0.5f + 0.04f, y, face - 0.01f), 0.05f, 0.02f, 0.04f, trim.Darker(0.1f));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A shop's display fridge: a steel cabinet with a full-height glass door in a dark frame, wire shelves of bottles and
        /// cans behind it, a lit sign panel across the top and a vent grille at the foot.
        /// </summary>
        private static void DisplayFridge(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.7f), d = a.P("d", 0.75f), h = a.P("h", 2.0f);
            Rgba steel = a.C(0, "#C8CCD0"), frame = a.C(1, "#2A2A2C");
            float face = d * 0.5f, plinth = 0.14f, sign = 0.2f, top = h - sign;
            m.Surface = ItemSurface.Metal;
            // A hollow carcass, so the stock shows through the glass.
            Prim.Box(m, Xf.Move(0f, plinth * 0.5f, 0f), w, plinth, d, steel.Darker(0.1f));
            Prim.Box(m, Xf.Move(0f, (top + h) * 0.5f, 0f), w, sign, d, steel);
            foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.015f), (plinth + top) * 0.5f, 0f), 0.03f, top - plinth, d, steel);
            Prim.Box(m, Xf.Move(0f, (plinth + top) * 0.5f, -face + 0.015f), w - 0.06f, top - plinth, 0.03f, steel.Darker(0.25f));
            for (int i = 0; i < 6; i++)
                Prim.Box(m, Xf.Move(0f, 0.03f + i * 0.016f, face + 0.002f), w - 0.12f, 0.005f, 0.004f, frame);
            // The sign panel: a pale lit strip with a cold blue band.
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, top + sign * 0.5f, face + 0.004f), w - 0.06f, sign - 0.05f, 0.008f, Hx("#F2F4F6"));
            Prim.Box(m, Xf.Move(0f, top + sign * 0.5f, face + 0.009f), w - 0.06f, 0.04f, 0.004f, Hx("#3A78C0"));
            // Wire shelves of drink: bottles and cans in rows.
            m.Surface = ItemSurface.Metal;
            int shelves = 5;
            float inner = top - plinth - 0.04f;
            for (int i = 0; i < shelves; i++)
            {
                float y = plinth + 0.02f + i * inner / shelves;
                Prim.Box(m, Xf.Move(0f, y, 0f), w - 0.08f, 0.008f, d - 0.12f, steel.Darker(0.3f));
                m.Surface = i % 2 == 0 ? ItemSurface.Glass : ItemSurface.Metal;
                Rgba drink = i % 3 == 0 ? Hx("#7A3A1E") : i % 3 == 1 ? Hx("#C83A2E") : Hx("#3E8A4E");
                for (int b = 0; b < 5; b++)
                {
                    float x = -w * 0.5f + 0.1f + b * (w - 0.2f) / 4f;
                    if (i % 2 == 0) Prim.Cylinder(m, Xf.Move(x, y + 0.004f, face - 0.18f), 0.032f, 0.22f, 10, drink);
                    else Prim.Cylinder(m, Xf.Move(x, y + 0.004f, face - 0.18f), 0.033f, 0.12f, 10, drink);
                }
                m.Surface = ItemSurface.Metal;
            }
            // The glass door in its frame, a long handle on the right.
            float dy = (plinth + top) * 0.5f, dh = top - plinth;
            Prim.Box(m, Xf.Move(0f, top - 0.025f, face - 0.02f), w - 0.02f, 0.05f, 0.04f, frame);
            Prim.Box(m, Xf.Move(0f, plinth + 0.025f, face - 0.02f), w - 0.02f, 0.05f, 0.04f, frame);
            foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.035f), dy, face - 0.02f), 0.05f, dh, 0.04f, frame);
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(0f, dy, face - 0.02f), w - 0.1f, dh - 0.1f, 0.006f, Hx("#D8E8EE"));
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(w * 0.5f - 0.09f, dy, face + 0.02f), 0.02f, dh * 0.5f, 0.02f, steel.Lighter(0.1f));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A chest freezer, its lid hinged at the back. P kind: 0 a white chest with a solid lid lifting at a front grip and a
        /// small lit panel; 1 a shop's freezer with painted sides and two sliding glass lids over frozen stock.
        /// </summary>
        private static void ChestFreezer(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.2f), d = a.P("d", 0.7f), h = a.P("h", 0.85f);
            int kind = (int)a.P("kind", 0f);
            Rgba body = a.C(0, "#F0EFEA"), trim = a.C(1, "#8A9098");
            float face = d * 0.5f, lid = 0.07f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, 0.03f, 0f), w - 0.06f, 0.06f, d - 0.06f, Hx("#2A2A2C"));
            if (kind == 0)
            {
                Prim.Box(m, Xf.Move(0f, 0.06f + (h - lid - 0.06f) * 0.5f, 0f), w, h - lid - 0.06f, d, body.Darker(0.03f));
                // The lid, a little proud all round, with a rubber seal under it and a grip at the front.
                Prim.Box(m, Xf.Move(0f, h - lid * 0.5f, 0.005f), w + 0.01f, lid, d + 0.01f, body);
                m.Surface = ItemSurface.Rubber;
                Prim.Box(m, Xf.Move(0f, h - lid - 0.004f, 0f), w - 0.02f, 0.008f, d - 0.02f, Hx("#8A8A86"));
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, Xf.Move(0f, h - lid * 0.6f, face + 0.015f), 0.3f, 0.03f, 0.03f, trim);
                // A small panel of lights at the front's right, and the vent at the foot of the side.
                Prim.Box(m, Xf.Move(w * 0.5f - 0.14f, h - lid - 0.07f, face + 0.002f), 0.12f, 0.05f, 0.006f, trim.Darker(0.2f));
                Prim.Sphere(m, Xf.Move(w * 0.5f - 0.17f, h - lid - 0.07f, face + 0.006f), 0.006f, Hx("#4EC85A"), 8);
                for (int i = 0; i < 5; i++)
                    Prim.Box(m, Xf.Move(w * 0.5f + 0.002f, 0.12f + i * 0.02f, -0.1f), 0.004f, 0.006f, 0.24f, Hx("#4A4A4C"));
                m.Surface = ItemSurface.Plain;
                return;
            }
            // A shop's freezer: a hollow tub, frozen stock inside, glass lids in a steel frame.
            float rim = h - 0.04f, wall = 0.05f;
            Prim.Box(m, Xf.Move(0f, 0.06f + 0.06f, 0f), w, 0.12f, d, body.Darker(0.05f));
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(0f, (0.18f + rim) * 0.5f, s * (face - wall * 0.5f)), w, rim - 0.18f, wall, body);
                Prim.Box(m, Xf.Move(s * (w * 0.5f - wall * 0.5f), (0.18f + rim) * 0.5f, 0f), wall, rim - 0.18f, d - wall * 2f, body);
            }
            Prim.Box(m, Xf.Move(0f, 0.18f, 0f), w - wall * 2f, 0.02f, d - wall * 2f, Hx("#E8EEF2"));
            // A white band along the front, and the stock: boxes and lollies in their wrappers.
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, rim - 0.12f, face + 0.002f), w - 0.04f, 0.06f, 0.004f, trim);
            m.Surface = ItemSurface.Matte;
            for (int i = 0; i < 6; i++)
            {
                float x = -w * 0.5f + wall + 0.1f + i * (w - wall * 2f - 0.2f) / 5f;
                Rgba wrap = i % 3 == 0 ? Hx("#E8C83A") : i % 3 == 1 ? Hx("#D84A6A") : Hx("#6AB8E0");
                Prim.Box(m, Xf.Move(x, 0.3f, -0.08f), 0.14f, 0.22f, 0.18f, wrap);
                Prim.Box(m, Xf.Move(x, 0.26f, 0.12f), 0.12f, 0.14f, 0.12f, wrap.Darker(0.15f));
            }
            // Two sliding glass lids in a steel frame, one drawn a little over the other.
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, rim + 0.02f, -face + 0.02f), w, 0.04f, 0.04f, Hx("#B8BCC0"));
            Prim.Box(m, Xf.Move(0f, rim + 0.02f, face - 0.02f), w, 0.04f, 0.04f, Hx("#B8BCC0"));
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.02f), rim + 0.02f, 0f), 0.04f, 0.04f, d, Hx("#B8BCC0"));
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(-w * 0.22f, rim + 0.01f, 0f), w * 0.5f, 0.006f, d - 0.06f, Hx("#D8E8EE"));
            Prim.Box(m, Xf.Move(w * 0.2f, rim + 0.024f, 0f), w * 0.5f, 0.006f, d - 0.06f, Hx("#D8E8EE"));
            m.Surface = ItemSurface.Plain;
        }
    }
}
