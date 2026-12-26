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
            get => _heard ??= new DriveSound(this);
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
            if (Heard is DriveSound own) own.Update(running, dt);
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
            if (_gc == null || _gc.Audio == null) return;
            _gc.Audio.Drop(ref _horn, 0.05f);
            _gc.Audio.Drop(ref _alarm, 0.05f);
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

        /// <summary>How far one wheel slides (TyreRules.Slip).</summary>
        private float SlipOf(WheelCollider w, in WheelHit hit) =>
            TyreRules.Slip(hit.forwardSlip, hit.sidewaysSlip, w.rpm * w.radius * (Mathf.PI / 30f), ForwardSpeed, _voices != null ? _voices.Under : Ground.Asphalt);

        /// <summary>The engine and gearbox it drives with (VehicleView.Drive.cs), as the ear wants them.</summary>
        private sealed class DriveSound : IVehicleSound
        {
            private readonly VehicleView _car;

            internal DriveSound(VehicleView car)
            {
                _car = car;
            }

            public float Rpm => _car.Rpm;
            public float IdleRpm => DrivetrainRules.Idle(_car.Def);
            public float RedlineRpm => DrivetrainRules.Redline(_car.Def);
            public float Load { get; private set; }
            public float Slip => _car.Slip;

            internal void Update(bool running, float dt)
            {
                // The foot on the brake, or between two gears: the car turns the engine.
                float push = !running || !_car.Driven || _car.Shifting || (_car.Braking && !_car.Handbrake) ? 0f : Mathf.Abs(_car.Throttle);
                Load = Mathf.MoveTowards(Load, push, dt * 7f);
            }
        }
    }
}
