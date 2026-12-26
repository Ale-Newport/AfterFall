using UnityEngine;

namespace Afterfall.Presentation
{
    // The machine behind the sounds can stop or be exchanged while the game runs: headphones are plugged in, a screen with
    // speakers goes to sleep, the system restarts its audio. Unity then ends everything that sounds, and with an engine that
    // stands still no one-shot ever ends and none is free for the next.
    public sealed partial class AudioDirector
    {
        /// <summary>Seconds a one-shot may take longer than its length before its voice is taken back.</summary>
        private const float Grace = 1f;

        /// <summary>Seconds without a single new sample until the engine is started again, and how often that is tried.</summary>
        private const float StillFor = 2f;

        private const int Tries = 3;

        /// <summary>Seconds in which sounds could go on; it stands still while a pause holds them.</summary>
        private float _heardTime;

        private double _samplesAt;
        private float _still;
        private int _tried, _stillFrames;
        private bool _renew;

        /// <summary>How often the sounds were begun anew because the device had changed or stood still.</summary>
        public int Renewals { get; private set; }

        /// <summary>One-shots that had to be stopped because they did not end by themselves.</summary>
        public int Overdue { get; private set; }

        private void OnDevice(bool changed) => _renew = true;

        /// <summary>When a one-shot that starts now has ended for certain.</summary>
        private float EndOf(SoundVoice v) =>
            v.Source.loop || v.Source.clip == null ? float.PositiveInfinity : _heardTime + v.Source.clip.length / Mathf.Max(0.1f, v.Pitch) + Grace;

        /// <summary>Every frame in which nothing holds the sounds.</summary>
        private void WatchDevice(float dt)
        {
            _heardTime += dt;
            if (_renew)
            {
                _renew = false;
                Renew();
            }
            foreach (SoundVoice v in _voices)
            {
                if (_heardTime <= v.Ends || !v.Playing) continue;
                v.Source.Stop();
                Overdue++;
            }

            double samples = AudioSettings.dspTime;
            if (samples != _samplesAt)
            {
                _samplesAt = samples;
                _still = 0f;
                _stillFrames = 0;
                _tried = 0;
                return;
            }
            // One long frame is no engine that stands still.
            _still += dt;
            if (++_stillFrames < 30 || _still < StillFor || _tried >= Tries) return;
            _tried++;
            _still = 0f;
            _stillFrames = 0;
            Debug.LogWarning("[Afterfall] The audio engine stands still and is started again.");
            AudioSettings.Reset(AudioSettings.GetConfiguration());
        }

        /// <summary>The device is another one or new: loops go on, music and radio come in again where they should be by now.</summary>
        private void Renew()
        {
            Renewals++;
            foreach (SoundVoice v in _voices) v.Source.Stop();
            _music.Renew();
            _radio.Renew();
            foreach (SoundVoice v in _held)
                if (v.Body != null && v.State == SoundVoice.VoiceState.Held && v.Source.loop && !v.Source.isPlaying) v.Source.Play();
        }
    }
}
