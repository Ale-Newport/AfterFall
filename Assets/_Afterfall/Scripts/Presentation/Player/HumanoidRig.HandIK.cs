using System;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Where a hand takes hold: the point its palm goes to, which way the palm faces there and which
    /// way the fingers point (both zero: any way, the wrist stays as the arm leaves it).
    /// </summary>
    public struct HandHold
    {
        public Vector3 Point, Palm, Fingers;
        public bool Drawer;
        // Progress from a rung to a stile and how far the fingers open during the swing.
        public float Stile, Release;

        public HandHold(Vector3 point, Vector3 palm, Vector3 fingers, bool drawer = false)
        {
            Point = point;
            Palm = palm;
            Fingers = fingers;
            Drawer = drawer;
            Stile = Release = 0f;
        }

        public bool Oriented => Palm.sqrMagnitude > 1e-6f && Fingers.sqrMagnitude > 1e-6f;
    }

    /// <summary>
    /// Hands: after the pose is applied, an arm can be solved so the palm lands exactly on a world point
    /// (the rim of the steering wheel, both hands following the steering; the handle of a door, a lid or
    /// a latch, the right hand following the handle as it swings), the wrist (with the forearm's twist)
    /// turns the palm to face what it holds, and the fingers close round it. Hands holding nothing
    /// otherwise hang and swing with the palms toward the body and the fingers loosely curled.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        private HandHold _gripL, _gripR;
        private bool _gripsOn;
        private float _gripWeight;
        private Func<HandHold> _actTrack;
        private Vector3 _actPalm, _actFingers;

        /// <summary>
        /// Puts both hands on the steering wheel's rim, a quad bike's grips or a ladder's rungs this frame.
        /// Call every frame while it applies; without a call the hands ease off.
        /// </summary>
        public void SetGrips(HandHold left, HandHold right)
        {
            _gripL = left;
            _gripR = right;
            _gripsOn = true;
        }

        private HandHold _railL, _railR;
        private bool _railOnL, _railOnR, _railDrivesL, _railDrivesR;
        private float _railWeightL, _railWeightR;
        private ArmPose _railArmL, _railArmR;
        private bool _onStairL, _onStairR;
        private Quaternion _railChest;

        /// <summary>
        /// A handrail beside the survivor this frame (stairs): the hand on that side eases onto it and slides
        /// along it while this is called each frame, and lets go when it stops. The wheel and actions come first.
        /// </summary>
        public void SetRail(bool right, HandHold hold, bool stair = false)
        {
            if (right)
            {
                _onStairR = stair;
                _railR = hold;
                _railOnR = true;
            }
            else
            {
                _onStairL = stair;
                _railL = hold;
                _railOnL = true;
            }
        }

        /// <summary>How firmly each hand holds a handrail now (0..1).</summary>
        public float RailWeight(bool right) => right ? _railWeightR : _railWeightL;

        /// <summary>What the right hand's IK is aiming at, its weight and the shoulder it reaches from (for the tour's diagnostics).</summary>
        public string HandIkState => $"IK target {_ikTargetR} weight {_ikWeightR:0.00}, shoulder {_armR.position}, act target {_actTarget} has {_actHasTarget}";

        /// <summary>Where a hand's grip point is now (world): the skinned model's palm, or the procedural fist.</summary>
        public Vector3 GripPoint(bool right)
        {
            if (_skin != null) return right ? _skin.Grip.position : _skin.GripL.position;
            if (right) return _foreR.TransformPoint(CharacterLayout.Grip);
            return _foreL.TransformPoint(new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z));
        }

        /// <summary>Which way a palm faces now (world).</summary>
        public Vector3 PalmDirection(bool right) => (right ? _wristR : _wristL).TransformDirection(PalmLocal(right));

        /// <summary>Which way the fingers leave a palm now (world), however far they are closed.</summary>
        public Vector3 FingerDirection(bool right) => (right ? _wristR : _wristL).TransformDirection(FingersLocal(right));

        /// <summary>How far a hand is bent against its forearm now (degrees): a wrist does not go much beyond 60.</summary>
        public float WristBend(bool right) => Vector3.Angle(FingerDirection(right), -(right ? _foreR : _foreL).up);

        private Vector3 PalmLocal(bool right) => _skin != null ? (right ? _skin.PalmR : _skin.PalmL) : (right ? Vector3.left : Vector3.right);
        private Vector3 FingersLocal(bool right) => _skin != null ? (right ? _skin.FingersR : _skin.FingersL) : Vector3.down;

        private Vector3 _ikTargetL, _ikTargetR;
        private float _ikWeightL, _ikWeightR;
        private HandHold _holdL, _holdR;
        private Quaternion _fkChest, _fkArmL, _fkArmR, _fkForeL, _fkForeR;

        /// <summary>How strongly the right hand is held on the action's target (0..1): reaches by the contact moment, holds, lets go.</summary>
        private float ReachIkWeight()
        {
            if (_act != BodyAction.OpenDoor && _act != BodyAction.Reach && _act != BodyAction.PickUp) return 0f;
            if (!_actHasTarget) return 0f;
            float u = Mathf.Clamp01(_actT / BodyActions.Duration(_act));
            float contact = BodyActions.Contact(_act);
            // Full weight a little before contact: the hand is on the handle when the latch gives, on the
            // pile when it is taken. A door's handle is held as it swings; what is picked up is lifted away.
            float rise = Ease(u / Mathf.Max(0.05f, contact * 0.85f));
            bool pick = _act == BodyAction.PickUp;
            float fall = 1f - Ease((u - (pick ? contact + 0.06f : 0.78f)) / (pick ? 0.16f : 0.22f));
            return Mathf.Clamp01(rise * fall) * _actWeight;
        }

        /// <summary>
        /// Solves the arms onto their targets and turns the hands (called after <see cref="Apply"/>). Syncs
        /// the skinned model, and when there is one, corrects for its own arm lengths and shoulders: the
        /// visible palm is measured and the solve repeated with the miss added to the target. Then curls the fingers.
        /// </summary>
        private void SolveHands(float dt)
        {
            _gripWeight = Mathf.MoveTowards(_gripWeight, _gripsOn && (_seated || _climbing) ? 1f : 0f, dt * 5f);
            _gripsOn = false;
            if (_actTrack != null && _act != BodyAction.None)
            {
                HandHold h = _actTrack();
                _drawer = h.Drawer;
                _actTarget = h.Point;
                _actPalm = h.Palm;
                _actFingers = h.Fingers;
            }
            else if (_act == BodyAction.None) _actPalm = _actFingers = Vector3.zero;
            else if (_act == BodyAction.PickUp && _actHasTarget)
            {
                // Taking something off the ground: palm down, the fingers pointing away from the body.
                Vector3 away = _actTarget - _armR.position;
                away.y = 0f;
                _actPalm = Vector3.down;
                _actFingers = away.sqrMagnitude > 1e-4f ? away.normalized : transform.forward;
            }
            float reach = ReachIkWeight();
            // The right hand leaves the wheel for the glovebox or a door, and returns.
            _ikTargetL = _gripL.Point;
            _ikWeightL = _gripWeight;
            _holdL = _gripL;
            var act = new HandHold(_actTarget, _actPalm, _actFingers);
            if (reach > 0f && _gripWeight > 0f) _holdR = new HandHold(Vector3.Lerp(_gripR.Point, act.Point, reach),
                act.Oriented ? Vector3.Slerp(_gripR.Palm, act.Palm, reach) : _gripR.Palm, act.Oriented ? Vector3.Slerp(_gripR.Fingers, act.Fingers, reach) : _gripR.Fingers);
            else _holdR = reach > 0f ? act : _gripR;
            _ikTargetR = _holdR.Point;
            _ikWeightR = Mathf.Max(_gripWeight, reach);

            // A handrail, when nothing else has the hand (the wheel, reaching for something).
            float lastL = _railWeightL, lastR = _railWeightR;
            _railWeightL = Mathf.MoveTowards(_railWeightL, _railOnL && !_seated && !_dead ? 1f : 0f, dt * RailEase);
            _railWeightR = Mathf.MoveTowards(_railWeightR, _railOnR && !_seated && !_dead && reach <= 0f ? 1f : 0f, dt * RailEase);
            _railOnL = _railOnR = false;
            _railDrivesL = _railWeightL > 0f && _gripWeight <= 0f;
            _railDrivesR = _railWeightR > 0f && _gripWeight <= 0f && reach <= 0f;
            if (!_railDrivesL) _onStairL = false;
            if (!_railDrivesR) _onStairR = false;
            // Past the last post the old target moves behind the shoulder. Solving
            // against it during the fade can flip the elbow through the torso.
            bool walking = _survivor && _skin != null && !_seated && !_dead && _act == BodyAction.None;
            bool leavingL = walking && _onStairL && _railDrivesL && _railWeightL < lastL;
            bool leavingR = walking && _onStairR && _railDrivesR && _railWeightR < lastR;
            if (_railDrivesL && !leavingL)
            {
                _holdL = _railL;
                _ikTargetL = _railL.Point;
                _ikWeightL = _onStairL ? Ease(_railWeightL) : _railWeightL;
            }
            if (_railDrivesR && !leavingR)
            {
                _holdR = _railR;
                _ikTargetR = _railR.Point;
                _ikWeightR = _onStairR ? Ease(_railWeightR) : _railWeightR;
            }

            // The marker normally sits at the center of a handle. On a flat support put the skin on the plane.
            if (_survivor && _skin != null)
            {
                // The open palm on a narrow rail sits about 2 mm above the socket,
                // unlike the broader support used for counters and other holds.
                if (_railDrivesL && _holdL.Oriented) _ikTargetL += _holdL.Palm.normalized * (_onStairL ? .002f : .009f);
                if ((_railDrivesR || _act == BodyAction.Reach && NeedsFreeHand) && _holdR.Oriented) _ikTargetR += _holdR.Palm.normalized * (_onStairR ? .002f : .009f);
            }

            GuideReach();
            BringToMouth();
            PlacePoundingHands();
            PlaceKindlingHands();
            PlaceHandsInWater();
            PlaceGunHands();
            PlaceStrikingHands();
            PlaceBareHands();
            PlacePushingHands();
            PlaceReadingHands();
            PlacePouringHand();
            PlaceFillingHands();
            PlaceLowHands();
            PlaceHandsWithin();
            PlaceSillHands();
            SlideShaft();
            _fkChest = _chest.localRotation;
            _fkArmL = _armL.localRotation;
            _fkArmR = _armR.localRotation;
            _fkForeL = _foreL.localRotation;
            _fkForeR = _foreR.localRotation;
            bool any = _ikWeightL > 0.001f || _ikWeightR > 0.001f;
            // Where the hands would be without a hold: one that is only partly on its way is measured against the way, not the end.
            Vector3 freeL = Vector3.zero, freeR = Vector3.zero;
            if (_skin != null && any)
            {
                _skin.Sync();
                freeL = _skin.GripL.position;
                freeR = _skin.Grip.position;
            }
            PoseHands(_ikTargetL, _ikTargetR);
            if (_skin != null)
            {
                if (any || !(leavingL || leavingR)) _skin.Sync();
                Vector3 missL = Vector3.zero, missR = Vector3.zero;
                bool onLadder = _climbing && _gripWeight >= 1f;
                if (onLadder)
                {
                    SeatClimbingHand(false, _holdL);
                    SeatClimbingHand(true, _holdR);
                    _skin.Sync();
                }
                bool gun = TwoHandsOnGun;
                bool strikes = _strokeWeight > 0f;
                int passes = AtEye || AtWater || _sip > 0f ? 8 : _survivor && (_act == BodyAction.PickUp || PullingDrawer) ? 5 : _climbing || _act == BodyAction.OpenDoor ? 5 : gun || strikes || _leafOn || _onStairL || _onStairR ? 6 : 2;
                float most = _act == BodyAction.Bat ? MostMissedWithABat : MostMissed;
                // With the arm folded right up a whole correction overshoots, from one side to the other.
                float both = _climbing ? 0.7f : _act == BodyAction.Scoop ? 0.5f : 1f;
                float take = AtEye || _sip > 0f ? 0.5f : both, takeL = _atReady && _loading > 0f ? .63f : both;
                for (int i = 0; any && !onLadder && i < passes; i++)
                {
                    if (_across > 0f) _ikTargetL = Vector3.Lerp(_ikTargetL, AcrossAt, _across);
                    else if (gun && _act != BodyAction.Shove) PlaceSupport();
                    else if (strikes && _strokeTwo) PlaceOtherHand();
                    // What an arm cannot reach must not add up, or the trunk is bent after it.
                    missL = Vector3.ClampMagnitude(missL + (Vector3.Lerp(freeL, _ikTargetL, _ikWeightL) - _skin.GripL.position) * takeL, most);
                    missR = Vector3.ClampMagnitude(missR + (Vector3.Lerp(freeR, _ikTargetR, _ikWeightR) - _skin.Grip.position) * take, most);
                    _chest.localRotation = _fkChest;
                    _armL.localRotation = _fkArmL;
                    _armR.localRotation = _fkArmR;
                    _foreL.localRotation = _fkForeL;
                    _foreR.localRotation = _fkForeR;
                    _wristL.localRotation = Quaternion.identity;
                    _wristR.localRotation = Quaternion.identity;
                    PoseHands(_ikTargetL + missL, _ikTargetR + missR);
                    _skin.Sync();
                }
                if (leavingL || leavingR)
                {
                    // Advance from the last local pose toward this frame's walking
                    // arm, consuming the remaining weight at the original rate.
                    float left = leavingL ? _railWeightL / lastL : 0f;
                    float right = leavingR ? _railWeightR / lastR : 0f;
                    if (leavingL) _railArmL.EaseInto(_armL, _foreL, _wristL, 1f - left);
                    if (leavingR) _railArmR.EaseInto(_armR, _foreR, _wristR, 1f - right);
                    if (!any) _chest.localRotation = Quaternion.Slerp(_chest.localRotation, _railChest, Mathf.Max(left, right));
                    _skin.Sync();
                }
                if (_survivor) EaseIntoHold(dt);
                else _skin.Curl(Curl(false), Curl(true));
                if (leavingL) _ikWeightL = _railWeightL;
                if (leavingR) _ikWeightR = _railWeightR;
                if (_onStairL) _railArmL.Remember(_armL, _foreL, _wristL);
                if (_onStairR) _railArmR.Remember(_armR, _foreR, _wristR);
                if (_onStairL || _onStairR) _railChest = _chest.localRotation;
            }
            if (_held != null) _handInWrist = Quaternion.Inverse(_wristR.rotation) * Hand.rotation;
        }

        private void PoseHands(Vector3 targetL, Vector3 targetR)
        {
            // Lean in first when a hand's target is beyond the arm (a low handle, the wheel from a reclined seat).
            if (_act == BodyAction.Scoop) BendToWater();
            else
            {
                if (_ikWeightL > 0.001f) LeanToward(_armL, _foreL, false, targetL, _ikWeightL);
                if (_ikWeightR > 0.001f && !PullingDrawer) LeanToward(_armR, _foreR, true, targetR, _ikWeightR);
            }
            if (_ikWeightL > 0.001f) SolveArm(_armL, _foreL, false, targetL, _ikWeightL);
            if (_ikWeightR > 0.001f) SolveArm(_armR, _foreR, true, targetR, _ikWeightR);
            if (!_dead)
            {
                OrientHand(false, _holdL, _ikWeightL);
                OrientHand(true, _holdR, _ikWeightR);
            }
        }

        /// <summary>
        /// The most a hand's aim is moved to make up for the model's own arms and the bend of the wrist (metres): 23 cm for hands
        /// bent over a steering wheel's rim. With more, the second hand on a bat that is carried through would pull the trunk round after it.
        /// </summary>
        private const float MostMissed = 0.3f, MostMissedWithABat = 0.2f;


        /// <summary>How far the fingers close: relaxed standing, a loose fist running, round a handle, the wheel or a tool.</summary>
        private float Curl(bool right)
        {
            float run = Mathf.Clamp01((_lastSpeed - 1.6f) / 3f);
            float relaxed = _seated ? 0.35f : Mathf.Lerp(0.4f, 0.66f, run);
            if (_carry == Carry.Read && _heldItem.Length > 0) return 0.12f;
            if (right && _flat && _act == BodyAction.None) return 0.42f;
            if (right && _heldItem.Length > 0) return 0.85f;
            if (_act == BodyAction.Pour) return 0.2f;
            if (HeldOpen(right, out float open)) return open;
            if (WithinPlace) return 0.4f;
            float hold = right ? _ikWeightR : _ikWeightL;
            if (_act == BodyAction.Punch) return Mathf.Lerp(relaxed, 0.95f, _actWeight);
            return Mathf.Lerp(relaxed, 0.82f, hold);
        }

        /// <summary>The most the forearm and wrist together turn a hand away from where the arm leaves it (degrees).</summary>
        private const float MaxHandTurn = 110f;

        /// <summary>Share of a hand's turn about the forearm's long axis taken by the forearm (as the radius rolls over the ulna).</summary>
        private const float ForearmTwistShare = 0.65f;

        /// <summary>
        /// Turns a hand: toward its hold's palm and finger directions by <paramref name="hold"/>'s weight, and
        /// otherwise to hang with the palm toward the body, fingers along the forearm.
        /// </summary>
        private void OrientHand(bool right, HandHold hold, float weight)
        {
            Transform fore = right ? _foreR : _foreL, wrist = right ? _wristR : _wristL;
            // Both: out of the line of aim a gun is turned into that of a shove.
            if (right && (TurnGun(fore, wrist) | TurnWeapon(fore, wrist))) return;
            Quaternion fk = wrist.rotation;
            Quaternion relaxed = fk;
            Vector3 along = fore.TransformDirection(Vector3.down);
            Vector3 medial = _chest.TransformDirection(right ? Vector3.left : Vector3.right);
            if (right && _survivor && _grasp.Upright && !NeedsFreeHand && _carryTurn <= .999f)
            {
                // Keep the thumb along the vessel. Release this constraint as the wrist tips it to drink.
                Vector3 horizontal = Vector3.ProjectOnPlane(along, transform.up);
                if (horizontal.sqrMagnitude > .02f) along = Vector3.Slerp(along, horizontal.normalized, 1f - Ease(_carryTurn));
            }
            if (Aim(right, along, medial, out Quaternion r)) relaxed = r;
            // A fist strikes with the wrist nearly straight, however far the elbow is still bent.
            if (_act == BodyAction.Punch) hold.Fingers = Vector3.Slerp(along, hold.Fingers, 0.3f);
            Quaternion desired = relaxed;
            if (weight > 0.001f && hold.Oriented && Aim(right, hold.Fingers, hold.Palm, out Quaternion h))
                desired = Quaternion.Slerp(relaxed, h, weight);
            if (Quaternion.Angle(fk, desired) < 0.5f) return;
            // On a ladder's rungs the arm is solved overhead, where its own roll can leave the hand facing the wrong way
            // round: the hand may turn all the way to its grip there.
            if (right && _act == BodyAction.OpenDoor && hold.Oriented)
            {
                // Seat the palm against the moving handle first. Use the remaining turn for finger alignment.
                Vector3 palm = PalmLocal(right);
                // Let the forearm roll into the pull before bending the wrist to meet the handle.
                Vector3 axis = -fore.up;
                Vector3 from = Vector3.ProjectOnPlane(fk * palm, axis), to = Vector3.ProjectOnPlane(desired * palm, axis);
                float roll = Mathf.Clamp(Vector3.SignedAngle(from, to, axis), -15f, 15f) * weight;
                Quaternion rolled = Quaternion.AngleAxis(roll, axis) * fk;
                Quaternion aligned = Quaternion.RotateTowards(rolled, Quaternion.FromToRotation(rolled * palm, desired * palm) * rolled, MaxHandTurn);
                float remaining = Mathf.Max(0f, MaxHandTurn - Quaternion.Angle(rolled, aligned));
                TurnHand(fore, wrist, Quaternion.RotateTowards(aligned, desired, remaining));
            }
            else TurnHand(fore, wrist, Quaternion.RotateTowards(fk, desired, _climbing ? 180f : MaxHandTurn));
        }

        /// <summary>The wrist rotation that points the fingers along <paramref name="fingers"/> with the palm toward <paramref name="palm"/>.</summary>
        private bool Aim(bool right, Vector3 fingers, Vector3 palm, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            Vector3 n = Vector3.ProjectOnPlane(palm, fingers);
            if (fingers.sqrMagnitude < 1e-8f || n.sqrMagnitude < 1e-6f) return false;
            Quaternion local = Quaternion.LookRotation(FingersLocal(right), PalmLocal(right));
            rotation = Quaternion.LookRotation(fingers.normalized, n.normalized) * Quaternion.Inverse(local);
            return true;
        }

        /// <summary>
        /// Sets the hand to <paramref name="target"/>, the forearm rolling about its own length for most of the
        /// turn about that axis so the wrist itself never wrings.
        /// </summary>
        private static void TurnHand(Transform fore, Transform wrist, Quaternion target)
        {
            Quaternion delta = target * Quaternion.Inverse(wrist.rotation);
            Vector3 axis = fore.TransformDirection(Vector3.down).normalized;
            Vector3 v = new Vector3(delta.x, delta.y, delta.z);
            Vector3 p = Vector3.Dot(v, axis) * axis;
            float m = Mathf.Sqrt(p.sqrMagnitude + delta.w * delta.w);
            if (m > 1e-6f)
            {
                var twist = new Quaternion(p.x / m, p.y / m, p.z / m, delta.w / m);
                twist.ToAngleAxis(out float angle, out Vector3 twistAxis);
                if (angle > 180f) angle -= 360f;
                if (!float.IsNaN(twistAxis.x) && Mathf.Abs(angle) > 0.01f)
                    fore.rotation = Quaternion.AngleAxis(angle * ForearmTwistShare, twistAxis) * fore.rotation;
            }
            wrist.rotation = target;
        }

        /// <summary>The most the chest bends to bring a shoulder within reach (degrees): upright for a handle, further down to the ground, a little toward a handrail, hardly with a full can in the hand.</summary>
        private const float MaxReachLean = 25f, MaxPickLean = 45f, MaxRailLean = 12f, MaxPourLean = 3f;

        /// <summary>How fast a hand takes or leaves a handrail (weight per second).</summary>
        private const float RailEase = 3f;

        /// <summary>
        /// Bends the chest about its base, as far as needed (up to <see cref="MaxReachLean"/>), so the
        /// shoulder comes within the arm's reach of <paramref name="target"/>.
        /// </summary>
        private void LeanToward(Transform arm, Transform fore, bool right, Vector3 target, float weight)
        {
            Vector3 gripLocal = right ? CharacterLayout.Grip : new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z);
            float length = ((fore.position - arm.position).magnitude + fore.TransformVector(gripLocal).magnitude) * 0.97f;
            Vector3 pivot = _chest.position;
            Vector3 a = arm.position - pivot;
            if ((target - arm.position).magnitude <= length) return;
            Quaternion full = Quaternion.FromToRotation(a, target - pivot);
            full.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle < 0.01f || float.IsNaN(axis.x)) return;
            float limit = AtWater || (right && (_act == BodyAction.PickUp || _act == BodyAction.OpenDoor)) ? MaxPickLean : _act == BodyAction.Pour ? MaxPourLean : (right ? _railDrivesR : _railDrivesL) ? MaxRailLean : MaxReachLean;
            if (_survivor && (right ? _onStairR : _onStairL)) limit = 32f;
            float max = Mathf.Min(angle, limit);
            // The smallest bend that brings the shoulder within reach (the distance falls as the bend grows).
            float lo = 0f, hi = max;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 shoulder = pivot + Quaternion.AngleAxis(mid, axis) * a;
                if ((target - shoulder).magnitude > length) lo = mid;
                else hi = mid;
            }
            _chest.rotation = Quaternion.AngleAxis(hi * weight, axis) * _chest.rotation;
        }

        /// <summary>
        /// Two-bone IK for one arm in world space: the shoulder stays, the elbow bends in the plane that
        /// holds the target and a pole (down, out and a little back, as elbows hang), and the grip point
        /// of the fist lands on <paramref name="target"/> or as near as the arm reaches. Blended over the pose by <paramref name="weight"/>.
        /// </summary>
        private void SolveArm(Transform arm, Transform fore, bool right, Vector3 target, float weight)
        {
            Vector3 shoulder = arm.position;
            Vector3 elbowNow = fore.position;
            Vector3 gripLocal = right ? CharacterLayout.Grip : new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z);
            float l1 = (elbowNow - shoulder).magnitude;
            float l2 = fore.TransformVector(gripLocal).magnitude;
            BendArm(arm, fore, right, shoulder, target, weight, l1, l2);
        }

        private void BendArm(Transform arm, Transform fore, bool right, Vector3 shoulder, Vector3 target, float weight, float l1, float l2)
        {
            if (l1 < 1e-4f || l2 < 1e-4f) return;

            Vector3 to = target - shoulder;
            float d = to.magnitude;
            if (d < 1e-4f) return;
            Vector3 dir = to / d;
            d = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 0.02f, l1 + l2 - 0.002f);

            // The elbow points down, outward and slightly back from the chest; well back with a long shaft held at the hip.
            float side = right ? 1f : -1f;
            Vector3 poleDir = _chest.TransformDirection(Vector3.Lerp(new Vector3(side * 0.7f, -1f, -0.45f), new Vector3(side * 0.75f, -0.1f, -1f), right ? _elbowBack : 0f));
            if (_climbing)
            {
                // Let the elbow drop under a rung and draw back as the palm turns onto a stile.
                float stile = (right ? _holdR : _holdL).Stile;
                poleDir = _chest.TransformDirection(new Vector3(side * .42f, stile - 1f, -stile));
            }
            Vector3 pole = Vector3.ProjectOnPlane(poleDir, dir);
            if (pole.sqrMagnitude < 1e-6f) pole = Vector3.ProjectOnPlane(-_chest.forward, dir);
            pole.Normalize();

            float shoulderAngle = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f));
            Vector3 elbow = shoulder + (dir * Mathf.Cos(shoulderAngle) + pole * Mathf.Sin(shoulderAngle)) * l1;
            Vector3 hand = shoulder + dir * d;
            float inner = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;

            // The upper arm runs along its −Y; the forearm bends towards the upper arm's +Z.
            Vector3 up = (shoulder - elbow).normalized;
            Vector3 fwd = Vector3.ProjectOnPlane(hand - elbow, up);
            if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.ProjectOnPlane(_chest.forward, up);
            Quaternion armIk = Quaternion.LookRotation(fwd.normalized, up);
            Quaternion foreIk = Quaternion.Euler(-(180f - inner), 0f, 0f);

            arm.rotation = Quaternion.Slerp(arm.rotation, armIk, weight);
            fore.localRotation = Quaternion.Slerp(fore.localRotation, foreIk, weight);
        }
    }
}
