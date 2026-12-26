using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The music that follows the danger the survivor knows of: four layers of one piece that run side by side and only change
    /// their volume. In long quiet stretches a calm piece plays now and then, and mostly there is none.
    /// </summary>
    internal sealed class MusicDirector
    {
        private readonly AudioDirector _audio;
        private readonly GameController _gc;
        private readonly SoundVoice[] _stems = new SoundVoice[SoundCatalogue.TensionStems.Length];
        private readonly TensionRules _rules = new TensionRules();
        private SoundVoice _calm;
        private float _calmIn = 40f, _calmEnds, _quietFor;

        public MusicDirector(AudioDirector audio, GameController gc)
        {
            _audio = audio;
            _gc = gc;
        }

        public float Tension => _rules.Tension;
        public bool Calm => _calm != null;

        /// <summary>The volume of a layer now (overlay, scripted tour).</summary>
        public float Layer(int i) => _stems[i]?.Volume ?? 0f;

        public void Update(float dt, in Danger danger, bool radio)
        {
            _rules.Tick(danger, dt);
            // Switched off, nothing is computed and nothing is held.
            bool on = _gc.Settings.MusicVolume > 0.001f && !_gc.IsDead;
            Layers(on, dt);
            CalmPiece(dt, on && !radio && _rules.Tension <= 0f);
        }

        private void Layers(bool on, float dt)
        {
            bool wanted = on && _rules.Tension > 0.02f;
            if (!wanted)
            {
                _quietFor += dt;
                if (_stems[0] == null) return;
                foreach (SoundVoice s in _stems) s.Wanted = 0f;
                if (_quietFor < 6f && on) return;
                for (int i = 0; i < _stems.Length; i++) _audio.Drop(ref _stems[i], 1f);
                return;
            }
            _quietFor = 0f;
            if (_stems[0] == null)
            {
                bool ready = true;
                foreach (string clip in SoundCatalogue.TensionStems) ready &= SoundBank.IsReady(clip);
                if (!ready) return;
                // All of them begin at the same sample, a moment from now, and never lose each other.
                double at = AudioSettings.dspTime + 0.08;
                for (int i = 0; i < _stems.Length; i++)
                {
                    _stems[i] = _audio.Hold(SoundCatalogue.TensionStems[i], null, Vector3.zero, 0f, true);
                    _stems[i].Source.Stop();
                    _stems[i].Source.PlayScheduled(at);
                }
            }
            for (int i = 0; i < _stems.Length; i++)
            {
                _stems[i].Fade = 0.8f;
                _stems[i].Wanted = TensionRules.Layer(i, _rules.Tension);
            }
        }

        private void CalmPiece(float dt, bool may)
        {
            if (_calm != null)
            {
                if (may && Time.time < _calmEnds) return;
                _audio.Drop(ref _calm, may ? 2f : 4f);
                _calmIn = Random.Range(TensionRules.CalmPauseMin, TensionRules.CalmPauseMax);
                return;
            }
            _calmIn -= dt;
            if (!may || _calmIn > 0f || _rules.CalmFor < TensionRules.CalmAfter) return;
            string clip = _gc.Session.World.Clock.Daylight01 > 0.3f ? "calm_day" : "calm_night";
            if (!SoundBank.IsReady(clip)) return;
            _calm = _audio.Hold(clip, null, Vector3.zero, 1f, true);
            _calm.Fade = 0.25f;
            _calmEnds = Time.time + _calm.Source.clip.length - 0.1f;
        }

        /// <summary>The audio device is a new one: the layers begin again together, as they must.</summary>
        internal void Renew()
        {
            for (int i = 0; i < _stems.Length; i++) _audio.Drop(ref _stems[i], 0.05f);
            _audio.Drop(ref _calm, 0.05f);
        }

        /// <summary>For the scripted tour: the quiet has lasted long enough.</summary>
        internal void SkipQuiet()
        {
            _calmIn = 0f;
            _rules.Rest(TensionRules.CalmAfter);
        }

        public void Close()
        {
            for (int i = 0; i < _stems.Length; i++) _audio.Drop(ref _stems[i]);
            _audio.Drop(ref _calm);
        }
    }
}
