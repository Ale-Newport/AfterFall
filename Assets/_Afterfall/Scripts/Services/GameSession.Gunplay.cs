using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    public sealed partial class GameSession
    {
        /// <summary>
        /// Rounds for the held firearm that are carried but not in it: loose ones and those in spare magazines it takes
        /// (0 without a firearm).
        /// </summary>
        public int CarriedRounds
        {
            get
            {
                ItemDefinition gun = HeldFirearm;
                if (gun == null) return 0;
                Inventory pack = Player.Inventory;
                int rounds = pack.Available(gun.Firearm.Ammo);
                if (!FirearmRules.UsesMagazine(gun)) return rounds;
                for (int i = 0; i < pack.SlotCount; i++)
                {
                    ItemStack st = pack.GetSlot(i);
                    if (!st.IsEmpty && st.ItemId == gun.Firearm.Magazine) rounds += FirearmRules.Rounds(st) * st.Quantity;
                }
                return rounds;
            }
        }
    }
}
