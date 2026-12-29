using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What stands at an evacuation post besides its fixtures: the sign over the table, a floodlight, and while it is open the
    /// bus, the two at the table and the people who wait, who step out of the way of a car. The sign and the lamp stay when they
    /// have gone, and they go when nobody looks. Only the post the survivor is near is built.
    /// </summary>
    internal sealed class EvacuationViews : MonoBehaviour
    {
        private const float Shown = 240f, Dropped = 280f, PeopleShown = 75f, LampReach = 90f, ShadowsReach = 35f;

        /// <summary>Metres from the post within which cars are watched, and how long people wait beside one before they go back (seconds).</summary>
        private const float CarsWatched = 120f, WaitAside = 1f;

        /// <summary>One of them, with their place and where they have stepped to, both from the middle of the post.</summary>
        private sealed class Person
        {
            public HumanoidRig Rig;
            public Transform Body;
            public Vector3 Home, Aside;
            public float Yaw, AsideUntil, Hurry, Speed;
        }

        private GameController _gc;
        private EvacuationPost _post;
        private Transform _root, _bus;
        private Mesh _board, _stand;
        private Renderer _plate;
        private Light _lamp;
        private readonly Light[] _signLamps = new Light[2];
        private GameObject _glow;
        private readonly List<Person> _people = new List<Person>();
        private readonly List<VehicleView> _cars = new List<VehicleView>();
        private float _look, _step;
        private bool _here, _aboard;

        /// <summary>Where they stand (from the middle of the post) and which way they face.</summary>
        private static readonly (float X, float Z, float Yaw)[] Places =
        {
            (-.35f, 3.1f, 0f), (1.5f, 3.2f, -14f), (-1.2f, 5.2f, 160f), (-1.9f, 6.1f, 150f), (-2.3f, 7.1f, 155f)
        };

        /// <summary>The first of them stand behind the table: the soldier and the volunteer.</summary>
        private const int Staff = 2;

        private static readonly int[] Variants = { 9, 6, 2, 4, 7 };

        // How far the lamps over the sign stand from its middle, and how they look down at it.
        private const float SignLampAside = 1.05f;
        private static readonly Quaternion SignLampTilt = Quaternion.Euler(40f, 0f, 0f);

        public void Initialize(GameController gc) => _gc = gc;

        internal Transform Root => _root;

        /// <summary>Whether the bus and its people are still at a post, though it may have closed.</summary>
        internal bool StillThere(EvacuationPost post) => _here && _post == post;

        /// <summary>Everybody who waited gets on, and the bus is no longer behind the tents. The two at the table stay.</summary>
        internal void Board(EvacuationPost post)
        {
            if (_post != post) return;
            _aboard = true;
            // At once: what is looked for in the streets now must not run into it.
            _bus.gameObject.SetActive(false);
            for (int i = _people.Count - 1; i >= Staff; i--)
            {
                if (_people[i].Body != null) Destroy(_people[i].Body.gameObject);
                _people.RemoveAt(i);
            }
        }

        private void OnDestroy() => Drop();

        private void LateUpdate()
        {
            if (_gc == null || !_gc.Running || _gc.Player == null) return;
            if (Time.time >= _look || Time.time < _look - 1f)
            {
                _look = Time.time + .4f;
                Choose();
            }
            if (_root == null) return;
            _root.position = _post.At.ToUnity();
            float far = Vector3.Distance(_root.position, _gc.CameraRig.Camera.transform.position);
            // The hour the post closes they are still there for whoever is looking: they are gone when the survivor looks again.
            _here = _gc.Session.StageOf(_post) == PostStage.Open || (_here && !_gc.Session.Asleep && _gc.Session.PostInView(_post));
            // They are aboard for as long as the survivor is.
            if (_aboard && _gc.Session.LeftFrom == null) _aboard = false;
            bool waits = _here && !_aboard;
            if (_bus.gameObject.activeSelf != waits) _bus.gameObject.SetActive(waits);
            bool lit = _here && CityLights.Night > .05f;
            if (_glow.activeSelf != lit) _glow.SetActive(lit);
            bool near = lit && far < LampReach;
            if (_lamp.enabled != near)
            {
                _lamp.enabled = near;
                foreach (Light l in _signLamps) l.enabled = near;
            }
            // Who stands in this light and throws no shadow looks pasted on the grass (one shadow more, as for the nearest fire).
            LightShadows cast = near && far < ShadowsReach && QualitySettings.GetQualityLevel() >= 2 ? LightShadows.Soft : LightShadows.None;
            if (_lamp.shadows != cast)
            {
                _lamp.shadows = cast;
                // The board hangs before the lamp: its shadow would lie on the faces of those who wait.
                _plate.shadowCastingMode = cast == LightShadows.None ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            People(_here && far < PeopleShown);
        }

        private void Choose()
        {
            Vec3 me = _gc.Session.Player.Position;
            if (_post != null && (Vec3.DistanceXZ(_post.At, me) > Dropped || !Stands(_post))) Drop();
            _cars.Clear();
            if (_post != null)
            {
                foreach (VehicleView car in _gc.Sync.Vehicles)
                    if (car != null && (car.transform.position - _root.position).sqrMagnitude < CarsWatched * CarsWatched) _cars.Add(car);
                return;
            }
            foreach (EvacuationPost post in _gc.Session.EvacuationPosts)
                if (Vec3.DistanceXZ(post.At, me) < Shown && Stands(post))
                {
                    Make(post);
                    return;
                }
        }

        private bool Stands(EvacuationPost post) => _gc.Session.World.Evacuation.Built.ContainsKey(post.Name);

        private void Drop()
        {
            _people.Clear();
            if (_root != null) Destroy(_root.gameObject);
            if (_board != null) Destroy(_board);
            if (_stand != null) Destroy(_stand);
            _root = null;
            _post = null;
            _here = _aboard = false;
        }

        private void Make(EvacuationPost post)
        {
            _post = post;
            _root = new GameObject("Evacuation post").transform;
            _root.SetParent(transform, false);
            _root.SetPositionAndRotation(post.At.ToUnity(), Quaternion.Euler(0f, post.Yaw, 0f));

            // A painted board on two posts over the table.
            float ground = Ground(0f, 3.4f);
            var plate = new MeshBuilder { Color = new Color(.05f, .11f, .06f) };
            plate.Box(new Vector3(0f, ground + 2.55f, 3.4f), new Vector3(4.2f, .72f, .05f), null, .01f);
            var b = new MeshBuilder { Color = new Color(.16f, .16f, .15f) };
            for (int side = -1; side <= 1; side += 2) b.Box(new Vector3(side * 2.02f, ground + 1.4f, 3.36f), new Vector3(.07f, 3f, .07f), null, .008f);
            // The mast of the floodlight.
            float mast = Ground(3.3f, 2.2f);
            b.Cylinder(new Vector3(3.3f, mast - .1f, 2.2f), new Vector3(3.3f, mast + 3.7f, 2.2f), .045f, .035f, 8);
            b.Box(new Vector3(3.3f, mast + 3.75f, 2.3f), new Vector3(.6f, .3f, .16f), Quaternion.Euler(24f, 0f, 0f), .02f);
            // Two lamps on arms before the board: the floodlight stands behind its face.
            for (int side = -1; side <= 1; side += 2)
            {
                var head = new Vector3(side * SignLampAside, ground + 3.32f, 4.12f);
                b.Cylinder(new Vector3(head.x, ground + 2.86f, 3.38f), new Vector3(head.x, head.y + .06f, 4.06f), .014f, .014f, 6);
                b.Box(head, new Vector3(.2f, .07f, .12f), SignLampTilt, .012f);
            }
            const string title = "EVACUATION POST";
            PlanBuilder.Lettering(plate, title, new Vector3(0f, ground + 2.55f, 3.43f), Vector3.forward, SignLetters.Fit(title, 3.7f, .38f), new Color(.82f, .8f, .68f));
            _board = plate.Build("Evacuation board");
            _stand = b.Build("Evacuation board's stand");
            Material painted = MaterialLibrary.Surface(Surface.PaintedMetal, Color.white, .3f, .1f);
            _plate = Shapes.Mesh(_root, "Board", _board, painted, Vector3.zero).GetComponent<Renderer>();
            Shapes.Mesh(_root, "Stand", _stand, painted, Vector3.zero);
            _glow = Shapes.Mesh(_root, "Lamp glass", MeshFactory.Box(new Vector3(.52f, .22f, .02f), .004f), CityLights.CarLamp, new Vector3(3.3f, mast + 3.72f, 2.395f), Quaternion.Euler(24f, 0f, 0f), false);
            for (int i = 0; i < _signLamps.Length; i++)
            {
                var head = new Vector3((i * 2 - 1) * SignLampAside, ground + 3.32f, 4.12f);
                Shapes.Mesh(_root, "Sign lamp glass", MeshFactory.Box(new Vector3(.16f, .012f, .09f), .003f), CityLights.CarLamp, head + SignLampTilt * new Vector3(0f, -.037f, 0f), SignLampTilt, false).transform.SetParent(_glow.transform, true);
                Light l = _signLamps[i] = new GameObject("Sign lamp").AddComponent<Light>();
                l.transform.SetParent(_root, false);
                l.transform.localPosition = head + SignLampTilt * new Vector3(0f, -.05f, 0f);
                l.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -.8f, -.68f));
                l.type = LightType.Spot;
                l.spotAngle = 124f;
                l.innerSpotAngle = 60f;
                l.range = 3.5f;
                l.intensity = 1.6f;
                l.color = new Color(1f, .95f, .84f);
                l.shadows = LightShadows.None;
                l.enabled = false;
            }
            _glow.SetActive(false);
            _lamp = new GameObject("Floodlight").AddComponent<Light>();
            _lamp.transform.SetParent(_root, false);
            _lamp.transform.localPosition = new Vector3(3.3f, mast + 3.7f, 2.5f);
            _lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(-2.6f, -3.1f, 2.4f));
            _lamp.type = LightType.Spot;
            _lamp.spotAngle = 118f;
            _lamp.innerSpotAngle = 70f;
            _lamp.range = 17f;
            _lamp.intensity = 34f;
            _lamp.color = new Color(1f, .95f, .84f);
            _lamp.shadows = LightShadows.None;
            _lamp.enabled = false;

            _bus = EvacuationBus.Waiting(_root).Root;
            _bus.localPosition = new Vector3(0f, Ground(0f, -5.4f), -5.4f);
            // Its door is on the right: towards the post.
            _bus.localRotation = Quaternion.Euler(0f, -90f, 0f);
            _bus.gameObject.SetActive(false);
        }

        /// <summary>The height of the ground at a point of the post, above its middle.</summary>
        private float Ground(float x, float z)
        {
            Vec3 p = _post.At + WorldGenerator.Rotate(new Vec3(x, 0f, z), _post.Yaw);
            return _gc.Session.World.Layout.Ground(p.X, p.Z).Y - _post.At.Y;
        }

        /// <summary>One body per frame at the most, and a lazy idle fifteen times a second while nobody has to move.</summary>
        private void People(bool shown)
        {
            if (!shown)
            {
                if (_people.Count == 0) return;
                foreach (Person p in _people)
                    if (p.Body != null) Destroy(p.Body.gameObject);
                _people.Clear();
                return;
            }
            if (_people.Count < (_aboard ? Staff : Places.Length))
            {
                int i = _people.Count;
                (float x, float z, float yaw) = Places[i];
                var body = new GameObject(i == 0 ? "Soldier" : i == 1 ? "Volunteer" : "Evacuee") { layer = Layers.Character };
                body.transform.SetParent(_root, false);
                body.transform.localPosition = new Vector3(x, Ground(x, z), z);
                body.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                HumanoidRig rig = HumanoidRig.Create(body.transform, Look(i), false);
                Shapes.SetLayerRecursive(body, Layers.Character);
                var hull = body.AddComponent<CapsuleCollider>();
                hull.radius = .28f;
                hull.height = 1.75f;
                hull.center = Vector3.up * .9f;
                // They step aside themselves, and never push a car that stops beside them.
                hull.excludeLayers = Layers.Mask(Layers.Vehicle);
                _people.Add(new Person { Rig = rig, Body = body.transform, Home = body.transform.localPosition, Yaw = yaw });
            }
            float dt = Time.deltaTime;
            bool moving = false;
            foreach (Person p in _people) moving |= Walk(p, dt);
            _step += dt;
            if (!moving && _step < 1f / 15f) return;
            foreach (Person p in _people) p.Rig.Animate(p.Speed, false, true, _step);
            _step = 0f;
        }

        /// <summary>
        /// Out of the way of a car while there is time, and back to their place when it has passed. False when they stand still.
        /// </summary>
        private bool Walk(Person p, float dt)
        {
            Vector3 at = p.Body.localPosition;
            p.Speed = 0f;
            if (dt <= 0f || (_cars.Count == 0 && at == p.Home && p.Body.localRotation == Quaternion.Euler(0f, p.Yaw, 0f))) return false;
            if (InTheWay(p.Home, p) || InTheWay(at, p)) p.AsideUntil = Time.time + WaitAside;
            bool aside = Time.time < p.AsideUntil;
            Vector3 to = Vector3.MoveTowards(at, aside ? p.Aside : p.Home, (aside ? p.Hurry : StreetPerson.WalkSpeed) * dt);
            // A car that has stopped between them and their place is not walked through.
            if (!aside && to != at && InTheWay(to, null)) to = at;
            Vector3 way = new Vector3(to.x - at.x, 0f, to.z - at.z);
            if (way.sqrMagnitude > 1e-8f)
            {
                p.Speed = way.magnitude / dt;
                to.y = Ground(to.x, to.z);
                p.Body.localPosition = to;
            }
            else way = to == p.Home ? Quaternion.Euler(0f, p.Yaw, 0f) * Vector3.forward : new Vector3(p.Home.x - at.x, 0f, p.Home.z - at.z);
            if (way.sqrMagnitude > 1e-8f) p.Body.localRotation = Quaternion.RotateTowards(p.Body.localRotation, Quaternion.LookRotation(way), 540f * dt);
            return p.Speed > 0f;
        }

        /// <summary>
        /// Whether a car stands at a place or is on its way there; <paramref name="p"/>, if anybody is given, then learns where to
        /// go, on the side they are on unless something solid is in the way.
        /// </summary>
        private bool InTheWay(Vector3 place, Person p)
        {
            Vector3 world = _root.TransformPoint(place);
            foreach (VehicleView car in _cars)
            {
                if (car == null) continue;
                Vector3 middle = car.transform.position, from = world - middle, ahead = car.transform.forward;
                if (Mathf.Abs(from.y) > 3f) continue;
                float speed = car.ForwardSpeed, halfWidth = car.Def.SizeX * .5f, halfLength = car.Def.SizeZ * .5f;
                ahead.y = 0f;
                ahead = ahead.normalized * (speed < 0f ? -1f : 1f);
                speed = Mathf.Abs(speed);
                var right = new Vector3(ahead.z, 0f, -ahead.x);
                float side = Vector3.Dot(from, right);
                if (!ImpactRules.InItsWay(side, Vector3.Dot(from, ahead), speed, halfWidth, halfLength, car.HornSounding)) continue;
                if (p == null) return true;
                Vector3 body = p.Body.position, off = body - middle;
                float now = Vector3.Dot(off, right);
                Vector3 To(bool left) => world + right * (ImpactRules.Aside(side, left, halfWidth) - side);
                bool toLeft = now < 0f;
                if (Walled(body, To(toLeft)) && !Walled(body, To(!toLeft))) toLeft = !toLeft;
                p.Aside = _root.InverseTransformPoint(To(toLeft));
                p.Aside.y = Ground(p.Aside.x, p.Aside.z);
                // On its bumper already, they are quicker than it is.
                p.Hurry = ImpactRules.InItsWay(now, Vector3.Dot(off, ahead), 0f, halfWidth, halfLength, false) ? Mathf.Max(StreetPerson.RunSpeed, speed * 1.3f) : StreetPerson.RunSpeed;
                return true;
            }
            return false;
        }

        private static bool Walled(Vector3 from, Vector3 to) =>
            Physics.Linecast(from + Vector3.up * .5f, to + Vector3.up * .5f, Layers.SolidMask & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore);

        /// <summary>
        /// A soldier in camouflage with helmet and vest and a volunteer in a safety vest behind the table; before it people of the
        /// town, no two alike.
        /// </summary>
        private static HumanoidRig.Palette Look(int i)
        {
            // The number picks the body and, by its remainder, the tint of the clothes (CharacterModels).
            int variant = Variants[i];
            HumanoidRig.Palette p = ColonistView.PaletteFor(variant % 3);
            p.Variant = variant;
            p.Female = i == 1 || i == 3;
            p.Satchel = p.Backpack = p.Bandana = false;
            if (i >= Staff) return p;
            p.Kind = i == 0 ? HumanoidRig.BodyKind.Guard : HumanoidRig.BodyKind.Aid;
            p.Model = i == 0 ? BodyCast.Soldier : BodyCast.Volunteer;
            // What the sculpted bodies wear where the models are missing.
            p.Shirt = i == 0 ? new Color(.27f, .32f, .2f) : new Color(.9f, .36f, .08f);
            if (i == 0) p.Pants = p.Shirt;
            p.Outfit = i == 0 ? HumanoidRig.Outfit.FieldJacket : HumanoidRig.Outfit.Vest;
            return p;
        }
    }
}
