using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class HumanoidRig
    {
        private Vector3 _leaving, _leavingL, _rim;
        private Quaternion _atMouth;
        private float _sip;

        private bool _drawer;
        private bool PullingDrawer => _drawer && _survivor && _act == BodyAction.Reach && !_seated;

        private Pose TakeAtHeight(Pose standing, Vector3 target, float t)
        {
            float low = 1f - Ease((target.y - .15f) / .86f);
            float high = Ease((target.y - 1.15f) / .64f);
            float gaze = Env(t, .21f, .29f), weight = Env(t, .44f, .4f);
            float forward = Ease((target.z - .28f) / .34f);
            float rise = Ease((t - .51f) / .23f);
            Pose p = standing;
            p.Pelvis.y = Hips(p, .028f + low * .405f - high * .028f);
            p.Pelvis.z += -.068f * low + .035f * high;
            p.Pelvis.x -= .042f * low;
            p.PelvisRot += new Vector3(3f + 15f * low - high * 4f, -7f, -3f * low);
            p.ChestRot += new Vector3(10f + 23f * low + 5f * forward - 12f * high, -10f, 9f * high - 6f * low);
            p.ArmL = new Vector3(-8f - low * 23f + high * 17f, 0f, -13f - low * 5f);
            p.ForeL = -21f - 19f * low;
            p.ArmR = new Vector3(Mathf.Lerp(-17f - high * 68f, -21f, rise), -9f, 10f);
            p.ForeR = -40f - rise * 31f;
            p.FootL.x -= low * .036f;
            p.FootR.z -= .085f * low;
            p.FootPitchR += low * 21f;
            p = Blend(standing, p, weight);
            // The head finds the object first and follows the hand part of the way back.
            float look = Mathf.Clamp(Mathf.Atan2(1.48f - target.y, target.z + .2f) * Mathf.Rad2Deg, -30f, 59f);
            p.HeadRot.x = Mathf.Lerp(p.HeadRot.x, look * (1f - .42f * rise) - p.ChestRot.x - p.PelvisRot.x, gaze);
            p.HeadRot.y = Mathf.Lerp(p.HeadRot.y, target.x * 32f - p.ChestRot.y - p.PelvisRot.y, gaze);
            return p;
        }

        // Move the IK target itself along a curve. Interpolating two unrelated shoulder
        // rotations can send the hand through the head on its way to a high shelf.
        private void GuideReach()
        {
            if (!_survivor || _seated || !_actHasTarget || _actStopping || AtEye) return;
            bool pick = _act == BodyAction.PickUp;
            if (!pick && _act != BodyAction.OpenDoor && _act != BodyAction.Reach) return;
            float t = ActionProgress;
            float hit = BodyActions.Contact(_act);
            float inHand = Ease((t - .035f) / (hit - .062f));
            float outOfHand = Ease((t - (pick ? hit + .05f : .735f)) / (pick ? .415f : .26f));
            if (PullingDrawer) outOfHand = Ease((t - .70f) / .30f);
            float w = inHand * (1f - outOfHand);
            Vector3 point = _actTarget;
            if (_act == BodyAction.Reach && NeedsFreeHand && _actPalm.sqrMagnitude > .001f)
                point += _actPalm.normalized * .009f;
            Vector3 end = transform.InverseTransformPoint(point);
            _holdR = new HandHold(point, _actPalm, _actFingers);
            if (PullingDrawer)
            {
                // Retract at the elbow once a low drawer starts moving towards the body.
                _holdR.Fingers = Vector3.Slerp(Vector3.down, -transform.right, .55f * w);
            }
            float high = Ease((end.y - 1.23f) / .56f);
            Vector3 via = Vector3.Lerp(_leaving, end, .48f) + new Vector3(.052f, .1f + .08f * high, .115f + .21f * high);
            if (pick && outOfHand > 0f)
                via += new Vector3(-.085f, .24f - .42f * high, -.17f);
            Vector3 path = Vector3.Lerp(Vector3.Lerp(_leaving, via, w), Vector3.Lerp(via, end, w), w);
            _ikTargetR = transform.TransformPoint(path);
            _ikWeightR = Ease(w * (PullingDrawer ? 1.35f : 3.5f)) * _actWeight;
            if (pick && high > 0f)
            {
                _holdR.Palm = Vector3.Slerp(Vector3.down, -transform.right, high);
                _holdR.Fingers = Vector3.Slerp(transform.forward, transform.up, high * .78f);
            }
        }

        private void BringToMouth()
        {
            _sip = 0f;
            if (!_survivor || _held == null || !_grasp.Upright || _skin == null ||
                _act != BodyAction.Drink && _act != BodyAction.Eat) return;
            bool drink = _act == BodyAction.Drink;
            float t = ActionProgress;
            float hit = BodyActions.Contact(_act);
            _sip = Env(t, hit - .03f, .31f) * _actWeight;
            float tip = Ease((t - .15f) / (hit - .15f)) * (1f - Ease((t - .66f) / .23f));
            _atMouth = transform.rotation * Quaternion.Euler(-(drink ? 106f : 62f) * tip, 0f, 0f);
            Vector3 lips = _skin.Head.position + _head.rotation * AtChin;
            Vector3 arc = transform.TransformVector(new Vector3(.065f, .006f, .13f) * Mathf.Sin(Mathf.PI * _sip));
            _ikTargetR = lips - _atMouth * _rim + arc;
            _ikWeightR = _sip;
            _holdR = new HandHold(_ikTargetR, -transform.right, _atMouth * Vector3.forward);
        }
    }
}
