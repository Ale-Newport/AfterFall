using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Containers and cookware: bottles, cans, jars, cartons, boxes, packets, jugs, cups, bowls, pots, pans,
    /// kettles, buckets, canteens and tins. Colour 0 is the body, 1 the label or band, 2 the cap or lid,
    /// 3 the contents (liquid seen through glass, food in a bowl).
    /// </summary>
    public static partial class ItemShapes
    {
        /// <summary>A lathe profile built point by point; <see cref="Crease"/> starts a sharp edge (and a colour change).</summary>
        internal sealed class Profile
        {
            public readonly List<float> R = new List<float>();
            public readonly List<float> Y = new List<float>();
            public readonly List<Rgba> C = new List<Rgba>();

            public Profile At(float r, float y, Rgba c)
            {
                R.Add(r);
                Y.Add(y);
                C.Add(c);
                return this;
            }

            /// <summary>Repeats the last point with a new colour: a sharp edge where the colour changes.</summary>
            public Profile Crease(Rgba c) => At(R[R.Count - 1], Y[Y.Count - 1], c);

            public void Lathe(ItemMesh m, Xf xf, int segs, bool capBottom = true, bool capTop = true) =>
                Prim.Lathe(m, xf, R.ToArray(), Y.ToArray(), segs, C[0], C.ToArray(), capBottom, capTop);
        }

        /// <summary>An open sleeve (a label around a bottle or can) from <paramref name="y0"/> to <paramref name="y1"/>.</summary>
        internal static void Sleeve(ItemMesh m, Xf xf, float r, float y0, float y1, Rgba c, ItemSurface surface = ItemSurface.Matte, int segs = 20)
        {
            m.Surface = surface;
            Prim.Lathe(m, xf, new[] { r, r }, new[] { y0, y1 }, segs, c, null, false, false);
        }

        private static void RegisterContainers()
        {
            const string g = "containers";
            Add(g, "bottle", ItemPose.Upright, Bottle);
            Add(g, "can", ItemPose.Upright, Can);
            Add(g, "drink_can", ItemPose.Upright, DrinkCan);
            Add(g, "jar", ItemPose.Upright, Jar);
            Add(g, "carton", ItemPose.Upright, Carton);
            Add(g, "box", ItemPose.Upright, Box);
            Add(g, "packet", ItemPose.Upright, Packet);
            Add(g, "sack", ItemPose.Upright, Sack);
            Add(g, "tube", ItemPose.Flat, SqueezeTube);
            Add(g, "spray_can", ItemPose.Upright, SprayCan);
            Add(g, "jug", ItemPose.Upright, Jug);
            Add(g, "mug", ItemPose.Upright, Mug);
            Add(g, "cup", ItemPose.Upright, Cup);
            Add(g, "glass", ItemPose.Upright, DrinkingGlass);
            Add(g, "bowl", ItemPose.Upright, Bowl);
            Add(g, "plate", ItemPose.Upright, Plate);
            Add(g, "pot", ItemPose.Upright, Pot);
            Add(g, "pan", ItemPose.Handled, Pan, 38f);
            Add(g, "kettle", ItemPose.Upright, Kettle);
            Add(g, "bucket", ItemPose.Upright, Bucket);
            Add(g, "canteen", ItemPose.Upright, Canteen);
            Add(g, "thermos", ItemPose.Upright, Thermos);
            Add(g, "flask", ItemPose.Upright, HipFlask);
            Add(g, "tin", ItemPose.Upright, Tin);
            Add(g, "tray", ItemPose.Flat, Tray);
            Add(g, "fuel_can", ItemPose.Upright, FuelCan);
            Add(g, "crate", ItemPose.Upright, Crate);
        }

        /// <summary>
        /// A bottle: P h (height), r (radius), neck (neck radius / r), shoulder (where it narrows, 0..1),
        /// glass (1 = glass, liquid seen inside), fill (0..1), label (0 = none). Colours: body, label, cap, liquid.
        /// </summary>
        private static void Bottle(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.24f), r = a.P("r", 0.034f), rn = r * a.P("neck", 0.36f), sh = a.P("shoulder", 0.62f);
            bool glass = a.Flag("glass");
            Rgba body = a.C(0, glass ? "#6E8F6A" : "#D9E6EE"), label = a.C(1, "#C8443A"), cap = a.C(2, "#D9D9D9"), liquid = a.C(3, "#9CC4E4");
            float yNeck = h * Math.Min(0.92f, sh + 0.18f), yTop = h * 0.93f;
            var p = new Profile()
                .At(r * 0.9f, 0f, body).At(r, h * 0.03f, body).At(r, h * sh, body)
                .At(r * 0.82f, h * (sh + 0.06f), body).At(rn * 1.25f, yNeck - h * 0.04f, body).At(rn, yNeck, body).At(rn, yTop, body);
            m.Surface = glass ? ItemSurface.Glass : ItemSurface.Plain;
            p.Lathe(m, Xf.Identity, 20);
            if (glass && a.P("fill", 0.75f) > 0f)
            {
                float fill = Math.Min(h * sh, h * a.P("fill", 0.75f));
                m.Surface = ItemSurface.Liquid;
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.84f, r * 0.9f, r * 0.9f }, new[] { h * 0.02f, h * 0.05f, fill }, 18, liquid);
            }
            if (a.P("label", 1f) > 0f) Sleeve(m, Xf.Identity, r * 1.008f, h * 0.2f, h * Math.Min(sh, 0.58f), label);
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Identity * Xf.Move(0f, yTop - h * 0.02f, 0f), rn * 1.18f, h * 0.09f, 14, cap);
        }

        /// <summary>A food can: P h, r. Colours: metal, label, lid. Flag ring (1 = pull ring on the lid).</summary>
        private static void Can(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.11f), r = a.P("r", 0.037f);
            Rgba metal = a.C(0, "#B8BCC2"), label = a.C(1, "#C0392B"), lid = a.C(2, "#C9CDD2");
            m.Surface = ItemSurface.Metal;
            new Profile().At(r * 0.94f, 0f, metal).At(r, h * 0.04f, metal).At(r, h * 0.96f, metal).At(r * 0.94f, h, lid).Crease(lid).At(0.0001f, h * 0.985f, lid)
                .Lathe(m, Xf.Identity, 22, true, false);
            Sleeve(m, Xf.Identity, r * 1.012f, h * 0.1f, h * 0.9f, label, ItemSurface.Matte, 22);
            if (a.Flag("ring"))
            {
                m.Surface = ItemSurface.Metal;
                Prim.Torus(m, Xf.Move(r * 0.35f, h * 0.99f, 0f), r * 0.22f, r * 0.04f, 12, 5, lid);
            }
        }

        /// <summary>A drinks can, taller with a tapered top. Colours: body, band, top.</summary>
        private static void DrinkCan(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.122f), r = a.P("r", 0.033f);
            Rgba body = a.C(0, "#C0392B"), band = a.C(1, "#F2F2F2"), top = a.C(2, "#C9CDD2");
            m.Surface = ItemSurface.Painted;
            new Profile().At(r * 0.8f, 0f, top).At(r, h * 0.05f, top).Crease(body).At(r, h * 0.42f, body).Crease(band).At(r, h * 0.58f, band).Crease(body)
                .At(r, h * 0.86f, body).Crease(top).At(r * 0.82f, h * 0.97f, top).At(r * 0.82f, h, top)
                .Lathe(m, Xf.Identity, 22);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(r * 0.3f, h * 1.003f, 0f), r * 0.2f, r * 0.035f, 10, 4, top);
        }

        /// <summary>A glass jar with a screw lid: P h, r, fill. Colours: contents, lid, label, glass tint.</summary>
        private static void Jar(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.12f), r = a.P("r", 0.042f);
            Rgba contents = a.C(0, "#B0322A"), lid = a.C(1, "#C9A227"), label = a.C(2, "#F1E6C8"), tint = a.C(3, "#E4EEF0");
            m.Surface = ItemSurface.Glass;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.92f, r, r, r * 0.86f, r * 0.86f }, new[] { 0f, h * 0.05f, h * 0.8f, h * 0.88f, h * 0.9f }, 20, tint);
            float fill = a.P("fill", 0.75f);
            if (fill > 0f)
            {
                m.Surface = ItemSurface.Matte;
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.88f, r * 0.95f, r * 0.95f }, new[] { h * 0.02f, h * 0.06f, h * 0.8f * fill }, 18, contents);
            }
            if (a.P("label", 1f) > 0f) Sleeve(m, Xf.Identity, r * 1.008f, h * 0.25f, h * 0.6f, label);
            m.Surface = ItemSurface.Painted;
            Prim.Cylinder(m, Xf.Move(0f, h * 0.88f, 0f), r * 0.93f, h * 0.12f, 20, lid);
        }

        /// <summary>A gable-top carton (milk, juice): P w, d, h. Colours: body, band, top.</summary>
        private static void Carton(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.07f), d = a.P("d", 0.07f), h = a.P("h", 0.19f);
            Rgba body = a.C(0, "#F4F4F2"), band = a.C(1, "#2E6DB4"), top = a.C(2, "#F4F4F2");
            m.Surface = ItemSurface.Matte;
            float hb = h * 0.82f;
            Prim.Box6(m, Xf.Move(0f, hb * 0.5f, 0f), w, hb, d, body, body, top, body, band, body);
            // The gable: a triangular prism along X, and the sealed fin on top.
            Prim.Extrude(m, Xf.Move(0f, hb, 0f) * Xf.RotY(90f), new[] { -d * 0.5f, 0f, d * 0.5f, 0f, 0f, h - hb - 0.008f }, w, top, top);
            Prim.Box(m, Xf.Move(0f, h - 0.004f, 0f), w, 0.012f, 0.004f, top);
            Prim.Box(m, Xf.Move(0f, hb * 0.45f, d * 0.502f), w * 0.9f, hb * 0.35f, 0.001f, band);
        }

        /// <summary>A printed box (cereal, crackers, tea, matches, cartridges): P w, h, d. Colours: body, front panel, top, mark.</summary>
        private static void Box(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.14f), h = a.P("h", 0.2f), d = a.P("d", 0.05f);
            Rgba body = a.C(0, "#D35400"), panel = a.C(1, "#F4D03F"), top = a.C(2, a.Art.Color(0, "#D35400")), mark = a.C(3, "#FFFFFF");
            m.Surface = ItemSurface.Matte;
            Prim.Box6(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, body, body, top, body, body, body);
            Prim.Box(m, Xf.Move(0f, h * 0.48f, d * 0.5f + 0.0008f), w * 0.78f, h * 0.42f, 0.0012f, panel);
            if (a.P("mark", 1f) > 0f) Prim.Box(m, Xf.Move(0f, h * 0.5f, d * 0.5f + 0.0016f), w * 0.36f, h * 0.16f, 0.0012f, mark);
        }

        /// <summary>A crimped pillow packet (crisps, rice, sweets): P w, h, d. Colours: body, band.</summary>
        private static void Packet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.16f), h = a.P("h", 0.22f), d = a.P("d", 0.06f);
            Rgba body = a.C(0, "#E67E22"), band = a.C(1, "#F7DC6F");
            m.Surface = ItemSurface.Plain;
            float bandTop = a.P("band", 0.5f);
            Prim.Blob(m, Xf.Move(0f, h * 0.5f, 0f), w * 0.5f, h * 0.45f, d * 0.5f, 0.25f, 0.55f, 18, body,
                u => Math.Abs(u.Y - (bandTop * 2f - 1f) * 0.5f) < 0.22f && u.Z > 0f ? band : body);
            Prim.Box(m, Xf.Move(0f, h * 0.97f, 0f), w * 0.98f, h * 0.06f, 0.006f, body);
            Prim.Box(m, Xf.Move(0f, h * 0.03f, 0f), w * 0.98f, h * 0.06f, 0.006f, body);
        }

        /// <summary>A filled sack (flour, sugar, cement, feed, sandbags): P w, h, d. Colours: cloth or paper, print.</summary>
        private static void Sack(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.3f), h = a.P("h", 0.42f), d = a.P("d", 0.14f);
            Rgba body = a.C(0, "#D8C9A3"), print = a.C(1, "#8E3B2E");
            m.Surface = a.Flag("paper") ? ItemSurface.Matte : ItemSurface.Fabric;
            Prim.Blob(m, Xf.Move(0f, h * 0.48f, 0f), w * 0.5f, h * 0.48f, d * 0.5f, 0.3f, 0.45f, 18, body,
                u => u.Z > 0.3f && Math.Abs(u.Y) < 0.3f && Math.Abs(u.X) < 0.5f ? print : body);
            Prim.Box(m, Xf.Move(0f, h * 0.95f, 0f), w * 0.85f, h * 0.08f, d * 0.25f, body);
        }

        /// <summary>A squeeze tube lying flat (toothpaste, glue, ointment): P l, r. Colours: tube, cap, band.</summary>
        private static void SqueezeTube(ItemMesh m, ShapeArgs a)
        {
            float l = a.P("l", 0.15f), r = a.P("r", 0.015f);
            Rgba body = a.C(0, "#F2F2F2"), cap = a.C(1, "#2E86C1"), band = a.C(2, "#2E86C1");
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(0f, r * 0.8f, 0f) * Xf.RotZ(90f), r * 1.1f, l * 0.42f, r * 0.75f, 0.35f, 0.9f, 16, body,
                u => u.Y > -0.15f && u.Y < 0.2f ? band : body);
            Prim.Box(m, Xf.Move(-l * 0.45f, r * 0.8f, 0f), 0.006f, r * 0.5f, r * 2.8f, body);
            Prim.Cylinder(m, Xf.Move(l * 0.42f, r * 0.8f, 0f) * Xf.RotZ(-90f), r * 0.6f, l * 0.12f, 12, cap);
        }

        /// <summary>An aerosol can: P h, r. Colours: body, cap, band.</summary>
        private static void SprayCan(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.2f), r = a.P("r", 0.032f);
            Rgba body = a.C(0, "#2E86C1"), cap = a.C(1, "#E74C3C"), band = a.C(2, "#F2F2F2");
            m.Surface = ItemSurface.Painted;
            new Profile().At(r * 0.9f, 0f, body).At(r, h * 0.04f, body).At(r, h * 0.35f, body).Crease(band).At(r, h * 0.5f, band).Crease(body)
                .At(r, h * 0.78f, body).At(r * 0.7f, h * 0.86f, body).At(r * 0.45f, h * 0.88f, body).Lathe(m, Xf.Identity, 20);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Move(0f, h * 0.86f, 0f), new[] { r * 0.95f, r * 0.9f, r * 0.6f }, new[] { 0f, h * 0.1f, h * 0.14f }, 18, cap);
        }

        /// <summary>A plastic jug with a handle and cap (bleach, water, milk gallon): P h, w. Colours: body, cap, label.</summary>
        private static void Jug(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.26f), w = a.P("w", 0.15f);
            Rgba body = a.C(0, "#EDEDED"), cap = a.C(1, "#2E86C1"), label = a.C(2, "#2E86C1");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.4f, 0f), w, h * 0.8f, w * 0.75f, 0.35f, body, 18,
                u => u.Z > 0.4f && Math.Abs(u.Y) < 0.35f ? label : body);
            Prim.Lathe(m, Xf.Move(-w * 0.2f, h * 0.78f, 0f), new[] { w * 0.22f, w * 0.14f, w * 0.12f }, new[] { 0f, h * 0.1f, h * 0.14f }, 14, body);
            Prim.Cylinder(m, Xf.Move(-w * 0.2f, h * 0.9f, 0f), w * 0.13f, h * 0.07f, 14, cap);
            Prim.Tube(m, Xf.Identity, new[] { new P3(w * 0.05f, h * 0.8f, 0f), new P3(w * 0.38f, h * 0.84f, 0f), new P3(w * 0.45f, h * 0.65f, 0f), new P3(w * 0.42f, h * 0.55f, 0f) },
                new[] { w * 0.06f }, 8, body);
        }

        /// <summary>A mug with a side handle, open: P h, r, fill (0..1 of what it holds). Colours: body, two unused, contents.</summary>
        private static void Mug(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.095f), r = a.P("r", 0.042f);
            float fill = Clampf(a.P("fill", 0f), 0f, 0.9f);
            Rgba body = a.C(0, "#E8E2D4");
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.95f, r, r, r * 0.88f }, new[] { 0f, h * 0.06f, h, h }, 20, body, null, true, false);
            // The inside lies in the shade: an empty mug shows its floor, not a drink.
            Rgba shade = body.Darker(0.3f);
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.88f, r * 0.86f }, new[] { h, h * 0.08f }, 20, shade, new[] { body.Darker(0.08f), shade.Darker(0.25f) }, false, true);
            if (fill > 0f)
            {
                m.Surface = ItemSurface.Liquid;
                Prim.Disc(m, Xf.Identity, r * 0.875f, h * fill, 20, P3.Up, a.C(3, "#3B2416"));
                m.Surface = ItemSurface.Plain;
            }
            Prim.Torus(m, Xf.Move(r * 1.05f, h * 0.52f, 0f) * Xf.RotZ(100f) * Xf.RotX(90f), h * 0.26f, r * 0.13f, 14, 6, body, 200f);
        }

        /// <summary>A disposable or paper cup with a lid: P h, r. Colours: cup, lid, sleeve.</summary>
        private static void Cup(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.12f), r = a.P("r", 0.042f);
            Rgba cup = a.C(0, "#F2F0EA"), lid = a.C(1, "#3A3A3A"), sleeve = a.C(2, "#A0734A");
            m.Surface = ItemSurface.Matte;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.72f, r }, new[] { 0f, h * 0.92f }, 20, cup);
            Sleeve(m, Xf.Identity, r * 0.93f, h * 0.35f, h * 0.65f, sleeve);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Move(0f, h * 0.9f, 0f), new[] { r * 1.05f, r * 1.05f, r * 0.8f }, new[] { 0f, h * 0.04f, h * 0.1f }, 20, lid);
        }

        /// <summary>A drinking glass, optionally with a drink: P h, r, fill. Colours: glass tint, drink.</summary>
        private static void DrinkingGlass(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.11f), r = a.P("r", 0.035f);
            Rgba tint = a.C(0, "#E4EEF0"), drink = a.C(1, "#F2A33A");
            m.Surface = ItemSurface.Glass;
            Prim.Vessel(m, Xf.Identity, new[] { r * 0.82f, r }, new[] { 0f, h }, r * 0.06f, 20, tint);
            float fill = a.P("fill", 0f);
            if (fill > 0f)
            {
                m.Surface = ItemSurface.Liquid;
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.78f, r * (0.8f + 0.18f * fill) }, new[] { h * 0.04f, h * fill }, 18, drink);
            }
        }

        /// <summary>A bowl, optionally filled: P r, h, fill. Colours: bowl, contents.</summary>
        private static void Bowl(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.075f), h = a.P("h", 0.05f);
            Rgba bowl = a.C(0, "#E8E2D4"), food = a.C(1, "#C0392B");
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.45f, r * 0.5f, r * 0.85f, r, r * 0.94f, r * 0.45f }, new[] { 0f, h * 0.12f, h * 0.55f, h, h, h * 0.15f }, 22, bowl);
            if (a.P("fill", 0f) > 0f)
            {
                m.Surface = ItemSurface.Matte;
                Prim.Ellipsoid(m, Xf.Move(0f, h * 0.72f, 0f), r * 0.9f, h * 0.22f, r * 0.9f, food, 16);
            }
        }

        /// <summary>A plate: P r. Colours: plate, rim.</summary>
        private static void Plate(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.12f);
            Rgba plate = a.C(0, "#F2F0EA"), rim = a.C(1, a.Art.Color(0, "#F2F0EA"));
            m.Surface = ItemSurface.Plain;
            // Below, the foot and the underside; above, the brim, the step down into the well and the well itself.
            Rgba well = plate.Darker(0.1f), step = plate.Darker(0.32f), brim = plate.Lighter(0.12f);
            new Profile().At(r * 0.55f, 0f, plate).At(r * 0.62f, 0.003f, plate).At(r, 0.02f, rim).Crease(rim).At(r * 0.97f, 0.023f, rim).Crease(brim)
                .At(r * 0.7f, 0.017f, brim).Crease(step).At(r * 0.62f, 0.007f, step).Crease(well).At(0.0005f, 0.0065f, well)
                .Lathe(m, Xf.Identity, 32, true, false);
        }

        /// <summary>
        /// A cooking pot with lid and side handles: P r, h, lid (0 = no lid), fill (0..1 of what it holds; a filled pot is
        /// open unless lid says otherwise), glass (1 = it holds water). Colours: body, handles, lid, contents.
        /// </summary>
        private static void Pot(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.1f), h = a.P("h", 0.13f), fill = a.P("fill", 0f);
            Rgba body = a.C(0, "#AEB4BA"), handles = a.C(1, "#2B2B2B"), lid = a.C(2, a.Art.Color(0, "#AEB4BA"));
            bool lidded = a.P("lid", fill > 0f ? 0f : 1f) > 0f;
            m.Surface = ItemSurface.Metal;
            if (fill > 0f && !lidded)
            {
                // Open: the outer wall up to the rim, the inner wall back down to the floor, and what it holds.
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.95f, r, r, r * 1.03f, r * 0.97f, r * 0.95f, 0.0005f },
                    new[] { 0f, h * 0.05f, h * 0.96f, h, h, h * 0.08f, h * 0.06f }, 24, body, null, true, false);
                m.Surface = a.P("glass", 0f) > 0f ? ItemSurface.Liquid : ItemSurface.Matte;
                Prim.Disc(m, Xf.Identity, r * 0.96f, h * Math.Min(0.92f, Math.Max(0.1f, fill)), 24, P3.Up, a.C(3, "#B07A3A"));
                m.Surface = ItemSurface.Metal;
            }
            else
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.95f, r, r, r * 1.03f }, new[] { 0f, h * 0.05f, h * 0.96f, h }, 24, body, null, true, !lidded);
            if (lidded)
            {
                Prim.Lathe(m, Xf.Move(0f, h, 0f), new[] { r * 1.04f, r * 0.8f, r * 0.2f }, new[] { 0f, h * 0.08f, h * 0.12f }, 24, lid);
                m.Surface = ItemSurface.Plain;
                Prim.Sphere(m, Xf.Move(0f, h * 1.15f, 0f), r * 0.12f, handles, 10);
            }
            m.Surface = ItemSurface.Plain;
            foreach (float s in new[] { -1f, 1f })
                Prim.Box(m, Xf.Move(s * r * 1.12f, h * 0.82f, 0f), r * 0.25f, h * 0.08f, r * 0.35f, handles);
        }

        /// <summary>A frying pan held by its handle: P r, l (handle length). Colours: pan, handle, inside.</summary>
        private static void Pan(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.12f), l = a.P("l", 0.2f);
            Rgba pan = a.C(0, "#3A3A3C"), handle = a.C(1, "#1E1E1E"), inside = a.C(2, "#101012");
            Handle(m, -0.04f, l, 0.016f, handle, ItemSurface.Rubber);
            m.Surface = ItemSurface.Metal;
            // The handle runs out from the rim; the bottom is what strikes, down the −Y "edge" direction of the held convention.
            Xf at = Xf.Move(l + r * 0.95f, 0f, 0f);
            Prim.Lathe(m, at * Xf.Move(0f, -0.022f, 0f), new[] { r * 0.84f, r * 0.88f, r, r * 0.97f }, new[] { 0f, 0.003f, 0.046f, 0.046f }, 28, pan, new[] { pan, pan, pan.Lighter(0.1f), pan.Lighter(0.2f) }, true, false);
            // Black and dull inside, with the wall round it: a smooth bright one is the glass of a magnifier.
            m.Surface = ItemSurface.Matte;
            Prim.Lathe(m, at * Xf.Move(0f, -0.022f, 0f), new[] { r * 0.97f, r * 0.84f }, new[] { 0.046f, 0.006f }, 28, pan, new[] { pan.Lighter(0.06f), pan.Darker(0.2f) }, false, false);
            Prim.Disc(m, at, r * 0.85f, -0.0155f, 28, P3.Up, inside);
        }

        /// <summary>A kettle with spout and handle: P r, h. Colours: body, handle.</summary>
        private static void Kettle(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.085f), h = a.P("h", 0.16f);
            Rgba body = a.C(0, "#B8BCC2"), handle = a.C(1, "#1E1E1E");
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.92f, r, r * 0.95f, r * 0.62f, r * 0.3f, 0.0001f }, new[] { 0f, h * 0.1f, h * 0.55f, h * 0.8f, h * 0.88f, h * 0.9f }, 22, body);
            Prim.Tube(m, Xf.Identity, new[] { new P3(r * 0.75f, h * 0.3f, 0f), new P3(r * 1.15f, h * 0.5f, 0f), new P3(r * 1.4f, h * 0.68f, 0f) }, new[] { r * 0.16f, r * 0.11f, r * 0.08f }, 10, body);
            m.Surface = ItemSurface.Plain;
            Prim.Torus(m, Xf.Move(0f, h * 0.79f, 0f) * Xf.RotX(-90f), r * 0.55f, r * 0.07f, 16, 6, handle, 180f);
        }

        /// <summary>A bucket with a wire handle: P r, h. Colours: body, handle, contents (alpha 0 = empty).</summary>
        private static void Bucket(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.13f), h = a.P("h", 0.26f);
            Rgba body = a.C(0, "#9AA3AB"), handle = a.C(1, "#5D6166");
            m.Surface = a.Flag("plastic") ? ItemSurface.Plain : ItemSurface.Metal;
            Prim.Vessel(m, Xf.Identity, new[] { r * 0.78f, r, r * 1.03f }, new[] { 0f, h * 0.97f, h }, r * 0.035f, 24, body);
            m.Surface = ItemSurface.Metal;
            // The wire handle is laid down on the rim.
            Prim.Torus(m, Xf.Move(0f, h + 0.003f, 0f), r, 0.004f, 20, 5, handle, 180f);
            if (a.P("fill", 0f) > 0f)
            {
                m.Surface = ItemSurface.Liquid;
                Prim.Disc(m, Xf.Identity, r * (0.78f + 0.2f * a.P("fill", 0f)), h * a.P("fill", 0f), 22, P3.Up, a.C(2, "#6F8FA8"));
            }
        }

        /// <summary>A round flat canteen with cap and strap loops: P r, d. Colours: body, cap, cover.</summary>
        private static void Canteen(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.08f), d = a.P("d", 0.05f);
            Rgba body = a.C(0, "#5B6B3A"), cap = a.C(1, "#2B2B2B");
            m.Surface = a.Flag("metal") ? ItemSurface.Metal : ItemSurface.Fabric;
            Prim.Blob(m, Xf.Move(0f, r, 0f) * Xf.RotX(90f), r, d * 0.5f, r, 0.45f, 1f, 22, body);
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(0f, r * 1.9f, 0f), r * 0.18f, r * 0.28f, 12, cap);
        }

        /// <summary>A vacuum flask with a cup lid: P h, r. Colours: body, lid.</summary>
        private static void Thermos(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.3f), r = a.P("r", 0.042f);
            Rgba body = a.C(0, "#2E7D5B"), lid = a.C(1, "#B8BCC2");
            m.Surface = ItemSurface.Painted;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.95f, r, r, r * 0.85f }, new[] { 0f, h * 0.03f, h * 0.76f, h * 0.8f }, 20, body);
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Move(0f, h * 0.79f, 0f), new[] { r * 1.03f, r * 1.03f, r * 0.9f }, new[] { 0f, h * 0.19f, h * 0.21f }, 20, lid);
        }

        /// <summary>A hip flask: P w, h. Colours: body, cap.</summary>
        private static void HipFlask(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.09f), h = a.P("h", 0.13f);
            Rgba body = a.C(0, "#C7CBD0"), cap = a.C(1, "#8A8F96");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.45f, 0f), w, h * 0.9f, w * 0.28f, 0.6f, body, 18);
            Prim.Cylinder(m, Xf.Move(0f, h * 0.88f, 0f), w * 0.12f, h * 0.12f, 12, cap);
        }

        /// <summary>A shallow round tin (biscuits, tobacco, pet food, shoe polish): P r, h. Colours: body, lid, label.</summary>
        private static void Tin(ItemMesh m, ShapeArgs a)
        {
            float r = a.P("r", 0.06f), h = a.P("h", 0.04f);
            Rgba body = a.C(0, "#2E5E8C"), lid = a.C(1, "#C9A227"), label = a.C(2, "#F1E6C8");
            m.Surface = ItemSurface.Painted;
            Prim.Cylinder(m, Xf.Identity, r * 0.98f, h * 0.8f, 22, body);
            Prim.Lathe(m, Xf.Move(0f, h * 0.65f, 0f), new[] { r, r, r * 0.97f }, new[] { 0f, h * 0.35f, h * 0.36f }, 22, lid);
            m.Surface = ItemSurface.Matte;
            Prim.Disc(m, Xf.Identity, r * 0.55f, h * 1.012f, 18, P3.Up, label);
        }

        /// <summary>A baking or serving tray lying flat: P w, d. Colours: tray.</summary>
        private static void Tray(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.36f), d = a.P("d", 0.26f), h = a.P("h", 0.02f);
            Rgba tray = a.C(0, "#9AA3AB");
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.002f, 0f), w, 0.004f, d, tray);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Box(m, Xf.Move(s * w * 0.5f, h * 0.5f, 0f), 0.004f, h, d, tray);
                Prim.Box(m, Xf.Move(0f, h * 0.5f, s * d * 0.5f), w, h, 0.004f, tray);
            }
        }

        /// <summary>A plastic or steel fuel can with a spout: P h, w. Colours: body, spout.</summary>
        private static void FuelCan(ItemMesh m, ShapeArgs a)
        {
            float h = a.P("h", 0.3f), w = a.P("w", 0.24f);
            Rgba body = a.C(0, "#C0392B"), spout = a.C(1, "#F1C40F");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.45f, 0f), w, h * 0.9f, w * 0.5f, 0.3f, body, 16);
            Prim.Tube(m, Xf.Identity, new[] { new P3(-w * 0.3f, h * 0.85f, 0f), new P3(-w * 0.1f, h, 0f), new P3(w * 0.25f, h, 0f), new P3(w * 0.35f, h * 0.85f, 0f) }, new[] { w * 0.05f }, 8, body);
            Prim.Rod(m, Xf.Identity, new P3(w * 0.32f, h * 0.88f, 0f), new P3(w * 0.55f, h * 1.05f, 0f), w * 0.04f, 10, spout);
        }

        /// <summary>A small wooden or plastic crate: P w, h, d. Colours: slats, frame.</summary>
        private static void Crate(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.3f), h = a.P("h", 0.2f), d = a.P("d", 0.22f);
            Rgba slat = a.C(0, "#C49A6C"), frame = a.C(1, "#9C7A52");
            m.Surface = a.Flag("plastic") ? ItemSurface.Plain : ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, 0.006f, 0f), w, 0.012f, d, frame);
            for (int i = 0; i < 3; i++)
            {
                float y = h * (0.18f + 0.33f * i);
                foreach (float s in new[] { -1f, 1f })
                {
                    Prim.Box(m, Xf.Move(0f, y, s * d * 0.5f), w, h * 0.22f, 0.01f, slat);
                    Prim.Box(m, Xf.Move(s * w * 0.5f, y, 0f), 0.01f, h * 0.22f, d, slat);
                }
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Prim.Box(m, Xf.Move(sx * w * 0.48f, h * 0.5f, sz * d * 0.48f), 0.02f, h, 0.02f, frame);
        }
    }
}
