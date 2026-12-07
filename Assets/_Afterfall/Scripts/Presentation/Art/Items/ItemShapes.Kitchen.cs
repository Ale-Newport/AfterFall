using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Kitchen tools: a saucepan, a pizza cutter, a strainer, a corkscrew, a basting brush, a bottle opener, a muffin
    /// tray and a frying pan set down with a meal in it. Colour 0 is the main material, 1 the handle or secondary part, 2
    /// any food inside. Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterKitchen()
        {
            const string g = "kitchen";
            Add(g, "saucepan", ItemPose.Upright, KitchenSaucepan);
            Add(g, "pizza_cutter", ItemPose.Handled, KitchenPizzaCutter, -45f);
            Add(g, "strainer", ItemPose.Handled, KitchenStrainer);
            Add(g, "corkscrew", ItemPose.Flat, MatGrounded(KitchenCorkscrew));
            Add(g, "basting_brush", ItemPose.Handled, KitchenBastingBrush, -45f);
            Add(g, "bottle_opener", ItemPose.Flat, MatGrounded(KitchenBottleOpener));
            Add(g, "muffin_tray", ItemPose.Flat, MatGrounded(KitchenMuffinTray));
            Add(g, "pan_meal", ItemPose.Upright, KitchenPanMeal);
        }

        /// <summary>A frying pan set down with a meal in it, its handle along +X. P r, l (handle). Colours: pan, handle, food.</summary>
        private static void KitchenPanMeal(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.12f), l = a.P("l", 0.2f);
            Rgba pan = a.C(0, "#3A3A3C"), handle = a.C(1, "#1E1E1E"), food = a.C(2, "#E8C04A");
            const float h = 0.04f;
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.85f, r * 0.9f, r, r * 0.97f, r * 0.85f, 0.0005f }, new[] { 0f, 0.002f, h, h, 0.006f, 0.005f }, 26, pan,
                null, true, false);
            // The meal: a low layer, a little higher in the middle.
            m.Surface = ItemSurface.Matte;
            Prim.Ellipsoid(m, Xf.Move(0f, 0.012f, 0f), r * 0.8f, 0.009f, r * 0.8f, food, 18);
            Handle(m, r * 0.97f, r * 0.97f + l, 0.014f, handle, ItemSurface.Plain, h * 0.8f);
        }

        /// <summary>
        /// A saucepan: a straight-sided steel pan with a long handle along +X. P r, h, l (handle), fill (0..1 of food inside).
        /// Colours: body, handle, food.
        /// </summary>
        private static void KitchenSaucepan(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.08f), h = a.P("h", 0.085f), l = a.P("l", 0.17f), fill = a.P("fill", 0f);
            Rgba body = a.C(0, "#B8BCC2"), handle = a.C(1, "#1E1E1E"), food = a.C(2, "#C8A06A");
            m.Surface = ItemSurface.Metal;
            // Outer wall up to the rolled rim, then the inner wall back down to a closed floor.
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.94f, r, r, r * 1.04f, r * 0.97f, r * 0.95f, 0.0005f },
                new[] { 0f, h * 0.06f, h * 0.95f, h, h, h * 0.1f, h * 0.08f }, 24, body, null, true, false);
            if (fill > 0f)
            {
                m.Surface = ItemSurface.Matte;
                Prim.Disc(m, Xf.Identity, r * 0.95f, h * Math.Min(0.9f, Math.Max(0.15f, fill)), 24, P3.Up, food);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(r * 1.08f, h * 0.8f, 0f), r * 0.2f, h * 0.14f, r * 0.32f, body);
            Handle(m, r * 1.12f, r * 1.12f + l, 0.011f, handle, ItemSurface.Plain, h * 0.82f);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(r * 1.12f + l + 0.004f, h * 0.82f, 0f) * Xf.RotX(90f), 0.009f, 0.0025f, 12, 4, body);
        }

        /// <summary>A pizza cutter: a grip along +X and a steel wheel on a fork at its end. P l. Colours: wheel, grip.</summary>
        private static void KitchenPizzaCutter(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.2f, 0.12f, 0.3f);
            Rgba steel = a.C(0, "#C9CDD2"), grip = a.C(1, "#C0392B");
            Handle(m, -0.03f, l * 0.6f, 0.012f, grip, ItemSurface.Plain);
            m.Surface = ItemSurface.Metal;
            float wheel = l * 0.2f;
            foreach (float s in new[] { -1f, 1f })
                Prim.Box(m, Xf.Move(l * 0.68f, -0.004f, s * 0.006f) * Xf.RotZ(-12f), l * 0.2f, 0.007f, 0.002f, steel);
            // The wheel stands in the XY plane, its edge towards −Y like a blade.
            Prim.Cylinder(m, Xf.Move(l * 0.78f, -0.012f, -0.0015f) * Xf.RotX(90f), wheel, 0.003f, 28, steel);
            Prim.Cylinder(m, Xf.Move(l * 0.78f, -0.012f, -0.005f) * Xf.RotX(90f), wheel * 0.18f, 0.01f, 10, Mix(steel, new Rgba(0.1f, 0.1f, 0.1f), 0.3f));
        }

        /// <summary>A kitchen strainer: a wire-mesh bowl hung from a long handle along +X, a hook on the far rim. P r. Colours: mesh, handle.</summary>
        private static void KitchenStrainer(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.085f);
            Rgba mesh = a.C(0, "#C9CDD2"), handle = a.C(1, "#2B2B2B");
            Rgba dark = Mix(mesh, new Rgba(0.15f, 0.15f, 0.15f), 0.45f);
            Handle(m, -0.04f, 0.16f, 0.01f, handle, ItemSurface.Plain);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0.15f, 0f, 0f), new P3(0.18f, 0f, 0f), 0.004f, 6, mesh);
            float cx = 0.18f + r;
            // A shallow hemisphere of mesh: darker bands read as the weave.
            var rings = new Rgba[7];
            for (int i = 0; i < rings.Length; i++) rings[i] = i % 2 == 0 ? mesh : dark;
            Prim.Lathe(m, Xf.Move(cx, -r * 0.75f, 0f), new[] { 0.0005f, r * 0.45f, r * 0.72f, r * 0.88f, r * 0.97f, r, r * 0.98f },
                new[] { 0f, r * 0.05f, r * 0.2f, r * 0.38f, r * 0.58f, r * 0.75f, r * 0.76f }, 22, mesh, rings, false, false);
            Prim.Torus(m, Xf.Move(cx, 0.001f, 0f), r * 1.01f, 0.003f, 24, 4, mesh);
            Prim.Torus(m, Xf.Move(cx + r * 1.08f, 0.001f, 0f), 0.012f, 0.0025f, 10, 4, mesh, 220f);
        }

        /// <summary>A corkscrew lying flat: a wooden T-handle across Z and a steel worm running along +X. Colours: worm, handle.</summary>
        private static void KitchenCorkscrew(ItemMesh m, ShapeArgs a)
        {
            Rgba steel = a.C(0, "#C9CDD2"), wood = a.C(1, "#8A5A3A");
            const float y = 0.014f;
            m.Surface = ItemSurface.Wood;
            Prim.Blob(m, Xf.Move(0f, y, 0f) * Xf.RotX(90f), 0.014f, 0.055f, 0.014f, 0.85f, 1f, 12, wood);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0.008f, y, 0f), new P3(0.03f, y, 0f), 0.004f, 8, steel);
            // The worm: a helix of steel wire narrowing to a point.
            const int n = 40;
            var path = new P3[n];
            var rad = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float ang = t * 5f * 2f * (float)Math.PI;
                float coil = 0.006f * (1f - 0.35f * t);
                path[i] = new P3(0.03f + t * 0.06f, y + (float)Math.Cos(ang) * coil, (float)Math.Sin(ang) * coil);
                rad[i] = 0.0016f * (1f - 0.6f * t);
            }
            Prim.Tube(m, Xf.Identity, path, rad, 6, steel);
        }

        /// <summary>A basting brush: a grip along +X, a ferrule and a flat tuft of bristles. P l. Colours: bristles, handle.</summary>
        private static void KitchenBastingBrush(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.24f, 0.12f, 0.35f);
            Rgba bristle = a.C(0, "#E8D8B0"), handle = a.C(1, "#9C7048");
            Handle(m, -0.03f, l * 0.68f, 0.008f, handle, ItemSurface.Wood);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(l * 0.72f, 0f, 0f), l * 0.08f, 0.012f, 0.03f, new Rgba(0.72f, 0.74f, 0.76f));
            m.Surface = ItemSurface.Matte;
            Prim.Extrude(m, Xf.Move(l * 0.76f, 0f, 0f) * Xf.RotX(90f), new[] { 0f, -0.016f, l * 0.24f, -0.019f, l * 0.25f, 0.019f, 0f, 0.016f }, 0.008f, bristle,
                Mix(bristle, new Rgba(0.3f, 0.25f, 0.15f), 0.2f));
        }

        /// <summary>A flat steel bottle opener lying on its back: a grip with a hole and a lipped mouth. Colours: steel.</summary>
        private static void KitchenBottleOpener(ItemMesh m, ShapeArgs a)
        {
            Rgba steel = a.C(0, "#B8BCC2");
            const float t = 0.003f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0.0f, t * 0.5f, 0f), 0.075f, t, 0.02f, steel);
            Prim.Torus(m, Xf.Move(-0.042f, t * 0.5f, 0f), 0.008f, 0.0035f, 14, 4, steel);
            // The mouth: a ring open on one side that catches the cap.
            Prim.Torus(m, Xf.Move(0.05f, t * 0.5f, 0f), 0.016f, 0.004f, 18, 4, steel, 260f);
        }

        /// <summary>
        /// A muffin tray lying flat: a steel sheet with six round cups in two rows. P fill (0 = empty; above 0 the cups hold
        /// batter or dough). Colours: tray, cup, batter.
        /// </summary>
        private static void KitchenMuffinTray(ItemMesh m, ShapeArgs a)
        {
            Rgba tray = a.C(0, "#8A8F96"), cup = a.C(1, "#5E6166"), batter = a.C(2, "#EDE0C0");
            const float w = 0.27f, d = 0.18f, cr = 0.032f, ch = 0.03f;
            Rgba hollow = Mix(cup, new Rgba(0.05f, 0.05f, 0.05f), 0.55f);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, ch + 0.002f, 0f), w, 0.004f, d, tray);
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                {
                    float x = (i - 1) * w * 0.32f, z = (j - 0.5f) * d * 0.5f;
                    Prim.Lathe(m, Xf.Move(x, 0f, z), new[] { cr * 0.7f, cr, cr * 1.02f }, new[] { 0f, ch, ch + 0.002f }, 18, cup, null, true, false);
                    // Seen from above the sheet each cup is a rolled rim round a dark hollow, or a dome of what it holds.
                    Prim.Torus(m, Xf.Move(x, ch + 0.004f, z), cr, 0.0025f, 18, 4, tray);
                    if (a.P("fill", 0f) > 0f)
                    {
                        m.Surface = ItemSurface.Matte;
                        Prim.Ellipsoid(m, Xf.Move(x, ch + 0.002f, z), cr * 0.92f, ch * 0.4f, cr * 0.92f, batter, 12);
                        m.Surface = ItemSurface.Metal;
                    }
                    else
                        Prim.Disc(m, Xf.Move(x, 0f, z), cr * 0.96f, ch + 0.0045f, 18, P3.Up, hollow);
                }
        }
    }
}
