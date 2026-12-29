using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Construction
{
    /// <summary>What a piece without a foundation does on ground that slopes.</summary>
    public enum GroundStance
    {
        /// <summary>It stands plumb on earth that is leveled up to the highest ground under it: a crate, a machine, a headstone.</summary>
        Level,

        /// <summary>It lies on the ground and slopes with it: bedding, tents, a fire, a snare, whatever is low or stands on short legs.</summary>
        Lie,

        /// <summary>It is driven or piled into the ground: it follows it along its length and stands plumb across it, like a palisade or a fence.</summary>
        Run
    }

    /// <summary>
    /// How a piece stands on the ground under it, measured from the ground at its middle, along its own axes: how far its foot is
    /// lifted, how it slopes, and how far the ground falls away under it at the most.
    /// </summary>
    public readonly struct GroundPose
    {
        /// <summary>How far the middle of its foot is above its position (m).</summary>
        public readonly float Lift;

        /// <summary>How much its foot rises for every meter to its right and for every meter ahead.</summary>
        public readonly float RiseX, RiseZ;

        /// <summary>The widest space between its foot and the ground (m).</summary>
        public readonly float Gap;

        public GroundPose(float lift, float riseX, float riseZ, float gap)
        {
            Lift = lift;
            RiseX = riseX;
            RiseZ = riseZ;
            Gap = gap;
        }

        public bool IsPlumb => RiseX == 0f && RiseZ == 0f;

        public float Degrees => (float)(Math.Atan(Math.Sqrt(RiseX * RiseX + RiseZ * RiseZ)) * 180.0 / Math.PI);

        /// <summary>How high its foot is above its position there, along its own axes.</summary>
        public float FootAt(float x, float z) => Lift + RiseX * x + RiseZ * z;
    }

    /// <summary>
    /// Pieces that stand on open ground with no foundation under them. Their position is the ground at their middle, and how they
    /// stand on it follows from the ground alone: it is worked out where they are aimed, shown and lain in, and never saved.
    /// </summary>
    public static class GroundFit
    {
        /// <summary>Furniture up to this height lies on the ground as it slopes; what is taller stands plumb.</summary>
        public const float LowFurniture = 0.5f;

        /// <summary>The most earth that is heaped up under a piece to level it, and the most the ground may dip under any other (m).</summary>
        public const float MostEarth = 0.75f, MostDip = 0.25f;

        /// <summary>How far a piece that stands plumb is let into the highest ground under it.</summary>
        private const float Sunk = 0.02f;

        /// <summary>How far from the ground a piece can be and still stand on it.</summary>
        private const float Touching = 0.08f;

        private const float Step = 0.4f;

        public static GroundStance StanceOf(BuildingDefinition def, FurnitureStats piece) =>
            piece != null ? (piece.Height <= LowFurniture ? GroundStance.Lie : GroundStance.Level) : def.Stance;

        /// <summary>The most the ground may fall away under it.</summary>
        public static float MostGap(GroundStance stance) => stance == GroundStance.Level ? MostEarth : MostDip;

        /// <summary>The size on the ground: of the piece of furniture, or of the building.</summary>
        public static void Footprint(BuildingDefinition def, FurnitureStats piece, out float width, out float depth)
        {
            width = piece != null ? piece.Width : def.SizeX;
            depth = piece != null ? piece.Depth : def.SizeZ;
        }

        /// <summary>
        /// How a piece of a size stands at a place whose own height is <paramref name="at"/>.Y, turned by <paramref name="yaw"/>
        /// degrees, on ground whose height <paramref name="height"/> gives.
        /// </summary>
        public static GroundPose Fit(GroundStance stance, float width, float depth, Vec3 at, float yaw, Func<float, float, float> height)
        {
            double turn = yaw * Math.PI / 180.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            int nx = Count(width), nz = Count(depth);
            var ground = new float[nx * nz];
            float overX = 0f, overZ = 0f, xx = 0f, zz = 0f;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = Along(width, i, nx), z = Along(depth, j, nz);
                    float h = height(at.X + x * cos + z * sin, at.Z - x * sin + z * cos) - at.Y;
                    ground[j * nx + i] = h;
                    overX += x * h;
                    overZ += z * h;
                    xx += x * x;
                    zz += z * z;
                }
            // The grid lies evenly around the middle, so the plane that fits it best is one division for each axis.
            float riseX = stance == GroundStance.Level || xx <= 0f ? 0f : overX / xx, riseZ = stance != GroundStance.Lie || zz <= 0f ? 0f : overZ / zz;
            float highest = float.MinValue, lowest = float.MaxValue, sum = 0f;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float over = ground[j * nx + i] - riseX * Along(width, i, nx) - riseZ * Along(depth, j, nz);
                    highest = Math.Max(highest, over);
                    lowest = Math.Min(lowest, over);
                    sum += over;
                }
            // What goes into the ground is as deep in it on one side as it stands out on the other; the rest keeps clear of it.
            float lift = stance == GroundStance.Run ? sum / ground.Length : stance == GroundStance.Lie ? highest : Math.Max(lowest, highest - Sunk);
            return new GroundPose(lift, riseX, riseZ, lift - lowest);
        }

        private static int Count(float size) => Math.Max(3, Math.Min(11, 1 + (int)Math.Ceiling(size / Step)));

        private static float Along(float size, int i, int n) => size * ((float)i / (n - 1) - 0.5f);

        /// <summary>How a structure of the world stands where it is; upright at its position when it does not stand on the ground.</summary>
        public static GroundPose Of(WorldState world, ContentDatabase content, Structure s)
        {
            if (!StandsOnGround(world, content, s)) return default;
            BuildingDefinition def = content.Building(s.DefId);
            FurnitureStats piece = FurnitureRules.StatsOf(content, s);
            Footprint(def, piece, out float width, out float depth);
            return Fit(StanceOf(def, piece), width, depth, s.Position, s.Yaw, world.Layout.HeightAt);
        }

        /// <summary>How a sack lies there: as the ground slopes, unless it was dropped onto something.</summary>
        public static GroundPose OfSack(WorldLayout layout, Vec3 at) =>
            layout == null || Math.Abs(layout.HeightAt(at.X, at.Z) - at.Y) > Touching ? default : Fit(GroundStance.Lie, 0.5f, 0.5f, at, 0f, layout.HeightAt);

        /// <summary>
        /// Whether it was put straight on the ground: not hung on a wall, not part of a building, not on a foundation or an upper
        /// floor, and none of the world's own things, which stand where they were made for. The tents and sandbags of a camp in the
        /// open are the exception: they are put up on the ground as it is there.
        /// </summary>
        public static bool StandsOnGround(WorldState world, ContentDatabase content, Structure s)
        {
            BuildingDefinition def = content.Building(s.DefId);
            if (def == null || !(s.PlayerBuilt || def.Shelter || def.Stance == GroundStance.Run) || def.Snap != SnapMode.Free || def.Mount == BuildingDefinition.WallMount || world.Layout == null) return false;
            if (Math.Abs(world.Layout.HeightAt(s.Position.X, s.Position.Z) - s.Position.Y) > Touching) return false;
            var near = new List<EntityId>();
            world.StructureGrid.Query(s.Position, 3f, near);
            foreach (EntityId id in near)
            {
                if (id == s.Id || !world.Structures.TryGetValue(id, out Structure other)) continue;
                BuildingDefinition floor = content.Building(other.DefId);
                if (floor == null || !floor.ProvidesSupport || Math.Abs(other.Position.Y + floor.SizeY - s.Position.Y) > Touching) continue;
                double turn = other.Yaw * Math.PI / 180.0;
                float dx = s.Position.X - other.Position.X, dz = s.Position.Z - other.Position.Z;
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                if (Math.Abs(dx * cos - dz * sin) <= floor.SizeX * 0.5f && Math.Abs(dx * sin + dz * cos) <= floor.SizeZ * 0.5f) return false;
            }
            return true;
        }
    }
}
