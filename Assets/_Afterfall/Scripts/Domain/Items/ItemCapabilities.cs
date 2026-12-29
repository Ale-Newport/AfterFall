using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Food that can be eaten. Values are per unit of the stack. Perishable food (<see cref="FreshHours"/> &gt; 0)
    /// carries a creation time in its <see cref="ItemState"/> and goes stale, then rotten (<see cref="FoodRules"/>).
    /// </summary>
    public sealed class FoodStats
    {
        /// <summary>Kilocalories per unit (informational; hunger restored follows from it unless <see cref="Hunger"/> is set).</summary>
        public float Calories { get; set; }

        /// <summary>Hunger restored per unit; 0 = derived from <see cref="Calories"/> (1 point per 8 kcal).</summary>
        public float Hunger { get; set; }

        /// <summary>Thirst change per unit (positive quenches, negative makes thirsty: salty food).</summary>
        public float Thirst { get; set; }

        public float Health { get; set; }
        public float Stamina { get; set; }
        public float Warmth { get; set; }

        /// <summary>Game hours the food stays fresh; 0 = does not spoil.</summary>
        public float FreshHours { get; set; }

        /// <summary>Game hours until it is rotten (from creation); 0 = 2 × <see cref="FreshHours"/>.</summary>
        public float RottenHours { get; set; }

        /// <summary>The food can be cooked (at a lit campfire or stove).</summary>
        public bool Cookable { get; set; }

        /// <summary>Eating it uncooked risks food poisoning (raw meat, fish, eggs, flour, dried beans).</summary>
        public bool UnsafeRaw { get; set; }

        /// <summary>Game minutes to cook one unit at a fire.</summary>
        public float CookMinutes { get; set; } = 20f;

        /// <summary>Item returned after eating (a can, a wrapper), "" for none.</summary>
        public string Returns { get; set; } = "";

        /// <summary>Recognisable food group used by cooking and the UI ("fruit", "meat", "canned", ...).</summary>
        public string Group { get; set; } = "";

        /// <summary>A sealed tin: eaten only with something to open it (<see cref="FoodRules.OpenerRequirement"/>).</summary>
        public bool Sealed { get; set; }

        public float EffectiveHunger => Hunger > 0f ? Hunger : Calories / 8f;
        public float EffectiveRottenHours => RottenHours > 0f ? RottenHours : FreshHours * 2f;
        public bool Perishable => FreshHours > 0f;
    }

    /// <summary>A vessel that holds a fluid (millilitres in its <see cref="ItemState"/>; never stacks).</summary>
    public sealed class FluidContainerStats
    {
        public int CapacityMl { get; set; } = 500;

        /// <summary>Fluid groups it may hold ("water", "drink", "fuel", "oil", "paint", "any"). Empty = any drinkable.</summary>
        public string[] Accepts { get; set; } = Array.Empty<string>();

        /// <summary>Millilitres taken by one drink.</summary>
        public int SipMl { get; set; } = 250;

        /// <summary>The vessel can go on a fire (metal pots, kettles, canteens): boiling makes untreated water safe.</summary>
        public bool Heatproof { get; set; }

        /// <summary>Fluid it holds when found or made ("" = empty) and how much (0 = full).</summary>
        public string StartsWith { get; set; } = "";
        public int StartsMl { get; set; }

        public bool AcceptsGroup(string group)
        {
            if (Accepts == null || Accepts.Length == 0) return group == "water" || group == "drink";
            foreach (string a in Accepts)
                if (a == "any" || string.Equals(a, group, StringComparison.Ordinal)) return true;
            return false;
        }
    }

    /// <summary>Where a worn item goes. One item per slot; <see cref="Back"/> is the carried backpack.</summary>
    public enum EquipSlot
    {
        None,
        Head,
        Face,
        Eyes,
        Neck,
        TorsoInner,
        TorsoOuter,
        Hands,
        Legs,
        Feet,
        Back,
        Belt,
        Wrist,
        Body,

        // Added with the catalogue (serialized by name, so appending keeps saves and content stable).
        TorsoMid,
        Underwear,
        Ears,
        Finger,
        Vest,
        ArmGuard,
        LegGuard
    }

    /// <summary>Clothing, armour and accessories. Protection values are percentages of an attack's harm stopped.</summary>
    public sealed class WearableStats
    {
        public EquipSlot Slot { get; set; }

        /// <summary>Degrees Celsius the garment adds to the temperature the wearer feels when dry.</summary>
        public float Insulation { get; set; }

        /// <summary>0..1: how much wind chill it blocks.</summary>
        public float Wind { get; set; }

        /// <summary>0..1: how much rain it keeps out (a raincoat 0.9, a T-shirt 0.05).</summary>
        public float Water { get; set; }

        /// <summary>Percent of scratch damage stopped where it covers.</summary>
        public float Scratch { get; set; }

        /// <summary>Percent of bite damage stopped where it covers.</summary>
        public float Bite { get; set; }

        /// <summary>Movement speed multiplier while worn (1 = none; heavy armour 0.9).</summary>
        public float Mobility { get; set; } = 1f;

        /// <summary>Kilograms more the wearer can carry, with ease and at most (a bag on the back; see <c>WornBags</c>).</summary>
        public float Carry { get; set; }

        /// <summary>Body parts it covers ("head", "torso", "arms", "hands", "legs", "feet", "neck", "face").</summary>
        public string[] Covers { get; set; } = Array.Empty<string>();

        /// <summary>Main colour and optional pattern drawn on the character.</summary>
        public string Pattern { get; set; } = "";
    }

    /// <summary>A bag, case or box that carries its own items (kept in its <see cref="ItemState.Contents"/>).</summary>
    public sealed class ContainerStats
    {
        public int Slots { get; set; } = 6;
        public float MaxWeight { get; set; } = 8f;

        /// <summary>0..1: share of the contents' weight that is not felt while carried (a frame pack 0.4).</summary>
        public float WeightReduction { get; set; }

        /// <summary>Where it is carried when equipped (<see cref="EquipSlot.Back"/>, <see cref="EquipSlot.Belt"/>), None = carried in a hand or stored.</summary>
        public EquipSlot Slot { get; set; }

        /// <summary>Item categories or tags it may hold (empty = anything that is not a container with contents).</summary>
        public string[] Accepts { get; set; } = Array.Empty<string>();
    }

    /// <summary>Something to read: a book, manual, magazine or newspaper.</summary>
    public sealed class ReadableStats
    {
        public string Subject { get; set; } = "";

        /// <summary>Game minutes of reading to finish it.</summary>
        public float Minutes { get; set; } = 60f;

        /// <summary>Volume within a series (1 = first); 0 = not part of a series.</summary>
        public int Volume { get; set; }

        /// <summary>Technology counted toward (<c>ReadItem</c> conditions) when finished.</summary>
        public string Teaches { get; set; } = "";

        /// <summary>Recipes it teaches when finished (each is then known even without its technology).</summary>
        public string[] Recipes { get; set; } = Array.Empty<string>();

        /// <summary>Stamina restored over the read (light reading relaxes).</summary>
        public float Relax { get; set; }
    }

    /// <summary>
    /// How an item looks: a shape archetype of the item model kit and its parameters. The same description gives
    /// the 3D model (world, hand, preview) and the inventory icon rendered from it (docs/items/ITEM_SYSTEM.md).
    /// </summary>
    public sealed class ItemArt
    {
        /// <summary>Shape archetype in the item model kit ("bottle", "axe", "shirt", ...).</summary>
        public string Shape { get; set; } = "";

        /// <summary>Colours (sRGB hex), meaning set by the shape (body, label, cap, ...).</summary>
        public string[] Colors { get; set; } = Array.Empty<string>();

        /// <summary>Numeric shape parameters (sizes in metres, proportions, counts).</summary>
        public Dictionary<string, float> P { get; set; } = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>Optional text or mark on a label (a letter, a cross, a number).</summary>
        public string Mark { get; set; } = "";

        public float Get(string key, float fallback) => P != null && P.TryGetValue(key, out float v) ? v : fallback;
        public string Color(int index, string fallback) => Colors != null && index < Colors.Length && !string.IsNullOrEmpty(Colors[index]) ? Colors[index] : fallback;
    }

    /// <summary>
    /// A firearm's game statistics (<see cref="FirearmRules"/>). Deliberately abstract: what it fires, how many rounds it
    /// holds, how hard and how far it hits, how loud it is and how often it jams. Nothing describes how one works.
    /// </summary>
    public sealed class FirearmStats
    {
        /// <summary>The round item it fires ("9mm_rounds", "shotgun_shells").</summary>
        public string Ammo { get; set; } = "";

        /// <summary>The detachable magazine item it takes; "" when it is loaded round by round (cylinder, tube, internal).</summary>
        public string Magazine { get; set; } = "";

        /// <summary>Rounds it holds when it takes no magazine.</summary>
        public int Capacity { get; set; } = 6;

        /// <summary>Damage of a hit within <see cref="Range"/> (an infected has about 60 health).</summary>
        public float Damage { get; set; } = 30f;

        /// <summary>Metres within which it hits reliably; hits fall off to twice this.</summary>
        public float Range { get; set; } = 25f;

        /// <summary>0..1: the chance to hit a target at point-blank range.</summary>
        public float Accuracy { get; set; } = 0.8f;

        /// <summary>Projectiles in one shot, each with <see cref="Damage"/> of its own (shot spreads; 1 for a single bullet).</summary>
        public int Pellets { get; set; } = 1;

        /// <summary>Keeps firing while the trigger is held.</summary>
        public bool Automatic { get; set; }

        /// <summary>Metres the shot is heard: the infected come to look.</summary>
        public float Noise { get; set; } = 50f;

        /// <summary>Seconds between shots.</summary>
        public float Cooldown { get; set; } = 0.5f;

        /// <summary>Seconds one reload keeps the survivor busy.</summary>
        public float ReloadSeconds { get; set; } = 2f;

        /// <summary>0..1: chance a shot jams in perfect condition; worn weapons jam more (<see cref="FirearmRules.JamChance"/>).</summary>
        public float JamChance { get; set; } = 0.01f;

        /// <summary>Accessory slots it takes ("optic", "rail", "barrel", "stock", "sling").</summary>
        public string[] Slots { get; set; } = Array.Empty<string>();
    }

    /// <summary>A detachable magazine: the round it holds and how many.</summary>
    public sealed class MagazineStats
    {
        public string Ammo { get; set; } = "";
        public int Capacity { get; set; } = 10;
    }

    /// <summary>
    /// A firearm accessory fitted to one of a weapon's slots: it changes the weapon's game statistics (reach, accuracy,
    /// handling, noise) or adds a light. It is clipped on and off whole; nothing about it is built or modified.
    /// </summary>
    public sealed class AttachmentStats
    {
        /// <summary>The slot it takes ("optic", "rail", "barrel", "stock", "sling").</summary>
        public string Slot { get; set; } = "optic";

        /// <summary>Weapon kinds it fits (the firearm's subcategory: "pistol", "revolver", "rifle", "shotgun"); empty = any.</summary>
        public string[] Fits { get; set; } = Array.Empty<string>();

        /// <summary>Metres added to the weapon's range.</summary>
        public float Range { get; set; }

        /// <summary>Added to the hit chance (0..1).</summary>
        public float Accuracy { get; set; }

        /// <summary>Multiplier on the time between shots (a recoil pad 0.85).</summary>
        public float Cooldown { get; set; } = 1f;

        /// <summary>Multiplier on reload time (ammunition straps 0.7).</summary>
        public float Reload { get; set; } = 1f;

        /// <summary>Metres lit while the weapon is held (a weapon light).</summary>
        public float LightRadius { get; set; }
    }

    /// <summary>A light carried by hand: what powers it, how far it lights and how long it lasts (<see cref="LightRules"/>).</summary>
    public sealed class LightStats
    {
        /// <summary>Metres lit around the survivor while it is on.</summary>
        public float Radius { get; set; } = 10f;

        /// <summary>Game hours it lasts from full while on.</summary>
        public float Hours { get; set; } = 8f;

        /// <summary>"battery", "fuel" (oil, propane) or "flame" (a candle or torch that burns itself away).</summary>
        public string Power { get; set; } = "battery";

        /// <summary>Item used up to refill it (fresh batteries, a propane cylinder); "" = it cannot be refilled.</summary>
        public string Refill { get; set; } = "";

        /// <summary>It is lit with a flame (a match, a lighter, a fire): candles, torches, oil and propane lanterns.</summary>
        public bool NeedsFlame { get; set; }

        /// <summary>It is gone when spent (a candle burnt down, a torch burnt out).</summary>
        public bool BurnsAway { get; set; }
    }

    /// <summary>Something that makes a flame: matches, lighters, a blowtorch (<see cref="FireStartRules"/>).</summary>
    public sealed class FireStarterStats
    {
        /// <summary>Flames it gives from full (matches in the box, lights of a lighter).</summary>
        public int Uses { get; set; } = 20;

        /// <summary>0..1: chance one try catches in dry, calm air (rain and wind lower it).</summary>
        public float Reliability { get; set; } = 0.9f;

        /// <summary>Item used up to refill it (lighter fluid, a propane cylinder, batteries); "" = thrown away when spent.</summary>
        public string Refill { get; set; } = "";
    }

    /// <summary>
    /// A seed, seed tuber or set: what it grows into in a planter bed or a tilled plot (<c>FarmingSystem</c>).
    /// </summary>
    public sealed class SeedStats
    {
        /// <summary>The item harvested (a cabbage, a wheat sheaf, roses).</summary>
        public string Crop { get; set; } = "";

        /// <summary>What stands in the field, where that is not called like what is cut from it: "Wheat" and its sheaves.</summary>
        public string Plant { get; set; } = "";

        /// <summary>Seconds of watered growth from planting to harvest.</summary>
        public float GrowSeconds { get; set; } = 900f;

        public int YieldMin { get; set; } = 2;
        public int YieldMax { get; set; } = 4;

        /// <summary>Seeds of its own kind the harvest gives back.</summary>
        public int SeedReturnMin { get; set; }
        public int SeedReturnMax { get; set; } = 1;

        /// <summary>A grain or fibre crop: cut with a reaping tool (scythe, sickle), or half of it is lost pulling it by hand.</summary>
        public bool Reap { get; set; }

        /// <summary>How the growing plant looks: leafy, grain, tall, vine or flower.</summary>
        public string Form { get; set; } = "leafy";
    }

    /// <summary>
    /// Something for keeping animals (<c>LivestockRules</c>): feed set down for them to eat from (<see cref="Servings"/> to a
    /// bag), a dish set down full of water, a leash to lead one on, or a bow tie for a prize animal.
    /// </summary>
    public sealed class AnimalSupplyStats
    {
        /// <summary><see cref="Feed"/>, <see cref="Water"/>, <see cref="Leash"/> or <see cref="Dress"/>.</summary>
        public string Use { get; set; } = Feed;

        /// <summary>For feed: how many times an animal eats its fill from one.</summary>
        public int Servings { get; set; } = 1;

        public const string Feed = "feed";
        public const string Water = "water";
        public const string Leash = "leash";
        public const string Dress = "dress";
    }

    /// <summary>Something put on a growing crop: fertiliser feeds it, mulch keeps its soil moist, a spray or repellent keeps pests off it.</summary>
    public sealed class GardenStats
    {
        /// <summary>
        /// <see cref="Fertilize"/> (it grows faster), <see cref="Mulch"/> (the soil dries at half the pace) or
        /// <see cref="Protect"/> (pests take none of the harvest).
        /// </summary>
        public string Effect { get; set; } = Fertilize;

        /// <summary>Plots one item treats; a sprayer with more than one is kept and empties a little each time (its state's Spent).</summary>
        public int Uses { get; set; } = 1;

        /// <summary>What is left when it is used up ("" = nothing; the empty sprayer for a spray).</summary>
        public string Empty { get; set; } = "";

        public const string Fertilize = "fertilize";
        public const string Protect = "protect";
        public const string Mulch = "mulch";
    }

    /// <summary>
    /// Fishing tackle (<c>FishingRules</c>): a rod or a net to fish with, a hook or a lure for the rod's line, a float that
    /// shows a bite, and bait that draws fish. A rod needs a hook or a lure carried; a net needs nothing else.
    /// </summary>
    public sealed class TackleStats
    {
        /// <summary>rod, net, hook, lure, float or bait.</summary>
        public string Role { get; set; } = "";

        /// <summary>Added to the chance that a cast brings something in (0..1).</summary>
        public float Bonus { get; set; }

        /// <summary>For a hook or a lure: the chance it is lost with each fish landed (a snapped line, a swallowed hook).</summary>
        public float LossChance { get; set; }

        /// <summary>Every role a piece of tackle can have.</summary>
        public static readonly string[] Roles = { "rod", "net", "hook", "lure", "float", "bait" };
    }

    /// <summary>
    /// A trap for small game (<c>TrapRules</c>): set on the ground from the backpack, it catches one of <see cref="Catches"/>
    /// now and then, sooner when baited with food, and holds it until it is checked.
    /// </summary>
    public sealed class TrapStats
    {
        /// <summary>Item ids of what it can catch (dead small animals).</summary>
        public string[] Catches { get; set; } = Array.Empty<string>();

        /// <summary>The mean game hours to a catch while it is baited; unbaited it takes three times as long.</summary>
        public float Hours { get; set; } = 12f;

        /// <summary>The structure it becomes when set.</summary>
        public string Sets { get; set; } = "";
    }

    /// <summary>
    /// Camping gear (<c>CampRules</c>): a sleeping bag laid out or a tent pitched from the backpack becomes a bed (a
    /// respawn point, and a bed a colonist can claim); a tent also shelters what is under it. Packed up, it comes back.
    /// </summary>
    public sealed class CampStats
    {
        /// <summary>The structure it becomes when laid out or pitched.</summary>
        public string Pitches { get; set; } = "";

        /// <summary>Morale a colonist sleeping in it gets on top of having a bed (a warm bag, a dry tent).</summary>
        public float Comfort { get; set; }
    }

    /// <summary>
    /// Something that makes a settlement feel lived in (games, toys, tableware, decorations, things to wash with): while one
    /// is in the settlement's storage, colonists' morale rises by its kind's points (<c>MoraleRules</c>). Each kind counts
    /// once, however many of it there are.
    /// </summary>
    public sealed class ComfortStats
    {
        /// <summary>One of the <see cref="Kinds"/>.</summary>
        public string Kind { get; set; } = "";

        /// <summary>
        /// Not a comfort but a condition some comforts need (<see cref="ComfortKind.Needs"/>): the settlement has running
        /// water, a water pump with power near its storage (<see cref="FurnitureRules.HasRunningWater"/>).
        /// </summary>
        public const string RunningWater = "running_water";

        /// <summary>Every comfort kind: its id, the morale it adds and how colonists put it.</summary>
        public static readonly ComfortKind[] Kinds =
        {
            new ComfortKind("games", 3f, "games for the evenings"),
            new ComfortKind("hygiene", 3f, "things to wash and groom with"),
            new ComfortKind("sport", 2f, "sports gear to play with"),
            new ComfortKind("decor", 2f, "decorations about the place"),
            new ComfortKind("tableware", 2f, "plates and cutlery"),
            new ComfortKind("toys", 1f, "toys about the place"),
            new ComfortKind("curios", 1f, "curiosities to look at"),
            new ComfortKind("writing", 1f, "paper and pens"),
            new ComfortKind("screens", 3f, "a screen to watch in the evenings", true),
            new ComfortKind("films", 2f, "films to watch", true, "screens"),
            new ComfortKind("music", 2f, "music to listen to", true),
            new ComfortKind("headphones", 1f, "headphones for a quiet hour", true, "music"),
            new ComfortKind("grooming", 1f, "a hair dryer that works", true),
            new ComfortKind("cosmetics", 1f, "makeup and a mirror to look their best"),
            new ComfortKind("instruments", 2f, "an instrument to play in the evenings"),
            new ComfortKind("band", 2f, "an electric guitar and power to plug it in", true),
            new ComfortKind("instrument_kit", 1f, "picks, sticks and a tuning fork for the instruments", false, "instruments"),
            new ComfortKind("tobacco", 2f, "tobacco for the smokers"),
            new ComfortKind("pipes", 1f, "a pipe to smoke, with tobacco for it", false, "tobacco"),
            // Furniture set down at the settlement (FurnitureRules), not kept in store.
            new ComfortKind("seating", 2f, "somewhere to sit down"),
            new ComfortKind("tables", 2f, "a table to eat at"),
            new ComfortKind("counters", 1f, "a counter to prepare food on"),
            new ComfortKind("plants", 1f, "green things growing about the place"),
            new ComfortKind("pictures", 2f, "pictures on the walls"),
            new ComfortKind("memorials", 1f, "a place to remember the dead"),
            new ComfortKind("lamps", 1f, "lamplight in the evenings", true),
            new ComfortKind("appliances", 1f, "toast and hot coffee in the mornings", true),
            new ComfortKind("washroom", 2f, "a washroom with running water", false, RunningWater),
            new ComfortKind("latrine", 1f, "a proper toilet"),
            new ComfortKind("laundry", 1f, "dishes and clothes washed by machine", true, RunningWater),
            new ComfortKind("amusements", 2f, "an arcade machine or a jukebox to play", true),
            new ComfortKind("stage", 1f, "a stage set up with amplifiers", true, "instruments"),
            new ComfortKind("fitness", 1f, "somewhere to keep fit"),
            new ComfortKind("infirmary", 1f, "a sickbay with proper equipment"),
            new ComfortKind("ventilation", 1f, "fresh air from a fan that runs", true),
            // Animals kept at the settlement (LivestockRules), not kept in store.
            new ComfortKind("animals", 2f, "animals to look after"),
            new ComfortKind("prize_animal", 1f, "a prize animal in a bow tie", false, "animals"),
        };

        /// <summary>The kind with id <paramref name="id"/>, or null.</summary>
        public static ComfortKind KindOf(string id)
        {
            foreach (ComfortKind k in Kinds)
                if (k.Id == id) return k;
            return null;
        }
    }

    /// <summary>
    /// A comfort kind (<see cref="ComfortStats.Kinds"/>): its id, morale points and the reason colonists give; whether it
    /// needs the settlement to have power (a screen, a music player), and another kind it is no use without (films need a
    /// screen, headphones a player).
    /// </summary>
    public sealed class ComfortKind
    {
        public ComfortKind(string id, float points, string reason, bool powered = false, string needs = "")
        {
            Id = id;
            Points = points;
            Reason = reason;
            Powered = powered;
            Needs = needs ?? "";
        }

        public string Id { get; }
        public float Points { get; }
        public string Reason { get; }
        public bool Powered { get; }
        public string Needs { get; }

        /// <summary>Whether it cheers a settlement with <paramref name="comforts"/> in store and <paramref name="powered"/> or not.</summary>
        public bool Counts(ICollection<string> comforts, bool powered) =>
            comforts != null && comforts.Contains(Id) && (!Powered || powered) && (Needs.Length == 0 || comforts.Contains(Needs));
    }

    /// <summary>Where an item turns up in the world: a loot context, its weight in that context's pool and the amount.</summary>
    public sealed class ItemLoot
    {
        /// <summary>A loot context ("kitchen", "fridge", "garage", ...; see <c>LootContexts</c>).</summary>
        public string In { get; set; } = "";
        public float Weight { get; set; } = 1f;
        public int Min { get; set; } = 1;
        public int Max { get; set; } = 1;
    }
}
