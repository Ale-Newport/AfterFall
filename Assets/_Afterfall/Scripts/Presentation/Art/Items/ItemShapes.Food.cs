using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Food: fruit and vegetables, bread and baking, meat and fish, sweets and snacks, prepared dishes.
    /// Colour 0 is the main skin or crust, 1 the secondary (stem, filling, crumb, fat), 2 a detail (leaf, seeds,
    /// glaze, topping). Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterFood()
        {
            const string g = "food";
            Add(g, "fruit", ItemPose.Upright, Fruit);
            Add(g, "banana", ItemPose.Flat, Banana);
            Add(g, "long_veg", ItemPose.Flat, LongVeg);
            Add(g, "bunch", ItemPose.Upright, Bunch);
            Add(g, "leafy", ItemPose.Upright, Leafy);
            Add(g, "potato", ItemPose.Upright, Potato);
            Add(g, "onion", ItemPose.Upright, Onion);
            Add(g, "corn", ItemPose.Flat, Corn);
            Add(g, "mushroom", ItemPose.Upright, Mushroom);
            Add(g, "pumpkin", ItemPose.Upright, Pumpkin);
            Add(g, "melon", ItemPose.Upright, Melon);
            Add(g, "pepper", ItemPose.Upright, BellPepper);
            Add(g, "pineapple", ItemPose.Upright, Pineapple);
            Add(g, "egg", ItemPose.Upright, Egg);
            Add(g, "bread", ItemPose.Upright, Bread);
            Add(g, "bun", ItemPose.Upright, Bun);
            Add(g, "slice", ItemPose.Flat, BreadSlice);
            Add(g, "cheese", ItemPose.Upright, Cheese);
            Add(g, "meat", ItemPose.Flat, MeatCut);
            Add(g, "drumstick", ItemPose.Flat, Drumstick);
            Add(g, "fish", ItemPose.Flat, Fish);
            Add(g, "crab", ItemPose.Flat, Crab);
            Add(g, "sausage", ItemPose.Flat, Sausage);
            Add(g, "bacon", ItemPose.Flat, Bacon);
            Add(g, "burger", ItemPose.Upright, Burger);
            Add(g, "sandwich", ItemPose.Upright, Sandwich);
            Add(g, "hotdog", ItemPose.Flat, HotDog);
            Add(g, "wrap", ItemPose.Flat, Wrap);
            Add(g, "pizza", ItemPose.Flat, Pizza);
            Add(g, "pie", ItemPose.Upright, Pie);
            Add(g, "cake", ItemPose.Upright, Cake);
            Add(g, "cookie", ItemPose.Flat, Cookie);
            Add(g, "donut", ItemPose.Flat, Donut);
            Add(g, "candy_bar", ItemPose.Flat, CandyBar);
            Add(g, "lollipop", ItemPose.Flat, Lollipop);
            Add(g, "ice_pop", ItemPose.Flat, IcePop);
            Add(g, "cone", ItemPose.Upright, IceCreamCone);
            Add(g, "herb", ItemPose.Flat, Herb);
            Add(g, "nuts", ItemPose.Upright, Nuts);
            Add(g, "grub", ItemPose.Flat, Grub);
            Add(g, "fillet", ItemPose.Flat, Fillet);
            Add(g, "dumpling", ItemPose.Upright, Dumpling);
            Add(g, "noodles", ItemPose.Upright, Noodles);
        }

        private static float Clampf(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>
        /// A round fruit or vegetable (apple, orange, tomato, peach, plum, lemon, berry): P r, squash (height / width),
        /// lemon (pointed ends 0..1), stem (flag, default on), leaf (flag). Colours: skin, stem, leaf, blush.
        /// </summary>
        private static void Fruit(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.04f), 0.005f, 0.3f), sq = Clampf(a.P("squash", 0.9f), 0.4f, 1.8f), lemon = Clampf(a.P("lemon", 0f), 0f, 1f);
            Rgba skin = a.C(0, "#C0392B"), stem = a.C(1, "#5D4037"), leaf = a.C(2, "#4E8F3A"), blush = a.C(3, a.Art.Color(0, "#C0392B"));
            m.Surface = ItemSurface.Plain;
            float ry = r * sq;
            Prim.Blob(m, Xf.Move(0f, ry, 0f) * (lemon > 0f ? Xf.RotZ(90f) : Xf.Identity), r, ry * (1f + 0.25f * lemon), r, 1f - 0.2f * lemon, 1f, 18, skin,
                u => Mix(skin, blush, Clampf(0.5f + 0.5f * u.X - 0.3f * u.Y, 0f, 1f) * 0.6f));
            if (lemon <= 0f && a.P("stem", 1f) > 0f)
            {
                m.Surface = ItemSurface.Wood;
                Prim.Rod(m, Xf.Identity, new P3(0f, ry * 1.8f, 0f), new P3(r * 0.08f, ry * 2.15f, 0f), r * 0.06f, 6, stem);
            }
            if (a.Flag("leaf"))
            {
                m.Surface = ItemSurface.Matte;
                Prim.Blob(m, Xf.Move(r * 0.3f, ry * 2.02f, 0f) * Xf.RotZ(-25f), r * 0.42f, r * 0.03f, r * 0.18f, 1f, 1f, 10, leaf);
            }
        }

        /// <summary>A banana (or plantain) lying on its side: P l. Colours: skin, tips.</summary>
        private static void Banana(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.19f), 0.05f, 0.4f);
            Rgba skin = a.C(0, "#F4D03F"), tip = a.C(1, "#5D4037");
            m.Surface = ItemSurface.Matte;
            const int n = 9;
            var path = new P3[n];
            var rad = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1), x = (t - 0.5f) * l;
                path[i] = new P3(x, 0.018f + 0.35f * l * (0.25f - (t - 0.5f) * (t - 0.5f)), 0f);
                rad[i] = l * 0.1f * MathF.Sin(MathF.PI * Clampf(t * 1.1f - 0.05f, 0.04f, 0.96f));
            }
            Prim.Tube(m, Xf.Identity, path, rad, 7, skin, true, i => i == 0 || i == n - 1 ? tip : skin);
        }

        /// <summary>
        /// A long vegetable (carrot, cucumber, courgette, aubergine, parsnip, leek): P l, r, taper (0 = even, 1 = to a point),
        /// greens (flag: leafy top). Colours: body, top, greens.
        /// </summary>
        private static void LongVeg(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.18f), 0.03f, 0.6f), r = Clampf(a.P("r", 0.018f), 0.003f, 0.12f), taper = Clampf(a.P("taper", 0.8f), 0f, 1f);
            Rgba body = a.C(0, "#E67E22"), top = a.C(1, "#7D5A3A"), greens = a.C(2, "#4E8F3A");
            m.Surface = ItemSurface.Matte;
            const int n = 8;
            var path = new P3[n];
            var rad = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                path[i] = new P3((t - 0.5f) * l, r, 0f);
                float shape = 1f - taper * t * t;
                rad[i] = r * Math.Max(0.06f, shape) * (i == 0 ? 0.75f : 1f);
            }
            Prim.Tube(m, Xf.Identity, path, rad, 12, body, true, i => i == 0 ? top : body);
            if (a.Flag("greens"))
            {
                m.Surface = ItemSurface.Matte;
                for (int k = 0; k < 4; k++)
                {
                    float ang = -30f + 20f * k;
                    Prim.Blob(m, Xf.Move(-l * 0.5f - r * 1.6f, r, 0f) * Xf.RotY(ang) * Xf.RotZ(8f), r * 2.2f, r * 0.12f, r * 0.45f, 1f, 1f, 8, greens);
                }
            }
        }

        /// <summary>A bunch of small round fruit (grapes, berries, cherries): P count, r. Colours: fruit, stem.</summary>
        private static void Bunch(ItemMesh m, ShapeArgs a)
        {
            int count = (int)Clampf(a.P("count", 12f), 2f, 30f);
            float r = Clampf(a.P("r", 0.011f), 0.003f, 0.05f);
            Rgba fruit = a.C(0, "#6C3483"), stem = a.C(1, "#7D5A3A");
            m.Surface = ItemSurface.Plain;
            float top = r * (2.2f + 0.45f * count);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Math.Max(1, count - 1);
                float ring = MathF.Sqrt(i + 0.5f) * 2.39996f;
                float spread = r * 1.6f * (1f - 0.55f * t) + r;
                var c = new P3(MathF.Cos(ring * 2.4f) * spread * (1f - t * 0.6f), top - t * (top - r) - r * 0.2f, MathF.Sin(ring * 2.4f) * spread * (1f - t * 0.6f));
                Rgba col = Mix(fruit, new Rgba(0f, 0f, 0f), 0.12f * a.Rand(i));
                Prim.Sphere(m, Xf.Move(c), r * (0.92f + 0.12f * a.Rand(i + 40)), col, 10);
            }
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(0f, top - r * 0.5f, 0f), new P3(r * 0.4f, top + r * 2.2f, 0f), r * 0.18f, 6, stem);
        }

        /// <summary>A leafy head (lettuce, cabbage): P r. Colours: outer leaves, heart.</summary>
        private static void Leafy(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.08f), 0.02f, 0.25f);
            Rgba outer = a.C(0, "#6FB04A"), heart = a.C(1, "#C9E3A0");
            m.Surface = ItemSurface.Matte;
            Prim.Ellipsoid(m, Xf.Move(0f, r * 0.85f, 0f), r * 0.78f, r * 0.8f, r * 0.78f, heart, 14);
            for (int k = 0; k < 7; k++)
            {
                float ang = k * 51.4f + 20f * a.Rand(k);
                Prim.Blob(m, Xf.RotY(ang) * Xf.Move(r * 0.45f, r * 0.75f, 0f) * Xf.RotZ(-28f), r * 0.32f, r * 0.72f, r * 0.62f, 1f, 1f, 10, Mix(outer, heart, 0.15f * a.Rand(k + 9)));
            }
        }

        /// <summary>A lumpy tuber (potato, sweet potato, ginger, yam): P l, r. Colours: skin, eyes.</summary>
        private static void Potato(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.09f), 0.02f, 0.3f), r = Clampf(a.P("r", 0.032f), 0.008f, 0.12f);
            Rgba skin = a.C(0, "#B8945A"), eye = a.C(1, "#7A5A34");
            m.Surface = ItemSurface.Matte;
            float j = a.Rand(3) * 6.28f;
            Prim.Blob(m, Xf.Move(0f, r * 0.9f, 0f) * Xf.RotY(20f), l * 0.5f, r * 0.9f, r, 0.95f, 0.9f, 16, skin,
                u => MathF.Sin(u.X * 9f + j) * MathF.Sin(u.Z * 7f + j) > 0.85f ? eye : Mix(skin, eye, 0.15f * (0.5f + 0.5f * MathF.Sin(u.X * 13f + u.Y * 7f + j))));
        }

        /// <summary>An onion or garlic bulb: P r, garlic (flag: cloves). Colours: skin, top.</summary>
        private static void Onion(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.038f), 0.008f, 0.12f);
            Rgba skin = a.C(0, "#C08040"), top = a.C(1, "#8C5A2B");
            m.Surface = ItemSurface.Matte;
            bool garlic = a.Flag("garlic");
            var p = new Profile().At(r * 0.15f, 0f, top).At(r * 0.7f, r * 0.15f, skin).At(r, r * 0.75f, skin).At(r * 0.82f, r * 1.35f, skin)
                .At(r * 0.3f, r * 1.75f, skin).At(r * 0.08f, r * 2.05f, top);
            Rgba[] cols = p.C.ToArray();
            float[] radii = p.R.ToArray();
            if (garlic)
                for (int i = 0; i < cols.Length; i++) cols[i] = Mix(skin, new Rgba(1f, 1f, 1f), 0.5f);
            Prim.Lathe(m, Xf.Identity, radii, p.Y.ToArray(), 16, skin, cols);
        }

        /// <summary>An ear of corn in its husk: P l. Colours: kernels, husk.</summary>
        private static void Corn(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.2f), 0.05f, 0.4f);
            Rgba kernels = a.C(0, "#F4D03F"), husk = a.C(1, "#9BBF5A");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, l * 0.13f, 0f) * Xf.RotZ(90f), l * 0.13f, l * 0.5f, l * 0.13f, 0.85f, 1f, 18, kernels,
                u => (MathF.Sin(u.Y * 60f) * MathF.Sin(MathF.Atan2(u.Z, u.X) * 10f)) > 0.2f ? Mix(kernels, new Rgba(1f, 1f, 1f), 0.25f) : kernels);
            for (int k = -1; k <= 1; k++)
                Prim.Blob(m, Xf.Move(-l * 0.22f, l * 0.1f, k * l * 0.08f) * Xf.RotY(k * 18f) * Xf.RotZ(90f), l * 0.1f, l * 0.36f, l * 0.03f, 1f, 1f, 10, husk);
        }

        /// <summary>A mushroom: P r (cap), h. Colours: cap, stem, spots (flag spots).</summary>
        private static void Mushroom(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.035f), 0.005f, 0.15f), h = Clampf(a.P("h", 0.05f), 0.01f, 0.2f);
            Rgba cap = a.C(0, "#A0522D"), stem = a.C(1, "#EFE6D2"), spot = a.C(2, "#FFFFFF");
            bool spots = a.Flag("spots");
            m.Surface = ItemSurface.Matte;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.32f, r * 0.26f, r * 0.24f }, new[] { 0f, h * 0.5f, h * 0.85f }, 12, stem);
            Prim.Blob(m, Xf.Move(0f, h * 0.8f, 0f), r, r * 0.55f, r, 1f, 1f, 16, cap,
                u => u.Y < -0.1f ? stem : spots && MathF.Sin(u.X * 17f) * MathF.Sin(u.Z * 17f) > 0.7f ? spot : cap);
        }

        /// <summary>A ribbed pumpkin or squash: P r, squash. Colours: rind, stem.</summary>
        private static void Pumpkin(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.14f), 0.03f, 0.4f), sq = Clampf(a.P("squash", 0.75f), 0.4f, 1.5f);
            Rgba rind = a.C(0, "#E67E22"), stem = a.C(1, "#6B5B3A");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, r * sq, 0f), r, r * sq, r, 1f, 1f, 24, rind,
                u => Mix(rind, new Rgba(0f, 0f, 0f), 0.18f * (0.5f + 0.5f * MathF.Cos(MathF.Atan2(u.Z, u.X) * 10f))));
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(0f, r * sq * 1.9f, 0f), new P3(r * 0.1f, r * sq * 2.25f, 0f), r * 0.07f, 7, stem);
        }

        /// <summary>A melon (watermelon, cantaloupe): P r, l (length / width), stripes (flag). Colours: rind, stripes.</summary>
        private static void Melon(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.12f), 0.03f, 0.3f), l = Clampf(a.P("l", 1.25f), 0.8f, 2f);
            Rgba rind = a.C(0, "#3E7B3A"), stripe = a.C(1, "#9CC46A");
            bool stripes = a.P("stripes", 1f) > 0f;
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(0f, r * 0.92f, 0f), r * l, r * 0.92f, r, 1f, 1f, 22, rind,
                u => stripes && MathF.Sin(MathF.Atan2(u.Z, u.Y) * 9f + MathF.Sin(u.X * 6f)) > 0.35f ? stripe : rind);
        }

        /// <summary>A bell pepper: P r. Colours: flesh, stem.</summary>
        private static void BellPepper(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.042f), 0.01f, 0.12f);
            Rgba flesh = a.C(0, "#C0392B"), stem = a.C(1, "#3E7B3A");
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(0f, r * 1.05f, 0f), r, r * 1.05f, r, 0.75f, 0.85f, 18, flesh,
                u => Mix(flesh, new Rgba(0f, 0f, 0f), 0.15f * (0.5f + 0.5f * MathF.Cos(MathF.Atan2(u.Z, u.X) * 4f))));
            Prim.Cylinder(m, Xf.Move(0f, r * 2f, 0f), r * 0.12f, r * 0.35f, 8, stem);
        }

        /// <summary>A pineapple: P r. Colours: skin, crown.</summary>
        private static void Pineapple(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.065f), 0.02f, 0.15f);
            Rgba skin = a.C(0, "#C8962E"), crown = a.C(1, "#4E8F3A");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, r * 1.5f, 0f), r, r * 1.5f, r, 0.8f, 1f, 18, skin,
                u => (MathF.Sin(u.Y * 18f + MathF.Atan2(u.Z, u.X) * 6f) * MathF.Sin(u.Y * 18f - MathF.Atan2(u.Z, u.X) * 6f)) > 0.3f ? Mix(skin, new Rgba(0.3f, 0.2f, 0.05f), 0.4f) : skin);
            for (int k = 0; k < 8; k++)
                Prim.Blob(m, Xf.Move(0f, r * 3f, 0f) * Xf.RotY(k * 45f) * Xf.RotZ(-20f - 8f * (k % 2)) * Xf.Move(0f, r * 0.55f, 0f), r * 0.12f, r * 0.7f, r * 0.04f, 1f, 1f, 8, crown);
        }

        /// <summary>An egg standing on end: P r. Colours: shell, speckles (flag speckled).</summary>
        private static void Egg(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.022f), 0.004f, 0.1f);
            Rgba shell = a.C(0, "#F2E6D0"), speck = a.C(1, "#8C6A4A");
            bool speckled = a.Flag("speckled");
            m.Surface = ItemSurface.Plain;
            float[] rr = new float[9], yy = new float[9];
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f, ang = MathF.PI * t;
                rr[i] = r * MathF.Sin(ang) * (1f - 0.18f * t);
                yy[i] = r * 1.3f * (1f - MathF.Cos(ang));
            }
            rr[0] = 0.0001f;
            rr[8] = 0.0001f;
            Prim.Lathe(m, Xf.Identity, rr, yy, 16, shell, speckled ? new[] { shell, speck, shell, shell, speck, shell, shell, speck, shell } : null);
        }

        /// <summary>A loaf of bread: P l, w, h, scored (flag, default on). Colours: crust, crumb, flour.</summary>
        private static void Bread(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.26f), 0.05f, 0.6f), w = Clampf(a.P("w", 0.12f), 0.03f, 0.3f), h = Clampf(a.P("h", 0.1f), 0.02f, 0.25f);
            Rgba crust = a.C(0, "#B5743A"), crumb = a.C(1, "#E9D3A8"), flour = a.C(2, "#E8D9B8");
            m.Surface = ItemSurface.Matte;
            bool scored = a.P("scored", 1f) > 0f;
            Prim.Blob(m, Xf.Move(0f, h * 0.5f, 0f), l * 0.5f, h * 0.5f, w * 0.5f, 0.55f, 0.45f, 20, crust,
                u => u.Y < -0.6f ? Mix(crust, crumb, 0.3f) : scored && u.Y > 0.5f && MathF.Sin(u.X * 14f + u.Z * 4f) > 0.75f ? flour : crust);
        }

        /// <summary>A bread roll or muffin: P r, h, seeds (flag). Colours: crust, top, seeds.</summary>
        private static void Bun(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.045f), 0.01f, 0.15f), h = Clampf(a.P("h", 0.045f), 0.01f, 0.15f);
            Rgba crust = a.C(0, "#C98A45"), top = a.C(1, a.Art.Color(0, "#C98A45")), seed = a.C(2, "#F2E6C8");
            bool seeds = a.Flag("seeds");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, h * 0.5f, 0f), r, h * 0.5f, r, 0.7f, 1f, 18, crust,
                u => u.Y > 0.3f ? (seeds && MathF.Sin(u.X * 31f) * MathF.Sin(u.Z * 29f) > 0.8f ? seed : top) : crust);
        }

        /// <summary>A slice of bread, toast or cake lying flat: P w, t (thickness). Colours: crumb, crust.</summary>
        private static void BreadSlice(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.11f), 0.02f, 0.3f), t = Clampf(a.P("t", 0.014f), 0.003f, 0.06f);
            Rgba crumb = a.C(0, "#EAD7AE"), crust = a.C(1, "#A86A32");
            var outline = new System.Collections.Generic.List<float>();
            for (int i = 0; i <= 16; i++)
            {
                float ang = MathF.PI * i / 16f;
                outline.Add(MathF.Cos(ang) * w * 0.5f);
                outline.Add(w * 0.25f + MathF.Sin(ang) * w * 0.32f);
            }
            outline.AddRange(new[] { -w * 0.44f, w * 0.25f, -w * 0.42f, -w * 0.45f, w * 0.42f, -w * 0.45f, w * 0.44f, w * 0.25f });
            m.Surface = ItemSurface.Matte;
            Prim.Extrude(m, Xf.Move(0f, t * 0.5f, 0f) * Xf.RotX(-90f), outline.ToArray(), t, crumb, crust);
        }

        /// <summary>A cheese wedge or block: P w, h, block (flag: a rectangular block), holes (flag). Colours: paste, rind.</summary>
        private static void Cheese(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.11f), 0.02f, 0.3f), h = Clampf(a.P("h", 0.05f), 0.01f, 0.2f);
            Rgba paste = a.C(0, "#F4D03F"), rind = a.C(1, "#E3B23C");
            m.Surface = ItemSurface.Matte;
            if (a.Flag("block"))
            {
                Prim.Box6(m, Xf.Move(0f, h * 0.5f, 0f), w, h, w * 0.6f, paste, paste, rind, rind, paste, paste);
                return;
            }
            Prim.Extrude(m, Xf.Move(0f, h * 0.5f, 0f) * Xf.RotX(-90f), new[] { -w * 0.5f, -w * 0.3f, w * 0.5f, 0f, -w * 0.5f, w * 0.3f }, h, paste, rind);
            if (a.Flag("holes"))
            {
                m.Surface = ItemSurface.Matte;
                for (int k = 0; k < 4; k++)
                    Prim.Disc(m, Xf.Move(-w * 0.3f + w * 0.15f * k, h * (0.3f + 0.35f * a.Rand(k)), -w * 0.302f * (1f - 0.15f * k)) * Xf.RotX(-90f) * Xf.RotZ(0f), w * 0.035f, 0f, 10, new P3(0, -1, 0), Mix(paste, new Rgba(0.4f, 0.3f, 0.05f), 0.45f));
            }
        }

        /// <summary>A cut of meat (steak, chop, roast) lying flat: P w, t, bone (flag). Colours: meat, fat, bone.</summary>
        private static void MeatCut(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.16f), 0.03f, 0.4f), t = Clampf(a.P("t", 0.025f), 0.005f, 0.12f);
            Rgba meat = a.C(0, "#B03A2E"), fat = a.C(1, "#F2E2CF"), bone = a.C(2, "#EDE3D0");
            var outline = new System.Collections.Generic.List<float>();
            for (int i = 0; i < 14; i++)
            {
                float ang = 2f * MathF.PI * i / 14f, k = 1f + 0.12f * MathF.Sin(ang * 3f + 1f) + 0.06f * (a.Rand(i) - 0.5f);
                outline.Add(MathF.Cos(ang) * w * 0.5f * k);
                outline.Add(MathF.Sin(ang) * w * 0.36f * k);
            }
            m.Surface = ItemSurface.Plain;
            Prim.Extrude(m, Xf.Move(0f, t * 0.5f, 0f) * Xf.RotX(-90f), outline.ToArray(), t, meat, fat);
            if (a.Flag("bone"))
            {
                m.Surface = ItemSurface.Matte;
                Prim.Rod(m, Xf.Identity, new P3(w * 0.1f, t * 0.6f, -w * 0.3f), new P3(w * 0.55f, t * 0.6f, -w * 0.05f), t * 0.35f, 8, bone);
            }
        }

        /// <summary>A drumstick or leg: P l. Colours: meat, bone.</summary>
        private static void Drumstick(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.14f), 0.03f, 0.4f);
            Rgba meat = a.C(0, "#C8803E"), bone = a.C(1, "#EDE3D0");
            m.Surface = ItemSurface.Plain;
            Prim.Ellipsoid(m, Xf.Move(-l * 0.12f, l * 0.2f, 0f), l * 0.32f, l * 0.2f, l * 0.22f, meat, 16);
            m.Surface = ItemSurface.Matte;
            Prim.Rod(m, Xf.Identity, new P3(l * 0.1f, l * 0.18f, 0f), new P3(l * 0.45f, l * 0.12f, 0f), l * 0.045f, 8, bone);
            Prim.Sphere(m, Xf.Move(l * 0.47f, l * 0.12f, l * 0.03f), l * 0.055f, bone, 8);
            Prim.Sphere(m, Xf.Move(l * 0.47f, l * 0.12f, -l * 0.03f), l * 0.055f, bone, 8);
        }

        /// <summary>A whole fish lying on its side: P l, h (depth / length). Colours: back, belly, fins.</summary>
        private static void Fish(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.3f), 0.04f, 1.2f), hh = Clampf(a.P("h", 0.28f), 0.12f, 0.6f);
            Rgba back = a.C(0, "#5F7F8C"), belly = a.C(1, "#D9DEE0"), fin = a.C(2, "#7D8F96");
            m.Surface = ItemSurface.Plain;
            float body = l * 0.78f, d = l * hh;
            Prim.Blob(m, Xf.Move(-l * 0.08f, d * 0.32f, 0f) * Xf.RotX(-90f), body * 0.5f, d * 0.5f, d * 0.3f, 1f, 1f, 18, back,
                u => Mix(belly, back, Clampf(0.5f + 0.9f * u.Y, 0f, 1f)));
            // Tail and fins as thin plates in the fish's plane (the fish lies on its side, so its plane is XZ).
            Prim.Extrude(m, Xf.Move(body * 0.42f - l * 0.08f, d * 0.32f, 0f) * Xf.RotX(-90f), new[] { 0f, 0f, l * 0.2f, d * 0.42f, l * 0.16f, 0f, l * 0.2f, -d * 0.42f }, d * 0.05f, fin, fin);
            Prim.Extrude(m, Xf.Move(-l * 0.08f, d * 0.32f, 0f) * Xf.RotX(-90f), new[] { -body * 0.15f, d * 0.4f, body * 0.15f, d * 0.4f, body * 0.05f, d * 0.62f, -body * 0.1f, d * 0.56f }, d * 0.04f, fin, fin);
            m.Surface = ItemSurface.Glass;
            Prim.Sphere(m, Xf.Move(-l * 0.08f - body * 0.38f, d * 0.32f + d * 0.27f, d * 0.08f), d * 0.06f, new Rgba(0.08f, 0.08f, 0.08f), 8);
        }

        /// <summary>A crab or crayfish: P w. Colours: shell, claws.</summary>
        private static void Crab(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.14f), 0.03f, 0.4f);
            Rgba shell = a.C(0, "#C0392B"), claw = a.C(1, a.Art.Color(0, "#C0392B"));
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(0f, w * 0.14f, 0f), w * 0.45f, w * 0.14f, w * 0.32f, 0.8f, 0.9f, 16, shell);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 3; k++)
                    Prim.Tube(m, Xf.Identity, new[] { new P3(s * w * 0.3f, w * 0.1f, -w * 0.1f + k * w * 0.12f), new P3(s * w * 0.6f, w * 0.14f, -w * 0.12f + k * w * 0.14f), new P3(s * w * 0.72f, 0.004f, -w * 0.14f + k * w * 0.16f) }, new[] { w * 0.03f }, 6, shell);
                Prim.Ellipsoid(m, Xf.Move(s * w * 0.32f, w * 0.12f, w * 0.48f), w * 0.1f, w * 0.07f, w * 0.14f, claw, 10);
            }
        }

        /// <summary>A sausage or frankfurter: P l, r, count (1..5 side by side). Colours: skin.</summary>
        private static void Sausage(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.13f), 0.03f, 0.4f), r = Clampf(a.P("r", 0.012f), 0.003f, 0.05f);
            int count = (int)Clampf(a.P("count", 1f), 1f, 5f);
            Rgba skin = a.C(0, "#A0522D");
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < count; i++)
            {
                float z = (i - (count - 1) * 0.5f) * r * 2.1f;
                Prim.Blob(m, Xf.Move(0f, r, z) * Xf.RotZ(90f), r, l * 0.5f, r, 0.7f, 1f, 14, Mix(skin, new Rgba(0f, 0f, 0f), 0.06f * i));
            }
        }

        /// <summary>Rashers of bacon or jerky strips: P l, count. Colours: meat, fat.</summary>
        private static void Bacon(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.16f), 0.04f, 0.4f);
            int count = (int)Clampf(a.P("count", 3f), 1f, 6f);
            Rgba meat = a.C(0, "#B5483A"), fat = a.C(1, "#F2D9C4");
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < count; i++)
            {
                var path = new P3[7];
                for (int k = 0; k < 7; k++)
                {
                    float t = k / 6f;
                    path[k] = new P3((t - 0.5f) * l, 0.004f + 0.004f * MathF.Sin(t * 12f + i), (i - (count - 1) * 0.5f) * l * 0.2f);
                }
                Prim.Tube(m, Xf.Identity, path, new[] { l * 0.06f }, 6, meat, true, k => k % 2 == 0 ? meat : fat);
            }
        }

        /// <summary>A burger: P r. Colours: bun, patty, lettuce, cheese.</summary>
        private static void Burger(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.055f), 0.015f, 0.15f);
            Rgba bun = a.C(0, "#D08A45"), patty = a.C(1, "#5B3A24"), lettuce = a.C(2, "#6FB04A"), cheese = a.C(3, "#F4C542");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, r * 0.18f, 0f), r, r * 0.18f, r, 0.6f, 1f, 18, bun);
            Prim.Cylinder(m, Xf.Move(0f, r * 0.34f, 0f), r * 1.04f, r * 0.24f, 18, patty);
            Prim.Box(m, Xf.Move(0f, r * 0.6f, 0f) * Xf.RotY(45f), r * 1.75f, r * 0.04f, r * 1.75f, cheese);
            Prim.Cylinder(m, Xf.Move(0f, r * 0.62f, 0f), r * 1.1f, r * 0.06f, 18, lettuce);
            Prim.Blob(m, Xf.Move(0f, r * 0.68f, 0f), r, r * 0.48f, r, 1f, 1f, 18, bun, u => u.Y < -0.1f ? Mix(bun, new Rgba(1f, 0.95f, 0.85f), 0.4f) : bun);
        }

        /// <summary>A sandwich cut on the diagonal: P w. Colours: bread, filling, lettuce.</summary>
        private static void Sandwich(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.11f), 0.03f, 0.3f);
            Rgba bread = a.C(0, "#E9D3A8"), filling = a.C(1, "#D98080"), lettuce = a.C(2, "#6FB04A");
            float t = w * 0.12f;
            float[] tri = { -w * 0.5f, -w * 0.5f, w * 0.5f, -w * 0.5f, -w * 0.5f, w * 0.5f };
            m.Surface = ItemSurface.Matte;
            Prim.Extrude(m, Xf.Move(0f, t * 0.5f, 0f) * Xf.RotX(-90f), tri, t, bread, Mix(bread, new Rgba(0.6f, 0.35f, 0.15f), 0.5f));
            Prim.Extrude(m, Xf.Move(0f, t * 1.2f, 0f) * Xf.RotX(-90f) * Xf.Scale(1.04f, 1.04f, 1f), tri, t * 0.4f, lettuce, lettuce);
            Prim.Extrude(m, Xf.Move(0f, t * 1.6f, 0f) * Xf.RotX(-90f), tri, t * 0.5f, filling, filling);
            Prim.Extrude(m, Xf.Move(0f, t * 2.35f, 0f) * Xf.RotX(-90f), tri, t, bread, Mix(bread, new Rgba(0.6f, 0.35f, 0.15f), 0.5f));
        }

        /// <summary>A hot dog in a bun: P l. Colours: bun, sausage, sauce.</summary>
        private static void HotDog(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.17f), 0.05f, 0.4f);
            Rgba bun = a.C(0, "#D9A060"), sausage = a.C(1, "#A0522D"), sauce = a.C(2, "#E1B12C");
            m.Surface = ItemSurface.Matte;
            foreach (float s in new[] { -1f, 1f })
                Prim.Blob(m, Xf.Move(0f, l * 0.08f, s * l * 0.07f) * Xf.RotZ(90f), l * 0.08f, l * 0.48f, l * 0.06f, 0.7f, 1f, 14, bun);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(0f, l * 0.14f, 0f) * Xf.RotZ(90f), l * 0.055f, l * 0.55f, l * 0.055f, 0.7f, 1f, 14, sausage);
            var path = new P3[8];
            for (int i = 0; i < 8; i++) path[i] = new P3((i / 7f - 0.5f) * l * 0.8f, l * 0.195f, MathF.Sin(i * 1.6f) * l * 0.025f);
            Prim.Tube(m, Xf.Identity, path, new[] { l * 0.012f }, 6, sauce);
        }

        /// <summary>A wrap, burrito or taco roll: P l. Colours: tortilla, filling.</summary>
        private static void Wrap(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.18f), 0.05f, 0.4f);
            Rgba shell = a.C(0, "#E8CF9A"), filling = a.C(1, "#9C5A3C");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, l * 0.15f, 0f) * Xf.RotZ(90f), l * 0.15f, l * 0.5f, l * 0.15f, 0.8f, 1f, 16, shell,
                u => u.Y > 0.92f ? filling : shell);
        }

        /// <summary>A pizza (whole or a slice): P r, slice (flag). Colours: crust, sauce and cheese, topping.</summary>
        private static void Pizza(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.15f), 0.03f, 0.25f);
            Rgba crust = a.C(0, "#D9A060"), cheese = a.C(1, "#F2C14E"), topping = a.C(2, "#A93226");
            bool slice = a.Flag("slice");
            m.Surface = ItemSurface.Matte;
            if (slice)
            {
                Prim.Extrude(m, Xf.Move(0f, 0.006f, 0f) * Xf.RotX(-90f), new[] { 0f, -r * 0.5f, r * 0.28f, r * 0.5f, -r * 0.28f, r * 0.5f }, 0.012f, cheese, crust);
                Prim.Rod(m, Xf.Identity, new P3(-r * 0.3f, 0.012f, -r * 0.5f), new P3(r * 0.3f, 0.012f, -r * 0.5f), 0.012f, 8, crust);
                for (int k = 0; k < 3; k++) Prim.Disc(m, Xf.Identity, r * 0.06f, 0.0125f + 0.0001f * k, 10, P3.Up, topping);
                return;
            }
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.95f, r, r * 0.97f, r * 0.9f }, new[] { 0f, 0.008f, 0.018f, 0.012f }, 26, crust);
            Prim.Disc(m, Xf.Identity, r * 0.9f, 0.0125f, 26, P3.Up, cheese);
            for (int k = 0; k < 7; k++)
            {
                float ang = k * 0.9f + a.Rand(k), d = r * (0.25f + 0.5f * a.Rand(k + 20));
                Prim.Disc(m, Xf.Move(MathF.Cos(ang) * d, 0.0002f, MathF.Sin(ang) * d), r * 0.09f, 0.0128f, 10, P3.Up, topping);
            }
        }

        /// <summary>A pie in its dish: P r. Colours: crust, dish.</summary>
        private static void Pie(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.1f), 0.03f, 0.25f);
            Rgba crust = a.C(0, "#D59A55"), dish = a.C(1, "#B8BCC2");
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.8f, r * 1.05f, r * 1.08f }, new[] { 0f, r * 0.3f, r * 0.3f }, 24, dish, null, true, false);
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, r * 0.3f, 0f), r * 1.02f, r * 0.14f, r * 1.02f, 0.8f, 1f, 22, crust,
                u => MathF.Abs(MathF.Sin(MathF.Atan2(u.Z, u.X) * 3f)) < 0.08f ? Mix(crust, new Rgba(0.4f, 0.1f, 0.1f), 0.5f) : crust);
        }

        /// <summary>A round cake with icing (or a slice): P r, h, slice (flag). Colours: sponge, icing, decoration.</summary>
        private static void Cake(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.1f), 0.02f, 0.25f), h = Clampf(a.P("h", 0.08f), 0.02f, 0.2f);
            Rgba sponge = a.C(0, "#E8C38A"), icing = a.C(1, "#F7E7EC"), deco = a.C(2, "#C0392B");
            m.Surface = ItemSurface.Matte;
            if (a.Flag("slice"))
            {
                Prim.Extrude(m, Xf.Move(0f, h * 0.45f, 0f) * Xf.RotX(-90f), new[] { 0f, -r * 0.6f, r * 0.35f, r * 0.5f, -r * 0.35f, r * 0.5f }, h * 0.9f, sponge, sponge);
                Prim.Extrude(m, Xf.Move(0f, h * 0.95f, 0f) * Xf.RotX(-90f), new[] { 0f, -r * 0.6f, r * 0.35f, r * 0.5f, -r * 0.35f, r * 0.5f }, h * 0.12f, icing, icing);
                return;
            }
            Prim.Cylinder(m, Xf.Identity, r, h * 0.9f, 24, sponge, icing);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Move(0f, h * 0.85f, 0f), new[] { r * 1.01f, r * 1.01f, r * 0.9f }, new[] { 0f, h * 0.1f, h * 0.15f }, 24, icing);
            for (int k = 0; k < 6; k++)
                Prim.Sphere(m, Xf.Move(MathF.Cos(k * 1.047f) * r * 0.7f, h * 1.02f, MathF.Sin(k * 1.047f) * r * 0.7f), r * 0.07f, deco, 8);
        }

        /// <summary>A cookie, cracker or biscuit (a few stacked): P r, count, square (flag). Colours: dough, chips.</summary>
        private static void Cookie(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.035f), 0.008f, 0.1f);
            int count = (int)Clampf(a.P("count", 1f), 1f, 5f);
            Rgba dough = a.C(0, "#C9934E"), chip = a.C(1, "#4A2C1A");
            bool square = a.Flag("square");
            m.Surface = ItemSurface.Matte;
            for (int i = 0; i < count; i++)
            {
                Xf at = Xf.Move(r * 0.15f * i, r * 0.2f * i, 0f) * Xf.RotY(17f * i);
                if (square)
                    Prim.RoundBox(m, at * Xf.Move(0f, r * 0.1f, 0f), r * 2f, r * 0.2f, r * 2f, 0.15f, dough, 12, u => MathF.Sin(u.X * 9f) * MathF.Sin(u.Z * 9f) > 0.9f ? chip : dough);
                else
                    Prim.Blob(m, at * Xf.Move(0f, r * 0.1f, 0f), r, r * 0.12f, r, 0.7f, 1f, 18, dough, u => u.Y > 0f && MathF.Sin(u.X * 11f + i) * MathF.Sin(u.Z * 11f) > 0.75f ? chip : dough);
            }
        }

        /// <summary>A ring doughnut or bagel: P r, glazed (flag). Colours: dough, glaze, sprinkles.</summary>
        private static void Donut(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.045f), 0.01f, 0.12f);
            Rgba dough = a.C(0, "#C98A45"), glaze = a.C(1, "#E27BA8"), sprinkle = a.C(2, "#F4F4F4");
            bool glazed = a.P("glazed", 1f) > 0f;
            m.Surface = ItemSurface.Plain;
            Prim.Torus(m, Xf.Move(0f, r * 0.33f, 0f), r * 0.62f, r * 0.36f, 22, 12, dough);
            if (glazed)
            {
                Prim.Torus(m, Xf.Move(0f, r * 0.4f, 0f) * Xf.Scale(1f, 0.85f, 1f), r * 0.62f, r * 0.33f, 22, 12, glaze);
                for (int k = 0; k < 9; k++)
                {
                    float ang = k * 0.7f;
                    Prim.Box(m, Xf.Move(MathF.Cos(ang) * r * 0.62f, r * 0.68f, MathF.Sin(ang) * r * 0.62f) * Xf.RotY(k * 40f), r * 0.14f, r * 0.04f, r * 0.04f, sprinkle);
                }
            }
        }

        /// <summary>A wrapped bar (chocolate, cereal or candy bar): P l. Colours: wrapper, band, chocolate.</summary>
        private static void CandyBar(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.13f), 0.03f, 0.3f);
            Rgba wrapper = a.C(0, "#7B3F99"), band = a.C(1, "#F2F2F2");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, l * 0.06f, 0f), l, l * 0.12f, l * 0.32f, 0.25f, wrapper, 14,
                u => MathF.Abs(u.X) < 0.25f && u.Y > 0.2f ? band : wrapper);
            Prim.Box(m, Xf.Move(-l * 0.53f, l * 0.06f, 0f), l * 0.06f, l * 0.03f, l * 0.3f, wrapper);
            Prim.Box(m, Xf.Move(l * 0.53f, l * 0.06f, 0f), l * 0.06f, l * 0.03f, l * 0.3f, wrapper);
        }

        /// <summary>A lollipop: P r. Colours: candy, stick.</summary>
        private static void Lollipop(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.022f), 0.005f, 0.06f);
            Rgba candy = a.C(0, "#E74C3C"), stick = a.C(1, "#F2F0EA");
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(r * 2.5f, r * 0.5f, 0f), r, r * 0.5f, r, 1f, 1f, 16, candy,
                u => MathF.Sin(MathF.Atan2(u.Z, u.X) * 3f + MathF.Sqrt(u.X * u.X + u.Z * u.Z) * 9f) > 0f ? candy : new Rgba(1f, 1f, 1f));
            Prim.Rod(m, Xf.Identity, new P3(-r * 2.5f, r * 0.5f, 0f), new P3(r * 1.6f, r * 0.5f, 0f), r * 0.12f, 6, stick);
        }

        /// <summary>An ice lolly on a stick: P l. Colours: ice, stick.</summary>
        private static void IcePop(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.1f), 0.03f, 0.2f);
            Rgba ice = a.C(0, "#F28EA8"), stick = a.C(1, "#D9B98A");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(l * 0.1f, l * 0.1f, 0f), l * 0.8f, l * 0.2f, l * 0.45f, 0.6f, ice, 14);
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(-l * 0.45f, l * 0.1f, 0f), l * 0.45f, l * 0.03f, l * 0.1f, stick);
        }

        /// <summary>An ice cream cone: P h. Colours: ice cream, cone.</summary>
        private static void IceCreamCone(ItemMesh m, ShapeArgs a)
        {
            float h = Clampf(a.P("h", 0.16f), 0.04f, 0.3f);
            Rgba cream = a.C(0, "#F5E6C8"), cone = a.C(1, "#C98A45");
            m.Surface = ItemSurface.Matte;
            Prim.Lathe(m, Xf.Identity, new[] { 0.0001f, h * 0.2f, h * 0.22f }, new[] { 0f, h * 0.62f, h * 0.64f }, 16, cone, null, false, true);
            m.Surface = ItemSurface.Plain;
            Prim.Sphere(m, Xf.Move(0f, h * 0.75f, 0f), h * 0.22f, cream, 16);
        }

        /// <summary>A bunch of herbs or greens tied together: P l. Colours: leaves, stems, tie.</summary>
        private static void Herb(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.15f), 0.04f, 0.4f);
            Rgba leaf = a.C(0, "#4E8F3A"), stem = a.C(1, "#6E9A40"), tie = a.C(2, "#C8A26A");
            m.Surface = ItemSurface.Matte;
            for (int k = 0; k < 6; k++)
            {
                float z = (k - 2.5f) * l * 0.04f, spread = (k - 2.5f) * 7f;
                Prim.Rod(m, Xf.Identity, new P3(-l * 0.5f, 0.006f, z * 0.3f), new P3(l * 0.1f, 0.008f, z), l * 0.012f, 5, stem);
                Prim.Blob(m, Xf.Move(l * 0.22f, 0.012f, z * 1.8f) * Xf.RotY(spread), l * 0.16f, l * 0.015f, l * 0.06f, 1f, 1f, 10, Mix(leaf, stem, 0.2f * a.Rand(k)));
            }
            Prim.Torus(m, Xf.Move(-l * 0.2f, 0.008f, 0f) * Xf.RotZ(90f), l * 0.04f, l * 0.008f, 10, 5, tie);
        }

        /// <summary>A small pile of nuts, seeds, beans or berries: P count, r. Colours: shell, second shade.</summary>
        private static void Nuts(ItemMesh m, ShapeArgs a)
        {
            int count = (int)Clampf(a.P("count", 9f), 1f, 24f);
            float r = Clampf(a.P("r", 0.011f), 0.002f, 0.04f);
            Rgba shell = a.C(0, "#A0703A"), alt = a.C(1, "#C8964E");
            m.Surface = ItemSurface.Matte;
            for (int i = 0; i < count; i++)
            {
                float ang = i * 2.39996f, d = r * 1.5f * MathF.Sqrt(i);
                float y = r * 0.7f + Math.Max(0f, r * 2.2f - d * 0.6f);
                Prim.Ellipsoid(m, Xf.Move(MathF.Cos(ang) * d, y, MathF.Sin(ang) * d) * Xf.RotY(i * 37f) * Xf.RotZ(20f * a.Rand(i)), r * 1.2f, r * 0.75f, r * 0.85f, Mix(shell, alt, a.Rand(i + 30)), 10);
            }
        }

        /// <summary>A grub, larva or worm: P l. Colours: body, head.</summary>
        private static void Grub(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.05f), 0.01f, 0.15f);
            Rgba body = a.C(0, "#E8D8B0"), head = a.C(1, "#8C5A2B");
            m.Surface = ItemSurface.Plain;
            var path = new P3[8];
            var rad = new float[8];
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f, ang = t * 2.4f;
                path[i] = new P3(MathF.Cos(ang) * l * 0.3f, l * 0.12f, MathF.Sin(ang) * l * 0.3f);
                rad[i] = l * 0.12f * (0.6f + 0.4f * MathF.Sin(MathF.PI * Clampf(t, 0.1f, 0.9f)));
            }
            Prim.Tube(m, Xf.Identity, path, rad, 10, body, true, i => i == 0 ? head : MathF.Sin(i * 3f) > 0f ? body : Mix(body, head, 0.15f));
        }

        /// <summary>A fish fillet or a slab of meat without bone: P l. Colours: flesh, skin.</summary>
        private static void Fillet(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.18f), 0.04f, 0.4f);
            Rgba flesh = a.C(0, "#F2A48C"), skin = a.C(1, "#C8B8AA");
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(0f, l * 0.05f, 0f), l * 0.5f, l * 0.05f, l * 0.18f, 0.6f, 0.8f, 16, flesh,
                u => u.Y < -0.4f ? skin : Mix(flesh, new Rgba(1f, 1f, 1f), 0.25f * (0.5f + 0.5f * MathF.Sin(u.X * 22f))));
        }

        /// <summary>A dumpling, bun or rice ball: P r. Colours: dough, pleats.</summary>
        private static void Dumpling(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.028f), 0.006f, 0.08f);
            Rgba dough = a.C(0, "#F3EBDD"), pleat = a.C(1, "#E2D6C2");
            m.Surface = ItemSurface.Matte;
            Prim.Blob(m, Xf.Move(0f, r * 0.75f, 0f), r, r * 0.75f, r, 0.8f, 1f, 16, dough,
                u => u.Y > 0.4f && MathF.Sin(MathF.Atan2(u.Z, u.X) * 8f) > 0.5f ? pleat : dough);
        }

        /// <summary>A block of dry noodles or a cup of instant noodles: P r, cup (flag). Colours: noodles or cup, band.</summary>
        private static void Noodles(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.05f), 0.015f, 0.12f);
            Rgba main = a.C(0, "#F2D9A0"), band = a.C(1, "#C0392B");
            if (a.Flag("cup"))
            {
                m.Surface = ItemSurface.Plain;
                new Profile().At(r * 0.7f, 0f, main).At(r * 0.85f, r * 0.6f, main).Crease(band).At(r * 0.92f, r * 0.95f, band).Crease(main).At(r, r * 1.4f, main)
                    .Lathe(m, Xf.Identity, 20);
                return;
            }
            m.Surface = ItemSurface.Matte;
            Prim.RoundBox(m, Xf.Move(0f, r * 0.25f, 0f), r * 2f, r * 0.5f, r * 1.6f, 0.3f, main, 14,
                u => MathF.Sin(u.X * 25f + MathF.Sin(u.Z * 20f) * 2f) > 0.4f ? Mix(main, new Rgba(0.5f, 0.35f, 0.1f), 0.2f) : main);
        }
    }
}
