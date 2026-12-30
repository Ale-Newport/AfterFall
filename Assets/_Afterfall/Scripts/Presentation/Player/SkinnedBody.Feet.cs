using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class SkinnedBody
    {
        private struct Leg
        {
            public Transform Hip, Knee, Ankle;
            public Quaternion Rest;
        }

        private Leg _leftLeg, _rightLeg;

        private void BindLeg(bool left, Transform rig, Transform hip, Transform knee, Transform ankle)
        {
            var leg = new Leg { Hip = hip, Knee = knee, Ankle = ankle, Rest = Quaternion.Inverse(rig.rotation) * ankle.rotation };
            if (left) _leftLeg = leg;
            else _rightLeg = leg;
        }

        // The pelvis offset, thigh spacing and shin ratio differ between the two models.
        // Finish on the rendered chain after the final spine/arm pass. Never stretch a bone.
        internal void SettleFoot(bool right, Vector3 at, Quaternion facing)
        {
            Leg leg = right ? _rightLeg : _leftLeg;
            if (leg.Hip == null) return;
            Vector3 hip = leg.Hip.position, upper = leg.Knee.position - hip, ray = at - hip;
            float a = upper.magnitude, b = Vector3.Distance(leg.Knee.position, leg.Ankle.position);
            float d = Mathf.Clamp(ray.magnitude, Mathf.Abs(a - b) + .001f, a + b - .0001f);
            Vector3 dir = ray.normalized;
            float along = (a * a + d * d - b * b) / (2f * d);
            Vector3 forward = Vector3.ProjectOnPlane(facing * Vector3.forward, dir).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(upper, dir);
            if (Vector3.Dot(bend, forward) <= .005f) bend = forward;
            Vector3 thigh = dir * along + (bend.normalized + forward).normalized * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            leg.Hip.rotation = Quaternion.FromToRotation(upper, thigh) * leg.Hip.rotation;
            leg.Knee.rotation = Quaternion.FromToRotation(leg.Ankle.position - leg.Knee.position, dir * d - thigh) * leg.Knee.rotation;
            leg.Ankle.rotation = facing * leg.Rest;
        }
    }
}
