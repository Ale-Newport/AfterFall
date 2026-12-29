using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// A new coast game starts at a bus stop with a house of one's own nearby: the nearest one with two floors, its street
    /// door open and its key in the backpack, food, water, matches and what a first wound needs (a dressing, disinfectant and scissors to
    /// change it) in the kitchen and a school bag in a wardrobe upstairs. It is marked on the map, and the waypoint leads there until the
    /// survivor has been back.
    /// </summary>
    public static class StartingHouse
    {
        /// <summary>The loot table that supplies the kitchen (always the same basics).</summary>
        public const string Supplies = "start_home";

        /// <summary>What hangs in the wardrobe.</summary>
        public const string Bag = "bag_schoolbag";

        /// <summary>How near the door counts as being home, in metres.</summary>
        public const float HomeReach = 7f;

        private const string MarkerName = "Your house";

        /// <summary>Chooses, supplies and marks the house of a new game; does nothing where games begin at a camp.</summary>
        public static void Prepare(GameSession session)
        {
            WorldState w = session.World;
            if (!w.Settings.HasHillside()) return;
            PlacedPlan house = Nearest(w.Layout, w.Layout.PlayerSpawn, out PlanFixture entrance);
            if (house == null) return;
            BuildingPlan plan = house.Plan;
            session.City.SeedFloors(house, 0, plan.Floors - 1);

            // One household of a pair: everything of it shares the part of the key between the floor and the thing.
            string tag = FrontDoors.Household(plan, entrance), name = FrontDoors.Address(plan, entrance);
            Structure door = w.StructureAtKey(entrance.Key);
            if (door != null)
            {
                door.DoorLocked = false;
                door.LockId = name;
                door.Touched = true;
                // Its key is in the last pocket, out of the way of the hotbar.
                Inventory bag = w.Player.Inventory;
                if (session.Content.Items.Contains(DoorRules.KeyItem) && bag.GetSlot(bag.SlotCount - 1).IsEmpty)
                    bag.SetSlotRaw(bag.SlotCount - 1, new ItemStack(DoorRules.KeyItem, 1, 0, name));
            }
            Structure kitchen = Store(w, plan, tag, "kitchen", 0) ?? Store(w, plan, tag, "fridge", 0);
            if (kitchen != null && session.Content.LootTables.TryGetValue(Supplies, out LootTable supplies))
                Stock(session.Content, kitchen.Storage, supplies.Roll(DeterministicRandom.Derive(w.Seed, "start-home"), 1f));
            Structure wardrobe = Store(w, plan, tag, "wardrobe", 1) ?? Store(w, plan, tag, "wardrobe", 0);
            if (wardrobe != null) Stock(session.Content, wardrobe.Storage, new[] { new ItemAmount(Bag, 1) });

            Vec3 front = house.ToWorld(entrance.X, entrance.Z + 1.6f, 0);
            w.Home = new StartingHome { Plan = plan.Id, Name = name, Door = new Vec3(front.X, w.Layout.CoarseHeightAt(front.X, front.Z), front.Z) };
            w.Navigation.AddMarker(w.Ids.Allocate(), MarkerName, w.Home.Door, MarkerKind.Custom, out _);
            w.Navigation.SetWaypoint(w.Home.Door, MarkerName);
            // The journal was filled before there was a house to go to.
            session.Journal.Refill();
        }

        /// <summary>
        /// Whether a marker is the one of the starting house while that very house is marked as home: the home is on the map
        /// already, and a second name would lie over the first.
        /// </summary>
        public static bool SaysHomeTwice(WorldState w, MapMarker marker) =>
            w.Home != null && w.Safehouse != null && w.Safehouse.Plan == w.Home.Plan && w.Safehouse.Name == w.Home.Name
            && marker.Name == MarkerName && Vec3.DistanceXZ(marker.Position, w.Home.Door) < 1f;

        /// <summary>
        /// What the journal and the map say while no building is marked as home. A game that began with a house of one's own names it:
        /// its marker and the first goal speak of it on the same page.
        /// </summary>
        public static string NoHomeYet(WorldState w) => w.Home == null ? "None marked. Go into a building to mark it as home."
            : $"None chosen yet. Your own house is {w.Home.Name}: go inside to make it your home.";

        /// <summary>Being back home: the waypoint has done its work.</summary>
        internal static void Arrive(WorldState w)
        {
            StartingHome home = w.Home;
            if (home == null || home.Reached || Vec3.DistanceXZ(w.Player.Position, home.Door) > HomeReach) return;
            home.Reached = true;
            if (w.Navigation.HasWaypoint && w.Navigation.WaypointLabel == MarkerName) w.Navigation.ClearWaypoint();
        }

        /// <summary>The nearest two-storey house to a point and the street door of the household on the nearer side.</summary>
        private static PlacedPlan Nearest(WorldLayout layout, Vec3 from, out PlanFixture entrance)
        {
            entrance = null;
            var houses = new List<PropPlacement>();
            int cx = WorldLayout.ChunkOf(from.X), cz = WorldLayout.ChunkOf(from.Z);
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    ChunkContent c = layout.EnsureChunk(x, z);
                    if (c == null) continue;
                    foreach (PropPlacement b in c.Blocks)
                        if (b.Kind == "city_semi" && Vec3.DistanceXZ(b.Position, from) < 500f) houses.Add(b);
                }
            houses.Sort((a, b) =>
            {
                int byDistance = Vec3.DistanceXZ(a.Position, from).CompareTo(Vec3.DistanceXZ(b.Position, from));
                return byDistance != 0 ? byDistance : a.Position.X != b.Position.X ? a.Position.X.CompareTo(b.Position.X) : a.Position.Z.CompareTo(b.Position.Z);
            });
            foreach (PropPlacement b in houses)
            {
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                float best = float.MaxValue;
                foreach (PlanFixture f in placed.Plan.Fixtures)
                {
                    if (!FrontDoors.IsStreetDoor(f)) continue;
                    float d = Vec3.DistanceXZ(placed.ToWorld(f.X, f.Z, 0), from);
                    if (d >= best) continue;
                    best = d;
                    entrance = f;
                }
                if (entrance != null) return placed;
            }
            return null;
        }

        private static Structure Store(WorldState w, BuildingPlan plan, string tag, string table, int floor)
        {
            string prefix = $"{plan.Id}:f{floor}:{tag}";
            foreach (PlanFixture f in plan.Fixtures)
            {
                if (f.Floor != floor || f.LootTable != table || !f.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                Structure s = w.StructureAtKey(f.Key);
                if (s?.Storage != null) return s;
            }
            return null;
        }

        /// <summary>Puts supplies in a cupboard, and what lay there back behind them as far as there is room.</summary>
        private static void Stock(ContentDatabase content, Inventory into, IEnumerable<ItemAmount> supplies)
        {
            var before = new List<ItemStack>();
            for (int i = 0; i < into.SlotCount; i++)
                if (!into.GetSlot(i).IsEmpty) before.Add(into.TakeFromSlot(i, into.GetSlot(i).Quantity));
            foreach (ItemAmount a in supplies)
                if (content.Items.TryGet(a.ItemId, out ItemDefinition def)) into.AddUpTo(a.ItemId, a.Quantity, -1, NewItems.StateOf(def));
            foreach (ItemStack stack in before) into.TryAddStack(stack);
        }
    }
}
