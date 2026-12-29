using Afterfall.Core;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Traffic runs independently of the lifetime of a chunk. Only nearby bodies are active.</summary>
    public sealed partial class TransitFleet : MonoBehaviour
    {
        private GameController _game;
        private BasinWorld _coast;
        private Transform[] _body, _rotor;
        private VehicleView.Commuter[] _local;
        private JunctionLights _signals;

        /// <summary>The doors people of the street go in at and come out of.</summary>
        internal StreetDoors Doors { get; private set; }

        internal Transform LocalBody(int index) => _local[_game.Session.Traffic.Cars[index].Slot]?.Root;

        /// <summary>How the driver of a car of the traffic holds its wheel; null where none is seen.</summary>
        internal VehicleView.Grasp? HeldIn(StreetTraffic.Car car) => _local[car.Slot]?.Held;

        private void OnDestroy()
        {
            StopSound();
            _flung.Clear();
            ReleaseDistricts();
            Doors?.Release();
            _signals?.Dispose();
        }
        public VehicleState[] Vehicles { get; private set; }
        public Transform Body(int index) => _body[index];

        internal void Initialize(GameController game, BasinWorld coast)
        {
            _game = game;
            _coast = coast;
            Doors = new StreetDoors(game, transform);
            _local = new VehicleView.Commuter[coast.HasHillside ? StreetTraffic.Capacity : 0];
            int n = coast.Lines.Count;
            _body = new Transform[n];
            _rotor = new Transform[n];
            Vehicles = new VehicleState[n];
            for (int i = 0; i < n; i++) Vehicles[i] = coast.Lines[i].CreateVehicle();
            MeetBuses();
            LateUpdate();
        }

        private void UpdateStreetTraffic(Vector3 eye, Vector3 player)
        {
            bool created = false;
            var cars = _game.Session.Traffic.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i];
                int slot = car.Slot;
                Vector3 at = car.Vehicle.Position.ToUnity();
                float d = Mathf.Min((at - eye).sqrMagnitude, (at - player).sqrMagnitude);
                if (d > 225 * 225)
                {
                    if (_local[slot] != null && _local[slot].Root.gameObject.activeSelf)
                        _local[slot].Root.gameObject.SetActive(false);
                    continue;
                }
                if (_local[slot] == null)
                {
                    // Limit first-time construction in a newly streamed neighbourhood.
                    if (created) continue;
                    _local[slot] = new VehicleView.Commuter(transform, car, _game.Session.Content.Vehicle(car.Vehicle.DefId));
                    _local[slot].Root.gameObject.AddComponent<TrafficDriver>().Car = car;
                    _slotCar[slot] = car;
                    created = true;
                }
                _local[slot].Pose(car, d);
            }
        }

        private void LateUpdate()
        {
            double now = _game.Session.World.Clock.ElapsedSeconds;
            var eye = _game.CameraRig.Camera.transform.position;
            // The buses of an older city have such lenses too, though it has no signals.
            SignalLenses.Follow(SkyRig.Exposure);
            if (_coast.HasHillside)
            {
                // Its lamps hang on masts of the street: not before those stand (after a leap they come a moment later).
                bool near = (eye - NorthbridgeJunction.Centre.ToUnity()).sqrMagnitude < 280 * 280 && (_game.Chunks == null || _game.Chunks.StandsAt(NorthbridgeJunction.Centre));
                if (near && _signals == null) _signals = new JunctionLights(transform, _coast);
                _signals?.Show(near, now, _game.Session.Traffic);
                DistrictViews(now);
            }
            Vector3 player = _game.Player.transform.position;
            UpdateStreetTraffic(eye, player);
            if (_coast.HasHillside)
            {
                OutbreakViews();
                Doors.Show(_game.StandsStill ? 0f : Time.deltaTime);
            }
            HeadlampSpots(eye);
            TrafficSound(player);
            for (int i = 0; i < Vehicles.Length; i++)
            {
                TransitLine line = _coast.Lines[i];
                var v = Vehicles[i];
                double at = ServiceTime(line, now);
                StreetTraffic.Bus bus = _buses[i];
                Vec3 axis = bus != null ? LocateBus(bus, at, v) : line.Locate(at, v);
                Vector3 p = v.Position.ToUnity();
                float range = line.From.Mode == "Air" ? 750 : 400;
                if ((eye - p).sqrMagnitude > range * range &&
                    (player - p).sqrMagnitude > range * range)
                {
                    if (_body[i] != null && _body[i].gameObject.activeSelf) _body[i].gameObject.SetActive(false);
                    ServiceSound(i, line.From.Mode, false, 0f);
                    continue;
                }
                if (_body[i] == null)
                {
                    _body[i] = new GameObject(line.Key).transform;
                    _body[i].SetParent(transform, false);
                    _rotor[i] = PropBuilder.ServiceVehicle(_body[i], line.From.Mode);
                    if (bus != null) _busLights[i] = new BusLights(_body[i]);
                }
                var pitch = -Mathf.Asin(Mathf.Clamp(axis.Y, -1, 1)) * Mathf.Rad2Deg;
                _body[i].SetPositionAndRotation(p, Quaternion.Euler(pitch, v.Yaw, 0));
                if (!_body[i].gameObject.activeSelf) _body[i].gameObject.SetActive(true);
                if (_rotor[i] != null) _rotor[i].localRotation = Quaternion.Euler(0, (float)(at * 910 % 360), 0);
                if (bus != null) ShowBus(i, bus, at, now);
                // A line that has ended stands at its stop with everything off.
                ServiceSound(i, line.From.Mode, at >= now, line.Pace(at));
            }
            BusBodies();
        }
    }
}
