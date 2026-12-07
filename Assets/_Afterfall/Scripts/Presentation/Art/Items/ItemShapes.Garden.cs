using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// The garden: manure, cut flowers, dry seed pods and a sunflower head. Colour 0 is the main part (dung, petals,
    /// pod), 1 the secondary (shade, stem, crown, seed disc), 2 the detail. Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterGarden()
        {
            const string g = "garden";
            Add(g, "dung", ItemPose.Upright, Dung);
            Add(g, "flowers", ItemPose.Flat, Flowers);
            Add(g, "seed_pod", ItemPose.Flat, SeedPods);
            Add(g, "sunflower_head", ItemPose.Flat, SunflowerHead);
        }

        /// <summary>A pile of manure: three slumped, lumpy pats. P r. Colours: dung, darker shade.</summary>
        private static void Dung(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.07f), 0.02f, 0.2f);
            Rgba dung = a.C(0, "#5A4632"), shade = a.C(1, "#3A2E22");
            m.Surface = ItemSurface.Matte;
            float[] rx = { 1f, 0.78f, 0.5f }, ry = { 0.24f, 0.22f, 0.18f }, y = { 0.22f, 0.52f, 0.78f };
            for (int i = 0; i < 3; i++)
            {
                float k = i;
                Prim.Blob(m, Xf.Move(r * 0.3f * (a.Rand(i) - 0.5f), r * y[i], r * 0.3f * (a.Rand(i + 7) - 0.5f)) * Xf.RotY(40f * i),
                    r * rx[i], r * ry[i], r * rx[i] * 0.9f, 0.85f, 1f, 16, dung,
                    u => Mix(dung, shade, Clampf(0.35f + 0.5f * MathF.Sin(u.X * 9f + k) * MathF.Cos(u.Z * 7f - k) - 0.3f * u.Y, 0f, 1f)));
            }
        }

        /// <summary>
        /// A few cut flowers lying together: stems with a leaf each and a cup of petals round a dark heart. P l (stem
        /// length), count. Colours: petals, stem, heart.
        /// </summary>
        private static void Flowers(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.28f), 0.08f, 0.6f);
            int count = (int)Clampf(a.P("count", 4f), 1f, 8f);
            Rgba petal = a.C(0, "#C8322A"), stem = a.C(1, "#4E7A3A"), heart = a.C(2, "#2A2422");
            for (int k = 0; k < count; k++)
            {
                float z = (k - (count - 1) * 0.5f) * l * 0.14f, reach = 0.55f + 0.2f * a.Rand(k);
                var root = new P3(-l * 0.5f, l * 0.012f, z * 0.3f);
                var head = new P3(-l * 0.5f + l * reach, l * 0.03f, z * 1.6f);
                m.Surface = ItemSurface.Matte;
                Prim.Rod(m, Xf.Identity, root, head, l * 0.008f, 5, stem);
                // One leaf part way up the stem.
                float t = 0.35f + 0.2f * a.Rand(k + 11);
                var leafAt = new P3(root.X + (head.X - root.X) * t, l * 0.015f, root.Z + (head.Z - root.Z) * t + (k % 2 == 0 ? 1f : -1f) * l * 0.03f);
                Prim.Ellipsoid(m, Xf.Move(leafAt) * Xf.RotY(k % 2 == 0 ? 30f : -30f), l * 0.07f, l * 0.006f, l * 0.022f, Mix(stem, new Rgba(0.1f, 0.2f, 0.08f), 0.2f), 8);
                // The bloom faces sideways along the stem, a cup of four petals round the heart.
                Xf bloom = Xf.Move(head) * Xf.RotZ(-75f);
                for (int p = 0; p < 4; p++)
                {
                    float ang = p * 90f + 20f * a.Rand(k * 5 + p);
                    Prim.Ellipsoid(m, bloom * Xf.RotY(ang) * Xf.Move(l * 0.1f, l * 0.04f, 0f) * Xf.RotZ(30f), l * 0.13f, l * 0.016f, l * 0.12f,
                        Mix(petal, new Rgba(0f, 0f, 0f), 0.12f * a.Rand(k * 9 + p)), 12);
                }
                Prim.Sphere(m, bloom * Xf.Move(0f, l * 0.05f, 0f), l * 0.042f, heart, 8);
            }
        }

        /// <summary>Dry seed pods lying together: round capsules on a short stalk, a flat ridged crown on top. P r, count. Colours: pod, crown.</summary>
        private static void SeedPods(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.016f), 0.004f, 0.06f);
            int count = (int)Clampf(a.P("count", 3f), 1f, 8f);
            Rgba pod = a.C(0, "#9AA86A"), crown = a.C(1, "#5A6A3A");
            m.Surface = ItemSurface.Matte;
            for (int k = 0; k < count; k++)
            {
                float ang = k * 137.5f;
                Xf at = Xf.Move(MathF.Cos(ang * MathF.PI / 180f) * r * 1.6f * MathF.Sqrt(k), r * 0.95f, MathF.Sin(ang * MathF.PI / 180f) * r * 1.6f * MathF.Sqrt(k))
                        * Xf.RotY(ang + 30f) * Xf.RotZ(90f);
                Prim.Blob(m, at, r, r * 1.1f, r, 1f, 1f, 14, pod, u => Mix(pod, crown, 0.25f * (0.5f + 0.5f * MathF.Cos(MathF.Atan2(u.Z, u.X) * 8f))));
                Prim.Cylinder(m, at * Xf.Move(0f, r * 1.05f, 0f), r * 0.62f, r * 0.12f, 12, crown);
                for (int ridge = 0; ridge < 8; ridge++)
                    Prim.Box(m, at * Xf.Move(0f, r * 1.19f, 0f) * Xf.RotY(ridge * 22.5f), r * 0.95f, r * 0.04f, r * 0.04f, Mix(crown, new Rgba(0f, 0f, 0f), 0.25f));
                Prim.Rod(m, at, new P3(0f, -r * 0.9f, 0f), new P3(0f, -r * 2.4f, 0f), r * 0.14f, 5, crown);
            }
        }

        /// <summary>
        /// A ripe sunflower head lying face up: a broad disc of seeds in a spiral, a ring of petals and the green back
        /// with a cut stalk. P r. Colours: petals, seed disc, back and stalk.
        /// </summary>
        private static void SunflowerHead(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.12f), 0.03f, 0.3f);
            Rgba petal = a.C(0, "#E8B92A"), seeds = a.C(1, "#4A3424"), back = a.C(2, "#6E8A3A");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, r * 0.1f, 0f), r * 0.66f, r * 0.1f, r * 0.66f, 1f, 1f, 24, back);
            Prim.Rod(m, Xf.Identity, new P3(0f, r * 0.05f, 0f), new P3(r * 0.85f, r * 0.04f, r * 0.12f), r * 0.07f, 7, back);
            for (int i = 0; i < 24; i++)
            {
                float ang = i * 15f + 7f * a.Rand(i);
                Prim.Ellipsoid(m, Xf.Move(0f, r * 0.17f, 0f) * Xf.RotY(ang) * Xf.Move(r * 0.68f, 0f, 0f) * Xf.RotZ(8f), r * 0.24f, r * 0.018f, r * 0.075f,
                    Mix(petal, new Rgba(0.6f, 0.35f, 0.05f), 0.25f * a.Rand(i + 40)), 10);
            }
            // The seeds pack in the golden-angle spiral: alternate rings of light and dark kernels.
            Prim.Blob(m, Xf.Move(0f, r * 0.19f, 0f), r * 0.58f, r * 0.06f, r * 0.58f, 1f, 1f, 28, seeds, u =>
            {
                float d = MathF.Sqrt(u.X * u.X + u.Z * u.Z);
                float spiral = MathF.Sin(MathF.Atan2(u.Z, u.X) * 13f + d * 34f) * MathF.Sin(MathF.Atan2(u.Z, u.X) * 21f - d * 34f);
                return Mix(seeds, new Rgba(0.16f, 0.1f, 0.06f), Clampf(0.5f + 0.5f * spiral, 0f, 1f) * 0.6f + (d < 0.25f ? 0.3f : 0f));
            });
        }
    }
}
