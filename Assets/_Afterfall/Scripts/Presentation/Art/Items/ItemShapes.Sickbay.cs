using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Beds, a sickbay's equipment and shop fixtures set down at a settlement (<c>FurnitureRules.Bed</c>,
    /// <c>Infirmary</c>, storage and fixtures): a mattress, a folding cot, a hospital gurney, a microscope, a drip stand, a
    /// medical scale, a cash register, a turnstile and a satellite dish. Real sizes in metres (P w, d, h), standing on
    /// y = 0, centred, the front (a bed's foot) towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterSickbay()
        {
            const string g = "furniture";
            Add(g, "mattress", ItemPose.Upright, Mattress);
            Add(g, "folding_cot", ItemPose.Upright, FoldingCot);
            Add(g, "gurney", ItemPose.Upright, Gurney);
            Add(g, "microscope", ItemPose.Upright, Microscope);
            Add(g, "drip_stand", ItemPose.Upright, DripStand);
            Add(g, "medical_scale", ItemPose.Upright, MedicalScale);
            Add(g, "cash_register", ItemPose.Upright, CashRegister);
            Add(g, "turnstile", ItemPose.Upright, Turnstile);
            Add(g, "satellite_dish", ItemPose.Upright, SatelliteDish);
        }

        /// <summary>A mattress laid on the floor along its length: striped ticking, piped edges and tufted buttons on top.</summary>
        private static void Mattress(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 1.9f), h = a.P("h", 0.2f);
            Rgba ticking = a.C(0, "#E8E4DA"), stripe = a.C(1, "#6A88B0");
            m.Surface = ItemSurface.Fabric;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.35f, ticking);
            for (int i = 0; i < 9; i++)
                Prim.Box(m, Xf.Move(-w * 0.4f + i * w * 0.1f, h - 0.002f, 0f), 0.012f, 0.006f, d - 0.1f, stripe);
            foreach (float y in new[] { h * 0.12f, h * 0.88f })
            {
                foreach (float s in Sides)
                {
                    Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.004f), y, 0f), 0.01f, 0.012f, d - 0.08f, stripe.Darker(0.25f));
                    Prim.Box(m, Xf.Move(0f, y, s * (d * 0.5f - 0.004f)), w - 0.08f, 0.012f, 0.01f, stripe.Darker(0.25f));
                }
            }
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 6; k++)
                    Prim.Cylinder(m, Xf.Move(-w * 0.3f + i * w * 0.3f, h - 0.004f, -d * 0.4f + k * d * 0.16f), 0.012f, 0.008f, 8, stripe.Darker(0.35f));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A folding camp cot: a taut canvas bed between two aluminium side rails, on three pairs of crossed legs, the end bars
        /// tucked under the canvas.
        /// </summary>
        private static void FoldingCot(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.7f), d = a.P("d", 1.9f), h = a.P("h", 0.45f);
            Rgba canvas = a.C(0, "#5E6A40"), frame = a.C(1, "#B8BCC0");
            float rail = h - 0.03f, x = w * 0.5f - 0.03f;
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides)
                Prim.Rod(m, Xf.Identity, new P3(s * x, rail, -d * 0.5f + 0.02f), new P3(s * x, rail, d * 0.5f - 0.02f), 0.014f, 8, frame);
            foreach (float z in new[] { -d * 0.42f, 0f, d * 0.42f })
            {
                // Each pair of legs crosses under the bed: a leg from each rail to the floor under the other.
                foreach (float s in Sides)
                    Prim.Rod(m, Xf.Identity, new P3(s * x, rail - 0.01f, z), new P3(-s * x, 0.01f, z), 0.011f, 8, frame);
                Prim.Rod(m, Xf.Identity, new P3(-x, 0.01f, z), new P3(x, 0.01f, z), 0.009f, 8, frame.Darker(0.15f));
                m.Surface = ItemSurface.Rubber;
                foreach (float s in Sides) Prim.Sphere(m, Xf.Move(s * x, 0.012f, z), 0.016f, Hx("#1A1A1C"), 8);
                m.Surface = ItemSurface.Metal;
            }
            foreach (float s in Sides)
                Prim.Rod(m, Xf.Identity, new P3(-x, rail - 0.03f, s * (d * 0.5f - 0.06f)), new P3(x, rail - 0.03f, s * (d * 0.5f - 0.06f)), 0.012f, 8, frame);
            // The canvas, wrapped round the rails, a seam at each end.
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, Xf.Move(0f, rail + 0.004f, 0f), w - 0.02f, 0.01f, d - 0.06f, canvas);
            foreach (float s in Sides)
            {
                Prim.Rod(m, Xf.Identity, new P3(s * x, rail, -d * 0.5f + 0.03f), new P3(s * x, rail, d * 0.5f - 0.03f), 0.02f, 8, canvas.Darker(0.1f), false);
                Prim.Box(m, Xf.Move(0f, rail + 0.01f, s * (d * 0.5f - 0.1f)), w - 0.06f, 0.004f, 0.02f, canvas.Darker(0.2f));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A hospital gurney: a padded top on a steel frame raised by a central column, four castors under a base frame,
        /// the head end's back rest propped up, side rails along its length and a push bar at the foot.
        /// </summary>
        private static void Gurney(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.7f), d = a.P("d", 2.0f), h = a.P("h", 0.9f);
            Rgba frame = a.C(0, "#C8CCD0"), pad = a.C(1, "#3E6A9A");
            float top = h * 0.72f, padH = 0.08f, head = -d * 0.5f;
            m.Surface = ItemSurface.Metal;
            // The base frame and its castors, the lifting column, the frame under the top.
            Prim.Box(m, Xf.Move(0f, 0.12f, 0f), w * 0.5f, 0.05f, d * 0.8f, frame.Darker(0.1f));
            foreach (float s in Sides) Prim.Box(m, Xf.Move(0f, 0.12f, s * d * 0.38f), w - 0.06f, 0.05f, 0.06f, frame.Darker(0.1f));
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                {
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.05f), 0.08f, sz * d * 0.38f), 0.02f, 0.06f, 0.02f, frame);
                    m.Surface = ItemSurface.Rubber;
                    Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.065f), 0.05f, sz * d * 0.38f) * Xf.RotZ(-90f), 0.05f, 0.03f, 12, Hx("#2A2A2C"));
                    m.Surface = ItemSurface.Metal;
                }
            Prim.Box(m, Xf.Move(0f, (0.14f + top) * 0.5f, 0f), 0.16f, top - 0.14f, 0.24f, frame.Darker(0.25f));
            Prim.Box(m, Xf.Move(0f, top - 0.03f, 0f), w - 0.04f, 0.04f, d - 0.1f, frame);
            // The pad, its head section raised as a back rest.
            m.Surface = ItemSurface.Leather;
            float rest = d * 0.3f;
            Prim.RoundBox(m, Xf.Move(0f, top + padH * 0.5f, rest * 0.5f), w - 0.06f, padH, d - rest - 0.08f, 0.4f, pad);
            // Hinged where it meets the flat pad, it rises towards the head end.
            Prim.RoundBox(m, Xf.Move(0f, top + 0.02f, head + rest + 0.04f) * Xf.RotX(35f) * Xf.Move(0f, padH * 0.5f, -rest * 0.5f), w - 0.06f, padH, rest, 0.4f, pad);
            // Side rails folded up, the push bar at the foot.
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides)
            {
                float x = s * (w * 0.5f - 0.01f);
                Prim.Rod(m, Xf.Identity, new P3(x, top + 0.22f, -d * 0.1f), new P3(x, top + 0.22f, d * 0.35f), 0.012f, 8, frame);
                foreach (float z in new[] { -d * 0.1f, d * 0.12f, d * 0.35f })
                    Prim.Rod(m, Xf.Identity, new P3(x, top, z), new P3(x, top + 0.22f, z), 0.01f, 8, frame);
            }
            foreach (float s in Sides)
                Prim.Rod(m, Xf.Identity, new P3(s * (w * 0.5f - 0.06f), top, d * 0.5f - 0.04f), new P3(s * (w * 0.5f - 0.06f), h - 0.02f, d * 0.5f - 0.01f), 0.013f, 8, frame);
            Prim.Rod(m, Xf.Identity, new P3(-(w * 0.5f - 0.06f), h - 0.02f, d * 0.5f - 0.01f), new P3(w * 0.5f - 0.06f, h - 0.02f, d * 0.5f - 0.01f), 0.016f, 8, frame);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A microscope: a heavy foot, a curved arm, a stage with two slide clips, a turret of three objectives under the
        /// body tube leaning back with its eyepiece, and focus knobs on both sides.
        /// </summary>
        private static void Microscope(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.2f), d = a.P("d", 0.3f), h = a.P("h", 0.4f);
            Rgba body = a.C(0, "#ECEAE2"), dark = a.C(1, "#2A2A2C");
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(0f, 0.025f, 0f), w, 0.05f, d, 0.3f, body);
            // The arm rising at the back and curving over the stage.
            var arm = new[] { new P3(0f, 0.04f, -d * 0.32f), new P3(0f, h * 0.45f, -d * 0.34f), new P3(0f, h * 0.7f, -d * 0.26f), new P3(0f, h * 0.8f, -d * 0.12f) };
            Prim.Tube(m, Xf.Identity, arm, new[] { 0.032f, 0.03f, 0.028f, 0.026f }, 10, body);
            // The stage with its clips and the light under it.
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, h * 0.36f, 0f), w * 0.8f, 0.012f, d * 0.45f, dark);
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * w * 0.2f, h * 0.37f, d * 0.05f), 0.01f, 0.004f, 0.05f, Hx("#C8CCD0"));
            Prim.Box(m, Xf.Move(0f, h * 0.36f - 0.02f, -d * 0.18f), 0.03f, 0.03f, d * 0.2f, dark);
            m.Surface = ItemSurface.Glass;
            Prim.Cylinder(m, Xf.Move(0f, 0.05f, 0f), 0.018f, 0.012f, 12, Hx("#F2E8B0"));
            // The turret and objectives, the body tube and the eyepiece, the focus knobs.
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, h * 0.55f, -0.01f), 0.03f, 0.025f, 16, dark);
            for (int i = 0; i < 3; i++)
            {
                float ang = (i - 1) * 0.6f;
                Prim.Rod(m, Xf.Identity, new P3(MathF.Sin(ang) * 0.02f, h * 0.55f, -0.01f + MathF.Cos(ang) * 0.01f),
                    new P3(MathF.Sin(ang) * 0.028f, h * 0.46f, -0.01f + MathF.Cos(ang) * 0.012f), 0.008f - i * 0.001f, 10, Hx("#C8CCD0"));
            }
            m.Surface = ItemSurface.Painted;
            Prim.Rod(m, Xf.Identity, new P3(0f, h * 0.58f, -0.01f), new P3(0f, h * 0.86f, -d * 0.1f), 0.022f, 12, body);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0f, h * 0.86f, -d * 0.1f), new P3(0f, h - 0.005f, -d * 0.14f), 0.014f, 10, dark);
            foreach (float s in Sides)
                Prim.Cylinder(m, Xf.Move(s * 0.03f, h * 0.42f, -d * 0.33f) * Xf.RotZ(-90f * s), 0.022f, 0.025f, 14, dark);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A drip stand on five castors: a star base, a chrome pole with a height clamp, a crossbar of four hooks at the top
        /// and a clear bag hanging from one, its line running down.
        /// </summary>
        private static void DripStand(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.55f), d = a.P("d", 0.55f), h = a.P("h", 1.9f);
            Rgba chrome = a.C(0, "#D8DCE0"), bag = a.C(1, "#E8F0F2");
            float reach = Math.Min(w, d) * 0.45f;
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 5; i++)
            {
                float ang = i * MathF.PI * 2f / 5f + MathF.PI * 0.5f, cx = MathF.Cos(ang) * reach, cz = MathF.Sin(ang) * reach;
                Prim.Rod(m, Xf.Identity, new P3(0f, 0.08f, 0f), new P3(cx, 0.06f, cz), 0.012f, 8, chrome.Darker(0.1f));
                m.Surface = ItemSurface.Rubber;
                Prim.Cylinder(m, Xf.Move(cx - 0.015f, 0.025f, cz) * Xf.RotZ(-90f), 0.025f, 0.03f, 10, Hx("#2A2A2C"));
                m.Surface = ItemSurface.Metal;
            }
            Prim.Cylinder(m, Xf.Move(0f, 0.06f, 0f), 0.014f, h * 0.55f, 10, chrome);
            Prim.Cylinder(m, Xf.Move(0f, h * 0.55f + 0.02f, 0f), 0.02f, 0.04f, 10, chrome.Darker(0.25f));
            Prim.Cylinder(m, Xf.Move(0f, h * 0.55f, 0f), 0.01f, h * 0.45f - 0.03f, 10, chrome);
            // The hooks: a crossbar each way, curled up at the ends.
            foreach (float rot in new[] { 0f, 90f })
            {
                Xf bar = Xf.Move(0f, h - 0.03f, 0f) * Xf.RotY(rot);
                Prim.Rod(m, bar, new P3(-0.12f, 0f, 0f), new P3(0.12f, 0f, 0f), 0.006f, 8, chrome);
                foreach (float s in Sides) Prim.Rod(m, bar, new P3(s * 0.12f, 0f, 0f), new P3(s * 0.13f, 0.03f, 0f), 0.005f, 6, chrome);
            }
            // The bag and its line.
            m.Surface = ItemSurface.Glass;
            Prim.Ellipsoid(m, Xf.Move(0.12f, h - 0.16f, 0f), 0.05f, 0.1f, 0.018f, bag, 12);
            m.Surface = ItemSurface.Plain;
            Prim.Rod(m, Xf.Identity, new P3(0.12f, h - 0.03f, 0f), new P3(0.12f, h - 0.07f, 0f), 0.003f, 6, bag.Darker(0.2f));
            Prim.Cylinder(m, Xf.Move(0.12f, h - 0.3f, 0f), 0.008f, 0.04f, 8, bag);
            Prim.Tube(m, Xf.Identity, new[] { new P3(0.12f, h - 0.3f, 0f), new P3(0.13f, h * 0.6f, 0.02f), new P3(0.1f, h * 0.45f, 0.03f) },
                new[] { 0.003f, 0.003f, 0.003f }, 6, bag.Darker(0.1f));
        }

        /// <summary>
        /// A doctor's beam scale: a platform with a rubber mat, a column rising at the back to a beam with two sliding weights,
        /// and a height rod with its head piece above.
        /// </summary>
        private static void MedicalScale(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.4f), d = a.P("d", 0.5f), h = a.P("h", 1.5f);
            Rgba enamel = a.C(0, "#ECEAE4"), metal = a.C(1, "#B8BCC0");
            float back = -d * 0.5f + 0.06f, beam = h * 0.82f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, 0.04f, 0.02f), w, 0.08f, d - 0.04f, enamel);
            m.Surface = ItemSurface.Rubber;
            Prim.Box(m, Xf.Move(0f, 0.082f, 0.05f), w - 0.06f, 0.004f, d - 0.16f, Hx("#2A2A2C"));
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, beam * 0.5f, back), 0.07f, beam, 0.06f, enamel);
            // The beam: a bar across with its weights, a pointer at its end.
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, beam + 0.02f, back + 0.02f), w * 0.9f, 0.04f, 0.04f, enamel.Darker(0.05f));
            Prim.Box(m, Xf.Move(0f, beam + 0.065f, back + 0.02f), w * 0.86f, 0.012f, 0.015f, metal);
            Prim.Box(m, Xf.Move(-w * 0.1f, beam + 0.02f, back + 0.045f), 0.03f, 0.05f, 0.02f, metal.Darker(0.2f));
            Prim.Box(m, Xf.Move(w * 0.15f, beam + 0.065f, back + 0.03f), 0.02f, 0.03f, 0.02f, metal.Darker(0.2f));
            Prim.Box(m, Xf.Move(w * 0.47f, beam + 0.04f, back + 0.02f), 0.04f, 0.07f, 0.03f, enamel.Darker(0.1f));
            // The height rod rising from the column, its head piece folded out.
            Prim.Box(m, Xf.Move(0f, (beam + h) * 0.5f, back + 0.04f), 0.015f, h - beam, 0.015f, metal);
            Prim.Box(m, Xf.Move(0f, h - 0.04f, back + 0.13f), 0.03f, 0.008f, 0.18f, metal);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A cash register: a body with a keyboard of keys sloping towards the cashier, a display on a stalk at the back, a
        /// cash drawer below with its lock and a roll of receipt paper at the side.
        /// </summary>
        private static void CashRegister(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.4f), d = a.P("d", 0.45f), h = a.P("h", 0.3f);
            Rgba body = a.C(0, "#2A2A2E"), keys = a.C(1, "#E8E2D0");
            float drawer = h * 0.32f, f = d * 0.5f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, drawer * 0.5f, 0f), w, drawer, d, body.Darker(0.1f));
            Prim.Box(m, Xf.Move(0f, drawer + 0.002f, f - 0.002f), w - 0.03f, 0.006f, 0.004f, body.Lighter(0.2f));
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(w * 0.3f, drawer * 0.5f, f) * Xf.RotX(90f), 0.01f, 0.006f, 10, Hx("#C8CCD0"));
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, drawer + (h * 0.55f - drawer) * 0.5f, -d * 0.1f), w, h * 0.55f - drawer, d * 0.8f, body);
            // The keyboard: a sloped deck of keys, cream and coloured.
            Xf deck = Xf.Move(0f, drawer + 0.04f, f - d * 0.18f) * Xf.RotX(18f);
            Prim.Box(m, deck, w - 0.02f, 0.05f, d * 0.36f, body);
            m.Surface = ItemSurface.Plain;
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 6; c++)
                    Prim.Box(m, deck * Xf.Move(-w * 0.36f + c * w * 0.145f, 0.028f, -d * 0.13f + r * d * 0.085f), 0.04f, 0.012f, 0.03f,
                        c == 5 ? (r < 2 ? Hx("#C83A2A") : Hx("#3A8A4A")) : keys);
            // The display on its stalk, and the paper roll.
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, h * 0.55f + (h * 0.3f) * 0.5f, -d * 0.35f), 0.04f, h * 0.3f, 0.04f, body);
            Prim.Box(m, Xf.Move(0f, h - 0.04f, -d * 0.35f), w * 0.5f, 0.07f, 0.05f, body);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, h - 0.04f, -d * 0.35f + 0.027f), w * 0.42f, 0.035f, 0.003f, Hx("#5AE85A"));
            Prim.Cylinder(m, Xf.Move(w * 0.5f - 0.005f, h * 0.55f + 0.04f, -d * 0.2f) * Xf.RotZ(-90f), 0.035f, 0.05f, 14, Hx("#F2F0EA"));
        }

        /// <summary>
        /// A tripod turnstile: a waist-high steel cabinet with a rounded top, a reader panel on the top, and on its side a rotor
        /// whose axis leans 45 degrees down into the way, holding three arms on a cone around it: the top one level across the
        /// way, the other two pointing down, one forward and one back.
        /// </summary>
        private static void Turnstile(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.7f), h = a.P("h", 1.0f);
            Rgba steel = a.C(0, "#B8BCC0"), dark = a.C(1, "#2A2A2C");
            float cw = 0.28f, cx = -w * 0.5f + cw * 0.5f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(cx, (h - 0.06f) * 0.5f, 0f), cw, h - 0.06f, d, steel);
            Prim.Cylinder(m, Xf.Move(cx, h - 0.06f, -d * 0.5f) * Xf.RotX(90f), cw * 0.5f, d, 16, steel.Lighter(0.05f));
            Prim.Box(m, Xf.Move(cx, 0.02f, 0f), cw + 0.04f, 0.04f, d + 0.04f, dark);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(cx, h - 0.04f, d * 0.25f) * Xf.RotX(-10f), cw * 0.6f, 0.01f, 0.12f, dark);
            Prim.Box(m, Xf.Move(cx, h - 0.032f, d * 0.25f) * Xf.RotX(-10f), 0.03f, 0.006f, 0.03f, Hx("#3AC85A"));
            // The rotor: its axis k leans 45 degrees down into the way (+x). Each arm is the level arm (+x) turned about k by
            // a third of a turn, so the three lie on a cone: (1 + cos)/2 across, -(1 - cos)/2 down, sin/sqrt2 along the way.
            m.Surface = ItemSurface.Metal;
            const float c45 = 0.70710678f;
            float hy = h * 0.8f, len = w - cw - 0.07f;
            var k = new P3(c45, -c45, 0f);
            var root = new P3(cx + cw * 0.5f + k.X * 0.07f, hy + k.Y * 0.07f, 0f);
            Prim.Cylinder(m, Xf.Move(cx + cw * 0.5f - 0.01f, hy, 0f) * Xf.RotZ(-135f), 0.065f, 0.09f, 16, dark);
            for (int i = 0; i < 3; i++)
            {
                float turn = i * 120f * (float)Math.PI / 180f, cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                var dir = new P3((1f + cos) * 0.5f, -(1f - cos) * 0.5f, sin * c45);
                Prim.Rod(m, Xf.Identity, root, new P3(root.X + dir.X * len, root.Y + dir.Y * len, root.Z + dir.Z * len), 0.018f, 10, steel.Lighter(0.15f));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A satellite dish on a ground mount: a weighted base plate, a post, the dish tilted up and forward on its bracket,
        /// and the feed arm holding the receiver at the dish's focus.
        /// </summary>
        private static void SatelliteDish(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.85f), d = a.P("d", 0.75f), h = a.P("h", 1.05f);
            Rgba dish = a.C(0, "#E4E4E0"), mount = a.C(1, "#3A3A3E");
            float r = Math.Min(w * 0.47f, h * 0.38f), depth = r * 0.2f, focus = r * r / (4f * depth), cy = h * 0.58f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.015f, -d * 0.18f), w * 0.6f, 0.03f, d * 0.5f, mount);
            Prim.Cylinder(m, Xf.Move(0f, 0.03f, -d * 0.2f), 0.03f, cy - 0.05f, 12, mount);
            // The dish faces up and forward; a parabola of revolution, its back and its face.
            Xf at = Xf.Move(0f, cy, -d * 0.12f) * Xf.RotX(55f);
            Prim.Box(m, Xf.Move(0f, cy - 0.04f, -d * 0.18f), 0.08f, 0.08f, 0.1f, mount);
            const int rings = 8;
            var rr = new float[rings * 2];
            var yy = new float[rings * 2];
            for (int i = 0; i < rings; i++)
            {
                float t = (i + 1f) / rings, rad = r * t;
                rr[i] = rad;
                yy[i] = rad * rad / (4f * focus);
                rr[rings * 2 - 1 - i] = rad * 0.995f;
                yy[rings * 2 - 1 - i] = rad * rad / (4f * focus) + 0.008f;
            }
            m.Surface = ItemSurface.Painted;
            Prim.Lathe(m, at, rr, yy, 32, dish, null, true, true);
            // The feed arm from the lower rim to the receiver at the focus.
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, at, new P3(0f, depth, r * 0.95f), new P3(0f, focus - 0.03f, 0f), 0.012f, 8, mount);
            Prim.Cylinder(m, at * Xf.Move(0f, focus - 0.06f, 0f), 0.03f, 0.08f, 12, mount.Lighter(0.1f));
            m.Surface = ItemSurface.Plain;
        }
    }
}
