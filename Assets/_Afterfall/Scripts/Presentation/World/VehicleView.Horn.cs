using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The horn and the alarm, as they are heard. What comes of them is VehicleService.Noise.
    public sealed partial class VehicleView
    {
        private const float HornClip = 0.7f;

        private AudioSource _alarm;
        private float _nextBlast;

        /// <summary>The horn is held: people get out of the way sooner.</summary>
        public bool HornSounding { get; private set; }

        /// <summary>The alarm rings and the indicators flash.</summary>
        public bool AlarmRinging { get; private set; }

        /// <summary>Holds the horn or lets it go (every frame, by whoever drives).</summary>
        public void HoldHorn(bool held)
        {
            HornSounding = held;
            if (!held || Time.time < _nextBlast) return;
            _nextBlast = Time.time + HornClip;
            _gc.Audio?.PlayAt("horn", transform.TransformPoint(new Vector3(0f, 0.7f, Def.SizeZ * 0.45f)), 1f, 0f);
        }

        private void UpdateAlarm(VehicleState v)
        {
            AlarmRinging = v.AlarmUntil > 0 && CarAlarmRules.Ringing(v, _gc.Session.Now);
            if (AlarmRinging && _alarm == null)
            {
                _alarm = gameObject.AddComponent<AudioSource>();
                _alarm.clip = ProceduralAudio.Get("loop_alarm");
                _alarm.loop = true;
                _alarm.playOnAwake = false;
                _alarm.spatialBlend = 1f;
                _alarm.rolloffMode = AudioRolloffMode.Linear;
                _alarm.minDistance = 4f;
                _alarm.maxDistance = CarAlarmRules.Loudness * 1.5f;
                _alarm.dopplerLevel = 0f;
                _alarm.pitch = 1.25f; // quicker and thinner than a building's bell
            }
            if (_alarm == null || AlarmRinging == _alarm.isPlaying) return;
            if (AlarmRinging)
            {
                _alarm.Play();
                _gc.Audio?.SetCaption("[A car alarm]");
            }
            else _alarm.Stop();
        }
    }
}
