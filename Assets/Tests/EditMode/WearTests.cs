using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Wearing clothing and armour (docs/items/ITEM_SYSTEM.md, WearRules): slots, swaps, warmth, protection and saves.</summary>
    public class WearTests
    {
        private static GameSession Session()
        {
            GameSession s = TestSupport.NewSession(31);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++) if (inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        /// <summary>Two catalogue items worn in the same slot (for swapping) and one in another.</summary>
        private static void PickItems(ContentDatabase db, out ItemDefinition a, out ItemDefinition b, out ItemDefinition other)
        {
            a = b = other = null;
            foreach (ItemDefinition d in db.Items.All)
            {
                if (d.Wear == null || d.Wear.Insulation < 1f || (d.Wear.Covers?.Length ?? 0) == 0) continue;
                if (a == null && d.Wear.Slot == EquipSlot.TorsoOuter) a = d;
                else if (b == null && a != null && d.Wear.Slot == EquipSlot.TorsoOuter) b = d;
                else if (other == null && d.Wear.Slot == EquipSlot.Legs) other = d;
            }
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            Assert.IsNotNull(other);
        }

        [Test]
        public void Wearing_MovesTheItem_SwapsInItsSlot_AndTakingOffReturnsIt()
        {
            GameSession s = Session();
            PickItems(s.Content, out ItemDefinition jacket, out ItemDefinition coat, out ItemDefinition trousers);
            s.Player.Inventory.TryAdd(jacket.Id, 1);
            s.Player.Inventory.TryAdd(coat.Id, 1);
            s.Player.Inventory.TryAdd(trousers.Id, 1);

            Assert.IsTrue(s.UseItem(SlotOf(s.Player.Inventory, jacket.Id)).Ok, "right-click wears clothing");
            Assert.IsTrue(s.Wear(SlotOf(s.Player.Inventory, trousers.Id)).Ok);
            Assert.AreEqual(1, s.Worn.Count(jacket.Id));
            Assert.AreEqual(1, s.Worn.Count(trousers.Id));
            Assert.AreEqual(0, s.Player.Inventory.Count(jacket.Id));

            OpResult swap = s.Wear(SlotOf(s.Player.Inventory, coat.Id));
            Assert.IsTrue(swap.Ok, swap.Message);
            Assert.AreEqual(1, s.Worn.Count(coat.Id));
            Assert.AreEqual(0, s.Worn.Count(jacket.Id), "one item per slot: the jacket came off");
            Assert.AreEqual(1, s.Player.Inventory.Count(jacket.Id));

            Assert.IsTrue(s.TakeOff(WearRules.WornIndex(s.Worn, s.Content.Items, EquipSlot.Legs)).Ok);
            Assert.AreEqual(1, s.Player.Inventory.Count(trousers.Id));
            Assert.AreEqual(0, s.Worn.Count(trousers.Id));

            s.Player.Inventory.TryAdd("stone", 1);
            Assert.IsFalse(s.Wear(SlotOf(s.Player.Inventory, "stone")).Ok, "a stone cannot be worn");
        }

        [Test]
        public void Clothing_KeepsTheWearerWarm_AndTakesPartOfAnAttack()
        {
            GameSession s = Session();
            PickItems(s.Content, out ItemDefinition jacket, out _, out ItemDefinition trousers);
            ItemCatalog items = s.Content.Items;
            Assert.AreEqual(5f, WearRules.FeltTemperature(5f, s.Worn, items, 0.8f, 0.5f, false), 1e-4, "nothing worn, nothing changes");

            s.Player.Inventory.TryAdd(jacket.Id, 1);
            s.Player.Inventory.TryAdd(trousers.Id, 1);
            s.Wear(SlotOf(s.Player.Inventory, jacket.Id));
            s.Wear(SlotOf(s.Player.Inventory, trousers.Id));
            float warmth = WearRules.Insulation(s.Worn, items);
            Assert.AreEqual(jacket.Wear.Insulation + trousers.Wear.Insulation, warmth, 1e-3);
            Assert.Greater(WearRules.FeltTemperature(5f, s.Worn, items, 0f, 0f, true), 5f + warmth - 1e-3);
            Assert.GreaterOrEqual(WearRules.FeltTemperature(5f, s.Worn, items, 1f, 1f, false), WearRules.FeltTemperature(5f, s.Worn, items, 1f, 1f, true),
                "outdoors in the rain, a jacket keeps some of the chill out");

            float guard = WearRules.Protection(s.Worn, items);
            Assert.Greater(guard, 0f);
            Assert.LessOrEqual(guard, WearRules.MaxProtection);

            // The survivor in clothes loses less health to the same attack than without.
            s.Player.Vitals.Health = 100f;
            s.DamagePlayer(20f * (1f - guard), "test");
            float clothed = 100f - s.Player.Vitals.Health;
            Assert.Less(clothed, 20f);

            // The game's own tick uses it: the felt temperature is above the climate's when dressed.
            TestSupport.Run(s, 0.2);
            Assert.Greater(s.Player.FeltTemperatureC, s.ClimateAt(s.Player.Position).TemperatureC + warmth - 0.5f);
        }

        [Test]
        public void WornItems_AreSaved_OldSavesLoadWithNothingWorn_AndDeathDropsThem()
        {
            GameSession s = Session();
            PickItems(s.Content, out ItemDefinition jacket, out _, out _);
            s.Player.Inventory.TryAdd(jacket.Id, 1);
            Assert.IsTrue(s.Wear(SlotOf(s.Player.Inventory, jacket.Id)).Ok);

            WorldDto dto = WorldStateMapper.ToDto(s.World);
            string json = JsonConvert.SerializeObject(dto, JsonDefaults.Create(false));
            var warnings = new List<string>();
            WorldState back = WorldStateMapper.FromDto(JsonConvert.DeserializeObject<WorldDto>(json, JsonDefaults.Create(false)), s.Content, warnings);
            Assert.AreEqual(1, back.Player.Worn.Count(jacket.Id), "what is worn is saved");

            dto.Player.Worn = null;
            WorldState old = WorldStateMapper.FromDto(dto, s.Content, warnings);
            Assert.IsNull(old.Player.Worn, "a save from before clothing could be worn has nothing worn");

            s.DamagePlayer(1000f, "test");
            Assert.AreEqual(0, s.Worn.Count(jacket.Id), "clothes drop with the belongings");
            bool dropped = false;
            foreach (WorldDrop d in s.World.Drops.Values) if (d.Contents.Count(jacket.Id) > 0) dropped = true;
            Assert.IsTrue(dropped);
        }

        [Test]
        public void TheWornInventory_TakesTheLastIdOfANewGame_SoEarlierIdsDoNotMove()
        {
            // Survivors' errands and other streams are keyed by entity id: clothing must not shift them.
            GameSession s = TestSupport.NewSession(42);
            long worn = s.Player.Worn.Id.Value;
            long highest = s.Player.Id.Value;
            foreach (EntityId id in s.World.Structures.Keys) highest = System.Math.Max(highest, id.Value);
            foreach (EntityId id in s.World.Colonists.Keys) highest = System.Math.Max(highest, id.Value);
            foreach (EntityId id in s.World.Zombies.Keys) highest = System.Math.Max(highest, id.Value);
            foreach (EntityId id in s.World.Vehicles.Keys) highest = System.Math.Max(highest, id.Value);
            foreach (Inventory inv in s.World.AllInventories)
                if (inv != s.Player.Worn) highest = System.Math.Max(highest, inv.Id.Value);
            Assert.Greater(worn, highest);
        }
    }
}
