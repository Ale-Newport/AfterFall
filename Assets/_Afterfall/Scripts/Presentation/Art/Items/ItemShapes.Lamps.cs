using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Lamps set down like furniture and lit from the settlement's grid (<c>FurnitureRules.Lamp</c>): a floor lamp, post
    /// lamps and a garden globe, a bollard, and a builder's twin-headed work light on a tripod. Real sizes in metres,
    /// standing on y = 0, centred, the front towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterLamps()
        {
            const string g = "furniture";
            Add(g, "floor_lamp", ItemPose.Upright, FloorLamp);
            Add(g, "post_lamp", ItemPose.Upright, PostLamp);
            Add(g, "work_light", ItemPose.Upright, WorkLight);
        }

        /// <summary>A floor lamp, P h high: a weighted round foot, a slim stem and a drum shade of cloth over a bulb.</summary>
        private static void FloorLamp(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 1.6f);
            Rgba shade = a.C(0, "#E8DCC0"), metal = a.C(1, "#3A3A3C");
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { 0.15f, 0.15f, 0.12f, 0.03f, 0.012f }, new[] { 0f, 0.015f, 0.035f, 0.05f, 0.06f }, 24, metal);
            Prim.Cylinder(m, Xf.Move(0f, 0.05f, 0f), 0.011f, h - 0.3f, 10, metal);
            Prim.Cylinder(m, Xf.Move(0f, h - 0.3f, 0f), 0.02f, 0.06f, 10, metal.Lighter(0.2f));
            m.Surface = ItemSurface.Glass;
            Prim.Sphere(m, Xf.Move(0f, h - 0.2f, 0f), 0.035f, Hx("#FFF4D8"), 12);
            m.Surface = ItemSurface.Fabric;
            // A drum shade, open at both ends, a little wider at the foot.
            Prim.Lathe(m, Xf.Identity, new[] { 0.2f, 0.2f, 0.16f, 0.16f }, new[] { h - 0.3f, h - 0.29f, h - 0.01f, h }, 28, shade, null, false, false);
            Prim.Lathe(m, Xf.Identity, new[] { 0.157f, 0.157f, 0.197f, 0.197f }, new[] { h, h - 0.01f, h - 0.29f, h - 0.3f }, 28, shade.Darker(0.25f), null, false, false);
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(0f, h - 0.27f, 0f), new P3(s * 0.155f, h - 0.04f, 0f), 0.004f, 6, metal);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// An outdoor lamp, P h high. P kind: 0 a black lantern of four glass sides on a fluted post; 1 a white globe on a
        /// tall grey post; 2 an oval glass globe on a short garden post; 3 a squat steel bollard with a lit band.
        /// </summary>
        private static void PostLamp(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 2.2f);
            int kind = (int)a.P("kind", 0f);
            Rgba post = a.C(0, "#2A2A2C"), glass = a.C(1, "#F4E8C0");
            m.Surface = ItemSurface.Metal;
            if (kind == 3)
            {
                Prim.Cylinder(m, Xf.Identity, 0.09f, h - 0.12f, 20, post);
                m.Surface = ItemSurface.Glass;
                Prim.Cylinder(m, Xf.Move(0f, h - 0.12f, 0f), 0.085f, 0.08f, 20, glass);
                m.Surface = ItemSurface.Metal;
                Prim.Lathe(m, Xf.Identity, new[] { 0.095f, 0.095f, 0.06f, 0.001f }, new[] { h - 0.04f, h - 0.02f, h - 0.005f, h }, 20, post.Lighter(0.1f));
                m.Surface = ItemSurface.Plain;
                return;
            }
            float globe = kind == 0 ? 0.42f : kind == 1 ? 0.34f : 0.36f;
            float top = h - globe;
            // The foot and the post.
            Prim.Lathe(m, Xf.Identity, new[] { 0.14f, 0.14f, 0.1f, 0.06f, 0.05f }, new[] { 0f, 0.05f, 0.12f, 0.3f, 0.32f }, 16, post.Darker(0.1f));
            if (kind == 0)
                for (int f = 0; f < 8; f++)
                {
                    float t = f * (float)Math.PI / 4f;
                    Prim.Box(m, Xf.Move((float)Math.Sin(t) * 0.045f, 0.32f + (top - 0.32f) * 0.5f, (float)Math.Cos(t) * 0.045f) * Xf.RotY(f * 45f), 0.012f, top - 0.32f, 0.012f, post.Lighter(0.06f));
                }
            Prim.Cylinder(m, Xf.Move(0f, 0.3f, 0f), kind == 2 ? 0.03f : 0.045f, top - 0.3f, 12, post);
            if (kind == 0)
            {
                // A lantern: a frame of four glazed sides under a pointed cap.
                Prim.Box(m, Xf.Move(0f, top + 0.02f, 0f), 0.22f, 0.04f, 0.22f, post);
                m.Surface = ItemSurface.Glass;
                Prim.Box(m, Xf.Move(0f, top + 0.18f, 0f), 0.18f, 0.28f, 0.18f, glass);
                m.Surface = ItemSurface.Metal;
                foreach (float sx in Sides)
                    foreach (float sz in Sides) Prim.Box(m, Xf.Move(sx * 0.095f, top + 0.18f, sz * 0.095f), 0.02f, 0.3f, 0.02f, post);
                Prim.Cone(m, Xf.Move(0f, top + 0.32f, 0f), 0.17f, 0.02f, globe - 0.32f, 4, post);
                m.Surface = ItemSurface.Plain;
                return;
            }
            // A globe in a collar.
            Prim.Cylinder(m, Xf.Move(0f, top, 0f), 0.07f, 0.04f, 16, post.Lighter(0.08f));
            m.Surface = ItemSurface.Glass;
            if (kind == 1) Prim.Sphere(m, Xf.Move(0f, top + 0.04f + 0.15f, 0f), 0.15f, glass, 20);
            else Prim.Ellipsoid(m, Xf.Move(0f, top + 0.04f + 0.16f, 0f), 0.11f, 0.16f, 0.11f, glass, 18);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, h - 0.02f, 0f), 0.025f, 0.02f, 10, post);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A builder's work light: a yellow tripod with a crossbar carrying two caged halogen heads, a cable coiled at its foot.</summary>
        private static void WorkLight(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 1.8f), w = a.P("w", 0.7f);
            Rgba frame = a.C(0, "#E8B830"), head = a.C(1, "#2A2A2C");
            m.Surface = ItemSurface.Painted;
            P3 hub = new P3(0f, 0.75f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float t = i * 120f * (float)Math.PI / 180f;
                Prim.Rod(m, Xf.Identity, hub, new P3((float)Math.Sin(t) * w * 0.48f, 0f, (float)Math.Cos(t) * w * 0.48f), 0.012f, 8, frame);
            }
            Prim.Cylinder(m, Xf.Move(0f, 0.7f, 0f), 0.02f, h - 0.95f, 10, frame.Darker(0.1f));
            float bar = h - 0.22f;
            Prim.Rod(m, Xf.Identity, new P3(-0.28f, bar, 0f), new P3(0.28f, bar, 0f), 0.014f, 8, frame);
            foreach (float s in Sides)
            {
                float x = s * 0.18f;
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(x, bar + 0.12f, 0.01f) * Xf.RotX(-15f), 0.24f, 0.18f, 0.1f, head);
                m.Surface = ItemSurface.Glass;
                Prim.Box(m, Xf.Move(x, bar + 0.125f, 0.065f) * Xf.RotX(-15f), 0.2f, 0.14f, 0.004f, Hx("#FFF2C8"));
                m.Surface = ItemSurface.Metal;
                for (int g = 0; g < 4; g++)
                    Prim.Box(m, Xf.Move(x - 0.075f + g * 0.05f, bar + 0.125f, 0.075f) * Xf.RotX(-15f), 0.006f, 0.16f, 0.006f, head);
                Prim.Box(m, Xf.Move(x, bar + 0.04f, 0f), 0.02f, 0.06f, 0.02f, head);
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Torus(m, Xf.Move(0.12f, 0.02f, 0.12f), 0.09f, 0.008f, 18, 6, Hx("#1E1E20"));
            Prim.Torus(m, Xf.Move(0.12f, 0.036f, 0.12f), 0.085f, 0.008f, 18, 6, Hx("#1E1E20"));
            m.Surface = ItemSurface.Plain;
        }
    }
}
