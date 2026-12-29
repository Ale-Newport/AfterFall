using UnityEngine;

namespace Afterfall.Presentation
{
    // The survivor off their feet: the view goes down with them, in bed and when they have died.
    public sealed partial class CameraRig
    {
        /// <summary>From the hips of somebody standing to the point the camera follows.</summary>
        private const float AboveHips = 0.67f;

        /// <summary>The view of the dead (m, degrees, s): the body lies below the middle, where the page of the death is written.</summary>
        private const float DeadAbove = 0.85f, DeadPitch = 34f, DeadDistance = 5f, DeadIn = 1.1f;

        private float _fallen, _pitchAlive, _pitchFell;

        /// <summary>The point followed: over the head of whoever stands, over the body of whoever lies.</summary>
        private Vector3 Anchor(float dt)
        {
            PlayerCharacter p = _gc.Player;
            bool dead = _gc.Session.Player.Vitals.IsDead && p.Vehicle == null && p.Rig != null;
            if (dead && _fallen <= 0f) _pitchAlive = _pitchFell = _pitch;
            // Alive again, somewhere else: nothing to ease out of.
            if (!dead && _fallen > 0f)
            {
                _fallen = 0f;
                _pitch = _pitchAlive;
            }
            if (p.Abed) return p.Rig.HipsPosition + Vector3.up * AboveHips;
            Vector3 standing = p.transform.position + Vector3.up * (p.IsCrouching ? 1.15f : 1.6f);
            if (!dead) return standing;
            _fallen = Mathf.Min(1f, _fallen + dt / DeadIn);
            float k = Mathf.SmoothStep(0f, 1f, _fallen);
            _pitch = Mathf.Lerp(_pitchFell, Mathf.Max(_pitchFell, DeadPitch), k);
            return Vector3.Lerp(standing, p.Rig.HipsPosition + Vector3.up * DeadAbove, k);
        }

        /// <summary>Far enough back that all of the body is in the picture.</summary>
        private float ForTheFallen(float distance) => _fallen > 0f && !_flight ? Mathf.Lerp(distance, Mathf.Max(distance, DeadDistance), _fallen) : distance;
    }
}
