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
    }
}
