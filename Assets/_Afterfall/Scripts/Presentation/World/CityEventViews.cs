using System.Collections.Generic;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What can be seen of the events in the city (<see cref="CityEvent"/>): the helicopter and its searchlight, the emergency
    /// vehicles, a transformer's flash, houses on fire. Everything is read from the world's state each frame, so it is there
    /// after loading a game too. Nothing is made before its first event.
    /// </summary>
    [DefaultExecutionOrder(205)] // after the camera has moved
    internal sealed partial class CityEventViews : MonoBehaviour
    {
        /// <summary>How near an emergency vehicle has its own light on the street (m).</summary>
        private const float FlashReach = 70f;

        private GameController _gc;

        // The helicopter.
        private Transform _craft, _rotor;
        private Light _beam;
        private GameObject _noseLamp;
        private Vector3 _aim;

        // The emergency vehicles.
        private readonly List<Siren> _sirens = new List<Siren>();
        private Material _brakes, _red, _blue;

        // The transformer.
        private Light _flash;
        private float _flashAt = -10f;
        private Vector3 _flashWorld;

        // The smoke over the places that have fallen.
        private FallenSky _sky;

        internal int Columns => _sky?.Columns ?? 0;

        private sealed class Siren
        {
            public VehicleView.Commuter View;
            public GameObject Red, Blue;
            public Light Lamp;
        }

        public void Initialize(GameController gc) => _gc = gc;

        /// <summary>The helicopter's body while it is about, for the tour.</summary>
        internal Transform Craft => _craft != null && _craft.gameObject.activeSelf ? _craft : null;

        private void OnDestroy()
        {
            foreach (CityBlaze b in _blazes) b.Remove();
            _sky?.Remove();
            if (_brakes != null) Destroy(_brakes);
            if (_red != null) Destroy(_red);
            if (_blue != null) Destroy(_blue);
        }

        private void LateUpdate()
        {
            if (_gc == null || !_gc.Running || _gc.CameraRig == null || _gc.CameraRig.Camera == null) return;
            Vector3 eye = _gc.CameraRig.Camera.transform.position;
            CityEvent e = _gc.Session.World.CityEvents.Active;
            double now = _gc.Session.Now;
            Helicopter(e != null && e.Kind == CityEventKind.Helicopter ? e : null, now, eye);
            Emergency(eye);
            Flash();
            Fires(now, eye);
            (_sky ??= new FallenSky(_gc, transform)).Update(now, eye);
        }

        // ------------------------------------------------------------------ the helicopter

        private void Helicopter(CityEvent e, double now, Vector3 eye)
        {
            if (e == null)
            {
                if (_craft != null && _craft.gameObject.activeSelf) _craft.gameObject.SetActive(false);
                return;
            }
            if (_craft == null) MakeHelicopter();
            if (!_craft.gameObject.activeSelf) _craft.gameObject.SetActive(true);
            Vector3 at = CityEventRules.Fly(e, now).ToUnity(), next = CityEventRules.Fly(e, now + .25).ToUnity(), after = CityEventRules.Fly(e, now + .5).ToUnity();
            Vector3 way = next - at, turn = after - next - way;
            float speed = way.magnitude * 4f;
            Quaternion heading = Quaternion.LookRotation(new Vector3(way.x, 0f, way.z).normalized, Vector3.up);
            // Nose down with speed, and into the turn.
            float bank = Mathf.Clamp(Vector3.Dot(turn, heading * Vector3.right) * 16f * 5f, -26f, 26f);
            _craft.SetPositionAndRotation(at, heading * Quaternion.Euler(Mathf.Min(16f, speed * .28f), 0f, -bank));
            _rotor.localRotation = Quaternion.Euler(0f, (float)(now * 1180 % 360), 0f);
            bool night = CityLights.Night > .1f;
            if (_beam.enabled != night) _beam.enabled = night;
            if (_noseLamp.activeSelf != night) _noseLamp.SetActive(night);
            if (!night) return;
            // The searchlight walks along the streets below.
            Vector3 ground = CityEventRules.Beneath(e, now).ToUnity();
            float t = (float)(now % 1000);
            _aim = ground + new Vector3(Mathf.Sin(t * .31f), 0f, Mathf.Cos(t * .23f)) * 38f;
            _beam.transform.rotation = Quaternion.LookRotation(_aim - _beam.transform.position);
            _beam.intensity = 900f * CityLights.Night;
        }

        private void MakeHelicopter()
        {
            _craft = new GameObject("Search helicopter").transform;
            _craft.SetParent(transform, false);
            _rotor = PropBuilder.ServiceVehicle(_craft, "Air");
            // It flies over the roofs: nothing ever stands on it.
            if (_craft.TryGetComponent(out Collider hull)) hull.enabled = false;
            var lamp = new GameObject("Searchlight");
            lamp.transform.SetParent(_craft, false);
            lamp.transform.localPosition = new Vector3(0f, .55f, 1.7f);
            _beam = lamp.AddComponent<Light>();
            _beam.type = LightType.Spot;
            _beam.range = 190f;
            _beam.spotAngle = 13f;
            _beam.innerSpotAngle = 8f;
            _beam.color = new Color(.86f, .93f, 1f);
            _beam.shadows = LightShadows.None;
            _beam.enabled = false;
            _noseLamp = Shapes.Mesh(_craft, "Lamp", MeshFactory.Box(new Vector3(.34f, .3f, .2f), .06f), CityLights.CarLamp, new Vector3(0f, .55f, 1.75f), null, false);
            _noseLamp.SetActive(false);
        }

        // ------------------------------------------------------------------ the emergency vehicles

        private void Emergency(Vector3 eye)
        {
            IReadOnlyList<StreetTraffic.Car> cars = _gc.Session.Traffic.Sirens;
            if (cars.Count != _sirens.Count || (cars.Count > 0 && _sirens[0].View.Root.name != cars[0].Vehicle.SeedKey))
            {
                foreach (Siren old in _sirens) Destroy(old.View.Root.gameObject);
                _sirens.Clear();
                foreach (StreetTraffic.Car car in cars) _sirens.Add(MakeSiren(car));
            }
            bool red = Mathf.Repeat(Time.time, .5f) < .25f;
            for (int i = 0; i < _sirens.Count; i++)
            {
                Siren s = _sirens[i];
                float d = Vector3.Distance(cars[i].Vehicle.Position.ToUnity(), eye);
                if (d > 260f)
                {
                    if (s.View.Root.gameObject.activeSelf) s.View.Root.gameObject.SetActive(false);
                    continue;
                }
                s.View.Pose(cars[i], d * d);
                bool mine = red == (i % 2 == 0);
                if (s.Red.activeSelf != mine) s.Red.SetActive(mine);
                if (s.Blue.activeSelf == mine) s.Blue.SetActive(!mine);
                bool lit = d < FlashReach;
                if (s.Lamp.enabled != lit) s.Lamp.enabled = lit;
                if (lit) s.Lamp.color = mine ? new Color(1f, .1f, .07f) : new Color(.12f, .3f, 1f);
            }
        }

        private Siren MakeSiren(StreetTraffic.Car car)
        {
            if (_brakes == null)
            {
                _brakes = MaterialLibrary.EmissiveInstance(new Color(1f, .025f, .012f), new Color(2.6f, .05f, .01f));
                _red = MaterialLibrary.EmissiveInstance(new Color(1f, .05f, .03f), new Color(6f, .25f, .12f));
                _blue = MaterialLibrary.EmissiveInstance(new Color(.05f, .15f, 1f), new Color(.3f, 1.1f, 7f));
            }
            var def = _gc.Session.Content.Vehicle(car.Vehicle.DefId);
            var view = new VehicleView.Commuter(transform, car, def, _brakes, new Color(.86f, .87f, .88f));
            float roof = Roof(view.Root);
            // A blue band along each side, and the bar on the roof.
            Material blue = MaterialLibrary.Lit(new Color(.04f, .12f, .42f), .5f);
            for (int side = -1; side <= 1; side += 2)
                Shapes.Mesh(view.Root, "Band", MeshFactory.Box(new Vector3(.02f, .15f, def.SizeZ * .56f), .004f), blue, new Vector3(side * (def.SizeX * .5f - .012f), .7f, -.05f), null, false);
            if (_gc.Session.Content.Items.TryGet("lightbar", out ItemDefinition bar) && ItemModelMeshes.For(bar) is ItemModelMeshes.Built built)
            {
                var mount = new GameObject("Lightbar") { layer = Layers.Vehicle };
                mount.transform.SetParent(view.Root, false);
                mount.transform.localPosition = new Vector3(0f, roof - .01f, -.1f);
                mount.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
                mount.AddComponent<MeshRenderer>().sharedMaterials = built.Materials;
            }
            var lamp = new GameObject("Flash").AddComponent<Light>();
            lamp.transform.SetParent(view.Root, false);
            lamp.transform.localPosition = new Vector3(0f, roof + .5f, -.1f);
            lamp.type = LightType.Point;
            lamp.range = 15f;
            lamp.intensity = 9f;
            lamp.shadows = LightShadows.None;
            Mesh glass = MeshFactory.Box(new Vector3(.42f, .1f, .2f), .03f);
            return new Siren
            {
                View = view, Lamp = lamp,
                Red = Shapes.Mesh(view.Root, "Red", glass, _red, new Vector3(-.3f, roof + .07f, -.1f), null, false),
                Blue = Shapes.Mesh(view.Root, "Blue", glass, _blue, new Vector3(.3f, roof + .07f, -.1f), null, false)
            };
        }

        private static float Roof(Transform car)
        {
            Transform body = car.Find("Through traffic");
            return body != null && body.TryGetComponent(out MeshFilter f) && f.sharedMesh != null ? f.sharedMesh.bounds.max.y : 1.4f;
        }

        // ------------------------------------------------------------------ the transformer

        /// <summary>The flash and the sparks of a transformer going up, over the pavement at <paramref name="at"/>.</summary>
        internal void Blast(Vector3 at)
        {
            if (_flash == null)
            {
                _flash = new GameObject("Transformer flash").AddComponent<Light>();
                _flash.transform.SetParent(transform, false);
                _flash.type = LightType.Point;
                _flash.range = 45f;
                _flash.color = new Color(.62f, .82f, 1f);
                _flash.shadows = LightShadows.None;
            }
            _flashWorld = (at + Vector3.up * 6.5f).ToWorld();
            _flashAt = Time.time;
            Vector3 eye = _gc.CameraRig.Camera.transform.position;
            for (int i = 0; i < 4; i++) WorldEffects.Sparks(at + Vector3.up * (6.2f + .3f * i), eye);
            WorldEffects.Smoke(at + Vector3.up * 6.5f, eye, 3f);
        }

        private void Flash()
        {
            if (_flash == null) return;
            float t = Time.time - _flashAt;
            bool on = t < 1.6f;
            if (_flash.enabled != on) _flash.enabled = on;
            if (!on) return;
            _flash.transform.position = Conversions.FromWorld(_flashWorld);
            // Arcs first, then the oil burns off.
            bool arc = t < .45f;
            _flash.color = arc ? new Color(.62f, .82f, 1f) : new Color(1f, .5f, .18f);
            _flash.intensity = arc ? (Mathf.Repeat(t, .09f) < .05f ? 120f : 15f) : 70f * Mathf.Exp(-(t - .45f) * 3.2f);
        }
    }
}
