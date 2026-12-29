using Afterfall.Domain.AI;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class ZombieView
    {
        private bool _overSill;
        private float _sillT;

        /// <summary>
        /// A body whose path leads through an open or broken window climbs it, and one that climbs is placed by hand: the NavMesh
        /// ends at the wall. True while it is half way through.
        /// </summary>
        private bool AtWindow(ZombieState z, float dt)
        {
            if (!z.IsClimbing && OnNavMesh && Agent.isOnOffMeshLink)
            {
                string window = _gc.WindowLinkAt(transform.position);
                // Boarded up or shut since it set out, or its legs shot from under it: off the link, and another way.
                if (window == null || _crawls)
                {
                    Agent.Warp(transform.position);
                    LastDestination = new Vector3(float.NaN, 0, 0);
                }
                else _gc.Session.Zombies.ClimbThrough(z, window);
            }
            if (!z.IsClimbing)
            {
                if (!_overSill) return false;
                // Through, or struck down half way: the domain says on which side.
                _overSill = false;
                transform.position = z.Position.ToUnity();
                _lastPos = transform.position;
                _replaceAt = 0f;
                return false;
            }
            float now = 1f - z.Climb / WindowRules.InfectedClimbSeconds;
            if (!_overSill)
            {
                _overSill = true;
                _sillT = now;
                if (Agent.enabled) Agent.enabled = false;
                LastDestination = new Vector3(float.NaN, 0, 0);
            }
            // The simulation counts ten times a second; the body moves on in between.
            _sillT = Mathf.Clamp(_sillT + dt / WindowRules.InfectedClimbSeconds, now, Mathf.Min(1f, now + 0.05f));
            Vector3 along = (z.ClimbTo - z.ClimbFrom).ToOffset();
            along.y = 0f;
            transform.position = ZombieState.ClimbPath(z.ClimbFrom, z.ClimbOver, z.ClimbTo, _sillT).ToUnity();
            if (along.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(along), 300f * dt);
            _lastPos = transform.position;
            Rig.GroundFeet = false;
            Rig.SetVault(_sillT);
            Rig.Animate(0f, false, true, dt);
            return true;
        }
    }
}
