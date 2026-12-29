using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A bed in the world: where its foot stands (clear of the floating origin), how it is turned, and how it is lain in.</summary>
    public struct BedPlace
    {
        public Vec3 At;
        public float Yaw;
        public Berth Berth;

        /// <summary>How the ground it was put on slopes, and whether that is known: then nothing comes up through the bed.</summary>
        public GroundPose Ground;

        public bool Settled;

        /// <summary>A bed of the world.</summary>
        public static BedPlace Of(WorldState world, ContentDatabase content, Structure bed) =>
            On(world, content, bed, Berths.Of(content.Building(bed.DefId), string.IsNullOrEmpty(bed.SourceItem) ? null : content.Items.TryGet(bed.SourceItem, out ItemDefinition item) ? item : null));

        /// <summary>Something of the world that is lain on, as it stands on the ground (<see cref="GroundFit"/>).</summary>
        public static BedPlace On(WorldState world, ContentDatabase content, Structure s, Berth berth)
        {
            GroundPose pose = GroundFit.Of(world, content, s);
            return new BedPlace { At = s.Position + new Vec3(0f, pose.Lift, 0f), Yaw = s.Yaw, Berth = berth, Ground = pose, Settled = GroundFit.StandsOnGround(world, content, s) };
        }
    }

    /// <summary>
    /// Takes a body to bed and out of it again. The one it belongs to stays where it stands, beside the bed; only the figure goes: it
    /// walks to the edge, sits down, lies down, and comes back the same way. Nothing in it jumps, so it can be called back, or lose
    /// its bed, at any moment.
    /// </summary>
    public sealed class Sleeper
    {
        private enum Stage
        {
            Up,
            Walking,
            Abed
        }

        /// <summary>How fast somebody walks the last steps (m/s), sits down, lies down, sits up and stands up (a second), all of it when there is no time, and how much slower the way through the end of a tent is.</summary>
        private const float Pace = 1.25f, SitDown = 1.05f, LieDown = 0.72f, SitUp = 0.85f, StandUp = 1.15f, Hurry = 2.7f, Crawl = 0.6f;

        /// <summary>How far in from the edge somebody sits.</summary>
        private const float SeatDepth = 0.17f;

        private readonly HumanoidRig _rig;
        private readonly Transform _root;
        private readonly List<Vector3> _way = new List<Vector3>();

        /// <summary>Between the figure and the one it belongs to: at the foot of the sleeper, its back to where the head lies.</summary>
        private Transform _foot;

        private Stage _stage;
        private BedPlace _place;
        private Bedding _bed;
        private Berth _berth;
        private float _along, _walked, _speed, _facing, _across, _falling;
        private uint _seed;

        public Sleeper(HumanoidRig rig, Transform root, uint seed)
        {
            _rig = rig;
            _root = root;
            _seed = seed;
        }

        /// <summary>The figure is in the bed, or on its way there or back: whoever it belongs to stands still.</summary>
        public bool Away => _stage != Stage.Up;

        /// <summary>On their back in it.</summary>
        public bool Lies => _stage == Stage.Abed && _along >= HumanoidRig.BedLying;

        /// <summary>Off their feet, on the bed.</summary>
        public bool Sits => _stage == Stage.Abed && _along >= HumanoidRig.OnBed;

        /// <summary>Where the bed stands they were sent to last.</summary>
        public Vec3 Bed => _place.At;

        /// <summary>The foot of the sleeper, facing away from the head (for what lies there with them).</summary>
        public Transform Foot => _foot;

        /// <summary>What they lie on, above the foot.</summary>
        public float Height => _bed.Height;

        /// <summary>How that slopes, as seen from the foot.</summary>
        public Quaternion Tilt => _bed.Tilt;

        /// <summary>The middle of the body, wherever it is.</summary>
        public Vector3 Middle => Sits ? _foot.TransformPoint(new Vector3(0f, _bed.Height, 0f) + _bed.Tilt * new Vector3(0f, 0.15f, -Berth.ToHips - 0.15f)) : _foot.position + Vector3.up * 1.2f;

        /// <summary>
        /// Goes to bed: on foot, going on from the <paramref name="speed"/> they came at, or lying there <paramref name="atOnce"/>
        /// (after loading, or when nobody has seen them for a while).
        /// </summary>
        public void GoTo(BedPlace place, bool atOnce, float speed = 0f)
        {
            // Getting up from this very bed: Step turns them round.
            if (Away && !atOnce && Vec3.Distance(place.At, _place.At) < 0.05f && place.Berth.Height == _berth.Height) return;
            if (Away) Leave();
            if (_foot == null)
            {
                _foot = new GameObject("Foot").transform;
                _foot.SetParent(_root, false);
                _foot.gameObject.layer = _root.gameObject.layer;
                _rig.transform.SetParent(_foot, false);
            }
            _place = place;
            _berth = place.Berth;
            _falling = 0f;
            MakeBed();
            _stage = atOnce ? Stage.Abed : Stage.Walking;
            _along = atOnce ? HumanoidRig.BedLying : 0f;
            _walked = atOnce ? Length() : 0f;
            _speed = atOnce ? 0f : Mathf.Min(speed, Pace);
            _facing = atOnce ? _bed.Facing : FacingOfRoot();
        }

        /// <summary>The rest of the way to bed in no time.</summary>
        public void LieAtOnce()
        {
            if (!Away) return;
            _stage = Stage.Abed;
            _along = HumanoidRig.BedLying;
            _walked = Length();
        }

        /// <summary>Has the figure back where the one it belongs to stands, at once.</summary>
        public void Leave()
        {
            _rig.LeaveBed();
            Return();
        }

        /// <summary>Died there: the body falls to the floor where the one it belongs to stands, now facing <paramref name="facing"/>, from where it is.</summary>
        public void Die(Quaternion facing)
        {
            if (!Away) return;
            _rig.FallOutOfBed(() =>
            {
                _root.rotation = facing;
                Return();
            }, Sits);
        }

        private void Return()
        {
            _stage = Stage.Up;
            if (_foot != null) _foot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        /// <summary>
        /// One step to the bed or in it while they <paramref name="want"/> it, back otherwise, in place of the rig's own
        /// <see cref="HumanoidRig.Animate"/>. <paramref name="gone"/>: the bed is not there any more.
        /// </summary>
        public void Step(bool want, bool gone, bool hurry, float dt)
        {
            if (_stage == Stage.Up) return;
            want &= !gone;
            if (_stage == Stage.Walking)
            {
                if (!Walk(want, hurry, dt)) return;
                if (!want)
                {
                    Return();
                    return;
                }
                _stage = Stage.Abed;
                _along = 0f;
            }
            if (gone) Drop(dt);
            bool upper = _along > HumanoidRig.BedSitting;
            float rate = want ? (upper ? LieDown : SitDown) : hurry || gone ? Hurry : upper ? SitUp : StandUp;
            // In and out of a tent it is the length of the body on hands and seat.
            if (_berth.ByTheFoot && upper) rate *= Crawl;
            // On the ground first, if there is no bed left to sit up on.
            if (!gone || _bed.Height <= Floor + 0.02f) _along = Mathf.Clamp(_along + (want ? rate : -rate) * dt, HumanoidRig.BedStanding, HumanoidRig.BedLying);
            Place(Vector3.zero, 0f);
            _rig.AnimateBed(_bed, _along, dt);
            if (want || _along > HumanoidRig.BedStanding) return;
            _rig.LeaveBed();
            _stage = Stage.Walking;
            _walked = Length();
            _facing = _bed.Facing;
            _speed = 0f;
            Place(_bed.Stand, _facing);
            _rig.Animate(0f, false, true, 0f);
        }

        private float Floor => _bed.Stand.y;

        /// <summary>Without a bed under them they come down with it.</summary>
        private void Drop(float dt)
        {
            _falling += 9f * dt;
            _bed.Height = Mathf.Max(Floor, _bed.Height - _falling * dt);
            _bed.Recline = Mathf.MoveTowards(_bed.Recline, 0f, 140f * dt);
            _bed.Pillow = Mathf.MoveTowards(_bed.Pillow, 0f, 0.4f * dt);
            _bed.Tilt = Quaternion.RotateTowards(_bed.Tilt, Quaternion.identity, 60f * dt);
        }

        // ------------------------------------------------------------------ the way there

        /// <summary>One step along the way; true at its end, standing still and turned as they are to be there.</summary>
        private bool Walk(bool there, bool hurry, float dt)
        {
            _way[0] = RootOnFoot();
            float length = Length(), goal = there ? length : 0f, left = Mathf.Abs(goal - _walked), pace = hurry ? Hurry : Pace;
            _speed = Mathf.MoveTowards(_speed, left < 0.01f ? 0f : Mathf.Min(pace, 0.25f + left * 3.5f), dt * 6f);
            Vector3 was = On(_walked);
            _walked = Mathf.MoveTowards(_walked, goal, _speed * dt);
            Vector3 at = On(_walked), step = at - was;
            step.y = 0f;
            // A step or less is taken sideways.
            float face = left > 0.02f && length > 0.45f && step.sqrMagnitude > 1e-8f ? Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg : there ? _bed.Facing : FacingOfRoot();
            _facing = Mathf.MoveTowardsAngle(_facing, face, (hurry ? 720f : 330f) * dt);
            Place(at, _facing);
            _rig.Animate(left < 0.01f ? 0f : _speed, false, true, dt);
            return left < 0.01f && _speed < 0.12f && Mathf.Abs(Mathf.DeltaAngle(_facing, face)) < 2f;
        }

        private float Length()
        {
            float d = 0f;
            for (int i = 1; i < _way.Count; i++) d += Vector3.Distance(_way[i - 1], _way[i]);
            return d;
        }

        private Vector3 On(float walked)
        {
            for (int i = 1; i < _way.Count; i++)
            {
                float d = Vector3.Distance(_way[i - 1], _way[i]);
                if (walked <= d) return d > 1e-5f ? Vector3.Lerp(_way[i - 1], _way[i], walked / d) : _way[i];
                walked -= d;
            }
            return _way[_way.Count - 1];
        }

        // ------------------------------------------------------------------ the bed

        private Quaternion Turn => Quaternion.Euler(0f, _place.Yaw + _berth.Yaw, 0f);

        private Vector3 Origin => _place.At.ToUnity() + Turn * new Vector3(_across, 0f, _berth.Feet);

        /// <summary>Puts the foot of the figure somewhere, given in the space of the foot of the sleeper.</summary>
        private void Place(Vector3 at, float facing) => _foot.SetPositionAndRotation(Origin + Turn * at, Turn * Quaternion.Euler(0f, facing, 0f));

        private Vector3 RootOnFoot() => Quaternion.Inverse(Turn) * (_root.position - Origin);

        private float FacingOfRoot() => Mathf.DeltaAngle(_place.Yaw + _berth.Yaw, _root.eulerAngles.y);

        /// <summary>Which side they get in at, where they stand and sit there, and what they lie on.</summary>
        private void MakeBed()
        {
            _across = 0f;
            Vector3 root = RootOnFoot();
            int near = _berth.Side != 0 ? _berth.Side : root.x >= 0f ? 1 : -1;
            _bed = new Bedding { Pillow = _berth.Pillow, Recline = _berth.Recline, Drawn = _berth.Drawn, Tilt = Quaternion.identity, Way = _seed };
            if (_berth.ByTheFoot) ByTheFoot();
            else if (!BySide(near) && _berth.Side == 0 && !BySide(-near))
            {
                // Walls on both sides: over the foot end, if there is room.
                ByTheFoot();
                if (!Room(ref _bed.Stand)) BySide(near);
            }
            _bed.Height = _berth.Height;
            if (!_place.Ground.IsPlumb) Lean();
            else if (_berth.OnGround && !_place.Settled) Slope();
            _way.Clear();
            root = RootOnFoot();
            _way.Add(root);
            // Round the corner of the bed and not over it.
            float middle = -_across, end = _berth.End - _berth.Feet;
            if (_berth.ByTheFoot && _berth.Height > 0f) AroundTent(root);
            else if (!_berth.ByTheFoot && Mathf.Abs(_bed.Facing) > 1f && Mathf.Abs(root.x - middle) < Mathf.Abs(_bed.Stand.x - middle) - 0.1f && (root.z > end - 0.2f || root.z < end - 2f * _berth.End + 0.2f))
                _way.Add(new Vector3(_bed.Stand.x, Mathf.Lerp(root.y, _bed.Stand.y, 0.5f), root.z));
            _way.Add(_bed.Stand);
        }

        // The door is at the foot end. Walk around the full width of the canvas in both directions.
        private void AroundTent(Vector3 root)
        {
            var tent = new FurnitureFigures(_berth.HalfWidth * 2f, _berth.End * 2f, 0f, false, false);
            var ways = new FurnitureReach.Way[5];
            Vector3 center = Vector3.back * _berth.Feet;
            int count = FurnitureReach.Ways(tent, (root - center).ToNumerics(), (_bed.Stand - center).ToNumerics(), ways);
            for (int i = 0; i < count; i++)
            {
                FurnitureReach.Way way = ways[i];
                if (way.Corners == 0) return;
                Vector3 first = way.First.Local() + center, second = way.Second.Local() + center;
                if (!Room(ref first) || way.Corners == 2 && !Room(ref second)) continue;
                _way.Add(first);
                if (way.Corners == 2) _way.Add(second);
                return;
            }
        }

        private bool BySide(int side)
        {
            _across = _berth.Side != 0 ? _berth.Across : _berth.Across * side;
            _bed.Stand = new Vector3(side * (_berth.HalfWidth + Berth.StepOff) - _across, 0f, _berth.SeatAhead - Berth.ToHips);
            _bed.Facing = side * 90f;
            _bed.Back = Berth.StepOff + SeatDepth;
            return Room(ref _bed.Stand);
        }

        private void ByTheFoot()
        {
            _across = _berth.Side != 0 ? _berth.Across : 0f;
            _bed.Stand = new Vector3(0f, 0f, _berth.End - _berth.Feet + Berth.StepOff);
            _bed.Facing = 0f;
            _bed.Back = Berth.StepOff + SeatDepth;
            Room(ref _bed.Stand);
        }

        /// <summary>Whether somebody can stand there, and how high the floor is.</summary>
        private bool Room(ref Vector3 at)
        {
            Vector3 p = Origin + Turn * at;
            int solid = Layers.SolidMask;
            if (!Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out RaycastHit hit, 1.5f, solid, QueryTriggerInteraction.Ignore)) return true;
            at.y = Mathf.Clamp(hit.point.y - Origin.y, -0.5f, 0.5f);
            if (Mathf.Abs(hit.point.y - Origin.y) > 0.5f) return false;
            return !Physics.CheckCapsule(hit.point + Vector3.up * 0.4f, hit.point + Vector3.up * 1.5f, 0.17f, solid, QueryTriggerInteraction.Ignore);
        }

        /// <summary>A bed that slopes with the ground: they lie on it as it does.</summary>
        private void Lean()
        {
            Quaternion lean = _place.Ground.Lean(_place.Yaw);
            _bed.Tilt = Quaternion.Inverse(Turn) * lean * Turn;
            // The berth goes through a point above the middle of the bed; over the feet it is where its plane is there.
            Vector3 up = lean * Vector3.up, middle = up * _berth.Height, feet = Turn * new Vector3(_across, 0f, _berth.Feet);
            _bed.Height = middle.y - (up.x * (feet.x - middle.x) + up.z * (feet.z - middle.z)) / up.y;
        }

        /// <summary>Bedding on a slope: the ground comes through what is laid flat on it, so they lie on whichever is higher.</summary>
        private void Slope()
        {
            float feet = Ground(0f, -0.1f), head = Ground(0f, -1.6f), left = Ground(-0.3f, -0.9f), right = Ground(0.3f, -0.9f), hips = Ground(0f, -0.9f);
            _bed.Tilt = Quaternion.Euler(Mathf.Clamp(Mathf.Atan2(head - feet, 1.5f) * Mathf.Rad2Deg, -30f, 30f), 0f, Mathf.Clamp(Mathf.Atan2(right - left, 0.6f) * Mathf.Rad2Deg, -20f, 20f));
            _bed.Height += feet - (head - feet) * 0.1f / 1.5f + Mathf.Clamp(hips - Mathf.Lerp(feet, head, 0.8f / 1.5f), 0f, 0.12f);
        }

        /// <summary>How far the ground comes up through what is laid on it; a sheet or a tarp (2 cm) goes up with it.</summary>
        private float Ground(float x, float z)
        {
            Vector3 p = Origin + Turn * new Vector3(x, 0f, z);
            return Physics.Raycast(p + Vector3.up * 0.7f, Vector3.down, out RaycastHit hit, 1.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, hit.point.y - Origin.y - Mathf.Max(0f, _berth.Height - 0.02f)) : 0f;
        }
    }
}
