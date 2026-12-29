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
        internal sealed class Commuter : IHeadlamps
        {
            /// <summary>Metres within which its wheels turn, somebody sits in it, and its brake lights burn.</summary>
            private const float Rolls = 46f, Manned = 40f, Brakes = 100f;

            /// <summary>Metres over which its bend is measured; after a longer leap it has been put somewhere else.</summary>
            private const float Bend = 0.4f, Leap = 3f;

            public Transform Root { get; }
            private readonly Bodywork _body;
            private readonly GameObject _glow;
            private readonly VehicleDefinition _def;
            private readonly uint _look;
            private HumanoidRig _driver;
            private float _driverTime, _yaw, _wanted, _steer, _heldAt;
            private Vector3 _from;

            /// <summary>Where its headlights shine from, in its own frame.</summary>
            public Vector3 Headlight { get; }

            /// <summary>How much of their light they give, less right behind another car or before a wall (<see cref="LampGlare"/>).</summary>
            public float Glare { get; set; } = 1f;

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
                _def = def;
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
                    Steer(v.Yaw);
                    Quaternion turn = Quaternion.Euler(car.Metres / _def.WheelRadius * Mathf.Rad2Deg % 360f, 0f, 0f), front = Quaternion.Euler(0f, _steer * _def.MaxSteerDegrees, 0f) * turn;
                    for (int i = 0; i < 4; i++) _body.Wheels[i].localRotation = i < 2 ? front : turn;
                    float kmh = car.Speed * 3.6f;
                    _body.Turn(_steer, kmh / Art.CarForge.SpeedEnd, (Idles + kmh * RevsPerKmh) / Art.CarForge.RevsEnd, 0.6f);
                }
                Drive(car, distanceSquared);
            }

            /// <summary>Its engine, for the needle alone: turns a minute at rest and what each kilometer an hour adds.</summary>
            private const float Idles = 800f, RevsPerKmh = 32f;

            /// <summary>The wheel follows the bend the car drives: it goes along its route and knows no steering. Standing it stays as it is.</summary>
            private void Steer(float yaw)
            {
                float moved = Vector3.Dot(Root.position - _from, Root.forward);
                if (Mathf.Abs(moved) > Bend)
                {
                    _wanted = Mathf.Abs(moved) > Leap ? 0f : HandlingRules.SteerFor(Mathf.DeltaAngle(_yaw, yaw), moved, _def.WheelFrontZ - _def.WheelRearZ, _def.MaxSteerDegrees);
                    _from = Root.position;
                    _yaw = yaw;
                }
                _steer = HandlingRules.Steer(_steer, _wanted, Time.deltaTime);
            }

            /// <summary>How its driver holds the wheel; null while nobody is seen in it.</summary>
            internal Grasp? Held => _driver == null || !_driver.gameObject.activeSelf ? (Grasp?)null : new Grasp(_driver, Root, Art.CarGrips.Rim(_body.Kit.Figures, false, _heldAt), Art.CarGrips.Rim(_body.Kit.Figures, true, _heldAt));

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
                _heldAt = _steer;
                _driver.SetGrips(Hold(Root, Art.CarGrips.Rim(f, false, _heldAt)), Hold(Root, Art.CarGrips.Rim(f, true, _heldAt)));
                _driver.Animate(0f, false, true, _driverTime);
                _driverTime = 0f;
            }
        }
    }
}
