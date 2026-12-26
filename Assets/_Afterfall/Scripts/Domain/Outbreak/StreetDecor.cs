using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>What a street of a district in trouble is strewn with.</summary>
    public enum DecorKind { Papers, PoliceTape, Luggage, BoardedWindow, Warning, BrokenGlass, Body, Wreck }

    /// <summary>One thing left in a street.</summary>
    public struct DecorPiece
    {
        public DecorKind Kind;
        public Vec3 At;

        /// <summary>Degrees; for a thing on a wall the way the wall faces.</summary>
        public float Yaw;
        public int Seed;

        /// <summary>Its number in the chunk, for a stable key.</summary>
        public int Spot;

        /// <summary>Papers the wind has swept against the wall behind them.</summary>
        public bool Drift;

        /// <summary>For a window: the building it is in, by its number in the chunk, and where along the front it is (<see cref="StreetFront.Bays"/>).</summary>
        public int Block;
        public float Along;
    }

    /// <summary>
    /// The traces the fall leaves in front of the houses, worked out from the chunk, the seed and the stage of the
    /// district and never saved: a district only ever gets more of them, and what lies there stays where it was. Reads
    /// only what never changes, so the street meshes can ask from a worker thread. Which things lie together is told by the
    /// stretch of street they are in (StreetDecor.Scenes.cs).
    /// </summary>
    public sealed partial class StreetDecor
    {
        /// <summary>The part of the spots along the houses that are taken once a stage is reached (about 1, 4, 8 and 12 things on 100 m of street).</summary>
        private static readonly float[] Share = { 0f, .07f, .28f, .57f, .85f };

        /// <summary>One spot on this many metres of frontage, and at most so many before one house.</summary>
        private const float SpotLength = 5.5f;
        private const int MostSpots = 16;

        /// <summary>Half of the widest avenue: past it the pavement begins.</summary>
        private const float RoadHalf = 5f;

        /// <summary>Kept free in front of a doorway, and around the place where people wait to cross.</summary>
        public const float DoorClear = 1.7f, CrossingClear = 3.2f;

        /// <summary>Half a street door, and how far from its middle the paint of a warning stays clear of its frame.</summary>
        private const float DoorHalf = .8f, WarningClear = 1.55f;

        /// <summary>As far out from a house as anything lies.</summary>
        private const float FarOut = 5f;

        private readonly int _seed;
        private readonly OutbreakTimeline _timeline;
        private readonly BasinWorld _basin;
        private readonly Dictionary<long, List<Vec3>> _crossings = new Dictionary<long, List<Vec3>>();

        public StreetDecor(WorldState world, OutbreakTimeline timeline, IReadOnlyList<StreetTraffic.District> crossings)
        {
            _seed = world.Seed;
            _timeline = timeline;
            _basin = world.Layout.Chunks as BasinWorld;
            foreach (StreetTraffic.District d in crossings)
                foreach (Vec3 p in new[] { d.A, d.B })
                {
                    long key = ChunkContent.ChunkKey(WorldLayout.ChunkOf(p.X), WorldLayout.ChunkOf(p.Z));
                    if (!_crossings.TryGetValue(key, out List<Vec3> list)) _crossings[key] = list = new List<Vec3>();
                    list.Add(p);
                }
        }

        /// <summary>Everything lying in a chunk's streets now, in a fixed order.</summary>
        public List<DecorPiece> For(ChunkContent c, double now) => Find(c, now, false);

        /// <summary>Only the burnt-out cars of it, which costs a fraction of the whole.</summary>
        public List<DecorPiece> Wrecks(ChunkContent c, double now) => Find(c, now, true);

        // Everything, or only what lies before one building.
        private List<DecorPiece> Find(ChunkContent c, double now, bool wrecks, int block = -1)
        {
            var pieces = new List<DecorPiece>();
            if (_basin == null || c.Blocks.Count == 0) return pieces;
            _crossings.TryGetValue(c.Key, out List<Vec3> crossings);
            var street = new Street(c, crossings);
            Dictionary<int, Stretch> stretches = Stretches(c);
            int lot = -1;
            foreach (RoadPath path in c.Streets)
            {
                if (path.StreetClass != "entrance" || path.Points.Count < 2) continue;
                lot++;
                Vec3 step = path.Points[0], road = path.Points[path.Points.Count - 1];
                DistrictStage stage = _timeline.StageAt(step, now);
                if (stage == DistrictStage.Calm || (wrecks && stage < DistrictStage.Fallen) || !FrontOf(c, step, out Front front) || (block >= 0 && front.Block != block)) continue;
                front.Room = Vec3.DistanceXZ(step, road) - RoadHalf;
                Fill(street, front, stretches[CellOf(c, step)], lot, step, stage, wrecks, pieces);
            }
            return pieces;
        }

        // The chunk being filled. A house's doors and windows are only worked out once something may lie before it.
        private sealed class Street
        {
            public readonly ChunkContent Chunk;
            public readonly List<Vec3> Crossings;
            private readonly StreetFront[] _grounds;

            public Street(ChunkContent chunk, List<Vec3> crossings)
            {
                Chunk = chunk;
                Crossings = crossings;
                _grounds = new StreetFront[chunk.Blocks.Count];
            }

            /// <summary>Off the road and the crossings, on this side of the chunk's edge, and in nobody's way.</summary>
            public bool Free(BasinWorld basin, Vec3 at, Lie lie) =>
                !basin.NearRoad(at.X, at.Z, lie.Across ? lie.Deep + .1f : lie.Size * .5f + .15f) && WorldLayout.ChunkOf(at.X) == Chunk.X && WorldLayout.ChunkOf(at.Z) == Chunk.Z &&
                Clear(this, at, lie);

            public StreetFront Ground(int block) => _grounds[block] ??= BuildingPlans.FrontOf(Chunk.Blocks[block]);
        }

        // The street side of one building: x runs along the wall, z out of it.
        private struct Front
        {
            public int Block;
            public Vec3 Origin;
            public float X, Z, Yaw, Room;
            public BuildingPlans.CityShape Shape;
            public string Kind;

            public Vec3 At(float x, float z)
            {
                z += Shape.Depth * .5f;
                return new Vec3(Origin.X + Z * x + X * z, Origin.Y, Origin.Z - X * x + Z * z);
            }
        }

        private static bool FrontOf(ChunkContent c, Vec3 step, out Front front)
        {
            front = default;
            for (int i = 0; i < c.Blocks.Count; i++)
            {
                PropPlacement b = c.Blocks[i];
                float reach = b.Size.Z * .5f + .3f;
                if (Math.Abs(b.Position.X - step.X) > reach || Math.Abs(b.Position.Z - step.Z) > reach || !BuildingPlans.IsCityBlock(b.Kind)) continue;
                double yaw = b.Yaw * Math.PI / 180;
                float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
                float dx = b.Position.X + fx * b.Size.Z * .5f - step.X, dz = b.Position.Z + fz * b.Size.Z * .5f - step.Z;
                if (dx * dx + dz * dz > .05f) continue;
                front.Block = i;
                front.Shape = BuildingPlans.ShapeOf(b);
                front.Origin = BuildingPlans.CityOrigin(b, front.Shape);
                front.X = fx;
                front.Z = fz;
                front.Yaw = b.Yaw;
                front.Kind = b.Kind;
                return true;
            }
            return false;
        }

        // A window of the ground floor, or the wall beside it.
        private static bool OnWall(Street street, Front front, float along, ref DecorPiece piece)
        {
            BuildingPlans.CityShape shape = front.Shape;
            // A shed or a church has no windows at this height.
            if (shape.Facade == "corrugated" || front.Kind == "city_church") return false;
            // Shop panels fill the ground floor of the bigger houses; there is no bare wall to write on.
            if (piece.Kind == DecorKind.Warning && shape.Floors >= 3 && !shape.PitchedRoof) piece.Kind = DecorKind.BoardedWindow;
            float start = -shape.Width * .5f + BuildingPlans.BayOffset(shape.Width);
            int bays = (int)((shape.Width + .01f) / BuildingPlans.CityBay), bay = (int)Math.Floor((along - start) / BuildingPlans.CityBay);
            if (bay < 0 || bay >= bays) return false;
            float x = start + (bay + .5f) * BuildingPlans.CityBay;
            StreetFront ground = street.Ground(front.Block);
            if (piece.Kind == DecorKind.Warning)
            {
                x += BuildingPlans.CityBay * .5f;
                foreach (float door in ground.Doors)
                    if (Math.Abs(door - x) < WarningClear) return false;
            }
            // Only the bays clear of the doors have a window to board up or break.
            else if (!ground.Bays.Exists(middle => Math.Abs(middle - x) < .1f)) return false;
            // In a block of flats a wall inside mostly takes the last one away, which only the finished plan knows.
            else if (front.Kind == "city_midrise" && ground.Trade == GroundTrade.None && x > ground.Bays[ground.Bays.Count - 1] - .1f) return false;
            // Nor round the corner.
            if (Math.Abs(x) > shape.Width * .5f - .8f) return false;
            piece.At = front.At(x, 0);
            piece.Yaw = front.Yaw;
            piece.Block = front.Block;
            piece.Along = x;
            return true;
        }

        // How a thing lies on the pavement.
        private struct Lie
        {
            /// <summary>How far it reaches along the street, whichever way it is turned, and towards the house.</summary>
            public float Size, Deep;

            /// <summary>Set up across the pavement instead of along it.</summary>
            public bool Across;

            /// <summary>Metres along the house it is drawn to one side, towards what it belongs to.</summary>
            public float Pull;

            /// <summary>Where between the house (0) and the kerb (1) it lies; below 0 anywhere.</summary>
            public float Out;

            /// <summary>Metres its middle stays out from the walls.</summary>
            public float Wall;

            /// <summary>Papers the wind has pressed against a house, in a long heap.</summary>
            public static readonly Lie Drift = new Lie { Size = .95f, Deep = .6f, Out = 0f, Wall = .3f };

            /// <summary>Tape from the house to the kerb, next to what it closes off on the <paramref name="side"/> (-1 or 1) it is drawn to.</summary>
            public static Lie Barrier(int side) => new Lie { Size = .25f, Deep = 1.65f, Across = true, Pull = side * 2.1f, Out = .5f, Wall = 1.65f };

            public static Lie Of(DecorKind kind)
            {
                float size = kind == DecorKind.Wreck ? 2.3f : kind == DecorKind.PoliceTape ? 1.65f : kind == DecorKind.Body ? 1.15f : kind == DecorKind.Luggage ? .95f : .6f;
                return new Lie { Size = size, Deep = kind == DecorKind.Wreck ? 1.4f : kind == DecorKind.PoliceTape ? .2f : size, Out = -1f, Wall = size * .6f };
            }
        }

        // In front of the house, off the road, the crossings and everyone's doorstep.
        private bool OnPavement(Street street, Front front, float along, DeterministicRandom rng, Lie lie, ref DecorPiece piece)
        {
            bool wreck = piece.Kind == DecorKind.Wreck, tape = piece.Kind == DecorKind.PoliceTape;
            float depth = Math.Max(.4f, Math.Min(FarOut, front.Room) - .8f);
            for (int i = 0; i < 10; i++)
            {
                // With a door or a lamp in the way it lies farther along, but not on top of what is at the next spot.
                float reach = Math.Max(1f, SpotLength * .5f - lie.Size), shift = i < 4 ? Math.Min(1f, reach) : reach;
                float x = along + Math.Max(-reach, Math.Min(reach, lie.Pull + rng.Range(-shift, shift))), z = rng.NextFloat();
                z = piece.Drift ? .4f + .1f * z : .8f + depth * (lie.Out < 0f || i > 6 ? z : Math.Max(0f, Math.Min(1f, lie.Out + .24f * (z - .5f))));
                Vec3 at = front.At(x, z);
                float turn = rng.Range(-14f, 14f);
                if (!street.Free(_basin, at, lie)) continue;
                piece.At = new Vec3(at.X, _basin.CoarseHeight(at.X, at.Z), at.Z);
                // Along the street, more or less; tape faces it, a drift lies along its wall, and loose papers down the pavement.
                piece.Yaw = tape || piece.Drift ? front.Yaw + (lie.Across ? 90 : 0) : piece.Kind == DecorKind.Papers ? front.Yaw + turn : front.Yaw + 90 + (wreck ? turn : turn * 6);
                return true;
            }
            return false;
        }

        private static bool Clear(Street street, Vec3 at, Lie lie)
        {
            ChunkContent c = street.Chunk;
            float size = lie.Size, deep = lie.Deep, round = Math.Max(size, deep), wall = lie.Wall;
            foreach (RoadPath path in c.Streets)
            {
                if (path.Points.Count < 2) continue;
                if (path.StreetClass == "entrance" || path.StreetClass == "footway")
                {
                    if (Vec3.DistanceXZ(path.Points[0], at) < DoorClear + round) return false;
                    if (WorldLayout.DistanceToSegmentXZ(at.X, at.Z, path.Points[0], path.Points[1], out _) < 1f + round * .5f) return false;
                }
            }
            if (street.Crossings != null)
                foreach (Vec3 p in street.Crossings)
                    if (Vec3.DistanceXZ(p, at) < CrossingClear + round) return false;
            foreach (var kerb in c.StreetSides)
            {
                bool stall = kerb.Detail == ChunkContent.Kerb.Books || kerb.Detail == ChunkContent.Kerb.Repairs || kerb.Detail == ChunkContent.Kerb.Grocer || kerb.Detail == ChunkContent.Kerb.Cloth;
                if (Vec3.DistanceXZ(kerb.Point, at) < (stall ? 2.4f : .8f) + round) return false;
            }
            foreach (var lamp in c.TownLamps)
                if (Vec3.DistanceXZ(lamp.Point, at) < .8f + round) return false;
            foreach (VehicleSeed v in c.Vehicles)
                if (Vec3.DistanceXZ(v.Position, at) < 2.8f + round) return false;
            for (int i = 0; i < c.Blocks.Count; i++)
            {
                PropPlacement b = c.Blocks[i];
                float reach = (b.Size.X + b.Size.Z) * .5f + DoorClear + round;
                if (Math.Abs(b.Position.X - at.X) > reach || Math.Abs(b.Position.Z - at.Z) > reach || !BuildingPlans.IsCityBlock(b.Kind)) continue;
                double yaw = b.Yaw * Math.PI / 180;
                float dx = at.X - b.Position.X, dz = at.Z - b.Position.Z, s = (float)Math.Sin(yaw), k = (float)Math.Cos(yaw);
                float x = dx * k - dz * s, z = dx * s + dz * k;
                if (Math.Abs(x) < b.Size.X * .5f + wall && Math.Abs(z) < b.Size.Z * .5f + wall) return false;
                if (Math.Abs(x) > b.Size.X * .5f + size || z < 0f || z > b.Size.Z * .5f + DoorClear + deep) continue;
                foreach (float door in street.Ground(i).Doors)
                    if (Math.Abs(x - door) < DoorHalf + size) return false;
            }
            return true;
        }
    }
}
