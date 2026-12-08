using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// A piece of furniture (<see cref="ItemDefinition.Furniture"/>): carried whole, set down from the backpack as a
    /// <see cref="FurnitureRules.Placed"/> building, or hung on a wall as a <see cref="FurnitureRules.Hung"/> one (pictures,
    /// mirrors, clocks), and packed up whole again. Near a settlement's storage, it makes the place more of a home: each
    /// kind counts once for colonists' morale (<see cref="FurnitureRules.ComfortOf"/>).
    /// </summary>
    public sealed class FurnitureStats
    {
        /// <summary>seat, table, counter, decor, plant, picture, memorial or fixture (<see cref="FurnitureRules.Kinds"/>).</summary>
        public string Kind { get; set; } = FurnitureRules.Decor;

        /// <summary><see cref="FurnitureRules.Floor"/> (stands) or <see cref="FurnitureRules.Wall"/> (hangs on a wall).</summary>
        public string Mount { get; set; } = FurnitureRules.Floor;

        /// <summary>Its size set down, in metres: across, deep and high (the box the survivor walks round).</summary>
        public float Width { get; set; } = 0.5f;

        public float Depth { get; set; } = 0.5f;
        public float Height { get; set; } = 0.9f;
    }

    /// <summary>The kinds of furniture, the building they are set down as, and the comfort each gives a settlement.</summary>
    public static class FurnitureRules
    {
        public const string Seat = "seat", Table = "table", Counter = "counter", Decor = "decor", Plant = "plant", Picture = "picture";

        /// <summary>A headstone: somewhere to remember the dead.</summary>
        public const string Memorial = "memorial";

        /// <summary>A bin, a barrel, a road block: useful or in the way, but no comfort.</summary>
        public const string Fixture = "fixture";

        public static readonly string[] Kinds = { Seat, Table, Counter, Decor, Plant, Picture, Memorial, Fixture };

        public const string Floor = "floor", Wall = "wall";

        /// <summary>The building every standing piece is set down as; its model and size come from the item.</summary>
        public const string Placed = "placed_furniture";

        /// <summary>The building every piece hung on a wall becomes.</summary>
        public const string Hung = "hung_decor";

        /// <summary>The deepest a piece hung on a wall may be, in metres.</summary>
        public const float WallDepthMax = 0.25f;

        /// <summary>True for a piece that hangs on a wall.</summary>
        public static bool OnWall(FurnitureStats f) => f != null && f.Mount == Wall;

        /// <summary>The building a piece becomes, set down or hung.</summary>
        public static string BuildingOf(FurnitureStats f) => OnWall(f) ? Hung : Placed;

        /// <summary>Lower than this, or narrower than this both ways, a piece is not solid (a pot plant, a stool's worth).</summary>
        public const float SolidFrom = 0.35f;

        /// <summary>Within this distance of a storage the colonists use, a piece set down is at the settlement.</summary>
        public const float Reach = 30f;

        /// <summary>The largest piece, any way, in metres.</summary>
        public const float MaxSize = 4f;

        /// <summary>The comfort kind (<see cref="ComfortStats.Kinds"/>) a piece set down at a settlement gives, or null (a fixture, or not furniture at all).</summary>
        public static string ComfortOf(FurnitureStats f)
        {
            switch (f?.Kind)
            {
                case null:
                case Fixture: return null;
                case Memorial: return "memorials";
                case Seat: return "seating";
                case Table: return "tables";
                case Counter: return "counters";
                case Plant: return "plants";
                case Picture: return "pictures";
                default: return "decor";
            }
        }

        /// <summary>The furniture stats of a piece set down as <paramref name="s"/>, or null.</summary>
        public static FurnitureStats StatsOf(ContentDatabase content, Structure s) =>
            s == null || (s.DefId != Placed && s.DefId != Hung) || string.IsNullOrEmpty(s.SourceItem) || !content.Items.TryGet(s.SourceItem, out ItemDefinition d) ? null : d.Furniture;

        /// <summary>Whether the survivor and the infected walk round it (never a piece on a wall).</summary>
        public static bool Solid(FurnitureStats f) => f != null && !OnWall(f) && f.Height >= SolidFrom && (f.Width >= SolidFrom || f.Depth >= SolidFrom);

        /// <summary>
        /// Adds to <paramref name="comforts"/> the comfort kind of every piece of furniture set down within <see cref="Reach"/>
        /// of one of <paramref name="storages"/> (the settlement's). A piece in a crate gives nobody a seat.
        /// </summary>
        public static void Gather(WorldState world, ContentDatabase content, IEnumerable<Structure> storages, ICollection<string> comforts)
        {
            foreach (Structure store in storages)
                foreach (Structure s in world.StructuresNear(store.Position, Reach))
                {
                    if (!s.IsComplete || Vec3.DistanceXZ(s.Position, store.Position) > Reach) continue;
                    string kind = ComfortOf(StatsOf(content, s));
                    if (kind != null) comforts.Add(kind);
                }
        }

        public static string Describe(FurnitureStats f)
        {
            string what;
            switch (f.Kind)
            {
                case Seat: what = "somewhere to sit"; break;
                case Table: what = "a table to eat at"; break;
                case Counter: what = "a counter to prepare food on"; break;
                case Plant: what = "something green growing"; break;
                case Picture: what = "a picture on the wall"; break;
                case Memorial: what = "a place to remember the dead"; break;
                case Fixture:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down where it is wanted; " +
                           (Solid(f) ? "the infected must go round it." : "it is small enough to step past.");
                default: what = "a decoration"; break;
            }
            if (OnWall(f))
                return $"{f.Width:0.0#} × {f.Height:0.0#} m. Hung on a wall near the settlement's storage, {what} cheers your people.";
            return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down near the settlement's storage, {what} cheers your people.";
        }
    }
}
