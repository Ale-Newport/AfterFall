using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What the infected's bodies need beyond the shamble: the runners' own way of moving, and being used again for someone else.</summary>
    public sealed partial class HumanoidRig
    {
        private bool _runner;

        /// <summary>
        /// Runners can be told apart by how they move: standing they never keep still (the head snaps round, the shoulders
        /// jerk); at speed they run upright on both legs, leaning far forward with their arms out, instead of limping.
        /// </summary>
        private Pose Frantic(float speed, float dt)
        {
            Pose pose = Shamble(speed, dt);
            // Short bursts at uneven moments, each one's own.
            float burst = Mathf.Clamp01((Mathf.Sin(_time * 1.7f + _variant * 2.1f) + Mathf.Sin(_time * 2.9f + _variant)) * 1.6f - 1.5f);
            float jerk = burst * Mathf.Sin(_time * 31f);
            float k = Ease(Mathf.Clamp01((speed - 1.5f) / 1.1f));
            pose.HeadRot += new Vector3(jerk * 5f, jerk * 17f, jerk * 8f) * (1f - k * 0.6f);
            pose.ChestRot += new Vector3(-6f * burst, jerk * 7f, 0f) * (1f - k);
            pose.ArmL.x += jerk * 8f;
            pose.ArmR.x -= jerk * 8f;
            if (k <= 0f) return pose;

            float run = Mathf.Clamp01((speed - 3f) / 3.5f);
            Pose sprint;
            if (GaitClips.Available)
            {
                _gait = GaitClips.Advance(_gait, speed, dt);
                float weight = GaitClips.RunWeight(speed);
                sprint = TravelPose(GaitClips.At(_gait, weight), run, _hipX + 0.01f, 0f, weight);
            }
            else sprint = Locomotion(speed, 0f); // the shamble above has moved the stride on
            sprint.ChestRot.x += 15f;
            sprint.HeadRot.x -= 14f;
            sprint.HeadRot.z += Mathf.Sin(_time * 5.3f) * 7f;
            // One arm claws ahead, the other flails with the stride.
            Vector3 reach = new Vector3(-76f + Mathf.Sin(_time * 7f) * 9f, 6f, -8f);
            if (_variant == 1) sprint.ArmR = Vector3.Lerp(sprint.ArmR, new Vector3(reach.x, -reach.y, -reach.z), 0.7f);
            else sprint.ArmL = Vector3.Lerp(sprint.ArmL, reach, 0.7f);
            return Blend(pose, sprint, k);
        }

        /// <summary>
        /// Dresses a body that lay in the pool for another infected: its clothes' tint, its gait, and everything the last one
        /// had under way (a fall, a blow, a flinch) forgotten.
        /// </summary>
        public void Restyle(Palette p)
        {
            _variant = ((p.Variant % 3) + 3) % 3;
            _runner = p.Runner;
            _time = p.Variant * 1.7f;
            _dead = false;
            _deathT = 0f;
            _swing = -1f;
            _hitFlash = 0f;
            _crouch = 0f;
            _air = 0f;
            _phase = _limpGait = _gait = p.Variant * 0.13f % 1f;
            _turnRate = 0f;
            GroundFeet = false;
            LeaveGround();
            _lastYaw = float.NaN;
            CharacterModels.Retint(_renderers, ModelName, true, _tint = CharacterModels.TintOf(p));
            _bitten = p.Bitten;
            RestyleCombat();
            Become(p.Kind);
            Animate(0f, false, true, 0f);
        }

        /// <summary>For whatever the fighting left on a body (wounds, a stagger): implemented where that is drawn.</summary>
        partial void RestyleCombat();

        /// <summary>Puts a body that was already dead when it came into view on the ground at once, without the fall.</summary>
        public void LieDown()
        {
            SetDead(true);
            Animate(0f, false, true, 2f);
        }
    }
}
