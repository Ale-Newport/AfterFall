using System;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    /// <summary>People on foot before the survivor's bumper: who sees it coming jumps aside, who does not is struck.</summary>
    public sealed partial class StreetTraffic
    {
        /// <summary>The share of people who stand there and stare instead of jumping, unless a horn wakes them.</summary>
        private const float Stare = 0.2f;

        /// <summary>Harm a person on foot survives.</summary>
        private const float PersonHealth = 100f;

        /// <summary>
        /// Somebody on foot within a box around <paramref name="centre"/> that points along <paramref name="ahead"/>: a crossing's
        /// walker or a driver who has left the car. <paramref name="front"/> and <paramref name="back"/> are metres from the centre.
        /// </summary>
        public bool TryInPath(Vec3 centre, Vec3 ahead, float halfWidth, float front, float back, out int key, out Vec3 at)
        {
            key = -1;
            at = default;
            if (_fall == null) return false;
            foreach (District area in _near)
            {
                if (!area.OnStreet) continue;
                Vec3 p = area.Position;
                if (!InBox(centre, ahead, p, halfWidth, front, back)) continue;
                key = area.Index;
                at = Ground(p);
                return Math.Abs(at.Y - centre.Y) < 3f;
            }
            foreach (StreetPerson p in _fall.People)
            {
                if (!p.Alive || !InBox(centre, ahead, p.At, halfWidth, front, back) || Math.Abs(p.At.Y - centre.Y) >= 3f) continue;
                key = p.Key;
                at = p.At;
                return true;
            }
            return false;
        }

        private static bool InBox(Vec3 centre, Vec3 ahead, Vec3 p, float halfWidth, float front, float back)
        {
            float x = p.X - centre.X, z = p.Z - centre.Z, along = x * ahead.X + z * ahead.Z;
            return along < front && along > -back && Math.Abs(x * ahead.Z - z * ahead.X) < halfWidth;
        }

        /// <summary>
        /// A vehicle going <paramref name="velocity"/> hits them: they are thrown along its way and lie there. One who lives through
        /// it gets up again and runs. Returns whether they were killed.
        /// </summary>
        public bool RunOver(int key, Vec3 from, Vec3 velocity)
        {
            if (!TryLocate(key, out Vec3 at)) return false;
            StreetPerson struck = null;
            foreach (StreetPerson p in _fall.People)
                if (p.Key == key) struck = p;
            if (struck == null) struck = Alarm(_districts[key], at, from, 0);
            float speed = new Vec3(velocity.X, 0f, velocity.Z).Magnitude;
            Vec3 way = speed > .01f ? new Vec3(velocity.X / speed, 0f, velocity.Z / speed) : default;
            // Never through a wall or a parked car: what stands in the way stops them there.
            Vec3 to = at + way * ImpactRules.ThrowMetres(speed);
            to = _map.Blocked(at, to) ? at : UpToParked(from, at, to);
            bool killed = ImpactRules.Harm(speed) >= PersonHealth;
            struck.At = Ground(to);
            struck.Threat = from;
            struck.Path.Clear();
            struck.ToDoor = false;
            struck.Hurt = !killed;
            struck.Mood = killed ? StreetMood.Dead : StreetMood.Down;
            struck.Timer = killed ? CorpseRules.SettleSeconds : 2.5f;
            struck.Fall = ImpactRules.FallAt(speed);
            struck.OnFace = CorpseRules.FallsOnFace(struck.Yaw, way);
            struck.At = LieApart(struck, struck.At, from);
            if (killed && !struck.IsDriver) _districts[key].Taken = _fall.Taken[key] = true;
            Scream(struck, _world.Clock.ElapsedSeconds);
            return killed;
        }

        /// <summary>Half the width and length of a vehicle; without it every one is as large as a saloon car.</summary>
        public Func<VehicleState, (float Width, float Length)> HalfSizeOf { get; set; } = v => (0.95f, 2.3f);

        /// <summary>How far a thrown body gets before a vehicle that stands on its way, other than the one at <paramref name="from"/>.</summary>
        private Vec3 UpToParked(Vec3 from, Vec3 at, Vec3 to)
        {
            const float body = 0.35f;
            float least = 1f;
            foreach (VehicleState v in _world.Vehicles.Values)
            {
                if (Vec3.DistanceXZ(v.Position, at) > 40f || Vec3.DistanceXZ(v.Position, from) < 0.5f) continue;
                (float width, float length) = HalfSizeOf(v);
                // Somebody who stood close against it is stopped only by the car itself.
                if (ImpactRules.RunsInto(at, to, v.Position, v.Yaw, width + body, length + body, out float share) ||
                    ImpactRules.RunsInto(at, to, v.Position, v.Yaw, width, length, out share)) least = Math.Min(least, share);
            }
            return at + (to - at) * least;
        }

        /// <summary>
        /// Those in the way of a vehicle that comes at them jump to the side they stand nearer to, if they see it in time. A few
        /// only stare, unless it sounds its horn. Returns how many got out of the way.
        /// </summary>
        public int MakeWay(Vec3 car, Vec3 velocity, float halfWidth, bool horn)
        {
            float speed = new Vec3(velocity.X, 0f, velocity.Z).Magnitude;
            if (_fall == null || speed < 2.5f) return 0;
            var ahead = new Vec3(velocity.X / speed, 0f, velocity.Z / speed);
            float reach = 4f + speed * (horn ? ImpactRules.LookAheadHorn : ImpactRules.LookAhead), clear = halfWidth + .7f;
            int jumped = 0;
            foreach (District area in _near)
            {
                if (!area.OnStreet) continue;
                Vec3 at = area.Position;
                if (!InBox(car, ahead, at, clear, reach, 0f)) continue;
                at = Ground(at);
                if (Math.Abs(at.Y - car.Y) >= 3f || !SeesIt(car, ahead, at, speed)) continue;
                bool stares = !horn && Roll(area.Index, "stare") < Stare;
                StreetPerson p = Alarm(area, at, car, stares ? 1.2f : 0f);
                if (!stares && Leap(p, car, ahead, clear)) jumped++;
            }
            foreach (StreetPerson p in _fall.People)
            {
                if (!p.Alive || p.Mood == StreetMood.Flee || !InBox(car, ahead, p.At, clear, reach, 0f) || Math.Abs(p.At.Y - car.Y) >= 3f || !SeesIt(car, ahead, p.At, speed)) continue;
                if (p.Mood == StreetMood.Alert && !horn) continue;
                p.Threat = car;
                if (Leap(p, car, ahead, clear)) jumped++;
            }
            return jumped;
        }

        private static bool SeesIt(Vec3 car, Vec3 ahead, Vec3 at, float speed) =>
            (at.X - car.X) * ahead.X + (at.Z - car.Z) * ahead.Z > speed * ImpactRules.WarningSeconds;

        private bool Leap(StreetPerson p, Vec3 car, Vec3 ahead, float clear)
        {
            // Metres to the right of the way it comes.
            float lane = (p.At.X - car.X) * ahead.Z - (p.At.Z - car.Z) * ahead.X;
            for (int turn = 0; turn < 2; turn++)
            {
                float side = (lane >= 0f ? 1f : -1f) * (turn == 0 ? 1f : -1f);
                Vec3 to = p.At + new Vec3(ahead.Z, 0f, -ahead.X) * (side * (clear + .6f) - lane);
                if (_map.Blocked(p.At, to) || _map.Inside(to)) continue;
                p.Path.Clear();
                p.Path.Add(to);
                p.ToDoor = false;
                Run(p);
                return true;
            }
            return false;
        }
    }
}
