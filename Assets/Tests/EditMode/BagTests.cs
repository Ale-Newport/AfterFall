using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Bags that carry items of their own (docs/items/ITEM_SYSTEM.md, BagRules).</summary>
    public class BagTests
    {
        private static GameSession Session()
        {
            GameSession s = TestSupport.NewSession(41);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++) if (inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        /// <summary>The roomiest bag that lightens its load (a frame or hiking pack), and the smallest bag.</summary>
        private static void PickBags(GameSession s, out ItemDefinition pack, out ItemDefinition small)
        {
            pack = small = null;
            foreach (ItemDefinition d in s.Content.Items.All)
            {
                if (d.Container == null) continue;
                if (d.Container.WeightReduction > 0f && (pack == null || d.Container.Slots > pack.Container.Slots)) pack = d;
                if (small == null || d.Container.Slots < small.Container.Slots) small = d;
            }
            Assert.IsNotNull(pack);
            Assert.IsNotNull(small);
        }

        [Test]
        public void ABag_HoldsItems_ThatWeighLessCarriedInIt_AndGivesThemBack()
        {
            GameSession s = Session();
            PickBags(s, out ItemDefinition pack, out _);
            Inventory inv = s.Player.Inventory;
            inv.TryAdd(pack.Id, 1);
            inv.TryAdd("stone", 5);
            inv.TryAdd("planks", 4);
            int bag = SlotOf(inv, pack.Id);
            float before = inv.TotalWeight;

            Assert.IsTrue(s.PutInBag(bag, SlotOf(inv, "stone")).Ok);
            Assert.IsTrue(s.PutInBag(bag, SlotOf(inv, "planks"), 2).Ok, "part of a stack");
            Assert.AreEqual(0, inv.Count("stone"));
            Assert.AreEqual(2, inv.Count("planks"));
            IReadOnlyList<ItemStack> inside = BagRules.Contents(inv.GetSlot(bag));
            Assert.AreEqual(2, inside.Count);
            Assert.Less(inv.TotalWeight, before, "a pack with a frame carries its contents lighter");

            Assert.IsTrue(s.TakeOutOfBag(bag, 1).Ok);
            Assert.AreEqual(4, inv.Count("planks"));
            Assert.IsTrue(s.EmptyBag(bag).Ok);
            Assert.AreEqual(5, inv.Count("stone"));
            Assert.AreEqual(0, BagRules.Contents(inv.GetSlot(bag)).Count);
            Assert.AreEqual(before, inv.TotalWeight, 1e-3f);
        }

        [Test]
        public void ABag_RefusesWhatIsTooMuch_ItselfAndBagsThatAreNotEmpty()
        {
            GameSession s = Session();
            PickBags(s, out ItemDefinition pack, out ItemDefinition small);
            Inventory inv = s.Player.Inventory;
            inv.TryAdd(small.Id, 1);
            inv.TryAdd(pack.Id, 1);
            int sb = SlotOf(inv, small.Id), pb = SlotOf(inv, pack.Id);

            Assert.IsFalse(s.PutInBag(sb, sb).Ok, "a bag cannot go inside itself");

            // Fill the small bag's slots with single tools until it refuses, saying why.
            OpResult last = OpResult.Success();
            for (int i = 0; i <= small.Container.Slots && last.Ok; i++)
            {
                inv.TryAdd("hammer", 1);
                int h = -1;
                for (int k = 0; k < inv.SlotCount; k++) if (k != sb && k != pb && inv.GetSlot(k).ItemId == "hammer") h = k;
                last = s.PutInBag(sb, h);
            }
            Assert.IsFalse(last.Ok);
            Assert.IsNotEmpty(last.Message);
            Assert.LessOrEqual(BagRules.Contents(inv.GetSlot(sb)).Count, small.Container.Slots);
            Assert.LessOrEqual(BagRules.ContentsWeight(s.Content.Items, inv.GetSlot(sb)), small.Container.MaxWeight + 1e-3f);

            OpResult nested = s.PutInBag(pb, sb);
            if (BagRules.Contents(inv.GetSlot(sb)).Count > 0)
            {
                Assert.IsFalse(nested.Ok, "a bag that is not empty does not go into another");
                StringAssert.Contains("Empty", nested.Message);
            }
            Assert.IsFalse(SalvageRules.BreakDown(inv, sb, s.Content.Items).Ok && BagRules.Contents(inv.GetSlot(sb)).Count > 0);
        }
    }
}
