using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    // The dead of the streets: where somebody comes to lie, and what those who walk there do about it (BodySight).
    public sealed partial class StreetTraffic
    {
        private readonly List<(Vec3 Feet, Vec3 Along)> _lying = new List<(Vec3, Vec3)>();
        private readonly List<BodySight.Lies> _bodies = new List<BodySight.Lies>(), _onTheWay = new List<BodySight.Lies>();
        private Func<Vec3, Vec3, bool> _hides;

        /// <summary>
        /// Where somebody who goes down at <paramref name="at"/> comes to lie: beside those who lie there already and not in them,
        /// but never through a wall or into a parked car. Settled as they fall, so the body that is laid there later does not move
        /// any more. <paramref name="car"/> is where the vehicle that struck them stands, if one did.
        /// </summary>
        private Vec3 LieApart(StreetPerson who, Vec3 at, Vec3 car)
        {
            LyingAround.Gather(_world, null, at, 2f * CorpseRules.Length + CorpseRules.MostAside, EntityId.None, who, _lying);
            if (_lying.Count == 0) return at;
            return Ground(CorpseRules.Beside(at, CorpseRules.Along(who.Yaw, who.OnFace), _lying, place => _map.Blocked(at, place) ? at : UpToParked(car, at, place)));
        }

        /// <summary>The bodies out in the streets around the survivor.</summary>
        private void GatherBodies(Vec3 eye) => GatherBodies(eye, 400f, 400f, _bodies);

        /// <summary>
        /// The bodies on one crossing and beside it. Whoever walks there goes round them at every step, so they are asked for at
        /// every step, and only by those who walk: the ground is not looked up for all the dead of the city.
        /// </summary>
        private List<BodySight.Lies> OnTheWay(District area)
        {
            Vec3 middle = Vec3.Lerp(area.A, area.B, .5f);
            GatherBodies(middle, Math.Abs(area.A.X - middle.X) + BodySight.Beside, Math.Abs(area.A.Z - middle.Z) + BodySight.Beside, _onTheWay);
            return _onTheWay;
        }

        // One that is dragged along or lies in a house stops nobody.
        private void GatherBodies(Vec3 middle, float reachX, float reachZ, List<BodySight.Lies> into)
        {
            into.Clear();
            if (_fall == null || _world.Corpses.Count == 0) return;
            foreach (CorpseState c in _world.Corpses.Values)
            {
                if (c.Held || Math.Abs(c.Position.X - middle.X) > reachX || Math.Abs(c.Position.Z - middle.Z) > reachZ) continue;
                if (Math.Abs(c.Position.Y - _basin.CoarseHeight(c.Position.X, c.Position.Z)) < 2f) into.Add(new BodySight.Lies(c));
            }
        }

        /// <summary>Four times a second: who has a body before them that they have not seen yet stops and looks at it.</summary>
        private void MindBodies(double now)
        {
            if (_world.Corpses.Count == 0)
            {
                if (_fall.Looked.Count == 0) return;
                _fall.Looked.Clear();
                foreach (District area in _districts) area.Looked(OutbreakState.Never, false);
                return;
            }
            _hides ??= _map.Blocked;
            foreach (District area in _near)
            {
                if (!area.OnStreet || !BodySight.News(_bodies, area.Position, area.A, area.B, area.Walking, area.LookedAt, _hides, out Vec3 body)) continue;
                _fall.Looked[area.Index] = now;
                area.Looked(now, BodySight.TurnsBack(_world.Seed, area.Index, now));
                area.LooksAt = body;
                if (area.Walking && area.TurnedBack) area.TurnRound(_world);
            }
        }

        /// <summary>Takes up from a save who has looked at which dead.</summary>
        private void RestoreBodySight()
        {
            double now = _world.Clock.ElapsedSeconds;
            GatherBodies(_world.Player != null ? _world.Player.Position : default);
            foreach (District area in _districts)
            {
                if (_fall.Looked.TryGetValue(area.Index, out double looked))
                {
                    area.Looked(Math.Min(looked, now), BodySight.TurnsBack(_world.Seed, area.Index, looked));
                    // Still looking: at the nearest one.
                    if (now < looked + BodySight.LookSeconds && BodySight.News(_bodies, area.Position, area.A, area.B, area.Walking, OutbreakState.Never, null, out Vec3 body)) area.LooksAt = body;
                }
                if (area.Walking) area.GiveBerth(OnTheWay(area));
            }
        }

        public sealed partial class District
        {
            private float _aside;

            /// <summary>When the walker last stopped at the sight of a body, where it lies, and whether they turned back from it.</summary>
            public double LookedAt { get; private set; } = OutbreakState.Never;
            public Vec3 LooksAt { get; internal set; }
            public bool TurnedBack { get; private set; }

            /// <summary>Standing there and looking at a body.</summary>
            public bool Looking(double now) => OnStreet && now < LookedAt + BodySight.LookSeconds;

            internal void Looked(double when, bool turnedBack)
            {
                LookedAt = when;
                TurnedBack = turnedBack;
            }

            /// <summary>Nothing moves them now: they look, or they stay on this side for a while.</summary>
            internal bool Halts(double now) => now < LookedAt + BodySight.LookSeconds || (!Walking && TurnedBack && now < LookedAt + BodySight.WarySeconds);

            internal void TurnRound(WorldState world)
            {
                Returning = !Returning;
                world.TrafficDelays[Key] = Returning ? 2d - Progress : Progress;
            }

            /// <summary>They walk round the bodies that lie on the crossing.</summary>
            internal void GiveBerth(List<BodySight.Lies> bodies) => _aside = Walking ? BodySight.Aside(bodies, A, B, Progress * Vec3.DistanceXZ(A, B)) : 0f;

            private Vec3 Beside
            {
                get
                {
                    // At the kerb they stand on their place, however they came there.
                    if (_aside == 0f || !Walking) return default;
                    Vec3 over = (B - A).Normalized;
                    return new Vec3(over.Z, 0f, -over.X) * _aside;
                }
            }
        }
    }
}
