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

        /// <summary>The lot it lies in front of, for a stable key.</summary>
        public int Lot;
    }

    /// <summary>
    /// The traces the fall leaves in front of the houses, worked out from the chunk, the seed and the stage of the
    /// district and never saved: a district only ever gets more of them, and what lies there stays where it was. Reads
    /// only what never changes, so the street meshes can ask from a worker thread.
    /// </summary>
    public sealed class StreetDecor
    {
        /// <summary>The part of the frontages with something in front of them once a stage is reached (about 1, 4, 8 and 12 things on 100 m of street).</summary>
        private static readonly float[] Share = { 0f, .07f, .28f, .57f, .85f };

        private static readonly DecorKind[][] FirstSeen =
        {
            Array.Empty<DecorKind>(),
            new[] { DecorKind.Papers, DecorKind.PoliceTape },
            new[] { DecorKind.Luggage, DecorKind.BoardedWindow, DecorKind.Papers, DecorKind.Warning, DecorKind.Luggage },
            new[] { DecorKind.Body, DecorKind.BrokenGlass, DecorKind.Luggage, DecorKind.BoardedWindow, DecorKind.PoliceTape },
            new[] { DecorKind.Body, DecorKind.Wreck, DecorKind.BrokenGlass, DecorKind.Papers, DecorKind.Warning }
        };

        /// <summary>Nothing lies nearer to a doorway, or to where people wait to cross.</summary>
        public const float DoorClear = 1.7f, CrossingClear = 3.2f;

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
        public List<DecorPiece> For(ChunkContent c, double now)
        {
            var pieces = new List<DecorPiece>();
            if (_basin == null || c.Blocks.Count == 0) return pieces;
            _crossings.TryGetValue(c.Key, out List<Vec3> crossings);
            int lot = -1;
            foreach (RoadPath path in c.Streets)
            {
                if (path.StreetClass != "entrance" || path.Points.Count < 2) continue;
                lot++;
                Vec3 step = path.Points[0], road = path.Points[path.Points.Count - 1];
                float length = Vec3.DistanceXZ(step, road);
                if (length < 3f) continue;
                DistrictStage stage = _timeline.StageAt(step, now);
                if (stage == DistrictStage.Calm) continue;
                var rng = DeterministicRandom.Derive(_seed, "outbreak:decor:" + (int)Math.Floor(step.X * 4) + ":" + (int)Math.Floor(step.Z * 4));
                float roll = rng.NextFloat();
                if (roll >= Share[(int)stage]) continue;
                int first = 1;
                while (roll >= Share[first]) first++;
                DecorKind kind = FirstSeen[first][rng.Range(0, FirstSeen[first].Length)];
                int seed = rng.Range(1, 1 << 20);
                var piece = new DecorPiece { Kind = kind, Seed = seed, Lot = lot };
                bool placed = kind == DecorKind.BoardedWindow || kind == DecorKind.Warning || kind == DecorKind.BrokenGlass
                    ? OnWall(c, step, rng, ref piece)
                    : OnPavement(c, step, road, length, crossings, rng, ref piece);
                if (placed) pieces.Add(piece);
            }
            return pieces;
        }

        // On the front of the building the path belongs to: a window of its ground floor, or the wall beside it.
        private bool OnWall(ChunkContent c, Vec3 step, DeterministicRandom rng, ref DecorPiece piece)
        {
            foreach (PropPlacement b in c.Blocks)
            {
                if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                double yaw = b.Yaw * Math.PI / 180;
                float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
                float dx = b.Position.X + fx * b.Size.Z * .5f - step.X, dz = b.Position.Z + fz * b.Size.Z * .5f - step.Z;
                if (dx * dx + dz * dz > .05f) continue;
                BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(b);
                // A shed or a church has no windows at this height.
                if (shape.Facade == "corrugated" || b.Kind == "city_church") return false;
                // Shop panels fill the ground floor of the bigger houses; there is no bare wall to write on.
                if (piece.Kind == DecorKind.Warning && shape.Floors >= 3 && !shape.PitchedRoof) piece.Kind = DecorKind.BoardedWindow;
                float start = -shape.Width * .5f + BuildingPlans.BayOffset(shape.Width);
                int bays = (int)((shape.Width + .01f) / BuildingPlans.CityBay), from = bays > 0 ? rng.Range(0, bays) : 0;
                for (int i = 0; i < bays; i++)
                {
                    float x = start + ((from + i) % bays + .5f) * BuildingPlans.CityBay;
                    if (piece.Kind == DecorKind.Warning) x += BuildingPlans.CityBay * .5f;
                    // Never on or beside the way in.
                    if (Math.Abs(x) < 2.2f || Math.Abs(x) > shape.Width * .5f - .8f) continue;
                    Vec3 o = BuildingPlans.CityOrigin(b, shape);
                    float z = shape.Depth * .5f;
                    piece.At = new Vec3(o.X + fz * x + fx * z, o.Y, o.Z - fx * x + fz * z);
                    piece.Yaw = b.Yaw;
                    return true;
                }
                return false;
            }
            return false;
        }

        // Beside the path to the door, off the road, the crossings and everyone's doorstep.
        private bool OnPavement(ChunkContent c, Vec3 step, Vec3 road, float length, List<Vec3> crossings, DeterministicRandom rng, ref DecorPiece piece)
        {
            float ax = (road.X - step.X) / length, az = (road.Z - step.Z) / length;
            Vec3 kerb = Vec3.Lerp(road, step, Math.Min(.6f, 6.2f / length));
            float room = Vec3.DistanceXZ(kerb, step);
            bool wreck = piece.Kind == DecorKind.Wreck;
            float size = wreck ? 2.3f : piece.Kind == DecorKind.PoliceTape ? 1.6f : piece.Kind == DecorKind.Body ? .9f : .6f;
            float along = (wreck ? 4.6f : 2.4f) + rng.NextFloat() * 2f, side = rng.Chance(.5f) ? 1 : -1, back = wreck ? 0 : rng.NextFloat() * Math.Min(2.2f, room * .6f);
            float turn = rng.Range(-14f, 14f);
            for (int i = 0; i < 2; i++, side = -side)
            {
                float x = kerb.X + az * side * along - ax * back, z = kerb.Z - ax * side * along - az * back;
                if (_basin.NearRoad(x, z, size * .5f + .15f) || WorldLayout.ChunkOf(x) != c.X || WorldLayout.ChunkOf(z) != c.Z) continue;
                var at = new Vec3(x, _basin.CoarseHeight(x, z), z);
                if (!Clear(c, at, size, crossings)) continue;
                piece.At = at;
                // Along the street, more or less.
                piece.Yaw = (float)(Math.Atan2(az, -ax) * 180 / Math.PI) + (piece.Kind == DecorKind.PoliceTape ? 0 : wreck ? turn : turn * 6);
                return true;
            }
            return false;
        }

        private static bool Clear(ChunkContent c, Vec3 at, float size, List<Vec3> crossings)
        {
            foreach (RoadPath path in c.Streets)
            {
                if (path.Points.Count < 2) continue;
                if (path.StreetClass == "entrance" || path.StreetClass == "footway")
                {
                    if (Vec3.DistanceXZ(path.Points[0], at) < DoorClear + size) return false;
                    if (WorldLayout.DistanceToSegmentXZ(at.X, at.Z, path.Points[0], path.Points[1], out _) < 1f + size * .5f) return false;
                }
            }
            if (crossings != null)
                foreach (Vec3 p in crossings)
                    if (Vec3.DistanceXZ(p, at) < CrossingClear + size) return false;
            foreach (var kerb in c.StreetSides)
                if (Vec3.DistanceXZ(kerb.Point, at) < .7f + size) return false;
            foreach (VehicleSeed v in c.Vehicles)
                if (Vec3.DistanceXZ(v.Position, at) < 2.8f + size) return false;
            foreach (PropPlacement b in c.Blocks)
            {
                if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                double yaw = b.Yaw * Math.PI / 180;
                float dx = at.X - b.Position.X, dz = at.Z - b.Position.Z, s = (float)Math.Sin(yaw), k = (float)Math.Cos(yaw);
                if (Math.Abs(dx * k - dz * s) < b.Size.X * .5f + size * .6f && Math.Abs(dx * s + dz * k) < b.Size.Z * .5f + size * .6f) return false;
            }
            return true;
        }
    }
}
