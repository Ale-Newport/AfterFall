using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Amusements, music, vending and gym pieces set down at a settlement (<c>FurnitureRules.Amusement</c>,
    /// <c>Instrument</c>, <c>Stage</c>, <c>Screen</c>, <c>Fitness</c>, and cold or plain storage): arcade cabinets, a pinball
    /// table, a jukebox, drums, speaker cabinets and a guitar amplifier, a microphone on its stand, a film projector,
    /// vending machines, a multi-gym and a folding mat. Real sizes in metres (P w, d, h), standing on y = 0, centred, the
    /// front towards +Z.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterAmusements()
        {
            const string g = "furniture";
            Add(g, "arcade_cabinet", ItemPose.Upright, ArcadeCabinet);
            Add(g, "pinball_table", ItemPose.Upright, PinballTable);
            Add(g, "jukebox", ItemPose.Upright, Jukebox);
            Add(g, "drum", ItemPose.Upright, Drum);
            Add(g, "speaker_cabinet", ItemPose.Upright, SpeakerCabinet);
            Add(g, "stage_microphone", ItemPose.Upright, StageMicrophone);
            Add(g, "film_projector", ItemPose.Upright, FilmProjector);
            Add(g, "vending_machine", ItemPose.Upright, VendingMachine);
            Add(g, "multi_gym", ItemPose.Upright, MultiGym);
            Add(g, "gym_mat", ItemPose.Upright, GymMat);
        }

        /// <summary>
        /// An upright arcade cabinet: side panels cut to the cabinet's profile, a lit marquee across the top, a screen set
        /// back at a slant, a control panel jutting out at waist height with two joysticks and their buttons for two players,
        /// a coin door below and a diagonal band of colour down the sides.
        /// </summary>
        private static void ArcadeCabinet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.66f), d = a.P("d", 0.82f), h = a.P("h", 1.8f);
            Rgba body = a.C(0, "#1E1E24"), art = a.C(1, "#E8A020");
            float f = d * 0.5f, b = -d * 0.5f, inner = w - 0.05f;
            float knee = h * 0.48f, panel = h * 0.53f, screenTop = h * 0.81f, marquee = h * 0.84f;
            // The sides, cut to the profile (z, y): a kick at the foot, the control panel's shelf, the screen's slant, the marquee.
            float[] profile =
            {
                b, 0f, f - 0.08f, 0f, f - 0.08f, knee, f, panel - 0.03f, f, panel + 0.03f, f - 0.2f, panel + 0.06f,
                f - 0.34f, screenTop, f - 0.18f, marquee, f - 0.18f, h, b, h,
            };
            m.Surface = ItemSurface.Painted;
            foreach (float s in Sides)
                Prim.Extrude(m, Xf.Move(s * (w * 0.5f - 0.0125f), 0f, 0f) * Xf.RotY(-90f), profile, 0.025f, body, body.Darker(0.15f));
            // The carcass between them: below the panel, and behind the screen up to the top.
            Prim.Box(m, Xf.Move(0f, knee * 0.5f, (b + f - 0.08f) * 0.5f), inner, knee, f - 0.08f - b, body.Darker(0.08f));
            Prim.Box(m, Xf.Move(0f, (knee + h) * 0.5f, (b + f - 0.34f) * 0.5f), inner, h - knee, f - 0.34f - b, body.Darker(0.08f));
            Prim.Box(m, Xf.Move(0f, (knee + panel) * 0.5f, f - 0.06f), inner, panel - knee, 0.1f, body.Darker(0.08f));
            // The control panel, tilted up towards the screen, with a joystick or two and round buttons.
            Xf deck = Xf.Move(0f, panel, f - 0.1f) * Xf.RotX(11f);
            Prim.Box(m, deck, inner, 0.06f, 0.21f, body);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, deck * Xf.Move(0f, 0.031f, 0f), inner - 0.02f, 0.003f, 0.19f, art.Darker(0.35f));
            Rgba red = Hx("#D8282A"), ball = Hx("#E83A2A");
            Rgba[] caps = { Hx("#E83A2A"), Hx("#F2C830"), Hx("#3A8AE8"), Hx("#3AC85A"), Hx("#F2F2F2"), Hx("#E87A2A") };
            float[] sticks = { -inner * 0.36f, inner * 0.1f };
            foreach (float sx in sticks)
            {
                m.Surface = ItemSurface.Metal;
                Prim.Cylinder(m, deck * Xf.Move(sx, 0.03f, 0.02f), 0.006f, 0.06f, 8, Hx("#2A2A2C"));
                m.Surface = ItemSurface.Plain;
                Prim.Sphere(m, deck * Xf.Move(sx, 0.095f, 0.02f), 0.021f, ball, 12);
                for (int i = 0; i < 3; i++)
                    Prim.Cylinder(m, deck * Xf.Move(sx + 0.08f + i * 0.045f, 0.03f, 0.01f), 0.015f, 0.012f, 12, caps[(i + (sx < 0f ? 0 : 3)) % caps.Length]);
            }
            // The screen, set back at the slant between the panel and the marquee, a picture of blocks on it.
            float sz0 = f - 0.2f, sy0 = panel + 0.06f, sz1 = f - 0.34f, sy1 = screenTop;
            float len = MathF.Sqrt((sz1 - sz0) * (sz1 - sz0) + (sy1 - sy0) * (sy1 - sy0));
            float lean = MathF.Atan2(sz0 - sz1, sy1 - sy0) * 180f / MathF.PI;
            Xf screen = Xf.Move(0f, (sy0 + sy1) * 0.5f, (sz0 + sz1) * 0.5f) * Xf.RotX(-lean);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, screen * Xf.Move(0f, 0f, -0.03f), inner, len, 0.06f, Hx("#101012"));
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, screen * Xf.Move(0f, 0f, 0.002f), inner * 0.78f, len * 0.78f, 0.004f, Hx("#14284A"));
            m.Surface = ItemSurface.Plain;
            Rgba[] blocks = { Hx("#E8E040"), Hx("#E84A8A"), Hx("#4AE8E0"), Hx("#7AE84A") };
            for (int i = 0; i < 9; i++)
            {
                float bx = -inner * 0.3f + (i * 37 % 7) * inner * 0.1f, by = -len * 0.3f + (i * 23 % 6) * len * 0.11f;
                Prim.Box(m, screen * Xf.Move(bx, by, 0.006f), 0.03f, 0.03f, 0.003f, blocks[i % blocks.Length]);
            }
            // The marquee: a lit panel of the cabinet's colour with a dark band of lettering across it.
            Prim.Box(m, Xf.Move(0f, (marquee + h) * 0.5f, f - 0.26f), inner, h - marquee, 0.16f, body);
            Prim.Box(m, Xf.Move(0f, (marquee + h) * 0.5f, f - 0.178f), inner - 0.03f, (h - marquee) * 0.72f, 0.006f, art.Lighter(0.35f));
            for (int i = 0; i < 6; i++)
                Prim.Box(m, Xf.Move(-inner * 0.3f + i * inner * 0.12f, (marquee + h) * 0.5f, f - 0.173f), inner * 0.08f, (h - marquee) * 0.3f, 0.004f, art.Darker(0.5f));
            // The coin door: two lit slots and a lock, over a kick plate.
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, knee * 0.56f, f - 0.075f), 0.28f, 0.32f, 0.012f, Hx("#3A3A3E"));
            m.Surface = ItemSurface.Plain;
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * 0.06f, knee * 0.6f, f - 0.066f), 0.04f, 0.06f, 0.006f, red);
            Prim.Cylinder(m, Xf.Move(0f, knee * 0.42f, f - 0.07f) * Xf.RotX(90f), 0.01f, 0.01f, 8, Hx("#C8CCD0"));
            Prim.Box(m, Xf.Move(0f, 0.05f, f - 0.075f), inner, 0.1f, 0.01f, Hx("#2A2A2C"));
            // The side art, on the outside of each side panel.
            m.Surface = ItemSurface.Painted;
            foreach (float s in Sides)
                Prim.Box(m, Xf.Move(s * (w * 0.5f + 0.001f), knee * 1.05f, -0.06f) * Xf.RotX(35f), 0.004f, 0.12f, d * 0.95f, art);
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A pinball table: a long cabinet on four chrome legs, its glass top sloping down towards the player over a bright
        /// playfield (bumpers, rails and two flippers), a coin door and a plunger at the front, flipper buttons on the sides,
        /// and an upright backbox with a lit backglass and a score display at the back. P w, d (the length), h (the backbox).
        /// </summary>
        private static void PinballTable(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.74f), d = a.P("d", 1.4f), h = a.P("h", 1.9f);
            Rgba body = a.C(0, "#2A3A8A"), trim = a.C(1, "#C8CCD0"), glow = a.C(2, "#F0B030");
            float f = d * 0.5f, b = -d * 0.5f, cab = 0.26f;
            float frontTop = h * 0.47f, backTop = h * 0.53f, box = 0.17f;
            float tilt = MathF.Atan2(backTop - frontTop, d) * 180f / MathF.PI, slope = (backTop - frontTop) / d;
            float Under(float z) => (frontTop + backTop) * 0.5f - z * slope - cab;
            Xf top = Xf.Move(0f, (frontTop + backTop) * 0.5f, 0f) * Xf.RotX(tilt);
            // The legs, with levelling feet.
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides)
                foreach (float z in new[] { f - 0.07f, b + box + 0.04f })
                {
                    float y = Under(z) + 0.01f;
                    Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.045f), y * 0.5f, z), 0.05f, y, 0.05f, trim);
                    Prim.Cylinder(m, Xf.Move(s * (w * 0.5f - 0.045f), 0f, z), 0.025f, 0.02f, 10, Hx("#2A2A2C"));
                }
            // The cabinet with chrome side rails, and the playfield under its glass.
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, top * Xf.Move(0f, -cab * 0.5f, 0f), w, cab, d, body);
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides) Prim.Box(m, top * Xf.Move(s * (w * 0.5f - 0.015f), 0.02f, 0f), 0.03f, 0.04f, d, trim);
            Prim.Box(m, top * Xf.Move(0f, 0.02f, f - 0.03f), w, 0.04f, 0.06f, trim.Darker(0.15f));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, top * Xf.Move(0f, 0.002f, 0f), w - 0.06f, 0.004f, d - 0.06f, Hx("#E8D8A0"));
            Prim.Box(m, top * Xf.Move(0f, 0.005f, -d * 0.12f), w * 0.6f, 0.002f, d * 0.4f, glow.Darker(0.1f));
            foreach ((float x, float z) in new[] { (-0.12f, -0.38f), (0.1f, -0.42f), (0f, -0.26f) })
            {
                Prim.Cylinder(m, top * Xf.Move(x * w / 0.74f, 0.004f, z * d / 1.4f), 0.04f, 0.035f, 14, Hx("#F2F2EE"), Hx("#D8282A"));
            }
            foreach (float s in Sides)
            {
                // Flippers near the front, angled in, and the lanes' rails feeding them.
                Prim.Box(m, top * Xf.Move(s * 0.08f, 0.012f, f - 0.24f) * Xf.RotY(s * 28f), 0.11f, 0.018f, 0.026f, Hx("#F2F2EE"));
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, top * Xf.Move(s * (w * 0.33f), 0.015f, f - 0.38f) * Xf.RotY(-s * 20f), 0.012f, 0.025f, 0.3f, trim);
                m.Surface = ItemSurface.Plain;
            }
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, top * Xf.Move(0f, 0.042f, 0f), w - 0.05f, 0.004f, d - 0.08f, Hx("#D8E8EE"));
            // The front: a coin door, a plunger at the right and a flipper button on each side.
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, top * Xf.Move(0f, -cab * 0.5f, f + 0.006f), 0.26f, 0.16f, 0.012f, Hx("#3A3A3E"));
            m.Surface = ItemSurface.Plain;
            foreach (float s in Sides) Prim.Box(m, top * Xf.Move(s * 0.05f, -cab * 0.45f, f + 0.014f), 0.035f, 0.05f, 0.005f, Hx("#D8282A"));
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, top, new P3(w * 0.32f, -0.07f, f), new P3(w * 0.32f, -0.07f, f + 0.06f), 0.007f, 8, trim);
            Prim.Sphere(m, top * Xf.Move(w * 0.32f, -0.07f, f + 0.07f), 0.016f, Hx("#D8282A"), 10);
            foreach (float s in Sides)
                Prim.Cylinder(m, top * Xf.Move(s * w * 0.5f, -0.06f, f - 0.12f) * Xf.RotZ(-90f * s), 0.013f, 0.012f, 10, Hx("#F2F2EE"));
            // The backbox on the back of the cabinet: a lit backglass and a score display under it.
            m.Surface = ItemSurface.Painted;
            float by0 = backTop - 0.06f;
            Prim.Box(m, Xf.Move(0f, (by0 + h) * 0.5f, b + box * 0.5f), w, h - by0, box, body);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, h - 0.01f, b + box * 0.5f), w + 0.01f, 0.02f, box + 0.01f, trim);
            m.Surface = ItemSurface.Plain;
            float face = b + box + 0.003f, glassH = (h - by0) * 0.58f, glassY = h - 0.04f - glassH * 0.5f;
            Prim.Box(m, Xf.Move(0f, glassY, face), w - 0.08f, glassH, 0.006f, glow.Lighter(0.2f));
            for (int i = 0; i < 5; i++)
                Prim.Box(m, Xf.Move(0f, glassY - glassH * 0.3f + i * glassH * 0.15f, face + 0.004f), (w - 0.2f) * (0.5f + (i % 2) * 0.4f), 0.03f, 0.003f,
                    i % 2 == 0 ? body.Lighter(0.3f) : Hx("#E84A8A"));
            Prim.Box(m, Xf.Move(0f, by0 + 0.12f, face), w * 0.6f, 0.08f, 0.006f, Hx("#141414"));
            for (int i = 0; i < 7; i++)
                Prim.Box(m, Xf.Move(-w * 0.24f + i * w * 0.08f, by0 + 0.12f, face + 0.004f), 0.03f, 0.05f, 0.003f, Hx("#F08A20"));
        }

        /// <summary>
        /// A jukebox: a wooden cabinet with a rounded top, lit tubes following the arch down its front edges, a window onto
        /// the record and its arm, a strip of selection buttons and a speaker grille of chrome bars below. P w, d, h.
        /// </summary>
        private static void Jukebox(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.85f), d = a.P("d", 0.62f), h = a.P("h", 1.5f);
            Rgba body = a.C(0, "#7A2A1E"), glow = a.C(1, "#F0A030");
            float f = d * 0.5f, r = w * 0.5f, yc = h - r;
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, Xf.Move(0f, yc * 0.5f, 0f), w, yc, d, body);
            // The arch: a half drum along Z, its lower half hidden in the cabinet, its face set back a finger's width.
            Prim.Cylinder(m, Xf.Move(0f, yc, -f + 0.01f) * Xf.RotX(90f), r, d - 0.02f, 32, body.Darker(0.05f));
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, 0.04f, 0.01f), w + 0.02f, 0.08f, d + 0.02f, Hx("#1E1A18"));
            // Lit tubes: one up each front edge and over the arch, an inner one over the window.
            m.Surface = ItemSurface.Plain;
            foreach ((float rad, float low, Rgba c) in new[] { (r - 0.035f, 0.12f, glow), (r - 0.11f, yc - 0.08f, Hx("#E84A3A")) })
            {
                var path = new System.Collections.Generic.List<P3> { new P3(rad, low, f + 0.012f) };
                for (int i = 0; i <= 16; i++)
                {
                    float ang = MathF.PI * i / 16f;
                    path.Add(new P3(MathF.Cos(ang) * rad, yc + MathF.Sin(ang) * rad, f + 0.012f));
                }
                path.Add(new P3(-rad, low, f + 0.012f));
                var radius = new float[path.Count];
                for (int i = 0; i < radius.Length; i++) radius[i] = 0.022f;
                Prim.Tube(m, Xf.Identity, path.ToArray(), radius, 10, c);
            }
            // The window: dark glass with a gold record and its arm seen through it.
            m.Surface = ItemSurface.Glass;
            Prim.Box(m, Xf.Move(0f, yc + 0.02f, f - 0.005f), w - 0.34f, r * 0.75f, 0.012f, Hx("#20242A"));
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, yc + 0.02f, f + 0.002f) * Xf.RotX(90f), 0.12f, 0.004f, 24, Hx("#C8A048"));
            Prim.Cylinder(m, Xf.Move(0f, yc + 0.02f, f + 0.006f) * Xf.RotX(90f), 0.03f, 0.004f, 12, Hx("#2A2A2C"));
            Prim.Box(m, Xf.Move(0.1f, yc + 0.08f, f + 0.006f) * Xf.RotZ(30f), 0.012f, 0.16f, 0.006f, Hx("#D8DCE0"));
            // The selection strip, tilted up, a row of cream keys on chrome.
            Xf strip = Xf.Move(0f, yc - 0.2f, f + 0.02f) * Xf.RotX(-25f);
            Prim.Box(m, strip, w - 0.2f, 0.1f, 0.05f, Hx("#D8DCE0"));
            m.Surface = ItemSurface.Plain;
            for (int i = 0; i < 10; i++)
                Prim.Box(m, strip * Xf.Move(-(w - 0.3f) * 0.5f + i * (w - 0.3f) / 9f, 0f, 0.027f), 0.035f, 0.05f, 0.008f, i % 2 == 0 ? Hx("#F2ECD8") : Hx("#E8D8B0"));
            // The speaker grille: a dark cloth behind chrome bars, framed by chrome strips up the front edges.
            float gy0 = 0.14f, gy1 = yc - 0.32f;
            m.Surface = ItemSurface.Fabric;
            Prim.Box(m, Xf.Move(0f, (gy0 + gy1) * 0.5f, f + 0.003f), w - 0.2f, gy1 - gy0, 0.006f, Hx("#2A1E18"));
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 9; i++)
                Prim.Box(m, Xf.Move(-(w - 0.26f) * 0.5f + i * (w - 0.26f) / 8f, (gy0 + gy1) * 0.5f, f + 0.012f), 0.014f, gy1 - gy0, 0.012f, Hx("#D8DCE0"));
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.03f), (0.08f + yc) * 0.5f, f + 0.004f), 0.03f, yc - 0.08f, 0.01f, Hx("#C8CCD0"));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A drum. P kind: 0 a bass drum on its side, its front head towards +Z with a round port, on two spurs, a foot
        /// pedal and its beater at the back; 1 a snare drum on a three-legged stand; 2 a floor tom on three legs. P w, d, h.
        /// </summary>
        private static void Drum(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.55f), h = a.P("h", 0.6f);
            int kind = (int)a.P("kind", 0f);
            Rgba shell = a.C(0, "#8A1E2A"), chrome = a.C(1, "#D8DCE0"), head = Hx("#F2EFE6");
            if (kind == 0)
            {
                float r = Math.Min(w, h) * 0.45f, pedal = 0.18f, z0 = -d * 0.5f + pedal + 0.02f;
                float depth = Math.Min(d * 0.55f, d * 0.5f - z0 - 0.03f), yc = r + 0.04f;
                m.Surface = ItemSurface.Painted;
                Prim.Cylinder(m, Xf.Move(0f, yc, z0) * Xf.RotX(90f), r, depth, 28, shell, head);
                m.Surface = ItemSurface.Matte;
                Prim.Disc(m, Xf.Move(r * 0.35f, yc - r * 0.35f, z0 + depth) * Xf.RotX(90f), 0.05f, 0.002f, 16, new P3(0, 1, 0), Hx("#1A1A1C"));
                m.Surface = ItemSurface.Metal;
                foreach (float z in new[] { z0, z0 + depth })
                    Prim.Torus(m, Xf.Move(0f, yc, z) * Xf.RotX(90f), r + 0.006f, 0.012f, 28, 8, chrome);
                for (int i = 0; i < 8; i++)
                {
                    float ang = (i + 0.5f) * MathF.PI / 4f, x = MathF.Cos(ang) * (r + 0.01f), y = yc + MathF.Sin(ang) * (r + 0.01f);
                    Prim.Box(m, Xf.Move(x, y, z0 + depth * 0.5f) * Xf.RotZ(ang * 180f / MathF.PI), 0.016f, 0.024f, depth * 0.35f, chrome);
                }
                // Two spurs splayed to the floor at the front, and the pedal with its beater at the back.
                foreach (float s in Sides)
                {
                    Prim.Rod(m, Xf.Identity, new P3(s * r * 0.85f, yc - r * 0.4f, z0 + depth - 0.06f), new P3(s * (r + 0.02f), 0.02f, z0 + depth + 0.01f), 0.008f, 8, chrome);
                    m.Surface = ItemSurface.Rubber;
                    Prim.Sphere(m, Xf.Move(s * (r + 0.02f), 0.02f, z0 + depth + 0.01f), 0.016f, Hx("#1A1A1C"), 8);
                    m.Surface = ItemSurface.Metal;
                }
                Prim.Box(m, Xf.Move(0f, 0.012f, z0 - pedal * 0.5f), 0.12f, 0.024f, pedal, Hx("#4A4A4E"));
                Prim.Box(m, Xf.Move(0f, 0.045f, z0 - pedal * 0.45f) * Xf.RotX(-12f), 0.08f, 0.012f, pedal * 0.8f, chrome);
                foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(s * 0.05f, 0.02f, z0 - 0.02f), new P3(s * 0.05f, 0.24f, z0 - 0.02f), 0.007f, 8, chrome);
                Prim.Rod(m, Xf.Identity, new P3(0f, 0.22f, z0 - 0.03f), new P3(0f, yc - 0.02f, z0 - 0.04f), 0.006f, 8, chrome);
                m.Surface = ItemSurface.Fabric;
                Prim.Sphere(m, Xf.Move(0f, yc - 0.02f, z0 - 0.04f), 0.028f, Hx("#E8E2D0"), 10);
            }
            else
            {
                bool snare = kind == 1;
                float r = Math.Min(w, d) * (snare ? 0.4f : 0.42f), depth = snare ? 0.14f : Math.Min(0.4f, h * 0.6f), y0 = h - depth;
                m.Surface = ItemSurface.Painted;
                Prim.Cylinder(m, Xf.Move(0f, y0, 0f), r, depth, 28, shell, head);
                m.Surface = ItemSurface.Metal;
                foreach (float y in new[] { y0, h })
                    Prim.Torus(m, Xf.Move(0f, y, 0f), r + 0.006f, 0.011f, 28, 8, chrome);
                for (int i = 0; i < 8; i++)
                {
                    float ang = (i + 0.5f) * MathF.PI / 4f;
                    Prim.Box(m, Xf.Move(MathF.Cos(ang) * (r + 0.01f), y0 + depth * 0.5f, MathF.Sin(ang) * (r + 0.01f)) * Xf.RotY(-ang * 180f / MathF.PI),
                        0.02f, Math.Min(0.06f, depth * 0.4f), 0.016f, chrome);
                }
                if (snare)
                {
                    // A stand: a post on three legs, three arms cradling the drum, and the snare's throw-off lever.
                    Prim.Cylinder(m, Xf.Move(0f, 0.08f, 0f), 0.011f, y0 - 0.1f, 8, chrome);
                    for (int i = 0; i < 3; i++)
                    {
                        float ang = i * MathF.PI * 2f / 3f + 0.5f, cx = MathF.Cos(ang), cz = MathF.Sin(ang);
                        Prim.Rod(m, Xf.Identity, new P3(0f, 0.22f, 0f), new P3(cx * r * 1.05f, 0.01f, cz * r * 1.05f), 0.008f, 8, chrome);
                        Prim.Rod(m, Xf.Identity, new P3(0f, y0 - 0.04f, 0f), new P3(cx * r * 0.8f, y0 - 0.005f, cz * r * 0.8f), 0.006f, 8, chrome);
                    }
                    Prim.Box(m, Xf.Move(r + 0.025f, y0 + depth * 0.5f, 0f), 0.025f, 0.05f, 0.03f, chrome.Darker(0.15f));
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float ang = i * MathF.PI * 2f / 3f + 0.3f, cx = MathF.Cos(ang), cz = MathF.Sin(ang);
                        Prim.Box(m, Xf.Move(cx * (r + 0.02f), h - 0.09f, cz * (r + 0.02f)) * Xf.RotY(-ang * 180f / MathF.PI), 0.03f, 0.05f, 0.03f, chrome);
                        Prim.Rod(m, Xf.Identity, new P3(cx * (r + 0.035f), h - 0.07f, cz * (r + 0.035f)), new P3(cx * (r + 0.05f), 0.015f, cz * (r + 0.05f)), 0.008f, 8, chrome);
                        m.Surface = ItemSurface.Rubber;
                        Prim.Sphere(m, Xf.Move(cx * (r + 0.05f), 0.015f, cz * (r + 0.05f)), 0.015f, Hx("#1A1A1C"), 8);
                        m.Surface = ItemSurface.Metal;
                    }
                }
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A loudspeaker driver facing +Z at (x, y, z): its cone, a rubber surround and a dust cap.</summary>
        private static void Driver(ItemMesh m, float x, float y, float z, float r, Rgba cone)
        {
            Xf at = Xf.Move(x, y, z) * Xf.RotX(90f);
            m.Surface = ItemSurface.Matte;
            Prim.Disc(m, at, r, 0.002f, 24, new P3(0, 1, 0), cone);
            m.Surface = ItemSurface.Rubber;
            Prim.Torus(m, at, r * 0.9f, r * 0.08f, 24, 6, cone.Darker(0.3f));
            m.Surface = ItemSurface.Matte;
            Prim.Ellipsoid(m, at, r * 0.28f, r * 0.12f, r * 0.28f, cone.Lighter(0.15f), 12);
        }

        /// <summary>
        /// A speaker cabinet or a guitar amplifier: a box with its drivers at the front. P kind: 0 a black stage speaker, two
        /// woofers and a horn behind a steel mesh, steel corners and a handle on each side; 1 a wooden cabinet on rubber feet
        /// with a cloth grille in a frame over a woofer and a tweeter; 2 a combo amplifier, a strip of knobs and a red lamp
        /// along its top front, a cloth grille below and a strap handle on top. P w, d, h.
        /// </summary>
        private static void SpeakerCabinet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.45f), h = a.P("h", 1.0f);
            int kind = (int)a.P("kind", 0f);
            Rgba body = a.C(0, "#1E1E20"), trim = a.C(1, "#8A9098");
            float f = d * 0.5f;
            m.Surface = kind == 1 ? ItemSurface.Wood : ItemSurface.Leather;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, body);
            if (kind == 0)
            {
                // Two woofers and a horn, a steel mesh over them, steel corners and side handles.
                float woofer = Math.Min(w * 0.38f, h * 0.2f);
                foreach (float y in new[] { h * 0.24f, h * 0.55f }) Driver(m, 0f, y, f, woofer, Hx("#2A2A2C"));
                m.Surface = ItemSurface.Matte;
                Prim.Box(m, Xf.Move(0f, h * 0.83f, f + 0.002f), w * 0.6f, h * 0.14f, 0.004f, Hx("#3A3A3C"));
                Prim.Box(m, Xf.Move(0f, h * 0.83f, f + 0.004f), w * 0.3f, h * 0.05f, 0.004f, Hx("#0E0E10"));
                m.Surface = ItemSurface.Metal;
                for (int i = 0; i < 14; i++)
                    Prim.Box(m, Xf.Move(0f, 0.04f + i * (h - 0.08f) / 13f, f + 0.012f), w - 0.06f, 0.004f, 0.004f, trim.Darker(0.2f));
                foreach (float sx in Sides)
                    foreach (float sy in new[] { 0.02f, h - 0.02f })
                        foreach (float sz in new[] { f - 0.02f, -f + 0.02f })
                            Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.02f), sy, sz), 0.05f, 0.05f, 0.05f, trim);
                foreach (float sx in Sides)
                {
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f + 0.004f), h * 0.6f, 0f), 0.008f, 0.08f, 0.16f, trim.Darker(0.1f));
                    Prim.Box(m, Xf.Move(sx * (w * 0.5f + 0.012f), h * 0.6f, 0f), 0.014f, 0.025f, 0.12f, Hx("#1A1A1C"));
                }
            }
            else if (kind == 1)
            {
                // A woofer and a tweeter under a cloth grille in a wooden frame, on rubber feet.
                Driver(m, 0f, h * 0.36f, f, Math.Min(w * 0.36f, h * 0.24f), Hx("#2A2A2C"));
                Driver(m, 0f, h * 0.76f, f, Math.Min(w * 0.12f, h * 0.07f), Hx("#C8CCD0"));
                m.Surface = ItemSurface.Fabric;
                Prim.Box(m, Xf.Move(0f, h * 0.52f, f + 0.03f), w - 0.06f, h - 0.1f, 0.006f, trim);
                m.Surface = ItemSurface.Wood;
                foreach (float sx in Sides) Prim.Box(m, Xf.Move(sx * (w * 0.5f - 0.02f), h * 0.52f, f + 0.02f), 0.025f, h - 0.08f, 0.03f, body.Lighter(0.1f));
                foreach (float sy in new[] { 0.035f, h - 0.035f }) Prim.Box(m, Xf.Move(0f, sy, f + 0.02f), w - 0.02f, 0.03f, 0.03f, body.Lighter(0.1f));
                m.Surface = ItemSurface.Rubber;
                foreach (float sx in Sides) foreach (float sz in Sides) Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.05f), -0.01f, sz * (f - 0.05f)), 0.02f, 0.012f, 8, Hx("#1A1A1C"));
            }
            else
            {
                // A combo amplifier: a control panel of knobs and a red lamp, a cloth grille, piping and a strap handle.
                float panel = Math.Min(0.1f, h * 0.18f);
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(0f, h - panel * 0.5f - 0.02f, f + 0.002f), w - 0.06f, panel, 0.006f, Hx("#2A2A2C"));
                for (int i = 0; i < 6; i++)
                    Prim.Cylinder(m, Xf.Move(-w * 0.32f + i * w * 0.1f, h - panel * 0.5f - 0.02f, f + 0.005f) * Xf.RotX(90f), 0.013f, 0.02f, 12, trim.Lighter(0.3f));
                m.Surface = ItemSurface.Plain;
                Prim.Cylinder(m, Xf.Move(w * 0.36f, h - panel * 0.5f - 0.02f, f + 0.005f) * Xf.RotX(90f), 0.011f, 0.01f, 10, Hx("#E8282A"));
                Driver(m, 0f, (h - panel) * 0.48f, f - 0.03f, Math.Min(w * 0.3f, h * 0.3f), Hx("#2A2A2C"));
                m.Surface = ItemSurface.Fabric;
                Prim.Box(m, Xf.Move(0f, (h - panel) * 0.48f, f + 0.002f), w - 0.06f, h - panel - 0.1f, 0.006f, trim);
                m.Surface = ItemSurface.Leather;
                Prim.Box(m, Xf.Move(0f, h + 0.012f, 0f), w * 0.4f, 0.02f, 0.04f, Hx("#1A1A1C"));
                foreach (float s in Sides) Prim.Box(m, Xf.Move(s * w * 0.18f, h + 0.008f, 0f), 0.03f, 0.016f, 0.05f, trim.Darker(0.2f));
                m.Surface = ItemSurface.Rubber;
                foreach (float sx in Sides) foreach (float sz in Sides) Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.05f), -0.01f, sz * (f - 0.05f)), 0.02f, 0.012f, 8, Hx("#1A1A1C"));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A microphone on its stand: a round weighted base, a pole with a clutch, a short boom leaning towards the singer and
        /// the microphone in its clip, its cable coiled at the foot. P w, d, h.
        /// </summary>
        private static void StageMicrophone(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.32f), d = a.P("d", 0.45f), h = a.P("h", 1.6f);
            Rgba metal = a.C(0, "#2A2A2C"), mesh = a.C(1, "#B8BCC0");
            float baseR = Math.Min(w, d) * 0.45f, clutch = h * 0.58f, top = h - 0.2f;
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, 0f, -0.04f), baseR, 0.025f, 24, metal);
            Prim.Cylinder(m, Xf.Move(0f, 0.025f, -0.04f), 0.014f, clutch - 0.025f, 10, metal);
            Prim.Cylinder(m, Xf.Move(0f, clutch - 0.02f, -0.04f), 0.02f, 0.04f, 10, metal.Lighter(0.2f));
            Prim.Cylinder(m, Xf.Move(0f, clutch, -0.04f), 0.009f, top - clutch, 10, mesh.Darker(0.1f));
            // The boom and the microphone, leaning forward and up.
            var end = new P3(0f, h - 0.1f, d * 0.5f - 0.12f);
            Prim.Rod(m, Xf.Identity, new P3(0f, top, -0.04f), end, 0.007f, 8, metal);
            var dir = new P3(0f, 0.35f, 1f).Normalized(new P3(0f, 0f, 1f));
            var tip = new P3(end.X, end.Y + dir.Y * 0.14f, end.Z + dir.Z * 0.1f);
            Prim.Rod(m, Xf.Identity, end, tip, 0.016f, 12, Hx("#1A1A1C"));
            Prim.Sphere(m, Xf.Move(tip.X, tip.Y, tip.Z), 0.028f, mesh, 12);
            Prim.Box(m, Xf.Move(end.X, end.Y + 0.01f, end.Z + 0.02f), 0.03f, 0.03f, 0.03f, metal.Lighter(0.1f));
            // The cable, down the pole and coiled on the floor beside the base.
            m.Surface = ItemSurface.Rubber;
            Prim.Torus(m, Xf.Move(0f, 0.008f, 0.12f) * Xf.Scale(1f, 1f, 0.6f), 0.07f, 0.006f, 20, 6, Hx("#141414"));
            Prim.Torus(m, Xf.Move(0.01f, 0.018f, 0.12f) * Xf.Scale(1f, 1f, 0.6f), 0.06f, 0.006f, 20, 6, Hx("#141414"));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A film projector on a folding stand: three legs under a small platform, the projector's body with its lens towards
        /// +Z and a vented lamp housing at the side, two arms rising front and back with a spoked reel on each. P w, d, h.
        /// </summary>
        private static void FilmProjector(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.5f), d = a.P("d", 0.6f), h = a.P("h", 1.4f);
            Rgba body = a.C(0, "#4A4E56"), trim = a.C(1, "#C8CCD0");
            float deck = h * 0.6f, bh = h * 0.17f, reelR = Math.Min(d * 0.22f, h * 0.09f);
            // The stand: three legs splayed out, a platform on top.
            m.Surface = ItemSurface.Metal;
            for (int i = 0; i < 3; i++)
            {
                float ang = i * MathF.PI * 2f / 3f + MathF.PI * 0.5f;
                Prim.Rod(m, Xf.Identity, new P3(0f, deck - 0.02f, 0f), new P3(MathF.Cos(ang) * w * 0.45f, 0.01f, MathF.Sin(ang) * d * 0.4f), 0.012f, 8, trim.Darker(0.2f));
            }
            Prim.Box(m, Xf.Move(0f, deck - 0.015f, 0f), w * 0.8f, 0.03f, d * 0.7f, trim.Darker(0.35f));
            // The body, a lens at the front and the lamp housing with its vents at the side.
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, deck + bh * 0.5f, 0f), w * 0.42f, bh, d * 0.55f, body);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(0f, deck + bh * 0.45f, d * 0.27f) * Xf.RotX(90f), 0.045f, 0.1f, 16, Hx("#2A2A2C"));
            m.Surface = ItemSurface.Glass;
            Prim.Disc(m, Xf.Move(0f, deck + bh * 0.45f, d * 0.27f + 0.1f) * Xf.RotX(90f), 0.035f, 0.002f, 16, new P3(0, 1, 0), Hx("#8AB8D8"));
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(-w * 0.28f, deck + bh * 0.55f, -d * 0.06f), w * 0.16f, bh * 0.9f, d * 0.26f, body.Darker(0.15f));
            for (int i = 0; i < 5; i++)
                Prim.Box(m, Xf.Move(-w * 0.36f - 0.002f, deck + bh * 0.25f + i * bh * 0.13f, -d * 0.06f), 0.004f, 0.012f, d * 0.2f, Hx("#1A1A1C"));
            // The reel arms and the reels, the film running down from the front one into the body.
            m.Surface = ItemSurface.Metal;
            float reelY = h - reelR - 0.02f, armX = w * 0.04f;
            foreach (float s in Sides)
            {
                float rz = s * (d * 0.5f - reelR - 0.01f);
                Prim.Rod(m, Xf.Identity, new P3(armX, deck + bh, s * d * 0.1f), new P3(armX, reelY, rz), 0.012f, 8, body.Darker(0.2f));
                Xf reel = Xf.Move(armX + 0.03f, reelY, rz) * Xf.RotZ(-90f);
                Prim.Cylinder(m, reel * Xf.Move(0f, -0.015f, 0f), reelR, 0.03f, 24, trim);
                m.Surface = ItemSurface.Matte;
                foreach (float side in Sides)
                {
                    Prim.Disc(m, reel, reelR * 0.85f, side * 0.0165f, 20, new P3(0, side, 0), Hx("#3A2A20"));
                    for (int k = 0; k < 3; k++)
                    {
                        float ang = k * MathF.PI * 2f / 3f;
                        Prim.Disc(m, reel * Xf.Move(MathF.Cos(ang) * reelR * 0.5f, 0f, MathF.Sin(ang) * reelR * 0.5f), reelR * 0.22f, side * 0.017f, 12,
                            new P3(0, side, 0), Hx("#1A1A1C"));
                    }
                }
                m.Surface = ItemSurface.Metal;
            }
            m.Surface = ItemSurface.Plain;
            Prim.Rod(m, Xf.Identity, new P3(armX + 0.03f, reelY - reelR, d * 0.5f - reelR - 0.01f), new P3(armX + 0.03f, deck + bh, d * 0.2f), 0.004f, 6,
                Hx("#2A2018"));
        }

        /// <summary>
        /// A vending machine. P kind: 0 a drinks machine with a lit picture panel across most of its front, a column of
        /// selection buttons, a coin slot and a flap at the foot; 1 a glass-fronted machine of shelves with its stock in rows
        /// behind the glass on spiral coils (P stock: 0 snacks, 1 bottles), a keypad and a coin slot beside them and a flap
        /// below. P w, d, h.
        /// </summary>
        private static void VendingMachine(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.9f), d = a.P("d", 0.8f), h = a.P("h", 1.83f);
            int kind = (int)a.P("kind", 0f), stock = (int)a.P("stock", 0f);
            Rgba body = a.C(0, "#B82A2A"), trim = a.C(1, "#F2F2EE");
            float f = d * 0.5f, plinth = 0.08f, column = w * 0.24f, left = -w * 0.5f + 0.03f, right = w * 0.5f - column;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, plinth * 0.5f, -0.03f), w - 0.04f, plinth, d - 0.06f, Hx("#1A1A1C"));
            if (kind == 0)
            {
                Prim.Box(m, Xf.Move(0f, (plinth + h) * 0.5f, 0f), w, h - plinth, d, body);
                // The picture panel: a lit field of the machine's second colour with a sweeping band across it.
                float px = (left + right) * 0.5f, pw = right - left - 0.02f, py0 = h * 0.3f, py1 = h - 0.08f;
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, Xf.Move(px, (py0 + py1) * 0.5f, f + 0.004f), pw, py1 - py0, 0.008f, trim);
                Prim.Box(m, Xf.Move(px, (py0 + py1) * 0.5f, f + 0.009f) * Xf.RotZ(24f), pw * 1.05f, 0.08f, 0.004f, body.Lighter(0.15f));
                Prim.Box(m, Xf.Move(px, py0 + (py1 - py0) * 0.25f, f + 0.012f) * Xf.RotZ(24f), pw * 0.9f, 0.025f, 0.003f, body.Darker(0.3f));
                // A big can on the panel, standing up.
                Prim.Box(m, Xf.Move(px, py0 + (py1 - py0) * 0.6f, f + 0.012f), pw * 0.34f, (py1 - py0) * 0.42f, 0.004f, body);
                Prim.Box(m, Xf.Move(px, py0 + (py1 - py0) * 0.6f, f + 0.015f), pw * 0.26f, (py1 - py0) * 0.06f, 0.003f, trim);
                // Selection buttons down the column, each a lit label, the coin slot and change cup under them.
                Rgba[] labels = { Hx("#B82A2A"), Hx("#2A6AB8"), Hx("#E8C030"), Hx("#3A9A4A"), Hx("#E87A2A"), Hx("#7A3A9A") };
                float bx = (right + w * 0.5f) * 0.5f - 0.01f;
                for (int i = 0; i < 6; i++)
                {
                    Prim.Box(m, Xf.Move(bx, h * 0.84f - i * 0.075f, f + 0.006f), column * 0.6f, 0.05f, 0.01f, Hx("#F2F2EE"));
                    Prim.Box(m, Xf.Move(bx, h * 0.84f - i * 0.075f, f + 0.012f), column * 0.45f, 0.022f, 0.003f, labels[i]);
                }
                Prim.Box(m, Xf.Move(bx, h * 0.36f, f + 0.006f), column * 0.5f, 0.1f, 0.01f, Hx("#2A2A2C"));
                Prim.Box(m, Xf.Move(bx, h * 0.36f + 0.02f, f + 0.012f), 0.008f, 0.04f, 0.003f, Hx("#C8CCD0"));
                m.Surface = ItemSurface.Matte;
                Prim.Box(m, Xf.Move(bx, h * 0.24f, f + 0.002f), column * 0.4f, 0.06f, 0.006f, Hx("#0E0E10"));
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move(px, plinth + 0.13f, f + 0.004f), pw * 0.6f, 0.16f, 0.008f, Hx("#2A2A2C"));
                Prim.Box(m, Xf.Move(px, plinth + 0.17f, f + 0.012f) * Xf.RotX(-15f), pw * 0.56f, 0.07f, 0.006f, Hx("#3A3A3E"));
            }
            else
            {
                // A hollow carcass with shelves of stock behind the glass, the keypad column at the right.
                float top = h - 0.12f, bottom = h * 0.28f;
                foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.015f), (plinth + h) * 0.5f, 0f), 0.03f, h - plinth, d, body);
                Prim.Box(m, Xf.Move(0f, (top + h) * 0.5f, 0f), w, h - top, d, body);
                Prim.Box(m, Xf.Move(0f, (plinth + bottom) * 0.5f, 0f), w, bottom - plinth, d, body);
                Prim.Box(m, Xf.Move(0f, (bottom + top) * 0.5f, -f + 0.015f), w, top - bottom, 0.03f, body.Darker(0.2f));
                Prim.Box(m, Xf.Move(right + column * 0.5f, (bottom + top) * 0.5f, 0f), column, top - bottom, d, body.Darker(0.05f));
                float sx0 = left + 0.02f, sx1 = right - 0.02f, shelfW = sx1 - sx0;
                int shelves = 5, per = 5;
                Rgba[] goods = stock == 0
                    ? new[] { Hx("#E8C030"), Hx("#D83A2A"), Hx("#3A7AD8"), Hx("#7A4A2A"), Hx("#3AA85A"), Hx("#E87AB8") }
                    : new[] { Hx("#C83A2E"), Hx("#3E8A4E"), Hx("#E8E040"), Hx("#7A3A1E"), Hx("#3A6AC8") };
                for (int i = 0; i < shelves; i++)
                {
                    float y = bottom + 0.04f + i * (top - bottom - 0.06f) / shelves;
                    m.Surface = ItemSurface.Metal;
                    Prim.Box(m, Xf.Move((sx0 + sx1) * 0.5f, y, 0f), shelfW, 0.01f, d - 0.1f, trim.Darker(0.4f));
                    for (int k = 0; k < per; k++)
                    {
                        float x = sx0 + (k + 0.5f) * shelfW / per;
                        Rgba c = goods[(i * 2 + k) % goods.Length];
                        // The spiral coil that turns to push the front one out.
                        var coil = new P3[25];
                        var wire = new float[25];
                        for (int t = 0; t < coil.Length; t++)
                        {
                            float u = t / 24f, turn = u * MathF.PI * 8f;
                            coil[t] = new P3(x + MathF.Cos(turn) * 0.028f, y + 0.035f + MathF.Sin(turn) * 0.028f, f - 0.34f + u * 0.28f);
                            wire[t] = 0.003f;
                        }
                        Prim.Tube(m, Xf.Identity, coil, wire, 5, trim.Darker(0.25f), false);
                        m.Surface = stock == 0 ? ItemSurface.Plain : ItemSurface.Glass;
                        if (stock == 0)
                            Prim.Box(m, Xf.Move(x, y + 0.075f, f - 0.1f), shelfW / per * 0.7f, 0.13f, 0.03f, c);
                        else
                            Prim.Cylinder(m, Xf.Move(x, y + 0.005f, f - 0.12f), 0.03f, 0.18f, 10, c);
                        m.Surface = ItemSurface.Metal;
                    }
                }
                // The glass in its frame, then the keypad, a small display and the coin slot, and the flap at the foot.
                m.Surface = ItemSurface.Glass;
                Prim.Box(m, Xf.Move((left + right) * 0.5f, (bottom + top) * 0.5f, f - 0.01f), right - left, top - bottom, 0.006f, Hx("#D8E8EE"));
                m.Surface = ItemSurface.Plain;
                float kx = right + column * 0.5f;
                Prim.Box(m, Xf.Move(kx, top - 0.1f, f + 0.004f), column * 0.7f, 0.06f, 0.008f, Hx("#1A2A1A"));
                Prim.Box(m, Xf.Move(kx, top - 0.1f, f + 0.009f), column * 0.5f, 0.02f, 0.003f, Hx("#5AE85A"));
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 3; c++)
                        Prim.Box(m, Xf.Move(kx + (c - 1) * 0.04f, top - 0.2f - r * 0.045f, f + 0.006f), 0.032f, 0.032f, 0.01f, trim);
                Prim.Box(m, Xf.Move(kx, top - 0.45f, f + 0.006f), column * 0.4f, 0.08f, 0.01f, Hx("#2A2A2C"));
                m.Surface = ItemSurface.Metal;
                Prim.Box(m, Xf.Move((left + right) * 0.5f, (plinth + bottom) * 0.5f, f + 0.004f), (right - left) * 0.7f, (bottom - plinth) * 0.5f, 0.008f, Hx("#2A2A2C"));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A multi-gym: a steel frame on a base of rails, a stack of weight plates on two guide rods at the back, a cable over
        /// a pulley at the top down to a bar with grips, a padded seat and back rest, and two foam rolls at the front for
        /// the legs. P w, d, h.
        /// </summary>
        private static void MultiGym(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.0f), d = a.P("d", 1.6f), h = a.P("h", 2.0f);
            Rgba frame = a.C(0, "#2A2A2E"), pad = a.C(1, "#B82A2A");
            float b = -d * 0.5f, f = d * 0.5f, post = b + 0.2f;
            m.Surface = ItemSurface.Painted;
            // The base: two rails along its length and cross members, and the uprights at the back with a beam over the seat.
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.04f), 0.03f, 0f), 0.06f, 0.06f, d, frame);
            foreach (float z in new[] { b + 0.03f, f - 0.03f, 0f }) Prim.Box(m, Xf.Move(0f, 0.03f, z), w - 0.08f, 0.06f, 0.06f, frame);
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * 0.2f, h * 0.5f, post), 0.07f, h, 0.07f, frame);
            Prim.Box(m, Xf.Move(0f, h - 0.04f, post), 0.47f, 0.08f, 0.08f, frame);
            Prim.Box(m, Xf.Move(0f, h - 0.04f, (post + 0.15f) * 0.5f + 0.02f), 0.08f, 0.08f, 0.15f - post + 0.04f, frame);
            Prim.Box(m, Xf.Move(0f, 0.3f, post + 0.25f), 0.07f, 0.6f, 0.07f, frame);
            // The weight stack between its guide rods, with a pin in it.
            m.Surface = ItemSurface.Metal;
            foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(s * 0.1f, 0.06f, post), new P3(s * 0.1f, h - 0.08f, post), 0.01f, 8, Hx("#C8CCD0"));
            for (int i = 0; i < 12; i++) Prim.Box(m, Xf.Move(0f, 0.1f + i * 0.032f, post), 0.26f, 0.028f, 0.12f, Hx("#3A3A3E"));
            Prim.Rod(m, Xf.Identity, new P3(0f, 0.1f + 6 * 0.032f, post + 0.04f), new P3(0f, 0.1f + 6 * 0.032f, post + 0.12f), 0.006f, 6, Hx("#E8C030"));
            // The pulley, the cable down to the bar and the bar with its grips.
            Prim.Cylinder(m, Xf.Move(-0.02f, h - 0.14f, 0.15f) * Xf.RotZ(-90f), 0.05f, 0.04f, 16, Hx("#8A9098"));
            Prim.Rod(m, Xf.Identity, new P3(0f, h - 0.19f, 0.15f), new P3(0f, h * 0.62f, 0.15f), 0.004f, 6, Hx("#1A1A1C"));
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.42f, h * 0.6f, 0.15f), new P3(w * 0.42f, h * 0.6f, 0.15f), 0.012f, 10, Hx("#C8CCD0"));
            m.Surface = ItemSurface.Rubber;
            foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(s * w * 0.3f, h * 0.6f, 0.15f), new P3(s * w * 0.42f, h * 0.6f, 0.15f), 0.018f, 10, Hx("#1A1A1C"));
            // The seat and back rest, padded, and the leg rolls at the front.
            m.Surface = ItemSurface.Leather;
            Prim.RoundBox(m, Xf.Move(0f, 0.48f, post + 0.4f), 0.36f, 0.08f, 0.42f, 0.3f, pad);
            Prim.RoundBox(m, Xf.Move(0f, 0.85f, post + 0.2f), 0.34f, 0.62f, 0.08f, 0.3f, pad);
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, 0.25f, post + 0.4f), 0.06f, 0.4f, 0.06f, frame);
            Prim.Box(m, Xf.Move(0f, 0.85f, post + 0.15f), 0.05f, 0.5f, 0.04f, frame);
            Prim.Box(m, Xf.Move(0f, 0.25f, f - 0.3f), 0.06f, 0.5f, 0.06f, frame);
            m.Surface = ItemSurface.Rubber;
            foreach (float y in new[] { 0.22f, 0.42f })
                Prim.Cylinder(m, Xf.Move(-0.22f, y, f - 0.3f) * Xf.RotZ(-90f), 0.06f, 0.44f, 14, Hx("#1A1A1C"));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A folding gym mat laid out flat: thick foam panels covered in vinyl, a seam between each, a darker edge round them.
        /// P w, d, h (the thickness).
        /// </summary>
        private static void GymMat(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 1.0f), d = a.P("d", 2.0f), h = a.P("h", 0.05f);
            int panels = Math.Max(2, (int)a.P("panels", 4f));
            Rgba vinyl = a.C(0, "#2A6AB8"), edge = a.C(1, "#1E3A6A");
            float pd = d / panels;
            m.Surface = ItemSurface.Leather;
            for (int i = 0; i < panels; i++)
            {
                float z = -d * 0.5f + (i + 0.5f) * pd;
                Prim.RoundBox(m, Xf.Move(0f, h * 0.5f, z), w, h, pd - 0.006f, 0.2f, i % 2 == 0 ? vinyl : vinyl.Darker(0.06f));
            }
            m.Surface = ItemSurface.Fabric;
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.006f), h * 0.5f, 0f), 0.014f, h * 0.9f, d - 0.01f, edge);
            m.Surface = ItemSurface.Plain;
        }
    }
}
