using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // The ground between a detached house and its street.
    public sealed partial class BasinWorld
    {
        // No street within this many metres of the front: the house has no path to one.
        private const float DeepestGarden = 60f;

        /// <summary>
        /// Measures the front gardens of the detached houses among a chunk's blocks, from number <paramref name="first"/> on: from
        /// the middle of the front straight on to where the paving of the first of <paramref name="roads"/> begins
        /// (<see cref="StreetSegment.Pavement"/>), or to the edge of a road without any. 0 where no road lies that way.
        /// </summary>
        private static void LayGardens(ChunkContent c, int first, IEnumerable<RoadPath> roads)
        {
            List<PropPlacement> houses = c.Blocks.Skip(first).Where(b => b.Kind == "city_semi").ToList();
            if (houses.Count == 0) return;
            List<StreetSegment> all = Carriageways(houses, roads);
            var near = new List<StreetSegment>();
            foreach (PropPlacement house in houses)
            {
                Vec3 outward = WorldGenerator.Rotate(new Vec3(0f, 0f, 1f), house.Yaw), front = house.Position + outward * (house.Size.Z * 0.5f);
                near.Clear();
                foreach (StreetSegment s in all)
                    if (Beyond(s, front) < DeepestGarden) near.Add(s);
                // As far as the nearest paving is away, nothing lies in between: step on by that much until it is reached.
                float garden = 0f, left = float.MaxValue;
                while (garden < DeepestGarden)
                {
                    left = float.MaxValue;
                    foreach (StreetSegment s in near) left = Math.Min(left, Beyond(s, front + outward * garden));
                    if (left < 0.02f) break;
                    garden += left;
                }
                house.Garden = left < 0.02f ? garden : 0f;
            }
        }

        private static float Beyond(in StreetSegment s, Vec3 p) => s.Edge(p.X, p.Z) - s.Pavement;

        // The stretches of the roads for vehicles that a front garden of these houses could reach.
        private static List<StreetSegment> Carriageways(List<PropPlacement> houses, IEnumerable<RoadPath> roads)
        {
            float x0 = houses.Min(b => b.Position.X), x1 = houses.Max(b => b.Position.X), z0 = houses.Min(b => b.Position.Z), z1 = houses.Max(b => b.Position.Z);
            var found = new List<StreetSegment>();
            foreach (RoadPath road in roads)
            {
                if (road.Rail || road.FootOnly) continue;
                float reach = road.Width * 0.5f + DeepestGarden + 30f;
                for (int i = 1; i < road.Points.Count; i++)
                {
                    Vec3 a = road.Points[i - 1], b = road.Points[i];
                    if (Math.Max(a.X, b.X) > x0 - reach && Math.Min(a.X, b.X) < x1 + reach && Math.Max(a.Z, b.Z) > z0 - reach && Math.Min(a.Z, b.Z) < z1 + reach)
                        found.Add(new StreetSegment(road, a, b));
                }
            }
            return found;
        }
    }
}
