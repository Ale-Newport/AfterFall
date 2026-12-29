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
    /// The models of bags and vessels are walls that are drawn from outside alone. Where a bag has no lid, or a vessel no
    /// inside, one looks right through it at the ground.
    /// </summary>
    public class BagShapeTests
    {
        private const int Cells = 128;

        private static IEnumerable<string> Bags() => ItemShapes.All.Where(s => s.Group == "bags").Select(s => s.Name);

        [Test]
        public void EveryBag_IsClosed_FromAllSides([ValueSource(nameof(Bags))] string shape) => IsClosed(shape);

        [Test]
        public void EveryVessel_HasAnInside([Values("bucket", "glass", "mug", "cup", "bowl", "funnel", "strainer", "ladle", "pot", "pan", "wall_mirror")] string shape) => IsClosed(shape);

        private static void IsClosed(string shape)
        {
            ItemModel model = ItemShapes.Build(new ItemArt { Shape = shape });
            Assert.IsFalse(model.Fallback, shape);
            foreach (P3 view in new[] { new P3(0f, -1f, 0f), new P3(0f, 0f, -1f), new P3(0f, 0f, 1f), new P3(1f, 0f, 0f), new P3(-1f, 0f, 0f), new P3(-0.5f, -0.7f, -0.5f), new P3(0.4f, -0.8f, 0.5f) })
                Assert.Less(SeenThrough(model.Mesh, view.Normalized(P3.Up)), 0.005f, $"{shape}, looking along {view.X}, {view.Y}, {view.Z}");
        }

        [Test]
        public void AnOpenTop_IsFound()
        {
            var open = new ItemMesh();
            Prim.Lathe(open, Xf.Identity, new[] { 0.1f, 0.1f }, new[] { 0f, 0.3f }, 16, new Rgba(0.5f, 0.5f, 0.5f), null, true, false);
            Assert.Greater(SeenThrough(open, new P3(0f, -1f, 0f)), 0.9f);
            var closed = new ItemMesh();
            Prim.Lathe(closed, Xf.Identity, new[] { 0.1f, 0.1f }, new[] { 0f, 0.3f }, 16, new Rgba(0.5f, 0.5f, 0.5f));
            Assert.Less(SeenThrough(closed, new P3(0f, -1f, 0f)), 0.005f);
        }

        /// <summary>The share of an outline in which the nearest face looks away from the eye, so that it is not drawn.</summary>
        private static float SeenThrough(ItemMesh m, P3 view)
        {
            P3 right = P3.Cross(MathF.Abs(view.Y) > 0.9f ? new P3(0f, 0f, 1f) : P3.Up, view).Normalized(P3.Right), up = P3.Cross(view, right);
            P3[] at = m.Positions.Select(p => new P3(P3.Dot(p, right), P3.Dot(p, up), P3.Dot(p, view))).ToArray();
            float x0 = at.Min(p => p.X), y0 = at.Min(p => p.Y), cell = MathF.Max(at.Max(p => p.X) - x0, at.Max(p => p.Y) - y0) / Cells;
            var depth = Enumerable.Repeat(float.MaxValue, Cells * Cells).ToArray();
            var away = new bool[Cells * Cells];
            foreach (List<int> t in m.Triangles.Values)
                for (int i = 0; i < t.Count; i += 3)
                {
                    P3 a = at[t[i]], b = at[t[i + 1]], c = at[t[i + 2]];
                    bool back = P3.Dot(P3.Cross(m.Positions[t[i + 1]] - m.Positions[t[i]], m.Positions[t[i + 2]] - m.Positions[t[i]]), view) > 0f;
                    float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                    if (MathF.Abs(area) < 1e-12f) continue;
                    int left = Cell(MathF.Min(a.X, MathF.Min(b.X, c.X)) - x0, cell), last = Cell(MathF.Max(a.X, MathF.Max(b.X, c.X)) - x0, cell);
                    int low = Cell(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) - y0, cell), high = Cell(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) - y0, cell);
                    for (int y = low; y <= high; y++)
                        for (int x = left; x <= last; x++)
                        {
                            float px = x0 + (x + 0.5f) * cell - a.X, py = y0 + (y + 0.5f) * cell - a.Y;
                            float u = (px * (c.Y - a.Y) - (c.X - a.X) * py) / area, v = ((b.X - a.X) * py - px * (b.Y - a.Y)) / area;
                            if (u < 0f || v < 0f || u + v > 1f) continue;
                            float z = a.Z + (b.Z - a.Z) * u + (c.Z - a.Z) * v;
                            int k = y * Cells + x;
                            // Of two faces in one place the one that is drawn counts.
                            if (z > depth[k] + 1e-4f || (z > depth[k] - 1e-4f && back)) continue;
                            depth[k] = MathF.Min(z, depth[k]);
                            away[k] = back;
                        }
                }
            return away.Count(x => x) / (float)Math.Max(1, depth.Count(z => z < float.MaxValue));
        }

        private static int Cell(float along, float cell) => Math.Max(0, Math.Min(Cells - 1, (int)(along / cell)));
    }
}
