using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Cameras, an umbrella, an alarm clock, a rake, a propane tank and a pipe: odd things put to their own use.</summary>
    public sealed class UtilityTests
    {
        private static GameSession Quiet(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in new List<EntityId>(s.World.Zombies.Keys)) s.World.Zombies.Remove(id);
            return s;
        }

        private static int Hold(GameSession s, string id)
        {
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAdd(id, 1), id);
            return Slot(s, id);
        }

        private static int Slot(GameSession s, string id)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        [Test]
        public void ACamera_TakesAPhotographAShot_UntilTheRollRunsOut_ThenTakesNewFilm()
        {
            GameSession s = Quiet(6161);
            ItemDefinition def = s.Content.Items.Get("camera");
            Assert.IsNotNull(def.Camera);
            Assert.AreEqual("camera_film", def.Camera.Film);
            int slot = Hold(s, "camera");
            Inventory bag = s.Player.Inventory;
            for (int i = 0; i < def.Camera.Shots; i++)
            {
                s.Player.NextActionTime = 0;
                OpResult r = s.TakePhoto(slot);
                Assert.IsTrue(r.Ok, $"shot {i + 1}: {r.Message}");
            }
            Assert.AreEqual(def.Camera.Shots, bag.Count(CameraRules.Photo), "a photograph for each shot");
            s.Player.NextActionTime = 0;
            OpResult none = s.TakePhoto(slot);
            Assert.IsFalse(none.Ok, "the roll is finished");
            StringAssert.Contains("load", none.Message);
            Assert.IsFalse(s.Refill(slot).Ok, "no film carried");
            Assert.IsTrue(bag.TryAdd("camera_film", 1));
            OpResult load = s.Refill(slot);
            Assert.IsTrue(load.Ok, load.Message);
            StringAssert.Contains("Loaded", load.Message);
            Assert.AreEqual(0, bag.Count("camera_film"), "the roll went in");
            Assert.AreEqual(def.Camera.Shots, CameraRules.ShotsLeft(def, bag.GetSlot(slot)));
        }

        [Test]
        public void ADisposableCamera_IsUsedUp_WithItsRoll()
        {
            GameSession s = Quiet(6162);
            ItemDefinition def = s.Content.Items.Get("camera_disposable");
            Assert.IsNotNull(def.Camera);
            Assert.IsTrue(string.IsNullOrEmpty(def.Camera.Film), "a disposable camera takes no film");
            int slot = Hold(s, "camera_disposable");
            Inventory bag = s.Player.Inventory;
            bag.SetSlotRaw(slot, bag.GetSlot(slot).WithState(ItemState.Default.WithSpent(1f - 1f / def.Camera.Shots)));
            s.Player.NextActionTime = 0;
            Assert.IsTrue(s.TakePhoto(slot).Ok, "the last shot");
            s.Player.NextActionTime = 0;
            OpResult r = s.TakePhoto(slot);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("used up", r.Message);
            Assert.IsFalse(s.Refill(slot).Ok, "it cannot be loaded again");
        }

        [Test]
        public void AnUmbrella_KeepsTheRainsChillOff_ButNotInAStorm()
        {
            GameSession s = Quiet(6163);
            ItemCatalog items = s.Content.Items;
            Inventory worn = s.Player.Worn;
            worn.ClearAll();
            float bare = WearRules.FeltTemperature(5f, worn, items, 0.6f, 0f, false);
            float under = WearRules.FeltTemperature(5f, worn, items, 0.6f, 0f, false, true);
            Assert.AreEqual(2.5f * 0.6f, under - bare, 1e-4, "kept as dry as by a waterproof coat");
            Assert.AreEqual(WearRules.FeltTemperature(5f, worn, items, 1f, 1f, false), WearRules.FeltTemperature(5f, worn, items, 1f, 1f, false, true), 1e-4,
                "a storm's wind tears it");
            // In play: held in the hand, outdoors in the rain.
            s.Weather.ForceFront(WeatherKind.Rain, 30, true);
            int slot = Hold(s, "umbrella");
            s.Player.SelectedHotbar = slot == 0 ? 1 : 0;
            TestSupport.Run(s, 0.5, 0.25);
            Assert.IsFalse(s.Player.Sheltered, "out in the open");
            float without = s.Player.FeltTemperatureC;
            s.Player.SelectedHotbar = slot;
            TestSupport.Run(s, 0.5, 0.25);
            Assert.Greater(s.Player.FeltTemperatureC, without + 1f, "the held umbrella keeps the rain off");
        }

        [Test]
        public void AnAlarmClock_SetDown_RingsAfterItsTime_ThenWaitsToBePickedUp()
        {
            GameSession s = Quiet(6164);
            ItemDefinition def = s.Content.Items.Get("alarm_clock");
            DeviceStats d = def.Device;
            Assert.IsNotNull(d);
            Assert.AreEqual(DeviceRules.Clock, d.Trigger);
            Assert.AreEqual(DeviceRules.Noise, d.Effect);
            int slot = Hold(s, "alarm_clock");
            OpResult set = s.PlaceFromItem(slot, s.Player.Position + new Vec3(0f, 0f, 2f), 0f, new PlacementProbe(), out Structure clock);
            Assert.IsTrue(set.Ok, set.Message);
            Assert.GreaterOrEqual(clock.FuseAt, 0.0, "wound as it is set down");
            TestSupport.Run(s, d.Fuse - 1.0, 0.25);
            Assert.Less(clock.EndsAt, 0.0, "not yet");
            s.Zombies.Noise.Expire(double.MaxValue);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.GreaterOrEqual(clock.EndsAt, 0.0, "ringing");
            bool heard = false;
            foreach (NoiseEvent n in s.Zombies.Noise.Events) heard |= n.Source == "device" && n.Radius >= d.Radius - 0.01f;
            Assert.IsTrue(heard, "the infected hear it");
            TestSupport.Run(s, d.Seconds + 1.0, 0.25);
            Assert.IsTrue(s.World.Structures.ContainsKey(clock.Id), "it is still there");
            Assert.Less(clock.EndsAt, 0.0, "it has stopped ringing");
            Assert.IsTrue(s.Demolish(clock.Id).Ok, "picked up to be set again");
            Assert.AreEqual(1, s.Player.Inventory.Count("alarm_clock"));
            // Set again and picked up before it rings: it stops.
            slot = Slot(s, "alarm_clock");
            Assert.IsTrue(s.PlaceFromItem(slot, s.Player.Position + new Vec3(0f, 0f, 2f), 0f, new PlacementProbe(), out Structure again).Ok);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(s.Demolish(again.Id).Ok, "it can be picked up while it ticks");
        }

        [Test]
        public void ARakeMakesCompost_ThePropaneTankFillsCanisters_AndAPipeIsAComfort()
        {
            GameSession s = Quiet(6165);
            var compost = s.Content.Recipe("rake_compost");
            Assert.IsNotNull(compost, "a rake gathers cut grass into compost");
            CollectionAssert.Contains(compost.Tools, "rake");
            Assert.AreEqual("compost_bag", compost.Outputs[0].ItemId);
            var propane = s.Content.Recipe("decant_propane");
            Assert.IsNotNull(propane, "the tank fills small canisters");
            Assert.AreEqual("propane_refill", propane.Outputs[0].ItemId);
            Assert.AreEqual(4, propane.Outputs[0].Quantity);
            Assert.AreEqual("pipes", s.Content.Items.Get("smoking_pipe").Comfort?.Kind, "a pipe is a comfort with tobacco, like the others");
            CollectionAssert.Contains(s.Content.Items.Get("snow_shovel").Tool.Actions, "dig", "a snow shovel digs loose earth");
        }
    }
}
