using Afterfall.Domain.AI;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    public sealed partial class ZombieView
    {
        private const float BodyHeight = 1.8f, BodyRadius = 0.35f, LyingRadius = 0.22f;
        private bool _lying;
        private int _laidOn;

        /// <summary>The hit volume, on an object of its own so that it can lie along a slope.</summary>
        private CapsuleCollider _body;

        /// <summary>The middle of the hit volume (world), standing or lying.</summary>
        public Vector3 Middle => _body.bounds.center;

        /// <summary>
        /// Shows where the infected is in a fight: on the ground or getting up, thrown back by a blow. On the NavMesh the body is
        /// authoritative for its place, so the push is spent here, as fast as it is thrown and never off the walkable ground.
        /// </summary>
        private void ShowFight(ZombieState z, float dt)
        {
            if (_dead) return;
            Rig.SetDown(z.Down > ZombieSystem.GetUpSeconds, ZombieSystem.GetUpSeconds, dt <= 0f);
            bool lying = z.IsDown || _crawls;
            if (lying != _lying)
            {
                _lying = lying;
                LayBody(_lying);
                if (Agent != null) Agent.obstacleAvoidanceType = _lying ? ObstacleAvoidanceType.NoObstacleAvoidance : ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            }
            else if (_lying && _laidOn != Rig.GroundsFelt) LayBody(true);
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
            _lying = _overSill = false;
            _flight.End(Rig.transform);
            ShowKind(z);
            Rig.LieAs(CorpseRules.PoseSeed(z.Id), z.Fall, z.FellForward || _crawls);
            LayBody(false);
            if (!z.IsDead) ShowFight(z, 0f);
        }

        /// <summary>The hit volume follows the body: upright, or along the ground the way it fell, at the slope it lies on.</summary>
        private void LayBody(bool lying)
        {
            _laidOn = Rig.GroundsFelt;
            _body.transform.localPosition = new Vector3(0f, lying ? Rig.LieHeight : 0f, _stage.localPosition.z);
            _body.transform.localRotation = lying ? Rig.LieTilt : Quaternion.identity;
            _body.direction = lying ? 2 : 1;
            _body.radius = lying ? LyingRadius : BodyRadius;
            _body.height = BodyHeight;
            _body.center = lying ? new Vector3(0f, LyingRadius, (Rig.LiesForward ? 1f : -1f) * BodyHeight * 0.5f) : new Vector3(0f, BodyHeight * 0.5f, 0f);
        }

        /// <summary>A blow landed: the body reels from it at once, or falls the way it was thrown.</summary>
        public void Struck(InfectedStruck e, float staggerSeconds)
        {
            Vector3 along = (e.Position - e.From).ToOffset();
            along.y = 0f;
            if ((e.Killed || e.Down) && _gc.Session.World.Zombies.TryGetValue(Id, out ZombieState z)) Rig.LieAs(CorpseRules.PoseSeed(z.Id), z.Fall, z.FellForward || _crawls);
            if (e.Killed) return;
            if (e.Staggered || e.Down) Rig.CancelSwing();
            if (!e.Down && e.Staggered) Rig.Reel(along, staggerSeconds);
            else Rig.Flash();
        }
    }
}
