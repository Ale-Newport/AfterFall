using System.Collections.Generic;
using UnityEngine;
using S = Afterfall.Presentation.StructureSlot;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Pieces built from the workshop's materials: a brick wall, a glazed window wall, tiled and shingled roofs, a brick
    /// fireplace with a clay-pipe chimney, a quern, a sandbag wall, a barbed wire fence, a clay pot planter and a folding
    /// barricade. Structure-local metres (y = 0 at the base, +Z the front); colours are slot multipliers.
    /// </summary>
    internal static partial class StructureModels
    {
        private static readonly Color Terracotta = new Color(0.69f, 0.38f, 0.23f);

        /// <summary>A clay colour for the Plain slot, varied a little per piece.</summary>
        private static Color Clay(StructureKit k, int salt, Color srgb, float spread = 0.16f)
        {
            float v = 1f - spread * 0.5f + spread * k.Rand(salt);
            Color c = Rel(srgb, StructurePalette.Plain);
            return new Color(c.r * v, c.g * v, c.b * v * (0.96f + 0.08f * k.Rand(salt + 7)), 1f);
        }

        // ------------------------------------------------------------ brick wall

        /// <summary>
        /// A brick wall a brick thick between brick piers (the corner shared with the next wall draws the same from both),
        /// a darker plinth course, a cement coping, and two iron tie plates on the outside face.
        /// </summary>
        public static void BrickWall(StructureKit k, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color brick = Color.Lerp(new Color(0.95f, 0.78f, 0.7f), new Color(0.82f, 0.66f, 0.6f), k.Rand(1));
            foreach (float x in new[] { -hx, hx })
                k.Box(S.Brick, new Vector3(x, (sy - 0.06f) * 0.5f, 0f), new Vector3(sz + 0.04f, sy - 0.06f, sz + 0.04f), Scale(brick, 0.86f));
            float inner = hx - hz - 0.02f;
            k.Span(S.Brick, new Vector3(-inner, 0.22f, -hz + 0.01f), new Vector3(inner, sy - 0.12f, hz - 0.01f), brick);
            // The plinth: two courses of harder, darker brick, a finger's width proud.
            k.Span(S.Brick, new Vector3(-inner, 0f, -hz - 0.012f), new Vector3(inner, 0.22f, hz + 0.012f), Tint(Scale(brick, 0.72f), 1f, 0.92f, 0.9f));
            k.Span(S.Concrete, new Vector3(-hx - 0.04f, sy - 0.12f, -hz - 0.035f), new Vector3(hx + 0.04f, sy, hz + 0.035f), T(0.95f), 0.012f);
            if (!k.Detail) return;
            // A drip under the coping and the mortar line it leaves.
            k.Span(S.Concrete, new Vector3(-inner, sy - 0.135f, -hz - 0.02f), new Vector3(inner, sy - 0.12f, hz + 0.02f), T(0.7f));
            // Iron tie plates holding the wall to the frame behind it.
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                Vector3 c = new Vector3(x, sy * 0.62f, hz + 0.006f);
                k.Box(S.Rust, c, new Vector3(0.16f, 0.026f, 0.012f), T(0.75f), 0.002f, Quaternion.Euler(0f, 0f, 45f));
                k.Box(S.Rust, c, new Vector3(0.16f, 0.026f, 0.012f), T(0.75f), 0.002f, Quaternion.Euler(0f, 0f, -45f));
                Bolt(k, c + new Vector3(0f, 0f, 0.006f), Vector3.forward, 0.014f);
            }
        }

        // ------------------------------------------------------------ glazed window

        /// <summary>The timber window wall with four panes of glass between its glazing bars, putty and all.</summary>
        public static void GlazedWindowWall(StructureKit k, float sx, float sy, float sz, Color tone)
        {
            const float openW = 1.2f, bottom = 1.0f, top = 2.1f;
            Wall(k, sx, sy, sz, tone, openW, bottom, top);
            float ow = openW * 0.5f, mid = (bottom + top) * 0.5f;
            Color glass = new Color(0.92f, 0.98f, 1f, 1f);
            foreach (float xs in new[] { -1f, 1f })
                foreach (float ys in new[] { -1f, 1f })
                {
                    float x0 = xs < 0f ? -ow : 0.024f, x1 = xs < 0f ? -0.024f : ow;
                    float y0 = ys < 0f ? bottom : mid + 0.022f, y1 = ys < 0f ? mid - 0.022f : top;
                    k.Span(S.Glass, new Vector3(x0, y0, -0.004f), new Vector3(x1, y1, 0.004f), glass);
                    if (!k.Detail) continue;
                    // Putty fillets round each pane on the outside.
                    Color putty = Scale(tone, 1.25f);
                    k.Span(S.Timber, new Vector3(x0, y0, 0.004f), new Vector3(x1, y0 + 0.012f, 0.012f), putty);
                    k.Span(S.Timber, new Vector3(x0, y1 - 0.012f, 0.004f), new Vector3(x1, y1, 0.012f), putty);
                    k.Span(S.TimberV, new Vector3(x0, y0, 0.004f), new Vector3(x0 + 0.012f, y1, 0.012f), putty);
                    k.Span(S.TimberV, new Vector3(x1 - 0.012f, y0, 0.004f), new Vector3(x1, y1, 0.012f), putty);
                }
        }

        // ------------------------------------------------------------ roofs

        /// <summary>Beams, a boarded ceiling and fascia boards: the part of a roof seen from inside.</summary>
        private static void RoofDeck(StructureKit k, float hx, float hz, Color tone)
        {
            Color beam = Scale(tone, 1.25f);
            float[] beams = { -hz + 0.22f, -0.42f, 0.42f, hz - 0.22f };
            for (int i = 0; i < beams.Length; i++)
                k.Span(S.Timber, new Vector3(-hx + 0.03f, 0f, beams[i] - 0.05f), new Vector3(hx - 0.03f, 0.12f, beams[i] + 0.05f), Board(k, i, beam), 0.012f);
            const int boards = 12;
            float pitch = hx * 2f / boards;
            for (int i = 0; i < boards; i++)
            {
                float x = -hx + pitch * (i + 0.5f);
                k.Span(S.TimberV, new Vector3(x - pitch * 0.5f + 0.005f, 0.12f, -hz + 0.03f), new Vector3(x + pitch * 0.5f - 0.005f, 0.145f, hz - 0.03f), Board(k, 10 + i, Scale(tone, 1.4f)), 0.004f);
            }
            Color fascia = Scale(tone, 1.1f);
            k.Span(S.Timber, new Vector3(-hx, 0f, hz - 0.028f), new Vector3(hx, 0.19f, hz), Board(k, 40, fascia), 0.006f);
            k.Span(S.Timber, new Vector3(-hx, 0f, -hz), new Vector3(hx, 0.19f, -hz + 0.028f), Board(k, 41, fascia), 0.006f);
            k.Span(S.Timber, new Vector3(hx - 0.028f, 0f, -hz + 0.028f), new Vector3(hx, 0.19f, hz - 0.028f), Board(k, 42, fascia), 0.006f);
            k.Span(S.Timber, new Vector3(-hx, 0f, -hz + 0.028f), new Vector3(-hx + 0.028f, 0.19f, hz - 0.028f), Board(k, 43, fascia), 0.006f);
        }

        /// <summary>
        /// Clay roofing on battens over the deck: <paramref name="shingles"/> lays flat shingles in staggered courses,
        /// otherwise rounded cover tiles run in lines over flat pan courses. Each course laps the one below it.
        /// </summary>
        public static void ClayRoof(StructureKit k, float sx, float sy, float sz, Color tone, bool shingles)
        {
            k.GroundShade = false;
            float hx = sx * 0.5f, hz = sz * 0.5f;
            RoofDeck(k, hx, hz, tone);
            const int courses = 10;
            float cl = sz / courses;
            // Battens under every course.
            for (int c = 0; c < courses; c++)
            {
                float z = -hz + cl * (c + 0.15f);
                k.Span(S.Timber, new Vector3(-hx + 0.03f, 0.145f, z - 0.022f), new Vector3(hx - 0.03f, 0.172f, z + 0.022f), Board(k, 60 + c, Scale(tone, 1.15f)), 0.004f);
            }
            float baseY = 0.172f, lap = 0.018f;
            if (shingles)
            {
                Color slate = new Color(0.5f, 0.3f, 0.22f);
                const int across = 12;
                float w = sx / across;
                for (int c = 0; c < courses; c++)
                {
                    // Courses run down toward +Z; each one's lower edge rests on the course below.
                    float z0 = -hz + c * cl, z1 = z0 + cl + 0.04f;
                    float lift = (c % 2) * 0.004f;
                    Quaternion rot = Quaternion.Euler(-Mathf.Atan2(lap, cl) * Mathf.Rad2Deg, 0f, 0f);
                    float offset = c % 2 == 0 ? 0f : w * 0.5f;
                    for (int i = -1; i < across; i++)
                    {
                        float x0 = Mathf.Max(-hx, -hx + i * w + offset + 0.004f), x1 = Mathf.Min(hx, -hx + (i + 1) * w + offset - 0.004f);
                        if (x1 - x0 < 0.02f) continue;
                        Color col = Clay(k, c * 31 + i + 100, slate, 0.3f);
                        k.Box(S.Plain, new Vector3((x0 + x1) * 0.5f, baseY + 0.012f + lap * 0.5f + lift, (z0 + Mathf.Min(z1, hz)) * 0.5f),
                            new Vector3(x1 - x0, 0.011f, Mathf.Min(z1, hz) - z0), col, 0.002f, rot);
                    }
                }
                return;
            }
            // Pans: a flat clay course under every row, stepped like the shingles.
            for (int c = 0; c < courses; c++)
            {
                float z0 = -hz + c * cl, z1 = Mathf.Min(hz, z0 + cl + 0.04f);
                Quaternion rot = Quaternion.Euler(-Mathf.Atan2(lap, cl) * Mathf.Rad2Deg, 0f, 0f);
                k.Box(S.Plain, new Vector3(0f, baseY + 0.008f + lap * 0.5f, (z0 + z1) * 0.5f), new Vector3(sx - 0.01f, 0.012f, z1 - z0), Clay(k, c + 200, Scale(Terracotta, 0.85f)), 0.002f, rot);
            }
            // Cover tiles: tapered half-buried rolls along each line, each lapping the next one down.
            const int lines = 12;
            float pitch = sx / lines;
            for (int i = 0; i < lines; i++)
            {
                float x = -hx + pitch * (i + 0.5f);
                for (int c = 0; c < courses; c++)
                {
                    float z0 = -hz + c * cl, z1 = Mathf.Min(hz, z0 + cl + 0.03f);
                    float y = baseY + 0.014f + lap * 0.5f;
                    // The downslope end (+Z) is the wider, higher one, over the next roll's narrow end.
                    k.Cylinder(S.Plain, new Vector3(x, y - lap * 0.1f, z0), new Vector3(x, y + lap * 0.4f, z1), 0.05f, 0.058f, 10, Clay(k, i * 17 + c + 300, Terracotta, 0.22f), true, true, true);
                }
            }
        }

        // ------------------------------------------------------------ fireplace

        /// <summary>
        /// A brick fireplace on a stone hearth: a sooty firebox under an iron lintel, a timber mantel, a stepped breast
        /// and a chimney of socketed clay pipes. Logs lie on iron dogs; the flames are the "Fire" part.
        /// </summary>
        public static void Fireplace(StructureKit k, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            const float floor = 0.1f, ow = 0.38f, oy = 0.8f, body = 1.25f, back = 0.25f;
            Color brick = Color.Lerp(new Color(0.9f, 0.74f, 0.66f), new Color(0.8f, 0.66f, 0.6f), k.Rand(1));
            k.Span(S.Stone, new Vector3(-hx - 0.05f, 0f, -hz), new Vector3(hx + 0.05f, floor, hz + 0.32f), T(0.85f), 0.02f);
            k.Span(S.Brick, new Vector3(-hx, floor, -hz), new Vector3(-ow, body, hz), brick);
            k.Span(S.Brick, new Vector3(ow, floor, -hz), new Vector3(hx, body, hz), brick);
            k.Span(S.Brick, new Vector3(-ow, floor, -hz), new Vector3(ow, oy, -hz + back), brick);
            k.Span(S.Brick, new Vector3(-ow, oy, -hz), new Vector3(ow, body, hz), brick);
            // Soot inside the firebox and smudged up the face above the opening.
            Color soot = T(0.14f, 0.45f);
            float zb = -hz + back;
            k.Span(S.Brick, new Vector3(-ow, floor, zb), new Vector3(-ow + 0.01f, oy, hz - 0.004f), soot);
            k.Span(S.Brick, new Vector3(ow - 0.01f, floor, zb), new Vector3(ow, oy, hz - 0.004f), soot);
            k.Span(S.Brick, new Vector3(-ow, oy - 0.01f, zb), new Vector3(ow, oy, hz - 0.004f), soot);
            k.Span(S.Brick, new Vector3(-ow, floor, zb), new Vector3(ow, oy, zb + 0.01f), soot);
            k.Span(S.Stone, new Vector3(-ow, floor, zb), new Vector3(ow, floor + 0.008f, hz), T(0.25f, 0.6f));
            // Iron lintel over the opening and the timber mantel shelf.
            k.Span(S.Rust, new Vector3(-ow - 0.07f, oy, hz - 0.004f), new Vector3(ow + 0.07f, oy + 0.05f, hz + 0.012f), T(0.7f), 0.003f);
            k.Span(S.Timber, new Vector3(-hx - 0.07f, body, -hz), new Vector3(hx + 0.07f, body + 0.08f, hz + 0.08f), Board(k, 5, WoodTone(new Color(0.42f, 0.3f, 0.2f))), 0.012f);
            // The breast steps in to the chimney.
            k.Span(S.Brick, new Vector3(-0.6f, body + 0.08f, -hz), new Vector3(0.6f, body + 0.3f, hz - 0.12f), Scale(brick, 0.95f));
            k.Span(S.Brick, new Vector3(-0.36f, body + 0.3f, -hz), new Vector3(0.36f, body + 0.5f, hz - 0.24f), Scale(brick, 0.92f));
            // Clay pipe segments to the top, a socket at each joint.
            float y0 = body + 0.5f, seg = (sy - y0) / 3f;
            var flue = new Vector3(0f, 0f, -hz + 0.3f);
            for (int i = 0; i < 3; i++)
            {
                float a = y0 + i * seg;
                Color pipe = Clay(k, 40 + i, Terracotta, 0.12f);
                k.Cylinder(S.Plain, flue + new Vector3(0f, a, 0f), flue + new Vector3(0f, a + seg, 0f), 0.12f, 0.12f, 16, pipe, true, false, false);
                k.Cylinder(S.Plain, flue + new Vector3(0f, a, 0f), flue + new Vector3(0f, a + 0.07f, 0f), 0.142f, 0.14f, 16, Scale(pipe, 0.92f), true, i == 0, true);
            }
            k.Cylinder(S.Plain, flue + new Vector3(0f, sy - 0.04f, 0f), flue + new Vector3(0f, sy, 0f), 0.136f, 0.13f, 16, Scale(Clay(k, 44, Terracotta), 0.8f), true, false, false);
            k.Disc(S.Plain, flue + new Vector3(0f, sy - 0.03f, 0f), Vector3.up, 0.12f, 16, T(0.08f, 0.3f));

            // Iron fire dogs and two logs across them.
            foreach (float x in new[] { -0.22f, 0.22f })
            {
                k.Span(S.Rust, new Vector3(x - 0.015f, floor, zb + 0.08f), new Vector3(x + 0.015f, floor + 0.08f, hz - 0.08f), T(0.45f), 0.003f);
                k.Cylinder(S.Rust, new Vector3(x, floor, hz - 0.08f), new Vector3(x, floor + 0.2f, hz - 0.06f), 0.016f, 0.012f, 8, T(0.45f));
            }
            k.Cylinder(S.Bark, new Vector3(-0.32f, floor + 0.12f, zb + 0.15f), new Vector3(0.32f, floor + 0.12f, zb + 0.18f), 0.06f, 0.055f, 9, T(0.3f, 0.8f));
            k.Cylinder(S.Bark, new Vector3(-0.3f, floor + 0.13f, zb + 0.3f), new Vector3(0.3f, floor + 0.14f, zb + 0.27f), 0.055f, 0.05f, 9, T(0.35f, 0.8f));

            k.Group("Fire", new Vector3(0f, floor, zb + 0.2f));
            for (int i = 0; i < 5; i++)
            {
                float x = -0.22f + i * 0.11f, h = 0.18f + Fixed(i + 900) * 0.16f;
                int seed = i;
                k.Sphere(S.Glow, new Vector3(x, floor + 0.14f + h * 0.5f, zb + 0.2f + (Fixed(i + 910) - 0.5f) * 0.08f), new Vector3(0.06f, h * 0.5f, 0.05f), T(1f), 1, true,
                    d => d.y > 0f ? 1f - d.y * 0.55f + (MeshFactory.Hash(seed + 920, d) - 0.5f) * 0.2f : 1f);
            }
            k.Sphere(S.Glow, new Vector3(0f, floor + 0.02f, zb + 0.22f), new Vector3(0.3f, 0.025f, 0.16f), T(1f), 1, false, d => 1f + (MeshFactory.Hash(931, d) - 0.5f) * 0.5f);
            k.EndGroup();

            if (!k.Detail) return;
            // A poker leaning on the jamb and split logs stacked on the hearth.
            k.Cylinder(S.Rust, new Vector3(hx - 0.06f, floor, hz + 0.18f), new Vector3(hx - 0.02f, 0.85f, hz + 0.02f), 0.007f, 0.007f, 6, T(0.35f));
            k.Ring(S.Rust, new Vector3(hx - 0.02f, 0.88f, hz + 0.02f), Vector3.forward, 0.03f, 0.006f, 10, 5, T(0.35f));
            for (int i = 0; i < 4; i++)
            {
                float x = -hx + 0.06f + (i % 2) * 0.13f, y = floor + 0.06f + (i / 2) * 0.11f;
                k.Cylinder(S.Bark, new Vector3(x, y, hz - 0.02f), new Vector3(x + 0.01f, y, hz + 0.3f), 0.055f, 0.052f, 8, T(0.9f + 0.15f * Fixed(i + 950)));
            }
        }

        // ------------------------------------------------------------ quern

        /// <summary>
        /// A quern on a timber stand: a bed stone and the runner over it with its iron rynd and a grain heap in the eye, a
        /// peg handle to turn it, a wooden curb round the stones and a spout dropping flour into a sack below.
        /// </summary>
        public static void Quern(StructureKit k, float sx, float sy, float sz, Color tone)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            const float top = 0.72f, leg = 0.08f;
            Color frame = Scale(tone, 0.9f);
            int salt = 0;
            foreach (float xs in new[] { -1f, 1f })
                foreach (float zs in new[] { -1f, 1f })
                    k.Span(S.TimberV, new Vector3(xs * (hx - 0.1f) - leg * 0.5f, 0f, zs * (hz - 0.1f) - leg * 0.5f), new Vector3(xs * (hx - 0.1f) + leg * 0.5f, top, zs * (hz - 0.1f) + leg * 0.5f), Board(k, salt++, frame), 0.008f);
            foreach (float zs in new[] { -1f, 1f })
                k.Span(S.Timber, new Vector3(-hx + 0.06f, top - 0.12f, zs * (hz - 0.1f) - 0.025f), new Vector3(hx - 0.06f, top, zs * (hz - 0.1f) + 0.025f), Board(k, salt++, frame), 0.006f);
            foreach (float xs in new[] { -1f, 1f })
                k.Span(S.Timber, new Vector3(xs * (hx - 0.1f) - 0.025f, top - 0.12f, -hz + 0.06f), new Vector3(xs * (hx - 0.1f) + 0.025f, top, hz - 0.06f), Board(k, salt++, frame), 0.006f);
            // Stretchers low between the legs.
            foreach (float zs in new[] { -1f, 1f })
                k.Span(S.Timber, new Vector3(-hx + 0.1f, 0.14f, zs * (hz - 0.1f) - 0.02f), new Vector3(hx - 0.1f, 0.2f, zs * (hz - 0.1f) + 0.02f), Board(k, salt++, Scale(frame, 0.9f)), 0.005f);
            const int boards = 5;
            float bw = (sx - 0.1f) / boards;
            for (int i = 0; i < boards; i++)
                k.Span(S.Timber, new Vector3(-hx + 0.05f + i * bw + 0.003f, top, -hz + 0.05f), new Vector3(-hx + 0.05f + (i + 1) * bw - 0.003f, top + 0.04f, hz - 0.05f), Board(k, 20 + i, tone), 0.005f);

            float y0 = top + 0.04f;
            k.Cylinder(S.Stone, new Vector3(0f, y0, 0f), new Vector3(0f, y0 + 0.12f, 0f), 0.39f, 0.38f, 28, T(0.85f), true, false, true);
            k.Cylinder(S.Stone, new Vector3(0f, y0 + 0.125f, 0f), new Vector3(0f, y0 + 0.23f, 0f), 0.37f, 0.365f, 28, T(0.95f), true, true, true);
            float runTop = y0 + 0.23f;
            k.Disc(S.Stone, new Vector3(0f, runTop + 0.001f, 0f), Vector3.up, 0.07f, 16, T(0.3f, 0.6f));
            k.Span(S.Rust, new Vector3(-0.09f, runTop - 0.002f, -0.014f), new Vector3(0.09f, runTop + 0.01f, 0.014f), T(0.6f), 0.002f);
            Color grain = Rel(new Color(0.84f, 0.7f, 0.4f), StructurePalette.Plain);
            k.Sphere(S.Plain, new Vector3(0f, runTop + 0.012f, 0.03f), new Vector3(0.05f, 0.022f, 0.045f), grain, 1, true, d => 1f + (MeshFactory.Hash(61, d) - 0.5f) * 0.3f);
            // The handle peg near the runner's edge.
            k.Cylinder(S.TimberV, new Vector3(0.27f, runTop - 0.03f, 0.05f), new Vector3(0.27f, sy, 0.05f), 0.024f, 0.021f, 10, Board(k, 30, Scale(tone, 0.8f)), true, false, true);
            // A wooden curb round the bed stone and the spout through it.
            k.Ring(S.Timber, new Vector3(0f, y0 + 0.05f, 0f), Vector3.up, 0.43f, 0.035f, 32, 6, Board(k, 31, frame));
            k.Beam(S.Timber, new Vector3(0f, y0 + 0.04f, 0.42f), new Vector3(0f, y0 - 0.02f, hz + 0.08f), Vector3.up, 0.1f, 0.02f, Board(k, 32, frame), 0.004f);
            if (!k.Detail) return;
            // A sack under the spout, already half full.
            Color sack = Rel(new Color(0.78f, 0.7f, 0.52f), StructurePalette.Fabric);
            k.Sphere(S.Fabric, new Vector3(0.05f, 0.17f, hz + 0.02f), new Vector3(0.17f, 0.17f, 0.13f), sack, 2, true, d => 1f + (MeshFactory.Hash(71, d) - 0.5f) * 0.12f - (d.y > 0.6f ? (d.y - 0.6f) * 0.5f : 0f));
            k.Sphere(S.Plain, new Vector3(0.05f, 0.33f, hz + 0.02f), new Vector3(0.1f, 0.035f, 0.07f), Rel(new Color(0.93f, 0.9f, 0.84f), StructurePalette.Plain), 1, true);
        }

        // ------------------------------------------------------------ sandbags

        /// <summary>Sandbags laid like bricks, two deep at the bottom, one deep in the top courses, each one tied off at an end.</summary>
        public static void SandbagWall(StructureKit k, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f;
            const int courses = 8;
            float ch = sy / courses;
            const float bag = 0.6f;
            Color sand = Rel(new Color(0.71f, 0.65f, 0.5f), StructurePalette.Fabric);
            int n = 0;
            for (int c = 0; c < courses; c++)
            {
                float y = ch * (c + 0.5f);
                float[] rows = c < 5 ? new[] { -0.16f, 0.16f } : new[] { 0f };
                float offset = c % 2 == 0 ? 0f : bag * 0.5f;
                foreach (float z in rows)
                {
                    for (float x = -hx - offset + bag * 0.5f; x < hx + bag * 0.25f; x += bag, n++)
                    {
                        // Half bags at the ends keep the wall square.
                        float x0 = Mathf.Max(-hx, x - bag * 0.5f), x1 = Mathf.Min(hx, x + bag * 0.5f);
                        if (x1 - x0 < 0.12f) continue;
                        float w = (x1 - x0) * 0.5f;
                        int seed = n;
                        Color tone = Scale(sand, 0.82f + 0.3f * k.Rand(n + 500));
                        k.Sphere(S.Fabric, new Vector3((x0 + x1) * 0.5f, y, z + (k.Rand(n + 600) - 0.5f) * 0.03f), new Vector3(w * 1.02f, ch * 0.62f, 0.17f), tone, 1, true,
                            d => 1f + (MeshFactory.Hash(seed + 700, d) - 0.5f) * 0.08f - Mathf.Max(0f, Mathf.Abs(d.y) - 0.55f) * 0.5f);
                        if (k.Detail && x1 - x0 > bag * 0.8f && n % 3 == 0)
                            k.Cylinder(S.Fabric, new Vector3(x1 - 0.02f, y, z), new Vector3(x1 + 0.04f, y + 0.01f, z), 0.025f, 0.035f, 6, Scale(tone, 0.85f));
                    }
                }
            }
        }

        // ------------------------------------------------------------ barbed wire

        /// <summary>
        /// Four strands of barbed wire stapled to timber posts with end braces, a little slack between posts, and a coil
        /// of loose wire along the foot.
        /// </summary>
        public static void BarbedWireFence(StructureKit k, float sx, float sy, float sz, Color tone)
        {
            float hx = sx * 0.5f;
            Color post = WoodTone(new Color(0.48f, 0.38f, 0.28f));
            float[] posts = { -hx + 0.06f, 0f, hx - 0.06f };
            for (int i = 0; i < posts.Length; i++)
                k.Span(S.TimberV, new Vector3(posts[i] - 0.045f, -0.25f, -0.045f), new Vector3(posts[i] + 0.045f, sy, 0.045f), Board(k, i, post), 0.008f);
            foreach (float xs in new[] { -1f, 1f })
                k.Beam(S.Timber, new Vector3(xs * (hx - 0.1f), sy - 0.25f, -0.07f), new Vector3(xs * 0.08f, 0.05f, -0.07f), Vector3.back, 0.07f, 0.04f, Board(k, 5 + (xs > 0f ? 1 : 0), Scale(post, 0.9f)), 0.005f);
            Color wire = T(0.62f), rust = T(0.75f);
            float[] heights = { 0.28f, 0.58f, 0.88f, 1.18f };
            for (int h = 0; h < heights.Length; h++)
            {
                float y = Mathf.Min(heights[h], sy - 0.08f);
                var path = new List<Vector3>();
                for (int s = 0; s <= 24; s++)
                {
                    float x = -hx + 0.06f + (sx - 0.12f) * s / 24f;
                    // Sags between posts.
                    float between = Mathf.Abs(Mathf.Sin((x + hx - 0.06f) / (hx - 0.06f) * Mathf.PI));
                    path.Add(new Vector3(x, y - between * 0.025f, 0.05f));
                }
                k.Tube(S.Metal, path, 0.003f, 4, h % 2 == 0 ? wire : rust, false, false);
                if (!k.Detail) continue;
                for (int s = 1; s < 24; s++)
                {
                    Vector3 p = path[s];
                    k.Beam(S.Metal, p + new Vector3(-0.004f, -0.014f, -0.01f), p + new Vector3(0.004f, 0.014f, 0.01f), Vector3.right, 0.003f, 0.003f, wire);
                    k.Beam(S.Metal, p + new Vector3(0.004f, -0.014f, 0.01f), p + new Vector3(-0.004f, 0.014f, -0.01f), Vector3.right, 0.003f, 0.003f, wire);
                }
            }
            if (!k.Detail) return;
            // A loose coil at the foot of the fence.
            var coil = new List<Vector3>();
            const float r = 0.17f;
            for (int i = 0; i <= 240; i++)
            {
                float t = i / 240f, a = t * Mathf.PI * 2f * 14f;
                coil.Add(new Vector3(-hx + 0.25f + t * (sx - 0.5f), r + 0.01f + Mathf.Sin(a) * r, 0.22f + Mathf.Cos(a) * r * 0.8f));
            }
            k.Tube(S.Metal, coil, 0.0035f, 4, Scale(wire, 0.9f), false, false);
        }

        // ------------------------------------------------------------ clay pot planter

        /// <summary>
        /// A terracotta pot with a rolled rim on a saucer, its earth the "Soil" part, and every crop form a plot can grow,
        /// shrunk to fit one pot (<see cref="CropForms"/>).
        /// </summary>
        public static void PotPlanter(StructureKit k, float sx, float sy, float sz)
        {
            float r = Mathf.Min(sx, sz) * 0.5f - 0.03f;
            Color clay = Clay(k, 1, Terracotta, 0.12f);
            k.Cylinder(S.Plain, Vector3.zero, new Vector3(0f, 0.025f, 0f), r * 0.86f, r * 0.9f, 24, Scale(clay, 0.85f), true, false, true);
            var outer = new[] { new Vector2(r * 0.68f, 0.02f), new Vector2(r * 0.84f, sy * 0.55f), new Vector2(r * 0.94f, sy - 0.05f) };
            k.Shell(S.Plain, Vector3.zero, outer, 24, clay);
            k.Ring(S.Plain, new Vector3(0f, sy - 0.03f, 0f), Vector3.up, r * 0.95f, 0.028f, 28, 8, Scale(clay, 1.05f));
            var inner = new[] { new Vector2(r * 0.6f, 0.05f), new Vector2(r * 0.86f, sy - 0.03f) };
            k.Shell(S.Plain, Vector3.zero, inner, 24, Scale(clay, 0.7f), true);
            k.Disc(S.Plain, new Vector3(0f, 0.022f, 0f), Vector3.up, r * 0.68f, 20, Scale(clay, 0.9f));
            float soil = sy - 0.08f;
            k.Group("Soil", Vector3.zero);
            k.Disc(S.Soil, new Vector3(0f, soil, 0f), Vector3.up, r * 0.86f, 24, T(1f));
            k.EndGroup();
            if (!k.Detail) return;
            // The crop forms, laid out for a 0.5 m plot and squeezed into the pot's mouth.
            var origin = new Vector3(0f, soil + 0.01f, 0f);
            Matrix4x4 saved = k.Matrix;
            k.Matrix = saved * Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(0.85f, 1.1f, 0.62f)) * Matrix4x4.Translate(-origin);
            CropForms(k, 0.5f, origin);
            k.Matrix = saved;
        }

        // ------------------------------------------------------------ folding barricade

        /// <summary>
        /// A folding barricade set up: two A-frames of legs hinged at the top, a striped board across the front, a plain
        /// rail low down and one behind, rubber feet.
        /// </summary>
        public static void FoldingBarricade(StructureKit k, float sx, float sy, float sz, Color tone)
        {
            float hx = sx * 0.5f, spread = sz * 0.5f - 0.04f;
            const float apex = 1.0f;
            float lean = Mathf.Atan2(spread, apex) * Mathf.Rad2Deg;
            Color wood = Scale(tone, 0.95f);
            int salt = 0;
            foreach (float x in new[] { -hx + 0.15f, hx - 0.15f })
            {
                foreach (float zs in new[] { -1f, 1f })
                {
                    k.Beam(S.Timber, new Vector3(x, 0.02f, zs * spread), new Vector3(x, apex, 0f), Vector3.right, 0.035f, 0.07f, Board(k, salt++, wood), 0.004f);
                    k.Cylinder(S.Rubber, new Vector3(x, 0f, zs * spread), new Vector3(x, 0.04f, zs * spread * 0.98f), 0.03f, 0.028f, 8, T(0.25f));
                }
                // The hinge pin through the tops of both legs.
                k.Cylinder(S.Metal, new Vector3(x - 0.03f, apex - 0.02f, 0f), new Vector3(x + 0.03f, apex - 0.02f, 0f), 0.016f, 0.016f, 10, T(0.5f));
                // A chain keeps the legs from spreading too far.
                k.Tube(S.Metal, new[] { new Vector3(x, 0.4f, spread * 0.6f), new Vector3(x, 0.34f, 0f), new Vector3(x, 0.4f, -spread * 0.6f) }, 0.004f, 4, T(0.45f));
            }
            // Boards on both legs' faces, tilted with them, so it reads as a barrier from either side: a striped one at
            // the top and a plain one lower down.
            Vector3 Face(float y, float side) => new Vector3(0f, y, side * (spread * (1f - y / apex) + 0.032f));
            const int stripes = 10;
            foreach (float side in new[] { 1f, -1f })
            {
                Quaternion tilt = Quaternion.Euler(-side * lean, 0f, 0f);
                k.Box(S.Timber, Face(0.82f, side), new Vector3(sx, 0.2f, 0.025f), Board(k, side > 0f ? 20 : 23, tone), 0.006f, tilt);
                k.Box(S.Timber, Face(0.42f, side), new Vector3(sx, 0.14f, 0.025f), Board(k, side > 0f ? 21 : 22, Scale(tone, 0.92f)), 0.006f, tilt);
                Vector3 c = Face(0.82f, side) + tilt * new Vector3(0f, 0f, side * 0.0135f);
                for (int i = 0; i < stripes; i++)
                {
                    float x = -hx + sx * (i + 0.5f) / stripes;
                    Color paint = i % 2 == 0 ? Paint(0.84f, 0.66f, 0.12f) : Paint(0.12f, 0.12f, 0.12f);
                    k.Box(S.Paint, c + tilt * new Vector3(x, 0f, 0f), new Vector3(sx / stripes * 0.98f, 0.19f, 0.002f), paint, 0f, tilt);
                }
            }
        }
    }
}
