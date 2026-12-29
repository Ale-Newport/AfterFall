using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// A piece of furniture (<see cref="ItemDefinition.Furniture"/>): carried whole, set down from the backpack as a
    /// <see cref="FurnitureRules.Placed"/> building, or hung on a wall as a <see cref="FurnitureRules.Hung"/> one (pictures,
    /// mirrors, clocks), and packed up whole again. Near a settlement's storage, it makes the place more of a home: each
    /// kind counts once for colonists' morale (<see cref="FurnitureRules.ComfortOf"/>). A storage piece (a chest of
    /// drawers, a locker, shelves) is set down as <see cref="FurnitureRules.PlacedStorage"/> or hung as
    /// <see cref="FurnitureRules.HungStorage"/> and is the settlement's storage like a crate; a fridge or a freezer
    /// (<see cref="FurnitureStats.Cold"/>) is set down as <see cref="FurnitureRules.PlacedFridge"/> or
    /// <see cref="FurnitureRules.PlacedFreezer"/>, storage on the grid that keeps food while it has power (<see cref="ColdStorage"/>).
    /// A lamp is set down as one of the lamp buildings (<see cref="FurnitureRules.BuildingOf"/>): a light on the settlement's grid.
    /// A cooker (a range, a microwave) is set down on the grid and cooks like a fire while it has power; a brazier, a grill or
    /// a wood stove is set down as a fire that is fed and lit like a campfire; a kitchen appliance (a toaster, a coffee
    /// maker) cheers a settlement that has power.
    /// </summary>
    public sealed class FurnitureStats
    {
        /// <summary>
        /// seat, table, counter, decor, plant, picture, memorial, fixture, storage, lamp, cooker, fire or appliance
        /// (<see cref="FurnitureRules.Kinds"/>).
        /// </summary>
        public string Kind { get; set; } = FurnitureRules.Decor;

        /// <summary><see cref="FurnitureRules.Floor"/> (stands) or <see cref="FurnitureRules.Wall"/> (hangs on a wall).</summary>
        public string Mount { get; set; } = FurnitureRules.Floor;

        /// <summary>Its size set down, in metres: across, deep and high (the box the survivor walks round).</summary>
        public float Width { get; set; } = 0.5f;

        public float Depth { get; set; } = 0.5f;
        public float Height { get; set; } = 0.9f;

        /// <summary>How many stacks a storage piece (<see cref="FurnitureRules.Storage"/>) holds; 0 for any other piece.</summary>
        public int Slots { get; set; }

        /// <summary>A lamp's kind (<see cref="FurnitureRules.LampKinds"/>): small, post or work; empty for any other piece.</summary>
        public string Lamp { get; set; } = "";

        /// <summary>
        /// A storage piece that keeps food cold on the grid (<see cref="FurnitureRules.ColdKinds"/>): a fridge or a freezer;
        /// empty for any other piece.
        /// </summary>
        public string Cold { get; set; } = "";

        /// <summary>A cooker's size (<see cref="FurnitureRules.CookerKinds"/>): range or small; empty for any other piece.</summary>
        public string Cooker { get; set; } = "";

        /// <summary>A fire's kind (<see cref="FurnitureRules.FireKinds"/>): brazier, grill or stove; empty for any other piece.</summary>
        public string Fire { get; set; } = "";

        /// <summary>
        /// Morale a colonist who sleeps in it gets on top of having a bed (<see cref="FurnitureRules.Bed"/>, up to
        /// <see cref="FurnitureRules.MaxRest"/>); 0 for any other piece.
        /// </summary>
        public float Rest { get; set; }

        /// <summary>
        /// A workshop machine's station (<see cref="FurnitureRules.MachineStations"/>): furnace (a forge that smelts like a
        /// furnace), grinder, key_cutter or concrete_mixer; empty for any other piece.
        /// </summary>
        public string Station { get; set; } = "";
    }

    /// <summary>The kinds of furniture, the building they are set down as, and the comfort each gives a settlement.</summary>
    public static class FurnitureRules
    {
        public const string Seat = "seat", Table = "table", Counter = "counter", Decor = "decor", Plant = "plant", Picture = "picture";

        /// <summary>A headstone: somewhere to remember the dead.</summary>
        public const string Memorial = "memorial";

        /// <summary>A bin, a barrel, a road block: useful or in the way, but no comfort.</summary>
        public const string Fixture = "fixture";

        /// <summary>A chest of drawers, a cabinet, a locker, shelves: the settlement keeps its goods in it.</summary>
        public const string Storage = "storage";

        /// <summary>A lamp: set down within a cable's reach of the grid, it lights at night while there is power.</summary>
        public const string Lamp = "lamp";

        /// <summary>A range, a microwave, a fryer: an electric cooker on the settlement's grid (<see cref="CookerSpec"/>).</summary>
        public const string Cooker = "cooker";

        /// <summary>A brazier, a grill, a wood stove: a fire set down, fed and lit like a campfire.</summary>
        public const string Fire = "fire";

        /// <summary>A toaster, a coffee maker: a kitchen gadget that cheers a settlement with power.</summary>
        public const string Appliance = "appliance";

        /// <summary>A sink, a flushing toilet, a shower: a washroom that cheers a settlement with running water.</summary>
        public const string Washroom = "washroom";

        /// <summary>A chemical toilet: a proper toilet that needs no water.</summary>
        public const string Latrine = "latrine";

        /// <summary>A dishwasher, a washing machine: it cheers a settlement with power and running water.</summary>
        public const string Laundry = "laundry";

        /// <summary>An arcade cabinet, a pinball table, a jukebox: it cheers a settlement with power.</summary>
        public const string Amusement = "amusement";

        /// <summary>A drum: an instrument to play, like a guitar kept in the settlement's storage.</summary>
        public const string Instrument = "instrument";

        /// <summary>A speaker cabinet, an amplifier, a microphone: it cheers a settlement with power and an instrument to play.</summary>
        public const string Stage = "stage";

        /// <summary>A film projector: a screen to watch, like a television, while the settlement has power.</summary>
        public const string Screen = "screen";

        /// <summary>A multi-gym, a gym mat: somewhere to keep fit.</summary>
        public const string Fitness = "fitness";

        /// <summary>
        /// A mattress, a cot, a gurney: a bed set down (<see cref="PlacedBed"/>) that a colonist claims and the survivor rests
        /// in to make it their respawn point; sleeping in it lifts morale (<see cref="FurnitureStats.Rest"/>).
        /// </summary>
        public const string Bed = "bed";

        /// <summary>A microscope, a drip stand, a medical scale: a sickbay's equipment.</summary>
        public const string Infirmary = "infirmary";

        /// <summary>
        /// A forge, a bench grinder, a key cutting machine, a concrete mixer: a workshop machine on the grid
        /// (<see cref="FurnitureStats.Station"/>, <see cref="MachineBuildingOf"/>).
        /// </summary>
        public const string Machine = "machine";

        /// <summary>An air conditioner, an extractor hood: a fan that keeps the air fresh while the settlement has power.</summary>
        public const string Ventilation = "ventilation";

        /// <summary>
        /// A raised plant bed: set down, a plot to grow a crop in (<see cref="PlacedPlanter"/>), watered by hand or from a
        /// running pump; it is packed up only when nothing grows in it.
        /// </summary>
        public const string Planter = "planter";

        public static readonly string[] Kinds =
        {
            Seat, Table, Counter, Decor, Plant, Picture, Memorial, Fixture, Storage, Lamp, Cooker, Fire, Appliance, Washroom, Latrine, Laundry,
            Amusement, Instrument, Stage, Screen, Fitness, Bed, Infirmary, Machine, Ventilation, Planter
        };

        /// <summary>
        /// A lamp's kinds: a small lamp (a floor lamp, a garden globe, a bollard), a lamp post that also carries the grid's
        /// cable on, and a builder's work light. Each becomes its own building, with its own watts and reach.
        /// </summary>
        public const string SmallLamp = "small", PostLamp = "post", WorkLamp = "work";

        public static readonly string[] LampKinds = { SmallLamp, PostLamp, WorkLamp };

        /// <summary>The buildings a lamp becomes, by its kind.</summary>
        public const string PlacedLamp = "placed_lamp", PlacedPostLamp = "placed_post_lamp", PlacedWorkLight = "placed_work_light";

        /// <summary>
        /// A cold store's kinds: a fridge slows food's spoiling, a freezer stops it, each while it has power. Each becomes its
        /// own building, with its own watts (<see cref="ColdStorage"/>).
        /// </summary>
        public const string Fridge = "fridge", Freezer = "freezer";

        public static readonly string[] ColdKinds = { Fridge, Freezer };

        /// <summary>The buildings a fridge and a freezer become: the settlement's storage, on the grid.</summary>
        public const string PlacedFridge = "placed_fridge", PlacedFreezer = "placed_freezer";

        /// <summary>A cooker's size: a range or fryer (<see cref="PlacedCooker"/>) or a small one, a microwave (<see cref="PlacedSmallCooker"/>).</summary>
        public const string Range = "range", SmallCooker = "small";

        public static readonly string[] CookerKinds = { Range, SmallCooker };

        public const string PlacedCooker = "placed_cooker", PlacedSmallCooker = "placed_small_cooker";

        /// <summary>A fire's kind, each its own building with its own heat and fuel.</summary>
        public const string Brazier = "brazier", Grill = "grill", Stove = "stove";

        public static readonly string[] FireKinds = { Brazier, Grill, Stove };

        public const string PlacedBrazier = "placed_brazier", PlacedGrill = "placed_grill", PlacedWoodStove = "placed_wood_stove";

        public const string Floor = "floor", Wall = "wall";

        /// <summary>The building every standing piece is set down as; its model and size come from the item.</summary>
        public const string Placed = "placed_furniture";

        /// <summary>The building every piece hung on a wall becomes.</summary>
        public const string Hung = "hung_decor";

        /// <summary>The building a bed becomes: a bed a colonist claims and a respawn point.</summary>
        public const string PlacedBed = "placed_bed";

        /// <summary>The building a raised plant bed becomes: a crop plot set up from an item.</summary>
        public const string PlacedPlanter = "placed_planter";

        /// <summary>The most a bed lifts its sleeper's morale.</summary>
        public const float MaxRest = 3f;

        /// <summary>The shortest a bed may be, any way, to lie on.</summary>
        public const float BedLength = 1.7f;

        /// <summary>
        /// A workshop machine's stations: a forge smelts what a furnace smelts, fed fuel, while its blower has power; at a
        /// bench grinder a blade is sharpened without a whetstone, at a key cutting machine a key copied without a file, and a
        /// concrete mixer mixes three buckets of concrete at once, each while it has power and someone works at it.
        /// </summary>
        public const string ForgeStation = "furnace", GrinderStation = "grinder", KeyCutterStation = "key_cutter", MixerStation = "concrete_mixer";

        public static readonly string[] MachineStations = { ForgeStation, GrinderStation, KeyCutterStation, MixerStation };

        /// <summary>The buildings the workshop machines become, by station.</summary>
        public const string PlacedForge = "placed_forge", PlacedGrinder = "placed_grinder", PlacedKeyCutter = "placed_key_cutter",
            PlacedMixer = "placed_concrete_mixer";

        /// <summary>The building a workshop machine for <paramref name="station"/> becomes, or null.</summary>
        public static string MachineBuildingOf(string station)
        {
            switch (station)
            {
                case ForgeStation: return PlacedForge;
                case GrinderStation: return PlacedGrinder;
                case KeyCutterStation: return PlacedKeyCutter;
                case MixerStation: return PlacedMixer;
                default: return null;
            }
        }

        /// <summary>True for the buildings a workshop machine becomes.</summary>
        public static bool IsMachine(string defId) => defId == PlacedForge || defId == PlacedGrinder || defId == PlacedKeyCutter || defId == PlacedMixer;

        /// <summary>The buildings a storage piece becomes, set down or hung: the settlement's storage, holding what the item says.</summary>
        public const string PlacedStorage = "placed_storage", HungStorage = "hung_storage";

        /// <summary>The most stacks a storage piece may hold.</summary>
        public const int MaxSlots = 20;

        /// <summary>The deepest a piece hung on a wall may be, in metres.</summary>
        public const float WallDepthMax = 0.25f;

        /// <summary>True for a piece that hangs on a wall.</summary>
        public static bool OnWall(FurnitureStats f) => f != null && f.Mount == Wall;

        /// <summary>The building a piece becomes, set down or hung.</summary>
        public static string BuildingOf(FurnitureStats f)
        {
            if (f != null && f.Kind == Lamp) return f.Lamp == PostLamp ? PlacedPostLamp : f.Lamp == WorkLamp ? PlacedWorkLight : PlacedLamp;
            if (f != null && f.Kind == Storage && !string.IsNullOrEmpty(f.Cold)) return f.Cold == Freezer ? PlacedFreezer : PlacedFridge;
            if (f != null && f.Kind == Cooker) return f.Cooker == SmallCooker ? PlacedSmallCooker : PlacedCooker;
            if (f != null && f.Kind == Fire) return f.Fire == Grill ? PlacedGrill : f.Fire == Stove ? PlacedWoodStove : PlacedBrazier;
            if (f != null && f.Kind == Bed) return PlacedBed;
            if (f != null && f.Kind == Planter) return PlacedPlanter;
            if (f != null && f.Kind == Machine) return MachineBuildingOf(f.Station) ?? Placed;
            return f != null && f.Kind == Storage ? (OnWall(f) ? HungStorage : PlacedStorage) : OnWall(f) ? Hung : Placed;
        }

        /// <summary>True for the buildings a piece of furniture becomes.</summary>
        public static bool IsFurniture(string defId) =>
            defId == Placed || defId == Hung || defId == PlacedBed || defId == PlacedPlanter || IsStorage(defId) || IsLamp(defId) || IsCooker(defId) ||
            IsFire(defId) || IsMachine(defId);

        /// <summary>True for the buildings a cooker becomes: cooking stations on the settlement's grid.</summary>
        public static bool IsCooker(string defId) => defId == PlacedCooker || defId == PlacedSmallCooker;

        /// <summary>True for the buildings a brazier, a grill or a wood stove becomes: fires that are fed and lit.</summary>
        public static bool IsFire(string defId) => defId == PlacedBrazier || defId == PlacedGrill || defId == PlacedWoodStove;

        /// <summary>True for the buildings a lamp becomes: lights on the settlement's grid.</summary>
        public static bool IsLamp(string defId) => defId == PlacedLamp || defId == PlacedPostLamp || defId == PlacedWorkLight;

        /// <summary>True for the buildings a storage piece becomes: the settlement's storage, not the survivor's gear.</summary>
        public static bool IsStorage(string defId) => defId == PlacedStorage || defId == HungStorage || defId == PlacedFridge || defId == PlacedFreezer;

        /// <summary>Lower than this, or narrower than this both ways, a piece is not solid (a pot plant, a stool's worth).</summary>
        public const float SolidFrom = 0.35f;

        /// <summary>Within this distance of a storage the colonists use, a piece set down is at the settlement.</summary>
        public const float Reach = 30f;

        /// <summary>The largest piece, any way, in metres.</summary>
        public const float MaxSize = 4f;

        /// <summary>The comfort kind (<see cref="ComfortStats.Kinds"/>) a piece set down at a settlement gives, or null (a fixture, or not furniture at all).</summary>
        public static string ComfortOf(FurnitureStats f)
        {
            switch (f?.Kind)
            {
                case null:
                case Storage:
                case Cooker:
                case Fire:
                case Bed:
                case Machine:
                case Planter:
                case Fixture: return null;
                case Appliance: return "appliances";
                case Washroom: return "washroom";
                case Latrine: return "latrine";
                case Laundry: return "laundry";
                case Amusement: return "amusements";
                case Instrument: return "instruments";
                case Stage: return "stage";
                case Screen: return "screens";
                case Fitness: return "fitness";
                case Infirmary: return "infirmary";
                case Ventilation: return "ventilation";
                case Memorial: return "memorials";
                case Lamp: return "lamps";
                case Seat: return "seating";
                case Table: return "tables";
                case Counter: return "counters";
                case Plant: return "plants";
                case Picture: return "pictures";
                default: return "decor";
            }
        }

        /// <summary>The furniture stats of a piece set down as <paramref name="s"/>, or null.</summary>
        public static FurnitureStats StatsOf(ContentDatabase content, Structure s) =>
            s == null || !IsFurniture(s.DefId) || string.IsNullOrEmpty(s.SourceItem) || !content.Items.TryGet(s.SourceItem, out ItemDefinition d) ? null : d.Furniture;

        /// <summary>Whether the survivor and the infected walk round it (never a piece on a wall).</summary>
        public static bool Solid(FurnitureStats f) => f != null && !OnWall(f) && f.Height >= SolidFrom && (f.Width >= SolidFrom || f.Depth >= SolidFrom);

        /// <summary>
        /// Adds to <paramref name="comforts"/> the comfort kind of every piece of furniture set down within <see cref="Reach"/>
        /// of one of <paramref name="storages"/> (the settlement's). A piece in a crate gives nobody a seat.
        /// </summary>
        public static void Gather(WorldState world, ContentDatabase content, IEnumerable<Structure> storages, ICollection<string> comforts)
        {
            foreach (Structure store in storages)
                foreach (Structure s in world.StructuresNear(store.Position, Reach))
                {
                    if (!s.IsComplete || Vec3.DistanceXZ(s.Position, store.Position) > Reach) continue;
                    string kind = ComfortOf(StatsOf(content, s));
                    if (kind != null) comforts.Add(kind);
                }
        }

        /// <summary>
        /// True while a water pump that has power stands within <see cref="Reach"/> of one of <paramref name="storages"/> (the
        /// settlement's): it has running water for its sinks, showers and washing machines (<see cref="ComfortStats.RunningWater"/>).
        /// <paramref name="pumpRuns"/> says whether a pump's grid has power.
        /// </summary>
        public static bool HasRunningWater(WorldState world, ContentDatabase content, IEnumerable<Structure> storages, System.Func<Structure, bool> pumpRuns)
        {
            if (pumpRuns == null) return false;
            foreach (Structure store in storages)
                foreach (Structure s in world.StructuresNear(store.Position, Reach))
                {
                    if (!s.IsComplete || !s.Enabled || Vec3.DistanceXZ(s.Position, store.Position) > Reach) continue;
                    BuildingDefinition def = content.Building(s.DefId);
                    if (def?.Machine == null || def.Machine.Station != WaterPumpStation || def.IsBroken(s.Health)) continue;
                    if (pumpRuns(s)) return true;
                }
            return false;
        }

        /// <summary>What a workshop machine does for its station, a sentence.</summary>
        public static string MachineUse(string station)
        {
            switch (station)
            {
                case ForgeStation: return "it smelts what a furnace smelts, fed charcoal or wood, while its blower has power.";
                case GrinderStation: return "it sharpens a blade without a whetstone while it has power and someone works at it.";
                case KeyCutterStation: return "it cuts a copy of a key from a blank without a file while it has power and someone works at it.";
                case MixerStation: return "it mixes three buckets of concrete at once while it has power and someone works at it.";
                default: return "it is a machine.";
            }
        }

        /// <summary>The machine station of the electric water pump.</summary>
        public const string WaterPumpStation = "water_pump";

        public static string Describe(FurnitureStats f)
        {
            string what;
            switch (f.Kind)
            {
                case Seat: what = "somewhere to sit"; break;
                case Table: what = "a table to eat at"; break;
                case Counter: what = "a counter to prepare food on"; break;
                case Plant: what = "something green growing"; break;
                case Picture: what = "a picture on the wall"; break;
                case Memorial: what = "a place to remember the dead"; break;
                case Fixture:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down where it is wanted; " +
                           (Solid(f) ? "the infected must go around it." : "it is small enough to step past.");
                case Storage:
                    if (!string.IsNullOrEmpty(f.Cold))
                        return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down within a cable's reach of the settlement's grid, " +
                               $"it holds {f.Slots} stacks of the settlement's goods and, while there is power, " +
                               (f.Cold == Freezer ? "food in it does not spoil" : "food in it spoils at a quarter of the pace") + "; it is packed up only when empty.";
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. {(OnWall(f) ? "Hung on a wall" : "Set down")}, it holds " +
                           $"{f.Slots} stacks of the settlement's goods; it is packed up only when empty.";
                case Lamp:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down within a cable's reach of the settlement's " +
                           "grid, it lights at night while there is power; with power at the settlement, lamplight in the evenings cheers your people.";
                case Cooker:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down within a cable's reach of the settlement's " +
                           "grid, it cooks what a fire cooks while there is power, drawing it only while someone cooks at it.";
                case Fire:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down, fed with logs or charcoal and lit, it " +
                           "warms those near it and cooks what a campfire cooks; it is packed up only when it is out.";
                case Appliance: what = "a kitchen gadget that works with power at the settlement"; break;
                case Washroom: what = "a washroom fitting, with running water at the settlement,"; break;
                case Latrine: what = "a proper toilet"; break;
                case Laundry: what = "a washing machine, with power and running water at the settlement,"; break;
                case Amusement: what = "a game machine that works with power at the settlement"; break;
                case Instrument: what = "an instrument to play"; break;
                case Stage: what = "stage gear, with power and an instrument to play at the settlement,"; break;
                case Screen: what = "a screen to watch, with power at the settlement,"; break;
                case Fitness: what = "somewhere to keep fit"; break;
                case Infirmary: what = "a sickbay's equipment"; break;
                case Ventilation: what = "a fan that runs, with power at the settlement,"; break;
                case Machine:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down within a cable's reach of the grid, " + MachineUse(f.Station);
                case Planter:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down, it is a bed to grow a crop in, watered by " +
                           "hand or from a running water pump near it; it is packed up only when nothing grows in it.";
                case Bed:
                    return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down, it is a bed: a colonist claims it, and resting " +
                           "in it makes it your respawn point" + (f.Rest > 0f ? "; sleeping in it lifts the sleeper's morale." : ".");
                default: what = "a decoration"; break;
            }
            if (OnWall(f))
                return $"{f.Width:0.0#} × {f.Height:0.0#} m. Hung on a wall near the settlement's storage, {what} cheers your people.";
            return $"{f.Width:0.0#} × {f.Depth:0.0#} m, {f.Height:0.0#} m high. Set down near the settlement's storage, {what} cheers your people.";
        }
    }
}
