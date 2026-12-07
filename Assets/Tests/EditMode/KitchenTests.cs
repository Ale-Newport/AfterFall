using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The kitchen: sealed tins need a tin opener or a knife; colonists eat the catalogue's food as it is now (and leave
    /// rotten food, raw meat and tins they cannot open); a stew cooked at a campfire with a spoon serves two bowls and the
    /// pot comes back; every cooking action has its tool and its recipes.
    /// </summary>
    public sealed class KitchenTests
    {
        private static readonly string[] Actions = { "boil", "fry", "bake", "stir", "turn", "grate", "roll", "strain", "slice", "skewer", "baste", "open_can" };

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static GameSession Home(out ColonistState c, out Structure crate)
        {
            GameSession s = TestSupport.NewSession(6161);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.1); // morning, not night
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            c = s.World.Colonists.Values.First();
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            // The survivor steps away so nothing in the backpack is near the crate.
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static int Bowls(GameSession s, ColonistState c, Structure crate, string id) =>
            c.Carry.Count(id) + crate.Storage.Count(id) + s.World.Drops.Values.Sum(d => d.Contents.Count(id));

        [Test]
        public void Tins_AreOpenedWithATinOpenerOrAKnife()
        {
            GameSession s = TestSupport.NewSession(6162);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            ItemDefinition tin = TestSupport.Content.Items.All.Where(d => d.Food != null && d.Food.Sealed).OrderBy(d => d.Id, System.StringComparer.Ordinal).First();
            Assert.IsTrue(bag.TryAdd(tin.Id, 2));
            s.Player.Vitals.Hunger = 20f;

            OpResult shut = s.UseItem(SlotOf(bag, tin.Id));
            Assert.IsFalse(shut.Ok);
            StringAssert.Contains("tin opener", shut.Message);
            Assert.AreEqual(2, bag.Count(tin.Id));

            Assert.IsTrue(bag.TryAdd("tin_opener", 1));
            s.Player.NextActionTime = 0;
            OpResult opened = s.UseItem(SlotOf(bag, tin.Id));
            Assert.IsTrue(opened.Ok, opened.Message);
            StringAssert.Contains("tin opener", opened.Message);
            Assert.AreEqual(1, bag.Count(tin.Id));
            Assert.AreEqual(1, bag.Count("tin_can"), "the empty tin is kept");
            Assert.AreEqual(1, bag.Count("tin_opener"), "the opener is kept");

            // Without the opener a kitchen knife does it, and it wears a little.
            bag.TakeFromSlot(SlotOf(bag, "tin_opener"), 1);
            Assert.IsTrue(bag.TryAdd("kitchen_knife", 1));
            int knife = SlotOf(bag, "kitchen_knife");
            int sharp = bag.GetSlot(knife).Durability;
            s.Player.NextActionTime = 0;
            Assert.IsTrue(s.UseItem(SlotOf(bag, tin.Id)).Ok);
            Assert.AreEqual(0, bag.Count(tin.Id));
            Assert.Less(bag.GetSlot(SlotOf(bag, "kitchen_knife")).Durability, sharp);
        }

        [Test]
        public void ColonistsEat_CatalogueFood_AndKeepTheBowl()
        {
            GameSession s = Home(out ColonistState c, out Structure crate);
            crate.Storage.TryAdd("stew_bowl", 1);
            c.Vitals.Hunger = 15f;
            TestSupport.Run(s, 30, 0.1);
            Assert.AreEqual(0, crate.Storage.Count("stew_bowl"), "the colonist ate the stew");
            Assert.Greater(c.Vitals.Hunger, 50f);
            Assert.AreEqual(1, Bowls(s, c, crate, "bowl"), "the bowl was kept, not lost");
            Assert.IsTrue(c.MoraleReasons.Any(m => m.Reason == "a hot meal"), "a stew is a hot meal");
        }

        [Test]
        public void Colonists_LeaveRottenFood_RawMeat_AndTinsTheyCannotOpen()
        {
            GameSession s = Home(out ColonistState c, out Structure crate);
            double now = s.World.Clock.GameHours;
            crate.Storage.TryAdd("bread", 1, -1, ItemState.Default.WithCreated(now - 2000.0));
            crate.Storage.TryAdd("beef", 1);
            crate.Storage.TryAdd("canned_chili", 1);
            c.Vitals.Hunger = 15f;
            TestSupport.Run(s, 20, 0.1);
            Assert.AreEqual(1, crate.Storage.Count("bread"), "rotten bread is left");
            Assert.AreEqual(1, crate.Storage.Count("beef"), "raw beef is left for the cook");
            Assert.AreEqual(1, crate.Storage.Count("canned_chili"), "nobody can open the tin");
            Assert.Less(c.Vitals.Hunger, 20f);

            crate.Storage.TryAdd("tin_opener", 1);
            TestSupport.Run(s, 20, 0.1);
            Assert.AreEqual(0, crate.Storage.Count("canned_chili"), "with an opener in the crate the tin is eaten");
            Assert.AreEqual(1, Bowls(s, c, crate, "tin_can"));
            Assert.Greater(c.Vitals.Hunger, 40f);
        }

        [Test]
        public void ColonistsCount_CatalogueFoodAsFoodInStore()
        {
            GameSession s = Home(out ColonistState c, out Structure crate);
            TestSupport.Run(s, 2.0, 0.25);
            float hungry = c.MoraleReasons.Where(m => m.Reason.Contains("food")).Sum(m => m.Points);
            crate.Storage.TryAdd("bread", 6);
            crate.Storage.TryAdd("canned_chili", 6);
            TestSupport.Run(s, 2.0, 0.25);
            float fed = c.MoraleReasons.Where(m => m.Reason.Contains("food")).Sum(m => m.Points);
            Assert.Greater(fed, hungry, "a store of catalogue food reassures the colonists");
        }

        [Test]
        public void AStew_CookedAtTheFire_ServesTwoBowls_AndThePotComesBack()
        {
            GameSession s = TestSupport.NewSession(6163);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Structure fire = TestSupport.Build(s.World, "campfire", s.Player.Position + new Vec3(1.5f, 0f, 0f));
            fire.Heater.Fuel.TryAdd("wood", 2);
            fire.Enabled = true;
            fire.Heater.Lit = true;
            foreach (string id in new[] { "pot", "water_bottle", "beef", "potato", "carrots" }) Assert.IsTrue(bag.TryAdd(id, 1), id);

            const string stew = "stew_beef_pot";
            CraftCheck without = s.CheckRecipe(stew);
            Assert.IsFalse(without.CanCraft);
            CollectionAssert.Contains(without.MissingTools, "stir");
            StringAssert.Contains("spoon", without.Reason);

            Assert.IsTrue(bag.TryAdd("wooden_spoon", 1));
            OpResult cooking = s.Craft(stew);
            Assert.IsTrue(cooking.Ok, cooking.Message);
            RecipeDefinition r = s.Content.Recipe(stew);
            Assert.AreEqual(r, s.Player.Crafting.Tick(r.Duration + 1f, bag, s.Content.Recipes));
            Assert.AreEqual(1, bag.Count("pot_of_stew"));
            Assert.AreEqual(0, bag.Count("pot"), "the pot holds the stew");
            Assert.AreEqual(1, bag.Count("empty_bottle"));
            Assert.AreEqual(1, bag.Count("wooden_spoon"), "the spoon is kept");

            Assert.IsTrue(bag.TryAdd("bowl", 2));
            const string serve = "serve_pot_of_stew_bowl";
            OpResult served = s.Craft(serve);
            Assert.IsTrue(served.Ok, served.Message);
            RecipeDefinition sr = s.Content.Recipe(serve);
            Assert.AreEqual(sr, s.Player.Crafting.Tick(sr.Duration + 1f, bag, s.Content.Recipes));
            Assert.AreEqual(2, bag.Count("stew_bowl"));
            Assert.AreEqual(1, bag.Count("pot"), "the pot comes back empty");

            s.Player.Vitals.Hunger = 20f;
            s.Player.NextActionTime = 0;
            float before = s.Player.Vitals.Hunger;
            Assert.IsTrue(s.UseItem(SlotOf(bag, "stew_bowl")).Ok);
            Assert.Greater(s.Player.Vitals.Hunger, before + 30f);
            Assert.AreEqual(1, bag.Count("bowl"), "the bowl is kept");
        }

        [Test]
        public void EveryCookingAction_HasItsToolsItsRecipesAndAName()
        {
            ContentDatabase db = TestSupport.Content;
            foreach (string action in Actions)
            {
                Assert.IsTrue(db.Items.All.Any(d => d.Tool != null && d.Tool.Can(action)), $"something does {action}");
                Assert.IsFalse(ToolActions.Noun(action).StartsWith("a tool that can"), $"{action} is named");
                if (action == "open_can") continue;
                Assert.IsTrue(db.Recipes.Values.Any(r => r.NeedsTools && r.Tools.Any(t => ToolActions.Alternatives(t).Contains(action))), $"a recipe needs {action}");
            }
            Assert.Greater(db.Recipes.Values.Count(r => r.Pack == "catalog_kitchen"), 80);
            Assert.IsEmpty(ContentValidator.Validate(db));
        }

        [Test]
        public void MealsInVessels_GiveTheVesselBack_PotsHoldTwoServings_AndTinsAreSealed()
        {
            ContentDatabase db = TestSupport.Content;
            ItemDefinition pot = db.Items.Get("pot_of_stew"), bowl = db.Items.Get("stew_bowl");
            Assert.AreEqual("pot", pot.Food.Returns);
            Assert.AreEqual("bowl", bowl.Food.Returns);
            Assert.AreEqual("clay_bowl", db.Items.Get("stew_bowl_clay").Food.Returns);
            Assert.AreEqual("pot_forged", db.Items.Get("pot_stew_forged").Food.Returns);
            Assert.AreEqual("saucepan", db.Items.Get("pasta_pan").Food.Returns);
            Assert.AreEqual("bucket", db.Items.Get("bucket_of_soup").Food.Returns);
            Assert.Greater(pot.Food.Calories, bowl.Food.Calories * 1.6f, "a pot is two bowls");
            Assert.Greater(pot.Food.Warmth, 0f, "a stew is hot food");
            ItemDefinition saucepan = db.Items.Get("saucepan");
            Assert.IsNotNull(saucepan.Fluid, "a saucepan holds water");
            Assert.IsTrue(saucepan.Tool.Can("boil"));
            List<ItemDefinition> tins = db.Items.All.Where(d => d.Food != null && d.Food.Sealed).ToList();
            Assert.Greater(tins.Count, 20);
            foreach (ItemDefinition t in tins) Assert.AreEqual("tin_can", t.Food.Returns, t.Id);
            Assert.AreEqual("Forged Pot", db.Items.Get("pot_forged").Name);
            Assert.AreEqual("Pot of Water and Pasta", db.Items.Get("water_pot_pasta").Name);
        }
    }
}
