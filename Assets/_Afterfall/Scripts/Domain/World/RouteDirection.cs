using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Whether somebody travels against their route. It is told from the ground they have covered and not from where they
    /// look, so it is the same on foot, at the wheel and with a gamepad: every two metres count against or along the route,
    /// and it takes twelve of them against it, and at least a second, before anything is said, but only four along it to take
    /// it back. In between the answer stays as it is, so that nothing flickers.
    /// </summary>
    public sealed class RouteDirection
    {
        /// <summary>Metres against the route before it is said: on a road, and where the route crosses country (the way out of a yard may lead round it).</summary>
        public const float Notice = 12f, NoticeOffRoad = 30f;

        /// <summary>Metres along the route before it is taken back.</summary>
        public const float Forgive = 4f;

        private const float NoticeSeconds = 1f, ForgiveSeconds = 0.4f;

        /// <summary>The ground covered is judged in pieces this long: over less, a stumble or the weaving of a walker says nothing.</summary>
        private const float Stride = 2f;

        /// <summary>Nobody covers this at once: they were carried off.</summary>
        private const float Carried = 25f, CarriedSpeed = 90f;

        /// <summary>After standing this long, the way somebody came says nothing about the way they are going to take.</summary>
        private const float Rest = 3f;

        /// <summary>Where the route leads is told from a place this far on along it.</summary>
        private const float Ahead = 30f;

        /// <summary>Less than this share of the ground covered is neither along the route nor against it.</summary>
        private const float Sideways = 0.3f;

        /// <summary>Further from a road than this, the route's first and last stretch lead across country.</summary>
        private const float Beside = 10f;

        /// <summary>
        /// A vehicle further from the route is on another road, and that this one leads the right way for a moment says nothing:
        /// a hairpin runs beside itself. It has turned round when it comes back the way it went.
        /// </summary>
        private const float OtherRoad = 15f;

        private struct Step
        {
            public Vec3 From, To;
            public float Seconds;
            public bool Driving, Backing;
        }

        // Enough of the way behind for the longer notice.
        private readonly Step[] _steps = new Step[18];
        private int _count, _oldest;
        private Vec3 _at;
        private float _since, _along, _level;
        private bool _placed;
        private RoadRoute _route;
        private int _hint;

        /// <summary>Whether they travel against the route.</summary>
        public bool Against { get; private set; }

        /// <summary>
        /// They are now at <paramref name="at"/>, <paramref name="dt"/> seconds of play after the last time. <paramref name="nose"/>
        /// is where the vehicle they drive points: who backs out of a drive does not have to turn round.
        /// </summary>
        public void Move(Vec3 at, float dt, Vec3? nose = null)
        {
            if (!_placed)
            {
                Place(at);
                return;
            }
            _since += dt;
            float covered = Vec3.DistanceXZ(_at, at);
            if (covered > Carried && covered > CarriedSpeed * dt)
            {
                Settle(0f);
                Place(at);
                return;
            }
            if (covered < Stride)
            {
                if (_since > Rest) _count = 0;
                return;
            }
            var step = new Step
            {
                From = _at, To = at, Seconds = _since, Driving = nose.HasValue,
                Backing = nose.HasValue && nose.Value.X * (at.X - _at.X) + nose.Value.Z * (at.Z - _at.Z) < 0f
            };
            if (_count == _steps.Length)
            {
                _steps[_oldest] = step;
                _oldest = (_oldest + 1) % _steps.Length;
            }
            else
            {
                if (_count == 0) _oldest = 0;
                _steps[(_oldest + _count++) % _steps.Length] = step;
            }
            _at = at;
            _since = 0f;
            if (_route != null) Judge(_count - 1);
        }

        /// <summary>
        /// There is another route, or none. The last stretch of the way counts for it as if it had been there all along, so a
        /// route that leads back is told from one that leads on at once. A new way to the same destination does not make them
        /// forget which way they were going.
        /// </summary>
        public void Take(RoadRoute route)
        {
            bool same = route != null && _route != null && Vec3.DistanceXZ(route.Destination, _route.Destination) <= 1f;
            // What the last steps come to is counted anew below, and not on top of what they came to on the old route.
            Settle(same && Against ? 1f : 0f);
            _route = route;
            _hint = 0;
            if (route == null || !_placed) return;
            _along = route.Locate(_count > 0 ? _steps[_oldest].From : _at, ref _hint, out _);
            for (int i = 0; i < _count; i++) Judge(i);
        }

        private void Place(Vec3 at)
        {
            _placed = true;
            _at = at;
            _since = 0f;
            _count = 0;
            if (_route != null) _along = _route.Locate(at, ref _hint, out _);
        }

        private Step StepAt(int i) => _steps[(_oldest + i) % _steps.Length];

        /// <summary>Counts a step (0 is the oldest kept) for or against the route.</summary>
        private void Judge(int number)
        {
            Step step = StepAt(number);
            float covered = Vec3.DistanceXZ(step.From, step.To), was = _along;
            _along = _route.Locate(step.To, ref _hint, out float off);
            float gained = _along - was;
            // Another stretch of the route has come nearer: that says nothing about the way they go.
            if (Math.Abs(gained) > covered * 1.5f + 1f) return;
            float share = gained / covered;
            if (Math.Abs(share) < Sideways)
            {
                // The nearest place on the route stays where it is: beyond its start, straight away from it, or round the outside of a corner.
                Vec3 to = _route.At(_along + Ahead + off);
                float x = to.X - step.To.X, z = to.Z - step.To.Z, far = (float)Math.Sqrt(x * x + z * z);
                share = far < 1f ? 0f : ((step.To.X - step.From.X) * x + (step.To.Z - step.From.Z) * z) / (covered * far);
            }
            bool country = CrossesCountry(_along);
            if (share <= -Sideways)
            {
                if (!step.Backing) Settle(_level + Math.Min(covered / (country ? NoticeOffRoad : Notice), step.Seconds / NoticeSeconds));
            }
            else if (share >= Sideways && (off < OtherRoad || country || !step.Driving || Returns(number))) Settle(_level - Math.Min(covered / Forgive, step.Seconds / ForgiveSeconds));
        }

        /// <summary>Whether a step goes back along the way they came.</summary>
        private bool Returns(int number)
        {
            Step now = StepAt(number);
            float x = now.To.X - now.From.X, z = now.To.Z - now.From.Z;
            for (int i = 0; i < number; i++)
            {
                Step was = StepAt(i);
                if (x * (was.To.X - was.From.X) + z * (was.To.Z - was.From.Z) < 0f && WorldLayout.DistanceToSegmentXZ(now.To.X, now.To.Z, was.From, was.To, out _) < OtherRoad) return true;
            }
            return false;
        }

        private bool CrossesCountry(float along) =>
            _route.Direct || (_route.ToRoad > Beside && along < _route.ToRoad) || (_route.FromRoad > Beside && along > _route.Length - _route.FromRoad);

        private void Settle(float level)
        {
            _level = Math.Max(0f, Math.Min(1f, level));
            if (_level > 0.999f) Against = true;
            else if (_level < 0.001f) Against = false;
        }
    }
}
