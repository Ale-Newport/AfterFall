using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Remains and fluff: a brain, a tail, a tuft of fur or a pad of lint, a large bone bead and a fossil skull. Colour 0
    /// is the main material, 1 the secondary. Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterRemains()
        {
            const string g = "remains";
            Add(g, "brain", ItemPose.Flat, MatGrounded(Brain));
            Add(g, "tail", ItemPose.Flat, MatGrounded(Tail));
            Add(g, "tuft", ItemPose.Flat, MatGrounded(Tuft));
            Add(g, "bead", ItemPose.Flat, MatGrounded(Bead));
            Add(g, "human_skull", ItemPose.Flat, MatGrounded(HumanSkull));
        }

        /// <summary>
        /// A brain lying on its base: two hemispheres ridged with folds, the cerebellum tucked behind and the stem.
        /// P size (1 = 0.11 m long, an animal's; small 0.5). Colours: tissue.
        /// </summary>
        private static void Brain(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "size", 1f, 0.3f, 1.5f);
            Rgba c = a.C(0, "#D9A6A0"), fold = c.Darker(0.14f);
            const float L = 0.055f, H = 0.032f, W = 0.024f;
            Xf at = MatDiag * Xf.Scale(s);
            m.Surface = ItemSurface.Matte;
            foreach (float side in new[] { -1f, 1f })
            {
                Xf hemi = at * Xf.Move(0f, H, side * (W + 0.0008f));
                Prim.Ellipsoid(m, hemi, L, H, W, c, 18);
                // The folds: wavy ridges over the top and the outer side, front to back.
                for (int k = 0; k < 6; k++)
                {
                    var path = new P3[13];
                    for (int i = 0; i < path.Length; i++)
                    {
                        float u = -0.88f + 1.76f * i / (path.Length - 1);
                        float v = (8f + k * 21f + 9f * MathF.Sin(u * 9f + k * 1.7f)) * MathF.PI / 180f;
                        float rho = MathF.Sqrt(MathF.Max(0f, 1f - u * u)) * 1.015f;
                        path[i] = new P3(L * u, H * rho * MathF.Cos(v), side * W * rho * MathF.Sin(v));
                    }
                    Prim.Tube(m, hemi, path, new[] { 0.0032f }, 6, fold);
                }
            }
            Prim.Ellipsoid(m, at * Xf.Move(-L * 0.78f, H * 0.42f, 0f), 0.02f, 0.015f, 0.034f, c.Darker(0.06f), 14);
            for (int k = -2; k <= 2; k++)
                Prim.Torus(m, at * Xf.Move(-L * 0.78f, H * 0.42f + k * 0.005f, 0f) * Xf.Scale(0.6f, 1f, 1f), 0.034f * MathF.Sqrt(1f - k * k / 9f), 0.0012f, 20, 3, fold, 360f);
            Prim.Cylinder(m, at * Xf.Move(-L * 0.55f, 0.004f, 0f) * Xf.RotZ(70f), 0.008f, 0.03f, 10, c.Darker(0.1f));
        }

        /// <summary>
        /// A tail: kind 0 a round cotton tail, a pompom of fur; 1 a long costume tail lying in a curve, tapering to a
        /// lighter tip, a loop at the base to hang it from a belt. Colours: fur, tip, loop.
        /// </summary>
        private static void Tail(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)(a.P("kind", 0f) + 0.5f);
            Rgba fur = a.C(0, kind == 0 ? "#EDE8DE" : "#7A5634"), tip = a.C(1, kind == 0 ? "#D9D2C4" : "#E8E2D4"), loop = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Knit;
            if (kind == 0)
            {
                const float R = 0.03f;
                Prim.Sphere(m, Xf.Move(0f, R, 0f), R, fur, 16);
                // Tufts all round: small balls on the surface.
                for (int i = 0; i < 40; i++)
                {
                    float y = 1f - 2f * (i + 0.5f) / 40f, r = MathF.Sqrt(1f - y * y), th = i * 2.399963f;
                    var p = new P3(MathF.Cos(th) * r, y, MathF.Sin(th) * r);
                    Prim.Sphere(m, Xf.Move(p.X * R * 0.95f, R + p.Y * R * 0.95f, p.Z * R * 0.95f), R * 0.32f, i % 3 == 0 ? tip : fur, 8);
                }
                return;
            }
            // A long tail: a tapering tube along a lazy S, then fur tufts along it.
            const int n = 16;
            var path = new P3[n];
            var rad = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f);
                path[i] = new P3(-0.22f + 0.46f * u, 0f, 0.05f * MathF.Sin(u * 5f));
                rad[i] = 0.028f * (1f - 0.55f * u) + 0.006f;
                path[i] = new P3(path[i].X, rad[i], path[i].Z);
            }
            Prim.Tube(m, MatDiag, path, rad, 12, fur, true, i => i >= n - 4 ? tip : fur);
            for (int i = 1; i < n - 1; i++)
                for (int j = 0; j < 4; j++)
                {
                    float ang = j * MathF.PI * 0.5f + i * 0.7f;
                    P3 p = path[i] + new P3(0f, MathF.Sin(ang) * rad[i] * 0.85f, MathF.Cos(ang) * rad[i] * 0.85f);
                    Prim.Ellipsoid(m, MatDiag * Xf.Move(p.X, MathF.Max(rad[i] * 0.3f, p.Y), p.Z) * Xf.RotZ(-20f), rad[i] * 0.7f, rad[i] * 0.35f, rad[i] * 0.35f, i >= n - 4 ? tip : fur.Lighter(0.06f), 8);
                }
            m.Surface = ItemSurface.Fabric;
            Prim.Torus(m, MatDiag * Xf.Move(path[0].X - 0.02f, rad[0], path[0].Z) * Xf.RotX(90f), 0.02f, 0.004f, 16, 5, loop);
        }

        /// <summary>A tuft: kind 0 a tuft of fur, fine wisps fanned from a pinch; 1 a felted pad of grey lint. Colours: fibre, shade.</summary>
        private static void Tuft(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)(a.P("kind", 0f) + 0.5f);
            Rgba c = a.C(0, kind == 0 ? "#8A6A4A" : "#A8A6A0"), shade = a.C(1, kind == 0 ? "#C9B49A" : "#8C8A86");
            m.Surface = ItemSurface.Knit;
            if (kind == 1)
            {
                Prim.Blob(m, Xf.Move(0f, 0.004f, 0f), 0.045f, 0.004f, 0.03f, 0.6f, 0.7f, 16, c);
                for (int i = 0; i < 14; i++)
                {
                    float u = (i * 0.618f) % 1f, v = (i * 0.381f) % 1f;
                    Prim.Ellipsoid(m, Xf.Move((u - 0.5f) * 0.07f, 0.006f, (v - 0.5f) * 0.045f) * Xf.RotY(i * 53f), 0.01f, 0.002f, 0.005f, i % 2 == 0 ? shade : c.Lighter(0.12f), 8);
                }
                return;
            }
            // Wisps fanned out from the pinched base, each a thin taper lying on the ground.
            for (int i = 0; i < 11; i++)
            {
                float ang = (-40f + 8f * i) * MathF.PI / 180f, len = 0.04f + 0.012f * MathF.Sin(i * 1.9f);
                P3 tipAt = new P3(MathF.Cos(ang) * len, 0.003f + 0.002f * (i % 3), MathF.Sin(ang) * len);
                Prim.Tube(m, MatDiag, new[] { new P3(0f, 0.004f, 0f), tipAt * 0.5f + new P3(0f, 0.003f, 0f), tipAt }, new[] { 0.0035f, 0.0025f, 0.0006f }, 5, i % 3 == 0 ? shade : c);
            }
            Prim.Ellipsoid(m, MatDiag * Xf.Move(0f, 0.005f, 0f), 0.008f, 0.005f, 0.007f, c.Darker(0.1f), 10);
        }

        /// <summary>A large bead turned from bone: a short barrel with a hole through, two incised rings. Colours: bone, rings.</summary>
        private static void Bead(ItemMesh m, ShapeArgs a)
        {
            Rgba bone = a.C(0, "#E3D8BE"), ring = a.C(1, "#8E7A5A");
            const float R = 0.011f, L = 0.022f, hole = 0.0035f;
            m.Surface = ItemSurface.Stone;
            Xf at = MatDiag * Xf.Move(-L * 0.5f, R, 0f) * Xf.RotZ(-90f);
            new Profile().At(hole, 0f, bone).At(R * 0.82f, 0f, bone).At(R, L * 0.2f, bone).At(R, L * 0.8f, bone).At(R * 0.82f, L, bone).At(hole, L, bone)
                .Lathe(m, at, 20, false, false);
            Prim.Cylinder(m, at, hole, L, 10, ring.Darker(0.3f));
            foreach (float y in new[] { L * 0.33f, L * 0.67f }) Prim.Torus(m, at * Xf.Move(0f, y, 0f), R * 1.0f, 0.0007f, 20, 3, ring);
        }

        /// <summary>
        /// A fossil skull, as a museum keeps it: the domed cranium, deep brows and eye sockets, the nasal opening, cheekbones,
        /// teeth and the lower jaw, face towards +Z. P partial (1: the jaw gone and the crown broken). Colours: bone, stain.
        /// </summary>
        private static void HumanSkull(ItemMesh m, ShapeArgs a)
        {
            bool partial = a.Flag("partial");
            Rgba bone = a.C(0, "#C9B48E"), stain = a.C(1, "#7A6448"), dark = new Rgba(0.1f, 0.08f, 0.06f);
            // Tipped back a little on the back of its head, so the face looks up and out.
            Xf at = Xf.RotY(28f) * Xf.RotX(-28f);
            float jaw = partial ? 0f : 0.032f;
            m.Surface = ItemSurface.Stone;
            // Cranium, long and low with a heavy brow; the face below its front.
            Prim.Ellipsoid(m, at * Xf.Move(0f, jaw + 0.075f, -0.015f), 0.066f, 0.062f, 0.092f, bone, 20, u => u.Y > 0.5f && u.X > 0.2f ? bone.Darker(0.1f) : bone);
            Prim.Ellipsoid(m, at * Xf.Move(0f, jaw + 0.07f, 0.06f), 0.06f, 0.014f, 0.022f, bone.Darker(0.04f), 14);
            Prim.Ellipsoid(m, at * Xf.Move(0f, jaw + 0.035f, 0.055f), 0.048f, 0.034f, 0.035f, bone, 16);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Ellipsoid(m, at * Xf.Move(s * 0.046f, jaw + 0.03f, 0.045f), 0.02f, 0.012f, 0.026f, bone.Darker(0.05f), 10);
                m.Surface = ItemSurface.Plain;
                Prim.Ellipsoid(m, at * Xf.Move(s * 0.025f, jaw + 0.048f, 0.083f), 0.018f, 0.015f, 0.008f, dark, 12);
                m.Surface = ItemSurface.Stone;
            }
            m.Surface = ItemSurface.Plain;
            Prim.Ellipsoid(m, at * Xf.Move(0f, jaw + 0.025f, 0.088f), 0.009f, 0.013f, 0.006f, dark, 10);
            m.Surface = ItemSurface.Stone;
            // The upper teeth along the jaw's curve.
            for (int i = 0; i < 8; i++)
            {
                float ang = (-60f + 120f * i / 7f) * MathF.PI / 180f;
                Prim.Box(m, at * Xf.Move(MathF.Sin(ang) * 0.028f, jaw + 0.006f, 0.05f + MathF.Cos(ang) * 0.03f) * Xf.RotY(ang * 180f / MathF.PI), 0.006f, 0.01f, 0.005f, bone.Lighter(0.12f));
            }
            if (!partial)
            {
                // The lower jaw: a U under the face, its two branches rising behind the cheeks.
                var path = new P3[11];
                for (int i = 0; i < path.Length; i++)
                {
                    float ang = (-95f + 190f * i / (path.Length - 1)) * MathF.PI / 180f;
                    path[i] = new P3(MathF.Sin(ang) * 0.04f, 0.012f, 0.035f + MathF.Cos(ang) * 0.034f);
                }
                Prim.Tube(m, at, path, new[] { 0.011f }, 10, bone.Darker(0.06f));
                foreach (float s in new[] { -1f, 1f })
                    Prim.Rod(m, at, new P3(s * 0.04f, 0.012f, 0.03f), new P3(s * 0.045f, jaw + 0.03f, 0.005f), 0.009f, 8, bone.Darker(0.06f));
                return;
            }
            // Broken: a dark ragged hole in the crown and the stain of the ground it lay in.
            m.Surface = ItemSurface.Plain;
            Prim.Ellipsoid(m, at * Xf.Move(0.035f, 0.12f, -0.04f) * Xf.RotZ(30f), 0.03f, 0.008f, 0.04f, dark, 12);
            m.Surface = ItemSurface.Stone;
            Prim.Ellipsoid(m, at * Xf.Move(-0.04f, 0.06f, -0.06f), 0.03f, 0.03f, 0.04f, stain, 12);
        }
    }
}
