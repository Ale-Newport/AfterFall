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

        /// <summary>The body lies on the ground or is getting up.</summary>
        public bool IsDown => _down || _rise >= 0f;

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

        /// <summary>Reeling: the chest thrown along the blow, arms flung out, one foot catching the body, a wobble that dies away.</summary>
        private Pose Reeling(Pose b, float dt)
        {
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
