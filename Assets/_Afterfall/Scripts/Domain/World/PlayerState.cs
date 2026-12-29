using Afterfall.Core;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;

namespace Afterfall.Domain.World
{
    /// <summary>Transient per-frame activity reported by the presentation layer.</summary>
    public struct PlayerActivity
    {
        public bool Moving;
        public bool Sprinting;
        public bool Crouching;

        /// <summary>Walking pace (not running): footsteps carry less far.</summary>
        public bool Walking;

        /// <summary>Driving: no footsteps (the engine makes its own noise).</summary>
        public bool Driving;

        /// <summary>Free flight (creative/debug camera) or aboard a bus, train, ferry or plane: no footstep noise, no map discovery, and the infected cannot perceive the survivor.</summary>
        public bool Flying;
    }

    public sealed partial class PlayerState
    {
        public const int HotbarSize = 8;
        public const int BackpackSlots = 24;
        public const float CarryComfortKg = 35f;
        public const float CarryMaxKg = 55f;

        /// <summary>Slots of the worn inventory: at least one per equipment slot.</summary>
        public const int WornSlots = 24;

        /// <summary>Stable id of the player entity (owner of the backpack inventory).</summary>
        public EntityId Id { get; set; }

        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public SurvivalState Vitals { get; set; } = new SurvivalState();
        public Inventory Inventory
        {
            get => _inventory;
            set
            {
                _inventory = value;
                if (_inventory != null) _inventory.Worn = _worn;
            }
        }

        /// <summary>Clothing, armour and accessories being worn, one per <see cref="Afterfall.Domain.Items.EquipSlot"/> (see <see cref="Afterfall.Domain.Items.WearRules"/>); null until something is worn in older saves and bare test worlds. What worn bags hold is at hand like the backpack (<see cref="Afterfall.Domain.Items.Inventory.Worn"/>).</summary>
        public Inventory Worn
        {
            get => _worn;
            set
            {
                _worn = value;
                if (_inventory != null) _inventory.Worn = _worn;
            }
        }

        private Inventory _inventory, _worn;
        public CraftingQueue Crafting { get; set; } = new CraftingQueue();

        /// <summary>The book, magazine or document being read (null when not reading).</summary>
        public ReadingState Reading { get; set; }

        /// <summary>Selected hotbar slot (0-7); hotbar slots are the first slots of the inventory.</summary>
        public int SelectedHotbar { get; set; }

        /// <summary>Bed (or other shelter) used as the respawn point; None = world spawn.</summary>
        public EntityId SpawnStructureId { get; set; }

        public Vec3 WorldSpawn { get; set; }
        public int Deaths { get; set; }
        public PlayerActivity Activity;

        /// <summary>The vehicle the survivor is driving (None on foot).</summary>
        public EntityId VehicleId { get; set; }

        public bool InVehicle => VehicleId != EntityId.None;

        /// <summary>Simulation time before which the player cannot attack/harvest again.</summary>
        public double NextActionTime { get; set; }

        /// <summary>Temperature the survivor feels where they stand (derived each tick; not saved).</summary>
        public float FeltTemperatureC { get; set; } = 15f;

        /// <summary>Under a roof or inside a building (derived each tick; not saved).</summary>
        public bool Sheltered { get; set; }

        public ItemStack EquippedStack => Inventory.GetSlot(SelectedHotbar);
    }
}
