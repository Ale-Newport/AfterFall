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
        /// (<see cref="StreetSegment.Pavement"/>), or to the edge of a road without any. 0 where no road lies that way. The path to
        /// each street door is measured at that door, and along both its sides: a street seldom runs square to a house.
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
                house.Garden = Garden(near, front, outward);
                Vec3 along = WorldGenerator.Rotate(new Vec3(1f, 0f, 0f), house.Yaw);
                house.Paths = new FrontPaths();
                foreach (float door in BuildingPlans.FrontOf(house).Doors)
                {
                    float left = Garden(near, front + along * (door - FrontPaths.Width * 0.5f), outward), right = Garden(near, front + along * (door + FrontPaths.Width * 0.5f), outward);
                    house.Paths.Add(door, Math.Min(Garden(near, front + along * door, outward), Math.Min(left, right)));
                }
            }
        }

        private static float Garden(List<StreetSegment> near, Vec3 from, Vec3 outward)
        {
            // As far as the nearest paving is away, nothing lies in between: step on by that much until it is reached.
            float garden = 0f;
            while (garden < DeepestGarden)
            {
                float left = float.MaxValue;
                foreach (StreetSegment s in near) left = Math.Min(left, Beyond(s, from + outward * garden));
                if (left < 0.02f) return garden;
                garden += left;
            }
            return 0f;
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

    /// <summary>The slabs through a front garden, a path to each street door: from its step to where the pavement begins.</summary>
    public sealed class FrontPaths
    {
        public const float Width = 1.14f, Slab = 0.585f;

        // The first slab lies clear of the step, and one every so often.
        private const float First = 0.9075f, Every = 0.6f;

        // The painted slabs of a sidewalk run out over about so many metres beyond its edge (StreetEdge.Rim): the path ends where they begin to show.
        private const float Runout = 0.35f;

        // A house further back than this turns its front to no street: a path straight on would end in the grass.
        private const float Longest = 16f;

        private readonly List<(float Door, float Length)> _paths = new List<(float Door, float Length)>(2);

        public void Add(float door, float length) => _paths.Add((door, length));

        /// <summary>Metres from the front to the pavement at a door, over the whole width of a path; 0 where there is none.</summary>
        public float At(float door)
        {
            foreach ((float Door, float Length) p in _paths)
                if (Math.Abs(p.Door - door) < 0.3f) return p.Length;
            return 0f;
        }

        /// <summary>Whether a path this long leads from the street to its door, on slabs or, where not even one fits, from the step right on to the pavement.</summary>
        public static bool Leads(float path) => path > 0f && path <= Longest;

        /// <summary>
        /// Where slab number <paramref name="i"/> of a path of so many metres begins and ends, false after the last. The last one
        /// is cut off where the pavement begins to show; where not even one fits whole, the step meets the pavement without any.
        /// </summary>
        public static bool SlabAt(float path, int i, out float from, out float to)
        {
            from = First + i * Every;
            float end = path - Runout;
            to = Math.Min(from + Slab, end);
            return path <= Longest && end >= First + Slab && from < end - 0.12f;
        }
    }
}
