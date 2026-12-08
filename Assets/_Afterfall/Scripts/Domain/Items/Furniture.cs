using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// A piece of furniture (<see cref="ItemDefinition.Furniture"/>): carried whole, set down from the backpack as a
    /// <see cref="FurnitureRules.Placed"/> building and packed up whole again. Set down near a settlement's storage, it makes
    /// the place more of a home: each kind counts once for colonists' morale (<see cref="FurnitureRules.ComfortOf"/>).
    /// </summary>
    public sealed class FurnitureStats
    {
        /// <summary>seat, table, counter, decor or plant (<see cref="FurnitureRules.Kinds"/>).</summary>
        public string Kind { get; set; } = FurnitureRules.Decor;

        /// <summary>Its size set down, in metres: across, deep and high (the box the survivor walks round).</summary>
        public float Width { get; set; } = 0.5f;

        public float Depth { get; set; } = 0.5f;
        public float Height { get; set; } = 0.9f;
    }

    /// <summary>The kinds of furniture, the building they are set down as, and the comfort each gives a settlement.</summary>
    public static class FurnitureRules
    {
        public const string Seat = "seat", Table = "table", Counter = "counter", Decor = "decor", Plant = "plant";

        public static readonly string[] Kinds = { Seat, Table, Counter, Decor, Plant };

        /// <summary>The building every piece is set down as; its model and size come from the item.</summary>
        public const string Placed = "placed_furniture";

        /// <summary>Lower than this, or narrower than this both ways, a piece is not solid (a pot plant, a stool's worth).</summary>
        public const float SolidFrom = 0.35f;

        /// <summary>Within this distance of a storage the colonists use, a piece set down is at the settlement.</summary>
        public const float Reach = 30f;

        /// <summary>The largest piece, any way, in metres.</summary>
        public const float MaxSize = 4f;

        /// <summary>The comfort kind (<see cref="ComfortStats.Kinds"/>) a piece set down at a settlement gives.</summary>
        public static string ComfortOf(FurnitureStats f)
        {
            switch (f?.Kind)
            {
                case Seat: return "seating";
                case Table: return "tables";
                case Counter: return "counters";
                case Plant: return "plants";
                default: return "decor";
            }
        }

        /// <summary>The furniture stats of a piece set down as <paramref name="s"/>, or null.</summary>
        public static FurnitureStats StatsOf(ContentDatabase content, Structure s) =>
            s == null || s.DefId != Placed || string.IsNullOrEmpty(s.SourceItem) || !content.Items.TryGet(s.SourceItem, out ItemDefinition d) ? null : d.Furniture;

        /// <summary>Whether the survivor and the infected walk round it.</summary>
        public static bool Solid(FurnitureStats f) => f != null && f.Height >= SolidFrom && (f.Width >= SolidFrom || f.Depth >= SolidFrom);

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
                    FurnitureStats f = StatsOf(content, s);
                    if (f != null) comforts.Add(ComfortOf(f));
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
                default: what = "a decoration"; break;
            }
            return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down near the settlement's storage, {what} cheers your people.";
        }
    }
}
