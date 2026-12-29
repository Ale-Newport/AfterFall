using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // In bed. The colonist stays beside it, where the simulation has them; the figure lies in it (Sleeper).
    public sealed partial class ColonistView
    {
        /// <summary>Nobody has seen them go to bed when the view is this new (s), or from this far away (m).</summary>
        private const float JustShown = 3f, OutOfSight = 80f;

        private Sleeper _sleeper;
        private EntityId _bedId;
        private float _shownFor, _bedTime, _startled;
        private CapsuleCollider _lying;

        /// <summary>In bed, or on the way into it or out of it: they stand still for everyone else.</summary>
        public bool Abed => _sleeper != null && _sleeper.Away;

        /// <summary>On their back in it.</summary>
        public bool LiesInBed => _sleeper != null && _sleeper.Lies;

        /// <summary>Off their feet, on it.</summary>
        public bool OnBed => _sleeper != null && _sleeper.Sits;

        /// <summary>The place on the floor under the body: beside the bed only while they stand there.</summary>
        internal Vector3 Underfoot
        {
            get
            {
                if (!Abed) return transform.position;
                Vector3 middle = _sleeper.Middle;
                return new Vector3(middle.x, transform.position.y, middle.z);
            }
        }

        /// <summary>Lies in the bed that stands there, or is on the way into it or out of it.</summary>
        internal bool IsInBedAt(Vec3 place) => Abed && Vec3.DistanceXZ(_sleeper.Bed, place) < 0.05f;

        private Structure BedOf(ColonistState c) =>
            c.Activity == ColonistActivity.Resting && _gc.Session.World.Jobs.TryGetValue(c.CurrentJob, out Job j) && j.Type == JobType.Rest
            && _gc.Session.World.Structures.TryGetValue(j.TargetStructure, out Structure bed) ? bed : null;

        /// <summary>Goes to bed, sleeps and gets up; true while there is nothing else to do with the body.</summary>
        private bool GoesToBed(ColonistState c)
        {
            if (_gc.Session.Paused) return Abed;
            float dt = Time.deltaTime;
            _shownFor += dt;
            _startled = Mathf.Max(0f, _startled - dt);
            Structure bed = _startled > 0f ? null : BedOf(c);
            if (!Abed && (bed == null || _hidden)) return false;
            Camera camera = _gc.CameraRig != null ? _gc.CameraRig.Camera : null;
            float range = camera != null ? Vector3.Distance(camera.transform.position, transform.position) : 0f;
            if (!Abed)
            {
                if (_sleeper == null) _sleeper = new Sleeper(Rig, transform, unchecked((uint)c.Id.Value * 2654435761u) >> 9);
                _bedId = bed.Id;
                _sleeper.GoTo(BedPlace.Of(_gc.Session.World, _gc.Session.Content, bed), _shownFor < JustShown || range > OutOfSight, _speed);
                _bedTime = 0f;
                if (Agent.enabled) Agent.enabled = false;
            }
            // From afar nobody sees them breathe.
            int period = !_sleeper.Lies || range < 14f ? 1 : range < 40f ? 3 : 30;
            _bedTime += dt;
            bool gone = !_gc.Session.World.Structures.ContainsKey(_bedId), stays = bed != null && bed.Id == _bedId;
            if (stays && !gone && (Time.frameCount + Id.Value) % period != 0) return true;
            Rig.FeelGround(true, range * range);
            _sleeper.Step(stays, gone, _startled > 0f || c.Status.StartsWith("Fleeing", System.StringComparison.Ordinal), _bedTime);
            _bedTime = 0f;
            Cover(_sleeper.Sits);
            if (Abed) return true;
            // On their feet again, where they stood all the while.
            _lastPos = transform.position;
            _speed = 0f;
            LastDestination = new Vector3(float.NaN, 0f, 0f);
            return false;
        }

        /// <summary>What is bumped into and aimed at lies in the bed with them.</summary>
        private void Cover(bool lies)
        {
            if (lies == (_lying != null && _lying.enabled)) return;
            if (_lying == null)
            {
                var body = new GameObject("Lying") { layer = _sleeper.Foot.gameObject.layer };
                body.transform.SetParent(_sleeper.Foot, false);
                _lying = body.AddComponent<CapsuleCollider>();
                _lying.direction = 2;
                _lying.radius = 0.2f;
                _lying.height = 1.7f;
            }
            _lying.enabled = lies;
            // It slopes with the bed, as the figure does.
            Vector3 on = new Vector3(0f, _sleeper.Height, 0f);
            _lying.center = new Vector3(0f, 0.15f, -0.88f);
            _lying.transform.SetLocalPositionAndRotation(on, _sleeper.Tilt);
            _body.enabled = !lies;
            Transform hit = _hitbox.transform;
            hit.SetParent(lies ? _sleeper.Foot : transform, false);
            // The box stands 0.9 m above its foot: laid down, its height is the length of the body.
            hit.SetLocalPositionAndRotation(lies ? on + _sleeper.Tilt * new Vector3(0f, 0.2f, 0f) : Vector3.zero, lies ? _sleeper.Tilt * Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity);
        }

        /// <summary>Out of the bed at once: carried elsewhere, or dead (<paramref name="facing"/>), when the body falls to the floor from where it is.</summary>
        private void OutOfBed(Quaternion? facing = null)
        {
            _shownFor = 0f;
            if (!Abed) return;
            if (facing != null) _sleeper.Die(facing.Value);
            else _sleeper.Leave();
            Cover(false);
        }
    }
}
