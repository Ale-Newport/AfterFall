using System.Threading.Tasks;
using Afterfall.Presentation.Art;
using Unity.Collections;
using UnityEngine;
#if AFTERFALL_URP
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>
    /// Shadows of the clouds, drifting over the land with the wind: a small tiling light cookie on the sun and the moon.
    /// Broken cloud throws the clearest ones; an overcast sky and a sun on the horizon throw none. By day the few clouds of a clear
    /// sky throw theirs too, under a clear night none: the ground would grow dark under the stars for no reason one can see.
    /// The cookie stays on the lights all the time, so its shader variants load with the world and not at the first cloud.
    /// </summary>
    public sealed class CloudShadows : MonoBehaviour
    {
        private const int Size = 128;
        private const float Tile = 1300f, Edge = 0.16f, Step = 0.02f;
        private static readonly Vector3 Drift = new Vector3(5.2f, 0f, 2.1f); // metres a second in fair weather

        private GameController _gc;
        private Light[] _lights;
        private Texture2D _cookie;
        private float[] _field;
        private Task<float[]> _making;
        private Vector3 _anchor;
        private Light _lit;
        private Vector2 _offset;
        private float _cover = -1f, _depth = -1f, _wait;
        private static CloudShadows _overhead;

        /// <summary>How much of the light a cloud takes now (0 none).</summary>
        public float Depth => Mathf.Max(0f, _depth);

        /// <summary>What the clouds leave of the sun or the moon at a place, 0 to 1 (as the shaders read the cookie).</summary>
        internal static float Leave(Vector3 at)
        {
            CloudShadows c = _overhead;
            if (c == null || c._lit == null || c.Depth <= 0f) return 1f;
            Vector3 place = c._lit.transform.InverseTransformPoint(at);
            return c._cookie.GetPixelBilinear((place.x - c._offset.x) / Tile + 0.5f, (place.y - c._offset.y) / Tile + 0.5f).r;
        }

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _overhead = this;
            Light sun = RenderSettings.sun;
            if (sun == null) return;
            _lights = sun.transform.parent != null ? sun.transform.parent.GetComponentsInChildren<Light>(true) : new[] { sun };
            _lights = System.Array.FindAll(_lights, l => l.type == LightType.Directional);
            _cookie = new Texture2D(Size, Size, TextureFormat.R8, false, true) { name = "Cloud shadows", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            NativeArray<byte> clear = _cookie.GetPixelData<byte>(0);
            for (int i = 0; i < clear.Length; i++) clear[i] = 255;
            _cookie.Apply(false, false);
            foreach (Light l in _lights)
            {
                l.cookie = _cookie;
#if AFTERFALL_URP
                l.GetUniversalAdditionalLightData().lightCookieSize = new Vector2(Tile, Tile);
#endif
            }
            _making = gc.PrepareScenery(Field);
        }

        // Heaped clouds: broad masses with ragged edges, spread so that its values run evenly from 0 to 1.
        private static float[] Field()
        {
            var field = new float[Size * Size];
            var order = new int[field.Length];
            for (int i = 0; i < field.Length; i++)
            {
                float u = (i % Size + 0.5f) / Size, v = (i / Size + 0.5f) / Size;
                float warpU = u + TextureSynth.Fbm(u, v, 3, 2, 8461) * 0.05f, warpV = v + TextureSynth.Fbm(u, v, 3, 2, 8462) * 0.05f;
                field[i] = TextureSynth.Fbm(warpU, warpV, 4, 5, 8463, 0.48f);
                order[i] = i;
            }
            System.Array.Sort((float[])field.Clone(), order);
            for (int i = 0; i < order.Length; i++) field[order[i]] = (i + 0.5f) / order.Length;
            return field;
        }

        private void LateUpdate()
        {
            if (_gc == null || !_gc.Running || _lights == null) return;
            if (_making != null)
            {
                if (!_making.IsCompleted) return;
                if (!_making.IsFaulted) _field = _making.Result;
                _making = null;
            }
            if (_field == null) return;

            Light light = null;
            foreach (Light l in _lights)
                if (l != null && l.isActiveAndEnabled) light = l;
            if (light == null) return;
            var weather = _gc.Session.WeatherNow;
            Follow(light, Drift * ((1f + 3f * weather.Storm) * Time.deltaTime));

            _wait -= Time.deltaTime;
            if (_wait > 0f) return;
            _wait = 0.5f;
            // The share of the sky that is cloud, and how sharply it stands against the blue.
            float cover = Mathf.Lerp(0.12f, 0.9f, weather.Cloud), height = -light.transform.forward.y;
            float depth = 0.62f * Mathf.InverseLerp(0.95f, 0.6f, weather.Cloud) * Mathf.InverseLerp(0.07f, 0.24f, height);
            if (light != RenderSettings.sun) depth *= Mathf.InverseLerp(0.15f, 0.4f, weather.Cloud);
            if (Mathf.Abs(cover - _cover) < Step && Mathf.Abs(depth - _depth) < Step && (depth > 0f || _depth <= 0f)) return;
            _cover = cover;
            _depth = depth;
            NativeArray<byte> pixels = _cookie.GetPixelData<byte>(0);
            float from = 1f - cover - Edge * 0.5f;
            for (int i = 0; i < _field.Length; i++)
            {
                float t = Mathf.Clamp01((_field[i] - from) / Edge);
                pixels[i] = (byte)(255f * (1f - depth * t * t * (3f - 2f * t)) + 0.5f);
            }
            _cookie.Apply(false, false);
        }

        // The pattern lives in the light's own plane, which turns with the sun: hang it at the camera and carry it along,
        // so that around the viewer it stands still on the ground but for the wind, wherever the origin of the scene is.
        private void Follow(Light light, Vector3 wind)
        {
            Transform t = light.transform;
            Vector3 eye = _gc.CameraRig != null && _gc.CameraRig.Camera != null ? _gc.CameraRig.Camera.transform.position : Vector3.zero, world = eye.ToWorld();
            if (light != _lit)
            {
                _lit = light;
                _anchor = world;
            }
            Vector3 moved = wind - (world - _anchor);
            _anchor = world;
            _offset.x = Mathf.Repeat(_offset.x + Vector3.Dot(t.right, moved), Tile);
            _offset.y = Mathf.Repeat(_offset.y + Vector3.Dot(t.up, moved), Tile);
            t.position = eye;
#if AFTERFALL_URP
            light.GetUniversalAdditionalLightData().lightCookieOffset = _offset;
#endif
        }

        private void OnDestroy()
        {
            if (_overhead == this) _overhead = null;
            if (_lights != null)
                foreach (Light l in _lights)
                    if (l != null && l.cookie == _cookie) l.cookie = null;
            if (_cookie != null) Destroy(_cookie);
        }
    }
}
