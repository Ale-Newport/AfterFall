using Afterfall.Domain.Audio;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What is heard of a vehicle, and what its tyres leave behind. The loops themselves are kept by CarVoices.
    public sealed partial class VehicleView
    {
        private IVehicleSound _heard;
        private CarVoices _voices;
        private bool _runningKnown;

        /// <summary>Speed, load and slip for the ear.</summary>
        public IVehicleSound Heard
        {
            get => _heard ??= new SpeedSound(this);
            set => _heard = value;
        }

        /// <summary>The loops of this vehicle that sound (the scripted tour looks at them).</summary>
        internal CarVoices Voices => _voices;

        /// <summary>Whether the engine sound is playing now.</summary>
        public bool EngineAudible => _voices != null && _voices.EngineAudible;

        /// <summary>The siren goes with the light bar.</summary>
        public bool SirenAudible => _voices != null && _voices.SirenAudible;

        private void UpdateSound(VehicleState v, bool running, float dt)
        {
            AudioDirector audio = _gc.Audio;
            if (audio == null) return;
            // A vehicle that comes into view with its engine on has not just been started.
            if (_runningKnown && running != _wasRunning) audio.PlayAt(running ? "engine_start" : "engine_stop", transform.position + Vector3.up * 0.6f, running ? 0.8f : 0.7f, 0.03f);
            _runningKnown = true;
            _wasRunning = running;
            if (_voices == null)
            {
                if (!running && !Driven && !v.LightbarOn) return;
                _voices = new CarVoices(audio, this);
            }
            if (_heard is SpeedSound guess) guess.Update(running, dt);
            _voices.Update(running, Driven, v.LightbarOn && _flash != null, dt);
            if (Driven) MarkTyres(audio);
        }

        /// <summary>At least one wheel is on the ground, and how fast the body rises or falls.</summary>
        internal bool OnWheels
        {
            get
            {
                foreach (WheelCollider w in _wheels)
                    if (w.enabled && w.isGrounded) return true;
                return false;
            }
        }

        /// <summary>The slip of the worst wheel along and across, for the scripted tour.</summary>
        internal string SlipParts
        {
            get
            {
                float along = 0f, across = 0f;
                foreach (WheelCollider w in _wheels)
                {
                    if (!w.enabled || !w.GetGroundHit(out WheelHit hit)) continue;
                    along = Mathf.Max(along, Mathf.Abs(hit.forwardSlip));
                    across = Mathf.Max(across, Mathf.Abs(hit.sidewaysSlip));
                }
                return $"along {along:0.00}, across {across:0.00}";
            }
        }

        internal float RiseSpeed => _rb != null ? _rb.linearVelocity.y : 0f;

        /// <summary>The vehicle goes: so does everything that sounds on it.</summary>
        private void CloseSound()
        {
            _voices?.Close();
            _voices = null;
        }

        private void MarkTyres(AudioDirector audio)
        {
            TyreMarks marks = _gc.Tyres;
            if (marks == null) return;
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = _wheels[i];
                if (!w.enabled || !w.GetGroundHit(out WheelHit hit))
                {
                    marks.Lift(i);
                    continue;
                }
                marks.Roll(i, hit.point, hit.normal, transform.right, SlipOf(w, hit), _rb.linearVelocity, _voices.Under, audio.Place.Wet, Def.Category == VehicleCategory.Atv ? 0.2f : 0.17f);
            }
        }

        private float SlipOf(WheelCollider w, in WheelHit hit) =>
            TyreRules.Slip(hit.forwardSlip, hit.sidewaysSlip, w.rpm * w.radius * (Mathf.PI / 30f), ForwardSpeed, _voices != null ? _voices.Under : Ground.Asphalt);

        /// <summary>An engine and gearbox guessed from the speed over the ground and the foot on the pedal.</summary>
        private sealed class SpeedSound : IVehicleSound
        {
            private const float ShiftSeconds = 0.2f;

            private readonly VehicleView _car;
            private int _gear;
            private float _shifting;

            internal SpeedSound(VehicleView car)
            {
                _car = car;
                Rpm = IdleRpm;
            }

            public float Rpm { get; private set; }
            public float IdleRpm => EngineSoundRules.IdleRpm;
            public float RedlineRpm => EngineSoundRules.RedlineRpm;
            public float Load { get; private set; }
            public float Slip { get; private set; }

            internal void Update(bool running, float dt)
            {
                float forward = _car.ForwardSpeed, throttle = _car.Driven ? _car.Throttle : 0f;
                // Backwards there is one gear, a short one.
                bool back = forward < -0.3f;
                float push = back ? Mathf.Max(0f, -throttle) : Mathf.Max(0f, throttle), share = Mathf.Abs(forward) * 3.6f / (back ? 60f : Mathf.Max(30f, _car.Def.MaxSpeedKmh));
                int gear = back ? 0 : EngineSoundRules.Gear(_gear, share, push);
                if (gear != _gear) _shifting = ShiftSeconds;
                _gear = gear;
                _shifting = Mathf.Max(0f, _shifting - dt);
                float target = running ? EngineSoundRules.Rpm(gear, share, push) : 0f;
                Rpm = Mathf.MoveTowards(Rpm, target, dt * (_shifting > 0f ? 9000f : 6000f));
                Load = Mathf.MoveTowards(Load, _shifting > 0f ? 0f : push, dt * 7f);
                float slip = 0f;
                if (_car.Driven)
                    foreach (WheelCollider w in _car._wheels)
                        if (w.enabled && w.GetGroundHit(out WheelHit hit)) slip = Mathf.Max(slip, _car.SlipOf(w, hit));
                Slip = slip;
            }
        }
    }
}
