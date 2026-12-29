using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Cooking appliances set down at a settlement (<c>FurnitureRules.Cooker</c>, <c>Fire</c>, <c>Appliance</c>): kitchen
    /// ranges, a fryer and a microwave on the grid; a kettle grill, a brazier and a wood stove that burn fuel; and the
    /// kitchen's gadgets (a toaster, coffee makers, a hot-dog roller, a popcorn machine). Real sizes in metres (P w, d, h),
    /// standing on y = 0, centred, the front towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterCookers()
        {
            const string g = "furniture";
            Add(g, "range", ItemPose.Upright, Range);
            Add(g, "fryer", ItemPose.Upright, Fryer);
            Add(g, "microwave", ItemPose.Upright, Microwave);
            Add(g, "kettle_grill", ItemPose.Upright, KettleGrill);
            Add(g, "brazier", ItemPose.Upright, Brazier);
            Add(g, "wood_stove", ItemPose.Upright, WoodStove);
            Add(g, "toaster", ItemPose.Upright, Toaster);
            Add(g, "coffee_maker", ItemPose.Upright, CoffeeMaker);
            Add(g, "hot_dog_roller", ItemPose.Upright, HotDogRoller);
            Add(g, "popcorn_machine", ItemPose.Upright, PopcornMachine);
        }

        /// <summary>
        /// A freestanding cooker: a hob on top, a strip of dials across the front and an oven below. P kind: 0 an enamel range
        /// with four coil rings and an oven window; 1 a steel range with a black glass hob and a glass oven door; 2 a broad
        /// catering range with six burners under cast grates and two oven doors.
        /// </summary>
        private static void Range(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.76f), d = a.P("d", 0.66f), h = a.P("h", 0.92f);
            int kind = (int)a.P("kind", 0f);
            Rgba body = a.C(0, "#E6E2D6"), dark = a.C(1, "#2A2A2C");
            float face = d * 0.5f, plinth = 0.08f, top = 0.03f, dials = 0.1f;
            m.Surface = kind == 0 ? ItemSurface.Painted : ItemSurface.Metal;
            // The carcass on a recessed plinth, the hob plate on top.
            Prim.Box(m, Xf.Move(0f, plinth * 0.5f, -0.03f), w - 0.04f, plinth, d - 0.06f, dark.Darker(0.2f));
            Prim.Box(m, Xf.Move(0f, plinth + (h - top - plinth) * 0.5f, 0f), w, h - top - plinth, d, body);
            if (kind == 1)
            {
                m.Surface = ItemSurface.Glass;
                Prim.Box(m, Xf.Move(0f, h - top * 0.5f, 0f), w, top, d, Hx("#141416"));
            }
            else Prim.Box(m, Xf.Move(0f, h - top * 0.5f, 0f), w, top, d, body.Darker(0.08f));
            // The hob: coil rings, painted rings on the glass, or burners under cast grates.
            int cols = kind == 2 ? 3 : 2;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - (cols - 1) * 0.5f) * w / cols, z = (r - 0.5f) * d * 0.45f;
                    float rad = Math.Min(w / cols, d * 0.45f) * (0.36f - (c + r) % 2 * 0.06f);
                    if (kind == 0)
                    {
                        m.Surface = ItemSurface.Metal;
                        Prim.Cylinder(m, Xf.Move(x, h, z), rad + 0.012f, 0.004f, 20, Hx("#B8BCC0"));
                        for (int t = 0; t < 3; t++) Prim.Torus(m, Xf.Move(x, h + 0.01f, z), rad * (0.35f + t * 0.3f), 0.005f, 20, 5, dark);
                    }
                    else if (kind == 1)
                    {
                        m.Surface = ItemSurface.Plain;
                        Prim.Torus(m, Xf.Move(x, h + 0.0005f, z), rad, 0.003f, 24, 4, Hx("#6A6A6E"));
                    }
                    else
                    {
                        m.Surface = ItemSurface.Metal;
                        Prim.Cylinder(m, Xf.Move(x, h, z), rad * 0.45f, 0.03f, 16, dark.Lighter(0.1f));
                        // A cast grate of four bars over each burner.
                        for (int b = 0; b < 2; b++)
                        {
                            Prim.Box(m, Xf.Move(x, h + 0.045f, z), b == 0 ? rad * 2f : 0.016f, 0.016f, b == 0 ? 0.016f : rad * 2f, dark);
                            foreach (float s in Sides)
                                Prim.Box(m, Xf.Move(x + (b == 0 ? 0f : s * rad), h + 0.045f, z + (b == 0 ? s * rad : 0f)),
                                    b == 0 ? rad * 2f : 0.016f, 0.016f, b == 0 ? 0.016f : rad * 2f, dark);
                        }
                    }
                }
            // A strip of dials across the top of the front.
            float dy = h - top - dials * 0.5f;
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, dy, face + 0.004f), w - 0.02f, dials - 0.01f, 0.008f, kind == 0 ? body.Darker(0.1f) : dark);
            int knobs = kind == 2 ? 8 : 5;
            for (int k = 0; k < knobs; k++)
            {
                float x = (k - (knobs - 1) * 0.5f) * (w - 0.1f) / knobs;
                Prim.Cylinder(m, Xf.Move(x, dy, face + 0.008f) * Xf.RotX(90f), 0.02f, 0.022f, 14, kind == 0 ? Hx("#EDEAE2") : Hx("#C8CCD0"));
                Prim.Box(m, Xf.Move(x, dy + 0.01f, face + 0.031f), 0.004f, 0.016f, 0.002f, dark);
            }
            // The oven doors under the dials: a window in each and a bar handle along the top.
            float lo = plinth + 0.02f, hi = h - top - dials - 0.015f;
            int doors = kind == 2 ? 2 : 1;
            for (int i = 0; i < doors; i++)
            {
                float dw = (w - 0.02f) / doors - (doors > 1 ? 0.01f : 0f), x = (i - (doors - 1) * 0.5f) * (w / doors);
                float y = (lo + hi) * 0.5f, dh = hi - lo;
                m.Surface = kind == 0 ? ItemSurface.Painted : ItemSurface.Metal;
                Prim.Box(m, Xf.Move(x, y, face + 0.012f), dw, dh, 0.024f, kind == 1 ? dark : body.Lighter(0.04f));
                m.Surface = ItemSurface.Glass;
                Prim.Box(m, Xf.Move(x, y - dh * 0.05f, face + 0.025f), dw * 0.66f, dh * 0.45f, 0.004f, Hx("#1E2022"));
                m.Surface = ItemSurface.Metal;
                Prim.Rod(m, Xf.Identity, new P3(x - dw * 0.38f, hi - 0.04f, face + 0.055f), new P3(x + dw * 0.38f, hi - 0.04f, face + 0.055f), 0.011f, 10, Hx("#C8CCD0"));
                foreach (float s in Sides)
                    Prim.Rod(m, Xf.Identity, new P3(x + s * dw * 0.36f, hi - 0.04f, face + 0.024f), new P3(x + s * dw * 0.36f, hi - 0.04f, face + 0.055f), 0.007f, 8, Hx("#A8ACB0"));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A floor-standing fryer: a stainless cabinet with a door, the oil well on top with two wire baskets hung over it on a
        /// rail, their long handles towards the front, and a control panel rising at the back.
        /// </summary>
        private static void Fryer(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.42f), d = a.P("d", 0.72f), h = a.P("h", 1.05f);
            Rgba steel = a.C(0, "#B8BCC0"), dark = a.C(1, "#2A2A2C");
            float face = d * 0.5f, well = 0.9f * h, panel = h - well;
            m.Surface = ItemSurface.Metal;
            // Four short legs and the cabinet on them.
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.04f), 0f, sz * (d * 0.5f - 0.05f)), 0.018f, 0.12f, 10, steel.Darker(0.2f));
            Prim.Box(m, Xf.Move(0f, 0.12f + (well - 0.12f) * 0.5f, 0f), w, well - 0.12f, d, steel);
            Prim.Box(m, Xf.Move(0f, (0.16f + well - 0.08f) * 0.5f, face + 0.006f), w - 0.04f, well - 0.24f, 0.012f, steel.Lighter(0.08f));
            Prim.Box(m, Xf.Move(w * 0.5f - 0.06f, well * 0.6f, face + 0.02f), 0.018f, 0.14f, 0.018f, dark);
            // The oil well: a dark recess with a rim, and the panel at the back.
            Prim.Box(m, Xf.Move(0f, well - 0.004f, face * 0.1f), w - 0.06f, 0.01f, d * 0.6f, Hx("#4A3A1E"));
            Prim.Box(m, Xf.Move(0f, well + panel * 0.5f, -face + 0.06f), w, panel, 0.12f, steel.Darker(0.05f));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, well + panel * 0.5f, -face + 0.121f), w - 0.06f, panel - 0.03f, 0.004f, dark);
            foreach (float s in Sides)
                Prim.Cylinder(m, Xf.Move(s * w * 0.22f, well + panel * 0.5f, -face + 0.123f) * Xf.RotX(90f), 0.016f, 0.018f, 12, steel.Lighter(0.2f));
            // Two wire baskets on the rail, handles out over the front.
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides)
            {
                float x = s * w * 0.22f;
                Prim.Box(m, Xf.Move(x, well + 0.06f, face * 0.05f), w * 0.4f, 0.1f, d * 0.4f, Hx("#8A8E92").Darker(0.2f));
                Prim.Box(m, Xf.Move(x, well + 0.112f, face * 0.05f), w * 0.4f + 0.008f, 0.006f, d * 0.4f + 0.008f, Hx("#C8CCD0"));
                Prim.Rod(m, Xf.Identity, new P3(x, well + 0.1f, face * 0.05f + d * 0.2f), new P3(x, well + 0.16f, face + 0.08f), 0.008f, 8, Hx("#C8CCD0"));
                Prim.Rod(m, Xf.Identity, new P3(x, well + 0.16f, face + 0.08f), new P3(x, well + 0.17f, face + 0.2f), 0.014f, 10, dark);
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A countertop microwave: a box on little feet, a dark glass door on the left and a keypad on the right.</summary>
        private static void Microwave(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.5f), d = a.P("d", 0.38f), h = a.P("h", 0.3f);
            Rgba body = a.C(0, "#E8E6E0"), dark = a.C(1, "#2A2A2C");
            float face = d * 0.5f, foot = 0.01f, split = w * 0.68f;
            m.Surface = ItemSurface.Painted;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.04f), 0f, sz * (d * 0.5f - 0.04f)), 0.012f, foot, 8, dark);
            Prim.RoundBox(m, Xf.Move(0f, foot + (h - foot) * 0.5f, -0.01f), w, h - foot, d - 0.02f, 0.012f, body);
            // The door, its dark window with a fine mesh band, and a recessed grip at its right.
            float dx = -w * 0.5f + split * 0.5f + 0.005f;
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(dx, foot + (h - foot) * 0.5f, face - 0.008f), split, h - foot - 0.02f, 0.016f, body.Lighter(0.05f));
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(dx - 0.02f, foot + (h - foot) * 0.5f, face + 0.001f), split * 0.72f, (h - foot) * 0.66f, 0.003f, Hx("#1A1C1E"));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(-w * 0.5f + split - 0.02f, foot + (h - foot) * 0.5f, face + 0.002f), 0.016f, (h - foot) * 0.6f, 0.006f, body.Darker(0.15f));
            // The keypad: a small display over a grid of buttons and a dial.
            float kx = -w * 0.5f + split + (w - split) * 0.5f;
            Prim.Box(m, Xf.Move(kx, foot + (h - foot) * 0.5f, face - 0.004f), w - split - 0.02f, h - foot - 0.03f, 0.008f, dark.Lighter(0.1f));
            Prim.Box(m, Xf.Move(kx, h - 0.05f, face + 0.001f), (w - split) * 0.6f, 0.022f, 0.003f, Hx("#3A6A4A"));
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                    Prim.Box(m, Xf.Move(kx + (c - 1) * 0.026f, h - 0.09f - r * 0.026f, face + 0.001f), 0.02f, 0.018f, 0.004f, Hx("#C8CCD0"));
            Prim.Cylinder(m, Xf.Move(kx, foot + 0.04f, face) * Xf.RotX(90f), 0.02f, 0.012f, 14, Hx("#C8CCD0"));
        }

        /// <summary>
        /// A kettle grill: a round black bowl on three legs (two with wheels) with a grate inside and an ash pan below, its
        /// domed lid hung by its rim on the side.
        /// </summary>
        private static void KettleGrill(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.85f), d = a.P("d", 0.6f), h = a.P("h", 0.95f);
            Rgba enamel = a.C(0, "#1E1E20"), steel = a.C(1, "#8A8E92");
            // The bowl as wide as the grill is deep; the lid hung beside it takes up the rest of its width.
            float r = Math.Min(w * 0.33f, d * 0.43f), rim = h * 0.82f, bowl = r * 0.7f;
            // Three legs splayed from under the bowl, wheels on two of them and a ring tying them.
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 3; i++)
            {
                float t = i * 2.0944f + 0.5236f;
                var foot = new P3((float)Math.Cos(t) * r * 1.05f, 0.03f, (float)Math.Sin(t) * r * 1.05f);
                var top = new P3((float)Math.Cos(t) * r * 0.55f, rim - bowl + 0.04f, (float)Math.Sin(t) * r * 0.55f);
                Prim.Rod(m, Xf.Identity, foot, top, 0.012f, 8, steel);
                if (i < 2) Prim.Cylinder(m, Xf.Move(foot.X + 0.02f, 0.06f, foot.Z) * Xf.RotZ(90f), 0.06f, 0.035f, 14, Hx("#1A1A1A"));
            }
            Prim.Torus(m, Xf.Move(0f, (rim - bowl) * 0.45f, 0f), r * 0.82f, 0.006f, 24, 4, steel);
            Prim.Cylinder(m, Xf.Move(0f, (rim - bowl) * 0.45f - 0.004f, 0f), r * 0.55f, 0.008f, 20, steel.Darker(0.2f));
            // The bowl, enamelled outside, with a vent damper at its foot and the grate across it below the rim.
            m.Surface = ItemSurface.Painted;
            float[] rs = new float[7], ys = new float[7];
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f * 1.5708f;
                rs[i] = 0.02f + (float)Math.Sin(t) * (r - 0.02f);
                ys[i] = rim - bowl + bowl * (1f - (float)Math.Cos(t));
            }
            Prim.Lathe(m, Xf.Identity, rs, ys, 28, enamel, null, true, false);
            Prim.Torus(m, Xf.Move(0f, rim, 0f), r, 0.008f, 28, 5, enamel.Lighter(0.1f));
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, rim - 0.06f, 0f), r * 0.93f, 0.004f, 24, Hx("#2A2624"));
            for (int b = -4; b <= 4; b++)
            {
                float z = b * r * 0.2f, half = (float)Math.Sqrt(Math.Max(0f, r * r * 0.9f - z * z));
                Prim.Rod(m, Xf.Identity, new P3(-half, rim - 0.05f, z), new P3(half, rim - 0.05f, z), 0.0035f, 5, steel.Lighter(0.2f));
            }
            // The lid on its side: a dome hung from a hook at the bowl's rim, its handle out.
            m.Surface = ItemSurface.Painted;
            Xf lid = Xf.Move(r + 0.03f, rim - r * 0.6f, 0f) * Xf.RotZ(-90f);
            Prim.Lathe(m, lid, new[] { r, r * 0.9f, r * 0.65f, r * 0.3f, 0.01f }, new[] { 0f, 0.04f, 0.1f, 0.14f, 0.15f }, 24, enamel, null, false, false);
            Prim.Torus(m, lid, r, 0.008f, 24, 5, enamel.Lighter(0.15f));
            Prim.Disc(m, lid, r * 0.97f, 0.004f, 24, new P3(0f, -1f, 0f), Hx("#3A3634"));
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(r + 0.19f, rim - r * 0.6f - 0.05f, 0f), new P3(r + 0.19f, rim - r * 0.6f + 0.05f, 0f), 0.012f, 8, Hx("#2A2220"));
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(r, rim, 0f), new P3(r + 0.04f, rim + 0.02f, 0f), 0.004f, 5, steel);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A brazier: a fire basket of upright steel bars held by hoops, on three legs over a pan for the ash, with charred
        /// logs and coals in it.
        /// </summary>
        private static void Brazier(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), h = a.P("h", 0.9f);
            Rgba iron = a.C(0, "#3A3634"), rust = a.C(1, "#6A4A3A");
            float r = w * 0.45f, floor = h * 0.42f;
            m.Surface = ItemSurface.Rust;
            for (int i = 0; i < 3; i++)
            {
                float t = i * 2.0944f;
                Prim.Rod(m, Xf.Identity, new P3((float)Math.Cos(t) * r * 1.05f, 0f, (float)Math.Sin(t) * r * 1.05f),
                    new P3((float)Math.Cos(t) * r * 0.7f, floor, (float)Math.Sin(t) * r * 0.7f), 0.014f, 8, iron);
            }
            Prim.Cylinder(m, Xf.Move(0f, floor - 0.02f, 0f), r * 0.72f, 0.02f, 20, rust.Darker(0.2f));
            Prim.Torus(m, Xf.Move(0f, floor * 0.4f, 0f), r * 0.88f, 0.007f, 20, 4, iron);
            // The basket: bars splaying out from the pan to the rim, three hoops round them.
            int bars = 14;
            for (int i = 0; i < bars; i++)
            {
                float t = i * 2f * (float)Math.PI / bars;
                Prim.Rod(m, Xf.Identity, new P3((float)Math.Cos(t) * r * 0.7f, floor, (float)Math.Sin(t) * r * 0.7f),
                    new P3((float)Math.Cos(t) * r, h, (float)Math.Sin(t) * r), 0.008f, 6, i % 3 == 0 ? rust : iron);
            }
            for (int k = 0; k < 3; k++)
            {
                float f = (k + 0.5f) / 3f;
                Prim.Torus(m, Xf.Move(0f, floor + (h - floor) * f, 0f), r * (0.7f + 0.3f * f), 0.009f, 24, 5, k == 2 ? iron.Lighter(0.05f) : rust);
            }
            Prim.Torus(m, Xf.Move(0f, h, 0f), r, 0.012f, 24, 5, iron);
            // Charred logs and coals in the basket.
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(-r * 0.6f, floor + 0.05f, -0.04f), new P3(r * 0.6f, floor + 0.08f, 0.05f), 0.04f, 8, Hx("#2A2420"));
            Prim.Rod(m, Xf.Identity, new P3(-0.05f, floor + 0.08f, -r * 0.6f), new P3(0.04f, floor + 0.11f, r * 0.6f), 0.038f, 8, Hx("#3A2E26"));
            m.Surface = ItemSurface.Matte;
            for (int i = 0; i < 6; i++)
            {
                float t = i * 1.1f;
                Prim.Sphere(m, Xf.Move((float)Math.Cos(t) * r * 0.4f, floor + 0.03f, (float)Math.Sin(t) * r * 0.4f), 0.03f, Hx("#1E1C1A"), 8);
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// An old cast-iron wood stove on four bowed legs: a firebox with a door and a window in it (the fire shows through
        /// it), a hob on top with two round lids, a brass rail along the front and a flue collar rising at the back.
        /// </summary>
        private static void WoodStove(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.8f), d = a.P("d", 0.6f), h = a.P("h", 0.9f);
            Rgba iron = a.C(0, "#2E2E30"), brass = a.C(1, "#B8A070");
            float face = d * 0.5f, legs = 0.16f, hob = h * 0.78f;
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Rod(m, Xf.Identity, new P3(sx * (w * 0.5f - 0.02f), 0f, sz * (face - 0.02f)), new P3(sx * (w * 0.5f - 0.06f), legs + 0.01f, sz * (face - 0.06f)),
                        0.02f, 8, iron.Darker(0.2f));
            // The firebox, its hob plate overhanging a little, and a moulded band under it.
            Prim.Box(m, Xf.Move(0f, legs + (hob - legs) * 0.5f, 0f), w - 0.04f, hob - legs, d - 0.04f, iron);
            Prim.Box(m, Xf.Move(0f, hob + 0.015f, 0f), w + 0.02f, 0.03f, d + 0.02f, iron.Darker(0.15f));
            Prim.Box(m, Xf.Move(0f, legs + 0.02f, 0f), w, 0.04f, d, iron.Darker(0.1f));
            foreach (float s in Sides)
            {
                Prim.Cylinder(m, Xf.Move(s * w * 0.2f, hob + 0.03f, 0.02f), w * 0.14f, 0.008f, 20, iron.Lighter(0.06f));
                Prim.Cylinder(m, Xf.Move(s * w * 0.2f, hob + 0.038f, 0.02f), 0.012f, 0.012f, 8, brass);
            }
            // The firebox door: a frame round a dark window, hinged on the left, a brass latch on the right.
            float dy = h * 0.42f, dw = w * 0.5f, dh = h * 0.26f;
            Prim.Box(m, Xf.Move(0f, dy, face - 0.012f), dw, dh, 0.024f, iron.Lighter(0.08f));
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(0f, dy, face + 0.002f), w * 0.42f, h * 0.2f, 0.004f, Hx("#1A1410"));
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides) Prim.Cylinder(m, Xf.Move(-dw * 0.5f, dy + s * dh * 0.32f, face - 0.012f), 0.012f, 0.04f, 8, iron.Darker(0.2f));
            Prim.Rod(m, Xf.Identity, new P3(dw * 0.5f - 0.02f, dy, face), new P3(dw * 0.5f + 0.04f, dy, face + 0.03f), 0.008f, 6, brass);
            // An ash drawer below, a brass rail across the front and the flue collar at the back.
            Prim.Box(m, Xf.Move(0f, legs + 0.08f, face - 0.012f), w * 0.5f, 0.07f, 0.024f, iron.Lighter(0.05f));
            Prim.Cylinder(m, Xf.Move(0f, legs + 0.08f, face) * Xf.RotX(90f), 0.012f, 0.02f, 8, brass);
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.5f, hob - 0.04f, face + 0.05f), new P3(w * 0.5f, hob - 0.04f, face + 0.05f), 0.009f, 8, brass);
            foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(s * w * 0.48f, hob - 0.04f, face - 0.01f), new P3(s * w * 0.48f, hob - 0.04f, face + 0.05f), 0.007f, 6, brass);
            Prim.Cylinder(m, Xf.Move(0f, hob + 0.03f, -face + 0.12f), 0.075f, h - hob - 0.03f, 18, iron.Darker(0.1f));
            Prim.Torus(m, Xf.Move(0f, h - 0.01f, -face + 0.12f), 0.075f, 0.01f, 18, 5, iron);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A two-slot chrome toaster with rounded ends, a lever and a dial on its side, and a crumb tray at its foot.</summary>
        private static void Toaster(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.28f), d = a.P("d", 0.17f), h = a.P("h", 0.2f);
            Rgba chrome = a.C(0, "#C8CCD0"), dark = a.C(1, "#2A2A2C");
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, 0.008f, 0f), w - 0.01f, 0.016f, d - 0.01f, dark);
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, 0.016f + (h - 0.016f) * 0.5f, 0f), w - 0.04f, h - 0.016f, d, 0.03f, chrome);
            m.Surface = ItemSurface.Plain;
            foreach (float s in Sides) Prim.Box(m, Xf.Move(0f, h - 0.002f, s * d * 0.18f), w * 0.62f, 0.006f, 0.024f, Hx("#141414"));
            // The lever in its slot and the browning dial on the right end.
            Prim.Box(m, Xf.Move(w * 0.5f - 0.02f, h * 0.55f, 0f), 0.006f, h * 0.55f, 0.008f, Hx("#141414"));
            Prim.Box(m, Xf.Move(w * 0.5f - 0.004f, h * 0.7f, 0f), 0.022f, 0.016f, 0.03f, dark);
            Prim.Cylinder(m, Xf.Move(w * 0.5f - 0.02f, h * 0.3f, 0.04f) * Xf.RotZ(-90f), 0.014f, 0.012f, 12, dark);
            Prim.Box(m, Xf.Move(0f, 0.022f, d * 0.5f + 0.003f), w * 0.4f, 0.01f, 0.006f, dark.Lighter(0.1f));
        }

        /// <summary>
        /// A coffee maker. P kind: 0 a filter machine with a water tank at the back, a filter head over a glass jug on a
        /// warming plate; 1 an espresso machine with a pressure gauge, a group head and its handle, a steam wand and cups on
        /// top.
        /// </summary>
        private static void CoffeeMaker(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.22f), d = a.P("d", 0.25f), h = a.P("h", 0.35f);
            int kind = (int)a.P("kind", 0f);
            Rgba body = a.C(0, "#2A2A2C"), trim = a.C(1, "#C8D0D4");
            float face = d * 0.5f;
            if (kind == 0)
            {
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, Xf.Move(0f, 0.015f, 0f), w, 0.03f, d, body);
                Prim.Box(m, Xf.Move(0f, h * 0.5f, -face + d * 0.2f), w, h, d * 0.4f, body);
                Prim.Box(m, Xf.Move(0f, h - 0.04f, d * 0.05f), w, 0.08f, d * 0.88f, body.Lighter(0.05f));
                m.Surface = ItemSurface.Glass;
                Prim.Box(m, Xf.Move(w * 0.5f + 0.001f, h * 0.55f, -face + d * 0.2f), 0.004f, h * 0.5f, d * 0.2f, Hx("#A8C8D8"));
                // The jug on the warming plate, half full.
                m.Surface = ItemSurface.Metal;
                Prim.Cylinder(m, Xf.Move(0f, 0.03f, face * 0.3f), w * 0.4f, 0.006f, 18, trim.Darker(0.3f));
                m.Surface = ItemSurface.Glass;
                Prim.Lathe(m, Xf.Move(0f, 0.036f, face * 0.3f), new[] { w * 0.3f, w * 0.38f, w * 0.36f, w * 0.26f, w * 0.27f },
                    new[] { 0f, 0.04f, 0.09f, 0.13f, 0.15f }, 18, Hx("#C8DCE4"), null, true, false);
                m.Surface = ItemSurface.Matte;
                Prim.Cylinder(m, Xf.Move(0f, 0.04f, face * 0.3f), w * 0.33f, 0.05f, 18, Hx("#3A2214"));
                m.Surface = ItemSurface.Plain;
                Prim.Torus(m, Xf.Move(0f, 0.036f + 0.15f, face * 0.3f), w * 0.27f, 0.006f, 18, 4, body);
                Prim.Torus(m, Xf.Move(w * 0.38f, 0.1f, face * 0.3f) * Xf.RotZ(100f) * Xf.RotX(90f), 0.03f, 0.006f, 12, 4, body, 200f);
                Prim.Box(m, Xf.Move(w * 0.3f, 0.06f, face + 0.001f), 0.018f, 0.01f, 0.004f, Hx("#D83A2A"));
            }
            else
            {
                // The espresso machine's colours: P colours 0 its steel, 1 its dark parts.
                Rgba steel = body, dark = trim;
                // The steel body on a drip tray, a gauge and switches on its face.
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0f, h * 0.5f, -d * 0.1f), w, h, d * 0.8f, steel);
                Prim.Box(m, Xf.Move(0f, 0.015f, face - d * 0.1f), w * 0.9f, 0.03f, d * 0.22f, dark);
                for (int i = 0; i < 5; i++) Prim.Box(m, Xf.Move(0f, 0.031f, face - d * 0.18f + i * 0.012f), w * 0.86f, 0.002f, 0.004f, steel);
                m.Surface = ItemSurface.Plain;
                Prim.Cylinder(m, Xf.Move(-w * 0.25f, h * 0.8f, d * 0.3f) * Xf.RotX(90f), 0.03f, 0.006f, 18, Hx("#F2F0E8"));
                Prim.Box(m, Xf.Move(-w * 0.25f, h * 0.8f + 0.012f, d * 0.3f + 0.007f), 0.002f, 0.022f, 0.002f, Hx("#C82A2A"));
                Prim.Box(m, Xf.Move(w * 0.2f, h * 0.82f, d * 0.3f + 0.002f), 0.05f, 0.02f, 0.004f, dark);
                // The group head and its black-handled portafilter, the steam wand on the right.
                m.Surface = ItemSurface.Metal;
                Prim.Cylinder(m, Xf.Move(0f, h * 0.5f, d * 0.3f) * Xf.RotX(90f), 0.04f, 0.04f, 16, steel);
                Prim.Cylinder(m, Xf.Move(0f, h * 0.42f, d * 0.4f), 0.032f, 0.03f, 16, steel.Darker(0.1f));
                Prim.Rod(m, Xf.Identity, new P3(0f, h * 0.45f, d * 0.4f), new P3(0f, h * 0.43f, face + 0.06f), 0.006f, 6, steel);
                m.Surface = ItemSurface.Plain;
                Prim.Rod(m, Xf.Identity, new P3(0f, h * 0.43f, face + 0.03f), new P3(0f, h * 0.41f, face + 0.11f), 0.012f, 10, dark);
                m.Surface = ItemSurface.Metal;
                Prim.Rod(m, Xf.Identity, new P3(w * 0.38f, h * 0.6f, d * 0.3f), new P3(w * 0.4f, h * 0.25f, face - 0.01f), 0.004f, 6, steel);
                // Two cups warming on top.
                m.Surface = ItemSurface.Plain;
                foreach (float s in Sides) Prim.Cone(m, Xf.Move(s * w * 0.22f, h, -d * 0.1f), 0.022f, 0.03f, 0.05f, 14, Hx("#F2F0E8"));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A hot-dog roller: a steel base with a red front panel and dials, chrome rollers across its top and sausages turning on them.</summary>
        private static void HotDogRoller(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.5f), d = a.P("d", 0.35f), h = a.P("h", 0.22f);
            Rgba steel = a.C(0, "#B8BCC0"), red = a.C(1, "#C83A2A");
            float face = d * 0.5f, deck = h * 0.62f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, deck * 0.5f, 0f), w, deck, d, steel);
            Prim.Box(m, Xf.Move(0f, deck * 0.5f, face + 0.003f), w - 0.03f, deck - 0.03f, 0.006f, red);
            foreach (float s in Sides)
            {
                Prim.Cylinder(m, Xf.Move(s * w * 0.3f, deck * 0.45f, face + 0.006f) * Xf.RotX(90f), 0.016f, 0.014f, 12, Hx("#2A2A2C"));
                // The end housings the rollers turn in.
                Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.02f), deck + 0.03f, 0f), 0.04f, 0.06f, d, steel.Darker(0.1f));
            }
            int rollers = 8;
            for (int i = 0; i < rollers; i++)
            {
                float z = -face + 0.04f + i * (d - 0.08f) / (rollers - 1);
                Prim.Rod(m, Xf.Identity, new P3(-w * 0.5f + 0.04f, deck + 0.02f, z), new P3(w * 0.5f - 0.04f, deck + 0.02f, z), 0.011f, 10, steel.Lighter(0.3f));
            }
            m.Surface = ItemSurface.Matte;
            for (int i = 0; i < 4; i++)
            {
                float z = -face + 0.06f + i * 0.07f;
                Prim.Rod(m, Xf.Identity, new P3(-w * 0.32f + (i % 2) * 0.05f, deck + 0.042f, z), new P3(w * 0.12f + (i % 2) * 0.05f, deck + 0.042f, z), 0.012f, 10, Hx("#9A4A2E"));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A popcorn machine: a red base cabinet, a glass case framed by red posts with a heap of popcorn on its floor and the
        /// kettle hung from its roof, and a yellow sign panel across the top.
        /// </summary>
        private static void PopcornMachine(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.5f), d = a.P("d", 0.4f), h = a.P("h", 0.75f);
            Rgba red = a.C(0, "#C82A2A"), yellow = a.C(1, "#E8C040");
            float face = d * 0.5f, base0 = h * 0.12f, roof = h - 0.1f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, base0 * 0.5f, 0f), w, base0, d, red);
            Prim.Box(m, Xf.Move(0f, (roof + h) * 0.5f, 0f), w, h - roof, d, red);
            Prim.Box(m, Xf.Move(0f, (roof + h) * 0.5f, face + 0.003f), w - 0.04f, (h - roof) - 0.03f, 0.006f, yellow);
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.015f), (base0 + roof) * 0.5f, sz * (face - 0.015f)), 0.03f, roof - base0, 0.03f, red.Darker(0.1f));
            // Glass on every side, popcorn heaped on the floor of the case, the kettle hanging from the roof.
            m.Surface = ItemSurface.Glass;
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(0f, (base0 + roof) * 0.5f, s * (face - 0.01f)), w - 0.06f, roof - base0, 0.004f, Hx("#D8E8EE"));
                Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.01f), (base0 + roof) * 0.5f, 0f), 0.004f, roof - base0, d - 0.06f, Hx("#D8E8EE"));
            }
            m.Surface = ItemSurface.Matte;
            for (int i = 0; i < 9; i++)
            {
                float t = i * 2.399f, rr = (w * 0.3f) * (float)Math.Sqrt((i + 0.5f) / 9f);
                Prim.Ellipsoid(m, Xf.Move((float)Math.Cos(t) * rr, base0 + 0.03f, (float)Math.Sin(t) * rr * 0.7f), 0.07f, 0.05f - i * 0.003f, 0.06f, Hx("#F4E8C4"), 8);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0f, roof, 0f), new P3(0f, roof - 0.08f, 0f), 0.006f, 6, Hx("#8A8E92"));
            Prim.Lathe(m, Xf.Move(0f, roof - 0.2f, 0f), new[] { 0.05f, 0.08f, 0.085f }, new[] { 0f, 0.06f, 0.12f }, 18, Hx("#C8CCD0"), null, true, true);
            m.Surface = ItemSurface.Plain;
        }
    }
}
