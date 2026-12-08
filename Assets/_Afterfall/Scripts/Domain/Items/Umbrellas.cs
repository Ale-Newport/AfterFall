namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Umbrellas: held in the hand (the selected hotbar slot), one keeps the rain off as well as a waterproof coat
    /// (<see cref="WearRules.FeltTemperature"/>). A storm's wind turns it inside out, so it is no use then.
    /// </summary>
    public static class UmbrellaRules
    {
        public const string Tag = "umbrella";

        /// <summary>From this storm strength on, an umbrella keeps nothing off.</summary>
        public const float MaxStorm = 0.5f;

        public static bool IsUmbrella(ItemDefinition d) => d != null && d.HasTag(Tag);

        /// <summary>True when the stack in <paramref name="slot"/> of <paramref name="inv"/> is an umbrella.</summary>
        public static bool Held(Inventory inv, ItemCatalog items, int slot)
        {
            if (inv == null || items == null || slot < 0 || slot >= inv.SlotCount) return false;
            ItemStack st = inv.GetSlot(slot);
            return !st.IsEmpty && items.TryGet(st.ItemId, out ItemDefinition d) && IsUmbrella(d);
        }

        /// <summary>True when an umbrella keeps the rain off in a storm of strength <paramref name="storm"/> (0..1).</summary>
        public static bool Works(float storm) => storm < MaxStorm;
    }
}
