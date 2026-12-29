using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Construction
{
    /// <summary>
    /// The room a piece needs that is about to be put down, against what physics does not stop: a sack on the ground, a sleeping bag,
    /// a tent, a trap, a campfire, the foot of a lamp.
    /// </summary>
    public static class PlacementSpace
    {
        /// <summary>How far two pieces may reach into each other: things are pushed right up to one another (m).</summary>
        public const float Squeeze = 0.12f;

        /// <summary>A rug or a mat up to this height has other things standing on it.</summary>
        public const float Flat = 0.1f;

        /// <summary>What is no higher finds room in a tent.</summary>
        public const float FitsInTent = 0.5f;

        /// <summary>A sack, across and up.</summary>
        private const float Sack = 0.5f;

        /// <summary>A platform's stone foot reaches this far into the ground.</summary>
        private const float Plinth = 1.2f;

        private const float Farthest = 5f;

        /// <summary>What stands on top of something, or on the floor above it, is no more in it than this (m).</summary>
        private const float Touch = 0.05f;

        /// <summary>
        /// What is in the way of <paramref name="def"/> (or the piece of furniture it is set down from) at a place, in the words of
        /// "Blocked by …", or null. Walls and roofs belong to their platform and are not asked about, nor are the furnishings of a house,
        /// which are solid. <paramref name="near"/> is a list to work with, for whoever asks every frame.
        /// </summary>
        public static string InTheWay(WorldState world, ContentDatabase content, BuildingDefinition def, FurnitureStats piece, Vec3 at, float yaw, List<EntityId> near = null)
        {
            if (def.Snap == SnapMode.Wall || def.Snap == SnapMode.Roof || def.Mount == BuildingDefinition.WallMount) return null;
            GroundFit.Footprint(def, piece, out float width, out float depth);
            float height = HeightOf(def, piece), low = def.Snap == SnapMode.Foundation ? Plinth : 0f;
            if (!IsFlat(piece))
                foreach (WorldDrop d in world.Drops.Values)
                    if (Vec3.DistanceXZ(d.Position, at) < Farthest && d.Position.Y < at.Y + height - Touch && d.Position.Y + Sack > at.Y - low + Touch && Overlap(at, yaw, width, depth, d.Position, yaw, Sack, Sack)) return d.IsBelongings ? "your belongings" : "a dropped sack";
            if (near == null) near = new List<EntityId>();
            world.StructureGrid.Query(at, Farthest, near);
            foreach (EntityId id in near)
            {
                if (!world.Structures.TryGetValue(id, out Structure s)) continue;
                BuildingDefinition other = content.Building(s.DefId);
                if (!IsLoose(other)) continue;
                FurnitureStats there = FurnitureRules.StatsOf(content, s);
                float tall = HeightOf(other, there);
                if (IsFlat(piece) || IsFlat(there) || (other.Shelter && height <= FitsInTent) || GoesOver(def, other, there)) continue;
                if (s.Position.Y >= at.Y + height - Touch || s.Position.Y + tall <= at.Y - low + Touch) continue;
                GroundFit.Footprint(other, there, out float w, out float d);
                if (Overlap(at, yaw, width, depth, s.Position, s.Yaw, w, d)) return NameOf(content, s);
            }
            return null;
        }

        /// <summary>Whether a tent is pitched over a piece that stands there already (<paramref name="there"/>, if it was set down from an item), as the piece would be put into the tent; solid or not.</summary>
        public static bool GoesOver(BuildingDefinition def, BuildingDefinition other, FurnitureStats there) => def.Shelter && IsLoose(other) && HeightOf(other, there) <= FitsInTent;

        private static bool IsLoose(BuildingDefinition def) =>
            def != null && def.Snap == SnapMode.Free && def.Category != BuildingCategory.WorldProp && def.Mount != BuildingDefinition.WallMount && !def.IsDoor;

        /// <summary>A structure inside a sentence: "a storage crate", "a folding cot" (what was set down is what it is).</summary>
        public static string NameOf(ContentDatabase content, Structure s) =>
            Names.Article(!string.IsNullOrEmpty(s.SourceItem) ? content.Items.NameOf(s.SourceItem) : content.Building(s.DefId)?.Name ?? "something");

        private static float HeightOf(BuildingDefinition def, FurnitureStats piece) => piece != null ? piece.Height : def.SizeY;

        private static bool IsFlat(FurnitureStats piece) => piece != null && piece.Kind != FurnitureRules.Bed && piece.Height <= Flat;

        /// <summary>Whether two rectangles on the ground, each turned its own way, reach into each other by more than <see cref="Squeeze"/>.</summary>
        internal static bool Overlap(Vec3 a, float yawA, float widthA, float depthA, Vec3 b, float yawB, float widthB, float depthB)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z;
            return !Apart(yawA) && !Apart(yawA + 90f) && !Apart(yawB) && !Apart(yawB + 90f);

            // Along one side of either of them there is a gap between the two.
            bool Apart(float yaw)
            {
                double turn = yaw * Math.PI / 180.0;
                float x = (float)Math.Cos(turn), z = -(float)Math.Sin(turn);
                return Math.Abs(dx * x + dz * z) > Reach(yawA, widthA, depthA, x, z) + Reach(yawB, widthB, depthB, x, z) - Squeeze;
            }
        }

        /// <summary>How far a rectangle reaches from its middle in a direction.</summary>
        private static float Reach(float yaw, float width, float depth, float x, float z)
        {
            double turn = yaw * Math.PI / 180.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            return 0.5f * (width * Math.Abs(x * cos - z * sin) + depth * Math.Abs(x * sin + z * cos));
        }
    }
}
