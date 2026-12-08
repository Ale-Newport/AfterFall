using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Workshop machines, screens, fans and telephones set down or hung at a settlement (<c>FurnitureRules.Machine</c>,
    /// <c>Screen</c>, <c>Ventilation</c>, decor and fixtures): a blower forge, a key cutting machine, a bench grinder, a
    /// concrete mixer, an extractor hood, an air conditioner, a desktop computer, a pay phone, a bank of security monitors, a
    /// security console, a studio camera and a rotary telephone. Real sizes in metres (P w, d, h), standing on y = 0,
    /// centred, the front towards +Z; a piece hung on a wall has its back at z = -d / 2.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterMachines()
        {
            const string g = "furniture";
            Add(g, "blower_forge", ItemPose.Upright, BlowerForge);
            Add(g, "key_cutter", ItemPose.Upright, KeyCutter);
            Add(g, "bench_grinder", ItemPose.Upright, BenchGrinder);
            Add(g, "concrete_mixer", ItemPose.Upright, ConcreteMixer);
            Add(g, "extractor_hood", ItemPose.Upright, ExtractorHood);
            Add(g, "air_conditioner", ItemPose.Upright, AirConditioner);
            Add(g, "desktop_computer", ItemPose.Upright, DesktopComputer);
            Add(g, "pay_phone", ItemPose.Upright, PayPhone);
            Add(g, "security_monitors", ItemPose.Upright, SecurityMonitors);
            Add(g, "security_console", ItemPose.Upright, SecurityConsole);
            Add(g, "studio_camera", ItemPose.Upright, StudioCamera);
            Add(g, "rotary_phone", ItemPose.Upright, RotaryPhone);
        }

        /// <summary>
        /// A blower forge: a steel pan on four angle-iron legs with a clay-lined firepot of coals at its heart, the tuyere
        /// pipe from under the pot to an electric blower at the side, and a shelf low between the legs.
        /// </summary>
        private static void BlowerForge(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.7f), h = a.P("h", 0.95f);
            Rgba steel = a.C(0, "#3A3A3E"), clay = a.C(1, "#8A3A1E"), blower = a.C(2, "#2A5A8A");
            m.Surface = ItemSurface.Metal;
            float pan = 0.14f;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.03f), (h - pan) * 0.5f, sz * (d * 0.5f - 0.03f)), 0.045f, h - pan, 0.045f, steel.Darker(0.1f));
            Prim.Box(m, Xf.Move(0f, 0.26f, 0f), w - 0.06f, 0.02f, d - 0.06f, steel.Darker(0.15f));
            // The pan: a floor and four walls, open at the top.
            Prim.Box(m, Xf.Move(0f, h - pan + 0.01f, 0f), w, 0.02f, d, steel);
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.01f), h - pan * 0.5f, 0f), 0.02f, pan, d, steel.Lighter(0.04f));
                Prim.Box(m, Xf.Move(0f, h - pan * 0.5f, s * (d * 0.5f - 0.01f)), w - 0.04f, pan, 0.02f, steel.Lighter(0.04f));
            }
            // The firepot: a clay bowl in the middle of the pan, black coals heaped in it.
            m.Surface = ItemSurface.Stone;
            Prim.Lathe(m, Xf.Move(0f, h - pan + 0.02f, 0f), new[] { 0.06f, 0.16f, 0.2f, 0.19f }, new[] { 0f, 0.05f, 0.1f, 0.11f }, 20, clay, null, true, false);
            Prim.Cylinder(m, Xf.Move(0f, h - pan + 0.02f, 0f), Math.Min(w, d) * 0.42f, 0.02f, 20, clay.Darker(0.2f));
            for (int i = 0; i < 9; i++)
            {
                float ang = i * 2.4f, r = 0.03f + 0.012f * i;
                Prim.Box(m, Xf.Move((float)Math.Cos(ang) * r, h - pan + 0.1f + 0.008f * (i % 3), (float)Math.Sin(ang) * r) * Xf.RotY(i * 37f), 0.045f, 0.03f, 0.04f,
                    new Rgba(0.04f, 0.035f, 0.035f));
            }
            // The tuyere down from under the pot and across to the blower, its motor beyond it.
            m.Surface = ItemSurface.Metal;
            float py = h - pan - 0.2f;
            Prim.Rod(m, Xf.Identity, new P3(0f, h - pan + 0.01f, 0f), new P3(0f, py, 0f), 0.035f, 12, steel.Darker(0.05f));
            Prim.Rod(m, Xf.Identity, new P3(0f, py, 0f), new P3(w * 0.22f, py, 0f), 0.035f, 12, steel.Darker(0.05f));
            Prim.Cylinder(m, Xf.Move(w * 0.22f, py, 0f) * Xf.RotZ(-90f), 0.1f, 0.08f, 20, blower);
            Prim.Cylinder(m, Xf.Move(w * 0.22f + 0.08f, py, 0f) * Xf.RotZ(-90f), 0.055f, 0.1f, 16, blower.Darker(0.25f));
            Prim.Box(m, Xf.Move(w * 0.22f + 0.04f, py + 0.12f, 0f), 0.06f, 0.05f, 0.05f, new Rgba(0.08f, 0.08f, 0.09f));
        }

        /// <summary>
        /// A key cutting machine: a blue cast base, a grey housing at the back with the cutting wheel at one end and the
        /// tracer at the other, two vices on a sliding carriage in front, and the carriage lever.
        /// </summary>
        private static void KeyCutter(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.45f), d = a.P("d", 0.35f), h = a.P("h", 0.35f);
            Rgba body = a.C(0, "#B8BCC0"), basec = a.C(1, "#2A4A8A");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, 0.04f, 0f), w, 0.08f, d, 0.2f, basec);
            Prim.RoundBox(m, Xf.Move(0f, 0.08f + (h - 0.08f) * 0.5f, -d * 0.25f), w * 0.85f, h - 0.08f, d * 0.4f, 0.25f, body);
            // The cutting wheel on its spindle and the tracer opposite it, both reaching forward over the vices.
            float sy = h * 0.62f;
            Prim.Cylinder(m, Xf.Move(-w * 0.2f, sy, -d * 0.05f) * Xf.RotX(90f), 0.012f, 0.07f, 10, body.Darker(0.3f));
            Prim.Cylinder(m, Xf.Move(-w * 0.2f - 0.015f, sy, d * 0.04f) * Xf.RotZ(-90f), 0.05f, 0.012f, 24, new Rgba(0.6f, 0.6f, 0.62f));
            Prim.Rod(m, Xf.Identity, new P3(w * 0.2f, sy, -d * 0.05f), new P3(w * 0.2f, sy - 0.03f, d * 0.06f), 0.008f, 8, body.Darker(0.35f));
            // The carriage with two vices, a key in one and a blank in the other.
            Prim.Box(m, Xf.Move(0f, 0.1f, d * 0.18f), w * 0.7f, 0.04f, d * 0.3f, body.Darker(0.1f));
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(s * w * 0.2f, 0.15f, d * 0.18f), 0.07f, 0.06f, 0.07f, body.Lighter(0.05f));
                Prim.Box(m, Xf.Move(s * w * 0.2f, 0.185f, d * 0.18f), 0.008f, 0.03f, 0.05f, Hx("#C8A030"));
            }
            Prim.Rod(m, Xf.Identity, new P3(w * 0.33f, 0.12f, d * 0.2f), new P3(w * 0.44f, 0.2f, d * 0.42f), 0.009f, 8, body.Darker(0.2f));
            Prim.Sphere(m, Xf.Move(w * 0.44f, 0.2f, d * 0.42f), 0.022f, new Rgba(0.05f, 0.05f, 0.06f), 12);
        }

        /// <summary>
        /// A bench grinder on a pedestal: a weighted foot, a steel column and a top plate, the motor across it with a wheel at
        /// each end under its guard and a tool rest before each wheel.
        /// </summary>
        private static void BenchGrinder(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.5f), d = a.P("d", 0.4f), h = a.P("h", 1.05f);
            Rgba paint = a.C(0, "#4A6A8A"), steel = a.C(1, "#8A9098");
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.015f, 0f), w * 0.8f, 0.03f, d * 0.85f, steel.Darker(0.3f));
            float top = h - 0.24f;
            Prim.Cylinder(m, Xf.Move(0f, 0.03f, 0f), 0.045f, top - 0.03f, 16, steel.Darker(0.15f));
            Prim.Box(m, Xf.Move(0f, top, 0f), 0.24f, 0.02f, 0.18f, steel.Darker(0.2f));
            // The motor across the top, a wheel either end under its guard.
            float my = top + 0.11f;
            Prim.Cylinder(m, Xf.Move(-0.11f, my, 0f) * Xf.RotZ(-90f), 0.08f, 0.22f, 20, paint);
            Prim.Box(m, Xf.Move(0f, top + 0.04f, 0f), 0.14f, 0.06f, 0.12f, paint.Darker(0.1f));
            foreach (float s in Sides)
            {
                float wx = s * 0.17f;
                Prim.Rod(m, Xf.Identity, new P3(s * 0.11f, my, 0f), new P3(wx, my, 0f), 0.012f, 8, steel);
                Prim.Cylinder(m, Xf.Move(wx - 0.0125f, my, 0f) * Xf.RotZ(-90f), 0.095f, 0.025f, 24, s < 0f ? Hx("#6A6A68") : Hx("#C8C0A8"));
                // The guard: a rounded hood over the back and the top of the wheel.
                Prim.Torus(m, Xf.Move(wx, my, 0f) * Xf.RotZ(90f) * Xf.RotY(-40f), 0.105f, 0.022f, 18, 8, paint, 220f);
                Prim.Box(m, Xf.Move(wx, my - 0.06f, 0.115f), 0.06f, 0.008f, 0.05f, steel.Darker(0.1f));
            }
        }

        /// <summary>
        /// An electric concrete mixer: a drum tipped up towards its open mouth on a yoke over the motor housing, a frame with
        /// wheels at the back and feet at the front, and the hand wheel that tips the drum.
        /// </summary>
        private static void ConcreteMixer(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.8f), d = a.P("d", 1.3f), h = a.P("h", 1.3f);
            Rgba drum = a.C(0, "#D8A020"), frame = a.C(1, "#3A3A3E");
            m.Surface = ItemSurface.Metal;
            // The frame: two rails, wheels at the back and feet at the front.
            float rail = w * 0.5f - 0.08f;
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(s * rail, 0.2f, 0f), 0.05f, 0.05f, d - 0.3f, frame);
                Prim.Cylinder(m, Xf.Move(s * (w * 0.5f - 0.04f) - 0.025f, 0.15f, -d * 0.5f + 0.16f) * Xf.RotZ(-90f), 0.15f, 0.05f, 20, new Rgba(0.06f, 0.06f, 0.06f));
                Prim.Box(m, Xf.Move(s * rail, 0.1f, d * 0.5f - 0.18f), 0.05f, 0.2f, 0.05f, frame);
                Prim.Box(m, Xf.Move(s * rail, 0.01f, d * 0.5f - 0.18f), 0.1f, 0.02f, 0.1f, frame.Darker(0.2f));
            }
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.5f + 0.04f, 0.15f, -d * 0.5f + 0.16f), new P3(w * 0.5f - 0.04f, 0.15f, -d * 0.5f + 0.16f), 0.02f, 10, frame.Darker(0.2f));
            // The motor housing on the frame and the yoke rising either side of the drum.
            Prim.RoundBox(m, Xf.Move(0f, 0.34f, -0.12f), 0.3f, 0.24f, 0.36f, 0.2f, frame.Lighter(0.05f));
            foreach (float s in Sides)
                Prim.Box(m, Xf.Move(s * 0.33f, 0.48f, -0.1f), 0.04f, 0.5f, 0.08f, frame);
            // The drum, a barrel tipped up 40 degrees towards its open mouth, a ring of blades showing inside.
            Xf at = Xf.Move(0f, 0.55f, -0.2f) * Xf.RotX(40f);
            Prim.Lathe(m, at, new[] { 0f, 0.26f, 0.32f, 0.32f, 0.24f, 0.17f }, new[] { 0f, 0.04f, 0.18f, 0.36f, 0.56f, 0.66f }, 28, drum, null, true, false);
            Prim.Cylinder(m, at * Xf.Move(0f, 0.6f, 0f), 0.19f, 0.005f, 24, drum.Darker(0.55f));
            Prim.Torus(m, at * Xf.Move(0f, 0.33f, 0f), 0.325f, 0.018f, 28, 6, drum.Darker(0.15f));
            Prim.Torus(m, at * Xf.Move(0f, 0.66f, 0f), 0.17f, 0.014f, 24, 6, drum.Lighter(0.1f));
            // The hand wheel on the yoke's side.
            Prim.Torus(m, Xf.Move(w * 0.5f - 0.035f, 0.7f, -0.1f) * Xf.RotZ(90f), 0.11f, 0.012f, 20, 6, frame.Darker(0.1f));
            Prim.Rod(m, Xf.Identity, new P3(0.35f, 0.7f, -0.1f), new P3(w * 0.5f - 0.035f, 0.7f, -0.1f), 0.012f, 8, frame);
        }

        /// <summary>
        /// A slimline chimney hood: a canopy over the cooker with a grease filter under it and two buttons on its lip, and the
        /// chimney up the wall behind.
        /// </summary>
        private static void ExtractorHood(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.25f), h = a.P("h", 0.45f);
            Rgba steel = a.C(0, "#C8CCD0"), dark = a.C(1, "#3A3A3E");
            m.Surface = ItemSurface.Metal;
            float c = 0.17f, back = -d * 0.5f;
            // The canopy's side profile (z, y), extruded across the width: deep at the bottom, sloping back to the chimney.
            Prim.Extrude(m, Xf.RotY(-90f), new[] { back, 0f, d * 0.5f, 0f, d * 0.5f, 0.05f, back + d * 0.45f, c, back, c }, w, steel, steel.Darker(0.06f));
            Prim.Box(m, Xf.Move(0f, -0.002f, 0f), w * 0.86f, 0.004f, d * 0.8f, dark);
            for (int i = 0; i < 6; i++)
                Prim.Box(m, Xf.Move(-w * 0.35f + i * w * 0.14f, -0.005f, 0f), 0.004f, 0.003f, d * 0.75f, dark.Lighter(0.15f));
            foreach (float x in new[] { w * 0.3f, w * 0.38f })
                Prim.Box(m, Xf.Move(x, 0.025f, d * 0.5f + 0.003f), 0.025f, 0.012f, 0.006f, dark);
            Prim.Box(m, Xf.Move(0f, c + (h - c) * 0.5f, back + d * 0.25f), w * 0.4f, h - c, d * 0.5f, steel.Lighter(0.03f));
        }

        /// <summary>
        /// A wall-mounted air conditioner: a rounded white casing, a grille on top, a louvred vent along its foot with its flap
        /// tipped open, and a small display with a green light.
        /// </summary>
        private static void AirConditioner(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.8f), d = a.P("d", 0.22f), h = a.P("h", 0.3f);
            Rgba shell = a.C(0, "#EEEEEA"), dark = a.C(1, "#3A3A3E");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.55f, -0.01f), w, h * 0.9f, d - 0.02f, 0.35f, shell);
            Prim.Box(m, Xf.Move(0f, h * 0.6f, d * 0.5f - 0.025f), w * 0.92f, h * 0.55f, 0.01f, shell.Lighter(0.03f));
            for (int i = 0; i < 12; i++)
                Prim.Box(m, Xf.Move(-w * 0.42f + i * w * 0.076f, h - 0.002f, -0.01f), 0.01f, 0.004f, d * 0.6f, shell.Darker(0.2f));
            Prim.Box(m, Xf.Move(0f, h * 0.12f, d * 0.2f), w * 0.86f, 0.035f, 0.05f, dark);
            Prim.Box(m, Xf.Move(0f, h * 0.06f, d * 0.5f - 0.02f) * Xf.RotX(-30f), w * 0.86f, 0.006f, 0.05f, shell.Darker(0.05f));
            Prim.Box(m, Xf.Move(w * 0.36f, h * 0.38f, d * 0.5f - 0.019f), 0.06f, 0.02f, 0.004f, dark);
            Prim.Box(m, Xf.Move(w * 0.4f, h * 0.38f, d * 0.5f - 0.016f), 0.008f, 0.008f, 0.004f, Hx("#3AC85A"));
        }

        /// <summary>
        /// A desktop computer: a flat beige case with a drive slot and a power light, a boxy monitor on top with a dark screen
        /// and the tube's bulk behind it, and a keyboard in front.
        /// </summary>
        private static void DesktopComputer(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.5f), d = a.P("d", 0.45f), h = a.P("h", 0.45f);
            Rgba beige = a.C(0, "#D8D0BC"), screen = a.C(1, "#1B2631"), keys = a.C(2, "#C9C4B6");
            m.Surface = ItemSurface.Plain;
            float cd = d * 0.66f, cz = -d * 0.5f + cd * 0.5f, ch = 0.12f;
            Prim.RoundBox(m, Xf.Move(0f, ch * 0.5f, cz), w * 0.86f, ch, cd, 0.12f, beige);
            Prim.Box(m, Xf.Move(w * 0.18f, ch * 0.6f, cz + cd * 0.5f + 0.001f), 0.1f, 0.006f, 0.004f, new Rgba(0.08f, 0.08f, 0.08f));
            Prim.Box(m, Xf.Move(-w * 0.34f, ch * 0.4f, cz + cd * 0.5f + 0.001f), 0.008f, 0.008f, 0.004f, Hx("#3AC85A"));
            // The monitor: a face with a dark screen, the tube's bulk tapering behind.
            float mh = h - ch, mw = w * 0.72f;
            Prim.RoundBox(m, Xf.Move(0f, ch + mh * 0.5f, cz + cd * 0.22f), mw, mh, 0.1f, 0.15f, beige.Lighter(0.02f));
            Prim.RoundBox(m, Xf.Move(0f, ch + mh * 0.46f, cz - cd * 0.12f), mw * 0.72f, mh * 0.78f, cd * 0.5f, 0.3f, beige.Darker(0.06f));
            Prim.Blob(m, Xf.Move(0f, ch + mh * 0.52f, cz + cd * 0.22f + 0.05f), mw * 0.4f, mh * 0.38f, 0.006f, 0.15f, 0.2f, 18, screen,
                u => u.X < -0.2f && u.Y > 0.3f ? screen.Lighter(0.15f) : screen);
            // The keyboard in front of the case.
            float kz = d * 0.5f - 0.075f;
            Prim.Extrude(m, Xf.RotY(-90f), new[] { kz - 0.07f, 0f, kz + 0.07f, 0f, kz + 0.07f, 0.012f, kz - 0.07f, 0.028f }, w * 0.84f, beige, beige.Darker(0.08f));
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 14; c++)
                    Prim.Box(m, Xf.Move(-w * 0.38f + c * w * 0.0585f, 0.028f - r * 0.0038f, kz - 0.045f + r * 0.03f) * Xf.RotX(6f), w * 0.05f, 0.006f, 0.024f, keys);
        }

        /// <summary>
        /// A pay phone hung on a wall: a steel case with the handset on its hook at the left on an armoured cord, a keypad, a
        /// coin slot and a coin return.
        /// </summary>
        private static void PayPhone(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.3f), d = a.P("d", 0.2f), h = a.P("h", 0.55f);
            Rgba steel = a.C(0, "#8A9098"), black = a.C(1, "#1E1E20"), chrome = a.C(2, "#D8DCE0");
            m.Surface = ItemSurface.Metal;
            float cd = d * 0.6f, front = -d * 0.5f + cd;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + cd * 0.5f), w, h, cd, 0.1f, steel);
            Prim.Box(m, Xf.Move(w * 0.12f, h * 0.88f, front + 0.002f), 0.06f, 0.012f, 0.006f, black);
            Prim.Box(m, Xf.Move(w * 0.12f, h * 0.88f, front + 0.004f), 0.04f, 0.003f, 0.004f, chrome);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                    Prim.Box(m, Xf.Move(w * 0.04f + c * 0.04f, h * 0.72f - r * 0.04f, front + 0.004f), 0.028f, 0.028f, 0.008f, chrome);
            Prim.Box(m, Xf.Move(w * 0.12f, h * 0.12f, front + 0.01f), 0.07f, 0.05f, 0.02f, steel.Darker(0.25f));
            // The handset hangs from its hook at the left, mouthpiece down, its cord armoured in steel.
            float hx = -w * 0.32f, hz = front + 0.04f;
            Prim.Box(m, Xf.Move(hx, h * 0.84f, front + 0.012f), 0.04f, 0.02f, 0.024f, chrome);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(hx, h * 0.6f, hz), 0.035f, h * 0.36f, 0.03f, black);
            foreach (float y in new[] { h * 0.8f, h * 0.4f })
                Prim.Blob(m, Xf.Move(hx, y, hz + 0.005f), 0.03f, 0.035f, 0.025f, 0.6f, 0.8f, 14, black);
            m.Surface = ItemSurface.Metal;
            Prim.Tube(m, Xf.Identity, new[] { new P3(hx, h * 0.38f, hz), new P3(hx + 0.02f, h * 0.24f, hz), new P3(hx + 0.06f, h * 0.2f, front - 0.005f) },
                new[] { 0.008f }, 8, chrome);
        }

        /// <summary>A bank of four security monitors in a steel frame on the wall, their screens dim with camera views.</summary>
        private static void SecurityMonitors(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.2f), h = a.P("h", 0.6f);
            Rgba frame = a.C(0, "#2A2A2E"), screen = a.C(1, "#2A3A44");
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, -d * 0.5f + 0.02f), w, h, 0.04f, frame.Darker(0.1f));
            float cw = w * 0.48f, chh = h * 0.47f, cd = d - 0.04f;
            m.Surface = ItemSurface.Plain;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 2; c++)
                {
                    float x = (c - 0.5f) * w * 0.5f, y = h * (0.26f + 0.49f * r), z = -d * 0.5f + 0.04f + cd * 0.5f;
                    Prim.RoundBox(m, Xf.Move(x, y, z), cw, chh, cd, 0.12f, frame);
                    Rgba view = r == c ? screen : screen.Lighter(0.06f);
                    Prim.Box(m, Xf.Move(x, y + chh * 0.04f, z + cd * 0.5f + 0.001f), cw * 0.84f, chh * 0.74f, 0.004f, view);
                    Prim.Box(m, Xf.Move(x - cw * 0.22f, y + chh * 0.22f, z + cd * 0.5f + 0.003f), cw * 0.18f, chh * 0.12f, 0.002f, view.Lighter(0.1f));
                    Prim.Box(m, Xf.Move(x + cw * 0.38f, y - chh * 0.4f, z + cd * 0.5f + 0.002f), 0.01f, 0.01f, 0.004f, Hx("#3AC85A"));
                }
        }

        /// <summary>
        /// A security console: a sloping desk unit with a keypad and a joystick on its slope, and a monitor standing at its back.
        /// </summary>
        private static void SecurityConsole(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.7f), d = a.P("d", 0.5f), h = a.P("h", 0.55f);
            Rgba body = a.C(0, "#3A3E44"), screen = a.C(1, "#22343A"), light = a.C(2, "#C8CCD0");
            m.Surface = ItemSurface.Metal;
            float back = -d * 0.5f, uh = 0.26f, low = 0.1f;
            Prim.Extrude(m, Xf.RotY(-90f), new[] { back, 0f, d * 0.5f, 0f, d * 0.5f, low, back + d * 0.4f, uh, back, uh }, w, body, body.Darker(0.1f));
            float slope = (float)(Math.Atan2(uh - low, d * 0.6f) * 180.0 / Math.PI);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    float z = d * 0.5f - 0.08f - r * 0.05f, y = low + (d * 0.5f - z) / (d * 0.6f) * (uh - low);
                    Prim.Box(m, Xf.Move(-w * 0.32f + c * 0.045f, y + 0.004f, z) * Xf.RotX(-slope), 0.035f, 0.008f, 0.035f, light);
                }
            float jz = d * 0.5f - 0.13f, jy = low + (d * 0.5f - jz) / (d * 0.6f) * (uh - low);
            Prim.Cylinder(m, Xf.Move(w * 0.22f, jy - 0.005f, jz), 0.04f, 0.015f, 16, body.Darker(0.3f));
            Prim.Rod(m, Xf.Identity, new P3(w * 0.22f, jy, jz), new P3(w * 0.22f, jy + 0.09f, jz), 0.008f, 8, light.Darker(0.3f));
            Prim.Sphere(m, Xf.Move(w * 0.22f, jy + 0.1f, jz), 0.018f, new Rgba(0.08f, 0.08f, 0.09f), 12);
            // The monitor at the back on the unit's flat top.
            float mh = h - uh - 0.02f;
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, uh + 0.01f, back + 0.1f), 0.12f, 0.02f, 0.1f, body.Darker(0.2f));
            Prim.RoundBox(m, Xf.Move(0f, uh + 0.02f + mh * 0.5f, back + 0.1f), w * 0.62f, mh, 0.08f, 0.12f, body.Darker(0.15f));
            Prim.Box(m, Xf.Move(0f, uh + 0.02f + mh * 0.52f, back + 0.141f), w * 0.54f, mh * 0.8f, 0.004f, screen);
        }

        /// <summary>
        /// A studio camera on a tripod: three legs from a head under the camera, the boxy body with its lens and hood forward,
        /// the viewfinder at the back, and the pan bar reaching back to the operator.
        /// </summary>
        private static void StudioCamera(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.65f), h = a.P("h", 1.6f);
            Rgba body = a.C(0, "#2A2A2E"), metal = a.C(1, "#8A9098");
            m.Surface = ItemSurface.Metal;
            float head = h - 0.36f, spread = Math.Min(w, d) * 0.46f;
            for (int i = 0; i < 3; i++)
            {
                float ang = (90f + i * 120f) * (float)Math.PI / 180f;
                var foot = new P3((float)Math.Cos(ang) * spread, 0f, (float)Math.Sin(ang) * spread);
                Prim.Rod(m, Xf.Identity, new P3(0f, head, 0f), foot, 0.016f, 8, metal);
                Prim.Rod(m, Xf.Identity, new P3(foot.X * 0.45f, head * 0.45f, foot.Z * 0.45f), new P3(0f, head * 0.42f, 0f), 0.008f, 6, metal.Darker(0.2f));
            }
            Prim.Cylinder(m, Xf.Move(0f, head - 0.04f, 0f), 0.06f, 0.08f, 16, body.Lighter(0.05f));
            // The body, the lens and its hood, the viewfinder and the pan bar.
            float by = head + 0.04f, bh = 0.24f, bd = 0.4f;
            Prim.RoundBox(m, Xf.Move(0f, by + bh * 0.5f, 0f), 0.2f, bh, bd, 0.15f, body);
            Prim.Cylinder(m, Xf.Move(0f, by + bh * 0.45f, bd * 0.5f) * Xf.RotX(90f), 0.07f, 0.1f, 20, body.Darker(0.1f));
            Prim.Lathe(m, Xf.Move(0f, by + bh * 0.45f, bd * 0.5f + 0.1f) * Xf.RotX(90f), new[] { 0.07f, 0.09f }, new[] { 0f, 0.05f }, 20, body.Darker(0.2f), null, false, false);
            Prim.Cylinder(m, Xf.Move(0f, by + bh * 0.45f, bd * 0.5f + 0.096f) * Xf.RotX(90f), 0.062f, 0.004f, 20, Hx("#2A3A5A"));
            Prim.RoundBox(m, Xf.Move(0.04f, by + bh + 0.05f, -bd * 0.3f), 0.1f, 0.08f, 0.12f, 0.2f, body.Lighter(0.05f));
            Prim.Rod(m, Xf.Identity, new P3(0.08f, head + 0.02f, -0.05f), new P3(0.14f, head - 0.04f, -d * 0.5f + 0.02f), 0.014f, 8, metal);
            Prim.Cylinder(m, Xf.Move(0.14f, head - 0.04f, -d * 0.5f + 0.02f) * Xf.RotX(90f) * Xf.Move(0f, -0.04f, 0f), 0.02f, 0.08f, 10, body);
        }

        /// <summary>
        /// A rotary telephone: a domed body with a finger-wheel dial on its sloping front, the handset across the cradle on top
        /// and a curled cord to it.
        /// </summary>
        private static void RotaryPhone(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.2f), d = a.P("d", 0.22f), h = a.P("h", 0.13f);
            Rgba body = a.C(0, "#E6DCC4"), dial = a.C(1, "#F2F2EE"), cord = a.C(2, "#3A3A3A");
            m.Surface = ItemSurface.Plain;
            float bh = h * 0.62f;
            Prim.Blob(m, Xf.Move(0f, bh * 0.5f, 0f), w * 0.45f, bh * 0.5f, d * 0.45f, 0.7f, 0.75f, 20, body);
            Prim.Box(m, Xf.Move(0f, 0.004f, 0f), w * 0.86f, 0.008f, d * 0.86f, body.Darker(0.1f));
            // The dial on the front slope: a pale disc, ten finger holes round it and the finger stop.
            Xf face = Xf.Move(0f, bh * 0.55f, d * 0.44f) * Xf.RotX(70f);
            Prim.Cylinder(m, face, w * 0.17f, 0.008f, 24, dial);
            for (int i = 0; i < 10; i++)
            {
                float ang = (200f + i * 26f) * (float)Math.PI / 180f;
                Prim.Cylinder(m, face * Xf.Move((float)Math.Cos(ang) * w * 0.12f, 0.007f, (float)Math.Sin(ang) * w * 0.12f), w * 0.02f, 0.003f, 10, cord);
            }
            Prim.Cylinder(m, face * Xf.Move(0f, 0.007f, 0f), w * 0.07f, 0.003f, 16, body.Lighter(0.05f));
            // The handset across the cradle: a grip with a cup either end.
            float hy = h - 0.018f;
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(s * w * 0.3f, bh + 0.004f, -d * 0.08f), 0.02f, 0.02f, 0.025f, body.Darker(0.08f));
                Prim.Blob(m, Xf.Move(s * w * 0.38f, hy, -d * 0.08f), 0.028f, 0.018f, 0.032f, 0.6f, 0.8f, 14, body);
            }
            Prim.Tube(m, Xf.Identity, new[] { new P3(-w * 0.38f, hy + 0.004f, -d * 0.08f), new P3(-w * 0.15f, hy + 0.012f, -d * 0.08f),
                new P3(w * 0.15f, hy + 0.012f, -d * 0.08f), new P3(w * 0.38f, hy + 0.004f, -d * 0.08f) }, new[] { 0.011f }, 10, body);
            Prim.Tube(m, Xf.Identity, new[] { new P3(-w * 0.42f, hy - 0.01f, -d * 0.1f), new P3(-w * 0.48f, bh * 0.5f, -d * 0.2f), new P3(-w * 0.4f, 0.01f, -d * 0.4f) },
                new[] { 0.004f }, 6, cord, false);
        }
    }
}
