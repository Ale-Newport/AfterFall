using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class VehicleView
    {
        // Local through traffic uses the same cached body, closed panels and wheels as the
        // parked fleet. On handover the normal wheel-collider VehicleView takes over.
        internal sealed class Commuter
        {
            internal readonly Transform Root;
            private readonly Transform[] _wheels = new Transform[4];
            private readonly VehicleMeshes _mesh;
            private readonly float _radius;
            private HumanoidRig _driver;
            private readonly GameObject _brakeLights, _distant, _lamps;
            private readonly VehicleDefinition _definition;
            private Transform _detail;
            private float _driverTime;

            internal Commuter(Transform parent, StreetTraffic.Car car, VehicleDefinition def, Material brakeMaterial, Color? coat = null)
            {
                var state = car.Vehicle;
                Root = new GameObject(state.SeedKey).transform;
                Root.SetParent(parent, false);
                Root.gameObject.layer = Layers.Vehicle;
                var body = Root.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var hull = Root.gameObject.AddComponent<BoxCollider>();
                hull.center = new Vector3(0, .83f, 0);
                hull.size = new Vector3(def.SizeX, 1.14f, def.SizeZ);
                var paint = Color.gray;
                if (def.Paints != null && def.Paints.Length > 0)
                    ColorUtility.TryParseHtmlString(def.Paints[state.Paint % def.Paints.Length], out paint);
                if (coat != null) paint = coat.Value;
                _radius = def.WheelRadius;
                _mesh = MeshFactory.Vehicle(def.Visual, paint, _radius);
                _brakeLights = new GameObject("Brake lights");
                _brakeLights.transform.SetParent(Root, false);
                bool pickup = state.DefId == "pickup";
                var glass = MeshFactory.Box(new Vector3(.227f, .12f, .012f), .004f);
                for (int s = -1; s <= 1; s += 2)
                    Shapes.Mesh(_brakeLights.transform, "Brake", glass, brakeMaterial,
                        new Vector3(s * .62f, pickup ? .86f : .79f, (pickup ? -2.3f : -2.25f) - .028f), null, false);
                _lamps = new GameObject("Lamps");
                _lamps.transform.SetParent(Root, false);
                Shapes.Mesh(_lamps.transform, "Lenses", MeshFactory.CarLamps(pickup), CityLights.CarLamp, Vector3.zero, null, false);
                Shapes.Mesh(_lamps.transform, "Glow", MeshFactory.CarGlow(pickup), CityLights.CarGlow, Vector3.zero, null, false);
                _lamps.SetActive(false);
                _definition = def;
                var shape = MeshFactory.DistantCar(_mesh, pickup, paint, _radius, def.WheelHalfTrack, def.WheelFrontZ, def.WheelRearZ);
                _distant = Shapes.Mesh(Root, "Through traffic", shape, PaintMat, Vector3.zero, null, false);
            }

            private void AddDetail()
            {
                var def = _definition;
                _detail = new GameObject("Car detail").transform;
                _detail.SetParent(Root, false);
                void Part(string name, Mesh mesh, Material mat, Vector3 at)
                {
                    if (mesh != null && mesh.vertexCount > 0) Shapes.Mesh(_detail, name, mesh, mat, at);
                }
                Part("Coachwork", _mesh.Body[0], PaintMat, Vector3.zero);
                Part("Trim", _mesh.Body[1], TrimMat, Vector3.zero);
                Part("Glazing", _mesh.Body[2], GlassMat, Vector3.zero);
                Part("Interior", _mesh.Body[3], RubberMat, Vector3.zero);
                foreach (DoorMesh d in _mesh.Doors)
                {
                    Part("Door", d.Paint, PaintMat, d.Hinge);
                    Part("Window", d.Glass, GlassMat, d.Hinge);
                }
                Part("Hood", _mesh.Hood, PaintMat, _mesh.HoodHinge);
                Part("Trunk", _mesh.Lid, PaintMat, _mesh.LidHinge);
                Part("Tailgate", _mesh.Tailgate, PaintMat, _mesh.TailgateHinge);
                for (int i = 0; i < 4; i++)
                {
                    var wheel = new GameObject("Wheel").transform;
                    wheel.SetParent(_detail, false);
                    wheel.localPosition = new Vector3((i % 2 == 0 ? -1 : 1) * def.WheelHalfTrack,
                        _radius, i < 2 ? def.WheelFrontZ : def.WheelRearZ);
                    Shapes.Mesh(wheel, "Tyre", _mesh.WheelRubber, RubberMat, Vector3.zero);
                    Shapes.Mesh(wheel, "Rim", _mesh.WheelRim, TrimMat, Vector3.zero);
                    _wheels[i] = wheel;
                }
            }

            internal void Pose(StreetTraffic.Car car, float distanceSquared)
            {
                var v = car.Vehicle;
                var heading = Quaternion.Euler(-Mathf.Atan(car.Slope) * Mathf.Rad2Deg, v.Yaw, 0);
                Root.SetPositionAndRotation(v.Position.ToUnity(), heading);
                if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);
                bool braking = car.Braking && distanceSquared < 100 * 100;
                if (_brakeLights.activeSelf != braking) _brakeLights.SetActive(braking);
                bool dark = CityLights.Night > 0.02f;
                if (_lamps.activeSelf != dark) _lamps.SetActive(dark);
                bool detailed = distanceSquared < (_distant.activeSelf ? 54 * 54 : 62 * 62);
                if (detailed && _detail == null) AddDetail();
                if (_distant.activeSelf == detailed)
                {
                    _distant.SetActive(!detailed);
                    _detail.gameObject.SetActive(detailed);
                }
                if (!detailed) return;
                var turn = Quaternion.Euler(car.Metres / _radius * Mathf.Rad2Deg, 0, 0);
                foreach (var wheel in _wheels) wheel.localRotation = turn;
                bool near = distanceSquared < 46 * 46;
                if (near && _driver == null)
                {
                    var seat = new GameObject("Driver").transform;
                    seat.SetParent(_detail, false);
                    seat.localPosition = _mesh.Seat;
                    _driver = HumanoidRig.Create(seat, ColonistView.PaletteFor(v.Paint), false);
                    _driver.SetSeated(true, 0, .5f);
                    Shapes.SetLayerRecursive(_driver.gameObject, Layers.Character);
                }
                if (_driver == null) return;
                if (_driver.gameObject.activeSelf != near) _driver.gameObject.SetActive(near);
                if (!near) return;
                _driverTime += Time.deltaTime;
                if (distanceSquared > 16 * 16 && _driverTime < 1f / 15) return;
                var centre = Root.TransformPoint((_mesh.WheelLeft + _mesh.WheelRight) * .5f);
                var tilt = heading * Quaternion.Euler(-30, 0, 0);
                HandHold Grip(Vector3 p) => RimHold(Root.TransformPoint(p), centre, tilt * Vector3.forward, tilt * Vector3.up);
                _driver.SetGrips(Grip(_mesh.WheelLeft), Grip(_mesh.WheelRight));
                _driver.Animate(0, false, true, _driverTime);
                _driverTime = 0;
            }
        }
    }
}
