using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Services
{
    // What a vehicle is heard by (CarAlarmRules).
    public sealed partial class VehicleService
    {
        /// <summary>Revs at which an engine is as loud as its figure says.</summary>
        public const float PlainRevs = 0.375f;

        /// <summary>How hard the engine of the driven vehicle turns, 0 idle .. 1 redline, as last reported.</summary>
        public float CurrentRevs { get; private set; } = PlainRevs;

        /// <summary>The horn of the vehicle the survivor sits in, held for another <see cref="CarAlarmRules.HornEvery"/> seconds.</summary>
        public OpResult SoundHorn()
        {
            VehicleState v = Current;
            if (v == null) return OpResult.Fail("not_in", "Get in first.");
            if (v.Battery <= CarAlarmRules.FlatBattery) return OpResult.Fail("battery", "The horn is silent: the battery is flat.");
            _s.EmitNoise(v.Position, CarAlarmRules.HornLoudness, CarAlarmRules.HornNoise);
            return OpResult.Success("You sound the horn.");
        }

        /// <summary>A break-in or a knock: the alarm goes off if this car has one that is set.</summary>
        private void SetOffAlarm(VehicleState v)
        {
            if (CarAlarmRules.Ringing(v, _s.Now) || !CarAlarmRules.Armed(World.Seed, v, Def(v))) return;
            v.AlarmUntil = _s.Now + CarAlarmRules.RingSeconds;
            _s.EmitNoise(v.Position, CarAlarmRules.Loudness, CarAlarmRules.AlarmNoise);
            _s.Events.Publish(new Notification($"The {Def(v).Name.ToLowerInvariant()}'s alarm goes off! It is heard streets away. Start the engine or get clear.", Severity.Danger));
        }

        /// <summary>Once a second while an alarm is on: a noise, until it runs out or is silenced.</summary>
        internal void RingAlarm(VehicleState v)
        {
            if (CarAlarmRules.Ringing(v, _s.Now)) _s.EmitNoise(v.Position, CarAlarmRules.Loudness, CarAlarmRules.AlarmNoise);
            else v.AlarmUntil = 0;
        }

        /// <summary>A crash is heard, once for both vehicles, and sets off the alarm of one that stood there.</summary>
        private void HearCrash(VehicleState v, float speed)
        {
            if (Player.VehicleId == v.Id || !Player.InVehicle) _s.EmitNoise(v.Position, CarAlarmRules.CrashLoudness(speed), CarAlarmRules.CrashNoise);
            if (Player.VehicleId != v.Id && speed >= CarAlarmRules.KnockFrom) SetOffAlarm(v);
        }
    }
}
