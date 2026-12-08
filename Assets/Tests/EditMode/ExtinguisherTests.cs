using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    public sealed class ExtinguisherTests
    {
        private static GameSession Quiet()
        {
            GameSession s = TestSupport.NewSession(5151);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in new List<EntityId>(s.World.Zombies.Keys)) s.World.Zombies.Remove(id);
            return s;
        }

        private static int Hold(GameSession s, string id)
        {
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAdd(id, 1), id);
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        /// <summary>A lit campfire <paramref name="ahead"/> metres along +X from the survivor, who faces it.</summary>
        private static Structure LitFire(GameSession s, float ahead)
        {
            Structure fire = TestSupport.Build(s.World, "campfire", s.Player.Position + new Vec3(ahead, 0f, 0f));
            Assert.IsTrue(fire.Heater.Fuel.TryAdd("wood", 2));
            fire.Enabled = true;
            s.Player.Yaw = 90f;
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(fire.Heater.Lit, "the campfire burns");
            return fire;
        }

        private static int Durability(GameSession s, int slot) => s.Player.Inventory.GetSlot(slot).Durability;

        [Test]
        public void ABurst_PutsOutTheCampfireInFront_AndSpendsAShare()
        {
            GameSession s = Quiet();
            ItemDefinition def = s.Content.Items.Get("extinguisher");
            Assert.IsNotNull(def.Extinguisher, "the extinguisher has its bursts and range");
            int slot = Hold(s, "extinguisher");
            Structure fire = LitFire(s, 2.5f);
            int full = Durability(s, slot);
            OpResult r = s.Extinguish(slot);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsFalse(fire.Enabled, "put out");
            Assert.IsFalse(fire.Heater.Lit);
            StringAssert.Contains("light it again", fire.Heater.Status);
            Assert.GreaterOrEqual(fire.Heater.Fuel.Count("wood"), 1, "its fuel is still there to light again");
            Assert.AreEqual(full - ExtinguisherRules.WearPerBurst(def), Durability(s, slot), "a burst is spent");
            Assert.AreEqual(def.Extinguisher.Bursts - 1, ExtinguisherRules.BurstsLeft(s.Player.Inventory.GetSlot(slot), def));
            TestSupport.Run(s, 3.0, 0.25);
            Assert.IsFalse(fire.Heater.Lit, "it stays out until it is lit again");
        }

        [Test]
        public void NothingBurningInFront_SpendsNothing()
        {
            GameSession s = Quiet();
            ItemDefinition def = s.Content.Items.Get("extinguisher");
            int slot = Hold(s, "extinguisher");
            Structure fire = LitFire(s, 2.5f);
            int full = Durability(s, slot);
            s.Player.Yaw = 270f;
            OpResult r = s.Extinguish(slot);
            Assert.IsFalse(r.Ok, "the fire is behind the survivor");
            StringAssert.Contains("Nothing is burning", r.Message);
            s.Player.Yaw = 90f;
            s.Player.Position = fire.Position - new Vec3(def.Extinguisher.Range + 3f, 0f, 0f);
            Assert.IsFalse(s.Extinguish(slot).Ok, "the fire is out of reach");
            Assert.IsTrue(fire.Enabled, "still burning");
            Assert.AreEqual(full, Durability(s, slot), "no burst was spent");
        }

        [Test]
        public void ABurst_PutsOutTheBurningFuel_OfAFireDevice()
        {
            GameSession s = Quiet();
            int bottle = Hold(s, "molotov");
            s.Player.Yaw = 90f;
            Assert.IsTrue(s.ThrowItem(bottle, s.Player.Position + new Vec3(3.5f, 0f, 0f), EntityId.None).Ok);
            TestSupport.Run(s, 1.0, 0.1);
            Structure flames = null;
            foreach (Structure st in s.World.Structures.Values)
                if (st.DefId == DeviceRules.PlacedDevice) flames = st;
            Assert.IsNotNull(flames);
            Assert.Greater(flames.EndsAt, s.Now, "the spilt fuel burns");
            int slot = Hold(s, "extinguisher");
            s.Player.Yaw = 90f;
            s.Player.NextActionTime = 0;
            OpResult r = s.Extinguish(slot);
            Assert.IsTrue(r.Ok, r.Message);
            StringAssert.Contains("burning fuel", r.Message);
            TestSupport.Run(s, 0.5, 0.1);
            Assert.IsFalse(s.World.Structures.ContainsKey(flames.Id), "the flames are out and gone");
        }

        [Test]
        public void TheLastBurst_EmptiesIt()
        {
            GameSession s = Quiet();
            ItemDefinition def = s.Content.Items.Get("extinguisher");
            int slot = Hold(s, "extinguisher");
            Structure fire = LitFire(s, 2f);
            OpResult r = default;
            for (int i = 0; i < def.Extinguisher.Bursts; i++)
            {
                fire.Enabled = true;
                s.Player.NextActionTime = 0;
                r = s.Extinguish(slot);
                Assert.IsTrue(r.Ok, $"burst {i + 1}: {r.Message}");
            }
            StringAssert.Contains("last of the", r.Message);
            Assert.AreEqual(0, s.Player.Inventory.Count("extinguisher"), "empty, it is gone");
        }
    }
}
