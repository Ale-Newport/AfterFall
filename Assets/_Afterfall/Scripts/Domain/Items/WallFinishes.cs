using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// What an item does to the inside face of a wall: paints, papers or plasters it (<see cref="WallFinishRules"/>). A paste
    /// that goes up with a finish (a bucket of wallpaper paste) has one too, with no finish of its own: it says what is
    /// left of it.
    /// </summary>
    public sealed class WallFinishStats
    {
        /// <summary>The finish it leaves, one of <see cref="WallFinishRules.Finishes"/> ("" for a paste); drawn with its own material.</summary>
        public string Finish { get; set; } = "";

        /// <summary>The tool action it needs ("paint": a brush; "plaster": a trowel; "" for none, as for spray paint).</summary>
        public string Tool { get; set; } = "";

        /// <summary>Another item used up with it, or alternatives ("bucket_wallpaper_paste|bucket_carved_wallpaper_paste"), or "".</summary>
        public string With { get; set; } = "";

        /// <summary>What is left of it afterwards (the empty bucket), or "".</summary>
        public string Leaves { get; set; } = "";

        /// <summary>Plaster fills the cracks: the wall is mended to full health.</summary>
        public bool Mends { get; set; }
    }

    /// <summary>
    /// Wall finishes: paint, wallpaper and plaster on the inside face of a wall (the face toward its foundation; walls
    /// snap with their outside away from it). A finished wall keeps its finish in the save (<see cref="Structure.Finish"/>);
    /// colonists sleeping in a room with finished walls feel more at home (<c>MoraleRules</c>), and plaster mends a
    /// damaged wall.
    /// </summary>
    public static class WallFinishRules
    {
        /// <summary>Every finish there is, with how it is put in words ("papered with stripes").</summary>
        public static readonly IReadOnlyDictionary<string, string> Finishes = new Dictionary<string, string>
        {
            { "plaster", "plastered" },
            { "paint", "painted sage green" },
            { "paint_light", "painted cream" },
            { "spray_paint", "sprayed slate gray" },
            { "wallpaper", "papered with flowers" },
            { "wallpaper_stripe", "papered with stripes" },
            { "wallpaper_chevron", "papered with chevrons" },
            { "wallpaper_diamond", "papered with diamonds" },
        };

        /// <summary>How far from a wall's face the survivor can finish it, in metres.</summary>
        public const float Reach = 2.2f;

        /// <summary>The fewest finished walls within <see cref="HomeRadius"/> of a bed that make a room feel like a home.</summary>
        public const int HomeWalls = 2;

        /// <summary>How far from a bed its room's walls are counted, in metres.</summary>
        public const float HomeRadius = 3.2f;

        /// <summary>Morale a colonist gets from sleeping in a room with finished walls.</summary>
        public const float HomeMorale = 4f;

        /// <summary>How colonists put it.</summary>
        public const string HomeReason = "a room with finished walls";

        /// <summary>Whether an item puts a finish on a wall (a paste alone does not).</summary>
        public static bool IsFinish(ItemDefinition item) => !string.IsNullOrEmpty(item?.WallFinish?.Finish);

        /// <summary>Whether a building is a wall that can take a finish.</summary>
        public static bool Finishable(BuildingDefinition def) => def != null && def.Snap == SnapMode.Wall;

        /// <summary>The button's verb for an item: "Paper", "Plaster" or "Paint".</summary>
        public static string Verb(WallFinishStats f) =>
            f == null ? "" : f.Finish == "plaster" ? "Plaster" : f.Finish.StartsWith("wallpaper") ? "Paper" : "Paint";

        /// <summary>A finish in words ("painted cream"), or "" for none.</summary>
        public static string Describe(string finish) =>
            !string.IsNullOrEmpty(finish) && Finishes.TryGetValue(finish, out string words) ? words : "";

        /// <summary>
        /// Puts the finish of the item in <paramref name="slot"/> on <paramref name="wall"/>: uses the item up (and the
        /// paste it needs), wears the tool, gives back what is left (the bucket) and, for plaster, mends the wall.
        /// </summary>
        public static OpResult Apply(Structure wall, BuildingDefinition def, Inventory inv, int slot)
        {
            ItemStack st = inv.GetSlot(slot);
            if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition item) || !IsFinish(item))
                return OpResult.Fail("not_finish", "That cannot be put on a wall.");
            WallFinishStats f = item.WallFinish;
            if (!Finishable(def)) return OpResult.Fail("not_wall", "Only walls can be painted, papered or plastered.");
            if (!wall.IsComplete) return OpResult.Fail("unfinished", "Finish building the wall first.");
            string name = (def.Name ?? "wall").ToLowerInvariant();
            if (wall.Finish == f.Finish && !(f.Mends && wall.Health < def.MaxHealth))
                return OpResult.Fail("same", $"The {name} is already {Describe(f.Finish)}.");
            ToolRef tool = default;
            if (!string.IsNullOrEmpty(f.Tool))
            {
                tool = ToolActions.Find(f.Tool, new[] { inv });
                if (!tool.Found) return OpResult.Fail("no_tool", $"You need {ToolActions.Describe(f.Tool)} for that.");
            }
            string with = "";
            if (!string.IsNullOrEmpty(f.With))
            {
                foreach (string w in ToolActions.Alternatives(f.With))
                    if (inv.Available(w) > 0)
                    {
                        with = w;
                        break;
                    }
                if (with.Length == 0)
                    return OpResult.Fail("no_paste", $"You need {inv.Catalog.NameOf(ToolActions.Alternatives(f.With)[0]).ToLowerInvariant()} as well.");
            }
            string withLeaves = with.Length > 0 && inv.Catalog.TryGet(with, out ItemDefinition paste) ? paste.WallFinish?.Leaves ?? "" : "";
            var left = new List<ItemAmount>();
            if (!string.IsNullOrEmpty(f.Leaves)) left.Add(new ItemAmount(f.Leaves, 1));
            if (withLeaves.Length > 0) left.Add(new ItemAmount(withLeaves, 1));
            // What is left must fit once the finish (and the paste) are used up.
            if (left.Count > 0 && st.Quantity > 1 && !inv.CanAcceptAll(left))
                return OpResult.Fail("full", "No room in the backpack for what is left over.");

            inv.TakeFromSlot(slot, 1);
            if (with.Length > 0) inv.TryRemove(with, 1);
            // Looked for again: in a worn bag it may have moved up into the place of the paste.
            if (tool.Found) ToolActions.Wear(ToolActions.Find(f.Tool, new[] { inv }));
            foreach (ItemAmount a in left) inv.TryAdd(a.ItemId, a.Quantity);
            wall.Finish = f.Finish;
            bool mended = f.Mends && wall.Health < def.MaxHealth;
            if (f.Mends) wall.Health = def.MaxHealth;
            return OpResult.Success($"The {name} is {Describe(f.Finish)} inside{(mended ? " and its cracks are filled" : "")}.");
        }

        /// <summary>Finished walls of complete buildings within <see cref="HomeRadius"/> of <paramref name="p"/>, on its floor.</summary>
        public static int FinishedWallsNear(World.WorldState w, Content.ContentDatabase content, Vec3 p)
        {
            int n = 0;
            foreach (Structure s in w.StructuresNear(p, HomeRadius + 1.6f))
            {
                if (string.IsNullOrEmpty(s.Finish) || !s.IsComplete || !Finishable(content.Building(s.DefId))) continue;
                if (Vec3.DistanceXZ(s.Position, p) <= HomeRadius && System.Math.Abs(s.Position.Y - p.Y) < 1.5f) n++;
            }
            return n;
        }
    }
}
