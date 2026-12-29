using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The last picture of a run that ended well: the bus out of the region pulls away from the kerb of a street near the post and
    /// drives off, seen by somebody who stays behind (<see cref="DepartureRun"/>). The infected are not in it. Where no street is
    /// free or none can be seen, the screen stays black and the bus is only heard.
    /// </summary>
    internal sealed class DepartureScene
    {
        /// <summary>How far ahead of the bus the camera looks for a place, how far from the kerb, and how high (m).</summary>
        private static readonly float[] Ahead = { 9f, 11.5f, 7f, 14f, 17f }, Back = { 1.4f, 2.5f, .8f, 3.8f }, High = { 1.65f, 2.3f, 3.3f };

        /// <summary>Nobody stands closer than this to a bus that comes past (m).</summary>
        private const float Clear = 3.4f;

        private const float FieldOfView = 48f;

        /// <summary>The share of the ride that has to be seen from a place, and what is good enough to stop looking.</summary>
        private const float Watchable = .6f, Good = .93f;

        private readonly GameController _gc;
        private readonly EvacuationPost _post;
        private readonly Camera _camera;
        private readonly StreetThings _moving = new StreetThings();
        private readonly VehicleState _guest = new VehicleState { DefId = "service_bus", Locked = true };
        private readonly Collider[] _hits = new Collider[24];
        private readonly int _mask;
        private readonly float _fieldOfView;
        private readonly bool _rig, _brain;
        private DepartureWay _way;
        private EvacuationBus _bus;
        private Vec3 _stand;
        private Vector3 _look;
        private bool _shut, _restored;

        internal DepartureRun Run { get; } = new DepartureRun();

        /// <summary>What became of the search, for the log and the tour.</summary>
        internal string Chosen { get; private set; } = "not looked for";

        /// <summary>How many ways had something on them that only its collider told of.</summary>
        internal int Blocked { get; private set; }

        /// <summary>Whether the survivor has got on: nothing of theirs is at the table any more.</summary>
        internal bool Aboard => Run.Now != DepartureRun.Part.Dip;

        /// <summary>The bus in the street, or null.</summary>
        internal Transform Bus => _bus?.Root;

        /// <summary>The way it takes, or null.</summary>
        internal DepartureWay Way => _way;

        internal DepartureScene(GameController gc, EvacuationPost post)
        {
            _gc = gc;
            _post = post;
            _camera = gc.CameraRig.Camera;
            _mask = _camera.cullingMask;
            _fieldOfView = _camera.fieldOfView;
            _rig = gc.CameraRig.enabled;
            _brain = Brain.enabled;
        }

        private Unity.Cinemachine.CinemachineBrain Brain => _camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();

        private GameSession Session => _gc.Session;

        /// <summary>One frame. False when the last picture is over.</summary>
        internal bool Step(float dt)
        {
            DepartureRun.Part before = Run.Now;
            float gap = 100f;
            if (_way != null && Run.Now == DepartureRun.Part.Street)
            {
                _moving.Watch(Session.World, Session.Traffic, Services, _way.At(Run.Metres, out _, out _), 45f);
                gap = _way.Gap(Run.Metres, _moving);
            }
            Run.Step(dt, gap);
            if (Run.Now == DepartureRun.Part.Aboard && before == DepartureRun.Part.Dip) Board();
            if (_way != null)
            {
                Drive(dt);
                Watch(dt);
            }
            return Run.Now != DepartureRun.Part.Over;
        }

        private IReadOnlyList<VehicleState> Services => _gc.Fleet != null ? _gc.Fleet.Vehicles : null;

        // ------------------------------------------------------------------ in the dark

        private void Board()
        {
            _gc.Evacuation.Board(_post);
            if (_gc.Player.Rig != null) _gc.Player.Rig.SetVisible(false);
            Choose();
            if (_way == null)
            {
                Run.Unseen();
                Vector3 there = _post.At.ToUnity() + Vector3.up;
                _gc.Audio.PlayAt("door_metal_close", there, .8f, 0f);
                // Heard from where the survivor stood, on the way out behind the tents.
                var heard = new GameObject("Evacuation bus").transform;
                heard.SetParent(_gc.WorldRoot, false);
                heard.position = there;
                _bus = EvacuationBus.Heard(heard);
                return;
            }
            Brain.enabled = false;
            _gc.CameraRig.enabled = false;
            _camera.fieldOfView = FieldOfView;
            _camera.cullingMask = _mask & ~(1 << Layers.Zombie);
            _bus = EvacuationBus.Leaving(_gc.WorldRoot);
            Drive(0f);
            Session.Traffic.Guest = _guest;
            _look = LookAt();
            Watch(0f);
            Run.Ready(_way.Length);
        }

        private void Choose()
        {
            List<DepartureWay> ways = DepartureWay.Find(Session.World, Session.Streets, Session.Traffic, _post.At);
            _moving.Watch(Session.World, Session.Traffic, Services, _post.At, DepartureWay.Reach + DepartureWay.Longest);
            var buses = new StreetThings();
            buses.Clear(_post.At, DepartureWay.Reach + DepartureWay.Longest);
            buses.Timetable(Session.World, Session.Outbreak, DepartureRun.LongestSeconds);
            _moving.Walkers(Session.Traffic);
            var approaching = new StreetThings();
            approaching.Clear(_post.At, DepartureWay.Reach + DepartureWay.Longest);
            approaching.Approaches(Session.Traffic, DepartureRun.LongestSeconds);
            List<DepartureWay> open = DepartureWay.Open(ways, _moving, buses, out int quiet, approaching);
            float best = Watchable;
            int solid = 0, unseen = 0;
            for (int i = 0; i < open.Count; i++)
            {
                // Any that can be watched and has nothing on it is better than one on which the bus would have to wait.
                if (i == quiet && _way != null) break;
                DepartureWay way = open[i];
                if (!Free(way))
                {
                    solid++;
                    continue;
                }
                float seen = Stand(way, out Vec3 stand);
                if (seen < Watchable) unseen++;
                if (seen <= best) continue;
                best = seen;
                _way = way;
                _stand = stand;
                if (seen >= Good) break;
            }
            Chosen = $"{ways.Count} ways, {ways.Count - open.Count} with somebody at their beginning or a bus of the city to come, {open.Count - quiet} with traffic on the way, {solid} blocked, {unseen} out of sight: " +
                (_way == null ? "none" : $"{_way.Length:0} m along a street {_way.StreetWidth:0.0} m wide, {Vec3.DistanceXZ(_way.At(0f, out _, out _), _post.At):0} m from the post, {best * 100f:0}% in sight");
        }

        /// <summary>Whether a way is free of everything that can be touched, which the plan of the city does not know; it is cut short before it.</summary>
        private bool Free(DepartureWay way)
        {
            int solid = (Layers.SolidMask | Layers.Mask(Layers.Vehicle)) & ~(1 << Layers.Terrain);
            for (float m = 0f; m <= way.Length; m += 1.6f)
            {
                Vector3 at = way.At(m, out float yaw, out float slope).ToUnity();
                Quaternion turn = Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, yaw, 0f);
                float half = m <= 0f ? DepartureWay.HalfLength : .9f, middle = m <= 0f ? 0f : DepartureWay.HalfLength - .5f;
                int n = Physics.OverlapBoxNonAlloc(at + turn * new Vector3(0f, 1.75f, middle), new Vector3(DepartureWay.HalfWidth + .1f, 1.15f, half), _hits, turn, solid, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    // The traffic drives on, and gives way to it. (Everything in the world hangs below the object the fleet is on.)
                    TrafficDriver driver = _hits[i].GetComponentInParent<TrafficDriver>();
                    if (driver != null && driver.Car.OnDuty) continue;
                    Blocked++;
                    way.Shorten(m - 1.5f);
                    return way.Length >= DepartureWay.Shortest;
                }
            }
            return true;
        }

        /// <summary>The place beside a way from which most of the ride is seen, and how much of it (0 to 1).</summary>
        private float Stand(DepartureWay way, out Vec3 stand)
        {
            stand = default;
            float best = float.MinValue, share = 0f, half = way.StreetWidth * .5f;
            int solid = Layers.SolidMask | Layers.Mask(Layers.Vehicle);
            // From the far pavement first: nothing stands between it and the kerb where the bus waits.
            for (int side = -1; side <= 1; side += 2)
                foreach (float along in Ahead)
                    foreach (float back in Back)
                    {
                        Vec3 ground = way.Beside(along, side * (half + back));
                        if (Session.Streets.Inside(ground, .7f) || TooClose(way, ground)) continue;
                        foreach (float high in High)
                        {
                            Vector3 eye = ground.ToUnity() + Vector3.up * high;
                            if (Physics.CheckSphere(eye, .5f, solid | Layers.Mask(Layers.Character), QueryTriggerInteraction.Ignore)) continue;
                            float seen = Seen(way, ground, eye);
                            float worth = seen * 10f - Mathf.Abs(along - 9f) * .1f - (high - 1.65f) * .5f - Mathf.Abs(back - 1.6f) * .15f - (side > 0 ? 1f : 0f);
                            if (worth <= best) continue;
                            best = worth;
                            share = seen;
                            stand = new Vec3(ground.X, ground.Y + high, ground.Z);
                        }
                    }
            return share;
        }

        private static bool TooClose(DepartureWay way, Vec3 at)
        {
            for (float m = -2f; m <= way.Length; m += 2f)
                if (Vec3.DistanceXZ(way.At(m, out _, out _), at) < Clear) return true;
            return false;
        }

        // Where the bus is looked for: at the kerb, on its way past, and on its way out.
        private static readonly (float Metres, float Weight)[] Looks = { (0f, 2.5f), (4f, 1.5f), (9f, 1.5f), (15f, 1.5f), (22f, 1f), (30f, .7f) };

        private float Seen(DepartureWay way, Vec3 ground, Vector3 eye)
        {
            int solid = Layers.SolidMask | Layers.Mask(Layers.Vehicle);
            float seen = 0f, all = 0f;
            foreach ((float metres, float weight) in Looks)
            {
                if (metres > way.Length) break;
                Vec3 at = way.At(metres, out float yaw, out _);
                Vector3 middle = at.ToUnity(), along = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                all += weight * 2f;
                for (int end = -1; end <= 1; end += 2)
                    if (!Physics.Linecast(eye, middle + along * (end * 2.6f) + Vector3.up * 1.9f, solid, QueryTriggerInteraction.Ignore)) seen += weight;
                // A trunk or a post right in the middle of the picture.
                Vec3 to = at - ground;
                to.Y = 0f;
                float far = to.Magnitude;
                if (metres <= 9f && far > 2f && Session.Streets.PostIn(ground, to.Normalized, -.3f, far - 1.3f, .3f)) seen -= weight * .5f;
            }
            return all > 0f ? Mathf.Max(0f, seen) / all : 0f;
        }

        // ------------------------------------------------------------------ in the street

        private void Drive(float dt)
        {
            Vec3 at = _way.At(Run.Metres, out float yaw, out float slope);
            _guest.Position = at;
            _guest.Yaw = yaw;
            _bus.Pose(at.ToUnity(), yaw, slope, Run.Speed, Run.Metres, Run.Pulls, _camera.transform.position, dt);
        }

        private Vector3 LookAt() => _bus.Root.TransformPoint(new Vector3(0f, 1.45f, .7f)).ToWorld();

        private void Watch(float dt)
        {
            // The eye follows a moment late, so the bus slowly leaves the middle of the picture.
            _look = Vector3.Lerp(_look, LookAt(), 1f - Mathf.Exp(-5.5f * dt));
            Vector3 eye = _stand.ToUnity(), at = _look - Conversions.Origin;
            _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
        }

        internal void Sound()
        {
            if (_bus == null) return;
            if (!_shut && _way != null)
            {
                _shut = true;
                _gc.Audio.PlayAt("door_metal_close", _bus.Root.TransformPoint(new Vector3(1.2f, 1.4f, 1.6f)), .8f, 0f);
            }
            if (_way != null) _bus.Sound(_gc.Audio, Run.Speed, Run.Pulls);
            else
            {
                float speed = Mathf.Max(0f, Run.Elapsed - DepartureRun.DipSeconds - .7f) * DepartureRun.Gathers;
                _bus.Root.position += Vector3.right * (speed * Time.unscaledDeltaTime);
                _bus.Sound(_gc.Audio, speed, speed > 0f);
            }
        }

        /// <summary>Everything as it was: the page of the run lies over it now.</summary>
        internal void Restore()
        {
            if (_restored) return;
            _restored = true;
            if (Session.Traffic.Guest == _guest) Session.Traffic.Guest = null;
            if (_bus != null)
            {
                _bus.Silence(_gc.Audio);
                if (_bus.Root != null) Object.Destroy(_bus.Root.gameObject);
            }
            if (_gc.Player != null && _gc.Player.Rig != null) _gc.Player.Rig.SetVisible(true);
            if (_camera == null) return;
            _camera.cullingMask = _mask;
            _camera.fieldOfView = _fieldOfView;
            Brain.enabled = _brain;
            _gc.CameraRig.enabled = _rig;
        }
    }
}
