using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    // What R is for now (KeyRules).
    public sealed partial class GameSession
    {
        private bool _loads;
        private int _loadsVersion = -1, _loadsSlot = -1;

        /// <summary>Whether reloading would do something to the firearm in hand: it has room and there is something to load, or it is jammed. Worked out again only when the backpack or the hand changes.</summary>
        public bool HeldFirearmLoads
        {
            get
            {
                if (HeldFirearm == null || Player.Vitals.IsDead) return false;
                Inventory pack = Player.Inventory;
                if (_loadsVersion != pack.Version || _loadsSlot != Player.SelectedHotbar)
                {
                    _loadsVersion = pack.Version;
                    _loadsSlot = Player.SelectedHotbar;
                    _loads = CanReload().Ok;
                }
                return _loads;
            }
        }

        /// <summary>Whether the firearm in hand is jammed.</summary>
        public bool HeldFirearmJammed => HeldFirearm != null && FirearmRules.IsJammed(Player.EquippedStack);

        /// <summary>What R does at a thing now.</summary>
        public RotateUse RotateAt(KeyTarget at) => KeyRules.Rotate(at, HeldFirearm != null, HeldFirearmLoads, DraggedBody.IsValid);
    }
}
