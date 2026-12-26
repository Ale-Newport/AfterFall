using System.Linq;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>The trees and bushes grown in code: always the same, whole, and alike in all their levels of detail.</summary>
    public class WoodsTests
    {
        [Test]
        public void EveryTreeGrowsTheSameTwiceAndStaysAlikeFromAfar()
        {
            for (int shape = 0; shape < TreeForge.Shapes; shape++)
            {
                TreeForge.ShapeAt(shape, out TreeKind kind, out int variant);
                Assert.AreEqual(shape, TreeForge.ShapeIndex(kind, variant));
                TreeModel near = TreeForge.Grow(kind, variant, 0), again = TreeForge.Grow(kind, variant, 0);
                CollectionAssert.AreEqual(near.Bark.Points, again.Bark.Points);
                CollectionAssert.AreEqual(near.Crown.Points, again.Crown.Points);
                int triangles = int.MaxValue;
                for (int level = 0; level < TreeForge.Levels; level++)
                {
                    TreeModel t = level == 0 ? near : TreeForge.Grow(kind, variant, level);
                    Whole(t.Bark, $"{kind} {variant} level {level} wood");
                    Whole(t.Crown, $"{kind} {variant} level {level} leaves");
                    int count = (t.Bark.Triangles.Count + t.Crown.Triangles.Count) / 3;
                    Assert.Less(count, triangles, $"{kind} {variant}: level {level} is no simpler than the one before");
                    triangles = count;
                    Assert.AreEqual(near.Height, t.Height, near.Height * 0.12f, $"{kind} {variant} level {level}: height");
                }
            }
        }

        [Test]
        public void UndergrowthAndStumpsAreWhole()
        {
            for (int kind = 0; kind < TreeForge.ShrubKinds; kind++)
                for (int variant = 0; variant < TreeForge.ShrubVariants; variant++)
                    for (int level = 0; level < TreeForge.ShrubLevels; level++)
                    {
                        TreeModel t = TreeForge.Grow((ShrubKind)kind, variant, level);
                        Assert.Greater(t.Bark.Triangles.Count + t.Crown.Triangles.Count, 0);
                        Whole(t.Bark, $"{(ShrubKind)kind} {variant} level {level} wood");
                        Whole(t.Crown, $"{(ShrubKind)kind} {variant} level {level} leaves");
                    }
            for (int shape = 0; shape < TreeForge.Shapes; shape++)
            {
                TreeForge.ShapeAt(shape, out TreeKind kind, out int variant);
                TreeModel stump = TreeForge.CutStump(kind, variant);
                Whole(stump.Bark, $"{kind} {variant} stump");
                Assert.That(stump.Height, Is.InRange(0.35f, 0.8f), $"{kind} {variant} stump");
            }
        }

        [Test]
        public void EveryModelHasItsMeshes()
        {
            for (int model = 0; model < WoodsKit.Models; model++)
                for (int level = 0; level < WoodsKit.Levels; level++)
                {
                    WoodsKit.Look look = WoodsKit.Get(model, level);
                    Assert.IsNotNull(look.Mesh, $"model {model} level {level}");
                    Assert.IsTrue(look.Wood || look.Leaves);
                    Assert.AreEqual(look.Leaves, look.Mesh.GetIndexCount(1) > 0);
                }
            Assert.IsTrue(WoodsKit.Bark.enableInstancing && WoodsKit.Crown.enableInstancing);
            for (int i = 0; i < WoodsKit.Trees; i++) Assert.That(WoodsKit.CardHeight[i], Is.EqualTo(WoodsKit.Heights[i]).Within(0.2f));
        }

        private static void Whole(TreeMesh m, string what)
        {
            Assert.IsTrue(m.Triangles.All(i => i >= 0 && i < m.Points.Count), what + ": corner without a point");
            Assert.Less(m.Points.Count, 65000, what);
            for (int i = 0; i < m.Points.Count; i++)
            {
                Assert.IsFalse(float.IsNaN(m.Points[i].X + m.Points[i].Y + m.Points[i].Z + m.Normals[i].X + m.Uvs[i].X + m.Uvs[i].Y + m.Colours[i].X + m.Sway[i].X), what + ": not a number");
                Assert.AreEqual(1f, m.Normals[i].Length(), 0.02f, what + ": normal");
                Assert.That(m.Colours[i].W, Is.InRange(0f, 1.001f), what + ": openness");
            }
        }
    }
}
