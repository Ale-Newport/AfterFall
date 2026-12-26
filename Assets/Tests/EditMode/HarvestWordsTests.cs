using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What the prompt says of a tree or a rock, by what the survivor holds and carries (HarvestRules).</summary>
    public sealed class HarvestWordsTests
    {
        private static ResourceNodeDefinition Def(string id) => TestSupport.Content.Node(id);

        [Test]
        public void ATool_IsAskedFor_OnlyAsLongAsItIsNotInHand()
        {
            ResourceNodeDefinition spruce = Def("tree_spruce"), rock = Def("rock_small"), heap = Def("scrap_pile"), berries = Def("bush_berry");
            Assert.AreEqual("needs an axe", HarvestRules.ToolNote(spruce, ToolType.None, false));
            Assert.AreEqual("take the axe in hand", HarvestRules.ToolNote(spruce, ToolType.Hammer, true), "in the backpack it does nothing");
            Assert.AreEqual("", HarvestRules.ToolNote(spruce, ToolType.Axe, true));
            Assert.AreEqual("faster with a pickaxe", HarvestRules.ToolNote(rock, ToolType.Axe, false));
            Assert.AreEqual("", HarvestRules.ToolNote(rock, ToolType.Pickaxe, true));
            Assert.AreEqual("faster with the hammer in hand", HarvestRules.ToolNote(heap, ToolType.None, true));
            Assert.AreEqual("", HarvestRules.ToolNote(berries, ToolType.None, false));
        }

        [Test]
        public void WhatIsUsedUp_IsAStump_OrHasNothingLeft()
        {
            Assert.AreEqual("Stump", HarvestRules.UsedUp(Def("tree_oak")));
            Assert.AreEqual("Berry Bush — nothing left for now", HarvestRules.UsedUp(Def("bush_berry")));
            Assert.AreEqual("Iron Ore Seam — nothing left", HarvestRules.UsedUp(Def("ore_iron")));
        }

        [Test]
        public void FellingATree_SaysThatItIsDown_AndTheStumpGivesNothingMore()
        {
            GameSession s = TestSupport.NewSession();
            ResourceNodeState tree = null;
            foreach (ResourceNodeState n in s.World.ResourceNodes.Values)
                if (!n.Depleted && HarvestRules.IsTree(s.Content.Node(n.DefId))) tree = n;
            Assert.IsNotNull(tree);
            s.Player.Position = tree.Position + new Vec3(1f, 0f, 0f);
            Assert.AreEqual("Chop " + s.Content.Node(tree.DefId).Name + " requires an axe in hand.", s.Harvest(tree.Id).Message);
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAdd("stone_axe", 1));
            s.Player.SelectedHotbar = 0;
            OpResult last = default;
            for (int i = 0; i < 60 && !tree.Depleted; i++)
            {
                s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
                last = s.Harvest(tree.Id);
                TestSupport.Run(s, 3.0, 0.5);
            }
            Assert.IsTrue(tree.Depleted);
            StringAssert.EndsWith("(the tree is down)", last.Message);
            StringAssert.StartsWith("Only the stump is left", s.Harvest(tree.Id).Message);
        }
    }
}
