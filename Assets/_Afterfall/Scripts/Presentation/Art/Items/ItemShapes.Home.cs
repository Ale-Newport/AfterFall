using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Household odds and ends kept for comfort and play: darts and golf tees, a toy plane, a hobby horse and a yo-yo,
    /// board games, a snow globe, desk things (an eraser, a stapler, a hole punch, a T-square), perfume, a pinecone,
    /// a drinking straw, sparklers and a roll of toy caps. Colour 0 is the main material, 1 the secondary, 2 a detail.
    /// Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterHome()
        {
            const string g = "home";
            Add(g, "dart", ItemPose.Flat, MatGrounded(HomeDart));
            Add(g, "golf_tee", ItemPose.Flat, MatGrounded(HomeGolfTee));
            Add(g, "toy_plane", ItemPose.Upright, MatGrounded(HomeToyPlane));
            Add(g, "hobby_horse", ItemPose.Handled, HomeHobbyHorse);
            Add(g, "yoyo", ItemPose.Upright, MatGrounded(HomeYoyo));
            Add(g, "board_game", ItemPose.Flat, MatGrounded(HomeBoardGame));
            Add(g, "snow_globe", ItemPose.Upright, MatGrounded(HomeSnowGlobe));
            Add(g, "eraser", ItemPose.Flat, MatGrounded(HomeEraser));
            Add(g, "stapler", ItemPose.Flat, MatGrounded(HomeStapler));
            Add(g, "t_square", ItemPose.Flat, MatGrounded(HomeTSquare));
            Add(g, "perfume", ItemPose.Upright, MatGrounded(HomePerfume));
            Add(g, "pinecone", ItemPose.Upright, MatGrounded(HomePinecone));
            Add(g, "straw", ItemPose.Flat, MatGrounded(HomeStraw));
            Add(g, "sparkler", ItemPose.Flat, MatGrounded(HomeSparkler));
            Add(g, "cap_roll", ItemPose.Flat, MatGrounded(HomeCapRoll));
            Add(g, "fire_steel", ItemPose.Flat, MatGrounded(HomeFireSteel));
        }

        /// <summary>A throwing dart lying along X: a steel point, a knurled barrel, a plastic shaft and three flights. Colours: flights, barrel.</summary>
        private static void HomeDart(ItemMesh m, ShapeArgs a)
        {
            Rgba flight = a.C(0, "#B03A2E"), barrel = a.C(1, "#9EA3A8");
            const float y = 0.006f;
            m.Surface = ItemSurface.Metal;
            Prim.Cone(m, Xf.Move(0.06f, y, 0f) * Xf.RotZ(-90f), 0.0012f, 0.0002f, 0.03f, 8, new Rgba(0.75f, 0.76f, 0.78f));
            Prim.Lathe(m, Xf.Move(0.012f, y, 0f) * Xf.RotZ(-90f), new[] { 0.002f, 0.0035f, 0.0035f, 0.0028f }, new[] { 0f, 0.008f, 0.04f, 0.048f }, 10, barrel);
            for (int k = 0; k < 6; k++) Prim.Torus(m, Xf.Move(0.024f + k * 0.0045f, y, 0f) * Xf.RotZ(90f), 0.0035f, 0.0006f, 10, 4, Mix(barrel, new Rgba(0.1f, 0.1f, 0.1f), 0.35f));
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(0.013f, y, 0f) * Xf.RotZ(90f), 0.0013f, 0.035f, 8, new Rgba(0.08f, 0.08f, 0.08f));
            // Three flights around the shaft's tail, 120 degrees apart.
            float[] outline = { 0f, 0f, -0.032f, 0f, -0.036f, 0.016f, -0.012f, 0.012f };
            for (int k = 0; k < 3; k++)
                Prim.Extrude(m, Xf.Move(-0.012f, y, 0f) * Xf.RotX(k * 120f + 30f), outline, 0.0006f, flight, flight);
        }

        /// <summary>A golf tee lying on its side: a cupped head on a tapering peg. Colour: the tee.</summary>
        private static void HomeGolfTee(ItemMesh m, ShapeArgs a)
        {
            Rgba c = a.C(0, "#E8E6E0");
            m.Surface = ItemSurface.Matte;
            Prim.Lathe(m, Xf.Move(-0.027f, 0.0055f, 0f) * Xf.RotZ(-90f), new[] { 0.0003f, 0.0016f, 0.0022f, 0.0025f, 0.0055f, 0.0055f, 0.004f },
                new[] { 0f, 0.012f, 0.03f, 0.044f, 0.051f, 0.053f, 0.0535f }, 12, c);
        }

        /// <summary>A propeller toy plane: a rounded fuselage, straight wings, a tail with a fin, a spinner and a two-bladed propeller. Colours: body, wings, detail.</summary>
        private static void HomeToyPlane(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#B03A2E"), wing = a.C(1, "#E8E6E0"), detail = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Painted;
            const float y = 0.035f;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.1f, y + 0.006f, 0f), new P3(-0.05f, y + 0.002f, 0f), new P3(0.04f, y, 0f), new P3(0.075f, y, 0f) },
                new[] { 0.006f, 0.014f, 0.018f, 0.015f }, 14, body);
            // Cockpit window and wings.
            Prim.Ellipsoid(m, Xf.Move(0.03f, y + 0.015f, 0f), 0.018f, 0.008f, 0.01f, new Rgba(0.35f, 0.55f, 0.7f), 12);
            Prim.RoundBox(m, Xf.Move(0.02f, y - 0.006f, 0f), 0.045f, 0.005f, 0.2f, 0.3f, wing);
            Prim.RoundBox(m, Xf.Move(-0.09f, y + 0.006f, 0f), 0.025f, 0.004f, 0.075f, 0.3f, wing);
            Prim.Extrude(m, Xf.Move(-0.09f, y + 0.008f, 0f), new[] { -0.015f, 0f, 0.012f, 0f, -0.006f, 0.03f, -0.016f, 0.03f }, 0.004f, body, body);
            // Wheels under the wings.
            foreach (float z in new[] { -0.03f, 0.03f })
            {
                Prim.Rod(m, Xf.Identity, new P3(0.025f, y - 0.008f, z * 0.6f), new P3(0.03f, 0.008f, z), 0.0015f, 6, detail);
                Prim.Cylinder(m, Xf.Move(0.03f, 0.008f, z - 0.003f) * Xf.RotX(90f), 0.008f, 0.006f, 12, detail);
            }
            Prim.Cone(m, Xf.Move(0.075f, y, 0f) * Xf.RotZ(-90f), 0.013f, 0.002f, 0.016f, 12, detail);
            Prim.RoundBox(m, Xf.Move(0.085f, y, 0f), 0.003f, 0.07f, 0.009f, 0.4f, Mix(detail, wing, 0.3f));
        }

        /// <summary>
        /// A hobby horse held at the end of its stick: a broom-length pole, a stuffed cloth head with a muzzle, ears, button
        /// eyes, a yarn mane and a rein. P l. Colours: head, stick, mane.
        /// </summary>
        private static void HomeHobbyHorse(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.9f, 0.6f, 1.1f);
            Rgba head = a.C(0, "#8A5A3A"), stick = a.C(1, "#C9A26B"), mane = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Wood;
            Prim.Cylinder(m, Xf.Move(-0.1f, 0f, 0f) * Xf.RotZ(-90f), 0.012f, l, 10, stick);
            m.Surface = ItemSurface.Fabric;
            const float k = 1.6f; // the stuffed head is large for the stick, so it reads at a glance
            P3 neck = new P3(l - 0.12f, 0.02f, 0f);
            Prim.Tube(m, Xf.Identity, new[] { neck, neck + new P3(0.05f, 0.06f, 0f) * k, neck + new P3(0.06f, 0.14f, 0f) * k }, new[] { 0.035f * k, 0.04f * k, 0.042f * k }, 14, head);
            P3 skull = neck + new P3(0.07f, 0.17f, 0f) * k;
            Prim.Ellipsoid(m, Xf.Move(skull) * Xf.RotZ(-35f), 0.065f * k, 0.045f * k, 0.04f * k, head, 16);
            Prim.Ellipsoid(m, Xf.Move(skull + new P3(0.075f, -0.05f, 0f) * k) * Xf.RotZ(-55f), 0.045f * k, 0.032f * k, 0.032f * k, Mix(head, new Rgba(0.9f, 0.85f, 0.75f), 0.25f), 14);
            foreach (float z in new[] { -0.022f, 0.022f })
            {
                Prim.Cone(m, Xf.Move(skull + new P3(-0.02f, 0.035f, z) * k) * Xf.RotZ(15f), 0.012f * k, 0.002f, 0.035f * k, 8, head);
                Prim.Sphere(m, Xf.Move(skull + new P3(0.025f, 0.012f, z * 1.65f) * k), 0.007f * k, new Rgba(0.05f, 0.05f, 0.05f), 8);
            }
            // The mane down the back of the neck, and a red rein round the muzzle.
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                Prim.Ellipsoid(m, Xf.Move(neck + new P3(-0.03f + 0.07f * t, 0.03f + 0.18f * t, 0f) * k), 0.016f * k, 0.024f * k, 0.01f * k, mane, 8);
            }
            Prim.Torus(m, Xf.Move(skull + new P3(0.07f, -0.045f, 0f) * k) * Xf.RotZ(35f), 0.033f * k, 0.003f * k, 16, 4, new Rgba(0.55f, 0.08f, 0.06f));
        }

        /// <summary>A yo-yo standing on edge: two rounded halves on an axle with the string wound between and a loop hanging out. Colours: halves, string.</summary>
        private static void HomeYoyo(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#2E5E9E"), str = a.C(1, "#E8E6E0");
            const float r = 0.028f;
            m.Surface = ItemSurface.Painted;
            foreach (float z in new[] { -0.009f, 0.009f })
            {
                Prim.Lathe(m, Xf.Move(0f, r, z) * Xf.RotX(z < 0f ? -90f : 90f), new[] { 0.009f, r, r * 0.97f, r * 0.8f }, new[] { 0f, 0.003f, 0.012f, 0.016f }, 24, body, null, false, true);
            }
            m.Surface = ItemSurface.Fabric;
            Prim.Cylinder(m, Xf.Move(0f, r, -0.004f) * Xf.RotX(90f), 0.012f, 0.008f, 16, str);
            Prim.Tube(m, Xf.Identity, new[] { new P3(0f, r - 0.012f, 0f), new P3(0.012f, 0.004f, 0f), new P3(0.04f, 0.0015f, 0.004f), new P3(0.06f, 0.0015f, -0.01f),
                new P3(0.05f, 0.0015f, -0.024f), new P3(0.038f, 0.0015f, -0.01f) }, new[] { 0.0008f }, 5, str);
        }

        /// <summary>
        /// A board game lying closed-flat. Kind 0: a hinged wooden case opened out, with long pointed triangles in two colours
        /// along each side, and stacks of round pieces. Kind 1: a talking board printed with an arc of letter marks, a sun and a
        /// moon, with a heart-shaped pointer on three felt feet. Colours: board, marks, pieces.
        /// </summary>
        private static void HomeBoardGame(ItemMesh m, ShapeArgs a)
        {
            bool spirit = a.P("kind", 0f) >= 0.5f;
            Rgba board = a.C(0, spirit ? "#C9A26B" : "#6E4A2E"), marks = a.C(1, spirit ? "#2B2B2B" : "#B03A2E"), pieces = a.C(2, "#E8E6E0");
            float w = 0.38f, d = spirit ? 0.26f : 0.25f, t = 0.012f;
            m.Surface = ItemSurface.Wood;
            Prim.RoundBox(m, Xf.Move(0f, t * 0.5f, 0f), w, t, d, 0.05f, board);
            m.Surface = ItemSurface.Matte;
            if (!spirit)
            {
                Rgba felt = Mix(board, new Rgba(0.12f, 0.3f, 0.15f), 0.7f);
                Rgba light = Mix(pieces, board, 0.2f);
                Prim.Box(m, Xf.Move(0f, t + 0.0004f, 0f), w * 0.94f, 0.001f, d * 0.9f, felt);
                Prim.Box(m, Xf.Move(0f, t + 0.0012f, 0f), 0.012f, 0.002f, d * 0.92f, board);
                for (int side = 0; side < 2; side++)
                    for (int k = 0; k < 12; k++)
                    {
                        float x = -w * 0.44f + (k + 0.5f) * (w * 0.88f / 12f) + (k >= 6 ? 0.012f : 0f) - 0.006f;
                        float zb = (side == 0 ? -1f : 1f) * d * 0.44f, zt = zb * 0.2f;
                        Prim.Extrude(m, Xf.Move(0f, t + 0.0012f, 0f) * Xf.RotX(90f), new[] { x - 0.013f, zb, x + 0.013f, zb, x, zt }, 0.0006f, k % 2 == 0 ? marks : light, k % 2 == 0 ? marks : light);
                    }
                m.Surface = ItemSurface.Painted;
                for (int k = 0; k < 5; k++)
                {
                    Prim.Cylinder(m, Xf.Move(-w * 0.3f, t + 0.0015f + k * 0.006f, -d * 0.3f), 0.0115f, 0.0055f, 16, pieces);
                    if (k < 3) Prim.Cylinder(m, Xf.Move(w * 0.25f, t + 0.0015f + k * 0.006f, d * 0.3f), 0.0115f, 0.0055f, 16, new Rgba(0.08f, 0.08f, 0.08f));
                }
                return;
            }
            // Letter marks: two arcs of small dots and dashes, a row of numbers, a sun and a crescent in the corners.
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 13; k++)
                {
                    float ang = (float)((-60 + k * 10) * Math.PI / 180.0), rr = 0.15f - row * 0.035f;
                    float x = (float)Math.Sin(ang) * rr, z = -(float)Math.Cos(ang) * rr + 0.11f;
                    Prim.Box(m, Xf.Move(x, t + 0.0004f, z) * Xf.RotY(-ang * 57.3f), 0.006f, 0.001f, 0.012f, marks);
                }
            for (int k = 0; k < 10; k++) Prim.Box(m, Xf.Move(-0.1f + k * 0.022f, t + 0.0004f, 0.08f), 0.008f, 0.001f, 0.01f, marks);
            Prim.Cylinder(m, Xf.Move(-w * 0.4f, t, -d * 0.36f), 0.018f, 0.001f, 16, marks);
            for (int k = 0; k < 8; k++)
                Prim.Box(m, Xf.Move(-w * 0.4f, t + 0.0004f, -d * 0.36f) * Xf.RotY(k * 22.5f), 0.05f, 0.001f, 0.002f, marks);
            Prim.Cylinder(m, Xf.Move(w * 0.4f, t, -d * 0.36f), 0.018f, 0.001f, 16, marks);
            Prim.Cylinder(m, Xf.Move(w * 0.4f + 0.008f, t + 0.0003f, -d * 0.36f - 0.004f), 0.016f, 0.0012f, 16, board);
            // The pointer: a heart-shaped wooden piece with a window, standing on three felt feet.
            m.Surface = ItemSurface.Wood;
            float[] heart = { 0f, -0.05f, 0.035f, -0.005f, 0.035f, 0.02f, 0.02f, 0.035f, 0f, 0.022f, -0.02f, 0.035f, -0.035f, 0.02f, -0.035f, -0.005f };
            Prim.Extrude(m, Xf.Move(0.04f, t + 0.012f, -0.02f) * Xf.RotX(90f), heart, 0.006f, Mix(board, new Rgba(0.4f, 0.25f, 0.12f), 0.4f), Mix(board, new Rgba(0.3f, 0.2f, 0.1f), 0.5f));
            Prim.Cylinder(m, Xf.Move(0.04f, t + 0.0085f, -0.017f), 0.01f, 0.0072f, 14, new Rgba(0.75f, 0.85f, 0.9f));
            foreach (P3 f in new[] { new P3(0.04f, 0f, 0.025f), new P3(0.015f, 0f, -0.045f), new P3(0.065f, 0f, -0.045f) })
                Prim.Cylinder(m, Xf.Move(f.X, t, f.Z - 0.02f), 0.004f, 0.009f, 8, new Rgba(0.1f, 0.1f, 0.1f));
        }

        /// <summary>A snow globe: a turned wooden base, a glass sphere, a little pine tree and a cottage on a snowy floor inside. Colours: base, scene.</summary>
        private static void HomeSnowGlobe(ItemMesh m, ShapeArgs a)
        {
            Rgba wood = a.C(0, "#7A4E2E"), tree = a.C(1, "#2F5E35");
            m.Surface = ItemSurface.Wood;
            Prim.Lathe(m, Xf.Identity, new[] { 0.045f, 0.048f, 0.046f, 0.038f, 0.034f }, new[] { 0f, 0.008f, 0.022f, 0.03f, 0.034f }, 24, wood, null, true, true);
            m.Surface = ItemSurface.Matte;
            Prim.Cylinder(m, Xf.Move(0f, 0.034f, 0f), 0.033f, 0.006f, 20, new Rgba(0.92f, 0.93f, 0.95f));
            Prim.Cone(m, Xf.Move(-0.008f, 0.04f, 0f), 0.014f, 0.001f, 0.035f, 10, tree);
            Prim.Box(m, Xf.Move(0.014f, 0.049f, 0.004f), 0.018f, 0.018f, 0.015f, new Rgba(0.6f, 0.25f, 0.18f));
            Prim.Extrude(m, Xf.Move(0.014f, 0.058f, 0.004f), new[] { -0.012f, 0f, 0.012f, 0f, 0f, 0.01f }, 0.017f, new Rgba(0.92f, 0.93f, 0.95f), new Rgba(0.92f, 0.93f, 0.95f));
            for (int k = 0; k < 9; k++)
                Prim.Sphere(m, Xf.Move(-0.025f + (k * 37 % 50) * 0.001f, 0.055f + (k * 23 % 30) * 0.001f, -0.02f + (k * 17 % 40) * 0.001f), 0.0015f, new Rgba(1f, 1f, 1f), 6);
            m.Surface = ItemSurface.Glass;
            Prim.Sphere(m, Xf.Move(0f, 0.068f, 0f), 0.042f, new Rgba(0.82f, 0.9f, 0.95f, 0.35f), 20);
        }

        /// <summary>A rubber eraser: a rounded block with one bevelled end and a printed paper sleeve. Colours: rubber, sleeve.</summary>
        private static void HomeEraser(ItemMesh m, ShapeArgs a)
        {
            Rgba rubber = a.C(0, "#E89AA4"), sleeve = a.C(1, "#2E5E9E");
            m.Surface = ItemSurface.Rubber;
            Prim.Extrude(m, Xf.Move(0f, 0f, 0f) * Xf.RotX(-90f) * Xf.RotX(180f), new[] { -0.03f, -0.011f, 0.022f, -0.011f, 0.03f, -0.003f, 0.03f, 0.011f, -0.03f, 0.011f }, 0.012f, rubber, rubber);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(-0.006f, 0.006f, 0f), 0.03f, 0.0125f, 0.0225f, sleeve);
        }

        /// <summary>
        /// A desk tool. Kind 0: a stapler, a sprung top arm hinged over a base with an anvil plate. Kind 1: a two-hole punch,
        /// a lever over two round dies on a base with a confetti tray. Colours: body, metal.
        /// </summary>
        private static void HomeStapler(ItemMesh m, ShapeArgs a)
        {
            bool punch = a.P("kind", 0f) >= 0.5f;
            Rgba body = a.C(0, punch ? "#2B2B2B" : "#B03A2E"), metal = a.C(1, "#B8BCC2");
            if (punch)
            {
                m.Surface = ItemSurface.Metal;
                Prim.RoundBox(m, Xf.Move(0f, 0.006f, 0f), 0.06f, 0.012f, 0.13f, 0.15f, metal);
                foreach (float z in new[] { -0.04f, 0.04f })
                    Prim.Cylinder(m, Xf.Move(0.005f, 0.012f, z), 0.008f, 0.028f, 12, metal);
                m.Surface = ItemSurface.Painted;
                Prim.RoundBox(m, Xf.Move(-0.005f, 0.046f, 0f) * Xf.RotZ(-8f), 0.075f, 0.014f, 0.125f, 0.3f, body);
                Prim.Cylinder(m, Xf.Move(-0.03f, 0.03f, -0.06f) * Xf.RotX(90f), 0.005f, 0.12f, 10, metal);
                return;
            }
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(0f, 0.005f, 0f), 0.16f, 0.01f, 0.038f, 0.3f, body);
            Prim.RoundBox(m, Xf.Move(-0.002f, 0.034f, 0f) * Xf.RotZ(4f), 0.155f, 0.018f, 0.032f, 0.35f, body);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0.002f, 0.022f, 0f) * Xf.RotZ(4f), 0.14f, 0.012f, 0.024f, metal);
            Prim.Box(m, Xf.Move(0.06f, 0.0105f, 0f), 0.03f, 0.001f, 0.02f, metal);
            Prim.Cylinder(m, Xf.Move(-0.07f, 0.024f, -0.019f) * Xf.RotX(90f), 0.006f, 0.038f, 10, metal);
        }

        /// <summary>A drafting T-square lying flat: a long clear-edged blade screwed to a thicker wooden head. P l. Colours: blade, head.</summary>
        private static void HomeTSquare(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.3f, 0.9f);
            Rgba blade = a.C(0, "#D9C49A"), head = a.C(1, "#7A4E2E");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(l * 0.5f, 0.0025f, 0f), l, 0.005f, 0.05f, blade);
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(l * 0.5f, 0.0025f, 0.0275f), l, 0.004f, 0.006f, new Rgba(0.6f, 0.75f, 0.7f, 0.6f));
            m.Surface = ItemSurface.Matte;
            for (int k = 1; k < 24; k++)
                Prim.Box(m, Xf.Move(l * k / 24f, 0.0052f, 0.02f - (k % 4 == 0 ? 0.003f : 0f)), 0.0012f, 0.0005f, k % 4 == 0 ? 0.012f : 0.006f, new Rgba(0.1f, 0.1f, 0.1f));
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(-0.01f, 0.006f, 0f), 0.02f, 0.012f, 0.2f, head);
            m.Surface = ItemSurface.Metal;
            foreach (float z in new[] { -0.015f, 0.015f }) Prim.Cylinder(m, Xf.Move(0.008f, 0.004f, z), 0.003f, 0.0025f, 8, new Rgba(0.7f, 0.6f, 0.3f));
        }

        /// <summary>
        /// A small scent bottle. Kind 0: perfume, a rounded faceted glass bottle with a gold collar and a tasselled squeeze
        /// bulb. Kind 1: cologne, a square dark-glass flask with a black cap. Colours: liquid, metal.
        /// </summary>
        private static void HomePerfume(ItemMesh m, ShapeArgs a)
        {
            bool cologne = a.P("kind", 0f) >= 0.5f;
            Rgba liquid = a.C(0, cologne ? "#4A3A22" : "#E2A0B8"), metal = a.C(1, "#C9A227");
            m.Surface = ItemSurface.Glass;
            if (cologne)
            {
                Prim.RoundBox(m, Xf.Move(0f, 0.04f, 0f), 0.05f, 0.08f, 0.028f, 0.15f, Mix(liquid, new Rgba(0.1f, 0.1f, 0.1f), 0.2f));
                m.Surface = ItemSurface.Painted;
                Prim.Cylinder(m, Xf.Move(0f, 0.08f, 0f), 0.009f, 0.006f, 12, metal);
                Prim.RoundBox(m, Xf.Move(0f, 0.094f, 0f), 0.026f, 0.024f, 0.026f, 0.2f, new Rgba(0.06f, 0.06f, 0.06f));
                return;
            }
            Prim.Lathe(m, Xf.Identity, new[] { 0.022f, 0.03f, 0.031f, 0.026f, 0.008f }, new[] { 0f, 0.012f, 0.034f, 0.05f, 0.056f }, 8, liquid, null, true, false);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, 0.055f, 0f), 0.008f, 0.01f, 12, metal);
            Prim.Rod(m, Xf.Identity, new P3(0f, 0.062f, 0f), new P3(0.03f, 0.07f, 0f), 0.0018f, 6, metal);
            m.Surface = ItemSurface.Fabric;
            Prim.Ellipsoid(m, Xf.Move(0.045f, 0.068f, 0f), 0.016f, 0.012f, 0.012f, new Rgba(0.55f, 0.08f, 0.2f), 12);
            Prim.Tube(m, Xf.Identity, new[] { new P3(0.058f, 0.066f, 0f), new P3(0.064f, 0.05f, 0f), new P3(0.062f, 0.03f, 0.002f) }, new[] { 0.002f, 0.0015f, 0.003f }, 6, metal);
        }

        /// <summary>A pinecone: woody scales in a spiral around a tapering core, wider at the base. P l. Colour: scales.</summary>
        private static void HomePinecone(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.09f, 0.04f, 0.15f);
            Rgba scale = a.C(0, "#7A5030");
            m.Surface = ItemSurface.Wood;
            Prim.Ellipsoid(m, Xf.Move(0f, l * 0.47f, 0f), l * 0.17f, l * 0.42f, l * 0.17f, Mix(scale, new Rgba(0.1f, 0.06f, 0.03f), 0.4f), 12);
            const int n = 70;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)(n - 1);
                float y = l * (0.06f + 0.88f * t);
                float girth = (float)Math.Sin(Math.PI * (0.12 + t * 0.8)) * l * 0.24f + l * 0.06f;
                float ang = k * 137.5f;
                Rgba tip = Mix(scale, new Rgba(0.85f, 0.7f, 0.5f), 0.15f + 0.1f * (k % 3));
                Prim.Ellipsoid(m, Xf.RotY(ang) * Xf.Move(girth * 0.75f, y, 0f) * Xf.RotZ(-35f + 25f * t), girth * 0.45f, l * 0.025f, girth * 0.35f, tip, 6);
            }
            Prim.Cylinder(m, Xf.Move(0f, -l * 0.02f, 0f), l * 0.05f, l * 0.06f, 8, Mix(scale, new Rgba(0.2f, 0.12f, 0.05f), 0.4f));
        }

        /// <summary>A bendy drinking straw lying flat, striped, with its short end bent up. Colours: stripe, straw.</summary>
        private static void HomeStraw(ItemMesh m, ShapeArgs a)
        {
            Rgba stripe = a.C(0, "#B03A2E"), white = a.C(1, "#F2F0EA");
            const float r = 0.003f;
            m.Surface = ItemSurface.Plain;
            var path = new[] { new P3(-0.1f, r, 0f), new P3(0.06f, r, 0f), new P3(0.075f, r + 0.004f, 0f), new P3(0.085f, r + 0.015f, 0f), new P3(0.09f, r + 0.05f, 0f) };
            Prim.Tube(m, Xf.Identity, path, new[] { r }, 8, white, true, i => i % 2 == 0 ? white : stripe);
            for (int k = 0; k < 8; k++) Prim.Torus(m, Xf.Move(-0.09f + k * 0.02f, r, 0f) * Xf.RotZ(90f), r + 0.0001f, 0.0009f, 8, 3, stripe);
        }

        /// <summary>Sparklers lying flat: thin wires coated two-thirds of the way in grey, P count of them. Colours: coating, wire.</summary>
        private static void HomeSparkler(ItemMesh m, ShapeArgs a)
        {
            int count = (int)Clampf(a.P("count", 3f), 1f, 6f);
            Rgba coat = a.C(0, "#7E7A74"), wire = a.C(1, "#9EA3A8");
            for (int k = 0; k < count; k++)
            {
                float z = (k - (count - 1) * 0.5f) * 0.007f, x0 = (k % 2) * 0.006f;
                m.Surface = ItemSurface.Metal;
                Prim.Cylinder(m, Xf.Move(-0.13f + x0, 0.001f, z) * Xf.RotZ(-90f), 0.0008f, 0.09f, 6, wire);
                m.Surface = ItemSurface.Matte;
                Prim.Cylinder(m, Xf.Move(-0.04f + x0, 0.0025f, z) * Xf.RotZ(-90f), 0.0025f, 0.17f, 8, coat);
            }
        }

        /// <summary>A roll of toy caps: a coiled red paper strip with its loose end lying out, the powder dots showing. Colour: paper.</summary>
        private static void HomeCapRoll(ItemMesh m, ShapeArgs a)
        {
            Rgba paper = a.C(0, "#C0392B");
            Rgba dot = Mix(paper, new Rgba(0.2f, 0.05f, 0.04f), 0.5f);
            m.Surface = ItemSurface.Matte;
            Prim.Lathe(m, Xf.Identity, new[] { 0.004f, 0.012f, 0.012f, 0.004f }, new[] { 0f, 0f, 0.007f, 0.007f }, 20, paper, null, false, false);
            Prim.Disc(m, Xf.Identity, 0.012f, 0.007f, 20, new P3(0, 1, 0), Mix(paper, new Rgba(1f, 0.95f, 0.9f), 0.4f));
            Prim.Box(m, Xf.Move(0.03f, 0.0005f, 0.009f), 0.04f, 0.001f, 0.007f, paper);
            for (int k = 0; k < 5; k++) Prim.Cylinder(m, Xf.Move(0.015f + k * 0.007f, 0.001f, 0.009f), 0.0018f, 0.001f, 8, dot);
        }

        /// <summary>
        /// A magnesium fire starter lying flat: a small bar of magnesium with a dark ferrocerium rod along one edge and a flat
        /// steel striker on a cord. Colours: magnesium, rod.
        /// </summary>
        private static void HomeFireSteel(ItemMesh m, ShapeArgs a)
        {
            Rgba metal = a.C(0, "#B8BCC2"), rod = a.C(1, "#2B2B2B");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, 0.0045f, 0f), 0.075f, 0.009f, 0.025f, 0.15f, metal);
            Prim.Cylinder(m, Xf.Move(-0.036f, 0.0095f, 0.009f) * Xf.RotZ(-90f), 0.0032f, 0.07f, 10, rod);
            Prim.Cylinder(m, Xf.Move(-0.04f, 0.0045f, -0.006f) * Xf.RotX(90f), 0.0035f, 0.003f, 10, Mix(metal, new Rgba(0.1f, 0.1f, 0.1f), 0.4f));
            Prim.Box(m, Xf.Move(-0.02f, 0.001f, -0.035f) * Xf.RotY(20f), 0.05f, 0.002f, 0.016f, new Rgba(0.45f, 0.47f, 0.5f));
            m.Surface = ItemSurface.Fabric;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.04f, 0.004f, -0.006f), new P3(-0.055f, 0.0015f, -0.02f), new P3(-0.045f, 0.0015f, -0.035f) },
                new[] { 0.0012f }, 5, new Rgba(0.55f, 0.08f, 0.06f));
        }
    }
}
