using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.Power;

namespace Afterfall.Domain.Construction
{
    public enum StructureState
    {
        /// <summary>Planned: waiting for materials and/or construction work.</summary>
        Blueprint,

        Complete
    }

    /// <summary>
    /// Runtime state of a placed structure. The authoritative record lives in
    /// <see cref="World.WorldState"/>; GameObjects only visualise it.
    /// </summary>
    public sealed class Structure
    {
        public EntityId Id { get; set; }
        public string DefId { get; set; } = "";
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public StructureState State { get; set; }

        /// <summary>Materials already delivered to a blueprint (item id → quantity).</summary>
        public Dictionary<string, int> Delivered { get; } = new Dictionary<string, int>();

        public float WorkDone { get; set; }
        public float Health { get; set; }

        /// <summary>True for structures created by the player; false for world-generated props and loot.</summary>
        public bool PlayerBuilt { get; set; } = true;

        /// <summary>Point of interest this structure belongs to (world props).</summary>
        public string PoiId { get; set; } = "";

        /// <summary>Has the player opened/looted this container at least once.</summary>
        public bool Searched { get; set; }

        public bool DoorOpen { get; set; }

        /// <summary>Doors: locked (only the key tagged with <see cref="LockId"/> opens it).</summary>
        public bool DoorLocked { get; set; }

        /// <summary>Doors: the lock's name, shared with the key that opens it ("" = no lock).</summary>
        public string LockId { get; set; } = "";

        /// <summary>The padlock on it (an item id, <c>LockRules</c>), or "": its lock name is <see cref="LockId"/>.</summary>
        public string Padlock { get; set; } = "";

        /// <summary>A combination padlock's three digits, known to the survivor and the settlement; "" for a keyed one.</summary>
        public string PadlockCode { get; set; } = "";

        /// <summary>Doors: its own lock was forced and never locks again (a padlock still goes on it).</summary>
        public bool LockBroken { get; set; }

        /// <summary>Doors: broken from the side it opens towards, so the leaf hangs to the other (<c>DoorRules.InFront</c>).</summary>
        public bool HangsBack { get; set; }

        /// <summary>Doors: what is left of the planks nailed across it (<c>PlankRules</c>); 0 when there are none.</summary>
        public float PlankHealth { get; set; }

        /// <summary>A store held shut by its padlock (doors use <see cref="DoorLocked"/>).</summary>
        public bool StorageLocked { get; set; }

        /// <summary>
        /// Stable key of the layout seed that created this world structure ("" for older content and
        /// player builds). Lets content added to the world later be created in existing saves once.
        /// </summary>
        public string SeedKey { get; set; } = "";

        /// <summary>The item it was set up from (a sleeping bag, a tent, a trap), given back when it is packed up; "" for builds.</summary>
        public string SourceItem { get; set; } = "";

        /// <summary>That item's durability (-1: none or full).</summary>
        public int SourceDurability { get; set; } = -1;

        /// <summary>
        /// That item's state, kept while it is set down and given back with it (a feed bag's servings eaten, the water in an
        /// animal's dish); null for a fresh item.
        /// </summary>
        public Items.ItemState SourceState { get; set; }

        /// <summary>A wall's finish on its inside face (paint, wallpaper, plaster; <c>WallFinishRules</c>), or "".</summary>
        public string Finish { get; set; } = "";

        /// <summary>For a trap: the game hour up to which its chances of a catch have been rolled.</summary>
        public double CheckedHour { get; set; }

        /// <summary>A device (<c>DeviceSystem</c>): when it goes off, in simulation seconds (-1: not lit).</summary>
        public double FuseAt { get; set; } = -1.0;

        /// <summary>A sensor device: from when it is armed.</summary>
        public double ArmedAt { get; set; }

        /// <summary>A device that has gone off: when its fire, smoke or noise is over and it is gone (-1: not gone off).</summary>
        public double EndsAt { get; set; } = -1.0;

        /// <summary>A smoke bomb that smokes: where its smoke gets to; null for anything else, and until somebody asks.</summary>
        public Items.SmokeField Smoke { get; set; }

        /// <summary>
        /// Set up from an item rather than built: gear, never settlement storage. A storage piece of furniture (a chest of
        /// drawers, a locker) is the exception: set down, it is the settlement's storage like a crate.
        /// </summary>
        public bool IsGear => !string.IsNullOrEmpty(SourceItem) && !Items.FurnitureRules.IsStorage(DefId);

        /// <summary>
        /// A seeded fitting whose contents have changed since it was generated (a world that streams in
        /// chunks keeps these; untouched ones are dropped far away and made again from the layout).
        /// </summary>
        public bool Touched { get; set; }

        /// <summary>Player toggle for lights and machines.</summary>
        public bool Enabled { get; set; } = true;

        // Functional components (null when the definition does not provide them).
        public Inventory Storage { get; set; }

        /// <summary>
        /// Storage designation: the item categories (bits of <see cref="Items.ItemCategory"/>) colonists
        /// store here; 0 takes everything. Designated storage is filled first and keeps only what it takes.
        /// </summary>
        public int StorageFilter { get; set; }

        /// <summary>True when this storage takes items of <paramref name="category"/>.</summary>
        public bool Accepts(Items.ItemCategory category) => StorageFilter == 0 || (StorageFilter & (1 << (int)category)) != 0;
        public MachineState Machine { get; set; }
        public GeneratorState Generator { get; set; }
        public BatteryState Battery { get; set; }

        public Farming.CropState Crop { get; set; }
        public Weather.HeaterState Heater { get; set; }

        /// <summary>Electrical state for any power-participating structure.</summary>
        public PowerState Power { get; set; }

        public bool IsComplete => State == StructureState.Complete;

        public override string ToString() => $"{DefId}{Id}";
    }
}
