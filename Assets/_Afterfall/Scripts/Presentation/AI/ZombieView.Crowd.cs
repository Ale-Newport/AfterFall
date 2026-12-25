using Afterfall.Domain.AI;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What makes many infected bodies cheap: bodies are used again instead of built anew, distant ones are posed less often,
    /// paths are asked for a few at a time, and nobody far away steers around the others.
    /// </summary>
    public sealed partial class ZombieView
    {
        private const int MaleModels = 4, Models = 6;

        /// <summary>The lean, young ones in light clothes: the workman and the woman in a vest and jeans.</summary>
        private static readonly int[] RunnerModels = { 2, 4 };

        /// <summary>Seconds after which a body has finished falling and closed its eyes.</summary>
        private const float SettleSeconds = 1.6f;

        /// <summary>Paths asked for in one frame, by all infected together.</summary>
        public const int PathsPerFrame = 8;

        /// <summary>Beyond this distance the infected do not steer around each other.</summary>
        private const float AvoidanceRange = 40f;

        private static int _pathFrame, _paths;

        private float _repathAt, _replaceAt;
        private float _poseTime, _poseDistance;
        private bool _hidden;

        /// <summary>A new goal is waiting for its turn at the pathfinder.</summary>
        public bool WantsPath { get; private set; }

        /// <summary>Which of the ninety looks an infected has: always the same one, from its id.</summary>
        public static int LookOf(ZombieState z)
        {
            unchecked
            {
                uint h = (uint)(z.Id.Value ^ (z.Id.Value >> 32)) * 0x9E3779B1u;
                h ^= h >> 15;
                h *= 0x85EBCA77u;
                h ^= h >> 13;
                return (int)(h % (Models * 5 * 3));
            }
        }

        public static HumanoidRig.Palette PaletteOf(ZombieState z) => PaletteFor(LookOf(z), z.Archetype == "runner");

        /// <summary>
        /// The one number the rig takes everything from: its remainder by 4 (2 for women) picks the model, by 5 the tint of the
        /// clothes and by 3 the gait.
        /// </summary>
        private static int VariantFor(int model, int tint, int gait)
        {
            int number = model < MaleModels ? model : model - MaleModels;
            return (45 * number + 36 * tint + 40 * gait) % 60;
        }

        /// <summary>The name of the model an infected needs, so a body of that model can be used again for it ("" when it is a procedural one).</summary>
        public static string ModelOf(ZombieState z) => CharacterModels.Enabled && CharacterModels.Available ? CharacterModels.Pick(PaletteOf(z), true) : "";

        /// <summary>Takes a body out of the pool for another infected.</summary>
        public void Reuse(ZombieState z)
        {
            _dead = false;
            _body.enabled = true;
            Rig.Restyle(PaletteOf(z));
            Wake(z);
        }

        /// <summary>Puts the body where its infected is and starts it.</summary>
        private void Wake(ZombieState z)
        {
            Id = z.Id;
            transform.SetPositionAndRotation(z.Position.ToUnity(), Quaternion.Euler(0, z.Yaw, 0));
            LastDestination = new Vector3(float.NaN, 0, 0);
            StuckTime = 0f;
            PathFailed = WantsPath = false;
            _repathAt = _replaceAt = 0f;
            _speed = _poseTime = _poseDistance = 0f;
            Show(_gc.ShowsInfected(Id));
            gameObject.SetActive(true);
            if (!z.IsDead) StayOnNavMesh();
            _lastPos = transform.position;
            Woken(z);
            if (!z.IsDead) return;
            SetDead();
            // Dead before it came into view: it lies there already.
            Rig.LieDown();
        }

        /// <summary>For parts of the body that others keep (wounds, a stagger): called when it starts for an infected, new or used again.</summary>
        partial void Woken(ZombieState z);

        /// <summary>Back into the pool.</summary>
        public void Rest()
        {
            if (Agent.enabled) Agent.enabled = false;
            Id = Afterfall.Core.EntityId.None;
            gameObject.SetActive(false);
        }

        /// <summary>The floating origin moved, and the body with it: it is put back on the moved NavMesh in the next frame.</summary>
        public void Shifted()
        {
            if (Agent.enabled) Agent.enabled = false;
            _replaceAt = 0f;
            _lastPos = transform.position;
        }

        /// <summary>Whether it is drawn (the strategic view shows only those the survivor has seen).</summary>
        public void Show(bool shown)
        {
            if (_hidden != shown) return;
            _hidden = !shown;
            Rig.SetVisible(shown);
        }

        /// <summary>
        /// Puts the agent on the NavMesh once there is one under it, and takes it off when that part was dropped as the
        /// survivor moved on. Looked for twice a second, since most of those without one are far away.
        /// </summary>
        private void StayOnNavMesh()
        {
            if (Agent == null || !_gc.NavReady) return;
            if (Agent.enabled)
            {
                if (Agent.isOnNavMesh) return;
                Agent.enabled = false;
            }
            if (Time.time < _replaceAt) return;
            _replaceAt = Time.time + 0.4f + (Id.Value & 3) * 0.05f;
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas)) return;
            Agent.enabled = true;
            Agent.Warp(hit.position);
            LastDestination = new Vector3(float.NaN, 0, 0);
        }

        /// <summary>
        /// Whether to ask for a path to a goal now: only when the goal has moved, less often the farther it is, and at most
        /// <see cref="PathsPerFrame"/> of all the infected in one frame. Until then it keeps to its old path.
        /// </summary>
        public bool MayPathTo(Vector3 goal)
        {
            bool none = float.IsNaN(LastDestination.x);
            WantsPath = none || (goal - LastDestination).sqrMagnitude > 0.6f;
            if (!WantsPath) return false;
            // A goal somewhere else altogether is not a chase whose prey took a step.
            bool elsewhere = none || (goal - LastDestination).sqrMagnitude > 36f;
            if (!elsewhere && Time.time < _repathAt) return false;
            if (_pathFrame != Time.frameCount)
            {
                _pathFrame = Time.frameCount;
                _paths = 0;
            }
            if (_paths >= PathsPerFrame) return false;
            _paths++;
            _repathAt = Time.time + Mathf.Clamp((goal - transform.position).magnitude * 0.1f, 0.25f, 2f);
            WantsPath = false;
            return true;
        }

        /// <summary>Asks for a path. A goal some way off was read from the map and may lie inside a house: the nearest free ground does.</summary>
        public bool PathTo(Vector3 goal)
        {
            LastDestination = goal;
            if ((goal - transform.position).sqrMagnitude > 20f * 20f && NavMesh.SamplePosition(goal, out NavMeshHit hit, 10f, NavMesh.AllAreas)) goal = hit.position;
            return Agent.SetDestination(goal);
        }

        /// <summary>Moves the skeleton: every frame close by, in longer steps farther away or out of the picture.</summary>
        private void Pose(ZombieState z, Vector3 pos, float dt)
        {
            _poseTime += dt;
            _poseDistance += _speed * dt;
            Camera camera = _gc.CameraRig != null ? _gc.CameraRig.Camera : null;
            int period = 1;
            if (camera != null)
            {
                Vector3 to = pos - camera.transform.position;
                float d = to.sqrMagnitude;
                period = d < 20f * 20f ? 1 : d < 45f * 45f ? 2 : d < 90f * 90f ? 4 : 8;
                // Behind the camera only its shadow can be seen.
                if (d > 8f * 8f && Vector3.Dot(to, camera.transform.forward) < 0f) period = Mathf.Max(period, 6);
                // A blow, a stagger or a fall is over in a moment: nothing of it is skipped close by.
                if (d < 30f * 30f && (z.Mode == ZombieMode.Attack || z.WindUp > 0f || z.Stagger > 0f || z.IsDown)) period = 1;
            }
            if (_hidden) period = 8;
            // Staggered by id, so a horde does not pose in the same frame; never longer than a tenth of a second or so.
            if ((Time.frameCount + Id.Value) % period != 0 && _poseTime < period * 0.02f) return;
            Rig.Animate(_poseDistance / _poseTime, false, true, _poseTime);
            _poseTime = _poseDistance = 0f;
            float range = _gc.Player != null ? (pos - _gc.Player.transform.position).sqrMagnitude : 0f;
            ObstacleAvoidanceType avoid = !_lying && range < AvoidanceRange * AvoidanceRange ? ObstacleAvoidanceType.LowQualityObstacleAvoidance : ObstacleAvoidanceType.NoObstacleAvoidance;
            if (Agent.obstacleAvoidanceType != avoid) Agent.obstacleAvoidanceType = avoid;
        }
    }
}
