using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The bus that takes people out of the region: one of the city's lines with its new destination on the boards. Behind the tents
    /// of a post it only stands. On its last way it has its lamps on, people behind its panes, and an engine.
    /// </summary>
    internal sealed class EvacuationBus
    {
        private const float BlinkSeconds = .38f;

        /// <summary>What the boards say where it goes.</summary>
        private const string Goes = "Evacuation";

        internal readonly Transform Root;
        private readonly Transform _body;
        private BusLights _lights;
        private GameObject _lenses, _blinker, _people, _peopleLit;
        private Light _beam, _red;
        private SoundVoice _engine;
        private float _nextSmoke, _blink, _sway, _pitch, _speed, _metres;

        private EvacuationBus(Transform parent, bool leaving)
        {
            Root = new GameObject("Evacuation bus").transform;
            Root.SetParent(parent, false);
            _body = Root;
            if (leaving)
            {
                _body = new GameObject("Body").transform;
                _body.SetParent(Root, false);
            }
            PropBuilder.ServiceVehicle(_body, "Bus");
            if (!leaving)
            {
                Shapes.Mesh(_body, "Sign", PropBuilder.BusSign(Goes), CityLights.CarLamp, Vector3.zero, null, false);
                return;
            }
            // Nothing bumps into it: it only goes where there is nobody.
            Object.Destroy(_body.GetComponent<Rigidbody>());
            BoxCollider hull = _body.GetComponent<BoxCollider>();
            hull.enabled = false;
            Object.Destroy(hull);
        }

        private EvacuationBus(Transform root)
        {
            Root = root;
        }

        /// <summary>One that is only heard, at a place of its own.</summary>
        internal static EvacuationBus Heard(Transform at) => new EvacuationBus(at);

        /// <summary>The one that waits at a post.</summary>
        internal static EvacuationBus Waiting(Transform parent) => new EvacuationBus(parent, false);

        /// <summary>The one that leaves with everybody aboard.</summary>
        internal static EvacuationBus Leaving(Transform parent)
        {
            var bus = new EvacuationBus(parent, true);
            bus.Board();
            return bus;
        }

        private void Board()
        {
            GameObject Lit(string name, Mesh mesh, Color color, Color light) => Shapes.Mesh(_body, name, mesh, MaterialLibrary.Emissive(color, light), Vector3.zero, null, false);
            _lights = new BusLights(_body);
            // By day only its lenses are lit and nothing more would be seen; after dark the lamps of every bus burn.
            _lenses = Lit("Headlamps", MeshFactory.BusLenses(), new Color(1f, .97f, .9f), new Color(1f, .93f, .8f) * 3.2f);
            _blinker = Shapes.Mesh(_body, "Indicators", MeshFactory.BusBlinkers(-1), SignalLenses.Of(Art.SignalColours.Indicator), Vector3.zero, null, false);
            _blinker.SetActive(false);
            _people = Shapes.Mesh(_body, "Passengers", MeshFactory.BusPassengers(), MaterialLibrary.Surface(Art.Surface.Fabric, Color.white), Vector3.zero, null, false);
            _peopleLit = Shapes.Mesh(_body, "Passengers under the lamps", MeshFactory.BusPassengers(true), CityLights.CarLamp, Vector3.zero, null, false);
            // The beam of the cars of the traffic: one lamp for both.
            _beam = Spot("Headlights", PropBuilder.BusHeadlight + Vector3.up * Art.CarBeam.Raise, Quaternion.Euler(Art.CarBeam.Dip, 0f, 0f), Art.CarBeam.TrafficRange, Art.CarBeam.Angle, Art.CarBeam.Inner, new Color(1f, .93f, .8f));
            _beam.cookie = VehicleView.BeamCookie();
            // On the street behind it, and nothing on its own back, a hand's breadth away (Art.CarGlow): the lamp stands before the bumper.
            _red = Spot("Taillights", new Vector3(0f, .96f, -3.77f), Quaternion.LookRotation(Art.CarGlow.Way(false).Local(), Vector3.up), 5f, Art.CarGlow.Angle, Art.CarGlow.Inner, new Color(1f, .1f, .06f));
            _red.intensity = 1.7f;
            Dark();
        }

        private Light Spot(string name, Vector3 at, Quaternion towards, float range, float angle, float inner, Color color)
        {
            Light l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(_body, false);
            l.transform.localPosition = at;
            l.transform.localRotation = towards;
            l.type = LightType.Spot;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = inner;
            l.color = color;
            l.shadows = LightShadows.None;
            return l;
        }

        private void Dark()
        {
            float night = CityLights.Night;
            bool dark = night > .02f, real = dark && QualitySettings.GetQualityLevel() > 0;
            if (_lenses.activeSelf == dark) _lenses.SetActive(!dark);
            // Once the lamps in there are brighter than what is left of the day.
            bool lit = night > .4f;
            if (_peopleLit.activeSelf != lit) _peopleLit.SetActive(lit);
            if (_people.activeSelf == lit) _people.SetActive(!lit);
            _beam.enabled = _red.enabled = real;
            _beam.intensity = Art.CarBeam.TrafficStrength * night;
        }

        /// <summary>Puts it on the street and lets it live: its body leans, an indicator blinks while it pulls out, and it smokes.</summary>
        internal void Pose(Vector3 at, float yaw, float slope, float speed, float metres, bool pulls, Vector3 eye, float dt)
        {
            Root.SetPositionAndRotation(at, Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, yaw, 0f));
            float push = dt > 0f ? (speed - _speed) / dt : 0f;
            _speed = speed;
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(-push * .75f, -1.4f, 1.8f), 1f - Mathf.Exp(-4f * dt));
            // The street is not as smooth as it looks, and an old engine shakes whatever stands on it.
            _sway = .35f * Mathf.Sin(metres * .9f) * Mathf.Clamp01(speed / 4f) + .06f * Mathf.Sin(Time.time * 34f) * (1f - Mathf.Clamp01(speed / 3f));
            _body.localRotation = Quaternion.Euler(_pitch, 0f, _sway);
            _blink += dt;
            bool blinks = metres < 15f && Mathf.Repeat(_blink, BlinkSeconds * 2f) < BlinkSeconds;
            if (_blinker.activeSelf != blinks) _blinker.SetActive(blinks);
            _lights.Show(true, push < -.4f || speed < .3f && !pulls, Goes, metres - _metres);
            _metres = metres;
            Dark();
            if (Time.time < _nextSmoke) return;
            _nextSmoke = Time.time + (pulls ? .3f : .6f);
            WorldEffects.Smoke(Root.TransformPoint(new Vector3(-.8f, .42f, -3.7f)), eye, pulls ? .75f : .5f);
        }

        // Where the driver changes up (m/s).
        private static readonly float[] Gears = { 0f, 2.6f, 5.4f, 8.6f, 14f };

        /// <summary>The engine: idling at the kerb, then up through the gears.</summary>
        internal void Sound(AudioDirector audio, float speed, bool pulls)
        {
            if (audio == null) return;
            if (_engine == null)
            {
                _engine = audio.Hold(SoundCatalogue.EngineLoop("six", 0, true), Root, new Vector3(0f, 1.2f, -2.4f), 0f, false, 90f);
                if (_engine == null) return;
                _engine.Fade = .9f;
                _engine.Doppler = .5f;
            }
            int gear = 1;
            while (gear < Gears.Length - 1 && speed >= Gears[gear]) gear++;
            float turns = speed < .05f ? 0f : Mathf.Lerp(gear == 1 ? .1f : .4f, 1f, Mathf.InverseLerp(Gears[gear - 1], Gears[gear], speed));
            _engine.Wanted = pulls ? .95f : .6f;
            _engine.Pitch = Mathf.MoveTowards(_engine.Pitch, .56f + .42f * turns, Time.unscaledDeltaTime * 1.1f);
        }

        internal void Silence(AudioDirector audio)
        {
            if (audio != null) audio.Drop(ref _engine, .2f);
        }
    }
}
