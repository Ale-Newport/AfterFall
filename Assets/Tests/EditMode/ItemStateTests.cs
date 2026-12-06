using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Per-item state (docs/items/ITEM_SYSTEM.md): food dating and spoiling, cooking, fluids in vessels, bag
    /// contents, stacking by state, and saving all of it without changing older saves.
    /// </summary>
    public class ItemStateTests
    {
        private const string Apple = "t_apple", Steak = "t_steak", Bottle = "t_bottle", Pot = "t_pot", Can = "t_can", Tin = "t_tin", Bag = "t_bag", WaterBottle = "t_water_bottle";

        /// <summary>The shipped content plus a few test items with every capability.</summary>
        private static ContentDatabase TestContent()
        {
            ContentDatabase db = ContentJson.Load(ContentJson.FromLookup(TestSupport.ReadContent));
            db.Items.Add(new ItemDefinition { Id = Apple, Name = "Apple", MaxStack = 10, Weight = 0.2f, Food = new FoodStats { Calories = 80, FreshHours = 48, RottenHours = 96 } });
            db.Items.Add(new ItemDefinition { Id = Steak, Name = "Steak", MaxStack = 5, Weight = 0.3f, Food = new FoodStats { Calories = 400, FreshHours = 24, Cookable = true, UnsafeRaw = true } });
            db.Items.Add(new ItemDefinition { Id = Tin, Name = "Tin", MaxStack = 20, Weight = 0.1f });
            db.Items.Add(new ItemDefinition { Id = Can, Name = "Can of stew", MaxStack = 10, Weight = 0.4f, Food = new FoodStats { Calories = 300, Returns = Tin } });
            db.Items.Add(new ItemDefinition { Id = Bottle, Name = "Bottle", MaxStack = 1, Weight = 0.1f, Fluid = new FluidContainerStats { CapacityMl = 1000, SipMl = 250 } });
            db.Items.Add(new ItemDefinition { Id = WaterBottle, Name = "Bottled water", MaxStack = 1, Weight = 0.1f, Fluid = new FluidContainerStats { CapacityMl = 500, StartsWith = "water" } });
            db.Items.Add(new ItemDefinition { Id = Pot, Name = "Pot", MaxStack = 1, Weight = 1f, Fluid = new FluidContainerStats { CapacityMl = 3000, Heatproof = true, Accepts = new[] { "water", "drink", "oil" } } });
            db.Items.Add(new ItemDefinition { Id = Bag, Name = "Bag", MaxStack = 1, Weight = 0.5f, Container = new ContainerStats { Slots = 4, MaxWeight = 6, WeightReduction = 0.5f } });
            return db;
        }

        private static Inventory Inv(ContentDatabase db, int slots = 8, float maxWeight = 0f) => new Inventory(new EntityId(77), db.Items, slots, maxWeight, null, "Test");

        [SetUp]
        public void ResetClock() => ItemClock.Now = 0;

        // ------------------------------------------------------------------ stacking by state

        [Test]
        public void PerishableFood_IsDatedWhenAdded_AndMergedStacksAverageTheirAge()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            ItemClock.Now = 10;
            Assert.IsTrue(inv.TryAdd(Apple, 2));
            ItemClock.Now = 40;
            Assert.IsTrue(inv.TryAdd(Apple, 2));
            ItemStack s = inv.GetSlot(0);
            Assert.AreEqual(4, s.Quantity, "apples of different ages still stack");
            Assert.AreEqual(25.0, s.State.Created, 1e-9, "the merged stack is as old as the quantity-weighted average");
            Assert.IsTrue(inv.GetSlot(1).IsEmpty);
        }

        [Test]
        public void CookedAndRawFood_DoNotStack()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            Assert.IsTrue(inv.TryAdd(Steak, 2));
            Assert.IsTrue(FoodRules.Cook(inv, 0).Ok);
            Assert.IsTrue(inv.TryAdd(Steak, 1));
            Assert.AreEqual(CookState.Cooked, inv.GetSlot(0).State.Cook);
            Assert.AreEqual(2, inv.GetSlot(0).Quantity);
            Assert.AreEqual(1, inv.GetSlot(1).Quantity, "raw steak goes to its own slot");
            Assert.AreEqual(CookState.Raw, inv.GetSlot(1).State.Cook, "the new one is raw");
            Assert.IsFalse(FoodRules.Cook(inv, 0).Ok, "cooked food cannot be cooked again");
        }

        [Test]
        public void SpaceFor_CountsOnlyStacksThatWouldMerge()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db, 1);
            Assert.IsTrue(inv.TryAdd(Steak, 1));
            Assert.AreEqual(4, inv.SpaceFor(Steak), "raw steak tops up the raw stack");
            Assert.AreEqual(0, inv.SpaceFor(Steak, ItemState.Default.WithCook(CookState.Cooked)), "cooked steak needs a slot of its own");
            Assert.IsFalse(inv.TryAdd(Steak, 1, -1, ItemState.Default.WithCook(CookState.Cooked)));
            Assert.AreEqual(1, inv.Count(Steak));
        }

        [Test]
        public void Transfer_OfStateDistinctStacks_FailsWithoutLosingOrDuplicating()
        {
            ContentDatabase db = TestContent();
            Inventory from = Inv(db, 4), to = Inv(db, 1);
            Assert.IsTrue(from.TryAdd(Steak, 1));
            Assert.IsTrue(from.TryAdd(Steak, 1, -1, ItemState.Default.WithCook(CookState.Cooked)));
            Assert.IsFalse(InventoryTransfers.TryTransfer(from, to, Steak, 2).Ok, "two different steaks need two slots");
            Assert.AreEqual(2, from.Count(Steak));
            Assert.AreEqual(0, to.Count(Steak));
        }

        [Test]
        public void Vessels_NeverStack_AndCarryTheirOwnFluid()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            Assert.IsTrue(inv.TryAdd(Bottle, 2));
            Assert.AreEqual(1, inv.GetSlot(0).Quantity);
            Assert.AreEqual(1, inv.GetSlot(1).Quantity);
            Assert.IsTrue(inv.TryAdd(WaterBottle, 1, -1, NewItems.StateOf(db.Items.Get(WaterBottle))));
            Assert.AreEqual("water", inv.GetSlot(2).State.Fluid);
            Assert.AreEqual(500, inv.GetSlot(2).State.FluidMl);
            Assert.AreEqual(0.6f, Inventory.StackWeight(db.Items, inv.GetSlot(2)), 1e-4, "half a litre of water weighs half a kilogram");
        }

        // ------------------------------------------------------------------ food

        [Test]
        public void Food_GoesStaleThenRotten_AndRottenFoodHurts()
        {
            ContentDatabase db = TestContent();
            ItemDefinition apple = db.Items.Get(Apple);
            ItemState made = ItemState.Default.WithCreated(0);
            Assert.AreEqual(Freshness.Fresh, FoodRules.FreshnessOf(apple, made, 10));
            Assert.AreEqual(Freshness.Stale, FoodRules.FreshnessOf(apple, made, 60));
            Assert.AreEqual(Freshness.Rotten, FoodRules.FreshnessOf(apple, made, 100));
            Assert.AreEqual(Freshness.Keeps, FoodRules.FreshnessOf(db.Items.Get(Can), null, 1e6));
            Assert.Greater(FoodRules.EffectOf(apple, made, 10).Hunger, FoodRules.EffectOf(apple, made, 60).Hunger);
            Assert.Less(FoodRules.EffectOf(apple, made, 100).Health, 0f);
            Assert.Greater(FoodRules.SicknessChance(apple, made, 100), 0.5f);
        }

        [Test]
        public void CookingSteak_MakesItSafeAndMoreFilling()
        {
            ContentDatabase db = TestContent();
            ItemDefinition steak = db.Items.Get(Steak);
            ItemState raw = ItemState.Default.WithCreated(0), cooked = raw.WithCook(CookState.Cooked), burnt = raw.WithCook(CookState.Burnt);
            Assert.AreEqual(FoodRules.UnsafeRawSicknessChance, FoodRules.SicknessChance(steak, raw, 1), 1e-6);
            Assert.AreEqual(0f, FoodRules.SicknessChance(steak, cooked, 1));
            Assert.Greater(FoodRules.EffectOf(steak, cooked, 1).Hunger, FoodRules.EffectOf(steak, raw, 1).Hunger);
            Assert.Greater(FoodRules.EffectOf(steak, cooked, 1).Warmth, 0f);
            Assert.Less(FoodRules.EffectOf(steak, burnt, 1).Hunger, FoodRules.EffectOf(steak, raw, 1).Hunger);
        }

        [Test]
        public void Eating_AppliesTheEffect_TakesOneUnit_AndLeavesTheEmptyCan()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            Assert.IsTrue(inv.TryAdd(Can, 2));
            var vitals = new SurvivalState { Hunger = 20f };
            OpResult r = FoodRules.Eat(inv, 0, vitals, 0, new DeterministicRandom(1));
            Assert.IsTrue(r.Ok, r.ToString());
            Assert.AreEqual(20f + 300f / 8f, vitals.Hunger, 1e-3);
            Assert.AreEqual(1, inv.Count(Can));
            Assert.AreEqual(1, inv.Count(Tin));
            Assert.IsFalse(FoodRules.Eat(inv, 7, vitals, 0, null).Ok, "an empty slot cannot be eaten");
        }

        [Test]
        public void FoodPoisoning_DrainsHealthForHours_ThenPasses()
        {
            var vitals = new SurvivalState { Hunger = 100f, Thirst = 100f };
            FoodRules.Upset(vitals);
            Assert.AreEqual(FoodRules.UpsetSickness, vitals.Sickness, 1e-4);
            var config = new SurvivalConfig();
            float health = vitals.Health;
            const double hour = 120.0;
            SurvivalRules.Tick(vitals, config, default, hour, hour, 0f);
            Assert.Less(vitals.Health, health, "sickness costs health");
            for (int i = 0; i < 10; i++) SurvivalRules.Tick(vitals, config, default, hour, hour, 0f);
            Assert.AreEqual(0f, vitals.Sickness, "it passes within a few hours");
        }

        [Test]
        public void EatingRawSteak_IsDeterministicForASeed()
        {
            ContentDatabase db = TestContent();
            int sick = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                Inventory inv = Inv(db);
                inv.TryAdd(Steak, 1);
                var v = new SurvivalState();
                FoodRules.Eat(inv, 0, v, 1, new DeterministicRandom((ulong)seed));
                if (v.Sickness > 0f) sick++;
            }
            Assert.That(sick, Is.InRange(60, 120), "about 45 % of raw steaks make the eater sick");
        }

        // ------------------------------------------------------------------ fluids

        [Test]
        public void Pouring_ConservesFluid_AndRespectsCapacity()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            inv.TryAdd(Pot, 1);
            inv.TryAdd(Bottle, 1);
            Assert.IsTrue(FluidRules.Fill(inv, 0, db.Fluid("water"), db.Fluids).Ok);
            Assert.AreEqual(3000, FluidRules.Contents(inv.GetSlot(0)));
            OpResult r = FluidRules.Pour(inv, 0, inv, 1, 0, db.Fluids, out int moved);
            Assert.IsTrue(r.Ok, r.ToString());
            Assert.AreEqual(1000, moved, "the bottle takes only what fits");
            Assert.AreEqual(2000, FluidRules.Contents(inv.GetSlot(0)));
            Assert.AreEqual(1000, FluidRules.Contents(inv.GetSlot(1)));
            Assert.IsFalse(FluidRules.Pour(inv, 0, inv, 1, 0, db.Fluids, out _).Ok, "a full bottle takes no more");
            Assert.IsTrue(FluidRules.Empty(inv, 1, out int spilled).Ok);
            Assert.AreEqual(1000, spilled);
            Assert.IsNull(inv.GetSlot(1).State, "an emptied bottle is a plain bottle again");
        }

        [Test]
        public void Vessels_RefuseFluidsTheyCannotHold_AndDoNotMix()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            inv.TryAdd(Bottle, 1);
            inv.TryAdd(Pot, 1);
            Assert.IsFalse(FluidRules.Fill(inv, 0, db.Fluid("bleach"), db.Fluids).Ok, "a drinks bottle does not take bleach");
            Assert.IsTrue(FluidRules.Fill(inv, 0, db.Fluid("milk"), db.Fluids).Ok);
            Assert.IsTrue(FluidRules.Fill(inv, 1, db.Fluid("cooking_oil"), db.Fluids).Ok);
            Assert.IsFalse(FluidRules.Pour(inv, 1, inv, 0, 0, db.Fluids, out _).Ok, "oil does not go into a drinks bottle");
            Assert.IsFalse(FluidRules.Fill(inv, 0, db.Fluid("water"), db.Fluids).Ok, "milk and water do not mix");
        }

        [Test]
        public void Drinking_UsesASip_AndBoilingMakesUntreatedWaterSafe()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            inv.TryAdd(Pot, 1);
            inv.TryAdd(Bottle, 1);
            Assert.IsTrue(FluidRules.Fill(inv, 0, db.Fluid("water_untreated"), db.Fluids).Ok);
            Assert.IsTrue(FluidRules.Fill(inv, 1, db.Fluid("water_untreated"), db.Fluids).Ok);
            Assert.IsFalse(FluidRules.Boil(inv, 1, db.Fluids).Ok, "a plastic bottle cannot go on the fire");
            Assert.IsTrue(FluidRules.Boil(inv, 0, db.Fluids).Ok);
            Assert.AreEqual("water", FluidRules.FluidOf(inv.GetSlot(0)));
            var v = new SurvivalState { Thirst = 10f };
            Assert.IsTrue(FluidRules.Drink(inv, 0, v, db.Fluids, new DeterministicRandom(3), out int drunk).Ok);
            Assert.AreEqual(250, drunk);
            Assert.AreEqual(10f + 80f * 0.25f, v.Thirst, 1e-3);
            Assert.AreEqual(0f, v.Sickness, "boiled water is safe");
            Assert.AreEqual(2750, FluidRules.Contents(inv.GetSlot(0)));
        }

        // ------------------------------------------------------------------ saves

        [Test]
        public void ItemState_SurvivesASaveRoundTrip_IncludingBagContents()
        {
            ContentDatabase db = TestContent();
            Inventory inv = Inv(db);
            ItemClock.Now = 12.5;
            inv.TryAdd(Steak, 3);
            FoodRules.Cook(inv, 0);
            inv.TryAdd(Pot, 1);
            FluidRules.Fill(inv, 1, db.Fluid("broth"), db.Fluids);
            ItemState bag = ItemState.Default.WithContents(new[] { ItemStack.Empty, new ItemStack(Apple, 2, 0, null, ItemState.Default.WithCreated(3)), new ItemStack(Bottle, 1, 0, null, ItemState.Default.WithFluid("milk", 400)) }).WithName("Grab bag");
            inv.TryAdd(Bag, 1, -1, bag);
            inv.TryAdd("stone", 5);

            string json = JsonConvert.SerializeObject(WorldStateMapper.ToDto(inv), JsonDefaults.Create(false));
            var warnings = new List<string>();
            Inventory back = WorldStateMapper.FromDto(JsonConvert.DeserializeObject<InventoryDto>(json, JsonDefaults.Create(false)), db, null, warnings);
            Assert.IsEmpty(warnings);
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack a = inv.GetSlot(i), b = back.GetSlot(i);
                Assert.AreEqual(a.ItemId, b.ItemId, $"slot {i}");
                Assert.AreEqual(a.Quantity, b.Quantity, $"slot {i}");
                Assert.AreEqual(ItemState.StackKey(a.State), ItemState.StackKey(b.State), $"slot {i}");
                Assert.AreEqual(a.State?.Created ?? double.NaN, b.State?.Created ?? double.NaN, $"slot {i}");
            }
            ItemState bagBack = back.GetSlot(2).State;
            Assert.AreEqual("Grab bag", bagBack.Name);
            Assert.AreEqual(3, bagBack.Contents.Count, "bag slots keep their positions");
            Assert.IsTrue(bagBack.Contents[0].IsEmpty);
            Assert.AreEqual(3.0, bagBack.Contents[1].State.Created);
            Assert.AreEqual(400, bagBack.Contents[2].State.FluidMl);
            StringAssert.DoesNotContain("\"State\"", JsonConvert.SerializeObject(WorldStateMapper.ToDto(InvWith(db, "stone", 5)), JsonDefaults.Create(false)),
                "plain items are saved exactly as before");
        }

        [Test]
        public void OlderSaves_WithoutState_AndUnknownFluids_LoadCleanly()
        {
            ContentDatabase db = TestContent();
            const string old = "{\"Id\":5,\"Label\":\"Old\",\"Slots\":4,\"MaxWeight\":0,\"Items\":[{\"Index\":0,\"ItemId\":\"stone\",\"Quantity\":7,\"Durability\":0}]}";
            var warnings = new List<string>();
            Inventory inv = WorldStateMapper.FromDto(JsonConvert.DeserializeObject<InventoryDto>(old, JsonDefaults.Create(false)), db, null, warnings);
            Assert.AreEqual(7, inv.Count("stone"));
            Assert.IsNull(inv.GetSlot(0).State);
            Assert.IsEmpty(warnings);

            const string odd = "{\"Id\":6,\"Label\":\"Odd\",\"Slots\":2,\"Items\":[{\"Index\":0,\"ItemId\":\"t_bottle\",\"Quantity\":1,\"State\":{\"Fluid\":\"nectar\",\"FluidMl\":300}}]}";
            inv = WorldStateMapper.FromDto(JsonConvert.DeserializeObject<InventoryDto>(odd, JsonDefaults.Create(false)), db, null, warnings);
            Assert.IsNull(inv.GetSlot(0).State, "an unknown fluid is emptied out");
            Assert.AreEqual(1, warnings.Count);
        }

        private static Inventory InvWith(ContentDatabase db, string id, int qty)
        {
            Inventory inv = Inv(db);
            inv.TryAdd(id, qty);
            return inv;
        }

        // ------------------------------------------------------------------ session commands

        [Test]
        public void Session_EatsFood_AndCooksOnlyAtALitFire()
        {
            ContentDatabase db = TestContent();
            GameSession s = NewGameFactory.Create(db, 4242, GameSettings.FromPreset(DifficultyPreset.Survival));
            s.Threats.SpawningEnabled = false;
            Inventory inv = s.Player.Inventory;
            inv.TryAdd(Steak, 2);
            int slot = SlotOf(inv, Steak);
            Assert.AreEqual("no_fire", s.ItemUse.Cook(slot).Code);

            Structure fire = TestSupport.Build(s.World, "campfire", new Vec3(s.Player.Position.X + 1.5f, s.Player.Position.Y, s.Player.Position.Z));
            fire.Heater.Lit = true;
            OpResult cooked = s.ItemUse.Cook(slot);
            Assert.IsTrue(cooked.Ok, cooked.ToString());
            Assert.AreEqual(CookState.Cooked, inv.GetSlot(slot).State.Cook);

            s.Player.NextActionTime = 0;
            s.Player.Vitals.Hunger = 10f;
            OpResult ate = s.UseItem(slot);
            Assert.IsTrue(ate.Ok, ate.ToString());
            Assert.AreEqual(1, inv.Count(Steak));
            Assert.Greater(s.Player.Vitals.Hunger, 10f + 400f / 8f);
            Assert.AreEqual(0f, s.Player.Vitals.Sickness, "cooked steak is safe");
        }

        [Test]
        public void ItemClock_FollowsTheGameClock()
        {
            GameSession s = TestSupport.NewSession(77);
            s.Threats.SpawningEnabled = false;
            for (int i = 0; i < 40; i++) s.Update(0.25);
            Assert.AreEqual(s.World.Clock.GameHours, ItemClock.Now, 1e-9);
            Assert.Greater(ItemClock.Now, 0.0);
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }
    }
}
