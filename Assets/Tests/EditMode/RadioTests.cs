using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Radios and power you carry: the emergency broadcast's forecast a day ahead, batteries running down and put in fresh,
    /// a ham radio on a car battery calling survivors onto the map, walkie-talkie calls from colonists with infected on
    /// them, siphoning with a hose, a car battery swapped into a car, the generator set up and packed away, and the save.
    /// </summary>
    public sealed class RadioTests
    {
        private static GameSession Listener()
        {
            GameSession s = TestSupport.NewSession();
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static int Give(GameSession s, string id)
        {
            Assert.IsTrue(s.Player.Inventory.TryAdd(id, 1, -1, NewItems.StateOf(s.Content.Items.Get(id))), "could not hold " + id);
            return Slot(s, id);
        }

        private static int Slot(GameSession s, string id)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static void Hours(GameSession s, double hours) => TestSupport.Run(s, hours * s.World.Clock.SecondsPerGameHour, 0.25);

        [Test]
        public void ARadioOn_ForecastsTheWeatherADayAhead()
        {
            GameSession s = Listener();
            s.Weather.Tick(0.1);
            WeatherState w = s.World.Weather;
            double hour = s.World.Clock.SecondsPerGameHour;
            w.Kind = WeatherKind.Clear;
            w.NextKind = WeatherKind.Storm;
            w.EndsAt = s.Now + 10 * hour;
            w.ColdSnapStartAt = s.Now + 20 * hour;
            w.ColdSnapEndAt = s.Now + 30 * hour;
            WeatherForecast plain = s.Forecast();
            Assert.Less(plain.StormInHours, 0, "without a radio the storm is not known ten hours out");
            Assert.Less(plain.ColdSnapInHours, 0);
            Assert.IsFalse(plain.ByRadio);

            int radio = Give(s, "radio");
            OpResult on = s.ToggleRadio(radio);
            Assert.IsTrue(on.Ok, on.Message);
            StringAssert.Contains("a day ahead", on.Message);
            WeatherForecast heard = s.Forecast();
            Assert.IsTrue(heard.ByRadio);
            Assert.AreEqual(10.0, heard.StormInHours, 0.05, "the broadcast forecasts the storm");
            Assert.AreEqual(20.0, heard.ColdSnapInHours, 0.05, "and the cold snap");
            Assert.AreEqual(WeatherKind.Storm, heard.NextKind);
            Assert.AreEqual("in about 10 h", heard.NextWhen);
            Assert.AreEqual("within the hour", new WeatherForecast { NextInHours = 0.3 }.NextWhen, "not \"in about 0 h\"");

            w.ColdSnapStartAt = s.Now + 30 * hour;
            Assert.Less(s.Forecast().ColdSnapInHours, 0, "a day ahead, no further");
            Assert.IsTrue(s.ToggleRadio(radio).Ok);
            Assert.IsFalse(s.Forecast().ByRadio, "switched off it hears nothing");
            int walkie = Give(s, "walkie_talkie");
            Assert.IsTrue(s.ToggleRadio(walkie).Ok);
            Assert.IsFalse(s.Forecast().ByRadio, "a walkie-talkie does not pick up the broadcast");
        }

        [Test]
        public void Batteries_RunDown_AndFreshOnesPutItBackOn()
        {
            GameSession s = Listener();
            var notes = new List<string>();
            s.Events.Subscribe<Notification>(n => notes.Add(n.Message));
            int radio = Give(s, "radio");
            float hours = s.Content.Items.Get("radio").Radio.Hours;
            Assert.IsTrue(s.ToggleRadio(radio).Ok);
            Hours(s, hours * 0.1);
            Assert.AreEqual(0.1f, s.Player.Inventory.GetSlot(radio).State.Spent, 0.01f, "a tenth of its batteries in a tenth of its hours");
            // Nearly flat (the survivor would starve waiting the whole time out).
            s.Player.Inventory.SetSlotRaw(radio, s.Player.Inventory.GetSlot(radio).WithState(s.Player.Inventory.GetSlot(radio).State.WithSpent(0.99f)));
            Hours(s, hours * 0.01 + 0.2);
            Assert.IsFalse(RadioRules.IsOn(s.Player.Inventory.GetSlot(radio)), "flat, it goes off");
            Assert.IsTrue(notes.Any(n => n.Contains("batteries are flat")), "and says so");
            OpResult dead = s.ToggleRadio(radio);
            Assert.IsFalse(dead.Ok);
            StringAssert.Contains("flat", dead.Message);

            string refill = s.Content.Items.Get("radio").Radio.Refill;
            Assert.IsFalse(string.IsNullOrEmpty(refill));
            Assert.IsTrue(s.Player.Inventory.TryAdd(refill, 1));
            OpResult fresh = s.Refill(radio);
            Assert.IsTrue(fresh.Ok, fresh.Message);
            Assert.AreEqual(0, s.Player.Inventory.Count(refill), "the batteries are used");
            Assert.IsTrue(s.ToggleRadio(radio).Ok, "fresh batteries put it back on");
        }

        [Test]
        public void AHamRadio_RunsOffACarBattery_AndDrainsIt()
        {
            GameSession s = Listener();
            int ham = Give(s, "ham_radio");
            OpResult none = s.ToggleRadio(ham);
            Assert.IsFalse(none.Ok);
            StringAssert.Contains("car battery", none.Message);
            int battery = Give(s, RadioRules.CarBatteryItem);
            Assert.AreEqual(100f, RadioRules.Charge(s.Player.Inventory.GetSlot(battery)), 0.01f);
            Assert.IsTrue(s.ToggleRadio(ham).Ok);
            Hours(s, 5);
            Assert.AreEqual(100f - 500f * RadioRules.CarBatteryDrainPerHour, RadioRules.Charge(s.Player.Inventory.GetSlot(battery)), 0.6f,
                "the car battery runs it down a little each hour");
            Assert.IsTrue(s.Forecast().ByRadio, "a ham radio hears the broadcast too");
            s.Player.Inventory.SetSlotRaw(battery, s.Player.Inventory.GetSlot(battery).WithState(ItemState.Default.WithSpent(0.999f)));
            Hours(s, 0.5);
            Assert.IsFalse(RadioRules.IsOn(s.Player.Inventory.GetSlot(ham)), "a flat car battery puts it off");
        }

        [Test]
        public void CallingOut_OnAHamRadio_MarksSurvivorsInRange_OnceEach()
        {
            GameSession s = Listener();
            foreach (EntityId id in s.World.Colonists.Keys.ToList()) s.World.Colonists.Remove(id);
            Vec3 p = s.Player.Position;
            ColonistState near = s.Colony.CreateSurvivor("Near Survivor", p + new Vec3(500f, 0f, 0f), null);
            ColonistState mid = s.Colony.CreateSurvivor("Mid Survivor", p + new Vec3(0f, 0f, 1500f), null);
            ColonistState far = s.Colony.CreateSurvivor("Far Survivor", p + new Vec3(-9000f, 0f, 0f), null);
            int walkie = Give(s, "walkie_talkie");
            Assert.IsTrue(s.ToggleRadio(walkie).Ok);
            StringAssert.Contains("ham radio", s.CallOnRadio(walkie).Message, "a walkie-talkie cannot call that far");

            int ham = Give(s, "ham_radio");
            Give(s, RadioRules.CarBatteryItem);
            StringAssert.Contains("Switch", s.CallProblem(ham));
            Assert.IsTrue(s.ToggleRadio(ham).Ok);
            Assert.AreEqual("", s.CallProblem(ham));
            int markers = s.World.Navigation.Markers.Count;
            OpResult call = s.CallOnRadio(ham);
            Assert.IsTrue(call.Ok, call.Message);
            StringAssert.Contains("Near Survivor", call.Message);
            StringAssert.Contains("Mid Survivor", call.Message);
            StringAssert.DoesNotContain("Far Survivor", call.Message, "beyond its range");
            Assert.IsTrue(near.HeardOnRadio && mid.HeardOnRadio && !far.HeardOnRadio);
            Assert.AreEqual(markers + 2, s.World.Navigation.Markers.Count, "each who answered is marked on the map");
            Assert.IsTrue(s.World.Navigation.Markers.Any(m => m.Name == "Survivor: Near Survivor" && Vec3.DistanceXZ(m.Position, near.Position) < 0.1f));

            Assert.IsFalse(s.CallOnRadio(ham).Ok, "a call takes a few seconds");
            TestSupport.Run(s, RadioRules.CallSeconds + 0.5, 0.25);
            OpResult again = s.CallOnRadio(ham);
            Assert.IsTrue(again.Ok);
            StringAssert.Contains("static", again.Message, "nobody new answers");
            Assert.AreEqual(markers + 2, s.World.Navigation.Markers.Count);

            // A full map: whoever answers is not counted as heard, and answers the next call again.
            ColonistState late = s.Colony.CreateSurvivor("Late Survivor", p + new Vec3(300f, 0f, 300f), null);
            while (s.World.Navigation.Markers.Count < MapNavigation.MaxMarkers)
                s.World.Navigation.AddMarker(s.World.Ids.Allocate(), "filler", p, MarkerKind.Custom, out _);
            TestSupport.Run(s, RadioRules.CallSeconds + 0.5, 0.25);
            OpResult full = s.CallOnRadio(ham);
            StringAssert.Contains("no room", full.Message);
            Assert.IsFalse(late.HeardOnRadio);
        }

        [Test]
        public void AWalkieTalkie_BringsAColonistsCall_WhenInfectedAreOnThem()
        {
            GameSession s = Listener();
            var calls = new List<string>();
            s.Events.Subscribe<Notification>(n => { if (n.Message.Contains("(walkie)")) calls.Add(n.Message); });
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            Structure crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            ColonistState c = s.World.Colonists.Values.First(x => !x.Recruited);
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            int walkie = Give(s, "walkie_talkie");
            Assert.IsTrue(s.ToggleRadio(walkie).Ok);
            s.Zombies.Spawn(c.Position + new Vec3(6f, 0f, 0f), "wanderer", new DeterministicRandom(4));
            s.TickRadios(1.1);
            Assert.AreEqual(0, calls.Count, "without the settlement's own walkie-talkie nobody can call");

            Assert.IsTrue(crate.Storage.TryAdd("walkie_talkie", 1, -1, NewItems.StateOf(s.Content.Items.Get("walkie_talkie"))));
            s.TickRadios(1.1);
            Assert.AreEqual(1, calls.Count, "with one in store the colonist calls it in");
            StringAssert.Contains(c.Name, calls[0]);
            StringAssert.Contains("one of them", calls[0]);
            s.TickRadios(1.1);
            Assert.AreEqual(1, calls.Count, "once an hour, not every second");

            Assert.IsTrue(s.ToggleRadio(walkie).Ok);
            s.Player.Position = p + new Vec3(5000f, 0f, 0f);
            Assert.IsTrue(s.ToggleRadio(walkie).Ok);
            s.World.Clock.Advance(2 * s.World.Clock.SecondsPerGameHour);
            s.TickRadios(1.1);
            Assert.AreEqual(1, calls.Count, "out of the walkie-talkie's range nothing comes through");
        }

        [Test]
        public void Siphoning_ATank_NeedsAHose()
        {
            GameSession s = Listener();
            VehicleState car = s.World.Vehicles.Values.First(v => v.Fuel > 5f);
            VehicleDefinition def = s.Vehicles.Def(car);
            s.Player.Position = VehicleRules.FillerPosition(car, def);
            int can = Give(s, FuelRules.JerrycanEmpty);
            string problem = s.Fuel.Problem(FuelEnd.Vehicle(car.Id), FuelEnd.Can(can));
            StringAssert.Contains("hose", problem);
            Give(s, "rubber_hose");
            Assert.AreEqual("", s.Fuel.Problem(FuelEnd.Vehicle(car.Id), FuelEnd.Can(can)));
            Assert.IsTrue(s.Fuel.Start(FuelEnd.Vehicle(car.Id), FuelEnd.Can(can)).Ok);
        }

        [Test]
        public void ACarBattery_SwapsIntoACar_AndTheOldOneComesOut()
        {
            GameSession s = Listener();
            VehicleState car = s.World.Vehicles.Values.First(v => s.Vehicles.Def(v) != null && s.Vehicles.Def(v).HasHood);
            car.Battery = 3f;
            car.HoodOpen = true;
            s.Player.Position = car.Position + new Vec3(0f, 0f, 3f);
            int battery = Give(s, RadioRules.CarBatteryItem);
            s.Player.Inventory.SetSlotRaw(battery, s.Player.Inventory.GetSlot(battery).WithState(ItemState.Default.WithSpent(0.2f)));
            OpResult r = s.Vehicles.Repair(car.Id, VehicleComponent.Battery);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(80f, car.Battery, 0.01f, "the car takes the battery's charge");
            int old = Slot(s, RadioRules.CarBatteryItem);
            Assert.GreaterOrEqual(old, 0, "the old battery comes out");
            Assert.AreEqual(3f, RadioRules.Charge(s.Player.Inventory.GetSlot(old)), 0.01f, "with the car's old charge");
            StringAssert.Contains("swap", r.Message.ToLowerInvariant());
        }

        [Test]
        public void TheGenerator_SetsUp_PowersALamp_AndPacksAway()
        {
            GameSession s = Listener();
            s.Weather.Hold(WeatherKind.Clear);
            int gen = Give(s, "generator");
            Vec3 spot = s.Player.Position + new Vec3(3f, 0f, 0f);
            OpResult placed = s.PlaceFromItem(gen, spot, 0f, null, out Structure g);
            Assert.IsTrue(placed.Ok, placed.Message);
            Assert.AreEqual("portable_generator", g.DefId);
            Assert.IsTrue(g.IsComplete && g.IsGear, "it is set up at once, as gear");
            Assert.AreEqual(0, s.Player.Inventory.Count("generator"));
            Structure lamp = TestSupport.Build(s.World, "lamp", spot + new Vec3(2.5f, 0f, 0f));
            Assert.IsTrue(g.Generator.Fuel.TryAdd("fuel_can", 1), "it takes fuel");
            g.Enabled = true;
            // Lamps draw at night.
            while (!s.World.Clock.IsNight) s.World.Clock.Advance(s.World.Clock.SecondsPerGameHour);
            TestSupport.Run(s, 3.0, 0.25);
            Assert.IsTrue(lamp.Power.Powered, "a lamp near it is powered: " + lamp.Power.Reason);

            OpResult packed = s.Construction.PackUp(g, s.Player.Inventory);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, s.Player.Inventory.Count("generator"), "it packs away into the backpack");
            Assert.IsFalse(s.World.Structures.ContainsKey(g.Id));
        }

        [Test]
        public void Radios_AndSurvivorsHeard_AreKeptInTheSave()
        {
            GameSession s = Listener();
            int radio = Give(s, "radio");
            Assert.IsTrue(s.ToggleRadio(radio).Ok);
            ColonistState c = s.World.Colonists.Values.First(x => !x.Recruited);
            c.HeardOnRadio = true;
            string text = SaveSerializer.Serialize(s.World, "t", 1);
            WorldState back = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            Assert.IsTrue(back.Colonists[c.Id].HeardOnRadio);
            Assert.IsTrue(RadioRules.IsOn(back.Player.Inventory.GetSlot(radio)), "the radio is still on");
        }
    }
}
