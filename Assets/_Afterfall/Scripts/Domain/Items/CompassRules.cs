using System;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// A compass (an item tagged <see cref="Tag"/>) carried anywhere in the backpack gives the survivor's exact heading,
    /// in degrees and as a compass point, under the minimap. Without one the minimap still marks north, but not the
    /// heading to the degree.
    /// </summary>
    public static class CompassRules
    {
        public const string Tag = "compass";

        /// <summary>Whether <paramref name="inv"/> holds a compass.</summary>
        public static bool Carried(Inventory inv, ItemCatalog items)
        {
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (!st.IsEmpty && items.TryGet(st.ItemId, out ItemDefinition d) && d.HasTag(Tag)) return true;
            }
            return false;
        }

        /// <summary>"Heading 047° NE" for a yaw in degrees (0 = north = +Z, clockwise), or "" without a compass.</summary>
        public static string Reading(Inventory inv, ItemCatalog items, float yaw)
        {
            if (!Carried(inv, items)) return "";
            float b = ((yaw % 360f) + 360f) % 360f;
            int deg = (int)Math.Round(b) % 360;
            return "Heading " + deg.ToString("000", System.Globalization.CultureInfo.InvariantCulture) + "° " + MapGeometry.Cardinal(b);
        }
    }
}
