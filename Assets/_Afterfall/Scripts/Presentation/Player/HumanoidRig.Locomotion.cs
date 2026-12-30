using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Locomotion that follows the ground and the direction of travel: side steps and backpedalling when the
    /// body faces one way and moves another (aiming, working), and feet planted on slopes, steps and kerbs.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Feet follow the ground under them (a downward probe per foot): the survivor's always, those of others close by (<see cref="FeelGround"/>).</summary>
        public bool GroundFeet;

        /// <summary>From how near the feet of others are put on the ground, and how far away they are let go again (metres from the camera).</summary>
        private const float FeetSeen = 20f, FeetLost = 24f;

        /// <summary>So far a foot of theirs comes along before the ground is felt anew (m), and so long nothing is taken to change under one that stands (s).</summary>
        private const float FeelEvery = 0.06f, FeelAgain = 0.5f;

        /// <summary>One of many, who walks on the NavMesh: that lies a hand or so off the real ground, under it as well as over it.</summary>
        private bool _ofMany;

        /// <summary>The feet are not simply where the pose has them.</summary>
        private bool _planted;

        /// <summary>How far the hips are above their place for the feet to be on the ground (m, negative below it).</summary>
        private float _hipsOff;

        /// <summary>The ground under a foot as it was felt last (world).</summary>
        private struct Footing
        {
            public Vector3 At, Normal;
            public float Height, Until;
            public bool Found;
        }

        private Footing _underL, _underR;

        /// <summary>Where the body was when its feet were planted last, when that was, and whether they felt the ground then.</summary>
        private Vector3 _stoodAt;
        private float _stood = -1f;
        private bool _felt;

        /// <summary>How many times the ground has been felt for by all feet together (for the scripted tour to see what a crowd costs).</summary>
        public static int GroundRays { get; private set; }

        /// <summary>
        /// For everybody but the survivor, before they are posed: has the feet on the ground while they are near enough to the
        /// camera to be looked at. The way there and back is eased. <paramref name="stands"/>: not in the air, and not moved by anybody else.
        /// </summary>
        public void FeelGround(bool stands, float squaredRange)
        {
            _ofMany = true;
            float seen = GroundFeet ? FeetLost : FeetSeen;
            GroundFeet = stands && squaredRange < seen * seen;
        }

        /// <summary>Direction of travel relative to facing (degrees, positive to the right; 180 backwards).</summary>
        private float _moveYaw;

        private float _groundL, _groundR, _pitchL, _pitchR;

        private static int _groundMask = -1;

        /// <summary>Tells the rig which way the body is moving (world space), for side steps and backpedalling.</summary>
        public void SetMoveDirection(Vector3 worldVelocity, float dt)
        {
            Travel(worldVelocity, dt);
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
            bool feels = GroundFeet && grounded && _air < 0.05f && !_dead;
            if (_ofMany) KeepFeet(feels);
            if (!feels && !_planted) return p;
            float tl = 0f, tr = 0f, ptl = 0f, ptr = 0f;
            if (feels)
            {
                Probe(p.FootL, ref _underL, out tl, out ptl);
                Probe(p.FootR, ref _underR, out tr, out ptr);
            }
            float k = Mathf.Clamp01(dt * 14f);
            _groundL = Mathf.Lerp(_groundL, tl, k);
            _groundR = Mathf.Lerp(_groundR, tr, k);
            _pitchL = Mathf.Lerp(_pitchL, ptl, k);
            _pitchR = Mathf.Lerp(_pitchR, ptr, k);
            _planted = feels || Mathf.Abs(_groundL) + Mathf.Abs(_groundR) > 0.001f || Mathf.Abs(_pitchL) + Mathf.Abs(_pitchR) > 0.1f;
            if (!_planted) LeaveGround();
            return Planted(p);
        }

        /// <summary>
        /// Who comes off the NavMesh, or back on to it, at a street door or a window, is put on the real ground from one frame to
        /// the next, or a hand above it. The feet were on the ground before and are after it: they stay where they are.
        /// </summary>
        private void KeepFeet(bool feels)
        {
            Vector3 at = transform.position;
            float up = at.y - _stoodAt.y, x = at.x - _stoodAt.x, z = at.z - _stoodAt.z, way = Mathf.Sqrt(x * x + z * z);
            // Steeper than any way they walk; and neither put somewhere else, nor on their feet again after a fall.
            if ((feels || _felt) && Time.time - _stood < 0.25f && way < 1f && Mathf.Abs(up) < 0.4f && Mathf.Abs(up) > 0.03f + way * 1.2f)
            {
                _groundL = Mathf.Clamp(_groundL - up, -0.32f, 0.32f);
                _groundR = Mathf.Clamp(_groundR - up, -0.32f, 0.32f);
                _planted = true;
            }
            _stoodAt = at;
            _stood = Time.time;
            _felt = feels;
        }

        /// <summary>The pose with the feet where they were found to stand.</summary>
        private Pose Planted(Pose p)
        {
            // A boot on somebody stands on them and not on the ground below.
            float onGround = 1f - _treads, groundR = _groundR * onGround, drop = Mathf.Min(_groundL, groundR);
            // The survivor's place is the ground itself; the NavMesh may also run below it, on a stair say.
            if (!_ofMany) drop = Mathf.Min(0f, drop);
            _hipsOff = drop;
            p.Pelvis.y += drop;
            p.FootL.y += _groundL;
            p.FootR.y += groundR;
            p.FootPitchL += _pitchL;
            p.FootPitchR += _pitchR * onGround;
            return p;
        }

        /// <summary>The feet are where the pose has them.</summary>
        private void LeaveGround()
        {
            _planted = false;
            _groundL = _groundR = _pitchL = _pitchR = _hipsOff = 0f;
        }

        /// <summary>Whoever gets up stands on the ground of that place at once, and not as they stood where they fell.</summary>
        private void FindFooting(Pose standing)
        {
            LeaveGround();
            if (!GroundFeet) return;
            _planted = true;
            Probe(standing.FootL, ref _underL, out _groundL, out _pitchL);
            Probe(standing.FootR, ref _underR, out _groundR, out _pitchR);
        }

        /// <summary>
        /// Ground height under a foot (rig space, relative to the origin) and the ground's pitch along the facing. A crowd's feet do
        /// not ask again while they stand: the rays of ninety infected are those of the feet that swing.
        /// </summary>
        private void Probe(Vector3 foot, ref Footing under, out float height, out float pitch)
        {
            height = 0f;
            pitch = 0f;
            Vector3 at = transform.TransformPoint(new Vector3(foot.x, 0f, foot.z + 0.05f)), gone = at - under.At;
            if (!_ofMany || Time.time >= under.Until || gone.x * gone.x + gone.z * gone.z > FeelEvery * FeelEvery || Mathf.Abs(gone.y) > 0.2f)
            {
                GroundRays++;
                under.At = at;
                under.Until = Time.time + FeelAgain;
                under.Found = Physics.Raycast(at + Vector3.up * 0.45f, Vector3.down, out RaycastHit hit, 0.9f, GroundMask, QueryTriggerInteraction.Ignore);
                under.Height = hit.point.y;
                under.Normal = hit.normal;
                gone = Vector3.zero;
            }
            if (!under.Found) return;
            // On a slope the ground goes on rising or falling between one ray and the next.
            float surface = under.Height - (under.Normal.x * gone.x + under.Normal.z * gone.z) / Mathf.Max(0.3f, under.Normal.y);
            height = Mathf.Clamp(transform.InverseTransformPoint(new Vector3(at.x, surface, at.z)).y, -0.32f, 0.32f);
            Vector3 n = transform.InverseTransformDirection(under.Normal);
            // Positive pitch tips the toes down: down a slope ahead, up one.
            pitch = Mathf.Clamp(Mathf.Atan2(n.z, n.y) * Mathf.Rad2Deg, -28f, 28f);
        }

        private static int GroundMask => _groundMask >= 0 ? _groundMask : _groundMask = (1 << Layers.Terrain) | (1 << Layers.Structure) | (1 << Layers.Prop) | 1;
    }
}
