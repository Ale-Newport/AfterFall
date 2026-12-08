using System.Collections.Generic;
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
    /// Tools in crafting (a recipe names the tools it needs by action; they are found in the backpack or a crate within
    /// reach, kept and worn) and sharpening edged tools with a whetstone or a file.
    /// </summary>
    public class ToolCraftingTests
    {
        private static GameSession NewSession()
        {
            GameSession s = TestSupport.NewSession(77);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            TestSupport.Build(s.World, "workbench", s.Player.Position + new Vec3(2f, 0f, 0f));
            return s;
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        [Test]
        public void ARecipeThatNeedsASaw_SaysSo_ThenCraftsWithOne_AndWearsIt()
        {
            GameSession s = NewSession();
            RecipeDefinition r = s.Content.Recipe("craft_cutting_board_wooden");
            Assert.IsNotNull(r);
            CollectionAssert.Contains(r.Tools, "saw");
            s.Player.Inventory.TryAdd("planks", 1);

            CraftCheck without = s.CheckRecipe(r.Id);
            Assert.IsFalse(without.CanCraft);
            CollectionAssert.Contains(without.MissingTools, "saw");
            StringAssert.Contains("a saw", without.Reason);
            Assert.IsFalse(s.Craft(r.Id).Ok, "no saw, no board");
            Assert.AreEqual(1, s.Player.Inventory.Count("planks"), "nothing was used up");

            s.Player.Inventory.TryAdd("saw", 1);
            int saw = SlotOf(s.Player.Inventory, "saw");
            int before = s.Player.Inventory.GetSlot(saw).Durability;
            OpResult queued = s.Craft(r.Id);
            Assert.IsTrue(queued.Ok, queued.Message);
            TestSupport.Run(s, r.Duration + 0.5);
            Assert.AreEqual(1, s.Player.Inventory.Count("cutting_board_wooden"));
            Assert.AreEqual(1, s.Player.Inventory.Count("saw"), "the saw is kept");
            Assert.Less(s.Player.Inventory.GetSlot(saw).Durability, before, "and worn");
        }

        [Test]
        public void AToolInACrateWithinReach_Counts_OneOutOfReachDoesNot()
        {
            GameSession s = NewSession();
            Structure near = TestSupport.Build(s.World, "storage_crate", s.Player.Position + new Vec3(-2f, 0f, 0f));
            Structure far = TestSupport.Build(s.World, "storage_crate", s.Player.Position + new Vec3(-30f, 0f, 0f));
            far.Storage.TryAdd("saw", 1);
            s.Player.Inventory.TryAdd("planks", 2);
            Assert.IsFalse(s.CheckRecipe("craft_cutting_board_wooden").CanCraft, "a saw 30 m away is no use");

            near.Storage.TryAdd("saw", 1);
            int before = near.Storage.GetSlot(0).Durability;
            Assert.IsTrue(s.CheckRecipe("craft_cutting_board_wooden").CanCraft, s.CheckRecipe("craft_cutting_board_wooden").Reason);
            Assert.IsTrue(s.Craft("craft_cutting_board_wooden").Ok);
            Assert.Less(near.Storage.GetSlot(0).Durability, before, "the saw in the crate by the bench did the work");
            Assert.AreEqual(1, near.Storage.Count("saw"), "and stayed in the crate");
        }

        [Test]
        public void Alternatives_AKnifeCarvesWhenThereIsNoChisel()
        {
            GameSession s = NewSession();
            RecipeDefinition r = s.Content.Recipe("carve_small_handle");
            CollectionAssert.Contains(r.Tools, "carve|cut");
            s.Player.Inventory.TryAdd("planks", 1);
            CraftCheck without = s.CheckRecipe(r.Id);
            StringAssert.Contains("a chisel or a knife", without.Reason);
            s.Player.Inventory.TryAdd("kitchen_knife", 1);
            Assert.IsTrue(s.CheckRecipe(r.Id).CanCraft, s.CheckRecipe(r.Id).Reason);
        }

        [Test]
        public void Forging_NeedsAnAnvil_AHammer_AndTongs_AndWearsEachOnce()
        {
            GameSession s = NewSession();
            s.World.Tech.Unlocked.Add("metalworking");
            RecipeDefinition r = s.Content.Recipe("forge_ball_peen_hammer_head");
            CollectionAssert.AreEquivalent(new[] { "smith", "hammer", "grip" }, r.Tools);
            s.Player.Inventory.TryAdd("steel_ingot", 2);
            CraftCheck without = s.CheckRecipe(r.Id);
            CollectionAssert.AreEquivalent(new[] { "smith", "hammer", "grip" }, without.MissingTools);

            // The anvil is too heavy to carry about: it sits in a crate by the bench.
            Structure crate = TestSupport.Build(s.World, "storage_crate", s.Player.Position + new Vec3(0f, 0f, 2f));
            crate.Storage.TryAdd("blacksmith_anvil", 1);
            s.Player.Inventory.TryAdd("hammer", 1);
            s.Player.Inventory.TryAdd("pliers", 1);
            var before = new Dictionary<string, int>
            {
                ["anvil"] = crate.Storage.GetSlot(0).Durability,
                ["hammer"] = s.Player.Inventory.GetSlot(SlotOf(s.Player.Inventory, "hammer")).Durability,
                ["pliers"] = s.Player.Inventory.GetSlot(SlotOf(s.Player.Inventory, "pliers")).Durability,
            };
            OpResult queued = s.Craft(r.Id);
            Assert.IsTrue(queued.Ok, queued.Message);
            Assert.AreEqual(before["anvil"] - 1, crate.Storage.GetSlot(0).Durability);
            Assert.AreEqual(before["hammer"] - 1, s.Player.Inventory.GetSlot(SlotOf(s.Player.Inventory, "hammer")).Durability);
            Assert.AreEqual(before["pliers"] - 1, s.Player.Inventory.GetSlot(SlotOf(s.Player.Inventory, "pliers")).Durability);
            TestSupport.Run(s, r.Duration + 0.5);
            Assert.AreEqual(1, s.Player.Inventory.Count("ball_peen_hammer_head"));
        }

        [Test]
        public void EveryToolRequirement_IsAPlayerRecipe_AndSomeItemMeetsIt()
        {
            ContentDatabase db = TestSupport.Content;
            int withTools = 0;
            var problems = new List<string>();
            foreach (RecipeDefinition r in db.Recipes.Values)
            {
                if (r.Tools == null || r.Tools.Count == 0) continue;
                withTools++;
                if (r.Station != "" && r.Station != "workbench" && r.Station != "campfire") problems.Add($"{r.Id}: tools on a machine recipe ({r.Station})");
                foreach (string req in r.Tools)
                {
                    bool met = false;
                    foreach (ItemDefinition d in db.Items.All) met |= ToolActions.Satisfies(d, req);
                    if (!met) problems.Add($"{r.Id}: nothing can {req}");
                }
            }
            Assert.Greater(withTools, 200, "the catalogue's crafts name their tools");
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.IsEmpty(ContentValidator.Validate(db));
        }

        [Test]
        public void ABlade_IsSharpenedWithAWhetstone_UpToItsFullEdge()
        {
            GameSession s = NewSession();
            Inventory inv = s.Player.Inventory;
            inv.TryAdd("kitchen_knife", 1);
            inv.TryAdd("whetstone", 1);
            int knife = SlotOf(inv, "kitchen_knife"), stone = SlotOf(inv, "whetstone");
            ItemDefinition def = s.Content.Items.Get("kitchen_knife");
            Assert.IsTrue(SharpenRules.IsEdged(def), "a kitchen knife has an edge");
            int max = def.MaxDurability;
            inv.Wear(knife, max - (int)(max * 0.4f));
            int dull = inv.GetSlot(knife).Durability, stoneBefore = inv.GetSlot(stone).Durability;

            OpResult r = s.Sharpen(knife);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(dull + (int)System.Math.Ceiling(max * SharpenRules.Restore), inv.GetSlot(knife).Durability);
            Assert.Less(inv.GetSlot(stone).Durability, stoneBefore, "the whetstone wears");
            Assert.IsTrue(s.Sharpen(knife).Ok);
            Assert.AreEqual(max, inv.GetSlot(knife).Durability, "never sharper than new");
            OpResult again = s.Sharpen(knife);
            Assert.IsFalse(again.Ok);
            Assert.AreEqual("sharp", again.Code);
        }

        [Test]
        public void OnlyEdgedThings_AreSharpened_AndOnlyWithAWhetstoneOrFile()
        {
            GameSession s = NewSession();
            Inventory inv = s.Player.Inventory;
            inv.TryAdd("hammer", 1);
            inv.TryAdd("kitchen_knife", 1);
            inv.Wear(SlotOf(inv, "kitchen_knife"), 100);
            Assert.AreEqual("not_edged", s.Sharpen(SlotOf(inv, "hammer")).Code);
            OpResult none = s.Sharpen(SlotOf(inv, "kitchen_knife"));
            Assert.AreEqual("no_sharpener", none.Code);
            StringAssert.Contains("whetstone, a file or a bench grinder", none.Message);
            inv.TryAdd("file", 1);
            Assert.IsTrue(s.Sharpen(SlotOf(inv, "kitchen_knife")).Ok, "a file sharpens too");
        }

        [Test]
        public void AMortarAndPestle_GrindsHerbsIntoAPoultice_AndIsKept()
        {
            GameSession s = NewSession();
            RecipeDefinition r = s.Content.Recipe("grind_comfrey_cataplasm");
            Assert.IsNotNull(r);
            s.Player.Inventory.TryAdd("comfrey", 2);
            Assert.IsFalse(s.CheckRecipe(r.Id).CanCraft);
            s.Player.Inventory.TryAdd("mortar_pestle", 1);
            Assert.IsTrue(s.Craft(r.Id).Ok);
            TestSupport.Run(s, r.Duration + 0.5);
            Assert.AreEqual(1, s.Player.Inventory.Count("comfrey_cataplasm"));
            Assert.AreEqual(1, s.Player.Inventory.Count("mortar_pestle"));
        }
    }
}
