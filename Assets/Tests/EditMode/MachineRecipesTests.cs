using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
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
            Assert.IsFalse(recipes.All.Any(e => e.Standing == RecipeStanding.Ready));

            s.Player.Inventory.TryAdd("wood", 3);
            Assert.IsTrue(recipes.Refresh());
            List<RecipeEntry> shown = Listed(recipes);
            Assert.AreEqual(recipes.All.Count, shown.Count);
            Assert.AreEqual(RecipeStanding.Ready, shown[0].Standing);
            Assert.IsTrue(shown.TakeWhile(e => e.Standing == RecipeStanding.Ready).Any(e => e.Recipe.Id == "charcoal"));
            for (int i = 1; i < shown.Count; i++) Assert.LessOrEqual((int)shown[i - 1].Standing, (int)shown[i].Standing);
        }

        [Test]
        public void WhatLiesInTheMachine_CountsWithTheBackpack()
        {
            GameSession s = TestSupport.NewSession(72);
            Empty(s);
            Structure furnace = Furnace(s);
            var recipes = new MachineRecipes(s, furnace.Id);
            RecipeEntry charcoal = recipes.All.First(e => e.Recipe.Id == "charcoal");
            s.Player.Inventory.TryAdd("wood", 1);
            recipes.Refresh();
            Assert.AreEqual(RecipeStanding.OneShort, charcoal.Standing);
            StringAssert.StartsWith("2 ", charcoal.Lacks);
            furnace.Machine.Input.TryAdd("wood", 2);
            recipes.Refresh();
            Assert.AreEqual(RecipeStanding.Ready, charcoal.Standing);
            Assert.AreEqual("", charcoal.Lacks);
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
