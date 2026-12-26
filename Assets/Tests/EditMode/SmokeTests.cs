using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Breathing smoke (<see cref="MaskRules"/>): choking without a mask, a filtered mask, clogged filters and fitting new ones.</summary>
    public class SmokeTests
    {
        private static int SlotOf(Inventory inv, string id) => Enumerable.Range(0, inv.SlotCount).First(i => inv.GetSlot(i).ItemId == id);

        /// <summary>A smoke bomb thrown a step from the survivor, gone off: they stand in its smoke.</summary>
        private static Structure SmokeAtFeet(GameSession s)
        {
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("smoke_bomb", 1));
            s.Player.NextActionTime = 0;
            Vec3 at = s.Player.Position + new Vec3(1f, 0f, 0f);
            OpResult thrown = s.ThrowItem(SlotOf(bag, "smoke_bomb"), at, EntityId.None);
            Assert.IsTrue(thrown.Ok, thrown.Message);
            Structure smoke = s.World.Structures.Values.Single(st => st.DefId == DeviceRules.PlacedDevice && st.SourceItem == "smoke_bomb");
            for (int i = 0; i < 40 && smoke.EndsAt < 0.0; i++) TestSupport.Run(s, 0.1, 0.1);
            Assert.GreaterOrEqual(smoke.EndsAt, 0.0, "the smoke bomb went off");
            return smoke;
        }

        [Test]
        public void Smoke_Chokes_AFilteredMaskBreathesClean_UntilItsFilterClogs_AndANewFilterIsFitted()
        {
            GameSession s = TestSupport.NewSession(9341);
            s.Threats.SpawningEnabled = false;
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            SurvivalState v = s.Player.Vitals;
            SmokeAtFeet(s);

            // Bare-faced: stamina drains and does not come back, a cough is heard, and after a few seconds it hurts.
            v.Stamina = v.MaxStamina;
            int coughs = 0, heard = 0;
            var noises = new HashSet<double>();
            s.Events.Subscribe<SurvivorCoughs>(_ => heard++);
            for (int i = 0; i < 30; i++)
            {
                TestSupport.Run(s, 0.1, 0.1);
                if (s.Zombies.Noise.Events.Any(n => n.Source == "cough" && n.Radius >= MaskRules.CoughNoise - 0.01f && s.Now - n.Time < 0.11)) coughs++;
                // By the moment of each, for one that is just made is found in two steps.
                foreach (var n in s.Zombies.Noise.Events)
                    if (n.Source == "cough") noises.Add(n.Time);
            }
            Assert.IsTrue(s.InSmoke);
            Assert.IsFalse(s.BreathingFiltered);
            Assert.AreEqual(v.MaxStamina - MaskRules.StaminaPerSecond * 3f, v.Stamina, 1.5f, "the smoke takes stamina, and none comes back");
            Assert.That(coughs, Is.InRange(1, 2), "a cough is heard at once and every few seconds");
            Assert.AreEqual(noises.Count, heard, "the player hears every cough that the infected hear");
            Assert.AreEqual(v.MaxHealth, v.Health, 1e-3f, "not hurt yet");
            TestSupport.Run(s, 3.0, 0.1);
            Assert.Less(v.Health, v.MaxHealth, "a few seconds in, the smoke hurts");

            // A gas mask with its filter: the survivor breathes clean while the filter is used.
            Assert.IsTrue(bag.TryAdd("hat_gas_mask", 1));
            Assert.IsTrue(s.Wear(SlotOf(bag, "hat_gas_mask")).Ok);
            v.Stamina = v.MaxStamina;
            float health = v.Health;
            TestSupport.Run(s, 3.0, 0.1);
            int mask = MaskRules.WornMask(s.Worn, s.Content.Items, out bool working);
            Assert.IsTrue(working && s.BreathingFiltered);
            Assert.AreEqual(v.MaxStamina, v.Stamina, 0.01f, "masked, the smoke takes nothing");
            Assert.GreaterOrEqual(v.Health, health - 1e-3f, "and it hurts no more");
            ItemDefinition gasMask = s.Content.Items.Get("hat_gas_mask");
            Assert.AreEqual(1f - 3f / gasMask.Mask.Seconds, MaskRules.FilterLeft(s.Worn.GetSlot(mask)), 0.01f, "three seconds of the filter used");

            // Its filter clogs, and the smoke comes through it.
            ItemStack on = s.Worn.GetSlot(mask);
            s.Worn.SetSlotRaw(mask, on.WithState(on.State.WithSpent(0.999f)));
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreEqual(0f, MaskRules.FilterLeft(s.Worn.GetSlot(mask)), 1e-4f);
            TestSupport.Run(s, 2.0, 0.1);
            Assert.IsFalse(s.BreathingFiltered);
            Assert.Less(v.Stamina, v.MaxStamina - 5f, "a clogged filter keeps nothing out");

            // Taken off, a new filter is fitted from the backpack (refused with none, or with one that does not fit).
            Assert.IsTrue(s.TakeOff(mask).Ok);
            int slot = SlotOf(bag, "hat_gas_mask");
            OpResult none = s.FitFilter(slot);
            Assert.AreEqual("no_refill", none.Code);
            StringAssert.Contains("Gas Mask Filter", none.Message);
            Assert.IsTrue(bag.TryAdd("respirator_filters", 1));
            Assert.AreEqual("no_refill", s.FitFilter(slot).Code, "a respirator's cartridges do not fit a gas mask");
            Assert.IsTrue(bag.TryAdd("gasmask_filter_crafted", 1));
            OpResult fitted = s.FitFilter(slot);
            Assert.IsTrue(fitted.Ok, fitted.Message);
            Assert.AreEqual(0, bag.Count("gasmask_filter_crafted"));
            Assert.AreEqual(1f, MaskRules.FilterLeft(bag.GetSlot(slot)), 1e-4f);
            Assert.AreEqual("full", s.FitFilter(slot).Code, "a fresh filter is not changed");

            // The filter's wear is saved with the mask.
            bag.SetSlotRaw(slot, bag.GetSlot(slot).WithState((bag.GetSlot(slot).State ?? ItemState.Default).WithSpent(0.4f)));
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "smoke", 0), TestSupport.Content, null);
            Inventory back = loaded.FindInventory(bag.Id);
            Assert.AreEqual(0.6f, MaskRules.FilterLeft(back.GetSlot(slot)), 1e-3f);

            // Out of the smoke, it is over.
            s.Player.Position += new Vec3(12f, 0f, 0f);
            TestSupport.Run(s, 2.0, 0.1);
            Assert.IsFalse(s.InSmoke);
            Assert.Greater(v.Stamina, 0f);
        }

        [Test]
        public void SmokeAndGasTogether_UseTheFilterOnce_AndItSaysSoWhenItClogsInEither()
        {
            GameSession s = TestSupport.NewSession(9342);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            ItemDefinition gasMask = s.Content.Items.Get("hat_gas_mask");
            Assert.IsTrue(s.Player.Inventory.TryAdd(gasMask.Id, 1));
            Assert.IsTrue(s.Wear(SlotOf(s.Player.Inventory, gasMask.Id)).Ok);
            int mask = MaskRules.WornMask(s.Worn, s.Content.Items, out _);
            float Left() => MaskRules.FilterLeft(s.Worn.GetSlot(mask));
            GasCloud Gas()
            {
                var gas = new GasCloud { Position = s.Player.Position, BurstsIn = 0f };
                s.World.GasClouds.Add(gas);
                return gas;
            }

            // The gas of a body in the middle of the smoke: one pair of lungs, one filter.
            SmokeAtFeet(s);
            TestSupport.Run(s, 0.2, 0.1);
            Assert.IsTrue(s.BreathingFiltered);
            GasCloud cloud = Gas();
            float before = Left();
            TestSupport.Run(s, 3.0, 0.1);
            Assert.IsTrue(s.BreathingFiltered && s.GasAt(s.Player.Position));
            Assert.AreEqual(3f / gasMask.Mask.Seconds, before - Left(), 0.15f / gasMask.Mask.Seconds);
            Assert.IsFalse(s.InGas);
            s.World.GasClouds.Remove(cloud);

            // In the gas alone the filter gives out: the survivor is told, once, and the gas gets in.
            s.Player.Position += new Vec3(30f, 0f, 0f);
            TestSupport.Run(s, 0.3, 0.1);
            Assert.IsFalse(s.InSmoke);
            var told = new List<string>();
            s.Events.Subscribe<Notification>(n => told.Add(n.Message));
            ItemStack on = s.Worn.GetSlot(mask);
            s.Worn.SetSlotRaw(mask, on.WithState((on.State ?? ItemState.Default).WithSpent(1f - 0.5f / gasMask.Mask.Seconds)));
            Gas();
            TestSupport.Run(s, 2.0, 0.1);
            Assert.AreEqual(0f, Left(), 1e-4f);
            Assert.AreEqual(1, told.Count(t => t.Contains("filter is clogged")), string.Join(" / ", told));
            Assert.IsTrue(s.InGas);
        }

        [Test]
        public void EachMask_TakesItsOwnFilters_AndEveryFilterFitsAMask()
        {
            ContentDatabase db = TestSupport.Content;
            ItemDefinition gas = db.Items.Get("hat_gas_mask"), improvised = db.Items.Get("hat_gas_mask_improvised"), respirator = db.Items.Get("hat_builders_respirator");
            CollectionAssert.AreEquivalent(new[] { "gasmask_filter", "gasmask_filter_crafted" }, gas.Mask.Filters);
            CollectionAssert.AreEquivalent(new[] { "rag_filter", "gasmask_filter_crafted" }, improvised.Mask.Filters);
            CollectionAssert.AreEquivalent(new[] { "respirator_filters" }, respirator.Mask.Filters);
            Assert.Greater(gas.Mask.Seconds, respirator.Mask.Seconds);
            Assert.Greater(respirator.Mask.Seconds, improvised.Mask.Seconds);
            foreach (string f in new[] { "gasmask_filter", "gasmask_filter_crafted", "rag_filter", "respirator_filters" })
                Assert.IsTrue(db.Items.All.Any(d => MaskRules.IsMask(d) && d.Mask.Filters.Contains(f)), f + " fits a mask");
            Assert.IsTrue(db.Recipes.ContainsKey("craft_rag_filter") && db.Recipes.ContainsKey("craft_gasmask_filter"), "filters are packed by hand with charcoal");
            StringAssert.Contains("a Rag Filter or a Crafted Gas Mask Filter", MaskRules.Takes(improvised, db.Items));
        }
    }
}
