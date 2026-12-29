using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // Where the service buses turn round and stand at the ends of their lines. Decided for all of them together, so that no two
    // lines share a place at the kerb.
    public sealed partial class BasinWorld
    {
        // They follow from the survey alone, which every world of the same content shares.
        private static readonly Dictionary<CoastSurvey, Dictionary<string, BusRun>> BusRuns = new Dictionary<CoastSurvey, Dictionary<string, BusRun>>();

        private readonly Dictionary<float, BusRun.Shape> _busTurns = new Dictionary<float, BusRun.Shape>();
        private readonly List<Vec3> _busSweeps = new List<Vec3>();
        private StreetTraffic.District[] _busCrossings;

        internal BusRun PlanBus(TransitLine line)
        {
            lock (BusRuns)
            {
                if (!BusRuns.TryGetValue(_coast, out Dictionary<string, BusRun> runs)) BusRuns[_coast] = runs = PlanBuses();
                return runs[line.Key];
            }
        }

        private Dictionary<string, BusRun> PlanBuses()
        {
            _busCrossings = HasHillside ? StreetTraffic.Crossings(this) : null;
            var runs = new Dictionary<string, BusRun>();
            var taken = new List<Vec3>();
            _busSweeps.Clear();
            foreach (TransitLine line in _lines)
            {
                if (!line.IsBus) continue;
                BusRun.Road road = RoadOf(line);
                BusRun.End from = EndOf(road.Back(), line.From, line.Trimmed(true), taken), to = EndOf(road, line.To, line.Trimmed(false), taken);
                runs[line.Key] = new BusRun(road, from, to, line.Period, line.Phase, _busCrossings);
            }
            _busCrossings = null;
            return runs;
        }

        /// <summary>The road under a line, and up to so many metres (m) of the same road beyond each end, to turn round on.</summary>
        private BusRun.Road RoadOf(TransitLine line)
        {
            const float beyond = 34f;
            var points = new List<Vec3>(line.Way);
            var halves = new List<float>();
            foreach (int width in line.Widths) halves.Add(width * .5f);
            int before = 0;
            for (int end = 0; end < 2; end++)
            {
                // The big junction is no place to turn.
                if (line.Trimmed(end == 0)) continue;
                float gone = 0f;
                while (gone < beyond)
                {
                    int last = end == 0 ? 0 : points.Count - 1;
                    Vec3 here = points[last], from = points[end == 0 ? 1 : last - 1], way = (here - from).Normalized;
                    float straight = .8f, half = 0f;
                    Vec3 next = default;
                    foreach ((int width, Vec3 a, Vec3 b) in _coast.Roads)
                    {
                        if (width < 4 || width > 10) continue;
                        bool starts = Vec3.DistanceXZ(a, here) < .05f;
                        if (!starts && Vec3.DistanceXZ(b, here) >= .05f) continue;
                        Vec3 to = starts ? b : a, on = (to - here).Normalized;
                        float turn = on.X * way.X + on.Z * way.Z;
                        if (turn <= straight) continue;
                        straight = turn;
                        next = to;
                        half = width * .5f;
                    }
                    if (half <= 0f) break;
                    gone += Vec3.DistanceXZ(here, next);
                    if (end == 0)
                    {
                        points.Insert(0, next);
                        halves.Insert(0, half);
                        before++;
                    }
                    else
                    {
                        points.Add(next);
                        halves.Add(half);
                    }
                }
            }
            return new BusRun.Road(points, halves, before, before + line.Way.Count - 1);
        }

        /// <summary>
        /// The best place for a line to end on a road that is followed towards the stop: near it, where there is room for the
        /// turn, off the crossings, and not where the bus of an earlier line stands. The bus always stands on the side of the stop.
        /// </summary>
        private BusRun.End EndOf(BusRun.Road road, TransitStop stop, bool trimmed, List<Vec3> taken)
        {
            Vec3 end = road.At(road.Last);
            var near = new List<(int Width, Vec3 A, Vec3 B)>();
            foreach (var edge in _coast.Roads)
                if (edge.Width >= 4 && edge.Width <= 10 && WorldLayout.DistanceToSegmentXZ(end.X, end.Z, edge.A, edge.B, out _) < 60f) near.Add(edge);
            float Off(Vec3 p)
            {
                float edge = 4f;
                foreach ((int width, Vec3 a, Vec3 b) in near) edge = Math.Min(edge, WorldLayout.DistanceToSegmentXZ(p.X, p.Z, a, b, out _) - width * .5f);
                return Math.Max(0f, edge);
            }

            var best = default(BusRun.End);
            float least = float.MaxValue;
            Vec3 swept = default;
            // Off the zebras of the big junction, too.
            float far = trimmed ? road.Last - 8f : Math.Min(road.Length - 1f, road.Last + 30f);
            for (int i = 0; ; i++)
            {
                // Every two metres, standing before it turns and after.
                float at = Math.Max(24f, road.Last - 46f) + 2f * (i / 2);
                if (at > far) break;
                Vec3 here = road.At(at), ahead = road.Way(at, 5f), side = new Vec3(ahead.Z, 0f, -ahead.X);
                float half = road.Half(at), kerb = BusRun.KerbOf(half), yaw = BusRun.YawOf(ahead);
                if (!_busTurns.TryGetValue(half, out BusRun.Shape turn))
                    _busTurns[half] = turn = BusRun.Shape.Best(BusRun.LaneOf(half) + kerb, half - kerb, half + kerb);
                var place = new BusRun.End
                {
                    TurnsFirst = i % 2 == 1, Turn = turn, BeginAt = at, Begin = here + side * kerb, BeginYaw = yaw, ExitYaw = yaw - 180f, ExitAt = at + turn.Last.Z
                };
                place.Exit = place.Begin + side * turn.Last.X + ahead * turn.Last.Z;
                if (!place.TurnsFirst)
                {
                    place.Stand = place.Begin;
                    place.StandYaw = yaw;
                    place.StandAt = at;
                }
                else
                {
                    // Back to the stop, and up to the kerb on that side.
                    place.StandAt = Math.Min(place.ExitAt - 15f, road.Last + 2.6f);
                    if (place.StandAt < 12f) continue;
                    Vec3 back = road.Way(place.StandAt, 4f) * -1f;
                    place.Stand = road.At(place.StandAt) + new Vec3(back.Z, 0f, -back.X) * BusRun.KerbOf(road.Half(place.StandAt));
                    place.StandYaw = BusRun.YawOf(back);
                }

                // The front door belongs where the path from the stop comes out.
                Vec3 door = place.Stand + BusRun.Along(place.StandYaw) * BusRun.Door;
                float away = Vec3.DistanceXZ(place.Stand, stop.Position);
                float cost = .12f * Vec3.DistanceXZ(door, end) + .5f * Math.Max(0f, away - 32f) + (away > 43f ? 30f : 0f) + Crooked(road, at) + Crooked(road, place.StandAt);
                // In a narrow street nobody gets past it.
                if (road.Half(place.StandAt) < 3.4f) cost += 8f;
                // Its doors are on the right: so is the stop.
                Vec3 along = BusRun.Along(place.StandYaw), to = stop.Position - place.Stand;
                if (to.X * along.Z - to.Z * along.X < 0f) cost += 14f;
                // And there is a pavement, not the mouth of a side street.
                Vec3 kerbSide = place.Stand + new Vec3(along.Z, 0f, -along.X) * (BusRun.HalfWidth + .9f);
                for (int k = -1; k <= 1; k++)
                    if (Off(kerbSide + along * (4f * k)) <= 0f) cost += 4f;
                float over = 0f;
                for (int k = 0; k < turn.At.Count; k += 3)
                {
                    Vec3 middle = place.Begin + side * turn.At[k].X + ahead * turn.At[k].Z, nose = BusRun.Along(yaw - turn.Left[k]);
                    Vec3 flank = new Vec3(nose.Z, 0f, -nose.X) * BusRun.HalfWidth;
                    nose *= BusRun.HalfLength;
                    over = Math.Max(over, Math.Max(Math.Max(Off(middle + nose + flank), Off(middle + nose - flank)),
                        Math.Max(Off(middle - nose + flank), Off(middle - nose - flank))));
                }
                cost += 4f * Math.Max(0f, over - .25f);
                // Clear of the buses of other lines that stand here, and none of them where another turns.
                Vec3 sweeps = place.Begin + side * (turn.Last.X * .5f) + ahead * (turn.Last.Z * .5f + 1f);
                foreach (Vec3 other in taken)
                {
                    if (Vec3.DistanceXZ(other, place.Stand) < 9f) cost += 40f;
                    cost += 1.2f * Math.Max(0f, 9f - Vec3.DistanceXZ(other, sweeps));
                }
                foreach (Vec3 other in _busSweeps) cost += 1.2f * Math.Max(0f, 9f - Vec3.DistanceXZ(other, place.Stand));
                if (_busCrossings != null)
                    foreach (StreetTraffic.District area in _busCrossings)
                    {
                        if (Vec3.DistanceXZ(area.Nodes[0], here) > 60f) continue;
                        if (area.BlockedBy(here + ahead * (turn.Last.Z * .5f), 5f)) cost += 2f;
                        if (area.BlockedBy(place.Stand, 1.5f)) cost += 2f;
                        // Nor where others wait at a red light and cannot get out of the way.
                        foreach (StreetTraffic.Signal head in area.Heads)
                            for (float queue = 3f; queue < 13f; queue += 7f)
                                if (Vec3.DistanceXZ(head.Bar - BusRun.Along(head.Heading) * queue, sweeps) < 8f) cost += 1f;
                    }
                if (cost >= least) continue;
                least = cost;
                best = place;
                swept = sweeps;
            }
            taken.Add(best.Stand);
            _busSweeps.Add(swept);
            return best;
        }

        // What it costs to stand or turn in a bend.
        private static float Crooked(BusRun.Road road, float at) =>
            .04f * Math.Abs(BusRun.Bend(BusRun.YawOf(road.Way(at - 6f, 3f)), BusRun.YawOf(road.Way(at + 3f, 3f))));
    }
}
