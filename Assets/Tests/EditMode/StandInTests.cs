using System.Linq;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The pictures that stand for the trees far away (<see cref="StandInSheet"/>).</summary>
    public class StandInTests
    {
        [Test]
        public void NoCrownIsLeftInTheAirWhenThePictureOfATreeGetsSmall()
        {
            StandInSheet sheet = StandInSheet.Draw(LeafAtlas.Generate(), BarkSheet.Paint());
            bool Shown(int level, int cell, int y)
            {
                int w = StandInSheet.Width >> level, cw = StandInSheet.CellWidth >> level, ch = StandInSheet.CellHeight >> level;
                int row = (cell / StandInSheet.Across * ch + y) * w + cell % StandInSheet.Across * cw;
                return Enumerable.Range(0, cw).Any(x => sheet.Levels[level][(row + x) * 4 + 3] / 255f >= LeafAtlas.Cutoff);
            }

            int trunks = 0;
            for (int cell = 0; cell < TreeForge.Shapes * StandInSheet.Sides; cell++)
                for (int level = 1; level < sheet.Levels.Length; level++)
                    for (int y = 0; y < StandInSheet.CellHeight >> level; y++)
                    {
                        if (Enumerable.Range(y << level, 1 << level).Count(full => Shown(0, cell, full)) * 2 < 1 << level) continue;
                        TreeForge.ShapeAt(cell / StandInSheet.Sides, out TreeKind kind, out int variant);
                        Assert.IsTrue(Shown(level, cell, y), $"{kind} {variant}, side {cell % StandInSheet.Sides}: a gap at {(y + 0.5) / (StandInSheet.CellHeight >> level):0%} of its height in level {level}");
                        trunks++;
                    }
            Assert.Greater(trunks, 10000);
        }

        [Test]
        public void ABoughIsABoughDownToItsFoot()
        {
            for (int shape = 0; shape < TreeForge.Shapes; shape++)
                for (int level = 0; level < TreeForge.Levels - 1; level++)
                {
                    TreeForge.ShapeAt(shape, out TreeKind kind, out int variant);
                    TreeMesh bark = TreeForge.Grow(kind, variant, level).Bark;
                    // Every stem of the bark is one connected piece.
                    int[] piece = Enumerable.Range(0, bark.Points.Count).ToArray();
                    int Of(int i) => piece[i] == i ? i : piece[i] = Of(piece[i]);
                    for (int i = 0; i < bark.Triangles.Count; i += 3)
                    {
                        piece[Of(bark.Triangles[i])] = Of(bark.Triangles[i + 2]);
                        piece[Of(bark.Triangles[i + 1])] = Of(bark.Triangles[i + 2]);
                    }
                    int boughs = 0, still = 0;
                    foreach (var stem in Enumerable.Range(0, piece.Length).GroupBy(Of))
                    {
                        // As the bark's shader tells them apart (BarkPoint), by the sway: all of it gives way to the camera, or nothing.
                        float least = stem.Min(i => bark.Sway[i].X), most = stem.Max(i => bark.Sway[i].X);
                        Assert.IsTrue(most == 0f || least >= 0.001f, $"{kind} {variant}, level {level}: a bough whose foot counts as trunk ({least} to {most})");
                        if (most > 0f) boughs++;
                        else still++;
                    }
                    Assert.Greater(boughs, 10, $"{kind} {variant}, level {level}");
                    Assert.AreEqual(kind == TreeKind.Dead ? 8 : 1, still, $"{kind} {variant}, level {level}: the trunk, and the splinters of a snapped one");
                }
        }
    }
}
