using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    // Musical instruments and their small parts: a banjo, a violin, brass (a trumpet or a saxophone), a guitar pick, a
    // drum stick and a tuning fork. Colour 0 is the main material, 1 the secondary, 2 a detail.
    public static partial class ItemShapes
    {
        private static void RegisterInstruments()
        {
            const string g = "misc";
            Add(g, "banjo", ItemPose.Flat, MatGrounded(InstBanjo));
            Add(g, "violin", ItemPose.Flat, MatGrounded(InstViolin));
            Add(g, "brass_instrument", ItemPose.Flat, MatGrounded(InstBrass));
            Add(g, "guitar_pick", ItemPose.Flat, MatGrounded(InstPick));
            Add(g, "drum_stick", ItemPose.Flat, MatGrounded(InstDrumStick));
            Add(g, "tuning_fork", ItemPose.Flat, MatGrounded(InstTuningFork));
            Add(g, "bullhorn", ItemPose.Flat, MatGrounded(InstBullhorn));
        }

        /// <summary>A banjo lying on its back: P l (0.95 m). Colours: rim and neck wood, the drum head, the metal hardware.</summary>
        private static void InstBanjo(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.95f, 0.4f, 1.4f) / 0.95f;
            Rgba wood = a.C(0, "#7A4A28"), head = a.C(1, "#EDE6D6"), metal = a.C(2, "#C8CDD2");
            Xf at = MatDiag * Xf.Scale(s) * Xf.Move(-0.05f, 0f, 0f);
            float R = 0.165f, h = 0.07f, px = -0.2f;
            // The pot: a wooden rim under a metal hoop, brackets round it and a stretched head on top.
            m.Surface = ItemSurface.Wood;
            Prim.Cylinder(m, at * Xf.Move(px, 0f, 0f), R, h, 40, wood, wood.Darker(0.25f));
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, at * Xf.Move(px, h, 0f), R - 0.004f, 0.006f, 40, 6, metal);
            for (int k = 0; k < 20; k++)
            {
                float ang = k * MathF.PI * 2f / 20f;
                Prim.Cylinder(m, at * Xf.Move(px + MathF.Cos(ang) * (R + 0.004f), h * 0.25f, MathF.Sin(ang) * (R + 0.004f)), 0.003f, h * 0.7f, 6, metal);
            }
            m.Surface = ItemSurface.Matte;
            Prim.Disc(m, at * Xf.Move(px, 0f, 0f), R - 0.008f, h + 0.003f, 40, P3.Up, head);
            // Bridge and tailpiece on the head.
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, at * Xf.Move(px - 0.04f, h + 0.009f, 0f), 0.006f, 0.012f, 0.06f, wood.Lighter(0.35f));
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(px - 0.13f, h + 0.006f, 0f), 0.05f, 0.006f, 0.035f, metal);
            // Neck, fingerboard, frets, headstock and pegs; the short fifth string's peg halfway up the neck.
            m.Surface = ItemSurface.Wood;
            float n0 = px + R - 0.01f, n1 = 0.56f, nY = h - 0.006f;
            Prim.Box(m, at * Xf.Move((n0 + n1) * 0.5f, nY, 0f), n1 - n0, 0.024f, 0.046f, wood);
            Prim.Box(m, at * Xf.Move((n0 + n1) * 0.5f + 0.01f, nY + 0.014f, 0f), n1 - n0 - 0.02f, 0.004f, 0.044f, wood.Darker(0.45f));
            for (int k = 0; k < 17; k++)
            {
                float fx = n1 - 0.01f - 0.5f * (1f - MathF.Pow(0.944f, k * 1.2f)) / (1f - MathF.Pow(0.944f, 20f));
                Prim.Box(m, at * Xf.Move(fx, nY + 0.0165f, 0f), 0.0015f, 0.0012f, 0.044f, metal);
            }
            Prim.Box(m, at * Xf.Move(n1 + 0.075f, nY - 0.004f, 0f) * Xf.RotZ(-6f), 0.16f, 0.016f, 0.075f, wood);
            m.Surface = ItemSurface.Metal;
            for (int k = 0; k < 2; k++)
                foreach (float sz in new[] { -1f, 1f })
                    Prim.Cylinder(m, at * Xf.Move(n1 + 0.05f + k * 0.06f, nY - 0.006f, sz * 0.037f) * Xf.RotX(sz * -90f), 0.006f, 0.022f, 8, metal);
            Prim.Cylinder(m, at * Xf.Move(0.27f, nY + 0.004f, 0.023f) * Xf.RotX(-90f), 0.005f, 0.018f, 8, metal);
            for (int k = 0; k < 5; k++)
            {
                float z = (k - 2f) * 0.0075f;
                float start = k == 0 ? 0.27f : n1;
                Prim.Rod(m, at, new P3(px - 0.11f, h + 0.011f, z * 1.4f), new P3(start, nY + 0.019f, z), 0.0007f, 3, metal, false);
            }
        }

        /// <summary>A violin lying on its back: P l (0.6 m). Colours: varnished body, ebony fingerboard and fittings, the strings.</summary>
        private static void InstViolin(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.6f, 0.25f, 1.2f) / 0.6f;
            Rgba body = a.C(0, "#8A3E1A"), ebony = a.C(1, "#1E1612"), str = a.C(2, "#D8D4CC");
            Xf at = MatDiag * Xf.Scale(s) * Xf.Move(-0.05f, 0f, 0f);
            float c1 = -0.1f, r1 = 0.102f, c2 = 0.07f, r2 = 0.083f, th = 0.04f;
            const int N = 34;
            var up = new List<float>();
            var down = new List<float>();
            float x0 = c1 - r1, x1 = c2 + r2;
            for (int i = 0; i <= N; i++)
            {
                float x = x0 + (x1 - x0) * i / N;
                float h1 = r1 * r1 - (x - c1) * (x - c1), h2 = r2 * r2 - (x - c2) * (x - c2);
                float hw = MathF.Sqrt(Math.Max(0f, Math.Max(h1, h2)));
                // The C-bouts: a deep, narrow waist between the two bouts.
                float waist = 1f - 0.3f * MathF.Exp(-(x + 0.012f) * (x + 0.012f) / 0.0012f);
                hw = Math.Max(i == 0 || i == N ? 0f : 0.01f, hw * waist);
                up.Add(x);
                up.Add(hw);
                down.Insert(0, -hw);
                down.Insert(0, x);
            }
            var outline = new List<float>(up);
            for (int i = 2; i < down.Count - 2; i += 2)
            {
                outline.Add(down[i]);
                outline.Add(down[i + 1]);
            }
            m.Surface = ItemSurface.Wood;
            Prim.Extrude(m, at * Xf.Move(0f, th * 0.5f, 0f) * Xf.RotX(90f), outline.ToArray(), th, body, body.Darker(0.25f));
            // The arched top, a little lighter where the varnish has worn.
            Prim.Blob(m, at * Xf.Move(-0.015f, th, 0f), 0.15f, 0.012f, 0.07f, 0.6f, 0.5f, 18, body.Lighter(0.12f));
            // F-holes either side of the bridge.
            foreach (float sz in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                {
                    float x = -0.045f + k * 0.022f, z = sz * (0.042f + (k == 1 ? 0.004f : 0f));
                    Prim.Box(m, at * Xf.Move(x, th + 0.012f, z), 0.02f, 0.002f, 0.003f, ebony);
                }
            // Neck, fingerboard over the body, pegbox and scroll.
            float n1 = 0.29f;
            Prim.Box(m, at * Xf.Move((c2 + r2 + n1) * 0.5f, th - 0.006f, 0f), n1 - (c2 + r2), 0.022f, 0.026f, body.Darker(0.1f));
            Prim.Box(m, at * Xf.Move((n1 - 0.03f) * 0.5f + 0.005f, th + 0.016f, 0f), n1 + 0.03f, 0.006f, 0.03f, ebony);
            Prim.Box(m, at * Xf.Move(n1 + 0.035f, th - 0.004f, 0f), 0.07f, 0.03f, 0.024f, body.Darker(0.1f));
            Prim.Torus(m, at * Xf.Move(n1 + 0.08f, th + 0.004f, 0f) * Xf.RotX(90f), 0.012f, 0.007f, 14, 8, body.Darker(0.1f));
            foreach (float sz in new[] { -1f, 1f })
                for (int k = 0; k < 2; k++)
                    Prim.Cylinder(m, at * Xf.Move(n1 + 0.02f + k * 0.025f, th + 0.002f, sz * 0.012f) * Xf.RotX(sz * -90f), 0.004f, 0.025f, 8, ebony);
            // Bridge, tailpiece and chinrest; four strings from the tailpiece to the nut.
            Prim.Box(m, at * Xf.Move(-0.02f, th + 0.024f, 0f), 0.004f, 0.022f, 0.042f, body.Lighter(0.45f));
            Prim.Box(m, at * Xf.Move(-0.15f, th + 0.016f, 0f), 0.08f, 0.006f, 0.032f, ebony);
            Prim.Blob(m, at * Xf.Move(-0.18f, th + 0.008f, 0.045f), 0.035f, 0.01f, 0.03f, 0.5f, 0.5f, 12, ebony);
            m.Surface = ItemSurface.Metal;
            for (int k = 0; k < 4; k++)
            {
                float z = (k - 1.5f) * 0.0065f;
                Prim.Rod(m, at, new P3(-0.11f, th + 0.02f, z * 1.3f), new P3(n1, th + 0.021f, z), 0.0006f, 3, str, false);
            }
        }

        /// <summary>
        /// Brass lying on its side: P kind 0 = a trumpet (l 0.5 m), 1 = a saxophone (l 0.7 m). Colours: brass, the
        /// mouthpiece, pearl key buttons.
        /// </summary>
        private static void InstBrass(ItemMesh m, ShapeArgs a)
        {
            bool sax = a.P("kind", 0f) >= 0.5f;
            Rgba brass = a.C(0, "#C9A227"), piece = a.C(1, sax ? "#1E1A18" : "#D8D4CC"), pearl = a.C(2, "#F2ECDD");
            if (sax)
            {
                Saxophone(m, MatSize(a, "l", 0.7f, 0.3f, 1.2f) / 0.7f, brass, piece, pearl);
                return;
            }
            float s = MatSize(a, "l", 0.5f, 0.2f, 0.9f) / 0.5f;
            Xf at = MatDiag * Xf.Scale(s) * Xf.Move(-0.1f, 0f, 0f);
            const float r = 0.0055f;
            m.Surface = ItemSurface.Metal;
            // The bell: a flaring horn on the middle line, its mouth dark inside.
            var bell = new Profile();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                bell.At(r + 0.057f * t * t * t * t, 0.34f * t, brass);
            }
            bell.Lathe(m, at * Xf.Move(0.12f, 0.08f, 0f) * Xf.RotZ(-90f), 24, false, false);
            Prim.Disc(m, at * Xf.Move(0.455f, 0.08f, 0f) * Xf.RotZ(-90f), 0.06f, 0f, 24, P3.Up, brass.Darker(0.55f));
            Prim.Torus(m, at * Xf.Move(0.46f, 0.08f, 0f) * Xf.RotZ(-90f), 0.062f, 0.0025f, 24, 5, brass.Lighter(0.2f));
            // Bell pipe back to a bend behind the valves; the leadpipe on top from the mouthpiece; the tuning slide below.
            Prim.Rod(m, at, new P3(-0.12f, 0.08f, 0f), new P3(0.12f, 0.08f, 0f), r, 10, brass, false);
            Prim.Tube(m, at, Arc(new P3(-0.12f, 0.06f, 0f), 0.02f, 90f, 270f, 8), new[] { r }, 10, brass, false);
            Prim.Rod(m, at, new P3(-0.12f, 0.04f, 0f), new P3(0.02f, 0.04f, 0f), r, 10, brass, false);
            Prim.Rod(m, at, new P3(-0.16f, 0.12f, 0f), new P3(0.16f, 0.12f, 0f), r * 0.85f, 10, brass, false);
            Prim.Tube(m, at, Arc(new P3(0.16f, 0.1f, 0f), 0.02f, 90f, -90f, 8), new[] { r }, 10, brass, false);
            Prim.Rod(m, at, new P3(0.16f, 0.08f, 0.012f), new P3(0.08f, 0.08f, 0.012f), r, 10, brass, false);
            // Mouthpiece.
            new Profile().At(0.0001f, 0f, piece).At(0.0045f, 0f, piece).At(0.0035f, 0.05f, piece).At(0.011f, 0.075f, piece).At(0.012f, 0.085f, piece)
                .At(0.0001f, 0.085f, piece).Lathe(m, at * Xf.Move(-0.16f, 0.12f, 0f) * Xf.RotZ(90f), 14, false, false);
            // Three valves across the pipes, with pearl finger buttons on top.
            for (int k = 0; k < 3; k++)
            {
                float x = 0.0f + k * 0.03f;
                Prim.Cylinder(m, at * Xf.Move(x, 0.025f, 0f), 0.0085f, 0.115f, 14, brass, brass.Lighter(0.15f));
                Prim.Cylinder(m, at * Xf.Move(x, 0.14f, 0f), 0.0025f, 0.02f, 6, brass);
                Prim.Cylinder(m, at * Xf.Move(x, 0.16f, 0f), 0.008f, 0.004f, 14, pearl);
            }
        }

        /// <summary>A saxophone lying on its side: the curved body widening to an upturned bell, the crook and mouthpiece, keys.</summary>
        private static void Saxophone(ItemMesh m, float s, Rgba brass, Rgba piece, Rgba pearl)
        {
            // Built standing in the XY plane, then laid down along X.
            Xf at = MatDiag * Xf.Scale(s) * Xf.Move(-0.3f, 0f, 0f) * Xf.RotZ(-90f);
            var path = new List<P3>();
            var radius = new List<float>();
            P3[] spine = { new P3(0f, 0.56f, 0f), new P3(0f, 0.4f, 0f), new P3(0f, 0.2f, 0f), new P3(0.004f, 0.1f, 0f), new P3(0.025f, 0.035f, 0f),
                new P3(0.07f, 0.005f, 0f), new P3(0.115f, 0.03f, 0f), new P3(0.135f, 0.09f, 0f), new P3(0.145f, 0.17f, 0f) };
            for (int i = 0; i < spine.Length; i++)
            {
                path.Add(spine[i]);
                radius.Add(0.013f + 0.027f * i / (spine.Length - 1f));
            }
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, at, path.ToArray(), radius.ToArray(), 16, brass, false);
            var bell = new Profile();
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                bell.At(0.04f + 0.035f * t * t * t, 0.09f * t, brass);
            }
            bell.Lathe(m, at * Xf.Move(0.145f, 0.17f, 0f) * Xf.RotZ(-8f), 22, false, false);
            Prim.Disc(m, at * Xf.Move(0.145f, 0.17f, 0f) * Xf.RotZ(-8f), 0.072f, 0.085f, 22, P3.Up, brass.Darker(0.55f));
            // The crook bending over to the mouthpiece.
            Prim.Tube(m, at, new[] { new P3(0f, 0.55f, 0f), new P3(-0.004f, 0.6f, 0f), new P3(-0.03f, 0.64f, 0f), new P3(-0.075f, 0.655f, 0f) },
                new[] { 0.012f, 0.01f, 0.008f, 0.007f }, 12, brass, false);
            m.Surface = ItemSurface.Plain;
            Prim.Rod(m, at, new P3(-0.075f, 0.655f, 0f), new P3(-0.13f, 0.66f, 0f), 0.008f, 12, piece);
            // Pearl key buttons down the front, and a few key cups along the side.
            for (int k = 0; k < 6; k++)
            {
                float y = 0.48f - k * 0.055f;
                float rr = 0.013f + 0.027f * (1f - y / 0.56f) * 0.4f;
                Prim.Disc(m, at * Xf.Move(rr + 0.004f, y, 0f) * Xf.RotZ(-90f), 0.0065f, 0f, 12, P3.Up, pearl);
                m.Surface = ItemSurface.Metal;
                Prim.Cylinder(m, at * Xf.Move(0f, y - 0.02f, rr) * Xf.RotX(90f), 0.009f, 0.006f, 12, brass.Lighter(0.15f));
                m.Surface = ItemSurface.Plain;
            }
        }

        /// <summary>Points on a circle in the XY plane around <paramref name="c"/> from <paramref name="a0"/> to <paramref name="a1"/> degrees.</summary>
        private static P3[] Arc(P3 c, float r, float a0, float a1, int n)
        {
            var pts = new P3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float ang = (a0 + (a1 - a0) * i / n) * MathF.PI / 180f;
                pts[i] = new P3(c.X + r * MathF.Cos(ang), c.Y + r * MathF.Sin(ang), c.Z);
            }
            return pts;
        }

        /// <summary>A guitar pick: P l (0.03 m). Colours: the plastic, the grip patch.</summary>
        private static void InstPick(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.03f, 0.015f, 0.08f);
            Rgba plastic = a.C(0, "#B03A2E"), ring = a.C(1, "#9A3328");
            const int N = 36;
            var xy = new List<float>();
            // A rounded triangle with its point towards -Y, traced clockwise.
            for (int i = 0; i < N; i++)
            {
                float t = -i * MathF.PI * 2f / N + MathF.PI * 0.5f;
                float rr = 0.5f * l * (0.9f + 0.1f * MathF.Cos(3f * (t + MathF.PI * 0.5f)));
                float y = MathF.Sin(t) * rr;
                if (y < 0f) y *= 1.25f;
                xy.Add(MathF.Cos(t) * rr);
                xy.Add(y);
            }
            Xf at = Xf.RotY(-20f);
            m.Surface = ItemSurface.Plain;
            Prim.Extrude(m, at * Xf.Move(0f, 0.0005f, 0f) * Xf.RotX(90f), xy.ToArray(), 0.001f, plastic, plastic.Darker(0.2f));
            // A grip patch, slightly raised, where the thumb holds it.
            Prim.Blob(m, at * Xf.Move(0f, 0.001f, l * 0.08f), l * 0.12f, 0.0003f, l * 0.12f, 0.5f, 0.5f, 12, ring);
        }

        /// <summary>A wooden drum stick lying down: P l (0.41 m). Colours: wood, the tip.</summary>
        private static void InstDrumStick(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.41f, 0.2f, 0.7f), r = l * 0.0185f;
            Rgba wood = a.C(0, "#D9B98A"), tip = a.C(1, "#E3C89A");
            Xf at = MatDiag * Xf.Move(-l * 0.5f, r, 0f) * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Wood;
            new Profile().At(0.0001f, 0f, wood).At(r * 0.95f, 0f, wood).At(r, l * 0.02f, wood).At(r, l * 0.62f, wood).At(r * 0.5f, l * 0.9f, wood)
                .At(r * 0.42f, l * 0.92f, wood).Crease(tip).At(r * 0.62f, l * 0.955f, tip).At(r * 0.5f, l * 0.985f, tip).At(0.0001f, l, tip)
                .Lathe(m, at, 14, false, false);
        }

        /// <summary>A bullhorn lying on its side: P l (0.38 m). Colours: the horn and body, the grip, the mouth's grille.</summary>
        private static void InstBullhorn(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.38f, 0.2f, 0.7f) / 0.38f;
            Rgba shell = a.C(0, "#E8E6E0"), grip = a.C(1, "#2A2A2E"), grille = a.C(2, "#3A3A3E");
            // Lying on its side, the grip toward the viewer.
            Xf at = MatDiag * Xf.Scale(s) * Xf.Move(-0.12f, 0.11f, 0f) * Xf.RotX(-90f);
            m.Surface = ItemSurface.Plain;
            // The flared horn, open at the front with a dark mouth, on the round driver housing.
            var horn = new Profile();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                horn.At(0.045f + 0.06f * t * t, 0.24f * t, shell);
            }
            horn.Lathe(m, at * Xf.Move(0.02f, 0f, 0f) * Xf.RotZ(-90f), 28, false, false);
            var mouth = new Profile();
            for (int i = 10; i >= 4; i--) mouth.At(0.043f + 0.06f * i * i / 100f, 0.024f * i, shell.Darker(0.15f));
            mouth.Lathe(m, at * Xf.Move(0.02f, 0f, 0f) * Xf.RotZ(-90f), 28, false, false);
            Prim.Torus(m, at * Xf.Move(0.26f, 0f, 0f) * Xf.RotZ(-90f), 0.104f, 0.006f, 28, 6, shell.Darker(0.1f));
            Prim.Disc(m, at * Xf.Move(0.14f, 0f, 0f) * Xf.RotZ(-90f), 0.059f, 0f, 28, P3.Up, grille);
            new Profile().At(0.0001f, 0f, shell).At(0.05f, 0f, shell).At(0.055f, 0.02f, shell).At(0.055f, 0.1f, shell).At(0.045f, 0.12f, shell)
                .Lathe(m, at * Xf.Move(-0.1f, 0f, 0f) * Xf.RotZ(-90f), 24, true, false);
            // Pistol grip and trigger under the body, a strap ring on top.
            Prim.Box(m, at * Xf.Move(-0.04f, -0.085f, 0f) * Xf.RotZ(12f), 0.032f, 0.09f, 0.03f, grip);
            Prim.Box(m, at * Xf.Move(-0.012f, -0.06f, 0f), 0.012f, 0.022f, 0.012f, grip.Lighter(0.3f));
            Prim.Torus(m, at * Xf.Move(-0.05f, 0.06f, 0f) * Xf.RotX(90f), 0.012f, 0.003f, 12, 4, grip);
        }

        /// <summary>A tuning fork lying down: P l (0.12 m). Colours: steel, the ball on the stem.</summary>
        private static void InstTuningFork(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.12f, 0.06f, 0.3f);
            Rgba steel = a.C(0, "#C8CDD2"), ball = a.C(1, "#AEB4BA");
            Xf at = MatDiag * Xf.Move(-l * 0.5f, 0.003f, 0f);
            float stem = l * 0.3f, gap = l * 0.05f, pr = l * 0.018f;
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, at, new P3(0f, 0f, 0f), new P3(stem, 0f, 0f), pr, 10, steel);
            Prim.Sphere(m, at * Xf.Move(0f, 0f, 0f), pr * 1.8f, ball, 10);
            // The U at the base of the prongs, then the two prongs.
            float bx = stem + gap;
            var u = new List<P3>();
            for (int i = 0; i <= 8; i++)
            {
                float ang = (90f + 180f * i / 8f) * MathF.PI / 180f;
                u.Add(new P3(bx + MathF.Cos(ang) * gap, 0f, MathF.Sin(ang) * gap));
            }
            Prim.Tube(m, at, u.ToArray(), new[] { pr }, 8, steel, false);
            foreach (float sz in new[] { -1f, 1f })
                Prim.Box(m, at * Xf.Move((bx + l) * 0.5f, 0f, sz * gap), l - bx, pr * 1.8f, pr * 1.6f, steel);
        }
    }
}
