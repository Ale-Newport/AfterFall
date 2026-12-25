using Afterfall.Domain.Audio;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The loops of one vehicle. At the wheel the engine is four of them: two speeds on either side of the true one, each
    /// pulling and coasting, mixed by speed and load; under it the tyres on what they roll over, the wind, a skid and the
    /// springs. Any other running engine is a single idling loop.
    /// </summary>
    internal sealed class CarVoices
    {
        /// <summary>The highest frequency of the road and the engine that comes through a closed car.</summary>
        private const float CabinHz = 1900f;

        private readonly AudioDirector _audio;
        private readonly VehicleView _car;
        private readonly string _kind;
        private readonly Vector3 _bonnet;
        private readonly SoundVoice[] _engine = new SoundVoice[4];
        private SoundVoice _idle, _roll, _air, _skid, _siren;
        private string _rolls = "";
        private float _nextGround, _rise, _nextThump;

        internal CarVoices(AudioDirector audio, VehicleView car)
        {
            _audio = audio;
            _car = car;
            _kind = EngineSoundRules.KindOf(car.Def.Category);
            _bonnet = new Vector3(0f, 0.6f, car.Def.Category == VehicleCategory.Atv ? 0f : car.Def.SizeZ * 0.32f);
        }

        /// <summary>What the tyres are on.</summary>
        internal Ground Under { get; private set; } = Ground.Asphalt;

        internal bool EngineAudible => Sounds(_idle) || Sounds(_engine[0]) || Sounds(_engine[1]) || Sounds(_engine[2]) || Sounds(_engine[3]);
        internal bool SirenAudible => Sounds(_siren);

        /// <summary>How loud the tyres slide now, 0..1.</summary>
        internal float Skid => _skid != null ? _skid.Volume : 0f;

        /// <summary>The four loops of the engine at the wheel are up.</summary>
        internal bool Detailed => _engine[0] != null;

        private static bool Sounds(SoundVoice v) => v != null && v.Playing && v.Wanted > 0f;

        internal void Update(bool running, bool driven, bool siren, float dt)
        {
            Engine(running, driven);
            if (driven) Road(dt);
            else LeaveRoad();
            if (siren && _siren == null) _siren = _audio.Hold("loop_siren", _car.transform, new Vector3(0f, 1.6f, 0f), 0.8f);
            else if (!siren) _audio.Drop(ref _siren);
            if (_siren != null) _siren.Doppler = 0.6f;
        }

        private float Muffle => _audio.InCabin && _car.Def.Category != VehicleCategory.Atv ? CabinHz : Occlusion.OpenHz;

        private void Engine(bool running, bool driven)
        {
            if (!running)
            {
                StopEngine();
                return;
            }
            IVehicleSound heard = _car.Heard;
            float turned = Mathf.Max(0f, (heard.Rpm - heard.IdleRpm) / Mathf.Max(1f, heard.RedlineRpm - heard.IdleRpm));
            float rpm = EngineSoundRules.IdleRpm + (EngineSoundRules.RedlineRpm - EngineSoundRules.IdleRpm) * turned;
            // The loops of this kind of engine take the worker a moment; until then the plain one turns.
            if (!driven || !Ready())
            {
                for (int i = 0; i < 4; i++) _audio.Drop(ref _engine[i]);
                _idle ??= _audio.Hold("loop_engine", _car.transform, _bonnet, 0f);
                if (_idle == null) return;
                _idle.Wanted = EngineSoundRules.Volume(rpm, heard.Load);
                _idle.Pitch = (_kind == "single" ? 1.35f : 1f) * rpm / SoundCatalogue.EngineSpeeds[0];
                _idle.Muffle = Muffle;
                _idle.Doppler = driven ? 0f : 0.5f;
                return;
            }
            _audio.Drop(ref _idle, 0.15f);
            EngineMix mix = EngineSoundRules.Mix(rpm, heard.Load);
            float loud = EngineSoundRules.Volume(rpm, heard.Load), pull = Mathf.Sqrt(mix.Load), coast = Mathf.Sqrt(1f - mix.Load), muffle = Muffle;
            Pair(0, mix.First, mix.FirstPitch, loud * mix.FirstVolume, pull, coast, muffle);
            Pair(2, mix.Second, mix.SecondPitch, loud * mix.SecondVolume, pull, coast, muffle);
        }

        private bool Ready()
        {
            bool all = true;
            for (int s = 0; s < SoundCatalogue.EngineSpeeds.Length; s++)
            {
                all &= SoundBank.IsReady(Loop(s, true));
                all &= SoundBank.IsReady(Loop(s, false));
            }
            return all;
        }

        private void Pair(int at, int speed, float pitch, float loud, float pull, float coast, float muffle)
        {
            for (int i = 0; i < 2; i++)
            {
                string loop = Loop(speed, i == 0);
                SoundVoice v = _engine[at + i];
                if (v == null)
                {
                    v = _engine[at + i] = _audio.Hold(loop, _car.transform, _bonnet, 0f);
                    v.Fade = 9f;
                }
                else _audio.Change(v, loop);
                v.Pitch = pitch;
                v.Wanted = loud * (i == 0 ? pull : coast);
                v.Muffle = muffle;
            }
        }

        // Asked for every frame, so the names are made once.
        private string[] _loops;

        private string Loop(int speed, bool load)
        {
            if (_loops == null)
            {
                _loops = new string[SoundCatalogue.EngineSpeeds.Length * 2];
                for (int i = 0; i < _loops.Length; i++) _loops[i] = SoundCatalogue.EngineLoop(_kind, i / 2, i % 2 == 0);
            }
            return _loops[speed * 2 + (load ? 0 : 1)];
        }

        private void Road(float dt)
        {
            float speed = _car.Speed, slip = _car.Heard.Slip, muffle = Muffle;
            bool grounded = _car.OnWheels;
            _nextGround -= dt;
            if (_nextGround <= 0f && grounded)
            {
                _nextGround = 0.25f;
                Under = _audio.Place.GroundOf(_car.transform.position, null);
            }
            float wet = _audio.Place.Wet;
            string rolls = FootstepRules.RollClip(Under, wet);
            if (_roll != null && rolls != _rolls) _audio.Drop(ref _roll, 0.3f);
            if (_roll == null && speed > 0.8f)
            {
                _rolls = rolls;
                _roll = _audio.Hold(rolls, _car.transform, Vector3.zero, 0f);
            }
            if (_roll != null)
            {
                _roll.Wanted = grounded ? EngineSoundRules.Roll(speed) : 0f;
                _roll.Pitch = 0.75f + 0.5f * Mathf.Min(1f, speed / 32f);
                _roll.Muffle = muffle;
            }
            float air = EngineSoundRules.Air(speed);
            if (_air == null && air > 0.01f) _air = _audio.Hold("loop_air", _car.transform, new Vector3(0f, 1.2f, 0f), 0f);
            if (_air != null)
            {
                _air.Wanted = air * (muffle < Occlusion.OpenHz ? 0.7f : 1f);
                _air.Pitch = 0.85f + 0.4f * Mathf.Min(1f, speed / 40f);
            }
            bool loose = FootstepRules.Loose(Under);
            float skid = grounded ? EngineSoundRules.Skid(slip, speed) * (loose ? 1f : Mathf.Lerp(1f, 0.35f, wet)) : 0f;
            string squeal = loose ? "loop_skid_loose" : "loop_skid";
            if (_skid == null && skid > 0.02f) _skid = _audio.Hold(squeal, _car.transform, new Vector3(0f, 0.2f, 0f), 0f);
            if (_skid != null)
            {
                if (_skid.Volume < 0.03f) _audio.Change(_skid, squeal);
                _skid.Fade = 7f;
                _skid.Wanted = skid;
                _skid.Pitch = 0.88f + 0.22f * Mathf.Min(1f, speed / 25f);
                _skid.Muffle = muffle;
            }
            // The springs strike when the body is stopped faster than it can follow.
            float rise = _car.RiseSpeed;
            _rise = Mathf.Lerp(_rise, rise, 1f - Mathf.Exp(-dt / 0.09f));
            float jolt = Mathf.Abs(rise - _rise);
            if (grounded && jolt > 1.1f && Time.time >= _nextThump)
            {
                _nextThump = Time.time + 0.35f;
                _audio.PlayAt("suspension", _car.transform.position + Vector3.up * 0.3f, Mathf.Clamp01(0.3f + jolt * 0.25f), 0.06f);
            }
        }

        private void LeaveRoad()
        {
            _audio.Drop(ref _roll);
            _audio.Drop(ref _air);
            _audio.Drop(ref _skid);
        }

        private void StopEngine()
        {
            for (int i = 0; i < 4; i++) _audio.Drop(ref _engine[i], 0.2f);
            _audio.Drop(ref _idle, 0.2f);
        }

        internal void Close()
        {
            StopEngine();
            LeaveRoad();
            _audio.Drop(ref _siren);
        }
    }
}
