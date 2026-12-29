using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Hand tools, garden tools, kitchen utensils and workshop tools. Handled shapes follow the held-item
    /// convention: grip at the origin, handle along +X, working edge or face towards −Y. Colour 0 is the
    /// head or blade, 1 the handle, 2 a detail (grip wrap, ferrule, trigger). P l is the overall length.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterTools()
        {
            const string g = "tools";
            Add(g, "hammer", ItemPose.Handled, Hammer);
            Add(g, "mallet", ItemPose.Handled, Mallet);
            Add(g, "sledgehammer", ItemPose.Handled, Sledgehammer);
            Add(g, "axe", ItemPose.Handled, Axe);
            Add(g, "pickaxe", ItemPose.Handled, Pickaxe);
            Add(g, "shovel", ItemPose.Handled, Shovel, -55f);
            Add(g, "rake", ItemPose.Handled, Rake, -55f);
            Add(g, "hoe", ItemPose.Handled, Hoe, -55f);
            Add(g, "pitchfork", ItemPose.Handled, Pitchfork, -55f);
            Add(g, "saw", ItemPose.Handled, HandSaw);
            Add(g, "hacksaw", ItemPose.Handled, Hacksaw);
            Add(g, "screwdriver", ItemPose.Handled, Screwdriver);
            Add(g, "wrench", ItemPose.Handled, Wrench);
            Add(g, "pipe_wrench", ItemPose.Handled, PipeWrench);
            Add(g, "pliers", ItemPose.Handled, Pliers);
            Add(g, "knife", ItemPose.Handled, Knife);
            Add(g, "cleaver", ItemPose.Handled, Cleaver);
            Add(g, "crowbar", ItemPose.Handled, Crowbar);
            Add(g, "scissors", ItemPose.Handled, Scissors);
            Add(g, "tape_measure", ItemPose.Upright, TapeMeasure);
            Add(g, "flashlight", ItemPose.Handled, Flashlight);
            Add(g, "trowel", ItemPose.Handled, Trowel, -55f);
            Add(g, "file", ItemPose.Handled, MetalFile);
            Add(g, "chisel", ItemPose.Handled, Chisel);
            Add(g, "drill", ItemPose.Upright, Drill);
            Add(g, "blowtorch", ItemPose.Upright, Blowtorch);
            Add(g, "paintbrush", ItemPose.Handled, Paintbrush);
            Add(g, "paint_roller", ItemPose.Handled, PaintRoller);
            Add(g, "spatula", ItemPose.Handled, Spatula, -55f);
            Add(g, "ladle", ItemPose.Handled, Ladle);
            Add(g, "spoon", ItemPose.Handled, Spoon, -55f);
            Add(g, "fork", ItemPose.Handled, Fork, -55f);
            Add(g, "whisk", ItemPose.Handled, Whisk);
            Add(g, "rolling_pin", ItemPose.Handled, RollingPin);
            Add(g, "can_opener", ItemPose.Handled, CanOpener);
            Add(g, "needle", ItemPose.Handled, Needle);
            Add(g, "fishing_rod", ItemPose.Handled, FishingRod);
            Add(g, "broom", ItemPose.Handled, Broom, -55f);
            Add(g, "mop", ItemPose.Handled, Mop);
            Add(g, "bolt_cutters", ItemPose.Handled, BoltCutters);
            Add(g, "shears", ItemPose.Handled, Shears);
            Add(g, "sickle", ItemPose.Handled, Sickle);
            Add(g, "scythe", ItemPose.Handled, Scythe, -55f);
            Add(g, "multitool", ItemPose.Handled, Multitool);
            Add(g, "soldering_iron", ItemPose.Handled, SolderingIron);
            Add(g, "car_jack", ItemPose.Upright, CarJack);
            Add(g, "lug_wrench", ItemPose.Handled, LugWrench);
            Add(g, "funnel", ItemPose.Upright, Funnel);
            Add(g, "hose", ItemPose.Upright, HoseCoil);
            Add(g, "watering_can", ItemPose.Upright, WateringCan);
            Add(g, "torch", ItemPose.Handled, StickTorch);
            Add(g, "magnifier", ItemPose.Handled, Magnifier);
            Add(g, "level", ItemPose.Handled, SpiritLevel);
            Add(g, "clamp", ItemPose.Upright, Clamp);
            Add(g, "staple_gun", ItemPose.Upright, StapleGun);
            Add(g, "tongs", ItemPose.Handled, Tongs);
            Add(g, "grater", ItemPose.Upright, Grater);
            Add(g, "peeler", ItemPose.Handled, Peeler);
            Add(g, "sharpener", ItemPose.Handled, Whetstone);
            Add(g, "awl", ItemPose.Handled, Awl);
        }

        private static float L(ShapeArgs a, float fallback, float lo = 0.03f, float hi = 2.5f) => Clampf(a.P("l", fallback), lo, hi);

        /// <summary>A claw hammer: P l. Colours: head, handle, grip.</summary>
        private static void Hammer(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.32f);
            Rgba head = a.C(0, "#5E6166"), handle = a.C(1, "#9C7048"), grip = a.C(2, a.Art.Color(1, "#9C7048"));
            Handle(m, -0.06f, l * 0.92f, 0.015f, handle);
            if (!grip.Equals(handle))
            {
                m.Surface = ItemSurface.Rubber;
                Prim.Rod(m, Xf.Identity, new P3(-0.065f, 0f, 0f), new P3(l * 0.3f, 0f, 0f), 0.018f, 10, grip);
            }
            m.Surface = ItemSurface.Metal;
            float x = l * 0.88f;
            Prim.Cylinder(m, Xf.Move(x, -0.075f, 0f), 0.016f, 0.075f, 12, head);
            Prim.Box(m, Xf.Move(x, 0.005f, 0f), 0.03f, 0.03f, 0.026f, head);
            Prim.Extrude(m, Xf.Move(x, 0.015f, 0f), new[] { -0.012f, 0f, 0.012f, 0f, 0.004f, 0.06f, -0.006f, 0.07f }, 0.024f, head, head);
        }

        /// <summary>A mallet (wooden or rubber head): P l. Colours: head, handle.</summary>
        private static void Mallet(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f);
            Rgba head = a.C(0, "#2B2B2B"), handle = a.C(1, "#B08A5A");
            Handle(m, -0.05f, l * 0.88f, 0.014f, handle);
            m.Surface = a.Flag("wood") ? ItemSurface.Wood : ItemSurface.Rubber;
            Prim.Cylinder(m, Xf.Move(l * 0.88f, -0.06f, 0f), 0.032f, 0.12f, 16, head);
        }

        /// <summary>A sledgehammer, long-handled: P l. Colours: head, handle.</summary>
        private static void Sledgehammer(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.9f);
            Rgba head = a.C(0, "#3A3C40"), handle = a.C(1, "#B08A5A");
            Handle(m, -0.05f, l * 0.94f, 0.02f, handle);
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(l * 0.93f, 0f, 0f), 0.095f, 0.25f, 0.095f, 0.15f, head, 12);
        }

        /// <summary>An axe or hatchet: P l (0.35 hatchet .. 0.9 felling axe), bit (blade depth), double (flag). Colours: head, handle, edge.</summary>
        private static void Axe(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.7f), s = Clampf(l / 0.7f, 0.5f, 1.4f), bit = Clampf(a.P("bit", 0.15f), 0.04f, 0.25f) * s;
            Rgba head = a.C(0, "#4A4D52"), handle = a.C(1, "#B08A5A"), edge = a.C(2, "#C9CDD2");
            Handle(m, -0.05f, l * 0.96f, 0.017f * Math.Max(0.8f, s), handle);
            m.Surface = ItemSurface.Metal;
            float x = l * 0.88f, w = 0.075f * s, d = 0.026f * s;
            Prim.Box(m, Xf.Move(x, 0.005f * s, 0f), w * 0.8f, 0.05f * s, d, head);
            Prim.Extrude(m, Xf.Move(x, 0f, 0f), new[] { -w * 0.4f, -0.01f * s, w * 0.4f, -0.01f * s, w * 0.7f, -bit, -w * 0.9f, -bit * 1.05f }, d * 0.7f, head, edge);
            if (a.Flag("double"))
                Prim.Extrude(m, Xf.Move(x, 0f, 0f), new[] { -w * 0.4f, 0.02f * s, w * 0.4f, 0.02f * s, w * 0.7f, bit, -w * 0.9f, bit * 1.05f }, d * 0.7f, head, edge);
        }

        /// <summary>A pickaxe or mattock: P l. Colours: head, handle.</summary>
        private static void Pickaxe(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.85f), s = Clampf(l / 0.85f, 0.5f, 1.4f);
            Rgba head = a.C(0, "#4A4D52"), handle = a.C(1, "#B08A5A");
            Handle(m, -0.05f, l * 0.94f, 0.019f, handle);
            m.Surface = ItemSurface.Metal;
            var path = new P3[7];
            var rad = new float[7];
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f, y = (t - 0.5f) * 0.5f * s;
                path[i] = new P3(l * 0.9f - 0.06f * s * (2f * MathF.Abs(t - 0.5f)) * (2f * MathF.Abs(t - 0.5f)), y, 0f);
                rad[i] = 0.02f * s * (1f - 0.85f * (2f * MathF.Abs(t - 0.5f)));
            }
            Prim.Tube(m, Xf.Identity, path, rad, 8, head);
        }

        /// <summary>A shovel or spade: P l, square (flag: flat spade blade). Colours: blade, shaft, grip.</summary>
        private static void Shovel(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.1f);
            Rgba blade = a.C(0, "#5E6166"), shaft = a.C(1, "#B08A5A"), grip = a.C(2, "#2B2B2B");
            Handle(m, 0f, l * 0.76f, 0.017f, shaft);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(-0.02f, 0f, 0f), 0.03f, 0.12f, 0.03f, grip);
            m.Surface = ItemSurface.Metal;
            float x = l * 0.76f;
            float[] outline = a.Flag("square")
                ? new[] { 0f, -0.1f, 0.26f, -0.1f, 0.27f, 0.1f, 0f, 0.1f }
                : new[] { 0f, -0.11f, 0.2f, -0.12f, 0.29f, -0.05f, 0.31f, 0f, 0.29f, 0.05f, 0.2f, 0.12f, 0f, 0.11f };
            Prim.Extrude(m, Xf.Move(x, 0f, 0f) * Xf.RotX(90f), outline, 0.006f, blade, blade);
            Prim.Cone(m, Xf.Move(x + 0.002f, 0f, 0f) * Xf.RotZ(-90f), 0.022f, 0.03f, 0.06f, 10, blade);
        }

        /// <summary>A garden rake: P l. Colours: head, shaft.</summary>
        private static void Rake(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.3f);
            Rgba head = a.C(0, "#5E6166"), shaft = a.C(1, "#B08A5A");
            Handle(m, 0f, l * 0.95f, 0.015f, shaft);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(l * 0.96f, 0f, 0f), 0.02f, 0.02f, 0.36f, head);
            for (int i = 0; i < 12; i++)
                Prim.Rod(m, Xf.Identity, new P3(l * 0.96f, 0f, -0.17f + i * 0.031f), new P3(l * 0.96f, -0.07f, -0.17f + i * 0.031f), 0.003f, 5, head);
        }

        /// <summary>A hoe: P l. Colours: blade, shaft.</summary>
        private static void Hoe(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.3f);
            Rgba blade = a.C(0, "#5E6166"), shaft = a.C(1, "#B08A5A");
            Handle(m, 0f, l * 0.96f, 0.015f, shaft);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(l * 0.97f, -0.06f, 0f), 0.006f, 0.1f, 0.15f, blade);
        }

        /// <summary>A pitchfork or garden fork: P l, tines (count, 2..6). Colours: tines, shaft.</summary>
        private static void Pitchfork(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.3f);
            int tines = (int)Clampf(a.P("tines", 4f), 2f, 6f);
            Rgba metal = a.C(0, "#6A6E73"), shaft = a.C(1, "#B08A5A");
            Handle(m, 0f, l * 0.72f, 0.015f, shaft);
            m.Surface = ItemSurface.Metal;
            float x = l * 0.72f, span = 0.05f * (tines - 1) * 0.6f;
            Prim.Box(m, Xf.Move(x + 0.02f, 0f, 0f), 0.03f, 0.02f, span * 2f + 0.03f, metal);
            for (int i = 0; i < tines; i++)
            {
                float z = tines == 1 ? 0f : -span + 2f * span * i / (tines - 1);
                Prim.Tube(m, Xf.Identity, new[] { new P3(x + 0.02f, 0f, z), new P3(x + 0.2f, -0.01f, z), new P3(l, -0.02f, z) }, new[] { 0.006f, 0.005f, 0.002f }, 5, metal);
            }
        }

        /// <summary>A hand saw: P l. Colours: blade, handle.</summary>
        private static void HandSaw(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f);
            Rgba blade = a.C(0, "#B8BCC2"), handle = a.C(1, "#8E5A34");
            m.Surface = ItemSurface.Wood;
            Prim.Extrude(m, Xf.Identity, new[] { -0.06f, -0.05f, 0.08f, -0.06f, 0.08f, 0.06f, -0.02f, 0.07f, -0.07f, 0.03f }, 0.024f, handle, handle);
            m.Surface = ItemSurface.Metal;
            var outline = new System.Collections.Generic.List<float> { 0.07f, 0.05f, l, 0.02f };
            for (int i = 0; i <= 24; i++)
            {
                float x = l - (l - 0.07f) * i / 24f;
                outline.Add(x);
                outline.Add(-0.1f - (i % 2) * 0.008f + 0.04f * (1f - (x - 0.07f) / (l - 0.07f)) * 0f);
            }
            Prim.Extrude(m, Xf.Identity, outline.ToArray(), 0.0015f, blade, blade);
        }

        /// <summary>A hacksaw with a bow frame: P l. Colours: frame, handle, blade.</summary>
        private static void Hacksaw(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.42f);
            Rgba frame = a.C(0, "#C0392B"), handle = a.C(1, "#2B2B2B"), blade = a.C(2, "#C9CDD2");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0.02f, -0.02f, 0f), 0.11f, 0.05f, 0.03f, 0.5f, handle, 12);
            m.Surface = ItemSurface.Painted;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0.06f, 0f, 0f), new P3(0.08f, 0.08f, 0f), new P3(l, 0.08f, 0f), new P3(l, -0.06f, 0f) }, new[] { 0.007f }, 8, frame);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move((0.07f + l) * 0.5f, -0.06f, 0f), l - 0.07f, 0.014f, 0.0015f, blade);
        }

        /// <summary>A screwdriver: P l. Colours: shaft, handle.</summary>
        private static void Screwdriver(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.2f, 0.06f, 0.5f);
            Rgba shaft = a.C(0, "#C9CDD2"), handle = a.C(1, "#E67E22");
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(l * 0.2f, 0f, 0f) * Xf.RotZ(90f), 0.015f, l * 0.25f, 0.015f, 0.6f, 1f, 12, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(l * 0.42f, 0f, 0f), new P3(l * 0.97f, 0f, 0f), 0.0035f, 8, shaft);
            Prim.Box(m, Xf.Move(l * 0.98f, 0f, 0f), 0.012f, 0.006f, 0.0015f, shaft);
        }

        /// <summary>An open or adjustable spanner: P l. Colours: steel.</summary>
        private static void Wrench(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.22f, 0.05f, 0.6f);
            Rgba steel = a.C(0, "#B8BCC2");
            m.Surface = ItemSurface.Metal;
            float w = l * 0.09f;
            Prim.RoundBox(m, Xf.Move(l * 0.4f, 0f, 0f), l * 0.8f, w, w * 0.4f, 0.4f, steel, 12);
            Prim.Extrude(m, Xf.Move(l * 0.86f, 0f, 0f), new[] { -w, -w * 1.2f, w * 0.9f, -w * 1.3f, w * 1.3f, -w * 0.4f, w * 0.3f, -w * 0.35f, w * 0.3f, w * 0.35f, w * 1.3f, w * 0.4f, w * 0.9f, w * 1.3f, -w, w * 1.2f }, w * 0.42f, steel, steel);
            Prim.Torus(m, Xf.Move(-l * 0.02f, 0f, 0f) * Xf.RotX(90f), w * 0.7f, w * 0.28f, 14, 6, steel);
        }

        /// <summary>A pipe wrench: P l. Colours: body, jaw.</summary>
        private static void PipeWrench(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.35f, 0.1f, 0.8f);
            Rgba body = a.C(0, "#C0392B"), jaw = a.C(1, "#5E6166");
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(l * 0.42f, 0f, 0f), l * 0.84f, l * 0.07f, l * 0.05f, 0.4f, body, 12);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(l * 0.9f, -l * 0.08f, 0f), l * 0.1f, l * 0.2f, l * 0.06f, jaw);
            Prim.Box(m, Xf.Move(l * 0.96f, -l * 0.16f, 0f), l * 0.12f, l * 0.04f, l * 0.06f, jaw);
            Prim.Box(m, Xf.Move(l * 0.96f, -l * 0.04f, 0f), l * 0.12f, l * 0.04f, l * 0.06f, jaw);
        }

        /// <summary>Pliers: P l. Colours: jaws, grips.</summary>
        private static void Pliers(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.18f, 0.06f, 0.4f);
            Rgba jaw = a.C(0, "#8A8F96"), grip = a.C(1, "#C0392B");
            foreach (float s in new[] { -1f, 1f })
            {
                m.Surface = ItemSurface.Plain;
                Prim.Tube(m, Xf.Identity, new[] { new P3(0f, s * 0.016f, 0f), new P3(l * 0.55f, s * 0.008f, 0f) }, new[] { 0.007f, 0.006f }, 8, grip);
                m.Surface = ItemSurface.Metal;
                Prim.Tube(m, Xf.Identity, new[] { new P3(l * 0.55f, s * 0.008f, 0f), new P3(l * 0.65f, 0f, s * 0.002f), new P3(l, s * 0.003f, 0f) }, new[] { 0.006f, 0.007f, 0.003f }, 8, jaw);
            }
            Prim.Cylinder(m, Xf.Move(l * 0.65f, 0f, -0.006f) * Xf.RotX(90f), 0.007f, 0.012f, 10, jaw);
        }

        /// <summary>A knife (kitchen, hunting, pocket, bread): P l, blade (blade share of length), serrated (flag), tip (0 straight .. 1 drop point). Colours: blade, handle.</summary>
        private static void Knife(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.28f, 0.06f, 0.7f), bladeShare = Clampf(a.P("blade", 0.6f), 0.3f, 0.8f), tip = Clampf(a.P("tip", 0.6f), 0f, 1f);
            Rgba blade = a.C(0, "#C9CDD2"), handle = a.C(1, "#2B2B2B");
            float h0 = -0.05f, h1 = l * (1f - bladeShare) - 0.05f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move((h0 + h1) * 0.5f, 0f, 0f), h1 - h0, 0.026f, 0.017f, 0.6f, handle, 12);
            m.Surface = ItemSurface.Metal;
            float b = l * bladeShare, w = Clampf(a.P("w", 0.032f), 0.01f, 0.08f);
            var outline = new System.Collections.Generic.List<float> { h1, 0.01f, h1 + b * (1f - 0.3f * tip), 0.01f - w * 0.1f * tip, h1 + b, -w * 0.15f * (1f - tip), h1 + b * 0.75f, -w * 0.85f, h1, -w * 0.9f };
            if (a.Flag("serrated"))
                for (int i = 1; i < 8; i++) { outline.Insert(outline.Count - 2, h1 + b * 0.75f * (1f - i / 8f)); outline.Insert(outline.Count - 2, -w * (0.85f + 0.08f * (i % 2))); }
            Prim.Extrude(m, Xf.Identity, outline.ToArray(), 0.0025f, blade, blade);
            Prim.Box(m, Xf.Move(h1, -w * 0.4f, 0f), 0.006f, w * 1.1f, 0.02f, blade);
        }

        /// <summary>A meat cleaver: P l. Colours: blade, handle.</summary>
        private static void Cleaver(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f, 0.1f, 0.5f);
            Rgba blade = a.C(0, "#B8BCC2"), handle = a.C(1, "#3B2A1E");
            Handle(m, -0.05f, l * 0.4f, 0.013f, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Extrude(m, Xf.Identity, new[] { l * 0.38f, 0.02f, l, 0.02f, l, -0.09f, l * 0.38f, -0.085f }, 0.004f, blade, blade);
        }

        /// <summary>A crowbar with a hook at one end: P l. Colours: steel.</summary>
        private static void Crowbar(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.75f);
            Rgba steel = a.C(0, "#2E2F33");
            m.Surface = ItemSurface.Painted;
            var path = new[] { new P3(-0.08f, -0.03f, 0f), new P3(-0.05f, 0f, 0f), new P3(l * 0.78f, 0f, 0f), new P3(l * 0.9f, 0.02f, 0f), new P3(l * 0.96f, 0.07f, 0f), new P3(l * 0.92f, 0.11f, 0f), new P3(l * 0.86f, 0.1f, 0f) };
            Prim.Tube(m, Xf.Identity, path, new[] { 0.004f, 0.011f, 0.012f, 0.012f, 0.011f, 0.009f, 0.005f }, 8, steel);
        }

        /// <summary>Scissors: P l. Colours: blades, handles.</summary>
        private static void Scissors(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.2f, 0.05f, 0.4f);
            Rgba blade = a.C(0, "#C9CDD2"), handle = a.C(1, "#E67E22");
            m.Surface = ItemSurface.Plain;
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Torus(m, Xf.Move(l * 0.05f, s * l * 0.1f, 0f) * Xf.RotX(90f), l * 0.08f, l * 0.02f, 14, 6, handle);
                m.Surface = ItemSurface.Metal;
                Prim.Extrude(m, Xf.Move(l * 0.4f, 0f, s * 0.002f) * Xf.RotZ(s * -4f), new[] { -l * 0.25f, s * l * 0.05f, l * 0.6f, 0f, -l * 0.25f, -s * l * 0.01f }, 0.003f, blade, blade);
                m.Surface = ItemSurface.Plain;
            }
        }

        /// <summary>A tape measure: P r. Colours: case, tape.</summary>
        private static void TapeMeasure(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.035f), 0.01f, 0.1f);
            Rgba body = a.C(0, "#F1C40F"), tape = a.C(1, "#F4E9B0");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, r, 0f), r * 2f, r * 2f, r * 1.1f, 0.6f, body, 14, u => MathF.Abs(u.Z) < 0.95f && u.X * u.X + u.Y * u.Y < 0.2f ? Black : body);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(r * 1.3f, r * 0.08f, 0f), r * 0.8f, 0.002f, r * 0.7f, tape);
        }

        /// <summary>A torch / flashlight: P l, r. Colours: body, lens ring.</summary>
        private static void Flashlight(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.22f, 0.06f, 0.5f), r = Clampf(a.P("r", 0.016f), 0.006f, 0.05f);
            Rgba body = a.C(0, "#2B2B2B"), ring = a.C(1, "#B8BCC2");
            m.Surface = ItemSurface.Painted;
            Prim.Lathe(m, Xf.Move(-0.04f, 0f, 0f) * Xf.RotZ(-90f), new[] { r, r, r * 1.5f, r * 1.6f }, new[] { 0f, l * 0.68f, l * 0.85f, l }, 14, body,
                new[] { body, body, body, ring });
            m.Surface = ItemSurface.Glass;
            Prim.Disc(m, Xf.Move(-0.04f, 0f, 0f) * Xf.RotZ(-90f), r * 1.45f, l * 1.001f, 14, P3.Up, new Rgba(0.95f, 0.95f, 0.8f));
        }

        /// <summary>A trowel or garden trowel: P l. Colours: blade, handle.</summary>
        private static void Trowel(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f, 0.1f, 0.5f);
            Rgba blade = a.C(0, "#B8BCC2"), handle = a.C(1, "#9C7048");
            Handle(m, -0.04f, l * 0.38f, 0.014f, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(l * 0.38f, 0f, 0f), new P3(l * 0.45f, -0.025f, 0f), 0.005f, 6, blade);
            Prim.Extrude(m, Xf.Move(l * 0.45f, -0.028f, 0f) * Xf.RotX(90f), new[] { 0f, -0.04f, l * 0.45f, -0.005f, l * 0.55f, 0f, l * 0.45f, 0.005f, 0f, 0.04f }, 0.003f, blade, blade);
        }

        /// <summary>A metal file or rasp: P l. Colours: file, handle.</summary>
        private static void MetalFile(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f, 0.08f, 0.5f);
            Rgba file = a.C(0, "#6A6E73"), handle = a.C(1, "#9C7048");
            Handle(m, -0.04f, l * 0.35f, 0.012f, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(l * 0.68f, 0f, 0f), l * 0.65f, 0.018f, 0.005f, file);
        }

        /// <summary>A wood or cold chisel: P l. Colours: blade, handle.</summary>
        private static void Chisel(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.25f, 0.08f, 0.4f);
            Rgba blade = a.C(0, "#B8BCC2"), handle = a.C(1, "#C9963E");
            m.Surface = ItemSurface.Wood;
            Prim.Blob(m, Xf.Move(l * 0.18f, 0f, 0f) * Xf.RotZ(90f), 0.016f, l * 0.24f, 0.016f, 0.7f, 1f, 12, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Extrude(m, Xf.Identity, new[] { l * 0.42f, -0.008f, l, -0.012f, l, 0.0f, l * 0.42f, 0.008f }, 0.006f, blade, blade);
        }

        /// <summary>A cordless drill standing on its battery: P size. Colours: body, grip, chuck.</summary>
        private static void Drill(ItemMesh m, ShapeArgs a)
        {
            float s = Clampf(a.P("size", 1f), 0.5f, 1.6f);
            Rgba body = a.C(0, "#E67E22"), grip = a.C(1, "#2B2B2B"), chuck = a.C(2, "#5E6166");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, 0.025f * s, 0f), 0.09f * s, 0.05f * s, 0.07f * s, 0.3f, grip, 12);
            Prim.RoundBox(m, Xf.Move(0f, 0.11f * s, 0f) * Xf.RotZ(-8f), 0.04f * s, 0.13f * s, 0.04f * s, 0.6f, grip, 12);
            Prim.RoundBox(m, Xf.Move(0.03f * s, 0.2f * s, 0f), 0.17f * s, 0.07f * s, 0.06f * s, 0.6f, body, 14);
            m.Surface = ItemSurface.Metal;
            Prim.Cone(m, Xf.Move(0.115f * s, 0.2f * s, 0f) * Xf.RotZ(-90f), 0.02f * s, 0.012f * s, 0.04f * s, 12, chuck);
            Prim.Rod(m, Xf.Identity, new P3(0.15f * s, 0.2f * s, 0f), new P3(0.2f * s, 0.2f * s, 0f), 0.003f * s, 6, Steel);
        }

        /// <summary>A gas blowtorch or small torch on a canister: P h. Colours: canister, head.</summary>
        private static void Blowtorch(ItemMesh m, ShapeArgs a)
        {
            float h = Clampf(a.P("h", 0.28f), 0.1f, 0.5f);
            Rgba can = a.C(0, "#2E86C1"), head = a.C(1, "#C9A227");
            m.Surface = ItemSurface.Painted;
            Prim.Lathe(m, Xf.Identity, new[] { h * 0.12f, h * 0.14f, h * 0.14f, h * 0.06f }, new[] { 0f, h * 0.05f, h * 0.62f, h * 0.72f }, 16, can);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, h * 0.7f, 0f), h * 0.05f, h * 0.12f, 10, head);
            Prim.Rod(m, Xf.Identity, new P3(0f, h * 0.8f, 0f), new P3(h * 0.25f, h * 0.95f, 0f), h * 0.025f, 8, head);
            m.Flame = (new P3(h * 0.25f, h * 0.95f, 0f), new P3(1f, 0.6f, 0f), 0.07f);
        }

        /// <summary>A paintbrush: P l, w. Colours: bristles, handle, ferrule.</summary>
        private static void Paintbrush(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.24f, 0.06f, 0.5f), w = Clampf(a.P("w", 0.05f), 0.01f, 0.12f);
            Rgba bristle = a.C(0, "#D9C29A"), handle = a.C(1, "#C0392B"), ferrule = a.C(2, "#B8BCC2");
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(l * 0.2f, 0f, 0f), l * 0.5f, w * 0.35f, w * 0.2f, 0.8f, handle, 12);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(l * 0.5f, 0f, 0f), l * 0.12f, w * 0.4f, w, ferrule);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(l * 0.68f, 0f, 0f), l * 0.25f, w * 0.3f, w * 0.95f, bristle);
        }

        /// <summary>A paint roller: P l. Colours: roller, handle, frame.</summary>
        private static void PaintRoller(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.32f, 0.1f, 0.6f);
            Rgba roller = a.C(0, "#F2F0EA"), handle = a.C(1, "#E67E22"), frame = a.C(2, "#B8BCC2");
            Handle(m, -0.04f, l * 0.35f, 0.015f, handle, ItemSurface.Plain);
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(l * 0.35f, 0f, 0f), new P3(l * 0.6f, 0.03f, 0f), new P3(l * 0.75f, 0.03f, 0f), new P3(l * 0.75f, 0.03f, 0.1f) }, new[] { 0.004f }, 6, frame);
            m.Surface = ItemSurface.Fabric;
            Prim.Cylinder(m, Xf.Move(l * 0.75f, 0.03f, 0.02f) * Xf.RotX(90f), 0.025f, 0.18f, 14, roller);
        }

        /// <summary>A spatula or turner: P l. Colours: blade, handle.</summary>
        private static void Spatula(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f, 0.1f, 0.5f);
            Rgba blade = a.C(0, "#2B2B2B"), handle = a.C(1, "#2B2B2B");
            Handle(m, -0.04f, l * 0.6f, 0.01f, handle, ItemSurface.Plain);
            m.Surface = ItemSurface.Plain;
            Prim.Extrude(m, Xf.Move(l * 0.6f, 0f, 0f) * Xf.RotX(90f), new[] { 0f, -0.015f, l * 0.4f, -0.04f, l * 0.42f, 0.04f, 0f, 0.015f }, 0.003f, blade, blade);
        }

        /// <summary>A ladle: P l. Colours: metal.</summary>
        private static void Ladle(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.32f, 0.1f, 0.5f);
            Rgba metal = a.C(0, "#C9CDD2");
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.04f, 0f, 0f), new P3(l * 0.75f, 0f, 0f), new P3(l * 0.82f, -0.04f, 0f) }, new[] { 0.006f }, 6, metal);
            Prim.Vessel(m, Xf.Move(l * 0.88f, -0.075f, 0f), new[] { 0.0001f, 0.03f, 0.042f }, new[] { 0f, 0.008f, 0.03f }, 0.0015f, 16, metal);
        }

        /// <summary>A spoon: P l. Colours: metal.</summary>
        private static void Spoon(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.18f, 0.05f, 0.4f);
            Rgba metal = a.C(0, "#C9CDD2");
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.03f, 0.004f, 0f), new P3(l * 0.62f, 0f, 0f) }, new[] { 0.005f, 0.002f }, 6, metal);
            Prim.Blob(m, Xf.Move(l * 0.78f, 0f, 0f), l * 0.17f, 0.005f, l * 0.11f, 1f, 1f, 12, metal);
        }

        /// <summary>A table fork: P l. Colours: metal.</summary>
        private static void Fork(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.19f, 0.05f, 0.4f);
            Rgba metal = a.C(0, "#C9CDD2");
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.03f, 0.004f, 0f), new P3(l * 0.6f, 0f, 0f) }, new[] { 0.005f, 0.002f }, 6, metal);
            Prim.Box(m, Xf.Move(l * 0.65f, 0f, 0f), l * 0.1f, 0.003f, l * 0.13f, metal);
            for (int i = 0; i < 4; i++)
                Prim.Box(m, Xf.Move(l * 0.82f, 0f, -l * 0.055f + i * l * 0.037f), l * 0.26f, 0.0025f, l * 0.018f, metal);
        }

        /// <summary>A balloon whisk: P l. Colours: wires, handle.</summary>
        private static void Whisk(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.28f, 0.1f, 0.5f);
            Rgba wire = a.C(0, "#C9CDD2"), handle = a.C(1, "#B8BCC2");
            Handle(m, -0.04f, l * 0.4f, 0.011f, handle, ItemSurface.Metal);
            m.Surface = ItemSurface.Metal;
            for (int k = 0; k < 4; k++)
                Prim.Torus(m, Xf.Move(l * 0.68f, 0f, 0f) * Xf.RotX(k * 45f) * Xf.Scale(1f, 1f, 0.35f) * Xf.RotX(90f), l * 0.28f, 0.0018f, 22, 4, wire);
        }

        /// <summary>A rolling pin: P l. Colours: wood.</summary>
        private static void RollingPin(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.42f, 0.15f, 0.6f);
            Rgba wood = a.C(0, "#D9B98A");
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(-0.09f, 0f, 0f), new P3(l - 0.09f, 0f, 0f), 0.012f, 10, wood);
            Prim.Rod(m, Xf.Identity, new P3(0.02f, 0f, 0f), new P3(l - 0.2f, 0f, 0f), 0.028f, 16, wood);
        }

        /// <summary>A hand can opener: P l. Colours: steel, grips.</summary>
        private static void CanOpener(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.18f, 0.06f, 0.3f);
            Rgba steel = a.C(0, "#C9CDD2"), grip = a.C(1, "#C0392B");
            m.Surface = ItemSurface.Plain;
            foreach (float s in new[] { -1f, 1f })
                Prim.RoundBox(m, Xf.Move(l * 0.3f, s * 0.012f, 0f), l * 0.6f, 0.014f, 0.012f, 0.6f, grip, 10);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(l * 0.75f, 0f, -0.01f) * Xf.RotX(90f), 0.016f, 0.022f, 14, steel);
            Prim.Box(m, Xf.Move(l * 0.75f, 0.025f, 0f) * Xf.RotZ(20f), 0.04f, 0.008f, 0.008f, steel);
        }

        /// <summary>A sewing needle and thread: P l. Colours: needle, thread.</summary>
        private static void Needle(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.06f, 0.02f, 0.2f);
            Rgba needle = a.C(0, "#D9DCE0"), thread = a.C(1, "#C0392B");
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0f, 0f, 0f), new P3(l, 0f, 0f) }, new[] { l * 0.02f, l * 0.002f }, 6, needle);
            m.Surface = ItemSurface.Fabric;
            var path = new P3[10];
            for (int i = 0; i < 10; i++) path[i] = new P3(-i * l * 0.1f, MathF.Sin(i * 0.9f) * l * 0.15f, MathF.Cos(i * 0.9f) * l * 0.15f - l * 0.15f);
            Prim.Tube(m, Xf.Identity, path, new[] { l * 0.01f }, 4, thread);
        }

        /// <summary>A fishing rod with reel: P l. Colours: rod, grip, reel.</summary>
        private static void FishingRod(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.6f);
            Rgba rod = a.C(0, "#2B2B2B"), grip = a.C(1, "#8E5A34"), reel = a.C(2, "#B8BCC2");
            m.Surface = ItemSurface.Fabric;
            Prim.Rod(m, Xf.Identity, new P3(-0.1f, 0f, 0f), new P3(0.25f, 0f, 0f), 0.014f, 10, grip);
            m.Surface = ItemSurface.Painted;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0.25f, 0f, 0f), new P3(l, 0f, 0f) }, new[] { 0.009f, 0.002f }, 8, rod);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0.12f, -0.05f, -0.02f) * Xf.RotX(90f), 0.03f, 0.04f, 14, reel);
            Prim.Rod(m, Xf.Identity, new P3(0.12f, -0.02f, 0f), new P3(0.12f, -0.03f, 0f), 0.004f, 6, reel);
        }

        /// <summary>A broom: P l. Colours: bristles, handle, head.</summary>
        private static void Broom(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.3f);
            Rgba bristle = a.C(0, "#D9B65A"), handle = a.C(1, "#B08A5A"), head = a.C(2, "#C0392B");
            Handle(m, 0f, l * 0.88f, 0.013f, handle);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(l * 0.88f, 0f, 0f), 0.03f, 0.04f, 0.28f, head);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(l * 0.94f, -0.005f, 0f), 0.1f, 0.03f, 0.27f, bristle);
        }

        /// <summary>A mop: P l. Colours: strands, handle.</summary>
        private static void Mop(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.3f);
            Rgba strand = a.C(0, "#E8E2D4"), handle = a.C(1, "#2E86C1");
            Handle(m, 0f, l * 0.85f, 0.013f, handle, ItemSurface.Plain);
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * MathF.PI / 6f;
                Prim.Tube(m, Xf.Identity, new[] { new P3(l * 0.85f, 0f, 0f), new P3(l * 0.93f, MathF.Cos(ang) * 0.08f, MathF.Sin(ang) * 0.08f), new P3(l * 1.02f, MathF.Cos(ang) * 0.13f, MathF.Sin(ang) * 0.13f) }, new[] { 0.016f }, 5, strand);
            }
        }

        /// <summary>Bolt cutters: P l. Colours: jaws, handles.</summary>
        private static void BoltCutters(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.2f, 1f);
            Rgba jaw = a.C(0, "#4A4D52"), grip = a.C(1, "#C0392B");
            foreach (float s in new[] { -1f, 1f })
            {
                m.Surface = ItemSurface.Rubber;
                Prim.Rod(m, Xf.Identity, new P3(-0.06f, s * 0.04f, 0f), new P3(l * 0.3f, s * 0.03f, 0f), 0.012f, 8, grip);
                m.Surface = ItemSurface.Metal;
                Prim.Rod(m, Xf.Identity, new P3(l * 0.3f, s * 0.03f, 0f), new P3(l * 0.8f, s * 0.01f, 0f), 0.009f, 8, jaw);
                Prim.Extrude(m, Xf.Move(l * 0.8f, 0f, s * 0.004f), new[] { 0f, s * 0.02f, l * 0.2f, s * 0.002f, 0f, -s * 0.004f }, 0.008f, jaw, jaw);
            }
        }

        /// <summary>Garden shears or loppers: P l. Colours: blades, handles.</summary>
        private static void Shears(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.5f, 0.15f, 1f);
            Rgba blade = a.C(0, "#B8BCC2"), handle = a.C(1, "#3E7B3A");
            foreach (float s in new[] { -1f, 1f })
            {
                m.Surface = ItemSurface.Plain;
                Prim.Rod(m, Xf.Identity, new P3(-0.04f, s * 0.035f, 0f), new P3(l * 0.55f, s * 0.008f, 0f), 0.011f, 8, handle);
                m.Surface = ItemSurface.Metal;
                Prim.Extrude(m, Xf.Move(l * 0.55f, 0f, s * 0.003f), new[] { 0f, s * 0.02f, l * 0.45f, s * 0.004f, l * 0.42f, -s * 0.004f, 0f, -s * 0.006f }, 0.004f, blade, blade);
            }
        }

        /// <summary>A sickle: P l. Colours: blade, handle.</summary>
        private static void Sickle(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.45f, 0.15f, 0.8f);
            Rgba blade = a.C(0, "#8A8F96"), handle = a.C(1, "#9C7048");
            Handle(m, -0.04f, l * 0.3f, 0.014f, handle);
            m.Surface = ItemSurface.Metal;
            var outline = new System.Collections.Generic.List<float>();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f, ang = MathF.PI * (0.05f + 0.95f * t);
                outline.Add(l * 0.55f + MathF.Cos(ang) * l * 0.25f * -1f + l * 0f);
                outline.Add(-MathF.Sin(ang) * l * 0.25f);
            }
            for (int i = 10; i >= 0; i--)
            {
                float t = i / 10f, ang = MathF.PI * (0.05f + 0.95f * t);
                outline.Add(l * 0.55f - MathF.Cos(ang) * l * 0.2f);
                outline.Add(-MathF.Sin(ang) * l * 0.2f);
            }
            Prim.Extrude(m, Xf.Identity, outline.ToArray(), 0.003f, blade, blade);
        }

        /// <summary>A scythe: P l. Colours: blade, snath.</summary>
        private static void Scythe(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.6f);
            Rgba blade = a.C(0, "#8A8F96"), wood = a.C(1, "#9C7048");
            Handle(m, -0.05f, l * 0.95f, 0.016f, wood);
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(l * 0.45f, 0f, 0f), new P3(l * 0.45f, 0.12f, 0f), 0.012f, 8, wood);
            m.Surface = ItemSurface.Metal;
            // Outline y becomes −Z after the turn: the blade sweeps out sideways from the end of the snath.
            Prim.Extrude(m, Xf.Move(l * 0.95f, 0f, 0f) * Xf.RotX(90f), new[] { 0.03f, 0f, -0.04f, 0.2f, -0.16f, 0.5f, -0.24f, 0.62f, -0.15f, 0.48f, -0.06f, 0.24f, -0.03f, 0f }, 0.004f, blade, blade);
        }

        /// <summary>A folding multitool (pliers head open): P l. Colours: steel.</summary>
        private static void Multitool(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.15f, 0.05f, 0.25f);
            Rgba steel = a.C(0, "#B8BCC2");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(l * 0.3f, 0f, 0f), l * 0.6f, l * 0.18f, l * 0.12f, 0.3f, steel, 12);
            Prim.Extrude(m, Xf.Move(l * 0.6f, 0f, 0f), new[] { 0f, -l * 0.07f, l * 0.35f, -l * 0.01f, l * 0.35f, l * 0.01f, 0f, l * 0.07f }, l * 0.08f, steel, steel);
            Prim.Extrude(m, Xf.Move(l * 0.25f, l * 0.08f, 0f) * Xf.RotZ(30f), new[] { 0f, 0f, l * 0.35f, 0f, l * 0.3f, l * 0.06f, 0f, l * 0.04f }, l * 0.02f, steel, steel);
        }

        /// <summary>A soldering iron: P l. Colours: handle, tip.</summary>
        private static void SolderingIron(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.24f, 0.1f, 0.4f);
            Rgba handle = a.C(0, "#2E86C1"), tip = a.C(1, "#8A8F96");
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(l * 0.2f, 0f, 0f) * Xf.RotZ(90f), 0.014f, l * 0.3f, 0.014f, 0.8f, 1f, 12, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(l * 0.48f, 0f, 0f), new P3(l, 0f, 0f) }, new[] { 0.006f, 0.0015f }, 8, tip);
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.04f, 0f, 0f), new P3(-0.1f, -0.03f, 0.02f), new P3(-0.14f, -0.06f, 0.06f) }, new[] { 0.003f }, 5, Black);
        }

        /// <summary>A scissor car jack: P w. Colours: body.</summary>
        private static void CarJack(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.36f), 0.15f, 0.6f);
            Rgba body = a.C(0, "#C0392B");
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, 0.01f, 0f), w, 0.02f, 0.08f, body);
            Prim.Box(m, Xf.Move(0f, 0.11f, 0f), w * 0.35f, 0.02f, 0.06f, body);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Box(m, Xf.Move(s * w * 0.2f, 0.035f, 0f) * Xf.RotZ(s * 25f), w * 0.42f, 0.015f, 0.05f, body);
                Prim.Box(m, Xf.Move(s * w * 0.2f, 0.085f, 0f) * Xf.RotZ(-s * 25f), w * 0.42f, 0.015f, 0.05f, body);
            }
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.55f, 0.06f, 0f), new P3(w * 0.5f, 0.06f, 0f), 0.006f, 8, Steel);
        }

        /// <summary>A cross or L-shaped lug wrench: P l. Colours: steel.</summary>
        private static void LugWrench(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.4f, 0.15f, 0.7f);
            Rgba steel = a.C(0, "#2E2F33");
            m.Surface = ItemSurface.Painted;
            Prim.Rod(m, Xf.Identity, new P3(-0.05f, 0f, 0f), new P3(l * 0.9f, 0f, 0f), 0.009f, 8, steel);
            Prim.Rod(m, Xf.Identity, new P3(l * 0.9f, 0f, 0f), new P3(l * 0.9f, -0.12f, 0f), 0.009f, 8, steel);
            Prim.Cylinder(m, Xf.Move(l * 0.9f, -0.16f, 0f), 0.016f, 0.045f, 8, steel);
        }

        /// <summary>A funnel: P r. Colours: body.</summary>
        private static void Funnel(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.07f), 0.02f, 0.2f);
            Rgba body = a.C(0, "#F1C40F");
            m.Surface = ItemSurface.Plain;
            Prim.Vessel(m, Xf.Identity, new[] { r * 0.15f, r * 0.15f, r * 0.25f, r, r }, new[] { 0f, r * 0.8f, r * 1.0f, r * 1.75f, r * 1.85f }, r * 0.03f, 18, body, null, false);
        }

        /// <summary>A coiled garden or siphon hose: P r, turns. Colours: hose, fitting.</summary>
        private static void HoseCoil(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.15f), 0.03f, 0.4f);
            int turns = (int)Clampf(a.P("turns", 4f), 1f, 8f);
            Rgba hose = a.C(0, "#3E7B3A"), fit = a.C(1, "#C9A227");
            m.Surface = ItemSurface.Rubber;
            var path = new P3[turns * 16 + 1];
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / 16f * 2f * MathF.PI;
                path[i] = new P3(MathF.Cos(t) * r, r * 0.05f + i * r * 0.08f / 16f, MathF.Sin(t) * r);
            }
            Prim.Tube(m, Xf.Identity, path, new[] { r * 0.07f }, 7, hose);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(path[path.Length - 1]) * Xf.RotX(90f), r * 0.09f, r * 0.12f, 10, fit);
        }

        /// <summary>A watering can: P h. Colours: body, rose.</summary>
        private static void WateringCan(ItemMesh m, ShapeArgs a)
        {
            float h = Clampf(a.P("h", 0.26f), 0.1f, 0.5f);
            Rgba body = a.C(0, "#3E7B3A"), rose = a.C(1, "#C9CDD2");
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { h * 0.38f, h * 0.4f, h * 0.36f, h * 0.15f }, new[] { 0f, h * 0.05f, h * 0.7f, h * 0.78f }, 20, body);
            Prim.Tube(m, Xf.Identity, new[] { new P3(h * 0.3f, h * 0.15f, 0f), new P3(h * 0.7f, h * 0.55f, 0f), new P3(h * 0.95f, h * 0.85f, 0f) }, new[] { h * 0.05f, h * 0.035f, h * 0.03f }, 8, body);
            Prim.Torus(m, Xf.Move(-h * 0.1f, h * 0.75f, 0f) * Xf.RotX(-90f), h * 0.25f, h * 0.025f, 14, 6, body, 180f);
            Prim.Cone(m, Xf.Move(h * 0.95f, h * 0.85f, 0f) * Xf.RotZ(-45f), h * 0.03f, h * 0.07f, h * 0.06f, 12, rose);
        }

        /// <summary>A wooden torch with a wrapped head: P l, lit (flag). Colours: stick, wrap, flame.</summary>
        private static void StickTorch(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.55f, 0.2f, 1f);
            Rgba stick = a.C(0, "#7A5634"), wrap = a.C(1, "#3A2E24"), flame = a.C(2, "#F39C12");
            Handle(m, -0.08f, l * 0.85f, 0.018f, stick);
            m.Surface = ItemSurface.Fabric;
            Prim.Blob(m, Xf.Move(l * 0.9f, 0f, 0f) * Xf.RotZ(90f), 0.045f, 0.1f, 0.045f, 0.7f, 1f, 12, wrap);
            m.Flame = (new P3(l * 0.93f, 0f, 0f), P3.Zero, 0.2f);
            if (a.P("lit", 0f) > 0f)
            {
                m.Surface = ItemSurface.Liquid;
                Prim.Blob(m, Xf.Move(l + 0.05f, 0f, 0f) * Xf.RotZ(-90f), 0.04f, 0.09f, 0.04f, 1f, 1f, 12, flame);
            }
        }

        /// <summary>A magnifying glass: P l. Colours: frame, handle.</summary>
        private static void Magnifier(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.22f, 0.08f, 0.4f);
            Rgba frame = a.C(0, "#C9A227"), handle = a.C(1, "#3B2A1E");
            Handle(m, -0.04f, l * 0.5f, 0.012f, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(l * 0.5f + 0.05f, 0f, 0f) * Xf.RotX(90f), 0.05f, 0.005f, 22, 6, frame);
            m.Surface = ItemSurface.Glass;
            Prim.Cylinder(m, Xf.Move(l * 0.5f + 0.05f, 0f, -0.002f) * Xf.RotX(90f), 0.048f, 0.004f, 20, new Rgba(0.85f, 0.92f, 0.95f));
        }

        /// <summary>A spirit level: P l. Colours: body, vial.</summary>
        private static void SpiritLevel(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.15f, 1.2f);
            Rgba body = a.C(0, "#F1C40F"), vial = a.C(1, "#7FD46B");
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(l * 0.4f, 0f, 0f), l, 0.06f, 0.025f, body);
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(l * 0.4f, 0f, 0.0128f), l * 0.08f, 0.018f, 0.002f, vial);
        }

        /// <summary>A C-clamp or bar clamp: P size. Colours: frame, screw.</summary>
        private static void Clamp(ItemMesh m, ShapeArgs a)
        {
            float s = Clampf(a.P("size", 1f), 0.5f, 2f);
            Rgba frame = a.C(0, "#C0392B"), screw = a.C(1, "#B8BCC2");
            m.Surface = ItemSurface.Painted;
            Prim.Torus(m, Xf.Move(0f, 0.09f * s, 0f) * Xf.RotX(90f), 0.07f * s, 0.012f * s, 16, 6, frame, 270f);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0f, 0f, 0f), new P3(0f, 0.12f * s, 0f), 0.006f * s, 8, screw);
            Prim.Rod(m, Xf.Identity, new P3(-0.03f * s, 0f, 0f), new P3(0.03f * s, 0f, 0f), 0.004f * s, 6, screw);
        }

        /// <summary>A staple gun: P size. Colours: body, grip.</summary>
        private static void StapleGun(ItemMesh m, ShapeArgs a)
        {
            float s = Clampf(a.P("size", 1f), 0.5f, 1.5f);
            Rgba body = a.C(0, "#B8BCC2"), grip = a.C(1, "#2B2B2B");
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.03f * s, 0f), 0.18f * s, 0.06f * s, 0.035f * s, body);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(-0.02f * s, 0.085f * s, 0f) * Xf.RotZ(-8f), 0.16f * s, 0.022f * s, 0.03f * s, grip);
        }

        /// <summary>Kitchen or grill tongs: P l. Colours: metal, grips.</summary>
        private static void Tongs(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f, 0.1f, 0.5f);
            Rgba metal = a.C(0, "#C9CDD2"), grip = a.C(1, "#2B2B2B");
            m.Surface = ItemSurface.Metal;
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Box(m, Xf.Move(l * 0.5f, s * 0.018f, 0f) * Xf.RotZ(-s * 3f), l, 0.003f, 0.02f, metal);
                m.Surface = ItemSurface.Rubber;
                Prim.Box(m, Xf.Move(l * 0.15f, s * 0.022f, 0f), l * 0.3f, 0.006f, 0.022f, grip);
                m.Surface = ItemSurface.Metal;
            }
        }

        /// <summary>A box grater: P h. Colours: steel, handle.</summary>
        private static void Grater(ItemMesh m, ShapeArgs a)
        {
            float h = Clampf(a.P("h", 0.22f), 0.08f, 0.4f);
            Rgba steel = a.C(0, "#C9CDD2"), handle = a.C(1, "#2B2B2B");
            m.Surface = ItemSurface.Metal;
            Prim.Vessel(m, Xf.Identity, new[] { h * 0.42f, h * 0.3f }, new[] { 0f, h }, h * 0.01f, 4, steel, null, false);
            m.Surface = ItemSurface.Plain;
            Prim.Torus(m, Xf.Move(0f, h * 0.99f, 0f) * Xf.Scale(1f, 0.45f, 1f) * Xf.RotX(-90f), h * 0.29f, h * 0.02f, 12, 6, handle, 180f);
        }

        /// <summary>A vegetable peeler: P l. Colours: blade, handle.</summary>
        private static void Peeler(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.17f, 0.06f, 0.3f);
            Rgba blade = a.C(0, "#C9CDD2"), handle = a.C(1, "#2B2B2B");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(l * 0.25f, 0f, 0f), l * 0.6f, 0.02f, 0.015f, 0.7f, handle, 10);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(l * 0.72f, 0f, 0f) * Xf.Scale(1.4f, 1f, 1f) * Xf.RotX(90f), 0.022f, 0.003f, 14, 5, blade);
        }

        /// <summary>A whetstone (sharpening stone): P l. Colours: stone, base.</summary>
        private static void Whetstone(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.18f, 0.06f, 0.3f);
            Rgba stone = a.C(0, "#6A6E73"), stone2 = a.C(1, "#B05A3A");
            m.Surface = ItemSurface.Stone;
            Prim.Box6(m, Xf.Move(l * 0.4f, 0.012f, 0f), l, 0.024f, l * 0.32f, stone, stone, stone, stone2, stone, stone);
        }

        /// <summary>An awl or ice pick: P l. Colours: spike, handle.</summary>
        private static void Awl(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.2f, 0.06f, 0.35f);
            Rgba spike = a.C(0, "#C9CDD2"), handle = a.C(1, "#9C7048");
            m.Surface = ItemSurface.Wood;
            Prim.Blob(m, Xf.Move(l * 0.15f, 0f, 0f) * Xf.RotZ(90f), 0.016f, l * 0.22f, 0.016f, 0.9f, 1f, 12, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(l * 0.36f, 0f, 0f), new P3(l, 0f, 0f) }, new[] { 0.003f, 0.0005f }, 6, spike);
        }
    }
}
