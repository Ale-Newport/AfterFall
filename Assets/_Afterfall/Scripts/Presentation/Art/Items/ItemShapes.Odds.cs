using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// The workshop's odds and ends: a grill brush, a belt buckle, a cork, a doorknob, a loose drawer, a fistful of
    /// clutter, a blower fan, the junk a cast brings in and a folding barricade folded flat. Colour 0 is the main material, 1 the secondary, 2 the detail.
    /// Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterOdds()
        {
            const string g = "odds";
            Add(g, "grill_brush", ItemPose.Handled, GrillBrush);
            Add(g, "buckle", ItemPose.Flat, MatGrounded(Buckle));
            Add(g, "cork", ItemPose.Upright, MatGrounded(Cork));
            Add(g, "doorknob", ItemPose.Upright, MatGrounded(Doorknob));
            Add(g, "drawer", ItemPose.Flat, MatGrounded(Drawer));
            Add(g, "odds_and_ends", ItemPose.Flat, MatGrounded(OddsAndEnds));
            Add(g, "blower_fan", ItemPose.Upright, MatGrounded(BlowerFan));
            Add(g, "fishing_trash", ItemPose.Upright, MatGrounded(FishingTrash));
            Add(g, "folding_barricade", ItemPose.Flat, MatGrounded(FoldingBarricade));
        }

        /// <summary>
        /// A folding barricade folded flat: two frames of boards hinged along one long edge, the upper one's top board
        /// painted in hazard stripes. P l (1.2 m). Colours: wood, stripe paint, iron.
        /// </summary>
        private static void FoldingBarricade(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 1.2f, 0.6f, 2.2f);
            Rgba wood = a.C(0, "#A7835B"), paint = a.C(1, "#C9A227"), iron = a.C(2, "#5A5F66");
            const float w = 0.46f, t = 0.022f;
            for (int f = 0; f < 2; f++)
            {
                float y = t * 0.5f + f * t * 2.1f;
                Rgba tone = f == 0 ? wood.Darker(0.12f) : wood;
                m.Surface = ItemSurface.Wood;
                Prim.Box(m, Xf.Move(0f, y, -w * 0.5f + 0.06f), l, t, 0.12f, tone);
                Prim.Box(m, Xf.Move(0f, y, w * 0.5f - 0.05f), l, t, 0.1f, tone.Darker(0.05f));
                foreach (float x in new[] { -l * 0.44f, l * 0.44f })
                    Prim.Box(m, Xf.Move(x, y + t * 0.05f, 0f), 0.07f, t * 1.05f, w - 0.03f, tone.Darker(0.1f));
            }
            // Hazard stripes along the upper frame's top board.
            m.Surface = ItemSurface.Painted;
            const int stripes = 8;
            float top = t * 2.1f + t;
            for (int i = 0; i < stripes; i++)
            {
                float x = -l * 0.5f + l * (i + 0.5f) / stripes;
                Prim.Box(m, Xf.Move(x, top + 0.0008f, -w * 0.5f + 0.06f), l / stripes * 0.98f, 0.0016f, 0.115f, i % 2 == 0 ? paint : new Rgba(0.12f, 0.12f, 0.12f, 1f));
            }
            // Iron hinges joining the frames along the back edge, and the rubber feet folded in.
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -l * 0.44f, l * 0.44f })
            {
                Prim.Box(m, Xf.Move(x, t * 1.55f, w * 0.5f + 0.004f), 0.08f, t * 3.1f, 0.006f, iron);
                Prim.Cylinder(m, Xf.Move(x, t * 1.55f, w * 0.5f + 0.01f) * Xf.RotZ(90f), 0.006f, 0.08f, 8, iron.Darker(0.2f));
            }
        }

        /// <summary>
        /// A grill brush: a long wooden handle, a steel neck and a block of wire bristles facing −Y, with a flat scraper
        /// blade at the tip. P l (0.42 m). Colours: wood, wire.
        /// </summary>
        private static void GrillBrush(ItemMesh m, ShapeArgs a)
        {
            float l = L(a, 0.42f, 0.2f, 0.7f);
            Rgba wood = a.C(0, "#9C7048"), wire = a.C(1, "#B8BCC2");
            m.Surface = ItemSurface.Wood;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.07f, 0f, 0f), new P3(0.02f, 0f, 0f), new P3(l * 0.5f, 0f, 0f), new P3(l * 0.58f, 0f, 0f) },
                new[] { 0.011f, 0.013f, 0.012f, 0.009f }, 10, wood);
            // A hanging hole near the butt.
            Prim.Disc(m, Xf.Move(-0.05f, 0f, 0f) * Xf.RotX(90f), 0.004f, 0.0125f, 10, P3.Up, wood.Darker(0.6f));
            Prim.Disc(m, Xf.Move(-0.05f, 0f, 0f) * Xf.RotX(-90f), 0.004f, 0.0125f, 10, P3.Up, wood.Darker(0.6f));
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(l * 0.56f, 0f, 0f), new P3(l * 0.7f, -0.012f, 0f), 0.0045f, 8, wire.Darker(0.2f));
            // The head: a wooden back with rows of bristle tufts below it.
            float hx = l * 0.84f, hl = l * 0.3f, hw = 0.045f;
            m.Surface = ItemSurface.Wood;
            Prim.RoundBox(m, Xf.Move(hx, -0.016f, 0f), hl, 0.016f, hw, 0.004f, wood.Darker(0.1f));
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 9; i++)
                for (int k = -2; k <= 2; k++)
                {
                    float x = hx - hl * 0.42f + hl * 0.84f * i / 8f;
                    Prim.Box(m, Xf.Move(x, -0.034f, k * hw * 0.19f), 0.006f, 0.022f, 0.006f, k % 2 == 0 ? wire : wire.Darker(0.25f));
                }
            // The scraper blade at the tip.
            Prim.Box(m, Xf.Move(hx + hl * 0.5f + 0.004f, -0.02f, 0f) * Xf.RotZ(-20f), 0.003f, 0.035f, hw * 0.9f, wire.Lighter(0.15f));
        }

        /// <summary>A belt buckle: a rounded rectangular frame, the centre bar and the tongue across it. Colours: metal, shadow.</summary>
        private static void Buckle(ItemMesh m, ShapeArgs a)
        {
            Rgba metal = a.C(0, "#B8BCC2"), shade = a.C(1, "#6E7378");
            const float w = 0.052f, d = 0.042f, t = 0.0045f, bar = 0.006f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, t * 0.5f, d * 0.5f - bar * 0.5f), w, t, bar, metal);
            Prim.Box(m, Xf.Move(0f, t * 0.5f, -d * 0.5f + bar * 0.5f), w, t, bar, metal);
            Prim.Box(m, Xf.Move(w * 0.5f - bar * 0.5f, t * 0.5f, 0f), bar, t, d, metal.Lighter(0.1f));
            Prim.Box(m, Xf.Move(-w * 0.5f + bar * 0.5f, t * 0.5f, 0f), bar, t, d, metal);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - bar * 0.5f), 0f, sz * (d * 0.5f - bar * 0.5f)), bar * 0.5f, t, 10, metal);
            // The centre bar the tongue hinges on, and the tongue resting across the frame.
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.12f, t * 0.5f, -d * 0.5f), new P3(-w * 0.12f, t * 0.5f, d * 0.5f), t * 0.55f, 8, shade);
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.12f, t * 0.9f, 0f), new P3(w * 0.5f + 0.002f, t * 0.8f, 0f), t * 0.45f, 8, metal.Lighter(0.2f));
        }

        /// <summary>A wine cork: a slightly tapered cylinder, darker on the stained end. Colours: cork, stain.</summary>
        private static void Cork(ItemMesh m, ShapeArgs a)
        {
            Rgba cork = a.C(0, "#C49A6C"), stain = a.C(1, "#7A3A3A");
            m.Surface = ItemSurface.Matte;
            Prim.Lathe(m, Xf.Identity, new[] { 0.0105f, 0.011f, 0.0118f, 0.0118f }, new[] { 0f, 0.003f, 0.04f, 0.044f }, 16, cork,
                new[] { stain, cork, cork, cork.Lighter(0.1f) });
            // Pores on the side.
            for (int i = 0; i < 10; i++)
            {
                float ang = i * 2.4f + a.Rand(400 + i);
                float y = 0.006f + 0.032f * a.Rand(420 + i);
                Prim.Sphere(m, Xf.Move(MathF.Cos(ang) * 0.0112f, y, MathF.Sin(ang) * 0.0112f), 0.0012f, cork.Darker(0.45f), 6);
            }
        }

        /// <summary>A doorknob on its round rose, standing on the rose. Colours: brass, worn highlight.</summary>
        private static void Doorknob(ItemMesh m, ShapeArgs a)
        {
            Rgba brass = a.C(0, "#C9A227"), worn = a.C(1, "#8A6E2A");
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, Xf.Identity, new[] { 0.031f, 0.032f, 0.028f, 0.012f, 0.0095f, 0.0095f }, new[] { 0f, 0.003f, 0.007f, 0.01f, 0.014f, 0.03f }, 24, brass);
            Prim.Lathe(m, Xf.Identity, new[] { 0.0095f, 0.02f, 0.027f, 0.026f, 0.018f, 0f }, new[] { 0.03f, 0.034f, 0.045f, 0.056f, 0.066f, 0.07f }, 24, brass,
                new[] { brass, brass, brass.Lighter(0.15f), brass, worn, worn });
            // Two screw heads in the rose.
            foreach (float s in new[] { -1f, 1f })
                Prim.Cylinder(m, Xf.Move(s * 0.022f, 0.0055f, 0f), 0.0028f, 0.0012f, 8, worn);
        }

        /// <summary>
        /// A drawer pulled from a chest: an open box with a taller front panel and a knob. P l (0.42), w (0.36), h (0.13).
        /// Colours: front, sides and bottom, knob.
        /// </summary>
        private static void Drawer(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.42f, 0.2f, 0.9f), w = MatSize(a, "w", 0.36f, 0.15f, 0.7f), h = MatSize(a, "h", 0.13f, 0.06f, 0.3f);
            Rgba front = a.C(0, "#9C7048"), side = a.C(1, "#C9A26B"), knob = a.C(2, "#8A8F96");
            const float t = 0.012f;
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, 0.003f, 0f), l - t * 2f, 0.006f, w - t * 2f, side.Darker(0.15f));
            Prim.Box(m, Xf.Move(0f, h * 0.5f, -w * 0.5f + t * 0.5f), l - t * 2f, h, t, side);
            foreach (float s in new[] { -1f, 1f })
                Prim.Box(m, Xf.Move(s * (l * 0.5f - t * 1.5f), h * 0.5f, 0f), t, h, w - t, side.Lighter(0.05f));
            // The front overlaps the sides and stands a little taller.
            Prim.Box(m, Xf.Move(0f, h * 0.55f, w * 0.5f), l, h * 1.1f, t * 1.4f, front);
            Prim.Box(m, Xf.Move(0f, h * 0.55f, w * 0.5f + t * 0.75f), l * 0.86f, h * 0.8f, 0.002f, front.Darker(0.12f));
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0f, h * 0.55f, w * 0.5f + t), new P3(0f, h * 0.55f, w * 0.5f + t + 0.016f), 0.004f, 8, knob);
            Prim.Sphere(m, Xf.Move(0f, h * 0.55f, w * 0.5f + t + 0.02f), 0.009f, knob, 10);
        }

        /// <summary>
        /// A fistful of clutter: two paper clips, a rubber band, a button, a bottle cap and a bit of string. Colours: cap,
        /// button, string.
        /// </summary>
        private static void OddsAndEnds(ItemMesh m, ShapeArgs a)
        {
            Rgba cap = a.C(0, "#B03A2E"), button = a.C(1, "#E8E6E0"), str = a.C(2, "#C9A227");
            Rgba steel = new Rgba(0.72f, 0.74f, 0.76f), band = new Rgba(0.75f, 0.45f, 0.3f);
            m.Surface = ItemSurface.Metal;
            foreach (var (x, z, turn) in new[] { (-0.022f, 0.012f, 20f), (0.004f, -0.02f, -55f) })
            {
                Xf at = Xf.Move(x, 0.0007f, z) * Xf.RotY(turn);
                Prim.Tube(m, at, new[] { new P3(-0.008f, 0f, 0.003f), new P3(0.012f, 0f, 0.003f), new P3(0.014f, 0f, 0f), new P3(0.012f, 0f, -0.003f),
                    new P3(-0.012f, 0f, -0.003f), new P3(-0.014f, 0f, 0f), new P3(-0.012f, 0f, 0.0016f), new P3(0.008f, 0f, 0.0016f) },
                    new[] { 0.0006f }, 6, steel);
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Torus(m, Xf.Move(0.02f, 0.0012f, 0.016f) * Xf.Scale(1f, 1f, 0.7f), 0.011f, 0.0012f, 18, 6, band);
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(0.026f, 0f, -0.012f), 0.008f, 0.0028f, 16, button);
            foreach (float s in new[] { -1f, 1f })
                Prim.Disc(m, Xf.Move(0.026f + s * 0.0022f, 0f, -0.012f), 0.0011f, 0.0029f, 8, P3.Up, button.Darker(0.5f));
            m.Surface = ItemSurface.Painted;
            Prim.Lathe(m, Xf.Move(-0.006f, 0f, 0.022f), new[] { 0.0135f, 0.0135f, 0.0125f, 0f }, new[] { 0f, 0.005f, 0.0062f, 0.0062f }, 21, cap,
                new[] { cap.Darker(0.2f), cap, cap.Lighter(0.1f), cap.Lighter(0.1f) });
            m.Surface = ItemSurface.Fabric;
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.036f, 0.001f, -0.01f), new P3(-0.024f, 0.001f, -0.024f), new P3(-0.01f, 0.001f, -0.012f),
                new P3(0.006f, 0.001f, -0.03f), new P3(0.02f, 0.001f, -0.036f) }, new[] { 0.001f }, 6, str);
        }

        /// <summary>
        /// A squirrel-cage blower: a round scroll housing lying on its side with a square outlet, the cage of fins seen
        /// through the inlet ring, and the motor on the back. Colours: housing, fins and inlet, motor.
        /// </summary>
        private static void BlowerFan(ItemMesh m, ShapeArgs a)
        {
            Rgba housing = a.C(0, "#5E6166"), fins = a.C(1, "#2B2B2B"), motor = a.C(2, "#8A8F96");
            const float r = 0.1f, d = 0.11f;
            Xf axis = Xf.Move(0f, r, 0f) * Xf.RotX(90f);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, axis * Xf.Move(0f, -d * 0.5f, 0f), r, d, 28, housing, housing.Darker(0.1f));
            // The scroll's outlet: a square duct leaving the top tangentially, with a flange.
            Prim.Box(m, Xf.Move(r * 0.45f, r * 1.62f, 0f), r * 0.9f, r * 0.75f, d * 0.92f, housing.Lighter(0.06f));
            Prim.Box(m, Xf.Move(r * 0.95f, r * 1.62f, 0f), 0.006f, r * 0.9f, d * 1.08f, housing.Darker(0.15f));
            // The inlet ring and the fins behind it, on the +Z face.
            Prim.Torus(m, Xf.Move(0f, r, d * 0.5f) * Xf.RotX(90f), r * 0.58f, 0.006f, 24, 8, housing.Lighter(0.12f));
            Prim.Disc(m, Xf.Move(0f, r, d * 0.5f) * Xf.RotX(90f), r * 0.56f, 0.001f, 24, P3.Up, fins.Darker(0.4f));
            for (int i = 0; i < 20; i++)
            {
                float ang = i * 18f;
                Xf fin = Xf.Move(0f, r, d * 0.5f - 0.004f) * Xf.RotZ(ang) * Xf.Move(r * 0.42f, 0f, 0f) * Xf.RotZ(25f);
                Prim.Box(m, fin, r * 0.24f, 0.003f, 0.01f, fins.Lighter(0.25f));
            }
            Prim.Cylinder(m, Xf.Move(0f, r, d * 0.5f - 0.004f) * Xf.RotX(90f), r * 0.12f, 0.006f, 14, motor);
            // The motor on the back face.
            Prim.Cylinder(m, Xf.Move(0f, r, -d * 0.5f) * Xf.RotX(-90f), r * 0.42f, 0.07f, 20, motor, motor.Darker(0.2f));
            Prim.Cylinder(m, Xf.Move(0f, r, -d * 0.5f - 0.07f) * Xf.RotX(-90f), r * 0.1f, 0.012f, 12, motor.Lighter(0.2f));
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f;
                Prim.Box(m, Xf.Move(0f, r, -d * 0.5f - 0.035f) * Xf.RotZ(ang) * Xf.Move(r * 0.42f, 0f, 0f), 0.004f, 0.006f, 0.05f, motor.Darker(0.35f));
            }
        }

        /// <summary>
        /// Junk from the water: a dented, rusted tin lying on its side, wound round with old fishing line and a strand of
        /// weed. Colours: rust, line, weed.
        /// </summary>
        private static void FishingTrash(ItemMesh m, ShapeArgs a)
        {
            Rgba rust = a.C(0, "#7A5634"), line = a.C(1, "#9A9A9A"), weed = a.C(2, "#3E7B3A");
            const float r = 0.036f, h = 0.105f;
            Xf can = Xf.Move(0f, r, 0f) * Xf.RotZ(84f) * Xf.Move(0f, -h * 0.5f, 0f);
            m.Surface = ItemSurface.Rust;
            Prim.Lathe(m, can, new[] { r * 0.97f, r, r * 0.88f, r * 0.98f, r, r * 0.97f }, new[] { 0f, 0.004f, h * 0.4f, h * 0.62f, h - 0.004f, h }, 18, rust,
                new[] { rust.Darker(0.2f), rust, rust.Darker(0.1f), rust.Lighter(0.1f), rust, rust.Darker(0.2f) }, true, false);
            // The open end, dark inside.
            Prim.Disc(m, can * Xf.Move(0f, h - 0.002f, 0f), r * 0.93f, 0f, 18, P3.Up, rust.Darker(0.65f));
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < 5; i++)
            {
                float y = h * (0.2f + 0.14f * i) + 0.004f * a.Rand(500 + i);
                Prim.Torus(m, can * Xf.Move(0f, y, 0f) * Xf.RotX(8f * (a.Rand(510 + i) - 0.5f)) * Xf.RotZ(12f * (a.Rand(520 + i) - 0.5f)),
                    r * 1.02f, 0.0007f, 20, 4, line);
            }
            Prim.Tube(m, Xf.Identity, new[] { new P3(-0.02f, r * 2f, 0.01f), new P3(0.01f, r * 2.1f, 0.03f), new P3(0.05f, r * 1.4f, 0.045f),
                new P3(0.08f, 0.004f, 0.05f), new P3(0.11f, 0.001f, 0.03f) }, new[] { 0.0007f }, 4, line);
            m.Surface = ItemSurface.Matte;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0.03f, r * 2f, -0.01f), new P3(0.0f, r * 2.05f, -0.03f), new P3(-0.04f, r * 1.6f, -0.045f),
                new P3(-0.075f, 0.003f, -0.04f) }, new[] { 0.003f, 0.0035f, 0.0025f, 0.0012f }, 6, weed);
        }
    }
}
