using System;
using System.Linq;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The two alphabets of the signs: what a name needs is there, inside its own width, and the bold one holds along a wall.</summary>
    public sealed class SignLettersTests
    {
        private const string All = "ABCDEFGHIJKLMNOPQRSTUVWXYZÉ0123456789–-'.,:/&";

        [Test]
        public void EveryLetter_StaysInItsWidth_AndFacesTheReader([Values(false, true)] bool bold)
        {
            foreach (char c in All)
            {
                SignLetters.Glyph g = SignLetters.Of(c, bold);
                Assert.IsNotNull(g, c.ToString());
                float[] x = g.Points.Where((_, i) => i % 2 == 0).ToArray();
                Assert.Greater(x.Min(), -0.04f, c.ToString());
                Assert.Less(x.Max(), g.Width + 0.04f, c.ToString());
                for (int k = 0; k < g.Triangles.Length; k += 3)
                {
                    int a = g.Triangles[k] * 2, b = g.Triangles[k + 1] * 2, d = g.Triangles[k + 2] * 2;
                    float turn = (g.Points[b] - g.Points[a]) * (g.Points[d + 1] - g.Points[a + 1]) - (g.Points[b + 1] - g.Points[a + 1]) * (g.Points[d] - g.Points[a]);
                    Assert.Less(turn, 1e-5f, $"{c} is seen from behind");
                }
            }
        }

        [Test]
        public void BoldLetters_HaveWiderUprights_AndTheLineKeepsItsGaps()
        {
            float Upright(bool bold)
            {
                SignLetters.Glyph g = SignLetters.Of('I', bold);
                return g.Points.Where((_, i) => i % 2 == 0).Max() - g.Points.Where((_, i) => i % 2 == 0).Min();
            }
            Assert.Greater(Upright(true), Upright(false) * 1.4f);
            // They are drawn with a wider pen, not with more strokes.
            foreach (char c in All) Assert.AreEqual(SignLetters.Of(c).Triangles.Length, SignLetters.Of(c, true).Triangles.Length, c.ToString());
            const string name = "TANNER POLICE STATION";
            float wider = SignLetters.Width(name, true) - SignLetters.Width(name);
            Assert.AreEqual(name.Count(c => c != ' ') * (Upright(true) - Upright(false)), wider, 1e-3f);
            // The longest name of a public building at the size of its band, on the narrowest of them.
            Assert.AreEqual(0.48f, SignLetters.Fit("GRANARY POLICE STATION", 27.8f, 0.48f, true));
            Assert.Less(SignLetters.Fit("GRANARY POLICE STATION", 5f, 0.48f, true) * SignLetters.Width("GRANARY POLICE STATION", true), 5.001f);
            // An address over a door, on a board two and a half meters wide: its strokes are broader than those of thin letters
            // a fifth of a meter high, which broke up across the street; a long one has to be a little smaller.
            foreach ((string address, float broader) in new[] { ("7 Elm Street", 1.45f), ("184 Iron Avenue", 1.45f), ("178–180 Elm Avenue", 1.2f) })
                Assert.Greater(SignLetters.Fit(address, 2.44f, 0.24f, true) * Upright(true), 0.2f * Upright(false) * broader, address);
        }
    }
}
