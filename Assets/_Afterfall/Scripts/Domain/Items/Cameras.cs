using System;

namespace Afterfall.Domain.Items
{
    /// <summary>A camera (<see cref="ItemDefinition.Camera"/>): the shots on a roll, and the film it is loaded with.</summary>
    public sealed class CameraStats
    {
        /// <summary>Photographs on a roll.</summary>
        public int Shots { get; set; } = 24;

        /// <summary>The film loaded when a roll is used up (<see cref="LightRules.Refill"/>); "" for a disposable camera.</summary>
        public string Film { get; set; } = "";
    }

    /// <summary>
    /// Cameras: each shot spends a share of the roll (<see cref="ItemState.Spent"/>) and gives a photograph. A film camera
    /// is loaded with a new roll when the old one runs out; a disposable camera is used up with its roll.
    /// </summary>
    public static class CameraRules
    {
        /// <summary>The item a shot gives.</summary>
        public const string Photo = "photo";

        public const double ShotSeconds = 1.0;

        public static int ShotsLeft(ItemDefinition def, ItemStack st) =>
            def?.Camera == null || st.IsEmpty ? 0 : (int)Math.Round(def.Camera.Shots * (1f - (st.State?.Spent ?? 0f)));

        /// <summary>Spends one shot of the camera in <paramref name="slot"/>; false when it has none left.</summary>
        public static bool Shoot(Inventory inv, int slot, ItemDefinition def)
        {
            ItemStack st = inv.GetSlot(slot);
            if (ShotsLeft(def, st) <= 0) return false;
            ItemState state = st.State ?? ItemState.Default;
            float spent = Math.Min(1f, state.Spent + 1f / Math.Max(1, def.Camera.Shots));
            inv.SetSlotRaw(slot, st.WithState(state.WithSpent(spent)));
            return true;
        }

        public static string Describe(CameraStats c) => string.IsNullOrEmpty(c.Film)
            ? $"{c.Shots} photographs on its own roll, then it is used up"
            : $"{c.Shots} photographs to a roll of film; load a new roll when it runs out";
    }
}
