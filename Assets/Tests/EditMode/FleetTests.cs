using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The ten kinds of vehicle: what each is called, carries, pulls, bears and sounds like (docs/VEHICLE_SYSTEM.md).</summary>
    public sealed class FleetTests
    {
        private static VehicleDefinition Def(string id) => TestSupport.Content.Vehicle(id);

        private static IEnumerable<VehicleDefinition> All => TestSupport.Content.Vehicles.Values.OrderBy(d => d.Id, StringComparer.Ordinal);

        private static VehicleState Place(GameSession s, string id, Vec3 at, float yaw = 0f)
        {
            VehicleState v = VehicleService.Create(s.World, s.Content, Def(id), at, yaw);
            s.World.AddVehicle(v);
            return v;
        }

        [Test]
        public void EachKind_IsCalledByItsName_AndItsCargoSpaceByIts()
        {
            Assert.AreEqual("An off-roader", VehicleWords.A(Def("suv")));
            Assert.AreEqual("an ambulance", VehicleWords.A(Def("ambulance"), false));
            Assert.AreEqual("A hatchback", VehicleWords.A(Def("hatchback")));
            Assert.AreEqual("bed", VehicleWords.Cargo(Def("pickup")));
            Assert.AreEqual("rack", VehicleWords.Cargo(Def("atv")));
            Assert.AreEqual("trunk", VehicleWords.Cargo(Def("wagon")));
            Assert.AreEqual("Panel Van load bay", VehicleService.CargoLabel(Def("van")));
            var v = new VehicleState();
            Assert.AreEqual("You open the rear doors.", VehicleRules.SetTrunk(v, Def("van"), true, null).Message);
            Assert.AreEqual("You shut the rear doors.", VehicleRules.SetTrunk(v, Def("van"), false, null).Message);
            Assert.AreEqual("You lift the tailgate.", VehicleRules.SetTrunk(v, Def("suv"), true, null).Message);
            Assert.AreEqual("The load bay is shut.", VehicleRules.CargoProblem(new VehicleState(), Def("van"), false));
            // The sedan and the pickup say what they always said.
            v.TrunkOpen = false;
            Assert.AreEqual("You lift the trunk lid.", VehicleRules.SetTrunk(v, Def("sedan"), true, null).Message);
            Assert.AreEqual("You shut the trunk.", VehicleRules.SetTrunk(v, Def("sedan"), false, null).Message);
            Assert.AreEqual("You drop the tailgate.", VehicleRules.SetTrunk(v, Def("pickup"), true, null).Message);
            Assert.AreEqual("You raise the tailgate.", VehicleRules.SetTrunk(v, Def("pickup"), false, null).Message);
            Assert.AreEqual("You cannot reach the trunk from the seat.", VehicleRules.CargoProblem(v, Def("sedan"), true));
        }

        [Test]
        public void Definitions_AreWhole()
        {
            foreach (VehicleDefinition d in All)
            {
                CollectionAssert.Contains(SoundCatalogue.EngineKinds, d.EngineSound, d.Id);
                Assert.AreEqual(d.EngineSound, EngineSoundRules.KindOf(d), d.Id);
                Assert.IsNotEmpty(d.Paints, d.Id);
                Assert.IsNotEmpty(d.Description, d.Id);
                Assert.Greater(d.WheelFrontZ + d.WheelRadius, 0f);
                Assert.Less(d.WheelFrontZ + d.WheelRadius, d.SizeZ * 0.5f + 0.01f, d.Id + ": the front wheels are under it");
                Assert.Less(-d.WheelRearZ + d.WheelRadius, d.SizeZ * 0.5f + 0.01f, d.Id + ": the rear wheels are under it");
                Assert.LessOrEqual(Math.Abs(d.FillerX), d.SizeX * 0.5f + 0.02f, d.Id);
                foreach (KeyValuePair<string, string> part in d.Factory)
                {
                    ItemDefinition item = TestSupport.Content.Items.Get(part.Value);
                    Assert.AreEqual(part.Key, item.VehicleFit.Slot, d.Id);
                    Assert.AreEqual("", VehicleFitRules.Suits(d, item.VehicleFit), d.Id);
                }
            }
            Assert.AreEqual("single", EngineSoundRules.KindOf(Def("atv")));
            Assert.AreEqual("six", EngineSoundRules.KindOf(Def("pickup")));
            Assert.AreEqual("four", EngineSoundRules.KindOf(Def("sedan")));
            Assert.AreEqual("six", EngineSoundRules.KindOf(Def("police")));
        }

        [Test]
        public void AVehicle_PullsWhatItsWeightAllows_AndASmallOneSaysWhatItsLimitIs()
        {
            GameSession s = TestSupport.NewSession(5530);
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAdd("heavy_chain", 1));
            Vec3 at = s.Player.Position + new Vec3(30f, 0f, 30f);
            VehicleState hatch = Place(s, "hatchback", at), van = Place(s, "van", at - new Vec3(0f, 0f, (Def("hatchback").SizeZ + Def("van").SizeZ) * 0.5f + 2f));
            s.Player.Position = van.Position + new Vec3(2f, 0f, 0f);
            OpResult heavy = s.Vehicles.Hitch(van.Id);
            Assert.AreEqual("too_heavy", heavy.Code);
            StringAssert.Contains("1100 kg", heavy.Message);
            StringAssert.Contains("1950 kg", heavy.Message);
            Assert.AreEqual(1, s.Player.Inventory.Count("heavy_chain"), "the chain stays in the backpack");
            // The off-roader takes it, slower and thirstier than it would take the hatchback.
            s.World.Vehicles.Remove(hatch.Id);
            VehicleState suv = Place(s, "suv", van.Position + new Vec3(0f, 0f, (Def("suv").SizeZ + Def("van").SizeZ) * 0.5f + 2f));
            Assert.AreEqual(Def("suv").MaxSpeedKmh, s.Vehicles.TopKmh(suv));
            Assert.IsTrue(s.Vehicles.Hitch(van.Id).Ok);
            Assert.AreEqual(TowRules.MaxKmh(Def("suv"), Def("van")), s.Vehicles.TopKmh(suv));
            Assert.Less(TowRules.MaxKmh(Def("suv"), Def("van")), TowRules.MaxKmh(Def("suv"), Def("hatchback")));
            Assert.Greater(TowRules.FuelFactor(Def("suv"), Def("van")), TowRules.FuelFactor(Def("suv"), Def("hatchback")));
            // What a pickup always did with a sedan on the chain it still does.
            Assert.AreEqual(50f, TowRules.MaxKmh(Def("pickup"), Def("sedan")));
            Assert.AreEqual(1.6f, TowRules.FuelFactor(Def("pickup"), Def("sedan")), 0.005f);
            // Whatever breaks down, something can bring it home.
            foreach (VehicleDefinition d in All) Assert.IsTrue(All.Any(t => t != d && t.TowMass >= d.Mass), d.Id);
        }

        [Test]
        public void Parts_GoWhereTheyBelong()
        {
            string Why(string id, string part) => VehicleFitRules.Suits(Def(id), TestSupport.Content.Items.Get(part).VehicleFit);
            foreach (string id in new[] { "van", "ambulance" })
            {
                Assert.AreEqual("", Why(id, "rear_car_door_double"), id);
                StringAssert.Contains("doors at the back", Why(id, "trunk_door"));
                StringAssert.Contains("no rear seats", Why(id, "van_seats_trunk"));
                Assert.AreEqual("", Why(id, "big_trunk"), id);
            }
            foreach (string id in new[] { "sedan", "hatchback", "wagon", "suv", "taxi", "police" })
            {
                StringAssert.StartsWith("That is for a van", Why(id, "rear_car_door_double"));
                Assert.AreEqual("", Why(id, "rear_car_door"), id);
                Assert.AreEqual("", Why(id, "van_seats_trunk"), id);
                Assert.AreEqual("", Why(id, "trunk_door"), id);
            }
            StringAssert.Contains("an off-roader", Why("suv", "rear_car_door_double"));
            StringAssert.Contains("a quad bike has none", Why("atv", "rear_car_door"));
            Assert.AreEqual("", Why("ambulance", "lightbar"));
            // Every part goes on something.
            foreach (ItemDefinition part in TestSupport.Content.Items.All.Where(VehicleFitRules.IsPart))
                Assert.IsTrue(All.Any(d => VehicleFitRules.Suits(d, part.VehicleFit) == ""), part.Id);
        }

        [Test]
        public void Marks_ReachTheEndsOfTheLongest_AndOldOnesStayWhereTheyWere()
        {
            foreach (VehicleDefinition d in All)
                foreach (float side in new[] { -1f, 0f, 1f })
                    foreach (float end in new[] { -1f, -0.5f, 0f, 0.5f, 1f })
                    {
                        var at = new Vec3(side * d.SizeX * 0.5f, 0.6f, end * d.SizeZ * 0.5f);
                        Assert.Less(Vec3.Distance(at, DentRules.At(DentRules.Pack(at, 0.1f))), 0.02f, $"{d.Id} at {at}");
                        Assert.AreEqual(0.1f, DentRules.Depth(DentRules.Pack(at, 0.1f)), 0.0011f);
                    }
            // A number from a save of before: 40 steps to the right, 0.6 m up, 112 steps ahead, 0.1 m deep.
            int old = 168 | 60 << 8 | 240 << 16 | 50 << 24;
            Assert.AreEqual(new Vec3(40 * 0.02f, 60 * 0.01f, 112 * 0.02f), DentRules.At(old));
            Assert.AreEqual(old, DentRules.Pack(DentRules.At(old), 0.1f));
            // The lamps of the ambulance break from a hit at its corner.
            var v = new VehicleState();
            DentRules.Add(v, Def("ambulance"), new Vec3(-1f, 0.6f, 2.9f), 12f);
            Assert.AreEqual(CarLamps.HeadLeft, DentRules.Broken(v, Def("ambulance")));
        }

        [Test]
        public void AHeavyVehicle_BearsMore_AndAHighCabKeepsHandsAway()
        {
            Assert.AreEqual(1f, ImpactRules.CrashShare(Def("sedan")), 1e-4f);
            Assert.Less(ImpactRules.CrashShare(Def("ambulance")), 0.8f);
            Assert.Greater(ImpactRules.CrashShare(Def("hatchback")), 1.1f);
            GameSession s = TestSupport.NewSession(5531);
            Vec3 at = s.Player.Position + new Vec3(30f, 0f, 0f);
            VehicleState hatch = Place(s, "hatchback", at), van = Place(s, "van", at + new Vec3(10f, 0f, 0f));
            s.Vehicles.ReportCrash(hatch.Id, 12f);
            s.Vehicles.ReportCrash(van.Id, 12f);
            Assert.Less(hatch.Body, van.Body);
            float Beaten(VehicleState v)
            {
                v.Body = 100f;
                s.Player.VehicleId = v.Id;
                Assert.IsTrue(s.Vehicles.AbsorbAttack(10f));
                s.Player.VehicleId = EntityId.None;
                return 100f - v.Body;
            }
            Assert.AreEqual(6f, Beaten(hatch), 1e-3f);
            Assert.AreEqual(6f, Beaten(Place(s, "sedan", at + new Vec3(20f, 0f, 0f))), 1e-3f, "a car as before");
            Assert.Less(Beaten(van), 4.5f);
            Assert.Greater(Beaten(van), 2f, "it is no fortress");
        }

        [Test]
        public void ACruiserAndAnAmbulance_HaveTheirLightBarFromTheFactory_AndItFlashesOnAfterLoading()
        {
            GameSession s = TestSupport.NewSession(5532);
            Vec3 at = s.Player.Position + new Vec3(4f, 0f, 0f);
            foreach (VehicleDefinition d in All)
                Assert.AreEqual(d.Id == "police" || d.Id == "ambulance", Place(s, d.Id, at + new Vec3(60f, 0f, 0f)).Fitted.ContainsKey(VehicleFitRules.Lightbar), d.Id);
            VehicleState cruiser = Place(s, "police", at);
            Assert.IsTrue(s.Vehicles.SetLightbar(cruiser.Id, true).Ok);
            Assert.IsTrue(cruiser.LightbarOn);
            // Saved and loaded it flashes on; an old save's sedan has none.
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "bar", 0), TestSupport.Content, null);
            Assert.IsTrue(loaded.Vehicles[cruiser.Id].LightbarOn);
            Assert.AreEqual("lightbar", loaded.Vehicles[cruiser.Id].Fitted[VehicleFitRules.Lightbar]);
        }

        [Test]
        public void TheInfected_ComeToALightBar_AndNotToOneThatIsOff()
        {
            foreach (string kind in new[] { "police", "ambulance" })
                foreach (bool on in new[] { false, true })
                {
                    GameSession s = TestSupport.NewSession(5533);
                    s.Threats.SpawningEnabled = false;
                    s.World.Zombies.Clear();
                    // The survivor is far enough away for nobody to come because of them.
                    Vec3 at = s.Player.Position + new Vec3(90f, 0f, 0f);
                    at = s.World.Layout.Ground(at.X, at.Z);
                    VehicleState v = Place(s, kind, at);
                    v.Battery = 90f;
                    if (on) Assert.IsTrue(VehicleFitRules.SetLightbar(v, true).Ok);
                    var near = new List<ZombieState>();
                    for (int i = 0; i < 4; i++)
                    {
                        Vec3 p = at + WorldGenerator.Rotate(new Vec3(0f, 0f, 30f), i * 90f + 45f);
                        near.Add(s.Zombies.Spawn(s.World.Layout.Ground(p.X, p.Z), "wanderer", s.Rng));
                    }
                    ZombieState far = s.Zombies.Spawn(s.World.Layout.Ground(at.X, at.Z + VehicleFitRules.LureRadius * 1.6f), "wanderer", s.Rng);
                    int come = 0;
                    for (int i = 0; i < 40; i++)
                    {
                        TestSupport.Run(s, 0.1f);
                        come = Math.Max(come, near.Count(z => z.Mode == ZombieMode.Investigate && Vec3.DistanceXZ(z.MoveTarget, v.Position) < 3f));
                        Assert.AreNotEqual(ZombieMode.Investigate, far.Mode, "beyond its reach");
                    }
                    Assert.AreEqual(on ? 4 : 0, come, $"{kind}, light bar on: {on}");
                }
        }

        [Test]
        public void TallVehicles_LeanInACorner_AndRideAsHighAsTheOthers()
        {
            VehicleDefinition Def(string id) => TestSupport.Content.Vehicle(id);
            foreach (VehicleDefinition d in TestSupport.Content.Vehicles.Values)
            {
                TestContext.WriteLine($"{d.Name,-15} leans {HandlingRules.LeanDegrees(d, 0.7f):0.0} degrees at 0.7 g");
                // The weight on softer springs, from where they are set: every body rides as high above its wheels.
                Assert.AreEqual(0.45f - 9.81f / (4f * 26f * HandlingRules.SuspensionTravel), HandlingRules.SpringTarget(d) - 9.81f / (4f * HandlingRules.SpringRate(d) * HandlingRules.SuspensionTravel), 1e-4f, d.Id);
                Assert.That(HandlingRules.SpringTarget(d), Is.InRange(0.3f, 0.7f), d.Id);
                Assert.Less(HandlingRules.LeanDegrees(d, 0.7f), 6f, d.Id);
            }
            Assert.AreEqual(26f, HandlingRules.SpringRate(Def("sedan")), 1e-4f, "a sedan drives as it did");
            Assert.AreEqual(8f, HandlingRules.RollBar(Def("sedan")), 1e-4f);
            float sedan = HandlingRules.LeanDegrees(Def("sedan"), 0.7f);
            Assert.Greater(HandlingRules.LeanDegrees(Def("van"), 0.7f), sedan * 2.5f);
            Assert.Greater(HandlingRules.LeanDegrees(Def("ambulance"), 0.7f), sedan * 2.5f);
            Assert.Less(HandlingRules.LeanDegrees(Def("police"), 0.7f), sedan * 1.1f, "a cruiser stays level");
        }
    }
}
