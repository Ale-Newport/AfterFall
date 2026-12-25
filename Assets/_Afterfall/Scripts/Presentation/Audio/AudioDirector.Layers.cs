using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What sounds by itself: steps and breath, the infected, the place, the radio and the music.</summary>
    public sealed partial class AudioDirector
    {
        private SoundPlace _place;
        private FootstepAudio _steps;
        private InfectedVoices _infected;
        private AmbienceDirector _ambience;
        private MusicDirector _music;
        private RadioPlayer _radio;
        private float _disturbedAt = -1000f;

        internal SoundPlace Place => _place;
        internal FootstepAudio StepSounds => _steps;
        internal InfectedVoices Infected => _infected;
        internal AmbienceDirector Ambience => _ambience;
        internal MusicDirector MusicLayers => _music;
        internal RadioPlayer Radio => _radio;

        /// <summary>The view is from the seat of a vehicle, so its body is around the ear.</summary>
        internal bool InCabin { get; private set; }

        private bool RadioSpeaks => _radio != null && _radio.Speaks;

        /// <summary>Something loud happened: birds and crickets hold their breath.</summary>
        internal void Disturb() => _disturbedAt = Time.time;

        /// <summary>A bulletin came over the air. False = no radio that could read it is on.</summary>
        public bool News(Afterfall.Domain.Outbreak.Bulletin b) => _radio.Interrupt(b);

        private void InitializeLayers()
        {
            _place = new SoundPlace(_gc);
            _steps = new FootstepAudio(this, _gc, _place);
            _infected = new InfectedVoices(this, _gc, _place);
            _ambience = new AmbienceDirector(this, _place);
            _music = new MusicDirector(this, _gc);
            _radio = new RadioPlayer(this, _gc);
        }

        private void CloseLayers()
        {
            _ambience?.Close();
            _music?.Close();
            _radio?.Close();
        }

        private void UpdateLayers(float dt)
        {
            // The ear is inside a car only when the view is.
            bool sitting = _gc.Player.Vehicle != null, cabin = sitting && Vector3.Distance(_ear, _gc.Player.Vehicle.Seat.position + Vector3.up * 0.7f) < 1.2f;
            InCabin = cabin;
            if (_place.Update(dt))
            {
                if (_infected.Close >= AmbienceRules.InfectedCount) Disturb();
                _place.Scene.Undisturbed = Time.time - _disturbedAt;
                _place.Scene.Cabin = cabin ? 1f : sitting ? 0.55f : 0f;
                _ambience.Refresh(_place.Scene);
                SetRoom(_place.Acoustics(cabin));
            }
            _steps.Update(dt);
            _infected.Update(dt);
            _ambience.Update(dt, _place.Scene);
            _radio.Update(dt);
            _music.Update(dt, _infected.Danger, _radio.Playing != RadioPlayer.Set.None);
        }
    }
}
