using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Items
{
    /// <summary>A tool found for a recipe: the inventory it is in (the backpack with the worn bags, or a crate within reach) and its slot.</summary>
    public struct ToolRef
    {
        public Inventory Inventory;
        public int Slot;

        public bool Found => Inventory != null && Slot >= 0;
        public string ItemId => Found ? Inventory.GetSlot(Slot).ItemId : "";
    }

    /// <summary>
    /// Tool requirements by action. A requirement names one action ("saw") or alternatives ("carve|cut": a chisel or a
    /// knife). Tools are looked for in the backpack first, then in the worn bags and in storage within reach; one that is not broken counts.
    /// </summary>
    public static class ToolActions
    {
        /// <summary>The actions of a requirement ("carve|cut" → carve, cut).</summary>
        public static string[] Alternatives(string requirement) =>
            string.IsNullOrEmpty(requirement) ? Array.Empty<string>() : requirement.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>Whether the item can meet the requirement (any of its actions).</summary>
        public static bool Satisfies(ItemDefinition def, string requirement)
        {
            if (def?.Tool == null) return false;
            foreach (string a in Alternatives(requirement))
                if (def.Tool.Can(a)) return true;
            return false;
        }

        /// <summary>The first tool in <paramref name="sources"/> (in order) that meets the requirement.</summary>
        public static ToolRef Find(string requirement, IReadOnlyList<Inventory> sources)
        {
            if (sources == null) return new ToolRef { Slot = -1 };
            foreach (Inventory inv in sources)
            {
                if (inv == null) continue;
                for (int i = 0; i < inv.SlotsAtHand; i++)
                {
                    ItemStack st = inv.GetSlot(i);
                    if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition d) || !Satisfies(d, requirement)) continue;
                    if (d.HasDurability && st.Durability <= 0) continue;
                    return new ToolRef { Inventory = inv, Slot = i };
                }
            }
            return new ToolRef { Slot = -1 };
        }

        /// <summary>Wears the tool once by its own wear per use. Returns true if it broke.</summary>
        public static bool Wear(ToolRef tool)
        {
            if (!tool.Found || !tool.Inventory.Catalog.TryGet(tool.ItemId, out ItemDefinition d) || d.Tool == null) return false;
            return tool.Inventory.Wear(tool.Slot, Math.Max(1, d.Tool.WearPerUse));
        }

        /// <summary>A requirement in words: "a saw", "a chisel or a knife".</summary>
        public static string Describe(string requirement)
        {
            var parts = new List<string>();
            foreach (string a in Alternatives(requirement)) parts.Add(Noun(a));
            return parts.Count == 0 ? "a tool" : string.Join(" or ", parts);
        }

        /// <summary>The tool that does an action, in words.</summary>
        public static string Noun(string action)
        {
            switch (action)
            {
                case "saw": return "a saw";
                case "sew": return "a needle";
                case "punch": return "an awl or punch";
                case "carve": return "a chisel";
                case "cut": return "a knife";
                case "smith": return "an anvil";
                case "hammer": return "a hammer";
                case "grip": return "tongs or pliers";
                case "drill": return "a drill";
                case "measure": return "a tape measure or calipers";
                case "screw": return "a screwdriver";
                case "inspect": return "a loupe";
                case "shape": return "a clay modeling tool";
                case "scrape": return "a fleshing tool";
                case "heading": return "a heading tool";
                case "knap": return "a knapping tool";
                case "press": return "an oil press";
                case "draw": return "a draw plate";
                case "stoke": return "bellows";
                case "snip": return "metal snips";
                case "grind": return "a mortar and pestle";
                case "sharpen": return "a whetstone";
                case "file": return "a file";
                case "chop": return "an axe";
                case "mine": return "a pickaxe";
                case "till": return "a hoe or garden fork";
                case "dig": return "a spade or shovel";
                case "reap": return "a scythe or sickle";
                case "open_can": return "a can opener";
                case "paint": return "a paintbrush";
                case "plaster": return "a trowel";
                case "wrench": return "a wrench";
                case "pry": return "a crowbar";
                case "lift": return "a jack";
                case "inflate": return "a foot pump";
                case "extract": return "tweezers or forceps";
                case "suture": return "a needle holder or forceps";
                case "lance": return "a scalpel";
                case "examine": return "a stethoscope";
                case "cut_dressing": return "medical scissors";
                case "boil": return "a pot";
                case "fry": return "a frying pan";
                case "bake": return "a baking tray";
                case "stir": return "a spoon, ladle or whisk";
                case "turn": return "a spatula or tongs";
                case "grate": return "a grater";
                case "roll": return "a rolling pin";
                case "strain": return "a strainer";
                case "slice": return "a pizza cutter";
                case "skewer": return "skewers";
                case "baste": return "a basting brush";
                default: return "a tool that can " + action.Replace('_', ' ');
            }
        }
    }
}
