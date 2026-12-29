using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    /// <summary>A scheduled shuttle. Its pose is a function of saved time, even outside loaded chunks.</summary>
    public sealed partial class TransitLine
    {
        public TransitStop From { get; }
        public TransitStop To { get; }
        public string Key { get; }
        /// <summary>Seconds from one departure to the next at the other end.</summary>
        public int HalfPeriod => IsBus ? Run.Half : Period;

        /// <summary>The same as it was planned: a bus may need longer.</summary>
        internal int Period { get; }
        public int Phase { get; }
        public float Length => _metres[_metres.Length - 1];
        private readonly BasinWorld _basin;
        private readonly Vec3[] _path;
        private readonly float[] _metres;

        internal TransitLine(BasinWorld basin, int a, int b, int seconds, int phase, Vec3[] path, int[] widths = null)
        {
            _basin = basin;
            From = basin.Stops[a];
            To = basin.Stops[b];
            Key = "service:" + From.Key + ":" + To.Name;
            Period = seconds;
            Phase = phase;
            // Northbridge buses turn at the approach, clear of the controlled crossing.
            // Keep the terminal key and timetable for existing passengers and cargo.
            if (basin.HasHillside && From.Mode == "Bus" && (From.Name == "Northbridge" || To.Name == "Northbridge"))
            {
                path = (Vec3[])path.Clone();
                int end = From.Name == "Northbridge" ? 0 : path.Length - 1;
                Vec3 toward = path[end == 0 ? 1 : end - 1] - path[end];
                toward.Y = 0;
                path[end] += toward.Normalized * Math.Min(21, toward.Magnitude * .85f);
            }
            if (From.Mode == "Rail") path = basin.ShortOfTheBuffers(path);
            _path = path;
            Widths = widths;
            _metres = new float[path.Length];
            for (int i = 1; i < path.Length; i++)
                _metres[i] = _metres[i - 1] + Vec3.DistanceXZ(path[i - 1], path[i]);
        }

        private Vec3 Along(float metres)
        {
            float d = Math.Clamp(metres, 0, Length);
            int i = Array.BinarySearch(_metres, d);
            if (i < 0) i = ~i;
            Vec3 p = i == 0 ? _path[0] : Vec3.Lerp(_path[i - 1], _path[i],
                (d - _metres[i - 1]) / (_metres[i] - _metres[i - 1]));
            switch (From.Mode)
            {
                case "Air":
                    float climb = Math.Clamp(Math.Min(d, Length - d) / 540f, 0, 1);
                    p.Y += (210f - p.Y) * (float)Math.Sqrt(climb * (2 - climb));
                    break;
                case "Ferry": p.Y = BasinWorld.Sea; break;
                default: p.Y = _basin.CoarseHeight(p.X, p.Z) + (From.Mode == "Rail" ? .22f : .04f); break;
            }
            return p;
        }

        /// <summary>
        /// The moment to draw the vehicle at once the service has an end: it finishes the ride it is on, then stands at that
        /// stop for good.
        /// </summary>
        public double Until(double end, double now)
        {
            if (double.IsInfinity(end)) return now;
            double rest = Math.Ceiling((end + Phase) / HalfPeriod) * HalfPeriod - Phase;
            if (now < rest) return now;
            // The same stop in the first round, for a line that ended before the clock began.
            double round = HalfPeriod * 2;
            return rest >= 0 ? rest : rest + Math.Ceiling(-rest / round) * round;
        }

        public VehicleState CreateVehicle() => new VehicleState
        {
            DefId = "service_" + From.Mode.ToLowerInvariant(), SeedKey = Key, Locked = true
        };

        /// <summary>How fast it goes at a time, from 0 (at a stop) to 1 (its cruising speed).</summary>
        public float Pace(double elapsed)
        {
            if (IsBus) return Math.Min(1f, Math.Abs(Pose(elapsed).Speed) / BusRun.Cruise);
            float t = (float)((elapsed + Phase) % (HalfPeriod * 2) % HalfPeriod);
            return Math.Clamp(Math.Min(t - 8, HalfPeriod - t) / 4, 0, 1);
        }

        // Keep the eight-second layover and the four-second speed ramps in sync
        // with the departure spacing check in tools/geography/coast/routes.py. Buses follow a plan of their own (BusRun).
        public Vec3 Locate(double elapsed, VehicleState vehicle)
        {
            if (IsBus) return Stand(Pose(elapsed), vehicle);
            double clock = (elapsed + Phase) % (HalfPeriod * 2);
            bool back = clock >= HalfPeriod;
            float t = (float)(clock % HalfPeriod);
            float run = Math.Max(0, t - 8), left = HalfPeriod - t;
            float s = run < 4 ? run * run / 8 : left < 4 ? HalfPeriod - 12 - left * left / 8 : run - 2;
            float metres = Length * (s / (HalfPeriod - 12));
            if (back) metres = Length - metres;
            var heading = Along(metres + 3) - Along(metres - 3);
            if (From.Mode == "Air" || From.Mode == "Ferry") heading.Y = 0;
            float yaw = (float)(Math.Atan2(heading.X, heading.Z) * 180 / Math.PI);
            // Railcars have a cab at both ends. Other vehicles turn during the layover.
            if (From.Mode != "Rail") yaw += (back ? 180 : 0) - 180 * (1 - Math.Clamp((t - 1) / 6, 0, 1));
            vehicle.Position = Along(metres);
            vehicle.Yaw = yaw;
            return heading.Normalized;
        }
    }

    public sealed partial class BasinWorld
    {
        private readonly List<TransitLine> _lines = new List<TransitLine>();
        public IReadOnlyList<TransitLine> Lines => _lines;

        private void PlanLines()
        {
            void Connect(int i, int j, int seconds, int phase, int[] edges)
            {
                var path = new Vec3[edges.Length + 1];
                var widths = new int[edges.Length];
                for (int k = 0; k < edges.Length; k++)
                {
                    var edge = _coast.Roads[Math.Abs(edges[k]) - 1];
                    Vec3 a = edges[k] > 0 ? edge.A : edge.B, b = edges[k] > 0 ? edge.B : edge.A;
                    if (k > 0 && !path[k].Equals(a)) throw new InvalidOperationException("Disconnected service " + i + "/" + j);
                    path[k] = a;
                    path[k + 1] = b;
                    widths[k] = edge.Width;
                }
                _lines.Add(new TransitLine(this, i, j, seconds, phase, path, widths));
            }
            if (HasHillside) HillsideLines(Connect);
            else if (HasNorthbridge) NorthbridgeLines(Connect);
            else CoastalLines(Connect);

            // Berths at the ends of the cargo decks. Keep south of the headland.
            Vec3 Berth(int i) => _stops[i].Position - new Vec3(0, 0, 53);
            _lines.Add(new TransitLine(this, 20, 21, 1200, 1860, new[]
            {
                Berth(20), new Vec3(2160, 0, 2390), new Vec3(2496, 0, 2360), new Vec3(3060, 0, 1850),
                new Vec3(4950, 0, 1430), new Vec3(5520, 0, 875), new Vec3(6450, 0, 820),
                new Vec3(6960, 0, 1380), Berth(21)
            }));
            Vec3 Pad(TransitStop stop)
            {
                var d = stop.Approach - stop.Position;
                d.Y = 0;
                return stop.Position - d.Normalized * 8 + new Vec3(0, .06f, 0);
            }
            _lines.Add(new TransitLine(this, 22, 23, 180, 3, new[] { Pad(_stops[22]), Pad(_stops[23]) }));
        }
    }
}
