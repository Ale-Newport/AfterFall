using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The recipe list of a machine: what can start now first, checked again only when something changed.</summary>
    public class MachineRecipesTests
    {
        private static Structure Furnace(GameSession s) =>
            TestSupport.Build(s.World, "furnace", new Vec3(s.Player.Position.X + 2f, s.Player.Position.Y, s.Player.Position.Z));

        private static void Empty(GameSession s)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
            {
                string item = s.Player.Inventory.GetSlot(i).ItemId;
                if (!string.IsNullOrEmpty(item)) s.Player.Inventory.TryRemove(item, s.Player.Inventory.Count(item));
            }
        }

        private static List<RecipeEntry> Listed(MachineRecipes recipes, params string[] words)
        {
            var shown = new List<RecipeEntry>();
            recipes.Select(words.Length == 0 ? null : words, shown);
            return shown;
        }

        private static RecipeEntry Of(MachineRecipes recipes, string id) => recipes.All.First(e => e.Recipe.Id == id);

        [Test]
        public void WhatCanStartNow_StandsAtTheTop()
        {
            GameSession s = TestSupport.NewSession(71);
            Empty(s);
            Structure furnace = Furnace(s);
            var recipes = new MachineRecipes(s, furnace.Id);
            Assert.Greater(recipes.All.Count, 9, "a furnace has more recipes than fit without a search");
            Assert.IsTrue(recipes.All.All(e => e.Recipe.Station == "furnace"));
            recipes.Refresh();
            Assert.IsFalse(recipes.All.Any(e => e.Standing <= RecipeStanding.Stopped));

            furnace.Machine.Input.TryAdd("wood", 3);
            furnace.Machine.Fuel.TryAdd("charcoal", 1);
            Assert.IsTrue(recipes.Refresh());
            List<RecipeEntry> shown = Listed(recipes);
            Assert.AreEqual(recipes.All.Count, shown.Count);
            Assert.AreEqual(RecipeStanding.Ready, shown[0].Standing);
            Assert.IsTrue(shown.TakeWhile(e => e.Standing == RecipeStanding.Ready).Any(e => e.Recipe.Id == "charcoal"));
            for (int i = 1; i < shown.Count; i++) Assert.LessOrEqual((int)shown[i - 1].Standing, (int)shown[i].Standing);
        }

        [Test]
        public void WhatIsInTheBackpack_HasToBeLoadedFirst()
        {
            GameSession s = TestSupport.NewSession(72);
            Empty(s);
            Structure furnace = Furnace(s);
            var recipes = new MachineRecipes(s, furnace.Id);
            RecipeEntry charcoal = Of(recipes, "charcoal");
            s.Player.Inventory.TryAdd("wood", 1);
            recipes.Refresh();
            Assert.AreEqual(RecipeStanding.OneShort, charcoal.Standing);
            Assert.AreEqual(s.Content.Items.NameOf("wood") + " ×2", charcoal.Lacks);
            Assert.AreEqual(2, charcoal.Missing.Single().Quantity);
            string wood = s.Content.Items.NameOf("wood");
            Assert.AreEqual($"{wood} ×3 in 10 s", recipes.Formula(charcoal.Recipe));
            Assert.AreEqual($"<{wood} ×3 (2 more)> in 10 s", recipes.Formula(charcoal.Recipe, charcoal.Missing, "<", ">"));

            // All of the wood goes in as the ingredient: nothing is left to burn.
            furnace.Machine.Input.TryAdd("wood", 2);
            recipes.Refresh();
            Assert.AreEqual(RecipeStanding.Stopped, charcoal.Standing);
            Assert.AreEqual("Needs fuel", charcoal.Lacks);

            s.Player.Inventory.TryAdd("wood", 1);
            recipes.Refresh();
            Assert.AreEqual(RecipeStanding.AtHand, charcoal.Standing, "one to load and one to burn");
            Assert.AreEqual("", charcoal.Lacks);
            Assert.IsEmpty(charcoal.Missing);

            furnace.Machine.Input.TryAdd("wood", 1);
            recipes.Refresh();
            Assert.AreEqual(RecipeStanding.AtHand, charcoal.Standing);
            Assert.AreEqual("fuel", charcoal.Lacks, "only the fuel is still in the backpack");
        }

        [Test]
        public void SeveralMissingThings_AreAllNamed()
        {
            GameSession s = TestSupport.NewSession(76);
            Empty(s);
            var recipes = new MachineRecipes(s, Furnace(s).Id);
            recipes.Refresh();
            List<RecipeEntry> shorts = recipes.All.Where(e => e.Standing == RecipeStanding.Short).ToList();
            Assert.IsNotEmpty(shorts, "something in a furnace takes two ingredients");
            foreach (RecipeEntry e in shorts)
            {
                Assert.AreEqual(e.Recipe.Inputs.Count, e.Missing.Count, e.Recipe.Id);
                foreach (ItemAmount a in e.Recipe.Inputs) StringAssert.Contains(Names.Counted(a.Quantity, s.Content.Items.NameOf(a.ItemId)), e.Lacks);
            }
        }

        [Test]
        public void WithoutPower_NothingIsSaidToStart()
        {
            GameSession s = TestSupport.NewSession(77);
            Empty(s);
            Structure shop = TestSupport.Build(s.World, "workshop", new Vec3(s.Player.Position.X + 3f, s.Player.Position.Y, s.Player.Position.Z));
            var recipes = new MachineRecipes(s, shop.Id);
            RecipeEntry gears = recipes.All.First(e => s.World.Tech.IsUnlocked(e.Recipe.RequiredTech));
            foreach (ItemAmount a in gears.Recipe.Inputs) Assert.IsTrue(shop.Machine.Input.TryAdd(a.ItemId, a.Quantity));
            TestSupport.Run(s, 0.5);
            recipes.Refresh();
            Assert.AreEqual(RecipeStanding.Stopped, gears.Standing);
            Assert.AreEqual("No power", gears.Lacks);

            Structure generator = TestSupport.Build(s.World, "generator", new Vec3(s.Player.Position.X + 6f, s.Player.Position.Y, s.Player.Position.Z));
            if (!s.World.PowerLinks.Any(l => l.Involves(generator.Id) && l.Involves(shop.Id))) s.World.PowerLinks.Add(new Afterfall.Domain.World.PowerLink(shop.Id, generator.Id));
            s.World.MarkPowerTopologyChanged();
            string fuel = s.Content.Items.All.First(i => i.EnergyKJ > 0f && generator.Generator.Fuel.Accepts(i.Id)).Id;
            Assert.IsTrue(generator.Generator.Fuel.TryAdd(fuel, 1));
            TestSupport.Run(s, 0.5);
            Assert.IsTrue(recipes.Refresh());
            Assert.AreEqual(RecipeStanding.Ready, gears.Standing, "the generator has power to spare for a machine that asks for none yet");

            s.ToggleEnabled(shop.Id);
            recipes.Refresh();
            Assert.AreEqual("Switched off", gears.Lacks);
        }

        // Whatever lies in the machine, in a crate beside it or one out of its reach, burning or not: it starts on what is marked, and on nothing else.
        [Test]
        public void CanStart_IsWhatTheMachineDoes()
        {
            GameSession s = TestSupport.NewSession(78);
            var random = new DeterministicRandom(781);
            foreach (string tech in s.Content.Techs.Keys) s.World.Tech.Unlocked.Add(tech);
            List<RecipeDefinition> all = s.Content.RecipesForStation("furnace");
            int starts = 0, stopped = 0;
            for (int n = 0; n < 160; n++)
            {
                RecipeDefinition r = all[random.Range(0, all.Count)];
                var at = new Vec3(s.Player.Position.X + 20f + n % 16 * 12f, s.Player.Position.Y, s.Player.Position.Z + 20f + n / 16 * 12f);
                Structure furnace = TestSupport.Build(s.World, "furnace", at);
                Structure crate = TestSupport.Build(s.World, "storage_crate", new Vec3(at.X + (random.Chance(0.75f) ? 2f : 5f), at.Y, at.Z));
                foreach (ItemAmount a in r.Inputs)
                {
                    int inside = random.Chance(0.5f) ? a.Quantity : random.Range(0, a.Quantity + 1);
                    if (inside > 0) furnace.Machine.Input.TryAdd(a.ItemId, inside);
                    int beside = random.Chance(0.7f) ? a.Quantity - inside : 0;
                    if (beside > 0) crate.Storage.TryAdd(a.ItemId, beside);
                }
                if (random.Chance(0.5f)) furnace.Machine.Fuel.TryAdd("wood", 1);
                if (random.Chance(0.4f)) crate.Storage.TryAdd("wood", random.Range(1, 4));
                if (random.Chance(0.2f))
                {
                    string other = all[random.Range(0, all.Count)].Outputs[0].ItemId;
                    for (int i = 0; i < furnace.Machine.Output.SlotCount; i++) furnace.Machine.Output.SetSlotRaw(i, new ItemStack(other, s.Content.Items.Get(other).MaxStack));
                }
                var recipes = new MachineRecipes(s, furnace.Id);
                recipes.Refresh();
                RecipeEntry e = Of(recipes, r.Id);
                Assert.IsTrue(s.Machines.SetRecipe(furnace, r.Id).Ok);
                TestSupport.Run(s, 0.6);
                bool runs = furnace.Machine.CycleActive || furnace.Machine.CompletedCycles > 0;
                Assert.AreEqual(e.Standing == RecipeStanding.Ready, runs, $"{n}: {r.Id} is marked {e.Standing} {e.Lacks}; the machine says {furnace.Machine.StatusDetail}");
                if (runs) starts++;
                else if (e.Standing == RecipeStanding.Stopped) stopped++;
                s.World.RemoveStructure(furnace.Id);
                s.World.RemoveStructure(crate.Id);
            }
            Assert.Greater(starts, 20);
            Assert.Greater(stopped, 10);
        }

        [Test]
        public void NothingNew_IsNotCheckedAgain()
        {
            GameSession s = TestSupport.NewSession(73);
            var recipes = new MachineRecipes(s, Furnace(s).Id);
            Assert.IsTrue(recipes.Refresh());
            int revision = recipes.Revision;
            Assert.IsFalse(recipes.Refresh());
            Assert.AreEqual(revision, recipes.Revision);
            s.Player.Inventory.TryAdd("nails", 1);
            Assert.IsTrue(recipes.Refresh());
        }

        [Test]
        public void AMachineThatWaits_DoesNotTurnTheListOver()
        {
            GameSession s = TestSupport.NewSession(79);
            Structure furnace = Furnace(s);
            var recipes = new MachineRecipes(s, furnace.Id);
            Assert.IsTrue(s.Machines.SetRecipe(furnace, "charcoal").Ok);
            TestSupport.Run(s, 0.5);
            recipes.Refresh();
            int revision = recipes.Revision;
            for (int i = 0; i < 20; i++)
            {
                TestSupport.Run(s, 0.1);
                recipes.Refresh();
            }
            Assert.AreEqual(revision, recipes.Revision);
        }

        [Test]
        public void Search_FindsByProductAndIngredient()
        {
            GameSession s = TestSupport.NewSession(74);
            var recipes = new MachineRecipes(s, Furnace(s).Id);
            recipes.Refresh();
            CollectionAssert.Contains(Listed(recipes, "scrap").Select(e => e.Recipe.Id).ToList(), "smelt_scrap");
            Assert.IsTrue(Listed(recipes, "iron", "ore").Any(e => e.Recipe.Id == "smelt_iron"));
            Assert.AreEqual(0, Listed(recipes, "no such thing").Count);
        }

        [Test]
        public void SomethingThatIsNoMachine_HasNoRecipes()
        {
            GameSession s = TestSupport.NewSession(75);
            Structure crate = TestSupport.Build(s.World, "storage_crate", s.Player.Position);
            var recipes = new MachineRecipes(s, crate.Id);
            Assert.AreEqual(0, recipes.All.Count);
            Assert.IsFalse(recipes.Refresh());
        }
    }
}
