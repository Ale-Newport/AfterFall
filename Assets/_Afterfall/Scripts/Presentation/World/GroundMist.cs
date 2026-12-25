using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.Rendering;
#if AFTERFALL_URP
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>
    /// Mist on the low ground: thick at dawn, thin at dusk and through the night, and rising from wet land when the
    /// rain has stopped. It lies on the floor of whatever valley or street the camera is in. Nothing is drawn while the
    /// air is clear, nor on the lowest quality, whose pipeline has no depth texture.
    /// </summary>
    [DefaultExecutionOrder(210)] // after the camera has moved
    public sealed class GroundMist : MonoBehaviour
    {
        private const float Clear = 0.00006f;
        private static readonly int LayerId = Shader.PropertyToID("_Layer"), GlowId = Shader.PropertyToID("_Glow");

        private GameController _gc;
        private Material _material;
        private Mesh _screen;
        private float _thickness, _depth = 20f, _floor = float.NaN, _wait;
        private float _target, _layer = 20f, _ground; // what the last survey asks for
        private Vector2 _drift;

        /// <summary>Share of the light lost per metre on the lowest ground (diagnostics, the tour).</summary>
        public float Thickness => _thickness;

        public void Initialize(GameController gc)
        {
            _gc = gc;
            var asset = Resources.Load<Material>("Materials/AfterfallMist");
            if (asset == null || asset.shader == null || !asset.shader.isSupported) return;
            _material = new Material(asset) { name = "Ground mist" };
            _screen = new Mesh { name = "Ground mist" };
            _screen.SetVertices(new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) });
            _screen.SetTriangles(new[] { 0, 1, 2 }, 0, false);
            Settle();
        }

        /// <summary>Jumps to the mist of this moment and place (loading a game, long journeys, the tour).</summary>
        public void Settle()
        {
            _floor = float.NaN;
            _wait = 0f;
            _thickness = -1f;
        }

        private void LateUpdate()
        {
            if (_gc == null || !_gc.Running || _material == null || _gc.CameraRig == null || _gc.CameraRig.Camera == null) return;
            Camera view = _gc.CameraRig.Camera;
            Vector3 eye = view.transform.position;
            _wait -= Time.deltaTime;
            if (_wait <= 0f)
            {
                _wait = 1f;
                Survey(eye.ToWorld());
            }
            bool jump = _thickness < 0f;
            _thickness = jump ? _target : Mathf.MoveTowards(_thickness, _target, Time.deltaTime * 0.00012f);
            _floor = jump || float.IsNaN(_floor) || Mathf.Abs(_floor - _ground) > 60f ? _ground : Mathf.Lerp(_floor, _ground, 1f - Mathf.Exp(-Time.deltaTime * 0.35f));
            _depth = jump ? _layer : Mathf.MoveTowards(_depth, _layer, Time.deltaTime * 0.6f);
            float thickness = _thickness * DayNightCycle.FogScale;
            if (thickness < Clear || !Drawable()) return;

            _drift += new Vector2(0.9f, 0.35f) * Time.deltaTime;
            Light sun = RenderSettings.sun;
            float glow = sun != null && sun.isActiveAndEnabled ? 0.3f * Mathf.InverseLerp(0.6f, 0.05f, -sun.transform.forward.y) : 0.02f;
            _material.SetVector(LayerId, new Vector4(_floor - Conversions.Origin.y, 1f / _depth, thickness, 0.88f));
            _material.SetVector(GlowId, new Vector4(_drift.x, _drift.y, glow, 0f));
            var rp = new RenderParams(_material)
            {
                camera = view, layer = Layers.Terrain, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                worldBounds = new Bounds(eye, Vector3.one * 100f)
            };
            Graphics.RenderMesh(rp, _screen, 0, Matrix4x4.identity);
        }

        private static bool Drawable()
        {
#if AFTERFALL_URP
            return UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.supportsCameraDepthTexture;
#else
            return false;
#endif
        }

        // How thick the mist wants to be now, and the lowest ground around.
        private void Survey(Vector3 world)
        {
            SimulationClock clock = _gc.Session.World.Clock;
            float hour = (float)clock.TimeOfDay01 * 24f;
            var weather = _gc.Session.WeatherNow;
            float dawn = Mathf.InverseLerp(4.2f, 6f, hour) * Mathf.InverseLerp(9.6f, 7f, hour), dusk = Mathf.InverseLerp(18.6f, 20.4f, hour) * Mathf.InverseLerp(24f, 21.5f, hour);
            bool night = hour > 21f || hour < 5f;
            // Wind and rain break up what settles on a still night; wet ground steams once the rain is over.
            float still = 1f - 0.75f * Mathf.Max(weather.Rain, weather.Storm);
            float steam = _gc.Wet != null && weather.Rain < 0.1f ? _gc.Wet.Film * clock.Daylight01 : 0f;
            _target = 0.0026f * dawn * still + 0.0011f * dusk * still + (night ? 0.0007f * still : 0f) + 0.0011f * steam + 0.0009f * weather.Rain;
            _layer = Mathf.Lerp(12f, 34f, Mathf.Max(weather.Rain, steam * 0.4f));

            WorldLayout layout = _gc.Session.World.Layout;
            float low = float.MaxValue, sum = 0f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f, r = (i & 1) == 0 ? 160f : 320f;
                float x = Mathf.Clamp(world.x + Mathf.Cos(a) * r, 0f, layout.Size), z = Mathf.Clamp(world.z + Mathf.Sin(a) * r, 0f, layout.Size);
                float h = layout.CoarseHeightAt(x, z);
                if (layout.IsChunked) h = Mathf.Max(layout.SeaLevel, h);
                low = Mathf.Min(low, h);
                sum += h;
            }
            // Between the lowest and the average, so that a street on a slope keeps some of it.
            _ground = Mathf.Lerp(low, sum / 8f, 0.45f);
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_screen != null) Destroy(_screen);
        }
    }
}
