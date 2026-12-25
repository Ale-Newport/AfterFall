using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;

namespace Afterfall.Services
{
    // Radios as something to listen to: the knob in a car, the station of the one carried, and what is on the air.
    public sealed partial class GameSession
    {
        /// <summary>What every programme depends on now (<see cref="RadioStations.Playing"/>).</summary>
        public RadioScene RadioNow() => new RadioScene
        {
            Seed = World.Seed, Now = Now, Hour = (float)World.Clock.Hours24, Timeline = Outbreak, Peace = Outbreak == null && Traffic.Districts.Count > 0, Weather = Weather.Forecast(true)
        };

        /// <summary>Turns the radio of the vehicle the survivor sits in to the next station (after the last one it goes off).</summary>
        public OpResult TurnCarRadio()
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            VehicleState v = CarOfSurvivor();
            if (v == null) return OpResult.Fail("not_in_car", "You are not sitting in a vehicle.");
            return CarRadio.Turn(v, Content.Vehicle(v.DefId));
        }

        /// <summary>Turns the radio the survivor carries to the next station.</summary>
        public OpResult TurnCarriedRadio()
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!RadioRules.Listening(Player.Inventory, Content.Items)) return OpResult.Fail("off", "Switch the radio on first.");
            Player.RadioStation = Player.RadioStation >= RadioStations.All.Length ? 1 : Player.RadioStation + 1;
            return OpResult.Success("Radio: " + RadioStations.All[Player.RadioStation - 1].Dial + ".");
        }

        /// <summary>The survivor sits in a vehicle whose radio is on. Whatever it is tuned to, news and forecasts are read there too.</summary>
        public bool CarRadioPlays() => (CarOfSurvivor()?.RadioStation ?? 0) > 0;

        /// <summary>The survivor's own television set is on nearby.</summary>
        public bool TelevisionPlays() => TelevisionNear() != null;

        /// <summary>The television set of the survivor that plays nearby, or null.</summary>
        public Afterfall.Domain.Construction.Structure TelevisionNear() => Player == null ? null : _outbreak != null ? _outbreak.SetNear(Player.Position) : null;

        private VehicleState CarOfSurvivor() =>
            Player != null && Player.InVehicle && World.Vehicles.TryGetValue(Player.VehicleId, out VehicleState v) ? v : null;

        internal void TickCarRadio(VehicleState v, double hours)
        {
            if (v.RadioStation == 0) return;
            if (!v.EngineOn) EmitNoise(v.Position, CarRadio.NoiseRadius, "car radio");
            if (CarRadio.Drain(v, hours) && v.Id == Player.VehicleId) Events.Publish(new Notification("The radio fades out: the battery is flat.", Severity.Warning));
        }
    }
}
