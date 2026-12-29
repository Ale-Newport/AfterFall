using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using UnityEngine;
using UnityEngine.AI;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Routes over the NavMesh walked in simulated time. While the survivor sleeps the clock runs far faster than any
    /// NavMeshAgent could follow, so bodies are put away and everyone walks the same paths by arithmetic instead: walls,
    /// closed doors and stairs count as ever. Positions are kept in world coordinates, clear of the floating origin.
    /// </summary>
    internal sealed class SleepRoutes
    {
        public enum Walk
        {
            /// <summary>No NavMesh there: the caller moves in a straight line, as bodiless ones always do.</summary>
            NoMesh,
            Underway,
            Arrived,

            /// <summary>At the end of a route that stops short of the goal: a wall or a closed door is in the way.</summary>
            Blocked
        }

        private sealed class Route
        {
            public readonly List<Vec3> Corners = new List<Vec3>();
            public Vec3 Goal;
            public int Next;
            public bool OnMesh, Partial;
            public double PlanAgainAt;
            public float Stood;
        }

        /// <summary>Goals that moved less than this keep their route (m).</summary>
        private const float SameGoal = 0.8f;

        private readonly Dictionary<EntityId, Route> _routes = new Dictionary<EntityId, Route>();
        private readonly NavMeshPath _path = new NavMeshPath();
        private readonly Vector3[] _corners = new Vector3[96];

        private static NavMeshPath _probe;

        /// <summary>Whether a way over the NavMesh leads from one place all the way to another.</summary>
        public static WayToGoal Way(Vector3 from, Vector3 to, int areas)
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 1.5f, areas)) return WayToGoal.Unknown;
            // A machine or a car stands in a hole of the NavMesh: the ground beside it does, as long as no wall is between.
            if (!NavMesh.SamplePosition(to, out NavMeshHit b, 0.7f, areas) &&
                !(NavMesh.SamplePosition(to, out b, 2.5f, areas) && Beside(to, b.position))) return WayToGoal.Short;
            if (_probe == null) _probe = new NavMeshPath();
            return NavMesh.CalculatePath(a.position, b.position, areas, _probe) && _probe.status == NavMeshPathStatus.PathComplete ? WayToGoal.Whole : WayToGoal.Short;
        }

        public void Clear() => _routes.Clear();

        public void Forget(EntityId id) => _routes.Remove(id);

        /// <summary>Simulated seconds someone has stood at the end of a route that does not reach this goal; 0 for one not tried yet.</summary>
        public float Stood(EntityId id, Vec3 goal) => _routes.TryGetValue(id, out Route r) && r.Partial && Vec3.Distance(goal, r.Goal) <= SameGoal ? r.Stood : 0f;

        /// <summary>Whether nothing solid is between a place and the ground near it; what stands on the place itself does not count.</summary>
        public static bool Beside(Vector3 place, Vector3 ground) => Mathf.Abs(place.y - ground.y) < DoorRules.FloorReach &&
            !Physics.Linecast(place + Vector3.up, ground + Vector3.up, Layers.SolidMask, QueryTriggerInteraction.Ignore);

        /// <summary>Whether the route someone is on ends before its goal, however near that is: just behind a door, for one.</summary>
        public bool StopsShort(EntityId id) => _routes.TryGetValue(id, out Route r) && r.OnMesh && r.Partial;

        public Walk Last(EntityId id, Vec3 at, float arrive)
        {
            if (!_routes.TryGetValue(id, out Route r)) return Walk.Arrived;
            if (!r.OnMesh) return Walk.NoMesh;
            if (r.Next < r.Corners.Count) return Walk.Underway;
            return r.Partial && (Vec3.DistanceXZ(at, r.Goal) > arrive || Mathf.Abs(at.Y - r.Goal.Y) > DoorRules.FloorReach) ? Walk.Blocked : Walk.Arrived;
        }

        /// <summary>One step of <paramref name="speed"/> × <paramref name="dt"/> along the way to the goal.</summary>
        public Walk Step(EntityId id, ref Vec3 at, ref float yaw, Vec3 goal, float speed, float arrive, float dt, double now, int areas = NavMesh.AllAreas)
        {
            if (!_routes.TryGetValue(id, out Route r)) _routes[id] = r = new Route { PlanAgainAt = -1 };
            bool moved = Vec3.Distance(goal, r.Goal) > SameGoal;
            if (r.PlanAgainAt < 0 || moved || ((r.Partial || !r.OnMesh) && now >= r.PlanAgainAt)) Plan(r, at, goal, now, moved, areas);
            if (!r.OnMesh) return Walk.NoMesh;
            float left = speed * dt;
            while (left > 0f && r.Next < r.Corners.Count)
            {
                Vec3 to = r.Corners[r.Next] - at;
                float d = to.Magnitude;
                if (d > 0.01f) yaw = (float)(System.Math.Atan2(to.X, to.Z) * 180.0 / System.Math.PI);
                if (d > left)
                {
                    at = at + to * (left / d);
                    left = 0f;
                }
                else
                {
                    at = r.Corners[r.Next++];
                    left -= d;
                }
                if (!r.Partial && Vec3.Distance(at, r.Goal) <= arrive) return Walk.Arrived;
            }
            if (r.Next < r.Corners.Count) return Walk.Underway;
            if (!r.Partial || Vec3.DistanceXZ(at, goal) <= arrive) return Walk.Arrived;
            r.Stood += dt;
            return Walk.Blocked;
        }

        private void Plan(Route r, Vec3 at, Vec3 goal, double now, bool newGoal, int areas)
        {
            r.Goal = goal;
            r.Corners.Clear();
            r.Next = 0;
            r.OnMesh = false;
            r.Partial = false;
            if (newGoal) r.Stood = 0f;
            r.PlanAgainAt = now + 3.0;
            if (!NavMesh.SamplePosition(at.ToUnity(), out NavMeshHit from, 2.5f, areas)) return;
            Vector3 end = goal.ToUnity();
            if (NavMesh.SamplePosition(end, out NavMeshHit to, 2.5f, areas)) end = to.position;
            if (!NavMesh.CalculatePath(from.position, end, areas, _path) || _path.status == NavMeshPathStatus.PathInvalid) return;
            int n = _path.GetCornersNonAlloc(_corners);
            for (int i = 0; i < n; i++) r.Corners.Add(_corners[i].ToSim());
            r.OnMesh = n > 0;
            r.Partial = _path.status == NavMeshPathStatus.PathPartial || n == _corners.Length;
        }
    }

    /// <summary>The infected while the survivor sleeps: sight is the same linecast, movement follows <see cref="SleepRoutes"/>.</summary>
    internal sealed class SleepZombieAdapter : IZombieWorldAdapter, IReachAdapter, IWayAdapter
    {
        private const float Arrive = 1.5f;

        private readonly GameController _gc;
        private readonly SleepRoutes _routes;
        private readonly DirectZombieAdapter _straight = new DirectZombieAdapter();

        public SleepZombieAdapter(GameController gc, SleepRoutes routes)
        {
            _gc = gc;
            _routes = routes;
            _straight.IsBlocked = p => gc.Session.Zombies.IsInsideBlocker(p, 0.35f);
        }

        public bool HasLineOfSight(ZombieState zombie, Vec3 target)
        {
            if (Vec3.DistanceXZ(zombie.Position, target) > WorldSync.ZombieViewRadius) return false;
            // The sleeper lies low; everyone else is on their feet.
            float height = Vec3.Distance(target, _gc.Session.Player.Position) < 0.5f && !_gc.Session.Player.InVehicle ? 0.6f : 1.3f;
            return GlassSight.Clear(zombie.Position.ToUnity() + Vector3.up * 1.6f, target.ToUnity() + Vector3.up * height);
        }

        public bool CanReach(ZombieState zombie, Vec3 target) =>
            !Physics.Linecast(zombie.Position.ToUnity() + Vector3.up * 1.5f, target.ToUnity() + Vector3.up * 0.9f, Layers.SolidMask, QueryTriggerInteraction.Ignore);

        public ZombieNavStatus GetNavStatus(ZombieState zombie)
        {
            SleepRoutes.Walk w = _routes.Last(zombie.Id, zombie.Position, Arrive);
            // A route that stops short is not the goal: the stall turns into a breach, as with a body.
            return w == SleepRoutes.Walk.NoMesh ? _straight.GetNavStatus(zombie) : new ZombieNavStatus
            {
                ReachedDestination = w == SleepRoutes.Walk.Arrived && !_routes.StopsShort(zombie.Id),
                Way = _routes.StopsShort(zombie.Id) ? WayToGoal.Short : WayToGoal.Whole
            };
        }

        public WayToGoal WayTo(ZombieState zombie, Vec3 place) => SleepRoutes.Way(zombie.Position.ToUnity(), place.ToUnity(), AreasOf(_gc.Session.Content.Archetype(zombie.Archetype)));

        /// <summary>One that crawls gets over no sill, asleep or awake.</summary>
        private static int AreasOf(ZombieArchetype archetype) => archetype != null && archetype.Crawls ? GameController.OnFoot : NavMesh.AllAreas;

        public void Apply(ZombieState zombie, ZombieArchetype archetype, ZombieDecision decision, float dt)
        {
            if (decision.Move)
            {
                Vec3 at = zombie.Position;
                float yaw = zombie.Yaw;
                if (_routes.Step(zombie.Id, ref at, ref yaw, decision.Destination, decision.Speed, Arrive, dt, _gc.Session.Now, AreasOf(archetype)) == SleepRoutes.Walk.NoMesh)
                {
                    _straight.Apply(zombie, archetype, decision, dt);
                    Vec3 p = zombie.Position;
                    p.Y = _gc.Session.World.Layout.FootingAt(p);
                    zombie.Position = p;
                    return;
                }
                zombie.Position = at;
                zombie.Yaw = yaw;
            }
            if (!decision.FaceTarget) return;
            Vec3 to = decision.FacePosition - zombie.Position;
            zombie.Yaw = (float)(System.Math.Atan2(to.X, to.Z) * 180.0 / System.Math.PI);
        }
    }

    /// <summary>Colonists while the survivor sleeps: they work through the night, open doors on their way, and report what they cannot reach.</summary>
    internal sealed class SleepColonistMovement : IColonistMovement
    {
        /// <summary>Doors take a few frames to open the way, and a frame is seconds here: patience in simulated seconds.</summary>
        private const float Patience = 25f;

        private readonly GameController _gc;
        private readonly SleepRoutes _routes;
        private readonly DirectColonistMovement _straight = new DirectColonistMovement();

        public SleepColonistMovement(GameController gc, SleepRoutes routes)
        {
            _gc = gc;
            _routes = routes;
            _straight.GroundHeight = p => gc.Session.World.Layout.FootingAt(p);
        }

        public bool Step(ColonistState c, float speed, float arriveDistance, float dt)
        {
            if (Vec3.DistanceXZ(c.Position, c.MoveTarget) <= arriveDistance) return true;
            Vec3 at = c.Position;
            float yaw = c.Yaw;
            SleepRoutes.Walk w = _routes.Step(c.Id, ref at, ref yaw, c.MoveTarget, speed, arriveDistance, dt, _gc.Session.Now, GameController.OnFoot);
            if (w == SleepRoutes.Walk.NoMesh) return _straight.Step(c, speed, arriveDistance, dt);
            c.Position = at;
            c.Yaw = yaw;
            if (w == SleepRoutes.Walk.Blocked) _gc.Doors?.TryOpenNear(c);
            // A target inside a crate or machine can only be approached to its edge.
            return w != SleepRoutes.Walk.Underway && Vec3.DistanceXZ(at, c.MoveTarget) <= arriveDistance + 1.5f;
        }

        public bool CannotReach(ColonistState c) => _routes.Stood(c.Id, c.MoveTarget) > Patience;

        public bool CanWalk(ColonistState c) => NavMesh.SamplePosition(c.Position.ToUnity(), out _, 1f, NavMesh.AllAreas);
    }

    /// <summary>Livestock while the survivor sleeps.</summary>
    internal sealed class SleepAnimalMovement : IAnimalMovement
    {
        private readonly GameController _gc;
        private readonly SleepRoutes _routes;
        private readonly DirectAnimalMovement _straight = new DirectAnimalMovement();

        public SleepAnimalMovement(GameController gc, SleepRoutes routes)
        {
            _gc = gc;
            _routes = routes;
            _straight.GroundHeight = p => gc.Session.World.Layout.HeightAt(p.X, p.Z);
        }

        public bool Step(AnimalState a, float speed, float arriveDistance, float dt)
        {
            if (Vec3.DistanceXZ(a.Position, a.MoveTarget) <= arriveDistance) return true;
            Vec3 at = a.Position;
            float yaw = a.Yaw;
            SleepRoutes.Walk w = _routes.Step(a.Id, ref at, ref yaw, a.MoveTarget, speed, arriveDistance, dt, _gc.Session.Now, GameController.OnFoot);
            if (w == SleepRoutes.Walk.NoMesh) return _straight.Step(a, speed, arriveDistance, dt);
            a.Position = at;
            a.Yaw = yaw;
            // A spot it cannot reach counts as reached at the end of its way.
            return w != SleepRoutes.Walk.Underway;
        }
    }

    public sealed partial class ZombieView
    {
        /// <summary>Puts the body where the simulation has it, after a sleep or a move; the agent finds the NavMesh again by itself.</summary>
        internal void PlaceAt(ZombieState s)
        {
            if (Agent != null) Agent.enabled = false;
            LastDestination = new Vector3(float.NaN, 0f, 0f);
            transform.SetPositionAndRotation(s.Position.ToUnity(), Quaternion.Euler(0f, s.Yaw, 0f));
            _lastPos = transform.position;
            _speed = 0f;
        }
    }

    public sealed partial class ColonistView
    {
        /// <summary>Puts the body where the simulation has it, after a sleep; the agent finds the NavMesh again by itself.</summary>
        internal void PlaceAt(ColonistState s)
        {
            OutOfBed();
            if (Agent != null) Agent.enabled = false;
            LastDestination = new Vector3(float.NaN, 0f, 0f);
            transform.SetPositionAndRotation(s.Position.ToUnity(), Quaternion.Euler(0f, s.Yaw, 0f));
            _lastPos = transform.position;
            _speed = 0f;
        }
    }

    public sealed partial class AnimalView
    {
        /// <summary>Puts the body where the simulation has it, after a sleep; the agent finds the NavMesh again by itself.</summary>
        internal void PlaceAt(AnimalState s)
        {
            if (Agent != null) Agent.enabled = false;
            LastDestination = new Vector3(float.NaN, 0f, 0f);
            transform.SetPositionAndRotation(s.Position.ToUnity(), Quaternion.Euler(0f, s.Yaw, 0f));
            _lastPos = transform.position;
            _speed = 0f;
        }
    }
}
