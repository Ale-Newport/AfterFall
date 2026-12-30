using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Taking things out of furniture that is taller than the arms reach over: from before its open front, never through a side.
    public sealed partial class PlayerCharacter
    {
        private readonly FurnitureReach.Way[] _ways = new FurnitureReach.Way[5];

        // The second corner on the way round a piece of furniture, and whether the face is ahead until the last one is behind.
        private Vector3? _approachThen;
        private bool _facesWay;

        /// <summary>On the way round something the survivor looks where they go, and at the thing itself only when it is before them.</summary>
        private bool FacesWay => _facesWay && _approachBy.HasValue && Time.time < _approachUntil;

        private StructureView _searchIn;

        private bool OnWayToTake => _searchIn != null && _pendingAct == BodyAction.Reach;

        /// <summary>
        /// As <see cref="TakeFrom(Vector3, bool)"/>, out of a piece of furniture. To a tall one the survivor steps before the front
        /// first, round its corners from beside or behind it. Where no way leads there the hand stays on the outside of the piece.
        /// </summary>
        public float TakeFrom(StructureView piece, bool thenSearch)
        {
            if (Rig == null || piece == null) return 0f;
            Vector3 here = transform.position, point = piece.TakePoint(here);
            if (Vehicle == null && piece.CanPull(here))
            {
                float side = piece.transform.InverseTransformPoint(here).x > 0f ? 1f : -1f;
                Vector3 knob = piece.DrawerKnob(side).Point;
                float delay = TakeFrom(knob, thenSearch, () => piece != null ? piece.DrawerKnob(side) :
                    new HandHold(knob, Vector3.zero, Vector3.zero));
                piece.PullDrawer(delay);
                return delay;
            }
            if (!piece.FromFront || Vehicle != null || piece.Gets(here, point) && Off(here, point) < FurnitureReach.Arm) return TakeFrom(point, thenSearch);
            if (!FindWay(piece, here, out point, out Vector3 spot, out FurnitureReach.Way way)) return TakeFrom(Along(here, piece.Outside(here)), thenSearch);
            float walk = Mathf.Min(way.Length / ApproachSpeed, 2.5f);
            _approachTo = spot;
            _approachBy = way.Corners > 0 ? OnFloor(piece.Out(way.First)) : (Vector3?)null;
            _approachThen = way.Corners > 1 ? OnFloor(piece.Out(way.Second)) : (Vector3?)null;
            _facesWay = true;
            _approachSpeed = way.Length / Mathf.Max(0.05f, walk);
            _approachUntil = Time.time + walk + 0.4f;
            Vector3 reach = point;
            // Something may have held them up on the way: the hand goes to what it gets to from where they stand then.
            System.Func<HandHold> hold = () =>
            {
                Vector3 at = InReachOf(piece, reach), away = at - transform.position;
                away.y = 0f;
                return new HandHold(at, Vector3.down, away.sqrMagnitude > 1e-4f ? away.normalized : transform.forward);
            };
            _pendingAct = BodyAction.Reach;
            _pendingTarget = point;
            _pendingTrack = hold;
            _pendingAt = Time.time + walk;
            _actFace = _searchPoint = point;
            float reaching = BodyActions.Duration(BodyAction.Reach);
            _actFaceUntil = Time.time + walk + reaching * 0.8f;
            _searchAt = thenSearch ? Time.time + walk + reaching * 0.9f : 0f;
            _searchIn = piece;
            return walk + reaching * BodyActions.Contact(BodyAction.Reach);
        }

        /// <summary>Where the hand takes something now, or felt about for it last.</summary>
        internal Vector3 TakesFrom => _searchIn != null ? InReachOf(_searchIn, _searchPoint) : _searchPoint;

        private Vector3 InReachOf(StructureView piece, Vector3 point) => piece == null || piece.Gets(transform.position, point) ? point : piece.Outside(transform.position);

        private bool FindWay(StructureView piece, Vector3 here, out Vector3 hand, out Vector3 spot, out FurnitureReach.Way way)
        {
            for (int choice = 0; choice < 3; choice++)
            {
                int n = piece.WaysBefore(here, choice, _ways, out hand, out spot);
                spot = OnFloor(spot);
                for (int i = 0; i < n; i++)
                {
                    way = _ways[i];
                    // Farther than this one walks oneself.
                    if (way.Length > MostRound) break;
                    Vector3 a = way.Corners > 0 ? OnFloor(piece.Out(way.First)) : spot, b = way.Corners > 1 ? OnFloor(piece.Out(way.Second)) : spot;
                    if (CanWalk(here, a) && (way.Corners == 0 || CanWalk(a, b)) && (way.Corners < 2 || CanWalk(b, spot))) return true;
                }
            }
            hand = spot = here;
            way = default;
            return false;
        }

        private const float MostRound = 5.5f;

        /// <summary>A point that nobody can walk up to: only as far toward it as the arm goes.</summary>
        private Vector3 Along(Vector3 here, Vector3 point)
        {
            Vector3 way = point - here;
            way.y = 0f;
            float far = way.magnitude;
            if (far <= FurnitureReach.Arm || CanWalk(here, here + way * ((far - TakeStandOff) / far))) return point;
            way *= FurnitureReach.Arm / far;
            return new Vector3(here.x + way.x, point.y, here.z + way.z);
        }

        // A little thinner than the survivor, who slides along what they brush against; and lower things they step on.
        private const float WalkWide = 0.27f, WalkOver = 0.3f;

        /// <summary>Whether the survivor gets from one spot to another in a straight line: past walls, furniture and vehicles, and with a floor at the end as high as here.</summary>
        private static bool CanWalk(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            way.y = 0f;
            float far = way.magnitude;
            if (far > 0.03f && Physics.CapsuleCast(from + Vector3.up * (WalkOver + WalkWide), from + Vector3.up * (StandHeight - WalkWide), WalkWide, way / far, far,
                    Layers.SolidMask | Layers.Mask(Layers.Vehicle), QueryTriggerInteraction.Ignore)) return false;
            return Physics.Raycast(to + Vector3.up, Vector3.down, out RaycastHit floor, 1.4f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(floor.point.y - from.y) < 0.35f;
        }

        private Vector3 OnFloor(Vector3 spot) => new Vector3(spot.x, transform.position.y, spot.z);

        private static float Off(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
