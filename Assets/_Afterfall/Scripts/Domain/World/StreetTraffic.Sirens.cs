using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    // Emergency vehicles on their way through: down the crown of the road, past red lights, while everybody else pulls over.
    public sealed partial class StreetTraffic
    {
        /// <summary>How fast they go against the rest of the traffic, and the metres between two of them.</summary>
        public const float SirenHaste = 1.45f, SirenGap = 15f;

        /// <summary>How far to the right of the middle of the road they drive.</summary>
        private const float Crown = .45f;

        /// <summary>From how far drivers make way, how far they move aside, and from where they stand still.</summary>
        private const float MakesWay = 48f, WayAside = 1.3f, Waits = 34f;

        private readonly List<Car> _sirens = new List<Car>();
        private List<double> _sirenClocks;
        private float _sirenRoad;

        /// <summary>The emergency vehicles on the road now, the first one in front.</summary>
        public IReadOnlyList<Car> Sirens => _sirens;

        /// <summary>
        /// Sends a vehicle down a road for every entry of <paramref name="clocks"/>, which holds how far each is along its lane
        /// (seconds) and is kept up to date. An empty list is filled for <paramref name="count"/> vehicles at the beginning.
        /// <paramref name="kind"/> says which each of them is.
        /// </summary>
        public bool SendSirens(IReadOnlyList<Vec3> road, List<double> clocks, int count, Func<int, string> kind)
        {
            EndSirens();
            Circuit lane = Lane(road, out _sirenRoad);
            if (_basin == null || lane == null) return false;
            if (clocks.Count == 0)
                for (int i = 0; i < count; i++) clocks.Add(lane.TimeAt((count - 1 - i) * SirenGap + 2f));
            _sirenClocks = clocks;
            for (int i = 0; i < clocks.Count; i++)
            {
                // Slots of their own, far past every car with a timetable.
                var car = new Car(1, i, clocks.Count, lane, 1000000 + i);
                car.Vehicle.SeedKey = "siren:" + i;
                car.Become(kind(i));
                car.Cursor = clocks[i];
                car.Place(_basin, car.Cursor - car.Phase);
                _sirens.Add(car);
            }
            return true;
        }

        public void EndSirens()
        {
            _sirens.Clear();
            _sirenClocks = null;
        }

        /// <summary>Metres the last of them still has to go.</summary>
        public float SirensLeft => _sirens.Count == 0 ? 0f : _sirenRoad - _sirens[_sirens.Count - 1].Metres;

        // The lane down a road and, so that it closes, back again on the other side: nobody drives that far.
        private static Circuit Lane(IReadOnlyList<Vec3> road, out float length)
        {
            length = 0f;
            List<Vec3> way = Round(road);
            if (way.Count < 3) return null;
            var coords = new int[way.Count * 4];
            Vec3 last = default;
            for (int i = 0; i < way.Count; i++)
            {
                Vec3 along = (way[Math.Min(i + 1, way.Count - 1)] - way[Math.Max(i - 1, 0)]).Normalized;
                var right = new Vec3(along.Z, 0, -along.X) * Crown;
                Vec3 out1 = way[i] + right, back = way[i] - right;
                if (i > 0) length += Vec3.DistanceXZ(last, out1);
                last = out1;
                coords[2 * i] = (int)Math.Round(out1.X * 100);
                coords[2 * i + 1] = (int)Math.Round(out1.Z * 100);
                int j = 2 * way.Count - 1 - i;
                coords[2 * j] = (int)Math.Round(back.X * 100);
                coords[2 * j + 1] = (int)Math.Round(back.Z * 100);
            }
            return new Circuit(coords, -1);
        }

        // Corners cut twice, and a point every few metres, so that a car turns rather than snaps.
        private static List<Vec3> Round(IReadOnlyList<Vec3> road)
        {
            var points = new List<Vec3>();
            for (int i = 0; i < road.Count; i++)
            {
                if (i == 0)
                {
                    points.Add(road[0]);
                    continue;
                }
                float d = Vec3.DistanceXZ(points[points.Count - 1], road[i]);
                if (d < .5f) continue;
                Vec3 from = points[points.Count - 1];
                int steps = Math.Max(1, (int)Math.Round(d / 7f));
                for (int k = 1; k <= steps; k++) points.Add(Vec3.Lerp(from, road[i], k / (float)steps));
            }
            for (int pass = 0; pass < 2 && points.Count > 2; pass++)
            {
                var cut = new List<Vec3> { points[0] };
                for (int i = 1; i < points.Count - 1; i++)
                {
                    cut.Add(Vec3.Lerp(points[i], points[i - 1], .25f));
                    cut.Add(Vec3.Lerp(points[i], points[i + 1], .25f));
                }
                cut.Add(points[points.Count - 1]);
                points = cut;
            }
            return points;
        }

        private void StepSirens(Vec3 eye, float dt)
        {
            for (int i = 0; i < _sirens.Count; i++)
            {
                Car car = _sirens[i];
                car.Hold = 0;
                if (i > 0)
                {
                    float gap = _sirens[i - 1].Metres - car.Metres;
                    if (gap > 0) car.Brake(gap - _sirens[i - 1].HalfLength - car.HalfLength - 4f);
                }
                // Not over anybody, and not through anything that stands in the middle of the road.
                float more = car.Overhang, wide = car.Overwidth;
                car.YieldTo(eye, wide + (_world.Player.InVehicle ? 2.4f : 1.5f), more + (_world.Player.InVehicle ? 6.3f + Driven() : 4.2f));
                foreach (Vec3 person in _people) car.YieldTo(person, 1.5f + wide, 4.2f + more);
                foreach (Standing parked in _parked) car.YieldTo(parked.At, 1.95f + wide, 5.8f + more + parked.Overhang);
                foreach (Car other in _running) car.YieldTo(other.Vehicle.Position, 1.8f + wide + other.Overwidth, 5.6f + more + other.Overhang);
                foreach (Car other in _cars) car.YieldTo(other.Vehicle.Position, 1.8f + wide + other.Overwidth, 5.6f + more + other.Overhang);
                foreach (Bus bus in _buses)
                    if (bus.Near) car.YieldTo(bus.Vehicle.Position, 1.95f + wide, 5.8f + more + BusRun.HalfLength - FleetRules.PlainHalf);
                foreach (District area in _near)
                {
                    if (!area.Walking) continue;
                    Vec3 walker = area.Position;
                    walker.Y = car.Vehicle.Position.Y;
                    car.YieldTo(walker, 1.6f + wide, 4.4f + more);
                }
                if (_fall == null) continue;
                foreach (StreetPerson p in _fall.People)
                    if (p.InStreet) car.YieldTo(p.At, 1.45f + wide, 4.2f + more);
                foreach (Hazard z in _infected) car.YieldTo(z.At, 1.3f + wide, 3.6f + more);
            }
            for (int i = 0; i < _sirens.Count; i++)
            {
                Car car = _sirens[i];
                float old = car.Metres;
                car.Cursor = Math.Min(car.Cursor + dt * (1 - car.Hold) * SirenHaste, car.Route.TimeAt(_sirenRoad));
                _sirenClocks[i] = car.Cursor;
                car.Place(_basin, car.Cursor - car.Phase);
                car.Speed = Math.Max(0, car.Metres - old) / dt;
            }
        }

        /// <summary>How far a driver moves aside now that a siren is close; those ahead of it stand still until it is past.</summary>
        private float GiveWay(Car car, float aside, double dt)
        {
            foreach (Car siren in _sirens)
            {
                Vec3 delta = car.Vehicle.Position - siren.Vehicle.Position;
                if (Math.Abs(delta.Y) > 5) continue;
                float ahead = delta.X * siren.Forward.X + delta.Z * siren.Forward.Z, away = delta.Magnitude;
                if (ahead < -7f || away > MakesWay || !car.CanPullOver()) continue;
                if (away < Waits) Halt(car, dt);
                return Math.Max(aside, WayAside);
            }
            return aside;
        }
    }
}
