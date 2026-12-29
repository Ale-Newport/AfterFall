using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Locks and keys: padlocks on a crate and a door (a keyed one with its key, a combination with its code), colonists kept
    /// out of a keyed store, bolt cutters and a crowbar taking a padlock off, a credit card slipping a door's latch, a key
    /// copied from a blank with a file, car keys, and padlocks kept in the save.
    /// </summary>
    public sealed class LockTests
    {
        private static GameSession Locksmith()
        {
            GameSession s = TestSupport.NewSession();
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static int Give(GameSession s, string id, int n = 1)
        {
            Assert.IsTrue(s.Player.Inventory.TryAdd(id, n, -1, NewItems.StateOf(s.Content.Items.Get(id))), "could not hold " + id);
            return Slot(s, id);
        }

        private static int Slot(GameSession s, string id)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static Structure Crate(GameSession s)
        {
            Structure c = TestSupport.Build(s.World, "storage_crate", s.Player.Position + new Vec3(1.5f, 0f, 0f));
            c.Storage.TryAdd("wood", 5);
            return c;
        }

        private static Structure Door(GameSession s, string lockId = "", bool locked = false, float x = 0f)
        {
            Structure d = TestSupport.Build(s.World, "door_interior", s.Player.Position + new Vec3(x, 0f, 1.2f));
            d.PlayerBuilt = false;
            d.LockId = lockId;
            d.DoorLocked = locked;
            return d;
        }

        private static void Rest(GameSession s) => TestSupport.Run(s, 8.0, 0.25);

        [Test]
        public void AKeyedPadlock_LocksACrate_AndItsKeyOpensIt()
        {
            GameSession s = Locksmith();
            Structure crate = Crate(s);
            OpResult r = s.FitPadlock(crate.Id, Give(s, "padlock"));
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual("padlock", crate.Padlock);
            Assert.IsTrue(crate.StorageLocked);
            Assert.AreEqual(0, s.Player.Inventory.Count("padlock"), "the padlock went on the crate");
            Assert.IsTrue(s.Player.Inventory.HasTagged(DoorRules.KeyItem, crate.LockId), "its key came with it");
            StringAssert.Contains(crate.LockId, r.Message);

            // With the key in the backpack the crate opens; without it, it says what it needs.
            Assert.IsTrue(s.CanAccess(crate.Storage.Id, out string why), why);
            Assert.IsTrue(s.Player.Inventory.TryRemove(DoorRules.KeyItem, 1));
            Assert.IsFalse(s.CanAccess(crate.Storage.Id, out why));
            StringAssert.Contains("key", why);
            Assert.IsFalse(s.Transfer(crate.Storage.Id, 0, s.Player.Inventory.Id, 1).Ok, "nothing comes out of a locked crate");
            Assert.IsFalse(s.TakeOffPadlock(crate.Id).Ok, "it does not come off without its key");

            // A second padlock cannot go on, and the key unlocks, locks and takes it off.
            Assert.IsTrue(s.Player.Inventory.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, crate.LockId)));
            Rest(s);
            StringAssert.Contains("already", s.FitPadlock(crate.Id, Give(s, "key_padlock")).Message);
            Assert.IsTrue(s.SetPadlock(crate.Id, false).Ok);
            Assert.IsFalse(crate.StorageLocked);
            Rest(s);
            r = s.TakeOffPadlock(crate.Id);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual("", crate.Padlock);
            Assert.AreEqual(1, s.Player.Inventory.Count("padlock"), "the padlock is back in the backpack");
            Assert.IsFalse(s.Player.Inventory.HasTagged(DoorRules.KeyItem, "padlock 1"), "its key went with it");
        }

        [Test]
        public void AKeyedPadlock_KeepsColonistsOut_ACombinationDoesNot()
        {
            GameSession s = Locksmith();
            Structure crate = Crate(s);
            Assert.IsTrue(s.FitPadlock(crate.Id, Give(s, "key_padlock")).Ok);
            Assert.IsFalse(LockRules.ColonistsMayUse(crate), "a keyed padlock keeps the settlement out");
            Rest(s);
            Assert.IsTrue(s.SetPadlock(crate.Id, false).Ok);
            Assert.IsTrue(LockRules.ColonistsMayUse(crate), "hanging open, it does not");

            Structure other = Crate(s);
            Rest(s);
            OpResult r = s.FitPadlock(other.Id, Give(s, "combination_padlock"));
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(3, other.PadlockCode.Length);
            StringAssert.Contains(other.PadlockCode, r.Message);
            Assert.IsFalse(s.Player.Inventory.HasTagged(DoorRules.KeyItem, other.LockId), "a combination has no key");
            Assert.IsTrue(other.StorageLocked && LockRules.ColonistsMayUse(other), "the settlement knows the code");
            Assert.IsTrue(s.CanAccess(other.Storage.Id, out string why), why);
        }

        [Test]
        public void APadlockedDoor_OpensForItsKey_AndColonistsCarryingIt()
        {
            GameSession s = Locksmith();
            Structure door = Door(s);
            Assert.IsTrue(s.FitPadlock(door.Id, Give(s, "padlock")).Ok);
            Assert.IsTrue(door.DoorLocked);
            BuildingDefinition def = s.Content.Building(door.DefId);
            Assert.IsFalse(DoorRules.OpenForColonist(door, def, null).Ok, "a colonist without the key cannot pass");
            Inventory carry = TestSupport.NewInventory(6, 0f, null, 900);
            Assert.IsTrue(carry.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, door.LockId)));
            Assert.IsTrue(DoorRules.OpenForColonist(door, def, carry).Ok, "one carrying its key opens it");
            door.DoorOpen = false;
            door.DoorLocked = true;
            Assert.IsTrue(DoorRules.Toggle(door, def, s.Player.Inventory).Ok, "the survivor's key opens it");

            // A door with a lock of its own takes no padlock.
            Structure flat = Door(s, "flat 9", true);
            Rest(s);
            StringAssert.Contains("lock of its own", s.FitPadlock(flat.Id, Give(s, "key_padlock")).Message);
        }

        [Test]
        public void BoltCutters_CutAPadlockOff_ACrowbarPrisesIt_ADoorsOwnLockHasNoShackle()
        {
            GameSession s = Locksmith();
            Structure crate = Crate(s);
            Assert.IsTrue(s.FitPadlock(crate.Id, Give(s, "key_padlock")).Ok);
            Assert.IsTrue(s.Player.Inventory.TryRemove(DoorRules.KeyItem, 1));
            int cutters = Give(s, "bolt_cutters");
            int before = s.Player.Inventory.GetSlot(cutters).Durability;
            Rest(s);
            OpResult r = s.BreakPadlock(crate.Id, cutters);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsFalse(LockRules.Padlocked(crate) || crate.StorageLocked);
            Assert.Less(s.Player.Inventory.GetSlot(cutters).Durability, before, "the cutters wear");
            Assert.AreEqual(0, s.Player.Inventory.Count("key_padlock"), "a cut padlock is ruined");
            Assert.IsTrue(s.CanAccess(crate.Storage.Id, out string why), why);

            Structure other = Crate(s);
            Rest(s);
            Assert.IsTrue(s.FitPadlock(other.Id, Give(s, "padlock")).Ok);
            Rest(s);
            r = s.BreakPadlock(other.Id, Give(s, "crowbar"));
            Assert.IsTrue(r.Ok, r.Message);
            StringAssert.Contains("Pried", r.Message);

            Structure flat = Door(s, "flat 9", true);
            Rest(s);
            StringAssert.Contains("no shackle", s.BreakPadlock(flat.Id, cutters).Message);
            Structure third = Crate(s);
            Rest(s);
            Assert.IsTrue(s.FitPadlock(third.Id, Give(s, "padlock")).Ok);
            Rest(s);
            StringAssert.Contains("Bolt cutters", s.BreakPadlock(third.Id, Give(s, "wood")).Message, "it says what would do");
        }

        [Test]
        public void ACreditCard_SlipsALatch_NowAndThen()
        {
            GameSession s = Locksmith();
            Structure flat = Door(s, "flat 9", true);
            Give(s, "credit_card");
            bool opened = false;
            for (int i = 0; i < 40 && !opened && Slot(s, "credit_card") >= 0; i++)
            {
                Rest(s);
                opened = s.SlipLatch(flat.Id, Slot(s, "credit_card")).Ok;
            }
            Assert.IsTrue(opened, "a few tries slip the latch");
            Assert.IsFalse(flat.DoorLocked);

            Structure crate = Crate(s);
            Rest(s);
            Assert.IsTrue(s.FitPadlock(crate.Id, Give(s, "padlock")).Ok);
            Structure door = Door(s, "", false, -1.2f);
            Rest(s);
            Assert.IsTrue(s.FitPadlock(door.Id, Give(s, "padlock")).Ok);
            Rest(s);
            if (Slot(s, "credit_card") < 0) Give(s, "credit_card");
            StringAssert.Contains("no latch", s.SlipLatch(door.Id, Slot(s, "credit_card")).Message);
        }

        [Test]
        public void AKeyBlank_AndAFile_CopyAKey()
        {
            GameSession s = Locksmith();
            Assert.IsTrue(s.Player.Inventory.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, "flat 9")));
            int key = Slot(s, DoorRules.KeyItem);
            StringAssert.Contains("key blank", s.CopyKeyProblem(key));
            Give(s, "key_blank");
            StringAssert.Contains("file", s.CopyKeyProblem(key));
            Give(s, "file");
            Assert.AreEqual("", s.CopyKeyProblem(key));
            OpResult r = s.CopyKey(key);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(2, s.Player.Inventory.Count(DoorRules.KeyItem));
            Assert.AreEqual(0, s.Player.Inventory.Count("key_blank"));
            Structure flat = Door(s, "flat 9", true);
            Assert.IsTrue(s.Player.Inventory.TryRemove(DoorRules.KeyItem, 1));
            Assert.IsTrue(DoorRules.Toggle(flat, s.Content.Building(flat.DefId), s.Player.Inventory).Ok, "the copy opens the door");
        }

        [Test]
        public void CarKeys_OpenTheirCar_AndOldKeysStillDo()
        {
            GameSession s = Locksmith();
            VehicleDefinition def = s.Content.Vehicle("sedan");
            VehicleState v = VehicleService.Create(s.World, s.Content, def, s.Player.Position + new Vec3(4f, 0f, 0f), 0f);
            v.Locked = true;
            v.LockId = "the blue sedan";
            s.World.AddVehicle(v);
            Assert.AreEqual(VehicleRules.CarKeyItem, VehicleRules.CarKeyFor(s.Content.Items), "new cars come with car keys");
            Assert.IsTrue(s.Player.Inventory.TryAddStack(new ItemStack(VehicleRules.CarKeyItem, 1, 0, v.LockId)));
            Assert.IsTrue(VehicleRules.HasKey(s.Player.Inventory, v));
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, v.LockId)), "a key from an older save");
            Assert.IsTrue(VehicleRules.HasKey(s.Player.Inventory, v));
        }

        [Test]
        public void Padlocks_AreKeptInTheSave()
        {
            GameSession s = Locksmith();
            Structure crate = Crate(s);
            Assert.IsTrue(s.FitPadlock(crate.Id, Give(s, "combination_padlock")).Ok);
            string code = crate.PadlockCode;
            int fitted = s.World.PadlocksFitted;
            string text = SaveSerializer.Serialize(s.World, "t", 1);
            WorldState loaded = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            Structure again = loaded.Structures[crate.Id];
            Assert.AreEqual("combination_padlock", again.Padlock);
            Assert.AreEqual(code, again.PadlockCode);
            Assert.AreEqual(crate.LockId, again.LockId);
            Assert.IsTrue(again.StorageLocked);
            Assert.AreEqual(fitted, loaded.PadlocksFitted);
        }

        // Some names are spelled otherwise since a game was saved: its keys still have to fit.
        [Test]
        public void ANameThatIsSpelledOtherwiseNow_KeepsItsKey()
        {
            GameSession s = Locksmith();
            Structure flat = Door(s, "7 Harbour Row · Flat 2", true);
            VehicleState car = VehicleService.Create(s.World, s.Content, s.Content.Vehicle("sedan"), s.Player.Position + new Vec3(4f, 0f, 0f), 0f);
            car.Locked = true;
            car.LockId = "Grey sedan · EG-7730";
            s.World.AddVehicle(car);
            Assert.IsTrue(s.Player.Inventory.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, flat.LockId)));
            Assert.IsTrue(s.Player.Inventory.TryAddStack(new ItemStack(VehicleRules.CarKeyItem, 1, 0, car.LockId)));
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "t", 1), TestSupport.Content, new List<string>());
            Assert.AreEqual("7 Harbor Row · Apt. 2", loaded.Structures[flat.Id].LockId);
            Assert.AreEqual(BuildingPlans.EastgateCarLock, loaded.Vehicles[car.Id].LockId, "the name a new key to it carries");
            Assert.IsTrue(DoorRules.HasKey(loaded.Player.Inventory, loaded.Structures[flat.Id]));
            Assert.IsTrue(VehicleRules.HasKey(loaded.Player.Inventory, loaded.Vehicles[car.Id]));
        }

        [TestCase("St Mill Lane's Church", "St. Mill Lane's Church")]
        [TestCase("Stonebridge Apartments · Flat 3B", "Stonebridge Apartments · Apt. 3B")]
        [TestCase("St. Queen's's Church", "St. Queen's Church")]
        [TestCase("St Bishop's's Church", "St. Bishop's Church")]
        [TestCase("Flatiron House", "Flatiron House")]
        public void TheNameOfABuilding_IsReadAsItIsWrittenNow(string saved, string now) => Assert.AreEqual(now, SavedNames.Now(saved));
    }
}
