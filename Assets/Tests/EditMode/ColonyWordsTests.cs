using System.Linq;
using Afterfall.Domain.World;
using Afterfall.Services;
using Afterfall.Tests.EditMode;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The strategic view names no place that the world does not have.</summary>
    public class ColonyWordsTests
    {
        [Test]
        public void InTheValley_TheFirstTwoAreNamedByTheirPlaces_UntilTheyHaveJoined()
        {
            WorldState w = TestSupport.NewSession().World;
            string text = ColonyWords.NobodyYet(w);
            Assert.AreEqual("No colonists yet. Survivors are hiding at Dawson Farm and Hartley's Workshop — talk to them once you have a spare bedroll.", text);
            w.Colonists.Values.First(c => c.Name == "Mara Voss").Recruited = true;
            Assert.That(ColonyWords.NobodyYet(w), Does.Not.Contain("Dawson Farm").And.Contain("Hartley's Workshop"));
        }

        [Test]
        public void InTheRegion_TheSameTwo_AndThatThereAreMore()
        {
            string text = ColonyWords.NobodyYet(InfectedPopulationTests.Region().World);
            Assert.That(text, Does.Contain("at Dawson Farm and Hartley's Workshop, and more around the world").And.Contain("some ask for something first"));
        }

        [Test]
        public void OnTheCoast_NoPlaceOfTheValleyIsNamed()
        {
            WorldState w = InfectedPopulationTests.Coast().World;
            string text = ColonyWords.NobodyYet(w);
            Assert.That(text, Does.Not.Contain("Dawson").And.Not.Contain("Hartley"));
            Assert.That(text, Does.StartWith("No colonists yet. ").And.Contain("bedroll"));
        }
    }
}
