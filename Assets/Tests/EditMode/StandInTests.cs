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
    }
}
