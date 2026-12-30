using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Melee weapons, bows and the abstract firearm, ammunition and device silhouettes. Firearms are outlines
    /// with no working parts: AFTERFALL shows and handles them, it does not describe how they are made.
    /// Handled convention: grip at the origin, handle or barrel along +X, edge towards −Y.
    /// Colour 0 is the head, blade or body, 1 the handle or stock, 2 a detail (tape, nails, fittings).
    /// </summary>
    public static partial class ItemShapes
    {
        private const float Level = 4f;

        private static void RegisterWeapons()
        {
            const string g = "weapons";
            Add(g, "bat", ItemPose.Handled, Bat);
            Add(g, "club", ItemPose.Handled, Club);
            Add(g, "mace", ItemPose.Handled, Mace);
            Add(g, "pipe_weapon", ItemPose.Handled, Pipe);
            Add(g, "plank_weapon", ItemPose.Handled, Plank);
            Add(g, "machete", ItemPose.Handled, Machete);
            Add(g, "sword", ItemPose.Handled, Sword);
            Add(g, "spear", ItemPose.Handled, Spear);
            Add(g, "golf_club", ItemPose.Handled, GolfClub);
            Add(g, "hockey_stick", ItemPose.Handled, HockeyStick);
            Add(g, "baton", ItemPose.Handled, Baton);
            Add(g, "cue", ItemPose.Handled, Cue);
            Add(g, "knuckles", ItemPose.Upright, Knuckles);
            Add(g, "stone_tool", ItemPose.Handled, StoneTool);
            Add(g, "bow", ItemPose.Handled, Bow, 0f, 70f);
            Add(g, "crossbow", ItemPose.Handled, Crossbow, -70f, Level);
            Add(g, "arrow", ItemPose.Handled, Arrow);
            Add(g, "pistol", ItemPose.Handled, Pistol, 0f, Level);
            Add(g, "revolver", ItemPose.Handled, Revolver, 0f, Level);
            Add(g, "long_gun", ItemPose.Handled, LongGun, 0f, Level);
            Add(g, "magazine", ItemPose.Upright, Magazine);
            Add(g, "cartridge", ItemPose.Upright, Cartridge);
            Add(g, "shell", ItemPose.Upright, Shell);
            Add(g, "ammo_box", ItemPose.Upright, AmmoBox);
            Add(g, "scope", ItemPose.Handled, Scope, 0f, Level);
            Add(g, "gun_part", ItemPose.Upright, GunPart);
            Add(g, "fire_bottle", ItemPose.Upright, FireBottle);
            Add(g, "grenade", ItemPose.Upright, Grenade);
            Add(g, "device", ItemPose.Upright, Device);
            Add(g, "shield", ItemPose.Upright, Shield);
        }

        /// <summary>A baseball bat: P l, nails (flag), taped (flag). Colours: wood, tape, nails.</summary>
        private static void Bat(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.84f, 0.3f, 1.2f);
            Rgba wood = a.C(0, "#C9A26B"), tape = a.C(1, "#2B2B2B"), nail = a.C(2, "#8A8F96");
            m.Surface = a.Flag("metal") ? ItemSurface.Metal : ItemSurface.Wood;
            Prim.Lathe(m, Xf.Move(-0.08f, 0f, 0f) * Xf.RotZ(-90f),
                new[] { 0.0001f, 0.02f, 0.022f, 0.014f, 0.015f, 0.026f, 0.034f, 0.035f, 0.03f, 0.0001f },
                new[] { 0f, 0.002f, 0.012f, 0.03f, l * 0.35f, l * 0.6f, l * 0.85f, l * 0.97f, l, l * 1.003f }, 16, wood);
            if (a.Flag("taped"))
            {
                m.Surface = ItemSurface.Fabric;
                Prim.Rod(m, Xf.Identity, new P3(-0.05f, 0f, 0f), new P3(l * 0.22f, 0f, 0f), 0.0165f, 12, tape);
            }
            if (a.Flag("nails")) Nails(m, a, l * 0.7f, l * 0.92f, 0.034f, nail);
        }

        /// <summary>Nails driven through a head between x0 and x1 (radius r around the X axis).</summary>
        private static void Nails(ItemMesh m, ShapeArgs a, float x0, float x1, float r, Rgba c)
        {
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 9; i++)
            {
                float x = x0 + (x1 - x0) * ((i * 0.37f + a.Rand(40 + i) * 0.2f) % 1f);
                float ang = i * 2.4f + a.Rand(60 + i);
                var dir = new P3(0.1f, MathF.Cos(ang), MathF.Sin(ang));
                Prim.Rod(m, Xf.Identity, new P3(x, dir.Y * r * 0.6f, dir.Z * r * 0.6f), new P3(x + dir.X * r, dir.Y * (r + 0.045f), dir.Z * (r + 0.045f)), 0.0025f, 5, c);
            }
        }

        /// <summary>A club, table leg or branch: P l, r (head radius), knotty (flag), nails (flag). Colours: wood, -, nails.</summary>
        private static void Club(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.2f, 1.2f), r = Clampf(a.P("r", 0.032f), 0.015f, 0.08f);
            Rgba wood = a.C(0, "#8E6A44"), nail = a.C(2, "#8A8F96");
            m.Surface = ItemSurface.Wood;
            var path = new P3[7];
            var rad = new float[7];
            bool knotty = a.Flag("knotty");
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                path[i] = new P3(-0.06f + (l + 0.02f) * t, knotty ? (a.Rand(i) - 0.5f) * 0.02f : 0f, knotty ? (a.Rand(i + 9) - 0.5f) * 0.02f : 0f);
                rad[i] = 0.016f + (r - 0.016f) * t * t + (knotty && i % 2 == 1 ? 0.004f : 0f);
            }
            Prim.Tube(m, Xf.Identity, path, rad, 10, wood);
            if (a.Flag("nails")) Nails(m, a, l * 0.6f, l * 0.92f, r, nail);
        }

        /// <summary>A mace: a handle with a flanged metal head. P l. Colours: head, handle.</summary>
        private static void Mace(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.25f, 1f);
            Rgba head = a.C(0, "#5E6166"), handle = a.C(1, "#7A5634");
            Handle(m, -0.06f, l * 0.85f, 0.016f, handle);
            m.Surface = ItemSurface.Metal;
            Prim.Sphere(m, Xf.Move(l * 0.88f, 0f, 0f), 0.035f, head, 12);
            for (int k = 0; k < 6; k++)
                Prim.Extrude(m, Xf.Move(l * 0.88f, 0f, 0f) * Xf.RotX(k * 30f), new[] { -0.05f, 0f, 0.05f, 0f, 0.03f, 0.055f, -0.03f, 0.055f }, 0.006f, head, head);
        }

        /// <summary>A length of pipe: P l, r, fitting (flag: a joint at the end). Colours: metal.</summary>
        private static void Pipe(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.2f, 1.5f), r = Clampf(a.P("r", 0.016f), 0.008f, 0.04f);
            Rgba metal = a.C(0, "#6A6E73");
            m.Surface = a.Flag("plastic") ? ItemSurface.Plain : ItemSurface.Metal;
            Prim.Lathe(m, Xf.Move(-0.08f, 0f, 0f) * Xf.RotZ(-90f), new[] { r, r, r * 0.75f }, new[] { 0f, l, l }, 14, metal, null, false, false);
            Prim.Lathe(m, Xf.Move(-0.08f, 0f, 0f) * Xf.RotZ(-90f), new[] { r * 0.75f, r }, new[] { 0f, 0f }, 14, metal, null, false, false);
            if (a.Flag("fitting")) Prim.Cylinder(m, Xf.Move(l - 0.1f, 0f, 0f) * Xf.RotZ(-90f), r * 1.35f, 0.05f, 14, metal);
        }

        /// <summary>A plank or board used as a weapon: P l, w, nails (flag). Colours: wood, -, nails.</summary>
        private static void Plank(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.9f, 0.3f, 2f), w = Clampf(a.P("w", 0.09f), 0.04f, 0.3f);
            Rgba wood = a.C(0, "#C9A26B"), nail = a.C(2, "#8A8F96");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(l * 0.5f - 0.08f, 0f, 0f), l, w, 0.022f, wood);
            if (!a.Flag("nails")) return;
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 5; i++)
            {
                float x = l * (0.62f + i * 0.07f) - 0.08f, y = (a.Rand(i) - 0.5f) * w * 0.6f;
                Prim.Rod(m, Xf.Identity, new P3(x, y, -0.011f), new P3(x, y, 0.06f), 0.0025f, 5, nail);
            }
        }

        /// <summary>A machete (curve bends the tip down: kukri-like): P l, curve, w. Colours: blade, handle.</summary>
        private static void Machete(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.25f, 1f), curve = Clampf(a.P("curve", 0f), 0f, 1f), w = Clampf(a.P("w", 0.05f), 0.02f, 0.1f);
            Rgba blade = a.C(0, "#8A8F96"), handle = a.C(1, "#2B2B2B");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0.03f, 0f, 0f), 0.15f, 0.03f, 0.022f, 0.7f, handle, 10);
            m.Surface = ItemSurface.Metal;
            var outline = new System.Collections.Generic.List<float>();
            const int n = 8;
            float b0 = 0.1f, b1 = l - 0.05f;
            for (int i = 0; i <= n; i++) // back edge
            {
                float t = i / (float)n, x = b0 + (b1 - b0) * t;
                outline.Add(x);
                outline.Add(0.008f - curve * 0.06f * t * t);
            }
            outline.Add(b1 + 0.04f);
            outline.Add(-w * 0.6f - curve * 0.07f);
            for (int i = n; i >= 0; i--) // edge, widening towards the tip
            {
                float t = i / (float)n, x = b0 + (b1 - b0) * t;
                outline.Add(x);
                outline.Add(-w * (0.7f + 0.4f * t) - curve * 0.06f * t * t);
            }
            Prim.Extrude(m, Xf.Identity, outline.ToArray(), 0.003f, blade, blade);
        }

        /// <summary>A sword (curve for a sabre or katana-like curve): P l, curve, guard (flag). Colours: blade, grip, guard.</summary>
        private static void Sword(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1f, 0.4f, 1.4f), curve = Clampf(a.P("curve", 0f), 0f, 1f);
            Rgba blade = a.C(0, "#C9CDD2"), grip = a.C(1, "#3B2A1E"), guard = a.C(2, "#C9A227");
            m.Surface = ItemSurface.Leather;
            Prim.Rod(m, Xf.Identity, new P3(-0.08f, 0f, 0f), new P3(0.14f, 0f, 0f), 0.015f, 10, grip);
            m.Surface = ItemSurface.Metal;
            if (a.P("guard", 1f) > 0.5f) Prim.RoundBox(m, Xf.Move(0.15f, 0f, 0f), 0.015f, 0.12f, 0.03f, 0.5f, guard, 10);
            else Prim.Cylinder(m, Xf.Move(0.143f, 0f, 0f) * Xf.RotZ(-90f), 0.035f, 0.01f, 16, guard);
            Prim.Sphere(m, Xf.Move(-0.085f, 0f, 0f), 0.02f, guard, 10);
            var outline = new System.Collections.Generic.List<float>();
            const int n = 10;
            float b0 = 0.16f, len = l - 0.16f;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                outline.Add(b0 + len * t);
                outline.Add(0.014f + curve * 0.06f * t * t - (t > 0.85f ? (t - 0.85f) * 0.08f * (1f - curve) : 0f));
            }
            for (int i = n; i >= 0; i--)
            {
                float t = i / (float)n;
                outline.Add(b0 + len * t - (i == n ? 0.03f : 0f));
                outline.Add(-0.014f + curve * 0.06f * t * t + (t > 0.85f ? (t - 0.85f) * 0.08f : 0f));
            }
            Prim.Extrude(m, Xf.Identity, outline.ToArray(), 0.004f, blade, blade);
        }

        /// <summary>A spear: P l, blade (head length), crafted (flag: a blade lashed to a pole), wide (flag: a broad polearm head). Colours: head, shaft, lashing.</summary>
        private static void Spear(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.6f, 0.6f, 2.5f), b = Clampf(a.P("blade", 0.2f), 0.06f, 0.5f);
            bool crafted = a.Flag("crafted"), wide = a.Flag("wide");
            Rgba head = a.C(0, "#8A8F96"), shaft = a.C(1, "#9C7048"), lash = a.C(2, "#D9C29A");
            Handle(m, -0.4f, l - b - 0.4f, 0.015f, shaft);
            float x0 = l - b - 0.42f;
            m.Surface = crafted && a.Flag("sharpened") ? ItemSurface.Wood : ItemSurface.Metal;
            if (crafted && a.Flag("sharpened"))
            {
                Prim.Cone(m, Xf.Move(x0, 0f, 0f) * Xf.RotZ(-90f), 0.015f, 0.001f, b, 10, shaft);
                return;
            }
            float w = wide ? 0.07f : 0.025f;
            Prim.Extrude(m, Xf.Identity, new[] { x0 - 0.02f, -w * 0.3f, x0 + b * 0.3f, -w, x0 + b, 0f, x0 + b * 0.3f, w, x0 - 0.02f, w * 0.3f }, 0.006f, head, head);
            if (crafted)
            {
                m.Surface = ItemSurface.Fabric;
                for (int i = 0; i < 4; i++)
                    Prim.Torus(m, Xf.Move(x0 - 0.04f + i * 0.015f, 0f, 0f) * Xf.RotZ(90f), 0.017f, 0.004f, 12, 4, lash);
            }
            else
            {
                Prim.Cone(m, Xf.Move(x0 - 0.05f, 0f, 0f) * Xf.RotZ(-90f), 0.017f, 0.01f, 0.06f, 10, head);
            }
        }

        /// <summary>A golf club: P l. Colours: head, shaft, grip.</summary>
        private static void GolfClub(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1f, 0.5f, 1.3f);
            Rgba head = a.C(0, "#B8BCC2"), shaft = a.C(1, "#C9CDD2"), grip = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Rubber;
            Prim.Rod(m, Xf.Identity, new P3(-0.08f, 0f, 0f), new P3(0.18f, 0f, 0f), 0.013f, 10, grip);
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0.18f, 0f, 0f), new P3(l - 0.08f, 0f, 0f) }, new[] { 0.007f, 0.005f }, 8, shaft);
            Prim.RoundBox(m, Xf.Move(l - 0.06f, -0.035f, 0f) * Xf.RotZ(-60f), 0.1f, 0.035f, 0.025f, 0.6f, head, 12);
        }

        /// <summary>An ice hockey stick: P l. Colours: blade, shaft, tape.</summary>
        private static void HockeyStick(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.5f, 0.8f, 1.8f);
            Rgba blade = a.C(0, "#2B2B2B"), shaft = a.C(1, "#C9A26B"), tape = a.C(2, "#F2F0EA");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(l * 0.45f - 0.1f, 0f, 0f), l * 0.9f, 0.03f, 0.022f, shaft);
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, Xf.Move(-0.05f, 0f, 0f), 0.14f, 0.033f, 0.025f, tape);
            m.Surface = ItemSurface.Plain;
            Prim.Extrude(m, Xf.Move(l * 0.9f - 0.12f, 0f, 0f), new[] { 0f, -0.015f, 0.04f, -0.07f, 0.3f, -0.09f, 0.32f, -0.04f, 0.04f, 0.015f }, 0.014f, blade, blade);
        }

        /// <summary>A police baton or nightstick: P l, side (flag: side handle). Colours: body.</summary>
        private static void Baton(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.6f, 0.2f, 0.9f);
            Rgba body = a.C(0, "#1F1F22");
            m.Surface = ItemSurface.Rubber;
            Prim.Rod(m, Xf.Identity, new P3(-0.08f, 0f, 0f), new P3(l - 0.08f, 0f, 0f), 0.016f, 12, body);
            if (a.Flag("side")) Prim.Rod(m, Xf.Identity, new P3(0.08f, 0f, 0f), new P3(0.08f, -0.13f, 0f), 0.014f, 10, body);
        }

        /// <summary>A pool cue: P l. Colours: butt, shaft, tip.</summary>
        private static void Cue(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.45f, 0.6f, 1.6f);
            Rgba butt = a.C(0, "#3B2A1E"), shaft = a.C(1, "#E0C79A"), tip = a.C(2, "#2E86C1");
            m.Surface = ItemSurface.Wood;
            Prim.Lathe(m, Xf.Move(-0.15f, 0f, 0f) * Xf.RotZ(-90f), new[] { 0.016f, 0.014f, 0.0115f, 0.007f, 0.006f }, new[] { 0f, 0.45f, 0.5f, l - 0.02f, l }, 12, shaft,
                new[] { butt, butt, shaft, shaft, tip });
        }

        /// <summary>Knuckle-dusters: P w. Colours: metal.</summary>
        private static void Knuckles(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.1f), 0.05f, 0.15f);
            Rgba metal = a.C(0, "#C9A227");
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 4; i++)
                Prim.Torus(m, Xf.Move(-w * 0.375f + i * w * 0.25f, w * 0.5f, 0f) * Xf.RotX(90f), w * 0.1f, w * 0.03f, 14, 5, metal);
            Prim.RoundBox(m, Xf.Move(0f, w * 0.22f, 0f), w * 0.95f, w * 0.12f, w * 0.08f, 0.6f, metal, 10);
        }

        /// <summary>A stone tool lashed to a stick (axe, hammer or knife head): P l, kind (0 axe, 1 hammer, 2 knife). Colours: stone, stick, lashing.</summary>
        private static void StoneTool(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.42f, 0.12f, 0.8f);
            int kind = (int)Clampf(a.P("kind", 0f), 0f, 2f);
            Rgba stone = a.C(0, "#7D7A72"), stick = a.C(1, "#8E6A44"), lash = a.C(2, "#B59A6A");
            m.Surface = ItemSurface.Stone;
            if (kind == 2)
            {
                Prim.Extrude(m, Xf.Identity, new[] { 0f, 0.01f, l * 0.75f, 0.0f, l, -0.012f, l * 0.6f, -0.032f, 0f, -0.02f }, 0.012f, stone, stone);
                m.Surface = ItemSurface.Fabric;
                Prim.Rod(m, Xf.Identity, new P3(-0.06f, -0.005f, 0f), new P3(l * 0.25f, -0.005f, 0f), 0.017f, 8, lash);
                return;
            }
            Handle(m, -0.05f, l, 0.014f, stick);
            m.Surface = ItemSurface.Stone;
            float x = l * 0.85f;
            if (kind == 0) Prim.Blob(m, Xf.Move(x, -0.035f, 0f), 0.035f, 0.07f, 0.014f, 0.6f, 0.7f, 10, stone);
            else Prim.Blob(m, Xf.Move(x, 0f, 0f), 0.04f, 0.05f, 0.04f, 0.4f, 0.6f, 10, stone);
            m.Surface = ItemSurface.Fabric;
            Prim.Torus(m, Xf.Move(x, 0.01f, 0f) * Xf.RotZ(90f), 0.02f, 0.005f, 12, 4, lash);
            Prim.Torus(m, Xf.Move(x, 0.01f, 0f) * Xf.RotX(90f) * Xf.RotZ(90f), 0.022f, 0.005f, 12, 4, lash);
        }

        /// <summary>A bow: P l (string length), recurve (flag), crude (flag: a plain stave). Colours: limbs, grip, string.</summary>
        private static void Bow(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.2f, 0.4f, 1.8f);
            Rgba limb = a.C(0, "#8E5A34"), grip = a.C(1, "#2B2B2B"), str = a.C(2, "#E8E2D4");
            bool recurve = a.Flag("recurve");
            const int n = 12;
            var path = new P3[n + 1];
            var rad = new float[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n * 2f - 1f;   // −1 .. 1 along the bow
                float y = t * l * 0.5f, x = 0.16f * (1f - t * t);
                if (recurve && MathF.Abs(t) > 0.8f) x -= (MathF.Abs(t) - 0.8f) * 0.25f;
                path[i] = new P3(x, y, 0f);
                rad[i] = 0.009f + 0.007f * (1f - MathF.Abs(t));
            }
            m.Surface = a.Flag("crude") ? ItemSurface.Wood : ItemSurface.Painted;
            Prim.Tube(m, Xf.Identity, path, rad, 8, limb);
            if (!a.Flag("crude"))
            {
                m.Surface = ItemSurface.Leather;
                Prim.Rod(m, Xf.Identity, new P3(0.16f, -0.06f, 0f), new P3(0.16f, 0.06f, 0f), 0.019f, 10, grip);
            }
            m.Surface = ItemSurface.Fabric;
            Prim.Rod(m, Xf.Identity, path[0], path[n], 0.0015f, 4, str);
        }

        /// <summary>A crossbow, abstract: P l. Colours: limbs, stock, string.</summary>
        private static void Crossbow(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.75f, 0.3f, 1f);
            Rgba limb = a.C(0, "#2B2B2B"), stock = a.C(1, "#8E5A34"), str = a.C(2, "#E8E2D4");
            m.Surface = ItemSurface.Wood;
            Prim.Extrude(m, Xf.Identity, new[] { -0.2f, -0.06f, -0.12f, -0.09f, 0.02f, -0.03f, l - 0.2f, 0f, l - 0.2f, 0.03f, -0.2f, 0.03f }, 0.035f, stock, stock);
            m.Surface = ItemSurface.Painted;
            var path = new[] { new P3(l - 0.24f, 0.015f, -0.3f), new P3(l - 0.18f, 0.015f, -0.12f), new P3(l - 0.17f, 0.015f, 0f), new P3(l - 0.18f, 0.015f, 0.12f), new P3(l - 0.24f, 0.015f, 0.3f) };
            Prim.Tube(m, Xf.Identity, path, new[] { 0.008f, 0.012f, 0.015f, 0.012f, 0.008f }, 8, limb);
            m.Surface = ItemSurface.Fabric;
            Prim.Tube(m, Xf.Identity, new[] { path[0], new P3(0.12f, 0.035f, 0f), path[4] }, new[] { 0.0015f }, 4, str);
        }

        /// <summary>An arrow or bolt: P l, fletch (flag, default on). Colours: shaft, head, fletching.</summary>
        private static void Arrow(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.7f, 0.2f, 1f);
            Rgba shaft = a.C(0, "#C9A26B"), head = a.C(1, "#5E6166"), fletch = a.C(2, "#C0392B");
            m.Surface = ItemSurface.Wood;
            Prim.Rod(m, Xf.Identity, new P3(-l * 0.5f, 0f, 0f), new P3(l * 0.45f, 0f, 0f), 0.004f, 6, shaft);
            m.Surface = ItemSurface.Metal;
            Prim.Cone(m, Xf.Move(l * 0.44f, 0f, 0f) * Xf.RotZ(-90f), 0.009f, 0.0005f, l * 0.08f, 8, head);
            if (a.P("fletch", 1f) < 0.5f) return;
            m.Surface = ItemSurface.Fabric;
            for (int k = 0; k < 3; k++)
                Prim.Extrude(m, Xf.RotX(k * 120f), new[] { -l * 0.48f, 0.004f, -l * 0.34f, 0.004f, -l * 0.42f, 0.022f, -l * 0.5f, 0.022f }, 0.001f, fletch, fletch);
        }

        /// <summary>A pistol silhouette: P l (slide length). Colours: body, grip.</summary>
        private static void Pistol(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.19f, 0.12f, 0.3f);
            Rgba body = a.C(0, "#2B2B2E"), grip = a.C(1, "#3A3A3E");
            m.Surface = ItemSurface.Plain;
            // Grip at the origin, leaning back; slide above it pointing +X.
            Prim.Extrude(m, Xf.Identity, new[] { -0.03f, -0.05f, 0.005f, -0.05f, 0.03f, 0.05f, -0.015f, 0.05f }, 0.028f, grip, grip);
            // The frame the slide runs on: without it the slide hovers over the hand.
            Prim.Box(m, Xf.Move(-0.017f + l * 0.38f, 0.052f, 0f), l * 0.76f, 0.014f, 0.022f, grip);
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(-0.02f + l * 0.5f, 0.07f, 0f), l, 0.035f, 0.026f, 0.25f, body, 10);
            Prim.Extrude(m, Xf.Identity, new[] { 0.025f, 0.05f, 0.06f, 0.05f, 0.06f, 0.02f, 0.045f, 0.01f, 0.03f, 0.03f }, 0.008f, body, body);
        }

        /// <summary>A revolver silhouette: P l (barrel length). Colours: body, grip.</summary>
        private static void Revolver(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.15f, 0.05f, 0.3f);
            Rgba body = a.C(0, "#8A8F96"), grip = a.C(1, "#5A3A24");
            m.Surface = ItemSurface.Wood;
            Prim.Extrude(m, Xf.Identity, new[] { -0.04f, -0.05f, -0.005f, -0.05f, 0.015f, 0.046f, -0.02f, 0.052f }, 0.028f, grip, grip);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0.02f, 0.06f, 0f), 0.06f, 0.035f, 0.02f, body);
            Prim.Cylinder(m, Xf.Move(0.025f, 0.06f, 0f) * Xf.RotZ(-90f), 0.02f, 0.045f, 12, body);
            Prim.Rod(m, Xf.Identity, new P3(0.07f, 0.068f, 0f), new P3(0.07f + l, 0.068f, 0f), 0.008f, 10, body);
            Prim.Extrude(m, Xf.Identity, new[] { 0.02f, 0.046f, 0.05f, 0.046f, 0.05f, 0.015f, 0.035f, 0.01f }, 0.006f, body, body);
        }

        /// <summary>
        /// A long gun silhouette (rifle, shotgun, carbine): P l, scope (flag), double (flag: side-by-side barrels),
        /// pump (flag: a fore-end). Colours: metal, stock, fittings.
        /// </summary>
        private static void LongGun(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.05f, 0.5f, 1.4f);
            Rgba metal = a.C(0, "#2E2F33"), stock = a.C(1, "#7A5634"), fit = a.C(2, "#1F1F22");
            m.Surface = a.Flag("synthetic") ? ItemSurface.Plain : ItemSurface.Wood;
            // Grip at the origin; the stock runs back along −X, the barrel forward along +X.
            Prim.Extrude(m, Xf.Identity, new[] { -0.36f, -0.07f, -0.28f, -0.075f, -0.04f, -0.03f, 0.01f, -0.04f, 0.03f, 0.0f, l * 0.45f - 0.1f, 0.0f, l * 0.45f - 0.1f, 0.035f, -0.36f, 0.04f }, 0.04f, stock, stock);
            m.Surface = ItemSurface.Metal;
            // Leave room under the receiver for the palm and three fingers. The trigger sits forward of the grip.
            Prim.Extrude(m, Xf.Identity, new[] { -.026f, -.123f, .009f, -.123f, .028f, -.019f, -.012f, -.015f }, .03f, fit, fit);
            Prim.Box(m, Xf.Move(.044f, -.056f, 0f), .047f, .005f, .012f, metal);
            Prim.Box(m, Xf.Move(.065f, -.026f, 0f), .005f, .06f, .012f, metal);
            Prim.Box(m, Xf.Move(.039f, -.023f, 0f) * Xf.RotZ(-12f), .007f, .046f, .007f, fit);
            Prim.Box(m, Xf.Move(0.04f, 0.045f, 0f), 0.16f, 0.035f, 0.03f, metal);
            float bx = 0.12f, ex = l - 0.36f;
            if (a.Flag("double"))
            {
                Prim.Rod(m, Xf.Identity, new P3(bx, 0.045f, -0.009f), new P3(ex, 0.045f, -0.009f), 0.009f, 10, metal);
                Prim.Rod(m, Xf.Identity, new P3(bx, 0.045f, 0.009f), new P3(ex, 0.045f, 0.009f), 0.009f, 10, metal);
            }
            else
            {
                Prim.Rod(m, Xf.Identity, new P3(bx, 0.05f, 0f), new P3(ex, 0.05f, 0f), 0.008f, 10, metal);
            }
            if (a.Flag("pump"))
            {
                m.Surface = ItemSurface.Plain;
                float slide = Math.Min(.22f, ex * .39f);
                Prim.RoundBox(m, Xf.Move(slide, .014f, 0f), .158f, .041f, .044f, .42f, fit, 10);
                for (int i = -5; i <= 5; i++)
                    Prim.RoundBox(m, Xf.Move(slide + .012f * i, .014f, 0f), .005f, .044f, .047f, .45f, fit.Darker(.2f), 8);
            }
            if (a.Flag("magazine"))
            {
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0.09f, 0.0f, 0f) * Xf.RotZ(8f), 0.035f, 0.09f, 0.022f, fit);
            }
            if (a.Flag("scope"))
            {
                m.Surface = ItemSurface.Metal;
                Prim.Lathe(m, Xf.Move(-0.02f, 0.1f, 0f) * Xf.RotZ(-90f), new[] { 0.018f, 0.014f, 0.013f, 0.013f, 0.02f }, new[] { 0f, 0.05f, 0.06f, 0.2f, 0.26f }, 12, fit);
                // Two rings hold it on the receiver.
                foreach (float x in new[] { 0.055f, 0.11f }) Prim.Box(m, Xf.Move(x, 0.074f, 0f), 0.014f, 0.034f, 0.016f, fit);
            }
        }

        /// <summary>A box magazine: P h. Colours: body.</summary>
        private static void Magazine(ItemMesh m, ShapeArgs a)
        {
            float h = Clampf(a.P("h", 0.12f), 0.05f, 0.3f), curve = Clampf(a.P("curve", 0f), 0f, 1f);
            Rgba body = a.C(0, "#2B2B2E");
            m.Surface = ItemSurface.Metal;
            Prim.Extrude(m, Xf.Identity, new[] { -0.018f, 0f, 0.018f, 0f, 0.018f + curve * 0.04f, h, -0.018f + curve * 0.04f, h }, 0.022f, body, body);
            Prim.Box(m, Xf.Move(0f, 0.005f, 0f), 0.044f, 0.01f, 0.028f, body);
        }

        /// <summary>A single cartridge standing up: P l, r. Colours: case, bullet.</summary>
        private static void Cartridge(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.03f), 0.01f, 0.1f), r = Clampf(a.P("r", 0.005f), 0.002f, 0.012f);
            Rgba casing = a.C(0, "#C9A227"), bullet = a.C(1, "#B87333");
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { r * 1.05f, r * 1.05f, r, r, r * 0.95f, r * 0.6f, r * 0.0001f },
                new[] { 0f, r * 0.4f, r * 0.5f, l * 0.65f, l * 0.66f, l * 0.9f, l }, 12, casing,
                new[] { casing, casing, casing, casing, bullet, bullet, bullet });
        }

        /// <summary>A shotgun shell: P l, r. Colours: hull, base.</summary>
        private static void Shell(ItemMesh m, ShapeArgs a)
        {
            float l = Clampf(a.P("l", 0.065f), 0.03f, 0.1f), r = Clampf(a.P("r", 0.0105f), 0.005f, 0.02f);
            Rgba hull = a.C(0, "#C0392B"), b = a.C(1, "#C9A227");
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(0f, l * 0.22f, 0f), r, l * 0.78f, 14, hull);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Identity, r * 1.06f, l * 0.24f, 14, b);
        }

        /// <summary>A box of ammunition with a few rounds showing: P w. Colours: box, label, rounds.</summary>
        private static void AmmoBox(ItemMesh m, ShapeArgs a)
        {
            float w = Clampf(a.P("w", 0.1f), 0.05f, 0.3f);
            Rgba box = a.C(0, "#3E5A3A"), label = a.C(1, "#E8E2D4"), round = a.C(2, "#C9A227");
            m.Surface = ItemSurface.Matte;
            Prim.Box6(m, Xf.Move(0f, w * 0.25f, 0f), w, w * 0.5f, w * 0.65f, box, box, box, box, label, box);
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 4; i++)
                Prim.Cylinder(m, Xf.Move(-w * 0.3f + i * w * 0.2f, w * 0.5f, w * 0.15f), w * 0.05f, w * 0.12f, 8, round);
        }

        /// <summary>A telescopic sight: P l. Colours: tube, lens.</summary>
        private static void Scope(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.3f, 0.06f, 0.5f);
            Rgba tube = a.C(0, "#1F1F22"), lens = a.C(1, "#4A7FA8");
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Move(-l * 0.5f, 0f, 0f) * Xf.RotZ(-90f), new[] { 0.022f, 0.016f, 0.013f, 0.013f, 0.016f, 0.026f },
                new[] { 0f, l * 0.18f, l * 0.25f, l * 0.68f, l * 0.75f, l }, 14, tube);
            Prim.Box(m, Xf.Move(0f, -0.018f, 0f), l * 0.4f, 0.01f, 0.018f, tube);
            m.Surface = ItemSurface.Glass;
            Prim.Disc(m, Xf.Move(-l * 0.5f, 0f, 0f) * Xf.RotZ(-90f), 0.024f, l * 1.001f, 14, P3.Up, lens);
        }

        /// <summary>A small weapon accessory (sight, strap pad, choke, grip): P size, kind (0 sight, 1 pad, 2 sling). Colours: body, detail.</summary>
        private static void GunPart(ItemMesh m, ShapeArgs a)
        {
            float s = Clampf(a.P("size", 1f), 0.4f, 2f);
            int kind = (int)Clampf(a.P("kind", 0f), 0f, 2f);
            Rgba body = a.C(0, "#2B2B2E"), detail = a.C(1, "#C0392B");
            if (kind == 1)
            {
                m.Surface = ItemSurface.Rubber;
                Prim.RoundBox(m, Xf.Move(0f, 0.03f * s, 0f), 0.04f * s, 0.06f * s, 0.035f * s, 0.6f, body, 12);
                return;
            }
            if (kind == 2)
            {
                m.Surface = ItemSurface.Fabric;
                Prim.Torus(m, Xf.Move(0f, 0.012f, 0f) * Xf.Scale(1f, 1f, 0.6f), 0.09f * s, 0.008f * s, 24, 4, body);
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0.09f * s, 0.012f, 0f), 0.012f * s, 0.01f * s, 0.03f * s, Steel);
                return;
            }
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.008f * s, 0f), 0.06f * s, 0.016f * s, 0.025f * s, body);
            Prim.Cylinder(m, Xf.Move(-0.02f * s, 0.03f * s, 0f) * Xf.RotZ(-90f), 0.016f * s, 0.045f * s, 12, body);
            m.Surface = ItemSurface.Glass;
            Prim.Disc(m, Xf.Move(-0.02f * s, 0.03f * s, 0f) * Xf.RotZ(-90f), 0.014f * s, 0.0455f * s, 12, P3.Up, detail);
        }

        /// <summary>A bottle with a rag in its neck (an improvised fire bottle; loot, not a recipe): P h. Colours: glass, rag, contents.</summary>
        private static void FireBottle(ItemMesh m, ShapeArgs a)
        {
            float h = Clampf(a.P("h", 0.24f), 0.1f, 0.4f);
            Rgba glass = a.C(0, "#4E7A3A"), rag = a.C(1, "#D9CFB8"), fill = a.C(3, "#C9A227");
            m.Surface = ItemSurface.Liquid;
            Prim.Lathe(m, Xf.Identity, new[] { h * 0.14f, h * 0.15f, h * 0.15f }, new[] { h * 0.01f, h * 0.02f, h * 0.45f }, 16, fill);
            m.Surface = ItemSurface.Glass;
            Prim.Lathe(m, Xf.Identity, new[] { h * 0.15f, h * 0.16f, h * 0.16f, h * 0.06f, h * 0.05f, h * 0.05f }, new[] { 0f, h * 0.02f, h * 0.6f, h * 0.75f, h * 0.8f, h * 0.92f }, 16, glass);
            m.Surface = ItemSurface.Fabric;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0f, h * 0.8f, 0f), new P3(0f, h * 0.98f, 0f), new P3(h * 0.08f, h * 1.08f, 0.01f), new P3(h * 0.12f, h * 1.02f, 0.02f) }, new[] { h * 0.045f, h * 0.05f, h * 0.04f, h * 0.025f }, 8, rag);
        }

        /// <summary>A generic hand-thrown device (grenade-like, smoke or noise maker): P r, kind (0 round, 1 canister). Colours: body, lever.</summary>
        private static void Grenade(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.03f), 0.015f, 0.06f);
            Rgba body = a.C(0, "#4E5A3A"), lever = a.C(1, "#8A8F96");
            m.Surface = ItemSurface.Painted;
            if (a.P("kind", 0f) > 0.5f) Prim.Cylinder(m, Xf.Identity, r, r * 3.2f, 16, body);
            else Prim.Blob(m, Xf.Move(0f, r * 1.2f, 0f), r, r * 1.25f, r, 0.6f, 1f, 14, body);
            float top = a.P("kind", 0f) > 0.5f ? r * 3.2f : r * 2.4f;
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, top - r * 0.1f, 0f), r * 0.35f, r * 0.4f, 10, lever);
            Prim.Box(m, Xf.Move(r * 0.45f, top - r * 0.6f, 0f) * Xf.RotZ(-10f), r * 0.16f, r * 1.4f, r * 0.3f, lever);
            Prim.Torus(m, Xf.Move(-r * 0.4f, top + r * 0.15f, 0f) * Xf.RotZ(90f), r * 0.22f, r * 0.04f, 10, 4, lever);
            DeviceTrigger(m, a, a.Flag("remote") ? new P3(r * 0.3f, top, r * 0.5f) : new P3(0f, top * 0.6f, r * 0.95f), r * 0.55f);
        }

        /// <summary>
        /// What sets a device off, drawn on it (flags): a sensor's small dark dome, or a remote's short antenna. Abstract
        /// by design: no working detail.
        /// </summary>
        private static void DeviceTrigger(ItemMesh m, ShapeArgs a, P3 at, float size)
        {
            if (a.Flag("sensor"))
            {
                m.Surface = ItemSurface.Plain;
                Prim.Sphere(m, Xf.Move(at.X, at.Y, at.Z), size * 0.7f, a.C(3, "#1E2226"), 10);
            }
            else if (a.Flag("remote"))
            {
                m.Surface = ItemSurface.Metal;
                Prim.Rod(m, Xf.Identity, at, new P3(at.X - size * 0.4f, at.Y + size * 2.6f, at.Z), size * 0.07f, 6, a.C(3, "#1E2226"));
                Prim.Sphere(m, Xf.Move(at.X - size * 0.4f, at.Y + size * 2.6f, at.Z), size * 0.12f, a.C(3, "#1E2226"), 6);
            }
        }

        /// <summary>
        /// An abstract found device: a capped pipe with a small box and wires (kind 0), a squat fuel tin with a box on its
        /// lid (kind 1, a flame trap) or a box with a round grille and a bell (kind 2, a noise maker); flags sensor and
        /// remote add what sets it off. No working detail by design. P size, kind. Colours: body, box, wire, trigger.
        /// </summary>
        private static void Device(ItemMesh m, ShapeArgs a)
        {
            float s = Clampf(a.P("size", 1f), 0.5f, 2f);
            Rgba body = a.C(0, "#6A6E73"), box = a.C(1, "#2B2B2B"), wire = a.C(2, "#C0392B");
            int kind = (int)(a.P("kind", 0f) + 0.5f);
            if (kind == 1)
            {
                // A squat fuel tin: rounded body, a cap and a carrying handle, a small box strapped to its side.
                m.Surface = ItemSurface.Painted;
                Prim.RoundBox(m, Xf.Move(0f, 0.045f * s, 0f), 0.08f * s, 0.09f * s, 0.05f * s, 0.12f, body, 8);
                m.Surface = ItemSurface.Metal;
                Prim.Cylinder(m, Xf.Move(0.022f * s, 0.09f * s, 0f), 0.009f * s, 0.012f * s, 10, box.Lighter(0.4f));
                Prim.Tube(m, Xf.Identity, new[] { new P3(-0.03f * s, 0.09f * s, 0f), new P3(-0.015f * s, 0.105f * s, 0f), new P3(0.005f * s, 0.09f * s, 0f) }, new[] { 0.003f * s }, 5, box.Lighter(0.3f));
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, Xf.Move(0f, 0.05f * s, 0.03f * s), 0.04f * s, 0.03f * s, 0.012f * s, box);
                m.Surface = ItemSurface.Rubber;
                Prim.Tube(m, Xf.Identity, new[] { new P3(0.015f * s, 0.06f * s, 0.036f * s), new P3(0.03f * s, 0.08f * s, 0.03f * s), new P3(0.022f * s, 0.09f * s, 0.006f * s) }, new[] { 0.0022f * s }, 5, wire);
                DeviceTrigger(m, a, new P3(-0.02f * s, 0.067f * s, 0.036f * s), 0.012f * s);
                return;
            }
            if (kind == 2)
            {
                // A noise maker: a box with a round grille on its face and a small bell on top.
                m.Surface = ItemSurface.Plain;
                Prim.RoundBox(m, Xf.Move(0f, 0.035f * s, 0f), 0.08f * s, 0.07f * s, 0.045f * s, 0.15f, body, 8);
                m.Surface = ItemSurface.Plain;
                Prim.Disc(m, Xf.Move(0f, 0.035f * s, 0.0226f * s) * Xf.RotX(90f), 0.024f * s, 0f, 20, P3.Up, box);
                for (int i = -2; i <= 2; i++)
                    Prim.Box(m, Xf.Move(i * 0.008f * s, 0.035f * s, 0.0232f * s), 0.0025f * s, 0.036f * s, 0.001f * s, box.Lighter(0.25f));
                m.Surface = ItemSurface.Metal;
                Prim.Cylinder(m, Xf.Move(0.018f * s, 0.07f * s, 0f), 0.003f * s, 0.006f * s, 6, box.Lighter(0.5f));
                Prim.Sphere(m, Xf.Move(0.018f * s, 0.082f * s, 0f), 0.011f * s, a.C(4, "#C8A13A"), 10);
                DeviceTrigger(m, a, new P3(-0.025f * s, 0.072f * s, 0f), 0.012f * s);
                return;
            }
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, 0.025f * s, 0f) * Xf.RotZ(90f) * Xf.Move(0f, -0.07f * s, 0f), 0.025f * s, 0.14f * s, 14, body);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, 0.058f * s, 0f), 0.05f * s, 0.018f * s, 0.035f * s, box);
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0.02f * s, 0.06f * s, 0f), new P3(0.05f * s, 0.07f * s, 0.01f * s), new P3(0.065f * s, 0.045f * s, 0f) }, new[] { 0.0025f * s }, 5, wire);
            DeviceTrigger(m, a, new P3(-0.012f * s, 0.067f * s, 0f), 0.012f * s);
        }

        /// <summary>A round or riot shield standing on its rim: P r, square (flag). Colours: face, rim, grip.</summary>
        private static void Shield(ItemMesh m, ShapeArgs a)
        {
            float r = Clampf(a.P("r", 0.3f), 0.15f, 0.6f);
            Rgba face = a.C(0, "#8E6A44"), rim = a.C(1, "#5E6166");
            if (a.Flag("square"))
            {
                m.Surface = ItemSurface.Plain;
                Prim.RoundBox(m, Xf.Move(0f, r * 1.1f, 0f), r * 1.2f, r * 2.2f, 0.02f, 0.15f, face, 12);
                return;
            }
            m.Surface = ItemSurface.Wood;
            Prim.Cylinder(m, Xf.Move(0f, r, 0f) * Xf.RotX(90f) * Xf.Move(0f, -0.01f, 0f), r, 0.02f, 24, face);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(0f, r, 0f) * Xf.RotX(90f), r, 0.012f, 28, 6, rim);
            Prim.Sphere(m, Xf.Move(0f, r, 0.012f), r * 0.15f, rim, 12);
        }
    }
}
