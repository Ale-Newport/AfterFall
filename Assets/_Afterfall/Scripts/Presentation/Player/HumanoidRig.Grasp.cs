using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Contact surfaces in model space. The placement follows the object through the final wrist and weapon solve.</summary>
    public sealed partial class HumanoidRig
    {
        private struct ItemGrip
        {
            public Transform Model;
            public SkinnedBody.Contact Kind;
            public Vector3 Center, Axis;
            public float Radius;
            public bool Upright;
        }

        private ItemGrip _grasp;
        private bool _usingItem;
        private float _take, _carryChange = 1f;

        // A hotbar change also replaces the old IK targets. Keep the last solved arm rotations,
        // including the supporting arm of a long weapon, until the new hold has taken over.
        private struct ArmPose
        {
            private Quaternion _upper, _lower, _wrist;

            public void Remember(Transform upper, Transform lower, Transform wrist)
            {
                _upper = upper.localRotation;
                _lower = lower.localRotation;
                _wrist = wrist.localRotation;
            }

            public void EaseInto(Transform upper, Transform lower, Transform wrist, float t)
            {
                upper.localRotation = Quaternion.Slerp(_upper, upper.localRotation, t);
                lower.localRotation = Quaternion.Slerp(_lower, lower.localRotation, t);
                wrist.localRotation = Quaternion.Slerp(_wrist, wrist.localRotation, t);
            }
        }

        private ArmPose _fromLeft, _fromRight;
        private Quaternion _fromChest;

        private bool _changingGun;

        private void ChangeHands(bool weapon = false)
        {
            if (!_survivor || _skin == null) return;
            _changingGun = weapon;
            _carryChange = 0f;
            _fromChest = _chest.localRotation;
            _fromLeft.Remember(_armL, _foreL, _wristL);
            _fromRight.Remember(_armR, _foreR, _wristR);
        }

        private void EaseIntoHold(float dt)
        {
            if (_carryChange >= 1f) return;
            float rate = _act == BodyAction.Shoot ? 13f : _act == BodyAction.None ? (_changingGun ? 2.65f : 5.5f) :
                1f / Mathf.Clamp(BodyActions.Duration(_act) * BodyActions.Contact(_act) * .78f, .07f, .19f);
            _carryChange = _seated || _climbing ? 1f : Mathf.MoveTowards(_carryChange, 1f, dt * rate);
            float k = _strokeTwo && _strokeWeight > 0f ? _carryChange : Ease(_carryChange);
            _chest.localRotation = Quaternion.Slerp(_fromChest, _chest.localRotation, k);
            if (!RaisingTool) _fromLeft.EaseInto(_armL, _foreL, _wristL, k);
            if (!RaisingTool) _fromRight.EaseInto(_armR, _foreR, _wristR, k);
            _skin.Sync();
        }

        private void FitGrip(ItemDefinition item, ItemModelMeshes.Built kit)
        {
            if (_held.childCount == 0) return;
            // Both skeletons are resized at bind time. Props are authored in meters.
            _held.localScale = Vector3.one / Mathf.Max(.001f, Hand.lossyScale.x);
            Transform model = _held.GetChild(0);
            string shape = item.Art?.Shape;
            _grasp = new ItemGrip { Kind = SkinnedBody.Contact.Handle, Model = model, Axis = Vector3.right, Radius = .0145f };
            if (_gun)
            {
                _grasp.Kind = SkinnedBody.Contact.Trigger;
                _grasp.Axis = Vector3.up;
                _grasp.Radius = .019f;
                _grasp.Center = new Vector3(0f, _longGun ? -.079f : 0f, 0f);
                model.localPosition = -_grasp.Center + new Vector3(.001f, 0f, .013f);
                _support += model.localPosition;
                _muzzle += model.localPosition;
            }
            else if (_carry == Carry.Level && (shape == "bottle" || shape == "can"))
            {
                Bounds bounds = kit.Mesh.bounds;
                _grasp.Kind = SkinnedBody.Contact.Vessel;
                _grasp.Axis = Vector3.up;
                _grasp.Upright = true;
                _grasp.Radius = Mathf.Min(bounds.extents.z, bounds.extents.x);
                _grasp.Center = bounds.center;
                // Keep all four knuckles below the shoulder of a bottle.
                model.localPosition = -bounds.center + new Vector3(SkinnedBody.GraspDepth - .022f - _grasp.Radius,
                    shape == "bottle" ? bounds.size.y * .1f : 0f, 0f);
                _rim = model.localPosition + model.localRotation * new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }
            else if (_carry == Carry.Hung)
            {
                _grasp.Center = -model.localPosition;
                _grasp.Radius = .011f;
                if (shape == "jerrycan")
                {
                    _grasp.Center = new Vector3(0f, .48f, 0f);
                    model.localPosition = -_grasp.Center + Vector3.forward * .003f;
                }
            }
            else if (_flat)
            {
                Bounds bounds = kit.Mesh.bounds;
                _grasp.Kind = SkinnedBody.Contact.Edge;
                _grasp.Center = new Vector3(bounds.min.x, bounds.center.y, bounds.center.z);
                _grasp.Radius = bounds.extents.y;
                _grasp.Axis = Vector3.forward;
                model.localPosition = model.localRotation * (-_grasp.Center + new Vector3(-.012f, _grasp.Radius + .001f, 0f));
            }
            else if (shape == "key")
            {
                // Hold the bow between forefinger and thumb, with the blade projecting beyond them.
                _grasp.Kind = SkinnedBody.Contact.Pinch;
                _grasp.Center = Quaternion.Euler(0, 74, 0) * new Vector3(-.016f, .0011f, 0f);
                model.localRotation *= Quaternion.Euler(0, -74, 0);
                model.localPosition = model.localRotation * (new Vector3(.055f, .018f, .034f) - _grasp.Center);
            }
            else if (kit != null && _carry != Carry.Fist) _grasp.Kind = SkinnedBody.Contact.Cradle;
            else if (_balance <= 0f && !_umbrellaUp)
            {
                _held.localPosition = _held.localRotation * Vector3.forward * .009f;
            }
        }

        private bool NeedsFreeHand => !AtEye && (_stowed || !_usingItem && _act == BodyAction.Reach || _act == BodyAction.OpenDoor ||
            _act == BodyAction.PickUp || _act == BodyAction.Search || _act == BodyAction.Scoop ||
            _railDrivesR || _vaultWeight > .01f || _climbing);

        private void Articulate(float dt)
        {
            bool free = NeedsFreeHand;
            _take = free || _held == null ? 0f : Mathf.MoveTowards(_take, 1f, dt * 4.5f);
            bool show = !free && (_take >= .42f || _act != BodyAction.None || _usingItem || _heldOpen);
            if (_held != null && _held.gameObject.activeSelf != show) _held.gameObject.SetActive(show);
            ShapeHand(false);
            ShapeHand(true);
        }

        private void ShapeHand(bool right)
        {
            float hold = right ? _ikWeightR : _ikWeightL;
            bool surface = (right ? _railDrivesR : _railDrivesL) || _vaultWeight > .05f ||
                right && (_act == BodyAction.Reach || _act == BodyAction.PickUp) || _act == BodyAction.Search || WithinPlace;
            float motion = Mathf.Sin(_time * 1.65f + (right ? .8f : 0f)) * .016f +
                Mathf.Sin(_phase + (right ? 0f : Mathf.PI)) * Mathf.Min(.035f, _lastSpeed * .012f);
            float rest = .13f + motion + .23f * Mathf.InverseLerp(1.5f, 6f, _lastSpeed);
            float closed = Mathf.Lerp(rest, Curl(right), _act == BodyAction.Punch ? _actWeight : hold);
            Vector3 center = GripPoint(right), axis = Vector3.zero;
            float radius = 0f, weight = 0f;
            SkinnedBody.Contact kind = SkinnedBody.Contact.None;
            if (_climbing)
            {
                HandHold grip = right ? _holdR : _holdL;
                kind = SkinnedBody.Contact.Handle;
                axis = Vector3.Cross(grip.Palm, grip.Fingers).normalized;
                center = grip.Point;
                radius = Mathf.Lerp(Ladder.RungRadius, Ladder.StileRadius, grip.Stile);
                weight = Ease(hold) * (1f - grip.Release);
                closed = Mathf.Lerp(.08f, .72f, weight);
            }
            else if (right && _held != null && !NeedsFreeHand && _grasp.Model != null)
            {
                center = _grasp.Model.TransformPoint(_grasp.Center);
                axis = _grasp.Model.TransformDirection(_grasp.Axis);
                kind = _grasp.Kind;
                if (kind == SkinnedBody.Contact.Trigger && _act == BodyAction.Shoot &&
                    Mathf.Abs(ActionProgress - BodyActions.Contact(_act)) < .17f) kind = SkinnedBody.Contact.Press;
                radius = _grasp.Radius;
                weight = Ease((_take - .36f) / .64f);
                closed = Mathf.Lerp(.025f, .72f, weight);
            }
            else if (!right && _strokeTwo && _strokeWeight > 0f && _held != null)
            {
                kind = SkinnedBody.Contact.Handle;
                axis = _held.right;
                center = _ikTargetL;
                radius = .0145f;
                weight = Ease(_ikWeightL);
            }
            else if (!right && _atReady && _loading > .05f && Feeding > .2f)
            {
                closed = Mathf.Lerp(.15f, _box ? .68f : .53f, Feeding);
                kind = SkinnedBody.Contact.Handle;
                axis = _pump ? _grasp.Model.right : _grasp.Model.up;
                radius = _pump ? .011f : _longGun ? .02f : .015f;
                weight = Feeding;
            }
            else if (!right && TwoHandsOnGun && !NeedsFreeHand)
            {
                kind = _longGun ? SkinnedBody.Contact.ForeEnd : SkinnedBody.Contact.Support;
                center = _held.TransformPoint(_support + new Vector3(0f, .034f, -.014f));
                axis = _held.right;
                weight = _atReady ? Ease((_take - .36f) / .64f) : Ease((_gunWeight - .25f) / .75f);
                radius = .025f;
            }
            else if (right && PullingDrawer)
            {
                kind = SkinnedBody.Contact.Pinch;
                center = _actTarget;
                weight = Env(ActionProgress, .42f, .29f) * hold;
                closed = Mathf.Lerp(rest, .33f, weight);
            }
            else if (surface)
            {
                kind = SkinnedBody.Contact.Plane;
                weight = Mathf.Max(Ease(hold * 1.7f), _vaultWeight);
                closed = rest;
                if (right && _act == BodyAction.PickUp)
                {
                    float close = Ease((ActionProgress - BodyActions.Contact(_act) + .09f) / .15f);
                    weight *= 1f - close;
                    closed = Mathf.Lerp(rest, .6f, close * _actWeight);
                }
            }
            _skin.Articulate(right, kind, closed, weight, center, axis, radius);
        }
    }
}
