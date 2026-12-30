using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Climbing through a window: up to the sill, over it with the legs drawn up, and down on the other side. As on a ladder the
    /// controller is off and the body is placed every frame, from places of the world, so it moves with a shifted origin.
    /// </summary>
    public sealed partial class PlayerCharacter
    {
        private bool _overSill;
        private float _sillT;
        private Vec3 _sillFrom, _sillOver, _sillTo;
        private Action _overDone;

        /// <summary>Half way through a window.</summary>
        public bool InWindow => _overSill;

        /// <summary>How far through it, 0 to 1.</summary>
        public float WindowProgress => _overSill ? _sillT : 0f;

        /// <summary>Climbs from where the survivor stands over a sill to a place on the other side; <paramref name="over"/> runs as they come over it.</summary>
        internal void ClimbThrough(Vec3 sill, Vec3 to, Action over)
        {
            if (Climbing || Vehicle != null || Flight.Active) return;
            EndAction();
            if (_crouching) ToggleCrouch();
            _overSill = true;
            _sillT = 0f;
            _sillFrom = transform.position.ToSim();
            _sillOver = sill;
            _sillTo = to;
            _overDone = over;
            _cc.enabled = false;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
        }

        private void LeaveWindow()
        {
            // Killed or carried off half way: on the nearer side, never in the wall.
            transform.position = (_sillT < 0.5f ? _sillFrom : _sillTo).ToUnity();
            _overSill = false;
            _overDone = null;
            _yaw = transform.eulerAngles.y;
            _cc.enabled = true;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
        }

        private bool UpdateWindowClimb(float dt, bool dead)
        {
            if (!_overSill) return false;
            if (dead)
            {
                LeaveWindow();
                return false;
            }
            _cc.enabled = false;
            float before = _sillT;
            _sillT = Mathf.Min(1f, _sillT + dt / WindowRules.ClimbSeconds);
            Vector3 along = (_sillTo - _sillFrom).ToOffset();
            along.y = 0f;
            Quaternion facing = along.sqrMagnitude > 0.01f ? Quaternion.LookRotation(along) : transform.rotation;
            transform.SetPositionAndRotation(ZombieState.ClimbPath(_sillFrom, _sillOver, _sillTo, _sillT).ToUnity(), Quaternion.RotateTowards(transform.rotation, facing, 540f * dt));
            if (before < 0.5f && _sillT >= 0.5f)
            {
                Action done = _overDone;
                _overDone = null;
                done?.Invoke();
            }
            _yaw = transform.eulerAngles.y;
            HorizontalSpeed = 0f;
            IsSprinting = false;
            Rig.SetDead(false);
            Rig.SetHeldItem(null);
            ShowPack();
            Rig.AtSill(_sillT, _sillOver.ToUnity() + Vector3.up * WindowRules.Tuck, facing);
            Rig.Animate(0f, false, true, dt);
            _gc.Session.ReportPlayerTransform(transform.position.ToSim(), _yaw, new PlayerActivity { Moving = true });
            if (_sillT >= 1f) LeaveWindow();
            return true;
        }
    }
}
