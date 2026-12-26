using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The horn and the alarm, as they are heard. What comes of them is VehicleService.Noise.
    public sealed partial class VehicleView
    {
        private SoundVoice _horn, _alarm;

        /// <summary>The horn is held: people get out of the way sooner.</summary>
        public bool HornSounding { get; private set; }

        /// <summary>The alarm rings and the indicators flash.</summary>
        public bool AlarmRinging { get; private set; }

        /// <summary>Holds the horn or lets it go (every frame, by whoever drives).</summary>
        public void HoldHorn(bool held)
        {
            HornSounding = held;
            AudioDirector audio = _gc.Audio;
            if (audio == null) return;
            if (!held) audio.Drop(ref _horn, 0.05f);
            else if (_horn == null)
            {
                _horn = audio.Hold("loop_horn", transform, new Vector3(0f, 0.7f, Def.SizeZ * 0.45f), 1f);
                if (_horn != null) _horn.Fade = 40f;
            }
        }

        private void UpdateAlarm(VehicleState v)
        {
            AlarmRinging = v.AlarmUntil > 0 && CarAlarmRules.Ringing(v, _gc.Session.Now);
            AudioDirector audio = _gc.Audio;
            if (audio == null || AlarmRinging == (_alarm != null)) return;
            if (AlarmRinging)
            {
                _alarm = audio.Hold("loop_car_alarm", transform, new Vector3(0f, 0.8f, Def.SizeZ * 0.3f), 1f);
                if (_alarm != null) _alarm.Fade = 40f;
                if (audio.Carries("loop_car_alarm", transform.position)) audio.SetCaption("[A car alarm]");
            }
            else audio.Drop(ref _alarm, 0.05f);
        }
    }
}
