using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // The strips of asphalt from the street to the buildings. They are planned from the middle of a front, and who stands or
    // meets there is reckoned from that; but the doors are beside the stairs, so the asphalt is laid to one of those.
    public sealed partial class BasinWorld
    {
        /// <summary>
        /// Lays the way in of every city building of a chunk (<see cref="RoadPath.Laid"/>): to the door nearest the middle that has
        /// no tree or lamp in the way, and nowhere at all where slabs lead through a front garden to the doors already.
        /// </summary>
        private void LayWaysIn(ChunkContent c)
        {
            foreach (RoadPath way in c.Streets)
            {
                if (way.StreetClass != "entrance" || way.Points.Count != 2) continue;
                Vec3 from = way.Points[0], to = way.Points[1];
                PropPlacement house = c.Blocks.Find(b => Vec3.DistanceXZ(b.Position + WorldGenerator.Rotate(new Vec3(0f, 0f, b.Size.Z * 0.5f), b.Yaw), from) < 1.1f);
                if (house == null || !BuildingPlans.IsCityBlock(house.Kind)) continue;
                List<float> doors = BuildingPlans.FrontOf(house).Doors;
                if (house.Paths != null && doors.Exists(door => FrontPaths.Leads(house.Paths.At(door))))
                {
                    way.Laid = new List<Vec3>();
                    continue;
                }
                Vec3 along = WorldGenerator.Rotate(new Vec3(1f, 0f, 0f), house.Yaw);
                float best = float.MaxValue;
                foreach (float door in doors)
                {
                    Vec3 a = from + along * door, b = to + along * door;
                    // A street that runs askew is not met by a parallel way: that one keeps its end.
                    if (!OnCarriageway(b)) b = to;
                    float worth = Math.Abs(door) + (Obstructed(c, a, b, way.Width * 0.5f + 0.35f) ? 100f : 0f);
                    if (worth >= best) continue;
                    best = worth;
                    way.Laid = Math.Abs(door) < 0.3f ? null : new List<Vec3> { G(a.X, a.Z), G(b.X, b.Z) };
                }
            }
        }

        private static bool Obstructed(ChunkContent c, Vec3 a, Vec3 b, float within)
        {
            foreach (var side in c.StreetSides)
                if (WorldLayout.DistanceToSegmentXZ(side.Point.X, side.Point.Z, a, b, out _) < within) return true;
            foreach (var lamp in c.TownLamps)
                if (WorldLayout.DistanceToSegmentXZ(lamp.Point.X, lamp.Point.Z, a, b, out _) < within) return true;
            return false;
        }

        private bool OnCarriageway(Vec3 p)
        {
            if (!(Lookup(_segIndex, SegCell, p.X, p.Z) is List<int> near)) return false;
            foreach (int i in near)
                if (!_segs[i].Rail && WorldLayout.DistanceToSegmentXZ(p.X, p.Z, _segs[i].A, _segs[i].B, out _) < _segs[i].Half) return true;
            return false;
        }
    }
}
