using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The catalogue's recipe graph (tools/item-catalog/recipes.py, Content/Recipes): every recipe can be made from
    /// things the world provides, the main chains run end to end, and a station recipe actually crafts.
    /// </summary>
    public class RecipeGraphTests
    {
        [Test]
        public void EveryRecipe_CanBeMadeFromThingsThePlayerCanObtain()
        {
            ContentDatabase db = TestSupport.Content;
            Assert.Greater(db.Recipes.Count, 500, "the catalogue's recipe packs are loaded");
            List<string> unreachable = CatalogSweepTests.UnreachableRecipes(db);
            Assert.IsEmpty(unreachable, $"{unreachable.Count} recipes need something that cannot be obtained, for example:\n"
                + string.Join("\n", unreachable.GetRange(0, System.Math.Min(30, unreachable.Count))));
        }

        [Test]
        public void EveryCatalogueBuilding_CostsThingsThePlayerCanObtain()
        {
            ContentDatabase db = TestSupport.Content;
            Assert.IsNotEmpty(db.Buildings.Values.Where(b => !string.IsNullOrEmpty(b.Pack)).ToList(), "the catalogue has buildings");
            List<string> unbuildable = CatalogSweepTests.UnbuildableCatalogueBuildings(db);
            Assert.IsEmpty(unbuildable, "catalogue buildings that cost something that cannot be obtained:\n" + string.Join("\n", unbuildable));
            // The masonry chain: clay from a bag, pressed into a brick and fired.
            AssertChain(db, "unpack_claybag", "press_clay_brick_unfired", "fire_clay_brick_unfired");
            AssertChain(db, "stone_stone_block", "stone_stone_wheel");
        }

        [Test]
        public void TheMainChains_RunEndToEnd()
        {
            ContentDatabase db = TestSupport.Content;
            // Recipe ids that must exist and chain: each one's outputs feed the next one's inputs.
            AssertChain(db, "unpack_claybag", "press_clay_brick_unfired", "fire_clay_brick_unfired");
            AssertChain(db, "make_coke", "make_steel", "forge_ball_peen_hammer_head", "assemble_ball_peen_hammer_ball_peen_hammer_head");
            AssertChain(db, "butcher_cow_head_angus", "crush_cow_skull", "craft_sharp_fragment_bone", "craft_needle_bone");
            AssertChain(db, "tan_cow_hide", "strip_leather_crude_large");
            AssertChain(db, "make_yarn_from_wool", "make_thread_from_yarn");
        }

        [Test]
        public void ABenchRecipe_FromTheCatalogue_CraftsThroughTheGame()
        {
            GameSession s = TestSupport.NewSession(43);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            RecipeDefinition r = s.Content.Recipe("unpack_nails_box");
            Assert.IsNotNull(r);
            Assert.IsTrue(r.IsHandRecipe);
            s.Player.Inventory.TryAdd("nails_box", 1);
            OpResult queued = s.Craft(r.Id);
            Assert.IsTrue(queued.Ok, queued.Message);
            TestSupport.Run(s, r.Duration + 0.5);
            Assert.AreEqual(0, s.Player.Inventory.Count("nails_box"));
            Assert.AreEqual(r.Outputs[0].Quantity, s.Player.Inventory.Count("nails"));
        }

        private static void AssertChain(ContentDatabase db, params string[] ids)
        {
            RecipeDefinition prev = null;
            foreach (string id in ids)
            {
                RecipeDefinition r = db.Recipe(id);
                Assert.IsNotNull(r, $"recipe {id}");
                if (prev != null)
                {
                    var made = new HashSet<string>();
                    foreach (ItemAmount o in prev.Outputs) made.Add(o.ItemId);
                    Assert.IsTrue(r.Inputs.Exists(a => made.Contains(a.ItemId)), $"{prev.Id} feeds {id}");
                }
                prev = r;
            }
        }
    }
}
