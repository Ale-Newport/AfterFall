using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    // The buses among the lines: they keep to a lane, to the lights and to their stops.
    public sealed partial class TransitLine
    {
        private BusRun _run;

        public bool IsBus => From.Mode == "Bus";

        /// <summary>The middle of the road from stop to stop, and the whole metres of its width piece by piece.</summary>
        public IReadOnlyList<Vec3> Way => _path;
        internal int[] Widths { get; }

        /// <summary>Whether that end keeps clear of the big junction of Northbridge.</summary>
        internal bool Trimmed(bool first) => _basin.HasHillside && (first ? From : To).Name == "Northbridge";

        internal BusRun Run => _run ??= _basin.PlanBus(this);

        /// <summary>Where the bus of this line is by the timetable, on the plan.</summary>
        public BusPose Pose(double elapsed) => Run.At(Clock(elapsed));

        /// <summary>Seconds of the round that have gone by.</summary>
        internal double Clock(double elapsed)
        {
            double round = HalfPeriod * 2, clock = (elapsed + Phase) % round;
            return clock < 0 ? clock + round : clock;
        }

        /// <summary>The stop it goes to at a time; while it waits at one, the next.</summary>
        public TransitStop Heads(double elapsed) => Clock(elapsed) < HalfPeriod ? To : From;

        /// <summary>Puts the vehicle on the ground there. Returns the way it points, with the slope.</summary>
        internal Vec3 Stand(in BusPose pose, VehicleState vehicle)
        {
            Vec3 ahead = pose.Ahead * BusRun.Axle, front = pose.At + ahead, back = pose.At - ahead, at = pose.At;
            front.Y = _basin.CoarseHeight(front.X, front.Z);
            back.Y = _basin.CoarseHeight(back.X, back.Z);
            at.Y = (front.Y + back.Y) * .5f + .04f;
            vehicle.Position = at;
            vehicle.Yaw = pose.Yaw;
            return (front - back).Normalized;
        }
    }
}
