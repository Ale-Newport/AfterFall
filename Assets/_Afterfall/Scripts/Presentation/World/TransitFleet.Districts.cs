using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;
using District = Afterfall.Domain.World.StreetTraffic.District;

namespace Afterfall.Presentation
{
    public sealed partial class TransitFleet
    {
        private readonly Dictionary<District, Intersection> _streets = new Dictionary<District, Intersection>();
        private readonly Dictionary<StreetTraffic.Car, VehicleView.Commuter> _drivers = new Dictionary<StreetTraffic.Car, VehicleView.Commuter>();
        private readonly List<District> _leave = new List<District>();
        private readonly List<StreetTraffic.Car> _departures = new List<StreetTraffic.Car>();
        internal bool HasCrossing(District area) => _streets.TryGetValue(area, out var view) && view.Walker != null;
        internal StreetPedestrian WalkerAt(District area) => HasCrossing(area) ? _streets[area].Walker.GetComponent<StreetPedestrian>() : null;
        internal Transform LocalBody(StreetTraffic.Car car) => _drivers.TryGetValue(car, out var view) ? view.Root : null;

        private void ReleaseDistricts()
        {
            foreach (var item in _streets.Values) item.Release();
        }

        // Only construct one new street assembly or pedestrian per frame. Separate
        // entry and retirement radii avoid rebuilding a crossing at the view boundary.
        private void DistrictViews(double now)
        {
            StreetTraffic traffic = _game.Session.Traffic;
            Vec3 eye = _game.Session.Player.Position;
            var layout = _game.Session.World.Layout;
            SignalLenses.Follow(SkyRig.Exposure);
            _leave.Clear();
            _departures.Clear();
            District add = null;
            float closest = 186;
            foreach (var item in _streets)
            {
                if (Vec3.DistanceXZ(eye, item.Key.A) > 222) _leave.Add(item.Key);
                else item.Value.Show(layout, now, eye.ToUnity(), Doors, _game.Blood);
            }
            foreach (var area in _leave)
            {
                _streets[area].Release();
                _streets.Remove(area);
            }
            foreach (var area in traffic.Nearby)
            {
                float distance = Vec3.DistanceXZ(area.A, eye);
                if (distance < closest && (!_streets.TryGetValue(area, out var view) || (distance < 110 && area.Shown && view.Walker == null)))
                {
                    add = area;
                    closest = distance;
                }
            }
            if (add != null)
            {
                if (_streets.TryGetValue(add, out var other)) other.AddWalker();
                else _streets[add] = new Intersection(transform, layout, add);
                _streets[add].Show(layout, now, eye.ToUnity(), Doors, _game.Blood);
            }

            StreetTraffic.Car arrival = null;
            closest = 174;
            foreach (var car in traffic.NearbyCars)
            {
                float distance = Vec3.DistanceXZ(car.Vehicle.Position, eye);
                if (distance < closest && !_drivers.ContainsKey(car)) { closest = distance; arrival = car; }
            }
            if (arrival != null && add == null)
            {
                var car = new VehicleView.Commuter(transform, arrival, _game.Session.Content.Vehicle(arrival.Vehicle.DefId));
                car.Root.gameObject.AddComponent<TrafficDriver>().Car = arrival;
                _drivers.Add(arrival, car);
            }
            foreach (var pair in _drivers)
            {
                float d = Vec3.DistanceXZ(pair.Key.Vehicle.Position, eye);
                if (pair.Value.Root == null || d > 212 || !pair.Key.OnDuty) _departures.Add(pair.Key);
                else pair.Value.Pose(pair.Key, d * d);
            }
            foreach (var key in _departures)
            {
                if (_drivers[key].Root != null) Destroy(_drivers[key].Root.gameObject);
                _drivers.Remove(key);
            }
        }

        // A single mesh for the poles and housings (StreetViews draws the markings). The four
        // emissive inserts (two groups of traffic lights, a diamond to walk and a bar to wait)
        // can change independently without rebuilding it.
        private sealed partial class Intersection
        {
            private readonly District _area;
            private readonly Transform _root;
            private readonly MeshRenderer[] _lamps = new MeshRenderer[4];
            private readonly Mesh[] _owned = new Mesh[5];
            private readonly Glint[] _glints; // the heads for the cars, on wet asphalt
            public Transform Walker { get; private set; }
            private HumanoidRig _rig;
            private int _primary = -1, _secondary = -1, _walk = -1;
            private float _progress = -1, _idle;

            /// <summary>The most a walker is moved in a second (m): a little more than they walk, also in a curve round a body.</summary>
            private const float Sidle = 3.2f;
            private bool _visible, _sidles;
            private readonly Quaternion _out, _back;

            internal Intersection(Transform parent, WorldLayout layout, District area)
            {
                _area = area;
                _root = new GameObject("Crossing " + area.Key).transform;
                _root.SetParent(parent, false);
                var paint = new MeshBuilder();
                var lights = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder(), new MeshBuilder() };
                Vector3 Ground(Vec3 p) => new Vector3(p.X - area.A.X, layout.HeightAt(p.X, p.Z), p.Z - area.A.Z);
                var metal = new Color(.072f, .085f, .081f);
                _glints = new Glint[area.Heads.Length];
                for (int i = 0; i < _glints.Length; i++)
                {
                    WetMirrors.Others.Add(_glints[i] = new Glint { Facing = Quaternion.Euler(0, area.Heads[i].Heading, 0) * Vector3.forward });
                }
                foreach (var head in area.Heads)
                {
                    var facing = Quaternion.Euler(0, head.Heading, 0);
                    var pos = Ground(head.Pole);
                    var frame = Matrix4x4.TRS(pos, facing, Vector3.one);
                    paint.Matrix = frame;
                    paint.Color = metal;
                    paint.Cylinder(Vector3.down * .26f, Vector3.up * 3.94f, .11f, .071f, 8);
                    paint.Cylinder(Vector3.down * .22f, Vector3.up * .32f, .19f, .16f, 8);
                    paint.Color = new Color(.46f, .245f, .063f);
                    paint.Box(new Vector3(0, 3.24f, .18f), new Vector3(.58f, 1.48f, .39f), bevel: .045f);
                    paint.Color = new Color(.031f, .037f, .036f);
                    paint.Box(new Vector3(0, 3.24f, .39f), new Vector3(.51f, 1.39f, .055f));
                    for (int j = -1; j <= 1; j++)
                    {
                        Vector3 lens = new Vector3(0, 3.24f + j * .43f, .42f);
                        paint.Cylinder(lens, lens + Vector3.forward * .026f, .167f, .167f, 10);
                        paint.Box(lens + new Vector3(0, .185f, .07f), new Vector3(.415f, .033f, .23f));
                    }
                    var disc = lights[head.Phase];
                    disc.Matrix = frame;
                    disc.Cylinder(new Vector3(0, 3.24f, .448f), new Vector3(0, 3.24f, .48f), .152f, .152f, 12);
                }
                Vector3 a = Ground(area.A), b = Ground(area.B);
                var axis = b - a;
                axis.y = 0;
                _out = Quaternion.LookRotation(axis);
                _back = Quaternion.LookRotation(-axis);
                for (int j = 0; j < 2 && area.WalkPosted; j++)
                {
                    var frame = Matrix4x4.TRS(j == 0 ? a : b, Quaternion.LookRotation(j == 0 ? axis : -axis), Vector3.one);
                    // Let into the pavement and lying as it slopes: whoever waits stands on it, not in it. Its top is just above what is painted there.
                    Vec3 stand = j == 0 ? area.A : area.B;
                    paint.Matrix = Matrix4x4.TRS(j == 0 ? a : b, Quaternion.FromToRotation(Vector3.up, StreetMesher.Up(layout, stand.X, stand.Z)) * (j == 0 ? _out : _back), Vector3.one);
                    paint.Color = new Color(.37f, .34f, .27f);
                    paint.Box(new Vector3(0, -.025f, -.11f), new Vector3(1.75f, .086f, 1.08f));
                    paint.Color = new Color(.7f, .49f, .175f);
                    paint.Box(new Vector3(0, .01f, .2f), new Vector3(1.42f, .028f, .4f));
                    paint.Matrix = lights[2].Matrix = lights[3].Matrix = frame;
                    paint.Color = metal;
                    const float post = District.WalkPostAside;
                    paint.Cylinder(new Vector3(post, -.21f, 0), new Vector3(post, 2.17f, 0), .074f, .055f, 8);
                    paint.Box(new Vector3(post, 2.04f, .11f), new Vector3(.44f, .51f, .23f), bevel: .027f);
                    // The shapes of the central junction (JunctionLights): nobody has to tell red from green.
                    lights[2].Box(new Vector3(post, 2.04f, .24f), new Vector3(.21f, .21f, .035f), Quaternion.Euler(0, 0, 45));
                    lights[3].Box(new Vector3(post, 2.04f, .24f), new Vector3(.315f, .105f, .035f));
                }
                if (paint.VertexCount == 0) return; // no lights here
                _owned[4] = paint.Build("Signal posts");
                paint.Recycle();
                Shapes.Mesh(_root, "Intersection", _owned[4], MaterialLibrary.Surface(Surface.PaintedMetal, Color.white, .35f, .3f), Vector3.zero);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].VertexCount == 0) continue;
                    _owned[i] = lights[i].Build("Signal lenses");
                    lights[i].Recycle();
                    _lamps[i] = Shapes.Mesh(_root, "Aspects", _owned[i], SignalLenses.Of(i == 2 ? 2 : 0), Vector3.zero, null, false).GetComponent<MeshRenderer>();
                }
            }

            internal void AddWalker()
            {
                Walker = new GameObject("Local pedestrian").transform;
                Walker.SetParent(_root, false);
                _rig = HumanoidRig.Create(Walker, ColonistView.PaletteFor(_area.Panic != null ? PersonLook.Read(_area.Panic.Look) : _area.Outfit), false);
                Shapes.SetLayerRecursive(Walker.gameObject, Layers.Character);
                Walker.gameObject.AddComponent<StreetPedestrian>().Initialize(_area);
            }

            internal void Show(WorldLayout layout, double now, Vector3 playerPosition, StreetDoors doors, BloodEffects blood)
            {
                Vector3 origin = _area.A.ToUnity();
                if (_root.position != origin) _root.position = origin;
                double time = now + _area.Offset;
                bool power = CityLights.Power(new Vector3(_area.A.X, _area.A.Y, _area.A.Z)) > 0.5f;
                for (int i = 0; i < 2; i++)
                {
                    if (_lamps[i] == null) continue;
                    if (_lamps[i].enabled != power) _lamps[i].enabled = power;
                    int phase = (int)NorthbridgeJunction.Signal(i, time);
                    if (i == 0 ? phase == _primary : phase == _secondary) continue;
                    if (i == 0) _primary = phase;
                    else _secondary = phase;
                    _lamps[i].transform.localPosition = Vector3.up * ((1 - phase) * .43f);
                    _lamps[i].sharedMaterial = SignalLenses.Of(phase);
                }
                for (int i = 0; i < _glints.Length; i++)
                {
                    var head = _area.Heads[i];
                    int phase = head.Phase == 0 ? _primary : _secondary;
                    _glints[i].Light = power && head.Phase < 2 ? JunctionLights.Shine[phase] : Color.clear;
                    _glints[i].World = new Vector3(head.Pole.X, layout.HeightAt(head.Pole.X, head.Pole.Z) + 3.24f + (1 - phase) * .43f, head.Pole.Z) + _glints[i].Facing * .5f;
                }
                bool visible = power && (!NorthbridgeJunction.Clearing(time) || time % 1 < .62);
                int walk = _area.WalkLit ? 1 : 0;
                if (_lamps[2] != null && (_visible != visible || _walk != walk))
                {
                    _visible = visible;
                    _walk = walk;
                    _lamps[2].enabled = visible && walk == 1;
                    _lamps[3].enabled = visible && walk == 0;
                }
                if (Walker == null) return;
                if (!_area.HasPedestrian || (_area.Taken && _area.Panic == null))
                {
                    _way?.Drop();
                    Destroy(Walker.gameObject);
                    Walker = null;
                    _rig = null;
                    _way = null;
                    return;
                }
                if (ShowPanic(layout, origin, doors, blood)) return;
                if (_area.Progress != _progress || _sidles)
                {
                    Vec3 p = _area.Position;
                    Vector3 was = Walker.localPosition, to = layout.Ground(p.X, p.Z).ToUnity() - origin;
                    // A body laid down or dragged away beside them moves their way over at once: they step there and do not jump.
                    Vector3 next = _progress >= 0f && (to - was).sqrMagnitude < 9f ? Vector3.MoveTowards(was, to, Sidle * Time.deltaTime) : to;
                    _sidles = next != to;
                    // They face the way they go, round a body too; into view they come facing along the crossing.
                    Turn(_progress < 0f ? 360f : 420f * Time.deltaTime, _progress < 0f ? Vector3.zero : next - was);
                    Walker.localPosition = next;
                    _progress = _area.Progress;
                }
                bool looking = _area.Looking(now);
                if (looking) Turn(220f * Time.deltaTime, _area.LooksAt.ToUnity() - Walker.position);
                else if (!_area.Walking)
                {
                    Quaternion facing = _area.Returning ? _back : _out;
                    if (_area.Talking(now))
                    {
                        Vector3 toPlayer = playerPosition - Walker.position;
                        toPlayer.y = 0;
                        if (toPlayer.sqrMagnitude > .01f && toPlayer.sqrMagnitude < 25) facing = Quaternion.LookRotation(toPlayer);
                    }
                    if (Quaternion.Angle(Walker.localRotation, facing) > .05f)
                        Walker.localRotation = Quaternion.RotateTowards(Walker.localRotation, facing, 320 * Time.deltaTime);
                }
                _idle += Time.deltaTime;
                bool walks = (_area.Walking && !looking) || _sidles;
                if (!walks && _idle < 1f / 15) return;
                _rig.Animate(walks ? 1.76f : 0, false, true, _idle);
                _idle = 0;
            }

            /// <summary>Turns the walker by at most <paramref name="degrees"/> to face <paramref name="along"/>, or along the crossing where that is no way at all.</summary>
            private void Turn(float degrees, Vector3 along)
            {
                along.y = 0f;
                Quaternion facing = along.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(along) : _area.Returning ? _back : _out;
                Walker.localRotation = Quaternion.RotateTowards(Walker.localRotation, facing, degrees);
            }

            internal void Release()
            {
                _way?.Drop();
                foreach (Glint g in _glints) WetMirrors.Others.Remove(g);
                foreach (var mesh in _owned) if (mesh != null) Destroy(mesh);
                if (_root != null) Destroy(_root.gameObject);
            }
        }
    }
}
