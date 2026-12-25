using System.Collections.Generic;
using Afterfall.Domain.Outbreak;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class CityMesher
    {
        /// <summary>
        /// Adds what the fall left in a chunk's streets to its trim meshes: no draw calls, materials or colliders of its
        /// own (worker thread). Burnt-out cars are not among it, they are salvage nodes of the world.
        /// </summary>
        internal static void Aftermath(Kit kit, List<DecorPiece> pieces, Vector3 origin)
        {
            foreach (DecorPiece p in pieces)
            {
                if (p.Kind == DecorKind.Wreck) continue;
                kit.Matrix = Matrix4x4.TRS(new Vector3(p.At.X, p.At.Y, p.At.Z) - origin, Quaternion.Euler(0f, p.Yaw, 0f), Vector3.one);
                Kit.Cell cell = kit.StreetCell;
                switch (p.Kind)
                {
                    case DecorKind.Papers: Papers(cell.Close, p.Seed); break;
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

        private static void Papers(MeshBuilder m, int seed)
        {
            for (int i = 0; i < 9; i++)
            {
                float turn = Hash(seed, i) * 360f, x = (Hash(seed, i + 20) - 0.5f) * 1.7f, z = (Hash(seed, i + 40) - 0.5f) * 1.3f;
                float lift = 0.03f + 0.004f * i, curl = 0.015f + 0.05f * Hash(seed, i + 60);
                float shade = 0.42f + 0.3f * Hash(seed, i + 80);
                m.Color = new Color(shade, shade * 0.97f, shade * 0.86f);
                var at = new Vector3(x, 0f, z);
                m.Quad(at + Turn(turn, -0.105f, lift, -0.15f), at + Turn(turn, -0.105f, lift, 0.15f),
                    at + Turn(turn, 0.105f, lift + curl, 0.15f), at + Turn(turn, 0.105f, lift + curl * 0.4f, -0.15f));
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
                p.Cylinder(new Vector3(s * 1.45f, 0f, 0f), new Vector3(s * 1.45f, 0.06f, 0f), 0.17f, 0.15f, 8);
            }
            MeshBuilder m = cell.Close;
            const int parts = 10;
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

        private static void Luggage(MeshBuilder m, int seed)
        {
            int n = 1 + (int)(Hash(seed, 0) * 2.99f);
            for (int i = 0; i < n; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, Hash(seed, i + 3) * 360f, 0f);
                var at = new Vector3((i - (n - 1) * 0.5f) * 0.68f, 0f, (Hash(seed, i + 6) - 0.5f) * 0.4f);
                bool lies = Hash(seed, i + 9) < 0.55f;
                Vector3 size = lies ? new Vector3(0.46f, 0.22f, 0.66f) : new Vector3(0.46f, 0.66f, 0.22f);
                m.Color = Cases[(seed + i) % Cases.Length];
                m.Box(at + Vector3.up * (size.y * 0.5f), size, turn, 0.03f);
                m.Color = new Color(0.02f, 0.02f, 0.02f);
                m.Box(at + turn * (lies ? new Vector3(0f, 0.11f, 0.35f) : new Vector3(0f, 0.685f, 0f)), lies ? new Vector3(0.17f, 0.04f, 0.04f) : new Vector3(0.17f, 0.05f, 0.04f), turn);
                if (!lies) continue;
                // Whoever dropped it did not stop to close it.
                m.Color = new Color(0.2f + 0.3f * Hash(seed, i + 12), 0.2f, 0.24f);
                m.Box(at + turn * new Vector3(0.36f, 0.03f, 0.05f), new Vector3(0.3f, 0.06f, 0.4f), turn * Quaternion.Euler(0f, 24f, 0f));
            }
        }

        // Planks across a ground-floor window (1.6 by 1.4 m, its middle 1.75 m up), proud of a shop's glazing.
        private static void Boards(MeshBuilder m, int seed)
        {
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

        // A hole where the pane was, and the pane on the pavement.
        private static void BrokenGlass(MeshBuilder m, int seed)
        {
            m.Color = new Color(0.006f, 0.007f, 0.008f);
            var hub = new Vector3((Hash(seed, 0) - 0.5f) * 0.4f, 1.75f, 0.125f);
            const int points = 9;
            Vector3 Rim(int i)
            {
                float a = -i * 2f * Mathf.PI / points, r = (i & 1) == 0 ? 1f : 0.55f + 0.25f * Hash(seed, i % points + 1);
                return new Vector3(Mathf.Clamp(hub.x + Mathf.Cos(a) * 0.72f * r, -0.76f, 0.76f), hub.y + Mathf.Sin(a) * 0.62f * r, hub.z);
            }
            for (int i = 0; i < points; i++) m.Tri(hub, Rim(i + 1), Rim(i));
            for (int i = 0; i < 14; i++)
            {
                float shade = 0.22f + 0.4f * Hash(seed, i + 30), size = 0.05f + 0.12f * Hash(seed, i + 50), turn = Hash(seed, i + 70) * 360f;
                m.Color = new Color(shade * 0.85f, shade, shade);
                var at = new Vector3((Hash(seed, i + 90) - 0.5f) * 1.9f, 0.03f, 0.25f + 0.95f * Hash(seed, i + 110));
                m.Tri(at + Turn(turn, 0f, 0f, size), at + Turn(turn, size * 0.7f, 0.01f, -size * 0.5f), at + Turn(turn, -size * 0.6f, 0f, -size * 0.4f));
            }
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
            m.Sphere(new Vector3(0f, 0.05f, -0.45f), new Vector3(0.26f, 0.17f, 0.56f), 2, true, Fold);
            m.Sphere(new Vector3(0.02f, 0.06f, 0.82f), new Vector3(0.17f, 0.2f, 0.19f), 1, true);
            m.Sphere(new Vector3(0.01f, 0.06f, -0.9f), new Vector3(0.17f, 0.21f, 0.12f), 1, true);
        }
    }
}
