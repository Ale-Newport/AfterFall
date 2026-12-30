using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What a body is doing with its hands: each has its own pose over time and a contact moment.</summary>
    public enum BodyAction
    {
        None,
        /// <summary>One hand out to a point (a latch, a switch, a pump's handle).</summary>
        Reach,
        /// <summary>Grip the handle, then pull it round with a step back.</summary>
        OpenDoor,
        /// <summary>Bent over a container, both hands rummaging (held).</summary>
        Search,
        /// <summary>Squat, take something off the ground, rise.</summary>
        PickUp,
        /// <summary>The nozzle held in the filler, the grip squeezed (held).</summary>
        Pump,
        /// <summary>A can lifted in both hands and tipped into the filler (held).</summary>
        Pour,
        Eat,
        Drink,
        /// <summary>Overarm throw (a stone): wind back, release, follow through.</summary>
        Throw,
        /// <summary>A straight punch with the right fist.</summary>
        Punch,
        /// <summary>Two-handed horizontal swing (a bat, a plank).</summary>
        Bat,
        /// <summary>Overhead chop (an axe into a trunk, or into an infected).</summary>
        Chop,
        /// <summary>Overhead strike down at rock (a pickaxe).</summary>
        Mine,
        /// <summary>Short hammer blows (building, nailing).</summary>
        Hammer,
        /// <summary>Back and forth with a saw.</summary>
        Saw,
        /// <summary>Crouched, both hands pulling plants or gathering.</summary>
        Harvest,
        /// <summary>Crouched at a machine or a vehicle, both hands working (held).</summary>
        Repair,
        /// <summary>Ducking in through a door (entering a vehicle).</summary>
        EnterVehicle,
        /// <summary>Climbing out and straightening up.</summary>
        ExitVehicle,
        /// <summary>A firearm raised in both hands to the shoulder, the kick of the shot, and lowered.</summary>
        Shoot,
        /// <summary>The weapon held low, the left hand down to the belt and back up to seat a magazine or rounds.</summary>
        Reload,
        /// <summary>Crouched at a fire, striking a match or a lighter and cupping the flame down to the kindling.</summary>
        Kindle,
        /// <summary>Head bowed over a wound, one hand working round it (a forearm held up, or crouched to a leg).</summary>
        Treat,
        /// <summary>A quick straight stab with a short blade.</summary>
        Stab,
        /// <summary>A two-handed lunge with a spear or a fork.</summary>
        Thrust,
        /// <summary>A one-handed cut across the body (from the right, and back again on the next).</summary>
        Slash,
        /// <summary>A one-handed downward blow (a pipe, a crowbar, a hammer).</summary>
        Club,
        /// <summary>Both arms brought over the head and down with the whole body (a sledgehammer, or onto something lying there).</summary>
        Overhead,
        /// <summary>A big weapon drawn back and kept there (held) until it is let go.</summary>
        Ready,
        /// <summary>Both palms thrown out from the chest with a step in.</summary>
        Shove,
        /// <summary>A knee brought up and the boot stamped down on something lying there.</summary>
        Stomp,
        /// <summary>From behind: one arm round the neck, the other hand strikes, and the body is let down.</summary>
        Takedown,
        /// <summary>Down on one knee at the water's edge, the vessel in the hand held under until it is full.</summary>
        Dip,
        /// <summary>Down on one knee at the water's edge, water brought to the mouth in both hands.</summary>
        Scoop
    }

    /// <summary>
    /// The length and the gameplay moment of each <see cref="BodyAction"/>: an action's effect (the hit,
    /// the latch giving, the item in hand) happens at <see cref="Contact"/>, so what is seen and what happens agree.
    /// </summary>
    public static class BodyActions
    {
        /// <summary>Seconds one play of the action takes (held actions: one cycle).</summary>
        public static float Duration(BodyAction a)
        {
            switch (a)
            {
                case BodyAction.Reach: return 0.7f;
                case BodyAction.OpenDoor: return 0.85f;
                case BodyAction.Search: return 1.3f;
                case BodyAction.PickUp: return 0.95f;
                case BodyAction.Pump: return 1.0f;
                case BodyAction.Pour: return 1.6f;
                case BodyAction.Eat: return 1.5f;
                case BodyAction.Drink: return 1.6f;
                case BodyAction.Throw: return 0.8f;
                case BodyAction.Punch: return 0.45f;
                case BodyAction.Bat: return 0.62f;
                case BodyAction.Chop: return 0.75f;
                case BodyAction.Mine: return 0.8f;
                case BodyAction.Hammer: return 0.5f;
                case BodyAction.Saw: return 0.9f;
                case BodyAction.Harvest: return 1.1f;
                case BodyAction.Repair: return 1.2f;
                case BodyAction.EnterVehicle: return 0.7f;
                case BodyAction.ExitVehicle: return 0.6f;
                case BodyAction.Shoot: return 0.55f;
                case BodyAction.Reload: return 1.1f;
                case BodyAction.Kindle: return 1.6f;
                case BodyAction.Treat: return 2.2f;
                case BodyAction.Stab: return 0.42f;
                case BodyAction.Thrust: return 0.6f;
                case BodyAction.Slash: return 0.55f;
                case BodyAction.Club: return 0.6f;
                case BodyAction.Overhead: return 0.95f;
                case BodyAction.Ready: return 1.2f;
                case BodyAction.Shove: return 0.42f;
                case BodyAction.Stomp: return 0.7f;
                case BodyAction.Takedown: return 1f;
                case BodyAction.Dip: return 1.9f;
                case BodyAction.Scoop: return 2f;
                default: return 0.5f;
            }
        }

        /// <summary>When (0..1 of <see cref="Duration"/>) the action does what it does: the strike lands, the hand closes.</summary>
        public static float Contact(BodyAction a)
        {
            switch (a)
            {
                case BodyAction.Punch: return 0.38f;
                case BodyAction.Bat: return 0.45f;
                case BodyAction.Chop: return 0.48f;
                case BodyAction.Mine: return 0.5f;
                case BodyAction.Hammer: return 0.42f;
                case BodyAction.Throw: return 0.46f;
                case BodyAction.OpenDoor: return 0.4f;
                case BodyAction.PickUp: return 0.5f;
                case BodyAction.Eat: return 0.45f;
                case BodyAction.Drink: return 0.4f;
                case BodyAction.EnterVehicle: return 0.6f;
                case BodyAction.Shoot: return 0.3f;
                case BodyAction.Reload: return 0.72f;
                case BodyAction.Kindle: return 0.6f;
                case BodyAction.Treat: return 0.7f;
                case BodyAction.Stab: return 0.4f;
                case BodyAction.Thrust: return 0.45f;
                case BodyAction.Slash: return 0.42f;
                case BodyAction.Club: return 0.48f;
                case BodyAction.Overhead: return 0.52f;
                case BodyAction.Shove: return 0.35f;
                case BodyAction.Stomp: return 0.5f;
                case BodyAction.Takedown: return 0.55f;
                case BodyAction.Dip: return 0.52f;
                case BodyAction.Scoop: return 0.68f;
                default: return 0.45f;
            }
        }

        /// <summary>Actions that keep going until stopped (one cycle repeats).</summary>
        public static bool Held(BodyAction a) => a == BodyAction.Search || a == BodyAction.Pump || a == BodyAction.Pour || a == BodyAction.Repair || a == BodyAction.Saw || a == BodyAction.Ready;

        /// <summary>Actions that bend the whole body (walking off cancels them; arm-only actions carry on while walking).</summary>
        public static bool FullBody(BodyAction a) =>
            a == BodyAction.PickUp || a == BodyAction.Search || a == BodyAction.Harvest || a == BodyAction.Repair ||
            a == BodyAction.Pour || a == BodyAction.EnterVehicle || a == BodyAction.ExitVehicle || a == BodyAction.Kindle || a == BodyAction.Treat ||
            a == BodyAction.Dip || a == BodyAction.Scoop;
    }

    public sealed partial class HumanoidRig
    {
        private BodyAction _act;
        private float _actT;
        private float _actWeight;
        private bool _actStopping;
        private Vector3 _actTarget;
        private bool _actHasTarget;

        /// <summary>The action being played (None when the hands are free).</summary>
        public BodyAction Action => _act;

        /// <summary>How far through one play (0..1; held actions cycle).</summary>
        public float ActionProgress => _act == BodyAction.None ? 0f : Mathf.Repeat(_actT / BodyActions.Duration(_act), 1f);

        /// <summary>
        /// Plays <paramref name="action"/>, aiming the hands at <paramref name="worldTarget"/> where it reaches for
        /// something. Held actions continue until <see cref="StopAction"/>.
        /// </summary>
        public void PlayAction(BodyAction action, Vector3? worldTarget = null) => PlayAction(action, worldTarget, null);

        /// <summary>
        /// As <see cref="PlayAction(BodyAction, Vector3?)"/>, with the target followed as it moves (a door's
        /// handle as the door swings): the hand stays on it while it holds.
        /// </summary>
        public void PlayAction(BodyAction action, Vector3? worldTarget, System.Func<HandHold> track)
        {
            _actTrack = track;
            _drawer = false;
            if (action == BodyAction.None)
            {
                StopAction();
                return;
            }
            bool same = action == _act && !_actStopping;
            if (_survivor && _skin != null && (!same || !BodyActions.Held(action)))
            {
                _leaving = transform.InverseTransformPoint(GripPoint(true));
                _leavingL = transform.InverseTransformPoint(GripPoint(false));
                ChangeHands();
            }
            _act = action;
            if (!same || !BodyActions.Held(action)) _actT = 0f;
            _actStopping = false;
            _actHasTarget = worldTarget.HasValue;
            if (worldTarget.HasValue) _actTarget = worldTarget.Value;
            // A tracked hold says how the hand turns; otherwise SolveHands decides (palm down to pick up).
            if (track == null) _actPalm = _actFingers = Vector3.zero;
            if (_swing >= 0f && action != BodyAction.None) _swing = -1f;
        }

        private bool _reachStays;

        /// <summary>The hand that reached out stays there while this is called every frame (an extinguisher that still sprays).</summary>
        public void HoldReach() => _reachStays = true;

        /// <summary>Eases out of the current action.</summary>
        public void StopAction()
        {
            if (_act != BodyAction.None) _actStopping = true;
        }

        /// <summary>Blends the current action over the pose (called from Animate).</summary>
        private Pose ApplyAction(Pose b, float speed, float dt)
        {
            _strokeFor = BodyAction.None;
            _treads = 0f;
            if (_act == BodyAction.None) return b;
            // Seated, only the hands act (the glovebox, the wheel): ducking in or out belongs to standing.
            if (_seated && (_act == BodyAction.EnterVehicle || _act == BodyAction.ExitVehicle || BodyActions.FullBody(_act)))
            {
                _act = BodyAction.None;
                _actWeight = 0f;
                return b;
            }
            float dur = BodyActions.Duration(_act);
            bool held = BodyActions.Held(_act);
            // The speed belongs to the step just taken. On a long frame that can be the entire approach.
            // Only walking on after the action has settled cancels it.
            if (BodyActions.FullBody(_act) && speed > 0.9f && _actT > 0.25f) _actStopping = true;
            _actT += dt;
            if (_reachStays && _act == BodyAction.Reach) _actT = Mathf.Min(_actT, dur * 0.62f);
            _reachStays = false;
            float t = _actT / dur;
            float target;
            if (_actStopping) target = 0f;
            else if (held) target = 1f;
            else target = t >= 1f ? 0f : 1f;
            // Ease in quickly; one-shot actions shape their own start and end (their weight is 1 throughout).
            float rate = held || _actStopping ? 4.5f : 40f;
            _actWeight = Mathf.MoveTowards(_actWeight, target, dt * rate);
            if (_actWeight <= 0f && (target == 0f))
            {
                _act = BodyAction.None;
                _actStopping = false;
                _actT = 0f;
                return b;
            }
            float u = held ? Mathf.Repeat(t, 1f) : Mathf.Clamp01(t);
            Pose a = StepIn(ActionPose(b, _act, u, held), _act, u);
            if (_act == BodyAction.Ready) NoteStroke(_drawnFor, DrawnAt(_drawnFor));
            else NoteStroke(_act, u);
            return Blend(b, a, _actWeight);
        }

        /// <summary>
        /// The height of the hips for low work, <paramref name="under"/> metres under where they are upright. Whoever sneaks up to it is
        /// partly down already: as far down again, the knees would be in the ground.
        /// </summary>
        private static float Hips(Pose b, float under) => Mathf.Min(b.Pelvis.y, CharacterLayout.PelvisY - under);

        /// <summary>Envelope of a one-shot action: rises over <paramref name="rise"/>, holds, falls over the last <paramref name="fall"/>.</summary>
        private static float Env(float t, float rise, float fall) => Ease(t / rise) * (1f - Ease((t - (1f - fall)) / fall));

        /// <summary>The right (or left) arm aimed at a point in rig space: pitch from hanging, yaw round the shoulder, elbow by distance.</summary>
        private void AimArm(ref Pose p, bool right, Vector3 local)
        {
            float sx = right ? 0.19f : -0.19f;
            Vector3 shoulder = new Vector3(sx, p.Pelvis.y + CharacterLayout.WaistY + CharacterLayout.ShoulderY, 0f);
            Vector3 d = local - shoulder;
            float horiz = new Vector2(d.x, d.z).magnitude;
            float reach = d.magnitude;
            float pitch = -Mathf.Atan2(Mathf.Max(0.02f, horiz), -d.y) * Mathf.Rad2Deg;
            float yaw = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.05f, d.z)) * Mathf.Rad2Deg, right ? -40f : -70f, right ? 70f : 40f);
            const float arm = CharacterLayout.UpperArm + CharacterLayout.Forearm;
            // A near target bends the elbow, and the upper arm lifts to keep the hand on it.
            float bend = Mathf.Acos(Mathf.Clamp((reach * reach - CharacterLayout.UpperArm * CharacterLayout.UpperArm - CharacterLayout.Forearm * CharacterLayout.Forearm) /
                (2f * CharacterLayout.UpperArm * CharacterLayout.Forearm), -1f, 1f)) * Mathf.Rad2Deg;
            bend = Mathf.Clamp(bend, 4f, 120f);
            float lift = reach < arm ? bend * 0.45f : 0f;
            if (right)
            {
                p.ArmR = new Vector3(pitch - lift, yaw, 6f);
                p.ForeR = -bend;
            }
            else
            {
                p.ArmL = new Vector3(pitch - lift, yaw, -6f);
                p.ForeL = -bend;
            }
        }

        /// <summary>Default reach point in rig space: chest height, an arm's length ahead.</summary>
        private Vector3 ActionTarget(float fallbackY, float fallbackZ)
        {
            if (!_actHasTarget) return new Vector3(0.12f, fallbackY, fallbackZ);
            Vector3 l = transform.InverseTransformPoint(_actTarget);
            // Keep the target within reach of a step's lean (the player faces it first).
            l.z = Mathf.Clamp(l.z, 0.15f, 0.75f);
            l.x = Mathf.Clamp(l.x, -0.55f, 0.6f);
            l.y = Mathf.Clamp(l.y, 0.15f, 2.1f);
            return l;
        }

        private Pose ActionPose(Pose b, BodyAction act, float t, bool held)
        {
            Pose p = b;
            float breath = Mathf.Sin(_time * 1.7f);
            switch (act)
            {
                case BodyAction.Reach:
                {
                    Vector3 tg = ActionTarget(1.2f, 0.6f);
                    Pose r = b;
                    float lean = Mathf.Clamp((tg.z - 0.45f) * 30f, 0f, 12f) + Mathf.Clamp((1.0f - tg.y) * 25f, 0f, 30f);
                    r.ChestRot.x += lean;
                    r.Pelvis.y -= Mathf.Clamp((0.9f - tg.y) * 0.4f, 0f, 0.25f);
                    AimArm(ref r, true, tg);
                    r.HeadRot.x += lean * 0.4f;
                    if (_survivor && !AtEye && !_seated)
                    {
                        float stoop = Ease((1.05f - tg.y) / .58f);
                        r.Pelvis.z -= stoop * .063f;
                        r.Pelvis.y -= stoop * .11f;
                        r.ChestRot.x += stoop * 12f;
                        if (PullingDrawer)
                        {
                            // A returning knob passes under the shoulder. Bend at the
                            // knees instead of rotating the trunk around the knob.
                            r.Pelvis.y -= .122f;
                            r.ChestRot.x += 15f;
                            r.ChestRot.y -= 9f;
                        }
                        else if (_actPalm.y < -.8f)
                        {
                            // Reach over the front edge of a low seat or bath. Bend the
                            // knees and let the shoulder follow the palm on the far side.
                            float low = Ease((.92f - tg.y) / .48f) * Ease((tg.y - .15f) / .27f);
                            r.Pelvis.y -= low * .116f;
                            r.Pelvis.z += low * .052f;
                            r.ChestRot.x += low * 6f;
                            r.ChestRot.y -= low * 9f;
                        }
                        r.HeadRot.y = Mathf.Clamp(35f * tg.x, -19f, 19f);
                        r.HeadRot.x = Mathf.Clamp((1.43f - tg.y) * 28f, -23f, 26f);
                    }
                    return Blend(b, r, Env(t, 0.35f, 0.35f));
                }
                case BodyAction.OpenDoor:
                {
                    Vector3 tg = ActionTarget(1.0f, 0.55f);
                    Pose grip = b;
                    AimArm(ref grip, true, tg);
                    grip.ChestRot.x += 6f;
                    Pose pull = grip;
                    // Pull the handle round towards the hip with a half step back and a twist.
                    AimArm(ref pull, true, new Vector3(tg.x + 0.25f, tg.y - 0.05f, Mathf.Max(0.2f, tg.z - 0.3f)));
                    pull.ChestRot.y -= 18f;
                    pull.Pelvis.z -= 0.06f;
                    pull.FootR.z -= 0.18f;
                    pull.ArmL = new Vector3(-20f, 0f, -14f);
                    if (t < 0.38f) return Blend(b, grip, Ease(t / 0.38f));
                    if (t < 0.7f) return Blend(grip, pull, Ease((t - 0.38f) / 0.32f));
                    return Blend(pull, b, Ease((t - 0.7f) / 0.3f));
                }
                case BodyAction.Search:
                {
                    Vector3 tg = ActionTarget(0.9f, 0.55f);
                    float stoop = Mathf.Clamp((1.25f - tg.y) * 55f, 10f, 48f);
                    p.ChestRot.x = b.ChestRot.x + stoop + breath;
                    p.PelvisRot.x = b.PelvisRot.x + stoop * 0.35f;
                    p.HeadRot.x = 8f;
                    p.Pelvis.y = Hips(b, Mathf.Clamp((0.85f - tg.y) * 0.5f, 0f, 0.3f));
                    float c = t * Mathf.PI * 2f;
                    AimArm(ref p, true, tg + new Vector3(0.08f + Mathf.Sin(c) * 0.08f, Mathf.Cos(c) * 0.05f, Mathf.Cos(c * 0.5f) * 0.06f));
                    AimArm(ref p, false, tg + new Vector3(-0.2f - Mathf.Sin(c + 1.6f) * 0.08f, -Mathf.Cos(c + 1.6f) * 0.05f, Mathf.Sin(c) * 0.05f));
                    return p;
                }
                case BodyAction.PickUp:
                {
                    // Squat as low as the thing lies: right down for a stone, less for the top of a pile.
                    Vector3 tg = ActionTarget(0.12f, 0.45f);
                    float high = Mathf.Clamp01((tg.y - 0.12f) / 0.4f);
                    if (_survivor && _skin != null) return TakeAtHeight(b, tg, t);
                    Pose low = b;
                    low.Pelvis = new Vector3(b.Pelvis.x, Hips(b, Mathf.Lerp(0.42f, 0.24f, high)), b.Pelvis.z - 0.06f);
                    low.PelvisRot = new Vector3(Mathf.Lerp(18f, 12f, high), b.PelvisRot.y, 0f);
                    low.ChestRot = new Vector3(Mathf.Lerp(34f, 26f, high), 0f, 0f);
                    low.HeadRot = new Vector3(-6f, 0f, 0f);
                    low.FootL = new Vector3(b.FootL.x - 0.04f, CharacterLayout.AnkleY, 0.1f);
                    low.FootR = new Vector3(b.FootR.x + 0.04f, CharacterLayout.AnkleY, -0.08f);
                    low.FootPitchL = 0f;
                    low.FootPitchR = 25f;
                    AimArm(ref low, true, tg);
                    low.ArmL = new Vector3(-30f, 0f, -10f);
                    low.ForeL = -40f;
                    Pose rise = low;
                    rise.ArmR = new Vector3(-40f, 0f, 8f);
                    rise.ForeR = -80f;
                    if (t < 0.5f) return Blend(b, low, Ease(t / 0.45f));
                    if (t < 0.62f) return Blend(low, rise, (t - 0.5f) / 0.12f);
                    return Blend(rise, b, Ease((t - 0.62f) / 0.38f));
                }
                case BodyAction.Pump:
                {
                    Vector3 tg = ActionTarget(0.85f, 0.45f);
                    AimArm(ref p, true, tg + new Vector3(0f, 0.02f * Mathf.Sin(t * Mathf.PI * 2f), 0f));
                    p.ForeR -= 3f + 3f * Mathf.Sin(t * Mathf.PI * 4f);
                    p.ArmL = new Vector3(-6f, 0f, -10f);
                    p.ForeL = -18f;
                    p.ChestRot.x = b.ChestRot.x + 8f;
                    p.ChestRot.y = b.ChestRot.y - 8f;
                    p.HeadRot = new Vector3(14f, 10f, 0f);
                    if (Fills)
                    {
                        // With a can both hands are before the hips, and the eyes on its mouth.
                        AimArm(ref p, true, FillAt);
                        AimArm(ref p, false, FillAt + new Vector3(-0.24f, 0.13f, 0.12f));
                        p.HeadRot = new Vector3(24f, 2f, 0f);
                    }
                    return p;
                }
                case BodyAction.Pour:
                {
                    Vector3 tg = ActionTarget(0.9f, 0.45f);
                    float tilt = 4f * Mathf.Sin(t * Mathf.PI * 2f);
                    // A can is lifted beside the body, high enough to tip over the hand, and steadied from below by the other one.
                    bool can = _carry == Carry.Hung;
                    AimArm(ref p, true, tg + (can ? new Vector3(0.02f, 0.32f, -0.08f) : new Vector3(0.05f, 0.12f, -0.05f)));
                    AimArm(ref p, false, tg + (can ? new Vector3(-0.12f, 0.06f, -0.14f) : new Vector3(-0.22f, 0.22f, -0.1f)));
                    p.ArmR.x += tilt;
                    p.ArmL.x -= tilt;
                    p.ChestRot.x = b.ChestRot.x + 14f;
                    p.HeadRot = new Vector3(16f, 0f, 0f);
                    p.Pelvis.y = b.Pelvis.y - 0.04f;
                    return p;
                }
                case BodyAction.Treat:
                {
                    // The wounded limb held still before the body (or crouched to a leg), the other hand winding round it.
                    Vector3 at = ActionTarget(1.15f, 0.32f);
                    bool low = at.y < 0.8f;
                    Pose work = b;
                    if (low)
                    {
                        work.Pelvis = new Vector3(b.Pelvis.x, Hips(b, 0.3f), b.Pelvis.z - 0.05f);
                        work.PelvisRot = new Vector3(14f, b.PelvisRot.y, 0f);
                        work.ChestRot = new Vector3(30f, 0f, 0f);
                        work.FootL = new Vector3(b.FootL.x - 0.05f, CharacterLayout.AnkleY, 0.16f);
                        work.FootR = new Vector3(b.FootR.x + 0.05f, CharacterLayout.AnkleY, -0.12f);
                        work.FootPitchL = 0f;
                        work.FootPitchR = 25f;
                    }
                    else work.ChestRot = new Vector3(b.ChestRot.x + 10f, b.ChestRot.y, b.ChestRot.z);
                    work.HeadRot = new Vector3(low ? 12f : 30f, 0f, 0f);
                    float c = t * Mathf.PI * 2f * 3f;
                    AimArm(ref work, false, at + new Vector3(-0.07f, 0f, 0f));
                    AimArm(ref work, true, at + new Vector3(0.07f + Mathf.Cos(c) * 0.04f, Mathf.Sin(c) * 0.05f, 0.03f));
                    return Blend(b, work, Env(t, 0.22f, 0.2f));
                }
                case BodyAction.Eat:
                case BodyAction.Drink:
                {
                    bool drink = act == BodyAction.Drink;
                    Pose mouth = b;
                    mouth.ArmR = new Vector3(-48f, -28f, 10f);
                    mouth.ForeR = -128f;
                    mouth.HeadRot = new Vector3(drink ? -24f : 4f, 0f, 0f);
                    mouth.ChestRot.x = b.ChestRot.x + (drink ? -6f : 4f);
                    if (!drink)
                    {
                        // Chewing: the head nods a little in time with the jaw.
                        mouth.HeadRot.x += Mathf.Sin(t * 30f) * 2f * Env(t, 0.4f, 0.2f);
                    }
                    if (_survivor)
                    {
                        float look = Env(t, .14f, .52f) * (1f - Ease((t - .14f) / .2f));
                        mouth.ForeR += 22f;
                        mouth.ArmR.x += 16f;
                        mouth.ArmL.z -= 5f;
                        mouth.HeadRot.x += 4f * Mathf.Sin((t - .49f) * 12f);
                        mouth = Blend(b, mouth, Env(t, .43f, .32f));
                        mouth.HeadRot.x += 15f * look;
                        mouth.HeadRot.y += 12f * look;
                        return mouth;
                    }
                    return Blend(b, mouth, Env(t, 0.38f, 0.3f));
                }
                case BodyAction.Throw:
                {
                    Pose back = b;
                    back.ArmR = new Vector3(-150f, -30f, 40f);
                    back.ForeR = -95f;
                    back.ArmL = new Vector3(-70f, 10f, -10f);
                    back.ForeL = -20f;
                    back.ChestRot = new Vector3(b.ChestRot.x - 10f, b.ChestRot.y + 32f, -6f);
                    back.FootR.z -= 0.15f;
                    Pose release = b;
                    release.ArmR = new Vector3(-100f, 10f, 6f);
                    release.ForeR = -10f;
                    release.ArmL = new Vector3(10f, 0f, -16f);
                    release.ForeL = -30f;
                    release.ChestRot = new Vector3(b.ChestRot.x + 18f, b.ChestRot.y - 26f, 4f);
                    release.Pelvis = b.Pelvis + new Vector3(0f, -0.04f, 0.06f);
                    if (t < 0.36f) return Blend(b, back, Ease(t / 0.36f));
                    if (t < 0.5f) return Blend(back, release, Mathf.Pow((t - 0.36f) / 0.14f, 1.4f));
                    return Blend(release, b, Ease((t - 0.5f) / 0.5f));
                }
                case BodyAction.Punch:
                {
                    if (Backhand) return LeftPunch(b, t);
                    Pose guard = b;
                    guard.ArmR = new Vector3(-35f, -10f, 14f);
                    guard.ForeR = -120f;
                    guard.ArmL = new Vector3(-50f, 15f, -10f);
                    guard.ForeL = -110f;
                    guard.ChestRot = new Vector3(b.ChestRot.x + 4f, b.ChestRot.y + 12f, 0f);
                    Pose jab = guard;
                    jab.ArmR = new Vector3(-88f, -6f, 4f);
                    jab.ForeR = -6f;
                    jab.ChestRot = new Vector3(b.ChestRot.x + 8f, b.ChestRot.y - 22f, 0f);
                    jab.Pelvis = b.Pelvis + new Vector3(0f, -0.02f, 0.05f);
                    if (t < 0.25f) return Blend(b, guard, Ease(t / 0.25f));
                    if (t < 0.4f) return Blend(guard, jab, Mathf.Pow((t - 0.25f) / 0.15f, 1.3f));
                    if (t < 0.6f) return Blend(jab, guard, Ease((t - 0.4f) / 0.2f));
                    return Blend(guard, b, Ease((t - 0.6f) / 0.4f));
                }
                case BodyAction.Bat:
                {
                    if (Backhand) return BackhandBat(b, t);
                    Pose load = b;
                    load.ArmR = new Vector3(-110f, 50f, 30f);
                    load.ForeR = -70f;
                    load.ArmL = new Vector3(-100f, 60f, -10f);
                    load.ForeL = -60f;
                    load.ChestRot = new Vector3(b.ChestRot.x, b.ChestRot.y + 40f, 0f);
                    load.PelvisRot.y += 12f;
                    Pose swing = b;
                    swing.ArmR = new Vector3(-90f, -55f, 10f);
                    swing.ForeR = -15f;
                    swing.ArmL = new Vector3(-85f, -40f, -6f);
                    swing.ForeL = -25f;
                    swing.ChestRot = new Vector3(b.ChestRot.x + 6f, b.ChestRot.y - 42f, 0f);
                    swing.PelvisRot.y -= 16f;
                    if (t < 0.32f) return Blend(b, load, Ease(t / 0.32f));
                    if (t < 0.5f) return Blend(load, swing, Mathf.Pow((t - 0.32f) / 0.18f, 1.5f));
                    return Blend(swing, b, Ease((t - 0.5f) / 0.5f));
                }
                case BodyAction.Chop:
                case BodyAction.Mine:
                {
                    // Two hands on the haft: the left joins the right over the shoulder and follows it down.
                    Pose s = ToolSwing(b, t);
                    s.ArmL = Vector3.Lerp(new Vector3(-150f, 20f, -4f), new Vector3(-50f, 18f, -4f), Mathf.Clamp01((t - 0.3f) / 0.2f));
                    s.ForeL = Mathf.Lerp(-70f, -18f, Mathf.Clamp01((t - 0.3f) / 0.2f));
                    if (_survivor)
                    {
                        float join = Env(t, .3f, .34f);
                        s.ArmL = Vector3.Lerp(b.ArmL, s.ArmL, join);
                        s.ForeL = Mathf.Lerp(b.ForeL, s.ForeL, join);
                    }
                    if (act == BodyAction.Mine)
                    {
                        s.ChestRot.x += 10f * Env(t, 0.4f, 0.4f);
                        s.Pelvis.y -= 0.05f * Env(t, 0.4f, 0.4f);
                    }
                    Pose ready = b;
                    return t > 0.9f ? Blend(s, ready, (t - 0.9f) / 0.1f) : s;
                }
                case BodyAction.Hammer:
                {
                    Pose up = b;
                    up.ArmR = new Vector3(-120f, -8f, 16f);
                    up.ForeR = -100f;
                    Pose down = b;
                    down.ArmR = new Vector3(-62f, -4f, 8f);
                    down.ForeR = -30f;
                    down.ChestRot.x += 10f;
                    Pose hold = b;
                    hold.ArmL = new Vector3(-55f, -15f, -8f);
                    hold.ForeL = -40f;
                    up.ArmL = hold.ArmL;
                    up.ForeL = hold.ForeL;
                    down.ArmL = hold.ArmL;
                    down.ForeL = hold.ForeL;
                    if (t < 0.3f) return Blend(b, up, Ease(t / 0.3f));
                    if (t < 0.42f) return Blend(up, down, Mathf.Pow((t - 0.3f) / 0.12f, 1.5f));
                    return Blend(down, b, Ease((t - 0.42f) / 0.58f));
                }
                case BodyAction.Saw:
                {
                    float c = Mathf.Sin(t * Mathf.PI * 2f);
                    p.ChestRot.x = b.ChestRot.x + 16f;
                    p.ChestRot.y = b.ChestRot.y - 10f + c * 4f;
                    p.ArmR = new Vector3(-55f - c * 12f, -6f, 10f);
                    p.ForeR = -70f + c * 40f;
                    p.ArmL = new Vector3(-45f, 20f, -8f);
                    p.ForeL = -55f;
                    p.Pelvis.y = b.Pelvis.y - 0.06f;
                    return p;
                }
                case BodyAction.Harvest:
                case BodyAction.Repair:
                {
                    Pose low = b;
                    low.Pelvis = new Vector3(b.Pelvis.x, Hips(b, act == BodyAction.Harvest ? 0.4f : 0.22f), b.Pelvis.z - 0.04f);
                    low.PelvisRot = new Vector3(16f, b.PelvisRot.y, 0f);
                    low.ChestRot = new Vector3(26f, 0f, 0f);
                    low.HeadRot = new Vector3(4f, 0f, 0f);
                    low.FootL = new Vector3(b.FootL.x - 0.05f, CharacterLayout.AnkleY, 0.12f);
                    low.FootR = new Vector3(b.FootR.x + 0.05f, CharacterLayout.AnkleY, -0.1f);
                    low.FootPitchL = 0f;
                    low.FootPitchR = 25f;
                    if (KneelsToWork && act == BodyAction.Harvest) low = OnOneKnee(b);
                    float c = t * Mathf.PI * 2f;
                    Vector3 work = act == BodyAction.Repair && _actHasTarget ? ActionTarget(0.7f, 0.5f) : LowTarget();
                    AimArm(ref low, true, work + new Vector3(0.1f, Mathf.Sin(c * 2f) * 0.04f, Mathf.Cos(c) * 0.05f));
                    AimArm(ref low, false, work + new Vector3(-0.12f, Mathf.Cos(c * 2f) * 0.03f, -Mathf.Cos(c) * 0.04f));
                    if (act == BodyAction.Repair) return low;
                    // Harvest: down, pull up twice, back up.
                    float pull = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 4f)) * 0.08f;
                    low.ArmR.x -= pull * 120f;
                    return Blend(b, low, Env(t, 0.25f, 0.25f));
                }
                case BodyAction.EnterVehicle:
                case BodyAction.ExitVehicle:
                {
                    Pose duck = b;
                    duck.Pelvis = new Vector3(b.Pelvis.x, b.Pelvis.y - 0.22f, b.Pelvis.z);
                    duck.PelvisRot = new Vector3(14f, act == BodyAction.EnterVehicle ? -25f : 25f, 0f);
                    duck.ChestRot = new Vector3(24f, 0f, 0f);
                    duck.HeadRot = new Vector3(-4f, act == BodyAction.EnterVehicle ? -15f : 15f, 0f);
                    duck.FootL = new Vector3(b.FootL.x - 0.08f, CharacterLayout.AnkleY + 0.1f, 0.18f);
                    duck.ArmR = new Vector3(-75f, 20f, 10f);
                    duck.ForeR = -40f;
                    duck.ArmL = new Vector3(-50f, -10f, -20f);
                    duck.ForeL = -50f;
                    // Getting out starts folded (just out of the seat) and straightens up.
                    float k = act == BodyAction.ExitVehicle ? 1f - Ease((t - 0.1f) / 0.9f) : Env(t, 0.4f, 0.4f);
                    return Blend(b, duck, k);
                }
                // Raising a firearm and its kick are HumanoidRig.Gun's: it stays up while it is aimed, whatever the arms were at.
                case BodyAction.Shoot:
                    return b;
                case BodyAction.Reload:
                {
                    Pose hold = b;
                    hold.ArmR = new Vector3(-48f, -16f, 10f);
                    hold.ForeR = -78f;
                    hold.HeadRot = new Vector3(20f, 0f, 0f);
                    hold.ChestRot.x = b.ChestRot.x + 8f;
                    Pose fetch = hold;
                    fetch.ArmL = new Vector3(10f, 12f, -20f);
                    fetch.ForeL = -42f;
                    Pose seat = hold;
                    seat.ArmL = new Vector3(-50f, 30f, -8f);
                    seat.ForeL = -74f;
                    Pose cur = t < 0.35f ? Blend(hold, fetch, Ease(t / 0.35f)) : t < 0.72f ? Blend(fetch, seat, Ease((t - 0.35f) / 0.37f)) : seat;
                    // The magazine seated: a push of the left hand.
                    if (t >= 0.66f && t < 0.8f) cur.ArmL.x -= 8f * Mathf.Sin((t - 0.66f) / 0.14f * Mathf.PI);
                    return Blend(b, cur, Env(t, 0.18f, 0.2f));
                }
                case BodyAction.Kindle:
                    return KindlePose(b, t);
                case BodyAction.Dip:
                case BodyAction.Scoop:
                    return AtWaterPose(b, t);
            }
            return FightPose(p, act, t);
        }
    }
}
