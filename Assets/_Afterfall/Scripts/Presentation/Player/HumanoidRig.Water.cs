using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// At open water: down on one knee, the hand solved onto the surface before the survivor. A bottle is held under with its mouth
    /// ahead until it is full; without one both hands bring water to the mouth.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>How far a vessel is tipped to fill: one that stands in the palm, and one that hangs by its handle (degrees).</summary>
        private const float DipTip = 76f, DipTipHung = 50f;

        /// <summary>How deep under its handle the mouth of a hung vessel is once it is tipped, as a share of its height.</summary>
        private const float HungUnder = 0.55f;

        private bool AtWater => _act == BodyAction.Dip || _act == BodyAction.Scoop;

        /// <summary>The water before the survivor, in the body's own space: at arm's length, however low they have to bend for it.</summary>
        private Vector3 WaterTarget()
        {
            if (!_actHasTarget) return new Vector3(0.1f, 0f, 0.48f);
            Vector3 l = transform.InverseTransformPoint(_actTarget);
            return new Vector3(Mathf.Clamp(l.x, -0.05f, 0.25f), Mathf.Clamp(l.y, -0.3f, 0.9f), Mathf.Clamp(l.z, 0.4f, 0.6f));
        }

        private Pose AtWaterPose(Pose b, float t)
        {
            // Whoever stands in it to the hips need not kneel.
            float level = WaterTarget().y, low = 1f - Mathf.Clamp01((level - 0.1f) / 0.6f);
            Pose p = b;
            // Down a steep bank the hips sink lower still.
            float hips = CharacterLayout.PelvisY - Mathf.Lerp(0.06f, 0.47f, low) - Mathf.Clamp((-0.06f - level) * 0.6f, 0f, 0.09f);
            p.Pelvis = new Vector3(b.Pelvis.x, Mathf.Min(b.Pelvis.y, hips), b.Pelvis.z - 0.06f);
            p.PelvisRot = new Vector3(Mathf.Lerp(8f, 20f, low), 0f, 0f);
            p.ChestRot = new Vector3(Mathf.Lerp(18f, 34f, low), 0f, 0f);
            p.HeadRot = new Vector3(-12f, 0f, 0f);
            // The left foot at the edge, the right knee down behind it.
            p.FootL = new Vector3(b.FootL.x - 0.05f, CharacterLayout.AnkleY, Mathf.Lerp(0.06f, 0.14f, low));
            p.FootR = new Vector3(b.FootR.x + 0.05f, CharacterLayout.AnkleY, Mathf.Lerp(-0.08f, -0.3f, low));
            p.FootPitchL = 0f;
            p.FootPitchR = Mathf.Lerp(8f, 42f, low);
            p.ArmL = p.ArmR = new Vector3(-50f, 0f, 0f);
            p.ArmL.z = -8f;
            p.ArmR.z = 8f;
            p.ForeL = p.ForeR = -30f;
            return Blend(b, p, Env(t, 0.26f, 0.26f));
        }

        /// <summary>How far under the vessel is at a moment of <see cref="BodyAction.Dip"/> (0..1): it goes in just before the contact.</summary>
        private static float Under(float t) => Ease((t - 0.32f) / 0.12f) * (1f - Ease((t - 0.64f) / 0.1f));

        private void PlaceHandsInWater()
        {
            if (!AtWater || _dead || _down || _seated) return;
            float t = Mathf.Clamp01(_actT / BodyActions.Duration(_act)), weight = Env(t, 0.28f, 0.24f) * _actWeight;
            if (weight <= 0f) return;
            Vector3 water = WaterTarget(), right, left;
            HandHold holdR = default, holdL;
            if (_act == BodyAction.Dip)
            {
                float hangs = _carry == Carry.Hung ? _hungDrop * HungUnder : 0f;
                right = water + new Vector3(0.03f, Mathf.Lerp(hangs + 0.16f, hangs + 0.03f, Under(t)), 0f);
                // The other hand on the ground beside the knee.
                left = new Vector3(-0.27f, Mathf.Max(water.y, water.y * 0.6f) + 0.045f, 0.34f);
                holdL = new HandHold(transform.TransformPoint(left), -transform.up, transform.TransformDirection(new Vector3(-0.35f, 0f, 1f)).normalized);
                holdR.Point = transform.TransformPoint(right);
                // Standing in it there is no ground to lean on.
                _ikWeightL = water.y > 0.2f ? 0f : weight;
            }
            else
            {
                // Down into the water, cupped side by side, up to the mouth, and down again.
                float up = Ease((t - 0.42f) / 0.2f) * (1f - Ease((t - 0.8f) / 0.14f));
                Vector3 mouth = transform.InverseTransformPoint(MouthHold(0.1f).Point) + Vector3.down * 0.035f;
                Vector3 cup = Vector3.Lerp(water + new Vector3(0f, Mathf.Lerp(0.12f, -0.015f, Ease((t - 0.24f) / 0.1f)), 0f), mouth, up);
                float apart = Mathf.Lerp(0.05f, 0.042f, up);
                right = cup + new Vector3(apart, 0f, 0f);
                left = cup - new Vector3(apart, 0f, 0f);
                // Palms up, the edges of the hands together; at the mouth the fingers lie across each other.
                Vector3 ahead = Vector3.Lerp(new Vector3(0f, -0.25f, 1f), new Vector3(0f, 0.55f, 0.5f), up), palm = Vector3.Lerp(new Vector3(0f, 1f, 0.2f), new Vector3(0f, 0.8f, -0.55f), up);
                float across = Mathf.Lerp(0.1f, 0.5f, up);
                holdR = new HandHold(transform.TransformPoint(right), transform.TransformDirection(palm + Vector3.left * 0.35f).normalized, transform.TransformDirection(ahead + Vector3.left * across).normalized);
                holdL = new HandHold(transform.TransformPoint(left), transform.TransformDirection(palm + Vector3.right * 0.35f).normalized, transform.TransformDirection(ahead + Vector3.right * across).normalized);
                _ikWeightL = weight;
            }
            _holdR = holdR;
            _holdL = holdL;
            _ikTargetR = holdR.Point;
            _ikTargetL = holdL.Point;
            _ikWeightR = weight;
        }

        /// <summary>A vessel held under lies with its mouth ahead, so that the water runs in.</summary>
        private Quaternion Dipped(Quaternion upright)
        {
            if (_act != BodyAction.Dip) return upright;
            float k = Under(Mathf.Clamp01(_actT / BodyActions.Duration(_act))) * _actWeight;
            return k <= 0f ? upright : Quaternion.AngleAxis(k * (_carry == Carry.Hung ? DipTipHung : DipTip), transform.right) * upright;
        }

        /// <summary>A hand that lies flat or is cupped, and does not close round what it is put to.</summary>
        private bool HeldOpen(bool right, out float curl)
        {
            curl = _act == BodyAction.Scoop ? 0.3f : _act == BodyAction.Kindle ? 0.4f : _leafOn ? 0.18f : 0.12f;
            return _leafOn || _act == BodyAction.Scoop || (!right && (_act == BodyAction.Dip || _act == BodyAction.Kindle));
        }
    }
}
