using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Bags and carried cases: backpacks, duffels, satchels, handbags, totes, briefcases, suitcases, toolboxes,
    /// lunchboxes, coolers, hard cases, belt bags, carrier bags, wallets, pouches, holsters and quivers. They stand on
    /// y = 0 with their front towards +Z. Colour 0 is the main material, 1 the secondary (straps, trim, lid, handles),
    /// 2 the detail (zips, buckles, latches). Most take P <c>size</c> (0.5..1.6, default 1), a uniform scale.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterBags()
        {
            const string g = "bags";
            Add(g, "backpack", ItemPose.Upright, (m, a) => BagBackpack(m, a));
            Add(g, "backpack_worn", ItemPose.Upright, (m, a) => BagBackpack(m, a, true));
            Add(g, "duffel", ItemPose.Upright, (m, a) => BagDuffel(m, a));
            Add(g, "duffel_worn", ItemPose.Upright, (m, a) => BagDuffel(m, a, true));
            Add(g, "satchel", ItemPose.Upright, BagSatchel);
            Add(g, "handbag", ItemPose.Upright, BagHandbag);
            Add(g, "tote", ItemPose.Upright, BagTote);
            Add(g, "briefcase", ItemPose.Upright, BagBriefcase);
            Add(g, "suitcase", ItemPose.Upright, BagSuitcase);
            Add(g, "toolbox", ItemPose.Upright, BagToolbox);
            Add(g, "lunchbox", ItemPose.Upright, BagLunchbox);
            Add(g, "cooler", ItemPose.Upright, BagCooler);
            Add(g, "hard_case", ItemPose.Upright, BagHardCase);
            Add(g, "fanny_pack", ItemPose.Upright, BagFannyPack);
            Add(g, "shopping_bag", ItemPose.Upright, BagShopping);
            Add(g, "garbage_bag", ItemPose.Upright, BagGarbage);
            Add(g, "paper_bag", ItemPose.Upright, BagPaper);
            Add(g, "wallet", ItemPose.Flat, BagWallet);
            Add(g, "pouch", ItemPose.Upright, BagPouch);
            Add(g, "holster", ItemPose.Upright, BagHolster);
            Add(g, "quiver", ItemPose.Upright, BagQuiver);
        }

        /// <summary>The uniform scale of a bag (P size, 0.5..1.6).</summary>
        private static float BagSize(ShapeArgs a) => WearP(a, "size", 1f, 0.5f, 1.6f);

        /// <summary>Scales everything built so far about the origin (bags are built at size 1, then scaled).</summary>
        private static void BagScale(ItemMesh m, float k)
        {
            if (Math.Abs(k - 1f) > 1e-4f) m.Transform(Xf.Scale(k));
        }

        /// <summary>A zip: a thin metal track along a path and a pull tab at its start.</summary>
        private static void BagZip(ItemMesh m, P3[] path, P3 across, Rgba c, float width = 0.008f)
        {
            m.Surface = ItemSurface.Metal;
            WearRibbon(m, Xf.Identity, path, across, width, 0.004f, c);
            P3 p = path[0], t = (path[1] - path[0]).Normalized(P3.Right);
            Prim.Box(m, Xf.Move(p + t * 0.006f + new P3(0f, -0.012f, 0f)), 0.01f, 0.022f, 0.004f, c);
        }

        /// <summary>A buckle frame (two bars and two sides) facing +Z, centred on p.</summary>
        private static void BagBuckle(ItemMesh m, Xf xf, float w, float h, Rgba c)
        {
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, xf * Xf.Move(0f, h * 0.5f, 0f), w, h * 0.2f, 0.006f, c);
            Prim.Box(m, xf * Xf.Move(0f, -h * 0.5f, 0f), w, h * 0.2f, 0.006f, c);
            Prim.Box(m, xf * Xf.Move(-w * 0.5f, 0f, 0f), w * 0.15f, h, 0.006f, c);
            Prim.Box(m, xf * Xf.Move(w * 0.5f, 0f, 0f), w * 0.15f, h, 0.006f, c);
            Prim.Box(m, xf, w * 0.8f, h * 0.18f, 0.008f, c.Darker(0.15f));
        }

        /// <summary>An arched carry handle over the top from (−span, y) to (span, y) in the plane z, rising <paramref name="rise"/>.</summary>
        private static P3[] BagArch(float span, float y, float z, float rise, int n = 10)
        {
            var pts = new P3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = MathF.PI * i / n;
                pts[i] = new P3(-span * MathF.Cos(t), y + rise * MathF.Pow(Math.Max(0f, MathF.Sin(t)), 0.7f), z);
            }
            return pts;
        }

        /// <summary>
        /// A hiking backpack: main bag, front pocket, zips, grab handle, padded shoulder straps and side compression
        /// straps: P size, frame (flag: an external aluminium frame), pattern. Colours: cloth, straps and base, zips and buckles.
        /// On the back (<paramref name="worn"/>, the shape "backpack_worn") the shoulder straps are left to the wearer.
        /// </summary>
        private static void BagBackpack(ItemMesh m, ShapeArgs a, bool worn = false)
        {
            Rgba body = a.C(0, "#4A5A3C"), strap = a.C(1, "#2B2B2B"), zip = a.C(2, "#1E1E1E");
            int pattern = WearPatternOf(a);
            bool frame = a.Flag("frame");
            float y0 = frame ? 0.06f : 0f, w = 0.32f, h = 0.46f, d = 0.2f;
            m.Surface = ItemSurface.Fabric;
            Func<float, WearSec> sec = s =>
            {
                float top = s < 0.82f ? 1f : MathF.Sqrt(Math.Max(0f, 1f - (s - 0.82f) / 0.18f));
                float ww = (w * 0.5f) * (s < 0.82f ? 1f : 0.55f + 0.45f * top) * (0.94f + 0.06f * WearSmooth(0f, 0.3f, s));
                return new WearSec(0f, y0 + s * h, ww, d * 0.5f * (0.25f + 0.75f * top), d * 0.5f * (0.25f + 0.75f * top));
            };
            Rgba pocket = pattern == 0 ? body.Darker(0.06f) : WearPattern(pattern, body, strap, new WearSpot { P = new P3(0.3f, 0.2f, 0.2f), Row = 1, Col = 1 });
            WearLoft(m, Xf.Identity, 14, 14, sec, q => q.Row < 1 ? strap : WearPattern(pattern, body, strap, q), 0.18f, null, strap, pattern == 0 ? body : pocket);
            Prim.RoundBox(m, Xf.Move(0f, y0 + 0.14f, d * 0.5f + 0.02f), 0.24f, 0.19f, 0.07f, 0.55f, pocket, 16);
            var pz = new List<P3>();
            for (int i = 0; i <= 8; i++)
            {
                float t = MathF.PI * i / 8f;
                pz.Add(new P3(-0.105f * MathF.Cos(t), y0 + 0.19f + 0.04f * MathF.Sin(t), d * 0.5f + 0.057f - 0.008f * MathF.Pow(MathF.Cos(t), 2f)));
            }
            BagZip(m, pz.ToArray(), P3.Up, zip);
            var mz = new List<P3>();
            for (int i = 0; i <= 12; i++)
            {
                float u = -0.9f + 1.8f * i / 12f;
                WearSurface(sec, null, 0.18f, 0.84f + 0.12f * (1f - u * u), u, true, out P3 p, out P3 n);
                mz.Add(p + n * 0.003f);
            }
            BagZip(m, mz.ToArray(), P3.Up, zip);
            m.Surface = ItemSurface.Fabric;
            WearRibbon(m, Xf.Identity, BagArch(0.035f, y0 + h - 0.005f, -0.03f, 0.035f, 6), P3.Forward, 0.02f, 0.006f, strap);
            foreach (float side in new[] { -1f, 1f })
            {
                if (!worn) WearRibbon(m, Xf.Identity, new[]
                {
                    new P3(side * 0.06f, y0 + h - 0.05f, -d * 0.5f + 0.01f), new P3(side * 0.08f, y0 + h - 0.1f, -d * 0.5f - 0.04f), new P3(side * 0.1f, y0 + 0.25f, -d * 0.5f - 0.055f),
                    new P3(side * 0.12f, y0 + 0.1f, -d * 0.5f - 0.03f), new P3(side * 0.13f, y0 + 0.04f, -d * 0.5f + 0.01f)
                }, P3.Right, 0.06f, 0.016f, strap);
                foreach (float y in new[] { 0.17f, 0.32f })
                {
                    WearRibbon(m, Xf.Identity, new[] { new P3(side * (w * 0.5f + 0.004f), y0 + y, -d * 0.42f), new P3(side * (w * 0.5f + 0.008f), y0 + y, 0f), new P3(side * (w * 0.5f + 0.004f), y0 + y, d * 0.42f) },
                        P3.Up, 0.022f, 0.004f, strap);
                    BagBuckle(m, Xf.Move(side * (w * 0.5f + 0.01f), y0 + y, d * 0.18f) * Xf.RotY(side * 90f), 0.03f, 0.026f, zip);
                    m.Surface = ItemSurface.Fabric;
                }
            }
            if (frame)
            {
                m.Surface = ItemSurface.Metal;
                float z = -d * 0.5f - (worn ? 0.02f : 0.075f);
                foreach (float side in new[] { -1f, 1f })
                    Prim.Tube(m, Xf.Identity, new[] { new P3(side * 0.16f, 0f, z + 0.03f), new P3(side * 0.16f, 0.05f, z), new P3(side * 0.16f, 0.6f, z), new P3(side * 0.14f, 0.66f, z + 0.02f) },
                        new[] { 0.009f }, 8, Steel);
                foreach (float y in new[] { 0.08f, 0.38f, 0.6f }) Prim.Rod(m, Xf.Identity, new P3(-0.16f, y, z), new P3(0.16f, y, z), 0.007f, 8, Steel);
                m.Surface = ItemSurface.Fabric;
                Prim.Box(m, Xf.Move(0f, 0.25f, z + 0.005f), 0.3f, 0.06f, 0.01f, strap);
            }
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// A duffel bag lying on its side: zip along the top, two carry handles and a shoulder strap: P size, l (length,
        /// 0.56; 0.3..1), pattern. Colours: cloth, ends and handles, zip. On the back (<paramref name="worn"/>, the shape
        /// "duffel_worn") the shoulder strap is left to the wearer.
        /// </summary>
        private static void BagDuffel(ItemMesh m, ShapeArgs a, bool worn = false)
        {
            Rgba body = a.C(0, "#2F3B4A"), trim = a.C(1, "#1E242C"), zip = a.C(2, "#B9BDC2");
            int pattern = WearPatternOf(a);
            float l = WearP(a, "l", 0.56f, 0.3f, 1f), r = 0.15f;
            m.Surface = ItemSurface.Fabric;
            Xf xf = Xf.Move(-l * 0.5f, r, 0f) * Xf.RotZ(-90f);
            Func<float, WearSec> sec = s =>
            {
                float e = Math.Min(s, 1f - s) * l / 0.06f;
                float k = e >= 1f ? 1f : 0.55f + 0.45f * MathF.Sqrt(Math.Max(0f, e));
                return new WearSec(0f, s * l, r * k, r * k, r * k);
            };
            WearLoft(m, xf, 18, 14, sec, q => q.S < 0.07f || q.S > 0.93f ? trim : WearPattern(pattern, body, trim, q), 0.5f, null, trim, trim);
            var zp = new List<P3>();
            for (int i = 0; i <= 10; i++) zp.Add(new P3(-l * 0.4f + l * 0.8f * i / 10f, 2f * r + 0.003f, 0f));
            BagZip(m, zp.ToArray(), P3.Forward, zip, 0.01f);
            m.Surface = ItemSurface.Fabric;
            foreach (float x in new[] { -0.09f, 0.09f })
            {
                var loop = new List<P3>();
                for (int i = 0; i <= 12; i++)
                {
                    float t = MathF.PI * (0.1f + 0.8f * i / 12f);
                    float rr = r + 0.004f + (i > 3 && i < 9 ? 0.06f * MathF.Sin(MathF.PI * (i - 3) / 6f) : 0f);
                    loop.Add(new P3(x * l / 0.56f, r + rr * MathF.Sin(t), rr * MathF.Cos(t)));
                }
                WearRibbon(m, Xf.Identity, loop.ToArray(), P3.Right, 0.035f, 0.006f, trim);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                m.Surface = ItemSurface.Metal;
                Prim.Torus(m, Xf.Move(side * (l * 0.5f - 0.01f), r * 1.55f, 0f) * Xf.RotZ(90f), 0.016f, 0.0035f, 10, 5, zip);
            }
            m.Surface = ItemSurface.Fabric;
            if (!worn) WearRibbon(m, Xf.Identity, new[]
            {
                new P3(-l * 0.5f, r * 1.55f, 0.02f), new P3(-l * 0.42f, r * 2f + 0.1f, 0.03f), new P3(0f, r * 2f + 0.17f, 0.03f), new P3(l * 0.42f, r * 2f + 0.1f, 0.03f),
                new P3(l * 0.5f, r * 1.55f, 0.02f)
            }, P3.Forward, 0.006f, 0.04f, trim);
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// A leather satchel with a flap, two buckled straps and a shoulder strap: P size, flag canvas. Colours: leather,
        /// straps, buckles.
        /// </summary>
        private static void BagSatchel(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#7A5232"), strap = a.C(1, "#5A3B22"), buckle = a.C(2, "#C2A15A");
            float w = 0.34f, h = 0.26f, d = 0.1f;
            m.Surface = a.Flag("canvas") ? ItemSurface.Fabric : ItemSurface.Leather;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.3f, body, 16);
            // Lighter than the body, which shows below it: a flap of the same colour made one dark block of the two.
            Rgba flap = body.Lighter(0.14f);
            Prim.Box(m, Xf.Move(0f, h + 0.004f, 0f), w * 0.98f, 0.01f, d * 1.02f, flap);
            var o = new List<float>();
            float fy0 = 0.095f, r = 0.05f;
            o.Add(-w * 0.49f);
            o.Add(h + 0.008f);
            for (int i = 0; i <= 5; i++)
            {
                float t = MathF.PI * (1f + 0.5f * i / 5f);
                o.Add(-w * 0.49f + r + r * MathF.Cos(t));
                o.Add(fy0 + r + r * MathF.Sin(t));
            }
            for (int i = 0; i <= 5; i++)
            {
                float t = MathF.PI * (1.5f + 0.5f * i / 5f);
                o.Add(w * 0.49f - r + r * MathF.Cos(t));
                o.Add(fy0 + r + r * MathF.Sin(t));
            }
            o.Add(w * 0.49f);
            o.Add(h + 0.008f);
            Prim.Extrude(m, Xf.Move(0f, 0f, d * 0.5f + 0.005f), o.ToArray(), 0.01f, flap, flap.Darker(0.2f));
            foreach (float x in new[] { -0.09f, 0.09f })
            {
                WearRibbon(m, Xf.Identity, new[] { new P3(x, h + 0.01f, d * 0.5f + 0.011f), new P3(x, 0.12f, d * 0.5f + 0.012f), new P3(x, 0.035f, d * 0.5f + 0.002f) },
                    P3.Right, 0.026f, 0.004f, strap);
                BagBuckle(m, Xf.Move(x, 0.085f, d * 0.5f + 0.016f), 0.034f, 0.03f, buckle);
                m.Surface = ItemSurface.Leather;
            }
            // The shoulder strap has fallen: loosely over the top and down beside the bag. Standing up in a bow it made a padlock of it.
            float x1 = w * 0.5f;
            WearRibbon(m, Xf.Identity, new[]
            {
                new P3(-x1 - 0.004f, h * 0.72f, 0f), new P3(-x1 - 0.006f, h * 0.95f, -0.004f), new P3(-x1 * 0.86f, h + 0.036f, -0.01f), new P3(-x1 * 0.45f, h + 0.052f, -0.014f),
                new P3(x1 * 0.1f, h + 0.044f, -0.014f), new P3(x1 * 0.62f, h + 0.048f, -0.008f), new P3(x1 + 0.022f, h + 0.02f, 0.004f), new P3(x1 + 0.066f, h * 0.7f, 0.018f),
                new P3(x1 + 0.082f, h * 0.36f, 0.028f), new P3(x1 + 0.074f, 0.045f, 0.034f), new P3(x1 + 0.05f, 0.012f, 0.032f), new P3(x1 + 0.026f, 0.04f, 0.022f),
                new P3(x1 + 0.01f, h * 0.36f, 0.008f), new P3(x1 + 0.004f, h * 0.72f, 0f)
            }, P3.Forward, 0.034f, 0.009f, strap);
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// A structured handbag, wider at the base, with two rolled handles, a zip and a clasp: P size. Colours: leather,
        /// handles and trim, hardware.
        /// </summary>
        private static void BagHandbag(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#6E2E34"), handle = a.C(1, "#4A1E22"), metal = a.C(2, "#C9A44C");
            float h = 0.22f;
            Func<float, WearSec> sec = s =>
            {
                float d = WearLerp(0.065f, 0.04f, s);
                return new WearSec(0f, s * h, WearLerp(0.165f, 0.13f, s), d, d);
            };
            m.Surface = ItemSurface.Leather;
            WearLoft(m, Xf.Identity, 8, 14, sec, q => q.Row == 0 ? handle : body, 0.18f, null, handle, body.Darker(0.12f));
            m.Surface = ItemSurface.Metal;
            var zp = new List<P3>();
            for (int i = 0; i <= 8; i++) zp.Add(new P3(-0.11f + 0.22f * i / 8f, h + 0.002f, 0f));
            WearRibbon(m, Xf.Identity, zp.ToArray(), P3.Forward, 0.008f, 0.004f, metal);
            Prim.Box(m, Xf.Move(0f, h - 0.035f, 0.043f), 0.036f, 0.026f, 0.008f, metal);
            m.Surface = ItemSurface.Leather;
            foreach (float z in new[] { -0.025f, 0.025f })
            {
                Prim.Torus(m, Xf.Move(0f, h - 0.004f, z) * Xf.RotX(-90f) * Xf.Scale(1f, 1f, 1.15f), 0.072f, 0.009f, 18, 6, handle, 180f);
                m.Surface = ItemSurface.Metal;
                foreach (float x in new[] { -0.072f, 0.072f }) Prim.Box(m, Xf.Move(x, h - 0.002f, z), 0.022f, 0.02f, 0.018f, metal);
                m.Surface = ItemSurface.Leather;
            }
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// An open canvas tote bag with two long straps: P size, pattern. Colours: canvas, straps and base band, print
        /// (a plain block on the front; alpha 0 = none).
        /// </summary>
        private static void BagTote(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#D8CDB4"), strap = a.C(1, "#8A6E4B"), print = a.C(2, "#00000000");
            int pattern = WearPatternOf(a);
            float h = 0.38f;
            Func<float, WearSec> sec = s => new WearSec(0f, s * h, WearLerp(0.18f, 0.195f, s), WearLerp(0.06f, 0.045f, s), WearLerp(0.06f, 0.045f, s));
            m.Surface = ItemSurface.Fabric;
            WearLoft(m, Xf.Identity, 12, 14, sec, q =>
            {
                if (q.Row < 2) return strap;
                if (print.A > 0.5f && q.Front && q.S > 0.35f && q.S < 0.7f && Math.Abs(q.U) < 0.42f) return print;
                return WearPattern(pattern, body, strap, q);
            }, 0.25f, null, strap, Mix(body, Black, 0.55f));
            foreach (float z in new[] { 0.046f, -0.046f })
            {
                var arc = new List<P3>();
                for (int i = 0; i <= 12; i++)
                {
                    float t = MathF.PI * i / 12f;
                    arc.Add(new P3(-0.085f * MathF.Cos(t), h - 0.06f + 0.3f * MathF.Pow(Math.Max(0f, MathF.Sin(t)), 0.75f), z * (i == 0 || i == 12 ? 1.06f : 1f)));
                }
                WearRibbon(m, Xf.Identity, arc.ToArray(), P3.Forward, 0.005f, 0.032f, strap);
            }
            BagScale(m, BagSize(a));
        }

        /// <summary>A hard briefcase with a top handle, two latches and the lid seam: P size, flag plastic. Colours: leather, handle and seam, latches.</summary>
        private static void BagBriefcase(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#4A3022"), trim = a.C(1, "#2E1E15"), metal = a.C(2, "#C2A15A");
            float w = 0.44f, h = 0.32f, d = 0.1f;
            m.Surface = a.Flag("plastic") ? ItemSurface.Plain : ItemSurface.Leather;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.12f, body, 16);
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w + 0.006f, h + 0.006f, 0.012f, 0.1f, trim, 12);
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.065f, h, 0f), new P3(-0.06f, h + 0.045f, 0f), new P3(0.06f, h + 0.045f, 0f), new P3(0.065f, h, 0f) },
                new[] { 0.011f }, 8, trim);
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -0.065f, 0.065f }) Prim.Box(m, Xf.Move(x, h + 0.004f, 0f), 0.022f, 0.012f, 0.03f, metal);
            foreach (float x in new[] { -0.14f, 0.14f })
            {
                Prim.Box(m, Xf.Move(x, h - 0.03f, d * 0.5f + 0.004f), 0.04f, 0.03f, 0.008f, metal);
                Prim.Box(m, Xf.Move(x, h - 0.03f, d * 0.5f + 0.009f), 0.026f, 0.012f, 0.004f, metal.Darker(0.25f));
            }
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// A hard-shell trolley suitcase: ribbed front, zip band, telescopic handle, top handle and wheels: P size.
        /// Colours: shell, handles, wheels and zip band, metal (handle rods).
        /// </summary>
        private static void BagSuitcase(ItemMesh m, ShapeArgs a)
        {
            Rgba shell = a.C(0, "#4A5560"), trim = a.C(1, "#1E1E1E"), metal = a.C(2, "#9AA0A6");
            float w = 0.42f, h = 0.6f, d = 0.25f, y0 = 0.035f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, y0 + h * 0.5f, 0f), w, h, d, 0.22f, shell, 18);
            Prim.RoundBox(m, Xf.Move(0f, y0 + h * 0.5f, 0f), w + 0.008f, h + 0.008f, 0.02f, 0.2f, trim, 14);
            foreach (float z in new[] { d * 0.5f, -d * 0.5f })
                for (int i = 0; i < 4; i++)
                {
                    float x = -0.12f + 0.08f * i;
                    Prim.RoundBox(m, Xf.Move(x, y0 + h * 0.5f, z), 0.022f, h * 0.84f, 0.014f, 0.8f, shell.Lighter(0.06f), 8);
                }
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -0.09f, 0.09f }) Prim.Rod(m, Xf.Identity, new P3(x, y0 + h - 0.02f, -d * 0.36f), new P3(x, y0 + h + 0.2f, -d * 0.36f), 0.009f, 8, metal);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, y0 + h + 0.21f, -d * 0.36f), 0.22f, 0.035f, 0.035f, 0.7f, trim, 10);
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.06f, y0 + h - 0.005f, 0.03f), new P3(-0.055f, y0 + h + 0.03f, 0.03f), new P3(0.055f, y0 + h + 0.03f, 0.03f), new P3(0.06f, y0 + h - 0.005f, 0.03f) },
                new[] { 0.01f }, 8, trim);
            m.Surface = ItemSurface.Rubber;
            foreach (float x in new[] { -w * 0.4f, w * 0.4f })
                foreach (float z in new[] { -d * 0.36f, d * 0.36f })
                {
                    Prim.Box(m, Xf.Move(x, y0 + 0.008f, z), 0.04f, 0.02f, 0.04f, trim);
                    Prim.Cylinder(m, Xf.Move(x - 0.008f, y0 * 0.6f, z) * Xf.RotZ(90f), y0 * 0.6f, 0.016f, 10, trim);
                }
            BagScale(m, BagSize(a));
        }

        /// <summary>A metal toolbox with a hipped lid, a carry handle and two latches: P size, flag plastic. Colours: body, handle and seam, latches.</summary>
        private static void BagToolbox(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#B03A2E"), trim = a.C(1, "#2B2B2B"), metal = a.C(2, "#B8BCC2");
            float w = 0.46f, h = 0.15f, d = 0.2f;
            m.Surface = a.Flag("plastic") ? ItemSurface.Plain : ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, body);
            Prim.Box(m, Xf.Move(0f, h + 0.004f, 0f), w + 0.004f, 0.008f, d + 0.004f, body.Darker(0.25f));
            Prim.Extrude(m, Xf.Move(0f, h + 0.008f, 0f) * Xf.RotY(90f), new[] { -d * 0.5f, 0f, d * 0.5f, 0f, d * 0.3f, 0.055f, -d * 0.3f, 0.055f }, w, body, body.Darker(0.08f));
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -0.15f, 0.15f })
            {
                Prim.Box(m, Xf.Move(x, h - 0.01f, d * 0.5f + 0.004f), 0.04f, 0.04f, 0.008f, metal);
                Prim.Box(m, Xf.Move(x, h + 0.016f, d * 0.5f - 0.008f) * Xf.RotX(-35f), 0.03f, 0.03f, 0.006f, metal);
            }
            foreach (float x in new[] { -0.11f, 0.11f }) Prim.Box(m, Xf.Move(x, h + 0.075f, 0f), 0.012f, 0.04f, 0.02f, metal);
            m.Surface = ItemSurface.Plain;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.11f, h + 0.085f, 0f), new P3(-0.1f, h + 0.1f, 0f), new P3(0.1f, h + 0.1f, 0f), new P3(0.11f, h + 0.085f, 0f) },
                new[] { 0.012f }, 8, trim);
            BagScale(m, BagSize(a));
        }

        /// <summary>A dome-topped lunchbox with a wire handle and a latch: P size, flag plastic. Colours: body, handle and seam, latch.</summary>
        private static void BagLunchbox(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#3E6E8E"), trim = a.C(1, "#2B2B2B"), metal = a.C(2, "#B8BCC2");
            float w = 0.25f, h = 0.12f, d = 0.13f;
            m.Surface = a.Flag("plastic") ? ItemSurface.Plain : ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.12f, body, 14);
            var arch = new List<float>();
            for (int i = 0; i <= 10; i++)
            {
                float t = MathF.PI * i / 10f;
                arch.Add(d * 0.49f * MathF.Cos(t));
                arch.Add(0.065f * MathF.Sin(t));
            }
            Prim.Extrude(m, Xf.Move(0f, h + 0.004f, 0f) * Xf.RotY(90f), arch.ToArray(), w * 0.99f, body.Lighter(0.05f), body.Lighter(0.05f));
            Prim.Box(m, Xf.Move(0f, h + 0.002f, 0f), w + 0.003f, 0.008f, d + 0.003f, trim);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, h - 0.004f, d * 0.5f + 0.004f), 0.03f, 0.03f, 0.007f, metal);
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.07f, h + 0.06f, 0f), new P3(-0.06f, h + 0.1f, 0f), new P3(0.06f, h + 0.1f, 0f), new P3(0.07f, h + 0.06f, 0f) },
                new[] { 0.005f }, 6, metal);
            m.Surface = ItemSurface.Plain;
            Prim.Rod(m, Xf.Identity, new P3(-0.045f, h + 0.1f, 0f), new P3(0.045f, h + 0.1f, 0f), 0.011f, 8, trim);
            BagScale(m, BagSize(a));
        }

        /// <summary>An insulated cool box with a white lid, side handles and a drain plug: P size. Colours: body, lid and handles, latch and plug.</summary>
        private static void BagCooler(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#2E6FA0"), lid = a.C(1, "#EDEDED"), detail = a.C(2, "#9AA0A6");
            float w = 0.5f, h = 0.25f, d = 0.3f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.25f, body, 16);
            Prim.RoundBox(m, Xf.Move(0f, h + 0.028f, 0f), w + 0.012f, 0.06f, d + 0.012f, 0.35f, lid, 16);
            Prim.RoundBox(m, Xf.Move(0f, h + 0.06f, 0f), w * 0.7f, 0.012f, d * 0.6f, 0.6f, lid.Darker(0.06f), 10);
            foreach (float side in new[] { -1f, 1f })
            {
                Prim.Box(m, Xf.Move(side * (w * 0.5f + 0.012f), h - 0.035f, 0f), 0.022f, 0.035f, 0.13f, lid);
                Prim.Box(m, Xf.Move(side * (w * 0.5f + 0.004f), h - 0.06f, 0f), 0.012f, 0.015f, 0.1f, body.Darker(0.3f));
            }
            Prim.Box(m, Xf.Move(0f, h - 0.012f, d * 0.5f + 0.008f), 0.06f, 0.04f, 0.012f, detail);
            Prim.Cylinder(m, Xf.Move(w * 0.33f, 0.035f, d * 0.5f - 0.004f) * Xf.RotX(90f), 0.013f, 0.014f, 10, detail);
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// A rugged hard case standing on its edge, handle up: P l (length, 0.55; 0.3..1.4; 1.1 = a long rifle case),
        /// size. Colours: shell, latches and handle, padlock rings.
        /// </summary>
        private static void BagHardCase(ItemMesh m, ShapeArgs a)
        {
            Rgba shell = a.C(0, "#2B2B2B"), latch = a.C(1, "#4A4D50"), ring = a.C(2, "#C9CDD2");
            float l = WearP(a, "l", 0.55f, 0.3f, 1.4f), h = WearLerp(0.34f, 0.38f, WearClamp((l - 0.5f) / 0.6f, 0f, 1f)), d = 0.14f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), l, h, d, 0.16f, shell, 16);
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), l + 0.01f, h + 0.01f, 0.026f, 0.12f, shell.Darker(0.2f), 12);
            foreach (float z in new[] { d * 0.5f, -d * 0.5f })
            {
                Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, z), l - 0.12f, h - 0.1f, 0.012f, 0.5f, shell.Lighter(0.07f), 10);
                foreach (float x in new[] { -(l * 0.5f - 0.035f), l * 0.5f - 0.035f })
                    Prim.RoundBox(m, Xf.Move(x, h * 0.5f, z), 0.014f, h - 0.06f, 0.01f, 0.8f, shell.Lighter(0.04f), 8);
            }
            int n = (int)WearClamp(MathF.Round(l / 0.28f), 2f, 5f);
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : WearLerp(-l * 0.36f, l * 0.36f, i / (float)(n - 1));
                if (n % 2 == 1 && i == n / 2) continue;
                Prim.Box(m, Xf.Move(x, h + 0.008f, 0f), 0.06f, 0.02f, 0.05f, latch);
                Prim.Box(m, Xf.Move(x, h - 0.012f, 0.028f), 0.06f, 0.04f, 0.012f, latch);
            }
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.07f, h, 0f), new P3(-0.06f, h + 0.045f, 0f), new P3(0.06f, h + 0.045f, 0f), new P3(0.07f, h, 0f) },
                new[] { 0.013f }, 8, latch);
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -(l * 0.5f - 0.03f), l * 0.5f - 0.03f })
                Prim.Torus(m, Xf.Move(x, h + 0.008f, 0f) * Xf.RotZ(90f), 0.012f, 0.0035f, 10, 5, ring);
            m.Surface = ItemSurface.Rubber;
            foreach (float x in new[] { -l * 0.38f, l * 0.38f }) Prim.Box(m, Xf.Move(x, 0.004f, 0f), 0.05f, 0.008f, d * 0.7f, Black);
            BagScale(m, BagSize(a));
        }

        /// <summary>A curved belt bag with a zip and a buckled waist strap: P size, pattern. Colours: cloth, strap, zip and buckle.</summary>
        private static void BagFannyPack(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#4B6478"), strap = a.C(1, "#2B2B2B"), zip = a.C(2, "#C9CDD2");
            int pattern = WearPatternOf(a);
            float y = 0.075f;
            m.Surface = ItemSurface.Fabric;
            Xf xf = Xf.Scale(1f, 1f, 0.62f);
            var path = new P3[9];
            var rad = new float[9];
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f, x = -0.16f + 0.32f * t;
                path[i] = new P3(x, y + 0.035f * (2f * t - 1f) * (2f * t - 1f), 0f);
                rad[i] = 0.068f * MathF.Pow(Math.Max(0.05f, MathF.Sin(MathF.PI * WearLerp(0.04f, 0.96f, t))), 0.55f);
            }
            Rgba fill = pattern == 0 ? body : WearPattern(pattern, body, strap, new WearSpot { P = new P3(0.4f, 0.2f, 0.1f), Row = 1, Col = 2 });
            Prim.Tube(m, xf, path, rad, 14, fill);
            var top = new P3[7];
            for (int i = 0; i <= 6; i++)
            {
                int k = 1 + i;
                top[i] = new P3(path[k].X, path[k].Y + rad[k] * 0.72f, rad[k] * 0.62f * 0.62f);
            }
            BagZip(m, top, P3.Forward, zip);
            m.Surface = ItemSurface.Fabric;
            var loop = new List<P3>();
            for (int i = 0; i <= 20; i++)
            {
                float t = MathF.PI * (-0.1f + 1.2f * i / 20f);
                loop.Add(new P3(0.2f * MathF.Cos(t), y, -0.02f - 0.15f * MathF.Sin(t)));
            }
            WearRibbon(m, Xf.Identity, loop.ToArray(), P3.Up, 0.028f, 0.004f, strap);
            BagBuckle(m, Xf.Move(-0.19f, y, -0.07f) * Xf.RotY(-70f), 0.04f, 0.034f, zip);
            BagScale(m, BagSize(a));
        }

        /// <summary>A filled plastic carrier bag with loop handles: P size. Colours: plastic, printed band, detail.</summary>
        private static void BagShopping(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#EDEDEA"), band = a.C(1, "#3B6EA5");
            float h = 0.3f;
            Func<float, WearSec> sec = s =>
            {
                float top = s < 0.85f ? 1f : MathF.Sqrt(Math.Max(0f, 1f - (s - 0.85f) / 0.15f));
                float d = WearLerp(0.08f, 0.06f, s) * (0.3f + 0.7f * top) * (0.75f + 0.25f * WearSmooth(0f, 0.25f, s));
                return new WearSec(0f, s * h, WearLerp(0.15f, 0.14f, s) + 0.01f * MathF.Sin(MathF.PI * s), d, d);
            };
            m.Surface = ItemSurface.Plain;
            WearLoft(m, Xf.Identity, 12, 14, sec, q => q.S > 0.45f && q.S < 0.6f ? band : body, 0.4f, null, body, body.Darker(0.25f));
            foreach (float side in new[] { -1f, 1f })
                Prim.Torus(m, Xf.Move(side * 0.085f, h - 0.012f, 0f) * Xf.RotX(-90f) * Xf.Scale(1f, 1f, 1.6f), 0.042f, 0.009f, 12, 5, body.Darker(0.04f), 180f);
            BagScale(m, BagSize(a));
        }

        /// <summary>A full bin bag, lumpy, gathered and tied at the top: P size. Colours: plastic, tie ears, drawstring.</summary>
        private static void BagGarbage(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#1E1F22"), ears = a.C(1, a.Art.Color(0, "#1E1F22")), tie = a.C(2, "#D4B13A");
            m.Surface = ItemSurface.Plain;
            int start = m.VertexCount;
            Prim.Blob(m, Xf.Move(0f, 0.27f, 0f), 0.24f, 0.27f, 0.21f, 0.75f, 0.85f, 24, body);
            for (int i = start; i < m.VertexCount; i++)
            {
                P3 p = m.Positions[i];
                float k = (WearNoise(p * 9f + new P3(0.3f, 0.1f, 0.7f)) - 0.5f) * 0.05f;
                if (p.Y < 0.02f) k = Math.Min(0f, k) * 0.3f;
                m.Positions[i] = p + m.Normals[i] * k;
            }
            Prim.Lathe(m, Xf.Move(0f, 0.5f, 0f), new[] { 0.09f, 0.035f, 0.025f }, new[] { 0f, 0.05f, 0.08f }, 12, body);
            Prim.Sphere(m, Xf.Move(0f, 0.59f, 0f), 0.03f, ears, 10);
            foreach (float side in new[] { -1f, 1f })
                Prim.Blob(m, Xf.Move(side * 0.045f, 0.625f, 0f) * Xf.RotZ(-side * 40f), 0.02f, 0.05f, 0.007f, 0.8f, 0.8f, 10, ears);
            m.Surface = ItemSurface.Plain;
            Prim.Torus(m, Xf.Move(0f, 0.565f, 0f), 0.028f, 0.004f, 12, 4, tie);
            BagScale(m, BagSize(a));
        }

        /// <summary>An open kraft paper grocery bag: P size, full (flag: bread and greens sticking out). Colours: paper, rim fold, contents.</summary>
        private static void BagPaper(ItemMesh m, ShapeArgs a)
        {
            Rgba paper = a.C(0, "#B98A5A"), rim = a.C(1, "#A97C50"), stuff = a.C(2, "#5E8C3A");
            float w = 0.28f, h = 0.34f, d = 0.17f, t = 0.004f;
            Rgba inside = paper.Darker(0.3f), side = paper.Darker(0.06f);
            m.Surface = ItemSurface.Matte;
            Prim.Box6(m, Xf.Move(0f, h * 0.5f, d * 0.5f), w, h, t, paper, paper, paper, paper, paper, inside);
            Prim.Box6(m, Xf.Move(0f, h * 0.5f, -d * 0.5f), w, h, t, paper, paper, paper, paper, inside, paper);
            Prim.Box6(m, Xf.Move(w * 0.5f, h * 0.5f, 0f), t, h, d, side, inside, side, side, side, side);
            Prim.Box6(m, Xf.Move(-w * 0.5f, h * 0.5f, 0f), t, h, d, inside, side, side, side, side, side);
            Prim.Box(m, Xf.Move(0f, t * 0.5f, 0f), w, t, d, inside);
            Prim.Box(m, Xf.Move(0f, h - 0.02f, d * 0.5f + 0.003f), w + 0.004f, 0.04f, 0.003f, rim);
            Prim.Box(m, Xf.Move(w * 0.5f + 0.003f, h - 0.02f, 0f), 0.003f, 0.04f, d, rim);
            Prim.Box(m, Xf.Move(w * 0.5f + 0.0025f, h * 0.45f, 0f), 0.002f, h * 0.8f, 0.004f, paper.Darker(0.25f));
            if (a.Flag("full"))
            {
                Prim.Blob(m, Xf.Move(-0.06f, h + 0.05f, -0.02f) * Xf.RotZ(18f), 0.035f, 0.16f, 0.035f, 0.9f, 0.9f, 12, new Rgba(0.82f, 0.62f, 0.36f));
                Prim.Ellipsoid(m, Xf.Move(0.06f, h + 0.01f, 0.01f), 0.07f, 0.05f, 0.06f, stuff, 12);
                Prim.Ellipsoid(m, Xf.Move(0.02f, h, -0.04f), 0.06f, 0.045f, 0.05f, stuff.Lighter(0.15f), 12);
            }
            BagScale(m, BagSize(a));
        }

        /// <summary>A folded bifold wallet lying flat, stitched, a card peeking out: P size. Colours: leather, stitching, card.</summary>
        private static void BagWallet(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#4A3022"), stitch = a.C(1, "#C9B48A"), card = a.C(2, "#3A7CA5");
            float w = 0.115f, d = 0.09f, h = 0.02f;
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0.012f, h * 0.6f, -0.012f), 0.085f, 0.006f, 0.054f, card);
            m.Surface = ItemSurface.Leather;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.4f, body, 16);
            Prim.Box(m, Xf.Move(0f, h * 0.5f + 0.0002f, 0f), w * 0.985f, 0.0015f, d * 0.985f, body.Darker(0.3f));
            var loop = new List<P3>();
            float rx = w * 0.5f - 0.007f, rz = d * 0.5f - 0.007f;
            loop.Add(new P3(-rx, h + 0.0004f, -rz));
            loop.Add(new P3(rx, h + 0.0004f, -rz));
            loop.Add(new P3(rx, h + 0.0004f, rz));
            loop.Add(new P3(-rx, h + 0.0004f, rz));
            loop.Add(loop[0]);
            for (int i = 0; i < 4; i++) WearRibbon(m, Xf.Identity, new[] { loop[i], loop[i + 1] }, P3.Up, 0.0012f, 0.0016f, stitch);
            BagScale(m, BagSize(a));
        }

        /// <summary>A drawstring pouch, gathered at the neck: P size, flag leather. Colours: cloth or leather, drawstring, toggle.</summary>
        private static void BagPouch(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#8A7356"), cord = a.C(1, "#5A4632"), toggle = a.C(2, "#2B2B2B");
            m.Surface = a.Flag("leather") ? ItemSurface.Leather : ItemSurface.Fabric;
            new Profile().At(0.045f, 0f, body).At(0.07f, 0.02f, body).At(0.078f, 0.06f, body).At(0.064f, 0.1f, body).At(0.03f, 0.135f, body).At(0.028f, 0.145f, body)
                .At(0.04f, 0.165f, body).At(0.046f, 0.18f, body).Crease(body.Darker(0.5f)).At(0.0001f, 0.17f, body.Darker(0.5f)).Lathe(m, Xf.Scale(1f, 1f, 0.82f), 18);
            m.Surface = ItemSurface.Fabric;
            Prim.Torus(m, Xf.Move(0f, 0.14f, 0f) * Xf.Scale(1f, 1f, 0.82f), 0.031f, 0.0045f, 16, 5, cord);
            P3 k = new P3(0.012f, 0.138f, 0.026f);
            Prim.Tube(m, Xf.Identity, new[] { k, k + new P3(0.01f, -0.04f, 0.008f), k + new P3(0.014f, -0.08f, 0.01f) }, new[] { 0.004f }, 5, cord);
            Prim.Tube(m, Xf.Identity, new[] { k, k + new P3(-0.006f, -0.035f, 0.01f), k + new P3(-0.01f, -0.07f, 0.012f) }, new[] { 0.004f }, 5, cord);
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(k + new P3(0.002f, -0.03f, 0.01f)), 0.008f, 0.018f, 8, toggle);
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// A belt holster, muzzle end down and canted, with a retention strap, belt loop and stitched edge; the grip of a
        /// pistol shows unless flag empty: P size, flags empty, nylon. Colours: leather or nylon, strap and stitching, snap.
        /// </summary>
        private static void BagHolster(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#6B4428"), strap = a.C(1, "#3E2819"), snap = a.C(2, "#C2A15A");
            Xf root = Xf.Move(0.02f, 0.012f, 0f) * Xf.RotZ(14f);
            float t = 0.036f;
            float[] outline =
            {
                -0.03f, 0.0f, 0.0f, -0.012f, 0.03f, 0.0f, 0.034f, 0.12f, 0.07f, 0.13f, 0.082f, 0.16f, 0.06f, 0.19f, -0.012f, 0.215f, -0.05f, 0.205f, -0.04f, 0.03f
            };
            m.Surface = a.Flag("nylon") ? ItemSurface.Fabric : ItemSurface.Leather;
            Prim.Extrude(m, root, outline, t, body, body.Darker(0.18f));
            Prim.Extrude(m, root * Xf.Move(0.004f, 0.01f, 0f) * Xf.Scale(0.86f, 0.9f, 1f), outline, t + 0.012f, body.Lighter(0.06f), body.Darker(0.1f));
            var edge = new List<P3>();
            for (int i = 0; i <= outline.Length / 2; i++)
            {
                int k = i % (outline.Length / 2);
                edge.Add(new P3(outline[2 * k] * 0.92f + 0.002f, outline[2 * k + 1] * 0.94f + 0.006f, t * 0.5f + 0.001f));
            }
            WearRibbon(m, root, edge.ToArray(), P3.Forward, 0.0015f, 0.0025f, strap.Lighter(0.35f), false);
            if (!a.Flag("empty"))
            {
                m.Surface = ItemSurface.Plain;
                Prim.Extrude(m, root * Xf.Move(-0.03f, 0.205f, 0f), new[] { -0.022f, -0.01f, 0.02f, -0.01f, 0.004f, 0.075f, -0.03f, 0.082f, -0.04f, 0.06f }, 0.028f,
                    new Rgba(0.17f, 0.17f, 0.18f), new Rgba(0.12f, 0.12f, 0.13f));
                Prim.Box(m, root * Xf.Move(0.03f, 0.2f, 0f), 0.08f, 0.02f, 0.024f, new Rgba(0.2f, 0.2f, 0.21f));
            }
            m.Surface = ItemSurface.Leather;
            WearRibbon(m, root, new[] { new P3(-0.012f, 0.17f, -t * 0.5f - 0.003f), new P3(-0.012f, 0.228f, -0.02f), new P3(-0.012f, 0.234f, 0.012f), new P3(-0.012f, 0.19f, t * 0.5f + 0.01f) },
                P3.Right, 0.024f, 0.005f, strap);
            m.Surface = ItemSurface.Metal;
            WearButton(m, root.Point(new P3(-0.012f, 0.193f, t * 0.5f + 0.014f)), root.Dir(P3.Forward), 0.007f, snap);
            m.Surface = ItemSurface.Leather;
            Prim.Box(m, root * Xf.Move(0.005f, 0.13f, -t * 0.5f - 0.008f), 0.065f, 0.1f, 0.01f, strap);
            BagScale(m, BagSize(a));
        }

        /// <summary>
        /// A quiver of arrows with a shoulder strap: P size, arrows (6; 0..12). Colours: leather, strap and bands,
        /// fletching.
        /// </summary>
        private static void BagQuiver(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#6B4A2E"), strap = a.C(1, "#3A2A1E"), fletch = a.C(2, "#B03A2E");
            float h = 0.55f;
            m.Surface = ItemSurface.Leather;
            new Profile().At(0.04f, 0f, strap).At(0.042f, 0.035f, strap).Crease(body).At(0.044f, 0.04f, body).At(0.054f, h - 0.04f, body).Crease(strap).At(0.055f, h, strap)
                .Lathe(m, Xf.Identity, 16, true, false);
            Prim.Disc(m, Xf.Identity, 0.055f, h, 16, P3.Up, Black);
            WearRibbon(m, Xf.Identity, new[] { new P3(0f, h - 0.06f, -0.055f), new P3(0f, h * 0.5f, -0.085f), new P3(0f, 0.07f, -0.05f) }, P3.Right, 0.03f, 0.005f, strap);
            int n = (int)WearP(a, "arrows", 6f, 0f, 12f);
            Rgba shaft = new Rgba(0.78f, 0.64f, 0.44f);
            for (int i = 0; i < n; i++)
            {
                float ang = i * 2.4f, rr = 0.012f + 0.026f * ((i * 7 % 5) / 4f);
                P3 b = new P3(rr * MathF.Cos(ang), h - 0.1f, rr * MathF.Sin(ang));
                P3 tip = b + new P3(rr * MathF.Cos(ang) * 0.6f, 0.2f + 0.02f * (i % 3), rr * MathF.Sin(ang) * 0.6f);
                m.Surface = ItemSurface.Wood;
                Prim.Rod(m, Xf.Identity, b, tip, 0.004f, 5, shaft);
                m.Surface = ItemSurface.Fabric;
                P3 f = P3.Lerp(b, tip, 0.8f);
                float yaw = ang * 180f / MathF.PI;
                Prim.Box(m, Xf.Move(f) * Xf.RotY(yaw), 0.026f, 0.05f, 0.0015f, fletch);
                Prim.Box(m, Xf.Move(f) * Xf.RotY(yaw + 90f), 0.026f, 0.05f, 0.0015f, fletch.Lighter(0.2f));
            }
            BagScale(m, BagSize(a));
        }
    }
}
