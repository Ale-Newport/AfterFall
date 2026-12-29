using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Animals
{
    /// <summary>What an animal is about.</summary>
    public enum AnimalActivity
    {
        /// <summary>Wandering and cropping the grass round where it lives.</summary>
        Grazing,

        /// <summary>On the survivor's lead, walking after them.</summary>
        Following,

        /// <summary>Walking to a feeder and eating from it.</summary>
        Eating,

        /// <summary>Walking to a water dish and drinking from it.</summary>
        Drinking
    }

    /// <summary>A kind of livestock: what it is called and what it gives.</summary>
    public sealed class AnimalKind
    {
        public AnimalKind(string id, string name, string woolItem, int woolYield, float fleeceDays, string[] names)
        {
            Id = id;
            Name = name;
            WoolItem = woolItem;
            WoolYield = woolYield;
            FleeceDays = fleeceDays;
            Names = names;
        }

        public string Id { get; }

        /// <summary>The kind in words ("sheep").</summary>
        public string Name { get; }

        /// <summary>The item a full fleece is shorn into.</summary>
        public string WoolItem { get; }

        /// <summary>How much of <see cref="WoolItem"/> a full fleece gives.</summary>
        public int WoolYield { get; }

        /// <summary>Game days a shorn animal that is fed and watered takes to grow a full fleece.</summary>
        public float FleeceDays { get; }

        /// <summary>Names the world's animals of this kind are given.</summary>
        public string[] Names { get; }
    }

    /// <summary>The kinds of livestock in the world.</summary>
    public static class AnimalKinds
    {
        public const string SheepId = "sheep";

        public static readonly AnimalKind Sheep = new AnimalKind(SheepId, "sheep", "wool", 4, 3f, new[]
        {
            "Clover", "Bramble", "Dot", "Mabel", "Pudding", "Thistle", "Hazel", "Nettle", "Biscuit", "Daisy", "Fern", "Moss", "Sorrel", "Tansy"
        });

        public static readonly AnimalKind[] All = { Sheep };

        /// <summary>The kind with id <paramref name="id"/>, or null.</summary>
        public static AnimalKind Get(string id)
        {
            foreach (AnimalKind k in All)
                if (k.Id == id) return k;
            return null;
        }
    }

    /// <summary>
    /// A head of livestock (<see cref="LivestockRules"/>): a stray grazing where the world put it, or one led home on a leash
    /// and kept at the settlement, where it eats from a feeder, drinks from a water dish and grows a fleece to shear.
    /// </summary>
    public sealed class AnimalState
    {
        public EntityId Id { get; set; }

        /// <summary>Its <see cref="AnimalKind"/> id.</summary>
        public string Kind { get; set; } = AnimalKinds.SheepId;

        public string Name { get; set; } = "";

        /// <summary>The layout seed that made it ("" for none): every seeded animal is made once per world, also in old saves.</summary>
        public string SeedKey { get; set; } = "";

        public Vec3 Position { get; set; }
        public float Yaw { get; set; }

        /// <summary>Where it grazes round: the field it was found in, or where it was let off the lead.</summary>
        public Vec3 Home { get; set; }

        /// <summary>Kept at a settlement: it gets hungry and thirsty there, and wanders off if nobody feeds it.</summary>
        public bool Kept { get; set; }

        /// <summary>On the survivor's lead.</summary>
        public bool Led { get; set; }

        /// <summary>The leash clipped to it ("" for none); it stays clipped on when the lead slips out of the survivor's hand.</summary>
        public string Leash { get; set; } = "";

        /// <summary>The bow tie it wears ("" for none).</summary>
        public string BowTie { get; set; } = "";

        /// <summary>0..1: how well fed it is (1 = full).</summary>
        public float Fed { get; set; } = 1f;

        /// <summary>0..1: how much it has drunk (1 = no thirst).</summary>
        public float Watered { get; set; } = 1f;

        /// <summary>0..1: how much fleece has grown since it was last shorn.</summary>
        public float Fleece { get; set; }

        /// <summary>Game hours a kept animal has gone with nothing to eat or drink.</summary>
        public double NeglectHours { get; set; }

        public AnimalActivity Activity { get; set; }

        /// <summary>Where it is walking.</summary>
        public Vec3 MoveTarget { get; set; }

        /// <summary>The feeder or water dish it is walking to (eating, drinking).</summary>
        public EntityId Target { get; set; }

        /// <summary>Simulation time until which it stays where it is (grazing on a spot, eating).</summary>
        public double Until { get; set; }

        /// <summary>How many grazing spots it has chosen: the count keys its own random stream, so a save resumes it.</summary>
        public int Steps { get; set; }
    }

    /// <summary>Moves an animal toward its <see cref="AnimalState.MoveTarget"/> (straight in tests; on the NavMesh in the game).</summary>
    public interface IAnimalMovement
    {
        /// <summary>Advances toward the target; returns true once within <paramref name="arriveDistance"/>.</summary>
        bool Step(AnimalState a, float speed, float arriveDistance, float dt);
    }

    /// <summary>Straight-line movement over the ground.</summary>
    public sealed class DirectAnimalMovement : IAnimalMovement
    {
        public Func<Vec3, float> GroundHeight { get; set; }

        public bool Step(AnimalState a, float speed, float arriveDistance, float dt)
        {
            Vec3 delta = a.MoveTarget - a.Position;
            delta.Y = 0f;
            float dist = delta.Magnitude;
            if (dist <= arriveDistance) return true;
            float step = Math.Min(dist - arriveDistance, speed * dt);
            Vec3 next = a.Position + delta.Normalized * step;
            if (GroundHeight != null) next.Y = GroundHeight(next);
            a.Position = next;
            a.Yaw = (float)(Math.Atan2(delta.X, delta.Z) * 180.0 / Math.PI);
            return dist - step <= arriveDistance + 1e-3f;
        }
    }

    /// <summary>
    /// Animal husbandry. Sheep graze where the world put them; a leash (<see cref="AnimalSupplyStats.Leash"/>) clipped to one
    /// leads it after the survivor, and let off the lead within <see cref="FurnitureRules.Reach"/> of the settlement's storage it
    /// is kept there. A kept animal gets hungry and thirsty: it walks to a feed bag set down within <see cref="SupplyReach"/> of
    /// where it lives and eats a serving, and to a water dish and drinks. Fed and watered, it grows a fleece over
    /// <see cref="AnimalKind.FleeceDays"/>, sheared with sheep shears (tool action <see cref="ShearAction"/>; electric ones spend
    /// their charge) into wool. Kept animals cheer the settlement, a prize one in a bow tie more so; one left a day without
    /// food or water wanders off.
    /// </summary>
    public static class LivestockRules
    {
        /// <summary>The tool action of sheep shears.</summary>
        public const string ShearAction = "shear";

        /// <summary>The building a feed bag is set down as.</summary>
        public const string Feeder = "placed_feeder";

        /// <summary>The building a water dish is set down as.</summary>
        public const string WaterDish = "placed_water_dish";

        /// <summary>How close the survivor must be to lead, shear or dress an animal (m).</summary>
        public const float Reach = 3.6f;

        /// <summary>The lead slips out of the survivor's hand beyond this distance (m).</summary>
        public const float SlipDistance = 16f;

        /// <summary>How far behind the survivor a led animal walks (m).</summary>
        public const float FollowDistance = 2.2f;

        /// <summary>How far from where it lives a stray wanders to graze (m).</summary>
        public const float GrazeRadius = 7f;

        /// <summary>How far from where it lives a kept animal wanders (m).</summary>
        public const float PenRadius = 9f;

        /// <summary>Feeders and water dishes within this distance of where a kept animal lives are its own (m).</summary>
        public const float SupplyReach = 20f;

        /// <summary>Game hours from full to empty.</summary>
        public const float HungerHours = 16f;

        /// <summary>Game hours from no thirst to parched.</summary>
        public const float ThirstHours = 10f;

        /// <summary>Below this it goes to eat or drink.</summary>
        public const float NeedBelow = 0.5f;

        /// <summary>Game hours a kept animal goes without food or water before it wanders off.</summary>
        public const float NeglectLimitHours = 24f;

        /// <summary>Millilitres one drink takes from a water dish.</summary>
        public const int DrinkMl = 400;

        /// <summary>The least fleece worth shearing.</summary>
        public const float MinFleece = 0.25f;

        /// <summary>How far a neglected animal walks off (m).</summary>
        public const float WanderOffDistance = 45f;

        /// <summary>Animals farther than this from the survivor stand still (their needs still pass).</summary>
        public const float SimRadius = 160f;

        public const float WalkSpeed = 1.1f;
        public const float TrotSpeed = 3.2f;
        public const float RunSpeed = 7.6f;

        /// <summary>Seconds it eats or drinks.</summary>
        public const float EatSeconds = 6f;

        /// <summary>How far from the feed or the water the middle of an animal stands that eats or drinks there: the muzzle reaches it (m).</summary>
        public const float SupplyDistance = 0.95f;

        public static AnimalKind KindOf(AnimalState a) => AnimalKinds.Get(a?.Kind) ?? AnimalKinds.Sheep;

        /// <summary>"Clover the sheep".</summary>
        public static string Called(AnimalState a) => $"{a.Name} the {KindOf(a).Name}";

        /// <summary>The animal-supply use of an item ("" when it has none).</summary>
        public static string UseOf(ItemDefinition d) => d?.Animal?.Use ?? "";

        // ------------------------------------------------------------------ the world's animals

        /// <summary>Creates the animal a layout seed describes.</summary>
        public static AnimalState NewAnimal(WorldState world, AnimalSeed seed)
        {
            AnimalKind kind = AnimalKinds.Get(seed.Kind) ?? AnimalKinds.Sheep;
            string name = seed.Name;
            if (string.IsNullOrEmpty(name))
            {
                var rng = DeterministicRandom.Derive(world.Seed, "animal:" + seed.Key);
                name = kind.Names[rng.Range(0, kind.Names.Length)];
            }
            var a = new AnimalState
            {
                Id = world.Ids.Allocate(), Kind = kind.Id, Name = name, SeedKey = seed.Key ?? "", Position = seed.Position, Home = seed.Position,
                Yaw = seed.Yaw, MoveTarget = seed.Position, Fleece = Math.Max(0f, Math.Min(1f, seed.Fleece))
            };
            world.AddAnimal(a);
            return a;
        }

        /// <summary>Creates the keyed animals of <paramref name="seeds"/> the world does not have yet; returns how many.</summary>
        public static int Seed(WorldState world, List<AnimalSeed> seeds)
        {
            if (seeds == null || seeds.Count == 0) return 0;
            var present = new HashSet<string>(StringComparer.Ordinal);
            foreach (AnimalState a in world.Animals.Values)
                if (a.SeedKey.Length > 0) present.Add(a.SeedKey);
            int made = 0;
            foreach (AnimalSeed s in seeds)
            {
                if (string.IsNullOrEmpty(s.Key) || !present.Add(s.Key)) continue;
                NewAnimal(world, s);
                made++;
            }
            return made;
        }

        /// <summary>True within <see cref="FurnitureRules.Reach"/> of a store the survivor built (a crate, a chest of drawers).</summary>
        public static bool AtSettlement(WorldState world, Vec3 p)
        {
            foreach (Structure s in world.StructuresNear(p, FurnitureRules.Reach))
                if (s.PlayerBuilt && s.IsComplete && s.Storage != null && !s.IsGear && Vec3.DistanceXZ(s.Position, p) <= FurnitureRules.Reach) return true;
            return false;
        }

        // ------------------------------------------------------------------ the lead

        /// <summary>
        /// Takes <paramref name="a"/> on the lead: a leash already clipped to it is picked up again; otherwise one from
        /// <paramref name="inv"/> is clipped on.
        /// </summary>
        public static OpResult Lead(WorldState world, AnimalState a, Inventory inv)
        {
            if (a == null) return OpResult.Fail("missing", "There is no animal there.");
            if (a.Led) return OpResult.Fail("led", $"{a.Name} is already on your lead.");
            foreach (AnimalState o in world.Animals.Values)
                if (o.Led) return OpResult.Fail("hands_full", $"You already lead {o.Name}: let {o.Name} go first.");
            if (a.Leash.Length == 0)
            {
                int slot = FindUse(inv, AnimalSupplyStats.Leash);
                if (slot < 0) return OpResult.Fail("no_leash", $"You need a leash to lead the {KindOf(a).Name}.");
                ItemStack taken = inv.TakeFromSlot(slot, 1);
                if (taken.IsEmpty) return OpResult.Fail("reserved", "The leash is set aside.");
                a.Leash = taken.ItemId;
            }
            a.Led = true;
            a.Activity = AnimalActivity.Following;
            a.Target = EntityId.None;
            world.MarkChanged();
            return OpResult.Success($"You clip the {Names.Common(inv.Catalog.NameOf(a.Leash))} to {a.Name}'s collar: {a.Name} follows you.");
        }

        /// <summary>
        /// Lets <paramref name="a"/> off the lead where it stands and takes the leash back into <paramref name="inv"/>. Let go at the
        /// settlement it is kept there; anywhere else it grazes where it is.
        /// </summary>
        public static OpResult LetGo(WorldState world, AnimalState a, Inventory inv)
        {
            if (a == null || !a.Led) return OpResult.Fail("not_led", "It is not on your lead.");
            if (a.Leash.Length > 0)
            {
                if (inv == null || !inv.TryAdd(a.Leash, 1)) return OpResult.Fail("inventory_full", "No room in your backpack for the leash.");
                a.Leash = "";
            }
            bool was = a.Kept;
            Settle(world, a);
            world.MarkChanged();
            if (a.Kept) return OpResult.Success(was ? $"You let {a.Name} off the lead at the settlement." : $"You let {a.Name} off the lead: {a.Name} is the settlement's now. Set down feed and water near here.");
            return OpResult.Success($"You let {a.Name} off the lead: {a.Name} grazes here.");
        }

        /// <summary>Off the lead where it stands: kept at a settlement, a stray anywhere else.</summary>
        private static void Settle(WorldState world, AnimalState a)
        {
            a.Led = false;
            a.Home = a.Position;
            a.MoveTarget = a.Position;
            a.Activity = AnimalActivity.Grazing;
            a.Target = EntityId.None;
            a.Until = 0.0;
            a.Kept = AtSettlement(world, a.Position);
            if (a.Kept) return;
            a.Fed = 1f;
            a.Watered = 1f;
            a.NeglectHours = 0.0;
        }

        // ------------------------------------------------------------------ shearing

        /// <summary>The first shearing tool in <paramref name="sources"/> that can still cut (not broken, not flat), or not found.</summary>
        public static ToolRef FindShears(IReadOnlyList<Inventory> sources, out string why)
        {
            why = "You need sheep shears.";
            foreach (Inventory inv in sources)
            {
                if (inv == null) continue;
                for (int i = 0; i < inv.SlotsAtHand; i++)
                {
                    ItemStack st = inv.GetSlot(i);
                    if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition d) || d.Tool == null || !d.Tool.Can(ShearAction)) continue;
                    if (d.HasDurability && st.Durability <= 0) continue;
                    if (d.Tool.Charges > 0 && LightRules.Spent(st) >= 0.999f)
                    {
                        why = $"The {Names.Common(d.Name)} are flat: fit {inv.Catalog.NameOf(d.Tool.Recharge)}.";
                        continue;
                    }
                    return new ToolRef { Inventory = inv, Slot = i };
                }
            }
            return new ToolRef { Slot = -1 };
        }

        /// <summary>How much wool <paramref name="a"/>'s fleece gives now (an electric clipper shears closer: one more).</summary>
        public static int WoolFrom(AnimalState a, bool electric)
        {
            int n = (int)Math.Round(a.Fleece * KindOf(a).WoolYield);
            return Math.Max(1, n + (electric ? 1 : 0));
        }

        /// <summary>
        /// Shears <paramref name="a"/> with the shears found in <paramref name="sources"/>: its fleece comes off as
        /// <paramref name="wool"/> of <see cref="AnimalKind.WoolItem"/> (the caller gives it to the survivor). Hand shears wear;
        /// electric ones spend a charge.
        /// </summary>
        public static OpResult Shear(AnimalState a, IReadOnlyList<Inventory> sources, out ItemAmount wool)
        {
            wool = new ItemAmount("", 0);
            if (a == null) return OpResult.Fail("missing", "There is no animal there.");
            AnimalKind kind = KindOf(a);
            if (string.IsNullOrEmpty(kind.WoolItem)) return OpResult.Fail("no_fleece", $"A {kind.Name} has no fleece.");
            if (a.Fleece < MinFleece)
                return OpResult.Fail("short", $"{a.Name}'s fleece is too short to shear ({a.Fleece * 100f:0}% grown).");
            ToolRef shears = FindShears(sources, out string why);
            if (!shears.Found) return OpResult.Fail("no_shears", why);
            ItemDefinition def = shears.Inventory.Catalog.Get(shears.ItemId);
            bool electric = def.Tool.Charges > 0;
            int n = WoolFrom(a, electric);
            if (electric)
            {
                ItemStack st = shears.Inventory.GetSlot(shears.Slot);
                ItemState state = st.State ?? ItemState.Default;
                float spent = Math.Min(1f, state.Spent + 1f / def.Tool.Charges);
                shears.Inventory.SetSlotRaw(shears.Slot, st.WithState(state.WithSpent(spent)));
            }
            bool broke = !electric && ToolActions.Wear(shears);
            a.Fleece = 0f;
            wool = new ItemAmount(kind.WoolItem, n);
            string tool = Names.Common(def.Name);
            string flat = electric && LightRules.Spent(shears.Inventory.GetSlot(shears.Slot)) >= 0.999f ? $" The {tool} are flat now." : "";
            return OpResult.Success($"You shear {a.Name} with the {tool}: {Names.Counted(n, Names.Common(shears.Inventory.Catalog.NameOf(kind.WoolItem)))}." +
                                    (broke ? $" The {tool} break." : flat));
        }

        // ------------------------------------------------------------------ bow ties

        /// <summary>Ties the bow tie in <paramref name="slot"/> on <paramref name="a"/> (one it wore comes back).</summary>
        public static OpResult Dress(WorldState world, AnimalState a, Inventory inv, int slot)
        {
            if (a == null) return OpResult.Fail("missing", "There is no animal there.");
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition d) || UseOf(d) != AnimalSupplyStats.Dress)
                return OpResult.Fail("not_dress", "That is nothing an animal wears.");
            if (!a.Kept && !a.Led) return OpResult.Fail("stray", $"{a.Name} shies away: lead {a.Name} home first.");
            ItemStack taken = inv.TakeFromSlot(slot, 1);
            if (taken.IsEmpty) return OpResult.Fail("reserved", $"The {Names.Common(d.Name)} is set aside.");
            string old = a.BowTie;
            a.BowTie = taken.ItemId;
            if (old.Length > 0 && !inv.TryAdd(old, 1))
            {
                inv.TryAdd(taken.ItemId, 1);
                a.BowTie = old;
                return OpResult.Fail("inventory_full", "No room in your backpack for the bow tie it wears.");
            }
            world.MarkChanged();
            return OpResult.Success($"You tie the {Names.Common(d.Name)} on {a.Name}: a prize {KindOf(a).Name} now.");
        }

        /// <summary>Takes <paramref name="a"/>'s bow tie off into <paramref name="inv"/>.</summary>
        public static OpResult Undress(WorldState world, AnimalState a, Inventory inv)
        {
            if (a == null || a.BowTie.Length == 0) return OpResult.Fail("bare", "It wears nothing.");
            if (inv == null || !inv.TryAdd(a.BowTie, 1)) return OpResult.Fail("inventory_full", "No room in your backpack for the bow tie.");
            string name = Names.Common(inv.Catalog.NameOf(a.BowTie));
            a.BowTie = "";
            world.MarkChanged();
            return OpResult.Success($"You untie the {name} from {a.Name}.");
        }

        // ------------------------------------------------------------------ feed and water

        /// <summary>A feeder's servings left, or a water dish's millilitres.</summary>
        public static int Left(ContentDatabase content, Structure s)
        {
            if (s == null || !content.Items.TryGet(s.SourceItem ?? "", out ItemDefinition d) || d.Animal == null) return 0;
            ItemState st = s.SourceState ?? ItemState.Default;
            if (s.DefId == Feeder) return (int)Math.Round(Math.Max(1, d.Animal.Servings) * (1f - st.Spent));
            if (s.DefId == WaterDish) return st.FluidMl;
            return 0;
        }

        /// <summary>The supply of <paramref name="use"/> (feed or water) nearest <paramref name="a"/>'s home with some left, or null.</summary>
        public static Structure SupplyFor(WorldState world, ContentDatabase content, AnimalState a, string use)
        {
            string defId = use == AnimalSupplyStats.Feed ? Feeder : WaterDish;
            int need = use == AnimalSupplyStats.Feed ? 1 : DrinkMl;
            Structure best = null;
            float bestD = float.MaxValue;
            foreach (Structure s in world.StructuresNear(a.Home, SupplyReach))
            {
                if (s.DefId != defId || !s.IsComplete || Left(content, s) < need) continue;
                float d = Vec3.DistanceXZ(s.Position, a.Home);
                if (d > SupplyReach || d > bestD) continue;
                if (d == bestD && best != null && s.Id.Value > best.Id.Value) continue;
                best = s;
                bestD = d;
            }
            return best;
        }

        /// <summary>Eats a serving from <paramref name="feeder"/>; the empty bag is gone once the last is eaten.</summary>
        public static bool Eat(WorldState world, ContentDatabase content, AnimalState a, Structure feeder, Action<string> notify)
        {
            if (feeder == null || Left(content, feeder) < 1) return false;
            ItemDefinition d = content.Items.Get(feeder.SourceItem);
            ItemState st = feeder.SourceState ?? ItemState.Default;
            float spent = st.Spent + 1f / Math.Max(1, d.Animal.Servings);
            a.Fed = 1f;
            if (spent >= 0.999f)
            {
                world.RemoveStructure(feeder.Id);
                notify?.Invoke($"{a.Name} ate the last of the {Names.Common(d.Name)}: set down another.");
                return true;
            }
            feeder.SourceState = st.WithSpent(spent);
            world.MarkChanged();
            return true;
        }

        /// <summary>Drinks <see cref="DrinkMl"/> from <paramref name="dish"/>.</summary>
        public static bool Drink(WorldState world, ContentDatabase content, AnimalState a, Structure dish)
        {
            if (dish == null || Left(content, dish) < DrinkMl) return false;
            ItemState st = dish.SourceState ?? ItemState.Default;
            int left = st.FluidMl - DrinkMl;
            dish.SourceState = ItemState.Normalize(left > 0 ? st.WithFluid(st.Fluid, left) : st.WithFluid(null, 0));
            a.Watered = 1f;
            world.MarkChanged();
            return true;
        }

        /// <summary>A bottle of clean water from the pumps (a ration, not a vessel): it pours <see cref="BottleMl"/> into a dish.</summary>
        public const string BottledWater = "water_bottle";

        /// <summary>What a bottle of water leaves once poured out.</summary>
        public const string EmptyBottle = "empty_bottle";

        /// <summary>The water in a <see cref="BottledWater"/>.</summary>
        public const int BottleMl = 500;

        /// <summary>Why water cannot be poured into <paramref name="dish"/> from <paramref name="inv"/> ("" if it can).</summary>
        public static string DishProblem(ContentDatabase content, Structure dish, Inventory inv) => FindWater(content, dish, inv, out _, out _);

        /// <summary>The slot of the first vessel in <paramref name="inv"/> whose water fits <paramref name="dish"/>; "" or why not.</summary>
        public static string FindWater(ContentDatabase content, Structure dish, Inventory inv, out int slot, out ItemDefinition dishDef)
        {
            slot = -1;
            dishDef = null;
            if (dish == null || dish.DefId != WaterDish || !content.Items.TryGet(dish.SourceItem ?? "", out dishDef) || dishDef.Fluid == null)
                return "That is no water dish.";
            ItemState there = dish.SourceState ?? ItemState.Default;
            if (dishDef.Fluid.CapacityMl - there.FluidMl <= 0) return $"The {Names.Common(dishDef.Name)} is full.";
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack st = inv.GetSlot(i);
                string fluid = FluidRules.FluidOf(st);
                if (fluid == null || FluidRules.Contents(st) <= 0 || !content.Fluids.TryGetValue(fluid, out FluidDefinition f) || f.Group != "water") continue;
                if (there.Fluid != null && there.Fluid != fluid) continue;
                slot = i;
                return "";
            }
            if (there.Fluid == null || there.Fluid == "water")
                for (int i = 0; i < inv.SlotsAtHand; i++)
                    if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == BottledWater)
                    {
                        slot = i;
                        return "";
                    }
            return "You carry no water to pour in it.";
        }

        /// <summary>
        /// Pours water into a water dish set down: from the first vessel in <paramref name="inv"/> that holds some, else a bottle
        /// of water.
        /// </summary>
        public static OpResult FillDish(ContentDatabase content, Structure dish, Inventory inv)
        {
            string why = FindWater(content, dish, inv, out int i, out ItemDefinition d);
            if (why.Length > 0) return OpResult.Fail("cannot_pour", why);
            ItemState there = dish.SourceState ?? ItemState.Default;
            int room = d.Fluid.CapacityMl - there.FluidMl;
            ItemStack st = inv.GetSlot(i);
            if (st.ItemId == BottledWater)
            {
                // A bottle is poured out whole (what does not fit runs over) and leaves an empty bottle.
                ItemStack bottle = inv.TakeFromSlot(i, 1);
                if (bottle.IsEmpty) return OpResult.Fail("reserved", "The water is set aside.");
                if (!inv.TryAdd(EmptyBottle, 1))
                {
                    inv.PutBack(bottle);
                    return OpResult.Fail("inventory_full", "Make room for the empty bottle first.");
                }
                int poured = Math.Min(room, BottleMl);
                dish.SourceState = there.WithFluid("water", there.FluidMl + poured);
                return OpResult.Success($"You pour a bottle of water into the {Names.Common(d.Name)} ({poured} ml).");
            }
            string fluid = FluidRules.FluidOf(st);
            FluidDefinition f = content.Fluids[fluid];
            int amount = Math.Min(room, FluidRules.Contents(st));
            int left = FluidRules.Contents(st) - amount;
            inv.SetSlotRaw(i, st.WithState(ItemState.Normalize(left > 0 ? st.State.WithFluid(fluid, left) : st.State.WithFluid(null, 0))));
            dish.SourceState = there.WithFluid(fluid, there.FluidMl + amount);
            return OpResult.Success($"You pour {amount} ml of {f.Name.ToLowerInvariant()} into the {Names.Common(d.Name)} from the {Names.Common(inv.Catalog.NameOf(st.ItemId))}.");
        }

        // ------------------------------------------------------------------ morale

        /// <summary>
        /// Adds the animal comforts of the settlement round <paramref name="storages"/> to <paramref name="comforts"/>: animals to
        /// look after (one kept there), and a prize animal (one of them in a bow tie).
        /// </summary>
        public static void Gather(WorldState world, IEnumerable<Structure> storages, ICollection<string> comforts)
        {
            if (world.Animals.Count == 0) return;
            foreach (Structure store in storages)
                foreach (AnimalState a in world.Animals.Values)
                {
                    if (!a.Kept || Vec3.DistanceXZ(a.Position, store.Position) > FurnitureRules.Reach + PenRadius) continue;
                    comforts.Add(Comforts.Animals);
                    if (a.BowTie.Length > 0) comforts.Add(Comforts.PrizeAnimal);
                }
        }

        /// <summary>The comfort kinds kept animals give (<see cref="ComfortStats.Kinds"/>).</summary>
        public static class Comforts
        {
            public const string Animals = "animals";
            public const string PrizeAnimal = "prize_animal";
        }

        internal static int FindUse(Inventory inv, string use)
        {
            if (inv == null) return -1;
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (!st.IsEmpty && inv.Catalog.TryGet(st.ItemId, out ItemDefinition d) && UseOf(d) == use) return i;
            }
            return -1;
        }

        // ------------------------------------------------------------------ the day

        /// <summary>
        /// One step of an animal's life: following the survivor on the lead (which slips beyond <see cref="SlipDistance"/> or
        /// into a vehicle), getting hungry and thirsty when kept, eating and drinking, growing its fleece and grazing.
        /// </summary>
        public static void Step(WorldState world, ContentDatabase content, AnimalState a, IAnimalMovement move, double now, float dt, Action<string> notify)
        {
            double hours = dt / world.Clock.SecondsPerGameHour;
            AnimalKind kind = KindOf(a);
            Vec3 survivor = world.Player != null ? world.Player.Position : a.Position;
            float far = Vec3.DistanceXZ(a.Position, survivor);

            if (a.Led && (far > SlipDistance || (world.Player != null && world.Player.VehicleId.IsValid)))
            {
                Settle(world, a);
                notify?.Invoke($"{a.Name}'s lead slipped out of your hand: the leash trails from {a.Name}'s collar.");
                world.MarkChanged();
            }

            // Needs and fleece.
            if (a.Kept)
            {
                a.Fed = Math.Max(0f, a.Fed - (float)(hours / HungerHours));
                a.Watered = Math.Max(0f, a.Watered - (float)(hours / ThirstHours));
                bool cared = a.Fed > 0f && a.Watered > 0f;
                a.NeglectHours = cared ? 0.0 : a.NeglectHours + hours;
                if (cared) a.Fleece = Math.Min(1f, a.Fleece + (float)(hours / (kind.FleeceDays * 24f)));
                if (!a.Led && a.NeglectHours >= NeglectLimitHours)
                {
                    WanderOff(world, a);
                    notify?.Invoke($"{Called(a)} went too long without {(a.Fed <= 0f ? "food" : "water")} and wandered off from the settlement.");
                    return;
                }
            }
            else
            {
                // A stray grazes and finds water for itself; its fleece grows slower on rough pasture.
                a.Fed = 1f;
                a.Watered = 1f;
                a.Fleece = Math.Min(1f, a.Fleece + (float)(hours / (kind.FleeceDays * 48f)));
            }

            if (far > SimRadius && !a.Led) return;
            if (move == null) return;

            if (a.Led)
            {
                a.Activity = AnimalActivity.Following;
                a.MoveTarget = survivor;
                float speed = far > 6f ? RunSpeed : far > FollowDistance + 1.2f ? TrotSpeed : WalkSpeed;
                move.Step(a, speed, FollowDistance, dt);
                return;
            }

            if (a.Activity == AnimalActivity.Eating || a.Activity == AnimalActivity.Drinking)
            {
                world.Structures.TryGetValue(a.Target, out Structure supply);
                if (supply == null || Left(content, supply) < (a.Activity == AnimalActivity.Eating ? 1 : DrinkMl))
                {
                    a.Activity = AnimalActivity.Grazing;
                    a.Target = EntityId.None;
                    a.Until = 0.0;
                }
                else if (a.Until > 0.0)
                {
                    if (now < a.Until) return;
                    if (a.Activity == AnimalActivity.Eating) Eat(world, content, a, supply, notify);
                    else Drink(world, content, a, supply);
                    a.Activity = AnimalActivity.Grazing;
                    a.Target = EntityId.None;
                    a.Until = 0.0;
                }
                else
                {
                    if (StandsAt(a, supply.Position, move, dt)) a.Until = now + EatSeconds;
                    return;
                }
            }

            if (a.Kept)
            {
                Structure s = null;
                if (a.Fed < NeedBelow && (s = SupplyFor(world, content, a, AnimalSupplyStats.Feed)) != null) a.Activity = AnimalActivity.Eating;
                else if (a.Watered < NeedBelow && (s = SupplyFor(world, content, a, AnimalSupplyStats.Water)) != null) a.Activity = AnimalActivity.Drinking;
                if (s != null)
                {
                    a.Target = s.Id;
                    a.Until = 0.0;
                    a.MoveTarget = s.Position;
                    return;
                }
            }

            // Grazing: walk to a spot near home, crop the grass there a while, then another.
            a.Activity = AnimalActivity.Grazing;
            if (now < a.Until) return;
            if (Vec3.DistanceXZ(a.Position, a.MoveTarget) > 0.4f && !move.Step(a, Vec3.DistanceXZ(a.Position, a.Home) > PenRadius * 2f ? TrotSpeed : WalkSpeed, 0.4f, dt))
                return;
            var rng = DeterministicRandom.Derive(world.Seed, $"animal:{a.Id.Value}:{a.Steps++}");
            float radius = a.Kept ? PenRadius : GrazeRadius;
            double ang = rng.NextFloat() * Math.PI * 2.0;
            float r = radius * (float)Math.Sqrt(rng.NextFloat());
            a.MoveTarget = new Vec3(a.Home.X + (float)Math.Cos(ang) * r, a.Home.Y, a.Home.Z + (float)Math.Sin(ang) * r);
            a.Until = now + rng.Range(6f, 16f);
        }

        /// <summary>
        /// Walks up to feed or water until the muzzle is over it, or back from it when the animal stands over it already, and turns
        /// to it. True once it stands there.
        /// </summary>
        private static bool StandsAt(AnimalState a, Vec3 supply, IAnimalMovement move, float dt)
        {
            Vec3 off = a.Position - supply;
            off.Y = 0f;
            if (off.Magnitude < SupplyDistance - 0.2f)
            {
                double yaw = a.Yaw * Math.PI / 180.0;
                Vec3 back = off.Magnitude > 0.05f ? off.Normalized : new Vec3(-(float)Math.Sin(yaw), 0f, -(float)Math.Cos(yaw));
                a.MoveTarget = supply + back * SupplyDistance;
                if (!move.Step(a, WalkSpeed, 0.1f, dt)) return false;
            }
            else
            {
                a.MoveTarget = supply;
                if (!move.Step(a, TrotSpeed, SupplyDistance, dt)) return false;
            }
            a.Yaw = (float)(Math.Atan2(supply.X - a.Position.X, supply.Z - a.Position.Z) * 180.0 / Math.PI);
            return true;
        }

        /// <summary>A neglected animal is the settlement's no longer: it walks away to graze for itself.</summary>
        private static void WanderOff(WorldState world, AnimalState a)
        {
            var rng = DeterministicRandom.Derive(world.Seed, $"animal:{a.Id.Value}:off:{a.Steps++}");
            double ang = rng.NextFloat() * Math.PI * 2.0;
            a.Kept = false;
            a.Home = new Vec3(a.Position.X + (float)Math.Cos(ang) * WanderOffDistance, a.Position.Y, a.Position.Z + (float)Math.Sin(ang) * WanderOffDistance);
            a.MoveTarget = a.Home;
            a.Until = 0.0;
            a.NeglectHours = 0.0;
            a.Fed = 1f;
            a.Watered = 1f;
            a.Activity = AnimalActivity.Grazing;
            a.Target = EntityId.None;
            world.MarkChanged();
        }
    }

    /// <summary>Runs every animal's day (<see cref="LivestockRules.Step"/>) at a fixed rate.</summary>
    public sealed class AnimalSystem : ISimulationSystem
    {
        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly EventBus _bus;
        private readonly List<EntityId> _order = new List<EntityId>();
        private int _orderVersion = -1;

        public AnimalSystem(WorldState world, ContentDatabase content, EventBus bus)
        {
            _world = world;
            _content = content;
            _bus = bus;
        }

        public string Name => "Animals";

        /// <summary>How animals walk (the NavMesh in the game).</summary>
        public IAnimalMovement Movement { get; set; } = new DirectAnimalMovement();

        public void Tick(double dt)
        {
            if (_world.Animals.Count == 0) return;
            if (_orderVersion != _world.Animals.Count || _order.Count != _world.Animals.Count)
            {
                _order.Clear();
                _order.AddRange(_world.Animals.Keys);
                _order.Sort((x, y) => x.Value.CompareTo(y.Value));
                _orderVersion = _world.Animals.Count;
            }
            double now = _world.Clock.ElapsedSeconds;
            foreach (EntityId id in _order)
                if (_world.Animals.TryGetValue(id, out AnimalState a))
                    LivestockRules.Step(_world, _content, a, Movement, now, (float)dt, Notify);
        }

        private void Notify(string message) => _bus?.Publish(new Afterfall.Domain.Events.Notification(message, Afterfall.Domain.Events.Severity.Info));
    }
}
