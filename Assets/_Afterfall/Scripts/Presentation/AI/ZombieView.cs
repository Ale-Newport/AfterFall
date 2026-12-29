using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    /// <summary>Physical body of a nearby infected: NavMeshAgent movement, rig animation, hit volume.</summary>
    public sealed partial class ZombieView : EntityView
    {
        public NavMeshAgent Agent;
        public HumanoidRig Rig;
        public Vector3 LastDestination = new Vector3(float.NaN, 0, 0);
        public float StuckTime;
        public bool PathFailed;
        private GameController _gc;
        private Vector3 _lastPos;
        private float _speed;
        private bool _dead;
        private float _fallen;

        /// <summary>
        /// Look of an infected (see <see cref="InfectedLook"/>): one of twelve bodies in one of four dyes, with one of three
        /// gaits; a runner's clothes are soaked. The procedural bodies come in three kinds (office worker, hoodie, labourer).
        /// </summary>
        public static HumanoidRig.Palette PaletteFor(int look, bool runner = false)
        {
            int model = InfectedLook.Body(look), dye = InfectedLook.Dye(look);
            string body = runner ? RunnerBodies[model % RunnerBodies.Length] : Bodies[model];
            var p = new HumanoidRig.Palette
            {
                Skin = new Color(0.55f, 0.6f, 0.49f),
                Accent = new Color(0.22f, 0.17f, 0.13f),
                // Its remainder by 3 is the gait; the rest only sets the figures' clocks apart.
                Variant = 3 * (model + InfectedLook.Bodies * dye) + InfectedLook.Gait(look),
                Model = body,
                Dye = dye,
                Runner = runner
            };
            // The procedural bodies are sculpted once per look, so without the skinned models there are fewer.
            if (!CharacterModels.Enabled || !CharacterModels.Available) p.Variant %= 3;
            switch (body.Contains("_f") ? 1 : model % 4 < 2 ? 0 : 2)
            {
                case 0:
                    p.Shirt = new Color(0.62f, 0.6f, 0.52f);
                    p.Pants = new Color(0.2f, 0.2f, 0.22f);
                    p.Shoes = new Color(0.09f, 0.08f, 0.08f);
                    p.Hair = new Color(0.26f, 0.23f, 0.19f);
                    p.Outfit = HumanoidRig.Outfit.DressShirt;
                    p.Legwear = HumanoidRig.Legwear.Work;
                    p.Footwear = HumanoidRig.Footwear.Shoes;
                    p.HairStyle = HumanoidRig.HairStyle.Balding;
                    break;
                case 1:
                    p.Shirt = new Color(0.27f, 0.31f, 0.37f);
                    p.Pants = new Color(0.26f, 0.31f, 0.4f);
                    p.Shoes = new Color(0.34f, 0.33f, 0.32f);
                    p.Hair = new Color(0.2f, 0.16f, 0.12f);
                    p.Outfit = HumanoidRig.Outfit.Hoodie;
                    p.Legwear = HumanoidRig.Legwear.Jeans;
                    p.Footwear = HumanoidRig.Footwear.Shoes;
                    p.HairStyle = HumanoidRig.HairStyle.Long;
                    p.Female = true;
                    break;
                default:
                    p.Shirt = new Color(0.42f, 0.31f, 0.22f);
                    p.Pants = new Color(0.29f, 0.28f, 0.23f);
                    p.Shoes = new Color(0.2f, 0.15f, 0.1f);
                    p.Hair = new Color(0.15f, 0.13f, 0.1f);
                    p.Outfit = HumanoidRig.Outfit.WorkJacket;
                    p.Legwear = HumanoidRig.Legwear.Cargo;
                    p.HairStyle = HumanoidRig.HairStyle.Crop;
                    break;
            }
            return p;
        }

        public static ZombieView Create(Transform parent, ZombieState z, GameController gc)
        {
            // Built inactive so the NavMeshAgent is not placed before we know a NavMesh exists.
            var go = new GameObject("Zombie");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.layer = Layers.Zombie;
            var view = go.AddComponent<ZombieView>();
            view._gc = gc;
            var hit = new GameObject("Hit volume") { layer = Layers.Zombie };
            hit.transform.SetParent(go.transform, false);
            view._body = hit.AddComponent<CapsuleCollider>();
            view._stage = new GameObject("Stage").transform;
            view._stage.SetParent(go.transform, false);
            view.Rig = HumanoidRig.Create(view._stage, PaletteOf(z), true);
            Shapes.SetLayerRecursive(view.Rig.gameObject, Layers.Zombie);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = 1f;
            agent.angularSpeed = 300f;
            agent.acceleration = 10f;
            agent.stoppingDistance = StopsBefore;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            view.Agent = agent;
            agent.enabled = false;
            // It climbs through windows itself (ZombieView.Window.cs).
            agent.autoTraverseOffMeshLink = false;
            view.Wake(z);
            return view;
        }

        /// <summary>How far before its goal a body stops (m).</summary>
        private const float StopsBefore = 1.1f;

        /// <summary>
        /// Lets it stop that far before the goal and not before the end of its way: somebody on a table is reached from the edge
        /// of it. A way that ends at a wall is left as it is.
        /// </summary>
        public void StopBeforeGoal()
        {
            float stop = StopsBefore;
            if (!Agent.pathPending && Agent.pathStatus == NavMeshPathStatus.PathComplete && !float.IsNaN(LastDestination.x))
            {
                Vector3 end = Agent.pathEndPosition - LastDestination;
                stop = Mathf.Max(0f, StopsBefore - new Vector2(end.x, end.z).magnitude);
            }
            if (Mathf.Abs(Agent.stoppingDistance - stop) > 0.02f) Agent.stoppingDistance = stop;
        }

        public bool OnNavMesh => Agent != null && Agent.enabled && Agent.isOnNavMesh;

        public void SetDead()
        {
            if (_dead) return;
            _dead = true;
            _fallen = 0f;
            Rig.SetDead(true);
            if (Agent != null && Agent.enabled)
            {
                if (Agent.isOnNavMesh) Agent.isStopped = true;
                Agent.enabled = false;
            }
            if (_body != null) _body.enabled = false;
        }

        private void Update()
        {
            if (_gc?.Session == null) return;
            if (!_gc.Session.World.Zombies.TryGetValue(Id, out ZombieState z)) return;
            if (z.IsDead)
            {
                if (_overSill)
                {
                    // Killed half way through a window: it falls on the side the domain says, and its body is laid there.
                    _overSill = false;
                    transform.position = _lastPos = z.Position.ToUnity();
                }
                SetDead();
            }
            if (_gc.Session.Paused)
            {
                // The simulation is frozen: agents must not keep walking to their last destination.
                if (OnNavMesh) Agent.isStopped = true;
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            bool thrown = Fly(z, dt);
            if (_dead)
            {
                // Once it lies still there is nothing left to work out.
                if (_fallen > Settled) return;
                _fallen += dt;
                // Where others lie already it goes down beside them (ZombieSystem.OthersLie).
                if (!thrown) transform.position = Vector3.MoveTowards(transform.position, z.Position.ToUnity(), SettlePace * dt);
                if (_bursts) Rig.Fester(_fallen);
                Rig.Animate(0f, false, true, dt);
                return;
            }
            if (!thrown && AtWindow(z, dt)) return;
            if (!thrown) StayOnNavMesh();
            if (!OnNavMesh && !thrown)
            {
                // Fallback locomotion: follow the domain position, glued to the terrain or the floor it is on.
                Vector3 target = z.Position.ToUnity();
                target.y = _gc.Session.World.Layout.FootingAt(z.Position);
                transform.position = Vector3.MoveTowards(transform.position, target, 6f * dt);
            }
            ShowKind(z);
            ShowFight(z, dt);
            if (!z.IsDown) transform.rotation = OnNavMesh && Agent.velocity.sqrMagnitude > 0.05f
                ? Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(Agent.velocity.x, 0, Agent.velocity.z)), dt * 8f)
                : Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, z.Yaw, 0), dt * 6f);

            Vector3 pos = transform.position;
            _speed = Mathf.Lerp(_speed, new Vector3(pos.x - _lastPos.x, 0, pos.z - _lastPos.z).magnitude / dt, dt * 8f);
            _lastPos = pos;
            if (OnNavMesh)
            {
                // The physical body is authoritative for position.
                z.Position = pos.ToSim();
                z.Yaw = transform.eulerAngles.y;
            }
            Pose(z, pos, dt);
        }
    }

    /// <summary>
    /// Connects the pure zombie AI to Unity: line of sight by physics linecast, movement and
    /// path status from NavMeshAgents. Infected without a view (far away) keep moving in
    /// simplified straight lines so the world stays alive without full simulation cost.
    /// </summary>
    public sealed class NavZombieAdapter : IZombieWorldAdapter, IReachAdapter, IWayAdapter, IRoomAdapter
    {
        private readonly GameController _gc;
        private readonly DirectZombieAdapter _fallback = new DirectZombieAdapter();

        public NavZombieAdapter(GameController gc)
        {
            _gc = gc;
        }

        public bool HasLineOfSight(ZombieState zombie, Vec3 target)
        {
            if (_gc.Sync.ZombieViewOf(zombie.Id) == null) return false;
            Vector3 eye = zombie.Position.ToUnity() + Vector3.up * (_gc.Session.Zombies.LiesLow(zombie) ? 0.45f : 1.6f);
            // Through windows too: what is drawn or nailed across them is the session's to know (ZombieSystem.Obscured).
            return GlassSight.Clear(eye, target.ToUnity() + Vector3.up * _gc.Session.SeenHeight(target));
        }

        public bool CanReach(ZombieState zombie, Vec3 target) => _gc.Sync.ZombieViewOf(zombie.Id) != null &&
            !Physics.Linecast(zombie.Position.ToUnity() + Vector3.up * (_gc.Session.Zombies.LiesLow(zombie) ? 0.45f : 1.5f), target.ToUnity() + Vector3.up * 1.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore);

        public ZombieNavStatus GetNavStatus(ZombieState zombie)
        {
            ZombieView v = _gc.Sync.ZombieViewOf(zombie.Id);
            if (v == null || !v.OnNavMesh) return _fallback.GetNavStatus(zombie);
            NavMeshAgent a = v.Agent;
            bool arrived = !a.pathPending && a.remainingDistance <= a.stoppingDistance + 0.4f;
            // The end of a partial path (a wall or barricade in the way) is not the goal: keep pursuing,
            // so the stall turns into a breach instead of the infected giving up and searching.
            Vector3 end = a.pathEndPosition - v.LastDestination;
            // The floor below the goal is not the goal either.
            bool known = !float.IsNaN(v.LastDestination.x), off = known && (new Vector2(end.x, end.z).magnitude > 1.0f || Mathf.Abs(end.y) > DoorRules.FloorReach);
            bool shortOfGoal = a.pathStatus == NavMeshPathStatus.PathPartial && off;
            var s = new ZombieNavStatus
            {
                // Still on the way to an older goal while the new one waits for its path.
                ReachedDestination = arrived && !shortOfGoal && !v.WantsPath,
                PathFailed = v.PathFailed,
                Way = !known || a.pathPending || v.WantsPath ? WayToGoal.Pending : a.pathStatus == NavMeshPathStatus.PathInvalid ? WayToGoal.Unknown
                    : a.pathStatus == NavMeshPathStatus.PathPartial || (off && !SleepRoutes.Beside(v.LastDestination, a.pathEndPosition)) ? WayToGoal.Short : WayToGoal.Whole
            };
            v.PathFailed = false;
            return s;
        }

        public Vec3 Towards(ZombieState zombie, Vec3 place)
        {
            ZombieView v = _gc.Sync.ZombieViewOf(zombie.Id);
            if (v == null || !v.OnNavMesh) return zombie.Position;
            Vector3 to = place.ToUnity();
            if (NavMesh.Raycast(v.transform.position, to, out NavMeshHit wall, v.Agent.areaMask)) return wall.position.ToSim();
            return NavMesh.SamplePosition(to, out NavMeshHit there, 0.8f, v.Agent.areaMask) ? there.position.ToSim() : zombie.Position;
        }

        public WayToGoal WayTo(ZombieState zombie, Vec3 place)
        {
            ZombieView v = _gc.Sync.ZombieViewOf(zombie.Id);
            if (v == null || !v.OnNavMesh) return WayToGoal.Unknown;
            WayToGoal way = SleepRoutes.Way(v.transform.position, place.ToUnity(), v.Agent.areaMask);
            // The way it was given before that opened still ends at the barrier: it asks for a new one.
            if (way == WayToGoal.Whole && v.Agent.pathStatus != NavMeshPathStatus.PathComplete) v.LastDestination = new Vector3(float.NaN, 0, 0);
            return way;
        }

        public void Apply(ZombieState zombie, ZombieArchetype archetype, ZombieDecision decision, float dt)
        {
            ZombieView v = _gc.Sync.ZombieViewOf(zombie.Id);
            if (v == null || !v.OnNavMesh)
            {
                // Its body is on its way or about to find its feet: until then it stays where it is rather than walk through walls.
                bool waits = !_gc.NavReady || (v != null ? v.FindingItsFeet : Vec3.Distance(zombie.Position, _gc.Session.Player.Position) <= WorldSync.ZombieViewRadius);
                if (waits) decision.Move = false;
                _fallback.Apply(zombie, archetype, decision, dt);
                if (_gc.Session.World.Layout != null)
                {
                    Vec3 p = zombie.Position;
                    p.Y = _gc.Session.World.Layout.FootingAt(p);
                    zombie.Position = p;
                }
                if (decision.Attack && v != null)
                {
                    v.Rig.PlaySwing(zombie.WindUp);
                    _gc.Audio?.InfectedStrikes(zombie, decision, v.transform.position);
                }
                return;
            }

            NavMeshAgent a = v.Agent;
            if (decision.Move)
            {
                a.isStopped = false;
                a.speed = decision.Speed;
                Vector3 dest = decision.Destination.ToUnity();
                // Avoid flooding the pathfinder: only re-path when the goal moved meaningfully.
                if (v.MayPathTo(dest) && !v.PathTo(dest)) v.PathFailed = true;
                v.StopBeforeGoal();
                if (!a.pathPending && a.pathStatus == NavMeshPathStatus.PathInvalid) v.PathFailed = true;
                bool stuck = a.velocity.sqrMagnitude < 0.01f && a.remainingDistance > a.stoppingDistance + 0.5f && !a.pathPending;
                v.StuckTime = stuck ? v.StuckTime + dt : 0f;
                if (v.StuckTime > 3f)
                {
                    v.PathFailed = true;
                    v.StuckTime = 0f;
                    v.LastDestination = new Vector3(float.NaN, 0, 0);
                }
            }
            else
            {
                a.isStopped = true;
            }
            if (decision.FaceTarget)
            {
                Vector3 dir = decision.FacePosition.ToUnity() - v.transform.position;
                dir.y = 0;
                if (dir.sqrMagnitude > 0.01f) zombie.Yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            }
            if (decision.Attack)
            {
                v.Rig.PlaySwing(zombie.WindUp);
                _gc.Audio?.InfectedStrikes(zombie, decision, v.transform.position);
            }
        }
    }
}
