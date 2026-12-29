using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The few real lights that all fires share. They go to the fires that would light the ground round the survivor the most, or
    /// round the place the strategic view looks at, and move from one to the next by fading. One that burns behind an opening has a
    /// second, weak one that lights the place it burns in. A blast has two more of its own. Where the machine can afford it one of
    /// them all throws shadows: the nearest fire that stands free, or a blast in a room that is nearer than that.
    /// </summary>
    internal sealed class FireLights
    {
        /// <summary>Lights by quality level (Low, Medium, High, Ultra).</summary>
        private static readonly int[] Counts = { 2, 4, 6, 8 };

        /// <summary>Seconds the white blink of a blast lasts.</summary>
        internal const float Blink = 0.2f;

        private const float Every = 0.25f, Soon = 0.04f, Fade = 0.35f;

        /// <summary>Metres from the eye within which a fire throws shadows, the light of a blast stays in its room by them, and the inside of a firebox is lit.</summary>
        private const float ShadowsTo = 16f, HeldTo = 32f, InsideTo = 40f;

        private const int Flashes = 2;

        /// <summary>Metres from the eye beyond which a fire gives no light, from behind the survivor and from the strategic view, which stands off up to 160 m.</summary>
        private const float Farthest = 120f, FarthestAbove = FlameView.SeenTo;

        private struct Slot
        {
            public Light Light, Inside;
            public FlameView Fire;
            public float Power;
            public bool Keeps;
        }

        private struct Flash
        {
            public Light Light;
            public float Begun, Seconds, Candela, Climbs, White;

            /// <summary>Metres it reaches, and how far when it throws shadows (0: it never does).</summary>
            public float Reach, Shadowed;

            public Color Colour;
            public Vector3 At; // from the middle of the world, which may be moved while it glows
        }

        /// <summary>From before the flames of a fire behind an opening, in at them.</summary>
        private static readonly Quaternion Inward = Quaternion.Euler(Firebox.DownWithin, 180f, 0f);

        private readonly Transform _parent;
        private readonly Flash[] _flashes = new Flash[Flashes];
        private Slot[] _slots = new Slot[0];
        private FlameView[] _picked = new FlameView[0];
        private float[] _worth = new float[0];
        private float _next;
        private int _level = -1, _flash, _fires;

        /// <summary>Lights switched on now, and how many there are at most.</summary>
        internal int Shining { get; private set; }

        internal int Most => _slots.Length * 2 + Flashes;

        /// <summary>How many fires have a light at once.</summary>
        internal int Places => _slots.Length;

        /// <summary>How many of them throw shadows now: never more than one, for each that shines all round takes six maps.</summary>
        internal int Casting { get; private set; }

        /// <summary>The one that throws them, or null: whatever stands in its way must be drawn into its shadows (<see cref="WorldSync"/>).</summary>
        internal Light Thrower { get; private set; }

        internal FireLights(Transform parent)
        {
            _parent = parent;
            for (int i = 0; i < Flashes; i++)
            {
                Light l = _flashes[i].Light = Make("Flash " + i);
                // Nothing of it comes through a wall, however near to one it stands.
                l.shadowStrength = 1f;
                l.shadowNearPlane = 0.15f;
            }
        }

        private Light Make(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = FireMaterials.Warm;
            l.shadows = LightShadows.None;
            l.shadowStrength = 0.85f;
            l.enabled = false;
            return l;
        }

        /// <summary>
        /// A light that is there at once and gone in <paramref name="seconds"/>: a flash, or a ball of fire that glows on while it
        /// <paramref name="climbs"/> so many metres. It may begin with a blink that is <paramref name="white"/> candela brighter. In a room
        /// it reaches <paramref name="shadowed"/> metres where it can throw shadows, and <paramref name="reach"/> where it cannot.
        /// </summary>
        internal void Burst(Vector3 at, Color colour, float candela, float reach, float seconds, float climbs = 0f, float white = 0f, float shadowed = 0f)
        {
            ref Flash f = ref _flashes[_flash];
            _flash = (_flash + 1) % Flashes;
            f.Light.transform.position = at;
            f.At = f.Light.transform.localPosition;
            f.Climbs = climbs;
            f.Colour = f.Light.color = colour;
            f.Reach = f.Light.range = reach;
            f.Shadowed = shadowed;
            f.White = white;
            f.Begun = Time.time;
            f.Seconds = seconds;
            f.Candela = candela;
        }

        /// <summary>Every frame. <paramref name="middle"/> is the place the view is about: the eye itself, or what the strategic view looks at.</summary>
        internal void Update(Vector3 eye, Vector3 middle, bool above, float dt)
        {
            int level = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Counts.Length - 1);
            if (level != _level) Resize(level);
            _next -= dt;
            // A fire that has just begun does not wait its turn: the blink of light it goes up with is soon over.
            if (FlameView.Giving.Count > _fires) _next = Mathf.Min(_next, Soon);
            _fires = FlameView.Giving.Count;
            if (_next <= 0f)
            {
                _next = Every;
                Choose(eye, middle, above ? FarthestAbove : Farthest);
            }
            Shining = 0;
            float falls = 0f;
            FlameView shadows = level >= 2 ? Nearest(eye) : null;
            int held = level >= 2 ? NearestHeld(eye) : -1;
            if (held >= 0 && shadows != null)
            {
                if ((_flashes[held].Light.transform.position - eye).sqrMagnitude < (shadows.transform.position - eye).sqrMagnitude) shadows = null;
                else held = -1;
            }
            Casting = 0;
            Thrower = null;
            for (int i = 0; i < _slots.Length; i++)
            {
                ref Slot s = ref _slots[i];
                bool there = s.Fire != null && s.Fire.enabled;
                s.Power = Mathf.MoveTowards(s.Power, there && s.Keeps ? 1f : 0f, dt / Fade);
                if (!there || s.Power <= 0f)
                {
                    if (!ReferenceEquals(s.Fire, null))
                    {
                        // The light that was given back is wanted elsewhere.
                        s.Fire = null;
                        _next = Mathf.Min(_next, Soon);
                    }
                    s.Power = 0f;
                    if (s.Light.enabled) s.Light.enabled = false;
                    if (s.Inside.enabled) s.Inside.enabled = false;
                    continue;
                }
                s.Light.transform.position = s.Fire.LightAt;
                s.Light.range = s.Fire.Reach;
                LightType type = s.Fire.Enclosed ? LightType.Spot : LightType.Point;
                if (s.Light.type != type) s.Light.type = type;
                if (s.Fire.Enclosed)
                {
                    s.Light.transform.rotation = s.Fire.transform.rotation * Quaternion.Euler(s.Fire.Box.Down, 0f, 0f);
                    s.Light.spotAngle = s.Fire.Box.Cone;
                    s.Light.innerSpotAngle = s.Fire.Box.Core;
                }
                s.Light.color = FireMaterials.Warm;
                s.Light.intensity = s.Fire.Candela * s.Power;
                LightShadows cast = s.Fire == shadows ? LightShadows.Soft : LightShadows.None;
                if (s.Light.shadows != cast) s.Light.shadows = cast;
                // The stones round a fire throw long shadows, the logs in the middle of it none.
                if (s.Light.shadowNearPlane != s.Fire.Clear) s.Light.shadowNearPlane = s.Fire.Clear;
                if (!s.Light.enabled) s.Light.enabled = true;
                Shining++;
                if (cast != LightShadows.None) Throws(s.Light);
                Within(s, eye);
                falls += s.Light.intensity / ((s.Light.transform.position - eye).sqrMagnitude + 1f);
            }
            for (int i = 0; i < Flashes; i++)
            {
                ref Flash f = ref _flashes[i];
                float left = f.Seconds > 0f ? 1f - (Time.time - f.Begun) / f.Seconds : 0f;
                bool on = left > 0f;
                if (f.Light.enabled != on) f.Light.enabled = on;
                if (!on) continue;
                float t = Time.time - f.Begun, white = f.White > 0f ? Mathf.Clamp01(1f - t / Blink) : 0f;
                LightShadows cast = i == held ? LightShadows.Soft : LightShadows.None;
                if (f.Light.shadows != cast) f.Light.shadows = cast;
                f.Light.range = i == held ? f.Shadowed : f.Reach;
                // A ball of fire cools as AfterfallBlast.hlsl has it glow, a little slower: the eye sees its red longest.
                f.Light.intensity = f.Candela * (f.Climbs > 0f ? Mathf.Exp(-t / 0.45f) * Mathf.Min(1f, left * 3f) : left * left) + f.White * white * white;
                if (f.White > 0f) f.Light.color = Color.Lerp(f.Colour, FireEffects.WhiteHot, white);
                if (f.Climbs > 0f) f.Light.transform.localPosition = f.At + Vector3.up * (f.Climbs * (1f - Mathf.Exp(-t / 0.6f)));
                Shining++;
                if (cast != LightShadows.None) Throws(f.Light);
                // Not lightning: that is as cold as the night. Nor what stays in a room the eye is not in.
                float away = (f.Light.transform.position - eye).sqrMagnitude;
                if (f.Light.color.r > f.Light.color.b && away < f.Light.range * f.Light.range) falls += f.Light.intensity / (away + 1f);
            }
            // The eye takes to a fire that blazes up at once and to the night again slowly.
            float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.16f, falls));
            SkyRig.Firelight = Mathf.Lerp(SkyRig.Firelight, near, 1f - Mathf.Exp(-dt * (near > SkyRig.Firelight ? 14f : 1.4f)));
        }

        private void Throws(Light l)
        {
            Casting++;
            Thrower = l;
        }

        /// <summary>What a fire behind an opening lights itself: the walls round it and the logs it burns on, from before them.</summary>
        private void Within(in Slot s, Vector3 eye)
        {
            Firebox box = s.Fire.Box;
            bool lit = box.CandelaWithin > 0f && (s.Light.transform.position - eye).sqrMagnitude < InsideTo * InsideTo;
            if (s.Inside.enabled != lit) s.Inside.enabled = lit;
            if (!lit) return;
            s.Inside.transform.SetPositionAndRotation(s.Fire.LightWithinAt, s.Fire.transform.rotation * Inward);
            s.Inside.range = box.ReachWithin;
            s.Inside.intensity = s.Light.intensity * box.CandelaWithin / box.Candela;
            Shining++;
        }

        private void Resize(int level)
        {
            _level = level;
            foreach (Slot s in _slots)
            {
                Object.Destroy(s.Light.gameObject);
                Object.Destroy(s.Inside.gameObject);
            }
            _slots = new Slot[Counts[level]];
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Light = Make("Firelight " + i);
                _slots[i].Inside = Make("Firebox " + i);
                _slots[i].Inside.type = LightType.Spot;
                _slots[i].Inside.spotAngle = 165f;
                _slots[i].Inside.innerSpotAngle = 110f;
            }
            _picked = new FlameView[_slots.Length];
            _worth = new float[_slots.Length];
        }

        private void Choose(Vector3 eye, Vector3 middle, float farthest)
        {
            for (int i = 0; i < _picked.Length; i++)
            {
                _picked[i] = null;
                _worth[i] = 0f;
            }
            foreach (FlameView f in FlameView.Giving)
            {
                Vector3 at = f.LightAt;
                float worth = f.Promise * f.Reach / ((at - middle).sqrMagnitude + 9f);
                if (worth <= 0f || Vector3.Distance(at, eye) > farthest) continue;
                for (int i = 0; i < _picked.Length; i++)
                {
                    if (worth <= _worth[i]) continue;
                    for (int k = _picked.Length - 1; k > i; k--)
                    {
                        _picked[k] = _picked[k - 1];
                        _worth[k] = _worth[k - 1];
                    }
                    _picked[i] = f;
                    _worth[i] = worth;
                    break;
                }
            }
            for (int i = 0; i < _slots.Length; i++)
            {
                int at = _slots[i].Fire != null ? System.Array.IndexOf(_picked, _slots[i].Fire) : -1;
                _slots[i].Keeps = at >= 0;
                if (at >= 0) _picked[at] = null;
            }
            foreach (FlameView f in _picked)
            {
                if (f == null) continue;
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i].Fire != null) continue;
                    _slots[i].Fire = f;
                    _slots[i].Keeps = true;
                    _slots[i].Power = 0f;
                    break;
                }
            }
        }

        /// <summary>The nearest blast that glows in a room, or -1.</summary>
        private int NearestHeld(Vector3 eye)
        {
            int best = -1;
            float least = HeldTo * HeldTo;
            for (int i = 0; i < Flashes; i++)
            {
                ref Flash f = ref _flashes[i];
                if (f.Shadowed <= 0f || Time.time - f.Begun >= f.Seconds) continue;
                float away = (f.Light.transform.position - eye).sqrMagnitude;
                if (away >= least) continue;
                least = away;
                best = i;
            }
            return best;
        }

        private static FlameView Nearest(Vector3 eye)
        {
            FlameView best = null;
            float least = ShadowsTo * ShadowsTo;
            foreach (FlameView f in FlameView.Giving)
            {
                if (!f.Free || f.Strength < 0.2f) continue;
                float away = (f.transform.position - eye).sqrMagnitude;
                if (away >= least) continue;
                least = away;
                best = f;
            }
            return best;
        }
    }
}
