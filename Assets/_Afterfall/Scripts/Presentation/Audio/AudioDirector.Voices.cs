using System.Collections.Generic;
using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The voices behind every sound: a pool for one-shots in which the less important gives way, loops that others hold, a
    /// volume for each bus, walls and air between the ear and the sound, the reverberation of the place, and the pause.
    /// </summary>
    public sealed partial class AudioDirector
    {
        /// <summary>One-shots that can sound at once.</summary>
        public const int PoolSize = 24;

        /// <summary>Most lines to the voices that are checked for walls in one frame.</summary>
        private const int LinesPerFrame = 4;

        private readonly SoundVoice[] _voices = new SoundVoice[PoolSize];
        private readonly VoicePick.Voice[] _pick = new VoicePick.Voice[PoolSize];
        private readonly List<SoundVoice> _held = new List<SoundVoice>();
        private readonly Stack<SoundVoice> _spare = new Stack<SoundVoice>();
        private readonly Dictionary<string, string[]> _takes = new Dictionary<string, string[]>();
        private readonly Dictionary<string, int> _lastTake = new Dictionary<string, int>();
        private readonly float[] _bus = new float[MixRules.Buses];
        private readonly MixRules _mix = new MixRules();
        private AudioReverbZone _room;
        private Acoustics _acoustics = RoomAcoustics.Open, _roomTarget = RoomAcoustics.Open;
        private AudioListener _ownEars;
        private Transform _earAt;
        private Vector3 _ear, _head;
        private int _lineAt, _shiftsSeen;
        private float _open = 1f;

        /// <summary>The mix, for the things that make others give way.</summary>
        internal MixRules Mix => _mix;

        /// <summary>The volume of a bus now, with everything that ducks it.</summary>
        public float BusGain(SoundBus bus) => _bus[(int)bus];

        /// <summary>The reverberation around the ear now.</summary>
        public Acoustics Room => _acoustics;

        public Vector3 Ear => _ear;

        /// <summary>One-shots that sound now.</summary>
        public int Sounding
        {
            get
            {
                int n = 0;
                foreach (SoundVoice v in _voices)
                    if (v.Playing) n++;
                return n;
            }
        }

        /// <summary>Everything that sounds now, for the overlay and the scripted tour.</summary>
        public IEnumerable<SoundVoice> Voices
        {
            get
            {
                foreach (SoundVoice v in _voices)
                    if (v.Playing) yield return v;
                foreach (SoundVoice v in _held)
                    if (v.Playing) yield return v;
            }
        }

        /// <summary>How many one-shots found no voice because everything else mattered more.</summary>
        public int Dropped { get; private set; }

        private void InitializeVoices()
        {
            AudioListener.pause = false;
            AudioSettings.OnAudioConfigurationChanged += OnDevice;
            SoundBank.Prepare();
            // Children of the world, so a tail stays where it was made when the floating origin moves.
            for (int i = 0; i < PoolSize; i++) _voices[i] = new SoundVoice(_gc.WorldRoot, "Sfx");
            _earAt = _gc.CameraRig.ViewTransform;
            _ear = _head = _earAt.position;
            var zone = new GameObject("Room sound");
            zone.transform.SetParent(transform, false);
            _room = zone.AddComponent<AudioReverbZone>();
            _room.minDistance = 400f;
            _room.maxDistance = 420f;
            _room.reverbPreset = AudioReverbPreset.User;
            ApplyRoom();
            for (int i = 0; i < _bus.Length; i++) _bus[i] = _gc.Settings.BusVolume((SoundBus)i);
        }

        private void CloseVoices()
        {
            AudioListener.pause = false;
            AudioSettings.OnAudioConfigurationChanged -= OnDevice;
            foreach (SoundVoice v in _voices)
                if (v?.Body != null) Destroy(v.Body.gameObject);
            foreach (SoundVoice v in _held)
                if (v.Body != null) Destroy(v.Body.gameObject);
            _held.Clear();
        }

        // ------------------------------------------------------------------ one-shots

        /// <summary>A name with several versions gives one of them, never the same twice in a row.</summary>
        private string Take(string clip)
        {
            if (!_takes.TryGetValue(clip, out string[] names))
            {
                SoundRecipe r = SoundCatalogue.Find(clip);
                names = r != null && r.Takes > 1 && r.Name == clip ? new List<string>(SoundCatalogue.Names(r)).ToArray() : new[] { clip };
                _takes[clip] = names;
            }
            if (names.Length == 1) return names[0];
            _lastTake.TryGetValue(clip, out int last);
            int k = (last + Random.Range(1, names.Length)) % names.Length;
            _lastTake[clip] = k;
            return names[k];
        }

        /// <summary>
        /// Starts a one-shot. Returns its voice, or null if it is out of reach, everything that sounds matters more, or its
        /// samples are not there yet.
        /// </summary>
        internal SoundVoice Begin(string clip, Vector3 position, float volume, float pitch, bool flat = false, float reach = 0f)
        {
            clip = Take(clip);
            SoundRecipe r = SoundBank.Recipe(clip);
            if (r == null)
            {
                SoundBank.Get(clip); // says so in the log
                return null;
            }
            if (reach <= 0f) reach = r.Reach;
            float metres = Metres(position), near = flat ? 1f : MixRules.Distance(metres, MixRules.Near(reach), reach);
            if (near <= 0f || volume <= 0.001f) return null;
            if (!SoundBank.IsReady(clip)) return null;
            for (int i = 0; i < PoolSize; i++)
            {
                SoundVoice v = _voices[i];
                _pick[i] = new VoicePick.Voice { Playing = v.Playing, Priority = v.Recipe?.Priority ?? 0, Since = v.Since, Audible = v.Audible };
            }
            int at = VoicePick.Choose(_pick, r.Priority);
            if (at < 0)
            {
                Dropped++;
                return null;
            }
            SoundVoice voice = _voices[at];
            voice.Source.Stop();
            Set(voice, r, clip, flat, reach);
            voice.State = SoundVoice.VoiceState.Shot;
            voice.Body.position = position;
            voice.Volume = voice.Wanted = volume;
            voice.Pitch = pitch;
            voice.Near = near;
            voice.BlockedNow = voice.Blocked = flat ? 0f : Wall(position);
            Hear(voice, 0f);
            voice.Ends = EndOf(voice);
            voice.Source.Play();
            return voice;
        }

        private static void Set(SoundVoice v, SoundRecipe r, string clip, bool flat, float reach)
        {
            v.Recipe = r;
            v.Clip = clip;
            v.Bus = r.Bus;
            v.Flat = flat;
            v.Reach = reach;
            v.Muffle = Occlusion.OpenHz;
            v.Follows = null;
            v.Offset = Vector3.zero;
            v.Since = Time.unscaledTime;
            v.Source.clip = SoundBank.Get(clip);
            v.Source.loop = r.Loop;
            v.Source.spatialBlend = flat ? 0f : 1f;
            v.Source.bypassReverbZones = flat;
            v.Source.ignoreListenerPause = r.Bus == SoundBus.Interface;
            v.Source.dopplerLevel = 0f;
            v.Source.panStereo = 0f;
            v.Source.timeSamples = 0;
            // Unity's order runs the other way round: 0 is kept the longest.
            v.Source.priority = 250 - Mathf.Clamp(r.Priority, 0, 100) * 2;
        }

        // ------------------------------------------------------------------ loops

        /// <summary>
        /// A loop for somebody to keep: it follows <paramref name="on"/> and moves to <see cref="SoundVoice.Wanted"/> by
        /// itself. Give it back with <see cref="Drop"/>.
        /// </summary>
        internal SoundVoice Hold(string clip, Transform on, Vector3 offset, float volume, bool flat = false, float reach = 0f)
        {
            SoundRecipe r = SoundCatalogue.Find(clip);
            if (r == null)
            {
                SoundBank.Get(clip);
                return null;
            }
            SoundVoice v = null;
            while (v == null && _spare.Count > 0)
            {
                v = _spare.Pop();
                if (v.Body == null) v = null;
            }
            v ??= new SoundVoice(_gc.WorldRoot, "Loop");
            Set(v, r, clip, flat, reach > 0f ? reach : r.Reach);
            v.State = SoundVoice.VoiceState.Held;
            v.Follows = on;
            v.Offset = offset;
            v.Volume = 0f;
            v.Wanted = volume;
            v.Fade = 4f;
            v.Pitch = 1f;
            v.Doppler = 0f;
            if (on != null) v.Body.position = on.TransformPoint(offset);
            v.BlockedNow = v.Blocked = flat || on == null ? 0f : Wall(v.Body.position);
            _held.Add(v);
            Hear(v, 0f);
            v.Source.Play();
            return v;
        }

        /// <summary>Another loop in the same voice, without a gap in the bookkeeping.</summary>
        internal void Change(SoundVoice v, string clip)
        {
            if (v == null || v.Clip == clip) return;
            Transform on = v.Follows;
            Vector3 offset = v.Offset;
            Set(v, SoundCatalogue.Find(clip), clip, v.Flat, v.Reach);
            v.Follows = on;
            v.Offset = offset;
            v.Source.Play();
        }

        /// <summary>Lets go of a loop: it fades out and ends.</summary>
        internal void Drop(ref SoundVoice v, float seconds = 0.25f)
        {
            if (v == null) return;
            v.State = SoundVoice.VoiceState.Leaving;
            v.Wanted = 0f;
            v.Fade = 1f / Mathf.Max(0.02f, seconds);
            v = null;
        }

        // ------------------------------------------------------------------ what is heard

        /// <summary>
        /// The camera stands behind the survivor. What happens at the survivor's own hands and feet is as loud as it is there, so
        /// the nearer of the two counts; the direction is always the camera's.
        /// </summary>
        private float Metres(Vector3 at) => Mathf.Min(Vector3.Distance(at, _ear), Vector3.Distance(at, _head));

        /// <summary>How much of a wall lies between the ear and a place: 1 = one, a half = only the straight line is blocked.</summary>
        private float Wall(Vector3 at)
        {
            float d = Vector3.Distance(at, _ear);
            // What stands within the last half metre is the thing itself (a door, a machine).
            if (d < 1.2f || !Physics.Linecast(_ear, at, out RaycastHit hit, Layers.SolidMask, QueryTriggerInteraction.Ignore) || hit.distance > d - 0.7f) return 0f;
            Vector3 over = at + Vector3.up * 2.2f;
            float o = Vector3.Distance(over, _ear);
            return Physics.Linecast(_ear, over, out hit, Layers.SolidMask, QueryTriggerInteraction.Ignore) && hit.distance < o - 0.7f ? 1f : 0.5f;
        }

        private void Hear(SoundVoice v, float dt)
        {
            float gain = _bus[(int)v.Bus] * v.Volume;
            float cut = v.Muffle;
            if (!v.Flat)
            {
                float metres = Metres(v.Body.position);
                v.Near = MixRules.Distance(metres, MixRules.Near(v.Reach), v.Reach);
                if (dt > 0f) v.Blocked = Occlusion.Follow(v.Blocked, v.BlockedNow, dt);
                gain *= v.Near * Occlusion.Gain(v.Blocked);
                cut = Mathf.Min(cut, Mathf.Min(Occlusion.Air(metres), Occlusion.Cutoff(v.Blocked)));
            }
            v.Audible = gain;
            v.Source.volume = Mathf.Clamp01(gain);
            v.Source.pitch = v.Pitch;
            bool filter = cut < 18000f;
            if (v.Filter.enabled != filter) v.Filter.enabled = filter;
            if (filter) v.Filter.cutoffFrequency = cut;
        }

        /// <summary>Runs every frame, also while the game stands still.</summary>
        private void UpdateVoices()
        {
            float dt = Time.unscaledDeltaTime;
            // Also through a pause: a loop somebody holds is in use however long nothing is heard of it.
            foreach (SoundVoice v in _held) SoundBank.Touch(v.Clip);
            SoundBank.Pump();
            PlaceEars();
            bool paused = _gc.StandsStill;
            // A pause fades out quickly and then holds every sound where it was; the interface goes on.
            _open = Mathf.MoveTowards(_open, paused ? 0f : 1f, dt / 0.18f);
            bool hold = paused && _open <= 0f;
            if (AudioListener.pause != hold) AudioListener.pause = hold;
            _mix.Tick(paused ? 0f : dt, RadioSpeaks);
            for (int i = 0; i < _bus.Length; i++)
            {
                var bus = (SoundBus)i;
                _bus[i] = _gc.Settings.BusVolume(bus) * _mix.Ducking(bus) * (bus == SoundBus.Interface ? 1f : _open * _gc.WorldSound);
            }
            if (!hold) WatchDevice(dt);
            RenewSounds();
            if (hold) return;

            bool shifted = _shiftsSeen != _gc.OriginShifts;
            _shiftsSeen = _gc.OriginShifts;
            foreach (SoundVoice v in _voices)
                if (v.Playing) Hear(v, dt);
            for (int i = _held.Count - 1; i >= 0; i--)
            {
                SoundVoice v = _held[i];
                if (v.Body == null)
                {
                    _held.RemoveAt(i);
                    continue;
                }
                // What it hung on is gone: so is the sound.
                if (!v.Flat && v.State == SoundVoice.VoiceState.Held && !ReferenceEquals(v.Follows, null) && v.Follows == null) v.Wanted = 0f;
                else if (v.Follows != null) v.Body.position = v.Follows.TransformPoint(v.Offset);
                v.Volume = Mathf.MoveTowards(v.Volume, v.Wanted, v.Fade * dt);
                if (v.State == SoundVoice.VoiceState.Leaving && v.Volume <= 0.001f)
                {
                    v.Source.Stop();
                    v.Source.clip = null;
                    v.State = SoundVoice.VoiceState.Spare;
                    _held.RemoveAt(i);
                    _spare.Push(v);
                    continue;
                }
                Hear(v, dt);
                // The jump of the whole world is no movement that could be heard.
                v.Source.dopplerLevel = shifted ? 0f : v.Doppler;
            }
            LookForWalls();
            FollowRoom(dt);
        }

        private void LookForWalls()
        {
            int all = PoolSize + _held.Count, lines = 0;
            for (int k = 0; k < all && lines < LinesPerFrame; k++)
            {
                _lineAt = (_lineAt + 1) % all;
                SoundVoice v = _lineAt < PoolSize ? _voices[_lineAt] : _held[_lineAt - PoolSize];
                if (v.Flat || !v.Playing || v.Near <= 0f) continue;
                v.BlockedNow = Wall(v.Body.position);
                lines += 2;
            }
        }

        /// <summary>
        /// The ears are at the camera. In the strategic view they stay with the survivor: looking at a place from above must not
        /// let anybody hear it.
        /// </summary>
        private void PlaceEars()
        {
            bool above = _gc.CameraRig.TacticalActive;
            if (above != (_ownEars != null))
            {
                AudioListener camera = _gc.CameraRig.Camera.GetComponent<AudioListener>();
                if (above)
                {
                    camera.enabled = false;
                    var go = new GameObject("Survivor's ears");
                    go.transform.SetParent(transform, false);
                    _ownEars = go.AddComponent<AudioListener>();
                    _earAt = go.transform;
                }
                else
                {
                    DestroyImmediate(_ownEars.gameObject);
                    _ownEars = null;
                    camera.enabled = true;
                    _earAt = _gc.CameraRig.ViewTransform;
                }
            }
            if (above)
            {
                _earAt.position = _gc.Player.transform.position + Vector3.up * 1.6f;
                _earAt.rotation = Quaternion.Euler(0f, _gc.CameraRig.ViewTransform.eulerAngles.y, 0f);
            }
            _ear = _earAt.position;
            _head = _gc.Player.transform.position + Vector3.up * 1.6f;
            _room.transform.position = _ear;
        }

        // ------------------------------------------------------------------ the place around the ear

        /// <summary>The room, street or wood the ear is in; the reverberation goes over to it within half a second.</summary>
        internal void SetRoom(Acoustics room) => _roomTarget = room;

        private void FollowRoom(float dt)
        {
            float k = 1f - Mathf.Exp(-dt / 0.2f);
            if (Mathf.Abs(_acoustics.Level - _roomTarget.Level) < 0.05f && Mathf.Abs(_acoustics.Decay - _roomTarget.Decay) < 0.01f) return;
            _acoustics = Acoustics.Between(_acoustics, _roomTarget, k);
            ApplyRoom();
        }

        private void ApplyRoom()
        {
            // The zone counts in hundredths of a decibel.
            _room.room = Mathf.RoundToInt(Mathf.Clamp(_acoustics.Level * 100f, -10000f, 0f));
            _room.roomHF = Mathf.RoundToInt(Mathf.Lerp(-3000f, -200f, _acoustics.Bright));
            _room.roomLF = 0;
            _room.decayTime = Mathf.Clamp(_acoustics.Decay, 0.1f, 20f);
            _room.decayHFRatio = Mathf.Clamp(_acoustics.Bright, 0.1f, 2f);
            _room.reflections = -200;
            _room.reflectionsDelay = Mathf.Clamp(_acoustics.First, 0f, 0.3f);
            _room.reverb = 200;
            _room.reverbDelay = Mathf.Clamp(_acoustics.First * 1.4f, 0f, 0.1f);
            _room.diffusion = 100f;
            _room.density = 100f;
        }
    }
}
