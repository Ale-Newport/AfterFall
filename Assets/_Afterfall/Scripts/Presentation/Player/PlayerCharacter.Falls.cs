using UnityEngine;

namespace Afterfall.Presentation
{
    // How far the survivor drops: measured from the top of the arc to the ground, once they have stood on something. Whatever
    // else moves the body (a vehicle, a ladder, free flight, a teleport, loading a game) starts the measure afresh.
    public sealed partial class PlayerCharacter
    {
        private float _fallTop = float.NaN;
        private bool _hasStood;
        private int _fallFrame = -10;

        private void ForgetFall()
        {
            _fallTop = float.NaN;
            _hasStood = false;
        }

        /// <summary>Every frame on foot, after the body moved.</summary>
        private void TrackFall()
        {
            if (Time.frameCount - _fallFrame > 1) ForgetFall();
            _fallFrame = Time.frameCount;
            float y = transform.position.y;
            if (!_cc.isGrounded)
            {
                _fallTop = float.IsNaN(_fallTop) ? y : Mathf.Max(_fallTop, y);
                return;
            }
            if (!float.IsNaN(_fallTop) && _hasStood)
            {
                // The speed must agree: walking down a steep bank leaves the ground for moments but never falls.
                float bySpeed = _verticalSpeed * _verticalSpeed / (-2f * Gravity);
                float metres = Mathf.Min(_fallTop - y, bySpeed);
                if (metres > .12f) Rig.Absorb(metres);
                if (metres > 0.6f) _gc.Session.Land(metres);
            }
            _fallTop = float.NaN;
            _hasStood = true;
        }
    }
}
