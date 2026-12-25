using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The marks crashes leave on a vehicle, and what they break (docs/VEHICLE_SYSTEM.md).</summary>
    public sealed class DrivingDamageTests
    {
        private static VehicleDefinition Sedan => TestSupport.Content.Vehicle("sedan");

        private static VehicleState Car(GameSession g)
        {
            VehicleState v = VehicleService.Create(g.World, TestSupport.Content, Sedan, g.Player.Position + new Vec3(2f, 0f, 0f), 0f);
            g.World.AddVehicle(v);
            return v;
        }

        [Test]
        public void AMark_KeepsItsPlaceAndDepth_InOneNumber()
        {
            foreach (Vec3 at in new[] { new Vec3(0.9f, 0.6f, 2.25f), new Vec3(-0.9f, 1.4f, -2.25f), new Vec3(0f, 0.45f, 2.3f), new Vec3(-0.34f, 0.88f, 0f) })
                foreach (float depth in new[] { 0.03f, 0.12f, 0.25f })
                {
                    int dent = DentRules.Pack(at, depth);
                    Assert.Less(Vec3.Distance(at, DentRules.At(dent)), 0.03f);
                    Assert.AreEqual(depth, DentRules.Depth(dent), 0.0011f);
                }
        }

        [Test]
        public void FasterCrashes_LeaveDeeperMarks_AndSlowOnesNone()
        {
            Assert.AreEqual(0f, DentRules.DepthAt(4.9f));
            Assert.Greater(DentRules.DepthAt(6f), 0.02f);
            Assert.Greater(DentRules.DepthAt(12f), DentRules.DepthAt(7f));
            Assert.AreEqual(DentRules.Deepest, DentRules.DepthAt(60f));
        }

        [Test]
        public void MarksGoIn_FromTheSideThatWasHit()
        {
            Vec3 front = DentRules.Inward(new Vec3(0.2f, 0.6f, 2.25f), Sedan), side = DentRules.Inward(new Vec3(-0.9f, 0.6f, 0.3f), Sedan), corner = DentRules.Inward(new Vec3(0.9f, 0.6f, 2.25f), Sedan);
            Assert.Less(front.Z, -0.95f);
            Assert.Greater(side.X, 0.95f);
            Assert.Less(corner.X, -0.5f);
            Assert.Less(corner.Z, -0.5f);
        }

        [Test]
        public void HitsOnTheSameSpot_DeepenOneMark_AndACarKeepsNoMoreThanItsShare()
        {
            var v = new VehicleState();
            DentRules.Add(v, Sedan, new Vec3(0f, 0.5f, 2.2f), 8f);
            float first = DentRules.Depth(v.Dents.Single());
            DentRules.Add(v, Sedan, new Vec3(0.1f, 0.5f, 2.25f), 8f);
            Assert.AreEqual(1, v.Dents.Count);
            Assert.Greater(DentRules.Depth(v.Dents[0]), first);
            for (int i = 0; i < 60; i++)
                DentRules.Add(v, Sedan, new Vec3(i % 2 == 0 ? -0.9f : 0.9f, 0.3f + 0.5f * (i % 3), -2.2f + 0.38f * (i / 6)), 6f + i * 0.2f);
            Assert.LessOrEqual(v.Dents.Count, DentRules.Most);
            Assert.AreEqual(v.Dents.Count, v.Dents.Distinct().Count());
        }

        [Test]
        public void ACornerHit_SmashesTheLampThere_AndNoOther()
        {
            var v = new VehicleState();
            Assert.AreEqual(CarLamps.None, DentRules.Broken(v, Sedan));
            DentRules.Add(v, Sedan, new Vec3(-0.85f, 0.55f, 2.25f), 12f);
            Assert.AreEqual(CarLamps.HeadLeft, DentRules.Broken(v, Sedan));
            DentRules.Add(v, Sedan, new Vec3(0.7f, 0.7f, -2.25f), 12f);
            Assert.AreEqual(CarLamps.HeadLeft | CarLamps.TailRight, DentRules.Broken(v, Sedan));
            var scratched = new VehicleState();
            DentRules.Add(scratched, Sedan, new Vec3(-0.64f, 0.63f, 2.25f), 5.2f);
            Assert.AreEqual(CarLamps.None, DentRules.Broken(scratched, Sedan), "a slight bump breaks nothing");
        }

        [Test]
        public void ACrash_LeavesAMark_AndTheHammerTakesItOut()
        {
            GameSession g = TestSupport.NewSession();
            g.Threats.SpawningEnabled = false;
            VehicleState v = Car(g);
            g.Vehicles.ReportCrash(v.Id, 12f, new Vec3(-0.8f, 0.6f, 2.3f));
            g.Vehicles.ReportCrash(v.Id, 7f, new Vec3(0.9f, 0.7f, -0.5f));
            g.Vehicles.ReportCrash(v.Id, 7f);
            Assert.AreEqual(2, v.Dents.Count, "only a hit with a place leaves one");
            v.Body = 40f;
            g.Player.Inventory.TryAdd("hammer", 1);
            g.Player.Inventory.TryAdd("scrap_metal", 20);
            Assert.IsTrue(g.Vehicles.Repair(v.Id, VehicleComponent.Body).Ok);
            Assert.AreEqual(1, v.Dents.Count, "the worse one first");
            Assert.AreEqual(CarLamps.None, DentRules.Broken(v, Sedan), "with the lamp beside it");
            while (v.Body < 95f) Assert.IsTrue(g.Vehicles.Repair(v.Id, VehicleComponent.Body).Ok);
            Assert.IsEmpty(v.Dents);
        }

        [Test]
        public void Marks_AreSaved_AndAnUnmarkedCarSavesNothingNew()
        {
            GameSession g = TestSupport.NewSession();
            VehicleState v = Car(g);
            StringAssert.DoesNotContain("Dents", SaveSerializer.Serialize(g.World, "dents", 0));
            g.Vehicles.ReportCrash(v.Id, 15f, new Vec3(0.3f, 0.6f, 2.3f));
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(g.World, "dents", 0), TestSupport.Content, new List<string>());
            CollectionAssert.AreEqual(v.Dents, loaded.Vehicles[v.Id].Dents);
            Assert.IsEmpty(loaded.Vehicles.Values.Where(o => o.Id != v.Id).SelectMany(o => o.Dents));
        }
    }
}
