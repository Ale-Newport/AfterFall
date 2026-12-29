using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // The surveyed rounds of the neighbourhoods run close to the middle of the wider streets, to pass what is parked at the kerb, so a
    // car would come towards one with half its body over the line. Where nothing is parked a driver keeps to his own half of the road.
    public sealed partial class StreetTraffic
    {
        /// <summary>A street this wide (m) has a lane of its own for each direction.</summary>
        internal const float TwoLanes = 7.9f;

        /// <summary>How far a car moves aside for each metre it drives.</summary>
        private const float Drift = .125f;

        /// <summary>From so far before a parked car until so far behind it (m) the car is back on its round, which leads past.</summary>
        private const float BeforeParked = 18f, BehindParked = 8f;

        // Those that have just come into the window, and all of them when a game is loaded. The others go on from where they are.
        private void SettleLanes(Vec3 eye)
        {
            bool settled = true;
            foreach (Car car in _running) settled &= car.Settled;
            if (settled) return;
            GatherObstacles(eye);
            foreach (Car car in _running)
                if (!car.Settled) KeepLane(car, eye, 0f);
        }

        /// <summary>
        /// Has a car keep to its own half of the road. Where that is follows from the place and from what is parked there, so a
        /// loaded game has it again. If it is all at once somewhere else, because somebody has parked there, the driver steers
        /// over (<see cref="Dodge"/>), and how far he is with that is saved with him.
        /// </summary>
        private void KeepLane(Car car, Vec3 eye, float dt)
        {
            float before = car.Right, lean = car.Drifting, most = Drift * 1.3f * car.Speed * dt + .02f;
            bool leap = car.Settled && _fall != null && Vec3.DistanceXZ(car.Vehicle.Position, eye) < OutOfSight;
            float right = car.FindLane(_basin, _parked, AtWheel, out float slope);
            if (leap && !car.Steers && Math.Abs(right - before) > most) Unsettle(car);
            car.Take(right, slope);
            if (!car.Steers && (right != before || car.Drifting != lean)) Replace(car);
        }

        // Outside the window a car stands on its round, as the save has it.
        private void LeaveLane(Car car)
        {
            if (car.Forget()) Replace(car);
        }

        /// <summary>Where the vehicle is that the survivor drives: it is on its way, not parked.</summary>
        private Vec3 AtWheel => _world.Player.InVehicle && _world.Vehicles.TryGetValue(_world.Player.VehicleId, out Vehicles.VehicleState v)
            ? v.Position : new Vec3(float.MaxValue, 0f, 0f);

        public sealed partial class Car
        {
            private const float Every = 4f;

            // The nose turns where it was over as many metres as this, before and after.
            private const float Look = 2.5f;

            private float[] _room;
            private float _slope, _side;

            /// <summary>Whether it is known which half of the road is its own here.</summary>
            internal bool Settled { get; private set; }

            /// <summary>How many metres to the right of its round its own half of the road is, because the street is wide enough there: never saved, it follows from where the car is.</summary>
            public float Right { get; private set; }

            /// <summary>Whether the driver steers by hand now, round something or up on the kerb.</summary>
            internal bool Steers => Nerve != null || _side != 0f;

            /// <summary>Metres to the right of its round: on its own half of the road, around something, or up on the kerb.</summary>
            public float Side
            {
                get => Steers ? _side : Right;
                internal set => _side = value;
            }

            /// <summary>What of that is only its own half of the road.</summary>
            internal float Own => Math.Max(0f, Math.Min(Right, Side));

            /// <summary>From its round to its own half of the road. What is parked is judged from the round, since the car is back on it in time.</summary>
            internal Vec3 FromRound => new Vec3(Forward.Z, 0, -Forward.X) * Own;

            /// <summary>Degrees the nose points off the round where its own half of the road begins and ends.</summary>
            internal float Drifting => Steers ? 0f : Slant;

            /// <summary>The same while the driver steers by hand: with the nose turned like this he can let go of the wheel.</summary>
            internal float Slant => (float)(Math.Atan(_slope) * 180 / Math.PI);

            internal void Take(float right, float slope)
            {
                Right = right;
                _slope = slope;
                Settled = true;
            }

            internal bool Forget()
            {
                bool moved = Right != 0f || _slope != 0f;
                Right = _slope = 0f;
                Settled = false;
                return moved;
            }

            /// <summary>How far to the right of its round the street and what is parked leave room here, and how that changes along the way.</summary>
            internal float FindLane(BasinWorld basin, List<Standing> parked, Vec3 driven, out float slope)
            {
                _room ??= RoomAlong(basin);
                float before = RoomAt(Metres - Look), here = RoomAt(Metres), after = RoomAt(Metres + Look);
                slope = 0f;
                if (before <= 0f && here <= 0f && after <= 0f) return 0f;
                foreach (Standing one in parked)
                {
                    Vec3 to = one.At - Round;
                    if (Math.Abs(to.X) > 45f || Math.Abs(to.Z) > 45f || Math.Abs(one.At.Y - Vehicle.Position.Y) > 3f || one.At.Equals(driven)) continue;
                    // Whoever moves to the right only gets further from what stands on the left.
                    float right = to.X * Forward.Z - to.Z * Forward.X, ahead = to.X * Forward.X + to.Z * Forward.Z, more = one.Overhang + Overhang;
                    if (right < -1.2f || right > 5f) continue;
                    before = Math.Min(before, Past(ahead + Look, more));
                    here = Math.Min(here, Past(ahead, more));
                    after = Math.Min(after, Past(ahead - Look, more));
                }
                slope = (after - before) / (2f * Look);
                return here;
            }

            private static float Past(float ahead, float more) => Math.Max(0f, ((ahead > 0f ? ahead - BeforeParked : -ahead - BehindParked) - more) * Drift);

            private float RoomAt(float metres)
            {
                float at = (metres + Route.Length) % Route.Length / Every;
                int i = Math.Min((int)at, _room.Length - 1);
                return _room[i] + (_room[(i + 1) % _room.Length] - _room[i]) * (at - i);
            }

            // For every few metres of the round: how far it could lie further right, falling off towards bends and narrower streets.
            private float[] RoomAlong(BasinWorld basin)
            {
                int n = Math.Max(1, (int)Math.Ceiling(Route.Length / Every));
                var room = new float[n];
                var way = new Vec3[n];
                for (int i = 0; i < n; i++)
                {
                    Vec3 p = Route.Sample(Route.TimeAt(i * Every), out way[i], out _);
                    room[i] = basin.RoomOnTheRight(p, way[i]);
                }
                var straight = new float[n];
                for (int i = 0; i < n; i++)
                {
                    straight[i] = room[i];
                    for (int k = -3; k <= 3; k++)
                    {
                        Vec3 other = way[((i + k) % n + n) % n];
                        if (way[i].X * other.X + way[i].Z * other.Z < .985f) straight[i] = 0f;
                    }
                }
                // Twice round, since the round is closed.
                for (int i = 1; i < n * 2; i++) straight[i % n] = Math.Min(straight[i % n], straight[(i - 1) % n] + Drift * Every);
                for (int i = n * 2 - 2; i >= 0; i--) straight[i % n] = Math.Min(straight[i % n], straight[(i + 1) % n] + Drift * Every);
                return straight;
            }
        }
    }

    public sealed partial class BasinWorld
    {
        /// <summary>How many metres further right than this place the middle of the right lane is, for somebody who drives this way: 0 on narrow streets.</summary>
        internal float RoomOnTheRight(Vec3 p, Vec3 way)
        {
            if (!(Lookup(_segIndex, SegCell, p.X, p.Z) is List<int> near)) return 0f;
            float best = 0f, nearest = float.MaxValue;
            foreach (int i in near)
            {
                Seg s = _segs[i];
                if (s.Rail || !s.Paved || s.Half * 2f < StreetTraffic.TwoLanes || s.Half > 5.6f) continue;
                float off = WorldLayout.DistanceToSegmentXZ(p.X, p.Z, s.A, s.B, out _);
                if (off >= s.Half || off >= nearest) continue;
                Vec3 on = (s.B - s.A).Normalized;
                float along = on.X * way.X + on.Z * way.Z;
                if (Math.Abs(along) < .985f) continue;
                nearest = off;
                // Beside the axis of the street (not of the car, which may drive a little askew), to the right of the way one drives.
                float side = ((p.X - s.A.X) * on.Z - (p.Z - s.A.Z) * on.X) * Math.Sign(along);
                best = Math.Max(0f, (s.Half * 2f - 3f) * .37f - side);
            }
            return Math.Min(best, StreetTraffic.SwerveRoom);
        }
    }
}
