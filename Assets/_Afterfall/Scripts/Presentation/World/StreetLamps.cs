using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What a lamp of the city hangs from, which decides the light it gives (<see cref="StreetLightPool"/>). A lit sign has no real
    /// light: it colours the street (<see cref="StreetField"/>) and wet ground mirrors it (<see cref="WetMirrors"/>).
    /// </summary>
    internal enum LampKind { Post, Shop, Stall, Sign }

    /// <summary>A lamp of the city that a real light can stand in for.</summary>
    internal struct StreetLamp
    {
        /// <summary>The lens, in the frame of its chunk.</summary>
        public Vector3 Position;

        /// <summary>Where it shines besides down (level, length 1).</summary>
        public Vector3 Towards;

        public Color Colour;

        /// <summary>Its strength and hours (<see cref="CityLights.LampStrength"/>).</summary>
        public float Code;

        public LampKind Kind;

        /// <summary>Of a shop's lamp: half the length of the windows it stands behind (m).</summary>
        public float Half;
    }

    /// <summary>The lamps of a streamed chunk, known to <see cref="StreetLightPool"/> while the chunk stands.</summary>
    internal sealed class LampField : MonoBehaviour
    {
        internal static readonly List<LampField> Loaded = new List<LampField>();

        internal StreetLamp[] Lamps;

        /// <summary>For each lamp how much of it shows from the camera past the buildings, 0 to 1 (<see cref="WetMirrors"/>).</summary>
        internal float[] Seen => _seen ??= new float[Lamps.Length];

        private float[] _seen;

        /// <summary>Drawn at night only.</summary>
        internal Renderer Glow;

        private void OnEnable()
        {
            Loaded.Add(this);
            if (Glow != null) Glow.enabled = CityLights.Night > 0f;
        }

        private void OnDisable() => Loaded.Remove(this);
    }

    /// <summary>
    /// Real lights for the lamps nearest the camera, without shadows; the glow shader draws the pools of the rest
    /// and takes over exactly where these fade out. The lights are made once and handed from lamp to lamp.
    /// </summary>
    internal sealed class StreetLightPool
    {
        private const float Farthest = 95f, Every = 0.2f;
        private static readonly int ReachId = Shader.PropertyToID("_AfterfallLampReach");

        // Candela, range, cone, inner cone, and how far it leans towards the street, by LampKind. A post leans over the
        // road, so little of it falls through the wall behind. A shop's lamp only spills on the
        // pavement: the shop itself is lit by its room (RoomLighting). Pointing down, it stays out of the flats above.
        private static readonly (float Candela, float Range, float Angle, float Inner, float Lean)[] Fittings =
        {
            (72f, 26f, 138f, 22f, 0.34f), (21f, 12f, 150f, 20f, 0.45f), (6.5f, 10f, 152f, 90f, 0.3f)
        };

        private struct Pick
        {
            public LampField Field;
            public int Index;
            public float Distance;
        }

        private readonly Transform _parent;
        private Light[] _lights = new Light[0];
        private Pick[] _on = new Pick[0], _nearest = new Pick[1];
        private float[] _power = new float[0];
        private float _next, _reach;
        private int _level = -1;
        private bool _night = true;

        internal StreetLightPool(Transform parent)
        {
            _parent = parent;
        }

        /// <summary>How many real lights shine now (the tour checks that none does out in the country).</summary>
        internal int Shining { get; private set; }

        internal void Update(Vector3 eye, float dt)
        {
            int level = QualitySettings.GetQualityLevel();
            if (level != _level) Resize(level);
            bool night = CityLights.Night > 0f;
            if (night != _night)
            {
                _night = night;
                foreach (LampField f in LampField.Loaded)
                    if (f.Glow != null) f.Glow.enabled = night;
            }
            if (!night || CityLights.Grid <= 0f || _lights.Length == 0)
            {
                if (Shining > 0) foreach (Light l in _lights) l.enabled = false;
                Shining = 0;
                // Without real lights every pool is drawn, fainter up close, where it lies over the ground like a veil.
                Shader.SetGlobalVector(ReachId, new Vector4(8f, 45f, 0.5f, 0f));
                _next = 0f;
                return;
            }
            _next -= dt;
            // A chunk drawn again has new lamps: find them now, or its lights are out until the next choice.
            for (int i = 0; i < _on.Length; i++)
                if (!ReferenceEquals(_on[i].Field, null) && _on[i].Field == null) _next = 0f;
            if (_next <= 0f)
            {
                _next = Every;
                Choose(eye);
            }
            // Every chosen lamp is out before the next one beyond the pool begins.
            float limit = Mathf.Min(Farthest, _nearest[_nearest.Length - 1].Distance - 1f);
            _reach = limit < _reach ? limit : Mathf.MoveTowards(_reach, limit, dt * 25f);
            float start = _reach * 0.7f;
            Shader.SetGlobalVector(ReachId, new Vector4(start, _reach, 0f, 0f));
            int shining = 0;
            for (int i = 0; i < _lights.Length; i++)
            {
                Light light = _lights[i];
                float strength = 0f;
                if (_on[i].Field != null)
                {
                    StreetLamp lamp = _on[i].Field.Lamps[_on[i].Index];
                    Vector3 at = _on[i].Field.transform.position + lamp.Position;
                    strength = CityLights.LampStrength(lamp.Code) * CityLights.Night * _power[i] * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, _reach, Vector3.Distance(at, eye))));
                    if (strength > 0.004f)
                    {
                        light.transform.position = at;
                        light.intensity = strength * Fittings[(int)lamp.Kind].Candela;
                    }
                }
                bool on = strength > 0.004f;
                if (light.enabled != on) light.enabled = on;
                if (on) shining++;
            }
            Shining = shining;
        }

        private void Resize(int level)
        {
            _level = level;
            foreach (Light l in _lights) Object.Destroy(l.gameObject);
            _lights = new Light[level <= 0 ? 0 : level == 1 ? 12 : 26];
            _on = new Pick[_lights.Length];
            _power = new float[_lights.Length];
            _nearest = new Pick[_lights.Length + 1];
            Shining = 0;
            _next = 0f;
            for (int i = 0; i < _lights.Length; i++)
            {
                Light l = new GameObject("Street light").AddComponent<Light>();
                l.transform.SetParent(_parent, false);
                l.type = LightType.Spot;
                l.shadows = LightShadows.None;
                l.enabled = false;
                _lights[i] = l;
            }
        }

        // The nearest lamps that burn steadily. A failing one keeps its drawn pool, which stutters with it.
        private void Choose(Vector3 eye)
        {
            for (int i = 0; i < _nearest.Length; i++) _nearest[i] = new Pick { Distance = float.MaxValue };
            int last = _nearest.Length - 1;
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null) continue;
                Vector3 from = eye - field.transform.position;
                if (from.x < -Farthest || from.z < -Farthest || from.x > ChunkMetres + Farthest || from.z > ChunkMetres + Farthest) continue;
                for (int n = 0; n < field.Lamps.Length; n++)
                {
                    if (field.Lamps[n].Kind == LampKind.Sign) continue;
                    float d = (field.Lamps[n].Position - from).sqrMagnitude;
                    if (d > Farthest * Farthest) continue;
                    d = Mathf.Sqrt(d);
                    if (d >= _nearest[last].Distance || CityLights.LampStrength(field.Lamps[n].Code) <= 0f) continue;
                    int at = last;
                    for (; at > 0 && _nearest[at - 1].Distance > d; at--) _nearest[at] = _nearest[at - 1];
                    _nearest[at] = new Pick { Field = field, Index = n, Distance = d };
                }
            }
            // A lamp keeps the light it has.
            for (int i = 0; i < _on.Length; i++)
            {
                bool still = false;
                for (int n = 0; n < last && _on[i].Field != null && !still; n++)
                {
                    if (_nearest[n].Field != _on[i].Field || _nearest[n].Index != _on[i].Index) continue;
                    _nearest[n].Field = null;
                    still = true;
                }
                if (!still) _on[i].Field = null;
            }
            int free = 0;
            for (int n = 0; n < last; n++)
            {
                if (_nearest[n].Field == null) continue;
                while (_on[free].Field != null) free++;
                _on[free] = _nearest[n];
                StreetLamp lamp = _nearest[n].Field.Lamps[_nearest[n].Index];
                Light light = _lights[free];
                light.color = lamp.Colour;
                var fitting = Fittings[(int)lamp.Kind];
                light.range = fitting.Range;
                light.spotAngle = fitting.Angle;
                light.innerSpotAngle = fitting.Inner;
                light.transform.rotation = Quaternion.LookRotation(Vector3.down + lamp.Towards * fitting.Lean, lamp.Towards);
            }
            for (int i = 0; i < _on.Length; i++)
                if (_on[i].Field != null) _power[i] = CityLights.Power((_on[i].Field.transform.position + _on[i].Field.Lamps[_on[i].Index].Position).ToWorld());
        }

        private const float ChunkMetres = Afterfall.Domain.World.WorldLayout.ChunkSize;
    }
}
