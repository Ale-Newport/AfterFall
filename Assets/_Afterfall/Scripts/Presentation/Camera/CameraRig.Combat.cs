using Unity.Cinemachine;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The camera in a fight: knocks from blows and explosions that swing back like a spring.</summary>
    public sealed partial class CameraRig
    {
        /// <summary>Of the spring: how fast it swings (radians per second) and how soon it is still again.</summary>
        private const float KickRate = 26f, KickDamping = 0.6f, KickMax = 7f;

        /// <summary>Degrees up/down, left/right and tilted, and how fast each changes.</summary>
        private Vector3 _kick, _kickSpeed;

        /// <summary>Knocks the view along <paramref name="worldDirection"/>; <paramref name="degrees"/> is about how far it swings.</summary>
        public void Kick(Vector3 worldDirection, float degrees)
        {
            if (!_gc.Settings.CameraShake || degrees <= 0f || TacticalActive || _flight) return;
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(_pitch, _yaw, 0f)) * worldDirection;
            if (local.sqrMagnitude < 1e-4f) return;
            local.Normalize();
            // Ahead tips the view down, upwards and backwards tips it up, sideways turns and tilts it.
            var push = new Vector3(local.z * 0.8f - local.y, local.x * 0.9f, -local.x * 0.7f);
            // An impulse this strong peaks at about the degrees asked for.
            _kickSpeed += push * (Mathf.Min(degrees, KickMax) * KickRate * 2f);
        }

        /// <summary>The knock as it is now, moved on by <paramref name="dt"/>.</summary>
        private Quaternion Kicked(float dt)
        {
            if (_kick == Vector3.zero && _kickSpeed == Vector3.zero) return Quaternion.identity;
            // Small steps: the spring is stiff for a slow frame.
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.004f)
            {
                float h = Mathf.Min(left, 0.004f);
                _kickSpeed += (-KickRate * KickRate * _kick - 2f * KickDamping * KickRate * _kickSpeed) * h;
                _kick += _kickSpeed * h;
            }
            _kick = Vector3.ClampMagnitude(_kick, KickMax * 1.5f);
            if (_kick.sqrMagnitude < 1e-5f && _kickSpeed.sqrMagnitude < 1e-3f) _kick = _kickSpeed = Vector3.zero;
            return Quaternion.Euler(_kick);
        }

        // ------------------------------------------------------------------ looking over a firearm

        private static readonly Vector3 RestShoulder = new Vector3(0.55f, 0.2f, 0f), AimShoulder = new Vector3(0.7f, 0.15f, 0f);

        /// <summary>How near the camera comes, how much the view narrows (degrees), and in how many seconds.</summary>
        private const float AimDistance = 2.1f, AimNarrows = 12f, AimSeconds = 0.18f;

        private float _aim;

        /// <summary>How far the camera is in over the shoulder (0..1).</summary>
        public float AimBlend => _aim;

        /// <summary>The distance the third-person camera makes for now.</summary>
        private float WantedDistance => _aim > 0f && _gc.AimingGun ? Mathf.Min(_distance, AimDistance) : ForTheFallen(_distance);

        /// <summary>Brings the camera in while a firearm is aimed, and back out.</summary>
        private void AimView(float dt)
        {
            bool aims = _gc.AimingGun && !_flight && !_vehicle && !TacticalActive;
            if (!aims && _aim <= 0f) return;
            // Flight and driving have a camera of their own: only the lens is given back.
            bool own = _flight || _vehicle;
            _aim = own ? 0f : Mathf.MoveTowards(_aim, aims ? 1f : 0f, dt / AimSeconds);
            float k = Mathf.SmoothStep(0f, 1f, _aim);
            if (!own) _follow.ShoulderOffset = Vector3.Lerp(RestShoulder, AimShoulder, k);
            LensSettings lens = _thirdPerson.Lens;
            lens.FieldOfView = _gc.Settings.FieldOfView - AimNarrows * k;
            _thirdPerson.Lens = lens;
        }

        /// <summary>A shot lifts the aim for good; the player brings it back down.</summary>
        public void Climb(float degrees)
        {
            if (_flight || TacticalActive) return;
            _pitch = Mathf.Clamp(_pitch - degrees, -40f, 70f);
            _yaw += Random.Range(-0.35f, 0.35f) * degrees;
        }
    }
}
