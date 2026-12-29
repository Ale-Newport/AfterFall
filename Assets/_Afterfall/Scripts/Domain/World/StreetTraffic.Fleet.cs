using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    // Which kinds drive past, and the room each needs. The kind follows from the seed, the slot and where the round goes, so a
    // saved game needs no more than the clocks it always kept; a car that was handed over is in the save with its own kind.
    public sealed partial class StreetTraffic
    {
        /// <summary>The narrowest street a long vehicle still turns round in (m): one for a van, one for an ambulance.</summary>
        private const float VanStreet = 5f, AmbulanceStreet = 6f;

        /// <summary>From this half length on a street can be too narrow to turn round in.</summary>
        private const float LongHalf = 2.45f;

        public sealed partial class Car
        {
            /// <summary>What the streets of its round are like, as far as it decides what drives there.</summary>
            public FleetQuarter Quarter { get; internal set; }

            /// <summary>Half its width and length (m).</summary>
            public float HalfWidth { get; private set; }
            public float HalfLength { get; private set; }

            /// <summary>How much further than a sedan it reaches at each end, and to each side.</summary>
            internal float Overhang { get; private set; }
            internal float Overwidth { get; private set; }

            internal void Become(string kind)
            {
                Vehicle.DefId = kind;
                HalfWidth = FleetRules.HalfWidth(kind);
                HalfLength = FleetRules.HalfLength(kind);
                Overhang = FleetRules.Overhang(kind);
                Overwidth = FleetRules.Overwidth(kind);
            }

            /// <summary>
            /// Whether the lane bends away from something that only seems to stand in it from here. Without this a car on the
            /// kerb behind a slight bend would close the street for good.
            /// </summary>
            internal bool Clears(Vec3 at, float lateral)
            {
                Vec3 delta = at + FromRound - Vehicle.Position;
                float aside = Math.Abs(delta.X * Forward.Z - delta.Z * Forward.X), ahead = delta.X * Forward.X + delta.Z * Forward.Z;
                return aside > 1.2f && aside <= lateral && ahead > 0f && ahead < 16f && Route.Clearance(at) >= lateral + Math.Abs(Side - Own);
            }

            /// <summary>What lies in it once somebody takes it over.</summary>
            public string LoadTable => FleetRules.Load(Vehicle.DefId, Quarter, (Slot * .381966f) % 1f);
        }

        /// <summary>Gives every car its kind: each kind evenly spread over the streets it belongs in.</summary>
        private void Mix()
        {
            float start = DeterministicRandom.Derive(_world.Seed, "fleet:traffic").NextFloat();
            foreach (Car car in _cars)
            {
                // The avenues all lead through the middle of the city.
                car.Quarter = FleetQuarter.Centre;
                car.Become(KindFor(car, start));
            }
            foreach (Car car in _locals)
            {
                car.Quarter = QuarterOf(car.Route);
                car.Become(KindFor(car, start));
            }
        }

        private string KindFor(Car car, float start)
        {
            float roll = (start + car.Slot * .618034f) % 1f, narrowest = -1f;
            for (int i = 0; i < 6; i++)
            {
                string kind = FleetRules.OnTheRoad(car.Quarter, roll);
                float half = FleetRules.HalfLength(kind);
                if (half < LongHalf) return kind;
                if (narrowest < 0f) narrowest = Narrowest(car.Route);
                if (narrowest >= (half > 2.7f ? AmbulanceStreet : VanStreet)) return kind;
                roll = (roll + .381966f) % 1f;
            }
            return FleetRules.Hatchback;
        }

        /// <summary>
        /// Who goes home first, the higher the sooner: deliveries and trades by evening, while patrols and ambulances are out all
        /// night and stay longest when a district falls, and taxis nearly so.
        /// </summary>
        private static float Leaves(string kind, float order)
        {
            switch (kind)
            {
                case FleetRules.Police:
                case FleetRules.Ambulance: return order * .4f;
                case FleetRules.Taxi: return order * .7f;
                case FleetRules.Van: return .35f + order * .65f;
                default: return order;
            }
        }

        private FleetQuarter QuarterOf(Circuit route)
        {
            const int looks = 7;
            Span<int> seen = stackalloc int[6];
            int best = 0;
            for (int i = 0; i < looks; i++)
            {
                int q = (int)_basin.QuarterAt(route.Sample(route.Period * i / looks, out _, out _));
                if (++seen[q] > seen[best]) best = q;
            }
            return (FleetQuarter)best;
        }

        /// <summary>The width of the narrowest street on a round (m).</summary>
        private float Narrowest(Circuit route)
        {
            float least = float.MaxValue;
            for (double t = 0; t < route.Period; t += .8)
            {
                Vec3 at = route.Sample(t, out _, out _);
                float width = _basin.StreetWidth(at.X, at.Z);
                if (width > 0f) least = Math.Min(least, width);
            }
            return least;
        }

        /// <summary>Something that stands in a street, and how much further than a sedan it reaches.</summary>
        internal readonly struct Standing
        {
            internal readonly Vec3 At;
            internal readonly float Overhang, Yaw, HalfWidth, HalfLength;

            internal Standing(VehicleState v) : this(v, FleetRules.HalfWidth(v.DefId), FleetRules.HalfLength(v.DefId)) { }

            /// <summary>One that is no vehicle of the fleet, so large to each side of its middle.</summary>
            internal Standing(VehicleState v, float halfWidth, float halfLength)
            {
                At = v.Position;
                Yaw = v.Yaw;
                Overhang = Math.Max(0f, halfLength - FleetRules.HalfLength(FleetRules.Sedan));
                HalfWidth = halfWidth;
                HalfLength = halfLength;
            }
        }

        /// <summary>How much further than a sedan the vehicle the survivor drives reaches.</summary>
        private float Driven() =>
            _world.Player.InVehicle && _world.Vehicles.TryGetValue(_world.Player.VehicleId, out VehicleState v) ? FleetRules.Overhang(v.DefId) : 0f;
    }
}
