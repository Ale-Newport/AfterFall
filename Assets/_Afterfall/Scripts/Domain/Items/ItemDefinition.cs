using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Items
{
    /// <summary>The eight resource categories of the AFTERFALL economy.</summary>
    public enum ItemCategory
    {
        Natural,
        Salvaged,
        Processed,
        FoodMedicine,
        Tool,
        Construction,
        Mechanical,
        Electrical
    }

    public enum ToolType
    {
        None,
        Axe,
        Pickaxe,
        Hammer,
        Knife,
        Weapon
    }

    /// <summary>The body motion of a melee attack (docs/ANIMATION.md): each has its own swing in the rig.</summary>
    public enum SwingStyle
    {
        /// <summary>Picked from the tool type (axe chop, hammer blow, blade slash).</summary>
        Auto,
        /// <summary>One-handed overhead chop (axes, hatchets, cleavers).</summary>
        Chop,
        /// <summary>One-handed blow (hammers, pipes, clubs).</summary>
        Bash,
        /// <summary>Two-handed horizontal swing (bats, sledgehammers, long handles).</summary>
        Heavy,
        /// <summary>One-handed diagonal slash (machetes, swords).</summary>
        Slash,
        /// <summary>Short forward stab (knives, screwdrivers).</summary>
        Stab,
        /// <summary>Two-handed forward thrust (spears, pitchforks).</summary>
        Thrust
    }

    /// <summary>Effects applied when an item is consumed (eaten, drunk, applied).</summary>
    public sealed class ConsumableEffect
    {
        public float Hunger { get; set; }
        public float Thirst { get; set; }
        public float Health { get; set; }
        public float Stamina { get; set; }

        /// <summary>Body warmth restored (hot food and drink).</summary>
        public float Warmth { get; set; }

        /// <summary>Item returned after consumption (e.g. an empty bottle), "" for none.</summary>
        public string Returns { get; set; } = "";
    }

    /// <summary>Stats for items usable as tools and/or melee weapons.</summary>
    public sealed class ToolStats
    {
        public ToolType Type { get; set; }

        /// <summary>Multiplier on yield/speed when gathering with a matching node type.</summary>
        public float GatherPower { get; set; } = 1f;

        public float Damage { get; set; } = 8f;
        public float StaminaCost { get; set; } = 8f;
        public float Cooldown { get; set; } = 0.8f;
        public float Range { get; set; } = 1.8f;

        /// <summary>Durability lost per use (gather hit or attack).</summary>
        public int WearPerUse { get; set; } = 1;

        /// <summary>
        /// What else it can do, by action name ("chop", "mine", "hammer", "saw", "dig", "pry", "cut", "screw",
        /// "wrench", "sew", "weld", "sharpen", "till"). <see cref="Type"/> is implied.
        /// </summary>
        public string[] Actions { get; set; } = System.Array.Empty<string>();

        public SwingStyle Swing { get; set; }
        public bool TwoHanded { get; set; }

        /// <summary>Metres an infected is pushed back by a hit.</summary>
        public float Knockback { get; set; } = 0.4f;

        /// <summary>0..1 chance of a critical hit (double damage).</summary>
        public float CritChance { get; set; } = 0.05f;

        /// <summary>
        /// Uses on a full charge for a battery tool (electric sheep shears): each spends 1/<see cref="Charges"/> of its state's
        /// Spent and a flat one does nothing until <see cref="Recharge"/> is fitted; 0 for a hand tool.
        /// </summary>
        public int Charges { get; set; }

        /// <summary>What recharges a battery tool (fresh batteries); "" for none.</summary>
        public string Recharge { get; set; } = "";

        public bool Can(string action)
        {
            if (string.IsNullOrEmpty(action)) return false;
            if (string.Equals(ActionOf(Type), action, System.StringComparison.Ordinal)) return true;
            if (Actions == null) return false;
            foreach (string a in Actions)
                if (string.Equals(a, action, System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>The action a tool type always performs.</summary>
        public static string ActionOf(ToolType t)
        {
            switch (t)
            {
                case ToolType.Axe: return "chop";
                case ToolType.Pickaxe: return "mine";
                case ToolType.Hammer: return "hammer";
                case ToolType.Knife: return "cut";
                default: return "";
            }
        }

        /// <summary>The swing used when <see cref="Swing"/> is Auto.</summary>
        public SwingStyle EffectiveSwing
        {
            get
            {
                if (Swing != SwingStyle.Auto) return Swing;
                switch (Type)
                {
                    case ToolType.Axe:
                    case ToolType.Pickaxe:
                        return TwoHanded ? SwingStyle.Heavy : SwingStyle.Chop;
                    case ToolType.Hammer: return TwoHanded ? SwingStyle.Heavy : SwingStyle.Bash;
                    case ToolType.Knife: return SwingStyle.Stab;
                    default: return TwoHanded ? SwingStyle.Heavy : SwingStyle.Slash;
                }
            }
        }
    }

    /// <summary>
    /// Static, data-driven description of an item type. Loaded from content JSON and
    /// treated as immutable at runtime. Runtime quantities live in <see cref="Inventory"/>.
    /// </summary>
    public sealed class ItemDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public ItemCategory Category { get; set; }

        /// <summary>Family in the item taxonomy ("food", "tool", "clothing", ...; docs/items/ITEM_SYSTEM.md).</summary>
        public string Family { get; set; } = "";

        /// <summary>Subfamily within <see cref="Family"/> ("fruit", "saw", "torso_outer", ...).</summary>
        public string Subcategory { get; set; } = "";

        /// <summary>Main material ("steel", "wood", "cotton", "glass", ...).</summary>
        public string Material { get; set; } = "";

        /// <summary>common, uncommon, rare or very_rare: how often loot pools pick it.</summary>
        public string Rarity { get; set; } = "common";

        /// <summary>Reference ids this definition covers (docs/items/REFERENCE_ITEMS.csv); provenance only.</summary>
        public string[] Reference { get; set; } = Array.Empty<string>();

        /// <summary>Handling profile: how it is held, carried and used (see <c>HandlingProfiles</c>).</summary>
        public string Handling { get; set; } = "";
        public int MaxStack { get; set; } = 1;

        /// <summary>Kilograms per unit.</summary>
        public float Weight { get; set; }

        /// <summary>Litres per unit (informational for now; future container volume limits).</summary>
        public float Volume { get; set; }

        /// <summary>0 = item has no durability.</summary>
        public int MaxDurability { get; set; }

        public string[] Tags { get; set; } = Array.Empty<string>();

        /// <summary>Short label used by the procedural icon renderer.</summary>
        public string Icon { get; set; } = "";

        /// <summary>Hex colour for icons and world drops.</summary>
        public string Color { get; set; } = "#8A8A8A";

        public ConsumableEffect Consumable { get; set; }
        public ToolStats Tool { get; set; }

        /// <summary>Seconds of combustion when used as fuel in a fire-based station (furnace, campfire).</summary>
        public float BurnSeconds { get; set; }

        /// <summary>Kilojoules released when burned in a generator.</summary>
        public float EnergyKJ { get; set; }

        public ItemArt Art { get; set; }
        public List<ItemLoot> Loot { get; set; }
        public FoodStats Food { get; set; }
        public FluidContainerStats Fluid { get; set; }
        public WearableStats Wear { get; set; }
        public ContainerStats Container { get; set; }
        public ReadableStats Readable { get; set; }

        /// <summary>What breaking one down gives (rags from clothing, wire and scrap from a radio); null when it cannot be (<see cref="SalvageRules"/>).</summary>
        public List<ItemAmount> Salvage { get; set; }

        /// <summary>A firearm (<see cref="FirearmRules"/>); null otherwise.</summary>
        public FirearmStats Firearm { get; set; }

        /// <summary>A detachable magazine; null otherwise.</summary>
        public MagazineStats Magazine { get; set; }

        /// <summary>A firearm accessory; null otherwise.</summary>
        public AttachmentStats Attachment { get; set; }

        /// <summary>A hand-held light (<see cref="LightRules"/>); null otherwise.</summary>
        public LightStats Light { get; set; }

        /// <summary>A radio: the emergency broadcast, a ham radio or a walkie-talkie (<see cref="RadioRules"/>); null otherwise.</summary>
        public RadioStats Radio { get; set; }

        /// <summary>A whistle: a blast the infected come to (<see cref="WhistleRules"/>); null otherwise.</summary>
        public WhistleStats Whistle { get; set; }

        /// <summary>Water purification tablets (<see cref="PurifyRules"/>); null otherwise.</summary>
        public PurifierStats Purifier { get; set; }

        /// <summary>A found device: thrown, or set down with a sensor or for a radio trigger (<see cref="DeviceRules"/>); null otherwise.</summary>
        public DeviceStats Device { get; set; }

        /// <summary>A fire extinguisher: bursts that put out fires in front of the survivor (<see cref="ExtinguisherRules"/>); null otherwise.</summary>
        public ExtinguisherStats Extinguisher { get; set; }

        /// <summary>A camera: photographs to a roll, and the film it is loaded with (<see cref="CameraRules"/>); null otherwise.</summary>
        public CameraStats Camera { get; set; }

        /// <summary>A mask worn on the face that filters smoke, and the filters it takes (<see cref="MaskRules"/>); null otherwise.</summary>
        public MaskStats Mask { get; set; }

        /// <summary>A piece of furniture, set down whole at a settlement (<see cref="FurnitureRules"/>); null otherwise.</summary>
        public FurnitureStats Furniture { get; set; }

        /// <summary>Something that makes a flame (<see cref="FireStartRules"/>); null otherwise.</summary>
        public FireStarterStats FireStarter { get; set; }

        /// <summary>A seed and the crop it grows (<c>FarmingSystem</c>); null otherwise.</summary>
        public SeedStats Seed { get; set; }

        /// <summary>Fertiliser or a crop spray (<c>FarmingSystem.Treat</c>); null otherwise.</summary>
        public GardenStats Garden { get; set; }

        /// <summary>Something for keeping animals: feed, a water dish, a leash or a bow tie (<c>LivestockRules</c>); null otherwise.</summary>
        public AnimalSupplyStats Animal { get; set; }

        /// <summary>A comfort that cheers colonists while it is in the settlement's storage (<c>MoraleRules</c>); null otherwise.</summary>
        public ComfortStats Comfort { get; set; }

        /// <summary>Fishing tackle: a rod, a net, a hook, a lure, a float or bait (<c>FishingRules</c>); null otherwise.</summary>
        public TackleStats Tackle { get; set; }

        /// <summary>A trap for small game, set on the ground (<c>TrapRules</c>); null otherwise.</summary>
        public TrapStats Trap { get; set; }

        /// <summary>A sleeping bag or a tent, laid out or pitched as a bed (<c>CampRules</c>); null otherwise.</summary>
        public CampStats Camp { get; set; }

        /// <summary>Paint, wallpaper or plaster for the inside of a wall (<c>WallFinishRules</c>); null otherwise.</summary>
        public WallFinishStats WallFinish { get; set; }

        /// <summary>A part fitted to a vehicle from outside it (<c>VehicleFitRules</c>); null otherwise.</summary>
        public Afterfall.Domain.Vehicles.VehicleFitStats VehicleFit { get; set; }

        /// <summary>A first-aid supply: what it does to a wound (dress, disinfect, antibiotic, stitch, splint); null if it is not one.</summary>
        public Afterfall.Domain.Survival.FirstAidStats FirstAid { get; set; }

        /// <summary>A padlock: keyed or a combination (<c>LockRules</c>); null otherwise.</summary>
        public PadlockStats Padlock { get; set; }

        /// <summary>A key (its tag names the lock it opens) or a key blank; null otherwise.</summary>
        public KeyStats Key { get; set; }

        /// <summary>Something that slips a door's spring latch (a credit card); null otherwise.</summary>
        public LatchStats Latch { get; set; }

        /// <summary>
        /// The defensive structure it is set up as from the backpack (a folding barricade unfolded across a gap), packed up
        /// whole again (<c>CampRules.BuildingFor</c>); empty otherwise.
        /// </summary>
        public string Deploys { get; set; } = "";

        public bool HasDurability => MaxDurability > 0;
        public bool IsStackable => MaxStack > 1 && !HasDurability;
        public bool IsFood => Food != null;
        public bool IsFluidContainer => Fluid != null;
        public bool IsWearable => Wear != null;
        public bool IsContainer => Container != null;
        public bool IsReadable => Readable != null;
        public bool IsConsumable => Consumable != null;
        public bool IsTool => Tool != null;
        public bool IsSalvageable => Salvage != null && Salvage.Count > 0;
        public bool IsFirearm => Firearm != null;
        public bool IsLight => Light != null;
        public bool IsFireStarter => FireStarter != null;
        public bool IsSeed => Seed != null;

        public bool HasTag(string tag)
        {
            if (Tags == null) return false;
            foreach (string t in Tags)
                if (string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public override string ToString() => Id;
    }
}
