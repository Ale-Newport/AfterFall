using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Electronics and electrical parts: radios, phones, batteries, lights, gadgets, media, cables, boards, a TV,
    /// a laptop, a solar panel and a small motor. Colour 0 is the body or shell, 1 the secondary part (screen,
    /// label, band, lens), 2 the detail (buttons, terminals, accents). Screens are dark glossy panels.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterElectronics()
        {
            const string g = "electronics";
            Add(g, "radio", ItemPose.Upright, ElecRadio);
            Add(g, "walkie_talkie", ItemPose.Upright, ElecWalkieTalkie);
            Add(g, "phone", ItemPose.Flat, ElecPhone);
            Add(g, "desk_phone", ItemPose.Upright, ElecDeskPhone);
            Add(g, "battery_cell", ItemPose.Upright, ElecBatteryCell);
            Add(g, "battery_block", ItemPose.Upright, ElecBatteryBlock);
            Add(g, "lightbulb", ItemPose.Upright, ElecLightbulb);
            Add(g, "lantern", ItemPose.Upright, ElecLantern);
            Add(g, "remote", ItemPose.Flat, ElecRemote);
            Add(g, "calculator", ItemPose.Flat, ElecCalculator);
            Add(g, "camera", ItemPose.Upright, ElecCamera);
            Add(g, "headphones", ItemPose.Upright, ElecHeadphones);
            Add(g, "cable_coil", ItemPose.Flat, ElecCableCoil);
            Add(g, "extension_cord", ItemPose.Flat, ElecExtensionCord);
            Add(g, "circuit_board", ItemPose.Flat, ElecCircuitBoard);
            Add(g, "speaker", ItemPose.Upright, ElecSpeaker);
            Add(g, "alarm_clock", ItemPose.Upright, ElecAlarmClock);
            Add(g, "handheld_console", ItemPose.Flat, ElecHandheldConsole);
            Add(g, "laptop", ItemPose.Upright, ElecLaptop);
            Add(g, "tv", ItemPose.Upright, ElecTv);
            Add(g, "fuse", ItemPose.Upright, ElecFuse);
            Add(g, "timer", ItemPose.Upright, ElecTimer);
            Add(g, "antenna", ItemPose.Upright, ElecAntenna);
            Add(g, "solar_panel", ItemPose.Flat, ElecSolarPanel);
            Add(g, "hair_dryer", ItemPose.Upright, ElecHairDryer);
            Add(g, "electric_razor", ItemPose.Upright, ElecElectricRazor);
            Add(g, "cassette", ItemPose.Upright, ElecCassette);
            Add(g, "disc", ItemPose.Flat, ElecDisc);
            Add(g, "video_tape", ItemPose.Upright, ElecVideoTape);
            Add(g, "headlamp", ItemPose.Upright, ElecHeadlamp);
            Add(g, "smoke_detector", ItemPose.Flat, ElecSmokeDetector);
            Add(g, "power_bank", ItemPose.Flat, ElecPowerBank);
            Add(g, "light_tube", ItemPose.Flat, ElecLightTube);
            Add(g, "motor_small", ItemPose.Upright, ElecMotorSmall);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>A lathe whose axis points +Z (out of a front face) at <paramref name="at"/>.</summary>
        private static void ElecFaceLathe(ItemMesh m, Xf at, float[] r, float[] y, int segs, Rgba c, Rgba[] rings = null) =>
            Prim.Lathe(m, at * Xf.RotX(90f), r, y, segs, c, rings, false, true);

        /// <summary>A flat line from (x0, z0) to (x1, z1) at height <paramref name="y"/>, <paramref name="width"/> wide: traces, cracks.</summary>
        private static void ElecLine(ItemMesh m, Xf xf, float x0, float z0, float x1, float z1, float width, float y, Rgba c)
        {
            float dx = x1 - x0, dz = z1 - z0, l = MathF.Sqrt(dx * dx + dz * dz);
            if (l < 1e-6f) return;
            float nx = -dz / l * width * 0.5f, nz = dx / l * width * 0.5f;
            Prim.Quad(m, xf, new P3(x0 - nx, y, z0 - nz), new P3(x1 - nx, y, z1 - nz), new P3(x1 + nx, y, z1 + nz), new P3(x0 + nx, y, z0 + nz), P3.Up, c);
        }

        /// <summary>A dark glossy screen facing +Z with a diagonal reflection, from (x0, y0) to (x1, y1) at depth z.</summary>
        private static void ElecScreenFront(ItemMesh m, Xf xf, float x0, float y0, float x1, float y1, float z, Rgba screen)
        {
            m.Surface = ItemSurface.Plain;
            PaperFrontDecal(m, xf, x0, y0, x1, y1, z, screen);
            float w = x1 - x0;
            Rgba glare = screen.Lighter(0.14f);
            Prim.Quad(m, xf, new P3(x0 + w * 0.45f, y1, z + 0.0002f), new P3(x0 + w * 0.7f, y1, z + 0.0002f), new P3(x0 + w * 0.3f, y0, z + 0.0002f), new P3(x0 + w * 0.05f, y0, z + 0.0002f), P3.Forward, glare);
            Prim.Quad(m, xf, new P3(x0 + w * 0.76f, y1, z + 0.0002f), new P3(x0 + w * 0.82f, y1, z + 0.0002f), new P3(x0 + w * 0.42f, y0, z + 0.0002f), new P3(x0 + w * 0.36f, y0, z + 0.0002f), P3.Forward, glare);
        }

        /// <summary>A dark glossy screen facing up with a diagonal reflection, from (x0, z0) to (x1, z1) at height y.</summary>
        private static void ElecScreenTop(ItemMesh m, Xf xf, float x0, float z0, float x1, float z1, float y, Rgba screen)
        {
            m.Surface = ItemSurface.Plain;
            PaperDecal(m, xf, x0, z0, x1, z1, y, screen);
            float w = x1 - x0;
            Rgba glare = screen.Lighter(0.13f);
            Prim.Quad(m, xf, new P3(x0 + w * 0.5f, y + 0.0002f, z0), new P3(x0 + w * 0.78f, y + 0.0002f, z0), new P3(x0 + w * 0.36f, y + 0.0002f, z1), new P3(x0 + w * 0.08f, y + 0.0002f, z1), P3.Up, glare);
        }

        // ---------------------------------------------------------------- radios and phones

        /// <summary>
        /// A portable radio with a round speaker, tuning dial, knobs, handle and telescopic aerial: P w (0.24 m).
        /// Colours: case, speaker grille and handle, dial and knobs.
        /// </summary>
        private static void ElecRadio(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.24f), 0.08f, 0.6f), h = w * 0.58f, d = w * 0.3f;
            Rgba body = a.C(0, "#B84A2E"), grille = a.C(1, "#2B2B2B"), dial = a.C(2, "#E8E0C8");
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.22f, body, 18);
            float fz = d * 0.5f - 0.002f, sr = h * 0.36f;
            m.Surface = ItemSurface.Plain;
            var rr = new List<float> { sr * 1.04f, sr * 1.04f };
            var ry = new List<float> { 0f, 0.004f };
            var rc = new List<Rgba> { dial.Darker(0.25f), dial.Darker(0.25f) };
            for (int i = 0; i <= 6; i++)
            {
                float r = sr * (1f - i / 7f);
                Rgba c = i % 2 == 0 ? grille : grille.Lighter(0.22f);
                rr.Add(r);
                ry.Add(0.004f);
                rc.Add(c);
                if (i < 6)
                {
                    rr.Add(r);
                    ry.Add(0.004f);
                    rc.Add(i % 2 == 0 ? grille.Lighter(0.22f) : grille);
                }
            }
            rr.Add(0.0001f);
            ry.Add(0.004f);
            rc.Add(grille.Lighter(0.22f));
            Prim.Lathe(m, Xf.Move(-w * 0.2f, h * 0.47f, fz) * Xf.RotX(90f), rr.ToArray(), ry.ToArray(), 22, grille, rc.ToArray(), false, false);
            float x0 = w * 0.04f, x1 = w * 0.44f, y0 = h * 0.56f, y1 = h * 0.82f;
            Prim.Box(m, Xf.Move((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, d * 0.5f), x1 - x0 + 0.004f, y1 - y0 + 0.004f, 0.003f, grille);
            PaperFrontDecal(m, Xf.Identity, x0, y0, x1, y1, d * 0.5f + 0.0016f, dial);
            for (int i = 0; i < 9; i++)
            {
                float x = x0 + (x1 - x0) * (0.08f + 0.105f * i);
                PaperFrontDecal(m, Xf.Identity, x - 0.0006f, y1 - (y1 - y0) * (i % 2 == 0 ? 0.35f : 0.22f), x + 0.0006f, y1 - (y1 - y0) * 0.08f, d * 0.5f + 0.0018f, grille);
            }
            PaperFrontDecal(m, Xf.Identity, x0 + (x1 - x0) * 0.58f, y0 + 0.002f, x0 + (x1 - x0) * 0.58f + 0.0018f, y1 - 0.002f, d * 0.5f + 0.002f, new Rgba(0.85f, 0.2f, 0.15f));
            foreach (float x in new[] { w * 0.12f, w * 0.34f })
                ElecFaceLathe(m, Xf.Move(x, h * 0.28f, d * 0.5f - 0.002f), new[] { h * 0.1f, h * 0.1f, h * 0.085f }, new[] { 0f, d * 0.22f, d * 0.26f }, 16, dial.Darker(0.15f));
            m.Surface = ItemSurface.Plain;
            Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(-w * 0.38f, h - 0.004f, 0f), new P3(-w * 0.34f, h + h * 0.2f, 0f), new P3(w * 0.34f, h + h * 0.2f, 0f), new P3(w * 0.38f, h - 0.004f, 0f) }, 5),
                new[] { h * 0.045f }, 8, grille);
            m.Surface = ItemSurface.Metal;
            P3 b = new P3(w * 0.42f, h, -d * 0.25f), tip = b + new P3(-w * 0.28f, w * 0.52f, 0f);
            Prim.Rod(m, Xf.Identity, b, P3.Lerp(b, tip, 0.5f), 0.0032f, 8, Steel);
            Prim.Rod(m, Xf.Identity, P3.Lerp(b, tip, 0.5f), tip, 0.0022f, 8, Steel);
            Prim.Sphere(m, Xf.Move(tip), 0.0045f, Steel, 8);
        }

        /// <summary>
        /// A two-way handheld radio with a stubby aerial, LCD, speaker slots and bumpers: P h (0.14 m).
        /// Colours: body, display, accents (bumpers, talk button, keys).
        /// </summary>
        private static void ElecWalkieTalkie(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.14f), 0.06f, 0.3f), k = h / 0.14f, w = 0.056f * k, d = 0.034f * k, bh = h * 0.7f;
            Rgba body = a.C(0, "#2B2B2B"), screen = a.C(1, "#9DB89A"), accent = a.C(2, "#F1C40F");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, bh * 0.5f + 0.004f * k, 0f), w, bh - 0.008f * k, d, 0.35f, body, 16);
            m.Surface = ItemSurface.Rubber;
            Prim.RoundBox(m, Xf.Move(0f, 0.008f * k, 0f), w * 1.06f, 0.016f * k, d * 1.06f, 0.4f, accent, 14);
            Prim.RoundBox(m, Xf.Move(0f, bh - 0.006f * k, 0f), w * 1.04f, 0.014f * k, d * 1.04f, 0.4f, accent, 14);
            Prim.Lathe(m, Xf.Move(-w * 0.24f, bh, -d * 0.1f), new[] { 0.0068f * k, 0.0062f * k, 0.005f * k, 0.0045f * k, 0.002f * k }, new[] { 0f, 0.01f * k, h - bh - 0.004f * k, h - bh - 0.001f * k, h - bh }, 12, body.Lighter(0.08f));
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(w * 0.2f, bh, -d * 0.05f), 0.0075f * k, 0.012f * k, 12, body.Lighter(0.18f));
            float fz = d * 0.5f + 0.0002f;
            PaperFrontDecal(m, Xf.Identity, -w * 0.36f, bh * 0.6f, w * 0.36f, bh * 0.86f, fz, body.Lighter(0.12f));
            for (int i = 0; i < 5; i++)
            {
                float y = bh * (0.63f + 0.045f * i);
                PaperFrontDecal(m, Xf.Identity, -w * 0.3f, y, w * 0.3f, y + bh * 0.018f, fz + 0.0002f, Black);
            }
            PaperFrontDecal(m, Xf.Identity, -w * 0.34f, bh * 0.36f, w * 0.34f, bh * 0.54f, fz, body.Darker(0.5f));
            PaperFrontDecal(m, Xf.Identity, -w * 0.3f, bh * 0.38f, w * 0.3f, bh * 0.52f, fz + 0.0002f, screen);
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                    Prim.Box(m, Xf.Move(-w * 0.26f + c * w * 0.26f, bh * (0.2f + 0.09f * r), d * 0.5f + 0.001f), w * 0.18f, bh * 0.05f, 0.002f, c == 1 && r == 1 ? accent : body.Lighter(0.3f));
            Prim.RoundBox(m, Xf.Move(-w * 0.5f - 0.002f, bh * 0.58f, 0f), 0.005f, bh * 0.2f, d * 0.5f, 0.5f, accent, 10);
            Prim.Box(m, Xf.Move(0f, bh * 0.55f, -d * 0.5f - 0.002f), w * 0.42f, bh * 0.45f, 0.004f, body.Lighter(0.06f));
        }

        /// <summary>
        /// A smartphone lying face up: P w (0.072 m); flag lit (app tiles on the screen). Colours: body,
        /// screen, earpiece and camera.
        /// </summary>
        private static void ElecPhone(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.072f), 0.04f, 0.2f), d = w * 2.05f, t = w * 0.11f;
            Rgba body = a.C(0, "#2B2B2B"), screen = a.C(1, "#1C2833"), detail = a.C(2, "#5D6D7E");
            Xf at = Xf.RotY(-14f);
            m.Surface = ItemSurface.Plain;
            PaperPlate(m, at, PaperRoundRect(w, d, w * 0.15f, 4), 0f, t, body, body.Lighter(0.18f));
            PaperPlate(m, at, PaperRoundRect(w * 0.92f, d * 0.95f, w * 0.1f, 4), t, 0.0006f, screen, screen);
            float y = t + 0.0008f;
            if (a.Flag("lit"))
            {
                for (int r = 0; r < 5; r++)
                    for (int c = 0; c < 4; c++)
                    {
                        float x0 = -w * 0.36f + c * w * 0.19f, z0 = -d * 0.36f + r * d * 0.11f;
                        PaperDecal(m, at, x0, z0, x0 + w * 0.13f, z0 + w * 0.13f, y, MedHue((r * 4 + c) * 0.137f, 0.5f, 0.85f));
                    }
            }
            Rgba glare = screen.Lighter(0.13f);
            Prim.Quad(m, at, new P3(w * 0.05f, y + 0.0001f, -d * 0.465f), new P3(w * 0.45f, y + 0.0001f, -d * 0.465f), new P3(-w * 0.05f, y + 0.0001f, d * 0.2f), new P3(-w * 0.45f, y + 0.0001f, d * 0.2f), P3.Up, glare);
            PaperPlate(m, at * Xf.Move(0f, 0f, -d * 0.44f), PaperRoundRect(w * 0.22f, w * 0.045f, w * 0.02f), y, 0.0002f, detail, detail);
            Prim.Disc(m, at * Xf.Move(w * 0.2f, 0f, -d * 0.44f), w * 0.03f, y + 0.0002f, 10, P3.Up, detail);
            Prim.Box(m, at * Xf.Move(w * 0.5f + 0.0005f, t * 0.55f, -d * 0.18f), 0.0015f, t * 0.4f, d * 0.12f, body.Lighter(0.25f));
        }

        /// <summary>
        /// A desk telephone: a wedge base with a keypad, the handset in its cradle and a coiled cord:
        /// P w (0.2 m). Colours: body and handset, keys, display and cord.
        /// </summary>
        private static void ElecDeskPhone(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.2f), 0.1f, 0.4f), k = w / 0.2f;
            Rgba body = a.C(0, "#E5E0D2"), keys = a.C(1, "#C9C4B6"), detail = a.C(2, "#3A3A3A");
            m.Surface = ItemSurface.Plain;
            float zb = 0.09f * k, hb = 0.07f * k, hf = 0.03f * k;
            // Side profile (z, y) extruded across X: tall at the back, sloping down to the front.
            Prim.Extrude(m, Xf.RotY(-90f), new[] { -zb, 0f, zb, 0f, zb, hf, -zb * 0.15f, hb * 0.86f, -zb * 0.55f, hb, -zb, hb }, w * 0.9f, body, body.Darker(0.08f));
            float slope = MathF.Atan2(hb * 0.86f - hf, zb * 1.15f) * 180f / MathF.PI;
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                {
                    float z = zb * (0.72f - 0.22f * r), y = hf + (zb - z) / (zb * 1.15f) * (hb * 0.86f - hf);
                    Prim.Box(m, Xf.Move(-w * 0.12f + c * w * 0.12f, y + 0.002f * k, z) * Xf.RotX(slope), w * 0.09f, 0.005f * k, zb * 0.15f, keys);
                }
            float dz = zb * 0.2f, dy = hf + (zb - dz) / (zb * 1.15f) * (hb * 0.86f - hf);
            Prim.Box(m, Xf.Move(w * 0.28f, dy + 0.0006f, dz) * Xf.RotX(slope), w * 0.14f, 0.002f, zb * 0.3f, detail);
            // The handset across the top, resting on two cradle bumps.
            float hy = hb + 0.016f * k, hz = -zb * 0.55f;
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Box(m, Xf.Move(s * w * 0.34f, hb + 0.004f * k, hz), w * 0.08f, 0.008f * k, 0.03f * k, body.Darker(0.06f));
                Prim.Blob(m, Xf.Move(s * w * 0.38f, hy, hz), 0.026f * k, 0.017f * k, 0.03f * k, 0.6f, 0.8f, 14, body);
            }
            Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(-w * 0.4f, hy + 0.004f * k, hz), new P3(-w * 0.2f, hy + 0.014f * k, hz), new P3(w * 0.2f, hy + 0.014f * k, hz), new P3(w * 0.4f, hy + 0.004f * k, hz) }, 5),
                new[] { 0.012f * k }, 10, body);
            // A coiled cord from the handset's end down the side of the base.
            P3 c0 = new P3(-w * 0.46f, hy - 0.01f * k, hz), c1 = new P3(-w * 0.62f, hb * 0.6f, -zb * 0.1f), c2 = new P3(-w * 0.5f, 0.006f * k, zb * 0.5f);
            var coil = new List<P3>();
            const int turns = 9, per = 7;
            for (int i = 0; i <= turns * per; i++)
            {
                float t = (float)i / (turns * per), u = 1f - t;
                P3 p = c0 * (u * u) + c1 * (2f * u * t) + c2 * (t * t);
                P3 tan = ((c1 - c0) * (2f * u) + (c2 - c1) * (2f * t)).Normalized(P3.Up);
                P3 n1 = P3.Cross(tan, P3.Right).Normalized(P3.Up), n2 = P3.Cross(tan, n1);
                float ang = t * turns * MathF.PI * 2f;
                coil.Add(p + (n1 * MathF.Cos(ang) + n2 * MathF.Sin(ang)) * (0.006f * k));
            }
            Prim.Tube(m, Xf.Identity, coil.ToArray(), new[] { 0.0018f * k }, 5, detail, false);
        }

        // ---------------------------------------------------------------- power

        /// <summary>
        /// A cylindrical battery standing on its negative end: P size (0 = small AA-like, 1 = large D-like,
        /// in between scales). Colours: wrapper, top band, terminals.
        /// </summary>
        private static void ElecBatteryCell(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("size", 0f), 0f, 1f), r = 0.0072f + (0.017f - 0.0072f) * s, h = 0.05f + (0.061f - 0.05f) * s;
            Rgba body = a.C(0, "#2B2B2B"), band = a.C(1, "#C87533"), term = a.C(2, "#C9CDD2");
            m.Surface = ItemSurface.Painted;
            new Profile().At(r * 0.88f, 0f, term).At(r, h * 0.02f, term).Crease(body).At(r, h * 0.03f, body).At(r, h * 0.66f, body).Crease(band)
                .At(r, h * 0.96f, band).At(r * 0.9f, h * 0.99f, band).Crease(term).At(r * 0.86f, h, term)
                .Lathe(m, Xf.Identity, 20);
            Sleeve(m, Xf.Identity, r * 1.006f, h * 0.62f, h * 0.65f, term, ItemSurface.Metal, 20);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, h - 0.0005f, 0f), r * 0.34f, 0.0018f, 14, term);
        }

        /// <summary>
        /// A box battery: P size (0 = a 9-volt with snap terminals, 1 = a car battery with posts and a handle).
        /// Colours: case, label band, terminals.
        /// </summary>
        private static void ElecBatteryBlock(ItemMesh m, ShapeArgs a)
        {
            bool car = a.P("size", 0f) > 0.5f;
            Rgba body = a.C(0, "#2B2B2B"), band = a.C(1, car ? "#2E86C1" : "#C87533"), term = a.C(2, car ? "#9A9DA1" : "#C9CDD2");
            if (!car)
            {
                const float w = 0.026f, h = 0.046f, d = 0.017f;
                m.Surface = ItemSurface.Painted;
                Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.18f, body, 14);
                Prim.RoundBox(m, Xf.Move(0f, h * 0.74f, 0f), w * 1.01f, h * 0.4f, d * 1.02f, 0.18f, band, 14);
                m.Surface = ItemSurface.Metal;
                Prim.Lathe(m, Xf.Move(-w * 0.24f, h - 0.001f, 0f), new[] { 0.0034f, 0.0034f, 0.0028f, 0.0028f, 0.0036f, 0.0034f }, new[] { 0f, 0.001f, 0.0015f, 0.003f, 0.0035f, 0.0045f }, 12, term);
                Prim.Lathe(m, Xf.Move(w * 0.24f, h - 0.001f, 0f), new[] { 0.0042f, 0.0042f, 0.0036f }, new[] { 0f, 0.0042f, 0.0045f }, 6, term);
                return;
            }
            const float cw = 0.27f, ch = 0.19f, cd = 0.175f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, ch * 0.45f, 0f), cw, ch * 0.9f, cd, 0.08f, body, 16);
            Prim.RoundBox(m, Xf.Move(0f, ch * 0.93f, 0f), cw * 1.01f, ch * 0.1f, cd * 1.01f, 0.1f, body.Lighter(0.1f), 16);
            PaperFrontDecal(m, Xf.Identity, -cw * 0.42f, ch * 0.18f, cw * 0.42f, ch * 0.66f, cd * 0.5f + 0.0004f, band);
            PaperFrontDecal(m, Xf.Identity, -cw * 0.42f, ch * 0.5f, cw * 0.42f, ch * 0.56f, cd * 0.5f + 0.0008f, White);
            PaperFrontDecal(m, Xf.Identity, -cw * 0.36f, ch * 0.26f, -cw * 0.04f, ch * 0.4f, cd * 0.5f + 0.0008f, band.Lighter(0.4f));
            for (int i = 0; i < 6; i++)
                Prim.Cylinder(m, Xf.Move(-cw * 0.3f + i * cw * 0.12f, ch * 0.98f, -cd * 0.05f), 0.009f, 0.003f, 10, body.Lighter(0.22f));
            Rgba red = new Rgba(0.78f, 0.2f, 0.17f);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Surface = ItemSurface.Metal;
                Prim.Lathe(m, Xf.Move(s * cw * 0.36f, ch * 0.98f, cd * 0.3f), new[] { 0.011f, 0.0095f, 0.0085f, 0.008f }, new[] { 0f, 0.004f, 0.022f, 0.024f }, 14, term);
                m.Surface = ItemSurface.Plain;
                Prim.Lathe(m, Xf.Move(s * cw * 0.36f, ch * 0.98f + 0.012f, cd * 0.3f), new[] { 0.0135f, 0.0135f, 0.009f, 0.0001f }, new[] { 0f, 0.012f, 0.018f, 0.02f }, 14, s > 0f ? red : Black);
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(-cw * 0.3f, ch, -cd * 0.2f), new P3(-cw * 0.2f, ch + 0.014f, -cd * 0.24f), new P3(cw * 0.2f, ch + 0.014f, -cd * 0.24f), new P3(cw * 0.3f, ch, -cd * 0.2f) }, 4),
                new[] { 0.006f }, 6, Black);
        }

        /// <summary>
        /// A light bulb standing on its screw base: P s (scale, 1); flag frosted (opaque milky glass).
        /// Colours: glass tint, filament, base metal.
        /// </summary>
        private static void ElecLightbulb(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.4f, 3f);
            bool frosted = a.Flag("frosted");
            Rgba glass = a.C(0, frosted ? "#F7F3E6" : "#F6F0D8"), fil = a.C(1, "#E67E22"), metal = a.C(2, "#C9CDD2");
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { 0.0035f * s, 0.0075f * s, 0.0085f * s }, new[] { 0f, 0.003f * s, 0.005f * s }, 14, Black);
            m.Surface = ItemSurface.Metal;
            var tr = new List<float>();
            var ty = new List<float>();
            for (int i = 0; i <= 8; i++)
            {
                tr.Add((i % 2 == 0 ? 0.0122f : 0.0135f) * s);
                ty.Add((0.005f + 0.0025f * i) * s);
            }
            tr.Add(0.0128f * s);
            ty.Add(0.026f * s);
            Prim.Lathe(m, Xf.Identity, tr.ToArray(), ty.ToArray(), 16, metal, null, false, false);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { 0.002f * s, 0.0025f * s, 0.0014f * s }, new[] { 0.026f * s, 0.04f * s, 0.05f * s }, 8, glass.Darker(0.1f));
            Rgba wire = new Rgba(0.45f, 0.45f, 0.47f);
            foreach (float x in new[] { -1f, 1f })
                Prim.Rod(m, Xf.Identity, new P3(x * 0.0012f * s, 0.045f * s, 0f), new P3(x * 0.007f * s, 0.07f * s, 0f), 0.0005f * s, 5, wire);
            var coil = new List<P3>();
            for (int i = 0; i <= 24; i++)
            {
                float t = i / 24f, ang = t * MathF.PI * 2f * 5f;
                coil.Add(new P3((-0.007f + 0.014f * t) * s, (0.07f + 0.0012f * MathF.Sin(ang)) * s, 0.0012f * MathF.Cos(ang) * s));
            }
            Prim.Tube(m, Xf.Identity, coil.ToArray(), new[] { 0.0007f * s }, 5, fil);
            m.Surface = frosted ? ItemSurface.Plain : ItemSurface.Glass;
            Prim.Lathe(m, Xf.Identity, new[] { 0.0125f * s, 0.012f * s, 0.016f * s, 0.024f * s, 0.0295f * s, 0.03f * s, 0.027f * s, 0.018f * s, 0.008f * s, 0.0001f * s },
                new[] { 0.026f * s, 0.032f * s, 0.042f * s, 0.056f * s, 0.07f * s, 0.08f * s, 0.093f * s, 0.104f * s, 0.109f * s, 0.11f * s }, 20, glass, null, false, false);
        }

        /// <summary>
        /// A battery camping lantern: base, glowing globe in a cage, cap and carry handle: P h (0.22 m).
        /// Colours: body, globe light, handle and button.
        /// </summary>
        private static void ElecLantern(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.22f), 0.1f, 0.5f), r = h * 0.26f;
            Rgba body = a.C(0, "#2E7D32"), light = a.C(1, "#FFF1B8"), detail = a.C(2, "#2B2B2B");
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.92f, r, r, r * 0.88f, r * 0.78f }, new[] { 0f, h * 0.03f, h * 0.19f, h * 0.23f, h * 0.25f }, 20, body);
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.94f, r * 0.94f }, new[] { 0f, h * 0.025f }, 20, detail, null, false, false);
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.3f, r * 0.3f, r * 0.24f }, new[] { h * 0.25f, h * 0.68f, h * 0.7f }, 14, light.Lighter(0.5f));
            m.Surface = ItemSurface.Glass;
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.74f, r * 0.8f, r * 0.8f, r * 0.74f }, new[] { h * 0.24f, h * 0.3f, h * 0.64f, h * 0.7f }, 20, light, null, false, false);
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + i * 90f) * MathF.PI / 180f;
                Prim.Rod(m, Xf.Identity, new P3(r * 0.86f * MathF.Cos(ang), h * 0.23f, r * 0.86f * MathF.Sin(ang)), new P3(r * 0.86f * MathF.Cos(ang), h * 0.71f, r * 0.86f * MathF.Sin(ang)), r * 0.07f, 6, body);
            }
            Prim.Lathe(m, Xf.Identity, new[] { r * 0.78f, r * 0.96f, r * 0.96f, r * 0.7f, r * 0.3f, 0.0001f }, new[] { h * 0.69f, h * 0.72f, h * 0.77f, h * 0.82f, h * 0.84f, h * 0.845f }, 20, body);
            Prim.Torus(m, Xf.Move(0f, h * 0.83f, 0f) * Xf.RotX(-90f), r * 0.55f, r * 0.06f, 14, 6, detail, 180f);
            ElecFaceLathe(m, Xf.Move(0f, h * 0.11f, r - 0.001f), new[] { r * 0.16f, r * 0.14f }, new[] { 0f, 0.003f }, 12, detail);
        }

        // ---------------------------------------------------------------- handheld devices

        /// <summary>
        /// A TV remote lying flat: P l (0.17 m). Colours: body, keys, power button.
        /// </summary>
        private static void ElecRemote(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.17f), 0.08f, 0.3f), w = l * 0.27f, t = l * 0.12f;
            Rgba body = a.C(0, "#262626"), keys = a.C(1, "#8E959C"), power = a.C(2, "#D9443B");
            Xf at = Xf.RotY(-32f);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(0f, t * 0.5f, 0f), w, t, l, 0.55f, body, 18);
            float y = t - 0.0008f;
            Prim.Cylinder(m, at * Xf.Move(w * 0.24f, y, -l * 0.4f), w * 0.1f, 0.0025f, 12, power);
            Prim.Torus(m, at * Xf.Move(0f, y + 0.001f, -l * 0.17f), w * 0.22f, w * 0.055f, 18, 5, keys);
            Prim.Cylinder(m, at * Xf.Move(0f, y, -l * 0.17f), w * 0.1f, 0.0025f, 12, keys.Lighter(0.2f));
            foreach (float s in new[] { -1f, 1f })
                Prim.RoundBox(m, at * Xf.Move(s * w * 0.28f, y + 0.001f, l * 0.02f), w * 0.16f, 0.003f, l * 0.1f, 0.5f, keys, 8);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                    Prim.Box(m, at * Xf.Move(-w * 0.27f + c * w * 0.27f, y + 0.001f, l * (0.14f + 0.065f * r)), w * 0.2f, 0.0025f, l * 0.042f, keys.Lighter(0.15f));
            Prim.Box(m, at * Xf.Move(0f, t * 0.55f, -l * 0.5f + 0.001f), w * 0.4f, t * 0.4f, 0.003f, new Rgba(0.35f, 0.08f, 0.08f));
        }

        /// <summary>
        /// A pocket calculator lying flat: P w (0.08 m). Colours: body, display, operator keys.
        /// </summary>
        private static void ElecCalculator(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.08f), 0.04f, 0.2f), d = w * 1.75f, t = w * 0.13f;
            Rgba body = a.C(0, "#3A3A3A"), lcd = a.C(1, "#B5C4A8"), op = a.C(2, "#E67E22");
            Xf at = Xf.RotY(-12f);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(0f, t * 0.5f, 0f), w, t, d, 0.3f, body, 16);
            float y = t - 0.0004f;
            Prim.Box(m, at * Xf.Move(0f, y, -d * 0.29f), w * 0.84f, 0.0016f, d * 0.2f, Black);
            Prim.Box(m, at * Xf.Move(0f, y + 0.0002f, -d * 0.29f), w * 0.76f, 0.0016f, d * 0.15f, lcd);
            Rgba digit = lcd.Darker(0.65f);
            for (int i = 0; i < 4; i++)
                PaperDecal(m, at, w * (0.24f - 0.13f * i), -d * 0.33f, w * (0.32f - 0.13f * i), -d * 0.25f, y + 0.0012f, digit);
            Prim.Box(m, at * Xf.Move(w * 0.2f, y, -d * 0.44f), w * 0.36f, 0.0016f, d * 0.06f, new Rgba(0.24f, 0.17f, 0.14f));
            Rgba num = new Rgba(0.84f, 0.85f, 0.86f), fn = body.Lighter(0.25f);
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 4; c++)
                {
                    Rgba kc = c == 3 ? op : r == 0 ? fn : num;
                    Prim.Box(m, at * Xf.Move(-w * 0.33f + c * w * 0.22f, y + 0.0012f, -d * 0.1f + r * d * 0.12f), w * 0.17f, 0.003f, d * 0.085f, kc);
                }
        }

        /// <summary>
        /// A compact camera: leatherette body, silver top plate, viewfinder hump and a lens with a glass front:
        /// P w (0.13 m). Colours: body, top plate and lens rings, shutter button.
        /// </summary>
        private static void ElecCamera(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.13f), 0.06f, 0.3f), k = w / 0.13f, h = 0.075f * k, d = 0.042f * k;
            Rgba body = a.C(0, "#2B2B2B"), trim = a.C(1, "#C9CDD2"), button = a.C(2, "#C0392B");
            m.Surface = ItemSurface.Leather;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.38f, 0f), w, h * 0.76f, d, 0.2f, body, 16);
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.85f, 0f), w * 0.99f, h * 0.22f, d * 0.96f, 0.25f, trim, 16);
            Prim.Extrude(m, Xf.Move(0f, h * 0.9f, 0f), new[] { -w * 0.15f, 0f, w * 0.15f, 0f, w * 0.1f, h * 0.24f, -w * 0.1f, h * 0.24f }, d * 0.7f, trim, trim.Darker(0.08f));
            m.Surface = ItemSurface.Plain;
            PaperFrontDecal(m, Xf.Identity, -w * 0.06f, h * 0.98f, w * 0.06f, h * 1.08f, d * 0.35f + 0.0003f, new Rgba(0.15f, 0.17f, 0.2f));
            PaperFrontDecal(m, Xf.Identity, w * 0.26f, h * 0.8f, w * 0.42f, h * 0.9f, d * 0.48f + 0.0004f, White);
            m.Surface = ItemSurface.Leather;
            Prim.RoundBox(m, Xf.Move(-w * 0.4f, h * 0.4f, d * 0.12f), w * 0.16f, h * 0.7f, d * 0.85f, 0.5f, body.Lighter(0.05f), 12);
            Xf lens = Xf.Move(w * 0.04f, h * 0.44f, d * 0.5f - 0.002f);
            Rgba glass = new Rgba(0.1f, 0.13f, 0.2f);
            m.Surface = ItemSurface.Metal;
            var lr = new[] { 0.025f * k, 0.025f * k, 0.023f * k, 0.023f * k, 0.022f * k, 0.022f * k, 0.024f * k, 0.024f * k, 0.019f * k };
            var ly = new[] { 0f, 0.006f * k, 0.006f * k, 0.022f * k, 0.022f * k, 0.026f * k, 0.026f * k, 0.03f * k, 0.031f * k };
            var lc = new[] { trim, trim, body, body, trim, trim, trim, trim, trim };
            Prim.Lathe(m, lens * Xf.RotX(90f), lr, ly, 22, trim, lc, false, false);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, lens * Xf.RotX(90f), new[] { 0.019f * k, 0.016f * k, 0.008f * k, 0.0001f }, new[] { 0.031f * k, 0.033f * k, 0.035f * k, 0.0355f * k }, 20, glass,
                new[] { glass, glass.Lighter(0.12f), glass, glass.Lighter(0.3f) }, false, false);
            Prim.Cylinder(m, Xf.Move(-w * 0.32f, h * 0.96f, 0f), 0.0055f * k, 0.005f * k, 12, button);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(w * 0.3f, h * 0.96f, -d * 0.05f), 0.01f * k, 0.006f * k, 16, trim.Darker(0.2f));
            foreach (float s in new[] { -1f, 1f })
                Prim.Torus(m, Xf.Move(s * w * 0.51f, h * 0.82f, 0f) * Xf.RotZ(90f), 0.004f * k, 0.0012f * k, 8, 4, trim);
        }

        /// <summary>
        /// Over-ear headphones standing on their cups: P s (scale, 1). Colours: band and cups, cushions, cup plates.
        /// </summary>
        private static void ElecHeadphones(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.5f, 2f);
            Rgba band = a.C(0, "#2B2B2B"), cushion = a.C(1, "#4A4A4E"), accent = a.C(2, "#C0392B");
            float cr = 0.038f * s, cy = cr + 0.001f, R = 0.085f * s, ay = cy + 0.03f * s;
            var arc = new List<P3>();
            for (int i = 0; i <= 24; i++)
            {
                float ang = (-8f + 196f * i / 24f) * MathF.PI / 180f;
                arc.Add(new P3(R * MathF.Cos(ang), ay + R * MathF.Sin(ang), 0f));
            }
            m.Surface = ItemSurface.Plain;
            PaperStrip(m, Xf.Identity, arc.ToArray(), P3.Forward, 0.026f * s, 0.006f * s, band.Lighter(0.05f), band, band.Darker(0.1f));
            m.Surface = ItemSurface.Leather;
            Prim.Blob(m, Xf.Move(0f, ay + R - 0.008f * s, 0f), 0.05f * s, 0.006f * s, 0.016f * s, 0.6f, 0.5f, 14, cushion);
            foreach (float sx in new[] { -1f, 1f })
            {
                Xf cup = Xf.Move(sx * R * 0.9f, cy, 0f) * Xf.RotZ(sx > 0f ? -90f : 90f); // local +Y points outwards
                m.Surface = ItemSurface.Leather;
                Prim.Torus(m, cup * Xf.Move(0f, 0.004f * s, 0f), cr * 0.72f, cr * 0.26f, 20, 8, cushion);
                m.Surface = ItemSurface.Plain;
                Prim.Lathe(m, cup, new[] { cr * 0.95f, cr, cr, cr * 0.9f, cr * 0.75f }, new[] { 0.004f * s, 0.008f * s, 0.022f * s, 0.028f * s, 0.03f * s }, 22, band, null, false, true);
                Prim.Lathe(m, cup * Xf.Move(0f, 0.03f * s, 0f), new[] { cr * 0.62f, cr * 0.6f, cr * 0.5f }, new[] { 0f, 0.002f * s, 0.003f * s }, 20, accent);
                Prim.Box(m, Xf.Move(sx * R * 0.97f, cy + cr * 0.95f, 0f), 0.008f * s, ay - 0.02f * s - cy - cr * 0.6f + 0.04f * s, 0.012f * s, band.Lighter(0.15f));
            }
        }

        // ---------------------------------------------------------------- cables and parts

        /// <summary>
        /// A coil of cable lying flat with stripped ends: P r (coil radius, 0.08 m), cable (radius, 0.0045 m),
        /// turns (3.5); flag plug (a mains plug on one end). Colours: insulation, ties and plug, conductor.
        /// </summary>
        private static void ElecCableCoil(ItemMesh m, ShapeArgs a)
        {
            float R = Math.Clamp(a.P("r", 0.08f), 0.03f, 0.3f), cr = Math.Clamp(a.P("cable", 0.0045f), 0.001f, 0.015f), turns = Math.Clamp(a.P("turns", 3.5f), 1f, 6f);
            Rgba ins = a.C(0, "#E67E22"), tie = a.C(1, "#2B2B2B"), copper = a.C(2, "#C87533");
            Xf at = Xf.RotY(-10f);
            int n = (int)(turns * 20f);
            var path = new List<P3>();
            float a0 = 0.3f, total = turns * MathF.PI * 2f;
            P3 start = new P3(R * 1.55f * MathF.Cos(a0 - 0.5f), cr, R * 1.55f * MathF.Sin(a0 - 0.5f));
            path.Add(start);
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, ang = a0 + total * t;
                float rr = R * (1f + 0.04f * MathF.Sin(ang * 3f + 1f) + 0.2f * (t - 0.5f));
                path.Add(new P3(rr * MathF.Cos(ang), cr + cr * 1.4f * t, rr * MathF.Sin(ang)));
            }
            float ae = a0 + total;
            path.Add(new P3(R * 1.3f * MathF.Cos(ae + 0.35f), cr, R * 1.3f * MathF.Sin(ae + 0.35f)));
            path.Add(new P3(R * 1.6f * MathF.Cos(ae + 0.42f), cr, R * 1.6f * MathF.Sin(ae + 0.42f)));
            P3[] p = path.ToArray();
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, at, p, new[] { cr }, 6, ins);
            m.Surface = ItemSurface.Metal;
            // Stripped ends: copper strands sticking out of the insulation.
            P3 e0 = p[0] + (p[0] - p[1]).Normalized(P3.Right) * (cr * 4f);
            Prim.Rod(m, at, p[0], e0, cr * 0.5f, 6, copper);
            int last = p.Length - 1;
            P3 dir = (p[last] - p[last - 1]).Normalized(P3.Right);
            if (a.Flag("plug"))
            {
                m.Surface = ItemSurface.Plain;
                Xf plug = at * Xf.Move(p[last] + dir * (cr * 5f)) * Xf.RotY(-MathF.Atan2(dir.Z, dir.X) * 180f / MathF.PI);
                Prim.RoundBox(m, plug, cr * 10f, cr * 5f, cr * 8f, 0.4f, tie, 12);
                m.Surface = ItemSurface.Metal;
                foreach (float sz in new[] { -1f, 1f })
                    Prim.Box(m, plug * Xf.Move(cr * 8f, 0f, sz * cr * 2f), cr * 6f, cr * 2.2f, cr * 0.5f, Steel);
            }
            else
                Prim.Rod(m, at, p[last], p[last] + dir * (cr * 4f), cr * 0.5f, 6, copper);
            m.Surface = ItemSurface.Plain;
            foreach (float ang in new[] { 1.2f, 4.3f })
                Prim.Box(m, at * Xf.Move(R * MathF.Cos(ang), cr * 2.2f, R * MathF.Sin(ang)) * Xf.RotY(-ang * 180f / MathF.PI), R * 0.2f, cr * 4.4f, cr * 3f, tie);
        }

        /// <summary>
        /// A power strip with sockets and a switch, its cord looping to a plug: P n (sockets, 3, 2..6).
        /// Colours: body and cord, socket holes, switch.
        /// </summary>
        private static void ElecExtensionCord(ItemMesh m, ShapeArgs a)
        {
            int n = (int)Math.Clamp(a.P("n", 3f), 2f, 6f);
            Rgba body = a.C(0, "#EDEDED"), hole = a.C(1, "#3A3A3A"), sw = a.C(2, "#D9443B");
            const float pitch = 0.05f, h = 0.036f, d = 0.056f;
            float l = n * pitch + 0.06f;
            Xf at = Xf.RotY(-12f) * Xf.Move(-0.03f, 0f, -0.03f);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(0f, h * 0.5f, 0f), l, h, d, 0.35f, body, 16);
            for (int i = 0; i < n; i++)
            {
                float x = -l * 0.5f + 0.012f + pitch * (i + 0.5f);
                Prim.Lathe(m, at * Xf.Move(x, h - 0.0016f, 0f), new[] { 0.019f, 0.0185f, 0.0175f }, new[] { 0f, 0.0018f, 0.0022f }, 18, body.Darker(0.08f));
                foreach (float s in new[] { -1f, 1f })
                    Prim.Disc(m, at * Xf.Move(x + s * 0.0095f, 0f, 0f), 0.0026f, h + 0.0008f, 8, P3.Up, hole);
            }
            Prim.RoundBox(m, at * Xf.Move(l * 0.5f - 0.022f, h, 0f), 0.022f, 0.008f, 0.03f, 0.4f, sw, 10);
            P3[] cord = MedCurve(new[] { new P3(-l * 0.5f, 0.012f, 0f), new P3(-l * 0.5f - 0.05f, 0.005f, 0.02f), new P3(-l * 0.5f - 0.04f, 0.005f, 0.11f),
                new P3(-l * 0.1f, 0.005f, 0.14f), new P3(l * 0.12f, 0.005f, 0.1f) }, 6);
            Prim.Tube(m, at, cord, new[] { 0.0045f }, 7, body.Darker(0.03f));
            Xf plug = at * Xf.Move(l * 0.12f + 0.018f, 0.013f, 0.095f) * Xf.RotY(20f);
            Prim.RoundBox(m, plug, 0.04f, 0.026f, 0.034f, 0.45f, body, 12);
            m.Surface = ItemSurface.Metal;
            foreach (float s in new[] { -1f, 1f })
                Prim.Rod(m, plug, new P3(0.018f, 0f, s * 0.0095f), new P3(0.036f, 0f, s * 0.0095f), 0.0022f, 8, Steel);
        }

        /// <summary>
        /// A populated circuit board: chips, capacitors, resistors, a pin header and traces: P w (0.12 m).
        /// Colours: board, traces and pads, chips.
        /// </summary>
        private static void ElecCircuitBoard(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.12f), 0.04f, 0.3f), k = w / 0.12f, d = w * 0.66f;
            Rgba pcb = a.C(0, "#2E7D32"), trace = a.C(1, "#C9A227"), chip = a.C(2, "#1C1C1C");
            const float t = 0.0016f;
            Xf at = Xf.RotY(-8f) * Xf.Scale(k);
            float W = 0.12f, D = W * 0.66f, y = t + 0.0002f;
            m.Surface = ItemSurface.Plain;
            PaperPlate(m, at, PaperRoundRect(W, D, 0.002f), 0f, t, pcb, pcb.Darker(0.25f));
            Rgba tr = Mix(pcb, trace, 0.55f);
            float[][] lines =
            {
                new[] { -0.05f, -0.03f, -0.02f, -0.03f, -0.01f, -0.02f }, new[] { -0.05f, 0.025f, -0.03f, 0.025f, -0.022f, 0.012f },
                new[] { 0.01f, -0.032f, 0.045f, -0.032f }, new[] { 0.02f, 0.03f, 0.05f, 0.03f, 0.052f, 0.012f },
                new[] { -0.004f, 0.018f, 0.012f, 0.018f, 0.02f, 0.008f, 0.04f, 0.008f }, new[] { -0.052f, 0f, -0.035f, 0f }
            };
            foreach (float[] l in lines)
                for (int i = 0; i + 3 < l.Length; i += 2)
                    ElecLine(m, at, l[i], l[i + 1], l[i + 2], l[i + 3], 0.0014f, y, tr);
            m.Surface = ItemSurface.Metal;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Prim.Disc(m, at * Xf.Move(sx * W * 0.44f, 0f, sz * D * 0.4f), 0.0032f, y, 12, P3.Up, trace);
                    Prim.Disc(m, at * Xf.Move(sx * W * 0.44f, 0f, sz * D * 0.4f), 0.0016f, y + 0.0001f, 10, P3.Up, Black);
                }
            void Ic(float x, float z, float cw, float cd, int pins)
            {
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, at * Xf.Move(x, t + 0.0018f, z), cw, 0.0026f, cd, chip);
                Prim.Disc(m, at * Xf.Move(x - cw * 0.35f, 0f, z - cd * 0.3f), Math.Min(cw, cd) * 0.08f, t + 0.0032f, 8, P3.Up, chip.Lighter(0.2f));
                m.Surface = ItemSurface.Metal;
                for (int i = 0; i < pins; i++)
                    foreach (float s in new[] { -1f, 1f })
                        Prim.Box(m, at * Xf.Move(x - cw * 0.42f + cw * 0.84f * (i + 0.5f) / pins, t + 0.0008f, z + s * (cd * 0.5f + 0.0012f)), cw * 0.42f / pins, 0.0012f, 0.0026f, Steel);
            }
            Ic(-0.012f, -0.006f, 0.034f, 0.026f, 8);
            Ic(0.03f, -0.018f, 0.016f, 0.01f, 4);
            Ic(0.032f, 0.02f, 0.014f, 0.01f, 3);
            Rgba[] caps = { new Rgba(0.18f, 0.32f, 0.55f), new Rgba(0.12f, 0.12f, 0.14f), new Rgba(0.18f, 0.32f, 0.55f) };
            float[] cx = { -0.045f, -0.035f, 0.05f }, cz = { -0.022f, 0.018f, -0.002f };
            for (int i = 0; i < 3; i++)
            {
                m.Surface = ItemSurface.Plain;
                Prim.Cylinder(m, at * Xf.Move(cx[i], t, cz[i]), 0.0042f, 0.009f + 0.002f * i, 12, caps[i]);
                m.Surface = ItemSurface.Metal;
                Prim.Disc(m, at * Xf.Move(cx[i], 0f, cz[i]), 0.0036f, t + 0.0092f + 0.002f * i, 10, P3.Up, Steel);
            }
            m.Surface = ItemSurface.Plain;
            Rgba body = new Rgba(0.85f, 0.76f, 0.58f);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.006f + i * 0.007f;
                Prim.Rod(m, at, new P3(-0.004f, t + 0.0015f, z + 0.012f), new P3(0.01f, t + 0.0015f, z + 0.012f), 0.0013f, 6, body);
                Prim.Box(m, at * Xf.Move(0.003f, t + 0.0015f, z + 0.012f), 0.0012f, 0.0029f, 0.0029f, new Rgba(0.7f, 0.2f, 0.15f));
            }
            Prim.Box(m, at * Xf.Move(-0.02f, t + 0.0013f, D * 0.41f), 0.028f, 0.0026f, 0.0045f, Black);
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 6; i++)
                Prim.Box(m, at * Xf.Move(-0.0315f + i * 0.0046f, t + 0.004f, D * 0.41f), 0.0009f, 0.006f, 0.0009f, trace);
        }

        // ---------------------------------------------------------------- household devices

        /// <summary>
        /// A bookshelf loudspeaker: wooden cabinet, black baffle, woofer and tweeter: P h (0.24 m).
        /// Colours: cabinet, cones and baffle, rings and tweeter.
        /// </summary>
        private static void ElecSpeaker(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.24f), 0.08f, 0.8f), w = h * 0.62f, d = h * 0.7f;
            Rgba cab = a.C(0, "#6D4C3D"), cone = a.C(1, "#2B2B2B"), trim = a.C(2, "#B8BCC2");
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, -0.002f), w, h, d - 0.004f, cab);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, d * 0.5f - 0.002f), w * 0.98f, h * 0.98f, 0.004f, cone.Lighter(0.06f));
            float fz = d * 0.5f + 0.009f, rw = w * 0.4f;
            var r = new[] { rw, rw, rw * 0.95f, rw * 0.86f, rw * 0.86f, rw * 0.32f, rw * 0.32f, rw * 0.2f, 0.0001f };
            var y = new[] { -0.009f, 0.003f, 0.006f, 0.003f, 0.003f, -0.008f, -0.008f, -0.004f, -0.0025f };
            var c = new[] { trim, trim, cone.Lighter(0.12f), cone.Lighter(0.12f), cone, cone, cone.Lighter(0.18f), cone.Lighter(0.18f), cone.Lighter(0.18f) };
            Prim.Lathe(m, Xf.Move(0f, h * 0.34f, fz) * Xf.RotX(90f), r, y, 24, cone, c, false, false);
            float rt = w * 0.14f;
            Prim.Lathe(m, Xf.Move(0f, h * 0.76f, d * 0.5f) * Xf.RotX(90f), new[] { rt, rt, rt * 0.62f, rt * 0.62f, rt * 0.4f, 0.0001f }, new[] { 0f, 0.003f, 0.003f, 0.003f, 0.007f, 0.008f }, 18, trim,
                new[] { trim, trim, trim, cone.Lighter(0.35f), cone.Lighter(0.35f), cone.Lighter(0.45f) }, false, false);
            Prim.Lathe(m, Xf.Move(w * 0.3f, h * 0.6f, d * 0.5f) * Xf.RotX(90f), new[] { w * 0.07f, w * 0.07f, w * 0.055f }, new[] { 0f, 0.002f, 0.002f }, 14, trim);
            Prim.Disc(m, Xf.Move(w * 0.3f, h * 0.6f, d * 0.5f) * Xf.RotX(90f), w * 0.055f, 0.0024f, 14, P3.Up, Black);
        }

        /// <summary>
        /// A twin-bell alarm clock on two feet: P s (scale, 1). Colours: body, face, bells and metal parts.
        /// </summary>
        private static void ElecAlarmClock(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.5f, 2f);
            Rgba body = a.C(0, "#C0392B"), face = a.C(1, "#F4F1E4"), metal = a.C(2, "#C9CDD2");
            float R = 0.048f * s, dep = 0.04f * s, cy = 0.014f * s + R;
            Xf ax = Xf.Move(0f, cy, 0f) * Xf.RotX(90f); // local +Y points to the front (+Z)
            m.Surface = ItemSurface.Painted;
            new Profile().At(R * 0.8f, -dep * 0.5f, body).At(R * 0.97f, -dep * 0.45f, body).At(R, -dep * 0.35f, body).At(R, dep * 0.32f, body)
                .Crease(metal).At(R * 1.03f, dep * 0.36f, metal).At(R * 1.02f, dep * 0.46f, metal).At(R * 0.92f, dep * 0.48f, metal)
                .Lathe(m, ax, 26, true, false);
            m.Surface = ItemSurface.Plain;
            Prim.Disc(m, ax, R * 0.92f, dep * 0.44f, 26, P3.Up, face);
            Rgba ink = new Rgba(0.12f, 0.12f, 0.14f);
            float fz = dep * 0.44f + 0.0004f;
            for (int i = 0; i < 12; i++)
            {
                Xf tick = Xf.Move(0f, cy, fz) * Xf.RotZ(i * 30f);
                PaperFrontDecal(m, tick, -0.0009f * s, R * (i % 3 == 0 ? 0.68f : 0.74f), 0.0009f * s, R * 0.84f, 0f, ink);
            }
            PaperFrontDecal(m, Xf.Move(0f, cy, fz + 0.0003f) * Xf.RotZ(60f), -0.0022f * s, -0.004f * s, 0.0022f * s, R * 0.48f, 0f, ink);
            PaperFrontDecal(m, Xf.Move(0f, cy, fz + 0.0005f) * Xf.RotZ(-55f), -0.0015f * s, -0.004f * s, 0.0015f * s, R * 0.72f, 0f, ink);
            Prim.Disc(m, Xf.Move(0f, cy, fz + 0.0007f) * Xf.RotX(90f), 0.003f * s, 0f, 10, P3.Up, metal);
            m.Surface = ItemSurface.Metal;
            float br = 0.024f * s;
            foreach (float sx in new[] { -1f, 1f })
            {
                float ang = sx * 40f * MathF.PI / 180f;
                Xf bell = Xf.Move(MathF.Sin(ang) * (R + 0.003f * s), cy + MathF.Cos(ang) * (R + 0.003f * s), -dep * 0.1f) * Xf.RotZ(-sx * 40f);
                Prim.Lathe(m, bell, new[] { br, br * 0.97f, br * 0.78f, br * 0.42f, 0.0001f }, new[] { 0f, br * 0.3f, br * 0.72f, br * 0.94f, br }, 18, metal);
                Prim.Sphere(m, bell * Xf.Move(0f, br + 0.002f * s, 0f), 0.003f * s, metal, 8);
                Prim.Rod(m, Xf.Identity, new P3(sx * R * 0.45f, cy - R * 0.8f, 0f), new P3(sx * R * 0.78f, 0.004f * s, 0f), 0.0026f * s, 8, metal);
                Prim.Sphere(m, Xf.Move(sx * R * 0.78f, 0.0045f * s, 0f), 0.0045f * s, metal, 8);
            }
            Prim.Rod(m, Xf.Identity, new P3(0f, cy + R, -dep * 0.1f), new P3(0f, cy + R + 0.016f * s, -dep * 0.1f), 0.0016f * s, 6, metal);
            Prim.Sphere(m, Xf.Move(0f, cy + R + 0.018f * s, -dep * 0.1f), 0.0042f * s, metal, 8);
        }

        /// <summary>
        /// A handheld game console lying flat: P w (0.16 m). Colours: body, screen, buttons.
        /// </summary>
        private static void ElecHandheldConsole(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.16f), 0.08f, 0.35f), d = w * 0.46f, t = w * 0.11f;
            Rgba body = a.C(0, "#4A6FA5"), screen = a.C(1, "#1C2833"), btn = a.C(2, "#2B2B2B");
            Xf at = Xf.RotY(-10f);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at * Xf.Move(0f, t * 0.5f, 0f), w * 0.5f, t * 0.5f, d * 0.5f, 0.45f, 0.42f, 24, body);
            float y = t + 0.0003f;
            PaperPlate(m, at, PaperRoundRect(w * 0.46f, d * 0.74f, 0.004f), t - 0.001f, 0.0013f, btn.Lighter(0.05f), btn);
            ElecScreenTop(m, at, -w * 0.19f, -d * 0.3f, w * 0.19f, d * 0.3f, y + 0.0002f, screen);
            m.Surface = ItemSurface.Plain;
            PaperPlate(m, at * Xf.Move(-w * 0.36f, 0f, -d * 0.04f), MedPlus(d * 0.36f, d * 0.12f), t - 0.002f, 0.0042f, btn, btn.Darker(0.2f));
            for (int i = 0; i < 4; i++)
            {
                float ang = i * MathF.PI * 0.5f;
                Prim.Cylinder(m, at * Xf.Move(w * 0.36f + MathF.Cos(ang) * d * 0.12f, t - 0.002f, -d * 0.04f + MathF.Sin(ang) * d * 0.12f), d * 0.055f, 0.0042f, 10, i % 2 == 0 ? btn : btn.Lighter(0.18f));
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.RoundBox(m, at * Xf.Move(s * w * 0.06f, y, d * 0.42f), w * 0.07f, 0.0025f, d * 0.06f, 0.5f, btn.Lighter(0.15f), 8);
                Prim.RoundBox(m, at * Xf.Move(s * w * 0.34f, t * 0.6f, -d * 0.48f), w * 0.2f, t * 0.45f, d * 0.08f, 0.5f, btn.Lighter(0.1f), 10);
            }
        }

        /// <summary>
        /// An open laptop: P w (0.33 m), open (lid angle in degrees, 105, 0..140). Colours: shell, screen, keys.
        /// </summary>
        private static void ElecLaptop(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.33f), 0.15f, 0.5f), k = w / 0.33f, d = 0.23f * k, t = 0.018f * k, open = Math.Clamp(a.P("open", 105f), 0f, 140f);
            Rgba shell = a.C(0, "#6B7077"), screen = a.C(1, "#1B2631"), keys = a.C(2, "#1C1C1C");
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, Xf.Move(0f, t * 0.5f, 0f), w, t, d, 0.18f, shell, 18);
            m.Surface = ItemSurface.Plain;
            float y = t + 0.0003f;
            PaperDecal(m, Xf.Identity, -w * 0.44f, -d * 0.4f, w * 0.44f, d * 0.08f, y, keys);
            Rgba cap = keys.Lighter(0.2f);
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 13; c++)
                {
                    float kw = w * 0.88f / 13f, kd = d * 0.48f / 5f;
                    float x0 = -w * 0.44f + c * kw, z0 = -d * 0.4f + r * kd;
                    if (r == 4 && c > 3 && c < 9)
                    {
                        if (c == 4) PaperDecal(m, Xf.Identity, x0 + kw * 0.12f, z0 + kd * 0.14f, x0 + kw * 4.88f, z0 + kd * 0.86f, y + 0.0002f, cap);
                        continue;
                    }
                    PaperDecal(m, Xf.Identity, x0 + kw * 0.12f, z0 + kd * 0.14f, x0 + kw * 0.88f, z0 + kd * 0.86f, y + 0.0002f, cap);
                }
            PaperDecal(m, Xf.Identity, -w * 0.15f, d * 0.16f, w * 0.15f, d * 0.43f, y, shell.Lighter(0.12f));
            // The lid, hinged at the back edge; its inner face (local −Y) carries the screen.
            Xf lid = Xf.Move(0f, t, -d * 0.5f) * Xf.RotX(-open);
            float lt = 0.006f * k;
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, lid * Xf.Move(0f, lt * 0.5f, d * 0.5f), w, lt, d, 0.3f, shell, 16);
            m.Surface = ItemSurface.Plain;
            float yi = -0.0003f;
            P3 down = new P3(0f, -1f, 0f);
            Prim.Quad(m, lid, new P3(-w * 0.48f, yi, d * 0.02f), new P3(w * 0.48f, yi, d * 0.02f), new P3(w * 0.48f, yi, d * 0.98f), new P3(-w * 0.48f, yi, d * 0.98f), down, Black);
            Prim.Quad(m, lid, new P3(-w * 0.45f, yi - 0.0003f, d * 0.06f), new P3(w * 0.45f, yi - 0.0003f, d * 0.06f), new P3(w * 0.45f, yi - 0.0003f, d * 0.92f), new P3(-w * 0.45f, yi - 0.0003f, d * 0.92f), down, screen);
            Rgba glare = screen.Lighter(0.12f);
            Prim.Quad(m, lid, new P3(-w * 0.05f, yi - 0.0005f, d * 0.92f), new P3(w * 0.12f, yi - 0.0005f, d * 0.92f), new P3(-w * 0.2f, yi - 0.0005f, d * 0.06f), new P3(-w * 0.37f, yi - 0.0005f, d * 0.06f), down, glare);
        }

        /// <summary>
        /// A television: P w (0.56 m); flag crt (a boxy tube set with knobs and rabbit ears instead of a flat
        /// panel on a foot). Colours: frame, screen, stand or knobs.
        /// </summary>
        private static void ElecTv(ItemMesh m, ShapeArgs a)
        {
            bool crt = a.Flag("crt");
            float w = Math.Clamp(a.P("w", crt ? 0.4f : 0.56f), 0.15f, 1.5f);
            Rgba frame = a.C(0, crt ? "#5E5A55" : "#1C1C1C"), screen = a.C(1, "#1B2631"), detail = a.C(2, crt ? "#C9CDD2" : "#4A4D52");
            if (crt)
            {
                float h = w * 0.82f, d = w * 0.85f;
                m.Surface = ItemSurface.Plain;
                Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.15f, frame, 18);
                Prim.RoundBox(m, Xf.Move(0f, h * 0.48f, -d * 0.55f), w * 0.7f, h * 0.7f, d * 0.3f, 0.4f, frame.Darker(0.1f), 14);
                Prim.Blob(m, Xf.Move(-w * 0.1f, h * 0.53f, d * 0.5f - 0.004f), w * 0.34f, h * 0.36f, 0.012f, 0.2f, 0.25f, 20, screen, u => u.X < -0.1f && u.Y > 0.2f ? screen.Lighter(0.12f) : screen);
                for (int i = 0; i < 2; i++)
                    ElecFaceLathe(m, Xf.Move(w * 0.37f, h * (0.68f - 0.2f * i), d * 0.5f - 0.002f), new[] { w * 0.045f, w * 0.045f, w * 0.038f }, new[] { 0f, 0.012f, 0.015f }, 14, detail);
                for (int i = 0; i < 5; i++)
                    PaperFrontDecal(m, Xf.Identity, w * 0.31f, h * (0.12f + 0.04f * i), w * 0.43f, h * (0.135f + 0.04f * i), d * 0.5f + 0.0005f, frame.Darker(0.35f));
                m.Surface = ItemSurface.Metal;
                foreach (float sx in new[] { -1f, 1f })
                    Prim.Rod(m, Xf.Identity, new P3(0f, h, -d * 0.1f), new P3(sx * w * 0.32f, h + w * 0.55f, -d * 0.15f), 0.003f, 6, detail);
                Prim.Sphere(m, Xf.Move(0f, h + 0.004f, -d * 0.1f), 0.012f, frame.Darker(0.3f), 10);
                return;
            }
            float ph = w * 0.58f, pd = 0.032f, foot = ph * 0.2f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, 0.006f, 0f), w * 0.42f, 0.012f, w * 0.2f, 0.4f, detail, 14);
            Prim.Box(m, Xf.Move(0f, foot * 0.5f + 0.01f, -0.004f), w * 0.07f, foot, 0.022f, detail);
            Prim.RoundBox(m, Xf.Move(0f, foot + ph * 0.5f, 0f), w, ph, pd, 0.12f, frame, 16);
            ElecScreenFront(m, Xf.Identity, -w * 0.475f, foot + ph * 0.06f, w * 0.475f, foot + ph * 0.95f, pd * 0.5f + 0.0004f, screen);
            Prim.Disc(m, Xf.Move(w * 0.44f, foot + ph * 0.03f, pd * 0.5f + 0.0004f) * Xf.RotX(90f), 0.003f, 0f, 8, P3.Up, new Rgba(0.85f, 0.2f, 0.15f));
        }

        /// <summary>
        /// A fuse: P type (0 = glass cartridge lying on its side, 1 = automotive blade standing on its legs).
        /// Colours: glass or plastic body, element wire, end caps or legs.
        /// </summary>
        private static void ElecFuse(ItemMesh m, ShapeArgs a)
        {
            bool blade = a.P("type", 0f) > 0.5f;
            Rgba body = a.C(0, blade ? "#E74C3C" : "#E4EEF0"), wire = a.C(1, "#7F8C8D"), metal = a.C(2, "#C9CDD2");
            if (blade)
            {
                const float w = 0.019f, h = 0.012f, d = 0.0052f, leg = 0.0085f;
                m.Surface = ItemSurface.Metal;
                foreach (float s in new[] { -1f, 1f })
                    Prim.Box(m, Xf.Move(s * w * 0.25f, leg * 0.5f, 0f), w * 0.26f, leg, d * 0.12f, metal);
                m.Surface = ItemSurface.Plain;
                Prim.RoundBox(m, Xf.Move(0f, leg + h * 0.4f, 0f), w * 0.86f, h * 0.8f, d * 0.8f, 0.3f, body, 12);
                Prim.RoundBox(m, Xf.Move(0f, leg + h * 0.85f, 0f), w, h * 0.3f, d, 0.4f, body.Darker(0.08f), 12);
                PaperFrontDecal(m, Xf.Identity, -w * 0.22f, leg + h * 0.2f, w * 0.22f, leg + h * 0.55f, d * 0.4f + 0.0003f, metal.Lighter(0.2f));
                return;
            }
            const float l = 0.032f, r = 0.0032f;
            Xf ax = Xf.Move(-l * 0.5f, r, 0f) * Xf.RotZ(-90f); // local +Y along +X
            m.Surface = ItemSurface.Plain;
            Prim.Rod(m, ax, new P3(0f, l * 0.18f, 0f), new P3(0f, l * 0.82f, 0f), 0.00045f, 5, wire);
            Prim.Sphere(m, ax * Xf.Move(0f, l * 0.5f, 0f), 0.0009f, wire, 6);
            m.Surface = ItemSurface.Metal;
            foreach (float y0 in new[] { 0f, l * 0.8f })
                Prim.Lathe(m, ax * Xf.Move(0f, y0, 0f), new[] { r * 0.9f, r, r, r * 0.9f }, new[] { 0f, 0.0006f, l * 0.2f - 0.0006f, l * 0.2f }, 14, metal);
            m.Surface = ItemSurface.Glass;
            Prim.Lathe(m, ax, new[] { r * 0.88f, r * 0.88f }, new[] { l * 0.19f, l * 0.81f }, 14, body, null, false, false);
        }

        /// <summary>
        /// A plug-in segment timer: a body with a front dial ringed by setting tabs and a pointer knob, plug pins
        /// at the back: P s (scale, 1). Colours: body, dial, set tabs and pointer.
        /// </summary>
        private static void ElecTimer(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.5f, 2.5f), w = 0.066f * s, h = 0.072f * s, d = 0.045f * s, rd = 0.027f * s;
            Rgba body = a.C(0, "#F2F2F0"), dial = a.C(1, "#D6DBDF"), mark = a.C(2, "#E67E22");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.4f, body, 18);
            float cy = h * 0.52f, fz = d * 0.5f - 0.002f * s;
            ElecFaceLathe(m, Xf.Move(0f, cy, fz), new[] { rd * 1.02f, rd * 1.02f, rd * 0.96f }, new[] { 0f, 0.004f * s, 0.005f * s }, 28, dial);
            for (int i = 0; i < 24; i++)
            {
                float ang = i * 15f;
                bool set = (i >= 3 && i <= 8) || (i >= 15 && i <= 17);
                Xf tab = Xf.Move(0f, cy, fz + 0.005f * s) * Xf.RotZ(ang) * Xf.Move(0f, rd * 0.84f, set ? 0.0005f * s : 0.0022f * s);
                Prim.Box(m, tab, 0.0028f * s, rd * 0.26f, 0.003f * s, set ? mark : dial.Darker(0.18f));
            }
            ElecFaceLathe(m, Xf.Move(0f, cy, fz + 0.005f * s), new[] { rd * 0.42f, rd * 0.42f, rd * 0.38f }, new[] { 0f, 0.008f * s, 0.009f * s }, 18, body.Darker(0.04f));
            Prim.Extrude(m, Xf.Move(0f, cy, fz + 0.0145f * s), new[] { -rd * 0.08f, -rd * 0.1f, rd * 0.08f, -rd * 0.1f, 0f, rd * 0.4f }, 0.0012f * s, mark, mark);
            m.Surface = ItemSurface.Metal;
            foreach (float sx in new[] { -1f, 1f })
                Prim.Rod(m, Xf.Identity, new P3(sx * 0.0095f * s, cy, -d * 0.5f), new P3(sx * 0.0095f * s, cy, -d * 0.5f - 0.017f * s), 0.0022f * s, 8, Steel);
        }

        /// <summary>
        /// An indoor "rabbit ears" aerial: a domed base, a UHF loop and two telescopic rods: P h (0.36 m).
        /// Colours: base and cable, loop, rods.
        /// </summary>
        private static void ElecAntenna(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.36f), 0.1f, 1.2f), k = h / 0.36f;
            Rgba bas = a.C(0, "#2B2B2B"), loop = a.C(1, "#7F8C8D"), rod = a.C(2, "#C9CDD2");
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, Xf.Identity, new[] { 0.058f * k, 0.059f * k, 0.05f * k, 0.032f * k, 0.012f * k, 0.0001f }, new[] { 0f, 0.006f * k, 0.026f * k, 0.039f * k, 0.044f * k, 0.045f * k }, 22, bas);
            Prim.Torus(m, Xf.Move(0f, 0.075f * k, 0.008f * k) * Xf.RotX(90f), 0.03f * k, 0.0028f * k, 20, 6, loop);
            Prim.Box(m, Xf.Move(0f, 0.05f * k, 0.008f * k), 0.008f * k, 0.012f * k, 0.008f * k, loop);
            m.Surface = ItemSurface.Metal;
            P3 knuckle = new P3(0f, 0.048f * k, -0.012f * k);
            Prim.Sphere(m, Xf.Move(knuckle), 0.008f * k, bas.Lighter(0.2f), 10);
            float len = h - 0.05f * k;
            foreach (float sx in new[] { -1f, 1f })
            {
                P3 dir = new P3(sx * MathF.Sin(0.5f), MathF.Cos(0.5f), -0.08f).Normalized(P3.Up);
                P3 p1 = knuckle + dir * (len * 0.4f), p2 = knuckle + dir * (len * 0.72f), p3 = knuckle + dir * len;
                Prim.Rod(m, Xf.Identity, knuckle, p1, 0.0034f * k, 8, rod);
                Prim.Rod(m, Xf.Identity, p1, p2, 0.0026f * k, 8, rod);
                Prim.Rod(m, Xf.Identity, p2, p3, 0.0019f * k, 8, rod);
                Prim.Sphere(m, Xf.Move(p3), 0.0042f * k, rod, 8);
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(0f, 0.01f * k, -0.05f * k), new P3(0.02f * k, 0.004f * k, -0.09f * k), new P3(0.08f * k, 0.004f * k, -0.11f * k), new P3(0.13f * k, 0.004f * k, -0.09f * k) }, 5),
                new[] { 0.003f * k }, 6, bas);
        }

        /// <summary>
        /// A portable solar panel lying flat: P w (0.5 m), cols (6), rows (4). Colours: cells, backsheet grid,
        /// frame.
        /// </summary>
        private static void ElecSolarPanel(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.5f), 0.12f, 2f), d = w * 0.68f, t = Math.Min(0.035f, w * 0.05f);
            int nx = (int)Math.Clamp(a.P("cols", 6f), 2f, 10f), nz = (int)Math.Clamp(a.P("rows", 4f), 2f, 8f);
            Rgba cell = a.C(0, "#1F3A6B"), grid = a.C(1, "#D6DCE4"), frame = a.C(2, "#B8BCC2");
            Xf at = Xf.RotY(-10f);
            float fw = w * 0.025f;
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, at * Xf.Move(0f, t * 0.45f, 0f), w - fw, t * 0.9f, d - fw, grid);
            m.Surface = ItemSurface.Metal;
            foreach (float s in new[] { -1f, 1f })
            {
                Prim.Box(m, at * Xf.Move(0f, t * 0.5f, s * (d - fw) * 0.5f), w, t, fw, frame);
                Prim.Box(m, at * Xf.Move(s * (w - fw) * 0.5f, t * 0.5f, 0f), fw, t, d - fw, frame);
            }
            float iw = w - fw * 2.4f, id = d - fw * 2.4f, cw = iw / nx, cd = id / nz, y = t * 0.9f + 0.0003f;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x0 = -iw * 0.5f + i * cw, z0 = -id * 0.5f + j * cd;
                    m.Surface = ItemSurface.Plain;
                    PaperDecal(m, at, x0 + cw * 0.04f, z0 + cd * 0.04f, x0 + cw * 0.96f, z0 + cd * 0.96f, y, (i + j) % 2 == 0 ? cell : cell.Lighter(0.04f));
                    m.Surface = ItemSurface.Metal;
                    foreach (float f in new[] { 0.33f, 0.67f })
                        PaperDecal(m, at, x0 + cw * f - cw * 0.012f, z0 + cd * 0.04f, x0 + cw * f + cw * 0.012f, z0 + cd * 0.96f, y + 0.0002f, grid.Darker(0.1f));
                }
            m.Surface = ItemSurface.Rubber;
            P3[] cable = MedCurve(new[] { new P3(-w * 0.5f, 0.004f, -d * 0.3f), new P3(-w * 0.58f, 0.004f, -d * 0.22f), new P3(-w * 0.6f, 0.004f, 0f), new P3(-w * 0.55f, 0.004f, d * 0.15f) }, 5);
            Prim.Tube(m, at, cable, new[] { 0.0035f }, 6, Black);
            Prim.RoundBox(m, at * Xf.Move(-w * 0.55f, 0.006f, d * 0.18f), 0.014f, 0.012f, 0.03f, 0.4f, Black, 10);
        }

        /// <summary>
        /// A hair dryer standing on its handle, nozzle towards +X: P s (scale, 1). Colours: body, rear intake
        /// grille and cord, switch and nozzle ring.
        /// </summary>
        private static void ElecHairDryer(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.5f, 2f);
            Rgba body = a.C(0, "#3F5F8C"), grille = a.C(1, "#2B2B2B"), detail = a.C(2, "#C9CDD2");
            float by = 0.15f * s;
            Xf bx = Xf.Move(-0.07f * s, by, 0f) * Xf.RotZ(-90f); // local +Y along +X
            m.Surface = ItemSurface.Plain;
            new Profile().At(0.04f * s, 0f, body).At(0.044f * s, 0.008f * s, body).At(0.045f * s, 0.05f * s, body).At(0.04f * s, 0.1f * s, body)
                .At(0.03f * s, 0.125f * s, body).Crease(detail).At(0.031f * s, 0.13f * s, detail).At(0.026f * s, 0.165f * s, detail).At(0.027f * s, 0.17f * s, detail)
                .Crease(grille).At(0.02f * s, 0.17f * s, grille).At(0.0001f, 0.165f * s, grille)
                .Lathe(m, bx, 22, false, false);
            var rr = new List<float>();
            var ry = new List<float>();
            var rc = new List<Rgba>();
            for (int i = 0; i <= 5; i++)
            {
                float r = 0.04f * s * (1f - i / 5.5f);
                if (i > 0)
                {
                    rr.Add(r);
                    ry.Add(-0.001f * s);
                    rc.Add(i % 2 == 0 ? grille.Lighter(0.25f) : grille);
                }
                rr.Add(r);
                ry.Add(-0.001f * s);
                rc.Add(i % 2 == 0 ? grille : grille.Lighter(0.25f));
            }
            rr.Add(0.0001f);
            ry.Add(-0.001f * s);
            rc.Add(grille);
            rr.Reverse();
            ry.Reverse();
            rc.Reverse();
            Prim.Lathe(m, bx, rr.ToArray(), ry.ToArray(), 22, grille, rc.ToArray(), false, false);
            Prim.Blob(m, Xf.Move(-0.012f * s, by * 0.5f, 0f) * Xf.RotZ(14f), 0.019f * s, by * 0.5f, 0.017f * s, 0.6f, 0.7f, 16, body);
            Prim.RoundBox(m, Xf.Move(-0.006f * s, by * 0.62f, 0.016f * s) * Xf.RotZ(14f), 0.009f * s, 0.024f * s, 0.006f * s, 0.5f, detail, 10);
            m.Surface = ItemSurface.Rubber;
            Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(-0.03f * s, 0.01f * s, 0f), new P3(-0.06f * s, 0.004f * s, 0.03f * s), new P3(-0.05f * s, 0.004f * s, 0.09f * s), new P3(0.0f, 0.004f * s, 0.12f * s) }, 5),
                new[] { 0.004f * s }, 6, grille);
        }

        /// <summary>
        /// An electric foil shaver standing upright: P h (0.15 m). Colours: body, accent (grip and button),
        /// foil.
        /// </summary>
        private static void ElecElectricRazor(ItemMesh m, ShapeArgs a)
        {
            float h = Math.Clamp(a.P("h", 0.15f), 0.08f, 0.25f), k = h / 0.15f;
            Rgba body = a.C(0, "#2B2B2B"), accent = a.C(1, "#2E86C1"), foil = a.C(2, "#C9CDD2");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.36f, 0f), 0.05f * k, h * 0.72f, 0.036f * k, 0.6f, body, 18);
            Prim.Lathe(m, Xf.Identity, new[] { 0.024f * k, 0.03f * k, 0.033f * k, 0.033f * k }, new[] { h * 0.64f, h * 0.7f, h * 0.76f, h * 0.8f }, 18, body.Lighter(0.08f), null, false, true);
            Prim.RoundBox(m, Xf.Move(0f, h * 0.78f, 0f), 0.066f * k, h * 0.07f, 0.04f * k, 0.5f, body.Lighter(0.08f), 16);
            m.Surface = ItemSurface.Rubber;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.24f, 0.016f * k), 0.034f * k, h * 0.3f, 0.008f * k, 0.6f, accent, 12);
            m.Surface = ItemSurface.Plain;
            ElecFaceLathe(m, Xf.Move(0f, h * 0.53f, 0.0175f * k), new[] { 0.007f * k, 0.007f * k, 0.006f * k }, new[] { 0f, 0.002f * k, 0.0026f * k }, 14, accent.Lighter(0.2f));
            m.Surface = ItemSurface.Metal;
            foreach (float sz in new[] { -1f, 1f })
                Prim.Blob(m, Xf.Move(0f, h * 0.84f, sz * 0.0085f * k), 0.031f * k, 0.016f * k, 0.0078f * k, 0.8f, 0.25f, 16, foil, u => u.Y > 0.2f ? foil.Lighter(0.15f) : foil);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, Xf.Move(0f, h * 0.84f, 0f), 0.028f * k, 0.013f * k, 0.002f * k, 0.6f, 0.3f, 12, body.Lighter(0.2f));
        }

        // ---------------------------------------------------------------- media

        /// <summary>
        /// An audio cassette standing on its long edge, face to +Z: P w (0.1 m). Colours: shell, label, label stripe.
        /// </summary>
        private static void ElecCassette(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.1f), 0.05f, 0.3f), k = w / 0.1f, h = 0.063f * k, d = 0.012f * k;
            Rgba shell = a.C(0, "#2B2B2B"), label = a.C(1, "#F1E6C8"), stripe = a.C(2, "#C0392B");
            m.Surface = ItemSurface.Plain;
            Prim.Extrude(m, Xf.Move(0f, h * 0.5f, 0f), PaperRoundRect(w, h, 0.003f * k), d, shell, shell.Lighter(0.1f));
            Prim.Extrude(m, Xf.Move(0f, 0f, d * 0.5f), new[] { -w * 0.32f, 0f, w * 0.32f, 0f, w * 0.27f, h * 0.2f, -w * 0.27f, h * 0.2f }, 0.0016f * k, shell.Lighter(0.1f), shell.Lighter(0.05f));
            float fz = d * 0.5f + 0.0003f;
            PaperFrontDecal(m, Xf.Identity, -w * 0.44f, h * 0.26f, w * 0.44f, h * 0.93f, fz, label);
            PaperFrontDecal(m, Xf.Identity, -w * 0.44f, h * 0.74f, w * 0.44f, h * 0.82f, fz + 0.0002f, stripe);
            PaperFrontDecal(m, Xf.Identity, -w * 0.36f, h * 0.86f, w * 0.1f, h * 0.875f, fz + 0.0002f, label.Darker(0.4f));
            PaperFrontDecal(m, Xf.Identity, -w * 0.3f, h * 0.37f, w * 0.3f, h * 0.63f, fz + 0.0002f, shell.Lighter(0.05f));
            Rgba tape = new Rgba(0.24f, 0.17f, 0.13f);
            Prim.Disc(m, Xf.Move(-w * 0.17f, h * 0.5f, fz + 0.0004f) * Xf.RotX(90f), h * 0.12f, 0f, 18, P3.Up, tape);
            Prim.Disc(m, Xf.Move(w * 0.17f, h * 0.5f, fz + 0.0004f) * Xf.RotX(90f), h * 0.08f, 0f, 18, P3.Up, tape);
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim.Disc(m, Xf.Move(sx * w * 0.17f, h * 0.5f, fz + 0.0006f) * Xf.RotX(90f), h * 0.06f, 0f, 12, P3.Up, White);
                Prim.Disc(m, Xf.Move(sx * w * 0.17f, h * 0.5f, fz + 0.0008f) * Xf.RotX(90f), h * 0.03f, 0f, 8, P3.Up, shell);
            }
            m.Surface = ItemSurface.Metal;
            foreach (float x in new[] { -0.45f, 0.45f })
                Prim.Disc(m, Xf.Move(x * w, h * 0.12f, fz) * Xf.RotX(90f), 0.0018f * k, 0f, 8, P3.Up, Steel);
        }

        /// <summary>
        /// An optical disc lying flat, data side up with an iridescent sheen: P r (0.06 m). Colours: silver,
        /// sheen tint, clear hub.
        /// </summary>
        private static void ElecDisc(ItemMesh m, ShapeArgs a)
        {
            float r = Math.Clamp(a.P("r", 0.06f), 0.02f, 0.15f), k = r / 0.06f;
            Rgba silver = a.C(0, "#C9CDD2"), sheen = a.C(1, "#B9A7E8"), hub = a.C(2, "#E8ECEE");
            const float t = 0.0012f;
            const int segs = 48;
            float[] radii = { 0.0075f * k, 0.011f * k, 0.017f * k, 0.022f * k, r * 0.55f, r * 0.8f, r };
            Rgba Paint(int ring, float ang)
            {
                if (ring <= 1) return hub;
                if (ring == 2) return hub.Darker(0.12f);
                float rf = (radii[ring] - radii[3]) / (r - radii[3]);
                float lobe = MathF.Pow(Math.Max(0f, MathF.Sin(2f * ang + 0.7f)), 2f);
                Rgba rainbow = Mix(sheen, MedHue(0.5f + 0.3f * rf + 0.08f * MathF.Sin(ang * 2f), 0.45f, 0.95f), 0.5f);
                return Mix(silver, rainbow, lobe * 0.85f);
            }
            m.Surface = ItemSurface.Metal;
            int first = m.VertexCount;
            for (int i = 0; i < radii.Length; i++)
                for (int j = 0; j <= segs; j++)
                {
                    float ang = j * MathF.PI * 2f / segs;
                    m.Vertex(new P3(radii[i] * MathF.Cos(ang), t, radii[i] * MathF.Sin(ang)), P3.Up, Paint(i, ang));
                }
            for (int i = 0; i + 1 < radii.Length; i++)
                for (int j = 0; j < segs; j++)
                {
                    int q = first + i * (segs + 1) + j;
                    m.Quad(q, q + 1, q + segs + 2, q + segs + 1);
                }
            Prim.Lathe(m, Xf.Identity, new[] { radii[0], radii[0], radii[0], r, r, r }, new[] { t, 0f, 0f, 0f, 0f, t }, segs, silver.Darker(0.1f), null, false, false);
        }

        /// <summary>
        /// A video cassette standing on its long edge, window to +Z, label strips on the front and top: P w (0.187 m).
        /// Colours: shell, label, window.
        /// </summary>
        private static void ElecVideoTape(ItemMesh m, ShapeArgs a)
        {
            float w = Math.Clamp(a.P("w", 0.187f), 0.08f, 0.3f), k = w / 0.187f, h = 0.103f * k, d = 0.025f * k;
            Rgba shell = a.C(0, "#1C1C1C"), label = a.C(1, "#F2F0EA"), window = a.C(2, "#4A4E54");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.08f, shell, 14);
            float fz = d * 0.5f + 0.0003f;
            PaperFrontDecal(m, Xf.Identity, -w * 0.2f, h * 0.36f, w * 0.2f, h * 0.66f, fz, window);
            Rgba tape = new Rgba(0.2f, 0.14f, 0.11f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim.Disc(m, Xf.Move(sx * w * 0.1f, h * 0.51f, fz + 0.0002f) * Xf.RotX(90f), h * (sx < 0f ? 0.12f : 0.09f), 0f, 18, P3.Up, tape);
                Prim.Disc(m, Xf.Move(sx * w * 0.1f, h * 0.51f, fz + 0.0004f) * Xf.RotX(90f), h * 0.045f, 0f, 12, P3.Up, White);
            }
            PaperFrontDecal(m, Xf.Identity, -w * 0.44f, h * 0.76f, w * 0.44f, h * 0.93f, fz, label);
            PaperFrontDecal(m, Xf.Identity, -w * 0.4f, h * 0.835f, w * 0.15f, h * 0.85f, fz + 0.0002f, label.Darker(0.45f));
            for (int i = 0; i < 6; i++)
                foreach (float sx in new[] { -1f, 1f })
                {
                    float x = sx * w * (0.3f + 0.025f * i);
                    PaperFrontDecal(m, Xf.Identity, x - w * 0.004f, h * 0.2f, x + w * 0.004f, h * 0.62f, fz, shell.Lighter(0.12f));
                }
            PaperDecal(m, Xf.Identity, -w * 0.42f, -d * 0.3f, w * 0.42f, d * 0.3f, h + 0.0003f, label);
        }

        // ---------------------------------------------------------------- lights and small power

        /// <summary>
        /// A headlamp: an elastic band loop with the lamp on its front: P s (scale, 1). Colours: strap, lamp housing,
        /// lens.
        /// </summary>
        private static void ElecHeadlamp(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.5f, 2f);
            Rgba strap = a.C(0, "#E67E22"), housing = a.C(1, "#3A3A3A"), lens = a.C(2, "#FFF4C2");
            float bw = 0.024f * s, rx = 0.075f * s, rz = 0.062f * s;
            var loop = new List<P3>();
            for (int i = 0; i < 32; i++)
            {
                float ang = i * MathF.PI * 2f / 32f;
                loop.Add(new P3(rx * MathF.Cos(ang), bw * 0.5f, rz * MathF.Sin(ang) - 0.012f * s));
            }
            m.Surface = ItemSurface.Fabric;
            PaperStrip(m, Xf.Identity, loop.ToArray(), P3.Up, bw, 0.0025f * s, strap, strap.Darker(0.25f), strap.Darker(0.1f), true,
                i => i % 4 == 0 ? strap.Darker(0.12f) : strap);
            float fz = rz - 0.012f * s;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, bw * 0.58f, fz + 0.012f * s), 0.052f * s, 0.034f * s, 0.022f * s, 0.5f, housing, 16);
            Xf lx = Xf.Move(-0.006f * s, bw * 0.58f, fz + 0.022f * s);
            ElecFaceLathe(m, lx, new[] { 0.014f * s, 0.014f * s, 0.012f * s }, new[] { 0f, 0.003f * s, 0.004f * s }, 18, housing.Lighter(0.25f));
            ElecFaceLathe(m, lx * Xf.Move(0f, 0f, 0.004f * s), new[] { 0.0115f * s, 0.008f * s, 0.0035f * s, 0.0001f }, new[] { 0f, 0.0004f * s, 0.0007f * s, 0.0008f * s }, 18, lens,
                new[] { lens.Darker(0.15f), lens, lens.Lighter(0.6f), White });
            ElecFaceLathe(m, Xf.Move(0.017f * s, bw * 0.58f, fz + 0.022f * s), new[] { 0.004f * s, 0.004f * s }, new[] { 0f, 0.002f * s }, 10, new Rgba(0.8f, 0.15f, 0.12f));
            Prim.RoundBox(m, Xf.Move(0.006f * s, bw * 0.58f + 0.017f * s, fz + 0.012f * s), 0.014f * s, 0.004f * s, 0.01f * s, 0.5f, strap, 8);
        }

        /// <summary>
        /// A smoke alarm lying face up: P r (0.065 m). Colours: body, vents, test LED.
        /// </summary>
        private static void ElecSmokeDetector(ItemMesh m, ShapeArgs a)
        {
            float r = Math.Clamp(a.P("r", 0.065f), 0.03f, 0.15f), h = r * 0.5f;
            Rgba body = a.C(0, "#F2F2F0"), vents = a.C(1, "#9FA6AD"), led = a.C(2, "#C0392B");
            m.Surface = ItemSurface.Plain;
            var p = new Profile().At(r * 0.96f, 0f, body).At(r, h * 0.12f, body).At(r, h * 0.42f, body).At(r * 0.94f, h * 0.56f, body);
            for (int i = 0; i < 5; i++)
            {
                float rr = r * (0.9f - 0.08f * i), y = h * (0.62f + 0.04f * i);
                Rgba c = i % 2 == 0 ? vents : body;
                p.Crease(c).At(rr, y, c);
            }
            p.Crease(body).At(r * 0.5f, h * 0.82f, body).At(0.0001f, h * 0.84f, body);
            p.Lathe(m, Xf.Identity, 28, true, false);
            for (int i = 0; i < 20; i++)
                Prim.Box(m, Xf.RotY(i * 18f) * Xf.Move(r * 1.001f, h * 0.27f, 0f), 0.002f, h * 0.26f, r * 0.12f, vents.Darker(0.3f));
            Prim.Cylinder(m, Xf.Move(0f, h * 0.82f, 0f), r * 0.26f, h * 0.12f, 18, body.Darker(0.05f));
            Prim.Disc(m, Xf.Move(r * 0.36f, 0f, r * 0.1f), r * 0.045f, h * 0.84f + 0.0003f, 10, P3.Up, led);
        }

        /// <summary>
        /// A power bank lying flat with charge LEDs and ports: P l (0.14 m). Colours: body, end band, LEDs.
        /// </summary>
        private static void ElecPowerBank(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.14f), 0.06f, 0.25f), w = l * 0.48f, t = l * 0.16f;
            Rgba body = a.C(0, "#2B2B2B"), band = a.C(1, "#5DADE2"), led = a.C(2, "#3FA9F5");
            Xf at = Xf.RotY(-22f);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(-l * 0.07f, t * 0.5f, 0f), l * 0.86f, t, w, 0.45f, body, 18);
            Prim.RoundBox(m, at * Xf.Move(l * 0.42f, t * 0.5f, 0f), l * 0.16f, t * 1.02f, w * 1.02f, 0.45f, band, 14);
            for (int i = 0; i < 4; i++)
                Prim.Disc(m, at * Xf.Move(l * (0.12f + 0.045f * i), 0f, -w * 0.28f), l * 0.012f, t + 0.0003f, 8, P3.Up, i < 3 ? led : body.Lighter(0.25f));
            Prim.Cylinder(m, at * Xf.Move(l * 0.05f, t - 0.0015f, -w * 0.28f), l * 0.022f, 0.0025f, 10, body.Lighter(0.2f));
            foreach (float z in new[] { -w * 0.18f, w * 0.18f })
                Prim.Box(m, at * Xf.Move(l * 0.5f + 0.0002f, t * 0.5f, z), 0.002f, t * 0.32f, w * 0.26f, Black);
        }

        /// <summary>
        /// A fluorescent tube lying on its side: P l (0.45 m), r (0.016 m). Colours: tube, end caps, pins.
        /// </summary>
        private static void ElecLightTube(ItemMesh m, ShapeArgs a)
        {
            float l = Math.Clamp(a.P("l", 0.45f), 0.15f, 1.6f), r = Math.Clamp(a.P("r", 0.016f), 0.004f, 0.03f);
            Rgba tube = a.C(0, "#F4F6F2"), cap = a.C(1, "#9AA0A6"), pins = a.C(2, "#B08D57");
            Xf ax = Xf.RotY(-32f) * Xf.Move(-l * 0.5f, r * 1.05f, 0f) * Xf.RotZ(-90f); // local +Y along the tube
            float ce = Math.Max(0.02f, r * 1.8f);
            Rgba burn = tube.Darker(0.25f);
            m.Surface = ItemSurface.Plain;
            new Profile().At(r, ce, burn).At(r, ce + 0.012f, burn.Lighter(0.4f)).At(r, ce + 0.03f, tube).At(r, l - ce - 0.03f, tube).At(r, l - ce - 0.012f, burn.Lighter(0.4f)).At(r, l - ce, burn).Lathe(m, ax, 16, false, false);
            m.Surface = ItemSurface.Metal;
            foreach (float y0 in new[] { 0f, l - ce })
            {
                Prim.Lathe(m, ax * Xf.Move(0f, y0, 0f), new[] { r * 1.0f, r * 1.08f, r * 1.08f, r * 1.0f }, new[] { 0f, 0.002f, ce - 0.002f, ce }, 16, cap);
                float py = y0 < 0.001f ? 0f : l, dir = y0 < 0.001f ? -1f : 1f;
                foreach (float sx in new[] { -1f, 1f })
                    Prim.Rod(m, ax, new P3(sx * r * 0.45f, py, 0f), new P3(sx * r * 0.45f, py + dir * 0.007f, 0f), 0.0011f, 6, pins);
            }
        }

        /// <summary>
        /// A small electric motor on a mounting foot: finned can, end bell, shaft with a pinion gear and two leads:
        /// P s (scale, 1). Colours: can, end bell, gear.
        /// </summary>
        private static void ElecMotorSmall(ItemMesh m, ShapeArgs a)
        {
            float s = Math.Clamp(a.P("s", 1f), 0.4f, 4f);
            Rgba can = a.C(0, "#AEB4BA"), bell = a.C(1, "#2B2B2B"), gear = a.C(2, "#C9A227");
            float R = 0.028f * s, cy = R + 0.004f * s;
            Xf ax = Xf.Move(-0.045f * s, cy, 0f) * Xf.RotZ(-90f); // local +Y along +X
            m.Surface = ItemSurface.Plain;
            new Profile().At(0.0001f, 0f, bell).At(R * 0.6f, 0.001f * s, bell).At(R * 0.9f, 0.005f * s, bell).At(R * 0.93f, 0.016f * s, bell)
                .Lathe(m, ax, 22, false, false);
            m.Surface = ItemSurface.Metal;
            var p = new Profile().At(R * 0.95f, 0.016f * s, can);
            for (int i = 0; i < 6; i++)
            {
                float y = (0.02f + 0.009f * i) * s;
                p.At(R, y, can).At(R, y + 0.004f * s, can).At(R * 0.95f, y + 0.0055f * s, can.Darker(0.15f)).At(R * 0.95f, y + 0.0085f * s, can.Darker(0.15f));
            }
            p.At(R * 0.97f, 0.075f * s, can).Crease(can.Darker(0.1f)).At(R * 0.9f, 0.08f * s, can.Darker(0.1f)).At(R * 0.4f, 0.082f * s, can.Darker(0.1f))
                .At(R * 0.35f, 0.088f * s, can.Darker(0.1f)).At(0.0001f, 0.089f * s, can.Darker(0.1f));
            p.Lathe(m, ax, 22, false, false);
            Prim.Rod(m, ax, new P3(0f, 0.086f * s, 0f), new P3(0f, 0.112f * s, 0f), 0.0028f * s, 8, Steel);
            var teeth = new List<float>();
            for (int i = 0; i < 24; i++)
            {
                float ang = i * MathF.PI * 2f / 24f, rr = (i % 2 == 0 ? 0.011f : 0.0085f) * s;
                teeth.Add(rr * MathF.Cos(ang));
                teeth.Add(rr * MathF.Sin(ang));
            }
            Prim.Extrude(m, Xf.Move(0.058f * s, cy, 0f) * Xf.RotY(90f), teeth.ToArray(), 0.007f * s, gear, gear.Darker(0.15f));
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, 0.002f * s, 0f), 0.07f * s, 0.004f * s, 0.064f * s, can.Darker(0.35f));
            foreach (float x in new[] { -0.02f, 0.02f })
                Prim.Box(m, Xf.Move(x * s, cy * 0.4f, 0f), 0.008f * s, cy * 0.8f, R * 1.6f, can.Darker(0.35f));
            m.Surface = ItemSurface.Rubber;
            Rgba[] leads = { new Rgba(0.78f, 0.2f, 0.17f), new Rgba(0.12f, 0.12f, 0.13f) };
            for (int i = 0; i < 2; i++)
            {
                float z = (i == 0 ? 0.008f : -0.008f) * s;
                Prim.Tube(m, Xf.Identity, MedCurve(new[] { new P3(-0.045f * s, cy + 0.006f * s, z), new P3(-0.062f * s, cy, z * 1.5f), new P3(-0.075f * s, 0.003f * s, z * 3f), new P3(-0.1f * s, 0.0025f * s, z * 5f) }, 5),
                    new[] { 0.0022f * s }, 6, leads[i]);
            }
        }
    }
}
