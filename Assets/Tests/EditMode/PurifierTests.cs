using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    public sealed class PurifierTests
    {
        private const string Tablets = "water_purification_tablets";

        /// <summary>A vessel of the catalogue that takes water and holds <paramref name="ml"/> or close to it.</summary>
        private static string Vessel(int minMl, int maxMl)
        {
            string best = null;
            foreach (ItemDefinition d in TestSupport.Content.Items.All)
                if (d.Fluid != null && d.Fluid.AcceptsGroup("water") && d.Fluid.CapacityMl >= minMl && d.Fluid.CapacityMl <= maxMl && d.Tool == null
                    && (best == null || string.CompareOrdinal(d.Id, best) < 0)) best = d.Id;
            Assert.IsNotNull(best, $"a vessel of {minMl}–{maxMl} ml");
            return best;
        }

        private static int Carry(GameSession s, string id, ItemState state = null)
        {
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd(id, 1, -1, state), id);
            for (int i = 0; i < bag.SlotCount; i++)
                if (bag.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static ItemState Untreated(string vessel) =>
            ItemState.Default.WithFluid("water_untreated", TestSupport.Content.Items.Get(vessel).Fluid.CapacityMl);

        [Test]
        public void Tablets_TreatLakeWater_ALitreATablet()
        {
            GameSession s = TestSupport.NewSession(77);
            s.Player.Inventory.ClearAll();
            int tabs = Carry(s, Tablets);
            ItemDefinition def = s.Content.Items.Get(Tablets);
            Assert.AreEqual("Nothing you carry holds untreated water: fill a bottle at the water first.", s.UseItem(tabs).Message);
            string small = Vessel(250, 1000);
            int bottle = Carry(s, small, Untreated(small));
            s.Player.NextActionTime = 0;
            OpResult r = s.UseItem(tabs);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual("water", FluidRules.FluidOf(s.Player.Inventory.GetSlot(bottle)), "the water is safe without a fire");
            Assert.AreEqual(def.Purifier.Uses - 1, PurifyRules.UsesLeft(s.Player.Inventory.GetSlot(tabs), def), "one tablet for up to a litre");
        }

        [Test]
        public void ABigVessel_TakesMoreTablets_AndTheLastOnesAreUsedUp()
        {
            GameSession s = TestSupport.NewSession(78);
            s.Player.Inventory.ClearAll();
            ItemDefinition def = s.Content.Items.Get(Tablets);
            string big = Vessel(def.Purifier.Ml * 2 + 1, def.Purifier.Ml * def.Purifier.Uses);
            int need = (s.Content.Items.Get(big).Fluid.CapacityMl + def.Purifier.Ml - 1) / def.Purifier.Ml;
            float nearlySpent = 1f - (float)(need - 1) / def.Purifier.Uses;
            int tabs = Carry(s, Tablets, ItemState.Default.WithSpent(nearlySpent));
            int pot = Carry(s, big, Untreated(big));
            OpResult r = s.UseItem(tabs);
            Assert.IsFalse(r.Ok, "too few tablets left for that much water");
            StringAssert.Contains($"takes {need} tablets", r.Message);
            Assert.AreEqual("water_untreated", FluidRules.FluidOf(s.Player.Inventory.GetSlot(pot)), "nothing changes when it fails");
            s.Player.Inventory.SetSlotRaw(tabs, new ItemStack(Tablets, 1, -1, null, ItemState.Default.WithSpent(1f - (float)need / def.Purifier.Uses)));
            s.Player.NextActionTime = 0;
            r = s.UseItem(tabs);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual("water", FluidRules.FluidOf(s.Player.Inventory.GetSlot(pot)));
            Assert.AreEqual(0, s.Player.Inventory.Count(Tablets), "the last tablets went in, and the tube is gone");
        }
    }
}
