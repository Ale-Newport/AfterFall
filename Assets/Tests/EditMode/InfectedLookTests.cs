using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.AI;
using NUnit.Framework;

namespace Afterfall.Tests
{
    public class InfectedLookTests
    {
        [Test]
        public void ADozenThatArrivedTogetherAreManyDifferentPeople()
        {
            for (ulong first = 1; first < 20000; first += 7)
            {
                var looks = Enumerable.Range(0, 12).Select(i => InfectedLook.Of(first + (ulong)i, false)).ToList();
                Assert.GreaterOrEqual(looks.Select(InfectedLook.Body).Distinct().Count(), 8, $"bodies from id {first}");
                Assert.GreaterOrEqual(looks.Select(l => l % (InfectedLook.Bodies * InfectedLook.Dyes)).Distinct().Count(), 10, $"outfits from id {first}");
            }
        }

        [Test]
        public void NeighboursNeverLookTheSame()
        {
            for (ulong id = 1; id < 20000; id++)
                Assert.AreNotEqual(InfectedLook.Body(InfectedLook.Of(id, false)), InfectedLook.Body(InfectedLook.Of(id + 1, false)));
        }

        [Test]
        public void EveryLookIsUsedAndStaysTheSame()
        {
            var seen = new HashSet<int>();
            for (ulong id = 1; id < 20000; id++)
            {
                int look = InfectedLook.Of(id, false);
                Assert.That(look, Is.InRange(0, InfectedLook.Count - 1));
                Assert.AreEqual(look, InfectedLook.Of(id, false));
                Assert.AreEqual(look, InfectedLook.Body(look) + InfectedLook.Bodies * (InfectedLook.Dye(look) + InfectedLook.Dyes * InfectedLook.Gait(look)));
                seen.Add(look);
            }
            Assert.AreEqual(InfectedLook.Count, seen.Count);
        }

        [Test]
        public void RunnersComeInSeveralBodiesOfTheirOwn()
        {
            for (ulong first = 1; first < 5000; first++)
            {
                var bodies = Enumerable.Range(0, 6).Select(i => InfectedLook.Body(InfectedLook.Of(first + (ulong)i, true))).ToList();
                Assert.Less(bodies.Max(), InfectedLook.RunnerBodies);
                Assert.GreaterOrEqual(bodies.Distinct().Count(), 4);
            }
        }
    }
}
