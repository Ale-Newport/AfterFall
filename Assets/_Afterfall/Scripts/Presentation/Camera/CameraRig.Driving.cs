using Afterfall.Domain.Vehicles;
using Unity.Cinemachine;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Behind a vehicle: the view opens with the speed, the camera hangs back when the car swings round, and rough ground is felt.
    // Brought in all the way it looks out from the driver's seat.
    public sealed partial class CameraRig
    {
        private const float WideFrom = 40f, WideAt = 110f, Widens = 10f, LagMost = 0.5f, TrembleDegrees = 0.35f;

        /// <summary>The nearest the camera comes behind a vehicle; nearer still is the driver's seat (m).</summary>
        private const float Closest = 1.8f, LookAside = 130f;

        // From the seat the lens opens wider, for the wheel and the dials under the road; the driver looks a little down at first.
        // On a saddle further down, or the only dial would lie behind the line that names the vehicle.
        internal const float SeatWidens = 8f, SeatPitch = 10f, SaddlePitch = 21f;
        private const float WidestLens = 90f, LookDown = 45f;

        private float _wide, _lag, _tremble, _carYaw, _chasePitch;
        private bool _fromSeat;

        /// <summary>The survivor looks out from behind the wheel.</summary>
        public bool FromSeat => _fromSeat;

        /// <summary>Behind the vehicle the survivor drives: further back from a long one, higher over a tall one.</summary>
        private void Chase()
        {
            VehicleView car = _gc.Player.Vehicle;
            float longer = car != null ? car.Def.SizeZ - 4.6f : 0f, taller = car != null ? Mathf.Max(0f, car.Figures.Roof - 1.5f) : 0f;
            _distance = 6.8f + Mathf.Max(-1.2f, longer) + taller * 1.1f;
            _follow.ShoulderOffset = Vector3.zero;
            _follow.VerticalArmLength = 0.6f + taller * 0.8f;
            _follow.Damping = new Vector3(0.2f, 0.35f, 0.45f);
        }

        /// <summary>Moves the view into the driver's seat or back out behind the vehicle.</summary>
        public void SetFromSeat(bool on)
        {
            VehicleView car = _gc.Player.Vehicle;
            if (on && (!_vehicle || car == null)) on = false;
            if (on == _fromSeat) return;
            _fromSeat = on;
            CinemachineThirdPersonFollow.ObstacleSettings obstacles = _follow.AvoidObstacles;
            obstacles.Enabled = !on;
            _follow.AvoidObstacles = obstacles;
            LensSettings lens = _thirdPerson.Lens;
            lens.NearClipPlane = on ? 0.05f : 0.1f;
            lens.FieldOfView = Opened;
            _thirdPerson.Lens = lens;
            _gc.Player.Rig.HideHead(on);
            if (!on)
            {
                _pitch = _chasePitch;
                Chase();
                _distance = Mathf.Min(_distance, 4.6f);
                _follow.CameraDistance = Closest;
                return;
            }
            _distance = Closest;
            _chasePitch = _pitch;
            _pitch = car.Def.Category == VehicleCategory.Atv ? SaddlePitch : SeatPitch;
            _carYaw = car.transform.eulerAngles.y;
            _follow.ShoulderOffset = Vector3.zero;
            _follow.VerticalArmLength = 0f;
            _follow.Damping = Vector3.zero;
        }

        /// <summary>The eyes ride with the vehicle and look where the driver turns the head.</summary>
        private void SeatView()
        {
            Transform car = _gc.Player.Vehicle.transform;
            float yaw = car.eulerAngles.y;
            _yaw += Mathf.DeltaAngle(_carYaw, yaw);
            _carYaw = yaw;
            float aside = Mathf.Clamp(Mathf.DeltaAngle(yaw, _yaw), -LookAside, LookAside);
            _yaw = yaw + aside;
            _pitch = Mathf.Min(_pitch, LookDown);
            _follow.CameraDistance = 0.01f;
            // Leaning over to look back.
            Vector3 eye = _gc.Player.Vehicle.Figures.Eye.Local() + new Vector3(aside / LookAside * 0.12f, 0f, 0f);
            _target.SetPositionAndRotation(car.TransformPoint(eye), car.rotation * Quaternion.Euler(_pitch, aside, 0f) * Trembled());
        }

        /// <summary>The lens at the wheel, opened by the speed and in the seat.</summary>
        private float Opened => Mathf.Min(WidestLens, _gc.Settings.FieldOfView + _wide + (_fromSeat ? SeatWidens : 0f));

        /// <summary>Degrees the lens has opened for the speed now.</summary>
        public float SpeedView => _wide;

        private void DriveView(float dt)
        {
            VehicleView car = _vehicle && _gc.Player != null ? _gc.Player.Vehicle : null;
            if (_fromSeat ? car == null || _distance > Closest : car != null && _distance <= Closest) SetFromSeat(!_fromSeat);
            float kmh = car != null ? Mathf.Abs(car.ForwardSpeed) * 3.6f : 0f;
            float wide = car != null ? Widens * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WideFrom, WideAt, kmh)) : 0f;
            if (car == null && _wide <= 0f)
            {
                _lag = _tremble = 0f;
                return;
            }
            _wide = Mathf.Abs(wide - _wide) < 0.01f ? wide : Mathf.Lerp(_wide, wide, 1f - Mathf.Exp(-2.5f * dt));
            LensSettings lens = _thirdPerson.Lens;
            lens.FieldOfView = Opened;
            _thirdPerson.Lens = lens;
            if (car == null) return;
            // The tail steps out: the camera stays on the old line for a moment.
            float aside = Mathf.Clamp(-car.SideSpeed * 0.12f, -LagMost, LagMost);
            _lag = Mathf.Lerp(_lag, aside, 1f - Mathf.Exp(-3f * dt));
            if (!_fromSeat) _follow.ShoulderOffset = new Vector3(_lag, 0f, 0f);
            float rough = _gc.Settings.CameraShake && car.WheelsDown > 0 ? SurfaceRules.Roughness(car.Surface) * Mathf.Clamp01(kmh / 60f) : 0f;
            _tremble = Mathf.Lerp(_tremble, rough, 1f - Mathf.Exp(-4f * dt));
        }

        /// <summary>The ground under the wheels, as a slight tremble of the view.</summary>
        private Quaternion Trembled()
        {
            if (_tremble < 0.01f) return Quaternion.identity;
            float t = Time.time * 11f;
            return Quaternion.Euler((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * _tremble * TrembleDegrees, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * _tremble * TrembleDegrees, 0f);
        }
    }
}
