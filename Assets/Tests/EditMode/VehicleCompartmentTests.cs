using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Vehicles as things to use, not scrap: doors one by one, the trunk, the hood and a separate
    /// glovebox; gas station pumps and jerrycans moving fuel over time without making or losing any;
    /// parked cars around the world; wrecks that need a deliberate hold to salvage; and saves.
    /// </summary>
    public sealed class VehicleCompartmentTests
    {
        private static VehicleState Seeded(GameSession s, string key) => s.World.Vehicles.Values.Single(v => v.SeedKey == key);

        private static void StandAt(GameSession s, Vec3 p) => s.Player.Position = p;

        private static void StandBy(GameSession s, VehicleState v) => s.Player.Position = v.Position + new Vec3(1.8f, 0f, 0f);

        [Test]
        public void Doors_OpenOneByOne_KeyUnlocks_AndLockingShutsEverything()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState sedan = Seeded(s, "vehicle:millbrook_sedan");
            StandBy(s, sedan);
            OpResult locked = s.Vehicles.SetDoor(sedan.Id, 0, true);
            Assert.IsFalse(locked.Ok);
            Assert.AreEqual(0, sedan.DoorsOpen);
            s.Player.Inventory.TryAddStack(new ItemStack(VehicleRules.KeyItem, 1, 0, sedan.LockId));
            OpResult opened = s.Vehicles.SetDoor(sedan.Id, 0, true);
            Assert.IsTrue(opened.Ok, opened.Message);
            StringAssert.Contains("unlock", opened.Message);
            Assert.IsFalse(sedan.Locked);
            Assert.AreEqual(1, sedan.DoorsOpen, "only the driver's door");
            Assert.IsTrue(s.Vehicles.SetDoor(sedan.Id, 3, true).Ok);
            Assert.AreEqual(0b1001, sedan.DoorsOpen, "the rear right door works on its own");
            Assert.IsFalse(s.Player.InVehicle, "opening a door does not get you in");
            Assert.IsFalse(s.Vehicles.SetDoor(sedan.Id, 4, true).Ok, "a sedan has four doors");

            Assert.IsTrue(s.Vehicles.SetTrunk(sedan.Id, true).Ok && sedan.TrunkOpen);
            Assert.IsTrue(s.Vehicles.SetDoor(sedan.Id, 1, true).Ok);
            Assert.IsTrue(s.Vehicles.SetGlovebox(sedan.Id, true).Ok && sedan.GloveboxOpen);
            Assert.IsTrue(s.Vehicles.SetLocked(sedan.Id, true).Ok);
            Assert.IsTrue(sedan.Locked && sedan.DoorsOpen == 0 && !sedan.TrunkOpen && !sedan.GloveboxOpen, "locking shuts it up");

            VehicleState atv = Seeded(s, "vehicle:dawson_atv");
            StandBy(s, atv);
            Assert.IsFalse(s.Vehicles.SetDoor(atv.Id, 0, true).Ok, "a quad bike has no doors");
            Assert.IsFalse(s.Vehicles.SetTrunk(atv.Id, true).Ok, "nor a trunk lid");
            Assert.IsNull(atv.Glovebox, "nor a glovebox");
            Assert.IsTrue(s.CanAccess(atv.Storage.Id, out string why), why);
        }

        [Test]
        public void TrunkAndGlovebox_AreSeparate_EachReachedItsOwnWay_AndConserveItems()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState sedan = Seeded(s, "vehicle:millbrook_sedan");
            sedan.Locked = false;
            StandBy(s, sedan);
            Assert.AreNotSame(sedan.Storage, sedan.Glovebox);
            Assert.AreNotEqual(sedan.Storage.Id, sedan.Glovebox.Id);
            Assert.AreSame(sedan.Glovebox, s.World.FindInventory(sedan.Glovebox.Id), "the glovebox is a registered inventory");

            Assert.IsFalse(s.CanAccess(sedan.Storage.Id, out string shut));
            StringAssert.Contains("shut", shut);
            Assert.IsTrue(s.Player.Inventory.TryAdd("planks", 5));
            int slot = Enumerable.Range(0, s.Player.Inventory.SlotCount).First(i => s.Player.Inventory.GetSlot(i).ItemId == "planks");
            Assert.IsFalse(s.Transfer(s.Player.Inventory.Id, slot, sedan.Storage.Id, 5).Ok, "not into a shut trunk");
            Assert.IsTrue(s.Vehicles.SetTrunk(sedan.Id, true).Ok);
            int total = TestSupport.TotalUnits(s.Player.Inventory, sedan.Storage, sedan.Glovebox);
            Assert.IsTrue(s.Transfer(s.Player.Inventory.Id, slot, sedan.Storage.Id, 5).Ok);
            Assert.AreEqual(5, sedan.Storage.Count("planks"));

            // The glovebox: shut, and out of reach until a front door is open.
            Assert.IsFalse(s.Vehicles.SetGlovebox(sedan.Id, true).Ok);
            Assert.IsTrue(s.Vehicles.SetDoor(sedan.Id, 1, true).Ok);
            Assert.IsFalse(s.CanAccess(sedan.Glovebox.Id, out string gb));
            StringAssert.Contains("shut", gb);
            Assert.IsTrue(s.Vehicles.SetGlovebox(sedan.Id, true).Ok);
            Assert.IsTrue(s.Player.Inventory.TryAdd("screwdriver", 1));
            int sd = Enumerable.Range(0, s.Player.Inventory.SlotCount).First(i => s.Player.Inventory.GetSlot(i).ItemId == "screwdriver");
            Assert.IsTrue(s.Transfer(s.Player.Inventory.Id, sd, sedan.Glovebox.Id, 1).Ok, "a small tool fits");
            Assert.IsTrue(s.Player.Inventory.TryAdd("stone", 3));
            int stone = Enumerable.Range(0, s.Player.Inventory.SlotCount).First(i => s.Player.Inventory.GetSlot(i).ItemId == "stone");
            float stoneKg = TestSupport.Content.Items.Get("stone").Weight;
            if (stoneKg > sedan.Glovebox.Filter.MaxItemWeight)
                Assert.IsFalse(s.Transfer(s.Player.Inventory.Id, stone, sedan.Glovebox.Id, 3).Ok, "bulky things do not go in the glovebox");
            Assert.AreEqual(total + 4, TestSupport.TotalUnits(s.Player.Inventory, sedan.Storage, sedan.Glovebox), "nothing made or lost");

            // From the driver's seat: the glovebox yes, the trunk no.
            Assert.IsTrue(s.Vehicles.SetDoor(sedan.Id, 1, false).Ok);
            Assert.IsFalse(s.CanAccess(sedan.Glovebox.Id, out _), "the door is shut again");
            Assert.IsTrue(s.Vehicles.Enter(sedan.Id).Ok);
            Assert.IsTrue(s.CanAccess(sedan.Glovebox.Id, out string inside), inside);
            Assert.IsFalse(s.CanAccess(sedan.Storage.Id, out _), "the trunk is out of reach from the seat");
        }

        [Test]
        public void Hood_MustBeOpen_ToRepairTheEngine()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState pickup = Seeded(s, "vehicle:hartley_pickup");
            StandBy(s, pickup);
            s.Player.Inventory.TryAdd("hammer", 1);
            s.Player.Inventory.TryAdd("mechanical_parts", 4);
            OpResult shut = s.Vehicles.Repair(pickup.Id, VehicleComponent.Engine);
            Assert.IsFalse(shut.Ok);
            StringAssert.Contains("hood", shut.Message);
            Assert.AreEqual(shut.Message, VehicleRules.RepairProblem(pickup, VehicleComponent.Engine, s.Vehicles.Def(pickup)), "the window says so before the click");
            Assert.IsTrue(s.Vehicles.SetHood(pickup.Id, true).Ok && pickup.HoodOpen);
            Assert.AreEqual("", VehicleRules.RepairProblem(pickup, VehicleComponent.Engine, s.Vehicles.Def(pickup)));
            OpResult fixedEngine = s.Vehicles.Repair(pickup.Id, VehicleComponent.Engine);
            Assert.IsTrue(fixedEngine.Ok, fixedEngine.Message);
            Assert.IsTrue(s.CanAccess(pickup.Storage.Id, out string bed), "a pickup's bed is open: " + bed);
        }

        [Test]
        public void Pump_FillsAVehicleOverTime_UpToItsTank_AndTheStationRunsDry()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState car = Seeded(s, "vehicle:route9_sedan");
            VehicleDefinition def = TestSupport.Content.Vehicle("sedan");
            ResourceNodeState pump = s.World.ResourceNodes.Values.Where(n => n.DefId == FuelRules.PumpNode)
                .OrderBy(n => Vec3.DistanceXZ(n.Position, VehicleRules.FillerPosition(car, def))).First();
            Assert.IsTrue(s.Fuel.VehiclesAtPump(pump.Id).Any(v => v.Id == car.Id), "the stranded car is parked within the hose's reach");
            Assert.Less(car.Fuel, 1f);

            StandAt(s, pump.Position + new Vec3(0f, 0f, 8f));
            OpResult far = s.Fuel.Start(FuelEnd.Pump(pump.Id), FuelEnd.Vehicle(car.Id));
            Assert.IsFalse(far.Ok);
            StringAssert.Contains("pump", far.Message);
            StandAt(s, pump.Position + new Vec3(0f, 0f, 1.2f));
            s.Fuel.Level(FuelEnd.Pump(pump.Id), out float station, out _);
            Assert.Greater(station, 100f, "the valley's pumps hold fuel");
            float before = station + car.Fuel;
            OpResult started = s.Fuel.Start(FuelEnd.Pump(pump.Id), FuelEnd.Vehicle(car.Id));
            Assert.IsTrue(started.Ok, started.Message);
            TestSupport.Run(s, 5.0);
            Assert.That(car.Fuel, Is.InRange(0.4f + FuelService.PumpRate * 4.5f, 0.4f + FuelService.PumpRate * 5.5f), "fuel flows over time, not at once");
            Assert.IsTrue(s.Fuel.Active);
            TestSupport.Run(s, 60.0);
            Assert.AreEqual(def.FuelCapacity, car.Fuel, 0.11f, "filled to the brim and no further");
            Assert.IsFalse(s.Fuel.Active, "it stops on its own when the tank is full");
            Assert.AreEqual(before, pump.FuelLitres + car.Fuel, 0.05f, "nothing made or lost");
            Assert.IsTrue(pump.Touched, "a used pump is saved");

            // A dry station explains itself.
            pump.FuelLitres = 0f;
            car.Fuel = 1f;
            OpResult dry = s.Fuel.Start(FuelEnd.Pump(pump.Id), FuelEnd.Vehicle(car.Id));
            Assert.IsFalse(dry.Ok);
            StringAssert.Contains("dry", dry.Message);
            Assert.IsFalse(s.Harvest(pump.Id).Ok, "a pump is not siphoned into cans by clicking it any more");
        }

        [Test]
        public void Funnel_Carried_PoursAJerrycanTwiceAsFast_AndOnlyFromACan()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState atv = Seeded(s, "vehicle:dawson_atv");
            VehicleDefinition def = TestSupport.Content.Vehicle("atv");
            ResourceNodeState pump = s.World.ResourceNodes.Values.First(n => n.DefId == FuelRules.PumpNode);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd(FuelRules.Jerrycan, 1, FuelRules.CanCapacityDl(bag.Catalog)));
            int can = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == FuelRules.Jerrycan);
            StandAt(s, VehicleRules.FillerPosition(atv, def) + new Vec3(1f, 0f, 0f));

            // Poured straight from the can.
            atv.Fuel = 0f;
            OpResult plain = s.Fuel.Start(FuelEnd.Can(can), FuelEnd.Vehicle(atv.Id));
            Assert.IsTrue(plain.Ok, plain.Message);
            Assert.IsFalse(s.Fuel.ThroughFunnel);
            Assert.AreEqual(FuelService.PourRate, s.Fuel.Rate, 1e-4f);
            TestSupport.Run(s, 2.0, 0.25);
            s.Fuel.Stop();
            float straight = atv.Fuel;

            // Through a funnel carried in the backpack: twice as fast.
            Assert.IsTrue(bag.TryAdd("funnel", 1));
            Assert.IsTrue(TestSupport.Content.Items.Get("funnel").Tool.Can(FuelService.PourAction));
            atv.Fuel = 0f;
            OpResult funnelled = s.Fuel.Start(FuelEnd.Can(can), FuelEnd.Vehicle(atv.Id));
            Assert.IsTrue(funnelled.Ok, funnelled.Message);
            StringAssert.Contains("through the funnel", funnelled.Message);
            Assert.AreEqual(FuelService.FunnelRate, s.Fuel.Rate, 1e-4f);
            TestSupport.Run(s, 2.0, 0.25);
            s.Fuel.Stop();
            Assert.Greater(straight, 1f);
            Assert.AreEqual(straight * 2f, atv.Fuel, 0.25f, "a funnel doubles the pour");

            // A pump's hose needs no funnel: the rate stays the pump's.
            float inCan = FuelRules.CanLitres(bag.GetSlot(can));
            Assert.IsTrue(bag.TryRemove(FuelRules.Jerrycan, 1));
            Assert.IsTrue(bag.TryAdd(FuelRules.JerrycanEmpty, 1));
            int empty = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == FuelRules.JerrycanEmpty);
            StandAt(s, pump.Position + new Vec3(1f, 0f, 0f));
            Assert.IsTrue(s.Fuel.Start(FuelEnd.Pump(pump.Id), FuelEnd.Can(empty)).Ok);
            Assert.IsFalse(s.Fuel.ThroughFunnel);
            Assert.AreEqual(FuelService.PumpRate, s.Fuel.Rate, 1e-4f);
            s.Fuel.Stop();
            Assert.Greater(inCan, 0f);
        }

        [Test]
        public void Jerrycan_FillsAtThePump_PoursPartly_SiphonsBack_AndKeepsItsFill()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState atv = Seeded(s, "vehicle:dawson_atv");
            VehicleDefinition def = TestSupport.Content.Vehicle("atv");
            ResourceNodeState pump = s.World.ResourceNodes.Values.First(n => n.DefId == FuelRules.PumpNode);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd(FuelRules.JerrycanEmpty, 1));
            int can = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == FuelRules.JerrycanEmpty);

            StandAt(s, pump.Position + new Vec3(1f, 0f, 0f));
            s.Fuel.Level(FuelEnd.Pump(pump.Id), out float station0, out _);
            Assert.IsTrue(s.Fuel.Start(FuelEnd.Pump(pump.Id), FuelEnd.Can(can)).Ok);
            TestSupport.Run(s, 6.0);
            s.Fuel.Stop();
            ItemStack filled = bag.GetSlot(can);
            Assert.AreEqual(FuelRules.Jerrycan, filled.ItemId, "an empty can becomes a filled one");
            float inCan = FuelRules.CanLitres(filled);
            Assert.That(inCan, Is.InRange(5f, 8f));
            Assert.AreEqual(station0, pump.FuelLitres + inCan, 0.05f);
            StringAssert.Contains("/ 20 L", FuelRules.CanLabel(filled, bag.Catalog));

            // Carry it to the quad bike, which holds 2.5 of 12 litres, and pour.
            StandAt(s, VehicleRules.FillerPosition(atv, def) + new Vec3(1f, 0f, 0f));
            float total = atv.Fuel + inCan;
            Assert.IsTrue(s.Fuel.Start(FuelEnd.Can(can), FuelEnd.Vehicle(atv.Id)).Ok);
            TestSupport.Run(s, 2.0);
            s.Fuel.Stop();
            float partCan = FuelRules.CanLitres(bag.GetSlot(can));
            Assert.Greater(partCan, 0.5f, "a partial pour leaves the rest in the can");
            Assert.AreEqual(total, atv.Fuel + partCan, 0.05f);

            // The partly full can survives a trip into the trunk and back, and a save.
            int trunkBefore = atv.Storage.Count(FuelRules.Jerrycan);
            Assert.IsTrue(s.Transfer(bag.Id, can, atv.Storage.Id, 1).Ok);
            Assert.AreEqual(trunkBefore + 1, atv.Storage.Count(FuelRules.Jerrycan));
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "t", 1), TestSupport.Content, new List<string>());
            VehicleState back = loaded.Vehicles[atv.Id];
            ItemStack stored = Enumerable.Range(0, back.Storage.SlotCount).Select(i => back.Storage.GetSlot(i)).First(x => x.ItemId == FuelRules.Jerrycan);
            Assert.AreEqual(partCan, FuelRules.CanLitres(stored), 0.01f);
            Assert.AreEqual(pump.FuelLitres, loaded.ResourceNodes[pump.Id].FuelLitres, 0.01f, "the station's tank is saved");

            // Siphon the quad bike back into the can, with a hose.
            Assert.IsTrue(bag.TryAdd("rubber_hose", 1, -1, NewItems.StateOf(TestSupport.Content.Items.Get("rubber_hose"))));
            int trunkSlot = Enumerable.Range(0, atv.Storage.SlotCount).First(i => atv.Storage.GetSlot(i).ItemId == FuelRules.Jerrycan);
            Assert.IsTrue(s.Transfer(atv.Storage.Id, trunkSlot, bag.Id, 1).Ok);
            int can2 = Enumerable.Range(0, bag.SlotCount).First(i => FuelRules.IsJerrycan(bag.GetSlot(i).ItemId));
            float sum = atv.Fuel + FuelRules.CanLitres(bag.GetSlot(can2));
            Assert.IsTrue(s.Fuel.Start(FuelEnd.Vehicle(atv.Id), FuelEnd.Can(can2)).Ok);
            TestSupport.Run(s, 3.0);
            s.Fuel.Stop();
            Assert.AreEqual(sum, atv.Fuel + FuelRules.CanLitres(bag.GetSlot(can2)), 0.05f, "siphoning moves, never makes, fuel");

            // Walking away stops the flow.
            Assert.IsTrue(s.Fuel.Start(FuelEnd.Vehicle(atv.Id), FuelEnd.Can(can2)).Ok);
            StandAt(s, atv.Position + new Vec3(30f, 0f, 0f));
            TestSupport.Run(s, 0.5);
            Assert.IsFalse(s.Fuel.Active);
        }

        [Test]
        public void SealedFuelCan_NeverSpills_TheRestGoesIntoAJerrycan()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState atv = Seeded(s, "vehicle:dawson_atv");
            VehicleDefinition def = TestSupport.Content.Vehicle("atv");
            StandBy(s, atv);
            s.Player.Inventory.TryAdd(VehicleRules.FuelItem, 1);
            float room = def.FuelCapacity - atv.Fuel;
            Assert.Less(room, VehicleRules.LitresPerCan);
            OpResult no = s.Vehicles.Refuel(atv.Id);
            Assert.IsFalse(no.Ok, "a full can would overflow the small tank");
            StringAssert.Contains("jerrycan", no.Message);
            s.Player.Inventory.TryAdd(FuelRules.JerrycanEmpty, 1);
            OpResult yes = s.Vehicles.Refuel(atv.Id);
            Assert.IsTrue(yes.Ok, yes.Message);
            Assert.AreEqual(def.FuelCapacity, atv.Fuel, 0.11f);
            int can = Enumerable.Range(0, s.Player.Inventory.SlotCount).First(i => s.Player.Inventory.GetSlot(i).ItemId == FuelRules.Jerrycan);
            Assert.AreEqual(VehicleRules.LitresPerCan - room, FuelRules.CanLitres(s.Player.Inventory.GetSlot(can)), 0.11f);
        }

        [Test]
        public void CompartmentsAndDoors_SurviveSaves_AndOldSavesGetAGlovebox()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState car = Seeded(s, "vehicle:route9_sedan");
            Assert.IsTrue(LockRules.HasKey(car.Glovebox, car.Glovebox.Catalog, car.LockId), "the stranded car's key is in its glovebox");
            StandBy(s, car);
            Assert.IsTrue(s.Vehicles.SetDoor(car.Id, 1, true).Ok);
            Assert.IsTrue(s.Vehicles.SetGlovebox(car.Id, true).Ok);
            Assert.IsTrue(s.Vehicles.SetTrunk(car.Id, true).Ok);
            Assert.IsTrue(s.Vehicles.SetHood(car.Id, true).Ok);
            car.Glovebox.TryAdd("bandage", 2);

            string text = SaveSerializer.Serialize(s.World, "t", 1);
            WorldState l = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            VehicleState back = l.Vehicles[car.Id];
            Assert.AreEqual(0b10, back.DoorsOpen);
            Assert.IsTrue(back.TrunkOpen && back.HoodOpen && back.GloveboxOpen);
            Assert.AreEqual(2, back.Glovebox.Count("bandage"));
            Assert.IsTrue(LockRules.HasKey(back.Glovebox, back.Glovebox.Catalog, car.LockId));
            Assert.AreSame(back.Glovebox, l.FindInventory(back.Glovebox.Id));
            Assert.IsNotNull(back.Glovebox.Filter, "it still takes small things only");

            // A save from before gloveboxes: the field is missing; loading makes an empty one with a new id.
            var json = Newtonsoft.Json.Linq.JObject.Parse(text);
            foreach (var v in json.SelectTokens("$..Vehicles[*]").OfType<Newtonsoft.Json.Linq.JObject>().ToList()) v.Remove("Glovebox");
            var payload = (Newtonsoft.Json.Linq.JObject)json["payload"];
            json["checksum"] = SaveSerializer.Checksum(SaveSerializer.ParseObject(payload.ToString(Newtonsoft.Json.Formatting.None)));
            string old = json.ToString(Newtonsoft.Json.Formatting.None);
            WorldState o = SaveSerializer.Deserialize(old, TestSupport.Content, new List<string>());
            VehicleState ob = o.Vehicles[car.Id];
            Assert.IsNotNull(ob.Glovebox);
            Assert.IsTrue(ob.Glovebox.IsEmpty);
            var ids = new HashSet<long>(o.AllInventories.Select(i => i.Id.Value));
            Assert.AreEqual(o.AllInventories.Count(), ids.Count, "inventory ids stay unique");
        }

        [Test]
        public void Region_HasOrdinaryParkedCars_ThatAreRealVehicles_AndWrecksNeedAHoldToSalvage()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 2;
            GameSession s = NewGameFactory.Create(TestSupport.Content, 20261107, settings);
            List<VehicleState> parked = s.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith("vehicle:parked:")).ToList();
            Assert.Greater(parked.Count, 5, "cars left along the region's roads");
            foreach (VehicleState v in parked)
            {
                Assert.IsFalse(s.World.Layout.IsWater(v.Position.X, v.Position.Z));
                Assert.IsNotNull(TestSupport.Content.Vehicle(v.DefId));
                if (v.Locked) Assert.IsFalse(v.KeyInIgnition);
            }
            WorldLayout again = WorldGenerator.Generate(20261107, 2);
            CollectionAssert.AreEqual(parked.Select(v => v.SeedKey).OrderBy(k => k).ToList(), again.Vehicles.Where(v => v.Key.StartsWith("vehicle:parked:")).Select(v => v.Key).OrderBy(k => k).ToList(), "deterministic");

            ResourceNodeDefinition wreck = TestSupport.Content.Node("wreck_car");
            Assert.Greater(wreck.HoldSeconds, 0.5f, "salvaging a wreck is a deliberate hold");
            StringAssert.Contains("Wreck", wreck.Name);
        }

        [Test]
        public void Basin_ChunksHaveParkedCars_SeededOnce()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            GameSession s = NewGameFactory.Create(TestSupport.Content, 20261107, settings);
            WorldLayout l = s.World.Layout;
            int cars = 0;
            for (int x = 76; x < 80; x++)
                for (int z = 58; z < 61; z++)
                {
                    ChunkContent c = l.EnsureChunk(x, z);
                    if (c == null) continue;
                    cars += c.Vehicles.Count(v => v.Key.StartsWith("vehicle:park:") || v.Key.StartsWith("vehicle:road:"));
                }
            Assert.Greater(cars, 0, "Kesselmouth's streets and the roads have parked cars");
        }
    }
}
