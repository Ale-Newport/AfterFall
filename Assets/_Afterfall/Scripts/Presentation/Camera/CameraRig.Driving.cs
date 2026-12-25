using Afterfall.Domain.Vehicles;
using Unity.Cinemachine;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Behind a vehicle: the view opens with the speed, the camera hangs back when the car swings round, and rough ground is felt.
    public sealed partial class CameraRig
    {
        private const float WideFrom = 40f, WideAt = 110f, Widens = 10f, LagMost = 0.5f, TrembleDegrees = 0.35f;

        private float _wide, _lag, _tremble;

        /// <summary>Degrees the lens has opened for the speed now.</summary>
        public float SpeedView => _wide;

        private void DriveView(float dt)
        {
            VehicleView car = _vehicle && _gc.Player != null ? _gc.Player.Vehicle : null;
            float kmh = car != null ? Mathf.Abs(car.ForwardSpeed) * 3.6f : 0f;
            float wide = car != null ? Widens * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WideFrom, WideAt, kmh)) : 0f;
            if (car == null && _wide <= 0f)
            {
                _lag = _tremble = 0f;
                return;
            }
            _wide = Mathf.Abs(wide - _wide) < 0.01f ? wide : Mathf.Lerp(_wide, wide, 1f - Mathf.Exp(-2.5f * dt));
            LensSettings lens = _thirdPerson.Lens;
            lens.FieldOfView = _gc.Settings.FieldOfView + _wide;
            _thirdPerson.Lens = lens;
            if (car == null) return;
            // The tail steps out: the camera stays on the old line for a moment.
            float aside = Mathf.Clamp(-car.SideSpeed * 0.12f, -LagMost, LagMost);
            _lag = Mathf.Lerp(_lag, aside, 1f - Mathf.Exp(-3f * dt));
            _follow.ShoulderOffset = new Vector3(_lag, 0f, 0f);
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
