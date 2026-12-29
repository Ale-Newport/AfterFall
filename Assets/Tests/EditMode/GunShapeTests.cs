using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// A gun is made of a few simple parts. Seen from the side they have to be one thing: a slide that hovers a finger's breadth over
    /// the grip shows the sky between them.
    /// </summary>
    public class GunShapeTests
    {
        /// <summary>The side of a cell of the outline (m): a gap of a millimetre and a half is found.</summary>
        private const float Cell = 0.0005f;

        private static IEnumerable<string> Shaped(params string[] shapes) => TestSupport.Content.Items.All.Where(d => d.Art != null && shapes.Contains(d.Art.Shape)).Select(d => d.Id);

        private static IEnumerable<string> Guns() => Shaped("pistol", "revolver", "long_gun");

        private static IEnumerable<string> Handguns() => Shaped("pistol", "revolver");

        private static ItemMesh Mesh(string id) => ItemShapes.Build(TestSupport.Content.Items.Get(id)).Mesh;

        [Test]
        public void EveryKindOfGun_IsLookedAt() => Assert.GreaterOrEqual(Guns().Select(id => TestSupport.Content.Items.Get(id).Art.Shape).Distinct().Count(), 3);

        [Test]
        public void AGun_IsOnePiece_FromTheSide([ValueSource(nameof(Guns))] string id) => Assert.AreEqual(1, Pieces(Mesh(id)), id);

        /// <summary>From above the backstrap to before the trigger there is no line of sky between the hand and the slide.</summary>
        [Test]
        public void TheSlideOfAHandgun_LiesOnItsFrame([ValueSource(nameof(Handguns))] string id)
        {
            bool[,] full = Outline(Mesh(id), out float left, out float low);
            for (float x = -0.005f; x <= 0.045f; x += 0.005f)
            {
                int column = (int)((x - left) / Cell), parts = 0;
                for (int y = 1; y < full.GetLength(1); y++)
                    if (full[column, y] && !full[column, y - 1]) parts++;
                Assert.AreEqual(1, parts, $"{id}: a gap over the grip, {x * 1000f:0} mm ahead of its middle");
            }
        }

        [Test]
        public void TwoPartsWithAGap_AreTwoPieces()
        {
            var m = new ItemMesh();
            Prim.Box(m, Xf.Identity, 0.1f, 0.02f, 0.02f, new Rgba(0.5f, 0.5f, 0.5f));
            Prim.Box(m, Xf.Move(0f, 0.0225f, 0f), 0.1f, 0.02f, 0.02f, new Rgba(0.5f, 0.5f, 0.5f));
            Assert.AreEqual(2, Pieces(m), "two and a half millimetres apart");
        }

        /// <summary>What a mesh covers when it is looked at along Z, with a free cell all round.</summary>
        private static bool[,] Outline(ItemMesh m, out float left, out float low)
        {
            left = m.Positions.Min(p => p.X) - 2f * Cell;
            low = m.Positions.Min(p => p.Y) - 2f * Cell;
            var full = new bool[(int)((m.Positions.Max(p => p.X) - left) / Cell) + 3, (int)((m.Positions.Max(p => p.Y) - low) / Cell) + 3];
            foreach (List<int> t in m.Triangles.Values)
                for (int i = 0; i < t.Count; i += 3)
                {
                    P3 a = m.Positions[t[i]], b = m.Positions[t[i + 1]], c = m.Positions[t[i + 2]];
                    float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                    if (MathF.Abs(area) < 1e-12f) continue;
                    int x0 = (int)((MathF.Min(a.X, MathF.Min(b.X, c.X)) - left) / Cell), x1 = (int)((MathF.Max(a.X, MathF.Max(b.X, c.X)) - left) / Cell);
                    int y0 = (int)((MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) - low) / Cell), y1 = (int)((MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) - low) / Cell);
                    for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++)
                        {
                            float px = left + (x + 0.5f) * Cell - a.X, py = low + (y + 0.5f) * Cell - a.Y;
                            float u = (px * (c.Y - a.Y) - (c.X - a.X) * py) / area, v = ((b.X - a.X) * py - px * (b.Y - a.Y)) / area;
                            if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0001f) full[x, y] = true;
                        }
                }
            return full;
        }

        private static int Pieces(ItemMesh m)
        {
            bool[,] full = Outline(m, out _, out _);
            int wide = full.GetLength(0), high = full.GetLength(1), pieces = 0;
            var open = new Stack<(int X, int Y)>();
            for (int x = 0; x < wide; x++)
                for (int y = 0; y < high; y++)
                {
                    if (!full[x, y]) continue;
                    pieces++;
                    full[x, y] = false;
                    open.Push((x, y));
                    while (open.Count > 0)
                    {
                        (int cx, int cy) = open.Pop();
                        for (int dx = -1; dx <= 1; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                int nx = cx + dx, ny = cy + dy;
                                if (nx < 0 || ny < 0 || nx >= wide || ny >= high || !full[nx, ny]) continue;
                                full[nx, ny] = false;
                                open.Push((nx, ny));
                            }
                    }
                }
            return pieces;
        }
    }
}
