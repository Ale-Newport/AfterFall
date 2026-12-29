using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Running for one's life: bent forward and pumping with the arms instead of jogging upright, and every few seconds a look
    /// over the shoulder at what comes after them. The strides stay those of the run, so the feet do not slide.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>Degrees the trunk leans forward beyond a run's own lean, at the hips and above them.</summary>
        private const float FlightHips = 4f, FlightChest = 9f;

        /// <summary>Degrees the trunk and, beyond it, the head turn to look behind.</summary>
        private const float GlanceChest = 24f, GlanceHead = 62f;

        /// <summary>Seconds a look back takes: to turn round, to see, and to turn away again.</summary>
        private const float GlanceTurn = 0.26f, GlanceHold = 0.34f;

        private float _flight, _glance = -1f, _glanceIn = -1f, _glanceSide = 1f;
        private int _glances;

        /// <summary>They are afraid, whether they run or crouch: it shows on the face.</summary>
        public bool Frightened { get; set; }

        /// <summary>They run from the infected (their view says so); it shows once they are running.</summary>
        public bool Fleeing { get; set; }

        /// <summary>What they run from (world), if anybody knows: it decides over which shoulder they look.</summary>
        public Vector3? FleesFrom { get; set; }

        /// <summary>Whether they have turned to look behind them right now (the tour's pictures).</summary>
        public bool LooksBack => !_dead && _flight > 0f && _glance > GlanceTurn * 0.7f && _glance < GlanceTurn + GlanceHold;

        private Pose Flee(Pose pose, float speed, float dt)
        {
            if (_face != null) _face.Fear = Mathf.MoveTowards(_face.Fear, Fleeing || Frightened ? 1f : 0f, dt * 3f);
            _flight = Mathf.MoveTowards(_flight, Fleeing ? Mathf.InverseLerp(1.6f, 3.2f, speed) : 0f, dt * 2.5f);
            if (_flight <= 0f)
            {
                _glance = -1f;
                return pose;
            }
            float k = Ease(_flight), uneven = Mathf.Sin(_time * 5.3f + _idleT) * Mathf.Sin(_time * 2.1f);
            pose.PelvisRot.x += FlightHips * k;
            pose.ChestRot.x += FlightChest * k;
            pose.HeadRot.x -= (FlightHips + FlightChest) * 0.8f * k;
            // The arms do not keep the calm measure of a runner's.
            pose.ArmL.x += uneven * 9f * k;
            pose.ArmR.x -= uneven * 7f * k;
            pose.ArmL.z -= (5f + uneven * 4f) * k;
            pose.ArmR.z += (5f - uneven * 4f) * k;
            pose.ForeL -= 8f * k;
            pose.ForeR -= 8f * k;

            float back = LookBack(dt) * k * _glanceSide;
            pose.ChestRot.y += back * GlanceChest;
            pose.ChestRot.z -= back * 4f;
            pose.HeadRot.y += back * GlanceHead;
            pose.HeadRot.x += Mathf.Abs(back) * 5f;
            return pose;
        }

        /// <summary>How far they have turned to look behind them now (0–1).</summary>
        private float LookBack(float dt)
        {
            if (_glance < 0f)
            {
                // Everybody in their own time, and the first look soon.
                if (_glanceIn < 0f) _glanceIn = 0.4f + Mathf.Repeat(_idleT * 0.37f + ++_glances * 0.618f, 1f) * (_glances == 1 ? 1.2f : 3.2f);
                _glanceIn -= dt;
                if (_glanceIn > 0f) return 0f;
                _glanceIn = -1f;
                Vector3 to = FleesFrom.HasValue ? transform.InverseTransformPoint(FleesFrom.Value) : Vector3.back;
                // What is before them is seen without turning round.
                if (to.z > 0f) return 0f;
                _glanceSide = Mathf.Abs(to.x) > 0.3f * Mathf.Abs(to.z) ? Mathf.Sign(to.x) : _glances % 2 == 0 ? 1f : -1f;
                _glance = 0f;
            }
            _glance += dt;
            float left = 2f * GlanceTurn + GlanceHold - _glance;
            if (left > 0f) return Ease(Mathf.Clamp01(Mathf.Min(_glance, left) / GlanceTurn));
            _glance = -1f;
            return 0f;
        }
    }
}
