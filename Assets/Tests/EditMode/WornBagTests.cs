using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Bags worn on the back (docs/items/ITEM_SYSTEM.md, WornBags): what they carry, what they hold, and saves.</summary>
    public class WornBagTests
    {
        private const string School = "bag_schoolbag", Frame = "bag_framepack_large_crafted", Duffel = "bag_duffel_bag";

        private static GameSession Session()
        {
            GameSession s = TestSupport.NewSession(43);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++) if (inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static void PutOn(GameSession s, string bag)
        {
            Assert.IsTrue(s.Player.Inventory.TryAdd(bag, 1));
            OpResult r = s.UseItem(SlotOf(s.Player.Inventory, bag));
            Assert.IsTrue(r.Ok, r.Message);
        }

        private static GameSession Reload(GameSession s)
        {
            var warnings = new List<string>();
            var back = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "t", 0), TestSupport.Content, warnings));
            Assert.IsEmpty(warnings);
            return back;
        }

        private static string Payload(GameSession s) => Newtonsoft.Json.Linq.JObject.Parse(SaveSerializer.Serialize(s.World, "t", 0))["payload"]["World"].ToString();

        [Test]
        public void EveryPackSatchelAndDuffel_CanBeWorn_AndTheBiggerCarryMore()
        {
            ItemCatalog items = TestSupport.Content.Items;
            foreach (ItemDefinition d in items.All.Where(d => d.Container != null && (d.Subcategory == "backpack" || d.Container.Slot == EquipSlot.Back || (d.Id ?? "").StartsWith("bag_satchel"))))
            {
                Assert.IsNotNull(d.Wear, d.Id);
                Assert.AreEqual(EquipSlot.Back, d.Wear.Slot, d.Id);
                Assert.That(d.Wear.Carry, Is.InRange(1f, 8f), d.Id + ": it matters, but strength still does more");
            }
            float Of(string id) => items.Get(id).Wear.Carry;
            Assert.Less(Of("bag_fanny_pack"), Of("bag_satchel"));
            Assert.Less(Of("bag_satchel"), Of(School));
            Assert.Less(Of(School), Of("bag_hiking_bag"));
            Assert.Less(Of("bag_hiking_bag"), Of(Frame));
            Assert.Less(items.Get(Duffel).Wear.Mobility, 1f, "a duffel swings against the legs");
            foreach (string held in new[] { "wallet", "key_ring", "first_aid_kit", "toolbox", "suitcase", "handbag" })
                if (items.TryGet(held, out ItemDefinition d)) Assert.IsNull(d.Wear, held);
        }

        [Test]
        public void AWornBag_LetsYouCarryMore_AndMeetsTheGoal()
        {
            GameSession s = Session();
            ObjectiveDefinition goal = s.Content.Objectives.Values.First(o => o.Trigger == ObjectiveTrigger.Bag);
            Assert.AreEqual(0, ObjectiveRules.Progress(goal, s.World, s.Content));
            PutOn(s, School);
            Assert.AreEqual(1, ObjectiveRules.Progress(goal, s.World, s.Content));
            Assert.AreEqual(PlayerState.CarryComfortKg + 4f, s.CarryComfort, 1e-3);
            Assert.AreEqual(PlayerState.CarryMaxKg + 4f, s.CarryMax, 1e-3);
            Assert.AreEqual(s.CarryMax, s.Player.Inventory.MaxWeight, 1e-3);

            // Another takes its place; off again, everything is as before.
            PutOn(s, Frame);
            Assert.AreEqual(1, s.Player.Inventory.Count(School));
            Assert.AreEqual(PlayerState.CarryMaxKg + 8f, s.Player.Inventory.MaxWeight, 1e-3);
            Assert.IsTrue(s.TakeOff(WornBags.Index(s.Worn, s.Content.Items)).Ok);
            Assert.AreEqual(PlayerState.CarryMaxKg, s.Player.Inventory.MaxWeight, 1e-3);
            Assert.AreEqual(PlayerState.CarryComfortKg, s.CarryComfort, 1e-3);
        }

        [Test]
        public void WhatTheBagHolds_IsFelt_AndTheTwoTogetherNeverPassTheMost()
        {
            GameSession s = Session();
            Inventory pack = s.Player.Inventory;
            PutOn(s, Frame);
            float stone = s.Content.Items.Get("stone").Weight;
            float red = s.Content.Items.Get(Frame).Container.WeightReduction;
            pack.TryAdd("stone", 10);
            Assert.AreEqual(10 * stone, s.CarriedWeight, 1e-3);
            Assert.IsTrue(s.PutInWornBag(SlotOf(pack, "stone"), 6).Ok);
            Assert.AreEqual(4, pack.Count("stone"));
            float felt = 6 * stone * (1f - red);
            Assert.AreEqual(felt, s.WornLoad, 1e-3);
            Assert.AreEqual(4 * stone + felt, s.CarriedWeight, 1e-3);
            Assert.AreEqual(s.CarryMax - felt, pack.MaxWeight, 1e-3);

            while (pack.AddUpTo("stone", 1) > 0) { }
            Assert.LessOrEqual(s.CarriedWeight, s.CarryMax + 1e-3f);
            Assert.Greater(s.CarriedWeight, s.CarryMax - stone);

            // Full to the limit, a stone still comes out of the bag only if the share it took off fits.
            float room = s.CarryMax - s.CarriedWeight;
            Assert.AreEqual(room + 1e-3f >= stone * red, s.TakeOutOfWornBag(0, 1).Ok);
            Assert.LessOrEqual(s.CarriedWeight, s.CarryMax + 1e-3f);
        }

        [Test]
        public void TakingItOff_NeverFailsForItsWeight_AndSaysWhenItIsTooMuch()
        {
            GameSession s = Session();
            PutOn(s, Frame);
            while (s.Player.Inventory.AddUpTo("stone", 1) > 0) { }
            OpResult off = s.TakeOff(WornBags.Index(s.Worn, s.Content.Items));
            Assert.IsTrue(off.Ok, off.Message);
            StringAssert.Contains("more than you can carry", off.Message);
            Assert.Greater(s.CarriedWeight, s.CarryMax);
            Assert.AreEqual(0, s.Player.Inventory.AddUpTo("stone", 1), "nothing more until something is put down");
            Assert.Greater(s.SpeedMultiplier, 0.4f, "slow, never stuck");
        }

        [Test]
        public void EmptyingIt_GivesEverythingBack_AndRefusalsSayWhy()
        {
            GameSession s = Session();
            Assert.AreEqual("no_bag", s.PutInWornBag(0).Code);
            Assert.AreEqual("no_bag", s.TakeOutOfWornBag(0).Code);
            PutOn(s, School);
            s.Player.Inventory.TryAdd("stone", 3);
            s.Player.Inventory.TryAdd("planks", 2);
            Assert.IsTrue(s.PutInWornBag(SlotOf(s.Player.Inventory, "stone")).Ok);
            Assert.IsTrue(s.PutInWornBag(SlotOf(s.Player.Inventory, "planks")).Ok);
            Assert.AreEqual("empty", s.TakeOutOfWornBag(5).Code);
            Assert.IsTrue(s.EmptyWornBag().Ok);
            Assert.AreEqual(3, s.Player.Inventory.Count("stone"));
            Assert.AreEqual(2, s.Player.Inventory.Count("planks"));
            Assert.AreEqual(s.CarryMax, s.Player.Inventory.MaxWeight, 1e-3);
        }

        [Test]
        public void ALoadedGame_KeepsTheBagItsContentsAndItsLimit()
        {
            GameSession s = Session();
            PutOn(s, Duffel);
            s.Player.Inventory.TryAdd("stone", 5);
            Assert.IsTrue(s.PutInWornBag(SlotOf(s.Player.Inventory, "stone")).Ok);
            string text = Payload(s);
            GameSession back = Reload(s);
            Assert.AreEqual(Duffel, back.WornBag.ItemId);
            Assert.AreEqual(5, BagRules.Contents(back.WornBag)[0].Quantity);
            Assert.AreEqual(s.Player.Inventory.MaxWeight, back.Player.Inventory.MaxWeight, 1e-3);
            Assert.AreEqual(s.CarriedWeight, back.CarriedWeight, 1e-3);
            Assert.AreEqual(text, Payload(back));
        }

        [Test]
        public void ASaveWithoutABag_KeepsTheLimitItHas()
        {
            GameSession s = Session();
            s.Player.Inventory.MaxWeight = 48f; // as an older version may have written it
            GameSession back = Reload(s);
            Assert.AreEqual(48f, back.Player.Inventory.MaxWeight);
            Assert.AreEqual(PlayerState.CarryComfortKg, back.CarryComfort);
            Assert.AreEqual(PlayerState.CarryMaxKg, back.CarryMax);
            Assert.AreEqual(0f, back.WornLoad);
        }

        [Test]
        public void StrengthAndABag_AddUp_AndDeathTakesTheBag()
        {
            GameSession s = Session();
            PutOn(s, School);
            s.Practise(SkillIds.Strength, 130f);
            Assert.AreEqual(55f * 1.054f + 4f, s.CarryMax, 1e-3);
            Assert.AreEqual(s.CarryMax, s.Player.Inventory.MaxWeight, 1e-3);
            s.Player.Inventory.TryAdd("stone", 2);
            Assert.IsTrue(s.PutInWornBag(SlotOf(s.Player.Inventory, "stone")).Ok);
            s.DamagePlayer(1000f, "a fall");
            Assert.IsTrue(s.Player.Vitals.IsDead);
            Assert.IsTrue(s.WornBag.IsEmpty);
            Assert.AreEqual(s.CarryMax, s.Player.Inventory.MaxWeight, 1e-3);
        }
    }
}
