using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Feet among the dead: whoever walks or stands where a body lies, survivor or infected, sets the foot on its trunk and not
    /// through it. It asks <see cref="LyingBodies"/> and casts no ray, so a crowd can afford it.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        private bool _amongBodies;
        private float _bodiesLookup, _onBodyL, _onBodyR;

        /// <summary>How much higher than the ground the whole body stands, with both feet on somebody (metres).</summary>
        public float StandsOnBody { get; private set; }

        /// <summary>How much higher than its place the whole body is drawn: up on somebody, or down on the ground below the NavMesh (metres).</summary>
        public float Lifted => StandsOnBody + _hipsOff;

        /// <summary>Raises each foot that comes down on a body, and the hips when both do.</summary>
        private Pose StandOnBodies(Pose p, bool grounded, float dt)
        {
            _bodiesLookup -= dt;
            if (_bodiesLookup <= 0f)
            {
                // Whether anybody lies near at all changes slowly.
                _bodiesLookup = 0.2f;
                _amongBodies = LyingBodies.Near(transform.position);
            }
            float l = 0f, r = 0f;
            if (_amongBodies && grounded && _air < 0.05f)
            {
                l = LyingBodies.Rise(UnderFoot(p.FootL));
                r = LyingBodies.Rise(UnderFoot(p.FootR));
            }
            float k = Mathf.Clamp01(dt * 14f);
            _onBodyL = Mathf.Lerp(_onBodyL, l, k);
            _onBodyR = Mathf.Lerp(_onBodyR, r, k);
            // A boot that stamps on somebody finds its own height.
            float right = _onBodyR * (1f - _treads);
            StandsOnBody = Mathf.Min(_onBodyL, right);
            p.FootL.y += _onBodyL;
            p.FootR.y += right;
            p.Pelvis.y += StandsOnBody;
            return p;
        }

        /// <summary>The place on the ground below the middle of a foot (world).</summary>
        private Vector3 UnderFoot(Vector3 foot) => transform.TransformPoint(new Vector3(foot.x, 0f, foot.z + 0.05f));
    }
}
