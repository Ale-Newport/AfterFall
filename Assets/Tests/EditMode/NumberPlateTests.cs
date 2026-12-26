using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The number on a vehicle's plates is the one the game calls it by, on its key and in its window.</summary>
    public sealed class NumberPlateTests
    {
        [Test]
        public void EveryVehicleOfANewGame_WearsTheNumberOnItsKey()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState sedan = s.World.Vehicles.Values.Single(v => v.SeedKey == "vehicle:millbrook_sedan");
            Assert.AreEqual("MB-2187", NumberPlates.Of(sedan));
            foreach (VehicleState v in s.World.Vehicles.Values)
            {
                Assert.That(NumberPlates.Of(v).Length, Is.InRange(4, NumberPlates.Longest));
                if (v.LockId.Contains(" · ")) StringAssert.EndsWith(" · " + NumberPlates.Of(v), v.LockId);
            }
            Assert.AreEqual(s.World.Vehicles.Count, s.World.Vehicles.Values.Select(NumberPlates.Of).Distinct().Count());
        }

        [TestCase("Cream sedan · R9-0072", "R9-0072")]
        [TestCase("Pickup · KC-4410", "KC-4410")]
        [TestCase("Sedan · DEV-0012", "DEV-0012")]
        public void NumberInTheNameOfTheLock_IsOnThePlates(string lockId, string number) =>
            Assert.AreEqual(number, NumberPlates.Of(new VehicleState { LockId = lockId, SeedKey = "any" }));

        [TestCase("Dawson quad bike")]
        [TestCase("Kesselmouth sedan 3-4")]
        [TestCase("Millbrook Apartments · Storage")]
        [TestCase("")]
        [TestCase(null)]
        public void WithoutANumber_AVehicleHasOneOfItsOwn(string lockId)
        {
            var v = new VehicleState { LockId = lockId, SeedKey = "vehicle:one" };
            StringAssert.IsMatch("^KC-[1-9][0-9]{3}$", NumberPlates.Of(v));
            Assert.AreEqual(NumberPlates.Of(v), NumberPlates.Of(new VehicleState { LockId = lockId, SeedKey = "vehicle:one", Paint = 5, Id = new EntityId(77) }), "for good");
            Assert.AreNotEqual(NumberPlates.Of(v), NumberPlates.Of(new VehicleState { LockId = lockId, SeedKey = "vehicle:two" }));
            Assert.AreNotEqual(NumberPlates.Of(new VehicleState { Id = new EntityId(7) }), NumberPlates.Of(new VehicleState { Id = new EntityId(8) }));
        }

        [Test]
        public void AStreetOfCars_ShowsHardlyAnyNumberTwice()
        {
            var seen = new HashSet<string>();
            int twice = 0;
            for (int i = 0; i < 120; i++)
                if (!seen.Add(NumberPlates.Of(new VehicleState { SeedKey = $"commuter:{i / 20}:{i % 20}" }))) twice++;
            Assert.LessOrEqual(twice, 2);
        }
    }
}
