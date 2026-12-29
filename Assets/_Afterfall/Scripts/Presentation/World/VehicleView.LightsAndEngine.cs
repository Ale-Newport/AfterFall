using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A vehicle's headlights and engine. The lights come on with the engine at dusk, at night and in
    /// rain or storms (the L key switches them to always on or off) (two spotlights and red tail lights; the quad bike has one lamp); the engine is
    /// heard through <see cref="CarVoices"/>.
    /// </summary>
    public sealed partial class VehicleView
    {
        /// <summary>The headlight switch: automatic (on with the engine in the dark), always on, or off.</summary>
        public enum LightMode
        {
            Auto,
            On,
            Off
        }

        public LightMode Lights { get; set; } = LightMode.Auto;

        private Light[] _headlights;
        private Light _taillights;
        private static Texture2D _beamCookie;
        private float _beamStrength, _glare = 1f;
        // As far as this the way must be clear for the beams to have their full strength, over as much of it as the road is wide
        // there: a trunk or a post straight ahead takes one ray's part of it.
        private const float BeamClear = 30f;
        private static readonly Vector2[] BeamRays =
        {
            Vector2.zero, new Vector2(0.045f, 0f), new Vector2(-0.045f, 0f), new Vector2(0.09f, 0f), new Vector2(-0.09f, 0f), new Vector2(0.135f, 0f), new Vector2(-0.135f, 0f)
        };
        private bool _wasRunning;
        private float _revs, _nextExhaust;

        private void BuildLightsAndEngine()
        {
            bool atv = Def.Category == VehicleCategory.Atv;
            Art.CarFigures figures = Figures;
            Vector3? left = LampAt(figures.FrontLamps, Art.CarLight.HeadLeft), right = LampAt(figures.FrontLamps, Art.CarLight.HeadRight);
            _headlights = new Light[atv ? 1 : 2];
            for (int i = 0; i < _headlights.Length; i++)
            {
                var go = new GameObject("Headlight");
                go.transform.SetParent(transform, false);
                // Their light comes from a little above the lenses: a road seen from so low takes hardly any of it.
                go.transform.localPosition = ((i == 0 ? left ?? right : right ?? left) ?? new Vector3(0f, 0.7f, figures.Nose)) + new Vector3(0f, Art.CarBeam.Raise, 0f);
                go.transform.localRotation = Quaternion.Euler(Art.CarBeam.Dip, 0f, 0f); // dipped a little
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                // Strong enough for the road at twenty metres and for what stands beside it at sixty: a lamp's light falls off with
                // the square of the distance, and on a road with the cube. The cookie takes back what would burn the ground before
                // the bumper out to white.
                l.range = Art.CarBeam.Range;
                l.spotAngle = Art.CarBeam.Angle;
                l.innerSpotAngle = Art.CarBeam.Inner;
                l.cookie = BeamCookie();
                l.color = new Color(1f, 0.95f, 0.84f);
                l.intensity = _beamStrength = atv ? Art.CarBeam.QuadStrength : Art.CarBeam.Strength;
                l.shadows = LightShadows.None;
                l.enabled = false;
                _headlights[i] = l;
            }
            var tail = new GameObject("Taillights");
            tail.transform.SetParent(transform, false);
            float high = (LampAt(figures.RearLamps, Art.CarLight.TailLeft) ?? new Vector3(0f, 0.75f, 0f)).y;
            tail.transform.localPosition = new Vector3(0f, high + 0.08f, figures.Tail - 0.7f);
            tail.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _taillights = tail.AddComponent<Light>();
            // Downwards, on the road and the tail: a light all round would shine through the boot and redden the cabin.
            _taillights.type = LightType.Spot;
            _taillights.spotAngle = 172f;
            _taillights.innerSpotAngle = 130f;
            _taillights.range = 5f;
            _taillights.color = new Color(1f, 0.1f, 0.06f);
            _taillights.intensity = 1.7f;
            _taillights.shadows = LightShadows.None;
            _taillights.enabled = false;
        }

        // One for all headlights.
        internal static Texture2D BeamCookie()
        {
            if (_beamCookie != null) return _beamCookie;
            _beamCookie = new Texture2D(Art.CarBeam.Size, Art.CarBeam.Size, TextureFormat.R16, false, true)
            {
                name = "Headlight beam", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
            };
            _beamCookie.SetPixelData(Art.CarBeam.Cookie(), 0);
            _beamCookie.Apply(false, true);
            return _beamCookie;
        }

        private static Vector3? LampAt(System.Numerics.Vector3?[] lamps, Art.CarLight light) => lamps[(int)light]?.Local();

        private void UpdateLightsAndEngine(VehicleState v, float dt)
        {
            if (_headlights == null) BuildLightsAndEngine();
            bool running = v.EngineOn && v.Fuel > 0f;
            var weather = _gc.Session.WeatherNow;
            bool dark = _gc.Session.World.Clock.Daylight01 < 0.35f || weather.Rain > 0.4f || weather.Storm > 0.2f;
            bool lit = running && (Lights == LightMode.On || (Lights == LightMode.Auto && dark));
            for (int i = 0; i < _headlights.Length; i++)
            {
                bool on = lit && Works(_headlights.Length == 1 || i == 0 ? CarLamps.HeadLeft : CarLamps.HeadRight);
                if (_headlights[i].enabled != on) _headlights[i].enabled = on;
            }
            if (lit)
            {
                // Right before a wall or the back of another car the eye gets used to the glare.
                Vector3 from = transform.TransformPoint(new Vector3(0f, 1f, Def.SizeZ * 0.5f + 0.1f)), ahead = transform.forward;
                float open = LampGlare.Open(from, ahead, BeamRays, BeamClear, 0.002f, 3);
                _glare = Mathf.Lerp(_glare, open, 1f - Mathf.Exp(-6f * dt));
                foreach (Light l in _headlights) l.intensity = _beamStrength * _glare;
            }
            bool braking = Driven && running && (Braking || Mathf.Abs(ForwardSpeed) < 0.3f), tail = lit && (Works(CarLamps.TailLeft) || Works(CarLamps.TailRight));
            if (_taillights.enabled != tail) _taillights.enabled = tail;
            if (tail && Driven) _taillights.intensity = braking ? 3.6f : 1.7f; // brighter braking or stopped
            UpdateLenses(running, lit, braking);

            UpdateSound(v, running, dt);
            float target = running && Driven ? Revs : 0f;
            _revs = Mathf.MoveTowards(_revs, target, dt * 4f);
            if (running)
            {
                if (Time.time >= _nextExhaust && _gc.CameraRig != null && _gc.CameraRig.Camera != null)
                {
                    Vector3 tailpipe = transform.TransformPoint(Figures.Exhaust.Local());
                    WorldEffects.Smoke(tailpipe, _gc.CameraRig.Camera.transform.position, 0.43f + _revs * 0.22f);
                    _nextExhaust = Time.time + Mathf.Lerp(0.55f, 0.28f, _revs);
                }
            }
        }

        /// <summary>Whether the headlights are on now (the tour checks them at night).</summary>
        public bool HeadlightsOn => _headlights != null && _headlights.Length > 0 && (_headlights[0].enabled || _headlights[_headlights.Length - 1].enabled);
    }
}
