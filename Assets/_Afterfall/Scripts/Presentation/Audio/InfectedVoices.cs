using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Audio;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The infected as they are heard: the nearest few call from where they stand, in the voice of what they are doing, drag
    /// their feet and beat at doors; many of them are a murmur. Nothing is ever heard that is not there.
    /// </summary>
    internal sealed class InfectedVoices
    {
        private sealed class Slot
        {
            public EntityId Id;
            public ZombieView View;
            public ZombieState State;
            public InfectedMood Mood;
            public bool Runner, Left, Another;
            public int Own;
            public float NextAt, Metres, Walked;
            public Vector3 At;
        }

        private const float LookEvery = 0.25f, StepReach = 15f;
        private const int Walkers = 4;

        private readonly AudioDirector _audio;
        private readonly GameController _gc;
        private readonly SoundPlace _place;
        private readonly Dictionary<EntityId, ZombieView> _bodies;
        private readonly List<Slot> _near = new List<Slot>(InfectedVoiceRules.Nearest);
        private readonly List<Slot> _spare = new List<Slot>();
        private readonly EntityId[] _ids = new EntityId[InfectedVoiceRules.Nearest];
        private readonly float[] _distances = new float[InfectedVoiceRules.Nearest];
        private readonly float[] _captionAt = new float[5];
        private float _look, _windowEnds;
        private int _started;
        private SoundVoice _murmur;
        private Vector3 _crowd; // in the world, or a move of the floating origin would carry it out of earshot

        public InfectedVoices(AudioDirector audio, GameController gc, SoundPlace place)
        {
            _audio = audio;
            _gc = gc;
            _place = place;
            _bodies = (Dictionary<EntityId, ZombieView>)gc.Sync.Zombies;
        }

        /// <summary>What has noticed the survivor, for the music.</summary>
        public Danger Danger { get; private set; }

        /// <summary>How many stand within <see cref="AmbienceRules.InfectedReach"/>: the birds keep quiet.</summary>
        public int Close { get; private set; }

        /// <summary>Calls so far (overlay, scripted tour).</summary>
        public int Calls { get; private set; }

        public void Update(float dt)
        {
            _look -= dt;
            if (_look <= 0f)
            {
                _look = LookEvery;
                Look();
            }
            float now = Time.time;
            if (now > _windowEnds)
            {
                _windowEnds = now + InfectedVoiceRules.Window;
                _started = 0;
            }
            int walkers = 0;
            foreach (Slot s in _near)
            {
                if (s.View == null || s.State.IsDead) continue;
                Vector3 at = s.View.transform.position;
                if (s.Metres < StepReach && walkers < Walkers)
                {
                    walkers++;
                    Walk(s, at);
                }
                s.At = at;
                if (now < s.NextAt || s.Mood == InfectedMood.Silent) continue;
                if (_started >= InfectedVoiceRules.PerWindow)
                {
                    s.NextAt = now + Random.Range(0.1f, 0.5f);
                    continue;
                }
                Call(s, now);
            }
        }

        private void Call(Slot s, float now)
        {
            string clip = InfectedVoiceRules.Clip(s.Mood, s.Runner, s.Own, Random.value);
            Vector3 from = s.At + Vector3.up * InfectedVoiceRules.MouthHeight(LiesLow(s));
            SoundVoice v = _audio.Begin(clip, from, InfectedVoiceRules.Volume(s.Mood), InfectedVoiceRules.Pitch(s.Own) * Random.Range(0.97f, 1.03f));
            (float min, float max) = InfectedVoiceRules.Pause(s.Mood);
            s.NextAt = now + Random.Range(min, max);
            if (v == null) return;
            _started++;
            Calls++;
            if (v.Near < 0.05f) return;
            int kind = s.Another ? 0 : (int)s.Mood;
            if (now < _captionAt[kind]) return;
            // One that found no room on the line is told with the next call.
            if (_audio.SetCaption($"[{Capital(InfectedVoiceRules.Caption(s.Mood, s.Runner, s.Another))} — {_audio.Direction(from)}, {InfectedVoiceRules.Distance(s.Metres)}]",
                InfectedVoiceRules.Rank(s.Mood, s.Another), Subjects[kind])) _captionAt[kind] = now + (s.Mood == InfectedMood.Idle ? 6f : 2.5f);
        }

        // What goes on, by mood, with those after somebody else in the place of the silent. The blows at a door and the voices of
        // those who strike them are one thing (AudioDirector.InfectedStrikes).
        private static readonly string[] Subjects = { "others", "idle", "search", "chase", "breach" };

        /// <summary>On the ground, or one that crawls: it is heard from down there.</summary>
        private bool LiesLow(Slot s) => _gc.Session.Zombies.LiesLow(s.State);

        private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>One close by has screamed: some of the others answer.</summary>
        public void Answer(Vector3 to)
        {
            foreach (Slot s in _near)
                if (Random.value < InfectedVoiceRules.Answer(Vector3.Distance(s.At, to)) && s.Mood != InfectedMood.Silent) s.NextAt = Mathf.Min(s.NextAt, Time.time + Random.Range(0.6f, 1.8f));
        }

        private void Walk(Slot s, Vector3 at)
        {
            float d = new Vector2(at.x - s.At.x, at.z - s.At.z).magnitude;
            if (d > 1.5f || s.State.IsDown) return;
            s.Walked += d;
            bool sprints = s.Runner && s.Mood == InfectedMood.Chasing;
            if (s.Walked < (sprints ? 1.15f : 0.68f)) return;
            s.Walked = 0f;
            s.Left = !s.Left;
            // One foot steps, the other is dragged after it; one that crawls has nothing to step with.
            if (InfectedVoiceRules.Drags(LiesLow(s), s.Left, sprints)) _audio.PlayAt("drag", at, 0.5f, 0.1f);
            else _audio.PlayAt(FootstepRules.Clip(_place.GroundOf(at, null), Random.Range(0, FootstepRules.Takes)), at, 0.5f, 0.08f);
        }

        // ------------------------------------------------------------------ who is near

        private void Look()
        {
            Vector3 me = _gc.Player.transform.position;
            Dictionary<EntityId, ZombieState> states = _gc.Session.World.Zombies;
            int found = 0, crowd = 0, close = 0;
            Vector3 middle = Vector3.zero;
            var danger = new Danger { Nearest = 999f, Health = _gc.Session.Player.Vitals.Health / Mathf.Max(1f, _gc.Session.Player.Vitals.MaxHealth) };
            foreach (KeyValuePair<EntityId, ZombieView> kv in _bodies)
            {
                if (kv.Value == null || !states.TryGetValue(kv.Key, out ZombieState z) || z.IsDead) continue;
                Vector3 at = kv.Value.transform.position;
                float d = Vector3.Distance(at, me);
                if (d > InfectedVoiceRules.CrowdReach) continue;
                crowd++;
                middle += at;
                if (d < AmbienceRules.InfectedReach) close++;
                Weigh(z, d, ref danger);
                if (d > InfectedVoiceRules.Reach) continue;
                // Keeps the nearest, sorted.
                int i = found < _ids.Length ? found : _ids.Length - 1;
                if (found == _ids.Length && d >= _distances[i]) continue;
                for (; i > 0 && _distances[i - 1] > d; i--)
                {
                    _ids[i] = _ids[i - 1];
                    _distances[i] = _distances[i - 1];
                }
                _ids[i] = kv.Key;
                _distances[i] = d;
                if (found < _ids.Length) found++;
            }
            // The warning goes out in the moment a raid is set on its way.
            danger.Warned = _gc.Session.World.Threat.PendingRaidAt >= 0.0;
            Danger = danger;
            Close = close;
            Keep(found, states);
            Murmur(crowd, crowd > 0 ? middle / crowd : me);
        }

        // Only what has noticed the survivor counts: the music must not tell of one that stands behind a door.
        private static void Weigh(ZombieState z, float d, ref Danger danger)
        {
            if (InfectedVoiceRules.BreaksIn(z) && d < 25f) danger.Breach = true;
            if (StealthRules.HuntsAnother(z)) return;
            if ((z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack) && d < 45f)
            {
                danger.Chasing++;
                danger.Nearest = Mathf.Min(danger.Nearest, d);
            }
            else if ((z.Mode == ZombieMode.Investigate || z.Mode == ZombieMode.Search) && d < 35f) danger.Searching++;
        }

        private void Keep(int found, Dictionary<EntityId, ZombieState> states)
        {
            for (int i = _near.Count - 1; i >= 0; i--)
            {
                bool still = false;
                for (int k = 0; k < found && !still; k++) still = _ids[k] == _near[i].Id;
                if (still) continue;
                _near[i].View = null;
                _spare.Add(_near[i]);
                _near.RemoveAt(i);
            }
            for (int k = 0; k < found; k++)
            {
                Slot s = null;
                foreach (Slot have in _near)
                    if (have.Id == _ids[k]) s = have;
                ZombieState z = states[_ids[k]];
                if (s == null)
                {
                    s = _spare.Count > 0 ? _spare[_spare.Count - 1] : new Slot();
                    if (_spare.Count > 0) _spare.RemoveAt(_spare.Count - 1);
                    s.Id = _ids[k];
                    s.Own = _ids[k].GetHashCode() & 0x7fffffff;
                    s.Runner = z.Archetype == "runner";
                    s.At = _bodies[_ids[k]].transform.position;
                    s.Walked = 0f;
                    s.Mood = InfectedMood.Silent;
                    // Those who come into hearing do not all call at once.
                    s.NextAt = Time.time + Random.Range(0.5f, 7f);
                    _near.Add(s);
                }
                s.View = _bodies[_ids[k]];
                s.State = z;
                s.Metres = _distances[k];
                InfectedMood mood = InfectedVoiceRules.Mood(z);
                s.Another = mood == InfectedMood.Chasing && StealthRules.HuntsAnother(z);
                if (mood > s.Mood && mood >= InfectedMood.Searching && s.Mood != InfectedMood.Silent) s.NextAt = Mathf.Min(s.NextAt, Time.time + Random.Range(0.05f, 0.35f));
                s.Mood = mood;
            }
        }

        private void Murmur(int count, Vector3 middle)
        {
            float volume = InfectedVoiceRules.Murmur(count);
            if (volume <= 0f)
            {
                _audio.Drop(ref _murmur, 3f);
                return;
            }
            _murmur ??= _audio.Hold("loop_horde", null, Vector3.zero, volume);
            if (_murmur == null) return;
            middle = middle.ToWorld();
            _crowd = _murmur.Volume <= 0.01f ? middle : Vector3.Lerp(_crowd, middle, 0.2f);
            _murmur.Body.position = _crowd.FromWorld() + Vector3.up * 1.5f;
            _murmur.Fade = 0.35f;
            _murmur.Wanted = volume;
        }
    }
}
