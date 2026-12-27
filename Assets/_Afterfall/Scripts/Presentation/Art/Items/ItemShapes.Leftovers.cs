using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// The last stand-ins: rolls of wallpaper, a fire extinguisher, a pocket watch, a toilet roll, calipers, a microphone,
    /// a hair iron, electric shears, steel wool, a button, a door latch, a paper clip, a piece of tyre, a sword's grip, a
    /// pack frame, baskets and a bow tie. Colour 0 is the main material, 1 the secondary, 2 the detail. Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterLeftovers()
        {
            const string g = "leftovers";
            Add(g, "wallpaper_roll", ItemPose.Flat, MatGrounded(WallpaperRoll));
            Add(g, "extinguisher", ItemPose.Upright, MatGrounded(Extinguisher));
            Add(g, "pocketwatch", ItemPose.Flat, MatGrounded(Pocketwatch));
            Add(g, "paper_roll", ItemPose.Upright, MatGrounded(PaperRoll));
            Add(g, "calipers", ItemPose.Flat, MatGrounded(Calipers));
            Add(g, "microphone", ItemPose.Flat, MatGrounded(Microphone));
            Add(g, "hair_iron", ItemPose.Flat, MatGrounded(HairIron));
            Add(g, "electric_shears", ItemPose.Flat, MatGrounded(ElectricShears));
            Add(g, "steel_wool", ItemPose.Flat, MatGrounded(SteelWool));
            Add(g, "button", ItemPose.Flat, MatGrounded(Button));
            Add(g, "latch", ItemPose.Flat, MatGrounded(Latch));
            Add(g, "paperclip", ItemPose.Flat, MatGrounded(Paperclip));
            Add(g, "tire_piece", ItemPose.Flat, MatGrounded(TirePiece));
            Add(g, "katana_handle", ItemPose.Flat, MatGrounded(SwordGrip));
            Add(g, "pack_frame", ItemPose.Flat, MatGrounded(PackFrame));
            Add(g, "basket", ItemPose.Upright, MatGrounded(Basket));
            Add(g, "bowtie", ItemPose.Flat, MatGrounded(Bowtie));
        }

        /// <summary>
        /// A roll of wallpaper lying on its side, the loose end curling out flat with its pattern: kind 0 flowers, 1 stripes,
        /// 2 chevrons, 3 diamonds. P l (0.53 m wide). Colours: ground, pattern, second pattern.
        /// </summary>
        private static void WallpaperRoll(ItemMesh m, ShapeArgs a)
        {
            float w = MatSize(a, "l", 0.53f, 0.3f, 0.8f);
            Rgba ground = a.C(0, "#E8DFC8"), ink = a.C(1, "#8E3B46"), ink2 = a.C(2, "#3E7B3A");
            int kind = (int)(a.P("kind", 0f) + 0.5f);
            const float R = 0.045f;
            Xf at = MatDiag;
            m.Surface = ItemSurface.Matte;
            // The roll along X, its paper end-rings showing the spiral.
            Prim.Cylinder(m, at * Xf.Move(-w * 0.5f, R, 0f) * Xf.RotZ(-90f), R, w, 28, ground, ground.Darker(0.12f));
            for (int k = 1; k <= 3; k++)
            {
                Prim.Torus(m, at * Xf.Move(-w * 0.5f - 0.0005f, R, 0f) * Xf.RotZ(90f), R * k / 4f, 0.0012f, 24, 3, ground.Darker(0.3f));
                Prim.Torus(m, at * Xf.Move(w * 0.5f + 0.0005f, R, 0f) * Xf.RotZ(90f), R * k / 4f, 0.0012f, 24, 3, ground.Darker(0.3f));
            }
            // The loose end: a sheet lying flat in front of the roll.
            float sheet = 0.16f;
            Prim.Box(m, at * Xf.Move(0f, 0.0015f, R + sheet * 0.5f), w, 0.002f, sheet, ground);
            m.Surface = ItemSurface.Painted;
            // The pattern on the visible part of the roll's face and on the sheet.
            float y = 0.0028f, z0 = R + 0.01f;
            switch (kind)
            {
                case 1:
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -w * 0.5f + w * (i + 0.5f) / 7f;
                        Prim.Box(m, at * Xf.Move(x, y, R + sheet * 0.5f), w / 18f, 0.0008f, sheet * 0.98f, i % 2 == 0 ? ink : ink2);
                        Prim.Box(m, at * Xf.Move(x, R * 2f + 0.0008f, 0f), w / 18f, 0.0012f, R * 0.9f, i % 2 == 0 ? ink : ink2);
                    }
                    break;
                case 2:
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 6; i++)
                        {
                            float x = -w * 0.5f + w * (i + 0.5f) / 6f, z = z0 + 0.02f + row * 0.05f;
                            Prim.Box(m, at * Xf.Move(x - 0.015f, y, z) * Xf.RotY(35f), 0.04f, 0.0008f, 0.008f, row % 2 == 0 ? ink : ink2);
                            Prim.Box(m, at * Xf.Move(x + 0.015f, y, z) * Xf.RotY(-35f), 0.04f, 0.0008f, 0.008f, row % 2 == 0 ? ink : ink2);
                        }
                    break;
                case 3:
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 6; i++)
                        {
                            float x = -w * 0.5f + w * (i + 0.5f + (row % 2) * 0.5f) / 6f;
                            if (x > w * 0.5f - 0.02f) continue;
                            Prim.Box(m, at * Xf.Move(x, y, z0 + 0.02f + row * 0.05f) * Xf.RotY(45f), 0.022f, 0.0008f, 0.022f, row % 2 == 0 ? ink : ink2);
                        }
                    break;
                default:
                    // Sprigs of small flowers: a dot of five petals and a leaf.
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 5; i++)
                        {
                            float x = -w * 0.5f + w * (i + 0.5f + (row % 2) * 0.5f) / 5f;
                            if (x > w * 0.5f - 0.03f) continue;
                            float z = z0 + 0.025f + row * 0.05f;
                            for (int p = 0; p < 5; p++)
                            {
                                float ang = p * MathF.PI * 2f / 5f;
                                Prim.Cylinder(m, at * Xf.Move(x + MathF.Cos(ang) * 0.007f, y, z + MathF.Sin(ang) * 0.007f), 0.005f, 0.0008f, 8, ink);
                            }
                            Prim.Box(m, at * Xf.Move(x + 0.012f, y, z + 0.01f) * Xf.RotY(30f), 0.014f, 0.0008f, 0.006f, ink2);
                        }
                    break;
            }
        }

        /// <summary>
        /// A fire extinguisher standing up: a red cylinder with a domed top, the valve and its squeeze handle, a gauge, a
        /// short black hose and a white label band. P h (0.45 m). Colours: shell, label, metal.
        /// </summary>
        private static void Extinguisher(ItemMesh m, ShapeArgs a)
        {
            float h = MatSize(a, "h", 0.45f, 0.25f, 0.8f);
            Rgba shell = a.C(0, "#B5281E"), label = a.C(1, "#E8E6E0"), metal = a.C(2, "#B8BCC2");
            float r = h * 0.17f, body = h * 0.78f;
            m.Surface = ItemSurface.Painted;
            new Profile().At(0.0001f, 0f, shell).At(r * 0.95f, 0f, shell).At(r, r * 0.08f, shell).At(r, body, shell)
                .At(r * 0.8f, body + r * 0.45f, shell).At(r * 0.35f, body + r * 0.62f, shell).At(0.0001f, body + r * 0.64f, shell)
                .Lathe(m, Xf.Identity, 28, false, false);
            m.Surface = ItemSurface.Matte;
            Prim.Cylinder(m, Xf.Move(0f, body * 0.38f, 0f), r * 1.006f, body * 0.3f, 28, label);
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, body * 0.53f, r * 1.008f), r * 0.9f, body * 0.025f, 0.001f, shell.Darker(0.25f));
            // Valve, squeeze handle and lever, the pressure gauge and the hose with its nozzle.
            float top = body + r * 0.62f;
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, top - 0.004f, 0f), r * 0.28f, h * 0.06f, 14, metal);
            Prim.Box(m, Xf.Move(r * 0.35f, top + h * 0.065f, 0f) * Xf.RotZ(-8f), r * 1.5f, h * 0.012f, r * 0.32f, metal);
            Prim.Box(m, Xf.Move(r * 0.3f, top + h * 0.03f, 0f) * Xf.RotZ(4f), r * 1.4f, h * 0.012f, r * 0.3f, metal.Darker(0.15f));
            Prim.Cylinder(m, Xf.Move(-r * 0.15f, top + h * 0.035f, r * 0.3f) * Xf.RotX(90f), r * 0.22f, r * 0.12f, 16, metal);
            m.Surface = ItemSurface.Glass;
            Prim.Disc(m, Xf.Move(-r * 0.15f, top + h * 0.035f, r * 0.42f) * Xf.RotX(90f), r * 0.17f, 0f, 16, P3.Up, label);
            m.Surface = ItemSurface.Rubber;
            Rgba black = new Rgba(0.1f, 0.1f, 0.1f, 1f);
            // The hose hangs down its side and points outwards at the end.
            Prim.Tube(m, Xf.Identity, new[] { new P3(-r * 0.3f, top + h * 0.02f, 0f), new P3(-r * 1.05f, top - h * 0.01f, 0f),
                new P3(-r * 1.32f, body * 0.72f, 0f), new P3(-r * 1.38f, body * 0.52f, 0f), new P3(-r * 1.65f, body * 0.42f, 0f), new P3(-r * 2f, body * 0.4f, 0f) }, new[] { r * 0.09f }, 8, black);
            Prim.Cone(m, Xf.Move(-r * 1.98f, body * 0.4f, 0f) * Xf.RotZ(90f), r * 0.1f, r * 0.17f, h * 0.1f, 10, black);
            m.Spout = new P3(-r * 1.98f - h * 0.1f, body * 0.4f, 0f);
        }

        /// <summary>A pocket watch lying face up: a round case, the crown and bow at twelve, a white dial with hands, its chain trailing off. Colours: case, dial, chain.</summary>
        private static void Pocketwatch(ItemMesh m, ShapeArgs a)
        {
            Rgba gold = a.C(0, "#C9A227"), dial = a.C(1, "#F1EDE2"), chain = a.C(2, "#B39021");
            const float R = 0.024f, t = 0.011f;
            m.Surface = ItemSurface.Metal;
            Prim.Blob(m, Xf.Move(0f, t * 0.5f, 0f), R, t * 0.5f, R, 0.5f, 1f, 24, gold);
            Prim.Torus(m, Xf.Move(0f, t * 0.98f, 0f), R * 0.93f, 0.0018f, 28, 6, gold.Lighter(0.15f));
            m.Surface = ItemSurface.Glass;
            Prim.Disc(m, Xf.Identity, R * 0.88f, t * 1.0f, 28, P3.Up, dial);
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * MathF.PI / 6f;
                Prim.Box(m, Xf.Move(MathF.Cos(ang) * R * 0.74f, t * 1.01f, MathF.Sin(ang) * R * 0.74f) * Xf.RotY(-ang * 180f / MathF.PI), i % 3 == 0 ? 0.004f : 0.0025f, 0.0004f, 0.0009f, new Rgba(0.1f, 0.1f, 0.1f, 1f));
            }
            Prim.Box(m, Xf.Move(0.004f, t * 1.02f, -0.003f) * Xf.RotY(35f), 0.011f, 0.0005f, 0.0013f, new Rgba(0.08f, 0.08f, 0.08f, 1f));
            Prim.Box(m, Xf.Move(-0.002f, t * 1.025f, -0.006f) * Xf.RotY(-75f), 0.015f, 0.0005f, 0.001f, new Rgba(0.08f, 0.08f, 0.08f, 1f));
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, t * 0.5f, -R - 0.002f) * Xf.RotX(90f), 0.0035f, 0.005f, 10, gold);
            Prim.Torus(m, Xf.Move(0f, t * 0.5f, -R - 0.009f), 0.006f, 0.0011f, 14, 5, gold);
            // The chain, link by link, lying in a loose curve.
            P3 prev = new P3(0f, 0.002f, -R - 0.015f);
            for (int i = 1; i <= 14; i++)
            {
                float u = i / 14f;
                var p = new P3(MathF.Sin(u * 3.2f) * 0.03f + u * 0.02f, 0.0015f, -R - 0.015f - u * 0.07f);
                Prim.Torus(m, Xf.Move((prev.X + p.X) * 0.5f, 0.0015f, (prev.Z + p.Z) * 0.5f) * Xf.RotY(i % 2 == 0 ? 20f : 110f), 0.0028f, 0.0007f, 10, 4, chain);
                prev = p;
            }
        }

        /// <summary>A roll of toilet paper standing on end: the soft white roll, a cardboard core, a loose sheet hanging down its side. Colours: paper, core.</summary>
        private static void PaperRoll(ItemMesh m, ShapeArgs a)
        {
            Rgba paper = a.C(0, "#F3F1EA"), core = a.C(1, "#B08A5E");
            const float R = 0.055f, H = 0.1f, r = 0.021f;
            m.Surface = ItemSurface.Matte;
            new Profile().At(r, 0f, paper).At(R - 0.003f, 0f, paper).At(R, 0.004f, paper).At(R, H - 0.004f, paper).At(R - 0.003f, H, paper).At(r, H, paper)
                .Lathe(m, Xf.Identity, 32, false, false);
            Prim.Cylinder(m, Xf.Identity, r, H, 20, core, core.Darker(0.2f));
            // The perforated sheets' faint rings on the top face, and the loose end hanging down the side.
            for (int k = 1; k <= 3; k++) Prim.Torus(m, Xf.Move(0f, H + 0.0004f, 0f), r + (R - r) * k / 4f, 0.0007f, 28, 3, paper.Darker(0.08f));
            Prim.Box(m, Xf.Move(0f, H * 0.6f, R + 0.0012f), 0.05f, H * 0.8f, 0.0016f, paper.Darker(0.03f));
            Prim.Box(m, Xf.Move(0f, H * 0.4f, R + 0.0022f), 0.05f, 0.0008f, 0.0008f, paper.Darker(0.18f));
        }

        /// <summary>Vernier calipers lying flat: the long rule with its scale, the sliding jaw and the fixed one, the depth rod at the end. Colours: steel, scale.</summary>
        private static void Calipers(ItemMesh m, ShapeArgs a)
        {
            Rgba steel = a.C(0, "#C8CDD2"), scale = a.C(1, "#2B2B2B");
            Xf at = MatDiag;
            const float l = 0.23f, t = 0.004f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(0f, t * 0.5f, 0f), l, t, 0.016f, steel);
            // The fixed jaws at the left end (long below the rule, short above), the slider with its own pair, a thumb wheel.
            Prim.Box(m, at * Xf.Move(-l * 0.5f + 0.006f, t * 0.5f, -0.026f), 0.012f, t, 0.04f, steel);
            Prim.Box(m, at * Xf.Move(-l * 0.5f + 0.006f, t * 0.5f, 0.015f), 0.01f, t, 0.016f, steel);
            float sx = -l * 0.5f + 0.05f;
            Prim.Box(m, at * Xf.Move(sx, t * 0.9f, 0f), 0.05f, t * 1.8f, 0.022f, steel.Darker(0.08f));
            Prim.Box(m, at * Xf.Move(sx - 0.019f, t * 0.9f, -0.026f), 0.012f, t * 1.8f, 0.034f, steel.Darker(0.08f));
            Prim.Box(m, at * Xf.Move(sx - 0.019f, t * 0.9f, 0.016f), 0.01f, t * 1.8f, 0.013f, steel.Darker(0.08f));
            Prim.Cylinder(m, at * Xf.Move(sx + 0.012f, t * 0.9f, -0.013f) * Xf.RotX(90f), 0.004f, 0.005f, 12, steel.Darker(0.25f));
            // Engraved scale ticks along the rule, and the depth rod sticking out of the far end.
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < 34; i++)
            {
                float x = sx + 0.03f + i * 0.0045f;
                if (x > l * 0.5f - 0.004f) break;
                Prim.Box(m, at * Xf.Move(x, t + 0.0002f, 0.004f), 0.0005f, 0.0003f, i % 5 == 0 ? 0.008f : 0.005f, scale);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(l * 0.5f + 0.012f, t * 0.5f, 0.004f), 0.024f, t * 0.6f, 0.003f, steel);
        }

        /// <summary>A handheld microphone lying down: the ball-shaped mesh head, the tapering handle, a switch and the cable's stub. Colours: body, mesh.</summary>
        private static void Microphone(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#2B2B2E"), mesh = a.C(1, "#9CA2A8");
            Xf at = MatDiag * Xf.Move(0f, 0.025f, 0f) * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Plain;
            new Profile().At(0.012f, 0f, body).At(0.016f, 0.004f, body).At(0.018f, 0.11f, body).At(0.022f, 0.14f, body).At(0.024f, 0.15f, body)
                .Lathe(m, at * Xf.Move(0f, -0.09f, 0f), 24, true, false);
            m.Surface = ItemSurface.Metal;
            Prim.Sphere(m, at * Xf.Move(0f, 0.085f, 0f), 0.028f, mesh, 18);
            Prim.Torus(m, at * Xf.Move(0f, 0.064f, 0f), 0.024f, 0.0025f, 24, 6, mesh.Darker(0.2f));
            for (int k = -2; k <= 2; k++) Prim.Torus(m, at * Xf.Move(0f, 0.085f + k * 0.009f, 0f), MathF.Sqrt(0.028f * 0.028f - (k * 0.009f) * (k * 0.009f)) + 0.0003f, 0.0006f, 24, 3, mesh.Darker(0.35f));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, at * Xf.Move(0f, 0.0f, 0.018f), 0.008f, 0.016f, 0.004f, body.Lighter(0.35f));
            m.Surface = ItemSurface.Rubber;
            Prim.Cylinder(m, at * Xf.Move(0f, -0.11f, 0f), 0.006f, 0.022f, 10, body.Darker(0.3f));
        }

        /// <summary>A hair straightener lying closed: two long arms hinged at the handle end, the heated plates showing at the tip, a cord. Colours: body, plates.</summary>
        private static void HairIron(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#26262A"), plate = a.C(1, "#C9A227");
            Xf at = MatDiag;
            const float l = 0.28f;
            m.Surface = ItemSurface.Plain;
            for (int s = -1; s <= 1; s += 2)
            {
                Prim.RoundBox(m, at * Xf.Move(0f, 0.008f + s * 0.0065f + 0.0065f, 0f), l, 0.012f, 0.03f, 0.4f, body, 10);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(l * 0.27f, 0.0145f, 0f), l * 0.42f, 0.0015f, 0.026f, plate);
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, at * Xf.Move(-l * 0.5f, 0.0145f, 0f) * Xf.RotX(90f) * Xf.Move(0f, -0.017f, 0f), 0.009f, 0.034f, 14, body.Lighter(0.15f));
            Prim.Box(m, at * Xf.Move(-l * 0.25f, 0.028f, 0f), 0.02f, 0.002f, 0.008f, new Rgba(0.7f, 0.15f, 0.12f, 1f));
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, at, new[] { new P3(-l * 0.5f - 0.008f, 0.01f, 0f), new P3(-l * 0.5f - 0.05f, 0.006f, 0.02f), new P3(-l * 0.5f - 0.09f, 0.005f, -0.01f) }, new[] { 0.0035f }, 8, body);
        }

        /// <summary>Electric shears for fleece lying down: a fat grip with a vent, the comb and cutter fanned at the head, the cord out of the tail. Colours: body, blades.</summary>
        private static void ElectricShears(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#D9CFB8"), blade = a.C(1, "#C8CDD2");
            Xf at = MatDiag;
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at * Xf.Move(0f, 0.028f, 0f), 0.11f, 0.028f, 0.034f, 0.7f, 0.9f, 18, body);
            Prim.Box(m, at * Xf.Move(0.03f, 0.05f, 0f), 0.06f, 0.006f, 0.03f, body.Darker(0.18f));
            for (int i = 0; i < 5; i++) Prim.Box(m, at * Xf.Move(-0.04f + i * 0.008f, 0.054f, 0f), 0.003f, 0.002f, 0.024f, body.Darker(0.4f));
            m.Surface = ItemSurface.Metal;
            // The comb's long teeth and the cutter's short ones fanned across the head.
            Prim.Box(m, at * Xf.Move(0.118f, 0.02f, 0f), 0.016f, 0.012f, 0.07f, blade.Darker(0.15f));
            for (int i = 0; i < 13; i++)
            {
                float z = -0.033f + i * 0.0055f;
                Prim.Box(m, at * Xf.Move(0.138f, 0.014f, z), 0.026f, 0.0025f, 0.0025f, blade);
                Prim.Box(m, at * Xf.Move(0.13f, 0.019f, z + 0.0027f), 0.014f, 0.002f, 0.002f, blade.Darker(0.25f));
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, at, new[] { new P3(-0.108f, 0.025f, 0f), new P3(-0.15f, 0.012f, 0.03f), new P3(-0.2f, 0.006f, 0.01f) }, new[] { 0.0045f }, 8, new Rgba(0.15f, 0.15f, 0.15f, 1f));
        }

        /// <summary>A pad of steel wool: a fuzzy lump of fine wire, strands sticking out of it. Colours: steel.</summary>
        private static void SteelWool(ItemMesh m, ShapeArgs a)
        {
            Rgba steel = a.C(0, "#9CA2A8");
            m.Surface = ItemSurface.Metal;
            Prim.Blob(m, Xf.Move(0f, 0.014f, 0f), 0.05f, 0.014f, 0.035f, 0.6f, 0.8f, 16, steel.Darker(0.35f));
            // Loops of strand over the lump, each its own way.
            for (int i = 0; i < 70; i++)
            {
                float u = (i * 0.618f) % 1f, v = (i * 0.381f) % 1f;
                float x = (u - 0.5f) * 0.085f, z = (v - 0.5f) * 0.058f;
                float y = 0.014f + 0.013f * MathF.Sqrt(MathF.Max(0f, 1f - (x * x) / (0.05f * 0.05f) - (z * z) / (0.035f * 0.035f)));
                Prim.Torus(m, Xf.Move(x, y, z) * Xf.RotY(i * 47f) * Xf.RotX(60f + (i % 3) * 25f), 0.008f + (i % 4) * 0.002f, 0.0008f, 10, 3, i % 3 == 0 ? steel.Darker(0.2f) : steel.Lighter(0.15f), 230f);
            }
        }

        /// <summary>A shirt button: a round disc with a raised rim and four holes. Colours: button.</summary>
        private static void Button(ItemMesh m, ShapeArgs a)
        {
            Rgba c = a.C(0, "#E8E2D4");
            const float R = 0.0075f, t = 0.002f;
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Identity, R, t, 20, c, c);
            Prim.Torus(m, Xf.Move(0f, t, 0f), R * 0.85f, 0.0006f, 20, 4, c.Lighter(0.1f));
            for (int i = 0; i < 4; i++)
            {
                float ang = MathF.PI * 0.25f + i * MathF.PI * 0.5f;
                Prim.Disc(m, Xf.Move(MathF.Cos(ang) * 0.0022f, 0f, MathF.Sin(ang) * 0.0022f), 0.0008f, t + 0.0002f, 8, P3.Up, c.Darker(0.6f));
            }
        }

        /// <summary>A door latch lying flat: a slide bolt on its plate with the knob up, and the keeper beside it, screw holes in both. Colours: metal.</summary>
        private static void Latch(ItemMesh m, ShapeArgs a)
        {
            Rgba metal = a.C(0, "#8A8F96");
            const float t = 0.003f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, t * 0.5f, 0f), 0.08f, t, 0.03f, metal);
            Prim.Box(m, Xf.Move(-0.024f, t * 1.5f, 0f), 0.008f, t, 0.024f, metal.Darker(0.1f));
            Prim.Box(m, Xf.Move(0.024f, t * 1.5f, 0f), 0.008f, t, 0.024f, metal.Darker(0.1f));
            Prim.Cylinder(m, Xf.Move(0.085f, t * 2.2f, 0f) * Xf.RotZ(90f), 0.0045f, 0.12f, 12, metal.Lighter(0.15f));
            Prim.Cylinder(m, Xf.Move(0.005f, t * 2.2f, 0f), 0.0025f, 0.014f, 8, metal.Lighter(0.15f));
            Prim.Sphere(m, Xf.Move(0.005f, t * 2.2f + 0.015f, 0f), 0.0045f, metal.Lighter(0.2f), 10);
            Prim.Box(m, Xf.Move(0.085f, t * 0.5f, 0.004f), 0.022f, t, 0.03f, metal);
            Prim.Box(m, Xf.Move(0.085f, t * 2.2f, 0f), 0.012f, 0.014f, 0.016f, metal.Darker(0.1f));
            foreach (float x in new[] { -0.032f, 0.032f, 0.085f })
                Prim.Disc(m, Xf.Move(x, 0f, x > 0.08f ? -0.006f : 0.01f), 0.0018f, t + 0.0002f, 8, P3.Up, metal.Darker(0.5f));
        }

        /// <summary>A paper clip lying flat: one length of wire bent into its nested loops. Colours: wire.</summary>
        private static void Paperclip(ItemMesh m, ShapeArgs a)
        {
            Rgba wire = a.C(0, "#B8BCC2");
            const float r = 0.0005f;
            m.Surface = ItemSurface.Metal;
            var path = new System.Collections.Generic.List<P3>();
            void Arc(float cx, float rad, float from, float to)
            {
                for (int i = 0; i <= 8; i++)
                {
                    float ang = (from + (to - from) * i / 8f) * MathF.PI / 180f;
                    path.Add(new P3(cx + MathF.Cos(ang) * rad, r, MathF.Sin(ang) * rad));
                }
            }
            path.Add(new P3(0.008f, r, -0.0045f));
            Arc(-0.01f, 0.0045f, -90f, -270f);
            Arc(0.012f, 0.0035f, 90f, -90f);
            Arc(-0.006f, 0.0025f, -90f, -270f);
            path.Add(new P3(0.012f, r, 0.0025f));
            float[] rr = new float[path.Count];
            for (int i = 0; i < rr.Length; i++) rr[i] = r;
            Prim.Tube(m, Xf.Identity, path.ToArray(), rr, 6, wire);
        }

        /// <summary>A piece cut from a tyre lying flat: a curved slab of tread with its grooves and the sidewall's edge. Colours: rubber.</summary>
        private static void TirePiece(ItemMesh m, ShapeArgs a)
        {
            Rgba rubber = a.C(0, "#2A2A2C");
            const float R = 0.32f, w = 0.18f, t = 0.012f;
            m.Surface = ItemSurface.Rubber;
            // A 50° arc of the tread band lying on its outside, ends cut square.
            const int segs = 10;
            for (int i = 0; i < segs; i++)
            {
                float a0 = (-25f + 50f * i / segs) * MathF.PI / 180f, a1 = (-25f + 50f * (i + 1) / segs) * MathF.PI / 180f, am = (a0 + a1) * 0.5f;
                float x = MathF.Sin(am) * R, y = R - MathF.Cos(am) * R + t * 0.5f;
                Prim.Box(m, Xf.Move(x, y, 0f) * Xf.RotZ(am * 180f / MathF.PI), R * (a1 - a0) * 1.02f, t, w, rubber);
                // Tread blocks across the outside face.
                for (int k = -2; k <= 2; k++)
                    Prim.Box(m, Xf.Move(x - MathF.Sin(am) * t * 0.6f, y - MathF.Cos(am) * t * 0.6f, k * w * 0.2f) * Xf.RotZ(am * 180f / MathF.PI), R * (a1 - a0) * 0.6f, t * 0.4f, w * 0.14f, rubber.Lighter(0.06f));
            }
            // The stub of sidewall along both edges.
            foreach (float z in new[] { -w * 0.5f, w * 0.5f })
                for (int i = 0; i < segs; i++)
                {
                    float am = (-25f + 50f * (i + 0.5f) / segs) * MathF.PI / 180f;
                    Prim.Box(m, Xf.Move(MathF.Sin(am) * (R - 0.02f), R - MathF.Cos(am) * (R - 0.02f) + 0.012f, z) * Xf.RotZ(am * 180f / MathF.PI), R * 0.09f, 0.03f, 0.008f, rubber.Darker(0.1f));
                }
        }

        /// <summary>A sword's grip lying down: the cord-wrapped handle with its diamond pattern, a round guard and the pommel cap. Colours: wrap, under-wrap, fittings.</summary>
        private static void SwordGrip(ItemMesh m, ShapeArgs a)
        {
            Rgba wrap = a.C(0, "#2E2E3A"), under = a.C(1, "#E8E6E0"), metal = a.C(2, "#8C7A4A");
            Xf at = MatDiag * Xf.Move(0f, 0.02f, 0f) * Xf.RotZ(-90f);
            const float l = 0.26f;
            m.Surface = ItemSurface.Leather;
            Prim.Blob(m, at * Xf.Move(0f, 0f, 0f), 0.016f, l * 0.5f, 0.012f, 0.9f, 0.6f, 18, under);
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < 16; i++)
            {
                float y = -l * 0.45f + l * 0.9f * (i + 0.5f) / 16f;
                foreach (float zs in new[] { -1f, 1f })
                {
                    Prim.Box(m, at * Xf.Move(0f, y, zs * 0.0122f) * Xf.RotZ(45f), 0.03f, 0.011f, 0.003f, wrap);
                    Prim.Box(m, at * Xf.Move(0f, y, zs * 0.0124f) * Xf.RotZ(-45f), 0.03f, 0.011f, 0.003f, wrap.Lighter(0.06f));
                }
                Prim.Torus(m, at * Xf.Move(0f, y, 0f) * Xf.Scale(1f, 1f, 0.75f), 0.0165f, 0.0045f, 16, 4, wrap);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, at * Xf.Move(0f, l * 0.5f, 0f), 0.04f, 0.006f, 24, metal);
            Prim.Cylinder(m, at * Xf.Move(0f, l * 0.5f + 0.006f, 0f), 0.017f, 0.012f, 16, metal.Darker(0.1f));
            Prim.Blob(m, at * Xf.Move(0f, -l * 0.5f, 0f), 0.018f, 0.01f, 0.014f, 0.6f, 0.8f, 14, metal);
        }

        /// <summary>
        /// A pack frame lying flat: two side rails of light tube joined by cross bars, a web back band and the hip belt's
        /// stubs at the bottom. P size (1 = 0.7 m; the large frame 1.2). Colours: frame, webbing, buckle.
        /// </summary>
        private static void PackFrame(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "size", 1f, 0.6f, 1.6f);
            Rgba frame = a.C(0, "#8A8F96"), web = a.C(1, "#3E5A3A"), buckle = a.C(2, "#2B2B2B");
            float h = 0.7f * s, w = 0.34f * s, r = 0.009f * s;
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -w * 0.5f, w * 0.5f })
                Prim.Tube(m, Xf.Identity, new[] { new P3(x, r, -h * 0.5f), new P3(x * 1.05f, r, -h * 0.2f), new P3(x, r, h * 0.35f), new P3(x * 0.8f, r, h * 0.5f) }, new[] { r }, 10, frame);
            foreach (float z in new[] { -h * 0.42f, -h * 0.05f, h * 0.3f })
                Prim.Rod(m, Xf.Identity, new P3(-w * 0.5f, r, z), new P3(w * 0.5f, r, z), r * 0.8f, 8, frame.Darker(0.1f));
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.4f, r, h * 0.5f), new P3(w * 0.4f, r, h * 0.5f), r * 0.8f, 8, frame.Darker(0.1f));
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, Xf.Move(0f, r * 2.2f, h * 0.12f), w * 0.95f, r * 0.4f, h * 0.2f, web);
            foreach (float x in new[] { -1f, 1f })
                Prim.Box(m, Xf.Move(x * (w * 0.5f + 0.06f * s), r, -h * 0.4f), 0.12f * s, r * 0.5f, 0.05f * s, web.Darker(0.1f));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(w * 0.5f + 0.125f * s, r * 1.2f, -h * 0.4f), 0.025f * s, r * 0.9f, 0.04f * s, buckle);
        }

        /// <summary>
        /// A woven basket standing up: kind 0 a picnic hamper with a lid and two handles, 1 a fishing creel with its hole
        /// in the lid and a strap, 2 a garden trug, low with one long bow handle, 3 a small round party basket with a
        /// ribbon. P size. Colours: weave, trim, detail.
        /// </summary>
        private static void Basket(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "size", 1f, 0.5f, 1.6f);
            Rgba weave = a.C(0, "#B08A52"), trim = a.C(1, "#7A5634"), detail = a.C(2, "#C0392B");
            int kind = (int)(a.P("kind", 0f) + 0.5f);
            m.Surface = ItemSurface.Wood;
            if (kind == 3)
            {
                const float R = 0.1f, H = 0.08f;
                new Profile().At(0.0001f, 0f, weave).At(R * 0.75f, 0f, weave).At(R, H, weave).At(R * 0.97f, H, weave).At(R * 0.72f, 0.004f, weave).At(0.0001f, 0.004f, weave)
                    .Lathe(m, Xf.Scale(s), 24, false, false);
                for (int k = 1; k <= 4; k++) Prim.Torus(m, Xf.Scale(s) * Xf.Move(0f, H * k / 5f, 0f), R * (0.75f + 0.25f * k / 5f) + 0.001f, 0.002f, 24, 4, weave.Darker(0.15f));
                Prim.Torus(m, Xf.Scale(s) * Xf.Move(0f, H * 0.5f, 0f) * Xf.RotX(-90f), R * 0.98f, 0.005f, 24, 6, trim, 180f);
                m.Surface = ItemSurface.Fabric;
                Prim.Torus(m, Xf.Scale(s) * Xf.Move(0f, H * 0.7f, 0f), R * 0.92f, 0.004f, 24, 4, detail);
                Prim.Blob(m, Xf.Scale(s) * Xf.Move(0f, H * 0.7f, R * 0.95f), 0.016f, 0.01f, 0.008f, 0.6f, 0.8f, 10, detail);
                return;
            }
            float l = kind == 2 ? 0.46f : kind == 1 ? 0.32f : 0.42f, wd = kind == 2 ? 0.24f : 0.22f, h = kind == 2 ? 0.1f : kind == 1 ? 0.2f : 0.22f;
            Xf at = Xf.Scale(s);
            // The woven box: slats around the sides, a darker rim along the top.
            Prim.Box(m, at * Xf.Move(0f, 0.004f, 0f), l * 0.96f, 0.008f, wd * 0.96f, weave.Darker(0.1f));
            int rows = kind == 2 ? 3 : 6;
            for (int i = 0; i < rows; i++)
            {
                float y = h * (i + 0.5f) / rows;
                Rgba c = i % 2 == 0 ? weave : weave.Darker(0.12f);
                Prim.Box(m, at * Xf.Move(0f, y, wd * 0.5f), l, h / rows * 0.95f, 0.008f, c);
                Prim.Box(m, at * Xf.Move(0f, y, -wd * 0.5f), l, h / rows * 0.95f, 0.008f, c);
                Prim.Box(m, at * Xf.Move(l * 0.5f, y, 0f), 0.008f, h / rows * 0.95f, wd, c);
                Prim.Box(m, at * Xf.Move(-l * 0.5f, y, 0f), 0.008f, h / rows * 0.95f, wd, c);
            }
            for (int i = 0; i < 9; i++)
            {
                float x = -l * 0.5f + l * (i + 0.5f) / 9f;
                Prim.Box(m, at * Xf.Move(x, h * 0.5f, wd * 0.5f + 0.005f), 0.006f, h, 0.003f, weave.Darker(0.25f));
            }
            foreach (float z in new[] { -wd * 0.5f, wd * 0.5f }) Prim.Box(m, at * Xf.Move(0f, h, z), l + 0.012f, 0.012f, 0.014f, trim);
            foreach (float x in new[] { -l * 0.5f, l * 0.5f }) Prim.Box(m, at * Xf.Move(x, h, 0f), 0.014f, 0.012f, wd + 0.012f, trim);
            if (kind == 2)
            {
                // A garden trug: open, one long bow handle from end to end.
                Prim.Torus(m, at * Xf.Move(0f, h, 0f) * Xf.RotX(-90f), l * 0.42f, 0.008f, 24, 6, trim, 180f);
                m.Surface = ItemSurface.Matte;
                Prim.Blob(m, at * Xf.Move(-l * 0.2f, h * 0.9f, 0f), 0.05f, 0.03f, 0.04f, 0.8f, 0.8f, 10, new Rgba(0.35f, 0.55f, 0.25f, 1f));
                return;
            }
            // A lid in two halves (a hamper) or one with a hole (a creel), and the handles or the strap.
            Prim.Box(m, at * Xf.Move(0f, h + 0.012f, 0f), l + 0.016f, 0.014f, wd + 0.016f, weave.Darker(0.05f));
            if (kind == 1)
            {
                m.Surface = ItemSurface.Matte;
                Prim.Disc(m, at * Xf.Move(l * 0.22f, h + 0.0195f, 0f), 0.03f, 0f, 16, P3.Up, new Rgba(0.08f, 0.06f, 0.04f, 1f));
                m.Surface = ItemSurface.Leather;
                Prim.Box(m, at * Xf.Move(-l * 0.5f - 0.004f, h * 0.55f, 0f), 0.005f, h * 0.8f, 0.03f, detail.Darker(0.4f));
                Prim.Box(m, at * Xf.Move(l * 0.5f + 0.004f, h * 0.55f, 0f), 0.005f, h * 0.8f, 0.03f, detail.Darker(0.4f));
                Prim.Torus(m, at * Xf.Move(0f, h * 0.9f, 0f) * Xf.RotX(-90f), l * 0.5f + 0.004f, 0.004f, 24, 4, detail.Darker(0.4f), 180f);
                return;
            }
            Prim.Box(m, at * Xf.Move(0f, h + 0.02f, 0f), l + 0.016f, 0.002f, 0.006f, trim.Darker(0.2f));
            foreach (float z in new[] { -wd * 0.22f, wd * 0.22f })
                Prim.Torus(m, at * Xf.Move(0f, h + 0.019f, z) * Xf.RotX(-90f), 0.06f, 0.006f, 18, 5, trim, 180f);
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, at * Xf.Move(l * 0.3f, h * 0.55f, wd * 0.5f + 0.006f), 0.05f, h * 0.7f, 0.002f, detail);
        }

        /// <summary>A bow tie lying flat: two pinched wings either side of a knot. Colours: cloth, knot.</summary>
        private static void Bowtie(ItemMesh m, ShapeArgs a)
        {
            Rgba cloth = a.C(0, "#8E2B3A"), knot = a.C(1, "#6E1E2A");
            m.Surface = ItemSurface.Fabric;
            foreach (float s in new[] { -1f, 1f })
                Prim.Blob(m, Xf.Move(s * 0.03f, 0.008f, 0f) * Xf.RotZ(s * 6f), 0.03f, 0.008f, 0.024f, 0.5f, 0.35f, 14, cloth);
            Prim.Blob(m, Xf.Move(0f, 0.01f, 0f), 0.009f, 0.009f, 0.013f, 0.6f, 0.6f, 12, knot);
        }
    }
}
