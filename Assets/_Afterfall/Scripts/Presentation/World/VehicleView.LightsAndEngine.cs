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
            float front = Def.SizeZ * 0.5f - 0.05f, y = atv ? 0.78f : 0.74f;
            float[] xs = atv ? new[] { 0f } : new[] { -Def.SizeX * 0.34f, Def.SizeX * 0.34f };
            _headlights = new Light[xs.Length];
            for (int i = 0; i < xs.Length; i++)
            {
                var go = new GameObject("Headlight");
                go.transform.SetParent(transform, false);
                // Their light comes from a little above the lenses: a road seen from so low takes hardly any of it.
                go.transform.localPosition = new Vector3(xs[i], y + 0.35f, front);
                go.transform.localRotation = Quaternion.Euler(3f, 0f, 0f); // dipped a little
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                // Strong enough for the road at twenty metres and for what stands beside it at sixty: a lamp's light falls off with
                // the square of the distance, and on a road with the cube.
                l.range = 80f;
                l.spotAngle = 56f;
                l.innerSpotAngle = 12f;
                l.color = new Color(1f, 0.95f, 0.84f);
                l.intensity = _beamStrength = atv ? 1000f : 600f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                _headlights[i] = l;
            }
            var tail = new GameObject("Taillights");
            tail.transform.SetParent(transform, false);
            tail.transform.localPosition = new Vector3(0f, y - 0.05f, -Def.SizeZ * 0.5f - 0.75f);
            _taillights = tail.AddComponent<Light>();
            _taillights.type = LightType.Point;
            _taillights.range = 5f;
            _taillights.color = new Color(1f, 0.1f, 0.06f);
            _taillights.intensity = 1.7f;
            _taillights.shadows = LightShadows.None;
            _taillights.enabled = false;
        }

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
                // Right before a wall or somebody on the road the eye gets used to the glare.
                Vector3 from = transform.TransformPoint(new Vector3(0f, 1f, Def.SizeZ * 0.5f + 0.1f)), ahead = transform.forward;
                float open = Mathf.Min(LampGlare.Open(from, ahead, BeamRays, BeamClear, 0.002f), LampGlare.Bearable(from, ahead, Def.SizeX * 0.5f + 0.4f, _beamStrength * _headlights.Length, null));
                _glare = Mathf.Lerp(_glare, open, 1f - Mathf.Exp(-6f * dt));
                foreach (Light l in _headlights) l.intensity = _beamStrength * _glare;
            }
            bool braking = Driven && running && (Braking || Mathf.Abs(ForwardSpeed) < 0.3f), tail = lit && (Works(CarLamps.TailLeft) || Works(CarLamps.TailRight));
            if (_taillights.enabled != tail) _taillights.enabled = tail;
            if (tail && Driven) _taillights.intensity = braking ? 3.6f : 1.7f; // brighter braking or stopped
            UpdateLenses(lit, braking);

            UpdateSound(v, running, dt);
            float target = running && Driven ? Revs : 0f;
            _revs = Mathf.MoveTowards(_revs, target, dt * 4f);
            if (running)
            {
                if (Time.time >= _nextExhaust && _gc.CameraRig != null && _gc.CameraRig.Camera != null)
                {
                    Vector3 tailpipe = transform.TransformPoint(new Vector3(-Def.SizeX * 0.3f, 0.32f, -Def.SizeZ * 0.5f));
                    WorldEffects.Smoke(tailpipe, _gc.CameraRig.Camera.transform.position, 0.43f + _revs * 0.22f);
                    _nextExhaust = Time.time + Mathf.Lerp(0.55f, 0.28f, _revs);
                }
            }
        }

        /// <summary>Whether the headlights are on now (the tour checks them at night).</summary>
        public bool HeadlightsOn => _headlights != null && _headlights.Length > 0 && (_headlights[0].enabled || _headlights[_headlights.Length - 1].enabled);
    }
}
