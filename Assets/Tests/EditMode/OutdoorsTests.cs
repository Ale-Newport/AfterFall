using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The outdoors: fishing from the lake's edge with a rod (a hook or a lure on the line, one bait used per cast) or a
    /// net (small fish only); traps set on the ground that catch small game, sooner when baited, and keep the catch until
    /// they are checked; sleeping bags and tents laid out as beds (a tent keeps the weather off) that a colonist can claim;
    /// everything set up packs up whole and survives a save.
    /// </summary>
    public sealed class OutdoorsTests
    {
        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static GameSession Camp(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.Player.Inventory.ClearAll();
            return s;
        }

        /// <summary>Dry ground a metre past the lake's edge, out from its centre.</summary>
        private static Vec3 Shore(GameSession s)
        {
            WorldLayout l = s.World.Layout;
            Vec3 c = l.LakeCenter;
            float r = 0f;
            while (r < l.LakeRadius * 3f && l.IsWater(c.X + r, c.Z)) r += 0.5f;
            return l.Ground(c.X + r + 1f, c.Z);
        }

        /// <summary>How many fish (anything a cast brings in) the inventory holds.</summary>
        private static int Fish(Inventory inv)
        {
            int n = 0;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (!st.IsEmpty && inv.Catalog.Get(st.ItemId).HasTag(FishingRules.CatchTag)) n += st.Quantity;
            }
            return n;
        }

        private static GameSession RoundTrip(GameSession s)
        {
            string text = SaveSerializer.Serialize(s.World, "outdoors", 0);
            WorldState w = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            return new GameSession(TestSupport.Content, w);
        }

        [Test]
        public void Fishing_NeedsOpenWater_AndAHookOnTheLine_ThenBringsInFish_UsingABaitPerCast()
        {
            GameSession s = Camp(7101);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("fishing_rod", 1));
            Assert.IsTrue(bag.TryAdd("fishing_hook", 1));
            Assert.IsFalse(s.ItemUse.NearWater(s.Player.Position), "the test starts away from the water");
            OpResult dry = s.CanFish(SlotOf(bag, "fishing_rod"));
            Assert.IsFalse(dry.Ok);
            StringAssert.Contains("water", dry.Message);

            s.Player.Position = Shore(s);
            Assert.IsTrue(s.ItemUse.NearWater(s.Player.Position), "the shore is within reach of the water");
            bag.TakeFromSlot(SlotOf(bag, "fishing_hook"), 1);
            OpResult bare = s.CanFish(SlotOf(bag, "fishing_rod"));
            Assert.IsFalse(bare.Ok);
            StringAssert.Contains("hook or a lure", bare.Message);
            Assert.AreEqual(bare.Message, s.Fish(SlotOf(bag, "fishing_rod")).Message, "a cast is refused for the same reason");

            Assert.IsTrue(bag.TryAdd("fishing_hook", 1));
            Assert.IsTrue(bag.TryAdd("worm", 3));
            OpResult first = s.Fish(SlotOf(bag, "fishing_rod"));
            Assert.IsTrue(first.Ok, first.Message);
            StringAssert.Contains("worm for bait", first.Message);
            Assert.AreEqual(2, bag.Count("worm"), "one worm per cast");

            int casts = 1;
            OpResult last = first;
            while (Fish(bag) == 0 && casts < 40)
            {
                s.World.Clock.Advance(9.0);
                if (bag.Count("worm") == 0) bag.TryAdd("worm", 3);
                if (bag.Count("fishing_hook") == 0) bag.TryAdd("fishing_hook", 1);
                last = s.Fish(SlotOf(bag, "fishing_rod"));
                Assert.IsTrue(last.Ok, last.Message);
                casts++;
            }
            Assert.AreEqual(1, Fish(bag), $"a fish bit within 40 casts ({last.Message})");
            StringAssert.Contains("caught", last.Message);
            Assert.AreEqual(1, bag.Count("fishing_rod"), "the rod is kept");
        }

        [Test]
        public void ANet_TakesOnlySmallFish_AndLighterFishBiteMoreOften()
        {
            ItemCatalog items = TestSupport.Content.Items;
            List<ItemDefinition> all = FishingRules.Catches(items, false), small = FishingRules.Catches(items, true);
            Assert.GreaterOrEqual(all.Count, 20, "the catalogue's whole fish can be caught");
            Assert.That(small.Count > 3 && small.Count < all.Count);
            Assert.IsTrue(small.All(d => d.Weight <= FishingRules.NetLimitKg));

            Inventory inv = TestSupport.NewInventory(20);
            Assert.IsTrue(inv.TryAdd("fishing_net", 1));
            Assert.IsTrue(FishingRules.CanFish(inv, SlotOf(inv, "fishing_net")).Ok, "a net needs no hook");
            DeterministicRandom rng = DeterministicRandom.Derive(42, "net");
            var count = new Dictionary<string, int>();
            for (int i = 0; i < 400; i++)
            {
                OpResult r = FishingRules.Fish(inv, SlotOf(inv, "fishing_net"), rng, out string got);
                Assert.IsTrue(r.Ok, r.Message);
                if (got == null) continue;
                count[got] = count.TryGetValue(got, out int n) ? n + 1 : 1;
                Assert.IsTrue(inv.TryRemove(got, 1));
            }
            List<string> fish = count.Keys.Where(id => items.Get(id).HasTag(FishingRules.CatchTag)).ToList();
            Assert.Greater(fish.Count, 3, "a net brings in several kinds");
            Assert.IsTrue(fish.All(id => items.Get(id).Weight <= FishingRules.NetLimitKg), "nothing too big for the net");
            List<ItemDefinition> byWeight = small.OrderBy(d => d.Weight).ThenBy(d => d.Id, System.StringComparer.Ordinal).ToList();
            int light = byWeight.Take(3).Sum(d => count.TryGetValue(d.Id, out int n) ? n : 0);
            int heavy = byWeight.Skip(byWeight.Count - 3).Sum(d => count.TryGetValue(d.Id, out int n) ? n : 0);
            Assert.Greater(light, heavy * 2, $"the three lightest ({light}) bite far more often than the three heaviest ({heavy})");
        }

        [Test]
        public void Traps_CatchSoonerBaited_UsingTheBait()
        {
            WorldState w = TestSupport.BareWorld(7102);
            ContentDatabase db = TestSupport.Content;
            int baited = 0, plain = 0;
            for (int i = 0; i < 30; i++)
                foreach (bool bait in new[] { true, false })
                {
                    Structure t = TestSupport.Build(w, "set_snare", new Vec3(100f + i * 2f, 20f, bait ? 105f : 95f));
                    t.SourceItem = "trap_snare";
                    t.CheckedHour = 0.0;
                    if (bait) Assert.IsTrue(t.Storage.TryAdd("carrots", 1));
                    string caught = TrapRules.Check(w, db, t, 16.0);
                    if (caught == null) continue;
                    Assert.Contains(caught, db.Items.Get("trap_snare").Trap.Catches);
                    Assert.AreEqual(0, t.Storage.Count("carrots"), "a catch takes the bait");
                    if (bait) baited++;
                    else plain++;
                }
            Assert.Greater(baited, plain + 5, $"baited snares ({baited} of 30) catch more in 16 hours than bare ones ({plain} of 30)");
        }

        [Test]
        public void ASetTrap_CatchesAsTimePasses_HoldsOneCatch_AndPacksUpWithIt()
        {
            GameSession s = Camp(7103);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("trap_snare", 1));
            OpResult built = s.Construction.PlaceBlueprint("set_snare", s.Player.Position + new Vec3(2f, 0f, 0f), 0f, new PlacementProbe(), bag, out _);
            Assert.IsFalse(built.Ok, "a snare is set from the backpack, not built");

            OpResult set = s.PlaceFromItem(SlotOf(bag, "trap_snare"), s.Player.Position + new Vec3(2f, 0f, 0f), 0f, new PlacementProbe(), out Structure snare);
            Assert.IsTrue(set.Ok, set.Message);
            Assert.AreEqual(0, bag.Count("trap_snare"), "the snare went into the ground");
            Assert.IsTrue(snare.IsComplete && snare.IsGear);
            Assert.AreEqual("trap_snare", snare.SourceItem);
            Assert.IsTrue(snare.Storage.TryAdd("carrots", 1));

            string[] catches = s.Content.Items.Get("trap_snare").Trap.Catches;
            int Held() => catches.Sum(id => snare.Storage.Count(id));
            for (int day = 0; day < 7 && Held() == 0; day++)
            {
                s.World.Clock.Advance(24.0 * s.World.Clock.SecondsPerGameHour);
                TestSupport.Run(s, 1.5, 0.25);
            }
            Assert.AreEqual(1, Held(), "the snare caught something as the days went by");
            Assert.AreEqual(0, snare.Storage.Count("carrots"), "and the carrot was taken");

            Assert.IsTrue(snare.Storage.TryAdd("carrots", 1));
            s.World.Clock.Advance(96.0 * s.World.Clock.SecondsPerGameHour);
            TestSupport.Run(s, 1.5, 0.25);
            Assert.AreEqual(1, Held(), "a snare holds one catch until it is checked");
            Assert.AreEqual(1, snare.Storage.Count("carrots"), "a full snare leaves the bait alone");

            string caught = catches.First(id => snare.Storage.Count(id) > 0);
            OpResult packed = s.Demolish(snare.Id);
            Assert.IsTrue(packed.Ok, packed.Message);
            StringAssert.Contains("Packed up", packed.Message);
            Assert.AreEqual(1, bag.Count("trap_snare"), "the snare comes back whole");
            Assert.AreEqual(1, bag.Count(caught), "with its catch");
            Assert.AreEqual(1, bag.Count("carrots"), "and the bait");
            Assert.IsFalse(s.World.Structures.ContainsKey(snare.Id));
        }

        [Test]
        public void ATent_IsADryBed_AndARespawnPoint_AndPacksUpWhole()
        {
            GameSession s = Camp(7104);
            Inventory bag = s.Player.Inventory;
            ItemDefinition tent = s.Content.Items.Get("tent");
            int worn = tent.HasDurability ? System.Math.Max(1, tent.MaxDurability / 3) : -1;
            Assert.IsTrue(bag.TryAdd("tent", 1, worn));
            Vec3 at = s.Player.Position + new Vec3(0f, 0f, 2.5f);
            Vec3 inside = at + new Vec3(0f, 0.5f, 0f);
            Assert.IsFalse(Climate.IsSheltered(s.World, s.Content, inside), "open ground before the tent is pitched");

            OpResult wet = s.PlaceFromItem(SlotOf(bag, "tent"), at, 0f, new PlacementProbe { InWater = true }, out Structure none);
            Assert.IsFalse(wet.Ok);
            Assert.IsNull(none);
            Assert.AreEqual(1, bag.Count("tent"), "a refused tent stays in the backpack");

            OpResult pitched = s.PlaceFromItem(SlotOf(bag, "tent"), at, 0f, new PlacementProbe(), out Structure st);
            Assert.IsTrue(pitched.Ok, pitched.Message);
            StringAssert.StartsWith("Pitched the tent", pitched.Message);
            BuildingDefinition def = s.Content.Building(st.DefId);
            Assert.IsTrue(def.IsBed && def.Shelter);
            Assert.IsTrue(Climate.IsSheltered(s.World, s.Content, inside), "dry inside the tent");
            Assert.IsFalse(Climate.IsSheltered(s.World, s.Content, at + new Vec3(4f, 0.5f, 0f)), "but not beside it");

            OpResult rest = s.SetSpawnPoint(st.Id);
            Assert.IsTrue(rest.Ok, rest.Message);
            Assert.AreEqual(st.Id, s.Player.SpawnStructureId);

            OpResult packed = s.Demolish(st.Id);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("tent"));
            if (tent.HasDurability) Assert.AreEqual(worn, bag.GetSlot(SlotOf(bag, "tent")).Durability, "it comes back as worn as it went up");
            Assert.IsFalse(Climate.IsSheltered(s.World, s.Content, inside), "the shelter went with it");
        }

        [Test]
        public void AColonist_ClaimsALaidOutSleepingBag_AndSleepsBetterInAGoodOne()
        {
            GameSession s = Camp(7070);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("sleeping_bag", 1));
            Vec3 p = s.Player.Position;
            OpResult laid = s.PlaceFromItem(SlotOf(bag, "sleeping_bag"), new Vec3(p.X - 3, p.Y, p.Z), 0f, new PlacementProbe(), out Structure st);
            Assert.IsTrue(laid.Ok, laid.Message);
            StringAssert.StartsWith("Laid out the sleeping bag", laid.Message);

            ColonistState c = s.World.Colonists.Values.First();
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            OpResult joined = s.Recruit(c.Id);
            Assert.IsTrue(joined.Ok, joined.Message);
            Assert.AreEqual(st.Id, c.HomeBed, "the sleeping bag is their bed");
            TestSupport.Run(s, 2.0, 0.25);
            float warm = c.MoraleReasons.Where(m => m.Reason == "a warm sleeping bag").Sum(m => m.Points);
            Assert.AreEqual(s.Content.Items.Get("sleeping_bag").Camp.Comfort, warm, 0.01f);

            // A cheap bag is a bed and nothing more.
            Assert.AreEqual(0f, CampRules.BedComfort(s.Content, new Structure { SourceItem = "sleeping_bag_cheap" }, out string reason));
            Assert.IsNull(reason);
        }

        [Test]
        public void SetUpGear_IsNotSettlementStorage()
        {
            GameSession s = Camp(7105);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("trap_box", 1));
            Vec3 p = s.Player.Position;
            Assert.IsTrue(s.PlaceFromItem(SlotOf(bag, "trap_box"), new Vec3(p.X + 2, p.Y, p.Z), 0f, new PlacementProbe(), out Structure trap).Ok);
            OpResult designate = s.SetStorageAccepts(trap.Id, ItemCategory.FoodMedicine, false);
            Assert.IsFalse(designate.Ok, "a trap cannot be designated as storage");

            // A colonist does not count the bait in a trap as food in store.
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            ColonistState c = s.World.Colonists.Values.First();
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            Assert.IsTrue(trap.Storage.TryAdd("carrots", 12));
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(c.MoraleReasons.Any(m => m.Reason == "food in store"), "carrots in a trap are bait, not the settlement's food");
        }

        [Test]
        public void SaveAndLoad_KeepsGearSetUp_AndATrapRollsTheSameAfterwards()
        {
            GameSession s = Camp(7106);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("trap_cage", 1));
            Assert.IsTrue(bag.TryAdd("hide_tent", 1));
            Vec3 p = s.Player.Position;
            Assert.IsTrue(s.PlaceFromItem(SlotOf(bag, "trap_cage"), new Vec3(p.X + 2, p.Y, p.Z), 0f, new PlacementProbe(), out Structure trap).Ok);
            Assert.IsTrue(s.PlaceFromItem(SlotOf(bag, "hide_tent"), new Vec3(p.X - 4, p.Y, p.Z), 0f, new PlacementProbe(), out Structure tent).Ok);
            Assert.IsTrue(trap.Storage.TryAdd("carrots", 1));
            s.World.Clock.Advance(3.5 * s.World.Clock.SecondsPerGameHour);
            TrapRules.Check(s.World, s.Content, trap, s.World.Clock.GameHours);

            GameSession loaded = RoundTrip(s);
            Structure t2 = loaded.World.Structures[trap.Id], tent2 = loaded.World.Structures[tent.Id];
            Assert.AreEqual("trap_cage", t2.SourceItem);
            Assert.AreEqual(trap.CheckedHour, t2.CheckedHour, 1e-9);
            Assert.AreEqual(trap.SourceDurability, t2.SourceDurability);
            Assert.AreEqual("hide_tent", tent2.SourceItem);
            Assert.IsTrue(Climate.IsSheltered(loaded.World, loaded.Content, tent2.Position + new Vec3(0f, 0.5f, 0f)), "the loaded tent still shelters");

            double later = s.World.Clock.GameHours + 40.0;
            string a = TrapRules.Check(s.World, s.Content, trap, later);
            string b = TrapRules.Check(loaded.World, loaded.Content, t2, later);
            Assert.AreEqual(a, b, "the same hours roll the same catch after a load");
            Assert.AreEqual(trap.Storage.Count("carrots"), t2.Storage.Count("carrots"));

            Assert.IsTrue(loaded.Demolish(tent2.Id).Ok);
            Assert.AreEqual(1, loaded.Player.Inventory.Count("hide_tent"), "packed up after the load, it comes back");
        }

        [Test]
        public void Content_EveryPieceOfGear_SetsUpAsAStructure_ThatIsNotInTheBuildMenu()
        {
            ContentDatabase db = TestSupport.Content;
            int gear = 0, tackle = 0;
            foreach (ItemDefinition d in db.Items.All)
            {
                if (d.Tackle != null)
                {
                    tackle++;
                    Assert.Contains(d.Tackle.Role, TackleStats.Roles, d.Id);
                }
                string b = CampRules.BuildingFor(d);
                if (d.Camp == null && d.Trap == null && string.IsNullOrEmpty(d.Deploys))
                {
                    Assert.AreEqual("", b, d.Id);
                    continue;
                }
                gear++;
                BuildingDefinition def = db.Building(b);
                Assert.IsNotNull(def, $"{d.Id} sets up as {b}");
                Assert.IsTrue(def.FromItem && !def.Buildable, d.Id);
                if (d.Camp != null) Assert.IsTrue(def.IsBed, $"{d.Id} is a bed");
                if (CampRules.IsTent(d)) Assert.IsTrue(def.Shelter, $"{d.Id} shelters");
                if (d.Trap != null)
                {
                    Assert.IsNotNull(def.Storage, $"{d.Id} holds bait and a catch");
                    Assert.Greater(d.Trap.Catches.Length, 0, d.Id);
                    foreach (string c in d.Trap.Catches) Assert.IsTrue(db.Items.Contains(c), $"{d.Id} catches {c}");
                }
            }
            Assert.GreaterOrEqual(gear, 14, "traps, sleeping bags and tents");
            Assert.GreaterOrEqual(tackle, 14, "rods, a net, hooks, lures, a float and baits");
            foreach (BuildingDefinition b in db.Buildings.Values)
                if (b.FromItem) Assert.IsFalse(b.Buildable, $"{b.Id} is set up from an item only");
            Assert.IsEmpty(ContentValidator.Validate(db).Where(e => e.Contains("tackle") || e.Contains("trap") || e.Contains("camp")).ToList());
        }
    }
}
