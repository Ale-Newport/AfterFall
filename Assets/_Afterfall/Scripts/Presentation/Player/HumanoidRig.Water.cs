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
        private const float DipTip = 98f, DipTipHung = 58f;

        /// <summary>How deep under its handle the mouth of a hung vessel is once it is tipped, as a share of its height.</summary>
        private const float HungUnder = 0.42f;

        /// <summary>How far under the surface the hand holds a vessel that lies in it, so that the mouth is under too (m).</summary>
        private const float HandUnder = 0.04f;

        /// <summary>Where the palms of hands that bring water to the mouth are, from the joint of the head and in its own axes (m).</summary>
        private static readonly Vector3 AtChin = new Vector3(0f, -0.09f, 0.115f);

        private bool AtWater => _act == BodyAction.Dip || _act == BodyAction.Scoop;

        /// <summary>The water before the survivor, in the body's own space: at arm's length, however low they have to bend for it.</summary>
        private Vector3 WaterTarget()
        {
            if (!_actHasTarget) return new Vector3(0.1f, 0f, 0.48f);
            Vector3 l = transform.InverseTransformPoint(_actTarget);
            // Two hands do not come as far out as one.
            if (_act == BodyAction.Scoop) l.z -= 0.06f;
            return new Vector3(Mathf.Clamp(l.x, -0.05f, 0.25f), Mathf.Clamp(l.y, -0.55f, 0.9f), Mathf.Clamp(l.z, 0.28f, 0.6f));
        }

        private Pose AtWaterPose(Pose b, float t)
        {
            // Whoever stands in it to the hips need not kneel.
            float level = WaterTarget().y, low = 1f - Mathf.Clamp01((level - 0.1f) / 0.6f);
            // The left foot is at the edge, the right knee down behind it. On a steep bank there is no room for the knee: both feet
            // are under the body there, as when squatting.
            float steep = Mathf.Clamp01((-0.14f - level) / 0.18f), knee = low * (1f - steep);
            Pose p = b;
            // For both hands in the water they sit down on the heel.
            float sit = _act == BodyAction.Scoop ? 0.08f * (1f - 0.5f * steep) : 0f, hips = CharacterLayout.PelvisY - Mathf.Lerp(0.06f, Mathf.Lerp(0.44f, 0.5f, steep) + sit, low);
            p.Pelvis = new Vector3(b.Pelvis.x, Mathf.Min(b.Pelvis.y, hips), b.Pelvis.z - 0.06f);
            p.PelvisRot = new Vector3(Mathf.Lerp(8f, 20f, low), 0f, 0f);
            p.ChestRot = new Vector3(Mathf.Lerp(18f, 34f, low), 0f, 0f);
            p.HeadRot = new Vector3(-12f, 0f, 0f);
            p.FootL = new Vector3(b.FootL.x - 0.05f, CharacterLayout.AnkleY, Mathf.Lerp(0.06f, Mathf.Lerp(0.14f, 0.08f, steep), low));
            p.FootR = new Vector3(b.FootR.x + 0.05f, CharacterLayout.AnkleY + 0.07f * knee, Mathf.Lerp(-0.08f, Mathf.Lerp(-0.3f, -0.02f, steep), low));
            p.FootPitchL = 0f;
            p.FootPitchR = Mathf.Lerp(8f, Mathf.Lerp(42f, 10f, steep), low);
            p.ArmL = p.ArmR = new Vector3(-50f, 0f, 0f);
            p.ArmL.z = -8f;
            p.ArmR.z = 8f;
            p.ForeL = p.ForeR = -30f;
            return Blend(b, p, Env(t, 0.26f, 0.26f));
        }

        /// <summary>How far under the vessel is at a moment of <see cref="BodyAction.Dip"/> (0..1): it goes in just before the contact.</summary>
        private static float Under(float t) => Ease((t - 0.32f) / 0.12f) * (1f - Ease((t - 0.64f) / 0.1f));

        /// <summary>How far the cupped hands are on their way from the water to the mouth at a moment of <see cref="BodyAction.Scoop"/> (0..1).</summary>
        private static float ToMouth(float t) => Ease((t - 0.42f) / 0.2f) * (1f - Ease((t - 0.8f) / 0.14f));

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
                right = water + new Vector3(0.03f, hangs + Mathf.Lerp(0.16f, -HandUnder, Under(t)), 0f);
                // The other hand on the ground beside the knee, before the water.
                left = new Vector3(-0.27f, 0f, Mathf.Min(0.34f, water.z - 0.12f));
                Footing beside = default;
                Probe(left, ref beside, out float ground, out _);
                left.y = ground + 0.045f;
                holdL = new HandHold(transform.TransformPoint(left), -transform.up, transform.TransformDirection(new Vector3(-0.35f, 0f, 1f)).normalized);
                holdR.Point = transform.TransformPoint(right);
                // Standing in it there is no ground to lean on.
                _ikWeightL = water.y - ground > 0.2f || water.y < -0.4f ? 0f : weight;
            }
            else
            {
                // Down into the water, cupped side by side, up to the mouth, and down again.
                float up = ToMouth(t);
                // Before the chin of a head that is bowed to it: the fingers end at the mouth and do not cover the eyes.
                Vector3 mouth = transform.InverseTransformPoint((_skin != null ? _skin.Head.position : _head.position) + _head.rotation * AtChin);
                Vector3 cup = Vector3.Lerp(water + new Vector3(0f, Mathf.Lerp(0.12f, -0.015f, Ease((t - 0.24f) / 0.1f)), 0f), mouth, up);
                float apart = Mathf.Lerp(0.05f, 0.042f, up);
                right = cup + new Vector3(apart, 0f, 0f);
                left = cup - new Vector3(apart, 0f, 0f);
                // Palms up, the edges of the hands together; at the mouth the fingers lie across each other.
                Vector3 ahead = Vector3.Lerp(new Vector3(0f, -0.25f, 1f), new Vector3(0f, 0.6f, 0.35f), up), palm = Vector3.Lerp(new Vector3(0f, 1f, 0.2f), new Vector3(0f, 0.8f, -0.55f), up);
                float across = Mathf.Lerp(0.1f, 0.75f, up);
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

        /// <summary>How far both hands together bend the trunk down to the water (degrees), and how much of the arms' length they use: the wrists are bent.</summary>
        private const float MostBent = 62f, ArmsUsed = 0.69f;

        /// <summary>
        /// Bends the chest straight forward, as far as it takes to bring both shoulders within reach of the water. Leaning after each
        /// hand by itself would turn the trunk to and fro between them.
        /// </summary>
        private void BendToWater()
        {
            float weight = _ikWeightR;
            if (weight <= 0.001f) return;
            float length = ((_foreR.position - _armR.position).magnitude + _foreR.TransformVector(CharacterLayout.Grip).magnitude) * ArmsUsed;
            Vector3 pivot = _chest.position, axis = transform.right, a = (_armL.position + _armR.position) * 0.5f - pivot;
            Vector3 way = (_ikTargetL + _ikTargetR) * 0.5f - pivot;
            // The shoulders are as far to the sides as the hands are not.
            float aside = Mathf.Max(0f, Vector3.Distance(_armL.position, _armR.position) - Vector3.Distance(_ikTargetL, _ikTargetR)) * 0.5f;
            float reach = Mathf.Sqrt(Mathf.Max(0.01f, length * length - aside * aside));
            if ((way - a).magnitude <= reach) return;
            float lo = 0f, hi = MostBent;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if ((way - Quaternion.AngleAxis(mid, axis) * a).magnitude > reach) lo = mid;
                else hi = mid;
            }
            _chest.rotation = Quaternion.AngleAxis(hi * weight, axis) * _chest.rotation;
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
