using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Furniture to set down at a settlement (<c>FurnitureRules</c>): chairs, stools, benches and a futon, tables and kitchen
    /// counters, potted plants and planters. Real sizes in metres, standing on the floor, centred, the front (where one
    /// sits or works) towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterFurniture()
        {
            const string g = "furniture";
            Add(g, "chair", ItemPose.Upright, Chair);
            Add(g, "stool", ItemPose.Upright, Stool);
            Add(g, "bench", ItemPose.Upright, Bench);
            Add(g, "futon", ItemPose.Upright, Futon);
            Add(g, "table", ItemPose.Upright, Table);
            Add(g, "counter", ItemPose.Upright, Counter);
            Add(g, "potted_plant", ItemPose.Upright, PottedPlant);
            Add(g, "planter", ItemPose.Upright, Planter);
        }

        private static readonly float[] Sides = { -1f, 1f };

        /// <summary>A flat strip (a sling, a shell, a slat) through points in the YZ plane, <paramref name="width"/> across X.</summary>
        private static void FurnStrip(ItemMesh m, Xf at, P3[] path, float width, float thick, Rgba c)
        {
            for (int i = 0; i + 1 < path.Length; i++)
            {
                P3 p = path[i], q = path[i + 1];
                float dy = q.Y - p.Y, dz = q.Z - p.Z, len = MathF.Sqrt(dy * dy + dz * dz);
                float ang = MathF.Atan2(dy, dz) * 180f / MathF.PI;
                Prim.Box(m, at * Xf.Move((p.X + q.X) * 0.5f, (p.Y + q.Y) * 0.5f, (p.Z + q.Z) * 0.5f) * Xf.RotX(-ang), width, thick, len + thick * 0.6f, c);
            }
        }

        // ------------------------------------------------------------------------------------------- seats

        /// <summary>
        /// A chair, its seat to the front (+Z). P kind: 0 wooden with a slatted back, 1 moulded plastic garden chair, 2
        /// upholstered armchair, 3 office chair on castors, 4 folding steel chair, 5 rattan tub chair, 6 dining chair with a
        /// padded seat and a carved back, 7 shell chair on thin steel legs, 8 deck chair with a canvas sling, 9 plain painted
        /// kitchen chair. Colours: frame, seat (fabric, shell or sling), trim.
        /// </summary>
        private static void Chair(ItemMesh m, ShapeArgs a)
        {
            Rgba frame = a.C(0, "#7A5634"), seat = a.C(1, "#9A6A44"), trim = a.C(2, "#2E2E30");
            switch ((int)a.P("kind", 0f))
            {
                case 1: PlasticChair(m, frame); break;
                case 2: Armchair(m, trim, seat); break;
                case 3: OfficeChair(m, frame, seat, trim); break;
                case 4: FoldingChair(m, frame, seat); break;
                case 5: RattanChair(m, frame, seat); break;
                case 6: WoodenChair(m, frame, seat, true, false); break;
                case 7: ShellChair(m, frame, seat); break;
                case 8: DeckChair(m, frame, seat); break;
                case 9: WoodenChair(m, frame, seat, false, true); break;
                default: WoodenChair(m, frame, seat, false, false); break;
            }
        }

        /// <summary>Four legs, the back legs rising into the back's uprights, stretchers low between them.</summary>
        private static void WoodenChair(ItemMesh m, Rgba wood, Rgba cushion, bool padded, bool painted)
        {
            const float W = 0.42f, D = 0.42f, S = 0.45f, H = 0.9f;
            float x = W * 0.5f - 0.02f, zf = D * 0.5f - 0.02f, zb = -D * 0.5f + 0.02f;
            m.Surface = painted ? ItemSurface.Painted : ItemSurface.Wood;
            foreach (float sx in Sides)
            {
                // A front leg, and a back leg that leans back a little and carries on up as an upright of the back.
                Prim.Rod(m, Xf.Identity, new P3(sx * x, 0f, zf), new P3(sx * x, S - 0.03f, zf), 0.018f, 8, wood);
                Prim.Rod(m, Xf.Identity, new P3(sx * x, 0f, zb - 0.03f), new P3(sx * x, H, zb - 0.06f), 0.019f, 8, wood);
                Prim.Rod(m, Xf.Identity, new P3(sx * x, 0.16f, zf), new P3(sx * x, 0.16f, zb - 0.035f), 0.009f, 6, wood.Darker(0.08f));
            }
            Prim.Rod(m, Xf.Identity, new P3(-x, 0.12f, 0f), new P3(x, 0.12f, 0f), 0.009f, 6, wood.Darker(0.08f));
            // The seat on an apron.
            Prim.Box(m, Xf.Move(0f, S - 0.015f, 0f), W + 0.02f, 0.03f, D + 0.02f, wood.Lighter(0.04f));
            Prim.Box(m, Xf.Move(0f, S - 0.06f, 0f), W - 0.02f, 0.06f, D - 0.04f, wood.Darker(0.1f));
            // The back: a top rail, then slats, a middle rail, or a carved splat over a padded seat.
            float zr = zb - 0.055f;
            Prim.Box(m, Xf.Move(0f, H - 0.05f, zr) * Xf.RotX(-4f), W - 0.01f, 0.08f, 0.024f, wood);
            if (painted)
                Prim.Box(m, Xf.Move(0f, S + 0.2f, zr + 0.012f) * Xf.RotX(-4f), W - 0.01f, 0.045f, 0.022f, wood);
            else if (!padded)
                for (int i = -1; i <= 1; i++)
                    Prim.Box(m, Xf.Move(i * 0.1f, S + 0.2f, zr + 0.015f) * Xf.RotX(-4f), 0.05f, 0.33f, 0.016f, wood.Darker(0.04f));
            else
            {
                Prim.Box(m, Xf.Move(0f, S + 0.2f, zr + 0.012f) * Xf.RotX(-4f), 0.13f, 0.33f, 0.02f, wood.Darker(0.05f));
                Prim.Ellipsoid(m, Xf.Move(0f, S + 0.23f, zr + 0.024f) * Xf.RotX(-4f), 0.09f, 0.1f, 0.012f, wood.Lighter(0.06f), 12);
                m.Surface = ItemSurface.Fabric;
                Prim.RoundBox(m, Xf.Move(0f, S + 0.022f, 0.005f), W, 0.05f, D - 0.01f, 0.6f, cushion, 14);
            }
        }

        /// <summary>A one-piece moulded garden chair: splayed legs, a seat with a lip, a slotted back and arms.</summary>
        private static void PlasticChair(ItemMesh m, Rgba c)
        {
            const float S = 0.43f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, S, 0.02f), 0.46f, 0.035f, 0.44f, 0.5f, c, 14);
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Rod(m, Xf.Identity, new P3(sx * 0.2f, S - 0.01f, 0.02f + sz * 0.18f), new P3(sx * 0.26f, 0f, 0.02f + sz * 0.25f), 0.021f, 10, c.Darker(0.04f));
            Xf back = Xf.Move(0f, S + 0.23f, -0.215f) * Xf.RotX(-12f);
            Prim.RoundBox(m, back, 0.46f, 0.42f, 0.03f, 0.5f, c, 14);
            for (int i = 0; i < 4; i++)
                Prim.Box(m, back * Xf.Move(0f, -0.08f + i * 0.06f, 0.012f), 0.3f, 0.016f, 0.012f, c.Darker(0.35f));
            foreach (float sx in Sides)
            {
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.235f, S + 0.2f, -0.18f), new P3(sx * 0.235f, S + 0.2f, 0.17f), 0.018f, 10, c);
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.235f, S + 0.2f, 0.17f), new P3(sx * 0.225f, S, 0.2f), 0.018f, 10, c);
            }
        }

        /// <summary>An upholstered armchair: a deep cushioned seat between padded arms, a high back and short feet.</summary>
        private static void Armchair(ItemMesh m, Rgba feet, Rgba cloth)
        {
            const float W = 0.84f, D = 0.82f;
            m.Surface = ItemSurface.Wood;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Cylinder(m, Xf.Move(sx * (W * 0.5f - 0.07f), 0f, sz * (D * 0.5f - 0.07f)), 0.022f, 0.07f, 10, feet);
            m.Surface = ItemSurface.Fabric;
            Prim.RoundBox(m, Xf.Move(0f, 0.22f, 0f), W, 0.3f, D, 0.35f, cloth.Darker(0.06f), 16);
            Prim.RoundBox(m, Xf.Move(0f, 0.43f, 0.06f), W - 0.3f, 0.14f, D - 0.2f, 0.7f, cloth.Lighter(0.04f), 16);
            foreach (float sx in Sides)
                Prim.RoundBox(m, Xf.Move(sx * (W * 0.5f - 0.075f), 0.5f, 0.02f), 0.15f, 0.32f, D - 0.04f, 0.8f, cloth, 16);
            Prim.RoundBox(m, Xf.Move(0f, 0.66f, -D * 0.5f + 0.1f) * Xf.RotX(-8f), W - 0.02f, 0.56f, 0.2f, 0.6f, cloth, 16);
            Prim.RoundBox(m, Xf.Move(0f, 0.66f, -D * 0.5f + 0.23f) * Xf.RotX(-10f), W - 0.34f, 0.36f, 0.1f, 0.9f, cloth.Lighter(0.06f), 14);
        }

        /// <summary>A swivel office chair: five castored legs, a gas column, a padded seat and back, arm rests.</summary>
        private static void OfficeChair(ItemMesh m, Rgba frame, Rgba cloth, Rgba dark)
        {
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < 5; i++)
            {
                Xf leg = Xf.RotY(i * 72f + 18f);
                Prim.Rod(m, leg, new P3(0f, 0.09f, 0f), new P3(0.3f, 0.065f, 0f), 0.02f, 8, frame);
                Prim.Sphere(m, leg * Xf.Move(0.3f, 0.03f, 0f), 0.03f, dark, 10);
            }
            Prim.Cylinder(m, Xf.Move(0f, 0.07f, 0f), 0.04f, 0.05f, 14, frame);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, 0.1f, 0f), 0.024f, 0.3f, 14, dark.Lighter(0.3f));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, 0.42f, 0f), 0.24f, 0.03f, 0.26f, dark);
            Prim.Rod(m, Xf.Identity, new P3(0f, 0.43f, -0.1f), new P3(0f, 0.43f, -0.26f), 0.018f, 8, dark);
            Prim.Rod(m, Xf.Identity, new P3(0f, 0.43f, -0.26f), new P3(0f, 0.62f, -0.27f), 0.018f, 8, dark);
            foreach (float sx in Sides)
            {
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.2f, 0.47f, -0.08f), new P3(sx * 0.25f, 0.66f, -0.06f), 0.013f, 8, dark);
                Prim.RoundBox(m, Xf.Move(sx * 0.25f, 0.67f, -0.02f), 0.06f, 0.025f, 0.24f, 0.8f, dark, 10);
            }
            m.Surface = ItemSurface.Fabric;
            Prim.RoundBox(m, Xf.Move(0f, 0.47f, 0.02f), 0.5f, 0.08f, 0.48f, 0.6f, cloth, 16);
            Prim.RoundBox(m, Xf.Move(0f, 0.8f, -0.25f) * Xf.RotX(-8f), 0.46f, 0.5f, 0.07f, 0.6f, cloth, 16);
        }

        /// <summary>A folding steel chair: crossed tube legs, a flat seat and a raked back plate.</summary>
        private static void FoldingChair(ItemMesh m, Rgba steel, Rgba seat)
        {
            const float r = 0.011f;
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides)
            {
                // The front legs carry on up and back into the back's uprights; the rear legs cross them under the seat.
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.2f, 0f, 0.2f), new P3(sx * 0.2f, 0.45f, -0.08f), r, 8, steel);
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.2f, 0.45f, -0.08f), new P3(sx * 0.2f, 0.84f, -0.2f), r, 8, steel);
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.185f, 0f, -0.24f), new P3(sx * 0.185f, 0.44f, 0.16f), r, 8, steel);
            }
            Prim.Rod(m, Xf.Identity, new P3(-0.2f, 0.06f, 0.163f), new P3(0.2f, 0.06f, 0.163f), r * 0.9f, 8, steel);
            Prim.Rod(m, Xf.Identity, new P3(-0.185f, 0.06f, -0.185f), new P3(0.185f, 0.06f, -0.185f), r * 0.9f, 8, steel);
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(0f, 0.46f, 0.03f), 0.42f, 0.02f, 0.4f, 0.4f, seat, 12);
            Prim.RoundBox(m, Xf.Move(0f, 0.76f, -0.18f) * Xf.RotX(-17f), 0.42f, 0.15f, 0.018f, 0.4f, seat, 12);
        }

        /// <summary>A round rattan tub chair: a woven drum, a cushion, and a woven back curving round into arms.</summary>
        private static void RattanChair(ItemMesh m, Rgba cane, Rgba cushion)
        {
            const float R = 0.36f, S = 0.36f;
            m.Surface = ItemSurface.Wood;
            for (int i = 0; i < 8; i++)
                Prim.Lathe(m, Xf.Identity, new[] { R * 0.84f, R * 0.84f }, new[] { i * S / 8f, (i + 1) * S / 8f }, 28, i % 2 == 0 ? cane : cane.Darker(0.14f), null, false, false);
            Prim.Disc(m, Xf.Identity, R * 0.84f, S, 28, P3.Up, cane.Darker(0.2f));
            // The back and arms: a rim round the back two-thirds, higher behind, on close-set canes, with woven bands between.
            for (int band = 0; band <= 3; band++)
            {
                float t = band / 3f;
                Xf ring = Xf.Move(0f, S + (0.72f - S) * t, -0.02f) * Xf.RotX(10f * t) * Xf.RotY(-150f);
                Prim.Torus(m, ring, R * (0.86f + 0.14f * t), band == 3 ? 0.028f : 0.012f, 28, 8, band % 2 == 0 ? cane : cane.Darker(0.1f), 240f);
            }
            Xf rim = Xf.Move(0f, 0.72f, -0.02f) * Xf.RotX(10f) * Xf.RotY(-150f);
            Xf seatRing = Xf.Move(0f, S, -0.02f) * Xf.RotY(-150f);
            for (int i = 0; i <= 20; i++)
            {
                float u = 240f * i / 20f * MathF.PI / 180f;
                P3 top = rim.Point(new P3(R * MathF.Cos(u), 0f, R * MathF.Sin(u)));
                P3 foot = seatRing.Point(new P3(R * 0.86f * MathF.Cos(u), 0f, R * 0.86f * MathF.Sin(u)));
                Prim.Rod(m, Xf.Identity, foot, top, 0.006f, 5, cane.Lighter(0.05f));
            }
            m.Surface = ItemSurface.Fabric;
            Prim.Cylinder(m, Xf.Move(0f, S, 0.01f), R * 0.8f, 0.09f, 28, cushion, cushion.Lighter(0.06f));
        }

        /// <summary>A moulded shell chair on four thin splayed steel legs braced by wires.</summary>
        private static void ShellChair(ItemMesh m, Rgba legs, Rgba shell)
        {
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides)
            {
                foreach (float sz in Sides)
                    Prim.Rod(m, Xf.Identity, new P3(sx * 0.13f, 0.42f, sz * 0.13f), new P3(sx * 0.22f, 0f, sz * 0.22f), 0.008f, 8, legs);
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.194f, 0.12f, -0.194f), new P3(sx * 0.194f, 0.12f, 0.194f), 0.004f, 6, legs);
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.194f, 0.12f, -0.194f), new P3(sx * 0.141f, 0.37f, 0.141f), 0.003f, 6, legs);
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.194f, 0.12f, 0.194f), new P3(sx * 0.141f, 0.37f, -0.141f), 0.003f, 6, legs);
            }
            m.Surface = ItemSurface.Plain;
            var path = new[] { new P3(0f, 0.43f, 0.23f), new P3(0f, 0.45f, 0.1f), new P3(0f, 0.44f, -0.12f), new P3(0f, 0.48f, -0.19f), new P3(0f, 0.58f, -0.23f), new P3(0f, 0.72f, -0.25f), new P3(0f, 0.8f, -0.25f) };
            FurnStrip(m, Xf.Identity, path, 0.46f, 0.022f, shell);
            // The shell wraps a little round the sides of the back.
            foreach (float sx in Sides)
                FurnStrip(m, Xf.Move(sx * 0.245f, 0f, -0.22f) * Xf.RotY(sx * -35f), new[] { new P3(0f, 0.5f, 0.02f), new P3(0f, 0.6f, -0.02f), new P3(0f, 0.78f, -0.04f) }, 0.06f, 0.02f, shell.Darker(0.05f));
        }

        /// <summary>A wooden deck chair: two crossed side frames with a canvas sling hung between two of their bars.</summary>
        private static void DeckChair(ItemMesh m, Rgba wood, Rgba canvas)
        {
            m.Surface = ItemSurface.Wood;
            foreach (float sx in Sides)
            {
                Prim.Box(m, Xf.Move(sx * 0.29f, 0.44f, 0.02f) * Xf.RotX(47.6f), 0.025f, 0.045f, 1.19f, wood);
                Prim.Box(m, Xf.Move(sx * 0.25f, 0.23f, -0.11f) * Xf.RotX(-36.6f), 0.025f, 0.045f, 0.78f, wood.Darker(0.06f));
            }
            Prim.Rod(m, Xf.Identity, new P3(-0.3f, 0.86f, -0.37f), new P3(0.3f, 0.86f, -0.37f), 0.014f, 8, wood);
            Prim.Rod(m, Xf.Identity, new P3(-0.26f, 0.45f, 0.19f), new P3(0.26f, 0.45f, 0.19f), 0.014f, 8, wood);
            Prim.Rod(m, Xf.Identity, new P3(-0.3f, 0.04f, 0.4f), new P3(0.3f, 0.04f, 0.4f), 0.012f, 8, wood.Darker(0.08f));
            Prim.Rod(m, Xf.Identity, new P3(-0.26f, 0.04f, -0.4f), new P3(0.26f, 0.04f, -0.4f), 0.012f, 8, wood.Darker(0.08f));
            m.Surface = ItemSurface.Fabric;
            var sling = new[] { new P3(0f, 0.86f, -0.36f), new P3(0f, 0.62f, -0.29f), new P3(0f, 0.4f, -0.19f), new P3(0f, 0.26f, -0.07f), new P3(0f, 0.27f, 0.06f), new P3(0f, 0.45f, 0.19f) };
            FurnStrip(m, Xf.Identity, sling, 0.48f, 0.006f, canvas);
            // Broad stripes across the canvas.
            FurnStrip(m, Xf.Move(0f, 0.004f, 0f), sling, 0.16f, 0.006f, canvas.Lighter(0.55f));
        }

        /// <summary>
        /// A stool. P kind: 0 wooden stool (round seat, three splayed legs), 1 steel bar stool (padded seat, four legs, a foot
        /// ring), 2 drummer's stool (a thick padded round seat on a tripod). Colours: frame, seat.
        /// </summary>
        private static void Stool(ItemMesh m, ShapeArgs a)
        {
            Rgba frame = a.C(0, "#8A6A44"), seat = a.C(1, "#8A6A44");
            switch ((int)a.P("kind", 0f))
            {
                case 1:
                {
                    const float S = 0.74f;
                    m.Surface = ItemSurface.Metal;
                    for (int i = 0; i < 4; i++)
                        Prim.Rod(m, Xf.RotY(45f + i * 90f), new P3(0.12f, S - 0.04f, 0f), new P3(0.2f, 0f, 0f), 0.012f, 8, frame);
                    Prim.Torus(m, Xf.Move(0f, 0.26f, 0f), 0.17f, 0.008f, 28, 8, frame);
                    m.Surface = ItemSurface.Leather;
                    Prim.Cylinder(m, Xf.Move(0f, S - 0.04f, 0f), 0.18f, 0.06f, 24, seat, seat.Lighter(0.05f));
                    break;
                }
                case 2:
                {
                    m.Surface = ItemSurface.Metal;
                    for (int i = 0; i < 3; i++)
                    {
                        Xf leg = Xf.RotY(30f + i * 120f);
                        Prim.Rod(m, leg, new P3(0f, 0.3f, 0f), new P3(0.26f, 0.01f, 0f), 0.011f, 8, frame);
                        Prim.Rod(m, leg, new P3(0f, 0.16f, 0f), new P3(0.13f, 0.155f, 0f), 0.007f, 6, frame);
                        Prim.Sphere(m, leg * Xf.Move(0.26f, 0.012f, 0f), 0.014f, frame.Darker(0.6f), 8);
                    }
                    Prim.Cylinder(m, Xf.Move(0f, 0.14f, 0f), 0.022f, 0.36f, 12, frame.Lighter(0.1f));
                    m.Surface = ItemSurface.Leather;
                    new Profile().At(0.15f, 0.5f, seat).At(0.17f, 0.52f, seat).At(0.175f, 0.56f, seat).At(0.15f, 0.59f, seat.Lighter(0.05f)).At(0.0001f, 0.6f, seat.Lighter(0.05f))
                        .Lathe(m, Xf.Identity, 28, true, false);
                    break;
                }
                default:
                {
                    m.Surface = ItemSurface.Wood;
                    for (int i = 0; i < 3; i++)
                    {
                        Xf leg = Xf.RotY(90f + i * 120f);
                        Prim.Rod(m, leg, new P3(0.08f, 0.43f, 0f), new P3(0.17f, 0f, 0f), 0.016f, 8, frame);
                        Prim.Rod(m, leg, new P3(0.14f, 0.15f, 0f), Xf.RotY(120f).Point(new P3(0.14f, 0.15f, 0f)), 0.008f, 6, frame.Darker(0.08f));
                    }
                    Prim.Cylinder(m, Xf.Move(0f, 0.42f, 0f), 0.16f, 0.035f, 28, seat, seat.Lighter(0.06f));
                    break;
                }
            }
        }

        /// <summary>
        /// A bench. P kind: 0 backless plank bench on two splayed trestle ends, 1 park bench with a slatted seat and back on
        /// dark cast ends; P w (length). Colours: wood, ends.
        /// </summary>
        private static void Bench(ItemMesh m, ShapeArgs a)
        {
            Rgba wood = a.C(0, "#9A7048"), ends = a.C(1, "#2E3236");
            float w = MatSize(a, "w", 1.2f, 0.6f, 3f);
            if ((int)a.P("kind", 0f) == 1)
            {
                m.Surface = ItemSurface.Wood;
                for (int i = 0; i < 4; i++)
                    Prim.Box(m, Xf.Move(0f, 0.44f, 0.17f - i * 0.1f), w, 0.03f, 0.08f, MatTone(wood, ((i * 37) % 10) / 10f - 0.5f, 0.1f));
                for (int i = 0; i < 3; i++)
                    Prim.Box(m, Xf.Move(0f, 0.6f + i * 0.11f, -0.2f - i * 0.025f) * Xf.RotX(-14f), w, 0.08f, 0.025f, MatTone(wood, ((i * 53) % 10) / 10f - 0.5f, 0.1f));
                m.Surface = ItemSurface.Metal;
                foreach (float sx in Sides)
                {
                    float x = sx * (w * 0.5f - 0.12f);
                    Prim.Box(m, Xf.Move(x, 0.21f, 0.17f), 0.04f, 0.42f, 0.05f, ends);
                    Prim.Box(m, Xf.Move(x, 0.42f, -0.2f) * Xf.RotX(-14f), 0.04f, 0.86f, 0.05f, ends);
                    Prim.Box(m, Xf.Move(x, 0.415f, -0.01f), 0.04f, 0.04f, 0.42f, ends);
                    // The arm rest, curling down at the front.
                    Prim.Box(m, Xf.Move(x, 0.64f, 0.02f), 0.05f, 0.035f, 0.4f, ends);
                    Prim.Rod(m, Xf.Identity, new P3(x, 0.64f, 0.2f), new P3(x, 0.45f, 0.19f), 0.016f, 8, ends);
                }
                return;
            }
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, 0.43f, 0.075f), w, 0.035f, 0.14f, wood);
            Prim.Box(m, Xf.Move(0f, 0.43f, -0.075f), w, 0.035f, 0.14f, wood.Darker(0.05f));
            foreach (float sx in Sides)
            {
                float x = sx * (w * 0.5f - 0.14f);
                foreach (float sz in Sides)
                    Prim.Box(m, Xf.Move(x, 0.205f, sz * 0.12f) * Xf.RotX(sz * -10f), 0.045f, 0.42f, 0.06f, wood.Darker(0.1f));
                Prim.Box(m, Xf.Move(x, 0.385f, 0f), 0.05f, 0.06f, 0.3f, wood.Darker(0.12f));
                Prim.Box(m, Xf.Move(x, 0.12f, 0f), 0.04f, 0.05f, 0.3f, wood.Darker(0.12f));
            }
            Prim.Box(m, Xf.Move(0f, 0.12f, 0f), w - 0.3f, 0.05f, 0.035f, wood.Darker(0.08f));
        }

        /// <summary>A futon: a slatted wooden frame with arms, a thick mattress folded into a seat and a raked back. Colours: frame, mattress.</summary>
        private static void Futon(ItemMesh m, ShapeArgs a)
        {
            Rgba wood = a.C(0, "#A07A4E"), mat = a.C(1, "#D07A3A");
            const float W = 1.9f, D = 0.9f;
            m.Surface = ItemSurface.Wood;
            foreach (float sx in Sides)
            {
                float x = sx * (W * 0.5f - 0.04f);
                Prim.Box(m, Xf.Move(x, 0.3f, 0.36f), 0.07f, 0.6f, 0.07f, wood);
                Prim.Box(m, Xf.Move(x, 0.42f, -0.36f), 0.07f, 0.84f, 0.07f, wood);
                Prim.Box(m, Xf.Move(x, 0.6f, 0f), 0.07f, 0.05f, D - 0.1f, wood.Lighter(0.05f));
                Prim.Box(m, Xf.Move(x, 0.16f, 0f), 0.05f, 0.08f, D - 0.1f, wood.Darker(0.08f));
            }
            Prim.Box(m, Xf.Move(0f, 0.27f, 0.36f), W - 0.08f, 0.06f, 0.04f, wood.Darker(0.05f));
            Prim.Box(m, Xf.Move(0f, 0.27f, -0.2f), W - 0.08f, 0.06f, 0.04f, wood.Darker(0.05f));
            m.Surface = ItemSurface.Fabric;
            Prim.RoundBox(m, Xf.Move(0f, 0.38f, 0.06f), W - 0.16f, 0.16f, D - 0.2f, 0.5f, mat, 16);
            Prim.RoundBox(m, Xf.Move(0f, 0.68f, -0.32f) * Xf.RotX(-12f), W - 0.16f, 0.56f, 0.16f, 0.5f, mat.Darker(0.05f), 16);
            // Tufting buttons in rows across the mattress.
            for (int i = 0; i < 5; i++)
                foreach (float y in new[] { 0.58f, 0.78f })
                    Prim.Sphere(m, Xf.Move(-0.68f + i * 0.34f, y, -0.25f - (y - 0.58f) * 0.21f), 0.012f, mat.Darker(0.3f), 6);
        }

        // ------------------------------------------------------------------------------------------- tables

        /// <summary>
        /// A table. P kind: 0 four-legged table on an apron, 1 round table on a pedestal (w is its diameter), 2 low coffee
        /// table with a shelf under it, 3 dining table with turned legs and a moulded edge, 4 plastic patio table on tube legs,
        /// 5 low modern table on two slab ends; P w, d, h (metres). Colours: top, legs.
        /// </summary>
        private static void Table(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)a.P("kind", 0f);
            float w = MatSize(a, "w", 1.2f, 0.3f, 3f), d = MatSize(a, "d", 0.8f, 0.3f, 2f), h = MatSize(a, "h", 0.75f, 0.25f, 1.2f);
            Rgba top = a.C(0, "#8A6240"), legs = a.C(1, "#6E4A2E");
            const float T = 0.035f;
            float lx = w * 0.5f - 0.06f, lz = d * 0.5f - 0.06f;
            switch (kind)
            {
                case 1:
                {
                    float r = w * 0.5f;
                    m.Surface = ItemSurface.Wood;
                    Prim.Cylinder(m, Xf.Move(0f, h - T, 0f), r, T, 44, top.Darker(0.08f), top);
                    Prim.Cylinder(m, Xf.Move(0f, h - T - 0.05f, 0f), r * 0.35f, 0.05f, 24, legs.Darker(0.1f));
                    Prim.Lathe(m, Xf.Identity, new[] { 0.06f, 0.045f, 0.05f, 0.04f, 0.04f, 0.055f }, new[] { 0.06f, 0.14f, 0.2f, 0.3f, h - 0.15f, h - T - 0.05f }, 18, legs);
                    for (int i = 0; i < 4; i++)
                        Prim.Box(m, Xf.RotY(45f + i * 90f) * Xf.Move(r * 0.3f, 0.035f, 0f) * Xf.RotZ(-6f), r * 0.6f, 0.05f, 0.06f, legs);
                    break;
                }
                case 2:
                {
                    m.Surface = ItemSurface.Wood;
                    Prim.Box(m, Xf.Move(0f, h - T * 0.5f, 0f), w, T, d, top);
                    Prim.Box(m, Xf.Move(0f, 0.12f, 0f), w - 0.1f, 0.02f, d - 0.1f, top.Darker(0.08f));
                    foreach (float sx in Sides)
                        foreach (float sz in Sides)
                            Prim.Box(m, Xf.Move(sx * lx, (h - T) * 0.5f, sz * lz), 0.045f, h - T, 0.045f, legs);
                    break;
                }
                case 3:
                {
                    m.Surface = ItemSurface.Wood;
                    Prim.Box(m, Xf.Move(0f, h - 0.022f, 0f), w, 0.045f, d, top);
                    Prim.Box(m, Xf.Move(0f, h - 0.05f, 0f), w + 0.02f, 0.018f, d + 0.02f, top.Darker(0.15f));
                    Prim.Box(m, Xf.Move(0f, h - 0.11f, 0f), w - 0.14f, 0.1f, d - 0.14f, legs.Darker(0.08f));
                    var rr = new[] { 0.022f, 0.03f, 0.024f, 0.036f, 0.028f, 0.03f, 0.034f, 0.034f };
                    var yy = new[] { 0f, 0.06f, 0.12f, 0.2f, 0.32f, (h - 0.06f) * 0.7f, h - 0.17f, h - 0.06f };
                    foreach (float sx in Sides)
                        foreach (float sz in Sides)
                            Prim.Lathe(m, Xf.Move(sx * (lx - 0.01f), 0f, sz * (lz - 0.01f)), rr, yy, 14, legs);
                    break;
                }
                case 4:
                {
                    m.Surface = ItemSurface.Plain;
                    Prim.RoundBox(m, Xf.Move(0f, h - 0.02f, 0f), w, 0.04f, d, 0.5f, top, 16);
                    for (int i = 0; i < 5; i++)
                        Prim.Box(m, Xf.Move(-w * 0.32f + i * w * 0.16f, h - 0.001f, 0f), 0.015f, 0.004f, d * 0.8f, top.Darker(0.2f));
                    foreach (float sx in Sides)
                        foreach (float sz in Sides)
                            Prim.Rod(m, Xf.Identity, new P3(sx * lx, h - 0.03f, sz * lz), new P3(sx * (lx + 0.02f), 0f, sz * (lz + 0.02f)), 0.018f, 10, legs);
                    break;
                }
                case 5:
                {
                    m.Surface = ItemSurface.Painted;
                    Prim.Box(m, Xf.Move(0f, h - 0.02f, 0f), w, 0.04f, d, top);
                    foreach (float sx in Sides)
                        Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.1f), (h - 0.04f) * 0.5f, 0f), 0.04f, h - 0.04f, d - 0.1f, legs);
                    break;
                }
                default:
                {
                    m.Surface = ItemSurface.Wood;
                    Prim.Box(m, Xf.Move(0f, h - T * 0.5f, 0f), w, T, d, top);
                    Prim.Box(m, Xf.Move(0f, h - T - 0.04f, 0f), w - 0.1f, 0.08f, d - 0.1f, legs.Darker(0.08f));
                    foreach (float sx in Sides)
                        foreach (float sz in Sides)
                            Prim.Box(m, Xf.Move(sx * lx, (h - T) * 0.5f, sz * lz), 0.055f, h - T, 0.055f, legs);
                    // Boards across the top.
                    for (int i = 1; i < 4; i++)
                        Prim.Box(m, Xf.Move(-w * 0.5f + i * w / 4f, h + 0.0005f, 0f), 0.004f, 0.002f, d - 0.004f, top.Darker(0.25f));
                    break;
                }
            }
        }

        /// <summary>
        /// A kitchen counter: a cupboard under a worktop that overhangs the front, doors with handles and a recessed plinth.
        /// P corner 1 makes an L-shaped corner unit (w across both runs), P steel 1 an open stainless unit with a shelf, P glass 1
        /// a shop counter with a glass display case on top; P w (0.6–1.8 m). Colours: cupboard, worktop, handles.
        /// </summary>
        private static void Counter(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#E8E4DA"), worktop = a.C(1, "#6E6A64"), handle = a.C(2, "#B8BCC2");
            float w = MatSize(a, "w", 0.8f, 0.4f, 2.4f);
            const float D = 0.6f, H = 0.9f;
            if (a.Flag("steel"))
            {
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0f, H - 0.02f, 0f), w, 0.04f, D, worktop);
                Prim.Box(m, Xf.Move(0f, H - 0.07f, D * 0.5f - 0.02f), w, 0.06f, 0.02f, worktop.Darker(0.08f));
                Prim.Box(m, Xf.Move(0f, 0.18f, 0f), w - 0.08f, 0.02f, D - 0.08f, worktop.Darker(0.05f));
                foreach (float sx in Sides)
                    foreach (float sz in Sides)
                        Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.04f), 0f, sz * (D * 0.5f - 0.04f)), 0.02f, H - 0.04f, 12, body);
                return;
            }
            if (a.Flag("corner"))
            {
                // Two runs meeting in the back-left corner; doors on the faces left open.
                float h0 = w * 0.5f;
                CounterRun(m, -h0, h0, -h0, -h0 + D, body, worktop);
                CounterRun(m, -h0, -h0 + D, -h0 + D, h0, body, worktop);
                CounterDoor(m, Xf.Move((-h0 + D + h0) * 0.5f, 0f, -h0 + D), h0 - (-h0 + D), body, handle);
                CounterDoor(m, Xf.Move(-h0 + D, 0f, (-h0 + D + h0) * 0.5f) * Xf.RotY(90f), h0 - (-h0 + D), body, handle);
                return;
            }
            bool glass = a.Flag("glass");
            float z0 = -D * 0.5f;
            CounterRun(m, -w * 0.5f, w * 0.5f, z0, z0 + D, body, worktop, glass ? 0.6f : H);
            if (!glass)
            {
                int doors = w > 1.0f ? 3 : w > 0.5f ? 2 : 1;
                for (int i = 0; i < doors; i++)
                    CounterDoor(m, Xf.Move(-w * 0.5f + (i + 0.5f) * w / doors, 0f, D * 0.5f), w / doors, body, handle, i % 2 == 0 ? 1f : -1f);
                return;
            }
            // The display case: a glass box in a thin metal frame, a glass shelf inside.
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(0f, 0.6f + 0.18f, 0f), w - 0.04f, 0.36f, D - 0.06f, new Rgba(0.8f, 0.88f, 0.9f, 0.35f));
            Prim.Box(m, Xf.Move(0f, 0.6f + 0.16f, 0f), w - 0.08f, 0.008f, D - 0.1f, new Rgba(0.8f, 0.88f, 0.9f, 0.45f));
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.02f), 0.78f, sz * (D * 0.5f - 0.03f)), 0.015f, 0.36f, 0.015f, handle);
            Prim.Box(m, Xf.Move(0f, 0.965f, 0f), w - 0.02f, 0.012f, D - 0.04f, handle);
            // Kick panel and a front panel instead of doors.
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, 0.35f, D * 0.5f - 0.005f), w - 0.06f, 0.4f, 0.012f, body.Darker(0.1f));
        }

        /// <summary>A cupboard run from (x0, z0) to (x1, z1): plinth, carcass and worktop, the worktop a little proud of the front.</summary>
        private static void CounterRun(ItemMesh m, float x0, float x1, float z0, float z1, Rgba body, Rgba worktop, float h = 0.9f)
        {
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(cx, 0.05f, cz - 0.03f), w - 0.04f, 0.1f, d - 0.06f, body.Darker(0.35f));
            Prim.Box(m, Xf.Move(cx, 0.1f + (h - 0.14f) * 0.5f, cz - 0.01f), w, h - 0.14f, d - 0.02f, body);
            m.Surface = ItemSurface.Stone;
            Prim.Box(m, Xf.Move(cx, h - 0.02f, cz + 0.01f), w + 0.01f, 0.04f, d + 0.02f, worktop);
        }

        /// <summary>A cupboard door on a counter's front (its frame at <paramref name="at"/>, facing +Z), with its handle.</summary>
        private static void CounterDoor(ItemMesh m, Xf at, float width, Rgba body, Rgba handle, float side = 1f)
        {
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, at * Xf.Move(0f, 0.48f, -0.011f), width - 0.012f, 0.7f, 0.018f, body.Lighter(0.04f));
            Prim.Box(m, at * Xf.Move(0f, 0.48f, -0.001f), width - 0.08f, 0.6f, 0.004f, body.Darker(0.04f));
            m.Surface = ItemSurface.Metal;
            float hx = side * (width * 0.5f - 0.05f);
            Prim.Rod(m, at, new P3(hx, 0.72f, 0.012f), new P3(hx, 0.62f, 0.012f), 0.006f, 8, handle);
        }

        // ------------------------------------------------------------------------------------------- plants

        /// <summary>
        /// A house plant in its pot. P kind: 0 fern, 1 weeping fig (a small tree), 2 cactus, 3 snake plant, 4 bonsai in a
        /// shallow tray, 5 dragon tree (bare canes with spiky tufts), 6 flowering violets, 7 broad-leaved foliage plant;
        /// P h (overall height). Colours: pot, foliage, flowers or bark.
        /// </summary>
        private static void PottedPlant(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)a.P("kind", 0f);
            float h = MatSize(a, "h", 0.6f, 0.1f, 2.2f);
            Rgba pot = a.C(0, "#B5603C"), leaf = a.C(1, "#4F8A3A"), extra = a.C(2, "#6E4A2E");
            float soil;
            if (kind == 4)
            {
                m.Surface = ItemSurface.Matte;
                Prim.Box(m, Xf.Move(0f, 0.03f, 0f), 0.3f, 0.06f, 0.21f, pot);
                Prim.Box(m, Xf.Move(0f, 0.058f, 0f), 0.27f, 0.006f, 0.18f, new Rgba(0.29f, 0.2f, 0.14f));
                soil = 0.06f;
            }
            else
            {
                float r = MathF.Min(0.22f, 0.06f + h * 0.11f), ph = r * 1.5f;
                m.Surface = ItemSurface.Matte;
                new Profile().At(0.0001f, 0f, pot).At(r * 0.72f, 0f, pot).At(r * 0.88f, ph * 0.8f, pot).Crease(pot.Lighter(0.06f)).At(r, ph * 0.82f, pot.Lighter(0.06f)).At(r, ph, pot.Lighter(0.06f))
                    .Crease(pot.Darker(0.25f)).At(r * 0.9f, ph, pot.Darker(0.25f)).At(r * 0.86f, ph * 0.9f, pot.Darker(0.3f)).Lathe(m, Xf.Identity, 24, false, false);
                Prim.Disc(m, Xf.Identity, r * 0.87f, ph * 0.9f, 22, P3.Up, new Rgba(0.29f, 0.2f, 0.14f));
                soil = ph * 0.9f;
            }
            float grow = h - soil;
            m.Surface = ItemSurface.Plain;
            switch (kind)
            {
                case 1:
                {
                    // A slim trunk, then a crown of leaf clusters.
                    m.Surface = ItemSurface.Wood;
                    Prim.Rod(m, Xf.Identity, new P3(0f, soil, 0f), new P3(0.02f, soil + grow * 0.55f, 0f), 0.018f, 8, extra);
                    m.Surface = ItemSurface.Plain;
                    for (int k = 0; k < 16; k++)
                    {
                        float az = k * 137.5f, up = 0.45f + 0.55f * a.Rand(10 + k), out_ = grow * 0.22f * (0.5f + a.Rand(30 + k));
                        Xf at = Xf.RotY(az) * Xf.Move(out_, soil + grow * (0.5f + 0.38f * up), 0f);
                        Prim.Ellipsoid(m, at, grow * 0.13f, grow * 0.09f, grow * 0.12f, MatTone(leaf, a.Rand(50 + k) - 0.5f, 0.25f), 10);
                    }
                    break;
                }
                case 2:
                {
                    Func<P3, Rgba> ribs = p => MathF.Cos(MathF.Atan2(p.Z, p.X) * 12f) > 0.3f ? leaf.Lighter(0.12f) : leaf.Darker(0.08f);
                    Prim.Ellipsoid(m, Xf.Move(0f, soil + grow * 0.48f, 0f), grow * 0.16f, grow * 0.5f, grow * 0.16f, leaf, 16, ribs);
                    foreach (float sx in Sides)
                    {
                        float y = soil + grow * (sx > 0 ? 0.42f : 0.55f);
                        Prim.Ellipsoid(m, Xf.Move(sx * grow * 0.2f, y, 0f) * Xf.RotZ(sx * -70f), grow * 0.07f, grow * 0.12f, grow * 0.07f, leaf, 12, ribs);
                        Prim.Ellipsoid(m, Xf.Move(sx * grow * 0.3f, y + grow * 0.14f, 0f), grow * 0.07f, grow * 0.16f, grow * 0.07f, leaf, 12, ribs);
                    }
                    if (extra.R > extra.G) Prim.Sphere(m, Xf.Move(0f, soil + grow * 0.98f, 0f), grow * 0.05f, extra, 10);
                    break;
                }
                case 3:
                {
                    for (int k = 0; k < 9; k++)
                    {
                        float az = k * 137.5f, len = grow * (0.6f + 0.4f * a.Rand(10 + k)), tilt = 4f + 12f * a.Rand(20 + k);
                        Rgba c = MatTone(leaf, a.Rand(30 + k) - 0.5f, 0.2f);
                        Func<P3, Rgba> bands = p => MathF.Sin(p.Y * 90f) > 0.4f ? c.Lighter(0.25f) : c;
                        Prim.Ellipsoid(m, Xf.RotY(az) * Xf.Move(0.02f, soil, 0f) * Xf.RotZ(-tilt) * Xf.Move(0f, len * 0.5f, 0f), len * 0.08f, len * 0.5f, len * 0.02f, c, 10, bands);
                    }
                    break;
                }
                case 4:
                {
                    // A gnarled trunk leaning out of the tray, and flat pads of foliage on its branches.
                    m.Surface = ItemSurface.Wood;
                    var trunk = new[] { new P3(-0.02f, soil, 0f), new P3(0.03f, soil + grow * 0.25f, 0.01f), new P3(-0.03f, soil + grow * 0.5f, -0.01f), new P3(0.02f, soil + grow * 0.7f, 0f) };
                    Prim.Tube(m, Xf.Identity, trunk, new[] { 0.025f, 0.018f, 0.013f, 0.008f }, 8, extra);
                    m.Surface = ItemSurface.Plain;
                    var pads = new[] { new P3(-0.08f, soil + grow * 0.5f, 0.02f), new P3(0.09f, soil + grow * 0.68f, -0.02f), new P3(0f, soil + grow * 0.9f, 0f), new P3(0.06f, soil + grow * 0.35f, 0.04f) };
                    for (int k = 0; k < pads.Length; k++)
                    {
                        Prim.Rod(m, Xf.Identity, new P3(pads[k].X * 0.3f, pads[k].Y - grow * 0.05f, 0f), pads[k], 0.005f, 5, extra);
                        Prim.Ellipsoid(m, Xf.Move(pads[k]), grow * 0.16f, grow * 0.06f, grow * 0.12f, MatTone(leaf, a.Rand(10 + k) - 0.5f, 0.2f), 12);
                    }
                    break;
                }
                case 5:
                {
                    // Three bare canes of different heights, each topped with a spray of narrow spiky leaves.
                    for (int c = 0; c < 3; c++)
                    {
                        float hc = grow * (0.45f + 0.2f * c), az = c * 120f + 20f;
                        P3 tip = Xf.RotY(az).Point(new P3(0.03f, soil + hc, 0f));
                        m.Surface = ItemSurface.Wood;
                        Prim.Rod(m, Xf.Identity, Xf.RotY(az).Point(new P3(0.015f, soil, 0f)), tip, 0.014f, 8, extra);
                        m.Surface = ItemSurface.Plain;
                        for (int k = 0; k < 14; k++)
                        {
                            float lz = k * 137.5f, tilt = 20f + 60f * a.Rand(c * 20 + k), len = grow * 0.22f;
                            Prim.Ellipsoid(m, Xf.Move(tip) * Xf.RotY(lz) * Xf.RotZ(-tilt) * Xf.Move(0f, len * 0.5f, 0f), len * 0.06f, len * 0.5f, len * 0.02f,
                                MatTone(leaf, a.Rand(c * 30 + k) - 0.5f, 0.25f), 8);
                        }
                    }
                    break;
                }
                case 6:
                {
                    // A rosette of round leaves and a crown of small flowers.
                    for (int k = 0; k < 12; k++)
                    {
                        float az = k * 137.5f, tilt = 50f + 20f * a.Rand(10 + k);
                        Prim.Ellipsoid(m, Xf.Move(0f, soil, 0f) * Xf.RotY(az) * Xf.RotZ(-tilt) * Xf.Move(0f, grow * 0.35f, 0f), grow * 0.2f, grow * 0.28f, grow * 0.03f,
                            MatTone(leaf, a.Rand(20 + k) - 0.5f, 0.2f), 10);
                    }
                    for (int k = 0; k < 14; k++)
                    {
                        float az = k * 137.5f, rr = grow * 0.25f * MathF.Sqrt((k + 0.5f) / 14f);
                        P3 at = Xf.RotY(az).Point(new P3(rr, soil + grow * (0.75f + 0.2f * a.Rand(40 + k)), 0f));
                        Prim.Ellipsoid(m, Xf.Move(at), grow * 0.07f, grow * 0.03f, grow * 0.07f, MatTone(extra, a.Rand(50 + k) - 0.5f, 0.2f), 8);
                        Prim.Sphere(m, Xf.Move(at.X, at.Y + grow * 0.02f, at.Z), grow * 0.015f, new Rgba(0.95f, 0.85f, 0.3f), 6);
                    }
                    break;
                }
                case 7:
                {
                    // Broad leaves on long stalks, arching out of the pot.
                    for (int k = 0; k < 9; k++)
                    {
                        float az = k * 137.5f, tilt = 10f + 35f * a.Rand(10 + k), stalk = grow * (0.35f + 0.25f * a.Rand(20 + k));
                        Xf s = Xf.Move(0f, soil, 0f) * Xf.RotY(az) * Xf.RotZ(-tilt);
                        Prim.Rod(m, s, P3.Zero, new P3(0f, stalk, 0f), 0.005f, 5, leaf.Darker(0.25f));
                        Prim.Ellipsoid(m, s * Xf.Move(0f, stalk, 0f) * Xf.RotZ(-25f) * Xf.Move(0f, grow * 0.22f, 0f), grow * 0.09f, grow * 0.24f, grow * 0.015f,
                            MatTone(leaf, a.Rand(30 + k) - 0.5f, 0.25f), 12);
                    }
                    break;
                }
                default:
                {
                    // Fronds arching up and out, then over: a stem with paired leaflets swept forward, shorter towards the tip.
                    const int segs = 11;
                    for (int k = 0; k < 13; k++)
                    {
                        float az = k * 137.5f + a.Rand(10 + k) * 15f, rise = grow * (0.6f + 0.35f * a.Rand(20 + k)), reach = grow * (0.45f + 0.3f * a.Rand(30 + k));
                        Rgba c = MatTone(leaf, a.Rand(40 + k) - 0.5f, 0.2f);
                        Xf turn = Xf.RotY(az);
                        P3 prev = turn.Point(new P3(0f, soil, 0f));
                        for (int s = 1; s <= segs; s++)
                        {
                            float t = s / (float)segs, u = MathF.PI * t * 0.75f;
                            P3 p = turn.Point(new P3(reach * t, soil + rise * MathF.Sin(u), 0f));
                            float dx = p.X - prev.X, dy = p.Y - prev.Y, dz = p.Z - prev.Z, len = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                            float ang = MathF.Atan2(dy, MathF.Sqrt(dx * dx + dz * dz)) * 180f / MathF.PI;
                            Xf along = Xf.Move((p.X + prev.X) * 0.5f, (p.Y + prev.Y) * 0.5f, (p.Z + prev.Z) * 0.5f) * turn * Xf.RotZ(ang);
                            Prim.Box(m, along, len + grow * 0.01f, grow * 0.008f, grow * 0.008f, c);
                            float leafLen = grow * (0.15f - 0.11f * t);
                            foreach (float side in Sides)
                                Prim.Box(m, along * Xf.RotY(side * 62f) * Xf.Move(leafLen * 0.5f, 0f, 0f), leafLen, grow * 0.006f, grow * 0.042f * (1.1f - t * 0.5f), c);
                            prev = p;
                        }
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// A planter. P kind: 0 brick planter with shrubs in it, 1 raised bed of boards with rows of seedlings; P w (length).
        /// Colours: walls, soil, greenery.
        /// </summary>
        private static void Planter(ItemMesh m, ShapeArgs a)
        {
            Rgba walls = a.C(0, "#9E4A34"), soil = a.C(1, "#4A3424"), green = a.C(2, "#4F7A34");
            float w = MatSize(a, "w", 1.2f, 0.4f, 3f);
            if ((int)a.P("kind", 0f) == 1)
            {
                const float D = 0.6f, H = 0.4f;
                m.Surface = ItemSurface.Wood;
                for (int i = 0; i < 3; i++)
                {
                    Rgba b = MatTone(walls, ((i * 41) % 10) / 10f - 0.5f, 0.12f);
                    float y = 0.065f + i * 0.13f;
                    foreach (float s in Sides)
                    {
                        Prim.Box(m, Xf.Move(0f, y, s * (D * 0.5f - 0.0125f)), w, 0.125f, 0.025f, b);
                        Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.0125f), y, 0f), 0.025f, 0.125f, D - 0.05f, b.Darker(0.05f));
                    }
                }
                foreach (float sx in Sides)
                    foreach (float sz in Sides)
                        Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.04f), H * 0.5f + 0.01f, sz * (D * 0.5f - 0.04f)), 0.05f, H + 0.02f, 0.05f, walls.Darker(0.15f));
                m.Surface = ItemSurface.Matte;
                Prim.Box(m, Xf.Move(0f, H - 0.04f, 0f), w - 0.05f, 0.02f, D - 0.05f, soil);
                m.Surface = ItemSurface.Plain;
                int cols = Math.Max(2, (int)(w / 0.2f));
                for (int r = 0; r < 2; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        P3 at = new P3(-w * 0.5f + (c + 0.5f) * w / cols, H - 0.03f, (r - 0.5f) * 0.25f);
                        foreach (float s in Sides)
                            Prim.Ellipsoid(m, Xf.Move(at) * Xf.RotY(c * 47f) * Xf.RotZ(s * 40f) * Xf.Move(0f, 0.035f, 0f), 0.018f, 0.035f, 0.006f, MatTone(green, a.Rand(r * 20 + c) - 0.5f, 0.2f), 8);
                    }
                return;
            }
            {
                const float D = 0.5f, H = 0.5f;
                m.Surface = ItemSurface.Stone;
                foreach (float s in Sides)
                {
                    Prim.Box(m, Xf.Move(0f, H * 0.5f, s * (D * 0.5f - 0.05f)), w, H, 0.1f, walls);
                    Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.05f), H * 0.5f, 0f), 0.1f, H, D - 0.2f, walls);
                }
                // Mortar courses round the outside, every brick's height, and the joints staggered between them.
                for (int i = 1; i < 7; i++)
                {
                    float y = i * H / 7f;
                    Prim.Box(m, Xf.Move(0f, y, 0f), w + 0.003f, 0.008f, D + 0.003f, walls.Lighter(0.45f));
                }
                for (int i = 0; i < 7; i++)
                    for (float x = -w * 0.5f + (i % 2 == 0 ? 0.11f : 0.22f); x < w * 0.5f - 0.05f; x += 0.22f)
                        foreach (float s in Sides)
                            Prim.Box(m, Xf.Move(x, (i + 0.5f) * H / 7f, s * (D * 0.5f + 0.001f)), 0.008f, H / 7f, 0.004f, walls.Lighter(0.45f));
                Prim.Box(m, Xf.Move(0f, H + 0.02f, 0f), w + 0.03f, 0.04f, D + 0.03f, walls.Lighter(0.15f));
                m.Surface = ItemSurface.Matte;
                Prim.Box(m, Xf.Move(0f, H - 0.03f, 0f), w - 0.2f, 0.02f, D - 0.2f, soil);
                m.Surface = ItemSurface.Plain;
                int n = Math.Max(2, (int)(w / 0.4f));
                for (int k = 0; k < n; k++)
                {
                    float x = -w * 0.5f + (k + 0.5f) * w / n;
                    for (int j = 0; j < 5; j++)
                        Prim.Ellipsoid(m, Xf.Move(x + (a.Rand(k * 10 + j) - 0.5f) * 0.14f, H + 0.08f + 0.08f * a.Rand(k * 10 + j + 5), (a.Rand(k * 10 + j + 7) - 0.5f) * 0.12f),
                            0.11f, 0.09f, 0.1f, MatTone(green, a.Rand(k * 10 + j + 9) - 0.5f, 0.25f), 10);
                }
            }
        }
    }
}
