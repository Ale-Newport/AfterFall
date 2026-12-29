using System.Collections.Generic;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class CityMesher
    {
        /// <summary>
        /// Adds what the fall left in a chunk's streets to its trim meshes: no draw calls, materials or colliders of its
        /// own (worker thread). Burnt-out cars are not among it, they are salvage nodes of the world, nor the soot under them
        /// (<see cref="WreckSoot"/>); what broke off them is. Boarded and broken windows are painted only while nobody has touched them, and belong to their building.
        /// </summary>
        internal static void Aftermath(Kit kit, WorldLayout layout, ChunkContent c, List<DecorPiece> pieces, StreetWindows windows, Vector3 origin)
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
                    case DecorKind.Luggage: Luggage(cell.Close, layout, p); break;
                    case DecorKind.BoardedWindow:
                    case DecorKind.BrokenGlass: FallenWindow(kit, cell, c, p, windows, origin); break;
                    case DecorKind.Warning: Warning(cell.Close, p.Seed); break;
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

        /// <summary>So far from the road (m) the middle of something flat has to lie: before that the paving rises to the kerb stones and would cover it.</summary>
        private const float OffTheKerb = 1.1f;

        private static void Luggage(MeshBuilder m, WorldLayout layout, DecorPiece piece)
        {
            int seed = piece.Seed;
            Quaternion street = Quaternion.Euler(0f, piece.Yaw, 0f);
            bool Level(Vector3 there)
            {
                Vector3 off = street * there;
                return !layout.RoadWithin(piece.At.X + off.x, piece.At.Z + off.z, OffTheKerb);
            }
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
                // Whoever dropped it did not stop to close it: what was in it lies about, on the side where the paving is level.
                for (int c = 0; c < 3; c++)
                {
                    Vector3 there = at + turn * new Vector3(0.38f + 0.12f * c, 0f, -0.28f + 0.3f * c), beyond = at + turn * new Vector3(-0.38f - 0.12f * c, 0f, -0.28f + 0.3f * c);
                    if (Level(there) || Level(there = beyond)) Garment(m, there, Clothes[(seed / 7 + i + c) % Clothes.Length], seed + c * 31 + i);
                }
            }
        }

        // Something to wear, dropped.
        private static void Garment(MeshBuilder m, Vector3 at, Color colour, int seed)
        {
            Matrix4x4 there = m.Matrix;
            m.Matrix = there * Matrix4x4.TRS(at + Vector3.up * PavementSkin, Quaternion.Euler(0f, Hash(seed, 200) * 360f, 0f), Vector3.one);
            Lay(m, FallenShapes.Garment(i => Hash(seed, 210 + i)), _ => colour);
            m.Matrix = there;
        }

        /// <summary>The slabs and the dirt of a pavement are drawn up to this far above its ground.</summary>
        private const float PavementSkin = 0.014f;

        private static void Lay(MeshBuilder m, FallenShapes.Shape shape, System.Func<FallenShapes.Matter, Color> colour)
        {
            int first = m.VertexCount;
            foreach (FallenShapes.Corner c in shape.Corners)
                m.Vertex(new Vector3(c.At.X, c.At.Y, c.At.Z), new Vector3(c.Normal.X, c.Normal.Y, c.Normal.Z), colour(c.Of) * c.Shade);
            for (int i = 0; i < shape.Triangles.Count; i += 3) m.Triangle(first + shape.Triangles[i], first + shape.Triangles[i + 1], first + shape.Triangles[i + 2]);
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

        // Splinters on the ground: a strip as wide as it says, from one line in front of the wall to another.
        private static void Shards(MeshBuilder m, int seed, int n, float width, float from, float to)
        {
            Matrix4x4 there = m.Matrix;
            m.Matrix = there * Matrix4x4.Translate(Vector3.up * PavementSkin);
            Lay(m, FallenShapes.Splinters(i => Hash(seed, 30 + i), n, width, from, to), of => of == FallenShapes.Matter.Edge ? ShardEdge : ShardGlass);
            m.Matrix = there;
        }

        private static readonly Color ShardGlass = new Color(0.05f, 0.085f, 0.08f), ShardEdge = new Color(0.5f, 0.6f, 0.57f);
        private static readonly Color BurntTire = new Color(0.02f, 0.0195f, 0.019f), BurntRim = new Color(0.15f, 0.088f, 0.06f), RimHole = new Color(0.012f, 0.011f, 0.01f);

        // Round a burnt-out car, along its length: glass, and what fell off it. The soot under it is WreckSoot's.
        private static void CrashSite(MeshBuilder m, int seed)
        {
            Shards(m, seed, 60, 2.5f, -2.8f, 2.8f);
            float end = Hash(seed, 140) < 0.5f ? -1f : 1f;
            m.Color = new Color(0.11f, 0.05f, 0.028f);
            m.Box(new Vector3(0.15f, 0.07f, end * 2.62f), new Vector3(1.5f, 0.1f, 0.09f), Quaternion.Euler(6f, (Hash(seed, 141) - 0.5f) * 46f, 4f));
            // A wheel, burnt down to the rim, on its side and not quite level.
            var hub = new Vector3((Hash(seed, 142) - 0.5f) * 1.5f, PavementSkin - 0.004f, -end * (2.45f + 0.2f * Hash(seed, 143)));
            Matrix4x4 there = m.Matrix;
            m.Matrix = there * Matrix4x4.TRS(hub, Quaternion.Euler(1.5f, Hash(seed, 144) * 360f, 2.2f), Vector3.one);
            Lay(m, FallenShapes.Wheel(i => Hash(seed, 150 + i)), of => of == FallenShapes.Matter.Tire ? BurntTire : of == FallenShapes.Matter.Hole ? RimHole : BurntRim);
            m.Matrix = there;
        }
    }
}
