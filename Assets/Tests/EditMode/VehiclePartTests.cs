using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Vehicle parts: fitted from outside with the tools they name, what each changes (tyres, panels, glass, brakes,
    /// muffler, suspension, fuel tank, cargo floor and seats, glovebox), the foot pump, the light bar's lure, the
    /// battery charger on a powered network, and the save.
    /// </summary>
    public sealed class VehiclePartTests
    {
        private static VehicleState Seeded(GameSession s, string key)
        {
            s.Threats.SpawningEnabled = false;
            VehicleState v = s.World.Vehicles.Values.Single(x => x.SeedKey == key);
            v.Locked = false;
            v.EngineOn = false;
            s.Player.Position = v.Position + new Vec3(1.8f, 0f, 0f);
            return v;
        }

        private static VehicleState Sedan(GameSession s) => Seeded(s, "vehicle:millbrook_sedan");

        private static int Slot(GameSession s, string id)
        {
            Inventory bag = s.Player.Inventory;
            for (int i = 0; i < bag.SlotCount; i++)
                if (bag.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static OpResult Fit(GameSession s, VehicleState v, string part)
        {
            if (s.Player.Inventory.Count(part) == 0) Assert.IsTrue(s.Player.Inventory.TryAdd(part, 1), "room for " + part);
            return s.Vehicles.FitPart(v.Id, Slot(s, part));
        }

        private static void Tools(GameSession s, params string[] ids)
        {
            foreach (string id in ids) Assert.IsTrue(s.Player.Inventory.TryAdd(id, 1), "room for " + id);
        }

        private static double GameHours(GameSession s, double hours) => hours * s.World.Clock.DayLengthSeconds / 24.0;

        [Test]
        public void ChangingAWheel_NeedsAJackAndAWrench_AndPutsTheTyresRight()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState v = Sedan(s);
            v.Tyres = 10f;
            OpResult r = Fit(s, v, "normal_tire");
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("jack", r.Message);
            Tools(s, "jack");
            r = s.Vehicles.FitPart(v.Id, Slot(s, "normal_tire"));
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("wrench", r.Message);
            Tools(s, "lug_wrench");
            int jack = Slot(s, "jack");
            int before = s.Player.Inventory.GetSlot(jack).Durability;
            r = s.Vehicles.FitPart(v.Id, Slot(s, "normal_tire"));
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(35f, v.Tyres, 1e-3);
            Assert.AreEqual(0, s.Player.Inventory.Count("normal_tire"), "the wheel went on the car");
            Assert.Less(s.Player.Inventory.GetSlot(jack).Durability, before, "the jack wears");

            Assert.IsTrue(Fit(s, v, "old_tire").Ok);
            Assert.AreEqual(55f, v.Tyres, 1e-3);
            Assert.IsTrue(Fit(s, v, "modern_tire").Ok);
            Assert.IsTrue(Fit(s, v, "modern_tire").Ok);
            Assert.AreEqual(100f, v.Tyres, 1e-3);
            r = Fit(s, v, "normal_tire");
            Assert.IsFalse(r.Ok, "a sound set needs no wheel");
            StringAssert.Contains("sound", r.Message);
            Assert.AreEqual(1, s.Player.Inventory.Count("normal_tire"), "a refused part stays in the backpack");

            // Not from the driver's seat, nor with the engine running.
            v.Tyres = 40f;
            v.EngineOn = true;
            StringAssert.Contains("engine off", Fit(s, v, "normal_tire").Message);
            v.EngineOn = false;
        }

        [Test]
        public void Brakes_Muffler_Suspension_AndTank_ChangeWhatTheVehicleDoes()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState v = Sedan(s);
            VehicleDefinition def = s.Vehicles.Def(v);
            ItemCatalog items = s.Content.Items;
            Tools(s, "jack", "lug_wrench");

            Assert.AreEqual("", VehicleFitRules.Handling(v, items), "nothing to tell of a car as it was built");
            OpResult brakes = Fit(s, v, "modern_brake");
            Assert.IsTrue(brakes.Ok);
            StringAssert.Contains("it brakes 20% harder", brakes.Message);
            Assert.AreEqual(def.BrakeTorque * 1.2f, VehicleFitRules.BrakeTorque(v, def, items), 1e-2);
            Assert.IsTrue(Fit(s, v, "old_brake").Ok, "worn brakes can replace good ones");
            Assert.AreEqual(def.BrakeTorque * 0.85f, VehicleFitRules.BrakeTorque(v, def, items), 1e-2);
            StringAssert.Contains("already", Fit(s, v, "old_brake").Message);

            Assert.IsTrue(Fit(s, v, "modern_car_muffler").Ok);
            Assert.AreEqual(def.EngineNoise * 0.7f, VehicleFitRules.EngineNoise(v, def, items), 1e-3);
            s.Player.Inventory.TryAddStack(new ItemStack(VehicleRules.KeyItem, 1, 0, v.LockId));
            v.Fuel = 10f;
            s.Player.Position = v.Position;
            Assert.IsTrue(s.Vehicles.Enter(v.Id).Ok);
            Assert.IsTrue(s.Vehicles.ToggleEngine().Ok);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(s.Zombies.Noise.Events.Any(e => e.Source == "engine" && System.Math.Abs(e.Radius - def.EngineNoise * 0.7f) < 1e-3),
                "the quiet muffler is heard less far");
            s.Vehicles.ToggleEngine();
            s.Vehicles.Exit();
            s.Player.Position = v.Position + new Vec3(1.8f, 0f, 0f);

            // Shock absorbers soak up a crash.
            Assert.IsTrue(Fit(s, v, "modern_suspension").Ok);
            Assert.AreEqual("Brakes 15% less hard · takes 30% less in a crash", VehicleFitRules.Handling(v, items));
            v.Body = 100f;
            s.Vehicles.ReportCrash(v.Id, 20f);
            Assert.AreEqual(100f - 16f * 2.2f * 0.7f, v.Body, 1e-2);

            // A smaller tank must not spill what is in the old one.
            v.Fuel = 40f;
            OpResult small = Fit(s, v, "small_gas_tank");
            Assert.IsFalse(small.Ok);
            StringAssert.Contains("drain", small.Message);
            v.Fuel = 20f;
            Assert.IsTrue(Fit(s, v, "small_gas_tank").Ok);
            Assert.AreEqual(def.FuelCapacity * 0.75f, VehicleFitRules.FuelCapacity(v, def, items), 1e-3);
            Assert.IsTrue(Fit(s, v, "big_gas_tank").Ok);
            Assert.AreEqual(def.FuelCapacity * 1.4f, VehicleFitRules.FuelCapacity(v, def, items), 1e-3);
            Assert.IsTrue(Fit(s, v, "normal_gas_tank").Ok);
            Assert.AreEqual(def.FuelCapacity, VehicleFitRules.FuelCapacity(v, def, items), 1e-3);
        }

        [Test]
        public void Panels_Glass_Seats_Cargo_AndGlovebox()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState v = Sedan(s);
            VehicleDefinition def = s.Vehicles.Def(v);
            ItemCatalog items = s.Content.Items;
            v.Body = 50f;
            StringAssert.Contains("wrench", Fit(s, v, "front_car_door").Message);
            Tools(s, "lug_wrench");
            Assert.IsTrue(Fit(s, v, "front_car_door").Ok);
            Assert.AreEqual(65f, v.Body, 1e-3);
            Assert.IsTrue(Fit(s, v, "engine_door").Ok);
            Assert.IsTrue(Fit(s, v, "trunk_door").Ok);
            Assert.AreEqual(89f, v.Body, 1e-3);
            OpResult glass = Fit(s, v, "windshield");
            Assert.IsFalse(glass.Ok);
            StringAssert.Contains("screwdriver", glass.Message);
            Tools(s, "screwdriver");
            Assert.IsTrue(Fit(s, v, "windshield").Ok);
            Assert.AreEqual(99f, v.Body, 1e-3);

            // Door glass replaces a smashed window, and only then.
            StringAssert.Contains("broken", Fit(s, v, "front_window").Message);
            v.Locked = true;
            Assert.IsTrue(s.Vehicles.SmashWindow(v.Id).Ok);
            Assert.IsTrue(v.WindowBroken);
            OpResult mended = Fit(s, v, "front_window");
            Assert.IsTrue(mended.Ok, mended.Message);
            Assert.IsFalse(v.WindowBroken, "the glass is back: it can be locked again");

            // The cargo floor and the rear seats decide what the trunk carries.
            Assert.AreEqual(def.StorageMaxWeight, v.Storage.MaxWeight, 1e-3);
            Assert.IsTrue(Fit(s, v, "big_trunk").Ok);
            Assert.AreEqual(def.StorageMaxWeight * 1.3f, v.Storage.MaxWeight, 1e-3);
            Assert.IsTrue(Fit(s, v, "van_seats_trunk").Ok);
            Assert.AreEqual(def.StorageMaxWeight * 1.3f * 1.25f, v.Storage.MaxWeight, 1e-3);
            Assert.IsTrue(v.Storage.TryAdd("iron_ore", 65), "130 kg of ore in the trunk");
            OpResult smaller = Fit(s, v, "small_trunk");
            Assert.IsFalse(smaller.Ok, "a shallow tub would carry 120 kg");
            StringAssert.Contains("unload", smaller.Message);
            Assert.IsTrue(Fit(s, v, "normal_car_seat").Ok, "the seats back in: 156 kg still carries the ore");
            Assert.AreEqual(def.StorageMaxWeight * 1.3f, v.Storage.MaxWeight, 1e-3);

            Assert.IsTrue(Fit(s, v, "glove_box").Ok);
            Assert.AreEqual(def.GloveboxMaxWeight * 1.5f, v.Glovebox.MaxWeight, 1e-3);
            Assert.AreEqual(def.GloveboxMaxWeight * 1.5f, VehicleFitRules.GloveboxWeight(v, def, items), 1e-3);

            // A hood ornament claims it.
            Assert.IsFalse(v.Claimed);
            Assert.IsTrue(Fit(s, v, "hood_ornament").Ok);
            Assert.IsTrue(v.Claimed);
            StringAssert.Contains("hood_ornament", string.Join(",", v.Fitted.Values));

            // Parts that do not suit the vehicle say why.
            VehicleState pickup = Seeded(s, "vehicle:hartley_pickup");
            StringAssert.Contains("four-door", Fit(s, pickup, "rear_car_door").Message);
            VehicleState atv = Seeded(s, "vehicle:dawson_atv");
            StringAssert.Contains("no hood", Fit(s, atv, "hood_ornament").Message);
        }

        [Test]
        public void FootPump_PutsAirBackInSoftTyres_ButNotTread()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState v = Sedan(s);
            v.Tyres = 30f;
            StringAssert.Contains("carry a foot pump", s.Vehicles.PumpProblem(v), "the button says so before it is clicked");
            OpResult r = s.Vehicles.PumpTyres(v.Id);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("foot pump", r.Message);
            Tools(s, "tire_pump");
            Assert.AreEqual("", s.Vehicles.PumpProblem(v));
            Assert.IsTrue(s.Vehicles.PumpTyres(v.Id).Ok);
            Assert.AreEqual(50f, v.Tyres, 1e-3);
            Assert.IsTrue(s.Vehicles.PumpTyres(v.Id).Ok);
            Assert.AreEqual(60f, v.Tyres, 1e-3, "never past 60");
            StringAssert.Contains("as hard as", s.Vehicles.PumpProblem(v));
            StringAssert.Contains("new wheels", s.Vehicles.PumpTyres(v.Id).Message);
            v.Tyres = 2f;
            StringAssert.Contains("shredded", s.Vehicles.PumpProblem(v));
            StringAssert.Contains("shredded", s.Vehicles.PumpTyres(v.Id).Message);
        }

        [Test]
        public void LightBar_LuresTheInfected_UntilTheBatteryGivesOut()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState v = Sedan(s);
            StringAssert.Contains("no light bar", s.Vehicles.SetLightbar(v.Id, true).Message);
            Tools(s, "screwdriver");
            Assert.IsTrue(Fit(s, v, "lightbar").Ok);
            Assert.IsTrue(s.Vehicles.SetLightbar(v.Id, true).Ok);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(s.Zombies.Noise.Events.Any(e => e.Source == "light bar" && e.Radius >= VehicleFitRules.LureRadius - 1e-3),
                "the flashing draws the infected from far off");

            v.Battery = 5.4f;
            TestSupport.Run(s, GameHours(s, 0.06), 0.25);
            Assert.IsFalse(v.LightbarOn, "a flat battery puts it out");
            Assert.Less(v.Battery, 5f);
            StringAssert.Contains("flat", s.Vehicles.SetLightbar(v.Id, true).Message);
        }

        [Test]
        public void BatteryCharger_ChargesFromAPoweredNetwork_AndComesBackOff()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState v = Sedan(s);
            v.Battery = 20f;
            v.HoodOpen = false;
            VehicleDefinition def = s.Vehicles.Def(v);
            Assert.IsTrue(s.Vehicles.SetHood(v.Id, true).Ok);
            StringAssert.Contains("carry a car battery charger", s.Vehicles.ChargerProblem(v, def), "the button says so before it is clicked");
            Assert.IsTrue(s.Vehicles.SetHood(v.Id, false).Ok);
            Tools(s, VehicleFitRules.ChargerItem);
            StringAssert.Contains("Open the hood", s.Vehicles.ChargerProblem(v, def));
            StringAssert.Contains("hood", s.Vehicles.ClipCharger(v.Id).Message);
            Assert.IsTrue(s.Vehicles.SetHood(v.Id, true).Ok);
            StringAssert.Contains("park within", s.Vehicles.ChargerProblem(v, def));
            StringAssert.Contains("Nothing with power", s.Vehicles.ClipCharger(v.Id).Message);

            Structure gen = TestSupport.Build(s.World, "generator", v.Position + new Vec3(-4f, 0f, 3f));
            gen.Generator.Fuel.TryAdd("fuel_can", 2);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.AreEqual("", s.Vehicles.ChargerProblem(v, def));
            OpResult clip = s.Vehicles.ClipCharger(v.Id);
            Assert.IsTrue(clip.Ok, clip.Message);
            Assert.AreEqual(0, s.Player.Inventory.Count(VehicleFitRules.ChargerItem), "the charger is on the battery");
            Assert.AreEqual(gen.Id, v.ChargingFrom);

            TestSupport.Run(s, GameHours(s, 0.4), 0.25);
            Assert.AreEqual(20f + 40f, v.Battery, 3f, "about 40 points in 0.4 of a game hour");
            Assert.Greater(s.Power.NetworkOf(gen.Id).SuppliedWatts, VehicleFitRules.ChargerWatts - 1f, "the generator carries the charger's load");

            TestSupport.Run(s, GameHours(s, 0.7), 0.25);
            Assert.AreEqual(100f, v.Battery, 1e-3);
            Assert.IsFalse(v.ChargingFrom.IsValid, "full: it stops charging");
            Assert.AreEqual(VehicleFitRules.ChargerItem, v.Charger, "the charger stays clipped on until taken off");
            Assert.IsTrue(s.Vehicles.UnclipCharger(v.Id).Ok);
            Assert.AreEqual(1, s.Player.Inventory.Count(VehicleFitRules.ChargerItem));

            // Out of fuel, the charger waits: no power, no charge.
            v.Battery = 30f;
            for (int i = 0; i < gen.Generator.Fuel.SlotCount; i++) gen.Generator.Fuel.TakeFromSlot(i, 99);
            gen.Generator.BufferJoules = 0;
            TestSupport.Run(s, 1.0, 0.25);
            StringAssert.Contains("Nothing with power", s.Vehicles.ClipCharger(v.Id).Message);
        }

        [Test]
        public void FittedParts_TheLightBar_AndTheCharger_AreKeptInTheSave()
        {
            GameSession s = TestSupport.NewSession();
            VehicleState v = Sedan(s);
            Tools(s, "jack", "lug_wrench", "screwdriver");
            Assert.IsTrue(Fit(s, v, "modern_brake").Ok);
            Assert.IsTrue(Fit(s, v, "big_trunk").Ok);
            Assert.IsTrue(Fit(s, v, "lightbar").Ok);
            Assert.IsTrue(Fit(s, v, "hood_ornament").Ok);
            Assert.IsTrue(s.Vehicles.SetLightbar(v.Id, true).Ok);
            Structure gen = TestSupport.Build(s.World, "generator", v.Position + new Vec3(-4f, 0f, 3f));
            gen.Generator.Fuel.TryAdd("fuel_can", 1);
            TestSupport.Run(s, 1.0, 0.25);
            v.Battery = 50f;
            v.HoodOpen = true;
            Tools(s, VehicleFitRules.ChargerItem);
            Assert.IsTrue(s.Vehicles.ClipCharger(v.Id).Ok);

            string text = SaveSerializer.Serialize(s.World, "t", 1);
            WorldState l = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            VehicleState back = l.Vehicles[v.Id];
            CollectionAssert.AreEquivalent(v.Fitted, back.Fitted);
            Assert.AreEqual(v.Storage.MaxWeight, back.Storage.MaxWeight, 1e-3);
            Assert.IsTrue(back.LightbarOn && back.Claimed);
            Assert.AreEqual(VehicleFitRules.ChargerItem, back.Charger);
            Assert.AreEqual(gen.Id, back.ChargingFrom);
        }
    }
}
