using System;
using System.Linq;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The butchered heads: each stands on its neck with its face to the viewer, and one is told from another.</summary>
    public class AnimalHeadTests
    {
        private static ItemDefinition[] Heads => TestSupport.Content.Items.All.Where(i => i.Art != null && i.Art.Shape == "animal_head").ToArray();

        [Test]
        public void EveryHead_StandsOnItsNeck()
        {
            Assert.Greater(Heads.Length, 25);
            foreach (ItemDefinition d in Heads)
            {
                ItemModel m = ItemShapes.Build(d);
                Assert.IsFalse(m.Fallback, d.Id);
                Assert.AreEqual(ItemPose.Upright, m.Pose, d.Id);
                m.Mesh.Bounds(out P3 min, out P3 max);
                Assert.AreEqual(0f, min.Y, 1e-4f, d.Id);
                Assert.AreEqual(0f, min.X + max.X, 1e-3f, d.Id);
            }
        }

        // Lying on its side a rabbit showed one ear, straight up, and looked like a kangaroo.
        [Test]
        public void ARabbit_ShowsTwoEars_Apart()
        {
            foreach (ItemDefinition d in Heads.Where(h => h.Id.StartsWith("rabbit", StringComparison.Ordinal)))
            {
                IconCanvas icon = ItemIconRenderer.IconFor(d);
                int size = icon.Size, two = 0, rows = 0;
                for (int y = 0; y < size / 2; y++)
                {
                    int runs = 0, wide = 0;
                    for (int x = 0; x < size; x++)
                    {
                        bool on = icon.Px[(y * size + x) * 4 + 3] > 0.8f;
                        if (on && wide++ == 0) runs++;
                        if (!on) wide = 0;
                    }
                    if (runs == 0) continue;
                    rows++;
                    if (runs == 2) two++;
                }
                Assert.Greater(two, rows / 2, $"{d.Id}: in {two} of {rows} rows of the upper half there are two ears");
            }
        }

        [Test]
        public void TheBreedsOfCattle_AreToldByTheirCoats()
        {
            float Light(string id)
            {
                Rgba c = Rgba.Hex(TestSupport.Content.Items.Get(id).Art.Colors[0]);
                return (c.R + c.G + c.B) / 3f;
            }
            foreach (string kind in new[] { "bull", "cow", "calf" })
            {
                Assert.Less(Light($"{kind}_head_angus"), 0.2f, "an Angus is black");
                Assert.Greater(Light($"{kind}_head_simmental"), Light($"{kind}_head_angus") + 0.2f);
                Assert.IsTrue(TestSupport.Content.Items.Get($"{kind}_head_holstein").Art.P.ContainsKey("face"), "a Holstein has a blaze");
            }
        }
    }
}
