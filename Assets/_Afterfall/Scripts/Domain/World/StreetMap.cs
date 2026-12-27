using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Doors and walls of the streets near a point, read from the chunks already made: where someone on foot can run and
    /// what stands in the way, without a NavMesh. It never makes a chunk; an area not loaded has no doors, walls or posts.
    /// </summary>
    public sealed class StreetMap
    {
        /// <summary>A building's entrance: the step in front of the door, and the pavement where its path meets the road.</summary>
        public readonly struct Door
        {
            public readonly Vec3 Step, Kerb;

            internal Door(Vec3 step, Vec3 kerb)
            {
                Step = step;
                Kerb = kerb;
            }
        }

        private readonly struct Wall
        {
            private readonly float _x, _z, _halfW, _halfD, _sin, _cos, _reach;

            public Wall(PropPlacement block)
            {
                BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(block);
                Vec3 at = BuildingPlans.CityOrigin(block, shape);
                double yaw = block.Yaw * Math.PI / 180;
                _x = at.X;
                _z = at.Z;
                // Someone may brush a corner, not walk through it.
                _halfW = shape.Width * .5f - .25f;
                _halfD = shape.Depth * .5f - .25f;
                _sin = (float)Math.Sin(yaw);
                _cos = (float)Math.Cos(yaw);
                _reach = (float)Math.Sqrt(_halfW * _halfW + _halfD * _halfD);
            }

            public bool Holds(Vec3 p, float margin)
            {
                float dx = p.X - _x, dz = p.Z - _z;
                return Math.Abs(dx * _cos - dz * _sin) < _halfW + margin && Math.Abs(dx * _sin + dz * _cos) < _halfD + margin;
            }

            /// <summary>Whether the segment enters the footprint (clipped against its two pairs of sides).</summary>
            public bool Cuts(Vec3 a, Vec3 b)
            {
                // Most walls are nowhere near: compare with the box around the segment first.
                if (_x + _reach < Math.Min(a.X, b.X) || _x - _reach > Math.Max(a.X, b.X) ||
                    _z + _reach < Math.Min(a.Z, b.Z) || _z - _reach > Math.Max(a.Z, b.Z)) return false;
                float ax = a.X - _x, az = a.Z - _z, bx = b.X - _x, bz = b.Z - _z;
                float u0 = ax * _cos - az * _sin, v0 = ax * _sin + az * _cos;
                float u1 = bx * _cos - bz * _sin, v1 = bx * _sin + bz * _cos;
                float from = 0, to = 1;
                return Clip(u0, u1 - u0, _halfW, ref from, ref to) && Clip(v0, v1 - v0, _halfD, ref from, ref to) && from < to;
            }

            private static bool Clip(float start, float delta, float half, ref float from, ref float to)
            {
                if (Math.Abs(delta) < 1e-5f) return Math.Abs(start) < half;
                float t0 = (-half - start) / delta, t1 = (half - start) / delta;
                if (t0 > t1) (t0, t1) = (t1, t0);
                from = Math.Max(from, t0);
                to = Math.Min(to, t1);
                return from < to;
            }
        }

        private sealed class Sector
        {
            public readonly List<Door> Doors = new List<Door>();
            public readonly List<Wall> Walls = new List<Wall>();
            public readonly List<Vec3> Posts = new List<Vec3>();
        }

        private const int Kept = 16;

        /// <summary>A block may reach this far out of the chunk that holds its centre.</summary>
        private const float Overhang = 40f;

        /// <summary>And a lamp post this far out of the chunk that holds the middle of its street.</summary>
        private const float PostOverhang = 64f;

        private readonly WorldLayout _layout;
        private readonly Dictionary<long, Sector> _sectors = new Dictionary<long, Sector>();

        public StreetMap(WorldLayout layout)
        {
            _layout = layout;
        }

        private Sector At(int x, int z)
        {
            long key = ChunkContent.ChunkKey(x, z);
            if (_sectors.TryGetValue(key, out Sector s)) return s;
            ChunkContent c = _layout.GetChunk(x, z);
            if (c == null) return null;
            s = new Sector();
            foreach (PropPlacement b in c.Blocks)
                if (BuildingPlans.IsCityBlock(b.Kind)) s.Walls.Add(new Wall(b));
            foreach (RoadPath path in c.Streets)
            {
                if (path.StreetClass != "entrance" || path.Points.Count < 2) continue;
                Vec3 step = path.Points[0], road = path.Points[path.Points.Count - 1];
                // The path ends on the middle of the road: the pavement is past half of the widest avenue.
                float length = Vec3.DistanceXZ(step, road);
                if (length < 1.5f) continue;
                Vec3 kerb = Vec3.Lerp(road, step, Math.Min(.6f, 6.2f / length));
                PropPlacement house = Behind(c, step);
                if (house == null)
                {
                    s.Doors.Add(new Door(step, kerb));
                    continue;
                }
                // The path leaves from the middle of the front, but the doors are where the building has them: beside each stair.
                double yaw = house.Yaw * Math.PI / 180;
                var along = new Vec3((float)Math.Cos(yaw), 0f, (float)-Math.Sin(yaw));
                foreach (float door in BuildingPlans.FrontOf(house).Doors) s.Doors.Add(new Door(step + along * door, kerb + along * door));
            }
            foreach ((Vec3 point, float _) in c.TownLamps) s.Posts.Add(point);
            foreach ((Vec3 point, float _, ChunkContent.Kerb _) in c.StreetSides) s.Posts.Add(point);
            if (_sectors.Count >= Kept) _sectors.Clear();
            _sectors[key] = s;
            return s;
        }

        /// <summary>The city building whose front has its middle at a point, or null.</summary>
        private static PropPlacement Behind(ChunkContent c, Vec3 middle)
        {
            foreach (PropPlacement b in c.Blocks)
            {
                float reach = b.Size.Z * .5f + .3f;
                if (Math.Abs(b.Position.X - middle.X) > reach || Math.Abs(b.Position.Z - middle.Z) > reach || !BuildingPlans.IsCityBlock(b.Kind)) continue;
                double yaw = b.Yaw * Math.PI / 180;
                var front = new Vec3(b.Position.X + (float)Math.Sin(yaw) * b.Size.Z * .5f, 0f, b.Position.Z + (float)Math.Cos(yaw) * b.Size.Z * .5f);
                if (Vec3.DistanceXZ(front, middle) < .2f) return b;
            }
            return null;
        }

        /// <summary>
        /// Whether a lamp, a tree, a signal of the central junction or anything else of the pavement stands in the strip that begins at
        /// <paramref name="from"/> and runs along <paramref name="way"/> (of length 1), from <paramref name="back"/> metres behind it to
        /// <paramref name="ahead"/> metres on, and as far to each side as <paramref name="aside"/>. The signals of the other junctions
        /// belong to the traffic (<see cref="StreetTraffic.District.Posts"/>).
        /// </summary>
        public bool PostIn(Vec3 from, Vec3 way, float back, float ahead, float aside)
        {
            int x0 = WorldLayout.ChunkOf(from.X - PostOverhang), x1 = WorldLayout.ChunkOf(from.X + PostOverhang);
            int z0 = WorldLayout.ChunkOf(from.Z - PostOverhang), z1 = WorldLayout.ChunkOf(from.Z + PostOverhang);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Sector s = At(x, z);
                    if (s == null) continue;
                    foreach (Vec3 post in s.Posts)
                        if (InStrip(post, from, way, back, ahead, aside)) return true;
                }
            return false;
        }

        /// <summary>Whether a point lies in such a strip.</summary>
        public static bool InStrip(Vec3 point, Vec3 from, Vec3 way, float back, float ahead, float aside)
        {
            float dx = point.X - from.X, dz = point.Z - from.Z, on = dx * way.X + dz * way.Z;
            return on > -back && on < ahead && Math.Abs(dx * way.Z - dz * way.X) < aside;
        }

        /// <summary>Adds every entrance within <paramref name="radius"/> of a point.</summary>
        public void DoorsNear(Vec3 at, float radius, List<Door> into)
        {
            int x0 = WorldLayout.ChunkOf(at.X - radius), x1 = WorldLayout.ChunkOf(at.X + radius);
            int z0 = WorldLayout.ChunkOf(at.Z - radius), z1 = WorldLayout.ChunkOf(at.Z + radius);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Sector s = At(x, z);
                    if (s == null) continue;
                    foreach (Door d in s.Doors)
                        if (Vec3.DistanceXZ(d.Step, at) <= radius) into.Add(d);
                }
        }

        /// <summary>Whether a straight run from <paramref name="a"/> to <paramref name="b"/> goes through a building.</summary>
        public bool Blocked(Vec3 a, Vec3 b)
        {
            int x0 = WorldLayout.ChunkOf(Math.Min(a.X, b.X) - Overhang), x1 = WorldLayout.ChunkOf(Math.Max(a.X, b.X) + Overhang);
            int z0 = WorldLayout.ChunkOf(Math.Min(a.Z, b.Z) - Overhang), z1 = WorldLayout.ChunkOf(Math.Max(a.Z, b.Z) + Overhang);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Sector s = At(x, z);
                    if (s == null) continue;
                    foreach (Wall w in s.Walls)
                        if (w.Cuts(a, b)) return true;
                }
            return false;
        }

        /// <summary>Whether a point is inside a building or within <paramref name="margin"/> of its walls.</summary>
        public bool Inside(Vec3 p, float margin = 0f)
        {
            int x0 = WorldLayout.ChunkOf(p.X - Overhang), x1 = WorldLayout.ChunkOf(p.X + Overhang);
            int z0 = WorldLayout.ChunkOf(p.Z - Overhang), z1 = WorldLayout.ChunkOf(p.Z + Overhang);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Sector s = At(x, z);
                    if (s == null) continue;
                    foreach (Wall w in s.Walls)
                        if (w.Holds(p, margin)) return true;
                }
            return false;
        }
    }
}
