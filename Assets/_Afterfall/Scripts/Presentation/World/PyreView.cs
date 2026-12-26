using Afterfall.Domain.Corpses;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A body on fire: the flames over it, their light, sound and smoke, and the body charring under them.</summary>
    internal sealed class PyreView : MonoBehaviour
    {
        /// <summary>Fires that light the ground around them, at most: the renderer lights a thing by a few lamps only.</summary>
        private const int MostLights = 3;

        private const float DieDownSeconds = 28f, SmokeEvery = 0.55f;

        /// <summary>Metres within which the fire is heard.</summary>
        private const float Reach = 30f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static Material _material;
        private static MaterialPropertyBlock _char;
        private static int _lights;

        private GameController _gc;
        private CorpseState _corpse;
        private Renderer[] _parts;
        private Transform _flames;
        private Light _light;
        private SoundVoice _sound;
        private float _smokeAt, _charred = -1f, _phase;

        public static PyreView Light(GameController gc, CorpseView body, CorpseState c)
        {
            var pyre = body.gameObject.AddComponent<PyreView>();
            pyre._gc = gc;
            pyre._corpse = c;
            pyre._parts = body.GetComponentsInChildren<Renderer>(true);
            pyre.Build(c.OnFace);
            return pyre;
        }

        private void Build(bool onFace)
        {
            _phase = CorpseRules.PoseSeed(_corpse.Id) % 1000u * 0.37f;
            if (_material == null) _material = new Material(Resources.Load<Shader>("PyreFlames")) { name = "Pyre flames" };
            var go = new GameObject("Flames");
            _flames = go.transform;
            _flames.SetParent(transform, false);
            if (!onFace) _flames.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _flames.localScale = new Vector3(1f, 0.01f, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.PyreFlames();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            if (_lights < MostLights)
            {
                _lights++;
                var lamp = new GameObject("Firelight");
                lamp.transform.SetParent(transform, false);
                lamp.transform.localPosition = new Vector3(0f, 0.9f, (onFace ? 0.5f : -0.5f) * CorpseRules.Length);
                _light = lamp.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.range = 9f;
                _light.intensity = 0f;
                _light.color = new Color(1f, 0.52f, 0.2f);
                _light.shadows = LightShadows.None;
            }
        }

        private void Update()
        {
            float age = CorpseRules.BurnSeconds - _corpse.FireLeft;
            float strength = Mathf.SmoothStep(0f, 1f, age / CorpseRules.FlareSeconds) * Mathf.SmoothStep(0f, 1f, _corpse.FireLeft / DieDownSeconds);
            _flames.localScale = new Vector3(1f, Mathf.Max(0.01f, strength), 1f);
            float t = Time.time + _phase, flicker = 0.82f + 0.18f * Mathf.PerlinNoise(t * 5f, _phase);
            if (_light != null) _light.intensity = 3.4f * strength * flicker;
            // A body that burns as a game is loaded is laid out before there is anybody to hear it.
            if (_sound == null && _gc.Audio != null) _sound = _gc.Audio.Hold("loop_fire", transform, Vector3.up * 0.4f, 0f, false, Reach);
            if (_sound != null) _sound.Wanted = 0.6f * strength;
            Char(Mathf.Clamp01((age - 4f) / 30f));
            if (Time.time < _smokeAt || strength < 0.15f) return;
            _smokeAt = Time.time + SmokeEvery;
            WorldEffects.Smoke(transform.TransformPoint(new Vector3(0f, 0.9f * strength + 0.2f, _flames.localRotation.y == 0f ? 0.9f : -0.9f)), _gc.CameraRig.ViewTransform.position, 1.7f);
        }

        /// <summary>The body turns black in steps: nobody sees them under the flames, and most frames change nothing.</summary>
        private void Char(float burnt)
        {
            if (burnt - _charred < 0.08f && burnt < 1f || burnt == _charred) return;
            _charred = burnt;
            if (_char == null) _char = new MaterialPropertyBlock();
            Color c = Color.Lerp(new Color(0.55f, 0.5f, 0.46f), new Color(0.035f, 0.032f, 0.03f), burnt);
            foreach (Renderer r in _parts)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_char);
                _char.SetColor(BaseColor, c);
                r.SetPropertyBlock(_char);
            }
        }

        private void OnDestroy()
        {
            if (_light != null) _lights--;
            if (_gc != null && _gc.Audio != null) _gc.Audio.Drop(ref _sound);
        }
    }
}
