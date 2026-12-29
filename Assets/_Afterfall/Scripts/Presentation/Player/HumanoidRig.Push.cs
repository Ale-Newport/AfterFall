using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A shove: both palms come down on the chest of the one that is pushed, whatever is in the fist pointing back past the own
    /// shoulder; a rifle or a long shaft is held across and pushed against the chest with both hands on it.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>How far before the body the hands of a push reach at most (metres).</summary>
        private const float PushReach = 0.78f;

        /// <summary>How much farther before the chest than an open palm a hand stops that has something in it (metres).</summary>
        private const float FistBefore = 0.06f;

        /// <summary>How far the top of what lies across is tipped up from looking straight back, and the other hand up from pointing straight ahead (tangents).</summary>
        private const float AcrossTilt = 0.15f, AcrossHeel = 0.6f;

        /// <summary>How far a long gun or a shaft lies across before the pusher (0..1).</summary>
        private float _across;

        /// <summary>The other hand's place on what lies across: round a gun's fore-end, or as far up from the fist along a shaft.</summary>
        private Vector3 AcrossAt => _held.TransformPoint(_gun ? new Vector3(_support.x, 0.02f, 0f) : new Vector3(_balance + 0.3f, 0f, 0f));

        /// <summary>Gives the hands their places for this moment of a shove (they replace whatever the hands were to hold).</summary>
        private void PlacePushingHands()
        {
            _across = 0f;
            if (_act != BodyAction.Shove || _strokeFor != _act || !_actHasTarget || _dead || _seated || _climbing) return;
            float t = _strokeAt, contact = BodyActions.Contact(_act);
            // They are on the chest at the moment it is thrown back, and leave it again.
            float push = Mathf.Pow(Mathf.Clamp01((t - 0.14f) / (contact - 0.14f)), 1.4f) * (1f - Ease((t - contact - 0.1f) / 0.32f)) * _actWeight;
            float turned = Ease(t / 0.24f) * (1f - Ease((t - contact - 0.25f) / 0.35f)) * _actWeight;
            Vector3 at = transform.InverseTransformPoint(_actTarget), right = transform.right, ahead = transform.forward;
            at.z = Mathf.Clamp(at.z, 0.3f, PushReach + _body.localPosition.z);
            if (_held != null && !_umbrellaUp && (_gun ? _longGun : _balance > 0f))
            {
                if (turned <= 0f) return;
                _across = _strokeWeight = turned;
                _strokeTwo = false;
                Vector3 along = (transform.up * 0.45f - right).normalized;
                // Its top looks back at the pusher: that is how it lies in a fist at the end of a stretched arm. With the top up the
                // wrist would be bent square to the forearm.
                _strokeLine = Quaternion.LookRotation(along, transform.up * AcrossTilt - ahead);
                // From before the own chest out to the other one; the thickness of the weapon and of a fist lies between.
                at.z = Mathf.Lerp(0.3f, Mathf.Max(0.3f, at.z - 0.07f), push);
                Lead(true, new HandHold(transform.TransformPoint(at) + right * 0.13f - transform.up * 0.05f, Vector3.zero, Vector3.zero), turned);
                // The other hand takes it from above as well, the heel of the hand a little behind it.
                Vector3 fingers = Vector3.ProjectOnPlane(ahead + transform.up * AcrossHeel, along).normalized;
                Lead(false, new HandHold(AcrossAt, Vector3.Cross(fingers, along), fingers), turned);
                return;
            }
            if (push > 0f)
            {
                Vector3 chest = transform.TransformPoint(at) - ahead * 0.03f;
                Lead(false, new HandHold(chest - right * 0.12f, ahead, (transform.up + right * 0.25f).normalized), push);
                // A fist round something is thicker than a palm, and so is a palm with a book on it.
                Lead(true, new HandHold(chest + right * 0.12f - ahead * (_held != null ? FistBefore : 0f), ahead, (transform.up - right * 0.25f).normalized), push);
            }
            // What is in the fist points aside, clear of the own face, and with the arms out back past the shoulder: to the side it
            // would go through the arm of one that stoops.
            if (turned <= 0f || _held == null || _umbrellaUp || _flat || _carry != Carry.Fist) return;
            _strokeWeight = turned;
            _strokeTwo = false;
            _strokeLine = Quaternion.LookRotation((right * Mathf.Lerp(1f, 0.8f, push) + Vector3.up * 0.55f - ahead * Mathf.Lerp(0.1f, 0.75f, push)).normalized, Vector3.up);
        }

        /// <summary>Leads a hand to a new place by <paramref name="k"/>, out of the one it still has (a gun that is just being lowered).</summary>
        private void Lead(bool right, HandHold to, float k)
        {
            float had = right ? _ikWeightR : _ikWeightL, share = k / Mathf.Max(1e-4f, k + had);
            HandHold from = right ? _holdR : _holdL;
            if (had > 0f)
            {
                to.Point = Vector3.Lerp(right ? _ikTargetR : _ikTargetL, to.Point, share);
                if (from.Oriented && to.Oriented)
                {
                    to.Palm = Vector3.Slerp(from.Palm, to.Palm, share);
                    to.Fingers = Vector3.Slerp(from.Fingers, to.Fingers, share);
                }
            }
            if (right)
            {
                _holdR = to;
                _ikTargetR = to.Point;
                _ikWeightR = Mathf.Max(had, k);
            }
            else
            {
                _holdL = to;
                _ikTargetL = to.Point;
                _ikWeightL = Mathf.Max(had, k);
            }
        }
    }
}
