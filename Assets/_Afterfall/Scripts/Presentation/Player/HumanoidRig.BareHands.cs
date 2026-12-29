using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Hands that meet another body with nothing in between: a fist on the jaw, an arm round a throat and the knife that
    /// follows it, a boot on one that lies there. As with a weapon (HumanoidRig.Strikes.cs), the pose carries the trunk and
    /// the limb is solved onto the place it goes for.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>The nape and throat (world): what an arm goes round.</summary>
        public Vector3 NeckPosition => _head.position;

        /// <summary>How far the bodies are apart when one holds the other from behind (metres, middle to neck).</summary>
        private const float HoldAway = 0.34f;

        /// <summary>How far the right boot has come down on somebody (0..1): the ground under it no longer says how high it stands.</summary>
        private float _treads;

        /// <summary>
        /// Where a body lying on the ground is struck or stepped on: the place between the hips and the chest nearest to
        /// <paramref name="from"/>, on the side that looks up.
        /// </summary>
        public Vector3 StruckLying(Vector3 from)
        {
            Vector3 hips = _body.position, along = ChestPosition - hips, to = from - hips;
            float length = Mathf.Max(0.01f, along.x * along.x + along.z * along.z);
            float share = Mathf.Clamp((to.x * along.x + to.z * along.z) / length, 0.3f, 1f);
            // On its back the belly and what is worn over it stand a little higher than the chest.
            return hips + along * share + Vector3.up * (_fallForward ? 0.1f : 0.142f - 0.042f * share);
        }

        /// <summary>Moves the whole body, or only the boot, up to the one it is meant for.</summary>
        private Pose CloseIn(Pose p, BodyAction act, float t)
        {
            Vector3 at = transform.InverseTransformPoint(_actTarget);
            float away = new Vector2(at.x, at.z).magnitude, contact = BodyActions.Contact(act);
            if (act == BodyAction.Takedown)
            {
                float step = Mathf.Clamp(away - HoldAway, 0f, 0.4f) * Ease(t / 0.3f) * (1f - Ease((t - 0.72f) / 0.28f));
                p.Pelvis.z += step;
                p.FootL.z += step;
                p.FootR.z += step;
                return p;
            }
            // The boot goes as far as the body lies away and stops on it, whatever its thickness there.
            float k = Ease((t - 0.3f) / (contact - 0.3f)) * (1f - Ease((t - contact - 0.1f) / 0.3f));
            _treads = k;
            float reach = Mathf.Clamp(away, 0.3f, 0.74f) - 0.42f;
            p.FootR.z += reach * k;
            // The sole on the clothes: the target is a little under them, the pose itself treads on something 0.15 m high.
            p.FootR.y += Mathf.Clamp(at.y + 0.04f - 0.15f, -0.06f, 0.3f) * k;
            p.Pelvis.z += Mathf.Max(0f, reach) * 0.55f * k;
            // Off it again upwards, not back through it.
            p.FootR.y += 0.2f * Mathf.Sin(Mathf.Clamp01((t - contact - 0.08f) / 0.4f) * Mathf.PI);
            return p;
        }

        /// <summary>How far before the body the hands of a push reach at most (metres).</summary>
        private const float PushReach = 0.78f;

        /// <summary>Both palms come down on the chest of the one that is pushed at the moment they are thrown back, and leave it again.</summary>
        private void PlacePushingHands(float t, float contact)
        {
            float k = Mathf.Pow(Mathf.Clamp01((t - 0.14f) / (contact - 0.14f)), 1.4f) * (1f - Ease((t - contact - 0.1f) / 0.32f)) * _actWeight;
            if (k <= 0f) return;
            Vector3 at = transform.InverseTransformPoint(_actTarget), right = transform.right, ahead = transform.forward;
            at.z = Mathf.Clamp(at.z, 0.3f, PushReach + _body.localPosition.z);
            at = transform.TransformPoint(at) - ahead * 0.03f;
            _ikTargetL = at - right * 0.12f;
            _ikTargetR = at + right * 0.12f;
            _ikWeightL = _ikWeightR = k;
            _holdL = new HandHold(_ikTargetL, ahead, (transform.up + right * 0.25f).normalized);
            _holdR = new HandHold(_ikTargetR, ahead, (transform.up - right * 0.25f).normalized);
        }

        /// <summary>Gives the bare hands their places for this moment of a punch or of a hold from behind.</summary>
        private void PlaceBareHands()
        {
            if (_strokeFor != _act || !_actHasTarget || _gun || _dead || _seated || _climbing) return;
            float t = _strokeAt, contact = BodyActions.Contact(_act);
            if (_act == BodyAction.Punch)
            {
                float k = Mathf.Pow(Mathf.Clamp01((t - 0.24f) / (contact - 0.24f)), 1.5f) * (1f - Ease((t - contact - 0.08f) / 0.36f)) * _actWeight;
                if (k <= 0f) return;
                Vector3 line = (_actTarget - (Backhand ? _armL : _armR).position).normalized;
                // The knuckles meet it, a finger's breadth ahead of the grip and above it; the back of the hand is up.
                var fist = new HandHold(_actTarget - line * 0.035f - Vector3.up * 0.02f, Vector3.down, line);
                if (Backhand)
                {
                    _holdL = fist;
                    _ikTargetL = fist.Point;
                    _ikWeightL = k;
                }
                else
                {
                    _holdR = fist;
                    _ikTargetR = fist.Point;
                    _ikWeightR = k;
                }
                return;
            }
            if (_act == BodyAction.Shove)
            {
                PlacePushingHands(t, contact);
                // What is in the fist points out to the side and up, not into the one that is pushed.
                float aside = Ease(t / 0.24f) * (1f - Ease((t - contact - 0.25f) / 0.35f)) * _actWeight;
                if (aside <= 0f || _held == null || _carry != Carry.Fist) return;
                _strokeWeight = aside;
                _strokeTwo = false;
                _strokeLine = Quaternion.LookRotation((transform.right + Vector3.up * 0.6f - transform.forward * 0.15f).normalized, Vector3.up);
                return;
            }
            if (_act != BodyAction.Takedown) return;

            // The left arm comes round the throat from the left, the hand closing on the far shoulder; it lets go as the body drops.
            Vector3 right = transform.right, ahead = transform.forward;
            float grip = Ease((t - 0.1f) / 0.2f) * (1f - Ease((t - contact - 0.1f) / 0.2f)) * _actWeight;
            if (grip > 0f)
            {
                _ikTargetL = _actTarget + right * 0.13f + ahead * 0.1f - Vector3.up * 0.03f;
                _ikWeightL = Mathf.Max(_ikWeightL, grip);
                _holdL = new HandHold(_ikTargetL, -ahead, (right - ahead * 0.4f - Vector3.up * 0.3f).normalized);
            }
            // A short blade goes in from the other side.
            float stab = Mathf.Pow(Mathf.Clamp01((t - 0.36f) / (contact - 0.36f)), 1.4f) * (1f - Ease((t - contact - 0.05f) / 0.2f)) * _actWeight;
            if (stab <= 0f || _held == null || _weaponEnd > 0.4f) return;
            Vector3 blade = (-right + ahead * 0.35f - Vector3.up * 0.25f).normalized;
            _strokeWeight = stab;
            _strokeTwo = false;
            _strokeLine = Quaternion.LookRotation(blade, Vector3.up);
            _held.localRotation = Quaternion.Slerp(_atRest, Quaternion.Euler(60f, 0f, 0f) * Quaternion.Euler(0f, -90f, 0f), stab);
            _ikTargetR = _actTarget - blade * (_weaponEnd * 0.7f + 0.05f);
            _ikWeightR = Mathf.Max(_ikWeightR, stab);
            _holdR = new HandHold(_ikTargetR, Vector3.zero, Vector3.zero);
        }
    }
}
