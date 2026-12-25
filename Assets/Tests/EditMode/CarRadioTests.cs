using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The radio in a car and the one carried: the knob, the battery, the infected outside, and what a save keeps.</summary>
    public sealed class CarRadioTests
    {
        private static GameSession InCar(out VehicleState car, string def = "sedan")
        {
            GameSession s = TestSupport.NewSession();
            car = s.World.Vehicles.Values.FirstOrDefault(v => v.DefId == def);
            if (car == null)
            {
                car = new VehicleState { Id = s.World.Ids.Allocate(), DefId = def, Position = s.Player.Position };
                s.World.Vehicles.Add(car.Id, car);
            }
            car.Battery = 100f;
            car.EngineOn = false;
            s.Player.VehicleId = car.Id;
            s.Player.Position = car.Position;
            return s;
        }

        private static string AnyOf(GameSession s, VehicleCategory c) => s.Content.Vehicles.Values.First(v => v.Category == c).Id;

        [Test]
        public void TheKnobGoesThroughTheStationsAndOff()
        {
            GameSession s = InCar(out VehicleState car);
            Assert.IsFalse(s.HearsBroadcast());
            for (int i = 0; i < RadioStations.All.Length; i++)
            {
                OpResult r = s.TurnCarRadio();
                Assert.IsTrue(r.Ok, r.Message);
                StringAssert.Contains(RadioStations.All[i].Name, r.Message);
                Assert.IsTrue(s.HearsBroadcast(), "news are read on every station");
                Assert.IsTrue(s.Forecast().ByRadio);
            }
            StringAssert.Contains("off", s.TurnCarRadio().Message);
            Assert.AreEqual(0, car.RadioStation);
            Assert.IsFalse(s.HearsBroadcast());
        }

        [Test]
        public void ItRefusesWithoutACarWithoutPowerAndOnAQuad()
        {
            GameSession s = InCar(out VehicleState car);
            car.Battery = 1f;
            Assert.AreEqual("flat", s.TurnCarRadio().Code);
            car.EngineOn = true;
            Assert.IsTrue(s.TurnCarRadio().Ok, "the alternator feeds it");
            s.Player.VehicleId = EntityId.None;
            Assert.AreEqual("not_in_car", s.TurnCarRadio().Code);
            Assert.IsFalse(s.HearsBroadcast(), "the radio of a car one has left");
            s = InCar(out _, AnyOf(s, VehicleCategory.Atv));
            Assert.AreEqual("no_radio", s.TurnCarRadio().Code);
        }

        [Test]
        public void ItLivesOffTheBatteryOnlyWhileTheEngineIsOff()
        {
            GameSession s = InCar(out VehicleState car);
            s.TurnCarRadio();
            car.EngineOn = true;
            CarRadio.Drain(car, 5.0);
            Assert.AreEqual(100f, car.Battery);
            car.EngineOn = false;
            Assert.IsFalse(CarRadio.Drain(car, 5.0));
            Assert.AreEqual(100f - 5f * CarRadio.DrainPerHour, car.Battery, 0.01f);
            Assert.IsTrue(CarRadio.Drain(car, 500.0));
            Assert.AreEqual(0, car.RadioStation);
        }

        [Test]
        public void AParkedRadioIsHeardByTheInfected()
        {
            GameSession s = InCar(out VehicleState car);
            s.TurnCarRadio();
            TestSupport.Run(s, 1.5f);
            Assert.IsTrue(s.Zombies.Noise.Events.Any(n => n.Source == "car radio"));
        }

        [Test]
        public void ASaveKeepsTheStations()
        {
            GameSession s = InCar(out VehicleState car);
            s.TurnCarRadio();
            s.TurnCarRadio();
            s.Player.RadioStation = 3;
            string text = SaveSerializer.Serialize(s.World, "radio", 1);
            WorldState loaded = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            Assert.AreEqual(2, loaded.Vehicles[car.Id].RadioStation);
            Assert.AreEqual(3, loaded.Player.RadioStation);
        }

        [Test]
        public void AnOldSaveHasTheRadiosOffAndOnTheEmergencyStation()
        {
            GameSession s = InCar(out VehicleState car);
            string text = SaveSerializer.Serialize(s.World, "radio", 1);
            JObject payload = SaveSerializer.ParseObject(text);
            Assert.IsFalse(payload.Descendants().OfType<JProperty>().Any(p => p.Name == "RadioStation" && p.Value.Type != JTokenType.Null), "nothing is written while it is off");
            WorldState loaded = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            Assert.AreEqual(0, loaded.Vehicles[car.Id].RadioStation);
            Assert.AreEqual(1, loaded.Player.RadioStation);
        }

        [Test]
        public void TheCarriedRadioChangesStationOnlyWhileItIsOn()
        {
            GameSession s = TestSupport.NewSession();
            Assert.AreEqual("off", s.TurnCarriedRadio().Code);
            OutbreakTests.CarryRadio(s);
            for (int i = 1; i < RadioStations.All.Length; i++) StringAssert.Contains(RadioStations.All[i].Name, s.TurnCarriedRadio().Message);
            StringAssert.Contains(RadioStations.All[0].Name, s.TurnCarriedRadio().Message);
        }
    }
}
