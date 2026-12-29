using System;
using System.Collections.Generic;
using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The coarse saplings and bushes: they stand from a few steps away up to the edge of the undergrowth, so they must be the
    /// same plant as the fine ones, with no bare rods and no holes.
    /// </summary>
    public class ShrubLevelTests
    {
        private const float Cell = 0.06f;
        private const int Views = 8;

        private static readonly ShrubKind[] Leafy = { ShrubKind.YoungSpruce, ShrubKind.YoungBirch, ShrubKind.Hazel, ShrubKind.Bramble, ShrubKind.Berries, ShrubKind.BerriesPicked };

        // Which cells of a wall behind the plant its leaves cover, seen from one side.
        private static HashSet<(int, int)> Silhouette(TreeMesh m, float yaw)
        {
            var covered = new HashSet<(int, int)>();
            var right = new Vector3(MathF.Cos(yaw), 0f, MathF.Sin(yaw));
            for (int i = 0; i < m.Triangles.Count; i += 3)
            {
                Vector2 On(int corner)
                {
                    Vector3 p = m.Points[m.Triangles[i + corner]];
                    return new Vector2(Vector3.Dot(p, right), p.Y) / Cell;
                }
                Vector2 a = On(0), b = On(1), c = On(2);
                float whole = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                if (MathF.Abs(whole) < 1e-6f) continue;
                for (int y = (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y))); y <= MathF.Max(a.Y, MathF.Max(b.Y, c.Y)); y++)
                    for (int x = (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))); x <= MathF.Max(a.X, MathF.Max(b.X, c.X)); x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float u = ((p.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (p.Y - a.Y)) / whole, v = ((b.X - a.X) * (p.Y - a.Y) - (p.X - a.X) * (b.Y - a.Y)) / whole;
                        if (u >= 0f && v >= 0f && u + v <= 1f) covered.Add((x, y));
                    }
            }
            return covered;
        }

        [Test]
        public void FromAfar_APlantKeepsItsShape([ValueSource(nameof(Leafy))] ShrubKind kind)
        {
            for (int variant = 0; variant < TreeForge.ShrubVariants; variant++)
            {
                TreeModel fine = TreeForge.Grow(kind, variant, 0), coarse = TreeForge.Grow(kind, variant, 1);
                Assert.AreEqual(fine.Height, coarse.Height, fine.Height * 0.15f, $"{kind} {variant}: height");
                Assert.AreEqual(fine.Radius, coarse.Radius, fine.Radius * 0.25f, $"{kind} {variant}: reach");
                float worst = 1f, cover = 0f;
                for (int view = 0; view < Views; view++)
                {
                    float yaw = view * MathF.PI / Views;
                    HashSet<(int, int)> near = Silhouette(fine.Crown, yaw), far = Silhouette(coarse.Crown, yaw);
                    int both = 0;
                    foreach ((int, int) cell in near)
                        if (far.Contains(cell)) both++;
                    worst = MathF.Min(worst, both / (float)near.Count);
                    cover += far.Count / (float)near.Count / Views;
                }
                TestContext.WriteLine($"{kind} {variant}: {worst:0%} of the leaves stay at worst, from all sides they cover {cover:0%}, reach {fine.Radius:0.00} and {coarse.Radius:0.00} m; {(fine.Bark.Triangles.Count + fine.Crown.Triangles.Count) / 3} and {(coarse.Bark.Triangles.Count + coarse.Crown.Triangles.Count) / 3} triangles");
                Assert.Greater(worst, 0.65f, $"{kind} {variant}: holes in the coarse one");
                Assert.Less(cover, 1.3f, $"{kind} {variant}: the coarse one is a clump");
                Assert.Less(coarse.Bark.Triangles.Count + coarse.Crown.Triangles.Count, (fine.Bark.Triangles.Count + fine.Crown.Triangles.Count) * 0.6f, $"{kind} {variant}: what the coarse one saves");
            }
        }

        [Test]
        public void TheCoarseStemOfABirch_IsNowhereAThread()
        {
            // The one with a single stem, cut across at every height.
            TreeMesh bark = TreeForge.Grow(ShrubKind.YoungBirch, 1, 1).Bark;
            float top = 0f;
            foreach (Vector3 p in bark.Points) top = MathF.Max(top, p.Y);
            for (float y = 0.05f; y < top * 0.97f; y += 0.05f)
            {
                var cut = new List<Vector2>();
                for (int i = 0; i < bark.Triangles.Count; i += 3)
                    for (int side = 0; side < 3; side++)
                    {
                        Vector3 a = bark.Points[bark.Triangles[i + side]], b = bark.Points[bark.Triangles[i + (side + 1) % 3]];
                        if (a.Y < y == b.Y < y) continue;
                        Vector3 p = Vector3.Lerp(a, b, (y - a.Y) / (b.Y - a.Y));
                        cut.Add(new Vector2(p.X, p.Z));
                    }
                Assert.IsNotEmpty(cut, $"no stem at {y:0.00} m");
                float thin = float.MaxValue;
                for (int view = 0; view < 12; view++)
                {
                    var across = new Vector2(MathF.Cos(view * MathF.PI / 12f), MathF.Sin(view * MathF.PI / 12f));
                    float low = float.MaxValue, high = float.MinValue;
                    foreach (Vector2 p in cut)
                    {
                        low = MathF.Min(low, Vector2.Dot(p, across));
                        high = MathF.Max(high, Vector2.Dot(p, across));
                    }
                    thin = MathF.Min(thin, high - low);
                }
                Assert.Greater(thin, 0.018f, $"{y:0.00} m up");
            }
        }
    }
}
