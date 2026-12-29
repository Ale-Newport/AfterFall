using System.Linq;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Who has which body: nobody is the survivor's double.</summary>
    public sealed class BodyCastTests
    {
        [Test]
        public void NobodyElseHasTheBodyOfThePlayer()
        {
            for (int variant = -40; variant <= 400; variant++)
                foreach (bool female in new[] { false, true })
                {
                    Assert.AreNotEqual(BodyCast.Player, BodyCast.Living(female, variant), $"number {variant}");
                    Assert.AreNotEqual(BodyCast.Player, BodyCast.Infected(female, variant), $"number {variant}");
                }
            CollectionAssert.DoesNotContain(BodyCast.Men.Concat(BodyCast.Women).Concat(BodyCast.InfectedMen).Concat(BodyCast.InfectedWomen), BodyCast.Player);
        }

        [Test]
        public void TheTwoAtTheTableAreNobodysDouble()
        {
            Assert.AreNotEqual(BodyCast.Player, BodyCast.Soldier);
            Assert.AreNotEqual(BodyCast.Player, BodyCast.Volunteer);
            Assert.AreNotEqual(BodyCast.Soldier, BodyCast.Volunteer);
            // Nor of anybody of the town who may stand in the queue before them.
            CollectionAssert.DoesNotContain(BodyCast.Men, BodyCast.Soldier);
        }

        [Test]
        public void PeopleKeepTheBodiesTheyHad()
        {
            // The numbers are in saved games: 1 to 3 of every four always had these.
            for (int variant = 0; variant < 40; variant++)
            {
                if (variant % 4 > 0) Assert.AreEqual(BodyCast.Men[variant % 4 - 1], BodyCast.Living(false, variant));
                Assert.AreEqual(BodyCast.Women[variant % 4], BodyCast.Living(true, variant));
                Assert.AreEqual(BodyCast.InfectedMen[variant % 4], BodyCast.Infected(false, variant));
            }
            // Those who lost theirs are shared out evenly.
            int[] shares = BodyCast.Men.Select(m => Enumerable.Range(0, 48).Count(v => BodyCast.Living(false, v) == m)).ToArray();
            Assert.LessOrEqual(shares.Max() - shares.Min(), 1, string.Join(", ", shares));
        }
    }
}
