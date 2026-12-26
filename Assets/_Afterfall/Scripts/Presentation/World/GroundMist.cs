using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;
#if AFTERFALL_URP
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>
    /// The air of the moment (<see cref="AirModel"/>) at the place the camera is in, for AfterfallAir.hlsl and
    /// <see cref="AirLight"/>: mist on the floor of the valley or street, haze over the land in the colours of the sky,
    /// and dust that shows the sun's beams. Nothing is drawn on the lowest quality, whose pipeline has no depth texture.
    /// </summary>
    [DefaultExecutionOrder(210)] // after the camera has moved
    public sealed class GroundMist : MonoBehaviour
    {
        private const float Clear = 0.00006f, HazeDepth = 130f, BeamReach = 100f;
        private static readonly int LayerId = Shader.PropertyToID("_AfterfallMistLayer"), GlowId = Shader.PropertyToID("_AfterfallMistGlow"),
            HorizonId = Shader.PropertyToID("_AfterfallAirHorizon"), ZenithId = Shader.PropertyToID("_AfterfallAirZenith"),
            SkyGlowId = Shader.PropertyToID("_AfterfallAirGlow"), HaloId = Shader.PropertyToID("_AfterfallAirHalo"), SunId = Shader.PropertyToID("_AfterfallAirSun");
        // The same colours where the sky has them (SkyRig).
        private static readonly int SkyHorizonId = Shader.PropertyToID("_HorizonColor"), SkyZenithId = Shader.PropertyToID("_ZenithColor"),
            SkyBandId = Shader.PropertyToID("_HorizonGlowColor"), SkyHaloId = Shader.PropertyToID("_SunHaloColor"), SkySunId = Shader.PropertyToID("_SunDirection");

        private GameController _gc;
        private AirLook _air;
        private float _thickness, _depth = 20f, _floor = float.NaN, _wait;
        private float _ground; // what the last survey found
        private float _haze, _dust, _fog = 1f;
        private Vector2 _drift;
        private static bool _drawn;

        /// <summary>Share of the light lost per metre on the lowest ground (diagnostics, the tour).</summary>
        public float Thickness => _thickness;

        /// <summary>Share of the light lost per metre to the haze at the height of the land around (diagnostics, the tour).</summary>
        public float Haze => _haze;

        public void Initialize(GameController gc)
        {
            _gc = gc;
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
            if (_gc == null || !_gc.Running || _gc.CameraRig == null || _gc.CameraRig.Camera == null || !Drawable())
            {
                ClearAir();
                return;
            }
            Camera view = _gc.CameraRig.Camera;
            Vector3 eye = view.transform.position;
            _wait -= Time.deltaTime;
            if (_wait <= 0f)
            {
                _wait = 1f;
                Survey(eye.ToWorld());
            }
            bool jump = _thickness < 0f, chunked = _gc.Session.World.Layout.IsChunked;
            _thickness = jump ? _air.Mist : Mathf.MoveTowards(_thickness, _air.Mist, Time.deltaTime * 0.00012f);
            _floor = jump || float.IsNaN(_floor) || Mathf.Abs(_floor - _ground) > 60f ? _ground : Mathf.Lerp(_floor, _ground, 1f - Mathf.Exp(-Time.deltaTime * 0.35f));
            _depth = jump ? _air.MistDepth : Mathf.MoveTowards(_depth, _air.MistDepth, Time.deltaTime * 0.6f);
            _haze = jump ? _air.Haze : Mathf.MoveTowards(_haze, _air.Haze, Time.deltaTime * 0.00002f);
            _dust = jump ? _air.Dust : Mathf.MoveTowards(_dust, _air.Dust, Time.deltaTime * 0.0002f);
            _fog = jump ? _air.Fog : Mathf.MoveTowards(_fog, _air.Fog, Time.deltaTime * 0.05f);
            // The smoke of a fallen town keeps all of it.
            DayNightCycle.FogShare = chunked ? Mathf.Lerp(_fog, 1f, FallenSky.Haze) : 1f;
            float thickness = _thickness * (chunked ? 0.4f : 1f), floor = _floor - Conversions.Origin.y;

            _drift += new Vector2(0.9f, 0.35f) * Time.deltaTime;
            Light sun = RenderSettings.sun;
            float up = sun != null ? -sun.transform.forward.y : 1f;
            float glow = sun != null && sun.isActiveAndEnabled ? 0.3f * Mathf.InverseLerp(0.6f, 0.05f, up) : 0.02f;
            Shader.SetGlobalVector(LayerId, new Vector4(floor, 1f / _depth, thickness < Clear ? 0f : thickness, 0.88f));
            Shader.SetGlobalVector(GlowId, new Vector4(_drift.x, _drift.y, glow, chunked ? 1f / AirModel.Edge : 0f));

            // The small worlds have a thicker fog of their own, so the haze on top of it is thinner.
            float haze = _haze * (chunked ? 1f : 0.4f);
            Material sky = SkyRig.SkyMaterial;
            if (sky != null)
            {
                // Low light is warm all the way: only the high sun leaves the middle distance blue.
                float blue = sun != null && sun.isActiveAndEnabled ? Mathf.InverseLerp(0.15f, 0.5f, up) * sun.shadowStrength : 0f;
                Shader.SetGlobalVector(HorizonId, With(sky.GetVector(SkyHorizonId), 1f));
                Shader.SetGlobalVector(ZenithId, With(sky.GetVector(SkyZenithId), haze));
                Shader.SetGlobalVector(SkyGlowId, With(sky.GetVector(SkyBandId), floor));
                Shader.SetGlobalVector(HaloId, With(sky.GetVector(SkyHaloId), 1f / HazeDepth));
                Shader.SetGlobalVector(SunId, With(((Vector3)sky.GetVector(SkySunId)).normalized, blue));
            }
            // The eye has opened to a room's own light, so it also sees the dust in the sun that falls through the window.
            float room = Mathf.Clamp01(SkyRig.Adaptation / 0.8f);
            bool shining = DayNightCycle.Shining != null && DayNightCycle.Shining.shadows != LightShadows.None;
            AirNow.Beams = shining ? new Vector4(_dust + thickness, _air.RoomDust * room, Mathf.Lerp(0.07f, 0.3f, room), BeamReach) : Vector4.zero;
            AirNow.Eye = sky != null ? view : null;
            _drawn = true;
        }

        private static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

        private static void ClearAir()
        {
            if (!_drawn) return;
            _drawn = false;
            AirNow.Eye = null;
            DayNightCycle.FogShare = 1f;
            Shader.SetGlobalVector(LayerId, Vector4.zero);
            Shader.SetGlobalVector(HorizonId, Vector4.zero);
        }

        private void OnDisable() => ClearAir();

        private static bool Drawable()
        {
#if AFTERFALL_URP
            return UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.supportsCameraDepthTexture;
#else
            return false;
#endif
        }

        // What hangs in the air now, and the lowest ground around.
        private void Survey(Vector3 world)
        {
            SimulationClock clock = _gc.Session.World.Clock;
            var weather = _gc.Session.WeatherNow;
            _air = AirModel.At((float)clock.TimeOfDay01 * 24f, clock.Daylight01, weather.Rain, weather.Storm, _gc.Wet != null ? _gc.Wet.Film : 0f);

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
    }
}
