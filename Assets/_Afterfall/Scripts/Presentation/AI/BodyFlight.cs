using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A body in the air after a car has struck it: it flies in an arc of its own, pitches forward or, thrown hard, goes over once,
    /// stops at a wall, and slides out where it lands. Moves a root and tumbles the figure under it; the figure falls by its own animation.
    /// </summary>
    public struct BodyFlight
    {
        private const float Gravity = 9.81f, MostSeconds = 4f;

        private Vector3 _velocity, _axis;
        private float _flat, _time, _air;
        private bool _landed;

        /// <summary>Whether the body is still moving.</summary>
        public bool Active { get; private set; }

        /// <summary>
        /// Starts a flight with the velocity (m/s, world) the body leaves the bumper with. Those of a crowd are thrown from nearly
        /// the same place: by <paramref name="who"/> it is, each goes a little its own way.
        /// </summary>
        public void Begin(Transform root, Vector3 velocity, long who)
        {
            ImpactRules.Scatter(who, out float aside, out float lift, out float askew);
            velocity = Quaternion.AngleAxis(aside, Vector3.up) * velocity;
            velocity.y *= lift;
            _velocity = velocity;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            _flat = flat.magnitude;
            _axis = Axis(root, flat, askew);
            _air = Mathf.Max(0.25f, 2f * velocity.y / Gravity);
            _time = 0f;
            _landed = false;
            Active = true;
        }

        /// <summary>One step. Returns true in the step that brings it to rest.</summary>
        public bool Step(Transform root, Transform figure, float dt)
        {
            if (!Active) return false;
            _time += dt;
            Vector3 at = root.position, step = _velocity * dt;
            Vector3 flat = new Vector3(step.x, 0f, step.z);
            // What stands in the way stops it: a wall, a tree, a parked car, but not the one that threw it.
            if (flat.sqrMagnitude > 1e-6f && Physics.SphereCast(at + Vector3.up * 0.7f, 0.25f, flat.normalized, out RaycastHit wall, flat.magnitude + 0.05f,
                    (Layers.SolidMask | 1 << Layers.Vehicle) & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < 0.6f
                && (wall.rigidbody == null || wall.rigidbody.linearVelocity.sqrMagnitude < 1f))
            {
                _velocity.x = wall.normal.x * 0.8f;
                _velocity.z = wall.normal.z * 0.8f;
                step = new Vector3(0f, step.y, 0f);
            }
            at += step;
            bool ground = Physics.Raycast(new Vector3(at.x, at.y + 1.4f, at.z), Vector3.down, out RaycastHit floor, 6f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            if (!_landed)
            {
                _velocity.y -= Gravity * dt;
                if (ground && _velocity.y <= 0f && at.y <= floor.point.y + 0.02f)
                {
                    _landed = true;
                    _velocity = new Vector3(_velocity.x, 0f, _velocity.z) * ImpactRules.SlideShare;
                }
            }
            if (_landed)
            {
                if (ground) at.y = floor.point.y;
                _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, ImpactRules.SlideBrake * dt);
            }
            root.position = at;
            Tumble(figure, _axis, _flat, _time / _air);
            if ((!_landed || _velocity.sqrMagnitude > 0.04f) && _time < MostSeconds) return false;
            End(figure);
            return true;
        }

        /// <summary>What a body that flies <paramref name="way"/> turns about, in the space of its root: across its way, <paramref name="askew"/> degrees off.</summary>
        internal static Vector3 Axis(Transform root, Vector3 way, float askew) => way.sqrMagnitude < 0.01f ? Vector3.right
            : root.InverseTransformDirection(Quaternion.AngleAxis(askew, Vector3.up) * Vector3.Cross(Vector3.up, way.normalized));

        /// <summary>
        /// Turns the figure about the middle of the body, which sinks as it lies down; it comes down as it falls by itself.
        /// <paramref name="share"/>: how much of its time in the air is over.
        /// </summary>
        internal static void Tumble(Transform figure, Vector3 axis, float flat, float share)
        {
            float t = Mathf.Clamp01(share);
            if (t >= 1f)
            {
                figure.localPosition = Vector3.zero;
                figure.localRotation = Quaternion.identity;
                return;
            }
            Quaternion turned = Quaternion.AngleAxis(ImpactRules.Pitched(flat, t), axis);
            Vector3 middle = Vector3.up * Mathf.Lerp(0.95f, 0.25f, t);
            figure.localRotation = turned;
            figure.localPosition = middle - turned * middle;
        }

        /// <summary>Breaks it off where it is.</summary>
        public void End(Transform figure)
        {
            if (!Active) return;
            Active = false;
            figure.localPosition = Vector3.zero;
            figure.localRotation = Quaternion.identity;
        }
    }
}
