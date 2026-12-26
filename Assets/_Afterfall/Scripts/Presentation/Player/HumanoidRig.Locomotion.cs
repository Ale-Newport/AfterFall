using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Locomotion that follows the ground and the direction of travel: side steps and backpedalling when the
    /// body faces one way and moves another (aiming, working), and feet planted on slopes, steps and kerbs.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Feet follow the ground under them (a downward probe per foot); for the survivor.</summary>
        public bool GroundFeet;

        /// <summary>Direction of travel relative to facing (degrees, positive to the right; 180 backwards).</summary>
        private float _moveYaw;

        private float _groundL, _groundR, _pitchL, _pitchR;

        private static int _groundMask = -1;

        /// <summary>Tells the rig which way the body is moving (world space), for side steps and backpedalling.</summary>
        public void SetMoveDirection(Vector3 worldVelocity, float dt)
        {
            worldVelocity.y = 0f;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            float target = worldVelocity.sqrMagnitude > 0.09f && fwd.sqrMagnitude > 0.01f ? Vector3.SignedAngle(fwd, worldVelocity, Vector3.up) : 0f;
            _moveYaw = Mathf.MoveTowardsAngle(_moveYaw, target, 600f * dt);
        }

        /// <summary>
        /// Turns the stepping into the direction of travel: the feet's strides (planted by distance, so they
        /// do not slide) are rotated from straight ahead into it, the hips lead a little and the chest stays
        /// with the facing. Going backwards plays the strides in reverse.
        /// </summary>
        private Pose Strafe(Pose p, float spread)
        {
            float yaw = _moveYaw;
            bool back = Mathf.Abs(yaw) > 100f;
            float hips = back ? Mathf.DeltaAngle(180f, yaw) : yaw;
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            Vector3 l = r * new Vector3(p.FootL.x + spread, 0f, p.FootL.z);
            Vector3 rr = r * new Vector3(p.FootR.x - spread, 0f, p.FootR.z);
            // Side steps never cross the legs.
            p.FootL = new Vector3(Mathf.Min(-spread + l.x, -0.05f), p.FootL.y, l.z);
            p.FootR = new Vector3(Mathf.Max(spread + rr.x, 0.05f), p.FootR.y, rr.z);
            if (back)
            {
                // Backwards: the toes push off at the front of the stride, so the pitch shapes swap sides.
                float pl = p.FootPitchL;
                p.FootPitchL = -p.FootPitchR * 0.5f;
                p.FootPitchR = -pl * 0.5f;
            }
            float lead = Mathf.Clamp(hips * 0.3f, -24f, 24f);
            p.PelvisRot.y += lead;
            p.ChestRot.y -= lead;
            p.HeadRot.y -= lead * 0.2f;
            // Leaning a little into the direction of travel.
            p.ChestRot.z -= Mathf.Clamp(hips * 0.05f, -4f, 4f);
            return p;
        }

        /// <summary>
        /// Puts each foot on the ground under it: a probe below the foot finds the surface, the foot is raised
        /// or lowered to it and tilted to its slope, and the hips drop by the lower foot's depth so the leg reaches.
        /// </summary>
        private Pose PlantFeet(Pose p, bool grounded, float dt)
        {
            if (_groundMask < 0) _groundMask = (1 << Layers.Terrain) | (1 << Layers.Structure) | (1 << Layers.Prop) | 1;
            float tl = 0f, tr = 0f, ptl = 0f, ptr = 0f;
            if (grounded && _air < 0.05f && !_dead)
            {
                Probe(p.FootL, out tl, out ptl);
                Probe(p.FootR, out tr, out ptr);
            }
            float k = Mathf.Clamp01(dt * 14f);
            _groundL = Mathf.Lerp(_groundL, tl, k);
            _groundR = Mathf.Lerp(_groundR, tr, k);
            _pitchL = Mathf.Lerp(_pitchL, ptl, k);
            _pitchR = Mathf.Lerp(_pitchR, ptr, k);
            // A boot on somebody stands on them and not on the ground below.
            float onGround = 1f - _treads, groundR = _groundR * onGround;
            float drop = Mathf.Min(0f, Mathf.Min(_groundL, groundR));
            p.Pelvis.y += drop;
            p.FootL.y += _groundL;
            p.FootR.y += groundR;
            p.FootPitchL += _pitchL;
            p.FootPitchR += _pitchR * onGround;
            return p;
        }

        /// <summary>Ground height under a foot (rig space, relative to the origin) and the ground's pitch along the facing.</summary>
        private void Probe(Vector3 foot, out float height, out float pitch)
        {
            height = 0f;
            pitch = 0f;
            Vector3 at = transform.TransformPoint(new Vector3(foot.x, 0f, foot.z + 0.05f));
            if (!Physics.Raycast(at + Vector3.up * 0.45f, Vector3.down, out RaycastHit hit, 0.9f, _groundMask, QueryTriggerInteraction.Ignore)) return;
            height = Mathf.Clamp(transform.InverseTransformPoint(hit.point).y, -0.32f, 0.32f);
            Vector3 n = transform.InverseTransformDirection(hit.normal);
            // Positive pitch tips the toes down: down a slope ahead, up one.
            pitch = Mathf.Clamp(Mathf.Atan2(n.z, n.y) * Mathf.Rad2Deg, -28f, 28f);
        }
    }
}
