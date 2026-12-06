using System;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Hand IK: after the pose is applied, an arm can be solved so the fist lands exactly on a world
    /// point: the rim of the steering wheel (both hands, following the steering) or the handle of a
    /// door, a lid or a latch the survivor reaches for (the right hand, following the handle as it swings).
    /// </summary>
    public sealed partial class HumanoidRig
    {
        private Vector3 _gripL, _gripR;
        private bool _gripsOn;
        private float _gripWeight;
        private Func<Vector3> _actTrack;

        /// <summary>
        /// Puts both hands on two world points (the steering wheel's rim, a quad bike's grips) this frame.
        /// Call every frame while it applies; without a call the hands ease off.
        /// </summary>
        public void SetGrips(Vector3 left, Vector3 right)
        {
            _gripL = left;
            _gripR = right;
            _gripsOn = true;
        }

        /// <summary>Where a hand's grip point is now (world): the skinned model's palm, or the procedural fist.</summary>
        public Vector3 GripPoint(bool right)
        {
            if (_skin != null) return right ? _skin.Grip.position : _skin.GripL.position;
            if (right) return _foreR.TransformPoint(CharacterLayout.Grip);
            return _foreL.TransformPoint(new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z));
        }

        private Vector3 _ikTargetL, _ikTargetR;
        private float _ikWeightL, _ikWeightR;
        private Quaternion _fkChest, _fkArmL, _fkArmR, _fkForeL, _fkForeR;

        /// <summary>How strongly the right hand is held on the action's target (0..1): reaches by the contact moment, holds, lets go.</summary>
        private float ReachIkWeight()
        {
            if (_act != BodyAction.OpenDoor && _act != BodyAction.Reach) return 0f;
            if (!_actHasTarget) return 0f;
            float u = Mathf.Clamp01(_actT / BodyActions.Duration(_act));
            float contact = BodyActions.Contact(_act);
            float rise = Ease(u / Mathf.Max(0.05f, contact));
            float fall = 1f - Ease((u - 0.78f) / 0.22f);
            return Mathf.Clamp01(rise * fall) * _actWeight;
        }

        /// <summary>
        /// Solves the arms onto their targets (called after <see cref="Apply"/>). Syncs the skinned model, and
        /// when there is one, corrects for its own arm lengths and shoulders: the visible palm is measured
        /// and the solve repeated with the miss added to the target.
        /// </summary>
        private void SolveHands(float dt)
        {
            _gripWeight = Mathf.MoveTowards(_gripWeight, _gripsOn && _seated ? 1f : 0f, dt * 5f);
            _gripsOn = false;
            if (_actTrack != null && _act != BodyAction.None) _actTarget = _actTrack();
            float reach = ReachIkWeight();
            // The right hand leaves the wheel for the glovebox or a door, and returns.
            _ikTargetL = _gripL;
            _ikWeightL = _gripWeight;
            _ikTargetR = reach > 0f ? (_gripWeight > 0f ? Vector3.Lerp(_gripR, _actTarget, reach) : _actTarget) : _gripR;
            _ikWeightR = Mathf.Max(_gripWeight, reach);
            bool any = _ikWeightL > 0.001f || _ikWeightR > 0.001f;
            if (!any)
            {
                _skin?.Sync();
                return;
            }
            _fkChest = _chest.localRotation;
            _fkArmL = _armL.localRotation;
            _fkArmR = _armR.localRotation;
            _fkForeL = _foreL.localRotation;
            _fkForeR = _foreR.localRotation;
            PoseHands(_ikTargetL, _ikTargetR);
            if (_skin == null) return;
            _skin.Sync();
            Vector3 aimL = _ikTargetL, aimR = _ikTargetR;
            for (int i = 0; i < 2; i++)
            {
                aimL += (_ikTargetL - _skin.GripL.position) * _ikWeightL;
                aimR += (_ikTargetR - _skin.Grip.position) * _ikWeightR;
                _chest.localRotation = _fkChest;
                _armL.localRotation = _fkArmL;
                _armR.localRotation = _fkArmR;
                _foreL.localRotation = _fkForeL;
                _foreR.localRotation = _fkForeR;
                PoseHands(aimL, aimR);
                _skin.Sync();
            }
        }

        private void PoseHands(Vector3 targetL, Vector3 targetR)
        {
            // Lean in first when a hand's target is beyond the arm (a low handle, the wheel from a reclined seat).
            if (_ikWeightL > 0.001f) LeanToward(_armL, _foreL, false, targetL, _ikWeightL);
            if (_ikWeightR > 0.001f) LeanToward(_armR, _foreR, true, targetR, _ikWeightR);
            if (_ikWeightL > 0.001f) SolveArm(_armL, _foreL, false, targetL, _ikWeightL);
            if (_ikWeightR > 0.001f) SolveArm(_armR, _foreR, true, targetR, _ikWeightR);
        }

        /// <summary>The most the chest bends to bring a shoulder within reach (degrees).</summary>
        private const float MaxReachLean = 25f;

        /// <summary>
        /// Bends the chest about its base, as far as needed (up to <see cref="MaxReachLean"/>), so the
        /// shoulder comes within the arm's reach of <paramref name="target"/>.
        /// </summary>
        private void LeanToward(Transform arm, Transform fore, bool right, Vector3 target, float weight)
        {
            Vector3 gripLocal = right ? CharacterLayout.Grip : new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z);
            float length = ((fore.position - arm.position).magnitude + fore.TransformVector(gripLocal).magnitude) * 0.97f;
            Vector3 pivot = _chest.position;
            Vector3 a = arm.position - pivot;
            if ((target - arm.position).magnitude <= length) return;
            Quaternion full = Quaternion.FromToRotation(a, target - pivot);
            full.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle < 0.01f || float.IsNaN(axis.x)) return;
            float max = Mathf.Min(angle, MaxReachLean);
            // The smallest bend that brings the shoulder within reach (the distance falls as the bend grows).
            float lo = 0f, hi = max;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 shoulder = pivot + Quaternion.AngleAxis(mid, axis) * a;
                if ((target - shoulder).magnitude > length) lo = mid;
                else hi = mid;
            }
            _chest.rotation = Quaternion.AngleAxis(hi * weight, axis) * _chest.rotation;
        }

        /// <summary>
        /// Two-bone IK for one arm in world space: the shoulder stays, the elbow bends in the plane that
        /// holds the target and a pole (down, out and a little back, as elbows hang), and the grip point
        /// of the fist lands on <paramref name="target"/> or as near as the arm reaches. Blended over the pose by <paramref name="weight"/>.
        /// </summary>
        private void SolveArm(Transform arm, Transform fore, bool right, Vector3 target, float weight)
        {
            Vector3 shoulder = arm.position;
            Vector3 elbowNow = fore.position;
            Vector3 gripLocal = right ? CharacterLayout.Grip : new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z);
            float l1 = (elbowNow - shoulder).magnitude;
            float l2 = fore.TransformVector(gripLocal).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f) return;

            Vector3 to = target - shoulder;
            float d = to.magnitude;
            if (d < 1e-4f) return;
            Vector3 dir = to / d;
            d = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 0.02f, l1 + l2 - 0.002f);

            // The elbow points down, outward and slightly back from the chest.
            float side = right ? 1f : -1f;
            Vector3 poleDir = _chest.TransformDirection(new Vector3(side * 0.7f, -1f, -0.45f));
            Vector3 pole = Vector3.ProjectOnPlane(poleDir, dir);
            if (pole.sqrMagnitude < 1e-6f) pole = Vector3.ProjectOnPlane(-_chest.forward, dir);
            pole.Normalize();

            float shoulderAngle = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f));
            Vector3 elbow = shoulder + (dir * Mathf.Cos(shoulderAngle) + pole * Mathf.Sin(shoulderAngle)) * l1;
            Vector3 hand = shoulder + dir * d;
            float inner = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;

            // The upper arm runs along its −Y; the forearm bends towards the upper arm's +Z.
            Vector3 up = (shoulder - elbow).normalized;
            Vector3 fwd = Vector3.ProjectOnPlane(hand - elbow, up);
            if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.ProjectOnPlane(_chest.forward, up);
            Quaternion armIk = Quaternion.LookRotation(fwd.normalized, up);
            Quaternion foreIk = Quaternion.Euler(-(180f - inner), 0f, 0f);

            arm.rotation = Quaternion.Slerp(arm.rotation, armIk, weight);
            fore.localRotation = Quaternion.Slerp(fore.localRotation, foreIk, weight);
        }
    }
}
