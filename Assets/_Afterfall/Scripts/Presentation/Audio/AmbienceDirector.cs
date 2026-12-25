using System.Collections.Generic;
using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The sound of a place when nothing happens: up to three beds that come and go slowly, and now and then something single
    /// from far away.
    /// </summary>
    internal sealed class AmbienceDirector
    {
        private readonly AudioDirector _audio;
        private readonly SoundPlace _place;
        private readonly BedLevel[] _want = new BedLevel[AmbienceRules.Beds];
        private readonly List<SoundVoice> _beds = new List<SoundVoice>();
        private float _distantIn;

        public AmbienceDirector(AudioDirector audio, SoundPlace place)
        {
            _audio = audio;
            _place = place;
            _distantIn = Random.Range(12f, 40f);
        }

        /// <summary>The beds that are wanted now, the loudest first.</summary>
        public IReadOnlyList<SoundVoice> Beds => _beds;

        /// <summary>The last single sound from far away.</summary>
        public string LastDistant { get; private set; } = "";

        /// <summary>After every look at the surroundings.</summary>
        public void Refresh(in AmbienceScene scene)
        {
            int count = AmbienceRules.Choose(scene, _want);
            for (int i = _beds.Count - 1; i >= 0; i--)
            {
                bool still = false;
                for (int k = 0; k < count; k++) still |= _want[k].Clip == _beds[i].Clip;
                if (still) continue;
                SoundVoice gone = _beds[i];
                _beds.RemoveAt(i);
                _audio.Drop(ref gone, AmbienceRules.FadeSeconds);
            }
            for (int k = 0; k < count; k++)
            {
                SoundVoice bed = null;
                foreach (SoundVoice b in _beds)
                    if (b.Clip == _want[k].Clip) bed = b;
                if (bed == null)
                {
                    // It is computed when it is first wanted and comes in when it is there.
                    if (!SoundBank.IsReady(_want[k].Clip)) continue;
                    bed = _audio.Hold(_want[k].Clip, null, Vector3.zero, 0f, true);
                    if (bed == null) continue;
                    // Nobody should hear the same beginning each time.
                    bed.Source.time = Random.Range(0f, Mathf.Max(0f, bed.Source.clip.length - 0.1f));
                    _beds.Add(bed);
                }
                bed.Wanted = _want[k].Volume;
                bed.Fade = 1f / AmbienceRules.FadeSeconds;
                // Through walls and closed windows the highs stay outside; the room itself does not.
                float inside = Mathf.Max(scene.Indoors, scene.Cabin * 0.8f);
                bool within = bed.Clip == "bed_room" || bed.Clip == "loop_rain_roof" || bed.Clip == "loop_rain_car";
                bed.Muffle = within ? Occlusion.OpenHz : Mathf.Lerp(Occlusion.OpenHz, 1200f, inside);
            }
        }

        public void Update(float dt, in AmbienceScene scene)
        {
            _distantIn -= dt;
            if (_distantIn > 0f) return;
            (float min, float max) = AmbienceRules.DistantPause(scene);
            _distantIn = Random.Range(min, max);
            string clip = AmbienceRules.Distant(scene, Random.value);
            if (clip == null) return;
            LastDistant = clip;
            float bearing = Random.Range(0f, 360f), metres = Random.Range(55f, 130f);
            Vector3 from = _audio.Ear + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * metres + Vector3.up * (clip == "far_crow" || clip == "far_gull" || clip == "far_owl" ? 14f : 4f);
            _audio.Begin(clip, from, Random.Range(0.6f, 1f), Random.Range(0.94f, 1.06f));
        }

        public void Close()
        {
            for (int i = 0; i < _beds.Count; i++)
            {
                SoundVoice b = _beds[i];
                _audio.Drop(ref b);
            }
            _beds.Clear();
        }
    }
}
