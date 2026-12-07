using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Medical supplies: pill bottles and boxes, blister packs, dressings, instruments, a first aid kit, an IV bag
    /// and a crutch. Colour 0 is the body or main material, 1 the secondary part (label, pad, liquid, band),
    /// 2 the detail (cap, cross, hub, print).
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterMedical()
        {
            const string g = "medical";
            Add(g, "pill_bottle", ItemPose.Upright, MedPillBottle);
            Add(g, "blister_pack", ItemPose.Flat, MedBlisterPack);
            Add(g, "bandage_roll", ItemPose.Upright, MedBandageRoll);
            Add(g, "gauze", ItemPose.Flat, MedGauze);
            Add(g, "plaster_strip", ItemPose.Flat, MedPlasterStrip);
            Add(g, "first_aid_kit", ItemPose.Upright, MedFirstAidKit);
            Add(g, "syringe", ItemPose.Handled, MedSyringe);
            Add(g, "splint", ItemPose.Flat, MedSplint);
            Add(g, "tweezers", ItemPose.Handled, MedTweezers);
            Add(g, "thermometer", ItemPose.Flat, MedThermometer);
            Add(g, "stethoscope", ItemPose.Flat, MedStethoscope);
            Add(g, "suture_kit", ItemPose.Flat, MedSutureKit);
            Add(g, "inhaler", ItemPose.Upright, MedInhaler);
            Add(g, "cold_pack", ItemPose.Flat, MedColdPack);
            Add(g, "vial", ItemPose.Upright, MedVial);
            Add(g, "crutch", ItemPose.Handled, MedCrutch);
            Add(g, "iv_bag", ItemPose.Flat, MedIvBag);
            Add(g, "pill_box", ItemPose.Flat, MedPillBox);
            Add(g, "scalpel", ItemPose.Handled, MedScalpel);
            Add(g, "eye_dropper", ItemPose.Upright, MedEyeDropper);
        }

        // ---------------------------------------------------------------- helpers (also used by the electronics file)

        /// <summary>A smooth (Catmull-Rom) path through control points, <paramref name="per"/> points per span.</summary>
        internal static P3[] MedCurve(P3[] c, int per)
        {
            var pts = new List<P3>();
            per = Math.Max(1, per);
            for (int i = 0; i < c.Length - 1; i++)
            {
                P3 p0 = c[Math.Max(0, i - 1)], p1 = c[i], p2 = c[i + 1], p3 = c[Math.Min(c.Length - 1, i + 2)];
                for (int k = 0; k < per; k++)
                {
                    float t = (float)k / per, t2 = t * t, t3 = t2 * t;
                    pts.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                }
            }
            pts.Add(c[c.Length - 1]);
            return pts.ToArray();
        }

        /// <summary>A bright colour around the hue wheel (0..1): rainbow lids, coloured wires.</summary>
        internal static Rgba MedHue(float h, float s = 0.55f, float v = 0.92f)
        {
            h = ((h % 1f) + 1f) % 1f * 6f;
            int i = (int)h;
            float f = h - i, p = v * (1f - s), q = v * (1f - s * f), t = v * (1f - s * (1f - f));
            switch (i)
            {
                case 0: return new Rgba(v, t, p);
                case 1: return new Rgba(q, v, p);
                case 2: return new Rgba(p, v, t);
                case 3: return new Rgba(p, q, v);
                case 4: return new Rgba(t, p, v);
                default: return new Rgba(v, p, q);
            }
        }

        /// <summary>A plus-sign outline (x, y pairs), <paramref name="size"/> across, arms <paramref name="arm"/> wide.</summary>
        internal static float[] MedPlus(float size, float arm)
        {
            float a = arm * 0.5f, b = size * 0.5f;
            return new[] { -a, -b, a, -b, a, -a, b, -a, b, a, a, a, a, b, -a, b, -a, a, -b, a, -b, -a, -a, -a };
        }

        // ---------------------------------------------------------------- bottles and packs

        /// <summary>
        /// A pharmacy pill bottle with a ribbed push-and-turn cap: P h (0.085 m), r (0.022 m).
        /// Colours: bottle (amber), label, cap.
        /// </summary>
        private static void MedPillBottle(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.085f), 0.03f, 0.25f), r = Math.Clamp(a.P("r", 0.022f), 0.008f, 0.08f);
            Rgba body = a.C(0, "#C8781E"), label = a.C(1, "#F4F2EC"), cap = a.C(2, "#F4F4F2");
            m.Surface = ItemSurface.Plain;
            new Profile().At(r * 0.92f, 0f, body).At(r, h * 0.04f, body).At(r, h * 0.78f, body).At(r * 0.9f, h * 0.8f, body).At(r * 0.9f, h * 0.82f, body)
                .Lathe(m, Xf.Identity, 20);
            Sleeve(m, Xf.Identity, r * 1.01f, h * 0.16f, h * 0.66f, label);
            Rgba ink = label.Darker(0.45f);
            Sleeve(m, Xf.Identity, r * 1.016f, h * 0.52f, h * 0.6f, Mix(label, new Rgba(0.75f, 0.2f, 0.18f), 0.85f), ItemSurface.Matte, 20);
            Sleeve(m, Xf.Identity, r * 1.016f, h * 0.38f, h * 0.41f, ink, ItemSurface.Matte, 20);
            Sleeve(m, Xf.Identity, r * 1.016f, h * 0.28f, h * 0.31f, ink, ItemSurface.Matte, 20);
            m.Surface = ItemSurface.Plain;
            float y0 = h * 0.76f, ch = h * 0.26f;
            Prim.Lathe(m, Xf.Move(0f, y0, 0f), new[] { r * 1.06f, r * 1.08f, r * 1.08f, r * 1.02f }, new[] { 0f, ch * 0.08f, ch * 0.9f, ch }, 22, cap);
            for (int i = 0; i < 18; i++)
            {
                float ang = i * 20f;
                Prim.Box(m, Xf.RotY(ang) * Xf.Move(r * 1.085f, y0 + ch * 0.5f, 0f), 0.0016f, ch * 0.72f, 0.0018f, cap.Darker(0.08f));
            }
        }

        /// <summary>
        /// A blister pack lying flat: P rows (2, 1..4), cols (5, 1..8); flag capsule (two-tone capsules instead of
        /// tablets). Colours: foil, pills, printed band (and the capsules' second half). A few blisters are popped.
        /// </summary>
        private static void MedBlisterPack(ItemMesh m, ShapeArgs a)
        {
            int rows = (int)Math.Clamp(a.P("rows", 2f), 1f, 4f), cols = (int)Math.Clamp(a.P("cols", 5f), 1f, 8f);
            bool capsule = a.Flag("capsule");
            Rgba foil = a.C(0, "#C9CDD2"), pill = a.C(1, capsule ? "#E74C3C" : "#F4F1EA"), band = a.C(2, "#2E86C1");
            const float pitch = 0.016f, t = 0.0012f;
            float w = cols * pitch + 0.014f, d = rows * pitch + 0.008f;
            Xf at = Xf.RotY(-12f);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(0f, t * 0.5f, 0f), w, t, d, foil);
            m.Surface = ItemSurface.Matte;
            PaperDecal(m, at, -w * 0.5f + 0.0015f, -d * 0.5f + 0.0015f, -w * 0.5f + 0.0115f, d * 0.5f - 0.0015f, t + 0.0002f, band);
            Rgba tint = new Rgba(0.93f, 0.96f, 0.97f);
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    float x = -w * 0.5f + 0.014f + pitch * (i + 0.5f), z = -d * 0.5f + 0.004f + pitch * (j + 0.5f);
                    bool popped = a.Rand(i * 7 + j * 31) < 0.2f;
                    Xf cell = at * Xf.Move(x, t, z) * (capsule ? Xf.Scale(1.25f, 1f, 0.62f) : Xf.Identity);
                    if (popped)
                    {
                        m.Surface = ItemSurface.Metal;
                        Prim.Disc(m, cell, 0.0055f, 0.0002f, 10, P3.Up, foil.Darker(0.45f));
                        Prim.Box(m, at * Xf.Move(x + 0.002f, t + 0.0012f, z + 0.004f) * Xf.RotX(-35f), 0.006f, 0.0003f, 0.004f, foil.Lighter(0.2f));
                        continue;
                    }
                    if (capsule)
                    {
                        m.Surface = ItemSurface.Plain;
                        Prim.Blob(m, at * Xf.Move(x, t + 0.0026f, z), 0.0068f, 0.0026f, 0.0028f, 1f, 1f, 10, pill, u => u.X > 0f ? pill : band);
                    }
                    else
                    {
                        m.Surface = ItemSurface.Plain;
                        Prim.Blob(m, at * Xf.Move(x, t + 0.0019f, z), 0.0047f, 0.0018f, 0.0047f, 0.7f, 1f, 10, pill);
                    }
                    m.Surface = ItemSurface.Glass;
                    Prim.Lathe(m, cell, new[] { 0.0064f, 0.0061f, 0.0047f, 0.0001f }, new[] { 0f, 0.0024f, 0.0042f, 0.0048f }, 10, tint, null, false, false);
                }
        }

        // ---------------------------------------------------------------- dressings

        /// <summary>
        /// A roll of bandage lying on its side with its loose end trailing forward: P r (0.032 m), w (width, 0.075 m).
        /// Colours: cloth, edge stripes, clip.
        /// </summary>
        private static void MedBandageRoll(ItemMesh m, ShapeArgs a)
        {
            float r = Math.Clamp(a.P("r", 0.032f), 0.01f, 0.1f), w = Math.Clamp(a.P("w", 0.075f), 0.02f, 0.2f);
            Rgba cloth = a.C(0, "#F1EEE6"), stripe = a.C(1, "#6C9BD2"), clip = a.C(2, "#B8BCC2");
            Rgba layer = cloth.Darker(0.1f), hole = cloth.Darker(0.35f);
            Xf roll = Xf.Move(-w * 0.5f, r, 0f) * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Fabric;
            float core = r * 0.32f;
            var p = new Profile().At(core, 0f, cloth);
            for (int i = 1; i <= 4; i++)
            {
                Rgba c = i % 2 == 0 ? cloth : layer;
                p.Crease(c).At(core + (r - core) * i / 4f, 0f, c);
            }
            p.Crease(cloth).At(r, w * 0.05f, cloth).Crease(stripe).At(r, w * 0.09f, stripe).Crease(cloth)
                .At(r, w * 0.91f, cloth).Crease(stripe).At(r, w * 0.95f, stripe).Crease(cloth).At(r, w, cloth);
            for (int i = 3; i >= 0; i--)
            {
                Rgba c = i % 2 == 0 ? layer : cloth;
                p.Crease(c).At(core + (r - core) * i / 4f, w, c);
            }
            p.Crease(hole).At(core, 0f, hole);
            p.Lathe(m, roll, 22, false, false);
            // The loose end: leaves the roll at the bottom and lies along the ground towards +Z.
            var path = new[] { new P3(0f, 0.0006f, -0.002f), new P3(0f, 0.0006f, r * 1.3f), new P3(0f, 0.0008f, r * 2.1f), new P3(0f, 0.002f, r * 2.6f) };
            PaperStrip(m, Xf.Identity, path, -P3.Right, w * 0.98f, 0.0008f, cloth, layer, layer);
            foreach (float s in new[] { -1f, 1f })
                PaperDecal(m, Xf.Identity, s * w * 0.41f - w * 0.02f, r * 0.9f, s * w * 0.41f + w * 0.02f, r * 2.2f, 0.0012f, stripe);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.0016f, r * 1.75f), w * 0.22f, 0.0012f, r * 0.35f, clip);
            foreach (float s in new[] { -1f, 1f })
                Prim.Box(m, Xf.Move(s * w * 0.09f, 0.0024f, r * 1.75f), w * 0.05f, 0.0012f, r * 0.55f, clip.Darker(0.1f));
        }

        /// <summary>
        /// A gauze pad on its opened sterile packet: P w (packet width, 0.1 m). Colours: packet, print band, gauze.
        /// </summary>
        private static void MedGauze(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.1f), 0.04f, 0.3f), d = w * 1.25f;
            Rgba packet = a.C(0, "#F2F5F7"), band = a.C(1, "#3C8DBC"), pad = a.C(2, "#FBFAF4");
            Xf at = Xf.RotY(-10f);
            m.Surface = ItemSurface.Matte;
            Xf pk = at * Xf.Move(-w * 0.12f, 0f, -w * 0.06f);
            Prim.Box(m, pk * Xf.Move(0f, 0.0008f, 0f), w, 0.0016f, d, packet);
            PaperDecal(m, pk, -w * 0.5f, -d * 0.5f, w * 0.5f, -d * 0.38f, 0.0018f, band);
            for (int i = 0; i < 3; i++)
            {
                float z = -d * 0.32f + i * d * 0.035f;
                PaperDecal(m, pk, -w * 0.42f, z, w * (0.1f - 0.12f * i), z + d * 0.014f, 0.0018f, band.Lighter(0.25f));
            }
            PaperPlate(m, pk * Xf.Move(-w * 0.32f, 0f, d * 0.36f), MedPlus(w * 0.16f, w * 0.055f), 0.0016f, 0.0003f, band, band);
            // The folded pad, two layers, with a faint weave.
            m.Surface = ItemSurface.Fabric;
            Xf pd = at * Xf.Move(w * 0.16f, 0.0016f, w * 0.14f) * Xf.RotY(16f);
            float s = w * 0.62f;
            Prim.RoundBox(m, pd * Xf.Move(0f, 0.0025f, 0f), s, 0.005f, s, 0.5f, pad, 14);
            Prim.RoundBox(m, pd * Xf.Move(-s * 0.02f, 0.0062f, -s * 0.16f), s * 0.96f, 0.0035f, s * 0.66f, 0.5f, pad.Lighter(0.3f), 14);
            Rgba weave = pad.Darker(0.07f);
            for (int i = 1; i < 6; i++)
            {
                float k = -0.45f + 0.9f * i / 6f;
                PaperDecal(m, pd, -s * 0.44f, k * s * 0.7f - s * 0.16f - 0.0006f, s * 0.44f, k * s * 0.7f - s * 0.16f + 0.0006f, 0.0081f, weave);
                PaperDecal(m, pd, k * s - 0.0006f, -s * 0.46f, k * s + 0.0006f, s * 0.15f, 0.0081f, weave);
            }
            PaperDecal(m, pd, -s * 0.46f, s * 0.24f, s * 0.46f, s * 0.26f, 0.0052f, weave);
        }

        /// <summary>
        /// Adhesive plasters, crossed: P l (0.072 m), count (2; 1 = a single strip). Colours: strip, pad, vent holes.
        /// </summary>
        private static void MedPlasterStrip(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.072f), 0.03f, 0.2f), w = l * 0.27f;
            int count = (int)Math.Clamp(a.P("count", 2f), 1f, 2f);
            Rgba strip = a.C(0, "#D9A37A"), pad = a.C(1, "#F2E6D8"), holes = a.C(2, "#B07A54");
            const float t = 0.0011f;
            for (int k = 0; k < count; k++)
            {
                Xf at = Xf.Move(0f, k * t * 1.6f, 0f) * Xf.RotY(count == 1 ? -25f : (k == 0 ? -38f : 38f));
                m.Surface = ItemSurface.Fabric;
                PaperPlate(m, at, PaperRoundRect(l, w, w * 0.49f, 4), 0f, t, strip, strip.Darker(0.12f));
                PaperPlate(m, at, PaperRoundRect(l * 0.36f, w * 0.64f, 0.0012f), t, 0.0009f, pad, pad.Darker(0.1f));
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 3; i++)
                        for (int j = -1; j <= 1; j += 2)
                            Prim.Disc(m, at * Xf.Move(s * l * (0.25f + 0.075f * i), 0f, j * w * 0.2f), 0.0009f, t + 0.0002f, 6, P3.Up, holes);
            }
        }

        // ---------------------------------------------------------------- kits and instruments

        /// <summary>
        /// A hard first aid case with a carry handle, latches and a cross on the front and lid:
        /// P w (0.26 m), h (0.18 m), d (0.09 m). Colours: case, trim (seam band and latches), cross.
        /// </summary>
        private static void MedFirstAidKit(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.26f), 0.08f, 0.6f), h = Math.Clamp(a.P("h", 0.18f), 0.05f, 0.5f), d = Math.Clamp(a.P("d", 0.09f), 0.03f, 0.3f);
            Rgba body = a.C(0, "#C62828"), trim = a.C(1, "#E6E6E6"), cross = a.C(2, "#F7F7F5");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.22f, body, 20);
            Prim.RoundBox(m, Xf.Move(0f, h * 0.68f, 0f), w * 1.012f, h * 0.035f, d * 1.04f, 0.22f, trim, 20);
            float cs = Math.Min(h, w) * 0.52f;
            Prim.Extrude(m, Xf.Move(0f, h * 0.4f, d * 0.5f + 0.0015f), MedPlus(cs, cs * 0.34f), 0.004f, cross, cross.Darker(0.1f));
            Prim.Extrude(m, Xf.Move(0f, h + 0.001f, d * 0.05f) * Xf.RotX(90f), MedPlus(d * 0.55f, d * 0.19f), 0.003f, cross, cross.Darker(0.1f));
            foreach (float s in new[] { -1f, 1f })
                Prim.RoundBox(m, Xf.Move(s * w * 0.36f, h * 0.68f, d * 0.5f + 0.003f), w * 0.07f, h * 0.15f, 0.008f, 0.4f, trim, 10);
            Rgba grip = new Rgba(0.17f, 0.17f, 0.19f);
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(-w * 0.2f, h, -d * 0.05f), new P3(-w * 0.17f, h + h * 0.13f, -d * 0.05f), new P3(w * 0.17f, h + h * 0.13f, -d * 0.05f), new P3(w * 0.2f, h, -d * 0.05f) }, 4),
                new[] { Math.Min(0.008f, h * 0.045f) }, 8, grip);
            foreach (float s in new[] { -1f, 1f })
                Prim.Box(m, Xf.Move(s * w * 0.2f, h + 0.003f, -d * 0.05f), 0.02f, 0.008f, 0.02f, grip);
        }

        /// <summary>
        /// A syringe held by its barrel, needle towards +X: P l (barrel length, 0.08 m), r (0.0065 m),
        /// fill (0..1, 0.6); flag capped (needle cap on). Colours: plastic and barrel tint, liquid, needle hub.
        /// </summary>
        private static void MedSyringe(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.08f), 0.03f, 0.2f), r = Math.Clamp(a.P("r", 0.0065f), 0.002f, 0.03f), fill = Math.Clamp(a.P("fill", 0.6f), 0f, 1f);
            Rgba plastic = a.C(0, "#F4F6F7"), liquid = a.C(1, "#7FC6E4"), hub = a.C(2, "#E67E22");
            float x0 = -l * 0.45f;
            Xf ax = Xf.Move(x0, 0f, 0f) * Xf.RotZ(-90f); // local +Y runs along +X from the barrel's back
            float ys = l * (1f - fill) * 0.92f + 0.002f;
            if (fill > 0.01f)
            {
                m.Surface = ItemSurface.Liquid;
                Prim.Lathe(m, ax, new[] { r * 0.86f, r * 0.86f }, new[] { ys + 0.004f, l - 0.0005f }, 14, liquid);
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Lathe(m, ax, new[] { r * 0.88f, r * 0.9f, r * 0.9f, r * 0.88f }, new[] { ys, ys + 0.001f, ys + 0.003f, ys + 0.004f }, 14, Black);
            m.Surface = ItemSurface.Plain;
            float rodX0 = x0 - l * 0.42f, rodX1 = x0 + ys;
            Prim.Box(m, Xf.Move((rodX0 + rodX1) * 0.5f, 0f, 0f), rodX1 - rodX0, r * 1.25f, r * 0.28f, plastic.Darker(0.04f));
            Prim.Box(m, Xf.Move((rodX0 + rodX1) * 0.5f, 0f, 0f), rodX1 - rodX0, r * 0.28f, r * 1.25f, plastic.Darker(0.04f));
            Prim.Cylinder(m, Xf.Move(rodX0, 0f, 0f) * Xf.RotZ(-90f), r * 1.45f, 0.0022f, 16, plastic);
            Prim.RoundBox(m, Xf.Move(x0 - 0.0012f, 0f, 0f), 0.0025f, r * 4.4f, r * 2.3f, 0.6f, plastic, 12);
            Rgba ink = new Rgba(0.2f, 0.22f, 0.25f);
            for (int k = 1; k <= 8; k++)
            {
                float y = l * (0.1f + 0.1f * k);
                Prim.Lathe(m, ax, new[] { r * 1.02f, r * 1.02f }, new[] { y, y + (k % 2 == 0 ? 0.0008f : 0.0005f) }, 12, ink, null, false, false);
            }
            Prim.Lathe(m, ax, new[] { r * 0.38f, r * 0.55f, r * 0.42f, r * 0.3f }, new[] { l + r * 1.2f, l + r * 1.4f, l + r * 2.2f, l + r * 2.4f }, 12, hub);
            float tipY = l + r * 2.4f, needle = Math.Max(0.02f, l * 0.38f);
            if (a.Flag("capped"))
                Prim.Lathe(m, ax, new[] { r * 0.48f, r * 0.42f, r * 0.2f }, new[] { tipY - r * 0.3f, tipY + needle, tipY + needle + r * 0.4f }, 12, hub);
            else
            {
                m.Surface = ItemSurface.Metal;
                Prim.Rod(m, ax, new P3(0f, tipY, 0f), new P3(0f, tipY + needle, 0f), 0.0005f, 6, Steel);
            }
            m.Surface = ItemSurface.Glass;
            Prim.Lathe(m, ax, new[] { r, r, r, r * 0.4f, r * 0.32f }, new[] { 0f, 0.001f, l, l + r * 0.7f, l + r * 1.4f }, 16, plastic, null, false, false);
        }

        /// <summary>
        /// A foam-covered aluminium splint, flat with one end rolled up, held by two straps: P l (0.42 m),
        /// w (0.11 m). Colours: outer face, inner face (seen on the roll), straps.
        /// </summary>
        private static void MedSplint(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.42f), 0.15f, 1f), w = Math.Clamp(a.P("w", 0.11f), 0.04f, 0.3f);
            Rgba outer = a.C(0, "#E67E22"), inner = a.C(1, "#2E6DB4"), strap = a.C(2, "#2B2B2B");
            const float t = 0.006f;
            Xf at = Xf.RotY(-22f);
            float xr = l * 0.12f, r0 = Math.Min(0.032f, l * 0.08f), r1 = r0 * 0.45f;
            var path = new List<P3> { new P3(-l * 0.5f, t * 0.5f, 0f), new P3(xr - 0.01f, t * 0.5f, 0f) };
            const int steps = 30;
            const float turns = 1.35f;
            for (int i = 0; i <= steps; i++)
            {
                float s = (float)i / steps, ang = -MathF.PI * 0.5f + MathF.PI * 2f * turns * s, rr = r0 + (r1 - r0) * s;
                path.Add(new P3(xr + rr * MathF.Cos(ang), r0 + rr * MathF.Sin(ang) + t * 0.5f - (r0 - rr) * 0.15f, 0f));
            }
            m.Surface = ItemSurface.Matte;
            PaperStrip(m, at, path.ToArray(), P3.Forward, w, t, outer, inner, outer.Darker(0.15f));
            m.Surface = ItemSurface.Fabric;
            foreach (float x in new[] { -l * 0.34f, -l * 0.12f })
            {
                Prim.Box(m, at * Xf.Move(x, t * 0.5f, 0f), 0.026f, t + 0.0024f, w + 0.0024f, strap);
                PaperDecal(m, at, x - 0.011f, w * 0.5f, x + 0.011f, w * 0.5f + 0.035f, 0.0006f, strap);
            }
        }

        /// <summary>
        /// Tweezers held at the joint, tips towards +X, opening in Y: P l (0.1 m). Colours: steel, ribbed grip.
        /// </summary>
        private static void MedTweezers(ItemMesh m, ShapeArgs a)
        {
            float k = Math.Clamp(a.P("l", 0.1f), 0.04f, 0.25f) / 0.1f;
            Rgba steel = a.C(0, "#C9CED4"), grip = a.C(1, "#8A9098");
            m.Surface = ItemSurface.Metal;
            float[] xs = { -0.03f, 0.0f, 0.032f, 0.056f, 0.07f };
            float[] ys = { 0.0014f, 0.0048f, 0.0078f, 0.0064f, 0.0010f };
            const float th = 0.0018f, wz = 0.0085f;
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i + 1 < xs.Length; i++)
                {
                    float xa = xs[i] * k, xb = xs[i + 1] * k, ya = s * ys[i] * k, yb = s * ys[i + 1] * k;
                    float h = th * (i == xs.Length - 2 ? 0.7f : 1f) * 0.5f * Math.Max(0.6f, k);
                    Rgba c = i == 1 ? grip : steel;
                    Prim.Extrude(m, Xf.Identity, new[] { xa, ya - th * 0.5f, xb, yb - h, xb, yb + h, xa, ya + th * 0.5f }, wz * Math.Max(0.7f, k), c, c.Darker(0.12f));
                }
            Prim.RoundBox(m, Xf.Move(-0.031f * k, 0f, 0f), 0.008f * k, 0.0046f * k, wz * 1.05f * Math.Max(0.7f, k), 0.4f, steel.Darker(0.08f), 10);
        }

        /// <summary>
        /// A digital stick thermometer lying flat: P l (0.13 m). Colours: body, display, button and end cap.
        /// </summary>
        private static void MedThermometer(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.13f), 0.06f, 0.3f);
            Rgba body = a.C(0, "#F2F2F2"), screen = a.C(1, "#A9BBA8"), accent = a.C(2, "#2E86C1");
            Xf at = Xf.RotY(-28f);
            const float hh = 0.0068f, rz = 0.0115f;
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at * Xf.Move(-l * 0.14f, hh, 0f), l * 0.36f, hh, rz, 0.55f, 0.35f, 22, body,
                u => u.X < -0.86f ? accent : body);
            Prim.Lathe(m, at * Xf.Move(l * 0.14f, hh * 0.85f, 0f) * Xf.RotZ(-90f), new[] { rz * 0.6f, rz * 0.4f, rz * 0.24f, rz * 0.24f }, new[] { 0f, l * 0.08f, l * 0.15f, l * 0.25f }, 12, body, null, false, false);
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, at * Xf.Move(l * 0.39f, hh * 0.85f, 0f) * Xf.RotZ(-90f), new[] { rz * 0.25f, rz * 0.25f, rz * 0.15f, 0.0001f }, new[] { 0f, l * 0.04f, l * 0.065f, l * 0.075f }, 12, Steel);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, at * Xf.Move(-l * 0.18f, hh * 2f - 0.0002f, 0f), l * 0.2f, 0.001f, rz * 1.1f, body.Darker(0.25f));
            Prim.Box(m, at * Xf.Move(-l * 0.18f, hh * 2f + 0.0002f, 0f), l * 0.18f, 0.001f, rz * 0.95f, screen);
            Rgba digit = screen.Darker(0.6f);
            for (int i = 0; i < 3; i++)
                PaperDecal(m, at, -l * 0.25f + i * l * 0.045f, -rz * 0.3f, -l * 0.22f + i * l * 0.045f, rz * 0.3f, hh * 2f + 0.0008f, digit);
            Prim.Cylinder(m, at * Xf.Move(-l * 0.38f, hh * 2f - 0.0012f, 0f), rz * 0.42f, 0.0022f, 12, accent);
        }

        /// <summary>
        /// A stethoscope lying flat: chest piece at the front, tubing in an S, binaural ear tubes at the back:
        /// P s (overall size scale, 1). Colours: tubing, metal parts, ear tips and diaphragm.
        /// </summary>
        private static void MedStethoscope(ItemMesh m, ShapeArgs a)
        {
            float k = Math.Clamp(a.P("s", 1f), 0.5f, 2f);
            Rgba tube = a.C(0, "#2C3E50"), metal = a.C(1, "#C9CDD2"), tips = a.C(2, "#1C1C1C");
            float tr = 0.0048f * k, y = tr;
            Xf at = Xf.RotY(-12f) * Xf.Scale(k);
            float yu = y / k;
            m.Surface = ItemSurface.Metal;
            Xf drum = at * Xf.Move(0.055f, 0f, 0.105f);
            Prim.Lathe(m, drum, new[] { 0.021f, 0.023f, 0.023f, 0.021f }, new[] { 0f, 0.002f, 0.009f, 0.011f }, 22, metal);
            Prim.Disc(m, drum, 0.018f, 0.0112f, 20, P3.Up, tips);
            Prim.Rod(m, drum, new P3(0f, 0.006f, -0.02f), new P3(0f, 0.006f, -0.036f), 0.0035f, 10, metal);
            m.Surface = ItemSurface.Rubber;
            P3[] path = MedCurve(new[]
            {
                new P3(0.055f, yu, 0.068f), new P3(0.07f, yu, 0.035f), new P3(0.035f, yu, 0.005f), new P3(-0.035f, yu, 0.012f),
                new P3(-0.06f, yu, -0.02f), new P3(-0.03f, yu, -0.045f), new P3(0f, yu, -0.05f)
            }, 6);
            Prim.Tube(m, at, path, new[] { 0.0048f }, 8, tube);
            m.Surface = ItemSurface.Metal;
            Prim.Sphere(m, at * Xf.Move(0f, yu, -0.052f), 0.0065f, metal, 10);
            foreach (float s in new[] { -1f, 1f })
            {
                P3[] ear = MedCurve(new[] { new P3(0f, yu, -0.052f), new P3(s * 0.022f, yu, -0.075f), new P3(s * 0.04f, yu, -0.11f), new P3(s * 0.036f, yu, -0.14f), new P3(s * 0.022f, yu, -0.152f) }, 4);
                Prim.Tube(m, at, ear, new[] { 0.0024f }, 8, metal);
                m.Surface = ItemSurface.Rubber;
                Prim.Ellipsoid(m, at * Xf.Move(s * 0.017f, yu, -0.155f) * Xf.RotY(s * 50f), 0.007f, 0.0065f, 0.0065f, tips, 10);
                m.Surface = ItemSurface.Metal;
            }
        }

        /// <summary>
        /// A suture pack: a peel pouch with a curved needle and a coil of thread on its card: P w (0.12 m).
        /// Colours: pouch, print band, thread.
        /// </summary>
        private static void MedSutureKit(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.12f), 0.05f, 0.3f), d = w * 0.58f;
            Rgba pack = a.C(0, "#E3EBF0"), band = a.C(1, "#2E86C1"), thread = a.C(2, "#7D3C98");
            Xf at = Xf.RotY(-10f);
            const float t = 0.002f;
            m.Surface = ItemSurface.Matte;
            PaperPlate(m, at, PaperRoundRect(w, d, 0.004f), 0f, t, pack, pack.Darker(0.12f));
            PaperDecal(m, at, w * 0.3f, -d * 0.5f + 0.002f, w * 0.5f - 0.002f, d * 0.5f - 0.002f, t + 0.0002f, band);
            for (int i = 0; i < 3; i++)
                PaperDecal(m, at, w * 0.33f, -d * 0.3f + i * d * 0.25f, w * 0.46f, -d * 0.25f + i * d * 0.25f, t + 0.0003f, band.Lighter(0.45f));
            PaperDecal(m, at, -w * 0.45f, -d * 0.4f, w * 0.25f, d * 0.4f, t + 0.0002f, White);
            m.Surface = ItemSurface.Metal;
            float nr = w * 0.13f;
            Prim.Torus(m, at * Xf.Move(-w * 0.22f, t + 0.0014f, d * 0.02f) * Xf.RotY(200f), nr, 0.0013f, 16, 5, DarkSteel, 190f);
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < 3; i++)
                Prim.Torus(m, at * Xf.Move(w * 0.06f + i * 0.0025f, t + 0.0008f + i * 0.0005f, d * 0.02f - i * 0.002f), w * 0.11f - i * 0.002f, 0.0008f, 22, 4, thread);
            Prim.Tube(m, at, MedCurve(new[] { new P3(-w * 0.22f + nr, t + 0.0012f, d * 0.02f), new P3(-w * 0.06f, t + 0.0012f, -d * 0.12f), new P3(w * 0.06f - w * 0.11f, t + 0.001f, d * 0.02f) }, 6),
                new[] { 0.0008f }, 5, thread);
        }

        /// <summary>
        /// An L-shaped metered-dose inhaler standing on its mouthpiece end: P h (0.095 m).
        /// Colours: actuator, canister, mouthpiece cap.
        /// </summary>
        private static void MedInhaler(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.095f), 0.05f, 0.2f), k = h / 0.095f;
            Rgba body = a.C(0, "#2E6DB4"), can = a.C(1, "#C9CDD2"), cap = a.C(2, "#5D6D7E");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.38f, -0.004f * k), 0.034f * k, h * 0.74f, 0.027f * k, 0.5f, body, 16);
            Prim.RoundBox(m, Xf.Move(0f, 0.013f * k, 0.014f * k), 0.031f * k, 0.025f * k, 0.036f * k, 0.45f, body, 14);
            Prim.RoundBox(m, Xf.Move(0f, 0.013f * k, 0.033f * k), 0.034f * k, 0.028f * k, 0.012f * k, 0.5f, cap, 12);
            PaperFrontDecal(m, Xf.Identity, -0.007f * k, h * 0.46f, 0.007f * k, h * 0.56f, 0.0097f * k, White);
            m.Surface = ItemSurface.Metal;
            new Profile().At(0.0108f * k, h * 0.62f, can).At(0.0108f * k, h * 0.93f, can).At(0.0085f * k, h * 0.99f, can).At(0.004f * k, h, can)
                .Lathe(m, Xf.Move(0f, 0f, -0.004f * k), 18);
        }

        /// <summary>
        /// An instant cold pack: a sealed pouch with a label and a snowflake mark: P w (0.15 m).
        /// Colours: pouch, label, mark.
        /// </summary>
        private static void MedColdPack(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.15f), 0.05f, 0.4f), d = w * 0.66f;
            Rgba body = a.C(0, "#5DADE2"), label = a.C(1, "#F4F6F7"), mark = a.C(2, "#1F618D");
            Xf at = Xf.RotY(-8f);
            const float hh = 0.009f;
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at * Xf.Move(0f, hh, 0f), w * 0.46f, hh, d * 0.5f, 0.45f, 0.22f, 20, body);
            foreach (float s in new[] { -1f, 1f })
                Prim.Box(m, at * Xf.Move(s * w * 0.47f, 0.0012f, 0f), w * 0.07f, 0.0024f, d * 0.98f, body.Darker(0.12f));
            float y = hh * 2f + 0.0004f;
            PaperDecal(m, at, -w * 0.26f, -d * 0.32f, w * 0.26f, d * 0.32f, y, label);
            PaperDecal(m, at, -w * 0.26f, d * 0.2f, w * 0.26f, d * 0.32f, y + 0.0002f, mark);
            float fr = d * 0.2f;
            for (int i = 0; i < 3; i++)
            {
                Xf arm = at * Xf.Move(0f, 0f, -d * 0.04f) * Xf.RotY(i * 60f);
                PaperDecal(m, arm, -fr, -fr * 0.09f, fr, fr * 0.09f, y + 0.0003f + i * 0.0001f, mark);
            }
        }

        /// <summary>
        /// A small glass vial with a crimped flip-off cap: P h (0.048 m), r (0.0105 m), fill (0..1, 0.7).
        /// Colours: glass tint, liquid, cap, label.
        /// </summary>
        private static void MedVial(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.048f), 0.02f, 0.15f), r = Math.Clamp(a.P("r", 0.0105f), 0.004f, 0.04f), fill = Math.Clamp(a.P("fill", 0.7f), 0f, 1f);
            Rgba tint = a.C(0, "#E4EEF0"), liquid = a.C(1, "#D49A12"), cap = a.C(2, "#C0392B"), label = a.C(3, "#F7F7F5");
            if (fill > 0.01f)
            {
                m.Surface = ItemSurface.Liquid;
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.85f, r * 0.9f, r * 0.9f }, new[] { h * 0.02f, h * 0.05f, h * 0.05f + h * 0.62f * fill }, 16, liquid);
            }
            Sleeve(m, Xf.Identity, r * 1.012f, h * 0.18f, h * 0.5f, label);
            m.Surface = ItemSurface.Glass;
            new Profile().At(r * 0.95f, 0f, tint).At(r, h * 0.04f, tint).At(r, h * 0.7f, tint).At(r * 0.6f, h * 0.78f, tint).At(r * 0.55f, h * 0.8f, tint)
                .Lathe(m, Xf.Identity, 18, true, false);
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.66f, r * 0.68f, r * 0.68f, r * 0.62f }, new[] { h * 0.76f, h * 0.78f, h * 0.88f, h * 0.9f }, 18, Steel);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.64f, r * 0.64f, r * 0.58f }, new[] { h * 0.89f, h * 0.98f, h }, 18, cap);
        }

        /// <summary>
        /// An underarm crutch held by its hand grip (grip along X at the origin, foot towards −Y): P l (1.2 m).
        /// Colours: aluminium rails, arm pad and grip, rubber tip.
        /// </summary>
        private static void MedCrutch(ItemMesh m, ShapeArgs a)
        {
            float len = Math.Clamp(a.P("l", 1.2f), 0.6f, 1.6f);
            Rgba metal = a.C(0, "#AEB4BA"), pad = a.C(1, "#3A3A3C"), tip = a.C(2, "#1C1C1C");
            float top = len * 0.37f, join = -len * 0.2f, foot = -len * 0.6f;
            const float rr = 0.0115f;
            m.Surface = ItemSurface.Metal;
            foreach (float s in new[] { -1f, 1f })
                Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(s * 0.012f, join, 0f), new P3(s * 0.055f, join * 0.45f, 0f), new P3(s * 0.068f, top * 0.4f, 0f), new P3(s * 0.064f, top - 0.02f, 0f) }, 5),
                    new[] { rr }, 8, metal);
            Prim.Rod(m, Xf.Identity, new P3(0f, join + 0.03f, 0f), new P3(0f, foot + 0.04f, 0f), 0.0135f, 10, metal);
            Prim.RoundBox(m, Xf.Move(0f, join, 0f), 0.036f, 0.05f, 0.026f, 0.4f, metal.Darker(0.15f), 10);
            for (int i = 0; i < 6; i++)
                Prim.Sphere(m, Xf.Move(0f, join - 0.06f - i * 0.035f, 0.0105f), 0.0025f, Black, 6);
            m.Surface = ItemSurface.Rubber;
            Prim.RoundBox(m, Xf.Move(0f, top, 0f), 0.2f, 0.055f, 0.06f, 0.7f, pad, 16);
            Prim.Rod(m, Xf.Identity, new P3(-0.064f, 0f, 0f), new P3(0.064f, 0f, 0f), 0.018f, 12, pad);
            Prim.Lathe(m, Xf.Move(0f, foot - 0.03f, 0f), new[] { 0.019f, 0.021f, 0.02f, 0.015f }, new[] { 0f, 0.006f, 0.04f, 0.075f }, 14, tip);
        }

        /// <summary>
        /// An IV fluid bag lying flat with a label, ports and a coiled line: P w (0.12 m).
        /// Colours: film tint, label, ports and clamp, fluid.
        /// </summary>
        private static void MedIvBag(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.12f), 0.05f, 0.3f), d = w * 1.6f;
            Rgba tint = a.C(0, "#E8F1F4"), label = a.C(1, "#F7F9FA"), port = a.C(2, "#2E86C1"), fluid = a.C(3, "#BFDDEA");
            Xf at = Xf.RotY(-12f);
            m.Surface = ItemSurface.Liquid;
            Prim.Blob(m, at * Xf.Move(0f, 0.0075f, -d * 0.03f), w * 0.44f, 0.0072f, d * 0.42f, 0.5f, 0.2f, 20, fluid);
            m.Surface = ItemSurface.Matte;
            float y = 0.0152f;
            PaperDecal(m, at, -w * 0.28f, -d * 0.24f, w * 0.28f, d * 0.1f, y, label);
            PaperDecal(m, at, -w * 0.28f, -d * 0.24f, w * 0.28f, -d * 0.16f, y + 0.0002f, port);
            Rgba ink = new Rgba(0.45f, 0.5f, 0.55f);
            for (int i = 0; i < 4; i++)
                PaperDecal(m, at, -w * 0.22f, -d * 0.11f + i * d * 0.05f, w * (0.2f - 0.08f * (i % 2)), -d * 0.09f + i * d * 0.05f, y + 0.0002f, ink);
            for (int i = 0; i < 6; i++)
                PaperDecal(m, at, w * 0.33f, -d * 0.3f + i * d * 0.1f, w * (i % 2 == 0 ? 0.4f : 0.37f), -d * 0.293f + i * d * 0.1f, y - 0.002f, ink);
            m.Surface = ItemSurface.Glass;
            Prim.Blob(m, at * Xf.Move(0f, 0.0078f, -d * 0.03f), w * 0.5f, 0.0078f, d * 0.47f, 0.45f, 0.14f, 20, tint);
            m.Surface = ItemSurface.Plain;
            PaperPlate(m, at * Xf.Move(0f, 0f, -d * 0.53f), PaperRoundRect(w * 0.3f, d * 0.08f, 0.004f), 0f, 0.0012f, tint.Darker(0.08f), tint.Darker(0.15f));
            Prim.Disc(m, at * Xf.Move(0f, 0f, -d * 0.535f), w * 0.05f, 0.0014f, 12, P3.Up, new Rgba(0.15f, 0.16f, 0.18f));
            foreach (float s in new[] { -1f, 1f })
                Prim.Rod(m, at, new P3(s * w * 0.12f, 0.004f, d * 0.42f), new P3(s * w * 0.12f, 0.004f, d * 0.53f), 0.0035f, 10, s < 0f ? port : White);
            Rgba line = new Rgba(0.86f, 0.9f, 0.92f);
            P3[] path = MedCurve(new[] { new P3(w * 0.12f, 0.0018f, d * 0.53f), new P3(w * 0.22f, 0.0018f, d * 0.62f), new P3(w * 0.5f, 0.0018f, d * 0.6f),
                new P3(w * 0.62f, 0.0018f, d * 0.4f), new P3(w * 0.6f, 0.0018f, d * 0.12f), new P3(w * 0.66f, 0.0018f, -d * 0.1f) }, 5);
            Prim.Tube(m, at, path, new[] { 0.0018f }, 6, line);
            Prim.RoundBox(m, at * Xf.Move(w * 0.61f, 0.004f, d * 0.3f), 0.012f, 0.008f, 0.022f, 0.4f, port, 10);
        }

        /// <summary>
        /// A weekly pill organiser lying flat with one lid open: P days (7, 3..14); rainbow (1 = a colour per lid,
        /// 0 = all lids colour 1). Colours: tray, lids, pills.
        /// </summary>
        private static void MedPillBox(ItemMesh m, ShapeArgs a)
        {
            int n = (int)Math.Clamp(a.P("days", 7f), 3f, 14f);
            bool rainbow = a.P("rainbow", 1f) > 0.5f;
            Rgba tray = a.C(0, "#EDEFF0"), lid = a.C(1, "#7FB3D5"), pill = a.C(2, "#F4D03F");
            const float cell = 0.026f, d = 0.034f, h = 0.02f;
            float l = n * cell + 0.004f;
            Xf at = Xf.RotY(-14f);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, at * Xf.Move(0f, h * 0.45f, 0f), l, h * 0.9f, d, tray);
            int open = n / 2;
            for (int i = 0; i < n; i++)
            {
                float x = -l * 0.5f + 0.002f + cell * (i + 0.5f);
                Rgba c = rainbow ? MedHue(i / (float)n, 0.55f, 0.9f) : lid;
                if (i == open)
                {
                    PaperDecal(m, at, x - cell * 0.42f, -d * 0.42f, x + cell * 0.42f, d * 0.42f, h * 0.9f + 0.0002f, tray.Darker(0.3f));
                    Prim.Blob(m, at * Xf.Move(x - 0.004f, h * 0.9f + 0.002f, 0.003f), 0.0055f, 0.002f, 0.0035f, 1f, 1f, 10, pill);
                    Prim.Blob(m, at * Xf.Move(x + 0.004f, h * 0.9f + 0.002f, -0.006f) * Xf.RotY(50f), 0.0045f, 0.002f, 0.0045f, 0.7f, 1f, 10, Mix(pill, White, 0.7f));
                    Xf hinge = at * Xf.Move(x, h * 0.9f, -d * 0.5f) * Xf.RotX(-105f);
                    Prim.Box(m, hinge * Xf.Move(0f, 0.0015f, d * 0.5f), cell - 0.002f, 0.003f, d - 0.002f, c);
                    Prim.Box(m, hinge * Xf.Move(0f, 0.0015f, d + 0.0015f), 0.009f, 0.002f, 0.004f, c);
                    continue;
                }
                Prim.Box(m, at * Xf.Move(x, h * 0.9f + 0.0015f, 0f), cell - 0.002f, 0.003f, d - 0.002f, c);
                Prim.Box(m, at * Xf.Move(x, h * 0.9f + 0.0015f, d * 0.5f + 0.0015f), 0.009f, 0.002f, 0.004f, c);
            }
        }

        /// <summary>
        /// A scalpel: flat steel handle held at the origin, blade towards +X with its cutting belly towards −Y:
        /// P l (0.17 m overall). Colours: handle, grip ribs, blade.
        /// </summary>
        private static void MedScalpel(ItemMesh m, ShapeArgs a)
        {
            float k = Math.Clamp(a.P("l", 0.17f), 0.08f, 0.3f) / 0.17f;
            Rgba handle = a.C(0, "#AEB4BA"), grip = a.C(1, "#6E757D"), blade = a.C(2, "#E1E5E9");
            m.Surface = ItemSurface.Metal;
            float[] hx = { -0.045f, -0.04f, 0.06f, 0.085f, 0.09f, 0.09f, 0.085f, 0.06f, -0.04f };
            float[] hy = { 0f, -0.0042f, -0.0046f, -0.003f, -0.0016f, 0.0016f, 0.003f, 0.0046f, 0.0042f };
            var outline = new float[hx.Length * 2];
            for (int i = 0; i < hx.Length; i++)
            {
                outline[2 * i] = hx[i] * k;
                outline[2 * i + 1] = hy[i] * k;
            }
            Prim.Extrude(m, Xf.Identity, outline, 0.003f * k, handle, handle.Darker(0.15f));
            for (int i = 0; i < 7; i++)
            {
                float x = (-0.012f + i * 0.0055f) * k;
                foreach (float s in new[] { -1f, 1f })
                    Prim.Quad(m, Xf.Identity, new P3(x, -0.0036f * k, s * 0.00152f * k), new P3(x + 0.0025f * k, -0.0036f * k, s * 0.00152f * k),
                        new P3(x + 0.0025f * k, 0.0036f * k, s * 0.00152f * k), new P3(x, 0.0036f * k, s * 0.00152f * k), new P3(0f, 0f, s), grip);
            }
            float[] bx = { 0.084f, 0.122f, 0.131f, 0.123f, 0.11f, 0.096f, 0.086f };
            float[] by = { 0.0022f, 0.0022f, 0.0008f, -0.0036f, -0.0064f, -0.0062f, -0.0035f };
            var bl = new float[bx.Length * 2];
            for (int i = 0; i < bx.Length; i++)
            {
                bl[2 * i] = bx[i] * k;
                bl[2 * i + 1] = by[i] * k;
            }
            Prim.Extrude(m, Xf.Identity, bl, 0.0006f * k, blade, blade.Darker(0.25f));
        }

        /// <summary>
        /// A dropper bottle: P h (0.075 m), r (0.015 m), bulb (1 = glass bottle with a rubber bulb pipette,
        /// 0 = plastic squeeze bottle with a pointed nozzle). Colours: bottle, label, bulb or cap.
        /// </summary>
        private static void MedEyeDropper(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.075f), 0.03f, 0.2f), r = Math.Clamp(a.P("r", 0.015f), 0.006f, 0.05f);
            bool bulb = a.P("bulb", 1f) > 0.5f;
            Rgba body = a.C(0, bulb ? "#8E5B2A" : "#F4F6F7"), label = a.C(1, bulb ? "#F4F2EC" : "#2E86C1"), cap = a.C(2, bulb ? "#1C1C1C" : "#F4F6F7");
            m.Surface = ItemSurface.Plain;
            float hb = h * (bulb ? 0.55f : 0.6f);
            new Profile().At(r * 0.92f, 0f, body).At(r, h * 0.03f, body).At(r, hb * 0.82f, body).At(r * 0.75f, hb * 0.97f, body).At(r * 0.48f, hb, body).At(r * 0.45f, hb + h * 0.04f, body)
                .Lathe(m, Xf.Identity, 18);
            Sleeve(m, Xf.Identity, r * 1.01f, hb * 0.2f, hb * 0.7f, label);
            if (bulb)
            {
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.6f, r * 0.62f, r * 0.62f, r * 0.42f }, new[] { hb, hb + 0.001f, hb + h * 0.16f, hb + h * 0.17f }, 16, cap);
                m.Surface = ItemSurface.Rubber;
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.4f, r * 0.5f, r * 0.53f, r * 0.42f, r * 0.2f, 0.0001f }, new[] { hb + h * 0.16f, hb + h * 0.21f, hb + h * 0.3f, hb + h * 0.39f, hb + h * 0.44f, hb + h * 0.45f }, 16, cap);
            }
            else
            {
                Prim.Lathe(m, Xf.Identity, new[] { r * 0.5f, r * 0.34f, r * 0.12f, 0.0001f }, new[] { hb + h * 0.03f, hb + h * 0.12f, hb + h * 0.3f, hb + h * 0.32f }, 16, cap);
            }
        }
    }
}
