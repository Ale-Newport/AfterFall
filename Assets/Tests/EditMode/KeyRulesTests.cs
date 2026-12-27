using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What R, X and F are for when several things answer to them, and that the prompt says the same (docs/CONTROLS.md).</summary>
    public class KeyRulesTests
    {
        private const string Window = "[Hold E] Open the window · [Hold X] Break the glass · [R] Draw the curtains · [Hold F] Nail up a plank";
        private const string Door = "[E] Unlock and open (you have the key to 12 Elm Avenue) · [R] Unlock only  · [Hold F] Board up";

        private static IEnumerable<KeyTarget> Targets => (KeyTarget[])Enum.GetValues(typeof(KeyTarget));

        // ------------------------------------------------------------------ R

        [Test]
        public void AJob_TakesItsToolFromTheBackpack_WhateverIsInTheHand()
        {
            GameSession s = TestSupport.NewSession(9390);
            Inventory bag = s.Player.Inventory;
            for (int i = 0; i < bag.SlotCount; i++) bag.TakeFromSlot(i, int.MaxValue);
            Assert.AreEqual("", s.InHandFor(HeldJob.Board), "bare hands without a hammer");
            Assert.AreEqual("", s.InHandFor(HeldJob.Burn), "firewood is laid with bare hands");
            foreach (string id in new[] { "canned_potato", "crowbar", "hammer_stone", "shovel", "bolt_cutters" }) Assert.IsTrue(bag.TryAdd(id, 1), id);
            Assert.AreEqual("hammer_stone", s.InHandFor(HeldJob.Board));
            Assert.AreEqual("hammer_stone", s.InHandFor(HeldJob.BoardWindow));
            Assert.AreEqual("crowbar", s.InHandFor(HeldJob.Pry));
            Assert.AreEqual("shovel", s.InHandFor(HeldJob.Bury));
            CollectionAssert.Contains(new[] { "crowbar", "bolt_cutters" }, s.InHandFor(HeldJob.Padlock));
            CollectionAssert.Contains(new[] { "crowbar", "hammer_stone" }, s.InHandFor(HeldJob.Fitting));
            Assert.AreEqual("", s.InHandFor(HeldJob.ShutWindow));
            Assert.IsNull(s.InHandFor(HeldJob.SmashWindow), "a window is struck in with what is in the hand");
            Assert.IsNull(s.InHandFor(HeldJob.Shoulder));
        }

        [Test]
        public void WhatIsMendedBuiltSownOrFitted_IsSeenDoneWithItsOwnTool()
        {
            GameSession s = TestSupport.NewSession(9391);
            Inventory bag = s.Player.Inventory;
            for (int i = 0; i < bag.SlotCount; i++) bag.TakeFromSlot(i, int.MaxValue);
            void Take(params string[] ids)
            {
                foreach (string id in ids) Assert.IsTrue(bag.TryAdd(id, 1), id);
            }
            Structure plot = TestSupport.Build(s.World, "tilled_plot", s.Player.Position);
            BuildingDefinition ground = s.Content.Building("tilled_plot"), crate = s.Content.Building("storage_crate");
            ItemDefinition tyre = s.Content.Items.Get("normal_tire"), ornament = s.Content.Items.Get("hood_ornament");

            Take("canned_potato");
            s.Player.SelectedHotbar = 0;
            Assert.AreEqual("canned_potato", s.EquippedItem?.Id);
            foreach (string bare in new[] { s.InHandToHammer(), s.InHandToBuild(crate), s.InHandToBuild(ground), s.InHandAtPlot(plot), s.InHandAtAlarm(), s.InHandToTow(), s.InHandToPumpTyres() })
                Assert.AreEqual("", bare, "never the potato");
            Assert.AreEqual("", s.InHandToMend(VehicleComponent.Battery));
            Assert.AreEqual("hood_ornament", s.InHandToFit(ornament), "it needs no tool");

            Take("hammer_stone", "garden_hoe", "cabbage_seed", "wheat_seed", "scythe", "jack", "wrench", "heavy_chain", "tire_pump");
            Assert.AreEqual("hammer_stone", s.InHandToHammer());
            Assert.AreEqual("hammer_stone", s.InHandToBuild(crate));
            Assert.AreEqual("hammer_stone", s.InHandToMend(VehicleComponent.Body));
            Assert.AreEqual("garden_hoe", s.InHandToBuild(ground));
            Assert.AreEqual("wrench", s.InHandToFit(tyre), "the jack is under the car");
            Assert.AreEqual("heavy_chain", s.InHandToTow());
            Assert.AreEqual("tire_pump", s.InHandToPumpTyres());
            Assert.AreEqual("hammer_stone", s.InHandAtAlarm(), "beaten off the wall");
            Take("screwdriver");
            Assert.AreEqual("screwdriver", s.InHandAtAlarm());

            string seed = s.InHandAtPlot(plot);
            Assert.IsTrue(s.PlantCrop(plot.Id).Ok);
            Assert.AreEqual(plot.Crop.SeedId, seed, "the seed that is sown");
            Assert.AreEqual("water_bottle", s.InHandAtPlot(plot));
            plot.Crop.Growth = 1f;
            plot.Crop.SeedId = "wheat_seed";
            Assert.AreEqual("scythe", s.InHandAtPlot(plot));
            plot.Crop.SeedId = "cabbage_seed";
            Assert.AreEqual("", s.InHandAtPlot(plot), "cabbages are pulled up");
        }

        [Test]
        public void AFirearmThatTakesRounds_IsReloaded_WhateverStandsNear()
        {
            foreach (KeyTarget at in Targets)
            {
                Assert.AreEqual(RotateUse.Reload, KeyRules.Rotate(at, true, true, false), at.ToString());
                Assert.AreEqual(RotateUse.Reload, KeyRules.Rotate(at, true, true, true), at + ", with a body in tow");
            }
        }

        [Test]
        public void WithNothingToLoad_EachThingHasItsOwnUse_AndWindowsAndBodiesOnlyForEmptyHands()
        {
            foreach (bool armed in new[] { false, true })
            {
                Assert.AreEqual(RotateUse.Lock, KeyRules.Rotate(KeyTarget.Door, armed, false, false));
                Assert.AreEqual(RotateUse.Tap, KeyRules.Rotate(KeyTarget.Sink, armed, false, false));
                Assert.AreEqual(RotateUse.Inspect, KeyRules.Rotate(KeyTarget.Vehicle, armed, false, false));
                Assert.AreEqual(RotateUse.Shear, KeyRules.Rotate(KeyTarget.Animal, armed, false, false));
                foreach (KeyTarget at in Targets) Assert.AreEqual(RotateUse.LetGo, KeyRules.Rotate(at, armed, false, true), at + ", with a body in tow");
            }
            Assert.AreEqual(RotateUse.Curtain, KeyRules.Rotate(KeyTarget.Window, false, false, false));
            Assert.AreEqual(RotateUse.Drag, KeyRules.Rotate(KeyTarget.Body, false, false, false));
            Assert.AreEqual(RotateUse.Nothing, KeyRules.Rotate(KeyTarget.Nothing, false, false, false));
            Assert.AreEqual(RotateUse.Nothing, KeyRules.Rotate(KeyTarget.Other, false, false, false));
            // A firearm that takes nothing says why instead of pulling at a curtain or a pair of ankles.
            foreach (KeyTarget at in new[] { KeyTarget.Window, KeyTarget.Body, KeyTarget.Nothing, KeyTarget.Other })
                Assert.AreEqual(RotateUse.Reload, KeyRules.Rotate(at, true, false, false), at.ToString());
        }

        [Test]
        public void APistolInHand_TakesTheKey_UntilItIsFull_AndWheneverItJams()
        {
            GameSession s = TestSupport.NewSession(4243);
            s.Threats.SpawningEnabled = false;
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Assert.AreEqual(RotateUse.Curtain, s.RotateAt(KeyTarget.Window), "empty hands");
            Assert.IsTrue(bag.TryAdd("pistol", 1, -1, NewItems.StateOf(s.Content.Items.Get("pistol"))));
            s.Player.SelectedHotbar = 0;
            Assert.IsNotNull(s.HeldFirearm);
            bag.SetSlotRaw(0, bag.GetSlot(0).WithState(ItemState.Default.WithMagazine("pistol_magazine", 3)));
            Assert.IsFalse(s.HeldFirearmLoads, "room in it, and nothing to put there");
            Assert.AreEqual(RotateUse.Lock, s.RotateAt(KeyTarget.Door));
            Assert.AreEqual(RotateUse.Reload, s.RotateAt(KeyTarget.Window), "no curtain with a firearm in hand");

            bag.TryAdd("9mm_rounds", 40);
            Assert.IsTrue(s.HeldFirearmLoads);
            foreach (KeyTarget at in Targets) Assert.AreEqual(RotateUse.Reload, s.RotateAt(at), at.ToString());
            Assert.IsTrue(s.Reload().Ok);
            Assert.IsFalse(s.HeldFirearmLoads, "full now");
            Assert.AreEqual(RotateUse.Lock, s.RotateAt(KeyTarget.Door), "the next press is the door's again");

            ItemStack full = bag.GetSlot(0);
            bag.SetSlotRaw(0, full.WithState(full.State.WithJammed(true)));
            Assert.IsTrue(s.HeldFirearmLoads && s.HeldFirearmJammed);
            Assert.AreEqual(RotateUse.Reload, s.RotateAt(KeyTarget.Vehicle));

            s.Player.SelectedHotbar = 1;
            Assert.AreEqual(RotateUse.Inspect, s.RotateAt(KeyTarget.Vehicle), "put away");
            s.Player.SelectedHotbar = 0;
            CorpseState body = CorpseTests.Body(s, 1f);
            Assert.IsTrue(s.TakeHold(body.Id).Ok);
            Assert.AreEqual(RotateUse.Reload, s.RotateAt(KeyTarget.Door), "with a body in tow");
            bag.SetSlotRaw(0, full);
            Assert.AreEqual(RotateUse.LetGo, s.RotateAt(KeyTarget.Door));
        }

        // ------------------------------------------------------------------ the prompt says what the key does

        [Test]
        public void ThePrompt_SaysOfR_WhatItDoesNow()
        {
            Assert.AreEqual(Window, KeyRules.Told(Window, RotateUse.Curtain, false, false));
            Assert.AreEqual(Window.Replace("Draw the curtains", "Reload"), KeyRules.Told(Window, RotateUse.Reload, true, false));
            Assert.AreEqual(Window.Replace("Draw the curtains", "Clear the jam"), KeyRules.Told(Window, RotateUse.Reload, true, true));
            Assert.AreEqual(Window.Replace(" · [R] Draw the curtains", ""), KeyRules.Told(Window, RotateUse.Reload, false, false), "a full firearm takes nothing");
            Assert.AreEqual(Door, KeyRules.Told(Door, RotateUse.Lock, false, false));
            Assert.AreEqual(Door.Replace("Unlock only", "Reload"), KeyRules.Told(Door, RotateUse.Reload, true, false));
            const string plain = "[E] Search Cupboard";
            Assert.AreEqual(plain, KeyRules.Told(plain, RotateUse.Reload, true, false), "R is not named where the thing itself has no use for it");
            Assert.IsNull(KeyRules.Told(null, RotateUse.Reload, true, false));
        }

        [Test]
        public void WithABodyInTow_TheDoorOpens_AndNothingElseIsOffered()
        {
            Assert.AreEqual("[R] Let go of the body", KeyRules.InTow(null, false, false));
            Assert.AreEqual("[E] Unlock and open (you have the key to 12 Elm Avenue) · [R] Let go of the body", KeyRules.InTow(Door, false, false));
            Assert.AreEqual("Locked — needs the key to Elm Wharf Store · [R] Let go and reload",
                KeyRules.InTow("Locked — needs the key to Elm Wharf Store  · [Hold X] Force it with your crowbar  · [Hold F] Board up", true, false));
            Assert.AreEqual("[E] Close door · [R] Let go and clear the jam", KeyRules.InTow("[E] Close door", true, true));
        }

        // ------------------------------------------------------------------ the attack button

        [Test]
        public void OneOnTheGround_IsFinishedWithTheAttackButton_OnlyWhenItStrikes()
        {
            string With(string item, bool loaded = false, bool aiming = false) =>
                KeyRules.AtFoe(false, true, item == null ? null : TestSupport.Content.Items.Get(item), loaded, aiming);
            foreach (string item in new[] { null, "hammer", "wood", "pipe_bomb_remote" }) Assert.AreEqual("[LMB] Finish", With(item), item ?? "bare hands");
            foreach (string item in new[] { "stone", "molotov", "pipe_bomb", "extinguisher", "camera" }) Assert.AreEqual("[V] Stomp on it", With(item), item + " is thrown, sprays or takes a picture");
            Assert.AreEqual("[V] Stomp on it", With("pistol", true), "it would be shot");
            Assert.AreEqual("[LMB] Finish", With("pistol"), "an empty one is a club");
            Assert.AreEqual("[V] Stomp on it", With("pistol", false, true), "held up, it only clicks");
        }

        [Test]
        public void NobodyIsOfferedATakedown_WhileTheyAim()
        {
            foreach (string item in new[] { null, "hammer", "pistol", "molotov" })
            {
                ItemDefinition held = item == null ? null : TestSupport.Content.Items.Get(item);
                Assert.AreEqual("[LMB] Take down", KeyRules.AtFoe(true, false, held, true, false), item ?? "bare hands");
                Assert.IsNull(KeyRules.AtFoe(true, false, held, true, true), item ?? "bare hands");
            }
            Assert.IsNull(KeyRules.AtFoe(false, false, null, false, false), "one that stands and has seen the survivor");
        }

        // ------------------------------------------------------------------ X and F

        [Test]
        public void AtADoor_XForcesOnlyWhatTheSurvivorCannotUnlock()
        {
            BuildingDefinition def = TestSupport.Content.Building("door_interior");
            var s = new Structure { DefId = def.Id, Health = def.MaxHealth, PlayerBuilt = false, DoorLocked = true, LockId = "flat 9" };
            Assert.AreEqual(HeldJob.Shoulder, KeyRules.AtDoor(s, def, false, false, false));
            Assert.AreEqual(HeldJob.Pry, KeyRules.AtDoor(s, def, false, false, true));
            Assert.AreEqual(HeldJob.None, KeyRules.AtDoor(s, def, false, true, true), "the key is in the backpack");
            Assert.AreEqual(HeldJob.Board, KeyRules.AtDoor(s, def, true, true, true));
            s.DoorLocked = false;
            Assert.AreEqual(HeldJob.None, KeyRules.AtDoor(s, def, false, false, true));
            s.DoorLocked = s.PlayerBuilt = true;
            Assert.AreEqual(HeldJob.None, KeyRules.AtDoor(s, def, false, false, true), "one's own is taken down instead");
            s.PlankHealth = PlankRules.PlankHealth;
            Assert.AreEqual(HeldJob.Unboard, KeyRules.AtDoor(s, def, false, true, false));
            s.PlankHealth = 0f;
            s.DoorOpen = true;
            Assert.AreEqual(HeldJob.None, KeyRules.AtDoor(s, def, true, false, true), "nobody boards up an open door");
        }

        [Test]
        public void AtAWindow_XAndFDoWhatItsStateAsksFor()
        {
            Assert.AreEqual(HeldJob.SmashWindow, KeyRules.AtWindow(null, false));
            Assert.AreEqual(HeldJob.BoardWindow, KeyRules.AtWindow(null, true));
            var s = new WindowState { Open = true };
            Assert.AreEqual(HeldJob.ShutWindow, KeyRules.AtWindow(s, false));
            Assert.AreEqual(HeldJob.None, KeyRules.AtWindow(s, true));
            s = new WindowState { Broken = true };
            Assert.AreEqual(HeldJob.ClearWindow, KeyRules.AtWindow(s, false));
            Assert.AreEqual(HeldJob.BoardWindow, KeyRules.AtWindow(s, true));
            s.Cleared = true;
            Assert.AreEqual(HeldJob.None, KeyRules.AtWindow(s, false));
            s.PlankHealth = PlankRules.PlankHealth;
            Assert.AreEqual(HeldJob.UnboardWindow, KeyRules.AtWindow(s, false));
        }
    }
}
