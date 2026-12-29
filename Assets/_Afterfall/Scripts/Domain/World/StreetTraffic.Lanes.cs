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

        /// <summary>Whether nothing happens that a driver steers round: then he keeps right.</summary>
        private bool Peaceful(Car car) => car.Nerve == null && car.Side == 0 && _infected.Count == 0 && _sirens.Count == 0 && (_fall == null || _fall.People.Count == 0);

        // Cars that come into the window, too far off to be seen, and all of them when a game is loaded: at once where they belong.
        private void SettleLanes(Vec3 eye)
        {
            GatherObstacles(eye);
            foreach (Car car in _running)
                if (car.KeepRight(_basin, _parked, Peaceful(car), 0f)) Replace(car);
        }

        private void KeepLane(Car car, float dt)
        {
            if (car.KeepRight(_basin, _parked, Peaceful(car), dt)) Replace(car);
        }

        // Outside the window a car stands on its round, as the save has it.
        private void LeaveLane(Car car)
        {
            if (car.Forget()) Replace(car);
        }

        public sealed partial class Car
        {
            private const float Every = 4f;

            private float[] _room;
            private float _drifting;
            private bool _settled;

            /// <summary>Metres to the right of its round, because the street is wide enough there. It follows from where the car is, so no save needs it.</summary>
            public float Right { get; private set; }

            /// <summary>All it stands to the right of its round: never further than the kerb it would pull up on.</summary>
            public float Aside => Side + Kept;

            /// <summary>From its round to where it stands. What is parked is judged from the round, since the car is back on it in time.</summary>
            internal Vec3 FromRound => new Vec3(Forward.Z, 0, -Forward.X) * Kept;

            private float Kept => Math.Max(0f, Math.Min(Right, KerbSide - Side));

            /// <summary>Degrees the nose points off the round while the car moves over.</summary>
            private float Drifting => (float)(Math.Atan(_drifting) * 180 / Math.PI);

            /// <summary>Moves it over as far as the street and what is parked leave room, and says whether it stands elsewhere now. Without time to do so, or on its first step, at once.</summary>
            internal bool KeepRight(BasinWorld basin, List<Standing> parked, bool calm, float dt)
            {
                float old = Right, want = calm ? Room(basin, parked) : 0f;
                if (dt <= 0f || !_settled) Right = want;
                else
                {
                    // Driving along never asks for more than this; only somebody who parks before it does, or an alarm.
                    float most = Drift * 1.4f * Speed * dt + 1e-4f;
                    Right += Math.Max(-most, Math.Min(most, want - Right));
                    float slope = Speed > .5f ? (Right - old) / (Speed * dt) : 0f;
                    _drifting += (slope - _drifting) * Math.Min(1f, dt * 5f);
                    if (Math.Abs(_drifting) < 1e-4f) _drifting = 0f;
                }
                _settled = true;
                return Right != old || _drifting != 0f;
            }

            internal bool Forget()
            {
                bool moved = Right != 0f || _drifting != 0f;
                Right = _drifting = 0f;
                _settled = false;
                return moved;
            }

            private float Room(BasinWorld basin, List<Standing> parked)
            {
                _room ??= RoomAlong(basin);
                float at = Metres / Every;
                int i = (int)at % _room.Length;
                float room = _room[i] + (_room[(i + 1) % _room.Length] - _room[i]) * (at - (int)at);
                for (int k = 0; k < parked.Count && room > 0f; k++)
                {
                    Vec3 to = parked[k].At + FromRound - Vehicle.Position;
                    if (Math.Abs(to.X) > 40f || Math.Abs(to.Z) > 40f || Math.Abs(to.Y) > 3f) continue;
                    float ahead = to.X * Forward.X + to.Z * Forward.Z, more = parked[k].Overhang + Overhang;
                    if (Math.Abs(to.X * Forward.Z - to.Z * Forward.X) > 7f) continue;
                    room = Math.Min(room, Math.Max(0f, ((ahead > 0f ? ahead - BeforeParked : -ahead - BehindParked) - more) * Drift));
                }
                return room;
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
            return Math.Min(best, 1.8f);
        }
    }
}
