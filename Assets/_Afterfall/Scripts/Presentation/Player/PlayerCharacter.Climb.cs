using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Climbing fixed ladders: getting on at the foot or from the landing at the top, W and S up and down the
    /// rungs (hands and feet on them), stepping off onto the landing at the top or the ground at the foot. The
    /// controller is off while on a ladder; the body is placed from the ladder every frame, so it moves with
    /// the world when the floating origin shifts.
    /// </summary>
    public sealed partial class PlayerCharacter
    {
        /// <summary>Climbing speed along a ladder (m/s).</summary>
        public const float ClimbSpeed = 0.6f;

        private enum ClimbStage { Mount, On, OffTop }

        /// <summary>The ladder the survivor is on (null when not climbing).</summary>
        public Ladder Ladder { get; private set; }

        public bool Climbing => !ReferenceEquals(Ladder, null) || _overSill;

        /// <summary>Where the hands hold and the ankles go this frame while on the rungs (world; for the tour's checks).</summary>
        public HandHold ClimbHandL { get; private set; }
        public HandHold ClimbHandR { get; private set; }
        public Vector3 ClimbAnkleL { get; private set; }
        public Vector3 ClimbAnkleR { get; private set; }

        /// <summary>True while the hands and feet are on the rungs (not getting on or off).</summary>
        public bool OnRungs { get; private set; }

        private ClimbStage _climbStage;
        private float _climbY, _climbBottom, _climbT, _climbDuration;
        private Vector3 _climbFrom, _climbTo;
        private Quaternion _climbFromRot, _climbToRot;

        /// <summary>Gets on <paramref name="ladder"/>: steps to its foot (or from its landing to the top rung) and takes hold.</summary>
        public void StartClimb(Ladder ladder, bool fromTop)
        {
            if (ladder == null || Climbing || Vehicle != null || Flight.Active) return;
            EndAction();
            if (_crouching) ToggleCrouch();
            Ladder = ladder;
            _climbBottom = ladder.GroundY();
            _climbY = fromTop ? ladder.TopY : _climbBottom;
            _cc.enabled = false;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
            BeginMove(ClimbStage.Mount, ladder.Stance(_climbY), ladder.Facing);
        }

        /// <summary>Lets go of the ladder where the survivor is (at its foot, or when killed or the ladder is gone).</summary>
        public void LetGo()
        {
            if (_overSill) LeaveWindow();
            if (!Climbing) return;
            Ladder = null;
            OnRungs = false;
            _yaw = transform.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _cc.enabled = true;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
        }

        private void BeginMove(ClimbStage stage, Vector3 to, Quaternion rotation)
        {
            Transform l = Ladder.transform;
            _climbStage = stage;
            _climbFrom = l.InverseTransformPoint(transform.position);
            _climbTo = l.InverseTransformPoint(to);
            _climbFromRot = transform.rotation;
            _climbToRot = rotation;
            _climbT = 0f;
            _climbDuration = Mathf.Clamp(0.3f + Vector3.Distance(transform.position, to) / 1.3f, 0.45f, 1.5f);
        }

        /// <summary>The frame's climbing, in place of walking; false when not on a ladder (or just stepped off it).</summary>
        private bool UpdateClimb(float dt, bool dead)
        {
            if (_overSill) return UpdateWindowClimb(dt, dead);
            if (!Climbing) return false;
            if (Ladder == null || dead)
            {
                // The ladder was unloaded, or the survivor died on it: they fall.
                LetGo();
                return false;
            }
            Ladder l = Ladder;
            _cc.enabled = false;
            float input = 0f;
            if (_gc.GameplayInputActive) input = _gc.Input.Move.ReadValue<Vector2>().y;
            if (_scriptedMove.sqrMagnitude > 0f) input = _scriptedMove.y;
            float pace = 0f;
            if (_climbStage == ClimbStage.On)
            {
                _climbY = Mathf.Clamp(_climbY + input * ClimbSpeed * dt, _climbBottom, l.TopY);
                transform.SetPositionAndRotation(l.Stance(_climbY), l.Facing);
                if (input > 0.2f && _climbY >= l.TopY - 0.001f) BeginMove(ClimbStage.OffTop, l.LandingPoint, l.LandingFacing);
                else if (input < -0.2f && _climbY <= _climbBottom + 0.001f)
                {
                    LetGo();
                    return false;
                }
            }
            else
            {
                _climbT = Mathf.Min(1f, _climbT + dt / _climbDuration);
                float e = Mathf.SmoothStep(0f, 1f, _climbT);
                transform.SetPositionAndRotation(l.transform.TransformPoint(Vector3.Lerp(_climbFrom, _climbTo, e)), Quaternion.Slerp(_climbFromRot, _climbToRot, e));
                pace = Vector3.Distance(_climbFrom, _climbTo) / _climbDuration;
                if (_climbT >= 1f)
                {
                    if (_climbStage == ClimbStage.Mount) _climbStage = ClimbStage.On;
                    else
                    {
                        // Stepped off onto the landing.
                        LetGo();
                        return false;
                    }
                }
            }
            // Hands and feet take the rungs as the body arrives at the ladder, and leave them as it steps off.
            OnRungs = _climbStage == ClimbStage.On || (_climbStage == ClimbStage.Mount && (1f - _climbT) * _climbDuration <= .25f);
            if (OnRungs)
            {
                l.Limbs(_climbY, _climbBottom, out Vector3 ankleL, out Vector3 ankleR, out HandHold handL, out HandHold handR);
                ClimbAnkleL = ankleL;
                ClimbAnkleR = ankleR;
                ClimbHandL = handL;
                ClimbHandR = handR;
                Rig.SetClimb(ankleL, ankleR, handL, handR, l.AtStiles(_climbY));
            }
            _yaw = transform.eulerAngles.y;
            HorizontalSpeed = 0f;
            IsSprinting = false;
            Rig.SetDead(false);
            Rig.SetHeldItem(null);
            Rig.Animate(OnRungs ? 0f : Mathf.Min(pace, WalkSpeed), false, true, dt);
            _gc.Session.ReportPlayerTransform(transform.position.ToSim(), _yaw, new PlayerActivity { Moving = Mathf.Abs(input) > 0.2f || pace > 0.3f });
            return true;
        }
    }
}
