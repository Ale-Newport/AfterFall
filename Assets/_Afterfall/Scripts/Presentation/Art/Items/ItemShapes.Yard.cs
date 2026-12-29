using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Yard, street and display pieces set down like furniture (<c>FurnitureRules</c>): garden ornaments, headstones and
    /// coffins, hydrants, mailboxes, road barriers, pallets, bins and barrels, a mannequin, a teaching skeleton, a trophy
    /// and a clothes rack. Real sizes in metres, standing on y = 0, centred, the front towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterYard()
        {
            const string g = "furniture";
            Add(g, "birdbath", ItemPose.Upright, Birdbath);
            Add(g, "lawn_flamingo", ItemPose.Upright, LawnFlamingo);
            Add(g, "garden_gnome", ItemPose.Upright, GardenGnome);
            Add(g, "scarecrow", ItemPose.Upright, Scarecrow);
            Add(g, "doghouse", ItemPose.Upright, Doghouse);
            Add(g, "brick_planter", ItemPose.Upright, BrickPlanter);
            Add(g, "hay_bale", ItemPose.Upright, HayBale);
            Add(g, "salt_lick", ItemPose.Upright, SaltLick);
            Add(g, "headstone", ItemPose.Upright, Headstone);
            Add(g, "coffin", ItemPose.Upright, Coffin);
            Add(g, "fire_hydrant", ItemPose.Upright, FireHydrant);
            Add(g, "mailbox", ItemPose.Upright, Mailbox);
            Add(g, "road_barrier", ItemPose.Upright, RoadBarrier);
            Add(g, "road_cone", ItemPose.Upright, RoadCone);
            Add(g, "road_block", ItemPose.Upright, RoadBlock);
            Add(g, "pallet", ItemPose.Upright, Pallet);
            Add(g, "bin", ItemPose.Upright, Bin);
            Add(g, "moving_box", ItemPose.Upright, MovingBox);
            Add(g, "laundry_basket", ItemPose.Upright, LaundryBasket);
            Add(g, "barrel", ItemPose.Upright, Barrel);
            Add(g, "mannequin", ItemPose.Upright, Mannequin);
            Add(g, "display_skeleton", ItemPose.Upright, DisplaySkeleton);
            Add(g, "trophy_cup", ItemPose.Upright, TrophyCup);
            Add(g, "clothes_rack", ItemPose.Upright, ClothesRack);
        }

        // ------------------------------------------------------------------------------------------- garden

        /// <summary>A stone birdbath: a turned pedestal, a shallow basin and a little rainwater.</summary>
        private static void Birdbath(ItemMesh m, ShapeArgs a)
        {
            Rgba stone = a.C(0, "#B8B4A8"), water = Hx("#6A8EA8");
            m.Surface = ItemSurface.Stone;
            Prim.Lathe(m, Xf.Identity, new[] { 0.16f, 0.16f, 0.1f, 0.07f, 0.06f, 0.07f, 0.1f }, new[] { 0f, 0.06f, 0.1f, 0.3f, 0.5f, 0.56f, 0.6f }, 20, stone);
            Prim.Lathe(m, Xf.Identity, new[] { 0.08f, 0.24f, 0.27f, 0.27f, 0.23f, 0.06f }, new[] { 0.58f, 0.66f, 0.7f, 0.75f, 0.74f, 0.66f }, 28, stone,
                null, true, false);
            m.Surface = ItemSurface.Liquid;
            Prim.Disc(m, Xf.Identity, 0.22f, 0.705f, 24, P3.Up, water);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A pink plastic flamingo on two wire legs, stepping towards +Z.</summary>
        private static void LawnFlamingo(ItemMesh m, ShapeArgs a)
        {
            Rgba pink = a.C(0, "#F07AA0"), beak = Hx("#2A2420"), wire = Hx("#8A8E94");
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(s * 0.025f, 0f, -0.02f), new P3(s * 0.02f, 0.42f, 0f), 0.004f, 6, wire);
            m.Surface = ItemSurface.Plain;
            Prim.Ellipsoid(m, Xf.Move(0f, 0.5f, -0.02f) * Xf.RotX(-12f), 0.07f, 0.08f, 0.16f, pink, 16);
            Prim.Ellipsoid(m, Xf.Move(0f, 0.53f, -0.17f) * Xf.RotX(30f), 0.04f, 0.03f, 0.07f, pink.Darker(0.1f), 10);
            Prim.Tube(m, Xf.Identity, new[] { new P3(0f, 0.54f, 0.1f), new P3(0f, 0.62f, 0.15f), new P3(0f, 0.7f, 0.1f), new P3(0f, 0.76f, 0.07f), new P3(0f, 0.79f, 0.11f) },
                new[] { 0.03f, 0.02f, 0.018f, 0.018f, 0.02f }, 10, pink);
            Prim.Sphere(m, Xf.Move(0f, 0.79f, 0.12f), 0.026f, pink, 10);
            Prim.Tube(m, Xf.Identity, new[] { new P3(0f, 0.79f, 0.14f), new P3(0f, 0.775f, 0.18f), new P3(0f, 0.74f, 0.19f) }, new[] { 0.012f, 0.008f, 0.003f }, 6, beak);
        }

        /// <summary>A garden gnome: a blue coat, a white beard, a pointed red hat.</summary>
        private static void GardenGnome(ItemMesh m, ShapeArgs a)
        {
            Rgba coat = a.C(0, "#3A5A9A"), hat = a.C(1, "#C83A2E"), skin = Hx("#E8B898"), beard = Hx("#F2F0EA"), boots = Hx("#3A2A22");
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Identity, 0.1f, 0.02f, 16, Hx("#6A8A4A"));
            foreach (float s in Sides) Prim.Ellipsoid(m, Xf.Move(s * 0.04f, 0.04f, 0.03f), 0.03f, 0.025f, 0.045f, boots, 10);
            Prim.Lathe(m, Xf.Identity, new[] { 0.085f, 0.09f, 0.075f, 0.05f }, new[] { 0.03f, 0.12f, 0.22f, 0.27f }, 18, coat);
            Prim.Sphere(m, Xf.Move(0f, 0.3f, 0f), 0.06f, skin, 14);
            Prim.Sphere(m, Xf.Move(0f, 0.3f, 0.06f), 0.014f, skin.Darker(0.08f), 8);
            Prim.Cone(m, Xf.Move(0f, 0.3f, 0.025f) * Xf.RotX(180f), 0.055f, 0.005f, 0.11f, 14, beard);
            Prim.Cone(m, Xf.Move(0f, 0.33f, -0.005f) * Xf.RotX(-8f), 0.065f, 0.004f, 0.14f, 16, hat);
            foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(s * 0.075f, 0.22f, 0f), new P3(s * 0.05f, 0.14f, 0.06f), 0.018f, 8, coat);
        }

        /// <summary>A scarecrow on a post: a sack head and a straw hat, an old shirt on its crossbar, straw at the cuffs.</summary>
        private static void Scarecrow(ItemMesh m, ShapeArgs a)
        {
            Rgba shirt = a.C(0, "#8A3A2E"), wood = Hx("#7A5634"), sack = Hx("#C8B08A"), straw = Hx("#D8B860"), trousers = Hx("#4A5A7A");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, 0.85f, -0.02f), 0.06f, 1.7f, 0.06f, wood);
            Prim.Box(m, Xf.Move(0f, 1.25f, -0.02f), 1.0f, 0.05f, 0.05f, wood);
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, Xf.Move(0f, 1.0f, 0f), 0.36f, 0.5f, 0.18f, shirt);
            Prim.Box(m, Xf.Move(0f, 1.24f, 0f), 0.96f, 0.12f, 0.12f, shirt);
            Prim.Box(m, Xf.Move(0f, 0.65f, 0f), 0.3f, 0.22f, 0.16f, trousers);
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(s * 0.08f, 0.42f, 0f), 0.12f, 0.26f, 0.12f, trousers);
                Prim.Cone(m, Xf.Move(s * 0.5f, 1.24f, 0f) * Xf.RotZ(-s * 90f), 0.045f, 0.01f, 0.06f, 8, straw);
                Prim.Cone(m, Xf.Move(s * 0.08f, 0.29f, 0f) * Xf.RotX(180f), 0.045f, 0.01f, 0.06f, 8, straw);
            }
            Prim.Ellipsoid(m, Xf.Move(0f, 1.43f, 0.01f), 0.12f, 0.14f, 0.11f, sack, 14);
            foreach (float s in Sides) Prim.Ellipsoid(m, Xf.Move(s * 0.045f, 1.46f, 0.11f), 0.018f, 0.018f, 0.006f, Hx("#2A2420"), 8);
            Prim.Box(m, Xf.Move(0f, 1.39f, 0.112f), 0.08f, 0.008f, 0.004f, Hx("#2A2420"));
            Prim.Cylinder(m, Xf.Move(0f, 1.54f, 0.01f), 0.2f, 0.015f, 20, straw);
            Prim.Cylinder(m, Xf.Move(0f, 1.55f, 0.01f), 0.1f, 0.11f, 16, straw.Darker(0.1f));
        }

        /// <summary>A wooden doghouse: a gabled roof and an arched door at the front.</summary>
        private static void Doghouse(ItemMesh m, ShapeArgs a)
        {
            float w = 0.8f, d = 1.0f, wallH = 0.55f, h = 0.85f;
            Rgba walls = a.C(0, "#B08A5A"), roof = a.C(1, "#7A2A24"), dark = Hx("#1E1612");
            m.Surface = ItemSurface.Wood;
            var gable = new[] { -w * 0.5f, 0f, w * 0.5f, 0f, w * 0.5f, wallH, 0f, h - 0.04f, -w * 0.5f, wallH };
            Prim.Extrude(m, Xf.Identity, gable, d, walls, walls.Darker(0.1f));
            float slope = MathF.Sqrt(w * w * 0.25f + (h - 0.04f - wallH) * (h - 0.04f - wallH)) + 0.06f;
            float ang = MathF.Atan2(h - 0.04f - wallH, w * 0.5f) * 180f / MathF.PI;
            foreach (float s in Sides)
                Prim.Box(m, Xf.Move(s * w * 0.25f, (wallH + h - 0.04f) * 0.5f + 0.02f, 0f) * Xf.RotZ(-s * ang), slope, 0.025f, d + 0.08f, roof);
            var door = new System.Collections.Generic.List<float> { -0.15f, 0f, 0.15f, 0f };
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f * MathF.PI;
                door.Add(0.15f * MathF.Cos(t));
                door.Add(0.28f + 0.15f * MathF.Sin(t));
            }
            Prim.Extrude(m, Xf.Move(0f, 0.01f, d * 0.5f + 0.002f), door.ToArray(), 0.004f, dark, dark);
        }

        /// <summary>A brick planter full of earth and flowering plants.</summary>
        private static void BrickPlanter(ItemMesh m, ShapeArgs a)
        {
            float w = 1.0f, d = 0.5f, h = 0.45f;
            Rgba brick = a.C(0, "#A8503A"), mortar = Hx("#C8BCA8"), soil = Hx("#4A3424"), leaf = a.C(1, "#4E8A3A"), bloom = a.C(2, "#E8C040");
            m.Surface = ItemSurface.Stone;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, brick);
            for (int r = 1; r < 6; r++)
            {
                float y = h * r / 6f;
                Prim.Box(m, Xf.Move(0f, y, d * 0.5f + 0.001f), w, 0.008f, 0.002f, mortar);
                Prim.Box(m, Xf.Move(0f, y, -d * 0.5f - 0.001f), w, 0.008f, 0.002f, mortar);
                for (int c = 0; c < 5; c++)
                {
                    float x = -w * 0.5f + w * (c + (r % 2 == 0 ? 0.5f : 0f)) / 5f;
                    if (x <= -w * 0.5f + 0.01f) continue;
                    Prim.Box(m, Xf.Move(x, y - h / 12f, d * 0.5f + 0.001f), 0.008f, h / 6f, 0.002f, mortar);
                }
            }
            Prim.Box(m, Xf.Move(0f, h + 0.01f, 0f), w + 0.03f, 0.03f, d + 0.03f, mortar.Darker(0.1f));
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, h + 0.005f, 0f), w - 0.08f, 0.03f, d - 0.08f, soil);
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < 6; i++)
            {
                float x = -w * 0.36f + w * 0.144f * i;
                Prim.Ellipsoid(m, Xf.Move(x, h + 0.1f, 0f), 0.08f, 0.1f, 0.08f, leaf, 10);
                Prim.Sphere(m, Xf.Move(x + 0.03f, h + 0.18f, 0.04f), 0.025f, bloom, 8);
                Prim.Sphere(m, Xf.Move(x - 0.03f, h + 0.16f, -0.03f), 0.022f, bloom.Lighter(0.2f), 8);
            }
        }

        /// <summary>A bale of hay bound with twine; P stack 2 piles a second on top.</summary>
        private static void HayBale(ItemMesh m, ShapeArgs a)
        {
            Rgba hay = a.C(0, "#D8B860"), twine = Hx("#8A6A3A");
            int stack = Math.Max(1, (int)a.P("stack", 1f));
            m.Surface = ItemSurface.Fabric;
            for (int i = 0; i < stack; i++)
            {
                float y = 0.2f + i * 0.4f;
                Prim.RoundBox(m, Xf.Move(0f, y, 0f) * Xf.RotY(i * 6f), 0.9f, 0.38f, 0.45f, 0.04f, i % 2 == 0 ? hay : hay.Darker(0.06f), 12);
                foreach (float s in Sides)
                    Prim.Box(m, Xf.Move(s * 0.22f, y, 0f) * Xf.RotY(i * 6f), 0.02f, 0.39f, 0.46f, twine);
            }
        }

        /// <summary>A block of salt on a short post, licked hollow at one corner.</summary>
        private static void SaltLick(ItemMesh m, ShapeArgs a)
        {
            Rgba salt = a.C(0, "#D8CCC0"), wood = Hx("#7A5634");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, 0.4f, 0f), 0.09f, 0.8f, 0.09f, wood);
            Prim.Box(m, Xf.Move(0f, 0.8f, 0f), 0.25f, 0.025f, 0.25f, wood);
            m.Surface = ItemSurface.Stone;
            Prim.RoundBox(m, Xf.Move(0f, 0.88f, 0f), 0.22f, 0.14f, 0.22f, 0.03f, salt, 10);
        }

        // ------------------------------------------------------------------------------------------- memorials

        /// <summary>
        /// A headstone. P kind: 0 a grave (a round-topped stone and a mound of earth before it), 1 an arched stone on a plinth,
        /// 2 a disc on a block, 3 a square block. Engraved lines on its face.
        /// </summary>
        private static void Headstone(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)a.P("kind", 0f);
            Rgba stone = a.C(0, "#9A9A96"), cut = stone.Darker(0.35f), earth = Hx("#5A4430"), grass = Hx("#5E7E3A");
            float z = kind == 0 ? -0.75f : 0f, face, top;
            m.Surface = ItemSurface.Stone;
            switch (kind)
            {
                case 1:
                {
                    Prim.Box(m, Xf.Move(0f, 0.06f, z), 0.7f, 0.12f, 0.3f, stone.Darker(0.1f));
                    var arch = new System.Collections.Generic.List<float> { -0.28f, 0f, 0.28f, 0f };
                    for (int i = 0; i <= 12; i++)
                    {
                        float t = i / 12f * MathF.PI;
                        arch.Add(0.28f * MathF.Cos(t));
                        arch.Add(0.6f + 0.2f * MathF.Sin(t));
                    }
                    Prim.Extrude(m, Xf.Move(0f, 0.12f, z), arch.ToArray(), 0.12f, stone, stone.Darker(0.08f));
                    face = 0.06f; top = 0.8f;
                    break;
                }
                case 2:
                    Prim.Box(m, Xf.Move(0f, 0.2f, z), 0.5f, 0.4f, 0.25f, stone.Darker(0.08f));
                    Prim.Cylinder(m, Xf.Move(0f, 0.65f, z - 0.06f) * Xf.RotX(90f), 0.25f, 0.12f, 28, stone);
                    face = 0.06f; top = 0.8f;
                    break;
                case 3:
                    Prim.Box(m, Xf.Move(0f, 0.05f, z), 0.75f, 0.1f, 0.4f, stone.Darker(0.1f));
                    Prim.Box(m, Xf.Move(0f, 0.4f, z), 0.6f, 0.6f, 0.3f, stone);
                    face = 0.15f; top = 0.55f;
                    break;
                default:
                {
                    var slab = new System.Collections.Generic.List<float> { -0.25f, 0f, 0.25f, 0f };
                    for (int i = 0; i <= 10; i++)
                    {
                        float t = i / 10f * MathF.PI;
                        slab.Add(0.25f * MathF.Cos(t));
                        slab.Add(0.62f + 0.12f * MathF.Sin(t));
                    }
                    Prim.Extrude(m, Xf.Move(0f, 0f, z), slab.ToArray(), 0.1f, stone, stone.Darker(0.08f));
                    face = 0.05f; top = 0.6f;
                    m.Surface = ItemSurface.Matte;
                    Prim.RoundBox(m, Xf.Move(0f, 0.06f, 0.2f), 0.6f, 0.16f, 1.6f, 0.06f, earth, 12);
                    Prim.Box(m, Xf.Move(0f, 0.005f, 0.2f), 0.8f, 0.01f, 1.8f, grass);
                    m.Surface = ItemSurface.Stone;
                    break;
                }
            }
            // Engraving: a cross or a band, then lines of a name and dates.
            float fz = z + face + 0.001f;
            Prim.Box(m, Xf.Move(0f, top - 0.04f, fz), 0.04f, 0.14f, 0.002f, cut);
            Prim.Box(m, Xf.Move(0f, top - 0.02f, fz), 0.1f, 0.03f, 0.002f, cut);
            for (int l = 0; l < 3; l++)
                Prim.Box(m, Xf.Move(0f, top - 0.18f - l * 0.07f, fz), l == 0 ? 0.3f : 0.2f, 0.022f, 0.002f, cut);
        }

        /// <summary>A plain wooden coffin, its lid on: P upright 1 stands it on end.</summary>
        private static void Coffin(ItemMesh m, ShapeArgs a)
        {
            Rgba wood = a.C(0, "#5A3A24"), brass = Hx("#C8A050");
            bool upright = a.Flag("upright");
            // The six-sided outline, head at +Y, across X.
            float[] outline = { -0.18f, -1f, 0.18f, -1f, 0.32f, 0.5f, 0.22f, 1f, -0.22f, 1f, -0.32f, 0.5f };
            Xf at = upright ? Xf.Move(0f, 1.0f, 0f) : Xf.Move(0f, 0.22f, 0f) * Xf.RotX(-90f);
            m.Surface = ItemSurface.Wood;
            Prim.Extrude(m, at, outline, 0.38f, wood, wood.Darker(0.15f));
            Prim.Extrude(m, at * Xf.Move(0f, 0f, 0.2f), new[] { -0.2f, -0.96f, 0.2f, -0.96f, 0.3f, 0.5f, 0.2f, 0.96f, -0.2f, 0.96f, -0.3f, 0.5f }, 0.03f,
                wood.Lighter(0.08f), wood.Darker(0.1f));
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides)
                foreach (float y in new[] { -0.5f, 0.2f })
                {
                    // On the side, which widens from the foot (0.18) to the shoulders (0.32 at y = 0.5).
                    float edge = 0.18f + (y + 1f) / 1.5f * 0.14f;
                    Prim.Box(m, at * Xf.Move(s * (edge + 0.012f), y, 0f), 0.03f, 0.12f, 0.03f, brass);
                }
        }

        // ------------------------------------------------------------------------------------------- street

        /// <summary>A fire hydrant: a red barrel with a domed cap, a nut on top and nozzles at the sides and front.</summary>
        private static void FireHydrant(ItemMesh m, ShapeArgs a)
        {
            Rgba red = a.C(0, "#C83A2E"), cap = a.C(1, "#E8E4DA");
            m.Surface = ItemSurface.Painted;
            Prim.Lathe(m, Xf.Identity, new[] { 0.15f, 0.15f, 0.11f, 0.11f, 0.13f, 0.13f, 0.1f, 0.03f }, new[] { 0f, 0.05f, 0.07f, 0.5f, 0.52f, 0.56f, 0.66f, 0.7f }, 20, red,
                new[] { red, red, red, red, cap, cap, cap, cap });
            Prim.Cylinder(m, Xf.Move(0f, 0.68f, 0f), 0.025f, 0.05f, 5, cap);
            foreach (float s in Sides) Prim.Cylinder(m, Xf.Move(s * 0.1f, 0.38f, 0f) * Xf.RotZ(-s * 90f), 0.045f, 0.09f, 14, red);
            Prim.Cylinder(m, Xf.Move(0f, 0.34f, 0.1f) * Xf.RotX(90f), 0.06f, 0.08f, 14, red);
            Prim.Cylinder(m, Xf.Move(0f, 0.34f, 0.17f) * Xf.RotX(90f), 0.04f, 0.02f, 6, cap);
        }

        /// <summary>A mailbox. P kind: 0 a rural box with a rounded top and a red flag on a post, 1 a blue street box on short legs.</summary>
        private static void Mailbox(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#3A3E44"), post = Hx("#7A5634"), flag = Hx("#C83A2E");
            if ((int)a.P("kind", 0f) == 1)
            {
                m.Surface = ItemSurface.Painted;
                foreach (float sx in Sides)
                    foreach (float sz in Sides)
                        Prim.Box(m, Xf.Move(sx * 0.2f, 0.1f, sz * 0.22f), 0.05f, 0.2f, 0.05f, body.Darker(0.2f));
                Prim.Box(m, Xf.Move(0f, 0.6f, 0f), 0.5f, 0.8f, 0.55f, body);
                Prim.Cylinder(m, Xf.Move(-0.25f, 1.0f, 0f) * Xf.RotZ(-90f), 0.275f, 0.5f, 24, body);
                Prim.Box(m, Xf.Move(0f, 0.95f, 0.276f), 0.3f, 0.03f, 0.004f, Hx("#1E1E20"));
                Prim.Box(m, Xf.Move(0f, 0.7f, 0.276f), 0.3f, 0.2f, 0.003f, Hx("#E8E4DA"));
                return;
            }
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, 0.5f, -0.05f), 0.09f, 1.0f, 0.09f, post);
            Prim.Box(m, Xf.Move(0f, 0.98f, 0f), 0.2f, 0.03f, 0.45f, post);
            m.Surface = ItemSurface.Metal;
            var arch = new System.Collections.Generic.List<float> { -0.1f, 0f, 0.1f, 0f };
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f * MathF.PI;
                arch.Add(0.1f * MathF.Cos(t));
                arch.Add(0.1f + 0.1f * MathF.Sin(t));
            }
            Prim.Extrude(m, Xf.Move(0f, 0.995f, 0f), arch.ToArray(), 0.48f, body, body.Darker(0.1f));
            Prim.Box(m, Xf.Move(0.105f, 1.12f, -0.1f), 0.01f, 0.18f, 0.03f, flag);
            Prim.Box(m, Xf.Move(0.105f, 1.18f, -0.05f), 0.01f, 0.06f, 0.08f, flag);
        }

        /// <summary>A barricade: two A-frame legs and a top board striped orange and white.</summary>
        private static void RoadBarrier(ItemMesh m, ShapeArgs a)
        {
            Rgba orange = a.C(0, "#E86A2E"), white = Hx("#F2F0EA"), leg = Hx("#9AA0A6");
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides)
                foreach (float f in Sides)
                    Prim.Rod(m, Xf.Identity, new P3(s * 0.5f, 0.9f, 0f), new P3(s * 0.52f, 0f, f * 0.28f), 0.018f, 6, leg);
            m.Surface = ItemSurface.Painted;
            foreach (float y in new[] { 0.88f, 0.55f })
            {
                int n = 6;
                for (int i = 0; i < n; i++)
                {
                    float x = -0.6f + 1.2f * (i + 0.5f) / n;
                    Prim.Box(m, Xf.Move(x, y, 0.03f), 1.2f / n, 0.18f, 0.025f, i % 2 == 0 ? orange : white);
                }
            }
        }

        /// <summary>A traffic cone on its square base, with two reflective bands.</summary>
        private static void RoadCone(ItemMesh m, ShapeArgs a)
        {
            Rgba orange = a.C(0, "#E86A2E"), white = Hx("#F2F0EA");
            m.Surface = ItemSurface.Rubber;
            Prim.Box(m, Xf.Move(0f, 0.015f, 0f), 0.36f, 0.03f, 0.36f, orange.Darker(0.2f));
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { 0.14f, 0.12f, 0.1f, 0.085f, 0.07f, 0.05f, 0.03f, 0.02f }, new[] { 0.03f, 0.15f, 0.25f, 0.33f, 0.42f, 0.53f, 0.65f, 0.7f }, 20, orange,
                new[] { orange, orange, white, white, orange, white, orange, orange });
        }

        /// <summary>
        /// A plastic road block: the sloping-sided barrier of highway works moulded hollow, P w long across X, with a white
        /// band along each face, a filler cap on top and fork slots at the foot.
        /// </summary>
        private static void RoadBlock(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 2.0f);
            Rgba shell = a.C(0, "#E8642E"), band = a.C(1, "#E8E4DA");
            float[] profile = { -0.3f, 0f, 0.3f, 0f, 0.3f, 0.08f, 0.2f, 0.22f, 0.08f, 0.8f, -0.08f, 0.8f, -0.2f, 0.22f, -0.3f, 0.08f };
            m.Surface = ItemSurface.Plain;
            Prim.Extrude(m, Xf.RotY(90f), profile, w, shell, shell.Darker(0.08f));
            // The band follows the sloping face between 0.4 and 0.55 m, where the face is at |z| 0.08 + 0.12 (0.8 - y) / 0.58.
            foreach (float s in Sides)
            {
                float z0 = 0.08f + 0.12f * (0.8f - 0.4f) / 0.58f + 0.004f, z1 = 0.08f + 0.12f * (0.8f - 0.55f) / 0.58f + 0.004f;
                Prim.Quad(m, Xf.Identity, new P3(-w * 0.46f, 0.4f, s * z0), new P3(w * 0.46f, 0.4f, s * z0),
                    new P3(w * 0.46f, 0.55f, s * z1), new P3(-w * 0.46f, 0.55f, s * z1), new P3(0f, 0.12f, s * 0.58f).Normalized(P3.Up), band);
                Prim.Box(m, Xf.Move(s * w * 0.3f, 0.04f, 0f), 0.2f, 0.08f, 0.62f, shell.Darker(0.4f));
            }
            Prim.Cylinder(m, Xf.Move(-w * 0.3f, 0.8f, 0f), 0.05f, 0.03f, 14, shell.Darker(0.15f));
        }

        /// <summary>A wooden pallet; P load 1 leaves a dozen bricks on it, eight in a course and four on top.</summary>
        private static void Pallet(ItemMesh m, ShapeArgs a)
        {
            Rgba wood = a.C(0, "#B8925A"), brick = a.C(1, "#A8503A"), mortar = Hx("#C8BCA8");
            float w = 1.2f, d = 1.0f;
            m.Surface = ItemSurface.Wood;
            foreach (float x in new[] { -0.55f, 0f, 0.55f }) Prim.Box(m, Xf.Move(x, 0.05f, 0f), 0.1f, 0.1f, d, wood.Darker(0.1f));
            for (int i = 0; i < 7; i++) Prim.Box(m, Xf.Move(0f, 0.115f, -d * 0.5f + 0.07f + i * (d - 0.14f) / 6f), w, 0.025f, 0.1f, wood);
            if ((int)a.P("load", 0f) != 1) return;
            m.Surface = ItemSurface.Stone;
            const float bl = 0.215f, bh = 0.065f, bd = 0.1025f, deck = 0.1275f;
            for (int i = 0; i < 12; i++)
            {
                bool top = i >= 8;
                int col = top ? (i - 8) % 2 : i % 4, row = top ? (i - 8) / 2 : i / 4;
                // The upper course lies crosswise over the lower, as bricks are stacked to bind.
                float x = top ? -0.12f + col * 0.11f : -0.33f + col * 0.22f, z = top ? -0.05f + row * 0.22f : -0.05f + row * 0.11f;
                Rgba c = brick.Darker(0.06f + 0.24f * IconCanvas.Hash01(a.Seed + i, 3, 7));
                if (top) Prim.Box(m, Xf.Move(x, deck + bh * 1.5f + 0.002f, z) * Xf.RotY(90f), bl, bh, bd, c);
                else Prim.Box(m, Xf.Move(x, deck + bh * 0.5f, z), bl, bh, bd, c);
            }
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, deck + 0.001f, 0.03f), 0.9f, 0.002f, 0.3f, mortar.Darker(0.2f));
        }

        // ------------------------------------------------------------------------------------------- bins and barrels

        /// <summary>
        /// A bin. P kind: 0 a galvanised can with a lid, 1 a round plastic bin with a swing top, 2 a slatted street bin, 3 a
        /// recycling box, 4 a dumpster, 5 a wheelie bin. P w, d, h.
        /// </summary>
        private static void Bin(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.55f), d = a.P("d", 0.55f), h = a.P("h", 0.75f);
            int kind = (int)a.P("kind", 0f);
            Rgba c = a.C(0, "#9AA0A6"), lid = a.C(1, "#7A8088"), dark = Hx("#1E1E20");
            switch (kind)
            {
                case 0:
                {
                    m.Surface = ItemSurface.Metal;
                    float r = w * 0.45f;
                    var rings = new Rgba[] { c, c, c.Darker(0.15f), c, c, c.Darker(0.15f), c, c };
                    Prim.Lathe(m, Xf.Identity, new[] { r * 0.92f, r * 0.95f, r * 0.97f, r * 0.97f, r, r, r, r * 1.02f }, new[] { 0f, h * 0.05f, h * 0.3f, h * 0.32f, h * 0.62f, h * 0.64f, h * 0.88f, h * 0.9f }, 22, c, rings);
                    Prim.Lathe(m, Xf.Identity, new[] { r * 1.06f, r * 1.06f, r * 0.9f, 0.001f }, new[] { h * 0.88f, h * 0.92f, h * 0.97f, h * 0.98f }, 22, lid);
                    Prim.Tube(m, Xf.Identity, new[] { new P3(-0.06f, h * 0.98f, 0f), new P3(-0.04f, h * 1.0f, 0f), new P3(0.04f, h * 1.0f, 0f), new P3(0.06f, h * 0.98f, 0f) }, new[] { 0.008f }, 6, lid);
                    foreach (float s in Sides) Prim.Box(m, Xf.Move(s * r * 1.02f, h * 0.78f, 0f), 0.02f, 0.03f, 0.12f, lid);
                    break;
                }
                case 1:
                    m.Surface = ItemSurface.Plain;
                    Prim.Lathe(m, Xf.Identity, new[] { w * 0.42f, w * 0.5f, w * 0.5f }, new[] { 0f, h * 0.7f, h * 0.72f }, 22, c);
                    Prim.Lathe(m, Xf.Identity, new[] { w * 0.5f, w * 0.48f, w * 0.3f, 0.001f }, new[] { h * 0.72f, h * 0.82f, h * 0.96f, h }, 22, lid);
                    Prim.Box(m, Xf.Move(0f, h * 0.84f, w * 0.38f) * Xf.RotX(-20f), w * 0.4f, h * 0.1f, 0.01f, dark);
                    break;
                case 2:
                    m.Surface = ItemSurface.Painted;
                    Prim.Cylinder(m, Xf.Identity, w * 0.5f, 0.04f, 20, lid);
                    for (int i = 0; i < 16; i++)
                    {
                        float ang = i * 22.5f, rad = ang * MathF.PI / 180f;
                        Prim.Box(m, Xf.Move(MathF.Sin(rad) * w * 0.46f, h * 0.48f, MathF.Cos(rad) * w * 0.46f) * Xf.RotY(ang), w * 0.14f, h * 0.88f, 0.02f, c);
                    }
                    foreach (float y in new[] { h * 0.1f, h * 0.86f }) Prim.Torus(m, Xf.Move(0f, y, 0f), w * 0.47f, 0.012f, 24, 6, lid);
                    Prim.Lathe(m, Xf.Identity, new[] { w * 0.5f, w * 0.5f, w * 0.3f, 0.001f }, new[] { h * 0.92f, h * 0.95f, h * 0.99f, h }, 20, lid);
                    break;
                case 4:
                {
                    m.Surface = ItemSurface.Plain;
                    Prim.Box(m, Xf.Move(0f, h * 0.46f, 0f), w, h * 0.8f, d * 0.9f, c);
                    Prim.Box(m, Xf.Move(0f, h * 0.46f, d * 0.46f), w * 0.98f, h * 0.06f, 0.04f, c.Darker(0.15f));
                    foreach (float s in Sides)
                        Prim.Box(m, Xf.Move(s * w * 0.25f, h * 0.9f, 0f) * Xf.RotX(-8f), w * 0.49f, 0.03f, d * 0.94f, lid);
                    m.Surface = ItemSurface.Rubber;
                    foreach (float sx in Sides)
                        foreach (float sz in Sides) Prim.Cylinder(m, Xf.Move(sx * w * 0.42f, 0.05f, sz * d * 0.36f) * Xf.RotZ(90f), 0.05f, 0.04f, 10, dark);
                    break;
                }
                case 5:
                {
                    m.Surface = ItemSurface.Plain;
                    // It has no top of its own: its rim stands up into the lid.
                    Prim.Lathe(m, Xf.Move(0f, 0.04f, 0f) * Xf.Scale(1f, 1f, d / w) * Xf.RotY(45f), new[] { w * 0.6f, w * 0.7f }, new[] { 0f, h * 0.95f - 0.04f }, 4, c, null, true, false);
                    Prim.Box(m, Xf.Move(0f, h * 0.95f, 0.02f), w * 1.0f, 0.04f, d * 1.02f, lid);
                    Prim.Box(m, Xf.Move(0f, h * 0.95f, -d * 0.52f), w * 0.8f, 0.05f, 0.05f, lid.Darker(0.15f));
                    m.Surface = ItemSurface.Rubber;
                    foreach (float s in Sides) Prim.Cylinder(m, Xf.Move(s * w * 0.42f, 0.1f, -d * 0.42f) * Xf.RotZ(90f), 0.1f, 0.05f, 14, dark);
                    break;
                }
                default:
                    m.Surface = ItemSurface.Plain;
                    Prim.Box(m, Xf.Move(0f, h * 0.46f, 0f), w * 0.94f, h * 0.92f, d * 0.94f, c);
                    Prim.Box(m, Xf.Move(0f, h * 0.95f, 0f), w, h * 0.06f, d, lid);
                    Prim.Box(m, Xf.Move(0f, h * 0.99f, d * 0.15f), w * 0.5f, 0.01f, d * 0.12f, dark);
                    Prim.Box(m, Xf.Move(0f, h * 0.55f, d * 0.47f + 0.002f), w * 0.3f, w * 0.3f, 0.003f, Hx("#F2F0EA"));
                    break;
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A cardboard moving box, its flaps open and a strip of tape down one side.</summary>
        private static void MovingBox(ItemMesh m, ShapeArgs a)
        {
            float w = 0.5f, d = 0.4f, h = 0.4f;
            Rgba card = a.C(0, "#C8A070"), tape = Hx("#B88A50");
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, card);
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(0f, h + 0.08f, s * (d * 0.5f + 0.04f)) * Xf.RotX(s * 60f), w * 0.98f, 0.18f, 0.006f, card.Darker(0.06f));
                Prim.Box(m, Xf.Move(s * (w * 0.5f + 0.05f), h + 0.06f, 0f) * Xf.RotZ(-s * 55f), 0.006f, 0.14f, d * 0.96f, card.Darker(0.1f));
            }
            Prim.Box(m, Xf.Move(0f, h * 0.5f, d * 0.5f + 0.002f), 0.05f, h, 0.002f, tape);
        }

        /// <summary>A plastic laundry basket with clothes heaped in it.</summary>
        private static void LaundryBasket(ItemMesh m, ShapeArgs a)
        {
            Rgba basket = a.C(0, "#E8E4DA"), slot = basket.Darker(0.35f);
            float w = 0.55f, d = 0.4f, h = 0.32f;
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, 0.01f, 0f), w * 0.9f, 0.02f, d * 0.9f, basket);
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(0f, h * 0.5f, s * d * 0.48f) * Xf.RotX(s * 5f), w, h, 0.012f, basket);
                Prim.Box(m, Xf.Move(s * w * 0.48f, h * 0.5f, 0f) * Xf.RotZ(-s * 5f), 0.012f, h, d, basket);
                for (int i = 0; i < 5; i++)
                    Prim.Box(m, Xf.Move(-w * 0.32f + i * w * 0.16f, h * 0.55f, s * (d * 0.48f + 0.007f)), 0.06f, h * 0.35f, 0.002f, slot);
            }
            m.Surface = ItemSurface.Fabric;
            Rgba[] cloth = { Hx("#4A6A9A"), Hx("#C84A4A"), Hx("#E8E0CC"), Hx("#6A8A4A") };
            for (int i = 0; i < 4; i++)
                Prim.Ellipsoid(m, Xf.Move(-0.15f + i * 0.1f, h * 0.85f, (i % 2 == 0 ? -0.05f : 0.06f)) * Xf.RotY(i * 40f), 0.12f, 0.06f, 0.09f, cloth[i], 10);
        }

        /// <summary>A barrel. P kind: 0 wooden staves bound with iron hoops, 1 a steel drum with rolled rims.</summary>
        private static void Barrel(ItemMesh m, ShapeArgs a)
        {
            Rgba c = a.C(0, "#8A6240"), hoop = a.C(1, "#3A3A3C");
            if ((int)a.P("kind", 0f) == 1)
            {
                m.Surface = ItemSurface.Painted;
                Prim.Cylinder(m, Xf.Identity, 0.28f, 0.88f, 24, c);
                foreach (float rim in new[] { 0.01f, 0.3f, 0.58f, 0.87f }) Prim.Torus(m, Xf.Move(0f, rim, 0f), 0.28f, 0.012f, 24, 6, c.Darker(0.15f));
                Prim.Cylinder(m, Xf.Move(0.12f, 0.88f, 0f), 0.03f, 0.01f, 8, hoop);
                return;
            }
            m.Surface = ItemSurface.Wood;
            float[] y = { 0f, 0.1f, 0.25f, 0.45f, 0.65f, 0.8f, 0.9f };
            float[] r = { 0.24f, 0.26f, 0.285f, 0.3f, 0.285f, 0.26f, 0.24f };
            Prim.Lathe(m, Xf.Identity, r, y, 24, c);
            m.Surface = ItemSurface.Metal;
            foreach (int i in new[] { 1, 2, 4, 5 }) Prim.Torus(m, Xf.Move(0f, y[i], 0f), r[i] + 0.003f, 0.008f, 24, 4, hoop);
            m.Surface = ItemSurface.Wood;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * 30f, rad = ang * MathF.PI / 180f;
                Prim.Box(m, Xf.Move(MathF.Sin(rad) * 0.3f, 0.45f, MathF.Cos(rad) * 0.3f) * Xf.RotY(ang), 0.004f, 0.16f, 0.004f, c.Darker(0.25f));
            }
        }

        // ------------------------------------------------------------------------------------------- display

        /// <summary>A dressmaker's mannequin: a fabric torso and head on a pole and a round base.</summary>
        private static void Mannequin(ItemMesh m, ShapeArgs a)
        {
            Rgba body = a.C(0, "#E8DCC8"), stand = Hx("#2E2E30");
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Identity, 0.18f, 0.03f, 20, stand);
            Prim.Cylinder(m, Xf.Identity, 0.015f, 0.9f, 8, stand);
            m.Surface = ItemSurface.Fabric;
            Prim.Lathe(m, Xf.Move(0f, 0.86f, 0f) * Xf.Scale(1f, 1f, 0.7f), new[] { 0.16f, 0.17f, 0.14f, 0.15f, 0.17f, 0.12f, 0.05f },
                new[] { 0f, 0.1f, 0.25f, 0.38f, 0.5f, 0.6f, 0.64f }, 20, body);
            Prim.Cylinder(m, Xf.Move(0f, 1.48f, 0f), 0.045f, 0.1f, 12, body);
            Prim.Ellipsoid(m, Xf.Move(0f, 1.66f, 0f), 0.09f, 0.12f, 0.1f, body, 14);
            foreach (float s in Sides) Prim.Ellipsoid(m, Xf.Move(s * 0.17f, 1.42f, 0f), 0.05f, 0.05f, 0.05f, body, 10);
        }

        /// <summary>A teaching skeleton hung from a stand: skull, spine, ribs, pelvis, arms and legs.</summary>
        private static void DisplaySkeleton(ItemMesh m, ShapeArgs a)
        {
            Rgba bone = a.C(0, "#E8E0C8"), stand = Hx("#3A3E44"), dark = Hx("#2A2420");
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, 0f, -0.1f), 0.17f, 0.03f, 18, stand);
            Prim.Rod(m, Xf.Identity, new P3(0f, 0f, -0.1f), new P3(0f, 1.72f, -0.1f), 0.012f, 8, stand);
            Prim.Rod(m, Xf.Identity, new P3(0f, 1.72f, -0.1f), new P3(0f, 1.72f, -0.02f), 0.01f, 6, stand);
            m.Surface = ItemSurface.Matte;
            Prim.Ellipsoid(m, Xf.Move(0f, 1.6f, 0f), 0.075f, 0.09f, 0.09f, bone, 14);
            Prim.Ellipsoid(m, Xf.Move(0f, 1.52f, 0.03f), 0.05f, 0.03f, 0.055f, bone, 10);
            foreach (float s in Sides) Prim.Ellipsoid(m, Xf.Move(s * 0.03f, 1.6f, 0.075f), 0.02f, 0.022f, 0.01f, dark, 8);
            Prim.Rod(m, Xf.Identity, new P3(0f, 1.5f, -0.01f), new P3(0f, 0.95f, -0.02f), 0.015f, 6, bone);
            for (int i = 0; i < 6; i++)
            {
                float y = 1.36f - i * 0.05f, r = 0.11f - i * 0.004f;
                Prim.Torus(m, Xf.Move(0f, y, 0.01f) * Xf.Scale(1f, 1f, 0.75f), r, 0.008f, 18, 4, bone);
            }
            Prim.Ellipsoid(m, Xf.Move(0f, 0.92f, 0f), 0.13f, 0.07f, 0.08f, bone, 12);
            foreach (float s in Sides)
            {
                Prim.Rod(m, Xf.Identity, new P3(s * 0.06f, 1.44f, 0f), new P3(s * 0.17f, 1.42f, -0.01f), 0.01f, 6, bone);
                Prim.Rod(m, Xf.Identity, new P3(s * 0.18f, 1.42f, 0f), new P3(s * 0.2f, 1.14f, 0.02f), 0.014f, 6, bone);
                Prim.Rod(m, Xf.Identity, new P3(s * 0.2f, 1.13f, 0.02f), new P3(s * 0.21f, 0.88f, 0.05f), 0.011f, 6, bone);
                Prim.Ellipsoid(m, Xf.Move(s * 0.21f, 0.83f, 0.05f), 0.025f, 0.05f, 0.012f, bone, 8);
                Prim.Rod(m, Xf.Identity, new P3(s * 0.09f, 0.88f, 0f), new P3(s * 0.1f, 0.48f, 0.01f), 0.018f, 6, bone);
                Prim.Sphere(m, Xf.Move(s * 0.1f, 0.47f, 0.02f), 0.025f, bone, 8);
                Prim.Rod(m, Xf.Identity, new P3(s * 0.1f, 0.46f, 0.01f), new P3(s * 0.1f, 0.08f, 0f), 0.014f, 6, bone);
                Prim.Ellipsoid(m, Xf.Move(s * 0.1f, 0.06f, 0.05f), 0.03f, 0.02f, 0.07f, bone, 8);
            }
        }

        /// <summary>A trophy: a gold cup with two handles on a wooden plinth with a plate.</summary>
        private static void TrophyCup(ItemMesh m, ShapeArgs a)
        {
            Rgba gold = a.C(0, "#D8B040"), wood = Hx("#3A2418"), plate = Hx("#C8CCD2");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, 0.04f, 0f), 0.14f, 0.08f, 0.14f, wood);
            Prim.Box(m, Xf.Move(0f, 0.04f, 0.071f), 0.08f, 0.03f, 0.002f, plate);
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { 0.05f, 0.04f, 0.012f, 0.012f, 0.03f, 0.07f, 0.08f, 0.075f }, new[] { 0.08f, 0.1f, 0.12f, 0.2f, 0.22f, 0.3f, 0.38f, 0.4f }, 20, gold);
            foreach (float s in Sides)
                Prim.Tube(m, Xf.Identity, new[] { new P3(s * 0.07f, 0.36f, 0f), new P3(s * 0.11f, 0.35f, 0f), new P3(s * 0.11f, 0.29f, 0f), new P3(s * 0.05f, 0.26f, 0f) }, new[] { 0.007f }, 6, gold);
        }

        /// <summary>A clothes rack: a chrome rail on wheeled feet, garments on hangers.</summary>
        private static void ClothesRack(ItemMesh m, ShapeArgs a)
        {
            Rgba chrome = Hx("#C9CDD2"), dark = Hx("#1E1E20");
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides)
            {
                Prim.Rod(m, Xf.Identity, new P3(s * 0.58f, 0.06f, 0f), new P3(s * 0.58f, 1.45f, 0f), 0.014f, 8, chrome);
                Prim.Rod(m, Xf.Identity, new P3(s * 0.58f, 0.06f, -0.24f), new P3(s * 0.58f, 0.06f, 0.24f), 0.014f, 8, chrome);
                foreach (float f in Sides) Prim.Sphere(m, Xf.Move(s * 0.58f, 0.03f, f * 0.24f), 0.03f, dark, 8);
            }
            Prim.Rod(m, Xf.Identity, new P3(-0.6f, 1.45f, 0f), new P3(0.6f, 1.45f, 0f), 0.012f, 8, chrome);
            m.Surface = ItemSurface.Fabric;
            Rgba[] clothes = { a.C(0, "#3A4A6A"), Hx("#8A3A2E"), Hx("#E8E0CC"), Hx("#4E6A3A"), Hx("#2E2E30"), Hx("#C8A050") };
            for (int i = 0; i < 6; i++)
            {
                float x = -0.45f + i * 0.18f, len = i % 2 == 0 ? 0.7f : 0.95f;
                Prim.Tube(m, Xf.Identity, new[] { new P3(x - 0.18f, 1.36f, 0f), new P3(x, 1.41f, 0f), new P3(x + 0.18f, 1.36f, 0f) }, new[] { 0.005f }, 4, chrome);
                Prim.Box(m, Xf.Move(x, 1.36f - len * 0.5f, 0f) * Xf.RotY(78f), 0.38f, len, 0.06f, clothes[i]);
            }
        }
    }
}
