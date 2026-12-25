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
    }

    /// <summary>
    /// The traces the fall leaves in front of the houses, worked out from the chunk, the seed and the stage of the
    /// district and never saved: a district only ever gets more of them, and what lies there stays where it was. Reads
    /// only what never changes, so the street meshes can ask from a worker thread.
    /// </summary>
    public sealed class StreetDecor
    {
        /// <summary>The part of the spots along the houses that are taken once a stage is reached (about 1, 4, 8 and 12 things on 100 m of street).</summary>
        private static readonly float[] Share = { 0f, .07f, .28f, .57f, .85f };

        /// <summary>One spot on this many metres of frontage, and at most so many before one house.</summary>
        private const float SpotLength = 5.5f;
        private const int MostSpots = 16;

        /// <summary>Half of the widest avenue: past it the pavement begins.</summary>
        private const float RoadHalf = 5f;

        private static readonly DecorKind[][] FirstSeen =
        {
            Array.Empty<DecorKind>(),
            new[] { DecorKind.Papers, DecorKind.PoliceTape },
            new[] { DecorKind.Luggage, DecorKind.BoardedWindow, DecorKind.Papers, DecorKind.Warning, DecorKind.Luggage },
            new[] { DecorKind.Body, DecorKind.BrokenGlass, DecorKind.Luggage, DecorKind.BoardedWindow, DecorKind.PoliceTape },
            new[]
            {
                DecorKind.Body, DecorKind.BrokenGlass, DecorKind.Papers, DecorKind.Warning, DecorKind.Wreck, DecorKind.Luggage, DecorKind.BoardedWindow, DecorKind.PoliceTape
            }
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
        public List<DecorPiece> For(ChunkContent c, double now) => Find(c, now, false);

        /// <summary>Only the burnt-out cars of it, which costs a fraction of the whole.</summary>
        public List<DecorPiece> Wrecks(ChunkContent c, double now) => Find(c, now, true);

        private List<DecorPiece> Find(ChunkContent c, double now, bool wrecks)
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
                DistrictStage stage = _timeline.StageAt(step, now);
                if (stage == DistrictStage.Calm || (wrecks && stage < DistrictStage.Fallen) || !FrontOf(c, step, out Front front)) continue;
                front.Room = Vec3.DistanceXZ(step, road) - RoadHalf;
                int spots = Math.Max(1, Math.Min(MostSpots, (int)(front.Shape.Width / SpotLength)));
                for (int i = 0; i < spots; i++)
                {
                    var rng = DeterministicRandom.Derive(_seed, "outbreak:decor:" + (int)Math.Floor(step.X * 4) + ":" + (int)Math.Floor(step.Z * 4) + ":" + i);
                    float roll = rng.NextFloat();
                    if (roll >= Share[(int)stage]) continue;
                    int first = 1;
                    while (roll >= Share[first]) first++;
                    var piece = new DecorPiece { Kind = FirstSeen[first][rng.Range(0, FirstSeen[first].Length)], Seed = rng.Range(1, 1 << 20), Spot = lot * MostSpots + i };
                    if (wrecks && piece.Kind != DecorKind.Wreck) continue;
                    float along = ((i + .5f) / spots - .5f) * front.Shape.Width;
                    bool wall = piece.Kind == DecorKind.BoardedWindow || piece.Kind == DecorKind.Warning || piece.Kind == DecorKind.BrokenGlass;
                    if (wall ? OnWall(front, along, ref piece) : OnPavement(c, front, along, crossings, rng, ref piece))
                    {
                        pieces.Add(piece);
                        continue;
                    }
                    if (wrecks) continue;
                    // No window there, or no room for a car: something small, if even that fits.
                    piece.Kind = DecorKind.Papers;
                    if (OnPavement(c, front, along, crossings, rng, ref piece)) pieces.Add(piece);
                }
            }
            return pieces;
        }

        // The street side of one building: x runs along the wall, z out of it.
        private struct Front
        {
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
            foreach (PropPlacement b in c.Blocks)
            {
                float reach = b.Size.Z * .5f + .3f;
                if (Math.Abs(b.Position.X - step.X) > reach || Math.Abs(b.Position.Z - step.Z) > reach || !BuildingPlans.IsCityBlock(b.Kind)) continue;
                double yaw = b.Yaw * Math.PI / 180;
                float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);
                float dx = b.Position.X + fx * b.Size.Z * .5f - step.X, dz = b.Position.Z + fz * b.Size.Z * .5f - step.Z;
                if (dx * dx + dz * dz > .05f) continue;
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
        private static bool OnWall(Front front, float along, ref DecorPiece piece)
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
            if (piece.Kind == DecorKind.Warning) x += BuildingPlans.CityBay * .5f;
            // Never on or beside the way in, nor round the corner.
            if (Math.Abs(x) < 2.2f || Math.Abs(x) > shape.Width * .5f - .8f) return false;
            piece.At = front.At(x, 0);
            piece.Yaw = front.Yaw;
            return true;
        }

        // In front of the house, off the road, the crossings and everyone's doorstep.
        private bool OnPavement(ChunkContent c, Front front, float along, List<Vec3> crossings, DeterministicRandom rng, ref DecorPiece piece)
        {
            bool wreck = piece.Kind == DecorKind.Wreck, tape = piece.Kind == DecorKind.PoliceTape;
            float size = wreck ? 2.3f : tape ? 1.6f : piece.Kind == DecorKind.Body ? .9f : .6f;
            for (int i = 0; i < 4; i++)
            {
                Vec3 at = front.At(along + rng.Range(-1f, 1f), .8f + rng.NextFloat() * Math.Max(.4f, Math.Min(5f, front.Room) - .8f));
                float turn = rng.Range(-14f, 14f);
                if (_basin.NearRoad(at.X, at.Z, size * .5f + .15f) || WorldLayout.ChunkOf(at.X) != c.X || WorldLayout.ChunkOf(at.Z) != c.Z) continue;
                if (!Clear(c, at, size, crossings)) continue;
                piece.At = new Vec3(at.X, _basin.CoarseHeight(at.X, at.Z), at.Z);
                // Along the street, more or less; tape faces it.
                piece.Yaw = tape ? front.Yaw : front.Yaw + 90 + (wreck ? turn : turn * 6);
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
            {
                bool stall = kerb.Detail == ChunkContent.Kerb.Books || kerb.Detail == ChunkContent.Kerb.Repairs || kerb.Detail == ChunkContent.Kerb.Grocer || kerb.Detail == ChunkContent.Kerb.Cloth;
                if (Vec3.DistanceXZ(kerb.Point, at) < (stall ? 2.4f : .8f) + size) return false;
            }
            foreach (VehicleSeed v in c.Vehicles)
                if (Vec3.DistanceXZ(v.Position, at) < 2.8f + size) return false;
            foreach (PropPlacement b in c.Blocks)
            {
                float reach = (b.Size.X + b.Size.Z) * .5f + size;
                if (Math.Abs(b.Position.X - at.X) > reach || Math.Abs(b.Position.Z - at.Z) > reach || !BuildingPlans.IsCityBlock(b.Kind)) continue;
                double yaw = b.Yaw * Math.PI / 180;
                float dx = at.X - b.Position.X, dz = at.Z - b.Position.Z, s = (float)Math.Sin(yaw), k = (float)Math.Cos(yaw);
                if (Math.Abs(dx * k - dz * s) < b.Size.X * .5f + size * .6f && Math.Abs(dx * s + dz * k) < b.Size.Z * .5f + size * .6f) return false;
            }
            return true;
        }
    }
}
