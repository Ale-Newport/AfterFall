using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// The way by road to the player's waypoint, for the map, the minimap and the HUD. The road
    /// network is built in the background from the roads known (the world's roads and the streets
    /// of the chunks made so far) and rebuilt now and then as more streets are generated; a route is
    /// planned when the waypoint changes and again when the survivor strays from it. Nothing here
    /// is saved: it follows from the waypoint and the survivor's position.
    /// </summary>
    public sealed class RoutePlanner
    {
        /// <summary>Further than this from the route for <see cref="StraySeconds"/>, it is planned again.</summary>
        public const float StrayDistance = 35f;

        public const float StraySeconds = 2f;

        /// <summary>Within this distance of the destination the route is done (at the survivor's own house, see <see cref="Reach"/>).</summary>
        public const float ArriveDistance = 25f;

        /// <summary>Further than this from one frame to the next nobody walks or drives: they woke at a bed, took a ferry or were set down elsewhere.</summary>
        public const float LeapDistance = 30f;

        private const float LeapSpeed = 90f;

        /// <summary>Who goes against a route planned further away than this is given a new one first: there may be a way on by now.</summary>
        private const float PlannedNear = 150f;

        /// <summary>So near the destination people walk round looking for the door, and are not told that they go the wrong way.</summary>
        private const float InSight = 40f;

        private const float RebuildSeconds = 20f;

        private readonly GameSession _session;
        private readonly RouteDirection _direction = new RouteDirection();
        private Task<RoadNetwork> _building;
        private int _buildingVersion = -1, _networkVersion = -1;
        private Task<RoadRoute> _routing;
        private bool _shutdown;

        /// <summary>Finish both independent CPU jobs before the session or its assembly goes away.</summary>
        public void Shutdown()
        {
            if (_shutdown) return;
            _shutdown = true;
            Task build = _building, route = _routing;
            _building = null;
            _routing = null;
            Task.WhenAll(build ?? Task.CompletedTask, route ?? Task.CompletedTask).GetAwaiter().GetResult();
        }
        private int _waypointVersion = -1, _hint;
        private float _sinceBuild, _strayFor, _away;
        private bool _replan;
        private Vec3? _last;

        public RoutePlanner(GameSession session)
        {
            _session = session;
        }

        /// <summary>The network routes are planned on, once built.</summary>
        public RoadNetwork Network { get; private set; }

        /// <summary>The current way to the waypoint, or null (no waypoint, or still planning).</summary>
        public RoadRoute Route { get; private set; }

        /// <summary>How far along <see cref="Route"/> the survivor is, and how far off it.</summary>
        public float Along { get; private set; }

        public float OffRoute { get; private set; }

        /// <summary>Metres still to go: along the route, and never less than the straight line (somebody carried off is not there).</summary>
        public float Remaining => Route == null ? 0f : Math.Max(Route.Length - Along, _away);

        /// <summary>Whether the survivor is at the waypoint, wherever the route says they are.</summary>
        public bool Arrived => Route != null && _away <= Reach;

        /// <summary>How near is near enough. The way home ends at the door, where the journal says so too.</summary>
        private float Reach
        {
            get
            {
                StartingHome home = _session.World.Home;
                return home != null && Vec3.DistanceXZ(home.Door, _session.World.Navigation.Waypoint) < 1f ? StartingHouse.HomeReach : ArriveDistance;
            }
        }

        /// <summary>
        /// Whether the survivor goes the wrong way, and the way from where they are leads back. It is said at the wheel too: the
        /// planner has looked for a way on ahead first (a road with one direction is never followed against it), so where it
        /// says so, turning round is the shortest thing to do, and often the only one.
        /// </summary>
        public bool TurnAround { get; private set; }

        /// <summary>Changes whenever a new route is adopted (the map redraws it).</summary>
        public int Version { get; private set; }

        /// <summary>Routes planned so far (tests and the tour).</summary>
        public int Planned { get; private set; }

        public bool Planning => _routing != null || (_building != null && Network == null);

        /// <summary>
        /// Called every frame with the survivor's position and the real time step; <paramref name="nose"/> is where the vehicle
        /// they drive points.
        /// </summary>
        public void Update(Vec3 survivor, float dt, Vec3? nose = null)
        {
            if (_shutdown) return;
            if (!_session.Paused) _direction.Move(survivor, dt, nose);
            MapNavigation nav = _session.World.Navigation;
            WorldLayout layout = _session.World.Layout;
            // The old way may pass close by where they are now, and would never be left behind.
            if (_last is Vec3 before && Vec3.DistanceXZ(before, survivor) > Math.Max(LeapDistance, LeapSpeed * dt)) _replan = true;
            _last = survivor;
            _sinceBuild += dt;
            // The network is built from the start (on its own thread, not queued behind chunk work), so a
            // waypoint set later is routed at once; it is rebuilt for new streets only while a waypoint is set.
            if (_building == null && (Network == null || (nav.HasWaypoint && layout.ChunkVersion != _networkVersion && _sinceBuild > RebuildSeconds)))
            {
                // The list is copied here, on the thread that adds chunk streets to it.
                var roads = new List<RoadPath>(layout.Roads);
                int major = layout.FixedRoadCount;
                _buildingVersion = layout.ChunkVersion;
                _sinceBuild = 0f;
                _building = Task.Factory.StartNew(() => RoadNetwork.Build(roads, major),
                    System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
            if (!nav.HasWaypoint)
            {
                if (Route != null)
                {
                    Route = null;
                    _direction.Take(null);
                    TurnAround = false;
                    Version++;
                }
                _waypointVersion = nav.Version;
                if (_building != null && _building.IsCompleted) TakeNetwork();
                return;
            }
            if (_building != null && _building.IsCompleted)
            {
                // A network with more streets may know a better way from here.
                TakeNetwork();
                _replan = true;
            }
            if (Network == null) return;

            if (nav.Version != _waypointVersion)
            {
                _waypointVersion = nav.Version;
                _replan = true;
            }
            if (Route != null)
            {
                Along = Route.Locate(survivor, ref _hint, out float off);
                OffRoute = off;
                _away = Vec3.DistanceXZ(survivor, nav.Waypoint);
                _strayFor = off > StrayDistance && !Arrived ? _strayFor + dt : 0f;
                if (_strayFor > StraySeconds) _replan = true;
                Direct(survivor);
            }
            if (_replan && _routing == null)
            {
                _replan = false;
                _strayFor = 0f;
                RoadNetwork network = Network;
                Vec3 to = nav.Waypoint;
                _routing = Task.Factory.StartNew(() => network.Route(survivor, to),
                    System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
            if (_routing != null && _routing.IsCompleted)
            {
                if (_routing.IsFaulted) throw _routing.Exception;
                Adopt(_routing.Result, survivor);
                _routing = null;
            }
        }

        private void TakeNetwork()
        {
            if (_building.IsFaulted) throw _building.Exception;
            Network = _building.Result;
            _networkVersion = _buildingVersion;
            _building = null;
        }

        /// <summary>Builds the network if needed and plans the route at once (tests and the tour).</summary>
        public RoadRoute PlanNow(Vec3 survivor)
        {
            MapNavigation nav = _session.World.Navigation;
            if (!nav.HasWaypoint) return null;
            if (Network == null)
            {
                Network = RoadNetwork.Build(new List<RoadPath>(_session.World.Layout.Roads), _session.World.Layout.FixedRoadCount);
                _networkVersion = _session.World.Layout.ChunkVersion;
            }
            _waypointVersion = nav.Version;
            Adopt(Network.Route(survivor, nav.Waypoint), survivor);
            return Route;
        }

        private void Adopt(RoadRoute route, Vec3 survivor)
        {
            Route = route;
            _hint = 0;
            Along = route.Locate(survivor, ref _hint, out float off);
            OffRoute = off;
            _away = Vec3.DistanceXZ(survivor, _session.World.Navigation.Waypoint);
            Planned++;
            Version++;
            _direction.Take(route);
            Direct(survivor);
        }

        private void Direct(Vec3 survivor)
        {
            bool near = Vec3.DistanceXZ(survivor, Route.Points[0]) < PlannedNear;
            if (!_direction.Against) TurnAround = false;
            else if (!near) _replan |= _routing == null;
            else if (_away > InSight) TurnAround = true;
        }

        /// <summary>A short line: the next turn and the distance left, or null with no route.</summary>
        public string Guidance()
        {
            if (Route == null) return null;
            Guide(out string turn, out string left);
            if (Arrived) return left;
            return turn == Straight ? $"{left} across country" : turn.Length > 0 ? $"{turn} · {left} to go" : $"{left} to go";
        }

        /// <summary>What the first part says where no road helps.</summary>
        public const string Straight = "Across country";

        /// <summary>What it says to who goes the wrong way: the next turn lies behind them.</summary>
        public const string Back = "Turn around";

        /// <summary>The same in its two parts, what to do next and how far it is, each empty when there is nothing to say.</summary>
        public void Guide(out string turn, out string left)
        {
            turn = left = "";
            if (Route == null) return;
            if (Arrived)
            {
                left = "Arrived";
                return;
            }
            left = MapGeometry.Distance(Remaining);
            if (TurnAround)
            {
                turn = Back;
                return;
            }
            bool turns = Route.NextTurn(Along, out RouteTurn next) && next.Kind != TurnKind.Arrive;
            if (turns) turn = $"{RouteTurn.Describe(next.Kind)} in {MapGeometry.Distance(Math.Max(0f, next.Along - Along))}";
            else if (Route.Direct && Remaining > ArriveDistance) turn = Straight;
        }
    }
}
