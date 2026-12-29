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
        /// <summary>
        /// A building's street door: where one stands to open it, and the pavement where its path meets the road. The leaf swings
        /// out over the doorstep, so people stand beside its handle, and those who want in after them wait behind one another.
        /// </summary>
        public readonly struct Door
        {
            /// <summary>How many can wait before a door without standing in each other.</summary>
            public const int Places = 9;

            /// <summary>Where the first of them stands: so far toward the handle from the middle of the doorway, and so far out from the wall.</summary>
            public const float Aside = .6f, Out = .8f;
            private const float Apart = .78f, OtherSide = .05f, Beside = .85f;

            /// <summary>No more than so many stand behind one another; and whoever is this far to the side of a doorway and out from the wall may be there for it.</summary>
            private const int Rows = 5;
            internal const float Wide = 4.4f, Deep = 6.8f;

            public readonly Vec3 Step, Kerb;

            /// <summary>The middle of the doorway on the face of the wall, at the height the building stands on, and the way it looks (degrees).</summary>
            public readonly Vec3 Middle;
            public readonly float Yaw;

            /// <summary>The key of the door itself once its building is made (<see cref="WorldState.StructureAtKey"/>), "" where the house has none.</summary>
            public readonly string Key;

            /// <summary>It is the door of a shop or a public building.</summary>
            public readonly bool Shop;

            /// <summary>Where its building stands.</summary>
            public readonly Vec3 House;

            /// <summary>How far along the front from the door the nearest window of a shop or a café has its middle; 0 where there is none to look into.</summary>
            public readonly float Window;

            /// <summary>The entrance of a house that is no city block: there is only its path.</summary>
            internal Door(Vec3 step, Vec3 kerb)
            {
                Step = Middle = House = step;
                Kerb = kerb;
                Yaw = (float)(Math.Atan2(kerb.X - step.X, kerb.Z - step.Z) * 180 / Math.PI);
                Key = "";
                Shop = false;
                Window = 0f;
            }

            public Door(Vec3 middle, Vec3 kerb, float yaw, string key, bool shop, Vec3 house, float window)
            {
                Middle = middle;
                Kerb = kerb;
                Yaw = yaw;
                Key = key;
                Shop = shop;
                House = house;
                Window = window;
                Step = middle + WorldGenerator.Rotate(new Vec3(Aside, 0f, Out), yaw);
            }

            /// <summary>A real street door hangs there, or is drawn there.</summary>
            public bool Real => Key.Length > 0;

            /// <summary>
            /// Where the next one waits when <paramref name="before"/> others are on their way to this door already: behind one another
            /// as far as the pavement goes, and then beside them.
            /// </summary>
            public Vec3 Place(int before)
            {
                if (!Real) return Step;
                before = Math.Max(0, Math.Min(Places - 1, before));
                // Never out into the road.
                int rows = Math.Min(Rows, Math.Max(2, 1 + (int)((Vec3.DistanceXZ(Middle, Kerb) - Out) / Apart))), row = before % rows;
                return Middle + WorldGenerator.Rotate(new Vec3((row % 2 == 0 ? Aside : OtherSide) + before / rows * Beside, 0f, Out + Apart * row), Yaw);
            }

            /// <summary>A point as somebody in the doorway sees it who looks out: how far to the handle's side, and how far out from the wall.</summary>
            public Vec3 Local(Vec3 at) => WorldGenerator.Rotate(new Vec3(at.X - Middle.X, 0f, at.Z - Middle.Z), -Yaw);

            /// <summary>The place of such a point.</summary>
            public Vec3 At(float aside, float outward) => Middle + WorldGenerator.Rotate(new Vec3(aside, 0f, outward), Yaw);

            public bool Same(Door other) => Vec3.DistanceXZ(Middle, other.Middle) < .3f;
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
                Vec3 along = WorldGenerator.Rotate(new Vec3(1f, 0f, 0f), house.Yaw);
                Vec3 wall = house.Position + WorldGenerator.Rotate(new Vec3(0f, 0f, house.Size.Z * .5f), house.Yaw);
                StreetFront front = BuildingPlans.FrontOf(house);
                List<float> doors = front.Doors;
                string plan = BuildingPlans.CityBlockPlanId(house);
                for (int i = 0; i < doors.Count; i++)
                    s.Doors.Add(new Door(wall + along * doors[i], kerb + along * doors[i], house.Yaw, FrontDoors.KeyOf(plan, i, doors.Count), FrontDoors.OfAShop(house), house.Position, front.ShownBeside(doors[i])));
            }
            foreach ((Vec3 point, float _) in c.TownLamps) s.Posts.Add(point);
            foreach ((Vec3 point, float _, ChunkContent.Kerb _) in c.StreetSides) s.Posts.Add(point);
            if (_sectors.Count >= Kept) _sectors.Clear();
            _sectors[key] = s;
            return s;
        }

        /// <summary>The city building whose front has its middle at a point, or a step before it, or null.</summary>
        private static PropPlacement Behind(ChunkContent c, Vec3 middle)
        {
            foreach (PropPlacement b in c.Blocks)
            {
                float reach = b.Size.Z * .5f + 1.3f;
                if (Math.Abs(b.Position.X - middle.X) > reach || Math.Abs(b.Position.Z - middle.Z) > reach || !BuildingPlans.IsCityBlock(b.Kind)) continue;
                Vec3 from = WorldGenerator.Rotate(new Vec3(middle.X - b.Position.X, 0f, middle.Z - b.Position.Z), -b.Yaw);
                float before = from.Z - b.Size.Z * .5f;
                if (Math.Abs(from.X) < .2f && before > -.2f && before < 1.2f) return b;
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

        /// <summary>The door somebody at a point stands before, waits for or came out of; false where there is none.</summary>
        public bool DoorAt(Vec3 at, out Door door)
        {
            door = default;
            _near.Clear();
            DoorsNear(at, Door.Deep, _near);
            float best = float.MaxValue;
            foreach (Door d in _near)
            {
                float off;
                if (d.Real)
                {
                    // Whoever stands three doorsteps out is still straight before their own door.
                    Vec3 from = d.Local(at);
                    if (from.X < -1.6f || from.X > Door.Wide || from.Z < -1f || from.Z > Door.Deep) continue;
                    off = Math.Abs(from.X - Door.Aside) + from.Z * .2f;
                }
                else if ((off = Vec3.DistanceXZ(d.Step, at)) > 3f) continue;
                if (off >= best) continue;
                best = off;
                door = d;
            }
            return best < float.MaxValue;
        }

        private readonly List<Door> _near = new List<Door>();

        /// <summary>Adds every entrance within <paramref name="radius"/> of a point.</summary>
        public void DoorsNear(Vec3 at, float radius, List<Door> into)
        {
            // A door belongs to the chunk its house has its middle in, and the front of that may be beyond the border.
            float reach = radius + Overhang;
            int x0 = WorldLayout.ChunkOf(at.X - reach), x1 = WorldLayout.ChunkOf(at.X + reach);
            int z0 = WorldLayout.ChunkOf(at.Z - reach), z1 = WorldLayout.ChunkOf(at.Z + reach);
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
