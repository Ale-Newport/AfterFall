using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A body in a fight: a swing timed to land with the blow it stands for, reeling from a hit, going down and getting up.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Plays of a swing per second; the blow of a swing lands at half of it.</summary>
        private const float SwingRate = 3.2f, SwingContact = 0.5f;

        private float _swingRate = SwingRate;
        private float _reel = -1f, _reelSeconds = 0.5f;
        private Vector3 _reelDir;
        private bool _down;
        private float _rise = -1f, _riseSeconds = 0.8f;

        private float _hitStop;

        /// <summary>
        /// Holds the body almost still for <paramref name="seconds"/>, the way a blow stops both the arm and what it hits. Only this
        /// body's own animation waits: the game goes on.
        /// </summary>
        public void HitStop(float seconds) => _hitStop = Mathf.Max(_hitStop, seconds);

        /// <summary>What is left of a frame for a body held by <see cref="HitStop"/>.</summary>
        private float HitStopped(float dt)
        {
            if (_hitStop <= 0f || dt <= 0f) return dt;
            float held = Mathf.Min(_hitStop, dt);
            _hitStop -= held;
            return dt - held * 0.95f;
        }

        /// <summary>The next cut or swing comes back from the other side.</summary>
        public bool Backhand { get; set; }

        private BodyAction _drawnFor = BodyAction.Overhead;

        /// <summary>The swing the body is drawn back for while it plays <see cref="BodyAction.Ready"/>.</summary>
        public void DrawFor(BodyAction swing) => _drawnFor = swing;

        /// <summary>
        /// Goes straight to the top of the swing just started (the weapon was drawn back already); returns the seconds saved.
        /// </summary>
        public float SkipWindUp()
        {
            if (_act == BodyAction.None) return 0f;
            float to = BodyActions.Duration(_act) * DrawnAt(_act);
            float saved = Mathf.Max(0f, to - _actT);
            _actT += saved;
            _actWeight = 1f;
            return saved;
        }

        /// <summary>When (0..1) a swing is fully drawn back.</summary>
        private static float DrawnAt(BodyAction a)
        {
            switch (a)
            {
                // A firearm that is already up fires at once.
                case BodyAction.Shoot: return BodyActions.Contact(a);
                case BodyAction.Overhead: return 0.38f;
                case BodyAction.Bat: return 0.32f;
                default: return 0.3f;
            }
        }

        /// <summary>The body lies on the ground or is getting up.</summary>
        public bool IsDown => _down || _rise >= 0f;

        /// <summary>The middle of the trunk (world), wherever the body lies.</summary>
        public Vector3 ChestPosition => _chest.position + _chest.up * 0.15f;

        /// <summary>The middle of the head (world).</summary>
        public Vector3 HeadPosition => _head.position + _head.up * 0.1f;

        /// <summary>It lies (or fell) on its face rather than on its back.</summary>
        public bool LiesForward => _fallForward;

        /// <summary>Starts a swing whose blow lands after <paramref name="contact"/> seconds, however long the arms stay up for it.</summary>
        public void PlaySwing(float contact)
        {
            _swing = 0f;
            _swingRate = contact > 0.02f ? SwingContact / contact : SwingRate;
        }

        /// <summary>Breaks off a swing (the body is thrown out of it).</summary>
        public void CancelSwing() => _swing = -1f;

        /// <summary>Thrown off balance towards <paramref name="worldDirection"/> for <paramref name="seconds"/>.</summary>
        public void Reel(Vector3 worldDirection, float seconds)
        {
            Vector3 l = transform.parent != null ? transform.parent.InverseTransformDirection(worldDirection) : worldDirection;
            l.y = 0f;
            _reelDir = l.sqrMagnitude > 1e-4f ? l.normalized : Vector3.back;
            _reelSeconds = Mathf.Max(0.2f, seconds);
            _reel = 0f;
        }

        private float _grab, _grabSeconds = 1f;

        /// <summary>
        /// Held from behind for <paramref name="seconds"/>, once <paramref name="delay"/> is over: the head is dragged back and
        /// the arms claw at the air.
        /// </summary>
        public void Grab(float delay, float seconds)
        {
            _grabSeconds = Mathf.Max(0.1f, seconds);
            _grab = _grabSeconds + Mathf.Max(0f, delay);
            _swing = -1f;
        }

        private Pose Grabbed(Pose b, float dt)
        {
            if (_grab <= 0f) return b;
            _grab -= dt;
            if (_grab >= _grabSeconds) return b;
            float k = Ease((_grabSeconds - _grab) / 0.18f) * Ease(_grab / 0.12f), claw = Mathf.Sin(_time * 19f);
            Pose p = b;
            p.ChestRot = new Vector3(b.ChestRot.x - 24f, b.ChestRot.y + claw * 7f, b.ChestRot.z);
            p.HeadRot = new Vector3(-34f, claw * 9f, 12f);
            p.ArmL = new Vector3(-112f + claw * 16f, 30f, -26f);
            p.ArmR = new Vector3(-112f - claw * 16f, -30f, 26f);
            p.ForeL = p.ForeR = -86f;
            p.Pelvis = b.Pelvis + new Vector3(0f, -0.05f, 0.05f);
            p.FootR.z += 0.12f;
            return Blend(b, p, k);
        }

        /// <summary>Nothing of the last fight stays on a body that is used again for another infected.</summary>
        partial void RestyleCombat()
        {
            _hitStop = _grab = 0f;
            _reel = _rise = -1f;
            _down = false;
            _swingRate = SwingRate;
            _fallForward = true;
            Backhand = false;
        }

        /// <summary>Which way the body falls: away from a blow going <paramref name="worldDirection"/>.</summary>
        public void FallTowards(Vector3 worldDirection)
        {
            if (_dead || IsDown || worldDirection.sqrMagnitude < 1e-4f) return;
            _fallForward = Vector3.Dot(worldDirection, transform.parent != null ? transform.parent.forward : transform.forward) > 0f;
        }

        /// <summary>
        /// Lies down (topples and stays) or gets up again over <paramref name="getUpSeconds"/>. Call it every frame with what
        /// the body should do. <paramref name="atOnce"/> skips the fall, for a body that was already lying when it came into view.
        /// </summary>
        public void SetDown(bool down, float getUpSeconds, bool atOnce = false)
        {
            if (_dead) return;
            if (down && !_down)
            {
                _deathT = atOnce ? 1f : 0f;
                _grab = 0f;
                _swing = _reel = _rise = -1f;
            }
            else if (!down && _down)
            {
                _rise = 0f;
                _riseSeconds = Mathf.Max(0.2f, getUpSeconds);
            }
            _down = down;
        }

        /// <summary>The pose of a body that is down or rising; false when it is on its feet.</summary>
        private bool AnimateDown(float dt)
        {
            if (_down)
            {
                AnimateDeath(dt);
                return true;
            }
            if (_rise < 0f) return false;
            _rise += dt / _riseSeconds;
            if (_rise >= 1f)
            {
                _rise = -1f;
                return false;
            }
            Rise(_rise);
            _skin?.Sync();
            _face?.Update(dt, false, false);
            return true;
        }

        /// <summary>Getting up: the knees are drawn in under the body, which comes off the ground onto its heels and then straightens.</summary>
        private void Rise(float t)
        {
            float lift = Ease(t / 0.6f);
            float squat = t < 0.5f ? Ease(t / 0.4f) : 1f - Ease((t - 0.5f) / 0.5f);
            float up = Ease((t - 0.45f) / 0.55f);
            float dir = _fallForward ? 1f : -1f;
            transform.localRotation = Quaternion.Euler(dir * 88f * (1f - lift), 0f, 0f);
            transform.localPosition = new Vector3(0f, 0.12f * (1f - lift), 0f);

            float thigh = Mathf.Lerp(-6f, -10f, up) - 82f * squat, knee = Mathf.Lerp(12f, 20f, up) + 104f * squat;
            _body.localPosition = new Vector3(0f, CharacterLayout.PelvisY - 0.06f * up - 0.42f * squat, -0.08f * squat);
            _body.localRotation = Quaternion.Euler(12f * up + 12f * squat, 0f, 0f);
            _chest.localRotation = Quaternion.Euler(Mathf.Lerp(-6f, 26f, up) + 22f * squat, 0f, 4f * (1f - up));
            _head.localRotation = Quaternion.Euler(Mathf.Lerp(-dir * 18f, -26f, up), 38f * (1f - lift), 6f * up);
            // One hand pushes off the ground while the other comes up for balance.
            _armL.localRotation = Quaternion.Euler(Mathf.Lerp(-10f, -40f, up) - 40f * squat, 0f, Mathf.Lerp(-72f, -10f, lift));
            _armR.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -40f, up) - 10f * squat, 0f, Mathf.Lerp(58f, 12f, lift));
            _foreL.localRotation = Quaternion.Euler(-50f + 20f * up, 0f, 0f);
            _foreR.localRotation = Quaternion.Euler(-70f + 45f * up, 0f, 0f);
            _wristL.localRotation = _wristR.localRotation = Quaternion.identity;
            _legL.localRotation = Quaternion.Euler(thigh, 0f, -4f);
            _legR.localRotation = Quaternion.Euler(thigh * 0.8f, 0f, 6f);
            _shinL.localRotation = Quaternion.Euler(knee, 0f, 0f);
            _shinR.localRotation = Quaternion.Euler(knee * 0.8f, 0f, 0f);
            float pelvis = 12f * up + 12f * squat;
            _footL.localRotation = Quaternion.Euler(Mathf.Lerp(30f, -thigh - knee - pelvis, lift), 0f, 0f);
            _footR.localRotation = Quaternion.Euler(Mathf.Lerp(40f, -(thigh + knee) * 0.8f - pelvis, lift), 0f, 0f);
        }

        /// <summary>A strike from <paramref name="load"/> to <paramref name="hit"/>: drawn back, let go fast, and eased back to <paramref name="b"/>.</summary>
        private static Pose Strike(Pose b, Pose load, Pose hit, float t, float drawn, float contact)
        {
            if (t < drawn) return Blend(b, load, Ease(t / drawn));
            if (t < contact) return Blend(load, hit, Mathf.Pow((t - drawn) / (contact - drawn), 1.5f));
            // The blow carries on a moment before the arms come back.
            float after = (t - contact) / (1f - contact);
            return Blend(hit, b, Ease((after - 0.12f) / 0.88f));
        }

        /// <summary>The poses of fighting (the older ones are in ActionPose).</summary>
        private Pose FightPose(Pose b, BodyAction act, float t)
        {
            // Steps belong to a body that stands: while it walks, the legs keep walking.
            float still = 1f - Mathf.Clamp01(_lastSpeed / 1.5f);
            switch (act)
            {
                case BodyAction.Stab:
                {
                    Pose load = b;
                    load.ArmR = new Vector3(-24f, -4f, 18f);
                    load.ForeR = -116f;
                    load.ArmL = new Vector3(-52f, 14f, -12f);
                    load.ForeL = -96f;
                    load.ChestRot = new Vector3(b.ChestRot.x + 4f, b.ChestRot.y + 20f, b.ChestRot.z);
                    Pose hit = b;
                    // Every other stab goes in low.
                    hit.ArmR = new Vector3(Backhand ? -64f : -84f, -14f, 4f);
                    hit.ForeR = -6f;
                    hit.ArmL = new Vector3(-30f, 10f, -18f);
                    hit.ForeL = -80f;
                    hit.ChestRot = new Vector3(b.ChestRot.x + (Backhand ? 16f : 9f), b.ChestRot.y - 24f, b.ChestRot.z);
                    hit.HeadRot = new Vector3(b.HeadRot.x - 6f, b.HeadRot.y + 18f, b.HeadRot.z);
                    hit.Pelvis = b.Pelvis + new Vector3(0f, -0.03f, 0.08f);
                    hit.FootR.z += 0.14f * still;
                    return Strike(b, load, hit, t, 0.24f, BodyActions.Contact(act));
                }
                case BodyAction.Thrust:
                {
                    Pose load = b;
                    load.ArmR = new Vector3(14f, 8f, 18f);
                    load.ForeR = -98f;
                    load.ArmL = new Vector3(-64f, 24f, -6f);
                    load.ForeL = -44f;
                    load.ChestRot = new Vector3(b.ChestRot.x + 2f, b.ChestRot.y + 30f, b.ChestRot.z);
                    load.HeadRot = new Vector3(b.HeadRot.x, b.HeadRot.y - 24f, b.HeadRot.z);
                    load.Pelvis = b.Pelvis + new Vector3(0f, -0.04f, -0.05f);
                    Pose hit = b;
                    hit.ArmR = new Vector3(-62f, -10f, 6f);
                    hit.ForeR = -24f;
                    hit.ArmL = new Vector3(-86f, 10f, -4f);
                    hit.ForeL = -4f;
                    hit.ChestRot = new Vector3(b.ChestRot.x + 13f, b.ChestRot.y - 12f, b.ChestRot.z);
                    hit.HeadRot = new Vector3(b.HeadRot.x - 10f, b.HeadRot.y + 8f, b.HeadRot.z);
                    hit.Pelvis = b.Pelvis + new Vector3(0f, -0.09f, 0.12f);
                    hit.FootL.z += 0.3f * still;
                    hit.FootR.z -= 0.16f * still;
                    hit.FootPitchR += 18f * still;
                    return Strike(b, load, hit, t, 0.28f, BodyActions.Contact(act));
                }
                case BodyAction.Slash:
                {
                    // Out to the right and across; the backhand starts where that one ended.
                    Pose right = b;
                    right.ArmR = new Vector3(-112f, 60f, 22f);
                    right.ForeR = -84f;
                    right.ArmL = new Vector3(-44f, 22f, -14f);
                    right.ForeL = -62f;
                    right.ChestRot = new Vector3(b.ChestRot.x - 3f, b.ChestRot.y + 34f, b.ChestRot.z);
                    right.PelvisRot.y += 10f;
                    right.HeadRot = new Vector3(b.HeadRot.x, b.HeadRot.y - 28f, b.HeadRot.z);
                    Pose left = b;
                    left.ArmR = new Vector3(Backhand ? -86f : -70f, -60f, 4f);
                    left.ForeR = Backhand ? -92f : -10f;
                    left.ArmL = new Vector3(20f, 0f, -24f);
                    left.ForeL = -34f;
                    left.ChestRot = new Vector3(b.ChestRot.x + 9f, b.ChestRot.y - 38f, b.ChestRot.z);
                    left.PelvisRot.y -= 12f;
                    left.HeadRot = new Vector3(b.HeadRot.x - 6f, b.HeadRot.y + 30f, b.HeadRot.z);
                    left.Pelvis = b.Pelvis + new Vector3(0f, -0.03f, 0.04f);
                    if (Backhand)
                    {
                        right.ArmR = new Vector3(-88f, 58f, 20f);
                        right.ForeR = -10f;
                        right.ArmL = new Vector3(12f, 0f, -20f);
                        right.ChestRot.x = b.ChestRot.x + 6f;
                        return Strike(b, left, right, t, 0.26f, BodyActions.Contact(act));
                    }
                    return Strike(b, right, left, t, 0.26f, BodyActions.Contact(act));
                }
                case BodyAction.Club:
                {
                    Pose s = ToolSwing(b, t);
                    // The next blow comes down from the other shoulder.
                    if (Backhand)
                    {
                        s.ArmR.y = b.ArmR.y - (s.ArmR.y - b.ArmR.y) * 2.2f;
                        s.ChestRot.y = b.ChestRot.y - (s.ChestRot.y - b.ChestRot.y);
                        s.HeadRot.y = b.HeadRot.y - (s.HeadRot.y - b.HeadRot.y);
                    }
                    return s;
                }
                case BodyAction.Overhead:
                {
                    // Lower for something on the ground.
                    float low = _actHasTarget ? Mathf.Clamp01((0.9f - transform.InverseTransformPoint(_actTarget).y) / 0.6f) : 0f;
                    Pose load = b;
                    load.ArmR = new Vector3(-168f, -8f, 8f);
                    load.ForeR = -72f;
                    load.ArmL = new Vector3(-162f, 14f, -8f);
                    load.ForeL = -78f;
                    load.ChestRot = new Vector3(b.ChestRot.x - 15f, b.ChestRot.y + 6f, b.ChestRot.z);
                    load.HeadRot = new Vector3(b.HeadRot.x + 8f, b.HeadRot.y, b.HeadRot.z);
                    load.Pelvis = b.Pelvis + new Vector3(0f, -0.01f, -0.04f);
                    Pose hit = b;
                    hit.ArmR = new Vector3(-46f + 14f * low, -10f, 4f);
                    hit.ForeR = -8f;
                    hit.ArmL = new Vector3(-50f + 14f * low, 14f, -4f);
                    hit.ForeL = -12f;
                    hit.ChestRot = new Vector3(b.ChestRot.x + 34f + 16f * low, b.ChestRot.y - 4f, b.ChestRot.z);
                    hit.HeadRot = new Vector3(b.HeadRot.x - 18f, b.HeadRot.y, b.HeadRot.z);
                    hit.PelvisRot.x += 8f + 8f * low;
                    hit.Pelvis = b.Pelvis + new Vector3(0f, -0.12f - 0.12f * low, 0.05f);
                    hit.FootL.z += 0.18f * still;
                    hit.FootR.z -= 0.12f * still;
                    return Strike(b, load, hit, t, DrawnAt(act), BodyActions.Contact(act));
                }
                case BodyAction.Shove:
                {
                    Pose load = b;
                    load.ArmR = new Vector3(-34f, 8f, 14f);
                    load.ForeR = -122f;
                    load.ArmL = new Vector3(-34f, -8f, -14f);
                    load.ForeL = -122f;
                    load.ChestRot = new Vector3(b.ChestRot.x - 6f, b.ChestRot.y, b.ChestRot.z);
                    load.Pelvis = b.Pelvis + new Vector3(0f, -0.04f, -0.05f);
                    Pose hit = b;
                    hit.ArmR = new Vector3(-86f, -8f, 4f);
                    hit.ForeR = -8f;
                    hit.ArmL = new Vector3(-86f, 8f, -4f);
                    hit.ForeL = -8f;
                    hit.ChestRot = new Vector3(b.ChestRot.x + 16f, b.ChestRot.y, b.ChestRot.z);
                    hit.HeadRot = new Vector3(b.HeadRot.x - 12f, b.HeadRot.y, b.HeadRot.z);
                    hit.Pelvis = b.Pelvis + new Vector3(0f, -0.07f, 0.12f);
                    hit.FootL.z += 0.3f * still;
                    hit.FootR.z -= 0.14f * still;
                    hit.FootPitchR += 18f * still;
                    return Strike(b, load, hit, t, 0.16f, BodyActions.Contact(act));
                }
                case BodyAction.Stomp:
                {
                    // The boot comes down on the body, not through it.
                    Pose load = b;
                    load.FootR = new Vector3(b.FootR.x, CharacterLayout.AnkleY + 0.52f, 0.24f);
                    load.FootPitchR = -12f;
                    load.FootL = new Vector3(b.FootL.x + 0.03f, b.FootL.y, -0.04f);
                    load.Pelvis = b.Pelvis + new Vector3(-0.05f, 0.01f, 0.02f);
                    load.ChestRot = new Vector3(b.ChestRot.x + 4f, b.ChestRot.y, b.ChestRot.z + 5f);
                    load.ArmL = new Vector3(-34f, 0f, -44f);
                    load.ForeL = -40f;
                    load.ArmR = new Vector3(-20f, 0f, 38f);
                    load.ForeR = -48f;
                    Pose hit = load;
                    hit.FootR = new Vector3(b.FootR.x, CharacterLayout.AnkleY + 0.15f, 0.42f);
                    hit.FootPitchR = 4f;
                    hit.Pelvis = b.Pelvis + new Vector3(0f, -0.09f, 0.12f);
                    hit.ChestRot = new Vector3(b.ChestRot.x + 24f, b.ChestRot.y, b.ChestRot.z);
                    hit.HeadRot = new Vector3(b.HeadRot.x + 10f, b.HeadRot.y, b.HeadRot.z);
                    hit.ArmL = new Vector3(14f, 0f, -34f);
                    hit.ArmR = new Vector3(18f, 0f, 30f);
                    return Strike(b, load, hit, t, 0.34f, BodyActions.Contact(act));
                }
                case BodyAction.Takedown:
                {
                    // Coming up out of the crouch, the left arm goes round the neck.
                    Pose hold = b;
                    hold.Pelvis = new Vector3(b.Pelvis.x, Mathf.Lerp(b.Pelvis.y, CharacterLayout.PelvisY - 0.07f, 0.8f), b.Pelvis.z + 0.06f);
                    hold.PelvisRot = new Vector3(6f, b.PelvisRot.y, b.PelvisRot.z);
                    hold.ChestRot = new Vector3(12f, 20f, 0f);
                    hold.HeadRot = new Vector3(-4f, -14f, 0f);
                    hold.ArmL = new Vector3(-98f, 24f, -2f);
                    hold.ForeL = -72f;
                    hold.ArmR = new Vector3(-28f, 26f, 26f);
                    hold.ForeR = -112f;
                    hold.FootL = new Vector3(-(_hipX + 0.03f), CharacterLayout.AnkleY, 0.16f);
                    hold.FootR = new Vector3(_hipX + 0.03f, CharacterLayout.AnkleY, -0.2f);
                    hold.FootPitchR = 16f;
                    Pose hit = hold;
                    hit.ChestRot = new Vector3(16f, -14f, 0f);
                    hit.HeadRot = new Vector3(4f, 8f, 0f);
                    hit.ArmR = new Vector3(-88f, -22f, 6f);
                    hit.ForeR = -34f;
                    // The body goes down with the arms, not away from them.
                    Pose down = hit;
                    down.ChestRot = new Vector3(42f, -4f, 0f);
                    down.Pelvis = hit.Pelvis + new Vector3(0f, -0.2f, 0.02f);
                    down.ArmL = new Vector3(-58f, 8f, -8f);
                    down.ForeL = -26f;
                    down.ArmR = new Vector3(-46f, -4f, 10f);
                    down.ForeR = -30f;
                    float contact = BodyActions.Contact(act);
                    if (t < 0.28f) return Blend(b, hold, Ease(t / 0.28f));
                    if (t < 0.44f) return hold;
                    if (t < contact) return Blend(hold, hit, Mathf.Pow((t - 0.44f) / (contact - 0.44f), 1.4f));
                    if (t < 0.78f) return Blend(hit, down, Ease((t - contact) / (0.78f - contact)));
                    return Blend(down, b, Ease((t - 0.78f) / 0.22f));
                }
                case BodyAction.Ready:
                {
                    if (_drawnFor == BodyAction.Ready || _drawnFor == BodyAction.None) return b;
                    bool back = Backhand;
                    Backhand = false;
                    Pose drawn = ActionPose(b, _drawnFor, DrawnAt(_drawnFor), false);
                    Backhand = back;
                    // Held back against its weight.
                    drawn.ChestRot.x += Mathf.Sin(_time * 21f) * 0.5f;
                    drawn.ArmR.x += Mathf.Sin(_time * 17f) * 0.8f;
                    return drawn;
                }
            }
            return b;
        }

        /// <summary>The left fist after the right one.</summary>
        private static Pose LeftPunch(Pose b, float t)
        {
            Pose guard = b;
            guard.ArmR = new Vector3(-50f, -15f, 10f);
            guard.ForeR = -112f;
            guard.ArmL = new Vector3(-32f, 10f, -14f);
            guard.ForeL = -122f;
            guard.ChestRot = new Vector3(b.ChestRot.x + 4f, b.ChestRot.y - 14f, 0f);
            Pose hit = guard;
            hit.ArmL = new Vector3(-88f, 6f, -4f);
            hit.ForeL = -6f;
            hit.ChestRot = new Vector3(b.ChestRot.x + 9f, b.ChestRot.y + 26f, 0f);
            hit.Pelvis = b.Pelvis + new Vector3(0f, -0.02f, 0.06f);
            return Strike(b, guard, hit, t, 0.24f, BodyActions.Contact(BodyAction.Punch));
        }

        /// <summary>The two-handed swing coming back from the left.</summary>
        private static Pose BackhandBat(Pose b, float t)
        {
            Pose load = b;
            load.ArmR = new Vector3(-88f, -62f, 8f);
            load.ForeR = -58f;
            load.ArmL = new Vector3(-84f, -52f, -8f);
            load.ForeL = -62f;
            load.ChestRot = new Vector3(b.ChestRot.x, b.ChestRot.y - 38f, 0f);
            load.PelvisRot.y -= 12f;
            Pose swing = b;
            swing.ArmR = new Vector3(-90f, 46f, 14f);
            swing.ForeR = -20f;
            swing.ArmL = new Vector3(-86f, 40f, -6f);
            swing.ForeL = -18f;
            swing.ChestRot = new Vector3(b.ChestRot.x + 6f, b.ChestRot.y + 36f, 0f);
            swing.PelvisRot.y += 14f;
            return Strike(b, load, swing, t, 0.3f, BodyActions.Contact(BodyAction.Bat));
        }

        /// <summary>Reeling: the chest thrown along the blow, arms flung out, one foot catching the body, a wobble that dies away.</summary>
        private Pose Reeling(Pose b, float dt)
        {
            b = Grabbed(b, dt);
            if (_reel < 0f) return b;
            _reel += dt / _reelSeconds;
            if (_reel >= 1f)
            {
                _reel = -1f;
                return b;
            }
            float k = Ease(_reel / 0.16f) * (1f - Ease((_reel - 0.45f) / 0.55f));
            float wobble = Mathf.Sin(_reel * 13f) * (1f - _reel);
            float back = -_reelDir.z, side = _reelDir.x;
            Pose p = b;
            p.ChestRot.x += (back > 0f ? -44f : -16f) * back + wobble * 6f;
            p.ChestRot.z -= 26f * side - wobble * 5f;
            p.ChestRot.y += 14f * side;
            // The head is left behind for a moment, then snaps after the chest.
            p.HeadRot.x -= 22f * back * Mathf.Cos(Mathf.Min(1f, _reel * 3f) * Mathf.PI);
            p.HeadRot.z -= 16f * side;
            p.PelvisRot.x -= 10f * back;
            p.PelvisRot.z -= 8f * side;
            p.Pelvis += new Vector3(0.06f * side, -0.07f, -0.09f * back);
            p.ArmL = new Vector3(p.ArmL.x * 0.35f - 20f * back, p.ArmL.y, -46f - wobble * 12f);
            p.ArmR = new Vector3(p.ArmR.x * 0.35f - 28f * back, p.ArmR.y, 40f - wobble * 12f);
            p.ForeL = -34f;
            p.ForeR = -26f;
            p.FootR += new Vector3(0.1f * side, 0f, -0.3f * back);
            p.FootL += new Vector3(0.04f * side, 0f, 0.04f * back);
            p.FootPitchR += 12f * back;
            return Blend(b, p, k);
        }
    }
}
