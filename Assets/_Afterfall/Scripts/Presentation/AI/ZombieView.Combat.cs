using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    public sealed partial class ZombieView
    {
        private const float BodyHeight = 1.8f, BodyRadius = 0.35f, LyingRadius = 0.22f;
        private bool _lying;
        private CapsuleCollider _body;

        /// <summary>
        /// Shows where the infected is in a fight: on the ground or getting up, thrown back by a blow. On the NavMesh the body is
        /// authoritative for its place, so the push is spent here, as fast as it is thrown and never off the walkable ground.
        /// </summary>
        private void ShowFight(ZombieState z, float dt)
        {
            if (_dead) return;
            Rig.SetDown(z.Down > ZombieSystem.GetUpSeconds, ZombieSystem.GetUpSeconds, dt <= 0f);
            if (z.IsDown != _lying)
            {
                _lying = z.IsDown;
                LayBody(_lying);
                if (Agent != null) Agent.obstacleAvoidanceType = _lying ? ObstacleAvoidanceType.NoObstacleAvoidance : ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            }
            if (dt > 0f && OnNavMesh && (z.PushX != 0f || z.PushZ != 0f))
            {
                // Fast at first, then sliding to a stop.
                float left = new Vector2(z.PushX, z.PushZ).magnitude;
                Agent.Move(z.TakePush(Mathf.Max(0.6f, Mathf.Min(ZombieSystem.PushSpeed, left * 9f)) * dt).ToOffset());
            }
        }

        /// <summary>A body starts for an infected, new or out of the pool: upright, or in the middle of the fight a save left it in.</summary>
        partial void Woken(ZombieState z)
        {
            _lying = false;
            _flight.End(Rig.transform);
            LayBody(false);
            if (!z.IsDead) ShowFight(z, 0f);
        }

        /// <summary>The hit volume follows the body: upright, or along the ground the way it fell.</summary>
        private void LayBody(bool lying)
        {
            if (_body == null) _body = GetComponent<CapsuleCollider>();
            if (_body == null) return;
            _body.direction = lying ? 2 : 1;
            _body.radius = lying ? LyingRadius : BodyRadius;
            _body.height = BodyHeight;
            _body.center = lying ? new Vector3(0f, LyingRadius + Mathf.Clamp(Rig.LyingRise, -0.6f, 0.6f), (Rig.LiesForward ? 1f : -1f) * BodyHeight * 0.5f) : new Vector3(0f, BodyHeight * 0.5f, 0f);
        }

        /// <summary>A blow landed: the body reels from it at once, or falls the way it was thrown.</summary>
        public void Struck(InfectedStruck e, float staggerSeconds)
        {
            Vector3 along = (e.Position - e.From).ToOffset();
            along.y = 0f;
            if (e.Killed || e.Down) Rig.FallTowards(along);
            if (e.Killed) return;
            if (e.Staggered || e.Down) Rig.CancelSwing();
            if (!e.Down && e.Staggered) Rig.Reel(along, staggerSeconds);
            else Rig.Flash();
        }
    }
}
