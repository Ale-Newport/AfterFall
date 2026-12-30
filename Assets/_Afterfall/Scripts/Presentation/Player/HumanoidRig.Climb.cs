using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Climbing a ladder: the feet stand on rungs and the hands hold rungs (or the stiles above the top rung),
    /// each exactly where the climber's controller puts them (<see cref="Ladder.Limbs"/>); the body stays upright
    /// and close in, the head tipped up. The legs are solved onto the ankles, the arms onto the holds.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Hip height while climbing: low enough for the legs to reach the lower rung with a bend.</summary>
        private const float ClimbPelvisY = 0.89f;

        private bool _climbOn, _climbing;
        private float _climbWeight, _climbBack;
        private Vector3 _climbAnkleL, _climbAnkleR;

        /// <summary>
        /// On a ladder this frame: the ankles at <paramref name="ankleL"/> and <paramref name="ankleR"/> (world), the
        /// hands on their holds, and the shoulders leaning <paramref name="back"/> from them (0..1). Call every frame while
        /// climbing; without a call the body eases back to standing.
        /// </summary>
        public void SetClimb(Vector3 ankleL, Vector3 ankleR, HandHold handL, HandHold handR, float back = 0f)
        {
            _climbBack = back;
            _climbAnkleL = ankleL;
            _climbAnkleR = ankleR;
            _climbOn = true;
            SetGrips(handL, handR);
        }

        // The procedural fist assumes the palm extends along the forearm. Instead solve
        // to the model's wrist after turning the hand, then restore the grip orientation.
        private void SeatClimbingHand(bool right, HandHold hold)
        {
            Transform fore = right ? _foreR : _foreL, wrist = right ? _wristR : _wristL;
            Quaternion rotation = wrist.rotation;
            Vector3 target = _skin.WristTarget(right, hold.Point, out Vector3 shoulder, out float upper, out float lower);
            BendArm(right ? _armR : _armL, fore, right, shoulder, target, 1f, upper, lower);
            wrist.localRotation = Quaternion.identity;
            TurnHand(fore, wrist, rotation);
        }

        /// <summary>How fully the body is in its climbing pose (0..1).</summary>
        public float ClimbWeight => _climbWeight;

        /// <summary>Where a shoulder joint is now (world).</summary>
        public Vector3 ShoulderPosition(bool right) => (right ? _armR : _armL).position;

        /// <summary>Where an ankle is now (world).</summary>
        public Vector3 AnklePosition(bool right) => (right ? _footR : _footL).position;

        /// <summary>Blends the climbing pose over <paramref name="standing"/> as the body takes to the ladder or leaves it.</summary>
        private Pose Climb(Pose standing, float dt)
        {
            _climbing = _climbOn && !_seated && !_dead;
            _climbOn = false;
            _climbWeight = Mathf.MoveTowards(_climbWeight, _climbing ? 1f : 0f, dt * 4f);
            if (_climbWeight <= 0f) return standing;
            float breath = Mathf.Sin(_time * 1.9f);
            var pose = new Pose
            {
                Pelvis = new Vector3(0f, ClimbPelvisY, 0.02f),
                PelvisRot = new Vector3(6f, 0f, 0f),
                ChestRot = new Vector3(6f - 15f * _climbBack + breath * 0.8f, 0f, 0f),
                HeadRot = new Vector3(-14f + 9f * _climbBack, 0f, 0f),
                // Arms up toward the rungs (the hand IK finishes them).
                ArmL = new Vector3(-118f, 0f, -10f),
                ArmR = new Vector3(-118f, 0f, 10f),
                ForeL = -45f,
                ForeR = -45f,
                FootL = transform.InverseTransformPoint(_climbAnkleL),
                FootR = transform.InverseTransformPoint(_climbAnkleR),
                FootPitchL = 0f,
                FootPitchR = 0f
            };
            return Blend(standing, pose, Ease(_climbWeight));
        }
    }
}
