using System.Collections.Generic;
using Afterfall.Domain.Outbreak;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class CityMesher
    {
        /// <summary>
        /// Adds what the fall left in a chunk's streets to its trim meshes: no draw calls, materials or colliders of its
        /// own (worker thread). Burnt-out cars are not among it, they are salvage nodes of the world; the soot and what broke
        /// off them are.
        /// </summary>
        internal static void Aftermath(Kit kit, List<DecorPiece> pieces, Vector3 origin)
        {
            foreach (DecorPiece p in pieces)
            {
                kit.Matrix = Matrix4x4.TRS(new Vector3(p.At.X, p.At.Y, p.At.Z) - origin, Quaternion.Euler(0f, p.Yaw, 0f), Vector3.one);
                Kit.Cell cell = kit.StreetCell;
                switch (p.Kind)
                {
                    case DecorKind.Wreck: CrashSite(cell.Close, p.Seed); break;
                    case DecorKind.Papers: Papers(cell.Close, p.Seed, p.Drift); break;
                    case DecorKind.PoliceTape: PoliceTape(cell, p.Seed); break;
                    case DecorKind.Luggage: Luggage(cell.Close, p.Seed); break;
                    case DecorKind.BoardedWindow: Boards(cell.Close, p.Seed); break;
                    case DecorKind.Warning: Warning(cell.Close, p.Seed); break;
                    case DecorKind.BrokenGlass: BrokenGlass(cell.Close, p.Seed); break;
                    case DecorKind.Body: SheetedBody(cell.Close, p.Seed); break;
                }
            }
            kit.Matrix = Matrix4x4.identity;
        }

        private static Vector3 Turn(float degrees, float x, float y, float z) => Quaternion.Euler(0f, degrees, 0f) * new Vector3(x, y, z);

        // Newspaper, letters and the yellow leaflets of the evacuation: blown about, or swept into a heap along the wall behind them
        // (0.4 m back), where some of them stand.
        private static void Papers(MeshBuilder m, int seed, bool drift)
        {
            int n = drift ? 17 : 13;
            for (int i = 0; i < n; i++)
            {
                float turn = Hash(seed, i) * 360f, across = Hash(seed, i + 40), kind = Hash(seed, i + 100);
                float x = (Hash(seed, i + 20) - 0.5f) * (drift ? 1.7f : 2.8f), z = drift ? -0.32f + 0.75f * across * across * across : (across - 0.5f) * 1.7f;
                float lift = 0.03f + 0.004f * i, curl = 0.015f + 0.05f * Hash(seed, i + 60), w = 0.105f, l = 0.15f;
                float shade = 0.42f + 0.3f * Hash(seed, i + 80);
                if (kind < 0.3f)
                {
                    w = 0.19f;
                    l = 0.28f;
                    shade *= 0.72f;
                }
                m.Color = kind > 0.8f ? new Color(shade, shade * 0.72f, shade * 0.16f) : new Color(shade, shade * 0.97f, shade * 0.86f);
                var at = new Vector3(x, 0f, z);
                if (drift && across < 0.42f && i % 2 == 0)
                {
                    // Pressed against the wall, its top bent over.
                    Vector3 side = Turn((Hash(seed, i + 120) - 0.5f) * 34f, w, 0f, 0f), foot = new Vector3(x, 0.02f, -0.26f + 0.06f * across), top = new Vector3(x, 1.7f * l, -0.37f);
                    m.Quad(foot + side, top + side, top - side, foot - side);
                    continue;
                }
                m.Quad(at + Turn(turn, -w, lift, -l), at + Turn(turn, -w, lift, l), at + Turn(turn, w, lift + curl, l), at + Turn(turn, w, lift + curl * 0.4f, -l));
            }
        }

        // Two posts and a sagging striped ribbon. Seen from both sides.
        private static void PoliceTape(Kit.Cell cell, int seed)
        {
            MeshBuilder p = cell.Posts;
            for (int s = -1; s <= 1; s += 2)
            {
                p.Color = new Color(0.55f, 0.16f, 0.02f);
                p.Cylinder(new Vector3(s * 1.45f, 0f, 0f), new Vector3(s * 1.45f, 1.05f, 0f), 0.035f, 0.03f, 6);
                p.Color = new Color(0.03f, 0.03f, 0.03f);
                p.Cylinder(new Vector3(s * 1.45f, 0f, 0f), new Vector3(s * 1.45f, 0.06f, 0f), 0.17f, 0.15f, 6);
            }
            MeshBuilder m = cell.Close;
            const int parts = 7;
            Vector3 At(int i, float top)
            {
                float t = i / (float)parts, sag = 4f * t * (1f - t);
                return new Vector3(-1.45f + 2.9f * t, 0.98f - 0.16f * sag + top, 0.05f * sag * (Hash(seed, 1) - 0.5f));
            }
            for (int i = 0; i < parts; i++)
            {
                m.Color = (i & 1) == 0 ? new Color(0.72f, 0.5f, 0.02f) : new Color(0.02f, 0.02f, 0.02f);
                Vector3 a = At(i, 0f), b = At(i, 0.075f), c = At(i + 1, 0.075f), d = At(i + 1, 0f);
                m.Quad(a, b, c, d);
                m.Quad(a, d, c, b);
            }
        }

        private static readonly Color[] Cases =
        {
            new Color(0.16f, 0.035f, 0.03f), new Color(0.03f, 0.05f, 0.11f), new Color(0.12f, 0.075f, 0.035f), new Color(0.035f, 0.04f, 0.035f), new Color(0.05f, 0.1f, 0.085f)
        };

        private static readonly Color[] Clothes =
        {
            new Color(0.32f, 0.3f, 0.27f), new Color(0.05f, 0.075f, 0.16f), new Color(0.24f, 0.05f, 0.045f), new Color(0.2f, 0.17f, 0.07f), new Color(0.06f, 0.06f, 0.065f)
        };

        private static void Luggage(MeshBuilder m, int seed)
        {
            int n = Hash(seed, 0) < 0.55f ? 1 : 2;
            var black = new Color(0.02f, 0.02f, 0.02f);
            for (int i = 0; i < n; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, Hash(seed, i + 3) * 360f, 0f);
                var at = new Vector3((i - (n - 1) * 0.5f) * 0.68f, 0f, (Hash(seed, i + 6) - 0.5f) * 0.4f);
                bool lies = Hash(seed, i + 9) < 0.55f;
                float k = 0.82f + 0.26f * Hash(seed, i + 15);
                Vector3 size = lies ? new Vector3(0.46f, 0.22f, 0.66f) * k : new Vector3(0.46f, 0.66f, 0.22f) * k;
                m.Color = Cases[(seed + i) % Cases.Length];
                m.Box(at + Vector3.up * (size.y * 0.5f + (lies ? 0f : 0.035f)), size, turn, 0.03f);
                m.Color = black;
                m.Box(at + turn * (lies ? new Vector3(0f, size.y * 0.5f, size.z * 0.53f) : new Vector3(0f, size.y + 0.06f, 0f)), lies ? new Vector3(0.17f, 0.04f, 0.04f) : new Vector3(0.17f, 0.05f, 0.04f), turn);
                // A strap round it, or the wheels it stands on.
                if (lies) m.Box(at + turn * new Vector3(0f, size.y * 0.5f, size.z * 0.24f), new Vector3(size.x + 0.012f, size.y + 0.012f, 0.045f), turn);
                else
                {
                    for (int s = -1; s <= 1; s += 2) m.Box(at + turn * new Vector3(s * size.x * 0.36f, 0.02f, 0f), new Vector3(0.05f, 0.05f, size.z * 0.8f), turn);
                    continue;
                }
                // Whoever dropped it did not stop to close it: what was in it lies about.
                for (int c = 0; c < 3; c++) Garment(m, at + turn * new Vector3(0.38f + 0.12f * c, 0f, -0.28f + 0.3f * c), Clothes[(seed / 7 + i + c) % Clothes.Length], seed + c * 31 + i);
            }
        }

        // Something to wear, dropped: a low crumpled patch.
        private static void Garment(MeshBuilder m, Vector3 at, Color colour, int seed)
        {
            const int points = 7;
            float turn = Hash(seed, 200) * 6.28f, stretch = 0.75f + 0.5f * Hash(seed, 201);
            Vector3 Rim(int i)
            {
                float a = turn - (i % points) * 2f * Mathf.PI / points, r = 0.17f + 0.13f * Hash(seed, 210 + i % points);
                return at + new Vector3(Mathf.Cos(a) * r * stretch, 0.022f, Mathf.Sin(a) * r / stretch);
            }
            var hub = at + new Vector3(0f, 0.075f + 0.05f * Hash(seed, 202), 0f);
            for (int i = 0; i < points; i++)
            {
                m.Color = colour * (0.75f + 0.5f * Hash(seed, 220 + i));
                m.Tri(hub, Rim(i), Rim(i + 1));
            }
        }

        // Planks across a ground-floor window (1.6 by 1.4 m, its middle 1.75 m up), proud of a shop's glazing.
        private static void Boards(MeshBuilder m, int seed)
        {
            if (Hash(seed, 40) < 0.28f)
            {
                // A sheet of plywood with two battens over it.
                float tone = 0.8f + 0.35f * Hash(seed, 41);
                m.Color = new Color(0.3f * tone, 0.205f * tone, 0.11f * tone);
                m.Box(new Vector3(0f, 1.76f, 0.125f), new Vector3(1.74f, 1.44f, 0.02f), Quaternion.Euler(0f, 0f, (Hash(seed, 42) - 0.5f) * 3f));
                m.Color = new Color(0.17f * tone, 0.105f * tone, 0.055f * tone);
                for (int s = -1; s <= 1; s += 2)
                    m.Box(new Vector3(0f, 1.76f + s * 0.46f, 0.15f), new Vector3(1.94f, 0.11f, 0.03f), Quaternion.Euler(0f, 0f, (Hash(seed, 44 + s) - 0.5f) * 7f));
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                float shade = 0.7f + 0.5f * Hash(seed, i);
                m.Color = new Color(0.2f * shade, 0.125f * shade, 0.065f * shade);
                float tilt = (Hash(seed, i + 10) - 0.5f) * 15f, y = 1.24f + i * 0.35f;
                m.Box(new Vector3((Hash(seed, i + 20) - 0.5f) * 0.2f, y, 0.135f + 0.012f * (i & 1)), new Vector3(1.9f, 0.19f, 0.03f), Quaternion.Euler(0f, 0f, tilt));
            }
        }

        // A cross in spray paint, with runs under it, on the wall between two windows.
        private static void Warning(MeshBuilder m, int seed)
        {
            m.Color = new Color(0.42f, 0.012f, 0.01f);
            float k = 0.9f + 0.2f * Hash(seed, 0);
            foreach (float tilt in new[] { 43f + 6f * Hash(seed, 1), -43f - 6f * Hash(seed, 2) })
            {
                Quaternion q = Quaternion.Euler(0f, 0f, tilt);
                Vector3 c = new Vector3(0f, 1.62f, 0.02f), u = q * new Vector3(0.055f, 0f, 0f), v = q * new Vector3(0f, 0.5f * k, 0f);
                m.Quad(c + u - v, c + u + v, c - u + v, c - u - v);
            }
            for (int i = 0; i < 4; i++)
            {
                float x = -0.3f + 0.2f * i, y = 1.34f + 0.1f * Hash(seed, i + 4), drop = 0.1f + 0.28f * Hash(seed, i + 8);
                m.Quad(new Vector3(x + 0.012f, y - drop, 0.018f), new Vector3(x + 0.012f, y, 0.018f), new Vector3(x - 0.012f, y, 0.018f), new Vector3(x - 0.012f, y - drop, 0.018f));
            }
        }

        // A ragged hole where the pane was, cracks running out from it, and the pane on the pavement.
        private static void BrokenGlass(MeshBuilder m, int seed)
        {
            var hub = new Vector3((Hash(seed, 0) - 0.5f) * 0.3f, 1.72f + (Hash(seed, 20) - 0.5f) * 0.2f, 0.125f);
            const int points = 16;
            Vector3 Rim(int i, float more = 0f)
            {
                i %= points;
                float a = -(i + 0.5f * (Hash(seed, i + 130) - 0.5f)) * 2f * Mathf.PI / points, r = 0.5f + 0.5f * Hash(seed, i + 1) + more;
                return new Vector3(Mathf.Clamp(hub.x + Mathf.Cos(a) * 0.78f * r, -0.8f, 0.8f), Mathf.Clamp(hub.y + Mathf.Sin(a) * 0.68f * r, 1.02f, 2.46f), hub.z);
            }
            m.Color = new Color(0.006f, 0.007f, 0.008f);
            for (int i = 0; i < points; i++) m.Tri(hub, Rim(i + 1), Rim(i));
            m.Color = new Color(0.3f, 0.34f, 0.34f);
            for (int i = 0; i < points; i += 2)
            {
                Vector3 from = Rim(i), to = Rim(i, 0.25f + 0.4f * Hash(seed, i + 150)), aside = new Vector3(-(to - from).y, (to - from).x, 0f).normalized * 0.011f;
                m.Tri(from + aside, to, from - aside);
                m.Tri(from - aside, to, from + aside);
            }
            Shards(m, seed, 20, 1.9f, 0.25f, 1.2f);
        }

        // Splinters on the ground: a strip as wide as it says, from one line in front of the wall to another.
        private static void Shards(MeshBuilder m, int seed, int n, float width, float from, float to)
        {
            for (int i = 0; i < n; i++)
            {
                float shade = 0.22f + 0.4f * Hash(seed, i + 30), size = 0.04f + 0.12f * Hash(seed, i + 50), turn = Hash(seed, i + 70) * 360f;
                m.Color = new Color(shade * 0.85f, shade, shade);
                var at = new Vector3((Hash(seed, i + 90) - 0.5f) * width, 0.03f, from + (to - from) * Hash(seed, i + 110));
                m.Tri(at + Turn(turn, 0f, 0f, size), at + Turn(turn, size * 0.7f, 0.01f, -size * 0.5f), at + Turn(turn, -size * 0.6f, 0f, -size * 0.4f));
            }
        }

        // Round a burnt-out car, along its length: soot, glass, and what fell off it.
        private static void CrashSite(MeshBuilder m, int seed)
        {
            // Soot with an uneven edge, paler towards it, and flakes of it further out.
            const int points = 32;
            float bend = Hash(seed, 1) * 6f, bend2 = Hash(seed, 2) * 6f;
            Vector3 Rim(int i, float share, float up)
            {
                i %= points;
                float a = -i * 2f * Mathf.PI / points, r = share * (0.84f + 0.1f * Mathf.Sin(3f * a + bend) + 0.07f * Mathf.Sin(7f * a + bend2) + 0.05f * (Hash(seed, i + 3) - 0.5f));
                return new Vector3(Mathf.Cos(a) * 1.55f * r, up, Mathf.Sin(a) * 3.05f * r);
            }
            for (int i = 0; i < points; i++)
            {
                m.Color = new Color(0.078f, 0.073f, 0.066f);
                m.Quad(Rim(i, 0.68f, 0.02f), Rim(i, 1f, 0.016f), Rim(i + 1, 1f, 0.016f), Rim(i + 1, 0.68f, 0.02f));
                m.Color = new Color(0.026f, 0.025f, 0.023f);
                m.Tri(new Vector3(0f, 0.024f, 0f), Rim(i, 0.7f, 0.022f), Rim(i + 1, 0.7f, 0.022f));
            }
            for (int i = 0; i < 16; i++)
            {
                float a = Hash(seed, i + 200) * 2f * Mathf.PI, r = 0.85f + 0.3f * Hash(seed, i + 220), size = 0.05f + 0.1f * Hash(seed, i + 240), turn = Hash(seed, i + 260) * 360f;
                var at = new Vector3(Mathf.Cos(a) * 1.55f * r, 0.017f, Mathf.Sin(a) * 3.05f * r);
                m.Color = new Color(0.07f, 0.065f, 0.058f);
                m.Quad(at + Turn(turn, -size, 0f, -size * 0.6f), at + Turn(turn, -size * 0.7f, 0f, size), at + Turn(turn, size, 0f, size * 0.7f), at + Turn(turn, size * 0.8f, 0f, -size));
            }
            Shards(m, seed, 26, 2.5f, -2.8f, 2.8f);
            float end = Hash(seed, 140) < 0.5f ? -1f : 1f;
            m.Color = new Color(0.11f, 0.05f, 0.028f);
            m.Box(new Vector3(0.15f, 0.07f, end * 2.62f), new Vector3(1.5f, 0.1f, 0.09f), Quaternion.Euler(6f, (Hash(seed, 141) - 0.5f) * 46f, 4f));
            // A wheel, burnt down to the rim.
            var hub = new Vector3((Hash(seed, 142) - 0.5f) * 1.5f, 0f, -end * (2.45f + 0.2f * Hash(seed, 143)));
            m.Color = new Color(0.016f, 0.016f, 0.016f);
            m.Cylinder(hub, hub + new Vector3(0.03f, 0.17f, 0f), 0.31f, 0.3f, 12);
            m.Color = new Color(0.13f, 0.07f, 0.045f);
            m.Cylinder(hub + Vector3.up * 0.15f, hub + new Vector3(0.03f, 0.185f, 0f), 0.18f, 0.16f, 10);
        }

        private static void SheetedBody(MeshBuilder m, int seed)
        {
            m.Color = new Color(0.075f, 0.01f, 0.008f);
            m.Quad(new Vector3(-0.5f, 0.022f, 0.15f), new Vector3(-0.36f, 0.022f, 0.86f), new Vector3(0.44f, 0.022f, 0.92f), new Vector3(0.56f, 0.022f, 0.24f));
            float shade = 0.42f + 0.16f * Hash(seed, 0);
            m.Color = new Color(shade, shade * 0.97f, shade * 0.88f);
            // One sheet: a flat hem on the ground, the body, the head and the feet under it.
            m.Box(new Vector3(0f, 0.035f, 0f), new Vector3(0.92f, 0.03f, 2.02f), Quaternion.Euler(0f, 4f * (Hash(seed, 1) - 0.5f), 0f));
            float Fold(Vector3 d) => 1f + 0.09f * Mathf.Sin(d.x * 9f + seed % 7) * Mathf.Cos(d.z * 7f);
            m.Sphere(new Vector3(0f, 0.05f, 0.22f), new Vector3(0.33f, 0.24f, 0.62f), 2, true, Fold);
            m.Sphere(new Vector3(0f, 0.05f, -0.45f), new Vector3(0.26f, 0.17f, 0.56f), 1, true, Fold);
            m.Sphere(new Vector3(0.02f, 0.06f, 0.82f), new Vector3(0.17f, 0.2f, 0.19f), 1, true);
            m.Sphere(new Vector3(0.01f, 0.06f, -0.9f), new Vector3(0.17f, 0.21f, 0.12f), 1, true);
        }
    }
}
