using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Going over a window's sill: hands on it, one leg over and then the other with the body bent under the head of the opening,
    /// and down into the knees. The infected do the same, worse: head first, the arms ahead.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        private bool _vaultOn;
        private float _vaultT, _vaultWeight;

        /// <summary>Over a sill this frame, <paramref name="t"/> of the way (0..1). Call every frame; without a call the body eases back.</summary>
        public void SetVault(float t)
        {
            _vaultT = Mathf.Clamp01(t);
            _vaultOn = true;
        }

        private Vector3 _sill;
        private Quaternion _sillFacing;

        internal void AtSill(float progress, Vector3 surface, Quaternion facing)
        {
            _sill = surface;
            _sillFacing = facing;
            SetVault(progress);
        }

        // Spread the hands to leave room for the first knee. The near hand takes the weight
        // while the far hand reaches out to counterbalance the landing.
        private void PlaceSillHands()
        {
            if (!_survivor || _vaultWeight <= 0f || _sillFacing == default) return;
            float take = Ease((_vaultT - .045f) / .245f) * Ease(_vaultWeight);
            _ikWeightL = take * (1f - Ease((_vaultT - .43f) / .18f));
            _ikWeightR = take * (1f - Ease((_vaultT - .53f) / .17f));
            _ikTargetL = _sill + _sillFacing * new Vector3(-.313f, -.009f, -.018f);
            _ikTargetR = _sill + _sillFacing * new Vector3(.3f, -.009f, -.018f);
            _holdL = new HandHold(_ikTargetL, Vector3.down, _sillFacing * new Vector3(-.38f, 0f, 1f).normalized);
            _holdR = new HandHold(_ikTargetR, Vector3.down, _sillFacing * new Vector3(.38f, 0f, 1f).normalized);
        }

        private Pose Vault(Pose standing, float dt)
        {
            bool on = _vaultOn && !_seated && !_dead;
            _vaultOn = false;
            _vaultWeight = Mathf.MoveTowards(_vaultWeight, on ? 1f : 0f, dt * (on ? 9f : 5f));
            if (_vaultWeight <= 0f) return standing;
            float a = CharacterLayout.AnkleY;
            // Leaning in, hands on the sill.
            var grip = new Pose
            {
                Pelvis = new Vector3(0f, 0.84f, -0.04f), PelvisRot = new Vector3(14f, 0f, 0f), ChestRot = new Vector3(26f, 0f, 0f), HeadRot = new Vector3(-16f, 0f, 0f),
                ArmL = new Vector3(-52f, 0f, -9f), ArmR = new Vector3(-52f, 0f, 9f), ForeL = -26f, ForeR = -26f,
                FootL = new Vector3(-0.1f, a + 0.05f, 0.12f), FootR = new Vector3(0.11f, a, -0.16f), FootPitchL = 0f, FootPitchR = 22f
            };
            // Astride: the left leg over, the right one still behind, bent low under the frame.
            var astride = new Pose
            {
                Pelvis = new Vector3(0.02f, 0.6f, -0.02f), PelvisRot = new Vector3(20f, 14f, 6f), ChestRot = new Vector3(34f, -8f, 0f), HeadRot = new Vector3(-22f, 0f, 0f),
                ArmL = new Vector3(-30f, 0f, -24f), ArmR = new Vector3(-12f, 0f, 16f), ForeL = -30f, ForeR = -14f,
                FootL = new Vector3(-0.12f, 0.3f, 0.5f), FootR = new Vector3(0.13f, 0.32f, -0.42f), FootPitchL = -8f, FootPitchR = 48f
            };
            // The right leg follows, the left reaches for the ground.
            var over = new Pose
            {
                Pelvis = new Vector3(-0.02f, 0.66f, -0.05f), PelvisRot = new Vector3(6f, -10f, -4f), ChestRot = new Vector3(20f, 6f, 0f), HeadRot = new Vector3(4f, 0f, 0f),
                ArmL = new Vector3(14f, 0f, -22f), ArmR = new Vector3(34f, 0f, 20f), ForeL = -22f, ForeR = -32f,
                FootL = new Vector3(-0.1f, a + 0.02f, 0.26f), FootR = new Vector3(0.13f, 0.36f, -0.16f), FootPitchL = 12f, FootPitchR = 26f
            };
            // Down, into the knees.
            var land = new Pose
            {
                Pelvis = new Vector3(0f, 0.7f, -0.05f), PelvisRot = new Vector3(14f, 0f, 0f), ChestRot = new Vector3(24f, 0f, 0f), HeadRot = new Vector3(-12f, 0f, 0f),
                ArmL = new Vector3(-26f, 0f, -20f), ArmR = new Vector3(-26f, 0f, 20f), ForeL = -34f, ForeR = -34f,
                FootL = new Vector3(-0.12f, a, 0.16f), FootR = new Vector3(0.12f, a, -0.12f), FootPitchL = 0f, FootPitchR = 14f
            };
            if (_survivor)
            {
                astride.Pelvis.y -= .075f;
                astride.PelvisRot.y += 14f;
                astride.ChestRot.y -= 19f;
                astride.FootL.y += .12f;
                astride.FootR.y += .08f;
                over.FootR.y += .14f;
                over.FootR.z += .14f;
                over.ArmL.x -= 51f;
            }
            if (_shambling)
            {
                // It falls in rather than climbs.
                grip.ArmL.x = grip.ArmR.x = -96f;
                grip.ChestRot.x += 12f;
                astride.ArmL = new Vector3(-104f, 0f, -14f);
                astride.ArmR = new Vector3(-88f, 0f, 10f);
                astride.ChestRot = new Vector3(50f, 9f, 5f);
                astride.HeadRot = new Vector3(-34f, -12f, 9f);
                over.ArmL.x = over.ArmR.x = -70f;
                over.ChestRot.x += 22f;
                land.ArmL.x = land.ArmR.x = -62f;
                land.Pelvis.y -= 0.1f;
                land.ChestRot.x += 20f;
            }
            float t = _vaultT;
            Pose pose = t < 0.16f ? Blend(standing, grip, Ease(t / 0.16f)) : t < 0.46f ? Blend(grip, astride, Ease((t - 0.16f) / 0.3f))
                : t < 0.72f ? Blend(astride, over, Ease((t - 0.46f) / 0.26f)) : t < 0.88f ? Blend(over, land, Ease((t - 0.72f) / 0.16f)) : Blend(land, standing, Ease((t - 0.88f) / 0.12f));
            return Blend(standing, pose, Ease(_vaultWeight));
        }
    }
}
