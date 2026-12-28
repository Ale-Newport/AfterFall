using Afterfall.Domain.AI;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class VehicleView
    {
        /// <summary>
        /// A car of the traffic: the same bodies as the parked ones, moved along its route. When somebody takes it over, the
        /// normal VehicleView with its wheel colliders replaces it.
        /// </summary>
        internal sealed class Commuter
        {
            /// <summary>Metres within which its wheels turn, somebody sits in it, and its brake lights burn.</summary>
            private const float Rolls = 46f, Manned = 40f, Brakes = 100f;

            internal readonly Transform Root;
            private readonly Bodywork _body;
            private readonly GameObject _glow;
            private readonly float _radius;
            private readonly uint _look;
            private HumanoidRig _driver;
            private float _driverTime;

            /// <summary>Where its headlights shine from, in its own frame.</summary>
            internal readonly Vector3 Headlight;

            /// <summary>The middle of its roof, where a light bar stands, in its own frame.</summary>
            internal Vector3 Roof => _body.Kit.Figures.RoofMount.Local();

            /// <summary>The half of its light bar that is lit (<see cref="CarBits.BarLeft"/>, <see cref="CarBits.BarRight"/>), or none.</summary>
            internal uint Flashing;

            internal Commuter(Transform parent, StreetTraffic.Car car, VehicleDefinition def)
            {
                VehicleState state = car.Vehicle;
                Root = new GameObject(state.SeedKey).transform;
                Root.SetParent(parent, false);
                Root.gameObject.layer = Layers.Vehicle;
                var body = Root.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                VehicleKit.Kit kit = VehicleKit.Of(def.Visual);
                foreach (Mesh solid in kit.Solids)
                {
                    var hull = Root.gameObject.AddComponent<MeshCollider>();
                    hull.convex = true;
                    hull.sharedMesh = solid;
                }
                _radius = def.WheelRadius;
                _look = LookOf(state, def);
                _body = new Bodywork(Root, kit, "Through traffic", NumberPlates.Of(state)) { Bits = _look };
                // A police car and an ambulance leave the factory with one.
                if (def.Factory != null && def.Factory.ContainsKey(VehicleFitRules.Lightbar)) _body.Bar(true);
                Headlight = MeshFactory.CarHeadlight(kit.Figures);
                _glow = Shapes.Mesh(Root, "Glow", MeshFactory.CarGlow(kit), CityLights.CarGlow, Vector3.zero, null, false);
                _glow.SetActive(false);
            }

            internal void Pose(StreetTraffic.Car car, float distanceSquared)
            {
                VehicleState v = car.Vehicle;
                Quaternion heading = Quaternion.Euler(-Mathf.Atan(car.Slope) * Mathf.Rad2Deg, v.Yaw, 0f);
                Root.SetPositionAndRotation(v.Position.ToUnity(), heading);
                if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);
                bool dark = CityLights.Night > 0.02f;
                if (_glow.activeSelf != dark) _glow.SetActive(dark);
                _body.Bits = _look | (dark ? CarBits.Lamps : 0) | (car.Braking && distanceSquared < Brakes * Brakes ? CarBits.Brakes : 0) | Flashing;
                _body.Tick(Mathf.Sqrt(distanceSquared));
                bool rolls = distanceSquared < Rolls * Rolls;
                _body.Live = rolls;
                if (rolls)
                {
                    Quaternion turn = Quaternion.Euler(car.Metres / _radius * Mathf.Rad2Deg % 360f, 0f, 0f);
                    foreach (Transform wheel in _body.Wheels) wheel.localRotation = turn;
                }
                Drive(car, distanceSquared);
            }

            private void Drive(StreetTraffic.Car car, float distanceSquared)
            {
                bool near = distanceSquared < Manned * Manned;
                Art.CarFigures f = _body.Kit.Figures;
                if (near && _driver == null)
                {
                    var seat = new GameObject("Driver").transform;
                    seat.SetParent(Root, false);
                    seat.localPosition = f.Seat.Local();
                    _driver = HumanoidRig.Create(seat, ColonistView.PaletteFor(PersonLook.Driver(car.Slot)), false);
                    _driver.SetSeated(true, 0f, 0.5f);
                    Shapes.SetLayerRecursive(_driver.gameObject, Layers.Character);
                }
                if (_driver == null) return;
                if (_driver.gameObject.activeSelf != near) _driver.gameObject.SetActive(near);
                if (!near) return;
                _driverTime += Time.deltaTime;
                if (distanceSquared > 16f * 16f && _driverTime < 1f / 15f) return;
                Vector3 centre = f.SteeringWheel.Local(), reach = Vector3.right * f.SteeringRadius;
                Quaternion tilt = Root.rotation * Quaternion.Euler(f.SteeringLean, 0f, 0f);
                HandHold Grip(Vector3 at) => RimHold(Root.TransformPoint(at), Root.TransformPoint(centre), tilt * Vector3.forward, tilt * Vector3.up);
                _driver.SetGrips(Grip(centre - reach), Grip(centre + reach));
                _driver.Animate(0f, false, true, _driverTime);
                _driverTime = 0f;
            }
        }
    }
}
