using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Lighting a fire: down on the heels before it, or bent over a brazier, the flame is struck above the kindling and held down to
    /// it, the other hand cupped round it. Both hands are solved onto the kindling itself.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Where the flame is held to, in the body's own space, as far as arms reach from there.</summary>
        private Vector3 KindlingTarget()
        {
            if (!_actHasTarget) return new Vector3(0.05f, 0.2f, 0.5f);
            Vector3 l = transform.InverseTransformPoint(_actTarget);
            return new Vector3(Mathf.Clamp(l.x, -0.15f, 0.25f), Mathf.Clamp(l.y, 0.06f, 1.15f), Mathf.Clamp(l.z, 0.35f, 0.68f));
        }

        private Pose KindlePose(Pose b, float t)
        {
            float high = Mathf.Clamp01((KindlingTarget().y - 0.25f) / 0.6f);
            Pose p = b;
            p.Pelvis = new Vector3(b.Pelvis.x, Mathf.Min(b.Pelvis.y, CharacterLayout.PelvisY - Mathf.Lerp(0.43f, 0.05f, high)), b.Pelvis.z - 0.05f);
            p.PelvisRot = new Vector3(Mathf.Lerp(18f, 6f, high), b.PelvisRot.y, 0f);
            p.ChestRot = new Vector3(Mathf.Lerp(32f, 16f, high), 0f, 0f);
            p.HeadRot = new Vector3(Mathf.Lerp(0f, 14f, high), 0f, 0f);
            p.FootL = new Vector3(b.FootL.x - 0.05f, CharacterLayout.AnkleY, 0.12f);
            // On its toes, the heel off the ground.
            p.FootR = new Vector3(b.FootR.x + 0.05f, CharacterLayout.AnkleY + Mathf.Lerp(0.055f, 0.01f, high), Mathf.Lerp(-0.16f, -0.08f, high));
            p.FootPitchL = 0f;
            p.FootPitchR = Mathf.Lerp(30f, 8f, high);
            Vector3 fire = KindlingTarget();
            AimArm(ref p, true, fire + new Vector3(0.05f, 0.05f, 0f));
            AimArm(ref p, false, fire + new Vector3(-0.08f, 0.04f, 0f));
            return Blend(b, p, Env(t, 0.25f, 0.2f));
        }

        private void PlaceKindlingHands()
        {
            if (_act != BodyAction.Kindle || !_actHasTarget || _dead || _down || _seated) return;
            float t = Mathf.Clamp01(_actT / BodyActions.Duration(_act)), weight = Env(t, 0.24f, 0.2f) * _actWeight;
            if (weight <= 0f) return;
            // Struck with a flick of the right hand, then down to the kindling, where the flame is at the contact.
            float above = 1f - Ease((t - 0.4f) / 0.14f), flick = Mathf.Clamp01(1f - Mathf.Abs(t - 0.33f) / 0.07f);
            Vector3 fire = KindlingTarget();
            Vector3 right = fire + new Vector3(0.04f + 0.1f * flick, 0.02f + 0.13f * above, -0.02f), left = fire + new Vector3(-0.075f, 0.015f + 0.1f * above, -0.03f);
            _holdR = new HandHold(transform.TransformPoint(right), Vector3.zero, Vector3.zero);
            _holdL = new HandHold(transform.TransformPoint(left), transform.TransformDirection(new Vector3(1f, 0.1f, 0.25f)).normalized, transform.TransformDirection(new Vector3(0.1f, 0.25f, 1f)).normalized);
            _ikTargetR = _holdR.Point;
            _ikTargetL = _holdL.Point;
            _ikWeightR = _ikWeightL = weight;
        }
    }
}
