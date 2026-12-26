using UnityEngine;

namespace Afterfall.Presentation
{
    // The machine behind the sounds can be exchanged or stand still while the game runs: headphones are plugged in, a screen
    // with speakers goes to sleep, the session is locked. With another device Unity ends everything that sounds and
    // empties every clip made in the game. With an engine that stands still no one-shot ever ends by itself, and none would be
    // free for the next.
    public sealed partial class AudioDirector
    {
        /// <summary>Seconds a one-shot may take longer than its length before its voice is taken back.</summary>
        private const float Grace = 1f;

        /// <summary>Seconds without a single new sample until the engine counts as standing still.</summary>
        private const float StillFor = 2f;

        /// <summary>Seconds in which sounds could go on; it stands still while a pause holds them.</summary>
        private float _heardTime;

        private double _samplesAt;
        private float _still;
        private int _stillFrames;
        private bool _renew;

        /// <summary>How often the sounds were begun anew because the device had changed or stood still.</summary>
        public int Renewals { get; private set; }

        /// <summary>One-shots that had to be stopped because they did not end by themselves.</summary>
        public int Overdue { get; private set; }

        /// <summary>The machine takes no sound at the moment (a locked session, a device that has gone).</summary>
        public bool StandsStill { get; private set; }

        private void OnDevice(bool changed) => _renew = true;

        /// <summary>When a one-shot that starts now has ended for certain.</summary>
        private float EndOf(SoundVoice v) =>
            v.Source.loop || v.Source.clip == null ? float.PositiveInfinity : _heardTime + v.Source.clip.length / Mathf.Max(0.1f, v.Pitch) + Grace;

        /// <summary>Every frame in which nothing holds the sounds.</summary>
        private void WatchDevice(float dt)
        {
            _heardTime += dt;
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
                _renew |= StandsStill;
                StandsStill = false;
            }
            else
            {
                // One long frame is no engine that stands still.
                _still += dt;
                StandsStill |= ++_stillFrames >= 30 && _still >= StillFor;
            }
        }

        /// <summary>The device is another one or runs again: loops go on, music and radio come in where they should be by now.</summary>
        private void RenewSounds()
        {
            // What is begun on an engine that stands still is not heard later either: wait until it runs.
            if (!_renew || StandsStill) return;
            _renew = false;
            Renewals++;
            foreach (SoundVoice v in _voices) v.Source.Stop();
            bool emptied = SoundBank.Renew();
            _music.Renew();
            _radio.Renew();
            foreach (SoundVoice v in _held)
            {
                if (v.Body == null || v.State != SoundVoice.VoiceState.Held || !v.Source.loop || v.Source.isPlaying && !emptied) continue;
                // It is silent until its samples are there again.
                if (emptied) v.Source.clip = SoundBank.Get(v.Clip);
                v.Source.Play();
            }
        }
    }
}
