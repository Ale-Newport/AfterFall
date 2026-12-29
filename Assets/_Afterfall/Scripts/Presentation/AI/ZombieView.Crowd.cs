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
        /// <summary>
        /// The bodies the infected come in: the six made for them, and those of the survivors, greyed. In this order men and
        /// women, suits, overalls and shirts alternate.
        /// </summary>
        private static readonly string[] Bodies =
        {
            "infected_m1", "infected_f1", "infected_m3", "colonist_m2", "infected_f2", "infected_m4",
            "colonist_f3", "infected_m2", "colonist_f", "colonist_m3", "colonist_f2", "colonist_m"
        };

        /// <summary>The runners' bodies: the lean ones, in clothes that can be soaked.</summary>
        private static readonly string[] RunnerBodies = { "infected_m3", "infected_f1", "colonist_m2", "colonist_f3", "colonist_m", "infected_m2" };

        /// <summary>Seconds after which a body has finished falling and closed its eyes.</summary>
        private const float SettleSeconds = 1.6f;

        /// <summary>How fast a body that falls among others goes down beside them (m/s).</summary>
        internal const float SettlePace = 1.6f;

        /// <summary>Paths asked for in one frame, by all infected together.</summary>
        public const int PathsPerFrame = 8;

        /// <summary>Beyond this distance the infected do not steer around each other.</summary>
        private const float AvoidanceRange = 40f;

        private static int _pathFrame, _paths;

        /// <summary>Seconds a body may take to be put on the NavMesh; one that is on none by then walks in straight lines.</summary>
        private const float FeetSeconds = 1.5f;

        private float _repathAt, _replaceAt, _feetUntil;
        private float _poseTime, _poseDistance;
        private bool _hidden;

        /// <summary>It has only just been given its body, or the world was moved under it.</summary>
        public bool FindingItsFeet => Time.time < _feetUntil;

        /// <summary>A new goal is waiting for its turn at the pathfinder.</summary>
        public bool WantsPath { get; private set; }

        /// <summary>The name of the model an infected needs, so a body of that model can be used again for it ("" when it is a procedural one).</summary>
        public static string ModelOf(ZombieState z) => CharacterModels.Enabled && CharacterModels.Available ? CharacterModels.Pick(PaletteOf(z), true) : "";

        /// <summary>Takes a body out of the pool for another infected.</summary>
        public void Reuse(ZombieState z)
        {
            _dead = false;
            _body.enabled = true;
            Rig.Restyle(PaletteOf(z));
            _archetype = "";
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
            _feetUntil = Time.time + FeetSeconds;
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
            _fallen = z.DeadTime;
            Rig.Fester(_fallen);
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
            _feetUntil = Time.time + FeetSeconds;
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
            if (Agent == null) return;
            if (!_gc.NavReady)
            {
                _feetUntil = Time.time + FeetSeconds;
                return;
            }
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
            float d = float.MaxValue;
            if (camera != null)
            {
                Vector3 to = pos - camera.transform.position;
                d = to.sqrMagnitude;
                period = d < 20f * 20f ? 1 : d < 45f * 45f ? 2 : d < 90f * 90f ? 4 : 8;
                // Behind the camera only its shadow can be seen.
                if (d > 8f * 8f && Vector3.Dot(to, camera.transform.forward) < 0f) period = Mathf.Max(period, 6);
                // A blow, a stagger or a fall is over in a moment: nothing of it is skipped close by.
                if (d < 30f * 30f && (z.Mode == ZombieMode.Attack || z.WindUp > 0f || z.Stagger > 0f || z.IsDown)) period = 1;
            }
            if (_hidden) period = 8;
            // Staggered by id, so a horde does not pose in the same frame; never longer than a tenth of a second or so.
            if ((Time.frameCount + Id.Value) % period != 0 && _poseTime < period * 0.02f) return;
            Rig.FeelGround(!_hidden && !_flight.Active, d);
            Rig.Animate(_poseDistance / _poseTime, false, true, _poseTime);
            _poseTime = _poseDistance = 0f;
            float range = _gc.Player != null ? (pos - _gc.Player.transform.position).sqrMagnitude : 0f;
            ObstacleAvoidanceType avoid = !_lying && range < AvoidanceRange * AvoidanceRange ? ObstacleAvoidanceType.LowQualityObstacleAvoidance : ObstacleAvoidanceType.NoObstacleAvoidance;
            if (Agent.obstacleAvoidanceType != avoid) Agent.obstacleAvoidanceType = avoid;
            KeepRoom(z, Mathf.Sqrt(range));
            // The hit volume goes up with whoever stands on a body, or a shot at the head would pass for one at the chest; and down with the feet.
            if (!_lying && Mathf.Abs(_body.transform.localPosition.y - Rig.Lifted) > 0.02f) _body.transform.localPosition = new Vector3(0f, Rig.Lifted, _body.transform.localPosition.z);
        }

        /// <summary>The room a body keeps to the others on its way, and in the press around the survivor, where backs are bent and arms reach out (m).</summary>
        private const float Room = 0.35f, RoomInCrowd = 0.42f, CrowdAround = 4f;

        /// <summary>From this far on one that stands still has others before it (m); its attack begins closer in.</summary>
        private const float SecondRow = 1.8f;

        /// <summary>
        /// Around the survivor they stand a little farther apart, and those of the second row, who get no nearer, hold their arms
        /// in. In a house they stay as slim as on their way: a doorway lets one through at a time. The hit volume does not change.
        /// </summary>
        private void KeepRoom(ZombieState z, float range)
        {
            bool near = range < CrowdAround && !_lying && !_overSill;
            float room = near && !(_gc.Audio?.Place?.Indoors ?? false) ? RoomInCrowd : Room;
            if (Agent.radius != room) Agent.radius = room;
            Rig.Crammed = near && range > SecondRow && _speed < 0.35f && z.Mode == ZombieMode.Chase && z.WindUp <= 0f && z.Stagger <= 0f;
        }
    }
}
