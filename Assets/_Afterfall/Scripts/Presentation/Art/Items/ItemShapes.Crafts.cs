using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Craft tools that recipes ask for by action: clay tools, fleshing tools, a nail heading tool, a knapping tool,
    /// an oil press, a spike puller, a wooden stake, zip ties, a wire draw plate and a mortar and pestle. Colour 0 is
    /// the main material, 1 the secondary part (handle, wood), 2 the detail. Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterCrafts()
        {
            const string g = "crafts";
            Add(g, "clay_tool", ItemPose.Handled, ClayTool);
            Add(g, "fleshing_tool", ItemPose.Handled, FleshingTool);
            Add(g, "heading_tool", ItemPose.Handled, HeadingTool);
            Add(g, "knapping_tool", ItemPose.Handled, KnappingTool);
            Add(g, "oil_press", ItemPose.Upright, OilPress);
            Add(g, "spike_puller", ItemPose.Handled, SpikePuller, -55f);
            Add(g, "stake", ItemPose.Handled, Stake);
            Add(g, "zipties", ItemPose.Flat, ZipTies);
            Add(g, "draw_plate", ItemPose.Flat, DrawPlate);
            Add(g, "mortar", ItemPose.Upright, Mortar);
        }

        /// <summary>
        /// A clay tool. Kind 0: a turned wooden handle with a wire loop at each end (one round, one square). Kind 1: a
        /// carved wooden modelling stick, a flat spoon at one end and a point at the other. P l. Colours: wire, wood.
        /// </summary>
        private static void ClayTool(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.2f, 0.08f, 0.35f);
            Rgba wire = a.C(0, "#B8BCC2"), wood = a.C(1, "#C9A26B");
            if (a.P("kind", 0f) >= 0.5f)
            {
                m.Surface = ItemSurface.Wood;
                Prim.Tube(m, Xf.Identity, new[] { new P3(-l * 0.1f, 0f, 0f), new P3(l * 0.2f, 0f, 0f), new P3(l * 0.62f, 0f, 0f), new P3(l * 0.9f, -0.002f, 0f) },
                    new[] { 0.0015f, 0.0055f, 0.006f, 0.004f }, 8, wood);
                // The spoon end: a flattened leaf.
                Prim.Ellipsoid(m, Xf.Move(l * 0.96f, -0.002f, 0f), l * 0.12f, 0.003f, 0.016f, Mix(wood, new Rgba(0.3f, 0.2f, 0.1f), 0.15f), 12);
                // The other end whittled to a point.
                Prim.Cone(m, Xf.Move(-l * 0.1f, 0f, 0f) * Xf.RotZ(90f), 0.0015f, 0.0002f, l * 0.08f, 8, wood);
                return;
            }
            m.Surface = ItemSurface.Wood;
            Prim.Lathe(m, Xf.Move(l * 0.15f, 0f, 0f) * Xf.RotZ(-90f), new[] { 0.004f, 0.007f, 0.0065f, 0.007f, 0.004f }, new[] { 0f, l * 0.1f, l * 0.3f, l * 0.5f, l * 0.6f }, 10, wood);
            m.Surface = ItemSurface.Metal;
            // A brass ferrule at each end, then the loops.
            foreach (float end in new[] { l * 0.15f, l * 0.75f })
                Prim.Cylinder(m, Xf.Move(end, 0f, 0f) * Xf.RotZ(90f), 0.0045f, 0.008f, 10, Mix(wire, new Rgba(0.75f, 0.6f, 0.25f), 0.6f));
            Prim.Torus(m, Xf.Move(l * 0.75f + 0.015f, 0f, 0f) * Xf.RotX(90f), 0.012f, 0.0012f, 16, 6, wire);
            Prim.Tube(m, Xf.Identity, new[] { new P3(l * 0.15f, 0.004f, 0f), new P3(l * 0.15f - 0.02f, 0.012f, 0f), new P3(l * 0.15f - 0.032f, 0f, 0f),
                new P3(l * 0.15f - 0.02f, -0.012f, 0f), new P3(l * 0.15f, -0.004f, 0f) }, new[] { 0.0012f }, 6, wire);
        }

        /// <summary>
        /// A fleshing tool. Kind 0: a long curved steel blade, edge down, between two wooden handles. Kind 1: a long bone
        /// with one end ground to a notched, bevelled edge. P l. Colours: blade or bone, handles.
        /// </summary>
        private static void FleshingTool(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.42f, 0.2f, 0.7f);
            if (a.P("kind", 0f) >= 0.5f)
            {
                Rgba bone = a.C(0, "#E3D9C1"), dark = a.C(1, "#C9B99A");
                m.Surface = ItemSurface.Matte;
                // A shaft swelling into knuckles at the grip end and flattened towards the working edge.
                Prim.Blob(m, Xf.Move(-0.01f, 0f, 0f), 0.028f, 0.024f, 0.026f, 0.9f, 1f, 12, dark);
                Prim.Tube(m, Xf.Identity, new[] { new P3(0f, 0f, 0f), new P3(l * 0.4f, 0.002f, 0f), new P3(l * 0.8f, 0f, 0f) }, new[] { 0.014f, 0.011f, 0.013f }, 10, bone);
                Prim.Extrude(m, Xf.Move(0f, 0f, 0f), new[] { l * 0.75f, 0.012f, l, 0.006f, l * 1.02f, -0.01f, l * 0.96f, -0.016f, l * 0.92f, -0.011f, l * 0.88f, -0.016f,
                    l * 0.84f, -0.011f, l * 0.75f, -0.012f }, 0.012f, bone, Mix(bone, dark, 0.5f));
                return;
            }
            Rgba steel = a.C(0, "#9EA3A8"), wood = a.C(1, "#8E6A44");
            m.Surface = ItemSurface.Wood;
            Prim.Blob(m, Xf.Move(0.02f, 0f, 0f) * Xf.RotZ(90f), 0.015f, 0.055f, 0.015f, 0.8f, 1f, 12, wood);
            Prim.Blob(m, Xf.Move(l - 0.02f, 0f, 0f) * Xf.RotZ(90f), 0.015f, 0.055f, 0.015f, 0.8f, 1f, 12, wood);
            m.Surface = ItemSurface.Metal;
            // The blade bows down between the handles; its lower edge is the working one.
            var outline = new System.Collections.Generic.List<float>();
            const int n = 10;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, x = 0.07f + t * (l - 0.14f), sag = -0.03f * MathF.Sin(t * MathF.PI);
                outline.Add(x);
                outline.Add(sag + 0.006f);
            }
            for (int i = n; i >= 0; i--)
            {
                float t = i / (float)n, x = 0.07f + t * (l - 0.14f), sag = -0.03f * MathF.Sin(t * MathF.PI);
                outline.Add(x);
                outline.Add(sag - 0.02f);
            }
            Prim.Extrude(m, Xf.Identity, outline.ToArray(), 0.003f, steel, Mix(steel, new Rgba(1f, 1f, 1f), 0.3f));
            Prim.Rod(m, Xf.Identity, new P3(0.05f, 0f, 0f), new P3(0.07f, -0.004f, 0f), 0.004f, 6, steel);
            Prim.Rod(m, Xf.Identity, new P3(l - 0.07f, -0.004f, 0f), new P3(l - 0.05f, 0f, 0f), 0.004f, 6, steel);
        }

        /// <summary>A nail heading tool: a forged bar with a thick, bossed end pierced by a hole. P l. Colour: iron.</summary>
        private static void HeadingTool(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f, 0.15f, 0.5f);
            Rgba iron = a.C(0, "#3A3C40");
            m.Surface = ItemSurface.Rust;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.02f, 0f, 0f), new P3(l * 0.7f, 0f, 0f), new P3(l * 0.82f, 0f, 0f) }, new[] { 0.007f, 0.009f, 0.012f }, 8, iron);
            // The boss: a flattened disc with the hole through it (a dark core and a ring round it).
            Prim.Cylinder(m, Xf.Move(l * 0.9f, 0f, 0f) * Xf.RotX(90f), 0.022f, 0.016f, 18, iron);
            Prim.Torus(m, Xf.Move(l * 0.9f, 0f, 0f) * Xf.RotX(90f), 0.006f, 0.0035f, 14, 6, Mix(iron, new Rgba(0.8f, 0.8f, 0.8f), 0.25f));
            Prim.Cylinder(m, Xf.Move(l * 0.9f, 0f, 0f) * Xf.RotX(90f), 0.004f, 0.0165f, 10, new Rgba(0.04f, 0.04f, 0.04f));
        }

        /// <summary>A knapping tool: a curved antler tine, rough at the base, worn smooth at the point. P l. Colours: antler, base.</summary>
        private static void KnappingTool(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.2f, 0.08f, 0.35f);
            Rgba antler = a.C(0, "#D8C8A8"), base_ = a.C(1, "#8A7458");
            m.Surface = ItemSurface.Matte;
            var path = new[] { new P3(-0.02f, 0f, 0f), new P3(l * 0.3f, 0.004f, 0f), new P3(l * 0.65f, 0.012f, 0.003f), new P3(l * 0.9f, 0.026f, 0.006f), new P3(l, 0.036f, 0.008f) };
            Prim.Tube(m, Xf.Identity, path, new[] { 0.016f, 0.013f, 0.01f, 0.007f, 0.0035f }, 10, antler, true, i => i == 0 ? base_ : Mix(antler, base_, 0.15f * (4 - i) / 4f));
            // The burr where it was cut from the beam.
            Prim.Blob(m, Xf.Move(-0.02f, 0f, 0f) * Xf.RotZ(90f), 0.019f, 0.006f, 0.019f, 0.6f, 0.5f, 12, base_,
                u => Mix(base_, new Rgba(0.25f, 0.2f, 0.14f), 0.4f * (0.5f + 0.5f * MathF.Sin(u.X * 60f + u.Z * 50f))));
        }

        /// <summary>
        /// A small screw press for seeds: a wooden base with a drip spout, a slotted steel cage, a frame of two posts and a
        /// beam, and the screw with its cross handle. P s (scale). Colours: steel, wood, detail.
        /// </summary>
        private static void OilPress(ItemMesh m, ShapeArgs a)
        {
            float s = Clampf(a.P("s", 1f), 0.6f, 1.6f);
            Rgba steel = a.C(0, "#7E848A"), wood = a.C(1, "#8E6A44"), dark = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Wood;
            Prim.RoundBox(m, Xf.Move(0f, 0.02f * s, 0f), 0.3f * s, 0.04f * s, 0.2f * s, 0.15f, wood);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, 0.045f * s, 0f), 0.07f * s, 0.01f * s, 20, steel);
            Prim.Rod(m, Xf.Identity, new P3(0.15f * s, 0.035f * s, 0f), new P3(0.19f * s, 0.028f * s, 0f), 0.008f * s, 8, steel);
            // The cage: a ring top and bottom with slats between.
            for (int k = 0; k < 12; k++)
            {
                float ang = k * 30f * MathF.PI / 180f;
                Prim.Box(m, Xf.Move(MathF.Cos(ang) * 0.055f * s, 0.1f * s, MathF.Sin(ang) * 0.055f * s) * Xf.RotY(-k * 30f), 0.004f * s, 0.1f * s, 0.014f * s, steel);
            }
            Prim.Torus(m, Xf.Move(0f, 0.052f * s, 0f), 0.056f * s, 0.005f * s, 20, 6, dark);
            Prim.Torus(m, Xf.Move(0f, 0.148f * s, 0f), 0.056f * s, 0.005f * s, 20, 6, dark);
            m.Surface = ItemSurface.Wood;
            foreach (float x in new[] { -0.12f, 0.12f })
                Prim.Box(m, Xf.Move(x * s, 0.16f * s, 0f), 0.03f * s, 0.28f * s, 0.04f * s, wood);
            Prim.Box(m, Xf.Move(0f, 0.31f * s, 0f), 0.3f * s, 0.04f * s, 0.05f * s, wood);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0f, 0.15f * s, 0f), new P3(0f, 0.37f * s, 0f), 0.01f * s, 10, steel);
            for (int k = 0; k < 8; k++)
                Prim.Torus(m, Xf.Move(0f, (0.2f + k * 0.018f) * s, 0f), 0.0105f * s, 0.0025f * s, 12, 4, Mix(steel, dark, 0.3f));
            Prim.Cylinder(m, Xf.Move(0f, 0.15f * s, 0f), 0.05f * s, 0.012f * s, 18, Mix(steel, dark, 0.2f));
            Prim.Rod(m, Xf.Identity, new P3(-0.08f * s, 0.37f * s, 0f), new P3(0.08f * s, 0.37f * s, 0f), 0.006f * s, 8, steel);
            Prim.Sphere(m, Xf.Move(-0.08f * s, 0.37f * s, 0f), 0.01f * s, dark, 8);
            Prim.Sphere(m, Xf.Move(0.08f * s, 0.37f * s, 0f), 0.01f * s, dark, 8);
        }

        /// <summary>A spike puller: a long steel bar ending in a hinged claw jaw. P l. Colours: steel, jaw.</summary>
        private static void SpikePuller(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.4f, 0.6f, 2f);
            Rgba steel = a.C(0, "#3E4044"), jaw = a.C(1, "#8A8F96");
            m.Surface = ItemSurface.Painted;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.25f, 0f, 0f), new P3(l * 0.85f, 0f, 0f), new P3(l * 0.93f, -0.02f, 0f) }, new[] { 0.016f, 0.018f, 0.024f }, 10, steel);
            m.Surface = ItemSurface.Metal;
            // The heel the bar rocks on and the claw that grips under a spike's head (drawn large enough to read).
            Prim.Extrude(m, Xf.Move(l * 0.93f, -0.02f, 0f) * Xf.Scale(1.8f), new[] { 0f, 0.02f, 0.08f, 0.0f, 0.1f, -0.04f, 0.07f, -0.07f, 0.05f, -0.05f, 0.05f, -0.025f, 0f, -0.025f }, 0.03f,
                jaw, Mix(jaw, new Rgba(0f, 0f, 0f), 0.3f));
            Prim.Extrude(m, Xf.Move(l * 0.93f, -0.02f, 0f) * Xf.Scale(1.8f), new[] { -0.03f, -0.02f, 0.035f, -0.03f, 0.05f, -0.09f, 0.03f, -0.1f, 0.015f, -0.06f, -0.03f, -0.045f }, 0.022f,
                Mix(jaw, steel, 0.4f), steel);
            Prim.Cylinder(m, Xf.Move(l * 0.93f + 0.009f, -0.042f, -0.032f) * Xf.RotX(90f), 0.014f, 0.072f, 10, Mix(jaw, new Rgba(0.8f, 0.8f, 0.8f), 0.3f));
        }

        /// <summary>A wooden stake: a split, roughly squared length of wood with a long sharpened point. P l. Colours: wood, bark.</summary>
        private static void Stake(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.45f, 0.2f, 1.2f);
            Rgba wood = a.C(0, "#C9A26B"), bark = a.C(1, "#5A4632");
            m.Surface = ItemSurface.Wood;
            // Eight facets read as split and whittled wood; the bark is left on a few of them.
            Prim.Lathe(m, Xf.Move(-0.05f, 0f, 0f) * Xf.RotZ(-90f), new[] { 0.016f, 0.017f, 0.016f, 0.0015f }, new[] { 0f, l * 0.55f, l * 0.68f, l }, 8, wood,
                new[] { Mix(wood, bark, 0.6f), Mix(wood, bark, 0.3f), wood, Mix(wood, new Rgba(1f, 0.95f, 0.85f), 0.2f) });
            Prim.Box(m, Xf.Move(l * 0.2f, 0.0125f, 0f), l * 0.35f, 0.006f, 0.012f, bark);
        }

        /// <summary>Zip ties lying in a loose bundle, one closed into a loop. P count. Colours: plastic.</summary>
        private static void ZipTies(ItemMesh m, ShapeArgs a)
        {
            int count = (int)Clampf(a.P("count", 7f), 2f, 14f);
            Rgba plastic = a.C(0, "#2B2B2B");
            m.Surface = ItemSurface.Plain;
            for (int k = 0; k < count; k++)
            {
                float z = (k - count * 0.5f) * 0.006f, x = 0.01f * (a.Rand(k) - 0.5f), turn = 6f * (a.Rand(k + 20) - 0.5f);
                Xf at = Xf.Move(x, 0.0012f + (k % 2) * 0.0012f, z) * Xf.RotY(turn);
                Prim.Box(m, at, 0.2f, 0.0012f, 0.0045f, Mix(plastic, new Rgba(1f, 1f, 1f), 0.04f * (k % 3)));
                Prim.Box(m, at * Xf.Move(-0.102f, 0.002f, 0f), 0.008f, 0.005f, 0.007f, plastic);
            }
            Prim.Torus(m, Xf.Move(0.03f, 0.004f, 0.045f) * Xf.Scale(1f, 1f, 0.8f), 0.028f, 0.0018f, 24, 4, plastic);
            Prim.Box(m, Xf.Move(0.058f, 0.004f, 0.045f), 0.008f, 0.006f, 0.008f, plastic);
        }

        /// <summary>A draw plate: a thick steel plate with two rows of holes graded from wide to fine. P l. Colours: steel, holes.</summary>
        private static void DrawPlate(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.16f, 0.08f, 0.3f);
            Rgba steel = a.C(0, "#9EA3A8"), hole = a.C(1, "#141414");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, 0.004f, 0f), l, 0.008f, l * 0.32f, 0.1f, steel);
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 9; k++)
                {
                    float r = 0.0045f - k * 0.00045f - row * 0.0002f;
                    float x = -l * 0.42f + k * l * 0.105f, z = (row - 0.5f) * l * 0.15f;
                    Prim.Cylinder(m, Xf.Move(x, 0.0005f, z), r, 0.0081f, 10, hole);
                }
        }

        /// <summary>
        /// A mortar and pestle: a thick bowl turned from stone (kind 0) or glazed ceramic (kind 1) with the pestle resting in
        /// it. P r. Colours: bowl, pestle.
        /// </summary>
        private static void Mortar(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.06f), 0.03f, 0.12f);
            bool ceramic = a.P("kind", 0f) >= 0.5f;
            Rgba bowl = a.C(0, ceramic ? "#E8E6E0" : "#9A9590"), pestle = a.C(1, ceramic ? "#D8D4CC" : "#B9B2A6");
            m.Surface = ceramic ? ItemSurface.Plain : ItemSurface.Stone;
            // Outside wall up to the lip, then down the inside to a thick floor; the hollow is a shade darker.
            Rgba inside = Mix(bowl, new Rgba(0.2f, 0.2f, 0.2f), ceramic ? 0.08f : 0.25f);
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.7f, r * 0.95f, r, r, r * 0.78f, r * 0.55f, 0.001f }, new[] { 0f, r * 0.25f, r * 0.7f, r * 0.85f, r * 0.85f, r * 0.45f, r * 0.38f }, 24, bowl,
                new[] { bowl, bowl, bowl, bowl, inside, inside, inside }, true, false);
            if (ceramic) Prim.Torus(m, Xf.Move(0f, r * 0.55f, 0f), r * 0.99f, r * 0.02f, 24, 4, new Rgba(0.18f, 0.32f, 0.55f));
            m.Surface = ceramic ? ItemSurface.Plain : ItemSurface.Stone;
            // The pestle leans on the rim, its rounded end in the bowl.
            P3 low = new P3(-r * 0.25f, r * 0.45f, 0f), high = new P3(r * 1.05f, r * 1.55f, r * 0.2f);
            Prim.Tube(m, Xf.Identity, new[] { low, low + (high - low) * 0.5f, high }, new[] { r * 0.2f, r * 0.15f, r * 0.13f }, 12, pestle);
            Prim.Sphere(m, Xf.Move(low), r * 0.2f, pestle, 12);
        }
    }
}
