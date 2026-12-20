using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Traffic runs independently of the lifetime of a chunk. Only nearby bodies are active.</summary>
    public sealed class TransitFleet : MonoBehaviour
    {
        private GameController _game;
        private BasinWorld _coast;
        private Transform[] _body, _rotor;
        private VehicleView.Commuter[] _local;
        internal Transform LocalBody(int index) => _local[index]?.Root;
        public VehicleState[] Vehicles { get; private set; }
        public Transform Body(int index) => _body[index];

        internal void Initialize(GameController game, BasinWorld coast)
        {
            _game = game;
            _coast = coast;
            _local = new VehicleView.Commuter[game.Session.Traffic.Cars.Count];
            int n = coast.Lines.Count;
            _body = new Transform[n];
            _rotor = new Transform[n];
            Vehicles = new VehicleState[n];
            for (int i = 0; i < n; i++) Vehicles[i] = coast.Lines[i].CreateVehicle();
            LateUpdate();
        }

        private void UpdateStreetTraffic(Vector3 eye)
        {
            bool created = false;
            var cars = _game.Session.Traffic.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i];
                Vector3 at = car.Vehicle.Position.ToUnity();
                float d = Mathf.Min((at - eye).sqrMagnitude, (at - _game.Player.transform.position).sqrMagnitude);
                if (d > 225 * 225)
                {
                    if (_local[i] != null && _local[i].Root.gameObject.activeSelf)
                        _local[i].Root.gameObject.SetActive(false);
                    continue;
                }
                if (_local[i] == null)
                {
                    // Limit first-time construction in a newly streamed neighbourhood.
                    if (created) continue;
                    _local[i] = new VehicleView.Commuter(transform, car, _game.Session.Content.Vehicle(car.Vehicle.DefId));
                    created = true;
                }
                _local[i].Pose(car, d);
            }
        }

        private void LateUpdate()
        {
            double now = _game.Session.World.Clock.ElapsedSeconds;
            var eye = _game.CameraRig.Camera.transform.position;
            UpdateStreetTraffic(eye);
            for (int i = 0; i < Vehicles.Length; i++)
            {
                TransitLine line = _coast.Lines[i];
                var v = Vehicles[i];
                var axis = line.Locate(now, v);
                Vector3 p = v.Position.ToUnity();
                float range = line.From.Mode == "Air" ? 750 : 400;
                if ((eye - p).sqrMagnitude > range * range &&
                    (_game.Player.transform.position - p).sqrMagnitude > range * range)
                {
                    if (_body[i] != null && _body[i].gameObject.activeSelf) _body[i].gameObject.SetActive(false);
                    continue;
                }
                if (_body[i] == null)
                {
                    _body[i] = new GameObject(line.Key).transform;
                    _body[i].SetParent(transform, false);
                    _rotor[i] = PropBuilder.ServiceVehicle(_body[i], line.From.Mode);
                }
                var pitch = -Mathf.Asin(Mathf.Clamp(axis.Y, -1, 1)) * Mathf.Rad2Deg;
                if (line.From.Mode == "Bus" && (now + line.Phase) % (line.HalfPeriod * 2) >= line.HalfPeriod) pitch = -pitch;
                _body[i].SetPositionAndRotation(p, Quaternion.Euler(pitch, v.Yaw, 0));
                if (!_body[i].gameObject.activeSelf) _body[i].gameObject.SetActive(true);
                if (_rotor[i] != null) _rotor[i].localRotation = Quaternion.Euler(0, (float)(now * 910 % 360), 0);
            }
        }
    }
}
